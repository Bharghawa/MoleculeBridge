# Deterministic performance evaluation

## Scope and evidence flow

Evaluation consumes one persisted `ReconciliationRun`, the exact frozen `EvaluationPlan` used by that run, and its immutable `ReconciliationResult` rows. It does not rematch records, alter source evidence, infer missing metadata, or load a different plan version. Historical and synthetic classifications are kept separate. The current CACHE adapter remains raw-only and therefore supplies no historical model predictions to this evaluator.

Preview computes a report without writes. A persisted evaluation creates a new append-only `EvaluationRun` and `EvaluationRunInput` references, even when the exact same inputs have already been evaluated. The run stores engine/rule versions, plan version, reconciliation-run link, classification, workflow, input hash and serialized report. Excluded input rows remain in the run with explicit reasons. The input hash includes the exact reconciliation run/input hash and sorted result references.

## Continuous and ranking metrics

Only exact, unambiguous reconciliation pairs explicitly eligible for the relevant metric are accepted. Continuous comparisons require finite prediction and experimental values on a compatible scale, with exact (`EqualTo`) qualifiers. Potency concentration comparisons may use the supported derived negative-log molar scale; molecular-property comparisons use the exact declared property scale (for example `LogSolubility` in `log10(mol/L)`) and do not require a protein target or assay method. Incompatible endpoints, unknown scale/direction, censored measurements, ambiguous pairs and incomplete evidence are excluded with reason codes.

| Metric | Definition | Availability conditions |
|---|---|---|
| MAE | Mean of `abs(prediction - observation)` | At least one eligible exact pair. |
| RMSE | Square root of mean squared error | At least one eligible exact pair; finite result. |
| Signed mean error | Mean of `prediction - observation` | At least one eligible exact pair. Positive values indicate prediction exceeds observation in the derived scale. |
| Pearson | Product-moment correlation of prediction and observation on the eligible endpoint scale | At least three eligible finite pairs with non-constant inputs. |
| Spearman | Pearson correlation of average ranks, ties averaged | At least three eligible finite pairs with non-constant ranked inputs. |

For ranking, the registered score direction is required. `LowerIsBetter` is sign-reversed before correlation; unknown score type or direction is ineligible. No scores are imputed, and predictions are not treated as measurements. The denominator for pair metrics is the eligible pair count. Non-finite results remain unavailable rather than emitting `NaN`/infinity or a zero-shaped success.

## Outcome coverage and binary classification

Outcome coverage groups by canonical compound identity and preserves source-level records. The report includes nomination-record count, observed distinct nomination compound count, measured/evaluable/hit distinct compound counts and explicit rate numerators/denominators.

- A nomination cohort denominator is available only in the nomination-to-experiment workflow when the frozen plan JSON explicitly sets `"nominationCohortComplete": true` and every nomination has a compound identity. Missing identity makes the denominator unavailable; it does not reduce the cohort silently.
- A usable threshold must be a positive finite concentration and use a supported concentration unit, with a directional plan qualifier (`<`, `<=`, `>` or `>=`). No default threshold is supplied.
- A measured replicate is not averaged or selected. More than one eligible measurement for a compound makes that compound's outcome unavailable until a replicate policy is scientifically approved and implemented.
- Censored measurements are converted to a proven hit/non-hit only when the entire bound lies on one side of the threshold. If the bound crosses or touches an uncertain boundary, classification is unavailable.
- A missing, pending, failed, inconclusive, unavailable, unresolved or incompatible result is never an inactive label.
- Prediction-to-experiment runs can report TP, FP, TN, FN, accuracy, precision, recall and specificity only when there is one prediction and one measured observation per compound and both binary labels are provable. These are threshold-policy results, not generalized model quality.

`TestedPerNomination` and `EvaluablePerNomination` use distinct compounds over the complete nomination-compound denominator. `HitsPerEvaluableCompound` uses hit compounds over evaluable compounds and does not imply a complete cohort. `HitsPerNomination` requires a complete, identity-resolved cohort. Empty denominators and missing prerequisites are N/A with reason codes.

## Baseline comparison

The endpoint reports candidate-minus-baseline values only if both runs reference the same frozen plan row/version, classification, workflow, program and cycle, and the frozen plan carries a nonblank `baselineBudgetKey`. Each metric additionally requires identical exact eligible population keys and available values. Otherwise metric values and differences are null with a reason; an undefined metric (for example a constant-prediction correlation) reports its own reason before any population check (D-040). The budget key is a required comparability declaration, not proof of equal compute, data quality, or experimental conditions. Baseline comparison is descriptive and does not support a causal, ROI, or prospective-validity claim.

## Evidence manifest

The JSON manifest links the evaluation and reconciliation run IDs/hashes, exact plan version, classification, engine/rule versions, and every stored input's role, record ID, inclusion decision, exclusion reason, and associated reconciliation-result IDs. When persisted source references exist, it includes import-batch ID, file name, SHA-256, file size, sheet, source row and column. It does not include raw rows, local file paths, or a copy of the source file. Missing provenance fields remain absent/null.

## Local API

All routes are loopback-only:

| Method and route | Behavior |
|---|---|
| `POST /api/evaluations/preview` | Read-only deterministic report. |
| `POST /api/evaluations/run` | Persist immutable evaluation run; returns 201. |
| `GET /api/evaluations/runs` | Bounded list, optionally filtered by program, cycle, plan and classification. |
| `GET /api/evaluations/runs/{runId}` | Run metadata and frozen-plan/reconciliation references. |
| `GET /api/evaluations/runs/{runId}/metrics` | Persisted report. |
| `GET /api/evaluations/runs/{runId}/evidence` | Download evidence manifest JSON. |
| `GET /api/evaluations/runs/{runId}/baseline?baselineRunId={id}` | Strictly gated baseline comparison. |

Request samples are in [Evaluation.http](../src/MoleculeBridge.Web/Evaluation.http). Evaluation run records are local SQLite evidence protections, not tamper-proof storage or regulatory compliance.

## Limitations and unresolved review

- The synthetic plan threshold and cohort-completeness declaration are demonstration policy only, not a scientific recommendation.
- No historical CACHE performance result is available: the source remains raw-only; published rankings are not individual predictions and cannot populate prediction metrics.
- No prospective test set, externally validated threshold, or approved replicate policy is provided.
- The local Delaney ESOL workflow uses a deterministic identity-grouped holdout, training-only preprocessing, a training-mean baseline, and a KNN model selected by validation MAE. No source file was supplied, so its schema/license and any real-data metric remain unverified/unavailable. Published ESOL predictions are not used in training or evaluation.
- ESOL log-solubility is not potency and must not be pooled with CACHE or synthetic observations.
- Scientific review is required for assay/protocol equivalence, endpoint semantics, threshold choice, censoring, replicate policy and any interpretation of results.
- Historical replay is retrospective, not prospective validation. Evaluation results are not clinical, therapeutic or ROI claims.
