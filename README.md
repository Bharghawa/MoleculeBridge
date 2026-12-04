# MoleculeBridge

### Molecular AI Integration & Evidence Evaluation

## Overview

MoleculeBridge is a proof-of-concept application designed to connect AI-generated molecular predictions with experimental results, identify data issues, compare model performance and preserve supporting evidence.

The application demonstrates how pharmaceutical research teams could evaluate predictions from different AI models using consistent scientific rules and experimental data.

It is an independent, locally runnable POC and is not an official Gilead or Genesis application. No confidential data, internal system integrations or proprietary AI models are used.

## Problem Statement

AI models help pharmaceutical researchers predict the properties of chemical compounds before conducting laboratory experiments.

However, evaluating these predictions can involve several challenges:

- Predictions and experimental results may come from different systems.
- Compound identifiers, measurement units and scientific properties may differ.
- Experimental results may be missing or incomplete.
- Different AI models may need to be compared using the same test data.
- Previous evaluation results may need to be reviewed and reproduced.

MoleculeBridge demonstrates how these activities can be handled through a single, reusable application.

These are potential research challenges, not confirmed issues within any specific organization.

## How It Works

1. **Import Data** — Import AI predictions and experimental results from supported CSV or JSON files.
2. **Validate Data** — Identify missing information, incompatible measurements and other data issues.
3. **Match Records** — Connect predictions with their corresponding experimental results.
4. **Evaluate Performance** — Calculate how closely predictions match the reference results.
5. **Compare Models** — Compare different models using the same eligible test records.
6. **Export Evidence** — Download the supporting information behind each evaluation.

## Application Features

| Page | Purpose |
|---|---|
| Dashboard | View research statistics, model performance and workflow status. |
| Data Workspace | Import, search, filter and inspect scientific records. |
| Model Registry | Manage model information, versions and local model execution. |
| Reconciliation Center | Match predictions with compatible experimental results. |
| Validation & Exceptions | Identify data issues and review scientific validation results. |
| Performance & Evidence | Compare models, investigate prediction errors and download supporting evidence. |

## Example Use Case

Suppose an AI model predicts the properties of three compounds. A laboratory later provides experimental results for those compounds.

| Compound | Predicted value | Experimental value | Absolute difference |
|---|---:|---:|---:|
| Compound A | 90 | 85 | 5 |
| Compound B | 80 | 30 | 50 |
| Compound C | 70 | 72 | 2 |

MoleculeBridge checks whether the records are compatible, matches the corresponding compounds, calculates prediction errors and highlights differences that may require further investigation.

The above values are illustrative.

Unlike a simple file comparison, MoleculeBridge also checks scientific compatibility, missing measurements, model versions, repeated observations and evaluation eligibility.

## Machine Learning Demonstration

The application includes two locally executable machine learning models:

- **Training Mean:** Predicts the average value learned from the training dataset.
- **K-Nearest Neighbors (KNN):** Predicts values using similar examples from the training dataset.

Both models demonstrate molecular solubility prediction using generated synthetic data.

### Demonstration Dataset

| Category | Records |
|---|---:|
| Total synthetic compounds | 160 |
| Training records | 109 |
| Validation records | 23 |
| Held-out test records | 24 |
| Excluded records with missing measurements | 4 |
| Model-generated predictions | 48 |

Both models are evaluated using the same 24 held-out compounds.

### Model Comparison Results

| Metric | Training Mean | KNN |
|---|---:|---:|
| Mean Absolute Error (MAE) | 0.948 | 0.411 |
| Root Mean Squared Error (RMSE) | 1.172 | 0.532 |
| Mean Signed Error | -0.020 | +0.008 |
| Pearson Correlation | N/A | 0.894 |
| Spearman Correlation | N/A | 0.891 |
| Evaluation Coverage | 24/24 | 24/24 |

Lower MAE and RMSE values indicate smaller prediction errors.

These results are calculated by the application using synthetic data. They demonstrate the functionality of the evaluation workflow, not validated real-world molecular prediction accuracy.

## Technology Stack

| Component | Technology |
|---|---|
| Frontend | Blazor |
| Backend | ASP.NET Core / .NET 10 |
| Programming Language | C# |
| Database | SQLite |
| Database Framework | Entity Framework Core |
| Machine Learning | Native C# — Training Mean and KNN |
| API Documentation | OpenAPI |
| Automated Testing | xUnit |
| Development Environment | Visual Studio Code |

The application does not require paid AI APIs, cloud infrastructure, GPUs or external AI agents.

## Getting Started

### Prerequisites

