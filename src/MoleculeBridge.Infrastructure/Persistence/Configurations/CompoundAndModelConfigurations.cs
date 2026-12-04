using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Infrastructure.Persistence.Configurations;

internal sealed class CompoundConfiguration : IEntityTypeConfiguration<Compound>
{
    public void Configure(EntityTypeBuilder<Compound> builder)
    {
        builder.ToTable("Compounds", t =>
            t.HasCheckConstraint("CK_Compounds_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(Compound.DataClassification))));
        builder.Property(c => c.DisplayLabel).HasMaxLength(200);
        builder.Property(c => c.StructureFormat).HasMaxLength(50);
        builder.Property(c => c.InChIKey).HasMaxLength(27);

        // No uniqueness on structure or InChIKey. Compounds are never merged automatically.
        builder.HasIndex(c => c.InChIKey);
        builder.HasIndex(c => c.DataClassification);
    }
}

internal sealed class CompoundIdentifierConfiguration : IEntityTypeConfiguration<CompoundIdentifier>
{
    public void Configure(EntityTypeBuilder<CompoundIdentifier> builder)
    {
        builder.ToTable("CompoundIdentifiers", t =>
        {
            t.HasCheckConstraint("CK_CompoundIdentifiers_Namespace", CheckSql.NotBlank(nameof(CompoundIdentifier.Namespace)));
            t.HasCheckConstraint("CK_CompoundIdentifiers_ExternalId", CheckSql.NotBlank(nameof(CompoundIdentifier.ExternalId)));
            t.HasCheckConstraint("CK_CompoundIdentifiers_MappingStatus", CheckSql.EnumIn<IdentifierMappingStatus>(nameof(CompoundIdentifier.MappingStatus)));
        });
        builder.Property(i => i.Namespace).HasMaxLength(200);
        builder.Property(i => i.ExternalId).HasMaxLength(200);
        builder.HasIndex(i => new { i.Namespace, i.ExternalId }).IsUnique();
        builder.HasOne(i => i.Compound).WithMany(c => c.Identifiers).HasForeignKey(i => i.CompoundId);
        builder.HasOne(i => i.SourceDataset).WithMany().HasForeignKey(i => i.SourceDatasetId);
        builder.HasOne(i => i.RawSourceRecord).WithMany().HasForeignKey(i => i.RawSourceRecordId);
    }
}

internal sealed class ModelProviderConfiguration : IEntityTypeConfiguration<ModelProvider>
{
    public void Configure(EntityTypeBuilder<ModelProvider> builder)
    {
        builder.ToTable("ModelProviders", t =>
            t.HasCheckConstraint("CK_ModelProviders_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(ModelProvider.DataClassification))));
        builder.Property(p => p.Name).HasMaxLength(200);
        builder.HasIndex(p => p.Name).IsUnique();
    }
}

internal sealed class ModelVersionConfiguration : IEntityTypeConfiguration<ModelVersion>
{
    public void Configure(EntityTypeBuilder<ModelVersion> builder)
    {
        builder.ToTable("ModelVersions", t =>
        {
            t.HasCheckConstraint("CK_ModelVersions_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(ModelVersion.DataClassification)));
            t.HasCheckConstraint("CK_ModelVersions_ScoreType", CheckSql.EnumIn<ScoreType>(nameof(ModelVersion.ScoreType)));
            t.HasCheckConstraint("CK_ModelVersions_ScoreDirection", CheckSql.EnumIn<ScoreDirection>(nameof(ModelVersion.ScoreDirection)));
        });
        builder.Ignore(v => v.HasCompleteMetadata);
        builder.Property(v => v.ModelName).HasMaxLength(200);
        builder.Property(v => v.Version).HasMaxLength(100);

        // The unique index covers declared versions only. A null version means "not reported" and is never treated as a value.
        builder.HasIndex(v => new { v.ModelProviderId, v.ModelName, v.Version }).IsUnique().HasFilter("\"Version\" IS NOT NULL");
        builder.HasOne(v => v.ModelProvider).WithMany(p => p.Versions).HasForeignKey(v => v.ModelProviderId);
    }
}

internal sealed class AssayDefinitionConfiguration : IEntityTypeConfiguration<AssayDefinition>
{
    public void Configure(EntityTypeBuilder<AssayDefinition> builder)
    {
        builder.ToTable("AssayDefinitions", t =>
        {
            t.HasCheckConstraint("CK_AssayDefinitions_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(AssayDefinition.DataClassification)));
            t.HasCheckConstraint("CK_AssayDefinitions_ContextKind", CheckSql.EnumIn<ScientificContextKind>(nameof(AssayDefinition.ContextKind)));
            t.HasCheckConstraint("CK_AssayDefinitions_ContextMethod",
                "(\"ContextKind\" = 'Assay' AND \"Method\" IS NOT NULL AND length(trim(\"Method\")) > 0) OR " +
                "(\"ContextKind\" = 'MolecularProperty' AND \"Method\" IS NULL AND \"ProtocolVersion\" IS NULL AND \"ScientificTargetId\" IS NULL)");
            t.HasCheckConstraint("CK_AssayDefinitions_Endpoint", CheckSql.NotBlank(nameof(AssayDefinition.Endpoint)));
        });
        builder.Property(a => a.Key).HasMaxLength(150);
        builder.Property(a => a.Method).HasMaxLength(100);
        builder.Property(a => a.ContextKind).HasDefaultValue(ScientificContextKind.Assay);
        builder.Property(a => a.Endpoint).HasMaxLength(100);
        builder.Property(a => a.ProtocolVersion).HasMaxLength(100);
        builder.HasIndex(a => a.Key).IsUnique();
        builder.HasIndex(a => new { a.Method, a.Endpoint });
        builder.HasOne(a => a.ScientificTarget).WithMany().HasForeignKey(a => a.ScientificTargetId);
    }
}
