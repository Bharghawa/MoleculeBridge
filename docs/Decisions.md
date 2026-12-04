# Decisions and assumptions

## D-001 — Independent local proof of concept

Use the approved .NET 10 / Blazor Interactive Server / EF Core SQLite / xUnit stack for a local, vendor-neutral POC. Do not access or imply connection to corporate systems or confidential data. No cloud, paid API, proprietary model, GPU, MCP, or agent framework is part of the application.

## D-002 — Historical and synthetic evidence are isolated

Use CACHE Challenge #1 as public historical experimental evidence and a separate, explicitly synthetic fixture workflow for prediction-to-experiment integration. Do not aggregate the two modes or portray synthetic values as research results.

## D-003 — No fabricated predictions

CACHE experimental observations and expert rankings are not individual model predictions. Do not create model names, versions, scores, or prediction timestamps from these data. Historical replay is not prospective model validation.

## D-004 — Preserve the current source documents

The original specification and instructions remain at the workspace root. Canonical copies are added at `docs/DevelopmentSpecification.md` and `.github/copilot-instructions.md`; the copies must remain byte-identical unless a later approved change explicitly updates both.

## D-005 — Keep raw public downloads out of version control

Keep downloaded CACHE files under `data/raw/cache1/`, record source attribution and checksums in documentation/manifests, and ignore `/data/raw/`. Follow CC BY 4.0 attribution and verify redistribution terms before packaging files into reports.

## D-006 — SDK selection

The host's default SDK is .NET 11, while .NET 10 SDKs are installed. Pin the repository baseline at .NET 10.0.100 with `latestFeature` roll-forward so CLI commands use an installed .NET 10 feature band rather than defaulting to .NET 11.

## D-007 — Public-only package restore

The machine's default NuGet source is an inaccessible private Azure Artifacts feed. Stop using machine-configured sources for this repository and explicitly clear them in `NuGet.Config`, allowing only the public `nuget.org` source. Do not retry or access the private feed.

## D-008 — Persistence conventions

EF Core 10.0.15 with SQLite. Primary keys are client-generated GUIDs; enums are stored as member-name text with CHECK constraints; `DateTimeOffset` values are stored as fixed-width UTC ISO-8601 text so ordering and filtering are correct in SQLite (the original offset is not retained). All foreign keys are `RESTRICT`; nothing cascades. The context is registered with `AddDbContextFactory`, which suits Blazor Server circuits.

## D-009 — Nominations are not predictions

`CompoundNomination` has no score columns and is a separate table from `PredictionRecord`. CACHE nominations, hits and expert rankings will be stored as nominations, experimental results or reference evidence, never as per-compound predictions. A `PredictionBatch` may have no `ModelVersion`; unknown model name, version and score semantics stay unknown.

## D-010 — Append-only evidence with revision chains

Raw rows, predictions, experimental results, reconciliation results, review decisions, evaluation runs/inputs and audit events are never updated or deleted. Corrections are new rows linked by `Supersedes...Id` with a required reason; filtered unique indexes keep each chain linear. Evaluation plans are editable only as drafts; frozen plans are immutable and changes create a new version. Enforcement is in `SaveChanges` and in SQLite triggers.

## D-011 — Local protection is not tamper-proofing or compliance

The append-only guards and audit events prevent accidental overwrites in normal use. They are not tamper-proof (anyone with file access can alter the SQLite database) and do not constitute 21 CFR Part 11, GxP or any other regulatory compliance. Documentation and UI must not claim otherwise.

## D-012 — Import identity and repeated content

An import is identified by dataset, file SHA-256, mapping version and kind (unique). A source row is identified by batch, sheet and physical row number. Identical row content and repeated compound identifiers are kept as separate records and only flagged; replicates are never deduplicated.

## D-013 — Original and normalized values side by side

Experimental results keep original text, value, unit and qualifier, with an optional normalized value, unit and method version. Normalization is limited to molar concentrations; percent values and mass concentrations are not converted. Unknown values are `NULL`, and pending/unavailable results cannot carry values.

## D-014 — Deterministic synthetic fixture

`SyntheticDemoFixture` builds a fully deterministic, clearly labelled (`[SYNTHETIC]`, `DataClassification = Synthetic`) dataset with name-based GUIDs and fixed timestamps. It is seeded only when `Database:SeedSyntheticDemo` is true (default false) and lives in its own dataset and program. Its thresholds and policies are demonstration values, not scientific recommendations. No historical CACHE records are loaded in Phase 2.

