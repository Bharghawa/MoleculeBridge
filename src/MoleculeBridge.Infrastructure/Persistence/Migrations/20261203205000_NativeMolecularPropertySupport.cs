using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoleculeBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NativeMolecularPropertySupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PredictionRecords_ScoreType",
                table: "PredictionRecords");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ModelVersions_ScoreType",
                table: "ModelVersions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AssayDefinitions_Method",
                table: "AssayDefinitions");

            migrationBuilder.AddColumn<string>(
                name: "Origin",
                table: "PredictionRecords",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "SourceReported");

            migrationBuilder.AddColumn<string>(
                name: "ModelMetadataJson",
                table: "ModelVersions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Method",
                table: "AssayDefinitions",
                type: "TEXT",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<string>(
                name: "ContextKind",
                table: "AssayDefinitions",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "Assay");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PredictionRecords_Origin",
                table: "PredictionRecords",
                sql: "\"Origin\" IN ('SourceReported', 'LocalModelOutput', 'SyntheticFixture')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PredictionRecords_ScoreType",
                table: "PredictionRecords",
                sql: "\"ScoreType\" IN ('Unknown', 'PActivity', 'Kd', 'Ki', 'IC50', 'PercentBinding', 'MolecularProperty', 'Probability', 'Rank', 'Binary', 'Other')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ModelVersions_ScoreType",
                table: "ModelVersions",
                sql: "\"ScoreType\" IN ('Unknown', 'PActivity', 'Kd', 'Ki', 'IC50', 'PercentBinding', 'MolecularProperty', 'Probability', 'Rank', 'Binary', 'Other')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AssayDefinitions_ContextKind",
                table: "AssayDefinitions",
                sql: "\"ContextKind\" IN ('Assay', 'MolecularProperty')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AssayDefinitions_ContextMethod",
                table: "AssayDefinitions",
                sql: "(\"ContextKind\" = 'Assay' AND \"Method\" IS NOT NULL AND length(trim(\"Method\")) > 0) OR (\"ContextKind\" = 'MolecularProperty' AND \"Method\" IS NULL AND \"ProtocolVersion\" IS NULL AND \"ScientificTargetId\" IS NULL)");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PredictionRecords_Origin",
                table: "PredictionRecords");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PredictionRecords_ScoreType",
                table: "PredictionRecords");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ModelVersions_ScoreType",
                table: "ModelVersions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AssayDefinitions_ContextKind",
                table: "AssayDefinitions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AssayDefinitions_ContextMethod",
                table: "AssayDefinitions");

            migrationBuilder.DropColumn(
                name: "Origin",
                table: "PredictionRecords");

            migrationBuilder.DropColumn(
                name: "ModelMetadataJson",
                table: "ModelVersions");

            migrationBuilder.DropColumn(
                name: "ContextKind",
                table: "AssayDefinitions");

            migrationBuilder.AlterColumn<string>(
                name: "Method",
                table: "AssayDefinitions",
                type: "TEXT",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PredictionRecords_ScoreType",
                table: "PredictionRecords",
                sql: "\"ScoreType\" IN ('Unknown', 'PActivity', 'Kd', 'Ki', 'IC50', 'PercentBinding', 'Probability', 'Rank', 'Binary', 'Other')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ModelVersions_ScoreType",
                table: "ModelVersions",
                sql: "\"ScoreType\" IN ('Unknown', 'PActivity', 'Kd', 'Ki', 'IC50', 'PercentBinding', 'Probability', 'Rank', 'Binary', 'Other')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AssayDefinitions_Method",
                table: "AssayDefinitions",
                sql: "length(trim(\"Method\")) > 0");

        }
    }
}
