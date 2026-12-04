using System.Security.Cryptography;
using System.Text;
using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Core.Scientific;

public sealed class ReconciliationEngine(IScientificValidationEngine validationEngine) : IReconciliationEngine
{
    public const string CurrentEngineVersion = "reconciliation-engine/1";
    public string EngineVersion => CurrentEngineVersion;

    public ReconciliationEngineResult Reconcile(ReconciliationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ValidateInput(input);

        var drafts = input.Request.Workflow == ReconciliationWorkflow.PredictionToExperiment
            ? BuildPredictionCandidates(input)
            : BuildNominationCandidates(input);

        drafts.AddRange(input.ExcludedEvidence.Select(e => Draft.Excluded(input.Request.Workflow, e)));
        var validation = validationEngine.Validate(BuildValidationContext(input, drafts));
        var results = drafts.Select(d => FinalizeCandidate(input, d, validation.Findings))
            .OrderBy(result => result.CandidateKey, StringComparer.Ordinal).ToArray();
        var summary = Summarize(input, results);
        return new ReconciliationEngineResult(summary, results, validation.Findings);
    }

    private static void ValidateInput(ReconciliationInput input)
    {
        ArgumentNullException.ThrowIfNull(input.Request);
        if (input.Request.Workflow == ReconciliationWorkflow.PredictionToExperiment
            && (input.Predictions.Count == 0 || input.Nominations.Count != 0))
        {
            throw new ArgumentException("Prediction reconciliation requires prediction records and cannot include nomination records.");
        }

        if (input.Request.Workflow == ReconciliationWorkflow.NominationToExperiment
            && (input.Nominations.Count == 0 || input.Predictions.Count != 0))
        {
            throw new ArgumentException("Nomination reconciliation requires nominations and cannot include numerical prediction records.");
        }

        if (input.Plan.Status != EvaluationPlanStatus.Frozen)
        {
            throw new ArgumentException("Reconciliation requires an explicitly selected frozen evaluation plan version.");
        }
    }

    private static List<Draft> BuildPredictionCandidates(ReconciliationInput input)
    {
        var drafts = new List<Draft>();
        var matchedExperiments = new HashSet<Guid>();
        var byPrediction = new Dictionary<Guid, List<(ExperimentalValidationEvidence Experiment, IdentityRelation Relation)>>();

        foreach (var prediction in input.Predictions.OrderBy(p => p.Record.Id))
        {
            var possible = input.Experiments
                .Select(experiment => (Experiment: experiment, Relation: CompareIdentity(
                    prediction.Record.CompoundId, experiment.Record.CompoundId, input.CompoundIdentifiers)))
                .Where(candidate => candidate.Relation != IdentityRelation.None)
                .OrderBy(candidate => candidate.Experiment.Record.Id)
                .ToList();
            byPrediction[prediction.Record.Id] = possible;
            foreach (var candidate in possible)
            {
                matchedExperiments.Add(candidate.Experiment.Record.Id);
            }
        }

        var predictionMultiplicity = byPrediction.ToDictionary(p => p.Key, p => p.Value.Count);
        var experimentMultiplicity = byPrediction.Values.SelectMany(candidates => candidates)
            .GroupBy(candidate => candidate.Experiment.Record.Id)
            .ToDictionary(group => group.Key, group => group.Count());

        foreach (var prediction in input.Predictions.OrderBy(p => p.Record.Id))
        {
            var possible = byPrediction[prediction.Record.Id];
            if (possible.Count == 0)
            {
                drafts.Add(Draft.UnmatchedPrediction(input.Request.Workflow, prediction));
                continue;
            }

            foreach (var candidate in possible)
            {
                var multiple = predictionMultiplicity[prediction.Record.Id] > 1
                    || experimentMultiplicity[candidate.Experiment.Record.Id] > 1;
                drafts.Add(Draft.Pair(
                    input.Request.Workflow,
                    prediction: prediction,
                    nomination: null,
                    experiment: candidate.Experiment,
                    candidate.Relation,
                    multiple));
            }
        }

        foreach (var experiment in input.Experiments.OrderBy(e => e.Record.Id).Where(e => !matchedExperiments.Contains(e.Record.Id)))
        {
            drafts.Add(Draft.UnmatchedExperiment(input.Request.Workflow, experiment));
        }

        return drafts;
    }

