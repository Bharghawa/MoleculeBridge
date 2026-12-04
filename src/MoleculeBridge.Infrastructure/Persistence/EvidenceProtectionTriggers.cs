using Microsoft.EntityFrameworkCore.Migrations;

namespace MoleculeBridge.Infrastructure.Persistence;

/// <summary>
/// SQLite triggers that enforce the append-only and frozen-plan rules at the database level.
/// They also apply to raw SQL and bulk ExecuteUpdate/ExecuteDelete. They are a safeguard, not
/// tamper-proofing, because anyone with access to the database file can drop them.
/// </summary>
internal static class EvidenceProtectionTriggers
{
    private static readonly string[] AppendOnlyTables =
    [
        "RawSourceRecords", "PredictionRecords", "ExperimentalResults", "ReconciliationResults",
        "ReviewDecisions", "EvaluationRuns", "EvaluationRunInputs", "AuditEvents",
    ];

    private static readonly string[] ImportIdentityColumns =
        ["SourceDatasetId", "SourceFileSha256", "MappingVersion", "Kind", "SourceFileName", "SourceFileSizeBytes", "StartedAt"];

    public static void Create(MigrationBuilder migrationBuilder)
    {
        foreach (var table in AppendOnlyTables)
        {
            migrationBuilder.Sql($"""
                CREATE TRIGGER "TR_{table}_PreventUpdate" BEFORE UPDATE ON "{table}"
                BEGIN SELECT RAISE(ABORT, '{table} is append-only; insert a superseding record instead'); END;
                """);
            migrationBuilder.Sql($"""
                CREATE TRIGGER "TR_{table}_PreventDelete" BEFORE DELETE ON "{table}"
                BEGIN SELECT RAISE(ABORT, '{table} is append-only; evidence cannot be deleted'); END;
                """);
        }

        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_EvaluationPlans_PreventFrozenUpdate" BEFORE UPDATE ON "EvaluationPlans"
            WHEN OLD."Status" = 'Frozen'
            BEGIN SELECT RAISE(ABORT, 'Frozen evaluation plans cannot be modified; create a new version'); END;
            """);
        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_EvaluationPlans_PreventDelete" BEFORE DELETE ON "EvaluationPlans"
            BEGIN SELECT RAISE(ABORT, 'Evaluation plans cannot be deleted; create a new version'); END;
            """);

        CreateImportBatchProtection(migrationBuilder);
    }

    public static void CreateImportBatchProtection(MigrationBuilder migrationBuilder)
    {
        var identityChanged = string.Join(" OR ", ImportIdentityColumns.Select(c => $"OLD.\"{c}\" IS NOT NEW.\"{c}\""));
        migrationBuilder.Sql($"""
            CREATE TRIGGER "TR_ImportBatches_PreventIdentityUpdate" BEFORE UPDATE ON "ImportBatches"
            WHEN {identityChanged}
            BEGIN SELECT RAISE(ABORT, 'Import batch identity and checksum fields cannot be modified'); END;
            """);
        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_ImportBatches_PreventDelete" BEFORE DELETE ON "ImportBatches"
            BEGIN SELECT RAISE(ABORT, 'Import batches cannot be deleted'); END;
            """);
    }

    public static void CreateValidationRunProtection(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_ValidationRuns_PreventUpdate" BEFORE UPDATE ON "ValidationRuns"
            BEGIN SELECT RAISE(ABORT, 'Validation runs are append-only'); END;
            """);
        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_ValidationRuns_PreventDelete" BEFORE DELETE ON "ValidationRuns"
            BEGIN SELECT RAISE(ABORT, 'Validation runs cannot be deleted'); END;
            """);
    }

    public static void CreateReconciliationRunProtection(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_ReconciliationRuns_PreventUpdate" BEFORE UPDATE ON "ReconciliationRuns"
            BEGIN SELECT RAISE(ABORT, 'Reconciliation runs are append-only'); END;
            """);
        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_ReconciliationRuns_PreventDelete" BEFORE DELETE ON "ReconciliationRuns"
            BEGIN SELECT RAISE(ABORT, 'Reconciliation runs cannot be deleted'); END;
            """);
    }

    public static void CreateReconciliationResultProtection(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_ReconciliationResults_PreventUpdate" BEFORE UPDATE ON "ReconciliationResults"
            BEGIN SELECT RAISE(ABORT, 'Reconciliation results are append-only; create a new run instead'); END;
            """);
        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_ReconciliationResults_PreventDelete" BEFORE DELETE ON "ReconciliationResults"
            BEGIN SELECT RAISE(ABORT, 'Reconciliation results cannot be deleted'); END;
            """);
    }

    public static void CreateEvaluationRunProtection(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_EvaluationRuns_PreventUpdate" BEFORE UPDATE ON "EvaluationRuns"
            BEGIN SELECT RAISE(ABORT, 'Evaluation runs are append-only'); END;
            """);
        migrationBuilder.Sql("""
            CREATE TRIGGER "TR_EvaluationRuns_PreventDelete" BEFORE DELETE ON "EvaluationRuns"
            BEGIN SELECT RAISE(ABORT, 'Evaluation runs cannot be deleted'); END;
            """);
    }

    public static void CreatePredictionRecordProtection(MigrationBuilder migrationBuilder)
    {
            migrationBuilder.Sql("""
                CREATE TRIGGER "TR_PredictionRecords_PreventUpdate" BEFORE UPDATE ON "PredictionRecords"
                BEGIN SELECT RAISE(ABORT, 'PredictionRecords is append-only; insert a superseding record instead'); END;
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER "TR_PredictionRecords_PreventDelete" BEFORE DELETE ON "PredictionRecords"
                BEGIN SELECT RAISE(ABORT, 'PredictionRecords is append-only; evidence cannot be deleted'); END;
                """);
    }

    public static void DropPredictionRecordProtection(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_PredictionRecords_PreventUpdate\";");
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_PredictionRecords_PreventDelete\";");
    }

    public static void DropEvaluationRunProtection(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_EvaluationRuns_PreventUpdate\";");
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_EvaluationRuns_PreventDelete\";");
    }

    public static void DropReconciliationResultProtection(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_ReconciliationResults_PreventUpdate\";");
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_ReconciliationResults_PreventDelete\";");
    }

    public static void DropReconciliationRunProtection(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_ReconciliationRuns_PreventUpdate\";");
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_ReconciliationRuns_PreventDelete\";");
    }

    public static void DropValidationRunProtection(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_ValidationRuns_PreventUpdate\";");
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_ValidationRuns_PreventDelete\";");
    }

    public static void Drop(MigrationBuilder migrationBuilder)
    {
        foreach (var table in AppendOnlyTables)
        {
            migrationBuilder.Sql($"DROP TRIGGER IF EXISTS \"TR_{table}_PreventUpdate\";");
            migrationBuilder.Sql($"DROP TRIGGER IF EXISTS \"TR_{table}_PreventDelete\";");
        }

        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_EvaluationPlans_PreventFrozenUpdate\";");
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_EvaluationPlans_PreventDelete\";");
        DropImportBatchProtection(migrationBuilder);
    }

    public static void DropImportBatchProtection(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_ImportBatches_PreventIdentityUpdate\";");
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS \"TR_ImportBatches_PreventDelete\";");
    }
}
