# MoleculeBridge — Development Specification
**Version 1.0 | 3 December 2026 | Independent research-informatics proof of concept**

## 1. Mission, scope and decision gate
Build a locally runnable, vendor-neutral scientific evidence reconciliation and evaluation service. Preserve original external computational predictions or nominations, link them to experimental observations, identify incompatible evidence, and generate reproducible performance reports. The UI demonstrates reusable engineering components, not a replacement for GEMS, ELN/LIMS, compound registries or enterprise data platforms.

The public evidence supports a general industry need, not an established unmet requirement at Gilead. Do not claim Gilead has a data defect or that Genesis lacks a feature. Do not use Gilead branding, internal data, internal code, credentials or systems. Obtain applicable employer/client approval for development and sharing. No clinical recommendations, therapeutic design, autonomous scientific approval, or production/GxP validation claims.

Phase 0 decision: use one historical CACHE dataset and a separate synthetic end-to-end scenario. If this cannot be mapped faithfully, document the gap and stop expanding scope. Before a larger build, confirm that a Research Informatics stakeholder actually needs the workflow and that existing platforms do not already provide it.

## 2. Stack and prerequisites
- Windows 10/11 or other supported development OS; VS Code, Git, existing GitHub Copilot access; C# Dev Kit where licensing permits.
- .NET 10 SDK (latest approved 10.0 servicing release), C#, ASP.NET Core Blazor Web App with Interactive Server rendering and Minimal API endpoints in the same host. No separate React or Node project.
- EF Core 10 SQLite; IDbContextFactory for server-side Blazor; migrations; foreign keys and unique indexes. Use SQLite for demo only.
- Bootstrap, QuickGrid, locally vendored Chart.js (pin version, record license); accessible tables and charts. No mandatory CDN.
- CsvHelper, ClosedXML for selected .xlsx files, System.Text.Json, built-in SHA256 and logging. Use Math.NET Numerics only if needed for statistical functions. Pin compatible stable package versions after checking NuGet and build.
- xUnit, ASP.NET Core test host if required. Python 3 with venv and `datasets`/`pyarrow` only for optional Genesis sample preparation; no Python runtime service in V1.
- No LLM calls, GPU, cloud, MCP, agent SDK, Docker or API keys needed. Copilot is a development assistant, not the application's runtime model.
- Local storage: `App_Data/` for SQLite, original uploaded artifacts and report bundles. Git-ignore database, secrets, downloads and generated reports. Bind app to localhost. Use an approved development environment; no external transfers or telemetry of research records.

### Initial PowerShell setup (run in an empty approved folder)
```powershell
dotnet --info
git --version
# If SDK 10 is missing, install from the official Microsoft download page.
dotnet new sln -n MoleculeBridge --format sln
dotnet new blazor -n MoleculeBridge.Web -o src/MoleculeBridge.Web -f net10.0 --interactivity Server --all-interactive
dotnet new classlib -n MoleculeBridge.Core -o src/MoleculeBridge.Core -f net10.0
dotnet new classlib -n MoleculeBridge.Infrastructure -o src/MoleculeBridge.Infrastructure -f net10.0
dotnet new xunit -n MoleculeBridge.Tests -o tests/MoleculeBridge.Tests -f net10.0
dotnet sln add src/MoleculeBridge.Web src/MoleculeBridge.Core src/MoleculeBridge.Infrastructure tests/MoleculeBridge.Tests
dotnet add src/MoleculeBridge.Web reference src/MoleculeBridge.Core src/MoleculeBridge.Infrastructure
dotnet add src/MoleculeBridge.Infrastructure reference src/MoleculeBridge.Core
dotnet add tests/MoleculeBridge.Tests reference src/MoleculeBridge.Core src/MoleculeBridge.Infrastructure
dotnet new gitignore
git init
dotnet restore
dotnet build
dotnet test
```
Copilot: inspect installed SDK and template options before executing; do not overwrite an existing repository. Add compatible EF Core SQLite/Design 10.x, CsvHelper and (when needed) ClosedXML, OpenAPI and test packages using explicit resolved versions. Set up local `dotnet-ef` tool manifest matching EF Core. After implementing DbContext, run `dotnet ef migrations add InitialCreate --project src/MoleculeBridge.Infrastructure --startup-project src/MoleculeBridge.Web`, followed by database update with same project options. Run `dotnet run --project src/MoleculeBridge.Web` and use its printed localhost URL. Record exact commands and versions in README; don't claim a command ran successfully unless it did.

