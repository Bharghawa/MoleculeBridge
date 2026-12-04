# Historical evaluation feasibility

## Finding

The inspected public CACHE Challenge #1 files do not currently support a defensible canonical model-prediction-to-experiment evaluation cohort in MoleculeBridge. They remain public historical raw evidence with unresolved source mappings. No CACHE predictions, model versions, scores, prediction timestamps, canonical nominations, or canonical experimental records are created from them.

This is a current implementation/evidence-boundary conclusion, not a claim that the challenge data have no scientific value. A historical evaluation could only be considered after source-specific mappings and scientific review are completed. Any later replay would remain retrospective, not prospective validation.

## Evidence and limits

The source inspection and file checksums, observed headers, row counts, licensing/attribution, and per-field confidence are recorded in [`SourceMapping.md`](SourceMapping.md). The current ingestion behavior is deliberately limited to raw rows plus unresolved-mapping findings.

| Requirement for a defensible historical evaluation | Current evidence/implementation | Consequence |
|---|---|---|
| Prediction for each evaluated compound with model/provider/version and score semantics | Inspected CACHE files provide experimental and method-level expert-ranking evidence; no individual Ruby/Genesis prediction scores or prediction timestamps were found. | No per-compound numerical prediction can be fabricated or evaluated. Method-level rankings are not individual predictions. |
| Stable identity linking predictions, nominations and experiments | Repeated `(Participant, CACHE ID)` rows occur; source-row grain and linkage semantics have not been adjudicated. Compound field is blank in the inspected main CSV. | Do not merge rows or infer a canonical compound cohort from repeated IDs alone. |
| Complete, source-backed nomination/cycle/cohort definition | Progression subset and nomination/advancement fields need domain review for scope, round and linkage. | A published advancement subset is not automatically a complete denominator or experimental outcome. |
| Compatible measured endpoint and assay | SPR affinity, DLS and other quality evidence are scientifically distinct; source-specific endpoint/units and target/construct context need review. | Do not collapse evidence into one binary activity label or compare incompatible endpoints. |
| Known event/availability chronology | Source dates are not equivalent to individual prediction-generation or result-availability timestamps. | Historical replay cannot demonstrate prospective chronology or absence of leakage. |
| Explicit outcome, censor and replicate policy | Missing, repeated and censored observations require source/scientist interpretation; no threshold or aggregation policy is approved. | Do not infer inactivity, replace censored values, average replicates or claim a metric denominator. |

The Phase 5 reconciliation API does not change this boundary. It can execute against explicitly mapped evidence in a selected classification, but it does not transform raw CACHE rows into canonical records or make an incomplete historical cohort eligible.

## Conditions before any future historical evaluation

1. Preserve exact public source file, version, license/attribution and SHA-256; record source sheet/row/column and parser/mapping version.
2. Review source documentation and actual file headers together; resolve physical row grain, duplicate/repeated keys, participant-specific identifier namespace, round/nomination relationships, and curated versus original records.
3. Establish source-backed compound, target/accession/construct, assay/protocol, endpoint, original unit, qualifier, event time and outcome-availability mappings; leave unknowns null and retain raw text.
4. Confirm whether source evidence includes individual predictions, model identity/version, score semantics and prediction event timestamps. If not, do not report per-compound prediction metrics.
5. Obtain documented scientific review for cohort completeness, assay compatibility, replicate handling, censoring, outcome policy, explicit metric denominators and historical-versus-prospective wording.
6. Implement and test a versioned source adapter before writing canonical historical records. Keep historical and synthetic classifications isolated through preview, persistence, API responses and any later report.
7. Verify reconciliation findings and run snapshots against the source, then separately approve any evaluation-engine or reporting phase. Do not treat successful historical replay as prospective validation.

## Current supported statement

At present, MoleculeBridge can preserve the inspected CACHE CSV rows as public historical raw evidence and report unresolved mappings. It cannot support an asserted model-performance score, complete nomination-to-outcome denominator, prospective validation claim, or ROI estimate from those files. These conclusions reflect the inspected files and unresolved mappings documented in [`SourceMapping.md`](SourceMapping.md), not a newly inferred scientific result.
