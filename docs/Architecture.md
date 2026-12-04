# Architecture

## Purpose and boundaries

MoleculeBridge is a local, vendor-neutral proof of concept for traceable import, reconciliation, and evaluation of molecular research evidence. It is not a model-training product, production integration, regulated system, or replacement for enterprise research platforms.

The implementation must demonstrate a source-grounded public historical import and an independent synthetic end-to-end scenario. Both data modes stay isolated and are labelled in the UI and outputs.

## Solution shape

```text
MoleculeBridge.Web
  Blazor Web App (Interactive Server), composition root, startup migration
       |                         |
       v                         v
MoleculeBridge.Core       MoleculeBridge.Infrastructure
  domain entities, enums,  EF Core 10 / SQLite DbContext, entity configurations,
  revision helpers,        migrations, evidence-protection triggers, DI,
  deterministic validation transaction/import/validation services, fixture + seeder
       ^                         |
       |                         v
MoleculeBridge.Tests <---- Core and Infrastructure (temporary SQLite databases)
```

Project dependency rules:

- `Core` has no dependency on Web, EF Core or infrastructure. Domain classes are plain C# objects.
- `Infrastructure` depends on Core and owns persistence, migrations, source adapters and validation orchestration.
- `Web` composes the services and hosts the UI/API.
- Tests exercise Core directly and run persistence tests against temporary, migrated SQLite files.

## Evidence flow

```text
source file (checksummed)
  -> SourceDataset (licence, attribution, published identifier)
  -> ImportBatch (file SHA-256 + mapping version + kind)          [identity is unique]
  -> RawSourceRecord (file/sheet/row/column range, raw JSON + hash) [append-only]
  -> CompoundNomination | PredictionRecord | ExperimentalResult    [append-only + revisions]
  -> ReconciliationRun (exact snapshot/hash) -> ReconciliationResult + ValidationFinding
     with a frozen EvaluationPlan version
  -> ReviewDecision (reviewer, reason, timestamp)                  [append-only]
  -> EvaluationRun + EvaluationRunInput (exact inputs, input hash)  [append-only]
     -> immutable metrics, coverage and evidence manifest
```

Raw source values, normalized values, and reviewed/adjudicated values remain distinguishable. Derived records retain source-row references and rule/plan versions.

## Database schema and migration history

SQLite via EF Core 10. Twelve migrations define the schema: `InitialCreate`, `AddImportIngestionEvidence`, `AddScientificValidationPersistence`, `RestoreImportBatchTriggers`, `ProtectValidationFindings`, `Phase5Reconciliation`, `ProtectReconciliationEvidence`, `Phase6EvaluationReconciliationLink`, `ProtectEvaluationRuns`, `DropPredictionRecordTriggersForPropertyMigration`, `NativeMolecularPropertySupport`, and `RestorePredictionRecordTriggers` (`src/MoleculeBridge.Infrastructure/Persistence/Migrations`). There are 24 domain tables plus EF's `__EFMigrationsHistory` and `__EFMigrationsLock`, with 26 evidence-protection triggers. The Phase 6 migration adds an optional foreign key from legacy-compatible `EvaluationRuns` to `ReconciliationRuns`; service-created evaluation runs always populate it. The molecular-property migration stages removal and restoration of prediction append-only triggers around SQLite's table rebuild and updates synthetic prediction origins without altering their original values.

| Area | Tables |
|---|---|
| Programs and targets | `ResearchPrograms`, `DiscoveryCycles`, `ScientificTargets` |
| Compounds | `Compounds`, `CompoundIdentifiers` |
| Models | `ModelProviders`, `ModelVersions` |
| Sources and provenance | `SourceDatasets`, `ImportBatches`, `RawSourceRecords` |
| Nominations and predictions | `CompoundNominations`, `PredictionBatches`, `PredictionRecords` |
| Experiments | `AssayDefinitions`, `ExperimentalResults` |
| Evaluation and review | `EvaluationPlans`, `ReconciliationRuns`, `ReconciliationResults`, `ValidationRuns`, `ValidationFindings`, `ReviewDecisions`, `EvaluationRuns`, `EvaluationRunInputs`, `AuditEvents` |

