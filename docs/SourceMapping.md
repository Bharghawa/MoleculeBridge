# CACHE Challenge #1 source inspection and mapping

## Source and provenance

- Record: [CACHE Challenge #1 — WDR domain of LRRK2](https://zenodo.org/records/13820554)
- Record DOI: `10.5281/zenodo.13820554`; published record version 2.
- License shown in Zenodo API metadata: CC BY 4.0.
- Retrieval date: 2026-12-03. Files are stored locally under ignored `data/raw/cache1/`; do not commit them.
- CSV headers and workbook sheets were inspected from the downloaded files. Hashes below are SHA-256 computed locally; Zenodo's published MD5 checksums matched each downloaded file.
- Source-row numbers refer to physical CSV lines (header is line 1), unless described as workbook rows.

## File manifest

| File | Bytes | MD5 (Zenodo; verified) | SHA-256 (local) | Inspection result |
|---|---:|---|---|---|
| `all_data_with_structures.csv` | 3,210,453 | `98a0c4ff3360acea5ac940762764dc6a` | `d16bcba7cfd272ff928b2772d2502dd93bcd6be7d57330afa0e9ecde19f22f5b` | UTF-8 with BOM; 66 positional fields; 5,967 records after header, including one fully blank source line (line 5968); 5,966 nonempty rows. |
| `all_data_with_structures_vs2.xlsx` | 18,721,231 | `65e88bec0cd47753a1b9edd464e083c8` | `d51bb80e92e2e67f1637b7befdc3b85f76e8babcbb8386cdbf32a09e06653ce3` | One sheet, `Sheet0`; 5,969 worksheet rows, 66 columns. Row 1 contains grouped section labels, row 2 contains the column headings, and 5,966 source records are nonempty. |
| `Round1_hits_advanced_to_Round2.csv` | 8,940 | `a84049229c8ca3e4f6e40208183806c4` | `011758ef48b62b85cd381009f91b5179047f8de9a479a4ea03f5c39ff10d3f66` | Windows-1252, semicolon-delimited; line 1 groups fields by assay, line 2 has 15 column headings, 73 data rows; 18 participants and 73 distinct `cid` values. |
| `ranking_of_the_computational_methods_vs2.xlsx` | 26,377 | `cdbd03692c18ff90c23c5d7b052dc964` | `38914959f203a220f684e3ac5e6e9e21498df95957086af0318a217de1c10248` | One sheet, `Sheet1`; 618 formatted row elements, 25 nonempty rows (group labels, headings, and 23 participant records), 18 columns. |
| `understanding_SPR_data.docx` | 197,493 | `46d49f32b29ba041c0d669f3c24d3a4b` | `f5d6831f0798d143865319e337b83c89f1c246fe4d9fb8c9f26f1d8fa1500eb0` | Read for source-provided SPR interpretation and quality flags. |
| `understanding_DLS_data.docx` | 14,878 | `ad40d2eb04096215ba724d06315f46f3` | `e4fa460d0ef7d45358611304246a77ef95be0e22f62e4dbeb516be51f9c00543` | Read for source-provided solubility/aggregation context. |

## Main CSV positional headers and blank cells

Blank counts are over all 5,967 parsed records, including the fully blank line 5968. Headers must be handled positionally: four header positions are empty; `Experiment Date` appears twice; and position 7 contains two embedded BOM characters before `Assay Type`. A name-only dictionary mapping would lose column identity.

| Pos. | Exact observed header | Blank cells |
|---:|---|---:|
| 1 | `Compound` | 5,967 |
| 2 | `Participant` | 1 |
| 3 | `CACHE ID` | 1 |
| 4 | `Smiles` | 1 |
| 5 | `Stereochemistry` | 227 |
| 6 | *(empty)* | 5,967 |
| 7 | `\uFEFF\uFEFFAssay Type` | 1 |
| 8 | `Instrument` | 1 |
| 9 | `SPR Chip Type` | 1 |
| 10 | `Buffer` | 1 |
| 11 | `HTS stage` | 1 |
| 12 | `Target ID` | 1 |
| 13 | `Temperature (℃)` | 1 |
| 14 | `Flow rate (μl/min)` | 1 |
| 15 | `Contact time (s)` | 1 |
| 16 | `Dissociation time (s)` | 1 |
| 17 | `Protein Immobilization Conditions` | 1 |
| 18 | `Immobilized Protein Level (RU)` | 1 |
| 19 | `Immobilized Protein MW` | 1 |
| 20 | `compound concentration (μM)` | 629 |
| 21 | `Adjusted relative Run 1` | 632 |
| 22 | `Adjusted relative Run 2` | 5,967 |
| 23 | `Cut-off` | 632 |
| 24 | `Slope` | 629 |
| 25 | `Slow dissociation` | 629 |
| 26 | `R > Rmax` | 629 |
| 27 | `QC - Binding to reference` | 629 |
| 28 | `Min concentration (μM)` | 5,339 |
| 29 | `Max concentration (μM)` | 5,339 |
| 30 | `KD (M)` | 5,339 |
| 31 | `curated KD M` | 5,354 |
| 32 | `T(KD)` | 5,339 |
| 33 | `Rmax (RU)` | 5,339 |
| 34 | `curated Rmax RU` | 5,354 |
| 35 | `curation comment` | 5,615 |
| 36 | `T(Rmax)` | 5,339 |
| 37 | `offset (RU)` | 5,339 |
| 38 | `T(offset)` | 5,339 |
| 39 | `Affinity Chi2 (RU2)` | 5,339 |
| 40 | `% Binding` | 5,339 |
| 41 | `curated % Binding` | 5,677 |
| 42 | `Theoretical Rmax (RU)` | 5,339 |
| 43 | `Experiment Date` (SPR section) | 1 |
| 44 | *(empty)* | 5,967 |
| 45 | `Assay type 2` | 5,791 |
| 46 | `Buffer 2` | 5,791 |
| 47 | `dT 100uM` | 5,791 |
| 48 | `dT 200uM` | 5,791 |
| 49 | `dT 500uM` | 5,791 |
| 50 | `dT comment` | 5,878 |
| 51 | *(empty)* | 5,967 |
| 52 | `Assay Type 3` | 5,172 |
| 53 | `Buffer 3` | 5,172 |
| 54 | `sol 50uM` | 5,328 |
| 55 | `sol 100uM` | 5,328 |
| 56 | `sol 200uM` | 5,328 |
| 57 | `sol 500uM` | 5,712 |
| 58 | `agg 50uM` | 5,328 |
| 59 | `agg 100uM` | 5,328 |
| 60 | `agg 200uM` | 5,328 |
| 61 | `agg 500uM` | 5,712 |
| 62 | `Experiment Date` (assay 3 section) | 5,172 |
| 63 | *(empty)* | 5,967 |
| 64 | `Assay Type 4` | 5,868 |
| 65 | `19F NMR buffer` | 5,868 |
| 66 | `19F NMR confirms binding` | 5,868 |

## Main CSV field observations

| Observed source fields | Safe observation / mapping boundary |
|---|---|
| `Participant`, `CACHE ID`, `Smiles`, `Stereochemistry` | 5,966 nonempty rows; 23 distinct participant IDs and 2,669 distinct `CACHE ID` values / `(Participant, CACHE ID)` pairs. Keep source IDs and structures as source evidence; `Compound` is blank for all rows, so no compound name can be mapped from that column. |
| `HTS stage` | Across nonempty rows: `primary screen` 5,338; `hit confirmation -dose response` 628. Preserve source strings; do not treat them as model predictions or a universal outcome label. |
| `Target ID`, `Assay Type`, `Instrument`, and assay context fields | The populated `Target ID` observed is `LRRK2`, and assay type observed in position 7 is `SPR`. Keep source context; do not generalize to other targets or constructs. |
| Primary-screen response and quality fields (positions 20–27) | Preserve raw values/flags. The SPR guidance describes adjusted relative response and flags; thresholds and an activity label require source/domain review. |
| Dose-response fields (positions 28–43) | Preserve raw/curated values, units, fit/quality flags, and date separately. Do not derive a prospective prediction or silently repair missing values. |
| Assay 2/3/4 fields (positions 45–66) | Source labels cover thermal stabilization, solubility/aggregation, and 19F NMR in workbook grouped headings. Keep assay-specific measurements separate. |

The source contains 5,966 nonempty records but only 2,669 participant/CACHE-ID pairs. Every pair occurs two or three times (2,041 pairs twice; 628 pairs three times). Repeated rows include differing primary-screen values and/or dose-response context. Exact row grain and repeat semantics are unresolved; retain source row numbers and do not deduplicate automatically.

## Supplementary source structures

### Round 1 progression CSV

Line 1 is a grouped header with assay sections: LRRK2 SPR dose response, unrelated-target SPR dose response, aggregation, solubility, 19F NMR, and ITC. Line 2 contains these exact field names:

`smiles`, `cid`, `participant`, `8KSPR_KD`, `8KSPR_pcentBind`, `8KSPR_comment`, `8KSPR_nsd2_KD`, `8KSPR_nsd2_pcentBind`, `8KSPR_nsd2_comment`, `agg1`, `agg2`, `solub1`, `solub2`, `19F_NMR`, `binds in ITC`.

The 73 rows have 73 distinct `cid` strings and 18 distinct participant IDs. Keep this as separate historical progression/assay evidence. Do not equate advancement or any field with a model prediction. Value units/qualifier semantics require source documentation before numeric normalization.

### Published method-ranking workbook

`Sheet1` row 1 contains evaluator group labels; row 2 has 18 headings: `Participant`, `Participant ID`, `Computat. Method`, `Comments Evaluator #1`, `Score Evaluator #1`, `Comments Evaluator #2`, `Score Evaluator #2`, `Score Biophysics`, `Comments Evaluator #3`, `Score  Evaluator #3`, `Top Score Evaluator #3`, `Comments Evaluator #4`, `Score Evaluator #4`, `Top Score Evaluator #4`, `Score Medicinal Chemistry`, `Comments Evaluator #5`, `Score Computa-tional Chemistry`, `Aggregated Score`. There are 23 nonempty participant rows. The aggregated scores observed range from 8 to 18.

These are published expert evaluations of computational methods, not per-compound predictions or calibrated prediction scores. Keep them in a separate method-level evidence view; do not use for MAE/RMSE/Spearman or individual compound reconciliation.

## Scientific interpretation and limitations

The downloaded SPR guide explains that primary screening uses adjusted-relative response and dose response may report steady-state KD with fit/quality flags. It identifies possible reliability concerns such as no saturation, high chi-square relative to Rmax, low T(KD), high Rmax, offset, unrelated-target binding, solubility, and aggregation. The DLS guide treats solubility and aggregation as separate quality evidence. These definitions are not sufficient by themselves to establish an approved binary outcome or threshold for this application.

No inspected file provides an individual Genesis Ruby/Pearl/Sapphire prediction, model output score, or model prediction timestamp. Method-level expert rankings, historical nominations, experimental outcomes, and dataset ingestion times must not be represented as such. Historical replay is not prospective validation.

## Mapping readiness

- Implemented adapter `cache1-raw` (`cache1-raw/1`) for the two observed CSVs only. It preserves rows as positional raw evidence and attaches unresolved-mapping findings. Preview/commit does not map any source value to a canonical prediction, nomination or experimental-result entity.
- Verified runtime parsing matches the recorded local hashes and source record counts: main CSV `5,967` records (including the blank physical line), progression CSV `73` records. The adapter classifies the imports as `PublicHistorical`.
- Not ready to auto-collapse repeated participant/CACHE-ID rows, infer a compound name, create model prediction records, infer missing dates, or calculate model-performance metrics.
- Any future canonical mapping requires source-grain/domain review plus verification of field semantics and measurement relationships against the Zenodo paper and challenge materials. Preserve unmapped columns and source row numbers.

## Phase 4 scientific mapping matrix

The local CSVs and both guidance DOCX files were re-inspected. No original file was altered; all six SHA-256 values above still match. Positions are 1-based; main-file examples cite physical CSV rows. The table covers all 66 main positions through explicit fields or grouped ranges; exact headers remain in the positional inventory above.

References: **M** = main CSV / `Sheet0` (workbook group headings in row 1 and headers in row 2); **P** = progression CSV (group heading line 1, header line 2); **S** = local `understanding_SPR_data.docx`, sections on primary screening and dose response; **D** = local `understanding_DLS_data.docx`. All belong to Zenodo version 2 / DOI `10.5281/zenodo.13820554`, CC BY 4.0, with file-specific checksums in the manifest.

**Verified** means the narrow field meaning or raw preservation is directly supported; it does not certify complete row identity or comparison eligibility. **Provisional** means a plausible interpretation still needs scientific or namespace review. **Unresolved** means canonical meaning/relationship is not established. Proposed canonical fields are design candidates only: the implemented adapter still writes raw rows exclusively.

| Original column / position | Observed value examples | Published definition / reference | Proposed canonical field | Confidence | Required transformation | Review requirement | Supported use / unsupported use |
|---|---|---|---|---|---|---|---|
| M 1 `Compound`; 6, 44, 51, 63 blank headings | Empty in all records | M positional source only | RawSourceRecord cells; no compound name | Verified (raw only) | None; preserve positions/nulls | No meaning assigned to empty headings | Raw evidence / no inferred names or metadata |
| M 2 `Participant` | Row 2 `1183`; row 3 `1195` | M participant label; ranking workbook separately lists participants | CompoundNomination.ParticipantIdentifier, with dataset/participant namespace | Provisional | Preserve exact source token | Confirm submitting-method identity, cohort and row grain | Participant-scoped evidence / no inferred provider/model version |
| M 3 `CACHE ID` | Row 2 `CACHE-HO_1183_2`; row 3 `CACHE-HO_1195_13` | M published source identifier | CompoundIdentifier.ExternalId and source namespace | Provisional | Preserve exact string; namespace must include dataset/participant | Confirm molecular-form identity and link to progression `cid` | Source-specific ID / not globally unique or an automatic merge key |
| M 4 `Smiles`; 5 `Stereochemistry` | Row 2 SMILES begins `Cc1ccc2`; row 2 `Achiral` plus `None` fields; row 3 `Diastereomeric mixture` | M deposited structures and annotations | Compound.OriginalStructure/StructureFormat; raw stereo annotation | Verified (representation only) | Keep complete original string and annotation; no structure normalization | Review salts, stereochemistry and molecular forms before identity adjudication | Original representation / no chemical-equivalence claim |
| M 7 embedded-BOM `Assay Type` | Row 2 `SPR` | M; S defines SPR response and affinity | AssayDefinition.Method | Verified (method label) | Header identified by position; keep original BOM-bearing header | Context/protocol/construct still needed | Method evidence / not proof every row is KD |
| M 8 `Instrument`; 9 `SPR Chip Type`; 10 `Buffer` | Row 2 `Biacore 8K`, `SA`, `10mM HEPES pH 7.5, 150mM NaCl, 0.01% Tween 20, 2% DMSO` | M context, S assay interpretation | AssayDefinition.Description / preserved context | Verified (raw context) | No inferred protocol version or condition ID | Approve structured context representation before comparison | Context display / not machine-verified protocol equivalence |
| M 11 `HTS stage` | Row 2 `primary screen`; row 16 `hit confirmation -dose response` | M stage labels; S separates screening from affinity fitting | Separate assay contexts; raw stage annotation | Verified (stage), unresolved (round) | Preserve label, do not rename as nomination round | Determine repeated-row/round grain | Screen versus titration distinction / not Round 1 versus Round 2 |
| M 12 `Target ID` | Row 2 `LRRK2` | M symbol; dataset title identifies WDR domain | ScientificTarget.Symbol; construct context pending | Provisional | Preserve symbol; accession/namespace remain unknown | Obtain exact accession, organism and tested construct from sufficient source evidence | Source label / not fabricated UniProt accession or full-length construct |
| M 13 temperature; 14 flow; 15 contact; 16 dissociation | Row 2 `25`, `40`, `60`, `60` | M headers declare degrees C, microlitres/min, seconds, seconds | Assay context raw values/units | Verified (header units) | Keep declared units; no potency conversion | Approve structured condition mapping | Conditions / not binding outcome |
| M 17 immobilization conditions; 18 protein level; 19 protein MW | Row 2 conditions begin `3 injections of 50 mM NaOH`; `4145` RU; `47300` | M; S expected Rmax relates to immobilized protein and 1:1 binding | Assay context / raw evidence | Provisional | Preserve text/number; do not assume missing MW unit | Protein MW is not compound MW; require unit/construct verification | Quality context / no compound mass-to-molar conversion |
| M 20 `compound concentration` | Row 2 `50`; row 27 `100` | M header micromolar | Experimental context concentration | Verified (unit), provisional (measurement grain) | Parse invariant numeric and retain original; optional micromolar-to-M only as context | Confirm actual condition/row relationship | Assay dosing context / not predicted potency or KD |
| M 21 `Adjusted relative Run 1`; 22 `Adjusted relative Run 2`; 23 `Cut-off` | Row 2 `0.32`, blank, `Below`; row 3 `-0.19`; row 5 `Above` | S normalized adjusted-relative binding response; M labels | Separate screening observation + published flag | Provisional | Preserve signed value, empty run 2 and annotation independently | Resolve fraction/percent representation and published cut-off use | Historical response/flag / not KD, universal hit or individual prediction |
| M 24 `Slope`; 25 `Slow dissociation`; 26 `R > Rmax`; 27 reference-binding QC | Row 2 `No`, `No`, `No`, `2.39`; row 6 slow dissociation `Yes` | S screening quality flags; M reference QC header | Validation/quality annotations linked to source row | Provisional | Preserve yes/no and numeric QC separately | Confirm definitions and eligible use; no inferred binary outcome | Source quality evidence / no automatic inactive/hit label |
| M 28/29 min/max concentration | Row 16 `2.5`, `200` micromolar | M headers; S saturation depends on tested concentration range | Assay dosing range context | Verified (units), provisional (association) | Retain original range and units | Confirm titration/replicate grain | Fit-quality context / not an activity threshold |
| M 30 `KD (M)` | Row 16 `0.00021`; row 17 `4.8E-5` | S steady-state KD for weak binders; M molar header | ExperimentalResult original KD, unit M | Verified (endpoint/unit), provisional (record mapping) | Parse numeric preserving source text, qualifiers and row | Establish result identity, quality eligibility and construct | Source-backed KD observation / no kinetic-fit assumption or direct IC50 equivalence |
| M 31 `curated KD M`; 35 `curation comment` | Row 16 `2.12E-04`; row 17 `NA`, `Low binding signal without a dose response` | M published curation alongside originals | Separate derived/curated observation + review evidence | Provisional | Preserve original and curated separately; `NA` stays unavailable, not zero | Define curated/original relationship and reason, never overwrite original | Curation evidence / not an app-created correction or exact duplicate |
| M 32 `T(KD)`; 33/34 original/curated Rmax; 36 `T(Rmax)` | Row 16 `11.63`, `34`, `17`, `22.53` | S fit reliability and extrapolated maximum RU; M T labels | Quality evidence, not potency values | Provisional | Preserve numbers and explicit RU units; do not invent T units/formula | Review fit statistics and curation relationship | Reliability review / no new scoring formula |
| M 37 offset; 38 `T(offset)`; 39 `Affinity Chi2 (RU2)`; 42 theoretical Rmax | Row 16 `0.13`, `1.15`, `0.02`, `34` | S offset near zero, fit residual and expected Rmax; M declared units | Separate quality/context fields | Provisional | Keep raw offset RU, Chi2 RU2 and fit metadata | Approve source quality rules and dimensional interpretation | Source flag review / not independent assay endpoints or predictions |
| M 40 `% Binding`; 41 `curated % Binding` | Row 16 `101`, `50` | M percentage headers; S binding-response context | Separate original/curated percentage observations | Provisional | Preserve even values over 100; no automatic clipping | Resolve denominator, quality and curation | Percent response / not molar concentration |
| M 43 SPR `Experiment Date` | Row 2 `2023-06-19`; row 16 `2023-07-10` | M date-only field | Experimental source-date context | Provisional | Preserve date text; no invented time/zone | Decide representation without false timestamp precision | Experimental date evidence / not AvailableAt, PredictedAt or ingestion time |
| M 45 assay 2; 46 buffer 2; 47-49 dT at 100/200/500uM; 50 comment | Row 4 `DSF`, buffer begins `50mM HEPES`, dT `0.4`, `-4.7`, `1.2`; row 16 `Good curve` | M / workbook thermal-stabilization grouping; no dedicated DSF guide inspected | Separate thermal-shift assay + raw measurements/notes | Provisional | Keep signed dT and each concentration; unit/definition must be confirmed | Review temperature-change unit and protocol | Orthogonal thermal evidence / not KD or universal zero/negative rejection |
| M 52 assay 3; 53 buffer 3 | Row 4 `DLS`, `10mM Hepes, 150mM NaCl, 2% DMSO, pH 7.5` | M; D describes solubility/aggregation | Separate DLS assay context | Verified (method), provisional (protocol) | Preserve exact context | Establish protocol and condition references | DLS context / never potency-equivalent to SPR |
| M 54-57 sol at 50/100/200/500uM | Row 4 `100.`, `100.`, `75.`, blank | D describes laser-power reduction with precipitation; M concentration labels | Separate solubility/laser quality observations | Provisional | Keep values/concentration labels; no molar interpretation of response | Verify response unit and `sol` mapping before canonical normalization | Quality context / not absolute KD, measured inactive or whole-cohort denominator |
| M 58-61 agg at 50/100/200/500uM | Row 4 `1063`, `1406`, `4569`, blank | D scattering increases with aggregation, in counts per second | Separate aggregation/scattering observations | Provisional | Preserve each value and concentration; no potency conversion | Confirm column-to-instrument quantity and units | Aggregation quality / not potency |
| M 62 assay-3 `Experiment Date` | Row 4 `2023-06-29`; row 42 `2022-12-06` | M second date column | DLS source-date context | Provisional | Keep distinct positional date-only evidence | Time/zone/availability unknown | Assay-specific date / not SPR date or prospective chronology |
| M 64 assay 4; 65 NMR buffer; 66 NMR confirms binding | Row 4 `19F NMR`, `PBS`, `Does not confirm`; row 59 `Confirms` | M / workbook orthogonal-assay grouping | Separate qualitative confirmation result | Provisional | Preserve exact category; never convert absent category to negative | Confirm annotation scope, protocol and link grain | Orthogonal published annotation / not numerical prediction or universal final activity |
| P 1 `smiles`; 2 `cid`; 3 `participant` | Source row 3 `CACHE_1181_33`, participant `1181`, deposited SMILES begins `O=C(CN1` | P source identifiers in published advancement subset | Namespaced identity / separate progression evidence | Provisional | Preserve exact tokens; do not replace `CACHE_` with `CACHE-HO_` | Verify linkage and whether source membership alone supports advancement annotation | Published subset membership / not complete nomination cohort or automatic main-file join |
| P 4-6 `8KSPR_KD`, percent bind, comment | Row 3 `123`, `100`, blank; row 4 `35`, `53`, `low binding` | P LRRK2 SPR grouped heading; unit not in field header | Separate SPR observations/notes | Unresolved (numeric unit) | No conversion until documented unit/qualifier established | Numeric scale and result grain required | Raw historical evidence / not assumed nM/micromolar |
| P 7-9 NSD2 SPR KD, percent bind, comment | Row 3 `-`, `41`, `low binding` | P unrelated-target grouped heading | Separate counterscreen target/result evidence | Provisional (role), unresolved (unit/construct) | Preserve `-` as source token, not zero | Confirm NSD2 construct, unit and result status | Counterscreen context / not equivalent LRRK2 activity |
| P 10-13 `agg1`, `agg2`, `solub1`, `solub2` | Row 3 `9313`, `11994`, `25`, `20` | P grouped aggregation/solubility; D general context | Separate DLS quality evidence | Unresolved (conditions/units) | No implicit replicate averaging or concentration assignment | Define suffix 1/2, conditions and units | Raw context / no invented replicate/condition IDs |
| P 14 `19F_NMR`; 15 `binds in ITC` | Row 3 blank/blank; row 4 `no`/`no` | P orthogonal assay categories | Separate qualitative observations | Provisional | Preserve blanks and exact tokens | Confirm categories, availability and scope | Published qualitative evidence / blanks are not inactive |
| Ranking workbook participant and evaluator score columns | 23 participant rows; aggregate score 8-18 | Ranking workbook `Sheet1`, separate expert method evaluation | Reference evidence only; no prediction field | Verified (method-level grain) | Preserve separately; no per-compound score expansion | Confirm reuse/attribution for future display | Published rankings / never MAE/RMSE input or individual model output |

### Source interpretation and decisions not implemented as scientific policy

The SPR guide states that steady-state fitting is used for weak binders lacking sufficient reliable kinetic information. RU is response, extrapolated Rmax is maximum binding response, and expected Rmax assumes 1:1 binding. Its adjusted-relative response cut-off >0.5 is a **rule of thumb conditioned on flags**, not an approved application activity definition. The source also discusses saturation, KD relative to maximum tested concentration, Chi2 relative to Rmax, T(KD), offset, unrelated-target binding, solubility and aggregation. Preserve these as source evidence; no new scoring algorithm or binary hit label was implemented.

The DLS guide treats reduced laser power as precipitation evidence and concentration-dependent scattering as aggregation evidence. It highlights behavior below twice KD and cites DOI `10.1021/acs.jmedchem.1c01547`. This is selected-compound quality context, not a complete potency cohort or a substitute for SPR. The app does not operationalize these guide thresholds without scientific review.

Repeated main-file `(Participant, CACHE ID)` occurrences remain **unresolved**: 2,041 pairs occur twice and 628 occur three times. Different screening/titration values and repeated orthogonal columns must not be collapsed into duplicates, independent experiments, nomination events or replicates without a source-backed relationship. `HTS stage` is not a nomination round. Main identifiers and progression `cid` have different observed prefixes; no string-rewrite join was approved.

**Feasibility decision:** a raw-evidence historical review is supported now. A scientifically defensible canonical nomination-to-outcome demonstration is **not yet supported by the adjudicated mappings**: complete nomination cohort/round grain, identifier linkage, exact construct, progression assay units, quality/curation policy and outcome definition are unresolved. The 73 advanced records are a selected subset, not an unselected hit-rate denominator. Keep historical rows raw-only and use isolated synthetic fixtures for validation mechanics. No individual Ruby/Genesis/model prediction, timestamp or numerical score can be obtained from these fields.

Phase 4 verification imported both real CSVs into an isolated temporary database and validated them independently: 5,967 and 73 V01 ReviewRequired findings respectively, no blocked/Passed/Warning/NotApplicable findings, no canonical additions, and no synthetic/historical combination. The main preview explicitly signaled truncation at 200 findings; all 5,967 run findings were persisted.

## Synthetic import mapping version 3

These are local, explicitly synthetic contracts, not CACHE/ESOL canonical mappings. Adapter IDs remain `synthetic-predictions` and `synthetic-experiments`; mapping versions are now `synthetic-predictions/3` and `synthetic-experiments/3`. Prior /1 and /2 raw/import evidence is not modified.

| Optional source field | Mapping / boundary |
|---|---|
| `compound_identifier_namespace` (both adapters) | Explicit source-specific namespace. Omission retains the existing adapter namespace behavior. Reuse is classification-checked; this field does not confer Reviewed identity status, merge by structure or override source identity. |
| `context_kind` (experiments) | `Assay` by default, or explicit `MolecularProperty`. Invalid contexts are rejected with preserved raw evidence/findings. |

MolecularProperty observations must explicitly declare target-free `LogSolubility` and exact unit `log10(mol/L)`. An assay method is required for Assay context, not inferred for a target-free property. Incompatible endpoint/unit/target contexts stay raw with rejection findings, not canonical observations. Original values, qualifiers, missing status and source timestamps remain unchanged; recording time is separate.

The checked-in [prediction CSV](../samples/imports/synthetic-property-predictions.csv) and [observation JSON](../samples/imports/synthetic-property-observations.json) each contain six labelled synthetic golden examples and explicitly name namespace `synthetic-property-golden`. They reuse existing reviewed fixture identifiers without creating new review decisions. Predictions are fixed fixture values, not fitted ESOL model outputs.

The observation sample's verified SHA-256 is `1ae225121f980cc9de425e9ac1386f6a0f45c65cb5af9a2a21e6dce86de5da9b`; uploaded bytes and their checksum-addressed stored original match exactly. Reimported prediction recording times are current and cannot be treated as pre-outcome evidence. The eligible browser demonstration uses preserved original golden predictions plus uploaded observations; no chronology or scientific compatibility rule is bypassed. See [Progress.md](Progress.md) for actual IDs, metrics and evidence-export verification.

## Delaney ESOL local-file mapping (provisional)

No Delaney ESOL CSV or source documentation was present locally when this adapter was implemented. No file was downloaded. The following mapping is based on the expected named-column schema and remains provisional until checked against the exact user-supplied file and its source documentation.

| Expected source column | Current use | Unresolved evidence |
|---|---|---|
| `Compound ID` | Source-specific compound identity | Confirm namespace and source-version semantics. |
| `SMILES` | Identity grouping and input evidence | Confirm source version and any standardization already applied. |
| `Minimum Degree` | Descriptor feature | Confirm exact definition and provenance. |
| `Molecular Weight` | Descriptor feature | Confirm units and calculation. |
| `Number of H-Bond Donors` | Descriptor feature | Confirm calculation convention. |
| `Number of Rings` | Descriptor feature | Confirm calculation convention. |
| `Number of Rotatable Bonds` | Descriptor feature | Confirm calculation convention. |
| `Polar Surface Area` | Descriptor feature | Confirm units and calculation. |
| `measured log solubility in mols per litre` | Experimental endpoint `LogSolubility`, unit `log10(mol/L)` | Qualifier, assay/protocol, measurement date, availability time, and replicate meaning are not supplied by the adapter. |
| `ESOL predicted log solubility in mols per litre` | Preserved as a published source value only | Not used as a training target, model input, baseline, or evaluated model output. |

The adapter records the exact source row and raw file evidence through the existing import pipeline. Blank measurements remain unavailable rather than zero or inactive. Rows are grouped by compound identifier and SMILES for deterministic splitting; multiple rows remain separate observations but are kept in the same split group when identities overlap.

The expected source publisher is DeepChem and the dataset is classified `PublicHistorical`; the exact file version, checksum, license, attribution and redistribution terms remain unknown until a source-verified local file is supplied. Do not report real-data metrics or redistribute the dataset before those checks. This mapping does not resolve any CACHE source fields and cannot be combined with CACHE evidence.
