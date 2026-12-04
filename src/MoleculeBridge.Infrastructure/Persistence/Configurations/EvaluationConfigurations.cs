using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoleculeBridge.Core.Domain;

namespace MoleculeBridge.Infrastructure.Persistence.Configurations;

internal sealed class EvaluationPlanConfiguration : IEntityTypeConfiguration<EvaluationPlan>
{
    public void Configure(EntityTypeBuilder<EvaluationPlan> builder)
    {
        builder.ToTable("EvaluationPlans", t =>
        {
            t.HasCheckConstraint("CK_EvaluationPlans_Version", "\"Version\" >= 1");
            t.HasCheckConstraint("CK_EvaluationPlans_Status", CheckSql.EnumIn<EvaluationPlanStatus>(nameof(EvaluationPlan.Status)));
            t.HasCheckConstraint("CK_EvaluationPlans_ThresholdQualifier", CheckSql.EnumIn<MeasurementQualifier>(nameof(EvaluationPlan.ThresholdQualifier), nullable: true));
            t.HasCheckConstraint("CK_EvaluationPlans_FrozenAt", "(\"Status\" = 'Frozen') = (\"FrozenAt\" IS NOT NULL)");
            t.HasCheckConstraint("CK_EvaluationPlans_Supersession",
                "(\"SupersedesPlanId\" IS NULL AND \"Version\" = 1) OR (\"SupersedesPlanId\" IS NOT NULL AND \"Version\" > 1 AND \"ChangeReason\" IS NOT NULL AND length(trim(\"ChangeReason\")) > 0)");
        });
        builder.Ignore(p => p.IsFrozen);
        builder.Property(p => p.PlanKey).HasMaxLength(150);
        builder.Property(p => p.Endpoint).HasMaxLength(100);
        builder.Property(p => p.ThresholdUnit).HasMaxLength(50);
        builder.HasIndex(p => new { p.ResearchProgramId, p.PlanKey, p.Version }).IsUnique();
        builder.HasIndex(p => p.SupersedesPlanId).IsUnique().HasFilter("\"SupersedesPlanId\" IS NOT NULL");
        builder.HasOne(p => p.ResearchProgram).WithMany(r => r.EvaluationPlans).HasForeignKey(p => p.ResearchProgramId);
        builder.HasOne(p => p.SupersedesPlan).WithMany().HasForeignKey(p => p.SupersedesPlanId);
    }
}