Storage conventions:

- Primary keys are client-generated GUIDs. The synthetic fixture uses deterministic name-based GUIDs.
- Enums are stored as their member names (text) with a CHECK constraint listing the allowed values. Renaming an enum member is therefore a schema change.
- `DateTimeOffset` values are stored as fixed-width UTC ISO-8601 text (`yyyy-MM-ddTHH:mm:ss.fffffffZ`), so text order equals chronological order. The original offset is not retained; the instant is.
- All foreign keys use `ON DELETE RESTRICT`. Nothing cascades away evidence.
- Every scientific value that may be unknown is nullable. No column uses zero, an empty string or a sentinel for "unknown".

### Entity relationship diagram

```mermaid
erDiagram
    ResearchPrograms ||--o{ DiscoveryCycles : contains
    ScientificTargets |o--o{ ResearchPrograms : "primary target"
    ResearchPrograms ||--o{ EvaluationPlans : governs
    ResearchPrograms ||--o{ CompoundNominations : scopes
    ResearchPrograms ||--o{ PredictionBatches : scopes
    ResearchPrograms ||--o{ ExperimentalResults : scopes
    EvaluationPlans |o--o| EvaluationPlans : "supersedes (version chain)"

    SourceDatasets ||--o{ ImportBatches : "file imports"
    ResearchPrograms |o--o{ ImportBatches : scopes
    DiscoveryCycles |o--o{ ImportBatches : scopes
    ImportBatches ||--o{ RawSourceRecords : "staged rows"

    Compounds ||--o{ CompoundIdentifiers : "source-scoped ids"
    SourceDatasets |o--o{ CompoundIdentifiers : asserts
    RawSourceRecords |o--o{ CompoundIdentifiers : evidence

    DiscoveryCycles ||--o{ CompoundNominations : nominates
    Compounds ||--o{ CompoundNominations : nominated
    RawSourceRecords |o--o{ CompoundNominations : evidence

    ModelProviders ||--o{ ModelVersions : publishes
    ModelVersions |o--o{ PredictionBatches : "produced by (nullable)"
    DiscoveryCycles |o--o{ PredictionBatches : scopes
    ImportBatches |o--o{ PredictionBatches : "imported by"
    PredictionBatches ||--o{ PredictionRecords : contains
    Compounds ||--o{ PredictionRecords : predicts
    CompoundNominations |o--o{ PredictionRecords : "optional link"
    ScientificTargets |o--o{ PredictionRecords : target
    RawSourceRecords |o--o{ PredictionRecords : evidence
    PredictionRecords |o--o| PredictionRecords : "supersedes (revision)"

    ScientificTargets ||--o{ AssayDefinitions : measures
    AssayDefinitions ||--o{ ExperimentalResults : "assay context"
    Compounds ||--o{ ExperimentalResults : measured
    ScientificTargets |o--o{ ExperimentalResults : "measured target"
    DiscoveryCycles |o--o{ ExperimentalResults : scopes
    ImportBatches |o--o{ ExperimentalResults : "imported by"
    RawSourceRecords |o--o{ ExperimentalResults : evidence
    ExperimentalResults |o--o| ExperimentalResults : "supersedes (revision)"

    EvaluationPlans ||--o{ ReconciliationResults : "rules of"
    ResearchPrograms ||--o{ ReconciliationRuns : scopes
    DiscoveryCycles ||--o{ ReconciliationRuns : scopes
    EvaluationPlans ||--o{ ReconciliationRuns : "exact version"
    ValidationRuns ||--o| ReconciliationRuns : "linked validation"
    PredictionBatches |o--o{ ReconciliationRuns : "selected batch"
    ModelVersions |o--o{ ReconciliationRuns : "selected model"
    ImportBatches |o--o{ ReconciliationRuns : "experimental cohort"
    ReconciliationRuns ||--o{ ReconciliationResults : contains
    CompoundNominations |o--o{ ReconciliationResults : subject
    PredictionRecords |o--o{ ReconciliationResults : subject
    ExperimentalResults |o--o{ ReconciliationResults : subject

    ReconciliationResults |o--o{ ValidationFindings : raises
    PredictionRecords |o--o{ ValidationFindings : raises
    ExperimentalResults |o--o{ ValidationFindings : raises
    RawSourceRecords |o--o{ ValidationFindings : raises
    ImportBatches |o--o{ ValidationFindings : raises
    ResearchPrograms |o--o{ ValidationRuns : scopes
    ImportBatches |o--o{ ValidationRuns : scopes
    EvaluationPlans |o--o{ ValidationRuns : "exact optional version"
    ValidationRuns |o--o{ ValidationFindings : "immutable run findings"

    ValidationFindings |o--o{ ReviewDecisions : "reviewed by"
    ReconciliationResults |o--o{ ReviewDecisions : "reviewed by"

    EvaluationPlans ||--o{ EvaluationRuns : "exact version"
    ReconciliationRuns o|--o{ EvaluationRuns : "evaluated by (nullable for legacy)"
    EvaluationRuns ||--o{ EvaluationRunInputs : "exact inputs"
    EvaluationRunInputs }o--o| CompoundNominations : references
    EvaluationRunInputs }o--o| PredictionRecords : references
    EvaluationRunInputs }o--o| ExperimentalResults : references
    EvaluationRunInputs }o--o| ReconciliationResults : references
```