    private static List<Draft> BuildNominationCandidates(ReconciliationInput input)
    {
        var drafts = new List<Draft>();
        var matchedExperiments = new HashSet<Guid>();
        var byNomination = input.Nominations.OrderBy(n => n.Record.Id).ToDictionary(
            nomination => nomination.Record.Id,
            nomination => input.Experiments
                .Select(experiment => (Experiment: experiment, Relation: CompareIdentity(
                    nomination.Record.CompoundId, experiment.Record.CompoundId, input.CompoundIdentifiers)))
                .Where(candidate => candidate.Relation != IdentityRelation.None)
                .OrderBy(candidate => candidate.Experiment.Record.Id)
                .ToList());
        var nominationMultiplicity = byNomination.ToDictionary(p => p.Key, p => p.Value.Count);
        var experimentMultiplicity = byNomination.Values.SelectMany(candidates => candidates)
            .GroupBy(candidate => candidate.Experiment.Record.Id)
            .ToDictionary(group => group.Key, group => group.Count());

        foreach (var nomination in input.Nominations.OrderBy(n => n.Record.Id))
        {
            var possible = byNomination[nomination.Record.Id];
            if (possible.Count == 0)
            {
                drafts.Add(Draft.UnmatchedNomination(input.Request.Workflow, nomination));
                continue;
            }

            foreach (var candidate in possible)
            {
                matchedExperiments.Add(candidate.Experiment.Record.Id);
                var multiple = nominationMultiplicity[nomination.Record.Id] > 1
                    || experimentMultiplicity[candidate.Experiment.Record.Id] > 1;
                drafts.Add(Draft.Pair(
                    input.Request.Workflow,
                    prediction: null,
                    nomination,
                    candidate.Experiment,
                    candidate.Relation,
                    multiple));
            }
        }

        foreach (var experiment in input.Experiments.OrderBy(e => e.Record.Id).Where(e => !matchedExperiments.Contains(e.Record.Id)))
        {
            drafts.Add(Draft.UnmatchedExperiment(input.Request.Workflow, experiment));
        }

        return drafts;
    }

    private static IdentityRelation CompareIdentity(
        Guid leftCompoundId,
        Guid rightCompoundId,
        IReadOnlyList<CompoundIdentifier> identifiers)
    {
        var left = identifiers.Where(i => i.CompoundId == leftCompoundId).ToArray();
        var right = identifiers.Where(i => i.CompoundId == rightCompoundId).ToArray();

        if (leftCompoundId == rightCompoundId)
        {
            if (left.Any(i => i.MappingStatus == IdentifierMappingStatus.Conflict))
            {
                return IdentityRelation.Conflict;
            }

            return left.Any(i => i.MappingStatus == IdentifierMappingStatus.Reviewed)
                ? IdentityRelation.Verified
                : IdentityRelation.ReviewRequired;
        }

        var rightByKey = right.GroupBy(IdentifierKey, IdentifierKeyComparer.Instance)
            .ToDictionary(group => group.Key, group => group.ToArray(), IdentifierKeyComparer.Instance);
        var shared = left
            .Where(identifier => rightByKey.ContainsKey(IdentifierKey(identifier)))
            .SelectMany(identifier => rightByKey[IdentifierKey(identifier)].Select(other => (identifier, other)))
            .ToArray();
        if (shared.Length == 0)
        {
            return IdentityRelation.None;
        }

        if (shared.Any(pair => pair.identifier.MappingStatus == IdentifierMappingStatus.Conflict
                               || pair.other.MappingStatus == IdentifierMappingStatus.Conflict))
        {
            return IdentityRelation.Conflict;
        }

        if (shared.Any(pair => pair.identifier.MappingStatus == IdentifierMappingStatus.Reviewed
                               && pair.other.MappingStatus == IdentifierMappingStatus.Reviewed))
        {
            return IdentityRelation.Verified;
        }

        return IdentityRelation.ReviewRequired;
    }

    private static (Guid? SourceDatasetId, string Namespace, string ExternalId) IdentifierKey(CompoundIdentifier identifier) =>
        (identifier.SourceDatasetId, identifier.Namespace.Trim(), identifier.ExternalId.Trim());

    private sealed class IdentifierKeyComparer : IEqualityComparer<(Guid? SourceDatasetId, string Namespace, string ExternalId)>
    {
        public static IdentifierKeyComparer Instance { get; } = new();

        public bool Equals(
            (Guid? SourceDatasetId, string Namespace, string ExternalId) left,
            (Guid? SourceDatasetId, string Namespace, string ExternalId) right) =>
            left.SourceDatasetId == right.SourceDatasetId
            && string.Equals(left.Namespace, right.Namespace, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.ExternalId, right.ExternalId, StringComparison.Ordinal);

        public int GetHashCode((Guid? SourceDatasetId, string Namespace, string ExternalId) value) =>
            HashCode.Combine(value.SourceDatasetId,
                StringComparer.OrdinalIgnoreCase.GetHashCode(value.Namespace),
                StringComparer.Ordinal.GetHashCode(value.ExternalId));
    }

    private static ScientificValidationContext BuildValidationContext(ReconciliationInput input, IReadOnlyList<Draft> drafts)
    {
        var reconciliations = drafts
            .Where(d => d.ReconciliationEvidence is not null)
            .Select(d => d.ReconciliationEvidence!)
            .ToArray();

        return new ScientificValidationContext(
            input.Request.DataClassification,
            DateTimeOffset.UtcNow,
            input.Programs,
            input.Cycles,
            input.ImportBatches,
            input.SourceDatasets,
            input.Compounds,
            input.CompoundIdentifiers,
            input.Targets,
            input.Nominations,
            input.Predictions,
            input.Experiments,
            reconciliations,
            input.RawRecords,
            input.Plan,
            input.Program.Id,
            input.Request.ExperimentalImportBatchId);
    }

