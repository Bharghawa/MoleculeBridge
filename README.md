# MoleculeBridge

Independent, locally runnable proof of concept for preserving molecular research evidence and evaluating prediction-to-experiment workflows. This is not a Gilead or Genesis system, and no internal systems, confidential data, or proprietary models are used.

## Development status

Phases 1-6 are complete: environment/source inspection, domain/persistence/fixtures, ingestion, scientific validation, reconciliation and evaluation. Phase 7 provides a dependency-free local C# ESOL modeling workflow, but its real source remains unavailable/unverified. Phase 8 is complete for the isolated synthetic POC: all six Blazor pages and the import-to-evidence-export workflow were browser-verified. Phase 9A (synthetic fallback), 9B (model comparison) and 9C (targeted UI improvements) are complete: TrainingMean and KNN are actually executed on a 160-row deterministic synthetic dataset and compared on one frozen held-out population. Phase 9D documentation and leadership handover are complete. Current verification: **133 tests passed, 0 failed/skipped; build: 0 warnings/errors**. **Real ESOL execution, real-world molecular model evaluation and direct Genesis integration remain unverified or outside scope**; CACHE remains raw-only and no real-data performance is reported. See [docs/Progress.md](docs/Progress.md) for actual verification and blockers, [docs/ExecutiveSummary.md](docs/ExecutiveSummary.md) for the leadership summary, [docs/LeadershipArchitecture.md](docs/LeadershipArchitecture.md) for the architecture, [docs/LeadershipPresentation.md](docs/LeadershipPresentation.md) for the eight-slide outline, [docs/LeadershipDemoScript.md](docs/LeadershipDemoScript.md) for the demo, [docs/TechnicalHandover.md](docs/TechnicalHandover.md) for handover details, [docs/StakeholderDiscussion.md](docs/StakeholderDiscussion.md) for discussion questions, and [docs/EvidenceInventory.md](docs/EvidenceInventory.md) for verified artifacts.

## Requirements

- Windows, VS Code, Git, and .NET 10 SDK.
- No paid APIs, cloud services, GPU, private credentials, or proprietary molecular model access.

The repository pins the .NET SDK baseline in `global.json` and allows newer .NET 10 feature bands.
`NuGet.Config` (repository root and test project) clears machine-level package sources and permits restores only from public nuget.org.

CLI validation used SDK 10.0.203. The supplied C# Dev Kit diagnostic requires SDK 10.0.400+; that editor prerequisite is not fixed by a successful CLI build. Shared-machine SDKs/extensions were not changed. Install/select an approved compatible SDK before changing the repository pin.

## Local development

```powershell
dotnet --info
dotnet restore
dotnet tool restore          # installs the local dotnet-ef tool
dotnet build
dotnet test
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project src\MoleculeBridge.Web --urls http://localhost:5225
```

The application is intended to bind to localhost only. Downloaded source data and local application state are excluded from Git; do not commit raw research files or database files.

### Browser workspace

| Page | Route | Verified functionality |
|---|---|---|
| Dashboard | `/` | Persisted mode-specific KPIs, latest TrainingMean vs. KNN comparison (MAE/RMSE, coverage, largest error), plain-language baseline explanations and the Synthetic Guided Demo. |
| Data Workspace | `/workspace` | Evidence search/type filtering, pagination, source/import history, raw rows/checksums, CSV/JSON preview/commit and duplicate blocking. |
| Model Registry | `/models` | Persisted versions, missing metadata, separate synthetic TrainingMean/KNN execution; unverified ESOL execution remains disabled. |
| Reconciliation Center | `/reconciliation` | Program/cycle/batch/plan selection with an explicit eligible demo cohort, record selection, preview, immutable run, matched/unmatched/excluded details and compact history. |
| Validation & Exceptions | `/validation` | Preview/run, history, severity/outcome/rule filters, full evidence IDs, finding details and 13-rule catalog. |
| Performance & Evidence | `/evaluation` | Side-by-side model comparison, shared-scale MAE/RMSE bars, shared-axis scatter, largest discrepancies, exclusions, preview/run, gated baseline comparison and JSON evidence download. |

All six routes returned HTTP 200. The final browser audit found no fresh console errors, failed requests, unhandled-error banner or document overflow at 1440x1000 and 390x844. Six full-page screenshots and the actual downloaded evidence JSON accompany the Phase 8 verification report.

The selected data mode, program and discovery cycle are kept per browser session (Blazor circuit) across sidebar navigation; a full page reload starts a new session. Display names strip duplicated `[SYNTHETIC]` prefixes; persisted evidence text is unchanged.

