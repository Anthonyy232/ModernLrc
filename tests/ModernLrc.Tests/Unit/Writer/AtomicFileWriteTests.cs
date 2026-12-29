using System.Text;
using ModernLrc;

namespace ModernLrc.Tests.Unit.Writer;

[CollectionDefinition(DisableParallelization = true)]
public sealed class WorkingDirectoryIsolation;

[Collection<WorkingDirectoryIsolation>]
public sealed class AtomicFileWriteTests : IDisposable
{
    private readonly string _dir = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), $"modernlrc-write-{Guid.NewGuid():N}")).FullName;

    private readonly LrcDocument _doc = new LrcDocumentBuilder().AddLine("00:01.00", "x").Build();

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void WriteFile_OverwritesExisting_AndLeavesNoTempFile()
    {
        var dest = Path.Combine(_dir, "song.lrc");
        File.WriteAllText(dest, "OLD");

        LrcWriter.WriteFile(_doc, dest);

        File.ReadAllText(dest).ShouldBe("[00:01.00]x\n");
        Directory.GetFiles(_dir).ShouldBe([dest]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RelativeDestinationIsFixedBeforeEncoding(bool useAsync)
    {
        var other = Directory.CreateDirectory(Path.Combine(_dir, "other")).FullName;
        var existing = Path.Combine(other, "song.lrc");
        File.WriteAllText(existing, "keep");
        var options = new LrcWriteOptions { Encoding = new ChangeDirectoryOnEncode(other) };

        var previous = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = _dir;
            if (useAsync)
                await LrcWriter.WriteFileAsync(_doc, "song.lrc", options, TestContext.Current.CancellationToken);
            else
                LrcWriter.WriteFile(_doc, "song.lrc", options);
        }
        finally
        {
            Environment.CurrentDirectory = previous;
        }

        File.ReadAllText(existing).ShouldBe("keep");
        File.ReadAllText(Path.Combine(_dir, "song.lrc")).ShouldBe("[00:01.00]x\n");
    }

    private sealed class ChangeDirectoryOnEncode(string path) : UTF8Encoding
    {
        public override int GetByteCount(ReadOnlySpan<char> chars)
        {
            Environment.CurrentDirectory = path;
            return base.GetByteCount(chars);
        }
    }

    [Fact]
    public void WriteFile_FailedMove_CleansUpTempFile()
    {
        var dest = Directory.CreateDirectory(Path.Combine(_dir, "destination")).FullName;

        var error = Record.Exception(() => LrcWriter.WriteFile(_doc, dest));

        (error is IOException or UnauthorizedAccessException).ShouldBeTrue();
        Directory.Exists(dest).ShouldBeTrue();
        Directory.GetFiles(_dir).ShouldBeEmpty();
    }

    [Fact]
    public async Task WriteFileAsync_FailedMove_CleansUpTempFile()
    {
        var dest = Directory.CreateDirectory(Path.Combine(_dir, "destination")).FullName;

        var error = await Record.ExceptionAsync(() =>
            LrcWriter.WriteFileAsync(_doc, dest, cancellationToken: TestContext.Current.CancellationToken).AsTask());

        (error is IOException or UnauthorizedAccessException).ShouldBeTrue();
        Directory.Exists(dest).ShouldBeTrue();
        Directory.GetFiles(_dir).ShouldBeEmpty();
    }

    [Fact]
    public void WriteFile_WhitespacePath_Throws()
    {
        Should.Throw<ArgumentException>(() => LrcWriter.WriteFile(_doc, "   "));
    }
}
