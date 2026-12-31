using System.Globalization;
using System.Text;

namespace ModernLrc.Model;

internal readonly record struct LrcTimestampShape(LrcTimestamp Value, bool IsCanonical, bool HasSubMillisecondPrecision);

public readonly partial struct LrcTimestamp
{
    private const long MaxHours = 24L * 365 * 100;

    /// <summary>Parse an LRC timestamp: <c>mm:ss</c> with an optional fraction after <c>.</c>,
    /// <c>,</c> or (legacy) <c>:</c>, or hours notation <c>h:mm:ss[.fff]</c>. Minutes can exceed
    /// 59 in the two-segment form. With three colon-separated fields and no decimal point, a valid
    /// nonzero hour takes precedence over a colon fraction. Fractions beyond milliseconds are truncated.
    /// Negative input is rejected. Always uses <see cref="CultureInfo.InvariantCulture"/>.</summary>
    public static LrcTimestamp Parse(ReadOnlySpan<char> s, IFormatProvider? provider = null)
        => TryParse(s, provider, out var result)
            ? result
            : throw new FormatException($"Input '{s.ToString()}' is not a valid LRC timestamp.");

    /// <summary>Parse from a string. Throws on null.</summary>
    public static LrcTimestamp Parse(string s, IFormatProvider? provider = null)
    {
        ArgumentNullException.ThrowIfNull(s);
        return Parse(s.AsSpan(), provider);
    }

    /// <summary>Try-parse a string. Null returns false.</summary>
    public static bool TryParse(string? s, IFormatProvider? provider, out LrcTimestamp result)
        => TryParse(s.AsSpan(), provider, out result);

    /// <summary>Try-parse a span.</summary>
    public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out LrcTimestamp result)
    {
        bool ok = TryParseWithShape(s, out var shape);
        result = shape.Value;
        return ok;
    }

    internal static bool TryParseWithShape(ReadOnlySpan<char> s, out LrcTimestampShape shape)
    {
        if (s is [var m1, var m2, ':', var s1, var s2, '.', var f1, var f2]
            && char.IsAsciiDigit(m1) && char.IsAsciiDigit(m2) && s1 is >= '0' and <= '5' && char.IsAsciiDigit(s2)
            && char.IsAsciiDigit(f1) && char.IsAsciiDigit(f2))
        {
            long ms = ((m1 - '0') * 10 + (m2 - '0')) * 60_000 + ((s1 - '0') * 10 + (s2 - '0')) * 1_000
                + ((f1 - '0') * 10 + (f2 - '0')) * 10;
            shape = new LrcTimestampShape(new LrcTimestamp(ms * TimeSpan.TicksPerMillisecond),
                IsCanonical: true, HasSubMillisecondPrecision: false);
            return true;
        }

        int separator = s.IndexOfAny('.', ',');
        var clock = separator < 0 ? s : s[..separator];
        Span<Range> parts = stackalloc Range[5];
        int count = clock.Split(parts, ':');
        var segments = parts[..count];

        if (separator >= 0)
            return TryParseClock(clock, segments, s[separator], s[(separator + 1)..], out shape);

        if (count is 3 or 4)
        {
            if (count == 3 && clock[segments[0]].ContainsAnyExcept('0')
                && TryParseClock(clock, segments, null, default, out shape))
                return true;

            return TryParseClock(clock, segments[..^1], ':', clock[segments[^1]], out shape);
        }

        return TryParseClock(clock, segments, null, default, out shape);
    }

    private static bool TryParseClock(
        ReadOnlySpan<char> clock, ReadOnlySpan<Range> segments, char? separator,
        ReadOnlySpan<char> fraction, out LrcTimestampShape shape)
    {
        shape = default;
        if (segments.Length is not (2 or 3)) return false;

        bool hasHours = segments.Length == 3;
        long hours = 0;
        long milliseconds = 0;
        if (hasHours && !TryParseDigits(clock[segments[0]], MaxHours, out hours)) return false;
        if (!TryParseDigits(clock[segments[^2]], hasHours ? 59 : MaxHours * 60, out long minutes)) return false;
        if (!TryParseDigits(clock[segments[^1]], 59, out long seconds)) return false;
        if (separator.HasValue && !TryParseDigits(fraction, int.MaxValue, out milliseconds)) return false;

        for (int i = fraction.Length; i > 3; i--) milliseconds /= 10;
        for (int i = fraction.Length; i < 3; i++) milliseconds *= 10;

        long ticks = ((hours * 60 + minutes) * 60 + seconds) * TimeSpan.TicksPerSecond
            + milliseconds * TimeSpan.TicksPerMillisecond;
        bool isCanonical = !hasHours && separator == '.' && fraction.Length == 2;
        shape = new LrcTimestampShape(new LrcTimestamp(ticks), isCanonical, fraction.Length > 3);
        return true;
    }

    private static bool TryParseDigits(ReadOnlySpan<char> s, long max, out long value)
        => long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= max;

    private const int MaxFormattedLength = 32;

    /// <inheritdoc />
    public override string ToString() => ToString("G", CultureInfo.InvariantCulture);

    /// <summary>Format using a code: <c>"G"</c> (default, <c>mm:ss.xx</c>), <c>"F"</c> (<c>mm:ss.xxx</c>),
    /// <c>"S"</c> (<c>mm:ss</c>), <c>"B"</c> (<c>[mm:ss.xx]</c>), <c>"W"</c> (<c>&lt;mm:ss.xx&gt;</c>).</summary>
    /// <exception cref="FormatException"><paramref name="format"/> is not one of the codes above.</exception>
    public string ToString(string? format, IFormatProvider? formatProvider = null)
    {
        Span<char> buf = stackalloc char[MaxFormattedLength];
        TryFormat(buf, out int written, format.AsSpan(), formatProvider);
        return new string(buf[..written]);
    }

    /// <inheritdoc />
    /// <exception cref="FormatException"><paramref name="format"/> is not a supported code.</exception>
    public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
    {
        char code = format.IsEmpty ? 'G' : format[0];
        long totalSeconds = _ticks / TimeSpan.TicksPerSecond;
        long minutes = totalSeconds / 60;
        long seconds = totalSeconds % 60;
        long fracTicks = _ticks % TimeSpan.TicksPerSecond;
        long centis = fracTicks / (TimeSpan.TicksPerSecond / 100);
        long millis = fracTicks / TimeSpan.TicksPerMillisecond;
        var ic = CultureInfo.InvariantCulture;

        return code switch
        {
            'G' => destination.TryWrite(ic, $"{minutes:D2}:{seconds:D2}.{centis:D2}", out charsWritten),
            'F' => destination.TryWrite(ic, $"{minutes:D2}:{seconds:D2}.{millis:D3}", out charsWritten),
            'S' => destination.TryWrite(ic, $"{minutes:D2}:{seconds:D2}", out charsWritten),
            'B' => destination.TryWrite(ic, $"[{minutes:D2}:{seconds:D2}.{centis:D2}]", out charsWritten),
            'W' => destination.TryWrite(ic, $"<{minutes:D2}:{seconds:D2}.{centis:D2}>", out charsWritten),
            _ => throw new FormatException($"Format '{format.ToString()}' is not supported."),
        };
    }

    /// <inheritdoc />
    /// <exception cref="FormatException"><paramref name="format"/> is not a supported code.</exception>
    public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
    {
        Span<char> chars = stackalloc char[MaxFormattedLength];
        TryFormat(chars, out int charsWritten, format, provider);
        return Encoding.UTF8.TryGetBytes(chars[..charsWritten], utf8Destination, out bytesWritten);
    }
}
