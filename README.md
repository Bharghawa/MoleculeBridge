# MoleculeBridge

### Connecting Molecular AI Predictions with Experimental Evidence

**Scientific Data Integration | Model Evaluation | Evidence Traceability**

---

## 1. Overview

MoleculeBridge is a working proof of concept (POC) that helps research teams connect AI-generated molecular predictions with laboratory results, evaluate prediction accuracy and identify differences that require scientific investigation.

The application brings data integration, scientific validation, model comparison and evidence management into a single research workspace.

Its objective is to demonstrate reusable software capabilities that could complement existing drug discovery platforms and research applications, rather than replace them.

## 2. Why MoleculeBridge?

Pharmaceutical companies use AI models to predict how chemical compounds may behave before conducting laboratory experiments.

When experimental results become available, researchers need to answer several important questions:

- How accurate were the AI predictions?
- Are the predictions and laboratory measurements suitable for comparison?
- Which compounds show large differences?
- Which model performs better under the same evaluation conditions?
- Can previous evaluation results be reproduced and explained?

Answering these questions becomes more complex when multiple AI providers, research programs, laboratory systems and scientific data formats are involved.

MoleculeBridge demonstrates an automated and standardized approach to addressing these challenges.

## 3. A Simple Example

Imagine a research team receives predictions from two AI models and subsequently obtains laboratory results.

| Compound | AI Model A | AI Model B | Laboratory result |
|---|---:|---:|---:|
| Compound 001 | 60 | 85 | 90 |
| Compound 002 | 60 | 35 | 30 |
| Compound 003 | 60 | 72 | 75 |

MoleculeBridge matches the corresponding records and calculates their absolute prediction errors.

| Compound | Model A error | Model B error |
|---|---:|---:|
| Compound 001 | 30 | 5 |
| Compound 002 | 30 | 5 |
| Compound 003 | 15 | 3 |
| **Average error** | **25** | **4.33** |

In this illustrative example, Model B produces predictions that are closer to the laboratory results.

However, before calculating these results, MoleculeBridge checks whether the compound identities, scientific properties, measurement units and relevant experimental conditions are compatible. This helps prevent misleading comparisons.

## 4. How Is MoleculeBridge Different?

### Beyond Traditional File Comparison

A spreadsheet or Python script can compare two files and calculate differences. MoleculeBridge demonstrates a more structured scientific evaluation workflow.

| Basic file comparison | MoleculeBridge |
|---|---|
| Matches records using identifiers | Checks scientific identity and reviewed identifier mappings |
| Compares numerical values | Checks whether measurements are scientifically compatible |
| Requires separate handling of missing values | Identifies missing results and applies eligibility rules |
| Calculates differences | Calculates multiple model performance metrics |
| Requires custom logic for repeated measurements | Checks repeated measurements and flags unresolved cases for review |
| Compares individual files | Supports multiple programs, datasets and model versions |
| Evaluation rules may vary between analyses | Uses predefined, versioned evaluation plans |
| Reports final results | Preserves the source evidence and decisions behind results |
| Repeated analysis may require manual work | Provides reusable evaluation workflows |

The value of MoleculeBridge is not a new mathematical formula. It is the combination of these capabilities into a consistent, traceable and reusable software solution. Other tools can also implement these capabilities.

### Complementing Molecular AI Platforms

Molecular AI platforms focus on designing compounds, predicting molecular properties and supporting drug discovery.

MoleculeBridge focuses on connecting predictions with experimental evidence and evaluating those predictions.

| Molecular AI platforms — typical focus | MoleculeBridge — POC focus |
|---|---|
| Generate or identify promising molecules | Evaluates available predictions |
| Predict molecular properties | Compares predictions with compatible experimental results |
| Optimize potential drug candidates | Identifies prediction discrepancies |
| Support computational drug discovery | Supports scientific data integration and evaluation |
| Provide model-specific capabilities | Demonstrates a reusable, provider-neutral evaluation approach |

Existing molecular AI and research platforms may already provide some or all of these capabilities. MoleculeBridge does not assume that these capabilities are missing.

