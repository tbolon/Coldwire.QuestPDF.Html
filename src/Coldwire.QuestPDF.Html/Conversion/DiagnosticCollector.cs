namespace Coldwire.QuestPDF.Html.Conversion;

/// <summary>Collecte et regroupe les diagnostics, ordre de première occurrence.</summary>
internal sealed class DiagnosticCollector
{
    private readonly HtmlParseOptions _options;
    private readonly Dictionary<string, HtmlDiagnostic> _index = new();
    private readonly List<HtmlDiagnostic> _list = new();
    private bool _overflow;

    public DiagnosticCollector(HtmlParseOptions options) => _options = options;

    public void Add(
        HtmlDiagnosticSeverity severity,
        HtmlDiagnosticCode code,
        string construction,
        string message,
        string action)
    {
        if (severity < _options.MinimumDiagnosticSeverity) return;

        string key = (int)code + "|" + construction;
        if (_index.TryGetValue(key, out var existing))
        {
            existing.Count++;
            return;
        }

        if (_list.Count >= _options.MaxDiagnostics)
        {
            _overflow = true;
            return;
        }

        var diagnostic = new HtmlDiagnostic(severity, code, construction, message, action);
        _index.Add(key, diagnostic);
        _list.Add(diagnostic);
    }

    public IReadOnlyList<HtmlDiagnostic> Build()
    {
        if (_overflow)
        {
            _list.Add(new HtmlDiagnostic(
                HtmlDiagnosticSeverity.Error,
                HtmlDiagnosticCode.LimitExceeded,
                nameof(HtmlParseOptions.MaxDiagnostics),
                "The number of distinct diagnostics exceeds the configured limit.",
                "Further diagnostics are dropped."));
        }

        if (_options.OnDiagnostic != null)
        {
            foreach (var diagnostic in _list) _options.OnDiagnostic(diagnostic);
        }

        return _list.AsReadOnly();
    }
}
