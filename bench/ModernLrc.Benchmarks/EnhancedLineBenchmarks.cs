using BenchmarkDotNet.Attributes;
using ModernLrc.Model;

namespace ModernLrc.Benchmarks;

[MemoryDiagnoser]
[BenchmarkCategory("Playback")]
public class EnhancedLineBenchmarks
{
    [Params(1, 8, 64)]
    public int WordCount { get; set; }

    private (LrcTimestamp Time, string Text)[] _words = [];
    private LrcLine _line = null!;

    [GlobalSetup]
    public void Setup()
    {
        _words = Enumerable.Range(0, WordCount)
            .Select(i => (LrcTimestamp.FromMilliseconds(i * 200), "word "))
            .ToArray();
        _line = BuildFromTuples().Lines[0];
    }

    [Benchmark]
    public LrcDocument BuildFromTuples() =>
        new LrcDocumentBuilder().AddEnhancedLine(LrcTimestamp.Zero, _words).Build();

    [Benchmark]
    public string GetText() => _line.GetText();
}
