using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Infrastructure.Persistence;

public class MoleculeBridgeDbContext(DbContextOptions<MoleculeBridgeDbContext> options) : DbContext(options)
{
    public DbSet<ResearchProgram> ResearchPrograms => Set<ResearchProgram>();
    public DbSet<DiscoveryCycle> DiscoveryCycles => Set<DiscoveryCycle>();
    public DbSet<ScientificTarget> ScientificTargets => Set<ScientificTarget>();
    public DbSet<Compound> Compounds => Set<Compound>();
    public DbSet<CompoundIdentifier> CompoundIdentifiers => Set<CompoundIdentifier>();
    public DbSet<ModelProvider> ModelProviders => Set<ModelProvider>();
    public DbSet<ModelVersion> ModelVersions => Set<ModelVersion>();
    public DbSet<EvaluationPlan> EvaluationPlans => Set<EvaluationPlan>();
    public DbSet<SourceDataset> SourceDatasets => Set<SourceDataset>();
    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<RawSourceRecord> RawSourceRecords => Set<RawSourceRecord>();
    public DbSet<CompoundNomination> CompoundNominations => Set<CompoundNomination>();
    public DbSet<PredictionBatch> PredictionBatches => Set<PredictionBatch>();
    public DbSet<PredictionRecord> PredictionRecords => Set<PredictionRecord>();
    public DbSet<AssayDefinition> AssayDefinitions => Set<AssayDefinition>();
    public DbSet<ExperimentalResult> ExperimentalResults => Set<ExperimentalResult>();
    public DbSet<ReconciliationResult> ReconciliationResults => Set<ReconciliationResult>();
    public DbSet<ReconciliationRun> ReconciliationRuns => Set<ReconciliationRun>();
    public DbSet<ValidationFinding> ValidationFindings => Set<ValidationFinding>();
    public DbSet<ValidationRun> ValidationRuns => Set<ValidationRun>();
    public DbSet<ReviewDecision> ReviewDecisions => Set<ReviewDecision>();
    public DbSet<EvaluationRun> EvaluationRuns => Set<EvaluationRun>();
    public DbSet<EvaluationRunInput> EvaluationRunInputs => Set<EvaluationRunInput>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcIsoDateTimeOffsetConverter>();

        foreach (var enumType in typeof(DataClassification).Assembly.GetTypes().Where(t => t.IsEnum && t.Namespace == typeof(DataClassification).Namespace))
        {
            configurationBuilder.Properties(enumType).HaveConversion<string>().HaveMaxLength(64);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MoleculeBridgeDbContext).Assembly);

        // Evidence is never removed by cascading deletes.
        foreach (var foreignKey in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceEvidenceRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceEvidenceRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Application-level append-only guard. Database triggers created by the initial migration
    /// enforce the same rules for the core tables. Neither is tamper-proof, because anyone with
    /// file access can change the SQLite database.
    /// </summary>
    private void EnforceEvidenceRules()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            var typeName = entry.Metadata.ClrType.Name;
            switch (entry.Entity)
            {
                case IAppendOnlyRecord:
                    throw new EvidenceImmutabilityException(
                        $"{typeName} records are append-only. Create a superseding record instead of {(entry.State == EntityState.Deleted ? "deleting" : "modifying")}.");

                case ValidationFinding finding when finding.ValidationRunId is not null
                    || entry.Property(nameof(ValidationFinding.ValidationRunId)).OriginalValue is not null:
                    throw new EvidenceImmutabilityException("Run-specific validation findings are append-only; record review decisions separately.");

                case EvaluationPlan when entry.State == EntityState.Deleted:
                    throw new EvidenceImmutabilityException("Evaluation plans cannot be deleted; create a new version.");

                case EvaluationPlan when OriginalStatus(entry) == nameof(EvaluationPlanStatus.Frozen):
                    throw new EvidenceImmutabilityException("A frozen evaluation plan cannot be modified; create a new version.");

                case ImportBatch when entry.State == EntityState.Deleted:
                    throw new EvidenceImmutabilityException("Import batches cannot be deleted.");

                case ImportBatch:
                    var changedIdentity = entry.Properties
                        .Where(p => p.IsModified && !ImportBatch.MutableProperties.Contains(p.Metadata.Name))
                        .Select(p => p.Metadata.Name)
                        .ToList();
                    if (changedIdentity.Count > 0)
                    {
                        throw new EvidenceImmutabilityException(
                            $"Import batch identity and checksum fields cannot be modified: {string.Join(", ", changedIdentity)}.");
                    }

                    break;
            }
        }
    }

    private static string? OriginalStatus(EntityEntry entry) =>
        entry.Property(nameof(EvaluationPlan.Status)).OriginalValue?.ToString();
}
