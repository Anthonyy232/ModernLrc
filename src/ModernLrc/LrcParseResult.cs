using System.Collections.Immutable;
using ModernLrc.Diagnostics;

namespace ModernLrc;

/// <summary>The parsed document and the diagnostics retained during parsing.</summary>
/// <example>
/// <code>
/// var result = LrcParser.Parse(text);
/// if (result.HasErrors)
///     foreach (var d in result.Diagnostics)
///         if (d.Severity == LrcDiagnosticSeverity.Error)
///             Console.WriteLine($"{d.Code} at L{d.Line}:C{d.Column} — {d.Message}");
/// var doc = result.Document;
/// </code>
/// </example>
public sealed record LrcParseResult
{
    /// <summary>The document can omit invalid lines or end early after a strict-mode error.</summary>
    public required LrcDocument Document { get; init; }

    /// <summary>Diagnostics in emission order, limited by <see cref="LrcParseOptions.MaxDiagnostics"/>.</summary>
    public required ImmutableArray<LrcDiagnostic> Diagnostics { get; init; }

    /// <summary>True if any retained diagnostic has <see cref="LrcDiagnosticSeverity.Error"/> severity.</summary>
    public bool HasErrors => Diagnostics.Any(static d => d.Severity == LrcDiagnosticSeverity.Error);

    /// <summary>True if any retained diagnostic has <see cref="LrcDiagnosticSeverity.Warning"/> severity.</summary>
    public bool HasWarnings => Diagnostics.Any(static d => d.Severity == LrcDiagnosticSeverity.Warning);
}
