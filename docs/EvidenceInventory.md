# Phase 9 Demonstration Evidence Inventory

## Scope

The following items are the verified Phase 9 artifacts. Application screenshots and evidence JSON exports remain in the existing Copilot session evidence directory. They should not be copied into source control.

## Application screenshots

| Evidence | Artifact | Verified content |
|---|---|---|
| Dashboard | `phase9-dashboard.png` | Synthetic latest-model summary, MAE/RMSE, 24/24 coverage and guided workflow context |
| Data Workspace | `phase9-workspace.png` | Synthetic persisted evidence and generated experimental/prediction records |
| Model Registry | `phase9-models.png` | Training Mean/KNN registration and synthetic execution path; ESOL remains disabled |
| Validation & Exceptions | `phase9-validation.png` | Demo cohort, validation controls and persisted findings |
| Reconciliation | `phase9-reconciliation.png` | Eligible demo cohort, frozen plan and 24-pair reconciliation history |
| Performance & Evidence | `phase9-evaluation.png` | Side-by-side metrics, scatter and discrepancy presentation |

## Exported evidence

| Evidence | Artifact | Verified content |
|---|---|---|
| Training Mean | `phase9-evidence-B82C45D1.json` | Synthetic evaluation run, plan/reconciliation hashes and exact 24-pair inputs |
| KNN | `phase9-evidence-42D73915.json` | Synthetic evaluation run, plan/reconciliation hashes and exact 24-pair inputs |

The exports contain 72 input references for the KNN run: 24 ExperimentalResult, 24 Prediction and 24 ReconciliationResult entries. Source references include file names, 5476/54980-byte file sizes, source SHA-256 values and row numbers.

## Verification artifacts

| Artifact | Result |
|---|---|
| `dotnet build -v q -nologo` | 0 warnings, 0 errors |
| `dotnet test --no-build` | 133 passed, 0 failed, 0 skipped |
| SQLite integrity check | `ok` |
| SQLite foreign-key check | No violations |
| Demo database migration count | 12 applied migrations |
| Demo database predictions | 65 rows, all classified Synthetic |
| Original database SHA-256 | `A8A5329BDD705211DED58AC13A181A4E5D9373382C201E9FAA52420F0A841F5E` |

## Synthetic metrics inventory

| Metric | Training Mean | KNN |
|---|---:|---:|
| MAE | 0.948445 | 0.411361 |
| RMSE | 1.171697 | 0.532027 |
| Mean signed error | -0.020030 | +0.007639 |
| Pearson | N/A, constant predictions | 0.894455 |
| Spearman | N/A, constant predictions | 0.890969 |
| Eligible coverage | 24/24 | 24/24 |

These values are synthetic software-demonstration results, not real scientific model performance.

## Storage rules

Keep the session evidence and local databases outside source control. Do not copy private session paths, corporate browser state, credentials or unrelated screenshots into presentation content. The repository documentation describes the artifacts without embedding databases or downloaded datasets.