`AuditEvents` is intentionally not foreign-keyed: it records entity type and id as text so it can describe any record.

### Key unique indexes

| Index | Purpose |
|---|---|
| `IX_ResearchPrograms_Key`, `IX_ScientificTargets_Key`, `IX_AssayDefinitions_Key`, `IX_SourceDatasets_Key`, `IX_ModelProviders_Name` | Stable human-readable keys. |
| `IX_DiscoveryCycles_ResearchProgramId_SourceRoundKey` | One cycle per source round label within a program. |
| `IX_CompoundIdentifiers_Namespace_ExternalId` | A source identifier maps to one compound within its namespace. |
| `IX_ModelVersions_ModelProviderId_ModelName_Version` (filtered: version not null) | Registered versions are unique; unknown versions are allowed repeatedly. |
| `UX_ImportBatches_ImportIdentity` | Import identity: dataset + file SHA-256 + mapping version + kind. |
| `UX_RawSourceRecords_SheetRow` / `UX_RawSourceRecords_FileRow` | A physical source row is staged once per batch. |
| `IX_CompoundNominations_DiscoveryCycleId_SourceNominationId` (filtered) | Source nomination ids are unique within a cycle when known. |
| `IX_PredictionRecords_SupersedesPredictionId`, `IX_ExperimentalResults_SupersedesResultId`, `IX_EvaluationPlans_SupersedesPlanId` (filtered) | Revision chains are linear: a record can be superseded only once. |
| `IX_EvaluationPlans_ResearchProgramId_PlanKey_Version` | Plan versions are unique. |
| `IX_ReconciliationRuns_InputHash` | Detects repeated input snapshots without collapsing distinct invocations. |
| `IX_ReconciliationRuns_ResearchProgramId_CompletedAt`, `IX_ReconciliationRuns_DiscoveryCycleId_CompletedAt`, `IX_ReconciliationRuns_DataClassification_CompletedAt`, `IX_ReconciliationRuns_ModelVersionId` | Bounded run filtering and listing. |
| `IX_ReconciliationResults_ReconciliationRunId_MatchState` | Paged run-result filtering; each result remains attached to its own invocation. |

Non-unique indexes cover `(CompoundId, AssayDefinitionId)` on experimental results (replicates are expected) and `RawContentSha256` on raw rows (for detecting repeated content, not rejecting it).

## Revision and evidence strategy

