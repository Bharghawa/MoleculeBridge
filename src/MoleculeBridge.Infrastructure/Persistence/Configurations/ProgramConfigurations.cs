using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Infrastructure.Persistence.Configurations;

internal sealed class ResearchProgramConfiguration : IEntityTypeConfiguration<ResearchProgram>
{
    public void Configure(EntityTypeBuilder<ResearchProgram> builder)
    {
        builder.ToTable("ResearchPrograms", t =>
        {
            t.HasCheckConstraint("CK_ResearchPrograms_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(ResearchProgram.DataClassification)));
            t.HasCheckConstraint("CK_ResearchPrograms_Status", CheckSql.EnumIn<ProgramStatus>(nameof(ResearchProgram.Status)));
            t.HasCheckConstraint("CK_ResearchPrograms_Key", CheckSql.NotBlank(nameof(ResearchProgram.Key)));
        });
        builder.Property(p => p.Key).HasMaxLength(100);
        builder.Property(p => p.Name).HasMaxLength(300);
        builder.HasIndex(p => p.Key).IsUnique();
        builder.HasIndex(p => p.DataClassification);
        builder.HasOne(p => p.PrimaryTarget).WithMany().HasForeignKey(p => p.PrimaryTargetId);
    }
}

internal sealed class DiscoveryCycleConfiguration : IEntityTypeConfiguration<DiscoveryCycle>
{
    public void Configure(EntityTypeBuilder<DiscoveryCycle> builder)
    {
        builder.ToTable("DiscoveryCycles", t =>
        {
            t.HasCheckConstraint("CK_DiscoveryCycles_SourceRoundKey", CheckSql.NotBlank(nameof(DiscoveryCycle.SourceRoundKey)));
            t.HasCheckConstraint("CK_DiscoveryCycles_SequenceNumber", "\"SequenceNumber\" IS NULL OR \"SequenceNumber\" >= 1");
        });
        builder.Property(c => c.SourceRoundKey).HasMaxLength(100);
        builder.Property(c => c.Name).HasMaxLength(300);
        builder.HasIndex(c => new { c.ResearchProgramId, c.SourceRoundKey }).IsUnique();
        builder.HasOne(c => c.ResearchProgram).WithMany(p => p.Cycles).HasForeignKey(c => c.ResearchProgramId);
    }
}

internal sealed class ScientificTargetConfiguration : IEntityTypeConfiguration<ScientificTarget>
{
    public void Configure(EntityTypeBuilder<ScientificTarget> builder)
    {
        builder.ToTable("ScientificTargets", t =>
            t.HasCheckConstraint("CK_ScientificTargets_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(ScientificTarget.DataClassification))));
        builder.Property(t => t.Key).HasMaxLength(150);
        builder.Property(t => t.Symbol).HasMaxLength(100);
        builder.Property(t => t.ProteinAccession).HasMaxLength(50);
        builder.HasIndex(t => t.Key).IsUnique();
        builder.HasIndex(t => t.ProteinAccession);
    }
}