### Synthetic Guided Demo (Phase 9)

Run against an isolated database so the original local database is not touched:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ConnectionStrings__MoleculeBridge = "Data Source=App_Data/moleculebridge-phase9-demo.db"
$env:Database__ApplyMigrationsOnStartup = "true"
$env:Database__SeedSyntheticDemo = "true"
$env:Database__SeedSyntheticPropertyDemo = "true"
dotnet run --project src\MoleculeBridge.Web --urls http://localhost:5225
```

Open the Dashboard and follow **Synthetic Guided Demo**:

1. Data mode Synthetic is selected.
2. Model Center → **Synthetic demonstration models** → execute TrainingMean and KNN.
3. Data Workspace → inspect the 48 generated predictions and their raw source rows.
4. Validation → preview, then persist findings for the demo program.
5. Reconciliation → the "eligible demo cohort" is preselected; preview and persist.
6. Performance & Evidence → compare the models.
7. Download each model's JSON evidence.

The dataset (`synthetic-molecular-property-generator/1`, seed 20260901, SHA-256 `f973072cc415…`) has 160 generated `SYN-MOL-###` compounds:
- 109 training, 23 validation and 24 held-out test rows.
- 4 excluded rows with no measurement; these are not treated as inactive.

Models are trained only on training rows. K is chosen from {3, 5, 7} by validation MAE (selected K=3), and predictions are made only for the 24 test rows. Held-out measurements are imported after predictions are recorded.

Actual, independently recomputed results on the identical 24-pair population (log10(mol/L)):

| Metric | TrainingMean (baseline) | KNN k=3 (candidate) | Difference (KNN − baseline) |
|---|---|---|---|
| MAE | 0.948 | 0.411 | −0.537 |
| RMSE | 1.172 | 0.532 | −0.640 |
| Mean signed error | −0.020 | +0.008 | +0.028 |
| Pearson | N/A (constant predictions) | 0.894 | N/A |
| Spearman | N/A (constant predictions) | 0.891 | N/A |
| Coverage | 24/24 | 24/24 | identical population |

**These are synthetic-data software-demonstration results, not validated molecular model performance.** KNN was not forced to win; the values are reported as calculated.

### Synthetic end-to-end demonstration (Phase 8 golden fixture)

Use the Development database and existing fixture; no API calls or database editing are required:

1. In Data Workspace's Import wizard, select the synthetic experimental adapter and upload [synthetic-property-observations.json](samples/imports/synthetic-property-observations.json). Preview and confirm its six rows. If already imported, duplicate preview correctly disables commit; use the existing batch.
2. In Validation, select Synthetic mode and that source import, preview, then persist. The verified import-only run returned six Passed findings, no warnings/blocks. This is not approval of every possible prediction/result pairing.
3. In Reconciliation, select `[SYNTHETIC] Log-solubility workflow demonstration`, cycle `SYNTHETIC-LOGSOL-1`, original `[SYNTHETIC] TrainingMean held-out examples` prediction batch, the uploaded observation batch, and frozen `SYN-LOGSOL-GOLDEN` plan v1. Select all records, preview, then persist.
4. In Performance & Evidence, select that reconciliation snapshot and its exact plan. Preview, persist, inspect, then click **Download evidence manifest (JSON)**.

The six actual input pairs are prediction `-1.0` and observation `-1.25`, in `log10(mol/L)`. Independently recomputed **MAE = 0.25, RMSE = 0.25, signed mean error = +0.25**, each n=6. Exact-pair coverage is **6/6 reconciliation candidate records (100%)**, not nomination coverage. Pearson/Spearman are N/A: ranking n=0 because score direction is unknown; the constant arrays would also make correlation undefined. Baseline comparison is N/A, `BASELINE_BUDGET_NOT_RECORDED`; the frozen plan has no baseline budget key.

[synthetic-property-predictions.csv](samples/imports/synthetic-property-predictions.csv) independently exercises prediction upload and duplicate blocking. **Do not use its newly recorded predictions against the 2025 outcomes to force an eligible evaluation.** V11 correctly excludes all six pairs because current recording time is after outcome availability. Use the preserved pre-outcome fixture prediction batch instead; timestamps, reviews and validation rules are not changed.

These are fixed, clearly synthetic software-test values, not a newly fitted TrainingMean/KNN model or real scientific performance. The actual JSON download contained 18 input references (six predictions, six observations, six reconciliation results), including 12 raw-source/file-checksum references and explicit `Synthetic` classification.

