using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Fluxer.Sdk;

/// <summary>A Fluxer snowflake identifier: a 64-bit unsigned value whose upper 42 bits encode a creation timestamp.</summary>
/// <param name="Value">The raw 64-bit identifier.</param>
public readonly record struct Snowflake(ulong Value)
    : IComparable<Snowflake>, ISpanFormattable, IUtf8SpanFormattable, ISpanParsable<Snowflake>
{
    /// <summary>The Fluxer epoch (2015-01-01T00:00:00Z) in Unix milliseconds.</summary>
    public const long EpochMilliseconds = 1_420_070_400_000;

    private const int TimestampShift = 22;

    private const long MaxTimestampOffset = (1L << (64 - TimestampShift)) - 1;

    /// <summary>Gets the Fluxer epoch as a <see cref="DateTimeOffset"/>.</summary>
    public static DateTimeOffset Epoch => DateTimeOffset.FromUnixTimeMilliseconds(EpochMilliseconds);

    /// <summary>Gets the creation time encoded in this identifier, with millisecond precision.</summary>
    public DateTimeOffset CreatedAt =>
        DateTimeOffset.FromUnixTimeMilliseconds(EpochMilliseconds + (long)(Value >> TimestampShift));

    /// <summary>Creates the lowest identifier whose creation time is the given timestamp, truncated to the millisecond.</summary>
    /// <param name="timestamp">The timestamp to encode.</param>
    /// <returns>The lowest identifier at that millisecond.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The timestamp is before the Fluxer epoch or beyond the 42-bit range.</exception>
    public static Snowflake FromTimestamp(DateTimeOffset timestamp)
    {
        var offset = timestamp.ToUnixTimeMilliseconds() - EpochMilliseconds;
        ArgumentOutOfRangeException.ThrowIfNegative(offset, nameof(timestamp));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, MaxTimestampOffset, nameof(timestamp));
        return new Snowflake((ulong)offset << TimestampShift);
    }

    /// <summary>Parses a decimal snowflake string.</summary>
    /// <param name="s">The string to parse.</param>
    /// <returns>The parsed identifier.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="s"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException"><paramref name="s"/> is not a valid unsigned 64-bit decimal number.</exception>
    public static Snowflake Parse(string s) => Parse(s, null);

    /// <inheritdoc cref="Parse(string)"/>
    /// <param name="s">The string to parse.</param>
    /// <param name="provider">Ignored; parsing is always culture-invariant.</param>
    public static Snowflake Parse(string s, IFormatProvider? provider)
    {
        ArgumentNullException.ThrowIfNull(s);
        return Parse(s.AsSpan(), provider);
    }

    /// <inheritdoc cref="Parse(string)"/>
    /// <param name="s">The characters to parse.</param>
    /// <param name="provider">Ignored; parsing is always culture-invariant.</param>
    public static Snowflake Parse(ReadOnlySpan<char> s, IFormatProvider? provider) =>
        new(ulong.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture));

    /// <summary>Tries to parse a decimal snowflake string.</summary>
    /// <param name="s">The string to parse.</param>
    /// <param name="result">The parsed identifier when successful.</param>
    /// <returns><see langword="true"/> if parsing succeeded.</returns>
    public static bool TryParse([NotNullWhen(true)] string? s, out Snowflake result) => TryParse(s, null, out result);

    /// <inheritdoc cref="TryParse(string?, out Snowflake)"/>
    /// <param name="s">The string to parse.</param>
    /// <param name="provider">Ignored; parsing is always culture-invariant.</param>
    /// <param name="result">The parsed identifier when successful.</param>
    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out Snowflake result) =>
        TryParse(s.AsSpan(), provider, out result);

    /// <summary>Tries to parse decimal snowflake characters.</summary>
    /// <param name="s">The characters to parse.</param>
    /// <param name="result">The parsed identifier when successful.</param>
    /// <returns><see langword="true"/> if parsing succeeded.</returns>
    public static bool TryParse(ReadOnlySpan<char> s, out Snowflake result) => TryParse(s, null, out result);

    /// <inheritdoc cref="TryParse(ReadOnlySpan{char}, out Snowflake)"/>
    /// <param name="s">The characters to parse.</param>
    /// <param name="provider">Ignored; parsing is always culture-invariant.</param>
    /// <param name="result">The parsed identifier when successful.</param>
    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out Snowflake result)
    {
        if (ulong.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
        {
            result = new Snowflake(value);
            return true;
        }

        result = default;
        return false;
    }

    /// <summary>Converts an identifier to its raw value.</summary>
    /// <param name="id">The identifier.</param>
    public static implicit operator ulong(Snowflake id) => id.Value;

    /// <summary>Wraps a raw value as an identifier.</summary>
    /// <param name="value">The raw value.</param>
    public static implicit operator Snowflake(ulong value) => new(value);

    /// <summary>Determines whether the left identifier is less than the right one.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    public static bool operator <(Snowflake left, Snowflake right) => left.Value < right.Value;

    /// <summary>Determines whether the left identifier is less than or equal to the right one.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    public static bool operator <=(Snowflake left, Snowflake right) => left.Value <= right.Value;

    /// <summary>Determines whether the left identifier is greater than the right one.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    public static bool operator >(Snowflake left, Snowflake right) => left.Value > right.Value;

    /// <summary>Determines whether the left identifier is greater than or equal to the right one.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    public static bool operator >=(Snowflake left, Snowflake right) => left.Value >= right.Value;

    /// <inheritdoc/>
    public int CompareTo(Snowflake other) => Value.CompareTo(other.Value);

    /// <summary>Returns the identifier as invariant decimal digits.</summary>
    /// <returns>The decimal representation.</returns>
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Returns the identifier as invariant decimal digits; <paramref name="format"/> and <paramref name="formatProvider"/> are ignored.</summary>
    /// <param name="format">Ignored.</param>
    /// <param name="formatProvider">Ignored.</param>
    /// <returns>The decimal representation.</returns>
    public string ToString(string? format, IFormatProvider? formatProvider) => ToString();

    /// <summary>Formats the identifier as invariant decimal characters; <paramref name="format"/> and <paramref name="provider"/> are ignored.</summary>
    /// <param name="destination">The destination buffer.</param>
    /// <param name="charsWritten">The number of characters written.</param>
    /// <param name="format">Ignored.</param>
    /// <param name="provider">Ignored.</param>
    /// <returns><see langword="true"/> if the buffer was large enough.</returns>
    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider) =>
        Value.TryFormat(destination, out charsWritten, default, CultureInfo.InvariantCulture);

    /// <summary>Formats the identifier as invariant decimal UTF-8 digits; <paramref name="format"/> and <paramref name="provider"/> are ignored.</summary>
    /// <param name="utf8Destination">The destination buffer.</param>
    /// <param name="bytesWritten">The number of bytes written.</param>
    /// <param name="format">Ignored.</param>
    /// <param name="provider">Ignored.</param>
    /// <returns><see langword="true"/> if the buffer was large enough.</returns>
    public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) =>
        Value.TryFormat(utf8Destination, out bytesWritten, default, CultureInfo.InvariantCulture);
}
