# MoleculeBridge Stakeholder Discussion Questions

## Existing scientific AI integrations

- How are molecular model outputs currently registered and versioned?
- Which model providers or internal interfaces are already used?
- How is provenance from a model provider to an experimental result represented today?
- What existing evidence, model registry or evaluation tooling should be complemented rather than replaced?

## Prediction-to-experiment workflows

- What unit, endpoint and assay compatibility rules are used?
- How are target and construct metadata represented?
- How are compound identity namespaces and source identifiers governed?
- How are censored values, replicates and missing results handled?
- What manual reconciliation activities occur today?

## Model evaluation requirements

- Which metrics are required for each endpoint type?
- How are held-out populations, train/validation/test partitions and leakage prevented?
- Which population keys and denominators define eligible coverage?
- How are baseline comparisons authorized and interpreted?
- Which uncertainty or confidence measures are required?
- Are correlation metrics meaningful for the endpoint and population?

## Evidence and review

- What evidence is required to approve a model result or evaluation?
- How should review decisions and revisions be retained?
- What source rows, file checksums and plan versions must be exported?
- What constitutes accepted evidence versus an engineering reproducibility aid?
- Which regulatory or quality controls apply to the target environment?

## Integration challenges

- Where are provider mappings inconsistent?
- How are model and assay changes deployed?
- Where do manual spreadsheet or approval steps occur?
- What are the main challenges in combining providers or assay platforms?
- Which security, network, retention and identity boundaries apply?

## Potential software engineering contributions

- Are reusable adapters the highest-value contribution?
- Would an evidence-preserving reconciliation service fit existing workflows?
- Could a local evaluation service support provider comparisons?
- What UI interactions would help scientists review exceptions?
- Which APIs or event contracts would be compatible with existing platforms?

## Authorized public or internal pilot

- Is an approved public molecular-property source available for an authorized pilot?
- Which provenance, license and usage-rights checks are required?
- Is an internal pilot source available under approved policy?
- Which team should review scientific eligibility and assay semantics?
- What success criteria would make a pilot useful?

These questions do not imply that existing Gilead applications or research practices are inadequate. The goal is to understand actual workflows and opportunities for complementing or contributing reusable engineering components.
