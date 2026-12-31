using System.Globalization;
using F = ModernLrc.Model.LrcMetadataField;

namespace ModernLrc.Model;

internal enum LrcMetadataField { Title, Artist, Album, Author, Lyricist, Length, CreatedBy, Offset, Tool, Version }

internal static class LrcMetadataFields
{
    private static readonly (string Key, F Field)[] CanonicalOrder =
    [
        ("ti", F.Title), ("ar", F.Artist), ("al", F.Album), ("au", F.Author), ("lr", F.Lyricist),
        ("length", F.Length), ("by", F.CreatedBy), ("offset", F.Offset), ("re", F.Tool), ("ve", F.Version),
    ];

    public static int Count => CanonicalOrder.Length;

    public static LrcMetadataField? FromKey(string key) => key switch
    {
        "ti" => LrcMetadataField.Title,
        "ar" => LrcMetadataField.Artist,
        "al" => LrcMetadataField.Album,
        "au" => LrcMetadataField.Author,
        "lr" => LrcMetadataField.Lyricist,
        "length" => LrcMetadataField.Length,
        "by" => LrcMetadataField.CreatedBy,
        "offset" => LrcMetadataField.Offset,
        "re" or "tool" => LrcMetadataField.Tool,
        "ve" => LrcMetadataField.Version,
        _ => null,
    };

    /// <summary>Parse a raw tag value into the property's type. Only length and offset can fail.</summary>
    public static bool TryParse(LrcMetadataField field, string value, out object? parsed)
    {
        switch (field)
        {
            case LrcMetadataField.Length:
                bool isLength = LrcTimestamp.TryParse(value, CultureInfo.InvariantCulture, out var length);
                parsed = length.ToTimeSpan();
                return isLength;
            case LrcMetadataField.Offset:
                bool isOffset = long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long ms)
                    && ms >= long.MinValue / TimeSpan.TicksPerMillisecond
                    && ms <= long.MaxValue / TimeSpan.TicksPerMillisecond;
                parsed = isOffset ? TimeSpan.FromMilliseconds(ms) : null;
                return isOffset;
            default:
                parsed = value;
                return true;
        }
    }

    /// <summary>Build metadata from one parsed value per field, indexed by <see cref="LrcMetadataField"/>.</summary>
    public static LrcMetadata Create(ReadOnlySpan<object?> fields, EquatableArray<LrcTag> rawTags) => new()
    {
        Title = (string?)fields[(int)LrcMetadataField.Title],
        Artist = (string?)fields[(int)LrcMetadataField.Artist],
        Album = (string?)fields[(int)LrcMetadataField.Album],
        Author = (string?)fields[(int)LrcMetadataField.Author],
        Lyricist = (string?)fields[(int)LrcMetadataField.Lyricist],
        Length = (TimeSpan?)fields[(int)LrcMetadataField.Length],
        CreatedBy = (string?)fields[(int)LrcMetadataField.CreatedBy],
        Offset = (TimeSpan?)fields[(int)LrcMetadataField.Offset] ?? TimeSpan.Zero,
        Tool = (string?)fields[(int)LrcMetadataField.Tool],
        Version = (string?)fields[(int)LrcMetadataField.Version],
        RawTags = rawTags,
    };

    /// <summary>The property value; for <see cref="LrcMetadataField.Offset"/> an unset value is <see cref="TimeSpan.Zero"/>.</summary>
    private static object? Get(LrcMetadata m, LrcMetadataField field) => field switch
    {
        LrcMetadataField.Title => m.Title,
        LrcMetadataField.Artist => m.Artist,
        LrcMetadataField.Album => m.Album,
        LrcMetadataField.Author => m.Author,
        LrcMetadataField.Lyricist => m.Lyricist,
        LrcMetadataField.Length => m.Length,
        LrcMetadataField.CreatedBy => m.CreatedBy,
        LrcMetadataField.Offset => m.Offset,
        LrcMetadataField.Tool => m.Tool,
        LrcMetadataField.Version => m.Version,
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    public static LrcMetadata With(LrcMetadata m, LrcMetadataField field, object? value) => field switch
    {
        LrcMetadataField.Title => m with { Title = (string?)value },
        LrcMetadataField.Artist => m with { Artist = (string?)value },
        LrcMetadataField.Album => m with { Album = (string?)value },
        LrcMetadataField.Author => m with { Author = (string?)value },
        LrcMetadataField.Lyricist => m with { Lyricist = (string?)value },
        LrcMetadataField.Length => m with { Length = (TimeSpan?)value },
        LrcMetadataField.CreatedBy => m with { CreatedBy = (string?)value },
        LrcMetadataField.Offset => m with { Offset = (TimeSpan?)value ?? TimeSpan.Zero },
        LrcMetadataField.Tool => m with { Tool = (string?)value },
        LrcMetadataField.Version => m with { Version = (string?)value },
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    /// <summary>The tag value to write, or null when the property is unset (a zero offset counts as unset).</summary>
    private static string? Format(LrcMetadata m, LrcMetadataField field) => Get(m, field) switch
    {
        TimeSpan length when field == LrcMetadataField.Length
            => string.Create(CultureInfo.InvariantCulture, $"{(long)length.TotalMinutes:D2}:{length.Seconds:D2}"),
        TimeSpan offset when offset != TimeSpan.Zero
            => string.Create(CultureInfo.InvariantCulture, $"{(long)offset.TotalMilliseconds:+0;-0}"),
        string text => text,
        _ => null,
    };

    /// <summary>The tags the writer emits, in order. Raw tags of a known key are kept verbatim
    /// (duplicates and source order included) only while they agree with the typed property;
    /// otherwise they are stale, and the typed value is written first in their place.
    /// Alphabetical ordering then sorts the whole sequence by key.</summary>
    public static ReadOnlySpan<LrcTag> WrittenTags(LrcMetadata m, LrcMetadataOrdering ordering)
    {
        Span<bool> rawAgrees = stackalloc bool[Count];
        for (int i = 0; i < rawAgrees.Length; i++)
            rawAgrees[i] = (F)i == F.Offset ? m.Offset == TimeSpan.Zero : Get(m, (F)i) is null;

        foreach (var tag in m.RawTags)
        {
            if (FromKey(tag.Key) is { } field && TryParse(field, tag.Value, out var parsed))
                rawAgrees[(int)field] = Equals(parsed, Get(m, field));
        }

        int disagreeing = rawAgrees.Count(false);
        var written = m.RawTags.AsSpan();
        if (disagreeing > 0)
        {
            var tags = new LrcTag[disagreeing + m.RawTags.Count];
            int count = 0;
            foreach (var (key, field) in CanonicalOrder)
            {
                if (!rawAgrees[(int)field] && Format(m, field) is { } value)
                    tags[count++] = new LrcTag(key, value);
            }

            foreach (var tag in m.RawTags)
            {
                if (FromKey(tag.Key) is not { } field || rawAgrees[(int)field])
                    tags[count++] = tag;
            }

            written = tags.AsSpan(0, count);
        }

        return ordering == LrcMetadataOrdering.Alphabetical
            ? written.ToArray().OrderBy(static t => t.Key, StringComparer.Ordinal).ToArray()
            : written;
    }
}
