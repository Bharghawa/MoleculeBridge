# Scientific validation rules

## Scope and interpretation

Phase 4 implements a deterministic, local engineering validator, not scientific adjudication, reconciliation or performance evaluation. `ScientificValidationEngine` lives in Core without EF, Web or runtime AI dependencies. Engine version: `scientific-validation/1`; rule-set version: `scientific-validation-rules/1`; every rule below is version `1.0`.

Inputs are a `ScientificValidationContext` containing explicitly scoped evidence, existing identifiers, optional exact evaluation-plan version and existing reconciliation associations. The engine does not discover or create prediction/result matches. The demonstration fixture's associations were hand-authored in Phase 2.

| Outcome | Meaning / severity |
|---|---|
| Passed | The applicable configured check passed; Information. Not proof of scientific correctness, absence of leakage or clinical validity. |
| Warning | A known limitation must remain visible; Warning. |
| Blocked | A known incompatibility prevents the dependent scientific comparison; Blocking. A review acceptance does not remove it. |
| ReviewRequired | Missing or uncertain evidence prevents confirmation; Warning. Not a confirmed match or an inactive result. |
| NotApplicable | The requested numeric interpretation does not apply; Information. |

The rule descriptors have default severity Warning; each finding's severity is determined by its actual outcome above. Overall precedence is Blocked, ReviewRequired, Warning, Passed, NotApplicable. Counts count **findings**, not compounds, valid measurements or executed rules. A rule can emit several different checks for one record, or no findings when inapplicable. These counts are not performance metrics and are not an evaluation denominator.

## Complete catalog

| ID / name | Inputs and applicability | Checks, examples and expected outcomes | Review action |
|---|---|---|---|
| V01 Raw evidence mapping | Each raw row without a linked in-scope canonical record. | ReviewRequired for an unmapped CACHE row, including a retained blank row. No numerical prediction or inactive label is created. | Resolve source grain and mappings; keep the original artifact and row. |
| V02 Data classification isolation | Programs, datasets, compounds, targets, nominations, predictions/batches/providers/models, results/assays and existing associations. | Blocked when any classification differs from the requested PublicHistorical or Synthetic mode. Cycles/plans inherit their program's mode; import batches inherit their dataset's mode. | Separate modes or correct evidence. A failed isolation run records the conflict, not permission to mix data. |
| V03 Compound identity | Compound references and source-namespaced identifiers. | Reviewed nonconflicting identifiers: Passed. Missing/unresolvable or source-asserted identities: ReviewRequired. Conflicting namespace/id mappings: Blocked. Repeated exact InChIKey: review only, never merge. | Verify namespace, source identity, stereochemistry, salt and molecular form. |
| V04 Protein target identity | Loaded targets, prediction/result references, result/assay targets and existing pairs. | Complete matching accession, namespace, organism and shared construct field: Passed. Conflicting known values: Blocked. Missing accession/organism or incomparable/missing constructs: ReviewRequired. A symbol such as LRRK2 is not an accession. | Obtain source-backed accession and tested domain/construct. No accession lookup or inferred sequence. |
| V05 Explicit pair identity | Existing prediction/result associations only. | Same compound record: Passed. Different compound records: Blocked. Missing partner: ReviewRequired. | Correct the explicit association; do not merge on a similar name or structure. |
| V06 Endpoint and scale compatibility | Existing pairs and their attached plan, or explicitly selected plan. | KD, KI, IC50 and EC50 are distinct families; p-prefixed counterparts retain that family on a different scale. Same family with supported declared units: Passed for this check alone. KD versus IC50: Blocked. Unknown endpoint/scale/plan: ReviewRequired. | Confirm compatible endpoint, conversion and all other context checks before future numeric use. |
| V07 Assay and protocol context | Existing prediction/result pairs. | Recognized explicit method labels SPR, DLS, ITC, DSF, NMR, Biochemical that conflict: Blocked. Missing method/protocol or arbitrary free text: ReviewRequired. Even a method match remains review-required because the current plan context is unstructured. | Approve structured assay/protocol/construct policy before authorizing a numerical comparison. |
| V08 Measurement integrity | Every experimental result. | Pending/Failed/Inconclusive/Unavailable or missing numeric observation: ReviewRequired, never inactive. NaN/infinity, nonpositive absolute concentration or conflicting stored molar value: Blocked. Unsupported concentration units: ReviewRequired. Censored/approximate qualifier: Warning and preserved. Percent values: NotApplicable to molar conversion; zero is allowed. Finite zero/negative pX values are allowed on an explicit matching logarithmic scale. | Keep status, raw text, source row, units and qualifiers. Correct by revision, not overwrite. |
| V09 Replicate / repeated measurements | More than one result for the same compound and assay. | With a declared plan policy: Passed for preservation only; otherwise ReviewRequired. Every result/revision/condition remains separate, including conflicting values. | Determine whether rows are replicates, conditions or revisions. No averaging or automatic policy execution. |
| V10 Prediction metadata | Every numerical prediction; nominations handled separately. | Checks provider, name, version, endpoint, score type/direction, unit, value, timestamp, raw evidence and revision metadata. Missing data: review. Conflicting model/record endpoint, unit or score type, invalid numeric value or incomplete revision: block. Rank/probability/binary: NotApplicable to absolute potency; nominations never require numerical scores. | Obtain original model semantics/evidence. Different model/record units are not silently assumed to be a documented conversion. |
| V11 Prediction timeline | Existing prediction/result pairs with plan. | Missing original event/availability/freeze time: ReviewRequired. Known generation/recording at or after availability, or contradictory event times: Blocked in synthetic prospective checks, even with other times missing. Prediction predating plan freeze: review. Consistent known timing: Passed for chronology only. Historical replay: always retrospective/review-required. | Review provenance and plan governance. Storage time is not prediction time; timestamps cannot prove absence of leakage. |
| V12 Missing experimental outcome | Nominations with no result for the same compound/program/cycle. | ReviewRequired. Absence, pending status and inactivity are different meanings. | Keep unknown; investigate source coverage. No candidate matching is attempted. |
| V13 Repeated source content | Identical raw-content hashes at different row occurrences within one batch. | Warning referencing every occurrence. Duplicate file prevention remains the existing importer/database responsibility. | Review repeated content without deleting rows or legitimate replicates. |