Append-only tables: `RawSourceRecords`, `PredictionRecords`, `ExperimentalResults`, `ReconciliationResults`, `ReviewDecisions`, `ValidationRuns`, `EvaluationRuns`, `EvaluationRunInputs`, `AuditEvents`. Run-specific `ValidationFindings` are also append-only; legacy import findings retain their existing behavior.

- **Corrections are new rows.** `PredictionRecord.CreateRevision(...)` copies the record, applies the correction, sets `SupersedesPredictionId`, increments `RevisionNumber` and requires a non-blank `RevisionReason`. The original row is unchanged. The current revision is the record that no other row supersedes. `ExperimentalResults` use the same columns (`SupersedesResultId`, `RevisionNumber`, `RevisionReason`); CHECK constraints enforce `RevisionNumber = 1` without a predecessor and `> 1` with a predecessor and a reason.
- **Evaluation plans are versioned.** A plan is `Draft` until `Freeze()`; a CHECK constraint ties `Status = 'Frozen'` to a non-null `FrozenAt`. Frozen plans cannot be modified or deleted. `CreateNextVersion(reason, createdAt)` produces a new draft with `Version + 1`, `SupersedesPlanId` and a required `ChangeReason`.
- **Import batches** may only change `Status`, row counts and `CompletedAt`. The identity columns (dataset, file name, SHA-256, size, mapping version, kind) cannot be changed and batches cannot be deleted.
- **Evaluation runs** reference the exact `EvaluationPlan` row (a specific version), engine and rule-set versions, and one `EvaluationRunInput` row per included or excluded input record. Each input references exactly one record of the type named by its `Role`; exclusions require a reason. `InputHash` is the SHA-256 of the plan identity/version and the sorted input references.
- **Review decisions** record reviewer name, optional role, decision, non-blank reason, evidence reference and `DecidedAt`, and are never updated.

Enforcement is layered:

1. `MoleculeBridgeDbContext.SaveChanges` throws `EvidenceImmutabilityException` before any SQL when tracked append-only rows, frozen plans or import identities are modified or deleted.
2. SQLite triggers (`TR_<Table>_PreventUpdate` / `TR_<Table>_PreventDelete`, `TR_EvaluationPlans_PreventFrozenUpdate`, `TR_ImportBatches_PreventIdentityUpdate`) abort the same operations when they arrive through `ExecuteUpdate`/`ExecuteDelete` or raw SQL.

**This is a defence against accidental overwrites, not tamper-proof or regulatory-grade storage.** Anyone with access to the SQLite file can drop the triggers or edit the data. The local audit trail is not an authenticated, signed or validated record and does not constitute compliance with 21 CFR Part 11, GxP or any other regulation.

## Import identity strategy

- An **import** is identified by `(SourceDatasetId, SourceFileSha256, MappingVersion, Kind)`. Re-importing the same bytes with the same mapping is rejected by `UX_ImportBatches_ImportIdentity`; adapters should first call `FindExistingImportAsync(...)` and report the existing batch instead of failing.
- Re-importing the same file with a **new mapping version** is allowed and creates a new batch, so the mapping change is auditable.
- A **source row** is identified by `(ImportBatchId, SheetName, RowNumber)` (or `(ImportBatchId, RowNumber)` for single-sheet files). Row numbers are 1-based physical positions in the original file, including the header row.
- **Repeated content is not a duplicate.** Two source rows with byte-identical content are both stored (each with its own row number); `RawContentSha256` is indexed so such repetition can be reported. Experimental replicates of the same compound and assay are separate `ExperimentalResults` rows. CACHE's repeated `(Participant, CACHE ID)` rows must be kept until their grain is reviewed.
- Imports run inside `ExecuteInTransactionAsync`, which commits all rows of a batch or none.

## Phase 3 ingestion boundary

The local import pipeline is `ISourceFileParser` -> `IScientificDataAdapter` -> preview/commit services. Core owns the contracts; Infrastructure owns CsvHelper parsing, source adapters, file hashing and local evidence storage; Web exposes loopback-only Minimal API routes:

