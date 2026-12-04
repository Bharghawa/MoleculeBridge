using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MoleculeBridge.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MoleculeBridgeDbContext))]
[Migration("20261203204000_ProtectEvaluationRuns")]
public sealed class ProtectEvaluationRuns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        EvidenceProtectionTriggers.CreateEvaluationRunProtection(migrationBuilder);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        EvidenceProtectionTriggers.DropEvaluationRunProtection(migrationBuilder);
}
