using ModernLrc;
using ModernLrc.Diagnostics;
using ModernLrc.Model;

namespace ModernLrc.Tests.Unit.Parser;

public sealed class RecoveryTests
{
    [Fact]
    public void BracketContentTolerance_LRC0091_AfterTimestamp_PreservesBrackets()
    {
        var result = LrcParser.Parse("[00:01.00][scared]more");
        result.HasErrors.ShouldBeFalse();
        result.Diagnostics.ShouldContain(d => d.Code == LrcDiagnosticIds.BracketedContentTolerance);
        result.Document.Lines.Count.ShouldBe(1);
        var line = (LrcPlainLine)result.Document.Lines[0];
        line.Text.ShouldBe("[scared]more");
    }

    [Theory]
    [InlineData("\r")]
    [InlineData("\r\n")]
    [InlineData("\n")]
    public void DiagnosticsReportTheOriginalPositionAfterLineBreaks(string newline)
    {
        var result = LrcParser.Parse($"[ti:demo]{newline}[00:01.00]first{newline}[00:99.00]bad");
        var error = result.Diagnostics.Single(d => d.Severity == LrcDiagnosticSeverity.Error);
        (error.Line, error.Column).ShouldBe((3, 1));
    }

    [Fact]
    public void LinesReordered_LRC0060_EmittedWhenSortReorders()
    {
        var result = LrcParser.Parse("[00:02.00]b\n[00:01.00]a");
        result.Diagnostics.ShouldContain(d => d.Code == LrcDiagnosticIds.LinesReordered);
    }

    [Fact]
    public void LinesReordered_LRC0060_NotEmittedWhenAlreadySorted()
    {
        var result = LrcParser.Parse("[00:01.00]a\n[00:02.00]b");
        result.Diagnostics.ShouldNotContain(d => d.Code == LrcDiagnosticIds.LinesReordered);
    }

    [Fact]
    public void ConflictingMetadata_LRC0020_EmittedOnDifferingValues()
    {
        var result = LrcParser.Parse("[ti:First]\n[ti:Second]\n[00:01.00]x");
        result.Diagnostics.ShouldContain(d =>
            d.Code == LrcDiagnosticIds.ConflictingMetadata && d.Severity == LrcDiagnosticSeverity.Warning);
        result.Document.Metadata.Title.ShouldBe("Second");
    }

    [Fact]
    public void DuplicateMetadata_LRC0021_EmittedOnIdenticalValues()
    {
        var result = LrcParser.Parse("[ti:Same]\n[ti:Same]\n[00:01.00]x");
        result.Diagnostics.ShouldContain(d =>
            d.Code == LrcDiagnosticIds.DuplicateMetadata && d.Severity == LrcDiagnosticSeverity.Info);
    }

    [Fact]
    public void CrOnlyLineEndings_AreSplitCorrectly()
    {
        var src = "[00:01.00]a\r[00:02.00]b\r[00:03.00]c";
        var result = LrcParser.Parse(src);
        result.HasErrors.ShouldBeFalse();
        result.Document.Lines.Count.ShouldBe(3);
        ((LrcPlainLine)result.Document.Lines[0]).Text.ShouldBe("a");
        ((LrcPlainLine)result.Document.Lines[1]).Text.ShouldBe("b");
        ((LrcPlainLine)result.Document.Lines[2]).Text.ShouldBe("c");
    }

    [Fact]
    public void DigitPrefixedMalformedTimestamp_EmitsLRC0002_NotLRC0004()
    {
        var result = LrcParser.Parse("[00:99.00]should-not-be-lost\n[00:01.00]ok");
        result.Diagnostics.ShouldContain(d => d.Code == LrcDiagnosticIds.InvalidTimestamp);
        result.Diagnostics.ShouldNotContain(d => d.Code == LrcDiagnosticIds.UnknownIdTag);
    }

    [Fact]
    public void EnhancedParseFailure_DemotesToPlainLine_PreservesText()
    {
        var result = LrcParser.Parse("[00:01.00]a < b > c");
        result.Document.Lines.Count.ShouldBe(1);
        var line = result.Document.Lines[0];
        line.ShouldBeOfType<LrcPlainLine>();
        ((LrcPlainLine)line).Text.ShouldBe("a < b > c");
    }

