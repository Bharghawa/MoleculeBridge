# Leadership Architecture

## Purpose

This architecture is a local POC reference. Components labelled "implemented" exist in this repository. Genesis, Gilead enterprise platforms and external model interfaces are hypothetical future integrations only.

```mermaid
flowchart LR
    Sources["Authorized scientific sources\n(public, internal or synthetic)"] -->|"source-grounded files"| Ingestion["Implemented: ingestion"]
    Providers["Existing molecular model interfaces\nprovider APIs or registered tools"] -.->|"future authorized adapters"| Predictions["Implemented: prediction records"]
    Models["Implemented: native C# models\nTraining Mean / KNN"] --> Predictions

    Ingestion --> Raw["Raw evidence + import checksum"]
    Raw --> Validate["Implemented: scientific validation"]
    Predictions --> Reconcile["Implemented: reconciliation"]
    Experiments["Implemented: experimental observations"] --> Reconcile
    Validate --> Reconcile
    Reconcile --> Evaluate["Implemented: performance evaluation"]
    Evaluate --> Evidence["Implemented: JSON evidence export"]

    Store[(Implemented: EF Core + SQLite)]
    Ingestion --> Store
    Validate --> Store
    Reconcile --> Store
    Evaluate --> Store

    UI["Implemented: Blazor Interactive Server\nsix research workspace pages"]
    UI --> Ingestion
    UI --> Validate
    UI --> Reconcile
    UI --> Evaluate
    UI --> Evidence

    Genesis["Future: authorized enterprise integration"] -.->|"requirements-driven adapters"| Sources
    Genesis -.->|"hypothetical approved exchange"| UI
```

## Implemented workflow

```mermaid
sequenceDiagram
    participant User
    participant UI as Blazor workspace
    participant Import as Ingestion
    participant Validation
    participant Reconcile as Reconciliation
    participant Evaluate as Evaluation
    participant Evidence as Evidence export

    User->>UI: Select synthetic demo
    UI->>Import: Preview and commit source evidence
    UI->>Validation: Preview and persist findings
    UI->>Reconcile: Match predictions to observations
    Reconcile-->>UI: Eligible, excluded and unmatched pairs
    UI->>Evaluate: Execute against frozen plan
    Evaluate-->>UI: Metrics and comparisons
    UI->>Evidence: Download JSON manifest
```

## Component boundaries

- `MoleculeBridge.Core`: domain contracts and deterministic engines.
- `MoleculeBridge.Infrastructure`: SQLite, EF Core, ingestion, validation, reconciliation and evaluation services.
- `MoleculeBridge.Web`: Blazor UI, loopback APIs and composition.
- `MoleculeBridge.Tests`: core and temporary-SQLite integration tests.

## Evidence model

Import batches retain file checksums. Raw records preserve source file, sheet and row references. Scientific results retain original values, units and qualifiers. Revisions preserve original evidence. Evaluation runs reference exact reconciliation inputs and frozen plan versions.

## Future integration boundaries

Authorized enterprise platforms could supply or consume adapters at the ingestion and model-provider boundaries. A future integration must define identity resolution, assay compatibility, provenance, security, retention, audit, approval and support boundaries. No current component implies such a connection exists.
