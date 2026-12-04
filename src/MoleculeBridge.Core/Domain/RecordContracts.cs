namespace MoleculeBridge.Core.Domain;

/// <summary>
/// Marks evidence records that may only be inserted. Corrections are new rows that reference the
/// record they supersede. The persistence layer rejects updates and deletes of these records.
/// This guard runs inside the application only. It is not tamper-proof storage and does not
/// constitute regulatory compliance.
/// </summary>
public interface IAppendOnlyRecord;

/// <summary>Records that carry an explicit historical/synthetic origin.</summary>
public interface IClassifiedRecord
{
    DataClassification DataClassification { get; }
}
