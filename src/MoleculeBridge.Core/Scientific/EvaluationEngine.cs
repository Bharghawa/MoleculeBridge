using System.Text.Json;
using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Core.Scientific;

public sealed class EvaluationEngine : IEvaluationEngine
{
    public const string CurrentEngineVersion = "evaluation-engine/2";
    public string EngineVersion => CurrentEngineVersion;

    public EvaluationReport Evaluate(EvaluationInput input, string inputHash, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(inputHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.ReconciliationInputHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.Plan.Endpoint);
        if (input.Plan.Status != EvaluationPlanStatus.Frozen || input.Plan.FrozenAt is null)
        {
            throw new ArgumentException("Evaluation requires the exact frozen plan version used by reconciliation.");
        }

        var orderedInput = input with
        {
            Observations = input.Observations.OrderBy(observation => observation.ReconciliationResultId).ToArray(),
        };
        var classification = ParseCohortDeclaration(input.Plan.PlanJson);
        var errorUnit = AqueousSolubilityEndpoint.IsEndpoint(input.Plan.Endpoint)
            ? AqueousSolubilityEndpoint.Unit
            : "negative-log10(molar)";
        var errorPairs = orderedInput.Observations
            .Where(IsAbsoluteErrorEligible)
            .Select(observation => new MetricPair(
                observation,
                observation.Comparison!.PredictedValue ?? observation.Comparison.PredictedNegativeLogMolar!.Value,
                observation.Comparison.ExperimentalValue ?? observation.Comparison.ExperimentalNegativeLogMolar!.Value))
            .ToArray();
        var rankPairs = orderedInput.Observations
            .Where(IsRankingEligible)
            .Select(observation => new MetricPair(
                observation,
                observation.PredictedScore!.Value * (observation.ScoreDirection == ScoreDirection.LowerIsBetter ? -1d : 1d),
                observation.Comparison!.ExperimentalNegativeLogMolar!.Value))
            .ToArray();
        // A same-quantity property plan compares predicted and measured values directly, so value agreement
        // uses the exact-value pairs; potency plans keep the score-direction ranking population.
        var sameQuantityCorrelation = AqueousSolubilityEndpoint.IsEndpoint(input.Plan.Endpoint);
        var correlationPairs = sameQuantityCorrelation ? errorPairs : rankPairs;

        var pairedMetrics = new[]
        {
            CalculateErrorMetric("MAE", errorPairs, static error => Math.Abs(error), errorUnit, "Mean absolute error."),
            CalculateErrorMetric("RMSE", errorPairs, static error => error * error, errorUnit, "Square root of mean squared error."),
            CalculateErrorMetric("SignedMeanError", errorPairs, static error => error, errorUnit, "Mean(prediction - observation)."),
            CorrelationMetric("Pearson", correlationPairs, spearman: false, sameQuantityCorrelation),
            CorrelationMetric("Spearman", correlationPairs, spearman: true, sameQuantityCorrelation),
        }.Select(metric => WithExcludedInputs(metric, orderedInput.Observations)).ToArray();
        var outcomeCoverage = CalculateOutcomeCoverage(orderedInput, classification.NominationCohortComplete);
        var metrics = pairedMetrics.Concat(outcomeCoverage.ClassificationMetrics).ToArray();
        var reasonCounts = orderedInput.Observations
            .Where(observation => !IsAbsoluteErrorEligible(observation))
            .GroupBy(CompletenessReason, StringComparer.Ordinal)
            .Select(group => new EvaluationReasonCount(group.Key, group.Count()))
            .OrderBy(item => item.Code, StringComparer.Ordinal)
            .ToArray();

        return new EvaluationReport(
            input.Plan.Id,
            input.Plan.Version,
            input.ReconciliationRunId,
            input.DataClassification,
            input.Workflow,
            CurrentEngineVersion,
            ScientificEvaluationRules.CurrentVersion,
            inputHash,
            orderedInput.Observations.Count,
            errorPairs.Length,
            rankPairs.Length,
            metrics,
            outcomeCoverage,
            reasonCounts,
            createdAt);
    }

