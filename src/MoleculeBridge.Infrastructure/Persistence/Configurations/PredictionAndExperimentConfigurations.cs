using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Infrastructure.Persistence.Configurations;

internal sealed class CompoundNominationConfiguration : IEntityTypeConfiguration<CompoundNomination>
{
    public void Configure(EntityTypeBuilder<CompoundNomination> builder)
    {
        builder.ToTable("CompoundNominations", t =>
        {
            t.HasCheckConstraint("CK_CompoundNominations_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(CompoundNomination.DataClassification)));
            t.HasCheckConstraint("CK_CompoundNominations_Status", CheckSql.EnumIn<NominationStatus>(nameof(CompoundNomination.Status)));
        });
        builder.Property(n => n.NominatedBy).HasMaxLength(200);
        builder.Property(n => n.SourceNominationId).HasMaxLength(200);

        // A compound may be nominated more than once (for example by different participants), so there is no unique constraint on compound and cycle.
        builder.HasIndex(n => new { n.DiscoveryCycleId, n.SourceNominationId }).IsUnique().HasFilter("\"SourceNominationId\" IS NOT NULL");
        builder.HasIndex(n => new { n.ResearchProgramId, n.DiscoveryCycleId });
        builder.HasIndex(n => n.CompoundId);

        builder.HasOne(n => n.ResearchProgram).WithMany().HasForeignKey(n => n.ResearchProgramId);
        builder.HasOne(n => n.DiscoveryCycle).WithMany().HasForeignKey(n => n.DiscoveryCycleId);
        builder.HasOne(n => n.Compound).WithMany().HasForeignKey(n => n.CompoundId);
        builder.HasOne(n => n.RawSourceRecord).WithMany().HasForeignKey(n => n.RawSourceRecordId);
    }
}

internal sealed class PredictionBatchConfiguration : IEntityTypeConfiguration<PredictionBatch>
{
    public void Configure(EntityTypeBuilder<PredictionBatch> builder)
    {
        builder.ToTable("PredictionBatches", t =>
            t.HasCheckConstraint("CK_PredictionBatches_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(PredictionBatch.DataClassification))));
        builder.Property(b => b.Label).HasMaxLength(300);
        builder.HasIndex(b => new { b.ResearchProgramId, b.DiscoveryCycleId });
        builder.HasOne(b => b.ResearchProgram).WithMany().HasForeignKey(b => b.ResearchProgramId);
        builder.HasOne(b => b.DiscoveryCycle).WithMany().HasForeignKey(b => b.DiscoveryCycleId);
        builder.HasOne(b => b.ModelVersion).WithMany().HasForeignKey(b => b.ModelVersionId);
        builder.HasOne(b => b.ImportBatch).WithMany().HasForeignKey(b => b.ImportBatchId);
    }
}

internal sealed class PredictionRecordConfiguration : IEntityTypeConfiguration<PredictionRecord>
{
    public void Configure(EntityTypeBuilder<PredictionRecord> builder)
    {
        builder.ToTable("PredictionRecords", t =>
        {
            t.HasCheckConstraint("CK_PredictionRecords_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(PredictionRecord.DataClassification)));
            t.HasCheckConstraint("CK_PredictionRecords_ScoreType", CheckSql.EnumIn<ScoreType>(nameof(PredictionRecord.ScoreType)));
            t.HasCheckConstraint("CK_PredictionRecords_Origin", CheckSql.EnumIn<PredictionOrigin>(nameof(PredictionRecord.Origin)));
            t.HasCheckConstraint("CK_PredictionRecords_Qualifier", CheckSql.EnumIn<MeasurementQualifier>(nameof(PredictionRecord.Qualifier), nullable: true));
            t.HasCheckConstraint("CK_PredictionRecords_Revision", CheckSql.RevisionChain(nameof(PredictionRecord.SupersedesPredictionId)));
        });
        builder.Property(p => p.AssayContext).HasMaxLength(200);
        builder.Property(p => p.Endpoint).HasMaxLength(100);
        builder.Property(p => p.Unit).HasMaxLength(50);
        builder.Property(p => p.Origin).HasDefaultValue(PredictionOrigin.SourceReported);
        builder.Property(p => p.SourceColumnReference).HasMaxLength(200);
        builder.Property(p => p.SourcePredictionIdentifier).HasMaxLength(200);

        // Revisions form a linear chain: each record can be superseded at most once.
        builder.HasIndex(p => p.SupersedesPredictionId).IsUnique().HasFilter("\"SupersedesPredictionId\" IS NOT NULL");
        builder.HasIndex(p => new { p.PredictionBatchId, p.SourcePredictionIdentifier })
            .IsUnique().HasFilter("\"SourcePredictionIdentifier\" IS NOT NULL");
        builder.HasIndex(p => p.CompoundId);
        builder.HasIndex(p => p.PredictionBatchId);

        builder.HasOne(p => p.PredictionBatch).WithMany(b => b.Records).HasForeignKey(p => p.PredictionBatchId);
        builder.HasOne(p => p.Compound).WithMany().HasForeignKey(p => p.CompoundId);
        builder.HasOne(p => p.CompoundNomination).WithMany().HasForeignKey(p => p.CompoundNominationId);
        builder.HasOne(p => p.ScientificTarget).WithMany().HasForeignKey(p => p.ScientificTargetId);
        builder.HasOne(p => p.RawSourceRecord).WithMany().HasForeignKey(p => p.RawSourceRecordId);
        builder.HasOne(p => p.SupersedesPrediction).WithMany().HasForeignKey(p => p.SupersedesPredictionId);
    }
}

internal sealed class ExperimentalResultConfiguration : IEntityTypeConfiguration<ExperimentalResult>
{
    public void Configure(EntityTypeBuilder<ExperimentalResult> builder)
    {
        builder.ToTable("ExperimentalResults", t =>
        {
            t.HasCheckConstraint("CK_ExperimentalResults_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(ExperimentalResult.DataClassification)));
            t.HasCheckConstraint("CK_ExperimentalResults_OutcomeStatus", CheckSql.EnumIn<ExperimentalOutcomeStatus>(nameof(ExperimentalResult.OutcomeStatus)));
            t.HasCheckConstraint("CK_ExperimentalResults_Qualifier", CheckSql.EnumIn<MeasurementQualifier>(nameof(ExperimentalResult.Qualifier), nullable: true));
            t.HasCheckConstraint("CK_ExperimentalResults_Revision", CheckSql.RevisionChain(nameof(ExperimentalResult.SupersedesResultId)));
            t.HasCheckConstraint("CK_ExperimentalResults_ReplicateNumber", "\"ReplicateNumber\" IS NULL OR \"ReplicateNumber\" >= 1");

            // A normalized value always carries its unit, and a molar concentration must be positive.
            t.HasCheckConstraint("CK_ExperimentalResults_NormalizedValue",
                "\"NormalizedValue\" IS NULL OR (\"NormalizedUnit\" IS NOT NULL AND (\"NormalizedUnit\" <> 'M' OR \"NormalizedValue\" > 0))");

            // Pending or unavailable results have no observed value. A missing value is never stored as a number.
            t.HasCheckConstraint("CK_ExperimentalResults_NoValueWithoutObservation",
                "\"OutcomeStatus\" NOT IN ('Pending', 'Unavailable') OR (\"OriginalValue\" IS NULL AND \"NormalizedValue\" IS NULL)");
        });
        builder.Property(r => r.SourceColumnReference).HasMaxLength(200);
        builder.Property(r => r.SampleReference).HasMaxLength(200);
        builder.Property(r => r.ReplicateReference).HasMaxLength(200);
        builder.Property(r => r.OriginalUnit).HasMaxLength(50);
        builder.Property(r => r.NormalizedUnit).HasMaxLength(50);
        builder.Property(r => r.NormalizationMethod).HasMaxLength(100);

        // Deliberately not unique. Repeated compound/assay rows are legitimate replicates or repeat measurements.
        builder.HasIndex(r => new { r.CompoundId, r.AssayDefinitionId });
        builder.HasIndex(r => new { r.ResearchProgramId, r.DiscoveryCycleId });
        builder.HasIndex(r => r.SupersedesResultId).IsUnique().HasFilter("\"SupersedesResultId\" IS NOT NULL");

        builder.HasOne(r => r.ResearchProgram).WithMany().HasForeignKey(r => r.ResearchProgramId);
        builder.HasOne(r => r.DiscoveryCycle).WithMany().HasForeignKey(r => r.DiscoveryCycleId);
        builder.HasOne(r => r.Compound).WithMany().HasForeignKey(r => r.CompoundId);
        builder.HasOne(r => r.AssayDefinition).WithMany().HasForeignKey(r => r.AssayDefinitionId);
        builder.HasOne(r => r.ScientificTarget).WithMany().HasForeignKey(r => r.ScientificTargetId);
        builder.HasOne(r => r.ImportBatch).WithMany().HasForeignKey(r => r.ImportBatchId);
        builder.HasOne(r => r.RawSourceRecord).WithMany().HasForeignKey(r => r.RawSourceRecordId);
        builder.HasOne(r => r.SupersedesResult).WithMany().HasForeignKey(r => r.SupersedesResultId);
    }
}