### Repository layout
```text
MoleculeBridge/
  .github/copilot-instructions.md
  docs/DevelopmentSpecification.md
  docs/Architecture.md
  docs/DataDictionary.md
  docs/SourceMapping.md
  docs/EvaluationProtocol.md
  docs/ValidationRules.md
  docs/AcceptanceTests.md
  docs/Decisions.md
  docs/DemoScript.md
  docs/Progress.md
  src/MoleculeBridge.Core/          # entities, enums, DTO contracts, rules, metrics
  src/MoleculeBridge.Infrastructure/ # EF, file stores, CSV adapters, import services
  src/MoleculeBridge.Web/           # Blazor pages, endpoints, composition root
  tests/MoleculeBridge.Tests/       # unit + integration tests with SQLite temp DB
  data/raw/                         # ignored; unmodified public files
  data/synthetic/                   # generated fixtures only; clearly marked
  data/manifests/                   # source attribution and checksums
  scripts/                          # optional extraction/fixture scripts
  App_Data/                         # ignored local state
  README.md
```
Core must not depend on Web or EF. Keep rule and metric functions independently testable. Avoid microservices or a generic agent platform.

## 3. Scientific data: verified sources and exact acquisition plan
### D1 — CACHE Challenge #1 (primary public evidence)
Source: https://zenodo.org/records/13820554 (version 2; DOI 10.5281/zenodo.13820554; CC BY 4.0). Paper: https://doi.org/10.1021/acs.jcim.4c01267. Methodology: https://cache-challenge.org/results-cache-challenge-1.
The challenge concerns the WDR domain of LRRK2; computational nominations in two rounds, SPR binding measurements, additional assays and expert review. Public files include:
- `all_data_with_structures.csv` (3.2 MB; published MD5 `98a0c4ff3360acea5ac940762764dc6a`) — initial import.
- `all_data_with_structures_vs2.xlsx` — inspect for supplementary metadata and worksheet headings.
- `Round1_hits_advanced_to_Round2.csv` — published progression labels; do not equate advancement with confirmed activity.
- `ranking_of_the_computational_methods_vs2.xlsx` — published method-level expert scores; display separately from computed metrics.
- `understanding_SPR_data.docx`, `understanding_DLS_data.docx` — domain context for mappings.
Manual download from the verified Zenodo file listing into `data/raw/cache1/`; optional direct download only after verifying file URL. Compute SHA256 and verify MD5. Record version, DOI, file name, license, retrieval UTC, hash, row count, header list, null counts and source attribution. Do not commit full raw data unnecessarily.

**Important blocker:** the source listing is verified, but exact CSV headers/row contents were not retrieved during specification research. The implementation agent MUST inspect actual files and produce `docs/SourceMapping.md` before writing the adapter. Never invent a source column. Inspect XLSX sheets as well. Determine source grain: compound, nomination, participant, round, assay, replicate, or mixed. Store original row number and raw values. Source row counts are not compound counts. Compound nomination counts can be reported only if the complete nomination population is available; otherwise label as observed dataset coverage. Preserve actual participant IDs, rounds, compound identifiers, endpoint and flags only when documented. Where absent, mark unknown. Do not infer a model name/version, raw prediction scores or historical prediction timestamp from experimental results. Published aggregate method scores are not individual predictions. Never backfill historical timestamps with ingestion time.

Use official published hit/outcome annotations when available. SPR binding, orthogonal confirmation, aggregation/solubility and counterscreening have different meanings. Round 2 advancement is a separate outcome. No new therapeutic hit recommendations. Historical CACHE replay cannot prove prospective performance or Gilead/Genesis results.

