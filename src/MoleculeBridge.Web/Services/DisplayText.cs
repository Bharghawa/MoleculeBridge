namespace MoleculeBridge.Web.Services;

/// <summary>Display-only formatting. Persisted evidence is never modified by these helpers.</summary>
public static class DisplayText
{
    private const string SyntheticPrefix = "[SYNTHETIC]";

    /// <summary>Removes leading "[SYNTHETIC]" markers for display where a synthetic badge is already shown.</summary>
    public static string StripSyntheticPrefix(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var text = value.Trim();
        while (text.StartsWith(SyntheticPrefix, StringComparison.OrdinalIgnoreCase))
        {
            text = text[SyntheticPrefix.Length..].TrimStart(' ', '-', '·', ':');
        }

        return text.Length == 0 ? value.Trim() : text;
    }

    /// <summary>Business-friendly explanation for an evaluation or comparison reason code. The code itself stays visible in details.</summary>
    public static string DescribeReason(string? code) => code switch
    {
        null or "" => "No reason recorded.",
        "BASELINE_BUDGET_NOT_RECORDED" => "The evaluation plan does not declare which baseline model this run should be compared with, so a baseline comparison is not available.",
        "EVALUATION_PLAN_VERSION_DIFFERS" => "The two runs used different evaluation plan versions, so their results are not directly comparable.",
        "DATA_CLASSIFICATION_DIFFERS" => "One run uses synthetic data and the other public historical data; these are never compared.",
        "LEGACY_EVALUATION_RUN_WITHOUT_RECONCILIATION" => "This run predates linked reconciliation evidence and cannot be compared.",
        "RECONCILIATION_WORKFLOW_DIFFERS" => "The runs matched evidence using different workflows (predictions vs. nominations).",
        "PROGRAM_OR_CYCLE_DIFFERS" => "The runs belong to different research programs or discovery cycles.",
        "ELIGIBLE_POPULATIONS_DIFFER" => "The models were not scored on exactly the same eligible records, so a fair comparison is not possible.",
        "METRIC_UNAVAILABLE" => "This metric could not be calculated for at least one of the runs.",
        "CONSTANT_OR_NONFINITE_INPUT" => "Correlation is undefined because one side has no variation (for example, a model that predicts the same value for every compound).",
        "EMPTY_DENOMINATOR" => "No records were eligible for this metric.",
        "NO_EVALUABLE_OUTCOMES" => "No eligible prediction–measurement pairs were available.",
        "NO_ELIGIBLE_EXACT_PAIRS" => "No exact numeric prediction–measurement pairs were eligible.",
        "INSUFFICIENT_PAIRS_REQUIRES_AT_LEAST_2" => "At least two eligible pairs are required for this metric.",
        "INSUFFICIENT_PAIRS_REQUIRES_AT_LEAST_3" => "At least three eligible pairs are required for this metric.",
        "CENSORED_OR_UNSUPPORTED_THRESHOLD_COMPARISON" => "Censored values (for example \"greater than\") cannot be used for exact error metrics.",
        "MEASUREMENT_NOT_AVAILABLE_OR_ASSOCIATION_UNRESOLVED" => "No usable measurement is linked to this prediction; a missing result is not treated as inactive.",
        "MISSING_PAIRED_OUTCOME" => "A matching experimental outcome is missing.",
        "MULTIPLE_CANDIDATES_NO_AGGREGATION_POLICY" => "Several candidate measurements matched and the plan does not define how to combine them.",
        "MULTIPLE_REPLICATES_NO_AGGREGATION_POLICY" => "Several replicates exist and the plan does not define how to combine them.",
        "NONFINITE_METRIC_INPUT" or "NONFINITE_METRIC_RESULT" => "The calculation produced a non-numeric value and was withheld.",
        "THRESHOLD_NOT_DEFINED" or "THRESHOLD_UNAVAILABLE" or "THRESHOLD_DIRECTION_NOT_DEFINED"
            or "THRESHOLD_UNIT_UNSUPPORTED_OR_VALUE_INVALID" or "PREDICTION_OR_THRESHOLD_UNAVAILABLE"
            => "The evaluation plan does not define a usable activity threshold for classification metrics.",
        "NOMINATION_WORKFLOW_REQUIRED" => "This metric applies only to nomination-based evaluations.",
        "NOMINATION_COHORT_COMPLETENESS_NOT_DECLARED" or "NOMINATION_COHORT_DENOMINATOR_UNAVAILABLE" or "NOMINATION_COMPOUND_ID_UNAVAILABLE"
            => "The nomination cohort is not declared complete, so a reliable denominator is unavailable.",
        _ => "This result is unavailable for a documented technical reason.",
    };
}
