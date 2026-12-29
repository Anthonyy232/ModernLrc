using System.Collections.Immutable;
using ModernLrc.Diagnostics;

namespace ModernLrc.Internal;

internal sealed class LrcDiagnosticEmitter
{
    private readonly List<LrcDiagnostic> _items = new();
    private readonly int _maxDiagnostics;

    public bool HasErrors { get; private set; }
    public LrcDiagnostic? StrictError { get; private set; }

    private bool IsStrict { get; }

    public bool StrictBail => StrictError is not null;
    private bool NeedsLimitWarning => _maxDiagnostics > 0 && _items.Count == _maxDiagnostics;
    public bool CanReportInfo => _items.Count < _maxDiagnostics || NeedsLimitWarning;

    public LrcDiagnosticEmitter(LrcParseOptions options)
    {
        _maxDiagnostics = options.MaxDiagnostics;
        IsStrict = options.Strictness == LrcStrictness.Strict;
    }

    public void Emit(LrcDiagnosticSeverity severity, string code, int line, int column, int length, string message)
    {
        if (severity == LrcDiagnosticSeverity.Error) HasErrors = true;
        bool atLimit = _items.Count >= _maxDiagnostics;
        bool firstError = IsStrict && severity == LrcDiagnosticSeverity.Error && StrictError is null;
        if (NeedsLimitWarning)
        {
            _items.Add(new LrcDiagnostic
            {
                Severity = LrcDiagnosticSeverity.Warning,
                Code = LrcDiagnosticIds.MaxDiagnosticsReached,
                Line = line,
                Column = column,
                Length = 0,
                Message = $"Diagnostic cap of {_maxDiagnostics} reached; remaining diagnostics suppressed.",
            });
        }

        if (atLimit && !firstError) return;

        var diagnostic = new LrcDiagnostic
        {
            Severity = severity,
            Code = code,
            Line = line,
            Column = column,
            Length = length,
            Message = message,
        };
        if (firstError) StrictError = diagnostic;
        if (!atLimit) _items.Add(diagnostic);
    }

    public ImmutableArray<LrcDiagnostic> ToImmutableArray() => _items.ToImmutableArray();
}