### D2 — GenesisPotency-2026 (secondary, optional)
Docs: https://github.com/Genesis-Molecular-AI/genesis-potency-dataset ; dictionary: https://github.com/Genesis-Molecular-AI/genesis-potency-dataset/blob/master/DATA_DICTIONARY.md ; data: https://huggingface.co/datasets/genesisml/GenesisPotency ; report: https://arxiv.org/abs/2611.27015 ; CC BY-SA 4.0, upstream notices also apply. Pin release `v2026`, record manifest SHA and attribution, keep separately licensed data apart from application code. Do not assume the license grants access to Ruby model weights or GEMS APIs.
- Prefer small benchmark files for optional label ingestion: `data/GenesisPotency-2026/ranking_benchmark.parquet`, `data/GenesisPotency-2026/hitid_benchmark.parquet`, documented configuration `GenesisPotency-2026-benchmarks` and splits `ranking`/`hitid`.
- Training file `data/GenesisPotency-2026/data.parquet` has millions of rows; optional bounded sample only (e.g., 500–2000 records). Use streaming or column projection, never load entire data by default. Export sample as CSV/JSON with null values and types preserved.
- Verified training fields: `row_id`, `assay_context_id`, `smiles`, `target_accession`, `target_sequence`, `task`, `readout`, `category`, `label`, `label_relation`, `pX`, `pX_is_clipped`, `source_value`, `source_units`, `source_relation`, `measurement_link`, `retrieved_from`, `duplicate_of_row_id`, `corrected_by_agent`, `document_doi`, `document_pmid`. Dictionary documents more fields.
- Mapping: use `row_id` as source identity, `assay_context_id` as assay context, `readout` as training endpoint, original `source_*` as source observation, `target_accession` and sequence as available. `label` is transformed/clipped training label, not a molar value or a model prediction. `pX` may be clipped. `label_relation` is in negative-log sense; `source_relation` is in concentration sense. Preserve both. Flag `measurement_link=ambiguous`, duplicate links and corrections; `corrected_by_agent=none` does not establish verification. `synthetic_decoy` is not a measured inactive result. Corrected rows are not automatically invalid; preserve evidence of both values.
- Benchmark fields include `benchmark`, `benchmark_family`, `inchikey`, `source_compound_id`, `measurement_id`, `measurement_source`, `activity_definition`, `label_is_hit`, `label_basis`, `mae_eligible`, `note`, `target_in_training`, `pair_in_training`. Group by benchmark and endpoint, observe caveats; do not mix activity definitions. These are labels/observations, not individual Ruby outputs.
- No model predictions can be inferred from the training labels. Rows removed during curation are not released, so do not promise to detect all original incorrect target assignments using the released data.

### D3 — Synthetic provider and experiment files (required)
Deterministic fixture generated independently of public data (fixed random seed, artificial compound IDs, target IDs and timestamps). Separate `SYNTHETIC` program; all pages and exports must carry a clear banner. Create clean and corrupted variants. Never mix with historical public metrics. Example synthetic prediction CSV schema (our contract, not a source header):
```csv
prediction_id,program_key,cycle_key,provider,model_name,model_version,compound_id,target_id,assay_context,endpoint,score_type,predicted_value,unit,relation,predicted_at_utc,nomination_status
P001,DEMO,C1,DemoProvider,FixtureModel,1.0,C001,T001,SPR-A,Kd,Concentration,100,nM,=,2025-01-01T10:00:00Z,Nominated
```
Example experiment contract:
```csv
measurement_id,program_key,cycle_key,compound_id,target_id,assay_context,endpoint,value,unit,relation,assay_method,result_status,available_at_utc,source_reference
E001,DEMO,C1,C001,T001,SPR-A,Kd,0.1,uM,=,SPR,Measured,2025-01-02T10:00:00Z,synthetic-fixture:E001
```
Generate a complete nomination cohort and statuses for pending, unavailable, failed, measured, inconclusive. Add duplicate, wrong target, unit, endpoint, timing, qualifier, missing provenance and one-to-many cases. Make predictions before outcome import. A local simulated clock is not proof of real-world prospective predictions.

### D4 — Optional reference APIs, not V1 dependencies
UniProt https://www.uniprot.org/ (protein identity), ChEMBL https://www.ebi.ac.uk/chembl/ (bioactivity provenance), PubChem https://pubchem.ncbi.nlm.nih.gov/ (chemical identifiers). If added, cache responses, limit requests and preserve source version. No private calls. Exact structure reconciliation (stereochemistry, salt, tautomer) requires an approved chemical normalization method and review; V1 uses exact source IDs and explicit mapping, not naive string similarity.

## 4. Model strategy
- V1 supports `HistoricalNominationProvider` (actual documented nomination references; no fabricated numeric scores), `SyntheticPredictionProvider` (fixture files), and `FilePredictionProvider` (user-provided CSV/JSON with explicit origin and version). An interface such as `IPredictionImporter` returns validated DTOs, not generated predictions. `ModelRegistration` records source, version, score semantics and availability. Do not label fixture provider as Genesis.
- Future: `ExternalModelAdapter` only after an authorized documented API is available. No mock HTTP endpoint pretending to be GEMS. Ruby/Pearl/Sapphire are reference technologies, not executable dependencies.
- Optional Phase 3 only: a CPU baseline using RDKit descriptors/fingerprints and scikit-learn regression/classification on appropriately licensed, single-assay training data, if a domain reviewer agrees. Freeze train/test split before fitting, use scaffold or group split with duplicate isolation and fixed seed; report model configuration, actual held-out metrics and leakage caveats. Do not use CACHE test outcomes to train and evaluate the same model. No model needed for MVP; do not prioritize this until evaluation workflow is correct.

