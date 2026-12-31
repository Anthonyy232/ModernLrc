using System.Text;
using ModernLrc;

namespace ModernLrc.Tests.Unit.Writer;

public sealed class AsyncWriteTests
{
    [Fact]
    public async Task WriteAsync_TextRemainsValidWhileAnotherDocumentRenders()
    {
        var doc = new LrcDocumentBuilder().AddLine("00:01.00", "async").Build();
        using var writer = new DelayedWriter();
        var writing = LrcWriter.WriteAsync(doc, writer, cancellationToken: TestContext.Current.CancellationToken);

        var other = new LrcDocumentBuilder().AddLine("00:02.00", "other").Build();
        LrcWriter.Write(other).ShouldBe("[00:02.00]other\n");
        writer.Resume.SetResult();
        await writing;

        writer.ToString().ShouldBe("[00:01.00]async\n");
    }

    private sealed class DelayedWriter : StringWriter
    {
        public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async Task WriteAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default)
        {
            await Resume.Task.WaitAsync(cancellationToken);
            await base.WriteAsync(buffer, cancellationToken);
        }
    }

    [Fact]
    public async Task WriteAsync_Stream_Works()
    {
        var doc = new LrcDocumentBuilder().AddLine("00:01.00", "stream").Build();
        using var ms = new MemoryStream();
        await LrcWriter.WriteAsync(doc, ms, cancellationToken: TestContext.Current.CancellationToken);
        Encoding.UTF8.GetString(ms.ToArray()).ShouldBe("[00:01.00]stream\n");
    }

    [Fact]
    public async Task WriteFileAsync_Works()
    {
        var path = Path.Combine(Path.GetTempPath(), $"modernlrc-async-{Guid.NewGuid():N}.lrc");
        try
        {
            var doc = new LrcDocumentBuilder().AddLine("00:01.00", "file-async").Build();
            await LrcWriter.WriteFileAsync(doc, path, cancellationToken: TestContext.Current.CancellationToken);
            (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ShouldBe("[00:01.00]file-async\n");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