    private static ReconciliationCandidate FinalizeCandidate(
        ReconciliationInput input,
        Draft draft,
        IReadOnlyList<ScientificValidationFinding> allFindings)
    {
        var findings = allFindings
            .Where(f => IsFindingRelevantToCandidate(input, draft, f))
            .OrderBy(f => f.RuleCode, StringComparer.Ordinal)
            .ThenBy(f => f.Evidence.FirstOrDefault()?.RecordId)
            .ThenBy(f => f.Message, StringComparer.Ordinal)
            .ToArray();

        var state = draft.InitialState;
        if (state is not (MatchState.Excluded or MatchState.UnmatchedPrediction or MatchState.UnmatchedNomination or MatchState.UnmatchedExperimentalObservation or MatchState.Unmatched))
        {
            if (findings.Any(f => f.Outcome == ValidationOutcome.Blocked))
            {
                state = MatchState.Incompatible;
            }
            else if (draft.IdentityRelation == IdentityRelation.Conflict)
            {
                state = MatchState.Incompatible;
            }
            else if (draft.IsMultipleCandidate)
            {
                state = MatchState.MultipleCandidateMatches;
            }
            else if (draft.IdentityRelation == IdentityRelation.ReviewRequired
                     || findings.Any(f => f.Outcome == ValidationOutcome.ReviewRequired
                         && !(IsLocalHistoricalMolecularProperty(input, draft) && f.RuleCode == "V11")))
            {
                state = MatchState.ReviewRequired;
            }
            else
            {
                state = MatchState.Matched;
            }
        }

        var hardBlock = state == MatchState.Incompatible;
        var unresolved = state is MatchState.ReviewRequired or MatchState.MultipleCandidateMatches;
        var absolute = AbsoluteErrorEligibility(input, draft, state, findings, hardBlock, unresolved);
        var ranking = RankingEligibility(input, draft, state, findings, hardBlock, unresolved);
        var outcomeEligibility = OutcomeEligibility(input, draft, state);
        var prospective = ProspectiveEligibility(input, draft, state, findings);
        var derived = CreateDerivedComparison(input, draft);

        var reasonCode = state switch
        {
            MatchState.Excluded => draft.ReasonCode,
            MatchState.UnmatchedPrediction => "UNMATCHED_PREDICTION",
            MatchState.UnmatchedNomination => "UNMATCHED_NOMINATION",
            MatchState.UnmatchedExperimentalObservation => "UNMATCHED_EXPERIMENTAL_OBSERVATION",
            MatchState.Incompatible => FirstBlockedCode(findings) ?? "SCIENTIFIC_INCOMPATIBILITY",
            MatchState.MultipleCandidateMatches => "MULTIPLE_CANDIDATE_MATCHES",
            MatchState.ReviewRequired => FirstReviewCode(findings) ?? "IDENTITY_REVIEW_REQUIRED",
            MatchState.Matched => "EXACT_REVIEWED_IDENTITY_MATCH",
            _ => draft.ReasonCode,
        };
        var explanation = state switch
        {
            MatchState.Excluded => draft.Explanation,
            MatchState.UnmatchedPrediction => "No experimental observation with a source-backed compound identity was found in the selected program and cycle. This is not a negative result.",
            MatchState.UnmatchedNomination => "No experimental observation with a source-backed compound identity was found for this nomination. This is not a negative result.",
            MatchState.UnmatchedExperimentalObservation => "No selected prediction or nomination with a source-backed compound identity was found. The observation remains preserved and unmatched.",
            MatchState.Incompatible => findings.FirstOrDefault(f => f.Outcome == ValidationOutcome.Blocked)?.Message
                ?? "The candidate pair has a conflicting scientific identity mapping.",
            MatchState.MultipleCandidateMatches => "More than one prediction/nomination or experimental observation shares the candidate identity. Records remain separate; no result was selected or averaged.",
            MatchState.ReviewRequired => findings.FirstOrDefault(f => f.Outcome == ValidationOutcome.ReviewRequired)?.Message
                ?? "The candidate identity or scientific context is not sufficiently verified for automatic matching.",
            MatchState.Matched => "One source-identity match passed the configured deterministic checks. This is not evidence of scientific or clinical validity.",
            _ => draft.Explanation,
        };

        var validationOutcome = findings.Any(f => f.Outcome == ValidationOutcome.Blocked) ? ValidationOutcome.Blocked
            : findings.Any(f => f.Outcome == ValidationOutcome.ReviewRequired) ? ValidationOutcome.ReviewRequired
            : findings.Any(f => f.Outcome == ValidationOutcome.Warning) ? ValidationOutcome.Warning
            : findings.Length > 0 ? ValidationOutcome.Passed
            : ValidationOutcome.NotApplicable;

        return new ReconciliationCandidate(
            draft.CandidateId,
            draft.CandidateKey,
            input.Request.Workflow,
            state,
            validationOutcome,
            draft.CompoundId,
            draft.Prediction?.Record.Id ?? draft.ExcludedPredictionRecordId,
            draft.Nomination?.Record.Id ?? draft.ExcludedNominationId,
            draft.Experiment?.Record.Id ?? draft.ExcludedExperimentalResultId,
            draft.RawSourceRecordId,
            reasonCode,
            explanation,
            absolute,
            ranking,
            outcomeEligibility,
            prospective,
            derived,
            findings);
    }