## Units and logarithmic conversions

`ConcentrationNormalizer` retains method `concentration-to-molar/1` and supports case-sensitive `M`, `mM`, `uM`, micro sign U+00B5 + M, Greek mu U+03BC + M, `nM`, `pM`. Whitespace is trimmed. Independently calculated examples:

- 100 nM = 0.1 micromolar = 0.0000001 M.
- 1 micromolar = 1,000 nM = 0.000001 M.
- 1 mM = 0.001 M.

Missing, nonfinite, zero and negative absolute concentrations and unrecognized units have no normalized value. Mass concentrations, percentages, temperature changes, scattering and dimensionless scores are not converted to molar. Zero/negative measurements are not universally invalid.

`NegativeLogConcentrationConverter` (`concentration-to-negative-log10/1`) explicitly derives `pX = -log10(value in M)` for KD/KI/IC50/EC50. Example: 100 nM KD becomes pKD 7. A value >10 micromolar becomes pX <5; >= becomes <= and vice versa; equality/approximation/null retain their meaning. Already-logarithmic endpoint input is rejected rather than logged twice. Helpers return no conversion for unsupported inputs; callers must retain evidence and surface validation findings.

The helper returns a new value with qualifier, endpoint and molar evidence; it does not persist or overwrite anything. Existing experimental columns retain original text/value/unit/qualifier and optional normalized value/unit/method. Endpoint-family acceptance is not approval of assay equivalence. Current explicit log-unit convention is the matching pX label; ambiguous scale labels remain reviewable.

## Persistence, determinism and APIs

