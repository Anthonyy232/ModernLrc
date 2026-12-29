using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text;
using ModernLrc.Diagnostics;
using ModernLrc.Model;

namespace ModernLrc.Internal;

internal ref partial struct LrcScanner
{
    private void ScanEnhancedWords(List<LrcTimestamp> lineStamps, int firstMarker)
    {
        int start = _cursor.Position;
        int line = _cursor.Line;
        int column = _cursor.Column;
        var content = _cursor.Slice(_cursor.IndexOfLineEnd() - start);

        var words = _wordScratch ??= new(4);
        words.Clear();

        int i = firstMarker;
        var prefix = content[..i];
        StringBuilder? recoveredPrefix = null;

        while (i < content.Length)
        {
            int close = content[i..].IndexOf('>');
            if (close < 0)
            {
                EmitUnclosedAndSkipLine(LrcDiagnosticIds.UnclosedEnhancedTimestamp, '<', line, column + i);
                return;
            }

            var inside = content.Slice(i + 1, close - 1);
            int afterTag = i + close + 1;
            if (inside.IsEmpty || !LrcTimestamp.TryParseWithShape(inside, out var shape))
            {
                _diag.Emit(LrcDiagnosticSeverity.Error, LrcDiagnosticIds.InvalidEnhancedTimestamp,
                    line, column + i, close + 1, string.Concat("Invalid enhanced timestamp '<", inside, ">'."));
                if (_diag.StrictBail) return;

                if (words.Count > 0)
                {
                    words[^1] = words[^1] with { Text = string.Concat(words[^1].Text, content[i..]) };
                    break;
                }
                i = afterTag;
                int gap = content[i..].IndexOf('<');
                if (gap < 0) break;
                if (gap > 0)
                {
                    recoveredPrefix ??= new StringBuilder().Append(prefix);
                    recoveredPrefix.Append(content.Slice(i, gap));
                    i += gap;
                }
                continue;
            }

            if (shape.HasSubMillisecondPrecision && _diag.CanReportInfo)
            {
                _diag.Emit(LrcDiagnosticSeverity.Info, LrcDiagnosticIds.TruncatedPrecision,
                    line, column + i, close + 1, string.Concat("Sub-millisecond precision in '<", inside, ">' was truncated."));
            }

            if (words.Count == 0 && (recoveredPrefix is not null || !prefix.IsEmpty))
                words.Add(new LrcWord(lineStamps[0], recoveredPrefix?.ToString() ?? prefix.ToString()));

            int next = content[afterTag..].IndexOf('<');
            next = next < 0 ? content.Length : afterTag + next;
            words.Add(new LrcWord(shape.Value, content[afterTag..next].ToString()));
            i = next;
        }

        if (words.Count > 0)
        {
            var shared = ImmutableArray.Create(CollectionsMarshal.AsSpan(words));
            foreach (var ts in CollectionsMarshal.AsSpan(lineStamps))
                _lines.Add(new LrcEnhancedLine { Timestamp = ts, Words = shared, EffectiveVoice = _currentVoice });
        }
        else
        {
            _diag.Emit(LrcDiagnosticSeverity.Info, LrcDiagnosticIds.EmptyEnhancedWord,
                line, column + i, 0, "Enhanced line had no parseable words.");
            EmitPlainFanOut(content.ToString(), lineStamps);
        }

        _cursor.Position = start + content.Length;
        _cursor.ConsumeLineTerminator();
    }

    private void EmitPlainFanOut(string text, List<LrcTimestamp> stamps)
    {
        foreach (var ts in CollectionsMarshal.AsSpan(stamps))
            _lines.Add(new LrcPlainLine { Timestamp = ts, Text = text, EffectiveVoice = _currentVoice });
    }
}
