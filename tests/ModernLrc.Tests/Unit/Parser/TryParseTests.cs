using ModernLrc;

namespace ModernLrc.Tests.Unit.Parser;

public sealed class TryParseTests
{
    [Fact]
    public void TryParse_ValidString_ReturnsTrue()
    {
        var ok = LrcParser.TryParse("[00:01.00]hi", out var doc);
        ok.ShouldBeTrue();
        doc.ShouldNotBeNull();
        doc!.Lines.Count.ShouldBe(1);
    }

    [Fact]
    public void TryParse_ErrorsAfterTheDiagnosticCapStillFailValidation()
    {
        var lines = string.Concat(Enumerable.Repeat("[00:01.123]line\n", LrcParseOptions.Default.MaxDiagnostics + 1));
        LrcParser.TryParse(lines, out _).ShouldBeTrue();

        var invalid = lines + "[00:72.00]bad";
        LrcParser.TryParse(invalid, out _).ShouldBeFalse();
        var ok = LrcParser.TryParse(invalid.AsSpan(), out var doc, out var diagnostics);

        ok.ShouldBeFalse();
        doc.ShouldBeNull();
        diagnostics[^1].Code.ShouldBe("LRC0099");
        diagnostics[^1].Line.ShouldBe(LrcParseOptions.Default.MaxDiagnostics + 1);
    }

    [Fact]
    public void TryParse_ErrorContent_ReturnsFalse()
    {
        var ok = LrcParser.TryParse("[bad]junk", out var doc);
        ok.ShouldBeFalse();
        doc.ShouldBeNull();
    }

    [Fact]
    public void TryParse_WithDiagnostics_ProvidesDetail()
    {
        var ok = LrcParser.TryParse(
            "[bad]junk".AsSpan(), out var doc, out var diagnostics);
        ok.ShouldBeFalse();
        diagnostics.ShouldContain(d => d.Code == "LRC0003");
    }
}
