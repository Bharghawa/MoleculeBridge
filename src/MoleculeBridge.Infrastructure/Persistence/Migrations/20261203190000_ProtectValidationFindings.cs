using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MoleculeBridge.Infrastructure.Persistence.Migrations;

[DbContext(typeof(MoleculeBridgeDbContext))]
[Migration("20261203190000_ProtectValidationFindings")]
public sealed class ProtectValidationFindings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_ValidationFindings_PreventRunUpdate" BEFORE UPDATE ON "ValidationFindings"
            WHEN OLD."ValidationRunId" IS NOT NULL OR NEW."ValidationRunId" IS NOT NULL
            BEGIN SELECT RAISE(ABORT, 'Run-specific validation findings are append-only'); END;
            """);
        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_ValidationFindings_PreventRunDelete" BEFORE DELETE ON "ValidationFindings"
            WHEN OLD."ValidationRunId" IS NOT NULL
            BEGIN SELECT RAISE(ABORT, 'Run-specific validation findings cannot be deleted'); END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_ValidationFindings_PreventRunUpdate\";");
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_ValidationFindings_PreventRunDelete\";");
    }
}
