using BenchmarkDotNet.Attributes;
using ModernLrc;

namespace ModernLrc.Benchmarks;

[MemoryDiagnoser]
[BenchmarkCategory("Recovery")]
public class RecoveryBenchmarks
{
    private const int LineCount = 1000;
    private const int BadLineEveryNth = 2;

    private string _clean = string.Empty;
    private string _milliseconds = string.Empty;
    private string _errorRich = string.Empty;
    private LrcParseOptions _strict = LrcParseOptions.Default;
    private LrcParseOptions _highCap = LrcParseOptions.Default;

    [GlobalSetup]
    public void Setup()
    {
        _clean = Sources.BuildText(LineCount, DocumentShape.Simple);
        _milliseconds = LrcWriter.Write(Sources.BuildDocument(LineCount, DocumentShape.Simple),
            new LrcWriteOptions { TimestampPrecision = LrcTimestampPrecision.Milliseconds });
        _errorRich = Sources.BuildErrorRichText(LineCount, BadLineEveryNth);
        _strict = LrcParseOptions.Default with { Strictness = LrcStrictness.Strict };
        _highCap = LrcParseOptions.Default with { MaxDiagnostics = 4096 };
        if (LrcParser.Parse(_errorRich).Diagnostics.LastOrDefault()?.Code != Diagnostics.LrcDiagnosticIds.MaxDiagnosticsReached)
            throw new InvalidOperationException("The recovery corpus must exceed the default diagnostic limit.");
    }

    [Benchmark(Baseline = true)]
    public LrcParseResult Tolerant_Clean() => LrcParser.Parse(_clean);

    [Benchmark]
    public LrcParseResult Tolerant_ErrorRich() => LrcParser.Parse(_errorRich);

    [Benchmark]
    public LrcParseResult Tolerant_ErrorRich_HighDiagCap() => LrcParser.Parse(_errorRich, _highCap);

    [Benchmark]
    public bool TryParse_Milliseconds() => LrcParser.TryParse(_milliseconds, out _);

    [Benchmark]
    public bool TryParse_MillisecondsWithDiagnostics() => LrcParser.TryParse(_milliseconds.AsSpan(), out _, out _);

    [Benchmark]
    public bool Strict_ErrorRich_FirstErrorThrows()
    {
        try { LrcParser.Parse(_errorRich, _strict); return false; }
        catch (LrcParseException) { return true; }
    }
}
