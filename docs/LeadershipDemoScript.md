# MoleculeBridge Five-Minute Demonstration Script

## Preparation

1. Start the isolated demonstration database:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ConnectionStrings__MoleculeBridge = "Data Source=App_Data/moleculebridge-phase9-demo.db"
$env:Database__ApplyMigrationsOnStartup = "true"
$env:Database__SeedSyntheticDemo = "true"
$env:Database__SeedSyntheticPropertyDemo = "true"
dotnet run --project src\MoleculeBridge.Web --urls http://localhost:5225
```

2. Open `http://localhost:5225/`.
3. Keep the Synthetic data mode selected.
4. Do not alter database records or call APIs manually.

## 1. Dashboard - 35 seconds

**Navigation:** Dashboard `/`.

**Action:** Point to the latest model comparison, Synthetic notice, MAE, RMSE and 24/24 coverage.

**Expected result:** KNN MAE 0.411 and RMSE 0.532; Training Mean 0.948 and 1.172. Explain that these values are generated software demonstration results.

**Limitations:** This is not real molecular-model performance.

## 2. Synthetic dataset and evidence - 35 seconds

**Navigation:** Data Workspace `/workspace`.

**Action:** Show the persisted records, Synthetic mode and source evidence. Open a raw record if practical.

**Expected result:** 160 generated compounds; 109 training, 23 validation and 24 test rows; four excluded for missing measurements. Source and file checksum references remain visible.

**Limitations:** The descriptors and measurements are generated, not laboratory data.

## 3. Execute Training Mean and KNN - 40 seconds

**Navigation:** Model Registry → Model Center `/models?tab=center`.

**Action:** Explain the Synthetic demonstration panel. Since the comparison is already executed in the demo database, select **Compare model performance** or, in a fresh demo database, use the execution action if available.

**Expected result:** Training Mean and KNN are separate native C# models. K=3 is selected using validation MAE; held-out test data is not used for training or model selection.

**Limitations:** Real ESOL execution remains disabled until the source, provenance and usage rights are verified.

## 4. Scientific validation - 45 seconds

**Navigation:** Validation & Exceptions `/validation`.

**Action:** Preview findings, review the missing-measurement rule and persist the validation run.

**Expected result:** The demo cohort is selected. Missing observations are excluded and review-required; they are not inactive or false zero values.

**Limitations:** A passed engineering check is not scientific approval.

## 5. Reconciliation - 50 seconds

**Navigation:** Reconciliation Center `/reconciliation`.

**Action:** Confirm the eligible molecular-property demo cohort, frozen plan and held-out experimental batch. Select preview, then persist reconciliation.

**Expected result:** 24 candidate pairs, 24 matched, 24 eligible and no incompatible pairs.

**Limitations:** Reconciliation associates evidence only under the frozen compatibility rules; it does not infer experimental meaning.

## 6. Model comparison - 35 seconds

**Navigation:** Performance & Evidence `/evaluation`.

**Action:** Point to the shared-scale bars, scatter plot and discrepancy table.

**Expected result:** MAE/RMSE and mean signed error for both models, Pearson/Spearman where defined, and 24/24 coverage. Training Mean correlation is N/A because predictions are constant.

**Limitations:** Do not imply real drug-discovery performance or causal model superiority.

## 7. Evidence export - 20 seconds

**Navigation:** Performance & Evidence.

**Action:** Select JSON evidence for Training Mean or KNN.

**Expected result:** The manifest identifies the run, plan, reconciliation snapshot, classification and exact input references. It includes source filenames, checksums and row numbers.

**Limitations:** The download is local POC evidence, not tamper-proof or GxP evidence.

## 8. Potential integration - 30 seconds

**Navigation:** Dashboard or Architecture slide.

**Message:** Position the POC as reusable evidence-flow components that could complement existing model registries, data platforms and research applications. Ask which workflow, provider and authorization requirements should be reviewed.

**Do not demonstrate:** live Genesis access, real ESOL data, public historical model performance or enterprise deployment.
