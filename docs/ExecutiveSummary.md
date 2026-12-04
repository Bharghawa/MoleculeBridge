# MoleculeBridge Executive Summary

## Business context

MoleculeBridge is an independent, locally runnable proof of concept for connecting molecular model outputs to experimental evidence, scientific validation, reconciliation and performance evaluation. It is designed as reusable engineering evidence for technical discovery, not as a Gilead or Genesis system.

## Scientific integration challenges

Small-molecule research commonly combines source data, compound identifiers, model metadata, experimental records and review decisions across tools and providers. Common implementation concerns include preserving raw evidence, avoiding false inactive labels, keeping historical and synthetic data separate, identifying compatible assays and endpoints, and comparing only identical eligible populations.

## What the POC demonstrates

- Source-grounded import and traceable raw evidence.
- Explicit synthetic/historical data classification.
- Deterministic scientific validation and documented exclusions.
- Prediction-to-experiment reconciliation.
- Frozen-plan performance evaluation and JSON evidence export.
- Native C# execution of Training Mean and KNN models.
- A guided workflow across six existing application pages.

## Why evidence traceability matters

An evaluation should preserve the exact predictions, observations and reconciliation results used. Missing measurements, incompatible endpoints and unknown metadata should remain unavailable rather than become false zeros or inactive results. Independent evaluation and source checksums support review and reproducibility; local SQLite controls are not tamper-proof storage or regulatory compliance.

## Implemented synthetic demonstration

A deterministic 160-record molecular-property dataset was created, with 109 training, 23 validation and 24 held-out test records. Four records with missing measurements were excluded, not inactive. KNN K=3 was selected only from validation MAE; the held-out test data was not used for fitting or model selection.

Both native C# models generated predictions for the same 24 compounds:

| Metric | Training Mean | KNN | Difference |
|---|---:|---:|---:|
| MAE | 0.948 | 0.411 | -0.537 |
| RMSE | 1.172 | 0.532 | -0.640 |
| Mean signed error | -0.020 | +0.008 | +0.028 |
| Pearson | N/A | 0.894 | N/A |
| Spearman | N/A | 0.891 | N/A |
| Coverage | 24/24 | 24/24 | Identical |

These values demonstrate the software workflow only. They must not be described as validated molecular prediction performance or a 56.6% improvement in real research accuracy.

## Potential integration opportunities

The POC could inform reusable adapters, model-result contracts, evidence review screens, reconciliation services and controlled evaluation workflows alongside existing research applications. It does not establish Gilead architecture requirements or claim an existing process is inadequate.

## Verification

- 133 automated tests passed; 0 failed or skipped.
- .NET build: 0 warnings and 0 errors.
- Six pages verified through the browser.
- End-to-end synthetic workflow executed through UI actions.
- Original database checksum remained unchanged.

## Limitations and next steps

Real ESOL execution remains blocked by source availability and provenance review. CACHE is raw-only pending scientific mapping review. No Genesis integration, direct Gilead internal integration or real-world model validation exists. GxP, security and production requirements remain unconfirmed. Selection state resets on a full reload and two guided steps require manual confirmation.

The recommended next step is stakeholder review of existing scientific AI integrations, evaluation needs and authorized public or internal pilot requirements. Further investment should follow confirmed requirements rather than assumed gaps.