## D-015 — Test-project NuGet configuration

The xUnit template created `tests/MoleculeBridge.Tests/NuGet.Config` without `<clear />`, so restore inherited the inaccessible private machine feed (NU1301, HTTP 401). The file now clears inherited sources and allows nuget.org only, consistent with D-007.

## D-016 — Database location and startup migration

The development database is `src/MoleculeBridge.Web/App_Data/moleculebridge.db`, ignored through `**/App_Data/`. The Development environment applies migrations on startup (`Database:ApplyMigrationsOnStartup`); other environments do not. Relative SQLite paths are resolved against the content root, and the directory is created when the context is configured, so `dotnet ef database update` also works on a clean checkout.

## D-017 — Import is source-grounded, versioned and transactional

Phase 3 imports use a stable adapter ID and mapping version. Preview is read-only; commit verifies the preview SHA-256, preserves the uploaded bytes locally and transactionally stores the import batch, raw rows, mapped records and findings. Repeated imports are rejected on the unique dataset/hash/mapping/kind identity. Row occurrences are distinct by batch and physical row, even when their content or compound identifiers repeat.

## D-018 — CACHE CSV remains raw-only until domain review

The narrow CACHE adapter accepts only the observed CSV source names and parsing conventions, and stages positional rows with their exact source context and R19 unresolved-mapping findings. Because repeated `(Participant, CACHE ID)` row grain and assay meanings have not been adjudicated, it creates no canonical CACHE nomination, experimental result or prediction. The published files do not contain individual model scores; no such evidence is inferred.

## D-019 — Import evidence files are local and checksum-addressed

Uploaded file bytes are preserved beneath the ignored Web `App_Data/import-evidence/<sha256>/` directory. The database stores metadata and hashes, not absolute paths returned to API clients. A failed DB transaction can leave an unreferenced evidence file; this is safer than silently deleting source evidence and needs a later retention/reconciliation policy. The database and local files are still not tamper-proof storage.

## D-020 — SQLite migrations that rebuild protected tables restore triggers

The migration adding import counters rebuilds `ImportBatches` in SQLite, which drops triggers associated with that table. `RestoreImportBatchTriggers` re-creates the identity-update and delete protection after the rebuild. Any future migration that rebuilds a protected table must preserve/recreate its triggers and test the migrated schema.

## D-021 — Deterministic validation is not scientific approval

Thirteen versioned Core rules evaluate explicitly provided evidence and existing associations only. Core remains independent of EF/Web. Phase 4 added no matching; Phase 5 adds a separate conservative reconciliation engine that consumes these rules. No performance metrics, outcome inference, therapeutic recommendation or runtime AI is implemented. Passed means a configured check passed, not scientific correctness. Missing metadata affects dependent interpretations and stays review-required; known hard incompatibilities stay blocked regardless of a review acceptance.

## D-022 — Immutable validation invocation and rule-relevant input snapshot

Every persisted validation invocation creates a distinct `ValidationRun`, including engine/rule versions, selected plan row/version, requested classification, sorted input snapshot/hash, timestamps and finding counts. Preview is transactional/read-only; run loads and writes within a transaction. Associated out-of-scope partners are loaded to prevent filters hiding classification conflicts. Findings are deterministically deduplicated and ordered within the invocation. Runs and their findings have EF and SQLite update/delete guards; legacy import findings remain compatible. Reviews are separate append-only records, never edits to a run result.

## D-023 — Conservative assay and scale policy

Endpoint families KD/KI/IC50/EC50 are distinct; matching p-prefixed endpoints describe explicit negative-log concentration scales, not interchangeable biology. Supported molar units retain case-sensitive meanings. Negative-log conversion is derived, versioned and reverses inequalities without changing originals. Free-text plan/prediction context cannot establish full protocol/construct compatibility. Only conflicting recognized method labels constitute a method block; arbitrary differing context strings require review. No replicate averaging, censor substitution or approved activity threshold was introduced.

## D-024 — CACHE mapping confidence is explicit