    [Fact]
    public void InvalidLeadingTags_PreservePrefixAndLaterTiming()
    {
        var result = LrcParser.Parse("[00:01.00]Hi <bad>my <x>dear <00:02.00>friend");

        var line = result.Document.Lines.Single().ShouldBeOfType<LrcEnhancedLine>();
        line.Words.Count.ShouldBe(2);
        line.Words[0].ShouldBe(new LrcWord(LrcTimestamp.FromMilliseconds(1_000), "Hi my dear "));
        line.Words[1].ShouldBe(new LrcWord(LrcTimestamp.FromMilliseconds(2_000), "friend"));
        result.Diagnostics.Select(d => (d.Code, d.Column, d.Length)).ShouldBe(
            [(LrcDiagnosticIds.InvalidEnhancedTimestamp, 14, 5), (LrcDiagnosticIds.InvalidEnhancedTimestamp, 22, 3)]);
    }

    [Theory]
    [InlineData("Hi ")]
    [InlineData("")]
    public void InvalidFirstTag_ResumesAtNextWord(string prefix)
    {
        var result = LrcParser.Parse($"[00:01.00]<bad>{prefix}<00:02.00>there");

        var line = result.Document.Lines.Single().ShouldBeOfType<LrcEnhancedLine>();
        line.GetText().ShouldBe(prefix + "there");
        line.Words.Count.ShouldBe(prefix.Length == 0 ? 1 : 2);
        line.Words[^1].Timestamp.TotalMilliseconds.ShouldBe(2_000);
        result.Diagnostics.Single().Code.ShouldBe(LrcDiagnosticIds.InvalidEnhancedTimestamp);
    }

    [Fact]
    public void UnclosedMarkerAfterInvalidTag_DropsOnlyThatLine()
    {
        var result = LrcParser.Parse("[00:01.00]a <bad> gap <unfinished\r\n[00:02.00]ok");

        result.Document.Lines.Single().GetText().ShouldBe("ok");
        result.Diagnostics.Select(d => (d.Code, d.Line, d.Column)).ShouldBe(
            [(LrcDiagnosticIds.InvalidEnhancedTimestamp, 1, 13), (LrcDiagnosticIds.UnclosedEnhancedTimestamp, 1, 23)]);
    }

    [Fact]
    public void EnhancedParseFailure_AfterValidWord_PreservesTrailingText()
    {
        var result = LrcParser.Parse("[00:01.00]<00:01.00>ok <bad>lost");

        result.Diagnostics.ShouldContain(d => d.Code == LrcDiagnosticIds.InvalidEnhancedTimestamp);
        result.Diagnostics.ShouldNotContain(d => d.Code == LrcDiagnosticIds.DroppedUntimedText);
        result.Document.Lines.Count.ShouldBe(1);

        var line = result.Document.Lines[0].ShouldBeOfType<LrcEnhancedLine>();
        line.Words.Count.ShouldBe(1);
        line.Words[0].Text.ShouldBe("ok <bad>lost");
        line.GetText().ShouldBe("ok <bad>lost");
    }

    [Theory]
    [InlineData("en||")]
    [InlineData("eng||")]
    [InlineData("ENG||")]
    public void Id3LanguagePrefix_IsStripped_WithLRC0092(string prefix)
    {
        var result = LrcParser.Parse($"{prefix}[ti:Demo]\n[00:01.00]hello");
        result.HasErrors.ShouldBeFalse();
        result.Document.Metadata.Title.ShouldBe("Demo");
        ((LrcPlainLine)result.Document.Lines[0]).Text.ShouldBe("hello");
        result.Diagnostics.ShouldContain(d => d.Code == LrcDiagnosticIds.Id3LanguagePrefixStripped);
    }

    [Theory]
    [InlineData("e||[ti:Demo]")]
    [InlineData("[ti:Demo]\neng||more")]
    public void Id3LanguagePrefix_NotStripped_WhenNotTwoOrThreeLettersAtStart(string input)
    {
        var result = LrcParser.Parse(input);
        result.Diagnostics.ShouldNotContain(d => d.Code == LrcDiagnosticIds.Id3LanguagePrefixStripped);
    }
}
