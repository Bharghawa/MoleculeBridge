using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Infrastructure.Persistence.Configurations;

internal sealed class SourceDatasetConfiguration : IEntityTypeConfiguration<SourceDataset>
{
    public void Configure(EntityTypeBuilder<SourceDataset> builder)
    {
        builder.ToTable("SourceDatasets", t =>
        {
            t.HasCheckConstraint("CK_SourceDatasets_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(SourceDataset.DataClassification)));
            t.HasCheckConstraint("CK_SourceDatasets_Key", CheckSql.NotBlank(nameof(SourceDataset.Key)));
        });
        builder.Property(d => d.Key).HasMaxLength(150);
        builder.Property(d => d.Name).HasMaxLength(300);
        builder.Property(d => d.PublishedIdentifier).HasMaxLength(200);
        builder.HasIndex(d => d.Key).IsUnique();
        builder.HasIndex(d => d.DataClassification);
    }
}

internal sealed class ImportBatchConfiguration : IEntityTypeConfiguration<ImportBatch>
{
    public void Configure(EntityTypeBuilder<ImportBatch> builder)
    {
        builder.ToTable("ImportBatches", t =>
        {
            t.HasCheckConstraint("CK_ImportBatches_SourceFileSha256", CheckSql.Sha256Hex(nameof(ImportBatch.SourceFileSha256)));
            t.HasCheckConstraint("CK_ImportBatches_Kind", CheckSql.EnumIn<ImportKind>(nameof(ImportBatch.Kind)));
            t.HasCheckConstraint("CK_ImportBatches_Status", CheckSql.EnumIn<ImportBatchStatus>(nameof(ImportBatch.Status)));
            t.HasCheckConstraint("CK_ImportBatches_MappingVersion", CheckSql.NotBlank(nameof(ImportBatch.MappingVersion)));
            t.HasCheckConstraint("CK_ImportBatches_Counts",
                "(\"SourceRowCount\" IS NULL OR \"SourceRowCount\" >= 0) AND (\"AcceptedRowCount\" IS NULL OR \"AcceptedRowCount\" >= 0) AND (\"RejectedRowCount\" IS NULL OR \"RejectedRowCount\" >= 0) AND (\"StagedRawRecordCount\" IS NULL OR \"StagedRawRecordCount\" >= 0) AND (\"MappedRecordCount\" IS NULL OR \"MappedRecordCount\" >= 0) AND (\"StagedOnlyRecordCount\" IS NULL OR \"StagedOnlyRecordCount\" >= 0)");
            t.HasCheckConstraint("CK_ImportBatches_FileSize", "\"SourceFileSizeBytes\" IS NULL OR \"SourceFileSizeBytes\" >= 0");
        });
        builder.Property(b => b.SourceFileName).HasMaxLength(400);
        builder.Property(b => b.SourceFileSha256).HasMaxLength(64).IsFixedLength();
        builder.Property(b => b.MappingVersion).HasMaxLength(100);

        // Import identity. The same file imported again with the same mapping is rejected; a new mapping version is a new batch.
        builder.HasIndex(b => new { b.SourceDatasetId, b.SourceFileSha256, b.MappingVersion, b.Kind })
            .IsUnique()
            .HasDatabaseName("UX_ImportBatches_ImportIdentity");
        builder.HasIndex(b => b.SourceFileSha256);

        builder.HasOne(b => b.SourceDataset).WithMany(d => d.ImportBatches).HasForeignKey(b => b.SourceDatasetId);
        builder.HasOne(b => b.ResearchProgram).WithMany().HasForeignKey(b => b.ResearchProgramId);
        builder.HasOne(b => b.DiscoveryCycle).WithMany().HasForeignKey(b => b.DiscoveryCycleId);
    }
}

internal sealed class RawSourceRecordConfiguration : IEntityTypeConfiguration<RawSourceRecord>
{
    public void Configure(EntityTypeBuilder<RawSourceRecord> builder)
    {
        builder.ToTable("RawSourceRecords", t =>
        {
            t.HasCheckConstraint("CK_RawSourceRecords_RowNumber", "\"RowNumber\" >= 1");
            t.HasCheckConstraint("CK_RawSourceRecords_RawContentSha256", CheckSql.Sha256Hex(nameof(RawSourceRecord.RawContentSha256)));
            t.HasCheckConstraint("CK_RawSourceRecords_ParseStatus", CheckSql.EnumIn<RawRecordParseStatus>(nameof(RawSourceRecord.ParseStatus)));
        });
        builder.Property(r => r.SheetName).HasMaxLength(200);
        builder.Property(r => r.ColumnRange).HasMaxLength(100);
        builder.Property(r => r.RawContentSha256).HasMaxLength(64).IsFixedLength();

        // A physical row is unique within its batch. SQLite treats NULLs as distinct, so delimited files (no sheet) get a separate filtered index.
        builder.HasIndex(r => new { r.ImportBatchId, r.SheetName, r.RowNumber })
            .IsUnique().HasFilter("\"SheetName\" IS NOT NULL").HasDatabaseName("UX_RawSourceRecords_SheetRow");
        builder.HasIndex(r => new { r.ImportBatchId, r.RowNumber })
            .IsUnique().HasFilter("\"SheetName\" IS NULL").HasDatabaseName("UX_RawSourceRecords_FileRow");

        // Identical content on different rows is allowed (legitimate repeated measurements); this index only supports detection.
        builder.HasIndex(r => r.RawContentSha256);

        builder.HasOne(r => r.ImportBatch).WithMany(b => b.RawRecords).HasForeignKey(r => r.ImportBatchId);
    }
}