Known limits: real ESOL execution awaits source verification. Import history is limited to the latest 100 across modes, raw inspection to 50 rows, findings to 100 after filters, and reconciliation/run histories are bounded. Evidence browsing itself is paginated. No unresolved functional defect was found in the exercised workflows; scientific exceptions in other fixture cohorts remain visible.

The six-pair golden fixture is retained as a software-correctness test. Phase 9C fixed the doubled `[SYNTHETIC]` display prefix (display only). Reconciliation now defaults to the eligible molecular-property demo cohort. When the golden program is selected, it warns that its reimported batch may be V11-blocked by design.

Phase 9D documentation and technical handover are complete. Real ESOL source/provenance, real-world model validation and editor prerequisites remain unresolved.

### Local import API

The Development host exposes OpenAPI at `/openapi/v1.json` and loopback-only import routes:

- `POST /api/imports/preview` with multipart `adapterId` and `file`.
- `POST /api/imports/commit` with multipart `adapterId`, `expectedSha256` (from preview), and `file`.
- `GET /api/imports?take=50`, `GET /api/imports/{importBatchId}`, and `GET /api/imports/{importBatchId}/findings`.

Request examples are in [`src/MoleculeBridge.Web/Imports.http`](src/MoleculeBridge.Web/Imports.http). Clearly synthetic examples are in [`samples/imports/`](samples/imports/). The upload is bounded by the `Imports:MaximumFileSizeBytes` setting and originals are retained under ignored `src/MoleculeBridge.Web/App_Data/import-evidence/`. Preview is read-only. Recommitting the same dataset/file hash/mapping version/import kind is rejected.

`cache1-raw` accepts the inspected `all_data_with_structures.csv` and `Round1_hits_advanced_to_Round2.csv` files only. It stores raw historical rows and unresolved-mapping findings; it does not create historical predictions, nominations or experimental outcomes. The CACHE mappings and source limitations remain documented in [`docs/SourceMapping.md`](docs/SourceMapping.md).

### Local scientific validation API

- `GET /api/validation/rules`: 13 versioned deterministic checks.
- `POST /api/validation/preview`: read-only validation.
- `POST /api/validation/run`: persist a distinct immutable run/findings (201).
- `GET /api/validation/runs/{runId}`: run metadata, counts and input hash.
- `GET /api/validation/findings` and `/api/validation/findings/{findingId}`: traceable findings with program, batch, run, rule, severity, outcome and classification filters.

Requests declare `dataClassification` (`Synthetic` or `PublicHistorical`) and select a persisted `researchProgramId` and/or `importBatchId`; an exact `evaluationPlanId` is optional. [Validation.http](src/MoleculeBridge.Web/Validation.http) contains requests and error examples; replace the placeholder IDs and base URL with your local persisted scope.

Preview returns at most 200 findings with exact counts and a truncation flag; run preserves all findings. A pass is an engineering check, not scientific approval. Current free-text assay policies leave full protocol compatibility review-required.

### Local scientific reconciliation API

- `POST /api/reconciliation/preview`: read-only, paginated deterministic candidate associations.
- `POST /api/reconciliation/run`: persist an immutable run, linked validation run/findings, input snapshot and candidate results (201).
- `GET /api/reconciliation/runs` and `/api/reconciliation/runs/{runId}`: bounded run listing and detail.
- `GET /api/reconciliation/runs/{runId}/results` and `/api/reconciliation/results/{resultId}`: paginated result query and result detail.

Requests select one frozen evaluation-plan version, one program/cycle/classification, an explicit prediction batch or nomination cohort, an experimental batch or explicit result IDs, and a revision policy. Identity matching is limited to identical canonical compound IDs or shared, reviewed source-dataset-scoped identifiers. Multiple candidate records stay separate and require review; unmatched, excluded, pending, failed and unavailable evidence is not treated as an inactive result. A nomination never produces a numerical prediction. See [Reconciliation.http](src/MoleculeBridge.Web/Reconciliation.http), [docs/ReconciliationEngine.md](docs/ReconciliationEngine.md), and [docs/HistoricalEvaluationFeasibility.md](docs/HistoricalEvaluationFeasibility.md).

Reconciliation supports explicit eligibility statuses and derived concentration-scale comparisons only; it does not calculate performance metrics or establish prospective validity. Public historical CACHE records remain raw-only until a source-grounded adapter is reviewed and implemented. Historical replay is not prospective validation.

