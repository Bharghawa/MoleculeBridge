using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoleculeBridge.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MoleculeBridgeDbContext))]
[Migration("20261203180000_RestoreImportBatchTriggers")]
public partial class RestoreImportBatchTriggers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        EvidenceProtectionTriggers.CreateImportBatchProtection(migrationBuilder);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        EvidenceProtectionTriggers.DropImportBatchProtection(migrationBuilder);
}
