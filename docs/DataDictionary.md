# Canonical data dictionary

This is MoleculeBridge's own canonical vocabulary, implemented in `src/MoleculeBridge.Core/Domain` and persisted by the EF Core migrations. It is not a claim that any external source (for example CACHE) uses the same fields. Observed external field names and gaps are documented in [SourceMapping.md](SourceMapping.md).

General rules for every table:

- External identifiers are stored as strings exactly as the source wrote them.
- Unknown scientific information is `NULL`. Zero, empty strings and sentinels never mean "unknown"; CHECK constraints reject blank keys and reasons.
- Timestamps are UTC instants. Event time (`PredictedAt`, `MeasuredAt`), availability time (`AvailableAt`), and system recording time (`RecordedAt`, `CreatedAt`, `StartedAt`) are separate columns with separate meanings.
- `DataClassification` is `PublicHistorical` or `Synthetic` on every evidence-bearing table. Reports must filter on it and must never combine the two.

## Mapping from specification names

| Specification name | Implemented as | Note |
|---|---|---|
| ResearchCycle | `DiscoveryCycle` | Renamed to match the Phase 2 request. |
| SourceArtifact | `SourceDataset` + `ImportBatch` file fields | Dataset carries licence/attribution; batch carries file name, size and SHA-256. |
| SourceRow | `RawSourceRecord` | |
| CompoundIdentity / IdentityMapping | `Compound` + `CompoundIdentifier` (`MappingStatus`) | No automatic merging of compounds. |
| ModelRegistration | `ModelProvider` + `ModelVersion` | |
| Nomination | `CompoundNomination` | No score fields. |
| PredictionSnapshot | `PredictionBatch` + `PredictionRecord` | |
| ExperimentMeasurement | `AssayDefinition` + `ExperimentalResult` | |
| ReconciliationRun / MatchResult | `ReconciliationRun` + `ReconciliationResult` | Each invocation stores an exact input snapshot/hash and links its candidate results to a validation run. |
| ReviewEvent | `ReviewDecision` | |
| EvidenceReport | Not implemented | Deferred to the reporting phase. |

## Entities and scientific fields

### Programs, cycles and targets

| Entity | Field | Meaning |
|---|---|---|
| ResearchProgram | `Key` (unique), `Name`, `Status`, `DataClassification`, `PrimaryTargetId?` | A bounded research context. Historical and synthetic programs are separate rows. |
| DiscoveryCycle | `SourceRoundKey` (unique per program) | The source's own round label, kept verbatim. |
| | `SequenceNumber?`, `StartedAt?`, `EndedAt?` | Only set when the source states them; no numbering scheme is assumed. |
| ScientificTarget | `Key` (unique), `Symbol`, `Name?` | Target identity used for target-match rules. |
| | `ProteinAccession?`, `AccessionNamespace?` | For example a UniProt accession and the namespace `UniProt`. Nullable when unpublished. |
| | `Organism?`, `ConstructDescription?`, `ConstructReference?` | Construct details (domain boundaries, tags, plasmid id). Never inferred from the symbol. |

### Compounds and identifiers

| Entity | Field | Meaning |
|---|---|---|
| Compound | `DisplayLabel`, `OriginalStructure?`, `StructureFormat?`, `InChIKey?` | Structure text is stored as provided. It is not used to merge compounds automatically. |
| CompoundIdentifier | `Namespace` + `ExternalId` (unique pair) | Source-specific identifier. The namespace must make the id unambiguous, e.g. CACHE IDs are only unique per participant so the namespace must include the participant. |
| | `MappingStatus` | `SourceAsserted`, `Reviewed` or `Conflict`. |
| | `SourceDatasetId?`, `RawSourceRecordId?` | Where the identifier was asserted. |

### Models, nominations and predictions