## 5. Architecture and workflow
`Source files -> Import preview & explicit mapping -> immutable source artifact + staging -> validated batches -> reconciliation -> review -> frozen evaluation -> report bundle`.
Evaluation is deterministic, local and vendor-neutral. Every derived record points to its original row and rule/version. Separate raw, normalized and adjudicated values; no silent changes. All pages use a common selected program/cycle, environment badge, breadcrumbs, loading/empty/error states and read-only source links. Navigation: Dashboard | Programs | Data & Import | Predictions | Experiments | Reconciliation | Exceptions | Evaluation | Reports | Settings. Use compact professional light theme, responsive desktop layout, neutral colors with status text/icons, accessible keyboard/table controls. Do not build decorative 3D views or chatbot.

## 6. Page-by-page implementation requirements
### P01 Dashboard `/`
Purpose: show evidence readiness, not marketing ROI. Program/cycle selector, source mode (`Public historical` or `Synthetic demo`), as-of time. Cards: documented nominations, tested, evaluable, unresolved, flagged; unknown counts show N/A, never zero by default. Funnel with explicit denominator and grain, stacked status counts, round comparison only if comparable, recent imports, top exception categories, latest evaluation report. Click a card to open filtered detail. No hardcoded metrics or invented time trend. Empty state links to Programs and Import. Acceptance: all displayed metrics derive from persisted dataset and match report.

### P02 Programs `/programs` and `/programs/{id}`
List program ID/name, target/construct, source mode, cycles and plan status; create/edit draft, archive, view plan history. Configure source IDs, cohort grain, allowed assay contexts/endpoints, outcome definition, threshold/unit if applicable, replicate policy, score type, baseline eligibility, evaluation exclusions, plan version and limitations. Freeze plan with UTC recording; subsequent edits create a new version. Historical plans remain explicitly retrospective. Synthetic and public modes cannot be combined. Acceptance: locked plan remains intact; edits produce version 2; missing scientific context is marked unknown.

### P03 Data Sources & Import `/imports`
Tabs Source Catalog, Import Wizard, Batch History. Select public CACHE, optional Genesis sample, or synthetic contract; pick program, cycle and dataset type. Wizard: upload -> detect actual header and preview -> explicit column mapping -> validation preview -> commit. Show original file name, size, checksum, source DOI/license, row count, parsed/rejected/missing fields, header errors, row-level messages. Save mapping template with version. Reject oversized or unsupported files; do not execute Excel macros/formulas. Reject malformed CSV, duplicate headers and missing mandatory mapped fields with actionable error. Commit transaction for valid rows plus quarantine manifest; preserve original artifact. Repeat upload with same source/program/hash/mapping version is idempotent. New mapping uses new revision; no overwrite. Acceptance: download rejected rows/errors, import provenance, no duplicate committed records.

### P04 Prediction Registry `/predictions`
Grid: prediction/nomination ID, participant/provider, model and version (unknown allowed for historical), cycle, compound, target, score type, score/unit, original predicted timestamp, imported timestamp, status and evidence. Search/filter by provider, round, endpoint, score type, date and source mode. Detail drawer shows raw row, source link/hash, snapshot history and links to reconciliation. Register from import, no edit/delete of original snapshot; corrections supersede with reason. Distinguish nominations, numeric concentrations, rank scores, probabilities and classifications. Acceptance: reimport stable, no historical score fabrication, previous snapshot remains viewable.

### P05 Experimental Results `/experiments`
Grid: measurement ID, compound/sample, target/construct, cycle, assay context/method, endpoint, raw value, original unit/relation, normalized value, outcome status, dates and provenance. Filters by assay, endpoint, round, status and flags. Detail shows replicate rows, source flags and original evidence. Import and review; missing measurement never becomes inactive. Preserve SPR percent-binding separately from Kd, DLS/ITC/NMR/DSF separately. Acceptance: raw and normalized evidence view, censored values preserved, unsuccessful tests represented explicitly if known.