internal sealed class ReconciliationResultConfiguration : IEntityTypeConfiguration<ReconciliationResult>
{
    public void Configure(EntityTypeBuilder<ReconciliationResult> builder)
    {
        builder.ToTable("ReconciliationResults", t =>
        {
            t.HasCheckConstraint("CK_ReconciliationResults_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(ReconciliationResult.DataClassification)));
            t.HasCheckConstraint("CK_ReconciliationResults_MatchState", CheckSql.EnumIn<MatchState>(nameof(ReconciliationResult.MatchState)));
            t.HasCheckConstraint("CK_ReconciliationResults_Eligibility", CheckSql.EnumIn<EligibilityStatus>(nameof(ReconciliationResult.Eligibility)));
            t.HasCheckConstraint("CK_ReconciliationResults_ValidationOutcome", CheckSql.EnumIn<ValidationOutcome>(nameof(ReconciliationResult.ValidationOutcome), nullable: true));
            t.HasCheckConstraint("CK_ReconciliationResults_AbsoluteErrorEligibility", CheckSql.EnumIn<EligibilityStatus>(nameof(ReconciliationResult.AbsoluteErrorEligibility)));
            t.HasCheckConstraint("CK_ReconciliationResults_RankingEligibility", CheckSql.EnumIn<EligibilityStatus>(nameof(ReconciliationResult.RankingEligibility)));
            t.HasCheckConstraint("CK_ReconciliationResults_OutcomeEligibility", CheckSql.EnumIn<EligibilityStatus>(nameof(ReconciliationResult.ExperimentalOutcomeEligibility)));
            t.HasCheckConstraint("CK_ReconciliationResults_ProspectiveEligibility", CheckSql.EnumIn<EligibilityStatus>(nameof(ReconciliationResult.ProspectiveEligibility)));
            t.HasCheckConstraint("CK_ReconciliationResults_Subject", CheckSql.AtLeastOneNotNull(
                nameof(ReconciliationResult.CompoundNominationId), nameof(ReconciliationResult.PredictionRecordId),
                nameof(ReconciliationResult.ExperimentalResultId), nameof(ReconciliationResult.RawSourceRecordId)));
        });
        builder.Property(r => r.RuleSetVersion).HasMaxLength(100);
        builder.Property(r => r.ReasonCode).HasMaxLength(50);
        builder.HasIndex(r => new { r.EvaluationPlanId, r.MatchState });
        builder.HasIndex(r => new { r.ReconciliationRunId, r.MatchState });
        builder.HasOne(r => r.EvaluationPlan).WithMany().HasForeignKey(r => r.EvaluationPlanId);
        builder.HasOne(r => r.ReconciliationRun).WithMany(r => r.Results).HasForeignKey(r => r.ReconciliationRunId);
        builder.HasOne(r => r.CompoundNomination).WithMany().HasForeignKey(r => r.CompoundNominationId);
        builder.HasOne(r => r.Compound).WithMany().HasForeignKey(r => r.CompoundId);
        builder.HasOne(r => r.PredictionRecord).WithMany().HasForeignKey(r => r.PredictionRecordId);
        builder.HasOne(r => r.ExperimentalResult).WithMany().HasForeignKey(r => r.ExperimentalResultId);
        builder.HasOne(r => r.RawSourceRecord).WithMany().HasForeignKey(r => r.RawSourceRecordId);
    }
}

internal sealed class ReconciliationRunConfiguration : IEntityTypeConfiguration<ReconciliationRun>
{
    public void Configure(EntityTypeBuilder<ReconciliationRun> builder)
    {
        builder.ToTable("ReconciliationRuns", t =>
        {
            t.HasCheckConstraint("CK_ReconciliationRuns_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(ReconciliationRun.DataClassification)));
            t.HasCheckConstraint("CK_ReconciliationRuns_Workflow", CheckSql.EnumIn<ReconciliationWorkflow>(nameof(ReconciliationRun.Workflow)));
            t.HasCheckConstraint("CK_ReconciliationRuns_RevisionPolicy", CheckSql.EnumIn<RevisionSelectionPolicy>(nameof(ReconciliationRun.RevisionSelectionPolicy)));
            t.HasCheckConstraint("CK_ReconciliationRuns_InputHash", CheckSql.Sha256Hex(nameof(ReconciliationRun.InputHash)));
            t.HasCheckConstraint("CK_ReconciliationRuns_Counts",
                "\"PredictionRecordCount\" >= 0 AND \"NominationCount\" >= 0 AND \"ExperimentalObservationCount\" >= 0 AND \"RawOnlyRecordCount\" >= 0 AND " +
                "\"MatchedCandidatePairCount\" >= 0 AND \"UnmatchedPredictionCount\" >= 0 AND \"UnmatchedNominationCount\" >= 0 AND \"UnmatchedExperimentalObservationCount\" >= 0 AND " +
                "\"AmbiguousCandidatePairCount\" >= 0 AND \"IncompatibleCandidatePairCount\" >= 0 AND \"ReviewRequiredCandidatePairCount\" >= 0 AND " +
                "\"ExcludedRecordCount\" >= 0 AND \"AbsoluteErrorEligiblePairCount\" >= 0 AND \"RankingEligiblePairCount\" >= 0 AND " +
                "\"ExperimentalOutcomeEligiblePairCount\" >= 0 AND \"ProspectiveEligiblePairCount\" >= 0");
            t.HasCheckConstraint("CK_ReconciliationRuns_Chronology", "\"CompletedAt\" >= \"StartedAt\"");
            t.HasCheckConstraint("CK_ReconciliationRuns_Snapshot", "length(trim(\"InputSnapshotJson\")) > 0");
        });
        builder.Property(r => r.EngineVersion).HasMaxLength(100);
        builder.Property(r => r.PolicyVersion).HasMaxLength(100);
        builder.Property(r => r.RuleSetVersion).HasMaxLength(100);
        builder.Property(r => r.InputHash).HasMaxLength(64).IsFixedLength();
        builder.HasIndex(r => new { r.ResearchProgramId, r.CompletedAt });
        builder.HasIndex(r => new { r.DiscoveryCycleId, r.CompletedAt });
        builder.HasIndex(r => new { r.DataClassification, r.CompletedAt });
        builder.HasIndex(r => r.ModelVersionId);
        builder.HasIndex(r => r.InputHash);
        builder.HasOne(r => r.ResearchProgram).WithMany().HasForeignKey(r => r.ResearchProgramId);
        builder.HasOne(r => r.DiscoveryCycle).WithMany().HasForeignKey(r => r.DiscoveryCycleId);
        builder.HasOne(r => r.EvaluationPlan).WithMany().HasForeignKey(r => r.EvaluationPlanId);
        builder.HasOne(r => r.ValidationRun).WithMany().HasForeignKey(r => r.ValidationRunId);
        builder.HasOne(r => r.PredictionBatch).WithMany().HasForeignKey(r => r.PredictionBatchId);
        builder.HasOne(r => r.ModelVersion).WithMany().HasForeignKey(r => r.ModelVersionId);
        builder.HasOne(r => r.ExperimentalImportBatch).WithMany().HasForeignKey(r => r.ExperimentalImportBatchId);
    }
}

internal sealed class ValidationFindingConfiguration : IEntityTypeConfiguration<ValidationFinding>
{
    public void Configure(EntityTypeBuilder<ValidationFinding> builder)
    {
        builder.ToTable("ValidationFindings", t =>
        {
            t.HasCheckConstraint("CK_ValidationFindings_Severity", CheckSql.EnumIn<FindingSeverity>(nameof(ValidationFinding.Severity)));
            t.HasCheckConstraint("CK_ValidationFindings_Status", CheckSql.EnumIn<FindingStatus>(nameof(ValidationFinding.Status)));
            t.HasCheckConstraint("CK_ValidationFindings_Outcome", CheckSql.EnumIn<ValidationOutcome>(nameof(ValidationFinding.Outcome), nullable: true));
            t.HasCheckConstraint("CK_ValidationFindings_RuleCode", CheckSql.NotBlank(nameof(ValidationFinding.RuleCode)));
            t.HasCheckConstraint("CK_ValidationFindings_AffectedRecord", CheckSql.AtLeastOneNotNull(
                nameof(ValidationFinding.ImportBatchId), nameof(ValidationFinding.RawSourceRecordId), nameof(ValidationFinding.CompoundId),
                nameof(ValidationFinding.CompoundNominationId), nameof(ValidationFinding.PredictionRecordId),
                nameof(ValidationFinding.ExperimentalResultId), nameof(ValidationFinding.ScientificTargetId),
                nameof(ValidationFinding.ModelVersionId), nameof(ValidationFinding.ReconciliationResultId),
                nameof(ValidationFinding.ValidationRunId)));
            t.HasCheckConstraint("CK_ValidationFindings_RunKey",
                "\"ValidationRunId\" IS NULL OR (\"FindingKey\" IS NOT NULL AND length(trim(\"FindingKey\")) > 0)");
        });
        builder.Property(f => f.RuleCode).HasMaxLength(20);
        builder.Property(f => f.RuleVersion).HasMaxLength(50);
        builder.Property(f => f.RuleName).HasMaxLength(200);
        builder.Property(f => f.RuleDescription).HasMaxLength(1000);
        builder.Property(f => f.FindingKey).HasMaxLength(64).IsFixedLength();
        builder.Property(f => f.RecommendedAction).HasMaxLength(2000);
        builder.HasIndex(f => new { f.RuleCode, f.Status });
        builder.HasIndex(f => new { f.ValidationRunId, f.FindingKey }).IsUnique()
            .HasFilter("\"ValidationRunId\" IS NOT NULL AND \"FindingKey\" IS NOT NULL");
        builder.HasIndex(f => new { f.ValidationRunId, f.Outcome });
        builder.HasOne(f => f.ValidationRun).WithMany(r => r.Findings).HasForeignKey(f => f.ValidationRunId);
        builder.HasOne(f => f.EvaluationPlan).WithMany().HasForeignKey(f => f.EvaluationPlanId);
        builder.HasOne(f => f.ImportBatch).WithMany().HasForeignKey(f => f.ImportBatchId);
        builder.HasOne(f => f.RawSourceRecord).WithMany().HasForeignKey(f => f.RawSourceRecordId);
        builder.HasOne(f => f.Compound).WithMany().HasForeignKey(f => f.CompoundId);
        builder.HasOne(f => f.CompoundNomination).WithMany().HasForeignKey(f => f.CompoundNominationId);
        builder.HasOne(f => f.PredictionRecord).WithMany().HasForeignKey(f => f.PredictionRecordId);
        builder.HasOne(f => f.ExperimentalResult).WithMany().HasForeignKey(f => f.ExperimentalResultId);
        builder.HasOne(f => f.ScientificTarget).WithMany().HasForeignKey(f => f.ScientificTargetId);
        builder.HasOne(f => f.ModelVersion).WithMany().HasForeignKey(f => f.ModelVersionId);
        builder.HasOne(f => f.ReconciliationResult).WithMany().HasForeignKey(f => f.ReconciliationResultId);
    }
}

internal sealed class ValidationRunConfiguration : IEntityTypeConfiguration<ValidationRun>
{
    public void Configure(EntityTypeBuilder<ValidationRun> builder)
    {
        builder.ToTable("ValidationRuns", t =>
        {
            t.HasCheckConstraint("CK_ValidationRuns_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(ValidationRun.DataClassification)));
            t.HasCheckConstraint("CK_ValidationRuns_OverallOutcome", CheckSql.EnumIn<ValidationOutcome>(nameof(ValidationRun.OverallOutcome), nullable: true));
            t.HasCheckConstraint("CK_ValidationRuns_InputHash", CheckSql.Sha256Hex(nameof(ValidationRun.InputHash)));
            t.HasCheckConstraint("CK_ValidationRuns_Scope",
                "\"ResearchProgramId\" IS NOT NULL OR \"ImportBatchId\" IS NOT NULL");
            t.HasCheckConstraint("CK_ValidationRuns_Counts",
                "\"PassedCount\" >= 0 AND \"WarningCount\" >= 0 AND \"BlockedCount\" >= 0 AND \"ReviewRequiredCount\" >= 0 AND \"NotApplicableCount\" >= 0");
            t.HasCheckConstraint("CK_ValidationRuns_Chronology", "\"CompletedAt\" >= \"StartedAt\"");
        });
        builder.Property(r => r.EngineVersion).HasMaxLength(100);
        builder.Property(r => r.RuleSetVersion).HasMaxLength(100);
        builder.Property(r => r.InputHash).HasMaxLength(64).IsFixedLength();
        builder.HasIndex(r => r.ResearchProgramId);
        builder.HasIndex(r => r.ImportBatchId);
        builder.HasIndex(r => r.EvaluationPlanId);
        builder.HasIndex(r => new { r.DataClassification, r.CompletedAt });
        builder.HasOne(r => r.ResearchProgram).WithMany().HasForeignKey(r => r.ResearchProgramId);
        builder.HasOne(r => r.ImportBatch).WithMany().HasForeignKey(r => r.ImportBatchId);
        builder.HasOne(r => r.EvaluationPlan).WithMany().HasForeignKey(r => r.EvaluationPlanId);
    }
}

internal sealed class ReviewDecisionConfiguration : IEntityTypeConfiguration<ReviewDecision>
{
    public void Configure(EntityTypeBuilder<ReviewDecision> builder)
    {
        builder.ToTable("ReviewDecisions", t =>
        {
            t.HasCheckConstraint("CK_ReviewDecisions_Decision", CheckSql.EnumIn<ReviewDecisionType>(nameof(ReviewDecision.Decision)));
            t.HasCheckConstraint("CK_ReviewDecisions_Reason", CheckSql.NotBlank(nameof(ReviewDecision.Reason)));
            t.HasCheckConstraint("CK_ReviewDecisions_ReviewerName", CheckSql.NotBlank(nameof(ReviewDecision.ReviewerName)));
            t.HasCheckConstraint("CK_ReviewDecisions_Subject", CheckSql.AtLeastOneNotNull(
                nameof(ReviewDecision.ValidationFindingId), nameof(ReviewDecision.ReconciliationResultId)));
        });
        builder.Property(r => r.ReviewerName).HasMaxLength(200);
        builder.Property(r => r.ReviewerRole).HasMaxLength(200);
        builder.HasIndex(r => r.ValidationFindingId);
        builder.HasIndex(r => r.ReconciliationResultId);
        builder.HasOne(r => r.ValidationFinding).WithMany().HasForeignKey(r => r.ValidationFindingId);
        builder.HasOne(r => r.ReconciliationResult).WithMany().HasForeignKey(r => r.ReconciliationResultId);
    }
}

internal sealed class EvaluationRunConfiguration : IEntityTypeConfiguration<EvaluationRun>
{
    public void Configure(EntityTypeBuilder<EvaluationRun> builder)
    {
        builder.ToTable("EvaluationRuns", t =>
        {
            t.HasCheckConstraint("CK_EvaluationRuns_DataClassification", CheckSql.EnumIn<DataClassification>(nameof(EvaluationRun.DataClassification)));
            t.HasCheckConstraint("CK_EvaluationRuns_Status", CheckSql.EnumIn<EvaluationRunStatus>(nameof(EvaluationRun.Status)));
            t.HasCheckConstraint("CK_EvaluationRuns_InputHash", CheckSql.Sha256Hex(nameof(EvaluationRun.InputHash)));
        });
        builder.Property(r => r.EngineVersion).HasMaxLength(100);
        builder.Property(r => r.RuleSetVersion).HasMaxLength(100);
        builder.Property(r => r.InputHash).HasMaxLength(64).IsFixedLength();
        builder.HasIndex(r => r.EvaluationPlanId);
        builder.HasIndex(r => r.ReconciliationRunId);
        builder.HasOne(r => r.EvaluationPlan).WithMany().HasForeignKey(r => r.EvaluationPlanId);
        builder.HasOne(r => r.ReconciliationRun).WithMany().HasForeignKey(r => r.ReconciliationRunId);
    }
}

internal sealed class EvaluationRunInputConfiguration : IEntityTypeConfiguration<EvaluationRunInput>
{
    public void Configure(EntityTypeBuilder<EvaluationRunInput> builder)
    {
        builder.ToTable("EvaluationRunInputs", t =>
        {
            t.HasCheckConstraint("CK_EvaluationRunInputs_Role", CheckSql.EnumIn<EvaluationInputRole>(nameof(EvaluationRunInput.Role)));
            t.HasCheckConstraint("CK_EvaluationRunInputs_ExactlyOneReference",
                "(\"Role\" = 'Nomination' AND \"CompoundNominationId\" IS NOT NULL AND \"PredictionRecordId\" IS NULL AND \"ExperimentalResultId\" IS NULL AND \"ReconciliationResultId\" IS NULL) OR " +
                "(\"Role\" = 'Prediction' AND \"PredictionRecordId\" IS NOT NULL AND \"CompoundNominationId\" IS NULL AND \"ExperimentalResultId\" IS NULL AND \"ReconciliationResultId\" IS NULL) OR " +
                "(\"Role\" = 'ExperimentalResult' AND \"ExperimentalResultId\" IS NOT NULL AND \"CompoundNominationId\" IS NULL AND \"PredictionRecordId\" IS NULL AND \"ReconciliationResultId\" IS NULL) OR " +
                "(\"Role\" = 'ReconciliationResult' AND \"ReconciliationResultId\" IS NOT NULL AND \"CompoundNominationId\" IS NULL AND \"PredictionRecordId\" IS NULL AND \"ExperimentalResultId\" IS NULL)");
            t.HasCheckConstraint("CK_EvaluationRunInputs_ExclusionReason",
                "\"Included\" = 1 OR (\"ExclusionReason\" IS NOT NULL AND length(trim(\"ExclusionReason\")) > 0)");
        });
        builder.HasIndex(i => i.EvaluationRunId);
        builder.HasOne(i => i.EvaluationRun).WithMany(r => r.Inputs).HasForeignKey(i => i.EvaluationRunId);
        builder.HasOne(i => i.CompoundNomination).WithMany().HasForeignKey(i => i.CompoundNominationId);
        builder.HasOne(i => i.PredictionRecord).WithMany().HasForeignKey(i => i.PredictionRecordId);
        builder.HasOne(i => i.ExperimentalResult).WithMany().HasForeignKey(i => i.ExperimentalResultId);
        builder.HasOne(i => i.ReconciliationResult).WithMany().HasForeignKey(i => i.ReconciliationResultId);
    }
}

internal sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("AuditEvents", t =>
        {
            t.HasCheckConstraint("CK_AuditEvents_Actor", CheckSql.NotBlank(nameof(AuditEvent.Actor)));
            t.HasCheckConstraint("CK_AuditEvents_Action", CheckSql.NotBlank(nameof(AuditEvent.Action)));
        });
        builder.Property(a => a.Actor).HasMaxLength(200);
        builder.Property(a => a.Action).HasMaxLength(100);
        builder.Property(a => a.EntityType).HasMaxLength(100);
        builder.Property(a => a.EntityId).HasMaxLength(100);
        builder.HasIndex(a => new { a.EntityType, a.EntityId });
        builder.HasIndex(a => a.OccurredAt);
    }
}