| Route | Behavior |
|---|---|
| `POST /api/imports/preview` | Multipart `adapterId` and `file`; bounded parse and mapping without database writes; returns detected positional columns, row preview, diagnostics and SHA-256. |
| `POST /api/imports/commit` | Multipart `adapterId`, `expectedSha256` and `file`; validates the checksum and transactionally stores source evidence and mapped records. |
| `GET /api/imports?take=50` | Lists import metadata without filesystem paths or raw source content. |
| `GET /api/imports/{importBatchId}` | Reads one import batch. |
| `GET /api/imports/{importBatchId}/findings` | Reads import-specific findings linked to source row numbers. |

CSV uses positional cells rather than name-keyed dictionaries, preserving blank/duplicate headers and source locations. JSON arrays of objects and arrays-of-arrays are supported. Uploads are size-bounded, names are sanitized, files are SHA-256 checked, and evidence is stored under ignored `App_Data/import-evidence/<sha256>/`. The transaction covers batch/raw rows/findings/canonical mapped evidence; an evidence file may remain if database persistence subsequently fails.

JSON object records align values by exact property name, independent of property order. The column list is the first-occurrence union of names, missing cells remain null, additional fields are retained, and duplicate property names or mixed object/positional records are rejected. The original uploaded bytes remain unchanged. Synthetic adapter mapping versions are `/2` for this corrected parser behavior; existing `/1` evidence is not rewritten.

Adapters:

- `synthetic-predictions` imports explicitly synthetic numerical predictions and source-linked corrections; missing model metadata/timestamps remain unknown.
- `synthetic-experiments` imports synthetic outcomes, original measurements, optional molar normalization and replicate identifiers.
- `historical-nominations` accepts only explicit program, round, participant, compound and nomination-status fields.
- `cache1-raw` accepts only the observed main CACHE CSV and Round 1 progression CSV names/encodings. It preserves rows as public historical raw evidence and attaches unresolved-mapping findings. It deliberately does not convert CACHE rows into canonical nominations, results or numerical predictions while repeated-row grain and assay meanings remain unresolved.

`src/MoleculeBridge.Web/Imports.http` demonstrates all five API routes; synthetic examples live in `samples/imports/`. The exception handler returns Problem Details for handled validation, unsupported-type, size, duplicate and changed-checksum errors. The API rejects non-loopback clients.