### P06 Reconciliation Center `/reconciliation`
Actions: choose frozen prediction/experiment batch and plan, Preview Match, Run, inspect run history. Summary: matched, unmatched predictions, unmatched experiments, ambiguous, incompatible. Side-by-side comparison: compound, target, construct, assay, endpoint, unit, relation, prediction/experiment timestamps; highlight differences and rule IDs. Candidate matching uses source-scoped exact keys (program, cycle, registered compound mapping, target/construct and assay context). No forced matches by compound alone. One-to-many matches held unless an approved replicate policy resolves them. Persist run inputs and output; rerun same inputs yields identical results. Acceptance: unmatched/ambiguous records never silently disappear or enter numeric metrics.

### P07 Exceptions & Review `/exceptions`
Queue with severity (block/review/info), rule, record reference, status (open/resolved/excluded), source, review note. Filters and detail panel show expected vs observed values, exact rule, affected metrics and linked evidence. Actions: confirm exclusion, add reviewed identity mapping or corrected revision, record reason and rerun. No button to bypass incompatible endpoint, missing authorization, or fabricated evidence. Reviewer label is local demo identity, not authenticated signature. Record append-only events at application level. Acceptance: every resolution is traceable; original values unchanged; unresolved records excluded per plan.

### P08 Performance Evaluation `/evaluation`
Select plan version, source mode, reconciliation run, model/provider, target, assay context and cycle. Freeze evaluation input; display cohort counts, measurement coverage and exclusions. Historical mode: counts, documented outcome/advancement rates, published method-level scores separately, eligible scientific comparisons only. Numeric mode: MAE/RMSE on compatible exact calibrated measurements; Spearman for ordered scores when sufficient distinct pairs. Rank mode: top-k hit rate only for valid ranked and observed subset, disclose missing outcomes. Classification mode optional: confusion matrix/precision/recall only with defined binary labels and predictions. Baseline comparison disabled unless same cohort definition, assay, budget and plan apply; display reasons for unavailable metrics. Show tables with counts, chart with underlying values, methodology tooltip and report download. All figures cite source and plan. No causal improvement or clinical claims. Acceptance: deterministic metrics match hand-calculated fixtures; denominators visible; zero or insufficient samples render N/A.

### P09 Evidence Reports `/reports` and `/reports/{id}`
List report ID, source mode, evaluation plan/version, reconciliation run, generated time, eligible/excluded counts and hash. Preview executive summary, metrics, denominator, source manifest, validation findings, exclusions, limitations, review history. Export human-readable HTML and ZIP containing JSON/CSV data, inputs manifest and checksums; no PDF required. Include original sources by reference and permitted small fixtures only; observe licenses. Escape formula injection in spreadsheet-oriented CSV output, keep raw source separately. Re-run from frozen versions to reproduce values. Acceptance: report traces every included/excluded record; source hashes and metric configuration visible.

### P10 Model Registry & Settings `/settings`
Tabs Model Providers, Rule Catalog, Source Mapping Templates, Application Info. Register display name, version, origin, score direction/semantics, output endpoint/unit, available metadata and adapter type. Registry is metadata only; no live external model calls. View rule versions and safe configurable parameters; don't allow disabling fundamental compatibility guards. Display package/app version, data directory, source licenses and demo-only security disclaimer. No real credentials field. Acceptance: unknown model version is explicitly recorded, not inferred; model update never changes prior predictions.

