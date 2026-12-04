# Local molecular-property modeling

## Current implementation and scope

Phase 7 implements a dependency-free C# workflow for a user-supplied local DeepChem Delaney ESOL CSV. It does not retrieve data, call a model service, use Python, install runtime packages, or make network requests. The schema mapping, source-version/license status and usage limitations are provisional until the exact local file and its source documentation are verified; see [SourceMapping.md](SourceMapping.md).

The workflow preserves log-solubility as a molecular-property endpoint (`LogSolubility`, `log10(mol/L)`), not potency. It creates a deterministic identity-grouped train/validation/test split, fits training-only standardization, compares a training-mean baseline with KNN candidates K=3/5/7 selected by validation MAE, then imports only held-out test predictions through the existing validation, reconciliation and frozen-plan evaluation pipeline. Published ESOL predictions are retained as source values but are not used in fitting or comparison. Missing measurements remain unavailable. Local outputs carry model, source and training fingerprints; prediction timestamps are not invented.

The workflow is available through the loopback-only `POST /api/molecular-properties/run` endpoint. It requires a multipart `file` and frozen `evaluationPlanId`; `randomSeed` is optional and defaults to 42. A successful response reports partition counts, fingerprints and per-model metric values with explicit denominators and unavailable reasons.

## Limitations and gates

- No real ESOL file was supplied during implementation. No real-data metrics are available.
- The expected headers, exact dataset version, checksum, license, attribution and redistribution terms are not verified. Do not publish or redistribute a source file or report containing it before checking its source documentation.
- A random historical holdout is not prospective validation. Do not describe the result as prospective performance or generalization to new chemistry beyond what the split and dataset support.
- This workflow is specifically for aqueous solubility and cannot be treated as a potency workflow, CACHE evaluation, or cross-endpoint comparison.
- Local SQLite audit records and fingerprints are reproducibility aids, not tamper-proof storage or regulatory compliance.
- No dashboard, production model registry, live inference, cloud deployment, external transfer or performance claim is in scope.

Before any real run, verify the local file's headers and source row grain, source/version, checksum, license/attribution, descriptor definitions and any measurement qualifiers or assay context available from the source. Preserve unknown metadata as unknown and keep public historical and synthetic data isolated.