The source matrix distinguishes verified field meanings/raw evidence from provisional canonical relationships and unresolved units/grain. Existing raw-only CACHE behavior remains unchanged. A defensible historical nomination-to-outcome demonstration awaits source/scientist review of complete cohort, round, identifier links, construct, curation and outcome policy. Published advancement is not a complete potency denominator, and expert method scores are not individual predictions.

## D-025 — JSON object records are name-bound and parser corrections are versioned

Phase 4 regression review found that reordered JSON object properties could be misbound positionally. Values now bind by exact source property name; missing and additional properties are preserved, duplicate names/mixed object records are rejected, and wrapper locations are explicit. Synthetic prediction/experiment mapping versions advance to `/2`; existing `/1` evidence is not changed. CSV retains positional parsing, including legitimate repeated/blank CACHE headers.

## D-026 — Shared-environment editor tooling is not changed automatically

The supplied C# Dev Kit diagnostic requires .NET SDK 10.0.400 or later, but the repository currently selects installed SDK 10.0.203. CLI restore/build/tests work. No shared-machine SDK installation, extension downgrade or pin to an uninstalled SDK was performed without approval. Use an approved 10.0.400+ SDK/editor combination to resolve that editor prerequisite; this remains a tooling blocker, not a claimed fix.

## D-027 — Reconciliation is a distinct immutable invocation

Phase 5 introduces `ReconciliationRun` to capture a deterministic input snapshot/hash, exact frozen plan, workflow, classifications, rule/policy/engine versions, revision policy, linked `ValidationRun`, and explicit-grain counts. Its `ReconciliationResult` rows preserve exact prediction/nomination/experimental/raw evidence links and per-evaluation eligibility. Preview is read-only; each persisted run is append-only, including repeated identical inputs. The engine is conservative and deterministic, not a scientific evaluation or metrics engine.

## D-028 — Evaluation consumes reconciliation snapshots only

Phase 6 evaluation consumes an exact persisted `ReconciliationRun` and its frozen plan version. It never reruns identity matching or mutates evidence. Preview is read-only; each persisted run and its included/excluded input references are immutable and link back to the exact reconciliation run. `EvaluationRun.ReconciliationRunId` remains nullable only for legacy fixture compatibility; new service-created runs always set it.

## D-029 — Metrics are gated by evidence and explicit denominators

Continuous potency metrics use only eligible exact pairs and supported derived negative-log molar values; molecular-property metrics compare exact values on the same declared property scale. No replicate is selected or aggregated. Hit rates require a directional threshold in the frozen plan; nomination rates additionally require `nominationCohortComplete: true` and a resolvable compound identity for every nomination. Uncertain censored results, unknown denominators, insufficient correlation populations and non-finite results remain unavailable, never zero. These mechanics do not endorse a threshold or imply prospective performance.

## D-030 — Baseline comparisons require population identity

A baseline difference is returned only for the same frozen plan row/version, data classification, workflow, program/cycle and exact eligible metric population. A frozen-plan `baselineBudgetKey` is also required. Differences are candidate minus baseline and are descriptive, not causal. Synthetic fixtures currently omit this key so their baseline metrics intentionally remain unavailable.

## D-031 — Restore evaluation triggers after SQLite table rebuild

The Phase 6 foreign-key migration rebuilds `EvaluationRuns` in SQLite and removes its table triggers. A separate follow-up migration recreates the append-only update/delete triggers; migration tests assert both trigger presence and direct SQL protection. Future SQLite migrations that rebuild protected tables must restore their triggers and test upgraded and clean databases.

## D-032 — ChEMBL route blocked by source and package evidence (superseded)

The originally proposed ChEMBL/Python route was not implemented: official API retrieval and row-level assay-condition evidence were unavailable, and an approved Python package source was not configured. TLS validation was not disabled and no alternate/cache data were used. This blocker applies to that route only; it was superseded by the separately scoped local Delaney ESOL workflow in D-033. ChEMBL remains out of scope.

## D-033 — Local ESOL modeling is isolated, dependency-free and provisional

The approved Phase 7 alternative is a local C# workflow for a user-supplied DeepChem Delaney ESOL CSV. No file was fetched. Expected column names are mapped provisionally; the actual source version, schema, license and attribution must be verified before real-data results or redistribution. Solubility (`LogSolubility`, `log10(mol/L)`) remains distinct from potency and CACHE evidence. The published ESOL prediction is preserved but excluded from training and evaluation. Train/validation/test assignment is deterministic and grouped by compound identifier/SMILES; only test-partition outputs enter prediction evaluation. Models are a training-mean baseline and a training-only standardized KNN selected on validation MAE. No timestamps, descriptors, assay metadata or outcomes are inferred. This is retrospective dataset evaluation, not prospective validation.