    private static bool IsFindingRelevantToCandidate(
        ReconciliationInput input,
        Draft draft,
        ScientificValidationFinding finding)
    {
        var reconciliationId = draft.ReconciliationEvidence?.Record.Id;
        if (finding.ReconciliationResultId is { } findingReconciliationId)
        {
            return reconciliationId == findingReconciliationId;
        }

        var directRecordIds = new HashSet<Guid>();
        if (draft.Prediction is { } prediction) directRecordIds.Add(prediction.Record.Id);
        if (draft.Nomination is { } nomination) directRecordIds.Add(nomination.Record.Id);
        if (draft.Experiment is { } experiment) directRecordIds.Add(experiment.Record.Id);
        if (draft.RawSourceRecordId is { } rawSourceRecordId) directRecordIds.Add(rawSourceRecordId);
        if (directRecordIds.Any(id => finding.Evidence.Any(reference => reference.RecordId == id)))
        {
            return true;
        }

        if (finding.CompoundId is { } findingCompoundId && findingCompoundId == draft.CompoundId)
        {
            return true;
        }

        var targetIds = new[]
        {
            draft.Prediction?.Target?.Id,
            draft.Experiment?.Target?.Id,
        }.Where(id => id.HasValue).Select(id => id!.Value).ToHashSet();
        if (finding.ScientificTargetId is { } findingTargetId && targetIds.Contains(findingTargetId))
        {
            return true;
        }

        return finding.ModelVersionId is { } findingModelId
            && draft.Prediction?.ModelVersion?.Id == findingModelId;
    }

    private static ReconciliationEligibility AbsoluteErrorEligibility(
        ReconciliationInput input,
        Draft draft,
        MatchState state,
        IReadOnlyList<ScientificValidationFinding> findings,
        bool hardBlock,
        bool unresolved)
    {
        if (draft.Nomination is not null)
        {
            return new(EligibilityStatus.Ineligible, "NOMINATION_HAS_NO_NUMERICAL_PREDICTION",
                "A computational nomination has no numerical prediction and cannot enter absolute-error calculations.");
        }

        if (hardBlock)
        {
            return new(EligibilityStatus.Ineligible, "SCIENTIFIC_VALIDATION_BLOCKED", "A hard scientific incompatibility prevents numerical comparison.");
        }

        if (draft.Prediction is null || draft.Experiment is null)
        {
            return new(EligibilityStatus.Unknown, "COMPARISON_PARTNER_MISSING",
                "The prediction or experimental observation is missing; absence is unresolved, not a negative result.");
        }

        if (unresolved)
        {
            return new(EligibilityStatus.Unknown, "MATCH_REQUIRES_REVIEW", "Candidate identity or observation selection requires review.");
        }

        if (draft.Prediction.Record.ScoreType is ScoreType.Rank or ScoreType.Probability or ScoreType.Binary or ScoreType.Unknown or ScoreType.Other)
        {
            return new(EligibilityStatus.Ineligible, "PREDICTION_NOT_ABSOLUTE_POTENCY",
                "Ranking, probability, binary, unknown or otherwise unspecified scores are not absolute potency values.");
        }

        if (draft.Experiment.Record.OutcomeStatus != ExperimentalOutcomeStatus.Measured
            || draft.Experiment.Record.OriginalValue is null)
        {
            return new(EligibilityStatus.Unknown, "MEASUREMENT_UNAVAILABLE",
                "No measured numeric observation is available; failed, missing and unavailable results are not inactive.");
        }

        if (draft.Prediction.Record.Qualifier != MeasurementQualifier.EqualTo
            || draft.Experiment.Record.Qualifier != MeasurementQualifier.EqualTo)
        {
            return new(EligibilityStatus.Unknown, "CENSORED_OR_UNSPECIFIED_MEASUREMENT",
                "An inequality, approximate or unspecified qualifier is not an exact value for ordinary absolute-error calculations.");
        }

        if (draft.Prediction.Record.PredictedValue is not { } predictionValue || !double.IsFinite(predictionValue))
        {
            return new(EligibilityStatus.Unknown, "PREDICTION_VALUE_UNAVAILABLE", "The prediction has no finite numerical value.");
        }

        var comparison = CreateDerivedComparison(input, draft);
        var hasComparisonValues = comparison is not null
            && (comparison.PredictedValue is not null && comparison.ExperimentalValue is not null
                || comparison.PredictedNegativeLogMolar is not null && comparison.ExperimentalNegativeLogMolar is not null)
            && !string.IsNullOrWhiteSpace(comparison.MethodVersion);
        if (!hasComparisonValues)
        {
            return new(EligibilityStatus.Unknown, "SUPPORTED_CONVERSION_UNAVAILABLE",
                "Prediction and measurement cannot both be represented on the selected endpoint's declared comparison scale.");
        }

        var historicalPropertyReplay = IsLocalHistoricalMolecularProperty(input, draft);
        if (findings.Any(f => f.Outcome == ValidationOutcome.Blocked
            || f.Outcome == ValidationOutcome.ReviewRequired
                && !(historicalPropertyReplay && f.RuleCode == "V11")))
        {
            return new(EligibilityStatus.Unknown, "SCIENTIFIC_CONTEXT_UNRESOLVED",
                "A Phase 4 validation finding requires review or blocks the comparison; a numeric conversion alone does not establish eligibility.");
        }

        return new(EligibilityStatus.Eligible, "EXACT_VALUE_AND_CONTEXT_SUPPORTED",
            historicalPropertyReplay
                ? $"Both values are represented on the held-out log-solubility scale using {comparison!.MethodVersion}. Historical replay is retrospective, not prospective validation."
                : $"Both values are represented on the same declared comparison scale using {comparison!.MethodVersion}.");
    }