## 7. Domain/database model (our canonical schema, not external schema)
Use GUID PKs or integer keys consistently; external IDs stored as strings. UTC DateTimeOffset serialized in ISO 8601; distinguish event time, availability time, import time. SQLite sorting/time comparisons use consistent representation. Values nullable, original strings retained. Enumerations persisted/documented. Key tables:
| Entity | Core fields / relationships |
|---|---|
| ResearchProgram | Id, Key, Name, SourceMode, TargetRef, ConstructRef, CreatedAt, Status |
| ResearchCycle | Id, ProgramId, SourceRoundKey, Name |
| EvaluationPlan | Id, ProgramId, Version, CohortDefinition, Endpoint, AssayContext, OutcomeDefinition, Threshold, Unit, ReplicatePolicy, BaselineRule, FrozenAt, PlanJson |
| SourceArtifact | Id, SourceType, URI, DOI, License, Version, Name, SHA256, Size, RetrievedAt, LocalPath |
| ImportBatch | Id, ProgramId, CycleId, ArtifactId, MappingVersion, Kind, Status, Counts, ImportedAt |
| SourceRow | Id, ImportBatchId, RowNumber, RawJson, ParseStatus |
| CompoundIdentity | Id, Namespace, ExternalId, StructureRef, MappingStatus |
| IdentityMapping | Id, SourceIdentityId, CanonicalIdentityId, EvidenceRef, ReviewState, Revision |
| ModelRegistration | Id, Provider, Name, VersionNullable, ScoreType, ScoreDirection, Endpoint, Origin |
| Nomination | Id, ProgramId, CycleId, SourceRowId, CompoundId, ParticipantRef, Status, SourceNominationId |
| PredictionSnapshot | Id, NominationId, ModelId, SourceRowId, TargetRef, ConstructRef, AssayContext, Endpoint, ScoreType, ValueNullable, Unit, Relation, PredictedAtNullable, RecordedAt, SupersedesId |
| ExperimentMeasurement | Id, CycleId, SourceRowId, CompoundId, SampleRef, TargetRef, ConstructRef, AssayContext, Method, Endpoint, RawValue, RawUnit, RawRelation, NormalizedMolarNullable, OutcomeStatus, AvailableAtNullable, ReplicateRef, SupersedesId |
| ReconciliationRun | Id, PlanId, PredictionBatchId, ExperimentBatchId, RuleSetVersion, InputHash, CreatedAt |
| MatchResult | Id, RunId, NominationIdNullable, PredictionIdNullable, MeasurementIdNullable, MatchState, Eligibility, Reason |
| ValidationFinding | Id, RunIdNullable, SourceRowIdNullable, MatchIdNullable, RuleCode, Severity, Message, Status |
| ReviewEvent | Id, FindingId, ActorLabel, Decision, Reason, Timestamp, EvidenceRef |
| EvaluationRun | Id, ReconciliationRunId, PlanId, InputHash, EngineVersion, MetricsJson, ExclusionsJson, CreatedAt |
| EvidenceReport | Id, EvaluationRunId, ManifestJson, Hash, CreatedAt |
Use indexes for program/cycle/source compound and rule state. Unique source row identity per artifact/mapping scope; unique import idempotency key. Keep source IDs separate across namespaces and assays. Do not impose global uniqueness on compound alone. Application append-only revisions are not tamper-proof regulatory records.

## 8. Deterministic reconciliation and validation catalog
| Code | Rule / handling |
|---|---|
| R01 | Missing source identity/required mapping -> quarantine or review |
| R02 | Duplicate file/row -> idempotent replay; retain repeat source reference as appropriate |
| R03 | Compound mapping conflict or unknown identity -> hold; no fuzzy auto-merge |
| R04 | Target mismatch -> block comparison; unknown target -> hold |
| R05 | Different construct/assay context -> hold or block per approved plan; unknown -> hold |
| R06 | Ki, Kd, IC50, binary and percent binding not interchangeable -> block numeric comparison |
| R07 | Compatible supported concentration units M, mM, uM/µM, nM, pM -> normalize to molar |
| R08 | Missing/unknown units, nonpositive or nonfinite value for log transform -> no normalization/metric |
| R09 | Censored relation <, >, <=, >= -> retain bound; no ordinary point-error metric |
| R10 | Missing model version/score semantics -> flag; no model-specific numeric conclusion where required |
| R11 | Missing prediction/outcome availability time -> prospective eligibility unknown; no prospective claim |
| R12 | Prediction timestamp after or equal to known outcome availability -> ineligible for prospective evaluation |
| R13 | Multiple candidate measurements -> ambiguous; use only predefined replicate rule |
| R14 | Pending, failed, inconclusive or unavailable results -> separate status; not inactive |
| R15 | Synthetic/public mode mismatch -> reject cross-mode aggregation |
| R16 | Source correction/ambiguity/decoy -> preserve annotations; synthetic decoy not empirical inactivity |
| R17 | Missing evaluation denominator or baseline compatibility -> metric unavailable |
| R18 | No original score/rank -> no MAE/RMSE/Spearman or ranking metric |
| R19 | Unknown qualification/source documentation -> mark limitation; never fill gaps |
Every finding has rule ID/version, expected/actual, affected record, severity and action. Config thresholds are scientific assumptions needing review. Positive concentration x M gives pX = -log10(x); 100 nM = 0.1 µM = 1e-7 M, pX 7. pX reverses inequality direction; never compare a clipped training label as physical concentration. Use numeric tolerance in tests. No generic average of replicates unless plan explicitly defines method.

