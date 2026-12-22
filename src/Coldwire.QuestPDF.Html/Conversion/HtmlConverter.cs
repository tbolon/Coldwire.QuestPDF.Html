using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Coldwire.QuestPDF.Html.Model;

namespace Coldwire.QuestPDF.Html.Conversion;

/// <summary>
/// Frontière avec la bibliothèque HTML : convertit le DOM AngleSharp en modèle interne.
/// Aucun type AngleSharp ne sort de cette classe.
/// </summary>
internal sealed class HtmlConverter
{
    private static readonly HashSet<string> OmittedElements = new(StringComparer.Ordinal)
    {
        "script", "style", "template", "head", "title", "noscript", "object", "iframe",
    };

    private static readonly HashSet<string> BlockElements = new(StringComparer.Ordinal)
    {
        "address", "article", "aside", "blockquote", "body", "caption", "center", "dd", "details", "dir", "div", "dl",
        "dt", "fieldset", "figcaption", "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5", "h6", "header",
        "hgroup", "hr", "html", "li", "main", "menu", "nav", "ol", "pre", "section", "summary", "table", "tbody",
        "td", "tfoot", "th", "thead", "tr", "ul", "listing", "plaintext", "xmp",
    };

    private readonly HtmlParseOptions _options;
    private readonly DiagnosticCollector _diagnostics;
    private readonly List<ParagraphNode> _blocks = new();
    private readonly List<InlineStyle> _active = new();
    private readonly List<StyleNode> _open = new();
    private ParagraphNode? _current;
    private int _nodeCount;
    private bool _stopped;

    private HtmlConverter(HtmlParseOptions options)
    {
        _options = options;
        _diagnostics = new DiagnosticCollector(options);
    }

    public static HtmlDocumentModel Convert(string html, HtmlParseOptions options)
    {
        var converter = new HtmlConverter(options);
        converter.Run(html);
        converter.Flush();
        return new HtmlDocumentModel(converter._blocks, converter._diagnostics.Build());
    }

    private void Run(string html)
    {
        if (html.Length > _options.MaxInputLength)
        {
            html = html.Substring(0, Math.Max(0, _options.MaxInputLength));
            Limit(nameof(HtmlParseOptions.MaxInputLength), "The input is longer than the configured limit.", "The input is truncated.");
        }

        if (html.Length == 0) return;

        // Configuration par défaut : aucun chargeur de ressources, aucun script.
        var parser = new HtmlParser();
        var body = parser.ParseDocument("<html><body></body></html>").Body!;
        foreach (var node in parser.ParseFragment(html, body))
        {
            Walk(node, 1);
        }
    }

    private void Limit(string construction, string message, string action) =>
        _diagnostics.Add(HtmlDiagnosticSeverity.Error, HtmlDiagnosticCode.LimitExceeded, construction, message, action);

    private void Walk(INode node, int depth)
    {
        if (_stopped) return;

        if (node is IText text)
        {
            AddLeaf(new TextNode(text.Data));
            return;
        }

        if (node is not IElement element) return; // commentaires et autres : sans texte visible

        if (depth > _options.MaxDepth)
        {
            Limit(nameof(HtmlParseOptions.MaxDepth), "The element nesting exceeds the configured depth.", "Only the text of deeper elements is kept.");
            AddLeaf(new TextNode(ExtractVisibleText(element)));
            return;
        }

        string name = element.LocalName;
        if (element.Attributes.Length > 0 && IsSupported(name))
        {
            _diagnostics.Add(
                HtmlDiagnosticSeverity.Info, HtmlDiagnosticCode.UnsupportedAttribute, name,
                $"Attributes on '{name}' are not supported by the Strict profile.", "Attributes are ignored.");
        }

        switch (name)
        {
            case "p":
                Flush();
                WalkChildren(element, depth);
                Flush();
                break;
            case "br":
                AddLeaf(new BreakNode());
                break;
            case "strong":
                WalkStyled(element, InlineStyle.Bold, depth);
                break;
            case "em":
                WalkStyled(element, InlineStyle.Italic, depth);
                break;
            case "u":
                WalkStyled(element, InlineStyle.Underline, depth);
                break;
            case "img":
                _diagnostics.Add(
                    HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.ImageSkipped, name,
                    "Images are not rendered by the Strict profile.", "The image is omitted; its alternative text is kept.");
                string? alt = element.GetAttribute("alt");
                if (!string.IsNullOrWhiteSpace(alt)) AddLeaf(new TextNode(alt!));
                break;
            default:
                if (OmittedElements.Contains(name))
                {
                    _diagnostics.Add(
                        HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.OmittedContent, name,
                        $"The content of '{name}' is not visible text.", "The element and its content are omitted.");
                    break;
                }

                _diagnostics.Add(
                    HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.UnsupportedElement, name,
                    $"Element '{name}' is not supported by the Strict profile.", "The tag is ignored and its text is kept.");

                bool block = BlockElements.Contains(name);
                if (block) Flush();
                WalkChildren(element, depth);
                if (block) Flush();
                break;
        }
    }

