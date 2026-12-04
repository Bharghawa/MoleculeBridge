# MoleculeBridge Technical Handover

## Technology stack

- .NET 10
- Blazor Interactive Server
- ASP.NET Core loopback APIs
- Entity Framework Core 10
- SQLite
- xUnit
- Native C# Training Mean and KNN implementations

No paid model API, cloud, GPU, MCP, proprietary model or external AI runtime is required.

## Solution structure

- `MoleculeBridge.Core`: domain entities, contracts and deterministic scientific/model engines.
- `MoleculeBridge.Infrastructure`: EF Core SQLite persistence, migrations, ingestion and orchestration services.
- `MoleculeBridge.Web`: Blazor UI, composition root and local APIs.
- `MoleculeBridge.Tests`: unit and temporary-SQLite integration tests.

## Implemented modules

- Source-grounded import and raw evidence.
- Scientific validation.
- Prediction and nomination domain separation.
- Reconciliation.
- Performance evaluation and baseline comparison.
- Synthetic molecular-property generation and native C# model execution.
- Six Blazor research workspace pages.
- JSON evidence export.

## API inventory

- `ImportEndpoints.cs`: preview, commit and import history.
- `ValidationEndpoints.cs`: validation rules, preview, immutable run and findings.
- `ReconciliationEndpoints.cs`: reconciliation preview, immutable run and result detail.
- `EvaluationEndpoints.cs`: evaluation preview/run, metrics, evidence manifest and baseline comparison.
- `MolecularPropertyEndpoints.cs`: local property-model workflow when a verified source is supplied.

API routes are loopback-oriented POC endpoints. Request examples are in the existing `.http` files.

## Database design

EF Core migrations create the domain, import, raw evidence, prediction, experimental, reconciliation, validation and evaluation tables. Files are stored at ignored `App_Data/` locations. Database triggers add evidence-protection behavior for accidental changes. SQLite is not a tamper-proof or regulatory evidence system.

## Model execution

The synthetic property generator creates identity-grouped training, validation and test partitions. Preprocessing statistics are fitted on training rows. Training Mean uses the training mean. KNN K=3/5/7 is scored on validation MAE, then held-out test rows receive predictions. Test measurements are never used for fitting or K selection.

## Testing

Run:

```powershell
dotnet build
dotnet test
```

The suite uses temporary SQLite databases for persistence/integration coverage. The Phase 9 suite passes 133 tests with 0 failures.

## Local startup

Normal development database:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project src\MoleculeBridge.Web --urls http://localhost:5225
```

Isolated Phase 9 demonstration database:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ConnectionStrings__MoleculeBridge = "Data Source=App_Data/moleculebridge-phase9-demo.db"
$env:Database__ApplyMigrationsOnStartup = "true"
$env:Database__SeedSyntheticDemo = "true"
$env:Database__SeedSyntheticPropertyDemo = "true"
dotnet run --project src\MoleculeBridge.Web --urls http://localhost:5225
```

The environment variables are process-local and must not be committed.

## Demonstration baseline

- 160 synthetic records.
- 109 training, 23 validation, 24 test; 4 excluded.
- 48 model-generated predictions.
- Training Mean: MAE 0.948, RMSE 1.172.
- KNN: MAE 0.411, RMSE 0.532.
- Identical 24-pair eligible population.

## Known limitations

- No verified local ESOL file or real ESOL metrics.
- CACHE remains raw-only until scientific source mappings are reviewed.
- No real-world model performance claim.
- No direct Genesis or Gilead enterprise integration.
- No GxP/production security assurance.
- Selection state is per browser circuit and resets on reload.
- Some guided demo steps require manual confirmation.
- C# Dev Kit diagnostics request SDK 10.0.400 or later; CLI verification used 10.0.203.

## Extension points

Future work would require approved source adapters, model-provider contracts, authorized model execution, scientific review policies and enterprise security/identity integration. These items require confirmed stakeholder requirements and must preserve the existing synthetic/public isolation and evidence protections.
