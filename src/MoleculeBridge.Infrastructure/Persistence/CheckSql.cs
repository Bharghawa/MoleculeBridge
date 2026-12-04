namespace MoleculeBridge.Infrastructure.Persistence;

/// <summary>SQL fragments for SQLite CHECK constraints. Column names follow EF Core's default property-name mapping.</summary>
internal static class CheckSql
{
    public static string EnumIn<TEnum>(string column, bool nullable = false) where TEnum : struct, Enum
    {
        var values = string.Join(", ", Enum.GetNames<TEnum>().Select(n => $"'{n}'"));
        var clause = $"\"{column}\" IN ({values})";
        return nullable ? $"\"{column}\" IS NULL OR {clause}" : clause;
    }

    public static string Sha256Hex(string column) =>
        $"length(\"{column}\") = 64 AND \"{column}\" NOT GLOB '*[^0-9a-f]*'";

    public static string NotBlank(string column) =>
        $"length(trim(\"{column}\")) > 0";

    public static string RevisionChain(string supersedesColumn) =>
        $"(\"{supersedesColumn}\" IS NULL AND \"RevisionNumber\" = 1) OR " +
        $"(\"{supersedesColumn}\" IS NOT NULL AND \"RevisionNumber\" > 1 AND \"RevisionReason\" IS NOT NULL AND length(trim(\"RevisionReason\")) > 0)";

    public static string AtLeastOneNotNull(params string[] columns) =>
        string.Join(" OR ", columns.Select(c => $"\"{c}\" IS NOT NULL"));
}