## D-034 - Completed evaluations are distinct from legacy input snapshots

The dashboard counts completed evaluations only when status is Completed and a reconciliation reference and metric report exist. Legacy Created fixture snapshots remain preserved and separately explained. The latest summary uses persisted metrics, candidate-record denominators and explicit unavailable reasons. Open informational/Passed findings are not presented as unresolved scientific exceptions; unknown outcomes remain unresolved.

## D-035 - Import scope follows immutable evidence links

Generic imports can have null batch-level program/cycle IDs. Reconciliation selectors therefore also resolve scope from persisted prediction, nomination and experimental evidence, retaining classification/cycle boundaries. Batch metadata is not backfilled or rewritten just to make a selector work.

## D-036 - Synthetic property imports are explicit and versioned

Synthetic prediction/experimental mappings advance from /2 to /3 for an optional source namespace and experimental context. Assay remains the default. MolecularProperty requires target-free LogSolubility in log10(mol/L). A supplied namespace never grants identity review or crosses data classifications; existing reviewed fixture identifiers can be reused without alteration. Prior imported revisions/raw evidence remain preserved.

## D-037 - The UI demonstration does not backdate reimported predictions

The eligible demonstration imports observations and uses the existing preserved pre-outcome golden predictions. Companion prediction uploads keep current system recording time and are correctly blocked by V11 against already-available outcomes. No timestamp correction, rule weakening, fabricated frozen-plan baseline key or automatic review is used to obtain metrics.

## D-038 - UI exports reuse the existing evidence attachment contract

The evaluation download link uses the existing same-origin evidence endpoint with enhanced navigation disabled. This avoids a second serialization contract that represented classification and roles numerically; the actual downloaded manifest explicitly says Synthetic and uses named evidence roles. Browser verification checks downloaded bytes and persisted provenance, not only a Playwright download event, which this browser did not expose.

## D-039 - Synthetic model comparison is generated, executed and isolated

The Phase 9 fallback uses a deterministic generated dataset (seed and generator version recorded). It is labelled Synthetic at every layer. Predictions come only from actual native C# model execution on training rows; K is selected on validation rows. Held-out measurements are imported after predictions, so V11 timing is satisfied without backdating. Both models are evaluated through the standard services against one frozen plan that declares the baseline, so a comparison is only reported over identical population keys. Results are software-demonstration evidence, never real molecular model performance. ESOL execution stays disabled until its source is verified.

## D-040 - Undefined metrics report their own reason in baseline comparisons

When either run's metric is undefined (for example, Pearson for a constant-prediction baseline), the comparison reports that metric's unavailable reason, not a population mismatch. Population identity is still enforced whenever both values exist. No metric becomes comparable that was not before; only the explanation is corrected.

## D-041 - UI selection state and display labels never alter evidence

Data mode, program and cycle are shared per Blazor circuit to avoid repeated configuration. Duplicate `[SYNTHETIC]` prefixes and technical reason codes are transformed for display only; persisted names, codes and raw evidence are unchanged and the technical code stays visible in details.

## Open questions

- Confirm source-row grain and repeated `(Participant, CACHE ID)` behavior with domain/source documentation before building the CACHE adapter.
- Validate the intended interpretation and eligibility rules for SPR, DLS, and orthogonal assay evidence with a scientific reviewer.
- Obtain scientific/domain review for plan thresholds and any performance interpretation before public historical use. Current evaluation applies only a frozen, explicit threshold as a declared workflow policy.
- Replicate aggregation (mean, median, geometric mean of molar values, or report individually) remains undecided; the evaluation engine reports ambiguous replicate outcomes as unavailable.
- Censored outcome bounds are used only when they prove the threshold classification; continuous metrics require exact, uncensored values.
- The CACHE identifier namespace format (which must include the participant) and the target/construct accession for the CACHE #1 target need to be confirmed from published sources.
- Whether `ExperimentalResult` revisions should be created through a domain helper like `PredictionRecord.CreateRevision` (columns and constraints exist; no helper yet).