### Local scientific evaluation API

- `POST /api/evaluations/preview`: calculate deterministic metrics without persisting an evaluation run.
- `POST /api/evaluations/run`: persist an immutable evaluation run and its exact included/excluded input references (201).
- `GET /api/evaluations/runs`: bounded run list with optional program, cycle, plan-version and classification filters.
- `GET /api/evaluations/runs/{runId}` and `/metrics`: retrieve run metadata and its immutable report.
- `GET /api/evaluations/runs/{runId}/evidence`: download a JSON evidence manifest with hashes and available source row references.
- `GET /api/evaluations/runs/{runId}/baseline?baselineRunId=...`: strictly gated, descriptive baseline comparison.

Evaluation reads only one persisted reconciliation run and its exact frozen plan; it never rematches or rewrites evidence. Metrics with missing/incompatible inputs or denominators are N/A with explicit reasons. See [Evaluation.http](src/MoleculeBridge.Web/Evaluation.http) for request examples.

Metric output is not prospective validation or an ROI claim. CACHE remains raw-only; do not combine its public historical data with synthetic fixtures.

### Local Delaney ESOL workflow

- `POST /api/molecular-properties/run` accepts multipart `file` (a user-supplied CSV) and `evaluationPlanId` (a frozen `LogSolubility` plan); optional `randomSeed` defaults to 42.
- The workflow fits the training-mean and KNN models in C#, selects K from validation MAE, and submits only held-out test predictions to the existing evaluation pipeline.
- The response includes source/prediction import IDs, partition counts, reproducibility fingerprints and metrics with denominators/unavailable reasons.
- Published ESOL predictions are preserved but not used for training or evaluation. Solubility is not potency; no CACHE records are included.
- No source file was supplied or downloaded for this work. Verify the exact file schema, version, license and attribution before running it or claiming real-data results.

Earlier synthetic validation-fixture verification: 63 findings = 15 Passed, 1 Warning, 4 Blocked, 31 ReviewRequired and 12 NotApplicable. Counts are findings, **not compounds or performance**. Earlier isolated CACHE verification preserved 6,040 mapping-review findings with no canonical additions; these historical imports are not loaded into the Phase 8 demo database. Current automated verification: 122 passed, 0 failed/skipped; build: 0 warnings/errors. The ESOL workflow has not been run on a real file.

### Database

- Development configuration selects ignored `src\MoleculeBridge.Web\App_Data\moleculebridge-phase8-demo.db`, isolated from the original local database.
- Base configuration references `src\MoleculeBridge.Web\App_Data\moleculebridge.db`. The original file was preserved at nine migrations with an unchanged SHA-256; do not repoint the demo or upgrade/reset the original without approval.
- In the Development environment, migrations are applied on startup (`Database:ApplyMigrationsOnStartup`).
- Base seed defaults are `false`; Development enables both `Database:SeedSyntheticDemo` and `Database:SeedSyntheticPropertyDemo`. Seeding is idempotent and clearly synthetic.
- Manual migration commands:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development" # selects the isolated demo configuration
dotnet ef database update --project src\MoleculeBridge.Infrastructure --startup-project src\MoleculeBridge.Web
dotnet ef migrations add <Name> --project src\MoleculeBridge.Infrastructure --startup-project src\MoleculeBridge.Web --output-dir Persistence\Migrations
```

- The demo has twelve applied migrations, 24 domain tables and 26 protection triggers; no pending model changes. Both demo and original passed integrity/foreign-key checks. No migration was added in Phase 8. Details are recorded in [docs/Progress.md](docs/Progress.md).
- Do not delete `App_Data` to reset a database: it also holds source evidence. Preserve evidence and back up the exact database before any approved reset.

Evidence tables are append-only and corrections create revisions. This protects against accidental overwrites; it is **not** tamper-proof storage and does not constitute regulatory compliance.

## Data integrity and scientific limitations

- CACHE Challenge #1 is public historical evidence, licensed CC BY 4.0. Its source files and observed headers are documented in [docs/SourceMapping.md](docs/SourceMapping.md).
- Public historical data and synthetic demonstrations must remain separate.
- The CACHE files contain experimental and expert-ranking evidence; they do not contain individual predictions from Genesis Ruby or another model. Do not infer model scores or timestamps.
- Historical replay is not prospective validation. Missing results are not inactive outcomes, and incompatible assays/endpoints must not be directly compared.
- Verify the applicable source license and attribution before redistributing any dataset or report.