- Preview uses a read transaction and creates no run, finding or scientific record.
- Run loads a consistent transactional snapshot, records engine/rule versions, exact plan row, sorted input references and rule-relevant mutable metadata, SHA-256, timestamps and counts, then atomically persists run/findings.
- Findings include rule metadata, outcome, severity, explanation, expected/actual values, action and typed evidence IDs. Some run-level conflicts use typed evidence JSON instead of a dedicated foreign key.
- Fingerprints suppress repeated findings within one invocation. Evidence references and output order are sorted, and numeric evidence text uses invariant formatting. Repeated invocations have new run/finding identities, preserving previous findings.
- `ValidationRuns` and run-specific findings are append-only in EF and SQLite. Legacy ingestion findings retain their existing behavior. Review decisions remain separate append-only evidence and are not consulted to waive hard blocks.
- Local protections are neither authenticated/tamper-proof storage nor regulatory compliance.

Routes: `GET /api/validation/rules`, `POST /api/validation/preview`, `POST /api/validation/run`, `GET /api/validation/runs/{runId}`, `GET /api/validation/findings`, `GET /api/validation/findings/{findingId}`. All are loopback-only. Requests must declare a mode and select a program and/or batch; optional plan must belong to the selected program. Findings filters: `researchProgramId`, `sourceBatchId`, `runId`, `rule`, `severity`, `outcome`, `dataClassification`, `take` (1-200).

Preview returns at most 200 findings, exact total/outcome counts and `findingsTruncated`; all run findings are persisted. Listing is a bounded first page, not a bulk export or complete pagination API. Program selection includes raw rows from its related source batches; a mixed-program batch can therefore expose additional raw-only review rows. Existing linked partners are loaded even outside the selected scope so filtering cannot hide isolation conflicts.

Request examples: [Validation.http](../src/MoleculeBridge.Web/Validation.http). Schema and migrations: [Architecture.md](Architecture.md).

## Scientific decisions still required

1. Scientist-approved target/construct equivalence, including domain/region and accession namespace conventions.
2. Structured, versioned protocol and assay policy before any numerical comparison. Free-text plan context cannot authorize it.
3. Approved replicate/condition/revision interpretation, censoring treatment and measurement-quality eligibility.
4. Source-backed chronology and retrospective versus prospective governance. Synthetic timestamps demonstrate mechanics only.
5. CACHE repeated-row grain, nomination cohort/round mapping, progression identity linkage, assay units and outcome policy. No canonical CACHE mapping was added in Phase 4.

Source assertions are not independent identity verification. String matching cannot establish biochemical equivalence. Unsupported endpoints/context remain unavailable for direct evaluation. Phase 4 did not add reconciliation. The later Phase 5 engine consumes these rules but applies its own strict source-scoped identity candidate policy; it does not calculate performance metrics, therapeutic recommendations, dashboards, report exports or runtime AI. See [ReconciliationEngine.md](ReconciliationEngine.md) for its boundaries.

## Supporting evidence and verification

- Project requirements: [DevelopmentSpecification.md](DevelopmentSpecification.md), particularly source/normalization/integrity boundaries.
- Source-position mapping, observed examples, checksums and confidence matrix: [SourceMapping.md](SourceMapping.md).
- CACHE Zenodo version 2, DOI [10.5281/zenodo.13820554](https://doi.org/10.5281/zenodo.13820554), CC BY 4.0; local `understanding_SPR_data.docx` and `understanding_DLS_data.docx` support distinct assay/quality meanings, not a universal activity label.
- CACHE publication: [10.1021/acs.jcim.4c01267](https://doi.org/10.1021/acs.jcim.4c01267). DLS guidance cites [10.1021/acs.jmedchem.1c01547](https://doi.org/10.1021/acs.jmedchem.1c01547). Source guidance was read locally; these references do not imply unreviewed thresholds were implemented.
- Actual tests, migration warnings, synthetic counts and remaining tooling blocker: [Progress.md](Progress.md#phase-4--deterministic-scientific-validation).