## 9. Metric definitions and guardrails
Report grain and scope (program, round, participant/cohort, compound or nomination). Deduplicate within intended grain; shared compound across participants may be multiple nominations, not multiple unique compounds. Show denominator count beside every percentage. Known complete nominations N, successfully tested T, eligible E, hits H: T/N, E/N, H/E; H/N may be separately labelled nomination yield, not hit rate among evaluable records. Unknown N -> N/A. A measured non-hit is not a missing experiment. Preserve progression vs independently validated hit distinctions. No percentages from absent source cohorts.
MAE = mean(abs(predicted-observed)); RMSE = sqrt(mean(square error)); require same endpoint, assay context, units/scale and exact finite values. Spearman = Pearson correlation of average ranks with ties, require >=3 paired nonconstant observations (minimum chosen for demo; no significance claim). Rank direction explicitly registered. Top-k: predefined k, deterministic tie policy, coverage and known labels; don't infer missing labels. Baseline: identical metric and eligible population/definition, disclose unmatched data and sample sizes; no causal uplift claims. For historical data report source evidence only; retrospective replay and synthetic fixtures cannot establish prospective validation. Separate observed timestamp from trusted creation evidence; local hashes don't prove external chronological truth.

## 10. API contracts
Use typed DTOs, validation, paging and RFC problem details. Blazor may call shared services directly; endpoints demonstrate future integration. No network exposure in demo. Suggested routes:
- GET/POST `/api/programs`; POST `/api/programs/{id}/plans`; POST `/api/plans/{id}/freeze`
- GET `/api/sources`; POST `/api/imports/preview`; POST `/api/imports/{id}/commit`; GET `/api/imports/{id}`
- GET `/api/predictions`; GET `/api/predictions/{id}`; GET `/api/experiments`; GET `/api/experiments/{id}`
- POST `/api/reconciliation/runs` with planId and batch IDs; GET `/api/reconciliation/runs/{id}`
- GET `/api/findings`; POST `/api/findings/{id}/reviews` with decision/reason
- POST `/api/evaluations` with frozen run and plan; GET `/api/evaluations/{id}`
- GET `/api/reports/{id}`; GET `/api/reports/{id}/export`
- GET/POST `/api/models`; GET `/api/rules`; GET `/health`
Return 400 for invalid payload, 404 for unknown IDs, 409 for version conflicts; replay returns existing batch/run. Restrict uploads (suggest 25 MB, configurable), sanitize filenames, avoid path traversal and unsafe archives. Do not auto-fetch arbitrary URLs. Log identifiers not entire rows. API and UI share same rules.

## 11. Development sequence, dependencies and exit gates
Estimates are planning assumptions, not promises. Implement one phase at a time; don't scaffold every screen before the evidence path works.
| Step | Task | Output / gate | Est. hours |
|---|---|---|---:|
| 0 | Preflight SDK, approved workspace, download CACHE, inspect headers/sheets and license | README, SourceMapping, documented missing fields | 2–4 |
| 1 | Scaffold, local database, domain contracts, source manifest | Build/test passes, migration runs | 2–4 |
| 2 | Synthetic fixture and import preview/commit, idempotency | One valid batch, one rejected row, repeat safe | 3–5 |
| 3 | Exact reconciliation, unit conversion, exclusion and metrics tests | Synthetic end-to-end report with expected counts | 3–5 |
| 4 | CACHE historical adapter and real data replay | Source-grounded counts, raw row links; no invented columns | 4–8 |
| 5 | Minimal UI: Import, Reconciliation, Evaluation, Report | Working four-screen demo | 4–6 |
| Gate A | Review working vertical slice; assess overlap/real sponsor need | Proceed only if justified | — |
| 6 | Programs, prediction and experiment registries, exception review | Complete P1 operational workflow | 6–10 |
| 7 | Dashboard, versioned plans, evidence bundle, model registry | Frozen reproducible report | 6–10 |
| 8 | Security checks, integration tests, documentation and demo | Clean install and test logs | 4–8 |
| Optional | Genesis sample, baseline model or authorized adapter | Only after sponsor feedback and scientific review | Separate estimate |
A thin first demonstration can omit some features, with an initial 8–12 hour timebox to assess feasibility. A complete meaningful vertical slice through Step 5 may require 18–32 hours. Expanded POC Steps 0–8 may require 34–60 hours depending on source quality, implementation and review. Do not sacrifice validation to meet the estimate.

