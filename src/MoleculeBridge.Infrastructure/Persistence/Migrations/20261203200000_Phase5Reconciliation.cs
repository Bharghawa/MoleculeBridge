using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoleculeBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase5Reconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            EvidenceProtectionTriggers.DropReconciliationResultProtection(migrationBuilder);

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReconciliationResults_MatchState",
                table: "ReconciliationResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReconciliationResults_Subject",
                table: "ReconciliationResults");

            migrationBuilder.AddColumn<string>(
                name: "AbsoluteErrorEligibility",
                table: "ReconciliationResults",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<Guid>(
                name: "CompoundId",
                table: "ReconciliationResults",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DerivedComparisonJson",
                table: "ReconciliationResults",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EligibilityDetailsJson",
                table: "ReconciliationResults",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExperimentalOutcomeEligibility",
                table: "ReconciliationResults",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<string>(
                name: "ProspectiveEligibility",
                table: "ReconciliationResults",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<string>(
                name: "RankingEligibility",
                table: "ReconciliationResults",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<Guid>(
                name: "RawSourceRecordId",
                table: "ReconciliationResults",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReconciliationRunId",
                table: "ReconciliationResults",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ValidationFindingIdsJson",
                table: "ReconciliationResults",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ValidationOutcome",
                table: "ReconciliationResults",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ReconciliationRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ResearchProgramId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DiscoveryCycleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    EvaluationPlanId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ValidationRunId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PredictionBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ModelVersionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ExperimentalImportBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Workflow = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    EngineVersion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    PolicyVersion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    RuleSetVersion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    InputHash = table.Column<string>(type: "TEXT", fixedLength: true, maxLength: 64, nullable: false),
                    InputSnapshotJson = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionSelectionPolicy = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    PredictionRecordCount = table.Column<int>(type: "INTEGER", nullable: false),
                    NominationCount = table.Column<int>(type: "INTEGER", nullable: false),
                    ExperimentalObservationCount = table.Column<int>(type: "INTEGER", nullable: false),
                    RawOnlyRecordCount = table.Column<int>(type: "INTEGER", nullable: false),
                    MatchedCandidatePairCount = table.Column<int>(type: "INTEGER", nullable: false),
                    UnmatchedPredictionCount = table.Column<int>(type: "INTEGER", nullable: false),
                    UnmatchedNominationCount = table.Column<int>(type: "INTEGER", nullable: false),
                    UnmatchedExperimentalObservationCount = table.Column<int>(type: "INTEGER", nullable: false),
                    AmbiguousCandidatePairCount = table.Column<int>(type: "INTEGER", nullable: false),
                    IncompatibleCandidatePairCount = table.Column<int>(type: "INTEGER", nullable: false),
                    ReviewRequiredCandidatePairCount = table.Column<int>(type: "INTEGER", nullable: false),
                    ExcludedRecordCount = table.Column<int>(type: "INTEGER", nullable: false),
                    AbsoluteErrorEligiblePairCount = table.Column<int>(type: "INTEGER", nullable: false),
                    RankingEligiblePairCount = table.Column<int>(type: "INTEGER", nullable: false),
                    ExperimentalOutcomeEligiblePairCount = table.Column<int>(type: "INTEGER", nullable: false),
                    ProspectiveEligiblePairCount = table.Column<int>(type: "INTEGER", nullable: false),
                    StartedAt = table.Column<string>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReconciliationRuns", x => x.Id);
                    table.CheckConstraint("CK_ReconciliationRuns_Chronology", "\"CompletedAt\" >= \"StartedAt\"");
                    table.CheckConstraint("CK_ReconciliationRuns_Counts", "\"PredictionRecordCount\" >= 0 AND \"NominationCount\" >= 0 AND \"ExperimentalObservationCount\" >= 0 AND \"RawOnlyRecordCount\" >= 0 AND \"MatchedCandidatePairCount\" >= 0 AND \"UnmatchedPredictionCount\" >= 0 AND \"UnmatchedNominationCount\" >= 0 AND \"UnmatchedExperimentalObservationCount\" >= 0 AND \"AmbiguousCandidatePairCount\" >= 0 AND \"IncompatibleCandidatePairCount\" >= 0 AND \"ReviewRequiredCandidatePairCount\" >= 0 AND \"ExcludedRecordCount\" >= 0 AND \"AbsoluteErrorEligiblePairCount\" >= 0 AND \"RankingEligiblePairCount\" >= 0 AND \"ExperimentalOutcomeEligiblePairCount\" >= 0 AND \"ProspectiveEligiblePairCount\" >= 0");
                    table.CheckConstraint("CK_ReconciliationRuns_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                    table.CheckConstraint("CK_ReconciliationRuns_InputHash", "length(\"InputHash\") = 64 AND \"InputHash\" NOT GLOB '*[^0-9a-f]*'");
                    table.CheckConstraint("CK_ReconciliationRuns_RevisionPolicy", "\"RevisionSelectionPolicy\" IN ('CurrentOnly', 'ExplicitRecords')");
                    table.CheckConstraint("CK_ReconciliationRuns_Snapshot", "length(trim(\"InputSnapshotJson\")) > 0");
                    table.CheckConstraint("CK_ReconciliationRuns_Workflow", "\"Workflow\" IN ('PredictionToExperiment', 'NominationToExperiment')");
                    table.ForeignKey(
                        name: "FK_ReconciliationRuns_DiscoveryCycles_DiscoveryCycleId",
                        column: x => x.DiscoveryCycleId,
                        principalTable: "DiscoveryCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationRuns_EvaluationPlans_EvaluationPlanId",
                        column: x => x.EvaluationPlanId,
                        principalTable: "EvaluationPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationRuns_ImportBatches_ExperimentalImportBatchId",
                        column: x => x.ExperimentalImportBatchId,
                        principalTable: "ImportBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationRuns_ModelVersions_ModelVersionId",
                        column: x => x.ModelVersionId,
                        principalTable: "ModelVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationRuns_PredictionBatches_PredictionBatchId",
                        column: x => x.PredictionBatchId,
                        principalTable: "PredictionBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationRuns_ResearchPrograms_ResearchProgramId",
                        column: x => x.ResearchProgramId,
                        principalTable: "ResearchPrograms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationRuns_ValidationRuns_ValidationRunId",
                        column: x => x.ValidationRunId,
                        principalTable: "ValidationRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationResults_CompoundId",
                table: "ReconciliationResults",
                column: "CompoundId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationResults_RawSourceRecordId",
                table: "ReconciliationResults",
                column: "RawSourceRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationResults_ReconciliationRunId_MatchState",
                table: "ReconciliationResults",
                columns: new[] { "ReconciliationRunId", "MatchState" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReconciliationResults_AbsoluteErrorEligibility",
                table: "ReconciliationResults",
                sql: "\"AbsoluteErrorEligibility\" IN ('Eligible', 'Ineligible', 'Unknown')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReconciliationResults_MatchState",
                table: "ReconciliationResults",
                sql: "\"MatchState\" IN ('Matched', 'Unmatched', 'Ambiguous', 'Incompatible', 'UnmatchedPrediction', 'UnmatchedNomination', 'UnmatchedExperimentalObservation', 'MultipleCandidateMatches', 'ReviewRequired', 'Excluded')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReconciliationResults_OutcomeEligibility",
                table: "ReconciliationResults",
                sql: "\"ExperimentalOutcomeEligibility\" IN ('Eligible', 'Ineligible', 'Unknown')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReconciliationResults_ProspectiveEligibility",
                table: "ReconciliationResults",
                sql: "\"ProspectiveEligibility\" IN ('Eligible', 'Ineligible', 'Unknown')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReconciliationResults_RankingEligibility",
                table: "ReconciliationResults",
                sql: "\"RankingEligibility\" IN ('Eligible', 'Ineligible', 'Unknown')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReconciliationResults_Subject",
                table: "ReconciliationResults",
                sql: "\"CompoundNominationId\" IS NOT NULL OR \"PredictionRecordId\" IS NOT NULL OR \"ExperimentalResultId\" IS NOT NULL OR \"RawSourceRecordId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReconciliationResults_ValidationOutcome",
                table: "ReconciliationResults",
                sql: "\"ValidationOutcome\" IS NULL OR \"ValidationOutcome\" IN ('Passed', 'Warning', 'Blocked', 'ReviewRequired', 'NotApplicable')");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationRuns_DataClassification_CompletedAt",
                table: "ReconciliationRuns",
                columns: new[] { "DataClassification", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationRuns_DiscoveryCycleId_CompletedAt",
                table: "ReconciliationRuns",
                columns: new[] { "DiscoveryCycleId", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationRuns_EvaluationPlanId",
                table: "ReconciliationRuns",
                column: "EvaluationPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationRuns_ExperimentalImportBatchId",
                table: "ReconciliationRuns",
                column: "ExperimentalImportBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationRuns_InputHash",
                table: "ReconciliationRuns",
                column: "InputHash");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationRuns_ModelVersionId",
                table: "ReconciliationRuns",
                column: "ModelVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationRuns_PredictionBatchId",
                table: "ReconciliationRuns",
                column: "PredictionBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationRuns_ResearchProgramId_CompletedAt",
                table: "ReconciliationRuns",
                columns: new[] { "ResearchProgramId", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationRuns_ValidationRunId",
                table: "ReconciliationRuns",
                column: "ValidationRunId");

            migrationBuilder.AddForeignKey(
                name: "FK_ReconciliationResults_Compounds_CompoundId",
                table: "ReconciliationResults",
                column: "CompoundId",
                principalTable: "Compounds",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ReconciliationResults_RawSourceRecords_RawSourceRecordId",
                table: "ReconciliationResults",
                column: "RawSourceRecordId",
                principalTable: "RawSourceRecords",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ReconciliationResults_ReconciliationRuns_ReconciliationRunId",
                table: "ReconciliationResults",
                column: "ReconciliationRunId",
                principalTable: "ReconciliationRuns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            EvidenceProtectionTriggers.DropReconciliationRunProtection(migrationBuilder);
            EvidenceProtectionTriggers.DropReconciliationResultProtection(migrationBuilder);

            migrationBuilder.DropForeignKey(
                name: "FK_ReconciliationResults_Compounds_CompoundId",
                table: "ReconciliationResults");

            migrationBuilder.DropForeignKey(
                name: "FK_ReconciliationResults_RawSourceRecords_RawSourceRecordId",
                table: "ReconciliationResults");

            migrationBuilder.DropForeignKey(
                name: "FK_ReconciliationResults_ReconciliationRuns_ReconciliationRunId",
                table: "ReconciliationResults");

            migrationBuilder.DropTable(
                name: "ReconciliationRuns");

            migrationBuilder.DropIndex(
                name: "IX_ReconciliationResults_CompoundId",
                table: "ReconciliationResults");

            migrationBuilder.DropIndex(
                name: "IX_ReconciliationResults_RawSourceRecordId",
                table: "ReconciliationResults");

            migrationBuilder.DropIndex(
                name: "IX_ReconciliationResults_ReconciliationRunId_MatchState",
                table: "ReconciliationResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReconciliationResults_AbsoluteErrorEligibility",
                table: "ReconciliationResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReconciliationResults_MatchState",
                table: "ReconciliationResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReconciliationResults_OutcomeEligibility",
                table: "ReconciliationResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReconciliationResults_ProspectiveEligibility",
                table: "ReconciliationResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReconciliationResults_RankingEligibility",
                table: "ReconciliationResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReconciliationResults_Subject",
                table: "ReconciliationResults");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReconciliationResults_ValidationOutcome",
                table: "ReconciliationResults");

            migrationBuilder.DropColumn(
                name: "AbsoluteErrorEligibility",
                table: "ReconciliationResults");

            migrationBuilder.DropColumn(
                name: "CompoundId",
                table: "ReconciliationResults");

            migrationBuilder.DropColumn(
                name: "DerivedComparisonJson",
                table: "ReconciliationResults");

            migrationBuilder.DropColumn(
                name: "EligibilityDetailsJson",
                table: "ReconciliationResults");

            migrationBuilder.DropColumn(
                name: "ExperimentalOutcomeEligibility",
                table: "ReconciliationResults");

            migrationBuilder.DropColumn(
                name: "ProspectiveEligibility",
                table: "ReconciliationResults");

            migrationBuilder.DropColumn(
                name: "RankingEligibility",
                table: "ReconciliationResults");

            migrationBuilder.DropColumn(
                name: "RawSourceRecordId",
                table: "ReconciliationResults");

            migrationBuilder.DropColumn(
                name: "ReconciliationRunId",
                table: "ReconciliationResults");

            migrationBuilder.DropColumn(
                name: "ValidationFindingIdsJson",
                table: "ReconciliationResults");

            migrationBuilder.DropColumn(
                name: "ValidationOutcome",
                table: "ReconciliationResults");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReconciliationResults_MatchState",
                table: "ReconciliationResults",
                sql: "\"MatchState\" IN ('Matched', 'Unmatched', 'Ambiguous', 'Incompatible')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReconciliationResults_Subject",
                table: "ReconciliationResults",
                sql: "\"CompoundNominationId\" IS NOT NULL OR \"PredictionRecordId\" IS NOT NULL OR \"ExperimentalResultId\" IS NOT NULL");

            EvidenceProtectionTriggers.CreateReconciliationResultProtection(migrationBuilder);
        }
    }
}