Its potential value depends on identifying actual integration or evaluation requirements within existing research workflows.

## 5. How the Application Works

```mermaid
flowchart TD
    A[AI Predictions] --> C[Data Integration]
    B[Experimental Results] --> C
    C --> D[Scientific Validation]
    D --> E[Reconciliation]
    E --> F[Performance Evaluation]
    F --> G[Evidence Management]
    G --> H[Research Decision Support]
```

| Stage | What happens |
|---|---|
| Data Integration | Import and organize scientific records from supported sources. |
| Scientific Validation | Identify missing information, incompatible measurements and other data issues. |
| Reconciliation | Match model predictions with corresponding experimental observations. |
| Performance Evaluation | Calculate prediction errors and compare models using equivalent test populations. |
| Evidence Management | Preserve the inputs, evaluation rules, results and supporting source references. |
| Research Decision Support | Help researchers understand model performance and identify results that require investigation. |

## 6. Application Workspace

MoleculeBridge contains six functional application pages.

| Page | Route | Purpose |
|---|---|---|
| Dashboard | `/` | Provides an overview of model performance, research records and workflow status. |
| Data Workspace | `/workspace` | Imports, organizes and displays predictions, experimental observations and source evidence. |
| Model Registry | `/models` | Tracks model providers, versions and available local model execution options. |
| Reconciliation Center | `/reconciliation` | Matches predictions with compatible experimental observations. |
| Validation & Exceptions | `/validation` | Identifies scientific data issues and explains validation outcomes. |
| Performance & Evidence | `/evaluation` | Compares models, displays prediction errors and exports evaluation evidence. |

The application also includes a guided demonstration that connects these pages into one complete workflow.

## 7. Working Machine Learning Demonstration

To demonstrate the complete evaluation process without requiring access to proprietary molecular AI models, MoleculeBridge includes two locally executable models.

### Training Mean — Reference Model

A simple baseline that uses the average value from its training examples to make predictions. It provides a basic reference against which another model can be evaluated.

### K-Nearest Neighbors (KNN) — Candidate Model

A machine learning model that predicts molecular properties using similar examples from its training dataset.

Both models execute locally using C#.

### Demonstration Dataset

The application uses a reproducible, generated synthetic dataset representing molecular solubility measurements.

| Dataset category | Records |
|---|---:|
| Total synthetic compounds | 160 |
| Training records | 109 |
| Validation records | 23 |
| Held-out testing records | 24 |
| Excluded records with missing measurements | 4 |
| Generated model predictions | 48 |

Both models are evaluated against the same 24 held-out compounds. Test measurements are not used to train the models or select their settings. KNN selects K=3 using the validation dataset.

## 8. Demonstration Results

The following results were calculated by the application during its synthetic model evaluation.

| Evaluation metric | Training Mean | KNN |
|---|---:|---:|
| Average prediction error (MAE) | 0.948 | 0.411 |
| Root mean squared error (RMSE) | 1.172 | 0.532 |
| Mean signed error | -0.020 | +0.008 |
| Pearson correlation | N/A | 0.894 |
| Spearman correlation | N/A | 0.891 |
| Largest absolute error | 2.413 | 1.208 |
| Evaluation coverage | 24/24 | 24/24 |

Error measurements are expressed on the log10(mol/L) scale. Lower MAE and RMSE indicate smaller prediction errors. Training Mean correlations are undefined because its predictions are constant.

In this synthetic demonstration, KNN produced lower prediction errors than the Training Mean reference model.

The application automatically calculated the results and provides:

- Side-by-side model comparisons.
- Prediction-versus-observation charts.
- Individual compound prediction errors.
- Largest prediction discrepancies.
- Included and excluded evaluation records.
- Downloadable JSON evidence.

> **Important:** These results demonstrate software functionality using synthetic data. They do not establish real-world molecular prediction accuracy or pharmaceutical research performance.

## 9. Potential Business Value

Subject to actual research requirements, MoleculeBridge demonstrates capabilities that could support the following objectives.

