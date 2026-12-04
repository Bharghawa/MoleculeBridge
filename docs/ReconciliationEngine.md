# Phase 5 — Deterministic reconciliation engine

## Purpose and boundary

The reconciliation engine creates a traceable, deterministic association view over explicitly selected prediction or nomination evidence and experimental observations. It is an engineering workflow, not scientific adjudication, prospective validation, model scoring, or a performance-metrics implementation.

The Core contracts and `ReconciliationEngine` have no persistence or Web dependency. Infrastructure loads an explicit database snapshot, runs the engine and existing Phase 4 validation rules, and optionally writes the result in one transaction. The Web layer exposes DTO-based, loopback-only Minimal API routes. SQLite append-only protections prevent routine mutation; they are not tamper-proof storage or regulatory compliance.

## Request scope and identity policy

Every request names one `ResearchProgram`, `DiscoveryCycle`, data classification, exact frozen `EvaluationPlan` row, current rule-set version, reconciliation policy version and revision-selection policy.

Exactly one workflow is selected:

| Workflow | Evidence source | Prohibited interpretation |
|---|---|---|
| `PredictionToExperiment` | Explicit prediction batch or prediction-record IDs; optional model version; one experimental import batch or explicit experimental-result IDs. | A nomination is not substituted for a prediction; no score is manufactured. |
| `NominationToExperiment` | Explicit nomination IDs and one experimental import batch or explicit experimental-result IDs. | No numerical prediction, score direction, model, or prediction timestamp is created. |

Candidates are limited to:

1. Records with the same canonical `CompoundId`; or
2. Records with distinct canonical IDs but at least one shared compound identifier with the same `SourceDatasetId`, namespace and exact external ID.

For cross-record identifiers, a matching source identifier marked `Conflict` makes the candidate incompatible. Both sides must be `Reviewed` to verify identity; otherwise the candidate remains review-required. Conflicting or unrelated identifiers that do not participate in the shared key do not manufacture a match. No label, structure, similarity, participant name, prediction nomination FK, target, or raw-row contents are used to invent a compound association. No compound records are merged.

The engine creates one candidate per explicit prediction/nomination and experimental-record combination sharing the candidate identity. Multiple candidates and experimental replicates remain distinct; no averaging or best-result selection occurs. An unmatched source record remains visible, and raw-only rows become explicitly excluded evidence rather than predictions or measurements.

## Revisions and immutable evidence

- `CurrentOnly` selects current prediction/result revisions. Superseded records stay in the input snapshot and become explicit excluded result rows linked to their original record IDs and reasons.
- `ExplicitRecords` evaluates the caller-selected revisions and preserves those exact IDs.
- Preview is read-only. Its input hash uses a sorted snapshot of source IDs, classifications, selected plan/version, rule and policy versions, revision policy, source file checksums and relevant model/assay/target/identifier metadata.
- Every run persists a new `ReconciliationRun`, a linked `ValidationRun`, candidate `ReconciliationResult` rows, and its findings in one transaction. Identical hashes are reported as repeated input, but no run is silently reused or overwritten.
- Reconciliation run/result evidence is append-only. A changed input, plan version, mapping or policy produces a new invocation; corrections to scientific records use their own revision chains.

The snapshot hash detects equality of the serialized selected evidence state; it is not a digital signature, proof of authorship, source-file verification for every referenced row, or tamper-proof guarantee.

## Eligibility and derived values

Each candidate reports separate `EligibilityStatus` values for absolute error, ranking, experimental-outcome interpretation and prospective timing. `Eligible`, `Ineligible` and `Unknown` are not a single overall accuracy decision. Each has a stable reason code and explanation.

- A missing/pending/failed/inconclusive/unavailable measurement remains unknown, never inactive.
- An incompatible target or endpoint blocks the dependent numerical comparison.
- Missing identity, construct, assay/protocol, model semantics, timeline or measurement metadata requires review or leaves eligibility unknown.
- Historical replay is always retrospective and cannot be called prospective validation.
- A rank/probability/binary score, a nomination, censored value, or non-finite value is not converted into absolute potency.
- Concentration-to-negative-log molar values may be derived only for compatible supported KD/KI/IC50/EC50 endpoint families with declared supported units. Original values and qualifiers remain untouched. Percentage values, unsupported units and incompatible endpoints are not forced onto this scale.
- No ranking statistic, absolute-error aggregate, threshold classification, hit/inactive label, replicate policy, or ROI claim is computed.

Eligibility counts have an explicitly named candidate-pair denominator. Input-record counts, raw-only row counts, excluded-record counts and candidate-pair counts are reported separately; they are not interchangeable. `N/A`/unknown evidence is not silently converted to zero.

## API

All routes are under `/api/reconciliation`, use JSON enum strings, return typed DTOs and reject non-loopback clients.

| Method and route | Behavior |
|---|---|
| `POST /preview` | Read-only preview; `offset` and `pageSize` are bounded (maximum 200). |
| `POST /run` | Writes the immutable run and linked evidence; returns `201 Created` with a run `Location`. |
| `GET /runs` | Bounded run page; filters include program, cycle, classification, model, match state, eligibility and validation outcome. |
| `GET /runs/{runId}` | Reads one run and its explicit-grain summary. |
| `GET /runs/{runId}/results` | Bounded candidate-result page with match, eligibility and validation filters. |
| `GET /results/{resultId}` | Reads one result with its linked evidence IDs, reasons, eligibility details, derived comparison and finding IDs. |

Errors use the configured Problem Details handling. Missing runs/results return 404; invalid cohort scopes, frozen-plan requirements and paging parameters return 400. Detailed manual requests live in [`../src/MoleculeBridge.Web/Reconciliation.http`](../src/MoleculeBridge.Web/Reconciliation.http).

## Schema and tests

`ReconciliationRun` records program/cycle/plan/validation-run references, workflow/classification, prediction/model/experimental cohort context, revision policy, engine/policy/rule-set versions, input snapshot/hash, timestamps and separate record/pair/eligibility counts. Each `ReconciliationResult` references its run and exact prediction, nomination, experiment, raw record and compound when present.

The SQLite migration adds check constraints, foreign keys, query indexes and append-only update/delete triggers. Clean migration and migration-upgrade tests verify the new table and trigger behavior. Service integration tests use temporary SQLite databases and cover read-only preview, deterministic/repeated input hashes, pagination, immutable run/result rows, preserved superseded evidence, nominations separate from predictions, raw-only exclusions, replicate ambiguity, endpoint/target conflicts and identifier conflicts.

## Unresolved scientific questions

Reconciliation does not resolve source ambiguity. The project still needs reviewed definitions for source-specific identifier namespaces, CACHE row grain, accession/construct equivalence, assay/protocol compatibility, endpoint support, censor handling, replicate policy and outcome thresholds. No CACHE adapter or historical canonical records were added by Phase 5. See [`HistoricalEvaluationFeasibility.md`](HistoricalEvaluationFeasibility.md) and [`SourceMapping.md`](SourceMapping.md).
