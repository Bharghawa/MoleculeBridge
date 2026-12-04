using System.Security.Cryptography;
using System.Text;
using MoleculeBridge.Core.Domain;
using MoleculeBridge.Core.Scientific;

namespace MoleculeBridge.Tests.Scientific;

public sealed class ScientificEvaluationEngineTests
{
    [Fact]
    public void Golden_continuous_metrics_match_hand_calculated_values()
    {
        var report = new EvaluationEngine().Evaluate(
            Input(
            [
                (6.2, 6d),
                (6.8, 7d),
                (8.4, 8d),
            ]),
            new string('a', 64),
            DateTimeOffset.UnixEpoch);

        AssertMetricNear(0.2666666667, Metric(report, "MAE").Value);
        AssertMetricNear(0.2828427125, Metric(report, "RMSE").Value);
        AssertMetricNear(0.1333333333, Metric(report, "SignedMeanError").Value);
        Assert.Equal(1d, Metric(report, "Spearman").Value);
        Assert.Equal(3, Metric(report, "MAE").Denominator);
        Assert.Equal(3, Metric(report, "MAE").IncludedReconciliationResultIds.Count);
    }

    [Fact]
    public void Ranking_uses_declared_score_direction_and_average_tie_ranks()
    {
        var observations = new[]
        {
            RankingObservation(1, 3, 1, ScoreDirection.LowerIsBetter),
            RankingObservation(2, 2, 2, ScoreDirection.LowerIsBetter),
            RankingObservation(3, 1, 3, ScoreDirection.LowerIsBetter),
        };
        var report = Evaluate(observations);
        Assert.Equal(1d, Metric(report, "Spearman").Value);

        var tied = Evaluate(
        [
            RankingObservation(1, 1, 1, ScoreDirection.HigherIsBetter),
            RankingObservation(2, 2, 2, ScoreDirection.HigherIsBetter),
            RankingObservation(3, 2, 3, ScoreDirection.HigherIsBetter),
        ]);
        AssertMetricNear(Math.Sqrt(0.75), Metric(tied, "Spearman").Value);
    }

    [Fact]
    public void Correlations_are_unavailable_for_insufficient_or_constant_inputs()
    {
        var insufficient = Evaluate(
        [
            RankingObservation(1, 1, 1, ScoreDirection.HigherIsBetter),
            RankingObservation(2, 2, 2, ScoreDirection.HigherIsBetter),
        ]);
        Assert.Null(Metric(insufficient, "Spearman").Value);
        Assert.Equal("INSUFFICIENT_PAIRS_REQUIRES_AT_LEAST_3", Metric(insufficient, "Spearman").UnavailableReason);

        var constant = Evaluate(
        [
            RankingObservation(1, 2, 1, ScoreDirection.HigherIsBetter),
            RankingObservation(2, 2, 2, ScoreDirection.HigherIsBetter),
            RankingObservation(3, 2, 3, ScoreDirection.HigherIsBetter),
        ]);
        Assert.Null(Metric(constant, "Pearson").Value);
        Assert.Equal("CONSTANT_OR_NONFINITE_INPUT", Metric(constant, "Pearson").UnavailableReason);
        Assert.Equal(3, Metric(constant, "Pearson").ExcludedReconciliationResultIds.Count);
    }