| Objective | Potential benefit |
|---|---|
| Scientific data integration | Connect information from multiple research sources. |
| Workflow automation | Reduce repetitive manual data-processing activities. |
| Scientific data quality | Identify incompatible or incomplete information before evaluation. |
| Model comparison | Evaluate different models using consistent rules. |
| Research scalability | Reuse integration and evaluation components across research programs. |
| Evidence traceability | Understand the source and reasoning behind evaluation results. |
| Reproducibility | Review previous evaluations using preserved inputs and model versions. |
| System interoperability | Potentially extend existing research applications without replacing them. |

These benefits are proposed opportunities. Time savings, cost reductions and organizational impact have not yet been measured.

## 10. Potential Enterprise Integration

MoleculeBridge is designed as a locally runnable proof of concept with reusable application services.

A future authorized integration could connect:

- External molecular AI providers.
- Internal machine learning models.
- Laboratory information systems.
- Electronic laboratory notebooks.
- Compound registration platforms.
- Scientific data platforms.
- Existing research reporting applications.

The ingestion, validation, reconciliation and evaluation components could potentially be integrated into existing applications without requiring adoption of the entire MoleculeBridge workspace.

The current POC does not have live connections to any enterprise research system.

## 11. Technology Stack

| Layer | Technology |
|---|---|
| User Interface | Blazor |
| Application Framework | ASP.NET Core / .NET 10 |
| Programming Language | C# |
| Database | SQLite |
| Data Access | Entity Framework Core |
| Machine Learning | Native C# Training Mean and KNN |
| API Documentation | OpenAPI |
| Automated Testing | xUnit |
| Development Environment | Visual Studio Code |

The application runs locally and does not require paid AI APIs, cloud infrastructure, GPUs, external AI agents or proprietary model access.

## 12. Application Architecture

The application separates its user interface, business services, scientific evaluation logic and data storage.

| Component | Responsibility |
|---|---|
| Research Workspace | User interface and guided workflows |
| Import Engine | Scientific data ingestion and source preservation |
| Validation Engine | Scientific data compatibility and quality checks |
| Reconciliation Engine | Prediction-to-experiment matching |
| Evaluation Engine | Model performance calculations and comparisons |
| Model Engine | Local machine learning execution |
| Evidence Management | Source references, checksums and evaluation records |
| Persistence Layer | Local database and application state |

This separation supports reuse and future integration of individual components.

## 13. Development and Verification Status

The synthetic proof of concept is complete and has undergone automated and browser-based verification, according to the project verification report.

| Verification area | Result |
|---|---|
| Functional application pages | 6 |
| Automated tests passed | 133 |
| Failed or skipped tests | 0 |
| Build warnings | 0 |
| Build errors | 0 |
| Scientific validation rules | 13 |
| Executable demonstration models | 2 |
| Model-generated demonstration predictions | 48 |
| End-to-end synthetic workflow | Verified |
| Browser verification | Desktop and narrower viewports |
| Evaluation evidence export | Verified |

The final synthetic demonstration covers model execution, scientific data validation, reconciliation, performance evaluation and evidence export.

## 14. Getting Started

### Prerequisites

- Windows
- Git
- Visual Studio Code
- .NET 10 SDK

CLI verification was performed using .NET SDK 10.0.203. The reported C# Dev Kit editor diagnostic requires SDK 10.0.400 or later. Use approved SDKs and package sources; do not change shared-machine configuration without authorization.

### Restore, Build and Test

Run the following commands from the repository root:

```powershell
dotnet restore
dotnet tool restore
dotnet build
dotnet test
```

### Start the Application

Use the isolated synthetic demonstration database.

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ConnectionStrings__MoleculeBridge = "Data Source=App_Data/moleculebridge-phase9-demo.db"
$env:Database__ApplyMigrationsOnStartup = "true"
$env:Database__SeedSyntheticDemo = "true"
$env:Database__SeedSyntheticPropertyDemo = "true"