- Windows
- Visual Studio Code
- Git
- .NET 10 SDK

The application was verified using .NET SDK 10.0.203. The current C# Dev Kit diagnostic requires SDK 10.0.400 or later.

### Build and Test

Run the following commands from the repository root:

```powershell
dotnet restore
dotnet tool restore
dotnet build
dotnet test
```

### Run the Application

Use an isolated synthetic demonstration database:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"

$env:ConnectionStrings__MoleculeBridge = "Data Source=App_Data/moleculebridge-phase9-demo.db"

$env:Database__ApplyMigrationsOnStartup = "true"

$env:Database__SeedSyntheticDemo = "true"

$env:Database__SeedSyntheticPropertyDemo = "true"

dotnet run --project src\MoleculeBridge.Web --urls http://localhost:5225
```

Open the application in your browser:

http://localhost:5225

The application is intended for local development and demonstration only.

## Guided Demonstration

Open the Dashboard and follow the **Synthetic Guided Demo**:

1. Select the synthetic dataset.
2. Execute Training Mean and KNN from the Model Center.
3. Inspect the generated predictions in Data Workspace.
4. Run scientific validation.
5. Match predictions with experimental observations.
6. Review the model comparison and prediction errors.
7. Download the evaluation evidence.

If the demonstration models have already been executed, existing results can be reviewed without repeating the execution.

## Potential Business Value

MoleculeBridge demonstrates reusable software capabilities that could help research teams:

- Reduce manual scientific data comparison.
- Identify missing or incompatible information.
- Integrate predictions from multiple AI providers.
- Evaluate models using consistent rules.
- Investigate prediction discrepancies.
- Reproduce previous evaluation results.
- Preserve supporting scientific evidence.

These potential benefits would need to be assessed against existing research systems and actual business requirements.

## Current Status

The synthetic proof of concept is complete.

| Verification | Status |
|---|---|
| Application pages | 6 verified |
| Automated tests | 133 passed |
| Failed or skipped tests | 0 |
| Build warnings | 0 |
| Build errors | 0 |
| Scientific validation rules | 13 |
| Local machine learning models | 2 |
| End-to-end synthetic workflow | Verified |
| Browser verification | 1920×1080 and 1280×800 |
| Evidence export | Verified |

## Known Limitations

- Current model evaluation uses generated synthetic data.
- Real-data evaluation using the Delaney ESOL dataset remains pending source and usage-rights verification.
- Public CACHE research data remains raw-only pending scientific mapping review.
- No direct integration with Genesis or Gilead systems has been implemented.
- The application is not production-ready or GxP validated.
- Local evidence protections prevent accidental changes but are not tamper-proof.
- Potential business benefits have not yet been validated against an actual organizational workflow.

## Future Opportunities

Subject to business requirements and appropriate approvals:

- Integration with external molecular AI platforms.
- Integration with existing laboratory and research systems.
- Evaluation using approved scientific datasets.
- Automated scientific data exchange.
- Additional molecular property evaluation.
- Enterprise security and deployment.

## Documentation

| Document | Description |
|---|---|
| [Executive Summary](docs/ExecutiveSummary.md) | Business overview and potential value. |
| [Architecture](docs/Architecture.md) | Application architecture and components. |
| [Development Specification](docs/DevelopmentSpecification.md) | Original development requirements. |
| [Progress](docs/Progress.md) | Development history and verification results. |
| [Data Dictionary](docs/DataDictionary.md) | Scientific data and database definitions. |
| [Source Mapping](docs/SourceMapping.md) | Dataset sources and mapping details. |
| [Scientific Validation](docs/ScientificValidationRules.md) | Scientific validation rules. |
| [Reconciliation Engine](docs/ReconciliationEngine.md) | Prediction-to-experiment matching. |
| [Performance Evaluation](docs/PerformanceEvaluation.md) | Model evaluation methodology. |
| [ML Integration](docs/MLIntegrationPlan.md) | Machine learning implementation. |
| [Leadership Presentation](docs/LeadershipPresentation.md) | Presentation content. |
| [Demo Script](docs/LeadershipDemoScript.md) | Application demonstration instructions. |
| [Technical Handover](docs/TechnicalHandover.md) | Technical setup, APIs and implementation details. |
| [Evidence Inventory](docs/EvidenceInventory.md) | Verification artifacts and supporting evidence. |

## Data and Security

Synthetic and public historical data must remain separate. Do not commit local databases, raw research files, confidential information or credentials to source control.

Verify dataset permissions, licenses and attribution before importing or distributing scientific data.

---

**MoleculeBridge — Connecting AI Predictions with Experimental Evidence.**