Import identity and row evidence details are in [Import identity strategy](#import-identity-strategy) and [DataDictionary.md](DataDictionary.md#import-parsing-and-source-mapping). No evaluation/reconciliation rules or user-facing data dashboards are implemented in this phase.

## Phase 4 scientific validation boundary

`IScientificValidationEngine` and `IScientificValidationRule` in Core operate on an explicit `ScientificValidationContext`. Thirteen versioned rules validate identity, target/construct, endpoint/assay, measurement, replication, metadata, chronology, classification and raw-only/repeated evidence. Existing source adapters and normalization helpers are reused rather than duplicated. Phase 4 itself created no automatic associations or metrics.

Infrastructure's `ScientificValidationService` uses `IDbContextFactory` and a transaction to load consistent inputs. Preview is read-only. Run records an immutable `ValidationRun` and findings atomically, including exact plan identity/version, rule/engine versions, typed evidence references, a sorted rule-relevant input snapshot, SHA-256 and outcome counts. Referenced mutable metadata is captured in the snapshot; subsequent changes produce a different hash. Existing associations load their partners even outside the requested scope, so a filter cannot conceal cross-classification evidence.

Local routes: `GET /api/validation/rules`, `POST /api/validation/preview`, `POST /api/validation/run`, `GET /api/validation/runs/{runId}`, `GET /api/validation/findings`, `GET /api/validation/findings/{findingId}`. Loopback enforcement and Problem Details reuse the existing import API pipeline. Requests select a mode and program and/or batch, with an optional plan. Findings support program, source batch, run, rule, severity, outcome and classification filters. Preview is capped at 200 findings with exact counts and a truncation flag; run persists all findings. The list API is a bounded first page, not a bulk export.

`AddScientificValidationPersistence` adds the run table, finding references/outcomes/evidence/action columns and unique `(ValidationRunId, FindingKey)`. `ValidationRuns` receives update/delete guards. The subsequent `ProtectValidationFindings` migration adds conditional update/delete guards after SQLite's findings-table rebuild. Total protection triggers are 24; checks include direct SQL update/delete attempts, `foreign_key_check`, and `integrity_check`. EF emitted SQLite rebuild/nontransactional-PRAGMA migration warnings, recorded in [Progress.md](Progress.md); they are not build warnings.

Human review remains append-only and cannot waive a hard block. Current plan assay context is free text, so full protocol equivalence remains review-required, even if an endpoint-family check passes. Rule details and scientific review gates: [ScientificValidationRules.md](ScientificValidationRules.md). CACHE remains raw-only; [SourceMapping.md](SourceMapping.md) records verified/provisional/unresolved interpretations.

## Phase 5 deterministic reconciliation boundary

`IReconciliationEngine` in Core consumes an explicit request and source-backed evidence, and reuses the Phase 4 validation rules. It does not depend on EF or Web. Pair candidates require the same canonical compound ID or shared, reviewed identifiers with the same source dataset, namespace and external ID. Source-asserted or conflicting mappings cannot establish automatic identity. Multiple experiments/replicates remain distinct candidates; no result is averaged or selected. Prediction and nomination workflows are separate; a nomination does not acquire a score or prediction timestamp.

Each run binds a frozen plan version, program/cycle/classification, workflow, revision policy, engine/policy/rule-set versions, a sorted evidence/metadata snapshot and SHA-256. One immutable `ReconciliationRun` links to the corresponding immutable `ValidationRun`; immutable `ReconciliationResult` rows hold explicit candidate, unmatched and excluded evidence references and purpose-specific eligibility states. A repeated input hash is reported but creates a new run. Preview performs no writes; run persists atomically. Historical predictions/outcomes remain classified `PublicHistorical`; historical replay is always retrospective and is not prospective validation.

Six loopback-only routes are exposed under `/api/reconciliation`: `POST /preview`, `POST /run`, `GET /runs`, `GET /runs/{runId}`, `GET /runs/{runId}/results`, and `GET /results/{resultId}`. Lists are bounded and paginated; result data are returned through immutable DTOs. Error responses reuse the Problem Details handler. [Reconciliation.http](../src/MoleculeBridge.Web/Reconciliation.http) contains manual requests; [ReconciliationEngine.md](ReconciliationEngine.md) records the exact behavior and limits.

The engine may derive a negative-log molar comparison for supported concentration endpoint families only when the endpoint, unit, value and frozen plan align. It retains the original records and measurement qualifiers. These derived values and eligibility counts are not performance metrics. The system does not compute ranking statistics, classify hits/inactives, validate thresholds, assess ROI, or establish prospective validity. Public historical CACHE records remain raw-only. Current source evidence is not sufficient for a canonical historical model-performance denominator; see [HistoricalEvaluationFeasibility.md](HistoricalEvaluationFeasibility.md).

## Phase 6 deterministic evaluation boundary

The Core `EvaluationEngine` consumes one persisted `ReconciliationRun`, its exact frozen plan version, and only the stored reconciliation result snapshots. It does not rematch records, alter evidence, or depend on EF/Web. Preview is read-only. Persisted runs and their input references are append-only and link the exact reconciliation run, plan, classifications, rule/engine versions, and input hash. Repeating an evaluation creates a separate run rather than overwriting prior evidence.

Continuous metrics are MAE, RMSE, signed mean error, Pearson correlation, and Spearman rank correlation. They require eligible, unambiguous exact prediction/observation pairs in a compatible negative-log molar scale. Ranking requires a known model score type and direction; lower-is-better scores are reversed for correlation, and Spearman uses average ranks for ties. Correlation is unavailable for fewer than three pairs or a constant/non-finite input. Non-finite calculations are reported unavailable.

Outcome coverage reports tested/evaluable/hit distinct-compound counts and rates; prediction workflows additionally report confusion counts, accuracy, precision, recall and specificity. Threshold comparisons use a plan-declared directional threshold in a supported concentration unit. Censored measurements are classified only when their bound proves the outcome; threshold-crossing uncertainty is unavailable. Replicates are not averaged. A nomination denominator requires both `nominationCohortComplete: true` in the frozen plan JSON and compound identity for every nomination; missing identity makes the denominator unavailable. The threshold is a declared plan policy, not an engine default or scientific recommendation.

Baseline values are produced only when the exact frozen plan version, classification, workflow, program/cycle and eligible population keys match; `baselineBudgetKey` must also be present. Each metric is gated independently by its exact population and availability, and differences are candidate minus baseline. This is a descriptive comparison, not a causal or ROI claim.

Seven loopback-only routes are exposed under `/api/evaluations`: `POST /preview`, `POST /run`, `GET /runs`, `GET /runs/{runId}`, `GET /runs/{runId}/metrics`, `GET /runs/{runId}/evidence`, and `GET /runs/{runId}/baseline?baselineRunId=...`. The evidence manifest contains evaluation/reconciliation hashes, classifications, exact input references, inclusion/exclusion decisions, related result IDs, and available source file names/checksums/sheet/row/column references. It does not redistribute the source files. See [PerformanceEvaluation.md](PerformanceEvaluation.md) and [Evaluation.http](../src/MoleculeBridge.Web/Evaluation.http).

## Phase 7 local molecular-property workflow

The loopback-only `POST /api/molecular-properties/run` endpoint accepts a user-supplied CSV and a frozen public-historical `LogSolubility` plan. A deterministic identity-grouped split feeds a training-mean baseline and a KNN model whose candidate K is selected on validation MAE; scaling is fit on training rows only. Only test-partition outputs become `PredictionRecord` evidence. The published ESOL prediction column remains source evidence and is not used as a model output, training label, or baseline. Solubility is not potency, CACHE is not included, and a historical holdout is not prospective validation.

The expected DeepChem Delaney ESOL schema is provisional: no local file/source documentation was available to verify exact headers, dataset version, checksum, license, attribution or descriptor definitions. No real-data result is available. `AssayDefinition.ContextKind = MolecularProperty` allows an endpoint without inventing a protein target or assay method; the raw row preserves the source descriptors and original values. See [MLIntegrationPlan.md](MLIntegrationPlan.md) and [SourceMapping.md](SourceMapping.md).

Evaluation is not prospective validation, an endorsed model ranking, or a clinical/therapeutic recommendation. CACHE evidence remains raw-only and is never blended with synthetic metrics.

## Stack

- .NET 10, C#, ASP.NET Core Blazor Web App with Interactive Server rendering.
- EF Core 10.0.15 with `Microsoft.EntityFrameworkCore.Sqlite`; `dotnet-ef` 10.0.15 as a local tool.
- xUnit for tests; CsvHelper 33.1.0 / System.Text.Json for current import parsing. Excel workbooks are not parsed in Phase 3.
- No paid/external model API, LLM API, cloud service, MCP, GPU, or Node frontend. The optional ESOL workflow trains only local C# baselines/KNN on explicit user-supplied inputs.

## Operational boundaries

Run locally and bind to localhost. The development database lives at `src/MoleculeBridge.Web/App_Data/moleculebridge.db` (ignored by Git through `**/App_Data/`). Source downloads stay under the ignored `data/raw/`. Do not log full source rows or expose network endpoints. API and UI must call the same validation and evaluation rules.

## Open design work

- Finish the CACHE source-grain/domain review before committing the CACHE adapter.
- Confirm field semantics and supported endpoint/unit conversions against published documentation.
- The Phase 5 `ReconciliationRun` entity supersedes the earlier Phase 2 plan/rule-set-only reconciliation records for new engine output; legacy hand-authored fixture rows remain unlinked to a run.
- Obtain scientific/domain review for threshold, replicate and outcome assumptions.