dotnet run --project src\MoleculeBridge.Web --urls http://localhost:5225
```

Open [http://localhost:5225](http://localhost:5225).

The application is intended for localhost development and demonstration only. Preserve the original database and source evidence; do not delete `App_Data` to reset the demonstration.

## 15. Run the Guided Demonstration

From the Dashboard, follow the **Synthetic Guided Demo**.

1. Select the synthetic molecular dataset.
2. Open Model Center and execute Training Mean and KNN.
3. Inspect the generated predictions in Data Workspace.
4. Preview and save scientific validation results.
5. Match predictions with the held-out observations.
6. Review model performance and prediction discrepancies.
7. Download the evaluation evidence for both models.

Previously completed model runs can be reviewed without repeating model execution.

## 16. Current Limitations

- The current working demonstration uses generated synthetic data.
- Real scientific data evaluation using the Delaney ESOL dataset remains pending source and usage-rights verification.
- Public CACHE historical data remains raw-only pending scientific mapping review.
- No direct integration with Genesis or Gilead systems has been implemented.
- Existing organizational workflows and unmet business requirements have not been confirmed.
- The application is not production-ready or GxP validated.
- Local evidence protections prevent accidental overwrites but are not tamper-proof.
- Scientific validation rules are engineering checks and do not replace expert scientific review.
- Selection state resets on a full page reload, and some guided demonstration steps require manual confirmation.

## 17. Future Opportunities

Further development should be based on confirmed research requirements and appropriate approvals.

Potential opportunities include:

- Integration with approved molecular AI providers.
- Evaluation using real scientific datasets.
- Integration with existing research and laboratory systems.
- Automated prediction and experimental data exchange.
- Additional molecular property and model evaluation workflows.
- Enterprise authentication, security and deployment.
- Scientific review and validation of evaluation methodologies.

## 18. Documentation

### Business and Leadership

| Document | Description |
|---|---|
| [Executive Summary](docs/ExecutiveSummary.md) | Project purpose and potential business value |
| [Leadership Architecture](docs/LeadershipArchitecture.md) | High-level architecture and integration opportunities |
| [Leadership Presentation](docs/LeadershipPresentation.md) | Presentation content and speaker notes |
| [Demo Script](docs/LeadershipDemoScript.md) | Guided application demonstration |
| [Stakeholder Discussion](docs/StakeholderDiscussion.md) | Research requirements discovery questions |

### Technical Documentation

| Document | Description |
|---|---|
| [Architecture](docs/Architecture.md) | System architecture |
| [Technical Handover](docs/TechnicalHandover.md) | Implementation, APIs and setup |
| [Development Specification](docs/DevelopmentSpecification.md) | Original development requirements |
| [Data Dictionary](docs/DataDictionary.md) | Scientific data definitions |
| [Source Mapping](docs/SourceMapping.md) | Data sources and mapping rules |
| [Scientific Validation](docs/ScientificValidationRules.md) | Scientific validation methodology |
| [Reconciliation Engine](docs/ReconciliationEngine.md) | Scientific matching logic |
| [Performance Evaluation](docs/PerformanceEvaluation.md) | Evaluation methods and metrics |
| [ML Integration](docs/MLIntegrationPlan.md) | Machine learning implementation |
| [Historical Evaluation Feasibility](docs/HistoricalEvaluationFeasibility.md) | CACHE evaluation boundaries |
| [Evidence Inventory](docs/EvidenceInventory.md) | Verification artifacts |
| [Progress](docs/Progress.md) | Development history and remaining limitations |

## 19. Data Privacy and Research Disclaimer

MoleculeBridge is an independent research software proof of concept. It is not an official Gilead Sciences or Genesis Molecular AI application.

No confidential research data, internal system integrations or proprietary molecular models are used.

Synthetic and public historical data must remain separate. Dataset permissions, licenses and attribution must be verified before use or distribution.

Do not commit confidential information, local databases, raw research files or credentials to source control.

---

**MoleculeBridge** — *Connecting predictions. Evaluating evidence. Supporting research decisions.*
