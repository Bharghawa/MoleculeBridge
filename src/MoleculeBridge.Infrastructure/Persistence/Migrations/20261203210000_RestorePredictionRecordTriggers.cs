using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoleculeBridge.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MoleculeBridgeDbContext))]
[Migration("20261203210000_RestorePredictionRecordTriggers")]
public partial class RestorePredictionRecordTriggers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            "UPDATE \"PredictionRecords\" SET \"Origin\" = 'SyntheticFixture' WHERE \"DataClassification\" = 'Synthetic';");
        EvidenceProtectionTriggers.CreatePredictionRecordProtection(migrationBuilder);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        EvidenceProtectionTriggers.DropPredictionRecordProtection(migrationBuilder);
}
