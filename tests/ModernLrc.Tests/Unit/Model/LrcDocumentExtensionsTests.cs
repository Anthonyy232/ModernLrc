using ModernLrc;
using ModernLrc.Model;

namespace ModernLrc.Tests.Unit.Model;

public sealed class LrcDocumentExtensionsTests
{
    private static LrcDocument BuildDoc(TimeSpan offset, params (long ms, string text)[] lines)
    {
        var arr = new LrcLine[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            arr[i] = new LrcPlainLine
            {
                Timestamp = LrcTimestamp.FromMilliseconds(lines[i].ms),
                Text = lines[i].text,
            };
        }
        return new LrcDocument
        {
            Metadata = new LrcMetadata { Offset = offset },
            Lines = System.Collections.Immutable.ImmutableArray.Create(arr),
        };
    }

    [Fact]
    public void GetEffectiveTime_PositiveOffset_CanProduceNegativeTimeSpan()
    {
        var doc = BuildDoc(TimeSpan.FromMilliseconds(500));
        var t = LrcTimestamp.FromMilliseconds(200);
        doc.GetEffectiveTime(t).TotalMilliseconds.ShouldBe(-300);
    }

    [Fact]
    public void FindLineAt_UnrepresentableDelay_NeverMatches()
    {
        var doc = LrcParser.Parse("[offset:-922337203685477]\n[00:01.00]late").Document;
        doc.FindLineAt(TimeSpan.Zero).ShouldBeNull();
        doc.FindLineAt(TimeSpan.MaxValue).ShouldBeNull();
        Should.Throw<OverflowException>(() => doc.GetEffectiveTime(doc.Lines[0].Timestamp));
    }

    [Fact]
    public void DelayedLines_OnlyReachableLineMatchesAtUpperLimit()
    {
        var doc = LrcParser.Parse("[offset:-922337203685477]\n[00:00.00]first\n[00:00.01]late").Document;
        var end = TimeSpan.MaxValue;
        doc.LinesInRange(end - TimeSpan.FromMilliseconds(1), end).Single().GetText().ShouldBe("first");
        doc.FindLineAt(end).ShouldBe(doc.Lines[0]);
    }

    [Fact]
    public void PositiveOffset_IncludesLastRawTickAndAllowsNegativePositions()
    {
        var doc = new LrcDocument
        {
            Metadata = new LrcMetadata { Offset = TimeSpan.FromTicks(1) },
            Lines =
            [
                new LrcPlainLine { Timestamp = LrcTimestamp.Zero, Text = "first" },
                new LrcPlainLine { Timestamp = LrcTimestamp.FromTicks(long.MaxValue), Text = "last" },
            ],
        };
        doc.FindLineAt(TimeSpan.FromTicks(-1)).ShouldBe(doc.Lines[0]);
        doc.FindLineAt(TimeSpan.MaxValue).ShouldBe(doc.Lines[1]);
        doc.LinesInRange(TimeSpan.MinValue, TimeSpan.Zero).Single().ShouldBe(doc.Lines[0]);
        doc.LinesInRange(TimeSpan.Zero, TimeSpan.MaxValue).Single().ShouldBe(doc.Lines[1]);
    }

    [Fact]
    public void FindLineAt_EmptyDoc_ReturnsNull()
    {
        LrcDocument.Empty.FindLineAt(TimeSpan.FromSeconds(10)).ShouldBeNull();
    }

    [Fact]
    public void FindLineAt_BeforeFirst_ReturnsNull()
    {
        var doc = BuildDoc(TimeSpan.Zero, (1_000, "a"), (2_000, "b"));
        doc.FindLineAt(TimeSpan.FromMilliseconds(500)).ShouldBeNull();
    }

    [Fact]
    public void FindLineAt_AtFirstTimestamp_ReturnsFirstLine()
    {
        var doc = BuildDoc(TimeSpan.Zero, (1_000, "a"), (2_000, "b"));
        var line = doc.FindLineAt(TimeSpan.FromMilliseconds(1_000));
        ((LrcPlainLine)line!).Text.ShouldBe("a");
    }

    [Fact]
    public void FindLineAt_BetweenLines_ReturnsPriorLine()
    {
        var doc = BuildDoc(TimeSpan.Zero, (1_000, "a"), (2_000, "b"), (3_000, "c"));
        var line = doc.FindLineAt(TimeSpan.FromMilliseconds(2_500));
        ((LrcPlainLine)line!).Text.ShouldBe("b");
    }

    [Fact]
    public void FindLineAt_PastEnd_ReturnsLastLine()
    {
        var doc = BuildDoc(TimeSpan.Zero, (1_000, "a"), (2_000, "b"));
        var line = doc.FindLineAt(TimeSpan.FromMilliseconds(99_999));
        ((LrcPlainLine)line!).Text.ShouldBe("b");
    }

    [Fact]
    public void FindLineAt_HonoursOffset()
    {
        var doc = BuildDoc(TimeSpan.FromMilliseconds(500), (1_000, "a"), (2_000, "b"));
        var line = doc.FindLineAt(TimeSpan.FromMilliseconds(500));
        ((LrcPlainLine)line!).Text.ShouldBe("a");
    }

    [Fact]
    public void LinesInRange_HalfOpen_ExcludesEnd()
    {
        var doc = BuildDoc(TimeSpan.Zero, (1_000, "a"), (2_000, "b"), (3_000, "c"));
        var range = doc.LinesInRange(
            TimeSpan.FromMilliseconds(1_000),
            TimeSpan.FromMilliseconds(3_000)).ToList();
        range.Count.ShouldBe(2);
        ((LrcPlainLine)range[0]).Text.ShouldBe("a");
        ((LrcPlainLine)range[1]).Text.ShouldBe("b");
    }

    [Fact]
    public void LinesInRange_PreservesDocumentOrder_OnTies()
    {
        var t = LrcTimestamp.FromMilliseconds(1_000);
        var doc = new LrcDocument
        {
            Lines =
            [
                new LrcPlainLine { Timestamp = t, Text = "first" },
                new LrcPlainLine { Timestamp = t, Text = "second" },
            ],
        };
        var range = doc.LinesInRange(TimeSpan.Zero, TimeSpan.FromSeconds(2)).ToList();
        ((LrcPlainLine)range[0]).Text.ShouldBe("first");
        ((LrcPlainLine)range[1]).Text.ShouldBe("second");
    }

    [Fact]
    public void GetText_SingleDefaultWord_ReturnsEmptyText()
    {
        var line = new LrcEnhancedLine { Timestamp = LrcTimestamp.Zero, Words = [default] };
        line.GetText().ShouldBe(string.Empty);
    }

    [Fact]
    public void GetText_EnhancedLine_ConcatsWords()
    {
        var t = LrcTimestamp.Zero;
        LrcLine line = new LrcEnhancedLine
        {
            Timestamp = t,
            Words = [new(t, "hello "), default, new(t, "world")],
        };
        line.GetText().ShouldBe("hello world");
    }
}
