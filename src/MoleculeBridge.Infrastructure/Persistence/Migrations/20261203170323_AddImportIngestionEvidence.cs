using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoleculeBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddImportIngestionEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            EvidenceProtectionTriggers.Drop(migrationBuilder);

            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportBatches_Counts",
                table: "ImportBatches");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportBatches_Kind",
                table: "ImportBatches");

            migrationBuilder.AddColumn<string>(
                name: "SourcePredictionIdentifier",
                table: "PredictionRecords",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MappedRecordCount",
                table: "ImportBatches",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StagedOnlyRecordCount",
                table: "ImportBatches",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StagedRawRecordCount",
                table: "ImportBatches",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PredictionRecords_PredictionBatchId_SourcePredictionIdentifier",
                table: "PredictionRecords",
                columns: new[] { "PredictionBatchId", "SourcePredictionIdentifier" },
                unique: true,
                filter: "\"SourcePredictionIdentifier\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportBatches_Counts",
                table: "ImportBatches",
                sql: "(\"SourceRowCount\" IS NULL OR \"SourceRowCount\" >= 0) AND (\"AcceptedRowCount\" IS NULL OR \"AcceptedRowCount\" >= 0) AND (\"RejectedRowCount\" IS NULL OR \"RejectedRowCount\" >= 0) AND (\"StagedRawRecordCount\" IS NULL OR \"StagedRawRecordCount\" >= 0) AND (\"MappedRecordCount\" IS NULL OR \"MappedRecordCount\" >= 0) AND (\"StagedOnlyRecordCount\" IS NULL OR \"StagedOnlyRecordCount\" >= 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportBatches_Kind",
                table: "ImportBatches",
                sql: "\"Kind\" IN ('ExperimentalResults', 'Predictions', 'Nominations', 'ReferenceRanking', 'RawSourceRecords')");

            EvidenceProtectionTriggers.Create(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            EvidenceProtectionTriggers.Drop(migrationBuilder);

            migrationBuilder.DropIndex(
                name: "IX_PredictionRecords_PredictionBatchId_SourcePredictionIdentifier",
                table: "PredictionRecords");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportBatches_Counts",
                table: "ImportBatches");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ImportBatches_Kind",
                table: "ImportBatches");

            migrationBuilder.DropColumn(
                name: "SourcePredictionIdentifier",
                table: "PredictionRecords");

            migrationBuilder.DropColumn(
                name: "MappedRecordCount",
                table: "ImportBatches");

            migrationBuilder.DropColumn(
                name: "StagedOnlyRecordCount",
                table: "ImportBatches");

            migrationBuilder.DropColumn(
                name: "StagedRawRecordCount",
                table: "ImportBatches");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportBatches_Counts",
                table: "ImportBatches",
                sql: "(\"SourceRowCount\" IS NULL OR \"SourceRowCount\" >= 0) AND (\"AcceptedRowCount\" IS NULL OR \"AcceptedRowCount\" >= 0) AND (\"RejectedRowCount\" IS NULL OR \"RejectedRowCount\" >= 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ImportBatches_Kind",
                table: "ImportBatches",
                sql: "\"Kind\" IN ('ExperimentalResults', 'Predictions', 'Nominations', 'ReferenceRanking')");

            EvidenceProtectionTriggers.Create(migrationBuilder);
        }
    }
}
