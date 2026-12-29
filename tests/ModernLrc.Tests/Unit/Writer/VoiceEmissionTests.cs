using ModernLrc;
using ModernLrc.Model;

namespace ModernLrc.Tests.Unit.Writer;

public sealed class VoiceEmissionTests
{
    [Theory]
    [InlineData("F: dialogue")]
    [InlineData(" \tD: together")]
    [InlineData("[00:04.00] cue")]
    [InlineData("[] cue")]
    [InlineData("[unfinished")]
    public void RepeatedVoice_PreservesLiteralPrefixesAndFollowingVoice(string text)
    {
        var original = LrcParser.Parse($"[00:01.00]M: start\n[00:02.00]M: {text}\n[00:03.00]finish").Document;

        var reparsed = LrcParser.Parse(LrcWriter.Write(original)).Document;

        reparsed.Lines.ShouldBe(original.Lines);
    }

    [Theory]
    [InlineData("[Chorus]")]
    [InlineData("F:without-space")]
    [InlineData(" [00:04.00] cue")]
    [InlineData("<00:02.00>F: dialogue")]
    public void RepeatedVoice_OmitsMarkerWhenPrefixIsSafe(string body)
    {
        var doc = LrcParser.Parse($"[00:01.00]M: start\n[00:02.00]M: {body}").Document;
        LrcWriter.Write(doc).ShouldBe($"[00:01.00]M: start\n[00:02.00]{body}\n");
    }

    [Fact]
    public void VoiceMarkerOnChangeOnly_FemaleThenFemale_OnlyOnce()
    {
        var doc = new LrcDocumentBuilder()
            .AddLine("00:01.00", "a", LrcVoice.Female)
            .AddLine("00:02.00", "b", LrcVoice.Female)
            .Build();
        var output = LrcWriter.Write(doc);
        output.ShouldBe("[00:01.00]F: a\n[00:02.00]b\n");
    }

    [Fact]
    public void VoiceMarkerOnChangeOnlyFalse_AlwaysEmitsMarker()
    {
        var doc = new LrcDocumentBuilder()
            .AddLine("00:01.00", "a", LrcVoice.Female)
            .AddLine("00:02.00", "b", LrcVoice.Female)
            .Build();
        var options = new LrcWriteOptions { VoiceMarkerOnChangeOnly = false };
        LrcWriter.Write(doc, options).ShouldBe("[00:01.00]F: a\n[00:02.00]F: b\n");
    }

    [Fact]
    public void EmitVoiceMarkersFalse_NoMarkers()
    {
        var doc = new LrcDocumentBuilder()
            .AddLine("00:01.00", "x", LrcVoice.Female)
            .AddLine("00:02.00", "M: dialogue", LrcVoice.Female)
            .Build();
        var options = new LrcWriteOptions { EmitVoiceMarkers = false };
        LrcWriter.Write(doc, options).ShouldBe("[00:01.00]x\n[00:02.00]M: dialogue\n");
    }

    [Fact]
    public void VoiceTransition_MaleToFemale_EmitsBothMarkers()
    {
        var doc = new LrcDocumentBuilder()
            .AddLine("00:01.00", "his", LrcVoice.Male)
            .AddLine("00:02.00", "hers", LrcVoice.Female)
            .Build();
        LrcWriter.Write(doc).ShouldBe("[00:01.00]M: his\n[00:02.00]F: hers\n");
    }

    [Fact]
    public void DefaultAfterNonDefault_EmitsNoMarker_TrackerNotUpdated()
    {
        var doc = new LrcDocumentBuilder()
            .AddLine("00:01.00", "her line", LrcVoice.Female)
            .AddLine("00:02.00", "no voice")
            .Build();
        var output = LrcWriter.Write(doc);
        output.ShouldBe("[00:01.00]F: her line\n[00:02.00]no voice\n");
    }
}
