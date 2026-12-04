# MoleculeBridge development progress

## Current scope

Phase 1 (complete): environment preflight, CACHE Challenge #1 source inspection, source-grounded documentation and minimal .NET solution scaffolding.

Phase 2 (complete): domain models, EF Core 10 / SQLite persistence, evidence revision management, deterministic synthetic fixtures and integration tests. The CACHE adapter, reconciliation/evaluation engine, dashboard and UI pages are out of scope for Phase 2.

Phase 3 (complete): source-grounded CSV/JSON import preview and commit, raw-evidence preservation, explicit synthetic adapters, raw-only CACHE CSV ingestion, local import API and tests. Reconciliation, evaluation metrics, reports and dashboard pages remain out of scope.

Phase 4 (complete): 13 deterministic scientific validation rules, consistent read-only preview, immutable run/findings persistence, local APIs, scientific mapping investigation and regression tests. No automatic reconciliation, metrics, dashboard, report export or runtime AI was added.

Phase 5 (complete): deterministic, conservative prediction/nomination-to-experiment reconciliation, immutable run/result persistence, loopback-only APIs, bounded queries, synthetic integration coverage and historical feasibility documentation. No performance metrics, CACHE adapter, dashboard, report export or runtime AI was added.

Phase 6 (complete): deterministic metrics and outcome coverage over persisted reconciliation runs, immutable evaluation runs/inputs, strict baseline comparability, evidence-manifest export, loopback-only APIs, tests and performance-evaluation documentation. CACHE remains raw-only.

Phase 7: local C# ESOL workflow and synthetic verification implemented; actual public source and real-data execution remain unavailable/unverified.

Phase 8 (complete for the isolated synthetic POC): six persisted-data Blazor pages, browser workflow verification, narrow functional corrections, screenshots, numerical cross-checks, actual evidence download and documentation.

Phase 9A synthetic fallback, 9B model comparison and 9C targeted UI improvements (complete): 160-row deterministic synthetic dataset, actual TrainingMean/KNN execution through the standard evidence pipeline, side-by-side comparison, guided demo and UI polish. Phase 9D leadership documentation and technical handover are complete. Real ESOL execution, real-world model evaluation and direct Genesis integration remain unverified or outside scope.

## Phase 1 checklist

- [x] Inspect current workspace and installed tools.
- [x] Retrieve and inspect public CACHE Challenge #1 source files and actual file structures.
- [x] Preserve root documents and add canonical copies.
- [x] Draft architecture, canonical data dictionary, source mapping, and decision documentation.
- [x] Scaffold .NET 10 solution and Web/Core/Infrastructure/test projects.
- [x] Restore, build, and test the initial scaffold; record actual results.
- [ ] Revisit source grain and mappings with domain review before implementing an adapter.

## Environment preflight

- Workspace initially contained the root-level specification and Copilot instructions only; no `.git` directory or existing source solution was present.
- Installed .NET SDKs include 10.0.202 and 10.0.203; the host default is 11.0.100. .NET 10 ASP.NET Core and .NET runtimes are installed.
- Git is installed. `git status` initially reported that the workspace was not a repository.
- The canonical copies have been created and verified byte-identical to their root-level sources.
- `global.json` selects .NET SDK 10.0.203 in this environment (baseline 10.0.100 with `latestFeature` roll-forward).
- A local Git repository has been initialized. The downloaded data path is ignored and was verified with `git check-ignore`.
- The solution contains `MoleculeBridge.Web`, `MoleculeBridge.Core`, `MoleculeBridge.Infrastructure`, and `MoleculeBridge.Tests`, all targeting `net10.0`, with the planned project references.
- `NuGet.Config` clears machine-level package sources and permits nuget.org only. An automatic template restore initially tried the machine-default private package source and was denied (HTTP 401); further requests to that source were stopped. Restore succeeded once explicitly restricted to public nuget.org.

## CACHE source inspection