    private static ReconciliationEligibility RankingEligibility(
        ReconciliationInput input,
        Draft draft,
        MatchState state,
        IReadOnlyList<ScientificValidationFinding> findings,
        bool hardBlock,
        bool unresolved)
    {
        if (draft.Nomination is not null)
        {
            return new(EligibilityStatus.Ineligible, "NOMINATION_HAS_NO_RANKING_SCORE",
                "A nomination is not a numerical or rank prediction.");
        }

        if (hardBlock)
        {
            return new(EligibilityStatus.Ineligible, "SCIENTIFIC_VALIDATION_BLOCKED", "A hard scientific incompatibility prevents ranking comparison.");
        }

        if (draft.Prediction is null || draft.Experiment is null)
        {
            return new(EligibilityStatus.Unknown, "COMPARISON_PARTNER_MISSING", "A required prediction or experimental observation is missing.");
        }

        if (unresolved)
        {
            return new(EligibilityStatus.Unknown, "MATCH_REQUIRES_REVIEW", "Candidate identity or observation selection requires review.");
        }

        var prediction = draft.Prediction.Record;
        var model = draft.Prediction.ModelVersion;
        if (prediction.PredictedValue is not { } value || !double.IsFinite(value)
            || prediction.ScoreType == ScoreType.Unknown
            || model?.ScoreDirection is null or ScoreDirection.Unknown)
        {
            return new(EligibilityStatus.Unknown, "RANKING_SEMANTICS_INCOMPLETE",
                "A finite score, score type and declared direction are required; missing model metadata is not inferred.");
        }

        if (draft.Experiment.Record.OutcomeStatus != ExperimentalOutcomeStatus.Measured
            || draft.Experiment.Record.OriginalValue is null)
        {
            return new(EligibilityStatus.Unknown, "MEASUREMENT_UNAVAILABLE", "No measured numeric observation is available for ranking.");
        }

        if (draft.Experiment.Record.Qualifier != MeasurementQualifier.EqualTo)
        {
            return new(EligibilityStatus.Unknown, "CENSORED_MEASUREMENT", "A censored measurement cannot be treated as an exact ranking label.");
        }

        if (findings.Any(f => f.Outcome is ValidationOutcome.ReviewRequired or ValidationOutcome.Blocked))
        {
            return new(EligibilityStatus.Unknown, "SCIENTIFIC_CONTEXT_UNRESOLVED",
                "A Phase 4 validation finding requires review or blocks comparison.");
        }

        return new(EligibilityStatus.Eligible, "RANK_AND_OUTCOME_CONTEXT_SUPPORTED",
            "The prediction score has a declared direction and the experimental observation is exact; no ranking metric is calculated in this phase.");
    }

    private static ReconciliationEligibility OutcomeEligibility(
        ReconciliationInput input,
        Draft draft,
        MatchState state)
    {
        if (draft.Experiment is null)
        {
            return new(EligibilityStatus.Unknown, "EXPERIMENTAL_OUTCOME_MISSING",
                "No experimental observation is linked. Missing observations are not negative outcomes.");
        }

        if (draft.Experiment.Record.OutcomeStatus != ExperimentalOutcomeStatus.Measured
            || draft.Experiment.Record.OriginalValue is null)
        {
            return new(EligibilityStatus.Unknown, "MEASURED_OUTCOME_UNAVAILABLE",
                $"Experimental status is {draft.Experiment.Record.OutcomeStatus}; it is not an inactive label.");
        }

        return new(EligibilityStatus.Unknown, "OUTCOME_POLICY_NOT_EXECUTED",
            "A measured value is present, but Phase 5 does not interpret thresholds or convert potency values into hit/inactive labels.");
    }