    [Fact]
    public void Nomination_coverage_requires_completeness_and_does_not_resolve_replicates()
    {
        var observations = new[]
        {
            NominationObservation(1, "1", "0.5", "uM", MeasurementQualifier.EqualTo),
            NominationObservation(2, "2", "10", "uM", MeasurementQualifier.LessThan),
            NominationObservation(3, "3", "10", "uM", MeasurementQualifier.GreaterThan),
            NominationObservation(4, "4", "0.2", "uM", MeasurementQualifier.EqualTo, MatchState.MultipleCandidateMatches),
            NominationObservation(5, "4", "0.3", "uM", MeasurementQualifier.EqualTo, MatchState.MultipleCandidateMatches),
            UnmatchedNominationObservation(6, "5"),
        };
        var report = Evaluate(observations, ReconciliationWorkflow.NominationToExperiment, true);

        Assert.Equal(5, report.OutcomeCoverage.DistinctNominationCompoundCount);
        Assert.Equal(4, report.OutcomeCoverage.MeasuredDistinctCompoundCount);
        Assert.Equal(2, report.OutcomeCoverage.EvaluableDistinctCompoundCount);
        Assert.Equal(1, report.OutcomeCoverage.HitDistinctCompoundCount);
        Assert.Equal(0.8d, report.OutcomeCoverage.TestedPerNomination.Value);
        Assert.Equal(0.4d, report.OutcomeCoverage.EvaluablePerNomination.Value);
        Assert.Equal(0.5d, report.OutcomeCoverage.HitsPerEvaluableCompound.Value);
        Assert.Equal(0.2d, report.OutcomeCoverage.HitsPerNomination.Value);
        Assert.Equal(5, report.OutcomeCoverage.TestedPerNomination.PopulationKeys.Count);
        Assert.Equal(
            new[] { GuidFrom(1, "compound").ToString("D"), GuidFrom(3, "compound").ToString("D") }.Order(StringComparer.Ordinal),
            report.OutcomeCoverage.HitsPerEvaluableCompound.PopulationKeys);
        Assert.Contains(report.OutcomeCoverage.ExclusionReasons,
            reason => reason.Code == "CENSORED_OR_UNSUPPORTED_THRESHOLD_COMPARISON");
        Assert.Contains(report.OutcomeCoverage.ExclusionReasons,
            reason => reason.Code == "MULTIPLE_REPLICATES_NO_AGGREGATION_POLICY");

        var undeclared = Evaluate(observations, ReconciliationWorkflow.NominationToExperiment, null);
        Assert.Null(undeclared.OutcomeCoverage.DistinctNominationCompoundCount);
        Assert.Null(undeclared.OutcomeCoverage.TestedPerNomination.Value);
        Assert.Equal("NOMINATION_COHORT_COMPLETENESS_NOT_DECLARED", undeclared.OutcomeCoverage.TestedPerNomination.UnavailableReason);
    }

    [Fact]
    public void Nomination_denominator_is_unavailable_when_a_cohort_member_has_no_compound_identity()
    {
        var unresolved = NominationObservation(7, "7", "0.5", "uM", MeasurementQualifier.EqualTo)
            with { CompoundId = null };
        var report = Evaluate(
            [unresolved],
            ReconciliationWorkflow.NominationToExperiment,
            nominationCohortComplete: true);

        Assert.True(report.OutcomeCoverage.NominationCohortComplete);
        Assert.Null(report.OutcomeCoverage.DistinctNominationCompoundCount);
        Assert.Null(report.OutcomeCoverage.TestedPerNomination.Value);
        Assert.Equal("NOMINATION_COMPOUND_ID_UNAVAILABLE", report.OutcomeCoverage.TestedPerNomination.UnavailableReason);
        Assert.Equal(1, report.OutcomeCoverage.NominationRecordCount);
    }

    private static EvaluationReport Evaluate(
        IReadOnlyList<EvaluationObservation> observations,
        ReconciliationWorkflow workflow = ReconciliationWorkflow.PredictionToExperiment,
        bool? nominationCohortComplete = null) =>
        new EvaluationEngine().Evaluate(
            new EvaluationInput(
                Plan(nominationCohortComplete),
                Guid.NewGuid(),
                new string('b', 64),
                workflow,
                DataClassification.Synthetic,
                observations),
            new string('c', 64),
            DateTimeOffset.UnixEpoch);

    private static EvaluationInput Input(IReadOnlyList<(double Prediction, double Observation)> values)
    {
        var observations = values.Select((value, index) =>
            RankingObservation(index + 1, value.Prediction, value.Observation, ScoreDirection.HigherIsBetter)
                with
                {
                    AbsoluteErrorEligibility = EligibilityStatus.Eligible,
                    Comparison = new ReconciliationDerivedComparison(
                        value.Prediction, value.Observation, NegativeLogConcentrationConverter.MethodVersion,
                        MeasurementQualifier.EqualTo, MeasurementQualifier.EqualTo),
                }).ToArray();
        return new EvaluationInput(
            Plan(null),
            Guid.NewGuid(),
            new string('b', 64),
            ReconciliationWorkflow.PredictionToExperiment,
            DataClassification.Synthetic,
            observations);
    }

