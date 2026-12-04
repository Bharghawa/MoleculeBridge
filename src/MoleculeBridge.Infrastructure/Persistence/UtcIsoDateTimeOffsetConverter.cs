using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MoleculeBridge.Infrastructure.Persistence;

/// <summary>
/// Stores <see cref="DateTimeOffset"/> values as fixed-width UTC ISO-8601 text, so SQLite string
/// ordering and comparison match chronological order. The original offset is not kept; every
/// timestamp is normalized to UTC.
/// </summary>
public sealed class UtcIsoDateTimeOffsetConverter() : ValueConverter<DateTimeOffset, string>(
    value => ToProvider(value),
    text => FromProvider(text))
{
    public const string Format = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";

    public static string ToProvider(DateTimeOffset value) =>
        value.ToUniversalTime().ToString(Format, CultureInfo.InvariantCulture);

    public static DateTimeOffset FromProvider(string text) =>
        DateTimeOffset.ParseExact(text, Format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
