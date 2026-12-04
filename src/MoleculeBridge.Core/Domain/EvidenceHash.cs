using System.Security.Cryptography;
using System.Text;

namespace MoleculeBridge.Core.Domain;

/// <summary>SHA-256 helpers for file checksums, raw-record hashes and evaluation input hashes. Output is lower-case hexadecimal.</summary>
public static class EvidenceHash
{
    public static string Sha256Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    public static string Sha256Hex(string text) => Sha256Hex(Encoding.UTF8.GetBytes(text));

    public static bool IsSha256(string? value) =>
        value is { Length: 64 } && value.All(Uri.IsHexDigit);

    public static async Task<string> Sha256HexAsync(Stream stream, CancellationToken cancellationToken = default) =>
        Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken));
}