    private static CohortDeclaration ParseCohortDeclaration(string? planJson)
    {
        if (string.IsNullOrWhiteSpace(planJson))
        {
            return new CohortDeclaration(null);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(planJson);
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("Evaluation plan JSON is malformed.", nameof(planJson), exception);
        }

        using (document)
        {
            return ParseCohortDeclaration(document.RootElement);
        }
    }

    private static CohortDeclaration ParseCohortDeclaration(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Evaluation plan JSON must be a JSON object.");
        }

        if (!root.TryGetProperty("nominationCohortComplete", out var complete))
        {
            return new CohortDeclaration(null);
        }

        if (complete.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new ArgumentException("Evaluation plan property 'nominationCohortComplete' must be a JSON boolean.");
        }

        return new CohortDeclaration(complete.GetBoolean());
    }

    private static bool IsAbsoluteErrorEligible(EvaluationObservation observation) =>
        observation.AbsoluteErrorEligibility == EligibilityStatus.Eligible
        && observation.MatchState == MatchState.Matched
        && observation.PredictionRecordId is not null
        && observation.ExperimentalResultId is not null
        && observation.Comparison is { PredictionQualifier: MeasurementQualifier.EqualTo, ExperimentalQualifier: MeasurementQualifier.EqualTo }
        && (observation.Comparison.PredictedValue ?? observation.Comparison.PredictedNegativeLogMolar) is { } predicted
        && (observation.Comparison.ExperimentalValue ?? observation.Comparison.ExperimentalNegativeLogMolar) is { } observed
        && double.IsFinite(predicted)
        && double.IsFinite(observed);

    private static bool IsRankingEligible(EvaluationObservation observation) =>
        observation.RankingEligibility == EligibilityStatus.Eligible
        && observation.MatchState == MatchState.Matched
        && observation.PredictionRecordId is not null
        && observation.ExperimentalResultId is not null
        && observation.PredictedScore is { } score
        && double.IsFinite(score)
        && observation.ScoreType != ScoreType.Unknown
        && observation.ScoreDirection is ScoreDirection.HigherIsBetter or ScoreDirection.LowerIsBetter
        && observation.Comparison?.ExperimentalNegativeLogMolar is { } observed
        && double.IsFinite(observed)
        && observation.Comparison.ExperimentalQualifier == MeasurementQualifier.EqualTo;

    private static EvaluationMetric CalculateErrorMetric(
        string name,
        IReadOnlyList<MetricPair> pairs,
        Func<double, double> transform,
        string unit,
        string method)
    {
        var values = pairs
            .Select(pair => transform(pair.Predicted - pair.Observed))
            .ToArray();
        if (values.Length == 0)
        {
            return EmptyMetric(name, unit, method, "NO_ELIGIBLE_EXACT_PAIRS", pairs);
        }
        if (values.Any(value => !double.IsFinite(value)))
        {
            return EmptyMetric(name, unit, method, "NONFINITE_METRIC_INPUT", pairs);
        }

        var value = values.Average();
        if (name == "RMSE")
        {
            value = Math.Sqrt(value);
        }
        if (!double.IsFinite(value))
        {
            return EmptyMetric(name, unit, method, "NONFINITE_METRIC_RESULT", pairs);
        }

        return Metric(name, value, unit, values.Length, method, pairs);
    }

    private static EvaluationMetric CorrelationMetric(
        string name,
        IReadOnlyList<MetricPair> pairs,
        bool spearman,
        bool sameQuantity = false)
    {
        var minimum = spearman ? 3 : 2;
        var method = (spearman ? "Pearson correlation of average ranks; ties use average ranks." : "Pearson product-moment correlation.")
            + (sameQuantity ? " Computed over exact-value pairs of predicted and measured log-solubility (same quantity, value agreement)." : string.Empty);
        if (pairs.Count < minimum)
        {
            return EmptyMetric(name, "correlation", method,
                spearman ? "INSUFFICIENT_PAIRS_REQUIRES_AT_LEAST_3" : "INSUFFICIENT_PAIRS_REQUIRES_AT_LEAST_2", pairs);
        }

        var predicted = pairs.Select(pair => pair.Predicted).ToArray();
        var observed = pairs.Select(pair => pair.Observed).ToArray();
        if (spearman)
        {
            predicted = AverageRanks(predicted);
            observed = AverageRanks(observed);
        }

        var correlation = Pearson(predicted, observed);
        if (correlation is null)
        {
            return EmptyMetric(name, "correlation", method, "CONSTANT_OR_NONFINITE_INPUT", pairs);
        }

        return Metric(name, correlation.Value, "correlation", pairs.Count, method, pairs);
    }

    private static OutcomeCoverage CalculateOutcomeCoverage(EvaluationInput input, bool? cohortComplete)
    {
        var nominationRows = input.Observations.Where(observation => observation.CompoundNominationId is not null).ToArray();
        var nominationCompounds = nominationRows
            .Where(observation => observation.CompoundId is not null)
            .GroupBy(observation => observation.CompoundId!.Value)
            .ToArray();
        var measuredCompoundGroups = nominationCompounds.Select(group =>
        {
            var measurements = group
                .Where(IsUsableOutcomeAssociation)
                .Where(observation => observation.ExperimentalOutcomeStatus == ExperimentalOutcomeStatus.Measured)
                .ToArray();
            return new NominationOutcome(group.Key, group.ToArray(), measurements);
        }).ToArray();

        var completeReason = input.Workflow != ReconciliationWorkflow.NominationToExperiment
            ? "NOMINATION_WORKFLOW_REQUIRED"
            : cohortComplete != true
                ? "NOMINATION_COHORT_COMPLETENESS_NOT_DECLARED"
                : nominationRows.Any(observation => observation.CompoundId is null)
                    ? "NOMINATION_COMPOUND_ID_UNAVAILABLE"
                    : null;
        var threshold = TryGetThresholdMolar(input.Plan);
        var cutoffReason = GetThresholdUnavailableReason(input.Plan, threshold);
        var classified = measuredCompoundGroups.Select(group =>
        {
            if (group.Measurements.Count == 0)
            {
                return group with { Hit = null, Reason = "MEASUREMENT_NOT_AVAILABLE_OR_ASSOCIATION_UNRESOLVED" };
            }

            if (group.Measurements.Select(observation => observation.ExperimentalResultId).Distinct().Count() != 1)
            {
                return group with { Hit = null, Reason = "MULTIPLE_REPLICATES_NO_AGGREGATION_POLICY" };
            }

            if (threshold is null || cutoffReason is not null)
            {
                return group with { Hit = null, Reason = cutoffReason ?? "THRESHOLD_UNAVAILABLE" };
            }

            var observation = group.Measurements[0];
            var hit = ClassifyThreshold(
                observation.ExperimentalValue,
                observation.ExperimentalUnit,
                observation.ExperimentalQualifier,
                threshold.Value,
                input.Plan.ThresholdQualifier);
            return group with
            {
                Hit = hit,
                Reason = hit is null ? "CENSORED_OR_UNSUPPORTED_THRESHOLD_COMPARISON" : null,
            };
        }).ToArray();

        var measuredCount = classified.Count(group => group.Measurements.Count > 0);
        var evaluable = classified.Where(group => group.Hit.HasValue).ToArray();
        var hitCount = evaluable.Count(group => group.Hit == true);
        var denominator = nominationCompounds.Length;
        var nominationPopulationKeys = nominationCompounds
            .Select(group => group.Key.ToString("D"))
            .Order(StringComparer.Ordinal)
            .ToArray();
        var evaluablePopulationKeys = evaluable
            .Select(group => group.CompoundId.ToString("D"))
            .Order(StringComparer.Ordinal)
            .ToArray();
        var includedIds = evaluable.SelectMany(group => group.Measurements)
            .Select(observation => observation.ReconciliationResultId).Distinct().Order().ToArray();
        var excludedReasons = classified
            .Where(group => group.Reason is not null)
            .GroupBy(group => group.Reason!, StringComparer.Ordinal)
            .Select(group => new EvaluationReasonCount(group.Key, group.Count()))
            .OrderBy(item => item.Code, StringComparer.Ordinal)
            .ToArray();
        var notComplete = completeReason;
        var testedIds = classified.Where(group => group.Measurements.Count > 0)
            .SelectMany(group => group.Measurements).Select(observation => observation.ReconciliationResultId)
            .Distinct().Order().ToArray();
        var coverage = new OutcomeCoverage(
            cohortComplete,
            nominationRows.Select(row => row.CompoundNominationId).Distinct().Count(),
            nominationCompounds.Length,
            completeReason is null ? denominator : null,
            measuredCount,
            evaluable.Length,
            hitCount,
            WithExcludedInputs(CalculateCoverageRate("TestedPerNomination", measuredCount, denominator, notComplete, testedIds, "Distinct compounds with a linked measured result / complete nomination compounds.", nominationPopulationKeys), input.Observations),
            WithExcludedInputs(CalculateCoverageRate("EvaluablePerNomination", evaluable.Length, denominator, notComplete, includedIds, "Distinct compounds with one unambiguous threshold outcome / complete nomination compounds.", nominationPopulationKeys), input.Observations),
            WithExcludedInputs(CalculateCoverageRate("HitsPerEvaluableCompound", hitCount, evaluable.Length,
                evaluable.Length == 0 ? "NO_EVALUABLE_OUTCOMES" : null,
                includedIds, "Observed distinct hit compounds / distinct evaluable compounds; cohort completeness is not implied.", evaluablePopulationKeys), input.Observations),
            WithExcludedInputs(CalculateCoverageRate("HitsPerNomination", hitCount, denominator,
                notComplete ?? (evaluable.Length == 0 ? "NO_EVALUABLE_OUTCOMES" : null),
                includedIds, "Distinct hit compounds / complete nomination compounds.", nominationPopulationKeys), input.Observations),
            0, 0, 0, 0,
            [],
            includedIds,
            excludedReasons,
            completeReason ?? cutoffReason ?? (evaluable.Length == 0 ? "NO_EVALUABLE_OUTCOMES" : null));

        if (input.Workflow == ReconciliationWorkflow.PredictionToExperiment)
        {
            return CalculatePredictionOutcomeCoverage(input, coverage, threshold, cutoffReason);
        }

        return coverage;
    }

    private static OutcomeCoverage CalculatePredictionOutcomeCoverage(
        EvaluationInput input,
        OutcomeCoverage baseCoverage,
        Threshold? threshold,
        string? thresholdReason)
    {
        var groups = input.Observations
            .Where(observation => observation.CompoundId is not null && observation.PredictionRecordId is not null)
            .GroupBy(observation => observation.CompoundId!.Value);
        var classified = new List<(EvaluationObservation Observation, bool PredictedHit, bool ObservedHit)>();
        var reasons = baseCoverage.ExclusionReasons.ToDictionary(item => item.Code, item => item.Count, StringComparer.Ordinal);
        foreach (var group in groups)
        {
            var rows = group.ToArray();
            var predictions = rows.Select(row => row.PredictionRecordId).Distinct().ToArray();
            var measurements = rows.Where(IsUsableOutcomeAssociation)
                .Where(row => row.ExperimentalOutcomeStatus == ExperimentalOutcomeStatus.Measured)
                .Select(row => row.ExperimentalResultId).Distinct().ToArray();
            if (predictions.Length != 1 || measurements.Length != 1 || rows.Length != 1)
            {
                AddReason(reasons, rows.Length > 1 ? "MULTIPLE_CANDIDATES_NO_AGGREGATION_POLICY" : "MISSING_PAIRED_OUTCOME");
                continue;
            }

            var row = rows[0];
            if (row.PredictionQualifier != MeasurementQualifier.EqualTo
                || row.Comparison?.PredictedNegativeLogMolar is not { } predicted
                || !double.IsFinite(predicted)
                || !double.IsFinite(Math.Pow(10d, -predicted))
                || Math.Pow(10d, -predicted) <= 0
                || threshold is null || thresholdReason is not null)
            {
                AddReason(reasons, thresholdReason ?? "PREDICTION_OR_THRESHOLD_UNAVAILABLE");
                continue;
            }

            var observedHit = ClassifyThreshold(
                row.ExperimentalValue,
                row.ExperimentalUnit,
                row.ExperimentalQualifier,
                threshold.Value,
                input.Plan.ThresholdQualifier);
            var predictedMolar = Math.Pow(10d, -predicted);
            var predictedHit = double.IsFinite(predictedMolar) && predictedMolar > 0
                ? ClassifyExactThreshold(predictedMolar, threshold.Value, input.Plan.ThresholdQualifier)
                : null;
            if (observedHit is null || predictedHit is null)
            {
                AddReason(reasons, "CENSORED_OR_UNSUPPORTED_THRESHOLD_COMPARISON");
                continue;
            }

            classified.Add((row, predictedHit.Value, observedHit.Value));
        }

        var tp = classified.Count(pair => pair.PredictedHit && pair.ObservedHit);
        var fp = classified.Count(pair => pair.PredictedHit && !pair.ObservedHit);
        var tn = classified.Count(pair => !pair.PredictedHit && !pair.ObservedHit);
        var fn = classified.Count(pair => !pair.PredictedHit && pair.ObservedHit);
        var ids = classified.Select(pair => pair.Observation.ReconciliationResultId).Distinct().Order().ToArray();
        var populationKeys = classified.Select(pair =>
                $"{pair.Observation.CompoundId:D}|{pair.Observation.ExperimentalResultId:D}")
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var metrics = new[]
        {
            CalculateCoverageRate("ClassificationAccuracy", tp + tn, classified.Count, thresholdReason, ids, "Distinct-compound prediction/observed binary agreement.", populationKeys),
            CalculateCoverageRate("ClassificationPrecision", tp, tp + fp, thresholdReason, ids, "True positive predictions / predicted positives.", populationKeys),
            CalculateCoverageRate("ClassificationRecall", tp, tp + fn, thresholdReason, ids, "True positive predictions / observed positives.", populationKeys),
            CalculateCoverageRate("ClassificationSpecificity", tn, tn + fp, thresholdReason, ids, "True negative predictions / observed negatives.", populationKeys),
        }.Select(metric => WithExcludedInputs(metric, input.Observations)).ToArray();
        var combined = baseCoverage.ExclusionReasons.Concat(metrics
                .Where(metric => metric.UnavailableReason is not null)
                .Select(metric => new EvaluationReasonCount(metric.UnavailableReason!, 1)))
            .GroupBy(item => item.Code, StringComparer.Ordinal)
            .Select(group => new EvaluationReasonCount(group.Key, group.Sum(item => item.Count)))
            .OrderBy(item => item.Code, StringComparer.Ordinal)
            .ToArray();
        return baseCoverage with
        {
            TruePositive = tp,
            FalsePositive = fp,
            TrueNegative = tn,
            FalseNegative = fn,
            ClassificationMetrics = metrics,
            IncludedReconciliationResultIds = ids,
            ExclusionReasons = combined,
        };
    }

    private static bool IsUsableOutcomeAssociation(EvaluationObservation observation) =>
        observation.MatchState is MatchState.Matched or MatchState.MultipleCandidateMatches
        && observation.ExperimentalResultId is not null
        && observation.CompoundId is not null;

    private static Threshold? TryGetThresholdMolar(EvaluationPlan plan)
    {
        if (plan.Threshold is not { } value || !double.IsFinite(value) || value <= 0
            || plan.ThresholdQualifier is not (MeasurementQualifier.LessThan or MeasurementQualifier.LessThanOrEqualTo
                or MeasurementQualifier.GreaterThan or MeasurementQualifier.GreaterThanOrEqualTo))
        {
            return null;
        }

        var molar = ConcentrationNormalizer.TryToMolar(value, plan.ThresholdUnit);
        return molar is null ? null : new Threshold(molar.Value);
    }

    private static string? GetThresholdUnavailableReason(EvaluationPlan plan, Threshold? threshold)
    {
        if (plan.Threshold is null)
        {
            return "THRESHOLD_NOT_DEFINED";
        }

        if (plan.ThresholdQualifier is not (MeasurementQualifier.LessThan or MeasurementQualifier.LessThanOrEqualTo
            or MeasurementQualifier.GreaterThan or MeasurementQualifier.GreaterThanOrEqualTo))
        {
            return "THRESHOLD_DIRECTION_NOT_DEFINED";
        }

        return threshold is null ? "THRESHOLD_UNIT_UNSUPPORTED_OR_VALUE_INVALID" : null;
    }

    private static bool? ClassifyThreshold(
        double? value,
        string? unit,
        MeasurementQualifier? qualifier,
        double thresholdMolar,
        MeasurementQualifier? thresholdQualifier)
    {
        var molar = ConcentrationNormalizer.TryToMolar(value, unit);
        if (molar is null)
        {
            return null;
        }

        var interval = qualifier switch
        {
            MeasurementQualifier.EqualTo => new NumericInterval(molar.Value, true, molar.Value, true),
            MeasurementQualifier.LessThan => new NumericInterval(double.NegativeInfinity, false, molar.Value, false),
            MeasurementQualifier.LessThanOrEqualTo => new NumericInterval(double.NegativeInfinity, false, molar.Value, true),
            MeasurementQualifier.GreaterThan => new NumericInterval(molar.Value, false, double.PositiveInfinity, false),
            MeasurementQualifier.GreaterThanOrEqualTo => new NumericInterval(molar.Value, true, double.PositiveInfinity, false),
            _ => null,
        };
        if (interval is null)
        {
            return null;
        }

        var lower = interval.Lower;
        var upper = interval.Upper;
        var lowerInclusive = interval.LowerInclusive;
        var upperInclusive = interval.UpperInclusive;
        return thresholdQualifier switch
        {
            MeasurementQualifier.LessThanOrEqualTo when upper < thresholdMolar
                || upper == thresholdMolar && upperInclusive => true,
            MeasurementQualifier.LessThanOrEqualTo when lower >= thresholdMolar
                && !(lower == thresholdMolar && lowerInclusive) => false,
            MeasurementQualifier.LessThan when upper < thresholdMolar
                || upper == thresholdMolar && !upperInclusive => true,
            MeasurementQualifier.LessThan when lower >= thresholdMolar => false,
            MeasurementQualifier.GreaterThanOrEqualTo when lower > thresholdMolar
                || lower == thresholdMolar && lowerInclusive => true,
            MeasurementQualifier.GreaterThanOrEqualTo when upper <= thresholdMolar
                && !(upper == thresholdMolar && upperInclusive) => false,
            MeasurementQualifier.GreaterThan when lower > thresholdMolar
                || lower == thresholdMolar && !lowerInclusive => true,
            MeasurementQualifier.GreaterThan when upper <= thresholdMolar => false,
            _ => null,
        };
    }

    private static bool? ClassifyExactThreshold(double value, double threshold, MeasurementQualifier? qualifier)
    {
        if (!double.IsFinite(value))
        {
            return null;
        }

        return qualifier switch
        {
            MeasurementQualifier.LessThan => value < threshold,
            MeasurementQualifier.LessThanOrEqualTo => value <= threshold,
            MeasurementQualifier.GreaterThan => value > threshold,
            MeasurementQualifier.GreaterThanOrEqualTo => value >= threshold,
            _ => null,
        };
    }

    private static double[] AverageRanks(IReadOnlyList<double> values)
    {
        var sorted = values.Select((value, index) => (value, index))
            .OrderBy(item => item.value)
            .ThenBy(item => item.index)
            .ToArray();
        var ranks = new double[values.Count];
        var start = 0;
        while (start < sorted.Length)
        {
            var end = start + 1;
            while (end < sorted.Length && sorted[end].value.Equals(sorted[start].value))
            {
                end++;
            }

            var averageRank = ((start + 1) + end) / 2d;
            for (var index = start; index < end; index++)
            {
                ranks[sorted[index].index] = averageRank;
            }

            start = end;
        }

        return ranks;
    }

    private static double? Pearson(IReadOnlyList<double> left, IReadOnlyList<double> right)
    {
        // Exact constancy is checked first; mean subtraction can leave a spurious ~1e-32 variance.
        if (left.All(value => value.Equals(left[0])) || right.All(value => value.Equals(right[0])))
        {
            return null;
        }

        var leftMean = left.Average();
        var rightMean = right.Average();
        var covariance = 0d;
        var leftSquares = 0d;
        var rightSquares = 0d;
        for (var index = 0; index < left.Count; index++)
        {
            var x = left[index] - leftMean;
            var y = right[index] - rightMean;
            covariance += x * y;
            leftSquares += x * x;
            rightSquares += y * y;
        }

        var denominator = Math.Sqrt(leftSquares * rightSquares);
        if (!double.IsFinite(denominator) || denominator <= 0)
        {
            return null;
        }

        var result = covariance / denominator;
        return double.IsFinite(result) ? result : null;
    }

    private static EvaluationMetric Metric(
        string name,
        double value,
        string unit,
        int denominator,
        string method,
        IReadOnlyList<MetricPair> pairs)
    {
        var ids = pairs.Select(pair => pair.Observation.ReconciliationResultId).Distinct().Order().ToArray();
        return new EvaluationMetric(name, value, unit, denominator, denominator, method, null, ids, [],
            pairs.Select(PopulationKey).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray());
    }

    private static EvaluationMetric EmptyMetric(
        string name,
        string unit,
        string method,
        string reason,
        IReadOnlyList<MetricPair> pairs)
    {
        var ids = pairs.Select(pair => pair.Observation.ReconciliationResultId).Distinct().Order().ToArray();
        return new EvaluationMetric(name, null, unit, 0, pairs.Count, method, reason, [], ids, []);
    }

    private static EvaluationMetric CalculateCoverageRate(
        string name,
        int numerator,
        int denominator,
        string? reason,
        IReadOnlyList<Guid> resultIds,
        string method,
        IReadOnlyList<string>? populationKeys = null) =>
        new(name, reason is null && denominator > 0 ? (double)numerator / denominator : null, "fraction",
            numerator, denominator, method,
            reason ?? (denominator == 0 ? "EMPTY_DENOMINATOR" : null),
            resultIds, [], populationKeys ?? []);

    private static string PopulationKey(MetricPair pair) =>
        $"{pair.Observation.CompoundId:D}|{pair.Observation.ExperimentalResultId:D}";

    private static string CompletenessReason(EvaluationObservation observation) =>
        observation.AbsoluteErrorReasonCode
        ?? observation.ReasonCode
        ?? $"MATCH_{observation.MatchState.ToString().ToUpperInvariant()}";

    private static EvaluationMetric WithExcludedInputs(
        EvaluationMetric metric,
        IReadOnlyList<EvaluationObservation> observations)
    {
        var included = metric.IncludedReconciliationResultIds.ToHashSet();
        return metric with
        {
            ExcludedReconciliationResultIds = observations
                .Select(observation => observation.ReconciliationResultId)
                .Where(id => !included.Contains(id))
                .Distinct()
                .Order()
                .ToArray(),
        };
    }

    private static void AddReason(IDictionary<string, int> reasons, string code)
    {
        reasons.TryGetValue(code, out var current);
        reasons[code] = current + 1;
    }

    private sealed record MetricPair(EvaluationObservation Observation, double Predicted, double Observed);
    private sealed record CohortDeclaration(bool? NominationCohortComplete);
    private sealed record Threshold(double Value);
    private sealed record NumericInterval(double Lower, bool LowerInclusive, double Upper, bool UpperInclusive);
    private sealed record NominationOutcome(
        Guid CompoundId,
        IReadOnlyList<EvaluationObservation> NominationRows,
        IReadOnlyList<EvaluationObservation> Measurements,
        bool? Hit = null,
        string? Reason = null);
}

public static class ScientificEvaluationRules
{
    public const string CurrentVersion = "evaluation-rules/1";
}