    private static EvaluationObservation RankingObservation(int id, double score, double observed, ScoreDirection direction) =>
        new(
            GuidFrom(id, "result"),
            GuidFrom(id, "compound"),
            null,
            GuidFrom(id, "prediction"),
            GuidFrom(id, "experiment"),
            MatchState.Matched,
            EligibilityStatus.Eligible,
            EligibilityStatus.Eligible,
            EligibilityStatus.Unknown,
            null,
            null,
            null,
            new ReconciliationDerivedComparison(
                score, observed, NegativeLogConcentrationConverter.MethodVersion,
                MeasurementQualifier.EqualTo, MeasurementQualifier.EqualTo),
            score,
            ScoreType.PActivity,
            direction,
            MeasurementQualifier.EqualTo,
            Math.Pow(10d, -observed),
            "M",
            MeasurementQualifier.EqualTo,
            ExperimentalOutcomeStatus.Measured);

    private static EvaluationObservation NominationObservation(
        int id,
        string compoundSuffix,
        string value,
        string unit,
        MeasurementQualifier qualifier,
        MatchState matchState = MatchState.Matched) =>
        new(
            GuidFrom(id, "result"),
            GuidFrom(int.Parse(compoundSuffix), "compound"),
            GuidFrom(int.Parse(compoundSuffix), "nomination"),
            null,
            GuidFrom(id, "experiment"),
            matchState,
            EligibilityStatus.Ineligible,
            EligibilityStatus.Ineligible,
            EligibilityStatus.Unknown,
            null,
            "NOMINATION_HAS_NO_NUMERICAL_PREDICTION",
            "NOMINATION_HAS_NO_RANKING_SCORE",
            null,
            null,
            ScoreType.Unknown,
            ScoreDirection.Unknown,
            null,
            double.Parse(value, System.Globalization.CultureInfo.InvariantCulture),
            unit,
            qualifier,
            ExperimentalOutcomeStatus.Measured);

    private static EvaluationObservation UnmatchedNominationObservation(int id, string compoundSuffix) =>
        new(
            GuidFrom(id, "result"),
            GuidFrom(int.Parse(compoundSuffix), "compound"),
            GuidFrom(int.Parse(compoundSuffix), "nomination"),
            null,
            null,
            MatchState.UnmatchedNomination,
            EligibilityStatus.Unknown,
            EligibilityStatus.Unknown,
            EligibilityStatus.Unknown,
            "UNMATCHED_NOMINATION",
            "COMPARISON_PARTNER_MISSING",
            "COMPARISON_PARTNER_MISSING",
            null,
            null,
            ScoreType.Unknown,
            ScoreDirection.Unknown,
            null,
            null,
            null,
            null,
            null);

    private static EvaluationPlan Plan(bool? cohortComplete)
    {
        var plan = new EvaluationPlan
        {
            Id = Guid.NewGuid(),
            ResearchProgramId = Guid.NewGuid(),
            PlanKey = "SYN-TEST",
            Version = 1,
            Endpoint = "KD",
            Threshold = 1e-6,
            ThresholdUnit = "M",
            ThresholdQualifier = MeasurementQualifier.LessThanOrEqualTo,
            CreatedAt = DateTimeOffset.UnixEpoch,
            PlanJson = cohortComplete is null ? null : $$"""{"nominationCohortComplete":{{cohortComplete.Value.ToString().ToLowerInvariant()}}}""",
        };
        plan.Freeze(DateTimeOffset.UnixEpoch.AddDays(1));
        return plan;
    }

    private static EvaluationMetric Metric(EvaluationReport report, string name) =>
        Assert.Single(report.Metrics, metric => metric.Name == name);

    private static void AssertMetricNear(double expected, double? actual) =>
        Assert.InRange(actual ?? double.NaN, expected - 1e-8, expected + 1e-8);

    private static Guid GuidFrom(int value, string type) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"{type}:{value}")).AsSpan(0, 16));
}
