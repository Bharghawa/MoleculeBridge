using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MoleculeBridge.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MoleculeBridgeDbContext))]
[Migration("20261203201000_ProtectReconciliationEvidence")]
public sealed class ProtectReconciliationEvidence : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        EvidenceProtectionTriggers.CreateReconciliationRunProtection(migrationBuilder);
        EvidenceProtectionTriggers.CreateReconciliationResultProtection(migrationBuilder);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        EvidenceProtectionTriggers.DropReconciliationRunProtection(migrationBuilder);
        EvidenceProtectionTriggers.DropReconciliationResultProtection(migrationBuilder);
    }
}