## 12. Acceptance test matrix
Use xUnit and real temp SQLite database rather than only in-memory EF. Test fixtures: three eligible synthetic predictions (one hit etc.) with explicitly calculated expected values; also a complete 10-nomination fixture: 8 tested, 6 eligible, 2 hits, 2 tested but excluded, 2 not tested. Expect 80% testing, 60% coverage, 33.333% evaluable hit rate, 20% nomination yield. Synthetic only. Additional tests:
- Import same file twice -> unchanged committed counts; mapping revision and hash tracked.
- 100 nM = 0.1 µM -> normalized 1e-7 M; pX = 7. Reject unknown unit/zero/nonfinite/negative values.
- Wrong compound/target, different construct, mismatched Kd/Ki/IC50, absent metadata -> excluded/held as specified.
- Censored source relation preserved; cannot use as exact point. pX inequality direction reversed correctly.
- Two measurement candidates with no policy -> ambiguous, no double-counting; separate duplicate vs replicate.
- Pending/failed/missing status -> not inactive; unknown N -> unavailable percentages.
- Original snapshots preserved after revised prediction or revised plan; unknown historical timestamps remain null.
- Prospective eligibility invalid if timestamp after/equal to availability; missing timestamps unverified.
- Rank ties and constant inputs; MAE/RMSE example pairs (7,6), (8,8), (9,10): MAE 2/3, RMSE sqrt(2/3). Wrong endpoint or score type -> unavailable.
- Baseline mismatched cohort -> unavailable; public and synthetic cannot be combined.
- Export -> all included/excluded IDs, plan version, rule version, data hashes and warnings traceable; rerun frozen input same metrics.
- CSV malicious formula/filename, oversized file, invalid headers, malformed row -> safe handling.
- UI test manually: each page loads with empty state, filters work, buttons perform real actions, error/validation messages actionable; no hardcoded data masquerading as real.
Record actual test output, not a fabricated pass count. Definition of done: clean build, tests pass, README setup works, historical sample report and independent synthetic report, source attribution, limitations and reproducible demo.

## 13. Leadership demo (5–7 minutes)
1. Problem: separate scientific model output from laboratory evidence; existing integration may already address it. Explain why traceability and denominator coverage matter.
2. Public historical workflow: show source file/manifest and actual CACHE-derived observations with explicit unknowns. No invented model scores.
3. Synthetic workflow: register prediction snapshots, import outcomes; demonstrate unit equivalence, wrong endpoint, missing results and ambiguous matches.
4. Run evaluation: show eligible population, exclusions and transparent metrics; change plan via new version, not overwrite.
5. Export evidence; show API boundary and tests. Ask whether the relevant internal team has a gap or could reuse the component. Do not claim business savings, model improvement, Gilead endorsement or prospective validation.
Deliverables: runnable source repository, README, documented mapping, test logs, public-source and synthetic reports, architecture and demo script. The project is an independent POC, not an approved production integration.

## 14. Reference links
- .NET support: https://dotnet.microsoft.com/en-us/platform/support/policy
- Blazor setup: https://dotnet.microsoft.com/en-us/learn/aspnet/blazor-tutorial/install
- EF CLI: https://learn.microsoft.com/en-us/ef/core/cli/dotnet
- Copilot instructions: https://code.visualstudio.com/docs/agent-customization/custom-instructions
- CACHE data: https://zenodo.org/records/13820554
- CACHE results: https://cache-challenge.org/results-cache-challenge-1
- Genesis dataset and dictionary: https://github.com/Genesis-Molecular-AI/genesis-potency-dataset
- Genesis data hosting: https://huggingface.co/datasets/genesisml/GenesisPotency
- Ruby paper: https://arxiv.org/abs/2611.27015

## 15. Copilot execution protocol
Read this document fully. Inspect repo and SDK before changes. Create `docs/Progress.md` with checklist, assumptions, blockers, and acceptance evidence. First complete Step 0, then Step 1; verify actual dataset schema and file availability. If download blocked, use a manually downloaded file or document the blocker, and proceed with explicitly synthetic contract fixtures only. Never guess column names. Before every phase, explain planned files and tests; after implementation run build/test and record actual results. Do not use secrets, paid APIs, proprietary data, external model inference or auto-deployment. Use stable pinned packages. Do not implement future phases without instruction. Do not silently redefine scientific metrics. Ask for domain review when a scientific assumption cannot be justified by source documentation. Update README, tests and progress with each change.
