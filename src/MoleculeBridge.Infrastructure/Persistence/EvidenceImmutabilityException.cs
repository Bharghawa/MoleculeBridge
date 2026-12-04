namespace MoleculeBridge.Infrastructure.Persistence;

/// <summary>Raised when the application tries to update or delete preserved evidence.</summary>
public sealed class EvidenceImmutabilityException(string message) : InvalidOperationException(message);