    private static ReconciliationEligibility ProspectiveEligibility(
        ReconciliationInput input,
        Draft draft,
        MatchState state,
        IReadOnlyList<ScientificValidationFinding> findings)
    {
        if (input.Request.DataClassification == DataClassification.PublicHistorical)
        {
            return new(EligibilityStatus.Ineligible, "HISTORICAL_REPLAY_RETROSPECTIVE",
                "Historical replay is retrospective evidence and is not a newly conducted prospective experiment.");
        }

        if (draft.Prediction is null)
        {
            return new(EligibilityStatus.Ineligible, "NO_NUMERICAL_PREDICTION_TIMELINE",
                "A nomination has no model prediction event time to establish prospective prediction eligibility.");
        }

        var timeline = findings.Where(f => f.RuleCode == "V11").ToArray();
        if (timeline.Any(f => f.Outcome == ValidationOutcome.Blocked))
        {
            return new(EligibilityStatus.Ineligible, "PREDICTION_AFTER_OUTCOME_AVAILABLE",
                "The existing validation rule-set blocks this chronology; timestamps alone do not prove absence of leakage.");
        }

        if (timeline.Length == 0 || timeline.Any(f => f.Outcome == ValidationOutcome.ReviewRequired))
        {
            return new(EligibilityStatus.Unknown, "PROSPECTIVE_TIMESTAMPS_UNVERIFIED",
                "Original prediction, outcome-availability or plan-freeze timestamps are missing or could not be verified.");
        }

        if (state is MatchState.Incompatible or MatchState.MultipleCandidateMatches or MatchState.ReviewRequired)
        {
            return new(EligibilityStatus.Unknown, "MATCH_REQUIRES_REVIEW", "Prospective eligibility depends on resolving the scientific association.");
        }

        return new(EligibilityStatus.Eligible, "TIMELINE_RULE_PASSED",
            "The configured timestamp rule passed. This does not establish the absence of data leakage.");
    }

