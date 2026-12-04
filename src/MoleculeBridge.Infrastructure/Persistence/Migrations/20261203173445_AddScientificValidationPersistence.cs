using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoleculeBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddScientificValidationPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ValidationFindings_AffectedRecord",
                table: "ValidationFindings");

            migrationBuilder.AddColumn<Guid>(
                name: "CompoundId",
                table: "ValidationFindings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompoundNominationId",
                table: "ValidationFindings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EvaluationPlanId",
                table: "ValidationFindings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EvidenceReferencesJson",
                table: "ValidationFindings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FindingKey",
                table: "ValidationFindings",
                type: "TEXT",
                fixedLength: true,
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModelVersionId",
                table: "ValidationFindings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Outcome",
                table: "ValidationFindings",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecommendedAction",
                table: "ValidationFindings",
                type: "TEXT",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RuleDescription",
                table: "ValidationFindings",
                type: "TEXT",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RuleName",
                table: "ValidationFindings",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ScientificTargetId",
                table: "ValidationFindings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ValidationRunId",
                table: "ValidationFindings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ValidationRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ResearchProgramId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ImportBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    EvaluationPlanId = table.Column<Guid>(type: "TEXT", nullable: true),
                    EngineVersion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    RuleSetVersion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    InputHash = table.Column<string>(type: "TEXT", fixedLength: true, maxLength: 64, nullable: false),
                    InputReferencesJson = table.Column<string>(type: "TEXT", nullable: false),
                    OverallOutcome = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    PassedCount = table.Column<int>(type: "INTEGER", nullable: false),
                    WarningCount = table.Column<int>(type: "INTEGER", nullable: false),
                    BlockedCount = table.Column<int>(type: "INTEGER", nullable: false),
                    ReviewRequiredCount = table.Column<int>(type: "INTEGER", nullable: false),
                    NotApplicableCount = table.Column<int>(type: "INTEGER", nullable: false),
                    StartedAt = table.Column<string>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<string>(type: "TEXT", nullable: false),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ValidationRuns", x => x.Id);
                    table.CheckConstraint("CK_ValidationRuns_Chronology", "\"CompletedAt\" >= \"StartedAt\"");
                    table.CheckConstraint("CK_ValidationRuns_Counts", "\"PassedCount\" >= 0 AND \"WarningCount\" >= 0 AND \"BlockedCount\" >= 0 AND \"ReviewRequiredCount\" >= 0 AND \"NotApplicableCount\" >= 0");
                    table.CheckConstraint("CK_ValidationRuns_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                    table.CheckConstraint("CK_ValidationRuns_InputHash", "length(\"InputHash\") = 64 AND \"InputHash\" NOT GLOB '*[^0-9a-f]*'");
                    table.CheckConstraint("CK_ValidationRuns_OverallOutcome", "\"OverallOutcome\" IS NULL OR \"OverallOutcome\" IN ('Passed', 'Warning', 'Blocked', 'ReviewRequired', 'NotApplicable')");
                    table.CheckConstraint("CK_ValidationRuns_Scope", "\"ResearchProgramId\" IS NOT NULL OR \"ImportBatchId\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ValidationRuns_EvaluationPlans_EvaluationPlanId",
                        column: x => x.EvaluationPlanId,
                        principalTable: "EvaluationPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ValidationRuns_ImportBatches_ImportBatchId",
                        column: x => x.ImportBatchId,
                        principalTable: "ImportBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ValidationRuns_ResearchPrograms_ResearchProgramId",
                        column: x => x.ResearchProgramId,
                        principalTable: "ResearchPrograms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_CompoundId",
                table: "ValidationFindings",
                column: "CompoundId");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_CompoundNominationId",
                table: "ValidationFindings",
                column: "CompoundNominationId");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_EvaluationPlanId",
                table: "ValidationFindings",
                column: "EvaluationPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_ModelVersionId",
                table: "ValidationFindings",
                column: "ModelVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_ScientificTargetId",
                table: "ValidationFindings",
                column: "ScientificTargetId");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_ValidationRunId_FindingKey",
                table: "ValidationFindings",
                columns: new[] { "ValidationRunId", "FindingKey" },
                unique: true,
                filter: "\"ValidationRunId\" IS NOT NULL AND \"FindingKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_ValidationRunId_Outcome",
                table: "ValidationFindings",
                columns: new[] { "ValidationRunId", "Outcome" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ValidationFindings_AffectedRecord",
                table: "ValidationFindings",
                sql: "\"ImportBatchId\" IS NOT NULL OR \"RawSourceRecordId\" IS NOT NULL OR \"CompoundId\" IS NOT NULL OR \"CompoundNominationId\" IS NOT NULL OR \"PredictionRecordId\" IS NOT NULL OR \"ExperimentalResultId\" IS NOT NULL OR \"ScientificTargetId\" IS NOT NULL OR \"ModelVersionId\" IS NOT NULL OR \"ReconciliationResultId\" IS NOT NULL OR \"ValidationRunId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ValidationFindings_Outcome",
                table: "ValidationFindings",
                sql: "\"Outcome\" IS NULL OR \"Outcome\" IN ('Passed', 'Warning', 'Blocked', 'ReviewRequired', 'NotApplicable')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ValidationFindings_RunKey",
                table: "ValidationFindings",
                sql: "\"ValidationRunId\" IS NULL OR (\"FindingKey\" IS NOT NULL AND length(trim(\"FindingKey\")) > 0)");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationRuns_DataClassification_CompletedAt",
                table: "ValidationRuns",
                columns: new[] { "DataClassification", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ValidationRuns_EvaluationPlanId",
                table: "ValidationRuns",
                column: "EvaluationPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationRuns_ImportBatchId",
                table: "ValidationRuns",
                column: "ImportBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationRuns_ResearchProgramId",
                table: "ValidationRuns",
                column: "ResearchProgramId");

            migrationBuilder.AddForeignKey(
                name: "FK_ValidationFindings_CompoundNominations_CompoundNominationId",
                table: "ValidationFindings",
                column: "CompoundNominationId",
                principalTable: "CompoundNominations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ValidationFindings_Compounds_CompoundId",
                table: "ValidationFindings",
                column: "CompoundId",
                principalTable: "Compounds",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ValidationFindings_EvaluationPlans_EvaluationPlanId",
                table: "ValidationFindings",
                column: "EvaluationPlanId",
                principalTable: "EvaluationPlans",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ValidationFindings_ModelVersions_ModelVersionId",
                table: "ValidationFindings",
                column: "ModelVersionId",
                principalTable: "ModelVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ValidationFindings_ScientificTargets_ScientificTargetId",
                table: "ValidationFindings",
                column: "ScientificTargetId",
                principalTable: "ScientificTargets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ValidationFindings_ValidationRuns_ValidationRunId",
                table: "ValidationFindings",
                column: "ValidationRunId",
                principalTable: "ValidationRuns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            EvidenceProtectionTriggers.CreateValidationRunProtection(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            EvidenceProtectionTriggers.DropValidationRunProtection(migrationBuilder);

            migrationBuilder.DropForeignKey(
                name: "FK_ValidationFindings_CompoundNominations_CompoundNominationId",
                table: "ValidationFindings");

            migrationBuilder.DropForeignKey(
                name: "FK_ValidationFindings_Compounds_CompoundId",
                table: "ValidationFindings");

            migrationBuilder.DropForeignKey(
                name: "FK_ValidationFindings_EvaluationPlans_EvaluationPlanId",
                table: "ValidationFindings");

            migrationBuilder.DropForeignKey(
                name: "FK_ValidationFindings_ModelVersions_ModelVersionId",
                table: "ValidationFindings");

            migrationBuilder.DropForeignKey(
                name: "FK_ValidationFindings_ScientificTargets_ScientificTargetId",
                table: "ValidationFindings");

            migrationBuilder.DropForeignKey(
                name: "FK_ValidationFindings_ValidationRuns_ValidationRunId",
                table: "ValidationFindings");

            migrationBuilder.DropTable(
                name: "ValidationRuns");

            migrationBuilder.DropIndex(
                name: "IX_ValidationFindings_CompoundId",
                table: "ValidationFindings");

            migrationBuilder.DropIndex(
                name: "IX_ValidationFindings_CompoundNominationId",
                table: "ValidationFindings");

            migrationBuilder.DropIndex(
                name: "IX_ValidationFindings_EvaluationPlanId",
                table: "ValidationFindings");

            migrationBuilder.DropIndex(
                name: "IX_ValidationFindings_ModelVersionId",
                table: "ValidationFindings");

            migrationBuilder.DropIndex(
                name: "IX_ValidationFindings_ScientificTargetId",
                table: "ValidationFindings");

            migrationBuilder.DropIndex(
                name: "IX_ValidationFindings_ValidationRunId_FindingKey",
                table: "ValidationFindings");

            migrationBuilder.DropIndex(
                name: "IX_ValidationFindings_ValidationRunId_Outcome",
                table: "ValidationFindings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ValidationFindings_AffectedRecord",
                table: "ValidationFindings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ValidationFindings_Outcome",
                table: "ValidationFindings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ValidationFindings_RunKey",
                table: "ValidationFindings");

            migrationBuilder.DropColumn(
                name: "CompoundId",
                table: "ValidationFindings");

            migrationBuilder.DropColumn(
                name: "CompoundNominationId",
                table: "ValidationFindings");

            migrationBuilder.DropColumn(
                name: "EvaluationPlanId",
                table: "ValidationFindings");

            migrationBuilder.DropColumn(
                name: "EvidenceReferencesJson",
                table: "ValidationFindings");

            migrationBuilder.DropColumn(
                name: "FindingKey",
                table: "ValidationFindings");

            migrationBuilder.DropColumn(
                name: "ModelVersionId",
                table: "ValidationFindings");

            migrationBuilder.DropColumn(
                name: "Outcome",
                table: "ValidationFindings");

            migrationBuilder.DropColumn(
                name: "RecommendedAction",
                table: "ValidationFindings");

            migrationBuilder.DropColumn(
                name: "RuleDescription",
                table: "ValidationFindings");

            migrationBuilder.DropColumn(
                name: "RuleName",
                table: "ValidationFindings");

            migrationBuilder.DropColumn(
                name: "ScientificTargetId",
                table: "ValidationFindings");

            migrationBuilder.DropColumn(
                name: "ValidationRunId",
                table: "ValidationFindings");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ValidationFindings_AffectedRecord",
                table: "ValidationFindings",
                sql: "\"ImportBatchId\" IS NOT NULL OR \"RawSourceRecordId\" IS NOT NULL OR \"PredictionRecordId\" IS NOT NULL OR \"ExperimentalResultId\" IS NOT NULL OR \"ReconciliationResultId\" IS NOT NULL");
        }
    }
}