| Entity | Field | Meaning |
|---|---|---|
| ModelProvider | `Name` (unique) | Organisation or team that produced predictions. |
| ModelVersion | `ModelName`, `Version?` | Unknown version stays `NULL`; registered versions are unique per provider and model. |
| | `ScoreType`, `ScoreDirection`, `ModelMetadataJson?` | Default score metadata stays `Unknown`; structured model metadata is optional and source-backed. `HasCompleteMetadata` (not persisted) is true only when version, score type and direction are known. |
| | `Endpoint?`, `ScoreUnit?`, `ReleasedAt?` | |
| CompoundNomination | `DiscoveryCycleId`, `CompoundId`, `NominatedBy?`, `SourceNominationId?`, `Status`, `NominatedAt?` | A compound put forward for testing. **It carries no score.** CACHE historical nominations are stored here and never as `PredictionRecord` rows. |
| PredictionBatch | `ModelVersionId?`, `ImportBatchId?`, `Label`, `SubmittedAt?` | A submitted set of predictions. The model link is nullable when the model is not known. |
| PredictionRecord | `OriginalValueText?` | Value text exactly as submitted. |
| | `PredictedValue?`, `Unit?`, `Qualifier?`, `ScoreType` | Parsed numeric value, its declared unit/scale (e.g. `pKD`) and qualifier. |
| | `ScientificTargetId?`, `AssayContext?`, `Endpoint?` | What the prediction is about. |
| | `PredictedAt?` | When the prediction was made, if the source states it. Never inferred. |
| | `RecordedAt` | When MoleculeBridge stored the record. |
| | `Origin` | `SourceReported`, `LocalModelOutput` or `SyntheticFixture`; an imported source prediction is not conflated with a local model result. |
| | `RawSourceRecordId?`, `SourceColumnReference?` | Original evidence row and column. |
| | `SupersedesPredictionId?`, `RevisionNumber`, `RevisionReason?` | Revision chain; see [Architecture.md](Architecture.md#revision-and-evidence-strategy). |

#### Molecular-property workflow evidence

The Delaney ESOL adapter maps the expected measured log-solubility column to an `ExperimentalResult` with `ScientificContextKind.MolecularProperty`, endpoint `LogSolubility`, and unit `log10(mol/L)`. Its `AssayDefinition` may have a null method, protocol version and target; no protein target or assay is invented. Original source descriptors, SMILES, published ESOL predictions and exact row values remain in `RawSourceRecord` evidence. The six descriptor inputs exist in the in-memory `MolecularPropertyRecord` used by the local workflow; they are not represented as assay results.

The published ESOL prediction remains a source-reported column and is not imported as a MoleculeBridge model prediction. Predictions generated by the local training-mean and KNN models use `ScoreType = MolecularProperty` and `Origin = LocalModelOutput`; model/source/training fingerprints are retained as model metadata. Only held-out test-partition outputs are imported for reconciliation/evaluation. This local workflow is solubility-specific and cannot be compared to potency or CACHE evidence.

### Assays and experimental results

| Entity | Field | Meaning |
|---|---|---|
| AssayDefinition | `Key` (unique), `ContextKind`, `Method?`, `Endpoint` | `ContextKind` is `Assay` or `MolecularProperty`. Assay context requires a nonblank method; molecular properties may have no assay method. Endpoint compatibility is decided by rules, not by name similarity. |
| | `ProtocolVersion?` | `NULL` when the source does not identify the protocol version. |
| | `ScientificTargetId?`, `DefaultUnit?` | |
| ExperimentalResult | `OriginalValueText?` | Value text exactly as in the source, including text such as `QC failed`. |
| | `OriginalValue?`, `OriginalUnit?`, `Qualifier?` | Parsed original measurement, unit as written, and qualifier. |
| | `NormalizedValue?`, `NormalizedUnit?`, `NormalizationMethod?` | Optional normalized value (molar for concentrations) and the method/version that produced it. The original is always kept. |
| | `OutcomeStatus` | `Measured`, `Pending`, `Failed`, `Inconclusive` or `Unavailable`. Only `Measured` rows can be used as measurements. **No status means inactive.** |
| | `ScientificTargetId?` | The target actually measured; may differ from the predicted target. |
| | `ReplicateNumber?`, `ReplicateReference?`, `SampleReference?` | Replicate identity. Replicates are separate rows. |
| | `MeasuredAt?`, `AvailableAt?`, `RecordedAt` | Measurement date, date the result became available to the evaluating party, and storage time. |
| | `ImportBatchId?`, `RawSourceRecordId?`, `SourceColumnReference?` | Original evidence location. |
| | `SupersedesResultId?`, `RevisionNumber`, `RevisionReason?` | Revision chain. |

Measurement constraints enforced by the database:

- `Pending` and `Unavailable` results must have `OriginalValue` and `NormalizedValue` = `NULL` (`CK_ExperimentalResults_NoValueWithoutObservation`).
- A `NormalizedValue` requires a `NormalizedUnit`, and a molar value must be greater than zero (`CK_ExperimentalResults_NormalizedValue`).
- `ReplicateNumber`, when present, is at least 1.

### Sources and provenance

| Entity | Field | Meaning |
|---|---|---|
| SourceDataset | `Key` (unique), `Name`, `Publisher?`, `PublishedIdentifier?` (e.g. DOI), `SourceUri?`, `SourceVersion?` | Published dataset identity. |
| | `License?`, `LicenseUri?`, `Attribution?`, `KnownLimitations?`, `RetrievedAt?` | Licensing, attribution and documented limitations. |
| ImportBatch | `SourceFileName`, `SourceFileSha256`, `SourceFileSizeBytes?`, `MappingVersion`, `Kind` | Import identity; see [Architecture.md](Architecture.md#import-identity-strategy). |
| | `Status`, `SourceRowCount?`, `AcceptedRowCount?`, `RejectedRowCount?`, `StagedRawRecordCount`, `MappedRecordCount`, `StagedOnlyRecordCount`, `StartedAt`, `CompletedAt?`, `ImportedBy?` | Mutable progress/count fields. |
| RawSourceRecord | `SheetName?`, `RowNumber`, `ColumnRange?` | Physical location in the original file (1-based row including the header). |
| | `RawContentJson`, `RawContentSha256` | The original cell values as a JSON array of strings, and their SHA-256. |
| | `ParseStatus`, `ParseMessage?` | `Parsed`, `ParsedWithWarnings`, `Failed` or `Blank`. |

### Import parsing and source mapping

- The importer supports bounded CSV and JSON files. CSV retains positional columns, including blank and duplicate headers; JSON accepts arrays of objects or header-row arrays. Parser rows retain physical CSV line spans (including quoted embedded newlines) or JSON array-index locations.
- JSON object cells bind by exact property name, not enumeration position. Additional names enter a first-seen union of columns, missing fields remain null, duplicate property names/mixed object records are rejected, and wrapped arrays retain `$.records[index]` locations. Full original uploaded bytes remain the authoritative source evidence. Synthetic mapping versions `/2` distinguish this behavior from earlier `/1` imports.
- A committed batch preserves each parsed raw row with a row number, positional cell payload and content hash. The uploaded file is stored locally under a SHA-256 directory, while the batch stores its name, size, hash and mapping version.
- Adapter preview does not write database records. Commit verifies the preview checksum again, then writes the batch, raw rows, mapped records and findings in one SQLite transaction.
- Supported adapters are synthetic numerical predictions, synthetic experimental measurements, explicit historical nominations, and a narrow CACHE CSV raw-evidence adapter. The CACHE adapter stages positional source rows and unresolved-mapping findings only; it creates no CACHE nominations, predictions or experimental results.
- Import idempotence uses `(SourceDatasetId, SourceFileSha256, MappingVersion, Kind)`. Identical repeated rows at distinct source row positions remain separate. A conflicting source row is not silently discarded.

### Evaluation, review and audit

| Entity | Field | Meaning |
|---|---|---|
| EvaluationPlan | `PlanKey`, `Version` (unique per program) | Versioned plan. |
| | `Endpoint`, `AssayContext?`, `CohortDefinition?`, `OutcomeDefinition?` | What is evaluated and how outcomes are defined. |
| | `Threshold?`, `ThresholdUnit?`, `ThresholdQualifier?`, `ReplicatePolicy?`, `BaselineRule?`, `PlanJson?` | Unset rules remain `NULL`; nothing defaults to a scientific value. |
| | `Status`, `FrozenAt?`, `SupersedesPlanId?`, `ChangeReason?` | Freeze and version chain. |
| ReconciliationRun | `ResearchProgramId`, `DiscoveryCycleId`, exact `EvaluationPlanId`, `ValidationRunId`, workflow/classification, engine/policy/rule-set versions | One immutable invocation; `InputSnapshotJson` and `InputHash` capture selected and related evidence, metadata and revision policy. |
| | `PredictionBatchId?`, `ModelVersionId?`, `ExperimentalImportBatchId?` | Explicit optional cohort context; nominations remain separate from predictions. |
| | Record, candidate-pair and eligibility counts; `StartedAt`, `CompletedAt` | Counts retain their named grains; no performance metric is computed. |
| ReconciliationResult | `ReconciliationRunId?`, `EvaluationPlanId`, `RuleSetVersion`, prediction/nomination/experiment/raw-record references, `CompoundId?` | One candidate pair or explicit unmatched/excluded record. At least one evidence subject is required. Nullable run supports legacy fixture evidence. |
| | `MatchState`, validation outcome, overall and per-purpose eligibility statuses, reason code/text | Unknown and review-required remain explicit; unmatched or missing evidence is never an inactive label. |
| | `EligibilityDetailsJson?`, `ValidationFindingIdsJson?`, `DerivedComparisonJson?` | Frozen decision explanations and finding links; derived concentration-scale comparisons do not replace original source records. |
| ValidationRun | `ResearchProgramId?`, `ImportBatchId?`, `EvaluationPlanId?`, `DataClassification` | Explicit mode and program and/or source-batch scope, with exact optional plan version. Append-only. |
| | `EngineVersion`, `RuleSetVersion`, `InputHash`, `InputReferencesJson` | Sorted rule-relevant snapshot of evidence IDs and mutable input metadata, with SHA-256; not a metrics report. |
| | `OverallOutcome?`, `PassedCount`, `WarningCount`, `BlockedCount`, `ReviewRequiredCount`, `NotApplicableCount`, `StartedAt`, `CompletedAt` | Counts are findings, not compounds or scientific performance. Nonnegative counts and chronology are constrained. |
| ValidationFinding | `RuleCode`, `RuleVersion`, `RuleName?`, `RuleDescription?`, `Severity`, `Status`, `Outcome?`, `Message`, `ExpectedValue?`, `ActualValue?`, `RecommendedAction?`, `CreatedAt` | Versioned explanation; legacy import findings may have no outcome. Run findings are append-only and review status is represented separately by ReviewDecision. |
| | `ValidationRunId?`, `EvaluationPlanId?`, `FindingKey?`, `EvidenceReferencesJson?` | Distinct run invocation, exact plan row, unique per-run key and typed evidence references. A run reference can anchor run-level findings. |
| | `ImportBatchId?`, `RawSourceRecordId?`, `CompoundId?`, `CompoundNominationId?`, `PredictionRecordId?`, `ExperimentalResultId?`, `ScientificTargetId?`, `ModelVersionId?`, `ReconciliationResultId?` | Optional direct affected-record FKs, alongside typed evidence. At least one affected reference or run is required. Classification is inherited from the run, or source dataset for legacy import findings. |
| ReviewDecision | `ReviewerName`, `ReviewerRole?`, `Decision`, `Reason`, `EvidenceReference?`, `DecidedAt` | Local, unauthenticated review record. Reviewer and reason must be non-blank. |
| EvaluationRun | `EvaluationPlanId`, `ReconciliationRunId?`, `EngineVersion`, `RuleSetVersion`, `InputHash`, `Status`, `MetricsJson?` | Phase 6 runs reference the exact reconciliation invocation and frozen plan. Nullable reconciliation link preserves a legacy fixture placeholder; service-created evaluation runs always set it. Metrics JSON contains the immutable deterministic report. |
| EvaluationRunInput | `Role`, one matching reference, `Included`, `ExclusionReason?` | Excluded inputs are kept with a reason. |
| AuditEvent | `OccurredAt`, `Actor`, `Action`, `EntityType`, `EntityId`, `Reason?`, `DetailsJson?` | Local activity log, not a regulatory audit trail. |

### Persisted deterministic evaluation

`EvaluationRunInput` retains one row for each referenced nomination, prediction, experimental result, or reconciliation result. Each row has an explicit `Included` flag; excluded inputs require a reason. The run's `InputHash` covers the exact plan identity/version, reconciliation run and input hash, classification, workflow, engine/rule versions, and sorted reconciliation-result IDs. Runs are append-only; re-running the same inputs creates another run.

`EvaluationRun.MetricsJson` stores the complete immutable report: metric values or N/A reason, numerator/denominator, method, included and excluded reconciliation-result IDs, eligible population keys, outcome coverage and reason counts. Supported continuous metrics are MAE, RMSE, signed mean error, Pearson and Spearman. Potency comparisons use eligible exact pairs in a compatible derived negative-log molar scale; molecular-property comparisons use the declared property scale (for example `log10(mol/L)` for log solubility). No replicate averaging is performed. Spearman uses average ranks for ties. Pearson/Spearman require at least three eligible pairs and non-constant finite inputs.

Outcome coverage is reported per distinct compound, not per source row. A frozen plan must explicitly declare `nominationCohortComplete: true`; any nomination with unknown compound identity makes the denominator unavailable. Hit classification additionally requires a directional threshold and supported concentration unit. A censored observation is classified only when its range proves the threshold result. Prediction-to-experiment classification metrics require one unambiguous prediction/measurement per compound; no assumed replicate policy is applied.

Baseline comparison is descriptive only and requires matching plan row/version, classification, workflow, program/cycle and per-metric population keys. The frozen plan must also provide a nonblank `baselineBudgetKey`; otherwise the comparison is unavailable. Difference is candidate minus baseline. A match does not establish causality or equal data quality.

The evidence manifest associates every persisted input with its reconciliation result where available and reports source import/file checksum, file name, sheet, row and column references without exposing local filesystem paths or copying the source file. Missing source provenance stays missing.

## Enumerations

| Enum | Values |
|---|---|
| DataClassification | PublicHistorical, Synthetic |
| MeasurementQualifier | EqualTo, LessThan, LessThanOrEqualTo, GreaterThan, GreaterThanOrEqualTo, Approximately |
| ExperimentalOutcomeStatus | Measured, Pending, Failed, Inconclusive, Unavailable |
| ScoreType | Unknown, PActivity, Kd, Ki, IC50, PercentBinding, Probability, Rank, Binary, Other |
| ScoreDirection | Unknown, HigherIsBetter, LowerIsBetter |
| ImportKind | ExperimentalResults, Predictions, Nominations, ReferenceRanking, RawSourceRecords |
| ImportBatchStatus | Staged, Committed, Failed, RolledBack |
| RawRecordParseStatus | Parsed, ParsedWithWarnings, Failed, Blank |
| IdentifierMappingStatus | SourceAsserted, Reviewed, Conflict |
| NominationStatus | Nominated, Withdrawn |
| EvaluationPlanStatus | Draft, Frozen |
| MatchState | Matched, Unmatched, Ambiguous, Incompatible, UnmatchedPrediction, UnmatchedNomination, UnmatchedExperimentalObservation, MultipleCandidateMatches, ReviewRequired, Excluded |
| EligibilityStatus | Eligible, Ineligible, Unknown |
| FindingSeverity / FindingStatus | Information, Warning, Error, Blocking / Open, Resolved, AcceptedWithLimitation, Dismissed |
| ValidationOutcome | Passed, Warning, Blocked, ReviewRequired, NotApplicable |
| ReviewDecisionType | Accept, Reject, AcceptWithLimitation, RequestMoreInformation |
| EvaluationRunStatus / EvaluationInputRole | Created, Completed, Failed / Nomination, Prediction, ExperimentalResult, ReconciliationResult |

## Unit normalization

`ConcentrationNormalizer` (`concentration-to-molar/1`) converts `M`, `mM`, `µM` (U+00B5), `μM` (U+03BC), `uM`, `nM` and `pM` to molar. It returns `NULL` (no normalized value) for unknown or non-concentration units such as `%`, and for missing, zero, negative or non-finite values. Example: 100 nM = 1e-7 M, pX = 7. Mass concentrations (for example µg/mL) are not converted because that needs a verified molecular weight.

`NegativeLogConcentrationConverter` (`concentration-to-negative-log10/1`) returns a separate derived pKD/pKi/pIC50/pEC50 value, molar evidence and qualifier for positive finite concentrations. It rejects already-logarithmic inputs; inequalities reverse direction under the negative logarithm (>10 micromolar becomes pX <5). It does not update scientific records. Finite zero/negative logarithmic values, percentages and temperature measurements are not rejected merely for their sign. Rule outcomes/actions surface unavailable or unsupported interpretations; see [ScientificValidationRules.md](ScientificValidationRules.md).

## Semantic guardrails

- `Nominated`, `Tested`, `Evaluable`, `Hit`, and `Advanced` describe different states/outcomes.
- Pending, failed, inconclusive, unavailable, and missing outcomes are not inactive compounds. A nominated compound without a result row has no result; it is not inactive.
- SPR affinity, percent binding, DLS solubility/aggregation, unrelated-target binding, and expert method rankings remain distinct evidence types.
- Prediction score, source measurement, normalized value, and adjudicated value are never interchangeable.
- Repeated compound identifiers in a source are not duplicates. Replicates and repeated rows are kept.
- A metric is unavailable when required evidence or denominators are missing or incompatible; do not substitute zero.