    private static ReconciliationDerivedComparison? CreateDerivedComparison(ReconciliationInput input, Draft draft)
    {
        if (draft.Prediction is null || draft.Experiment is null
            || !string.Equals(EndpointFamily(draft.Prediction.Record.Endpoint), EndpointFamily(draft.Experiment.Assay?.Endpoint), StringComparison.Ordinal)
            || !string.Equals(EndpointFamily(draft.Prediction.Record.Endpoint), EndpointFamily(input.Plan.Endpoint), StringComparison.Ordinal))
        {
            return null;
        }

        var family = EndpointFamily(input.Plan.Endpoint);
        if (family == "LOGSOLUBILITY")
        {
            if (draft.Prediction.Record.ScoreType != ScoreType.MolecularProperty
                || draft.Experiment.Assay?.ContextKind != ScientificContextKind.MolecularProperty
                || !string.Equals(draft.Prediction.Record.Unit, AqueousSolubilityEndpoint.Unit, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(draft.Experiment.Record.OriginalUnit, AqueousSolubilityEndpoint.Unit, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var propertyPrediction = draft.Prediction.Record.PredictedValue;
            var propertyObserved = draft.Experiment.Record.OriginalValue;
            if (propertyPrediction is not { } predictedProperty || !double.IsFinite(predictedProperty)
                || propertyObserved is not { } observedProperty || !double.IsFinite(observedProperty))
            {
                return null;
            }

            return new ReconciliationDerivedComparison(
                null,
                null,
                AqueousSolubilityEndpoint.ComparisonMethod,
                draft.Prediction.Record.Qualifier,
                draft.Experiment.Record.Qualifier,
                predictedProperty,
                observedProperty,
                AqueousSolubilityEndpoint.Unit);
        }

        var predicted = ToNegativeLogMolar(
            family,
            draft.Prediction.Record.Endpoint,
            draft.Prediction.Record.PredictedValue,
            draft.Prediction.Record.Unit);
        var experimental = ToNegativeLogMolar(
            family,
            draft.Experiment.Assay?.Endpoint,
            draft.Experiment.Record.OriginalValue,
            draft.Experiment.Record.OriginalUnit);
        return new ReconciliationDerivedComparison(predicted, experimental,
            predicted is not null && experimental is not null ? NegativeLogConcentrationConverter.MethodVersion : null,
            draft.Prediction.Record.Qualifier,
            draft.Experiment.Record.Qualifier,
            predicted,
            experimental,
            predicted is not null && experimental is not null ? "negative-log10(molar)" : null);
    }

    private static double? ToNegativeLogMolar(string? family, string? endpoint, double? value, string? unit)
    {
        if (family is null || value is not { } numeric || !double.IsFinite(numeric))
        {
            return null;
        }

        var pUnit = family switch
        {
            "KD" => "pKD",
            "KI" => "pKi",
            "IC50" => "pIC50",
            "EC50" => "pEC50",
            _ => null,
        };

        if (pUnit is not null && string.Equals(unit?.Trim(), pUnit, StringComparison.OrdinalIgnoreCase))
        {
            return numeric;
        }

        var endpointFamily = EndpointFamily(endpoint);
        if (endpointFamily != family)
        {
            return null;
        }

        return NegativeLogConcentrationConverter.TryConvert(family, numeric, unit, null)?.Value;
    }

    private static string? EndpointFamily(string? endpoint) => endpoint?.Trim().ToUpperInvariant() switch
    {
        "KD" or "PKD" => "KD",
        "KI" or "PKI" => "KI",
        "IC50" or "PIC50" => "IC50",
        "EC50" or "PEC50" => "EC50",
        "LOGSOLUBILITY" => "LOGSOLUBILITY",
        _ => null,
    };

    private static bool IsLocalHistoricalMolecularProperty(ReconciliationInput input, Draft draft) =>
        input.Request.DataClassification == DataClassification.PublicHistorical
        && draft.Prediction is not null
        && draft.Experiment is not null
        && draft.Prediction.Record.Origin == PredictionOrigin.LocalModelOutput
        && draft.Prediction.Record.ScoreType == ScoreType.MolecularProperty
        && draft.Experiment.Assay?.ContextKind == ScientificContextKind.MolecularProperty
        && EndpointFamily(input.Plan.Endpoint) == "LOGSOLUBILITY";

    private static string? FirstBlockedCode(IReadOnlyList<ScientificValidationFinding> findings) =>
        findings.FirstOrDefault(f => f.Outcome == ValidationOutcome.Blocked)?.RuleCode;

    private static string? FirstReviewCode(IReadOnlyList<ScientificValidationFinding> findings) =>
        findings.FirstOrDefault(f => f.Outcome == ValidationOutcome.ReviewRequired)?.RuleCode;

    private static ReconciliationSummary Summarize(
        ReconciliationInput input,
        IReadOnlyList<ReconciliationCandidate> results)
    {
        var pairs = results.Where(r => r.PredictionRecordId.HasValue || r.CompoundNominationId.HasValue)
            .Where(r => r.ExperimentalResultId.HasValue);
        return new ReconciliationSummary(
            input.Predictions.Count,
            input.Nominations.Count,
            input.Experiments.Count,
            input.ExcludedEvidence.Count(e => e.RecordType == nameof(RawSourceRecord)),
            pairs.Count(),
            pairs.Count(r => r.MatchState == MatchState.Matched),
            results.Where(r => r.MatchState == MatchState.UnmatchedPrediction).Select(r => r.PredictionRecordId).Distinct().Count(),
            results.Where(r => r.MatchState == MatchState.UnmatchedNomination).Select(r => r.CompoundNominationId).Distinct().Count(),
            results.Where(r => r.MatchState == MatchState.UnmatchedExperimentalObservation).Select(r => r.ExperimentalResultId).Distinct().Count(),
            pairs.Count(r => r.MatchState == MatchState.MultipleCandidateMatches),
            pairs.Count(r => r.MatchState == MatchState.Incompatible),
            pairs.Count(r => r.MatchState == MatchState.ReviewRequired),
            results.Where(r => r.MatchState == MatchState.Excluded).Select(r => (r.RawSourceRecordId, r.PredictionRecordId, r.ExperimentalResultId, r.CompoundNominationId)).Distinct().Count(),
            pairs.Count(r => r.AbsoluteErrorEligibility.Status == EligibilityStatus.Eligible),
            pairs.Count(r => r.RankingEligibility.Status == EligibilityStatus.Eligible),
            pairs.Count(r => r.ExperimentalOutcomeEligibility.Status == EligibilityStatus.Eligible),
            pairs.Count(r => r.ProspectiveEligibility.Status == EligibilityStatus.Eligible));
    }

    private static Guid StableGuid(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return new Guid(bytes.AsSpan(0, 16));
    }

    private enum IdentityRelation
    {
        None,
        Verified,
        ReviewRequired,
        Conflict,
    }

    private sealed class Draft
    {
        private Draft(
            ReconciliationWorkflow workflow,
            MatchState initialState,
            Guid? compoundId,
            PredictionValidationEvidence? prediction,
            NominationValidationEvidence? nomination,
            ExperimentalValidationEvidence? experiment,
            Guid? rawSourceRecordId,
            IdentityRelation identityRelation,
            bool isMultipleCandidate,
            string reasonCode,
            string explanation,
            Guid? reconciliationId,
            Guid? excludedPredictionRecordId = null,
            Guid? excludedNominationId = null,
            Guid? excludedExperimentalResultId = null)
        {
            Workflow = workflow;
            InitialState = initialState;
            CompoundId = compoundId;
            Prediction = prediction;
            Nomination = nomination;
            Experiment = experiment;
            RawSourceRecordId = rawSourceRecordId;
            IdentityRelation = identityRelation;
            IsMultipleCandidate = isMultipleCandidate;
            ReasonCode = reasonCode;
            Explanation = explanation;
            ExcludedPredictionRecordId = excludedPredictionRecordId;
            ExcludedNominationId = excludedNominationId;
            ExcludedExperimentalResultId = excludedExperimentalResultId;
            CandidateKey = CreateCandidateKey(workflow, prediction?.Record.Id ?? excludedPredictionRecordId,
                nomination?.Record.Id ?? excludedNominationId,
                experiment?.Record.Id ?? excludedExperimentalResultId, rawSourceRecordId);
            CandidateId = StableGuid(CandidateKey);
            if (reconciliationId is { } id)
            {
                ReconciliationEvidence = new ReconciliationValidationEvidence(
                    new ReconciliationResult
                    {
                        Id = id,
                        EvaluationPlanId = Guid.Empty,
                        RuleSetVersion = ScientificValidationEngine.RuleSetVersion,
                        PredictionRecordId = prediction?.Record.Id,
                        CompoundNominationId = nomination?.Record.Id,
                        ExperimentalResultId = experiment?.Record.Id,
                        MatchState = initialState,
                        DataClassification = prediction?.Record.DataClassification
                            ?? nomination?.Record.DataClassification
                            ?? experiment?.Record.DataClassification
                            ?? DataClassification.PublicHistorical,
                    },
                    null,
                    nomination,
                    prediction,
                    experiment);
            }
        }

        public ReconciliationWorkflow Workflow { get; }
        public MatchState InitialState { get; }
        public Guid? CompoundId { get; }
        public PredictionValidationEvidence? Prediction { get; }
        public NominationValidationEvidence? Nomination { get; }
        public ExperimentalValidationEvidence? Experiment { get; }
        public Guid? RawSourceRecordId { get; }
        public IdentityRelation IdentityRelation { get; }
        public bool IsMultipleCandidate { get; }
        public string ReasonCode { get; }
        public string Explanation { get; }
        public Guid? ExcludedPredictionRecordId { get; }
        public Guid? ExcludedNominationId { get; }
        public Guid? ExcludedExperimentalResultId { get; }
        public string CandidateKey { get; }
        public Guid CandidateId { get; }
        public ReconciliationValidationEvidence? ReconciliationEvidence { get; }

        public static Draft Pair(
            ReconciliationWorkflow workflow,
            PredictionValidationEvidence? prediction,
            NominationValidationEvidence? nomination,
            ExperimentalValidationEvidence experiment,
            IdentityRelation relation,
            bool multiple)
        {
            var candidateKey = CreateCandidateKey(workflow, prediction?.Record.Id, nomination?.Record.Id,
                experiment.Record.Id, null);
            var id = StableGuid(candidateKey);
            var state = relation switch
            {
                IdentityRelation.Conflict => MatchState.Incompatible,
                IdentityRelation.ReviewRequired => MatchState.ReviewRequired,
                _ => MatchState.Matched,
            };
            return new Draft(workflow, state, prediction?.Record.CompoundId ?? nomination?.Record.CompoundId,
                prediction, nomination, experiment, null, relation, multiple,
                relation == IdentityRelation.Conflict ? "COMPOUND_IDENTITY_CONFLICT"
                    : relation == IdentityRelation.ReviewRequired ? "COMPOUND_IDENTITY_REVIEW_REQUIRED"
                    : multiple ? "MULTIPLE_CANDIDATE_MATCHES" : "EXACT_REVIEWED_IDENTITY_MATCH",
                relation == IdentityRelation.Conflict ? "One or more compound identity mappings are marked conflicting."
                    : relation == IdentityRelation.ReviewRequired ? "The canonical compound reference is not backed by a reviewed source-specific identifier."
                    : "A shared reviewed, source-scoped compound identifier was found.",
                id);
        }

        public static Draft UnmatchedPrediction(ReconciliationWorkflow workflow, PredictionValidationEvidence prediction) =>
            new(workflow, MatchState.UnmatchedPrediction, prediction.Record.CompoundId, prediction, null, null, null,
                IdentityRelation.None, false, "UNMATCHED_PREDICTION",
                "No experimental observation with a source-backed compound identity was found.", null);

        public static Draft UnmatchedNomination(ReconciliationWorkflow workflow, NominationValidationEvidence nomination) =>
            new(workflow, MatchState.UnmatchedNomination, nomination.Record.CompoundId, null, nomination, null, null,
                IdentityRelation.None, false, "UNMATCHED_NOMINATION",
                "No experimental observation with a source-backed compound identity was found for this nomination.", null);

        public static Draft UnmatchedExperiment(ReconciliationWorkflow workflow, ExperimentalValidationEvidence experiment) =>
            new(workflow, MatchState.UnmatchedExperimentalObservation, experiment.Record.CompoundId, null, null, experiment, null,
                IdentityRelation.None, false, "UNMATCHED_EXPERIMENTAL_OBSERVATION",
                "No selected prediction or nomination with a source-backed compound identity was found.", null);

        public static Draft Excluded(ReconciliationWorkflow workflow, ReconciliationExcludedEvidence evidence) =>
            new(workflow, MatchState.Excluded, evidence.CompoundId, null, null, null, evidence.RawSourceRecordId,
                IdentityRelation.None, false, evidence.ReasonCode, evidence.Explanation, null,
                evidence.PredictionRecordId, evidence.CompoundNominationId, evidence.ExperimentalResultId);

        private static string CreateCandidateKey(
            ReconciliationWorkflow workflow,
            Guid? predictionId,
            Guid? nominationId,
            Guid? experimentId,
            Guid? rawId) =>
            $"{workflow}:{predictionId?.ToString("D") ?? "-"}:{nominationId?.ToString("D") ?? "-"}:{experimentId?.ToString("D") ?? "-"}:{rawId?.ToString("D") ?? "-"}";
    }
}