    /// <summary>
    /// Extraction itérative du texte visible d'un sous-arbre trop profond : ignore les éléments omis
    /// (script, style, template…) et sépare les blocs par une espace.
    /// </summary>
    private static string ExtractVisibleText(IElement root)
    {
        var sb = new System.Text.StringBuilder();
        var stack = new Stack<object>();
        for (int i = root.ChildNodes.Length - 1; i >= 0; i--) stack.Push(root.ChildNodes[i]);

        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (node is IText text)
            {
                sb.Append(text.Data);
            }
            else if (node is IElement el)
            {
                string name = el.LocalName;
                if (OmittedElements.Contains(name)) continue;
                bool separate = name == "br" || BlockElements.Contains(name);
                if (separate) sb.Append(' ');
                if (name == "img")
                {
                    string? alt = el.GetAttribute("alt");
                    if (!string.IsNullOrWhiteSpace(alt)) sb.Append(alt);
                }

                if (separate) stack.Push(" ");
                for (int i = el.ChildNodes.Length - 1; i >= 0; i--) stack.Push(el.ChildNodes[i]);
            }
            else if (node is string)
            {
                sb.Append(' ');
            }
        }

        return sb.ToString();
    }

    private static bool IsSupported(string name) => name is "p" or "br" or "strong" or "em" or "u";

    private void WalkChildren(IElement element, int depth)
    {
        foreach (var child in element.ChildNodes) Walk(child, depth + 1);
    }

    private void WalkStyled(IElement element, InlineStyle style, int depth)
    {
        _active.Add(style);
        WalkChildren(element, depth);
        _active.RemoveAt(_active.Count - 1);
        if (_open.Count > _active.Count) _open.RemoveRange(_active.Count, _open.Count - _active.Count);
    }

    /// <summary>Ajoute une feuille dans le paragraphe courant (créé si besoin) avec les styles actifs recréés.</summary>
    private void AddLeaf(InlineNode leaf)
    {
        if (leaf is TextNode { Text.Length: 0 }) return;
        if (!Count()) return;

        _current ??= new ParagraphNode();
        while (_open.Count < _active.Count)
        {
            if (!Count()) return;
            var style = new StyleNode(_active[_open.Count]);
            (_open.Count == 0 ? _current.Children : _open[_open.Count - 1].Children).Add(style);
            _open.Add(style);
        }

        (_open.Count == 0 ? _current.Children : _open[_open.Count - 1].Children).Add(leaf);
    }

    private bool Count()
    {
        if (++_nodeCount <= _options.MaxNodes) return true;
        if (!_stopped)
        {
            _stopped = true;
            Limit(nameof(HtmlParseOptions.MaxNodes), "The number of nodes exceeds the configured limit.", "The remaining content is dropped.");
        }

        return false;
    }

    /// <summary>Termine le paragraphe courant : les styles actifs seront recréés dans le suivant.</summary>
    private void Flush()
    {
        _open.Clear();
        var paragraph = _current;
        _current = null;
        if (paragraph != null && WhitespaceCollapser.Normalize(paragraph)) _blocks.Add(paragraph);
    }
}
