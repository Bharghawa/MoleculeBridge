using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoleculeBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase6EvaluationReconciliationLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReconciliationRunId",
                table: "EvaluationRuns",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRuns_ReconciliationRunId",
                table: "EvaluationRuns",
                column: "ReconciliationRunId");

            migrationBuilder.AddForeignKey(
                name: "FK_EvaluationRuns_ReconciliationRuns_ReconciliationRunId",
                table: "EvaluationRuns",
                column: "ReconciliationRunId",
                principalTable: "ReconciliationRuns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EvaluationRuns_ReconciliationRuns_ReconciliationRunId",
                table: "EvaluationRuns");

            migrationBuilder.DropIndex(
                name: "IX_EvaluationRuns_ReconciliationRunId",
                table: "EvaluationRuns");

            migrationBuilder.DropColumn(
                name: "ReconciliationRunId",
                table: "EvaluationRuns");
        }
    }
}