Source: [Zenodo record 13820554](https://zenodo.org/records/13820554), DOI `10.5281/zenodo.13820554`, published record version 2, CC BY 4.0. Retrieved 2026-12-03. Full per-file hashes and field inspection are in [SourceMapping.md](SourceMapping.md).

Verified observations:

- `all_data_with_structures.csv`: 3,210,453 bytes, published MD5 matches, SHA-256 `d16bcba7cfd272ff928b2772d2502dd93bcd6be7d57330afa0e9ecde19f22f5b`. It parses as 5,967 data rows including one fully blank source line; 5,966 rows contain values. It has 66 positions, four empty header names, two repeated `Experiment Date` headers, and a header with embedded BOM characters. The `Compound` field is blank for every row. `Participant` and `CACHE ID` are populated on 5,966 rows, representing 23 participants and 2,669 distinct `(Participant, CACHE ID)` pairs. Each pair occurs two or three times; the repeated-row source grain needs review.
- `all_data_with_structures_vs2.xlsx`: 18,721,231 bytes; one `Sheet0`, 5,969 rows, 66 columns. It has a grouped-label row followed by the same header row and 5,966 nonempty records.
- `Round1_hits_advanced_to_Round2.csv`: 8,940 bytes; semicolon-delimited, Windows-1252, one grouped heading line, 15 column names, and 73 data rows (18 participants, 73 distinct `cid` values).
- `ranking_of_the_computational_methods_vs2.xlsx`: 26,377 bytes; one `Sheet1`, 18 columns and 23 participant rows. These are expert method-level scores, not individual model predictions.
- SPR and DLS guidance documents were retrieved and read. They describe distinct assay and quality evidence; their interpretation must not be collapsed into a single binary activity label.
- No individual Ruby/Genesis prediction scores or prediction timestamps were found in the inspected CACHE files. No such values will be inferred.

## Validation evidence and blockers

- Source download MD5 values matched the published Zenodo checksums for all six downloaded files.
- CSV parsing, workbook sheet/header inspection, row counts, field blank counts, and SHA-256 calculations completed locally. No dataset is tracked by Git; `/data/raw/` is ignored.
- The initial source-inspection script first encountered a Windows console encoding error and a CSV encoding mismatch; both were resolved using ASCII-safe output and Windows-1252 for the semicolon-delimited progression file. No source files were modified.
- `dotnet restore --source https://api.nuget.org/v3/index.json`: succeeded for all four projects.
- `dotnet build --no-restore`: succeeded with 0 warnings and 0 errors.
- `dotnet test --no-build --no-restore`: succeeded; 1 test passed, 0 failed, 0 skipped. This is the generated scaffold test only; no scientific behavior tests exist yet.
- Local smoke test: the generated Web app returned HTTP 200 on `127.0.0.1`; the temporary server was stopped after verification.

## Phase 2 — Domain model, database and persistence

### Checklist

- [x] Reviewed the existing projects, SDK (10.0.203), NuGet configuration and CACHE checksums. All six raw-file SHA-256 values still match [SourceMapping.md](SourceMapping.md).
- [x] Implemented the 21 requested domain entities plus `EvaluationRunInput` in `MoleculeBridge.Core/Domain` (no EF dependency).
- [x] Implemented `MoleculeBridgeDbContext`, `IEntityTypeConfiguration` classes, value conventions, CHECK constraints, unique/filtered indexes and restrict-only foreign keys.
- [x] Implemented append-only enforcement in `SaveChanges` and SQLite triggers; prediction and experimental-result revision chains; evaluation plan freeze/versioning.
- [x] Implemented DI (`AddMoleculeBridgePersistence`), connection-string resolution, database initializer, startup migration (Development only) and a transaction helper for imports.
- [x] Generated the `InitialCreate` migration and applied it to the local development database.
- [x] Implemented the deterministic synthetic fixture and idempotent seeder.
- [x] Replaced the template test with 37 integration/unit tests on temporary SQLite databases.
- [x] Updated architecture, data dictionary, decisions, README and this log; added a Mermaid ERD.
- [ ] CACHE adapter (blocked on source-grain/domain review).
- [x] Import preview/commit services, bounded CSV/JSON parsing, checksums and safe local evidence storage.
- [x] Synthetic prediction/experiment adapters and explicit historical nomination contract.
- [x] CACHE CSV raw-only adapter with unresolved-mapping findings; no unsupported canonical records.
- [x] Loopback-only import API, import queries, sample files, API request examples and import integration tests.
- [x] Complete Phase 3 ingestion, API, tests, and source-grounded docs; defer reconciliation, evaluation metrics, reports and UI pages to later phases.

### Packages and tools (nuget.org only)

| Package / tool | Version | Project |
|---|---|---|
| Microsoft.EntityFrameworkCore.Sqlite | 10.0.15 | Infrastructure |
| Microsoft.EntityFrameworkCore.Design (private assets) | 10.0.15 | Web (design-time only) |
| dotnet-ef (local tool, `dotnet-tools.json`) | 10.0.15 | repository |

### Synthetic fixture contents

Dataset `synthetic-demo-fixture-v1` and program `SYN-DEMO` contain:

- **Targets:** `SYN-TGT-A` and the off-target `SYN-TGT-B`.
- **Cycles:** two.
- **Models:** one provider with two model versions: `SimAffinity 1.0.0` with complete metadata, and an unregistered model with unknown version and score type.
- **Assays:** SPR KD, biochemical IC50, and SPR percent binding with an unknown protocol version.
- **Compounds:** 12, `SYN-0001`…`SYN-0012`.

Scenarios covered:

- Compatible KD predictions and measurements in nM, µM, uM and M units.
- Three replicates for SYN-0004.
- An endpoint mismatch (IC50) and a target mismatch.
- A censored `>` value.
- Pending, failed and unavailable results stored with `NULL` values.
- A nominated compound with no result, and a percent-binding value that is not normalized.
- A superseded prediction revision, and predictions without timestamps or model metadata.
- A frozen plan v1 and a draft plan v2.
- Validation findings, one review decision, and one evaluation run with exact inputs.

Every record is labelled `[SYNTHETIC]` and classified `Synthetic`.

### Migration commands

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project src\MoleculeBridge.Infrastructure --startup-project src\MoleculeBridge.Web --output-dir Persistence\Migrations
dotnet ef database update --project src\MoleculeBridge.Infrastructure --startup-project src\MoleculeBridge.Web
dotnet ef migrations list --project src\MoleculeBridge.Infrastructure --startup-project src\MoleculeBridge.Web
```

`InitialCreate` was edited after generation to call `EvidenceProtectionTriggers.Create`/`Drop`. Later migrations that rebuild a protected table must re-create its triggers.

### Verification results

- `dotnet restore`: succeeded after adding `<clear />` to `tests/MoleculeBridge.Tests/NuGet.Config`. Before that, it inherited the private feed and failed with NU1301 / HTTP 401 (see D-015).
- `dotnet build`: succeeded, 0 warnings, 0 errors.
- `dotnet test`: 37 passed, 0 failed, 0 skipped.
- `dotnet ef database update`: the first attempt failed with `SQLite Error 14: unable to open database file` because `App_Data` did not exist. The persistence registration now creates the directory, and the retry applied `20261203163659_InitialCreate`. `migrations list` shows no pending migration.
- Database: 22 domain tables plus `__EFMigrationsHistory` and `__EFMigrationsLock`, 70 indexes, 67 CHECK constraints and 20 triggers. `git check-ignore` confirms `App_Data/` is ignored.
- Web smoke test: the Development app started, applied/validated migrations and returned HTTP 200 on `127.0.0.1`; the process was stopped afterwards.

### Test coverage

| Area | Tests |
|---|---|
| Migration and model | All 22 tables exist; `InitialCreate` is applied; no pending model changes; triggers and the import-identity index exist. |
| DI and initialization | Relative path resolution, directory creation, migration, and idempotent seeding through the initializer. |
| Transactions | `ExecuteInTransactionAsync` rolls back all writes on failure. |
| Revisions | A prediction correction preserves the original. Modifying or deleting originals is blocked in EF and by triggers. A record can be superseded only once, and revisions require a reason. |
| Plan versioning | Frozen plans cannot change (EF and trigger). Drafts can be frozen, new versions chain, and duplicate version numbers are rejected. |
| Evaluation runs | Each run references the exact plan version and inputs. The input hash changes with the plan version. Exclusions need reasons, and each input has one reference. |
| Imports | A duplicate identity is detected and rejected; a new mapping version is allowed. Checksums are immutable while status can change. |
| Replicates | Three replicates and byte-identical raw rows are all kept; the same physical row cannot be staged twice. |
| Missing values | Pending, failed and unavailable values stay `NULL`. A nominated compound without a result has no row. Percent values are not normalized. Pending results with values are rejected. |
| Classification | Every fixture record is synthetic and labelled. Historical and synthetic records are separable by filter, and invalid classifications are rejected. |
| Evidence references | Result → raw row → batch → dataset, with row, column, content hash and file SHA-256 verified against the fixture file text. |
| Constraints | Duplicate identifiers, missing foreign keys, zero molar values, normalized values without units, invalid SHA-256 values, row number 0, and findings without an affected record are each rejected by the specific constraint. |
| Normalization | Unit conversions and 100 nM = pX 7 are correct. Unknown, zero, negative and non-finite inputs return no value. |

### Scientific assumptions (Phase 2)

- Fixture thresholds (1 µM, 500 nM), replicate policies and reconciliation outcomes are illustrative only.
- Only molar concentration units are normalized. pKD prediction values are stored on their declared scale, not converted.
- `AvailableAt` is the time a result became available to the evaluating party. Prospective eligibility rules will rely on it and will treat `NULL` as unknown.
- The fixture's stored reconciliation results were written by hand to exercise the schema; no reconciliation engine produced them.

## Phase 3 — Source-grounded ingestion (complete)

### Implemented

- Core parser/adapter/preview/commit/query contracts; Core remains independent of EF and CSV libraries.
- CsvHelper positional CSV parser and System.Text.Json parser. Blank/duplicate headers remain positional; quoted embedded-newline rows retain physical line spans.
- SHA-256 verification before preview and again at commit; configurable upload-size bound; safe file names; originals stored under ignored `App_Data/import-evidence/<sha256>/`.
- Read-only preview with adapter diagnostics, row eligibility and duplicate-import indication. Commit is transactionally stored with raw rows, findings, and mapped canonical records.
- Adapters: synthetic predictions with explicit revision links/reasons, synthetic experiments with raw/normalized measurements and replicate IDs, explicit-field historical nominations, and a raw-only CACHE CSV adapter for the observed two CSV formats.
- CACHE raw-only import retains repeated records and positional raw values with R19 unresolved mapping findings. It never creates CACHE prediction, nomination or experimental records.
- Minimal API endpoints for preview, commit, import list/detail and findings; local loopback protection; Problem Details for handled errors; OpenAPI in Development.
- `Imports.http`, synthetic prediction CSV and synthetic experiment JSON samples.
- Fixed row-level mapping rejection so entities created while resolving a bad row are detached rather than persisted as unreferenced master data.
- SQLite migration `20261203170323_AddImportIngestionEvidence` applied; its SQLite table rebuild removed the `ImportBatches` protection triggers, so `20261203180000_RestoreImportBatchTriggers` was added and applied. Both import-batch triggers have been verified present.

### Phase 3 test/verification status

- `dotnet restore --source https://api.nuget.org/v3/index.json`: succeeded.
- `dotnet build --no-restore`: succeeded with 0 warnings and 0 errors. A first post-smoke build briefly failed because the running Web host locked output binaries; after stopping that specific process, the clean build passed.
- `dotnet test --no-build --no-restore`: 43 passed, 0 failed, 0 skipped (37 prior tests plus 6 focused ingestion tests).
- `dotnet ef migrations list`: all three migrations are applied to the local development database. The local schema has 22 domain tables and 20 protection triggers, including both ImportBatches triggers.
- Development Web API smoke: app started on loopback; `/openapi/v1.json` returned 200 and listed all five import routes. Import API list/detail/findings returned persisted data; missing-batch lookup returned 404; duplicate batch commit returned 409 Problem Details.
- Both checked-in synthetic sample files were previewed and committed through the HTTP API: one prediction and three experimental replicate rows, all classified `Synthetic`, with no rejected rows.
- Actual CACHE source files were previewed and committed to an isolated temporary database, then that temporary database/evidence was removed. Main CSV: 5,967 raw rows, 0 canonical mapped, 5,967 staged-only, 0 rejected. Round 1 progression CSV: 73 raw rows, 0 canonical mapped, 73 staged-only, 0 rejected. The database held 6,040 raw records and 6,046 findings; it contained no predictions, nominations, experiments, compounds or research programs. Dataset and batches were classified `PublicHistorical`.
- All six local public CACHE source-file sizes and SHA-256 values still match [SourceMapping.md](SourceMapping.md). Source files remain under ignored `data/raw/cache1/`.

### Scientific boundaries and assumptions

- Synthetic input files must be explicitly classified as synthetic; their provider/model strings are user-supplied records, not real model outputs.
- CACHE file names, delimiter, encoding and header rows are based on inspected source files. Repeated participant/CACHE-ID row grain, assay semantics, identifier namespace review and normalized scientific outcomes remain unresolved.
- CACHE is intentionally raw-only; the current import cannot claim a complete historical nomination or experimental-result mapping.
- Molar normalization remains limited to supported concentration units and preserves original text/value/unit. No model timestamps, values, experimental outcomes, nomination status or inactive labels are inferred.
- `AvailableAt` and `PredictedAt` stay null unless supplied. Import time is a separate system timestamp.
- The database commit is transactional; original evidence file write happens before the DB transaction and may remain unreferenced if database persistence fails. A future retention/reconciliation policy is unresolved.
- Local SQLite integrity guards do not constitute tamper-proof storage or regulatory compliance.

### Phase 3 completion and scientific follow-up

- Full build/test and API/OpenAPI smoke validation completed, as recorded above.
- Both actual CACHE CSVs were exercised in temporary databases with counts, R19 findings, classifications and absence of canonical records verified.
- Exact Phase 3 verification/package evidence is recorded above.
- Obtain domain review for repeated participant/CACHE-ID rows, field semantics, identifier namespace and assay interpretations before any canonical CACHE mapping.
- Phase 4 scientific validation was followed by Phase 5 reconciliation below. Metrics, evidence reports and UI pages remain later work.

### Phase 3 packages

| Package | Version | Project | Purpose |
|---|---:|---|---|
| CsvHelper | 33.1.0 | Infrastructure | Positional CSV parsing. |
| Microsoft.AspNetCore.OpenApi | 10.0.15 | Web | Built-in OpenAPI document generation. |

## Phase 4 — Deterministic scientific validation

### Completed implementation

- Reviewed existing requirements, architecture, domain/evidence model, adapters, normalizer, migrations, tests and the local CACHE source/guidance. Phase 3's verified baseline was 43 tests. Intermediate unfinished Phase 4 compile errors were corrected before further verification.
- Added the independent Core validation contracts/engine and V01-V13 version `1.0`: raw-only evidence, classification isolation, source-namespaced compound identity, protein/construct identity, existing pair identity, endpoint/scale, assay/protocol, measurements/status/censoring, replicates, model metadata/revisions, chronology, missing outcomes and repeated source content.
- Kept KD/KI/IC50/EC50 distinct; added explicit negative-log concentration conversion with inequality reversal and no original evidence changes. Zero/negative logarithmic values and zero percentages are not treated as invalid absolute concentrations.
- Added validation service using context factory and transactions; exact input snapshot/hash includes rule-relevant mutable metadata. Existing linked partners outside a filter remain visible to isolation checks. Preview performs no writes; run appends distinct immutable runs/findings atomically.
- Reused ValidationFinding and ReviewDecision. Run findings retain rule/evidence/action/plan references, and review acceptance cannot waive hard blocks. Prior import findings and scientific evidence are preserved.
- Added six loopback-only validation routes, filters, OpenAPI metadata, Problem Details and [Validation.http](../src/MoleculeBridge.Web/Validation.http).
- Strengthened ingestion regressions for classification rollback, actual importer failure after raw staging, concurrent duplicate commit and JSON object property ordering/missing/extra fields. Fixed positional JSON object misbinding; synthetic adapter versions are now `/2`. Prior `/1` imports remain unchanged.
- Added the source-position/example/definition/confidence/transformation/review/use-case matrix to [SourceMapping.md](SourceMapping.md). No canonical CACHE adapter mapping was introduced.

### Actual verification

| Verification | Observed result |
|---|---|
| `dotnet restore` | All four projects succeeded/up-to-date using repository-approved public nuget.org configuration. No new Phase 4 packages. |
| `dotnet build --no-restore` | Succeeded, 0 warnings, 0 errors. |
| `dotnet test --no-build --no-restore` | **89 passed, 0 failed, 0 skipped**; 43 prior tests retained plus 46 new validation/conversion/persistence/ingestion cases. Includes an out-of-program historical partner that cannot be hidden by selecting a synthetic program. |
| `dotnet ef database update --no-build --project src\MoleculeBridge.Infrastructure --startup-project src\MoleculeBridge.Web` | Applied both Phase 4 migrations to the existing Phase 3 development database without deleting or recreating it. |
| `dotnet ef migrations list --no-build ...` | Five applied migrations, none pending. The missing validation migration was successfully applied although its ID sorts before the previously applied trigger-restoration migration. |
| `dotnet ef migrations has-pending-model-changes --no-build ...` | No model changes since last migration. |
| SQLite clean migration tests and existing DB inspection | 23 domain tables; **24 protection triggers**, including both original ImportBatches triggers. `foreign_key_check` empty; `integrity_check` = `ok`. |
| Development host / OpenAPI | Home returned 200; OpenAPI contained all six validation routes; rule endpoint returned 13 rules. Used an isolated temporary database/evidence directory on loopback. |
| Validation API smoke | Read-only preview confirmed by before/after DB counts; run returned 201; run lookup, list/detail, program/rule/severity/classification filters succeeded. Missing scope, invalid classification and take=201 returned 400; absent run/finding returned 404. |
| Source preservation | All six original public CACHE SHA-256 values match the existing manifest. No source download or local source file was modified. |

Migration diagnostics are **not zero**: EF logged two `30200` warnings about SQL operations while the SQLite findings-table rebuild was pending, and one `20410` warning about nontransactional `PRAGMA foreign_keys = 0`. The migrations completed; clean/upgrade paths, retained protection triggers, database integrity and foreign keys were then verified. The follow-up findings-trigger migration is deliberately after the table rebuild. A SQLite migration interrupted during a rebuild can need manual recovery; back up the exact development database before future schema changes. These are migration/runtime diagnostics, distinct from the clean compiler build.

The first new assay-target test failed because its copied test target retained the original GUID. Giving the distinct target a distinct GUID corrected the fixture; the regression then passed. API harness retries corrected a reserved PowerShell variable name and an expected commit status (the existing import endpoint correctly returns 201, not 200); neither required weakening an application check.

### Synthetic validation results

The persisted deterministic `SYN-DEMO` fixture was validated with frozen plan v1 through both preview and run:

| Outcome | Findings |
|---|---:|
| Passed | 15 |
| Warning | 1 |
| Blocked | 4 |
| ReviewRequired | 31 |
| NotApplicable | 12 |
| **Total** | **63** |

Overall outcome: **Blocked**, intentionally exercising incompatible fixture evidence. Four blocks were two V04 target conflicts, one V06 endpoint conflict and one V07 method conflict. Many review findings are expected source-asserted identities, missing construct/model/timeline metadata, non-measured results or unstructured plan context. The 12 NotApplicable findings comprise 11 nominations (not numerical predictions) and one percentage result (not molar).

Preview left the database at 0 validation runs / 4 legacy findings / 11 predictions / 13 results / 3 hand-authored associations. Run produced 1 validation run / 67 total findings while those scientific/association counts remained unchanged. Preview and run input hashes matched. These are finding counts, not compound counts, quality scores, scientific validation claims or model-performance metrics.

### Historical CACHE verification and scientific decision

Both actual CSVs were imported and validated independently in the isolated smoke database:

| Source | Raw rows | Canonical additions | Passed | Warning | Blocked | ReviewRequired | NotApplicable |
|---|---:|---:|---:|---:|---:|---:|---:|
| Main CSV | 5,967 | 0 | 0 | 0 | 0 | 5,967 | 0 |
| Round 1 progression CSV | 73 | 0 | 0 | 0 | 0 | 73 | 0 |

All findings were V01 mapping review. The main preview returned 200 entries and a truncation flag; its persisted run retained all 5,967 findings. Intentionally requesting Synthetic mode for a historical batch produced an isolation block. Canonical fixture counts remained 12 compounds / 11 predictions / 11 nominations / 13 experiments; no historical evidence was joined to synthetic results. Smoke host was stopped and temporary DB/evidence cleaned after verification.

The source supports SPR method/endpoint/unit observations, raw identity/structure annotations, distinct DLS/DSF/NMR quality evidence, date-only context, a published advancement subset and method-level expert rankings. It does not yet support an adjudicated complete canonical nomination-to-outcome demonstration. Repeated-row/round grain, namespace/linkage, exact construct, progression assay units, curated/original relationships and outcome/quality policy require scientist/source review. No numerical model output, version or prediction timestamp was inferred. Historical replay remains retrospective.

### Phase 4 database changes and files

- Added table `ValidationRuns` and expanded `ValidationFindings` with run/plan/compound/nomination/target/model references, rule metadata, outcome, action, typed evidence JSON and per-run finding key/index.
- Migrations: [AddScientificValidationPersistence](../src/MoleculeBridge.Infrastructure/Persistence/Migrations/20261203173445_AddScientificValidationPersistence.cs), its generated Designer, updated model snapshot, and [ProtectValidationFindings](../src/MoleculeBridge.Infrastructure/Persistence/Migrations/20261203190000_ProtectValidationFindings.cs).
- New Core scientific files: [ValidationContracts.cs](../src/MoleculeBridge.Core/Scientific/ValidationContracts.cs), [ScientificValidationServiceContracts.cs](../src/MoleculeBridge.Core/Scientific/ScientificValidationServiceContracts.cs), [ScientificValidationEngine.cs](../src/MoleculeBridge.Core/Scientific/ScientificValidationEngine.cs), [NegativeLogConcentrationConverter.cs](../src/MoleculeBridge.Core/Scientific/NegativeLogConcentrationConverter.cs). Domain changes: [Enums.cs](../src/MoleculeBridge.Core/Domain/Enums.cs), [Evaluation.cs](../src/MoleculeBridge.Core/Domain/Evaluation.cs).
- Infrastructure: new [ScientificValidationService.cs](../src/MoleculeBridge.Infrastructure/Validation/ScientificValidationService.cs); updated [MoleculeBridgeDbContext.cs](../src/MoleculeBridge.Infrastructure/Persistence/MoleculeBridgeDbContext.cs), [EvaluationConfigurations.cs](../src/MoleculeBridge.Infrastructure/Persistence/Configurations/EvaluationConfigurations.cs), [EvidenceProtectionTriggers.cs](../src/MoleculeBridge.Infrastructure/Persistence/EvidenceProtectionTriggers.cs), [PersistenceServiceCollectionExtensions.cs](../src/MoleculeBridge.Infrastructure/Persistence/PersistenceServiceCollectionExtensions.cs), [ScientificSourceFileParser.cs](../src/MoleculeBridge.Infrastructure/Ingestion/ScientificSourceFileParser.cs) and [ScientificDataAdapters.cs](../src/MoleculeBridge.Infrastructure/Ingestion/ScientificDataAdapters.cs).
- Web: [ValidationEndpoints.cs](../src/MoleculeBridge.Web/Api/ValidationEndpoints.cs), [ValidationApiContracts.cs](../src/MoleculeBridge.Web/Api/ValidationApiContracts.cs), [Validation.http](../src/MoleculeBridge.Web/Validation.http), updated [Program.cs](../src/MoleculeBridge.Web/Program.cs).
- Tests: new [ScientificValidationEngineTests.cs](../tests/MoleculeBridge.Tests/Scientific/ScientificValidationEngineTests.cs) and [ScientificValidationServiceTests.cs](../tests/MoleculeBridge.Tests/Persistence/ScientificValidationServiceTests.cs); updated [ConcentrationNormalizerTests.cs](../tests/MoleculeBridge.Tests/Scientific/ConcentrationNormalizerTests.cs), [DatabaseMigrationTests.cs](../tests/MoleculeBridge.Tests/Persistence/DatabaseMigrationTests.cs), [ScientificImportServiceTests.cs](../tests/MoleculeBridge.Tests/Ingestion/ScientificImportServiceTests.cs).
- Documentation: new [ScientificValidationRules.md](ScientificValidationRules.md); updated [Architecture.md](Architecture.md), [DataDictionary.md](DataDictionary.md), [SourceMapping.md](SourceMapping.md), [Decisions.md](Decisions.md), this log and [README](../README.md).

No new package was needed. Verified resolved versions remain EF Core SQLite/Design and ASP.NET Core OpenAPI 10.0.15, CsvHelper 33.1.0, xUnit 2.9.3, Microsoft.NET.Test.Sdk 17.14.1, xunit.runner.visualstudio 3.1.4 and coverlet.collector 6.0.4. No files were committed or pushed; the initial repository remains untracked, so this is a phase-specific implementation manifest rather than a Git baseline diff.

### Remaining blockers and next phase

- Scientific gates are listed in [ScientificValidationRules.md](ScientificValidationRules.md#scientific-decisions-still-required) and the [mapping matrix](SourceMapping.md#phase-4-scientific-mapping-matrix). In particular, unstructured plan assay context cannot confirm full protocol equivalence; no numerical comparison should proceed on an endpoint-family pass alone.
- The supplied C# Dev Kit diagnostic requires SDK **10.0.400+**. Installed/selected CLI SDK is **10.0.203** and all CLI verification passed. No SDK installation, extension downgrade or pin to an unavailable SDK was performed on the shared machine. Editor compatibility remains unresolved pending an approved tooling update.
- Local review actors/audits are unauthenticated and SQLite guards are not tamper-proof or regulatory compliance.
- At the Phase 4 boundary, explicit reconciliation was the recommended next step; Phase 5 has since implemented the bounded workflow below. Do not start performance metrics, dashboards or reports until evidence/compatibility decisions are supported.
- **Phase 4 stopped at its boundary.** Phase 5 follows as a separate requested step; no Phase 4 code performed automatic matching.

## Phase 5 — Deterministic evidence reconciliation

### Completed implementation

- Added independent Core reconciliation request/result contracts and deterministic engine. Prediction and nomination workflows remain separate; nomination evidence never becomes a numerical prediction.
- Candidate associations use the same canonical compound ID or shared source-dataset/namespace/external-ID identity. Shared identifiers must be reviewed for a verified match; conflicts block; incomplete identity requires review. Unrelated identifier conflicts cannot create a pair.
- Preserved candidate multiplicity, experimental replicates, explicit unmatched records and raw-only exclusions. No replicate is selected or averaged. Superseded predictions remain in the snapshot and are represented as excluded records under `CurrentOnly`.
- Reused the versioned Phase 4 scientific validation rules for target, endpoint, assay, measurement, model and timeline findings. Added separate eligibility states and explanations for absolute error, ranking, experimental-outcome interpretation and prospective timing. Missing/pending/failed/unavailable observations remain unknown, not inactive.
- Added `ReconciliationRun`, result-to-run linkage, exact input snapshot/hash, plan and rule/policy/engine versions, workflow/revision/classification context, counts at explicit grains, and append-only SQLite/EF protections. A repeated hash is reported but creates a new run.
- Added migration `20261203200000_Phase5Reconciliation` and post-rebuild trigger migration `20261203201000_ProtectReconciliationEvidence`; the local development DB was updated in place without deletion/recreation.
- Added six loopback-only `/api/reconciliation` endpoints, DTOs, OpenAPI metadata, paginated queries and [Reconciliation.http](../src/MoleculeBridge.Web/Reconciliation.http).
- Added [ReconciliationEngine.md](ReconciliationEngine.md) and [HistoricalEvaluationFeasibility.md](HistoricalEvaluationFeasibility.md); updated schema/data dictionary, architecture, decisions, validation rule context and README. CACHE remains raw-only.

### Verification

| Verification | Observed result |
|---|---|
| `dotnet restore` | Succeeded; projects were up-to-date using the repository-approved source configuration. No package manifests changed and no packages were added. |
| `dotnet build --no-restore` | Succeeded; **0 warnings, 0 errors**. |
| `dotnet test --no-build --no-restore` | **93 passed, 0 failed, 0 skipped**. Includes four focused `ScientificReconciliationServiceTests` against temporary SQLite databases and migration/schema checks. |
| `dotnet ef database update --no-build --project src\MoleculeBridge.Infrastructure --startup-project src\MoleculeBridge.Web` | Applied both Phase 5 migrations to the existing local database without resetting it. EF emitted a SQLite non-transactional `PRAGMA foreign_keys = 0` warning for the rebuild migration; migration completed successfully. |
| `dotnet ef migrations list --no-build ...` | Seven migrations applied; none pending. `dotnet ef migrations has-pending-model-changes` reported no model changes. |
| SQLite migration tests | 24 domain tables, 26 evidence-protection triggers, all expected reconciliation run/result tables and update/delete triggers; no schema/model mismatch. |
| Isolated Development host / OpenAPI | Home returned 200; OpenAPI returned 200 and contained all six reconciliation routes. The host used a temporary, seeded synthetic database under the session directory. |
| Reconciliation API smoke | Preview returned 15 candidate results and left persisted run counts unchanged; run returned 201; repeated run reported duplicate input; run and result list/detail queries succeeded. Nomination preview returned no prediction ID and marked absolute-error eligibility `Ineligible`. Missing run returned 404. |
| Public source preservation | All six CACHE file SHA-256 values were recomputed and matched [SourceMapping.md](SourceMapping.md); no source file changed. |
| Cleanup | The smoke host was stopped by its PID; the temporary database and smoke directory were removed. The user's existing local database was preserved and migrated in place. |

The clean build has no compiler warnings. SQLite migrations can emit EF `30200` warnings around SQL during table rebuilds and `20410` warnings for nontransactional `PRAGMA foreign_keys = 0`; these are migration diagnostics, not build warnings. The isolated clean-start smoke applied the existing migrations and completed despite those warnings. Back up the exact local database before future migrations; do not delete `App_Data`, which may also contain source evidence.

### Packages, assumptions and remaining work

- No Phase 5 package was added. Existing relevant versions remain EF Core SQLite/Design 10.0.15, `dotnet-ef` 10.0.15, ASP.NET Core OpenAPI 10.0.15, CsvHelper 33.1.0, xUnit 2.9.3, Microsoft.NET.Test.Sdk 17.14.1, xunit.runner.visualstudio 3.1.4 and coverlet.collector 6.0.4.
- No historical CACHE predictions, model scores, prediction times, canonical nominations or experimental outcomes were synthesized. Historical replay is retrospective; current CACHE sources remain raw-only.
- Cross-compound associations require reviewed identifiers in the same source dataset namespace; a source label or structure similarity is not an identity decision. Endpoint-family conversion does not establish protocol equivalence. Missing, censored, non-measured, and out-of-scope evidence is never converted to an inactive label.
- No performance metric, threshold decision, replicate aggregation, ROI result, prospective-validity claim, dashboard, evidence report or runtime AI was added.
- Remaining scientific work: domain/source review of CACHE row grain, identifiers, nomination/round links, construct/accession, assay/protocol, endpoint units, censoring, replication and cohort completeness. The source remains unsuitable for an asserted historical model-performance denominator until those issues and individual prediction evidence are resolved; see [HistoricalEvaluationFeasibility.md](HistoricalEvaluationFeasibility.md).
- The existing editor prerequisite remains: the supplied C# Dev Kit diagnostic requires .NET SDK 10.0.400+, while CLI validation uses installed SDK 10.0.203. No shared-machine SDK or extension change was made. Local SQLite protections remain accidental-overwrite guards only, not tamper-proof storage or regulatory compliance.
- Recommended next step: scientific/source review of CACHE row grain, assay and cohort semantics before any historical adapter is considered. Any dashboard or real model integration should be separately scoped and must preserve the evidence and classification boundaries.

## Phase 6 — Deterministic scientific evaluation

### Completed implementation

- Added the Core evaluation contracts and deterministic engine for MAE, RMSE, signed mean error, Pearson, Spearman, nomination outcome coverage, and prediction-workflow classification metrics. Metrics report denominators, included/excluded result IDs, population keys and explicit N/A reasons. Non-finite results remain unavailable.
- Requires exact eligible prediction/measurement pairs for continuous metrics; reverses lower-is-better ranking scores and uses average ranks for Spearman ties. No replicate averaging, censored-value substitution or missing-result-to-inactive inference.
- Added explicit threshold and complete-cohort gating. A nomination denominator is unavailable if plan completeness is undeclared or any nomination lacks compound identity. Censored measurements are classified only when their bound proves the threshold outcome.
- Evaluation preview consumes only persisted reconciliation snapshots and is read-only. Persisted runs/inputs retain exact plan and reconciliation references, classifications, versions, hashes, and inclusion/exclusion reasons. Repeated inputs create separate immutable runs.
- Baselines require the same frozen plan row/version, classification, workflow, program/cycle and per-metric exact population keys, plus a nonblank frozen-plan `baselineBudgetKey`. The result is candidate-minus-baseline and descriptive only.
- Added a JSON evidence-manifest route containing exact evaluation/reconciliation references and hashes plus available import checksum, file, sheet, row and column information. It does not expose local paths or copy raw evidence.
- Added seven loopback-only `/api/evaluations` routes and [Evaluation.http](../src/MoleculeBridge.Web/Evaluation.http).
- Added [PerformanceEvaluation.md](PerformanceEvaluation.md) and [MLIntegrationPlan.md](MLIntegrationPlan.md); updated schema, data dictionary, decisions and README. No model/library, CACHE mapping, dashboard, cloud dependency or package was added.
- Added the `Phase6EvaluationReconciliationLink` migration and a follow-up trigger restoration migration. SQLite rebuilt `EvaluationRuns` when adding the foreign key and dropped its append-only triggers; the follow-up migration restores them.
- Added a regression test ensuring a declared-complete nomination cohort with an unresolved compound identity cannot produce an understated denominator.

### Verification

| Verification | Observed result |
|---|---|
| `dotnet --version` | .NET SDK **10.0.203**, selected by repository `global.json`. |
| `dotnet build` | Succeeded; **0 warnings, 0 errors**. |
| Focused evaluation engine/service tests | **8 passed, 0 failed, 0 skipped**. |
| `dotnet test --no-build` | **101 passed, 0 failed, 0 skipped** across the test project. |
| EF tool and migrations | `dotnet-ef` **10.0.15**. Nine migrations discovered and applied; no pending migrations and `has-pending-model-changes` reported no model changes. Existing local database was updated in place, not deleted or recreated. |
| Migration diagnostics | Applying the SQLite FK rebuild emitted EF `20410` for non-transactional `PRAGMA foreign_keys = 0`; migration completed. Build had no warnings. |
| Migration tests | **24 domain tables**, **26 protection triggers**, including both `EvaluationRuns` append-only triggers; no pending model changes. |
| Isolated Development host | Home and OpenAPI returned **200**. OpenAPI listed all seven evaluation routes. Host used a temporary, seeded synthetic SQLite database. |
| Evaluation API smoke | Created a synthetic reconciliation run; preview succeeded; persisted evaluation returned `Completed`; metrics endpoint returned nine named metrics, all correctly N/A for the fixture's review-required/ineligible associations. Evidence export returned **200**, with 34 input references and 20 source-file checksum references. Baseline returned unavailable with `BASELINE_BUDGET_NOT_RECORDED`. Run detail/list succeeded. |
| Cleanup and data preservation | Stopped the temporary host and removed only the named smoke database/sidecars. Existing local database and downloaded CACHE files were preserved. |

### Package versions, assumptions and remaining work

- No packages were added or installed for Phase 6. Resolved direct references include EF Core SQLite/Design **10.0.15**, `dotnet-ef` **10.0.15**, ASP.NET Core OpenAPI **10.0.15**, CsvHelper **33.1.0**, `Microsoft.NET.Test.Sdk` **17.14.1**, xUnit **2.9.3**, xUnit VS runner **3.1.4**, and coverlet **6.0.4**. The ASP.NET Core app asset reference resolves to **10.0.7**.
- The repository NuGet configuration clears machine sources and permits nuget.org only; no package source was changed.
- Synthetic threshold and cohort completeness are fixture plan policies, not scientific recommendations. Existing source/assay metadata leaves reconciliation candidates review-required or blocked, so API metrics are correctly N/A; direct Core golden tests exercise valid math.
- Historical CACHE files remain raw-only. They do not provide individual model predictions/timestamps or a reviewed complete potency denominator, so no historical performance claim is made.
- Open scientific questions remain: CACHE repeated-row grain and identifier linkage, target/construct/accession, assay/protocol equivalence, endpoint units, censoring, replicate aggregation, and prospective cohort policy. See [HistoricalEvaluationFeasibility.md](HistoricalEvaluationFeasibility.md).
- The existing C# Dev Kit editor requirement of SDK 10.0.400+ remains unresolved; CLI builds/tests use installed SDK 10.0.203. SQLite protections are safeguards against accidental changes, not tamper-proof storage or regulatory compliance.

## Phase 7 — Local Delaney ESOL molecular-property workflow

### Implemented

- Added a provisional adapter for the expected named-column Delaney ESOL CSV schema. It retains raw source rows and maps measured log-solubility to a target-independent `LogSolubility` observation. No CACHE adapter behavior or CACHE source data was changed.
- Added deterministic C# training-mean and KNN models with identity-grouped train/validation/test assignment, training-only standardization, validation-MAE K selection, source/training/model fingerprints and test-partition-only prediction outputs. The published ESOL prediction is retained only as source evidence and is not trained on or evaluated.
- Added local-file workflow orchestration through existing import, reconciliation and frozen-plan evaluation services, exposed via loopback-only `POST /api/molecular-properties/run`. The endpoint requires a frozen public-historical LogSolubility plan and records the source/prediction imports and evaluation runs.
- Added property-aware validation, reconciliation and metric behavior and an SQLite migration for molecular-property context/origin support. Synthetic golden coverage exercises persisted validation, reconciliation and evaluation without treating its numbers as ESOL results.
- Updated the source map, development progress, decisions, README and modeling documentation. No dependencies were installed and no external source file was fetched.

### Source and scientific limits

- No ESOL CSV or source documentation was supplied. The actual headers, version, checksum, license, attribution and descriptor definitions remain unverified. The expected column mapping is provisional; see [SourceMapping.md](SourceMapping.md).
- No real-data model run or performance result exists. Do not redistribute a source file or make a performance claim before verifying source documentation and attribution.
- The endpoint is aqueous solubility, not potency. CACHE stays raw-only; synthetic and public-historical records are not aggregated.
- A deterministic historical holdout is not prospective validation. Unknown assay context, dates and qualifiers remain unknown.
- The former ChEMBL/Python route remains blocked and out of scope; see D-032 in [Decisions.md](Decisions.md).

### Verification

- `dotnet test tests\MoleculeBridge.Tests\MoleculeBridge.Tests.csproj`: **113 passed, 0 failed, 0 skipped**, including the synthetic SQLite workflow, migration/append-only checks, endpoint response contract, optional ESOL prediction handling and non-test-partition rejection.
- `dotnet build`: succeeded, **0 warnings and 0 errors**.
- `dotnet ef migrations has-pending-model-changes`: no model changes pending.
- Migration upgrade ran successfully against a temporary copy of the existing local database; all **12 migrations** applied, with the established **24 domain tables** and **26 protection triggers**. The original local database was not changed. EF emitted its SQLite warning that the migration's `PRAGMA foreign_keys = 0` operation executes outside a transaction during table rebuild; migration completed successfully and trigger integrity tests passed.
- The Development web app started against the migrated temporary database at `http://127.0.0.1:5187`. OpenAPI listed `/api/molecular-properties/run`; an invalid multipart request returned HTTP 400 with an `Invalid molecular-property request` problem response. The plain-HTTP smoke request emitted the existing HTTPS-redirection warning because no HTTPS port was configured. The app and temporary database were stopped/removed after verification.
- No packages were added or installed. SDK selected by `global.json`: **10.0.203**. Repository NuGet policy remains public nuget.org only.

The user-supplied ESOL file remains unavailable, so no real-data workflow run, metric, source checksum, exact source version, license or attribution has been verified. No CACHE or synthetic data were substituted for it.

### Remaining work and next step

Obtain a user-approved local ESOL CSV with its source documentation. Verify headers, source version, checksum, license/attribution, descriptor definitions and any available assay/qualifier metadata; then run the workflow under an exact frozen LogSolubility evaluation plan. Do not report real-data metrics before those gates are met. The ChEMBL/Python route remains blocked and is not part of this phase.

## Phase 8 - Functional UI verification (complete)

### Scope and corrections

Continued the existing Blazor Interactive Server application without recreating the solution, changing dependencies, adding migrations or implementing Phase 9. The Development host uses ignored `App_Data\moleculebridge-phase8-demo.db`; the original database and evidence were preserved.

- Dashboard now distinguishes completed metric reports from the legacy `Created` input-only fixture snapshot and displays actual latest metrics, exact-pair coverage, scientific exceptions and frozen-plan baseline availability.
- Evidence browsing now filters before stable pagination. Raw inspection includes original positions, hashes, full batch checksums and persisted findings.
- Validation adds severity/outcome/rule filters and full finding/evidence details; selected-run and classification changes clear stale scope.
- Reconciliation distinguishes candidate pairs from compound counts, shows unmatched/ambiguous/eligibility details, and resolves imported batches through persisted evidence scope when batch-level program/cycle IDs are null.
- Evaluation synchronizes charts/details with the inspected run, clears legacy/stale output, limits baselines to separate completed runs and reports an explicit legacy-baseline error. JSON download reuses the existing attachment endpoint so classification and evidence-role enums match its readable string contract.
- Model Registry distinguishes implemented algorithms from actual fitted versions and fixed synthetic fixture outputs; missing ESOL prerequisites remain blocking.
- The native file picker is reset after commit, fixing disabled preview when the same file is selected again. Existing styles were preserved with wrapping/minimum-width corrections.
- Synthetic mappings advance to `/3` for explicit optional namespace/property context; Assay remains the default. Added only clearly synthetic companion samples and focused regression coverage. No chronology rule, identity review or historical mapping was weakened.

Completion changes are in the six [page components](../src/MoleculeBridge.Web/Components/Pages/), [WorkspaceQueryService.cs](../src/MoleculeBridge.Web/Services/WorkspaceQueryService.cs), [app.css](../src/MoleculeBridge.Web/wwwroot/app.css), [ScientificDataAdapters.cs](../src/MoleculeBridge.Infrastructure/Ingestion/ScientificDataAdapters.cs), [ScientificEvaluationService.cs](../src/MoleculeBridge.Infrastructure/Validation/ScientificEvaluationService.cs), the two [synthetic-property samples](../samples/imports/), and related [ingestion](../tests/MoleculeBridge.Tests/Ingestion/ScientificImportServiceTests.cs), [workspace](../tests/MoleculeBridge.Tests/Persistence/WorkspaceQueryServiceTests.cs), [golden-fixture](../tests/MoleculeBridge.Tests/Persistence/SyntheticPropertyGoldenSeederTests.cs) and [evaluation](../tests/MoleculeBridge.Tests/Persistence/ScientificEvaluationServiceTests.cs) tests. The [test project](../tests/MoleculeBridge.Tests/MoleculeBridge.Tests.csproj) copies the samples; no package references changed. README, this log, Decisions and SourceMapping were updated.

### Actual page verification

| Page | Browser result |
|---|---|
| Dashboard `/` | Synthetic/PublicHistorical switching verified. Independent SQLite queries agree with all KPIs. Latest completed run, MAE/RMSE, 6/6 coverage, 15 unresolved scientific exceptions and N/A baseline explanation render. |
| Data Workspace `/workspace` | Source selection/history, predictions/experiments, raw inspection, search/type filters, pagination, CSV/JSON upload, preview/commit, findings and duplicate blocking verified. `PROPERTY` + experiments yielded 12 results, 10 on page one and two on page two. Same-file reselection now produces duplicate preview. |
| Model Registry `/models` | Four actual synthetic versions displayed, including the fixed TrainingMean fixture and explicitly missing metadata. Registry and Model Center tabs work. TrainingMean/KNN implementation and absent fitted KNN are explained. Both real-data buttons remain disabled; no synthetic training action is offered. |
| Validation `/validation` | Imported-observation preview and persisted run returned six Passed findings. Severity/outcome/rule filters, history, full evidence IDs, finding details and 13-rule descriptions verified. Filtering the excluded reconciliation's run to V11 + Blocked returned six findings; PublicHistorical clears selected run/details. |
| Reconciliation `/reconciliation` | Program/cycle/batches/plan and explicit record selection work. Eligible preview and persisted run returned six matched/absolute-error-eligible pairs. A five-observation read-only preview returned five candidate pairs/matches and one unmatched prediction. Newly imported predictions returned six incompatible V11 pairs, zero eligible. History/detail inspection and empty-scope disabled actions verified. |
| Performance & Evidence `/evaluation` | Complete preview/persist/inspect workflow, nine metric outputs with reasons, two real-input SVG charts, legacy-run handling, strict baseline N/A and actual downloaded JSON verified. PublicHistorical clears export/metrics/charts and disables execution with explicit empty states. |

Primary navigation and workflow links were exercised. The final fresh six-route audit returned **HTTP 200 for every route**, **zero console/page errors**, **zero failed requests**, **no visible Blazor error banner**, and **no document overflow** at **1440x1000** and **390x844**. Old WebSocket disconnect entries from intentional server restarts were not counted as fresh workflow failures. The existing HTTP-only HTTPS-redirection runtime warning remains; it is not a build warning.

Full-page screenshot artifacts: `phase8-dashboard.png`, `phase8-workspace.png`, `phase8-models.png`, `phase8-reconciliation.png`, `phase8-validation.png`, `phase8-evaluation.png`. All six saved files were verified present and are delivered with the session report, outside the repository. The actual downloaded JSON is `evaluation-4a17da8283a24c2d8b859bdf9acb3ee1-evidence.json`.

### Actual end-to-end workflow and numerical evidence

The complete eligible browser sequence was **Import -> Validation -> Reconciliation -> Evaluation -> JSON download**. No manual API calls or database edits were used to complete it.

| Record | Persisted ID / result |
|---|---|
| Uploaded observations, `synthetic-experiments/3` | `585faca6-b481-4b77-8df9-f7eaadb6f645`; six raw/mapped rows. |
| Imported-observation validation | `f075efe4-e825-4eb4-b222-eac3da78081d`; Passed, six Passed findings, no warnings/blocks. |
| Eligible reconciliation | `8a6fb3c5-3074-48c0-8545-f5d483d2c9ab`; original pre-outcome golden prediction batch + uploaded observations; six candidate/matched/absolute-error-eligible pairs, zero incompatible/unmatched/ambiguous/review-required pairs. |
| Completed evaluation | `4a17da82-83a2-4c2d-8b85-9bdf9acb3ee1`; frozen `SYN-LOGSOL-GOLDEN` v1, Synthetic. |
| Companion prediction upload | `d38ce84c-ac33-412a-87d6-3246f82a8022`; six raw/mapped rows; duplicate preview blocks another commit. |
| Correctly excluded reconciliation | `12bb2859-2cfb-4e08-a1ad-38d67f72205b`; companion predictions + uploaded 2025 outcomes; six V11-incompatible pairs, zero eligible. |

The existing small prediction CSV and three-replicate experimental JSON were also uploaded/inspected; all four sample files produced duplicate previews that disabled confirmation. A prior `/2` prediction import remains preserved; `/3` is a distinct versioned import identity, not evidence deletion.

For the eligible golden fixture, six observed table inputs are prediction **-1.0**, observation **-1.25**, unit **log10(mol/L)**. Independent arithmetic over those six browser table rows confirmed:

| Metric | Actual value / denominator / explanation |
|---|---|
| MAE | **0.25 log10(mol/L)**, n=6. |
| RMSE | **0.25 log10(mol/L)**, n=6. |
| Signed mean error | **+0.25 log10(mol/L)**, n=6; prediction minus observation. |
| Pearson | N/A; ranking n=0; `INSUFFICIENT_PAIRS_REQUIRES_AT_LEAST_2`. |
| Spearman | N/A; ranking n=0; `INSUFFICIENT_PAIRS_REQUIRES_AT_LEAST_3`. |
| Exact-pair coverage | **6/6 reconciliation candidate records (100%)**; not distinct-compound or nomination-cohort coverage. |
| Nomination/outcome coverage | N/A; `NOMINATION_WORKFLOW_REQUIRED`. |
| Classification metrics | N/A; `THRESHOLD_NOT_DEFINED`. |
| Baseline comparison | N/A against earlier completed run `ba5ea3b3-3249-44b3-a41f-a3dff4c0f340`; `BASELINE_BUDGET_NOT_RECORDED`. |

Ranking is separately gated: the target-free property model has unknown score direction and no ranking-eligible pairs. Independently, both input arrays are constant, so neither correlation is mathematically defined even if that gate were satisfied. Scatter points overlap at the same measured coordinates; no points or chart values were fabricated.

The baseline key is absent from the exact frozen plan; it was not added to manufacture a comparison. Reimported predictions retain current `RecordedAt` and are correctly blocked against already-available 2025 outcomes. Original prediction event/recording times and reviewed identities remain intact.

The actual UI attachment download was inspected on disk. Playwright's download-event wait timed out, but both attempted clicks created real files; this was a tool-event limitation, not a missing export. The retained endpoint-based download has **18 inputs**: six predictions, six observations and six derived reconciliation results, with **12 raw-source/file-checksum references**, explicit `Synthetic` classification and named roles. Every exported source batch/hash/size/name/row reference was independently checked against SQLite. Uploaded observation bytes also match the checksum-addressed stored original exactly.

- Observation SHA-256: `1ae225121f980cc9de425e9ac1386f6a0f45c65cb5af9a2a21e6dce86de5da9b`.
- Evaluation input hash: `32a401e37e9cacf89b7a421cdbd3e85fb443679c45d2d0a0f2f77fcd37df73f1`.
- Reconciliation input hash: `c68210fb4a0113fce6b4e71d60cb0a2acfe7369a6aa9feb06ebb65c0e4a3fe45`.

### Dashboard counts and verification

Initially, zero reconciliation invocations and one evaluation were expected: the seed's evaluation is a legacy `Created`, `not-implemented/fixture-only` input snapshot with no computed metric report. It is no longer presented as a completed evaluation. After browser verification, independently checked Synthetic KPIs are:

- Programs **3**, compounds **19**, nominations **11**, predictions **25**, experimental observations **28**, registered model versions **4**.
- Open findings **214**, including informational/Passed checks; separately, unresolved non-informational scientific exceptions **15**, including unknown outcomes. These are finding records, not distinct compounds.
- Reconciliation runs **3**, completed evaluations **2**, analysis KPI **5**. One additional legacy input-only evaluation is explained separately.
- PublicHistorical mode counts **0** throughout this isolated demo; no historical records were substituted.

| Final verification | Actual result |
|---|---|
| `dotnet build` | Succeeded, **0 warnings, 0 errors**; SDK **10.0.203**. |
| `dotnet test --no-build` | **122 passed, 0 failed, 0 skipped**. |
| EF pending-model check | No model changes since last migration. No Phase 8 migration was created. |
| Isolated demo SQLite | `integrity_check = ok`, zero foreign-key violations, **12 applied migrations**, **24 domain tables**, **26 protection triggers**. |
| Original SQLite | `integrity_check = ok`, zero foreign-key violations; preserved at **9 migrations**, **24 tables**, **26 triggers**. SHA-256 unchanged: `a8a5329bdd705211ded58ac13a181a4e5d9373382c201e9faa52420f0a841f5e`. |
| Source/evidence preservation | Both database paths are ignored. All six downloaded CACHE file hashes still match SourceMapping; source artifacts and revision protections were not removed or altered. |
| Dependencies | None added/installed; existing approved nuget.org-only configuration retained. |
| Application readiness | Development app restarted successfully and remains responsive at `http://localhost:5225`. Startup instructions are in [README](../README.md). |

An initial independent exception-count SQL check omitted null outcomes and failed its assertion. Correcting the **read-only verification query** to match EF's nullable comparison semantics produced the expected 15; no application rule/data change was needed.

### Evidence-retaining re-verification pass

All checks were re-run with retained logs (build, test, EF pending-model, SQLite integrity, metric recompute and evidence inspection), and fresh screenshots were taken. Only two text defects were corrected: dashboard singular/plural wording for legacy evaluation records, and a garbled workspace sentence explaining V11 reimport exclusion.

- Six routes: HTTP 200, expected headings, **zero console errors**, no Blazor error banner and no document overflow. Fresh full-page screenshots were taken after the fixes.
- Validation run `d94958de-6c13-465e-959d-2312a428960e`, scoped to the reimported prediction batch: overall **Blocked**, 48 passed, 0 warnings, 6 V11 blocks. This is the correct behavior and was not weakened.
- Reconciliation preview with the reimported batch: 6 candidate pairs, all V11-incompatible. Reconciliation run `1b69c22c-dc3b-44a8-bd4c-67436b70cbe2` with the pre-outcome "held-out examples" batch: **6 matched/eligible** pairs, `EXACT_REVIEWED_IDENTITY_MATCH`.
- Evaluation run `0f4b8e6e-63ac-4036-aa7e-ee759251b594`: MAE **0.25**, RMSE **0.25** and SME **+0.25** log10(mol/L), n=6. Pearson/Spearman N/A, coverage 6/6, baseline N/A. These agree with an independent SQLite recompute.
- Evidence manifest from the UI link endpoint: HTTP 200 `application/json` attachment containing 18 included inputs (6 Prediction, 6 ExperimentalResult, 6 ReconciliationResult), classification `Synthetic`. The source checksums `1ae22512…` (observations JSON) and `869b9e72…` (predictions CSV) match; the observation hash equals the on-disk sample file's SHA-256.
- Demo DB now holds 4 reconciliation runs, 4 evaluation runs (3 Completed, 1 legacy Created) and 6 validation runs. Integrity is ok, with 0 FK violations and 12 migrations. The original DB is unchanged (same SHA-256, 0 evidence rows).
- `dotnet build`: 0 warnings/errors. `dotnet test`: **122 passed, 0 failed, 0 skipped**.
- Remaining cosmetic issues, not fixed to avoid scope creep:
  - Reimported batch labels show a doubled `[SYNTHETIC]` prefix.
  - The reconciliation page defaults to the newest prediction batch, which for the golden program is the V11-blocked reimport; users must select "held-out examples" for the eligible cohort. The workspace guidance explains this.

### Limitations and Phase 9 readiness

Phase 8 is fully completed **within its isolated synthetic software-verification scope**. No unresolved functional defect was found in the exercised paths. No Phase 9 or enterprise enhancement was implemented.

- Fixed synthetic outputs do not demonstrate a freshly trained model or real scientific performance. Historical replay is not prospective validation.
- ESOL file/schema/version/license/attribution/descriptors remain unverified; real-data TrainingMean/KNN execution remains disabled. CACHE canonical mappings remain blocked by source-grain, identity, construct, endpoint and assay review.
- Existing C# Dev Kit SDK 10.0.400+ prerequisite remains unresolved; CLI verification uses approved installed SDK 10.0.203. Shared tooling was not changed.
- Import history shows latest 100 across modes; raw inspector first 50; findings first 100 after filtering; reconciliation/result/run histories are bounded. These local POC views are not exhaustive large-dataset reporting.
- Review overrides are not silently applied. Fixture exceptions and missing outcomes remain explicit; no compatibility rule was relaxed.
- SQLite guards are accidental-change safeguards, not regulatory compliance or tamper-proof storage.

Software is ready for a separately approved next-phase scope. Scientific/source/editor gates must be resolved before claiming real-data readiness. (Phase 8 stopped here; Phase 9 work is recorded below.)

## Phase 9A/9B/9C - Synthetic model comparison and UI polish (complete)

Scope: synthetic fallback (9A), actual baseline comparison (9B), targeted UI improvements (9C). No new packages, no new EF migrations (still 12), no AI agents/MCP/cloud, no seventh page and no presentation. ESOL execution remains disabled; the six-pair golden fixture is retained unchanged as a correctness test.

### Synthetic dataset and model execution

- `SyntheticMolecularPropertyDataset` (`synthetic-molecular-property-generator/1`, seed 20260901, SHA-256 `f973072cc415f4b1…`):
  - 160 generated `SYN-MOL-###` compounds with six generated descriptors and a generated log10(mol/L) value.
  - Identity-grouped split: **109 training / 23 validation / 24 held-out test**.
  - **4 rows excluded** for having no measurement; these are not treated as inactive.
  - Training-cohort and split-manifest SHA-256 values are recorded in model-version metadata.
- `SyntheticModelComparisonService` runs the existing native C# models:
  - **TrainingMean** (`mean-v1-855433ee06ad`) predicts the training mean −1.34878 for every test compound.
  - **KNN** (`knn-v1-k3-aa318070fdff`) standardizes features on training rows only. K is selected on validation MAE: k3 0.457, k5 0.498, k7 0.478, so **K=3**.
  - Test measurements are never used for fitting, preprocessing or K selection.
  - **24 predictions per model** (48 total) are imported through the standard prediction adapter.
  - The held-out measurements are imported afterward.
  - The service then calls the existing validation, reconciliation (one run per model) and evaluation services against one frozen plan, `SYN-MOLPROP-COMPARISON` v1 (LogSolubility, baseline key declared).
- Evaluation engine `evaluation-engine/2`: same-quantity property plans compute Pearson and Spearman on exact-value pairs. A constant input is detected exactly and reported as `CONSTANT_OR_NONFINITE_INPUT`; it is never approximated as a tiny correlation.
- Model Center has a separate **Synthetic demonstration models** panel. It is idempotent: an existing comparison is reused rather than overwritten.

### Actual results (UI-executed, isolated `App_Data\moleculebridge-phase9-demo.db`)

All values come from persisted `EvaluationRuns.MetricsJson`. They were independently recomputed in Python (read-only SQLite) from the linked prediction and experimental rows, and agree to at least 1e-12.

| Metric | TrainingMean | KNN k=3 | KNN − TrainingMean |
|---|---|---|---|
| MAE | 0.948445 | 0.411361 | −0.537 |
| RMSE | 1.171697 | 0.532027 | −0.640 |
| Mean signed error | −0.020030 | +0.007639 | +0.028 |
| Pearson | N/A - `CONSTANT_OR_NONFINITE_INPUT` | 0.894455 | N/A |
| Spearman | N/A - `CONSTANT_OR_NONFINITE_INPUT` | 0.890969 | N/A |
| Coverage | 24/24 | 24/24 | identical population keys |

- Largest discrepancies:
  - TrainingMean: SYN-MOL-055, |error| 2.413.
  - KNN: SYN-MOL-062, |error| 1.208.
- Baseline comparison is **available**: same frozen plan, same program and cycle, identical eligible population.
- Reconciliation per model: 24 candidate pairs, 24 matched, 24 eligible. There were 0 incompatible, 0 unmatched and 0 ambiguous pairs.
- A UI-persisted validation run on the demo program returned 0 blocked, 0 warning and **4 review-required** findings. All 4 are V08: the excluded rows have status `Unavailable`, which is explicitly not an inactive outcome. V07 is NotApplicable (property data has no assay protocol); V03/V05/V06/V10/V11 passed.
- The downloaded KNN evidence JSON has 72 inputs (24 predictions, 24 observations and 24 reconciliation results). Each includes the source file name, SHA-256 and row number, and is classified `Synthetic`.

These are synthetic software-demonstration numbers, not validated molecular model performance.

### UI improvements (9C)

- **Performance & Evidence:**
  - Comparison section with a persistent synthetic notice.
  - Per-model cards and MAE/RMSE bars on one shared 0-based scale.
  - A shared-axis predicted-vs-measured scatter: overlapping TrainingMean points are semi-transparent and not jittered.
  - Top-10 discrepancies, exclusions, model versions and per-model evidence downloads.
- **Dashboard:** latest model comparison summary (MAE, RMSE, coverage, largest error, baseline status) and a 7-step **Synthetic Guided Demo**. Steps are marked done only when persisted evidence proves them.
- **Plain-language explanations:** reason codes such as `BASELINE_BUDGET_NOT_RECORDED` are shown in plain language, with the code kept in a technical details section.
- **Selection persistence:** a per-circuit `WorkspaceSelectionState` keeps data mode, program and cycle across sidebar navigation.
- **Display names:** duplicate `[SYNTHETIC]` display prefixes are stripped; stored evidence is unchanged.
- **Reconciliation:** the eligible demo cohort is explicit and the default; other fixtures show a warning.
- **Layout:** wider dropdowns (full option text in `title`), compact scrollable run history, and "matched candidate pairs" wording.
- **Defect fixed during verification:** when one model's correlation was undefined, the comparison row wrongly said "populations differ". `CompareWithBaselineAsync` now reports the metric's own unavailable reason first; population identity is still required whenever both values exist. A regression assertion was added.
- **Other fixes from browser verification:**
  - The validation confirmation message omitted review-required counts; it now reports blocked, warning and review-required separately.
  - Validation now defaults to the demo cohort when no selection is remembered.
  - Fixed-width fields overflowed narrow panels; `.field.grow` is now capped at the container width.
  - Long summary values (plan keys) now wrap.

### Verification

- `dotnet build`: **0 warnings, 0 errors**. `dotnet test`: **133 passed, 0 failed, 0 skipped**; all 122 earlier tests were preserved. New focused tests cover:
  - real synthetic model execution;
  - training/test separation;
  - identical evaluation populations;
  - baseline comparison and the undefined-correlation reason;
  - metric accuracy;
  - selection-state preservation and prefix display;
  - synthetic/public isolation;
  - evidence export.
- Browser checks (isolated DB, http://localhost:5225): all six pages rendered persisted data with no console errors and no horizontal overflow. The whole guided workflow was executed in the UI:
  - model execution → prediction inspection → validation preview/persist → reconciliation preview/persist → comparison → evidence download;
  - no API calls or database edits were made.
- Public historical mode hides the synthetic comparison.
- Phase 9 demo DB: `PRAGMA integrity_check` ok, no foreign-key violations, 12 migrations applied, and all 65 predictions are `Synthetic`.
- The original `moleculebridge.db` SHA-256 is unchanged (`A8A5329B…41F5E`).
- Screenshots (session evidence, not committed): `phase9-dashboard`, `-workspace`, `-models`, `-validation`, `-reconciliation`, `-evaluation`.

### Remaining limitations

- Synthetic results demonstrate software correctness only. **Real ESOL execution, real-world molecular model evaluation and direct Genesis integration remain unverified or outside scope.**
- The ESOL source file, license and checksum are still unverified locally; no download was attempted.
- The guided demo does not mark validation or evidence download as done (these are user actions, not inferred).
- Selection state is per browser session and resets on a full reload.
- The repository-root mockup images are design references only and are not application screenshots.
- C# Dev Kit SDK 10.0.400+ prerequisite unchanged.

## Phase 9D - Leadership documentation and technical handover (complete)

Scope: documentation and evidence organization only. No application features, packages, database schema, agents, infrastructure or presentation platform were added.

- Verified baseline: 133 tests passed; 0 build warnings/errors; six pages verified; 160 synthetic records; 109 training / 23 validation / 24 test / 4 excluded; 48 model-generated predictions; two executed C# models; 24/24 model coverage.
- Created [ExecutiveSummary.md](ExecutiveSummary.md), [LeadershipArchitecture.md](LeadershipArchitecture.md), [LeadershipPresentation.md](LeadershipPresentation.md), [LeadershipDemoScript.md](LeadershipDemoScript.md), [TechnicalHandover.md](TechnicalHandover.md), [StakeholderDiscussion.md](StakeholderDiscussion.md) and [EvidenceInventory.md](EvidenceInventory.md).
- Reviewed all six actual Phase 9 screenshots and both exported JSON evidence manifests.
- Evidence remains in the existing Copilot session evidence folder and is not copied into source control.
- Reported synthetic metrics are unchanged and were verified independently against the database.
- Remaining constraints: real ESOL provenance and usage rights, scientific CACHE mapping, real-world molecular validation, direct Genesis integration, GxP and internal Gilead requirements remain unresolved or outside scope.

## Final presentation-readiness review (complete)

- Applied targeted presentation polish only: clearer dashboard hierarchy, denser evidence table, clearer separation of the two synthetic models, wider reconciliation selectors with full-value access, compact validation history, and concise evaluation-plan summaries. No scientific rules, model calculations, stored evidence, packages, migrations or pages changed.
- Verified all six existing routes at 1920×1080 and 1280×800. Both viewport sets had no horizontal document overflow; browser verification reported no failed requests, console errors, page errors or visible unhandled-error banners. Validation's document title resolves after interactive rendering.
- Captured clean application screenshots at both viewports, plus the Model Center, comparison charts and largest-discrepancies table. Files are outside the repository in `C:\Users\bpurru\.copilot\session-state\4e392f04-5311-4eeb-a95a-cffbf2ce54e0\files\`, named `presentation-{dashboard,workspace,models,reconciliation,validation,evaluation}-{1920x1080,1280x800}.png`, `presentation-model-center-1920x1080.png`, `presentation-comparison-charts.png` and `presentation-largest-discrepancies.png`.
- Verification: `dotnet build` succeeded with 0 warnings and 0 errors; `dotnet test --no-build` passed 133/133 tests. These are the final review run results.
- The temporary browser host used an isolated database copy. After shutdown, its SHA-256 matched the original demonstration database (`275097B31EC503A93354B4E19D7ADD3EA420571690FA211097E743E85B4ECA5A`); the original database was preserved.
