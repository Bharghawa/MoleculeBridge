using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoleculeBridge.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MoleculeBridgeDbContext))]
[Migration("20261203204500_DropPredictionRecordTriggersForPropertyMigration")]
public partial class DropPredictionRecordTriggersForPropertyMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        EvidenceProtectionTriggers.DropPredictionRecordProtection(migrationBuilder);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        EvidenceProtectionTriggers.CreatePredictionRecordProtection(migrationBuilder);
}
