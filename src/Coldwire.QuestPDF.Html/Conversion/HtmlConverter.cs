using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Coldwire.QuestPDF.Html.Model;

namespace Coldwire.QuestPDF.Html.Conversion;

/// <summary>
/// Frontière avec la bibliothèque HTML : convertit le DOM AngleSharp en modèle interne.
/// Aucun type AngleSharp ne sort de cette classe.
/// </summary>
internal sealed partial class HtmlConverter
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
    private readonly List<BlockNode> _blocks = new();
    private readonly List<Func<WrapperNode>> _active = new();
    private readonly List<WrapperNode> _open = new();
    private List<BlockNode> _target;
    private ListBuilder? _listBuilder;
    private int _listLevel;
    private ParagraphNode? _current;
    private readonly bool _legacy;
    private readonly StyleInterpreter _styles;
    private readonly LegacyNormalizer _normalizer;
    private TextAlign? _align;
    private bool _tight;
    private bool _preserve;
    private float _insetUsed;
    private int _nodeCount;
    private bool _stopped;

    private HtmlConverter(HtmlParseOptions options)
    {
        _options = options;
        _diagnostics = new DiagnosticCollector(options);
        _legacy = options.Profile == HtmlProfile.LegacyIE;
        var fonts = new FontCatalog();
        _styles = new StyleInterpreter(_diagnostics, fonts);
        _normalizer = new LegacyNormalizer(_diagnostics, _styles, fonts);
        _target = _blocks;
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

        if (TooDeep(element, depth)) return;

        string name = element.LocalName;
        ReportUnreadAttributes(element, name);

        if (_legacy && WalkLegacy(element, name, depth)) return;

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
                WalkWrapped(element, () => new StyleNode(InlineStyle.Bold), depth);
                break;
            case "em":
                WalkWrapped(element, () => new StyleNode(InlineStyle.Italic), depth);
                break;
            case "u":
                WalkWrapped(element, () => new StyleNode(InlineStyle.Underline), depth);
                break;
            case "ul":
            case "ol":
                WalkList(element, name == "ol", depth);
                break;
            case "li" when _listBuilder != null:
                WalkItem(element, depth);
                break;
            case "a":
                string? url = ValidateLink(element.GetAttribute("href"));
                if (url == null) WalkChildren(element, depth);
                else WalkWrapped(element, () => new LinkNode(url), depth);
                break;
            case "span":
                string? color = ParseSpanColor(element.GetAttribute("style"));
                if (color == null) WalkChildren(element, depth);
                else WalkWrapped(element, () => new ColorNode(color), depth);
                break;
            case "img":
                _diagnostics.Add(
                    HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.ImageSkipped, name,
                    $"Images are not rendered by the {ProfileName} profile.", "The image is omitted; its alternative text is kept.");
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
                    $"Element '{name}' is not supported by the {ProfileName} profile.", "The tag is ignored and its text is kept.");

                bool block = BlockElements.Contains(name);
                if (block) Flush();
                WalkChildren(element, depth);
                if (block) Flush();
                break;
        }
    }

    /// <summary>Au-delà de <c>MaxDepth</c> : diagnostic, et seul le texte visible du sous-arbre est conservé.</summary>
    private bool TooDeep(IElement element, int depth)
    {
        if (depth <= _options.MaxDepth) return false;

        Limit(nameof(HtmlParseOptions.MaxDepth), "The element nesting exceeds the configured depth.", "Only the text of deeper elements is kept.");
        AddLeaf(new TextNode(ExtractVisibleText(element)));
        return true;
    }

    private void ReportUnreadAttributes(IElement element, string name)
    {
        if (element.Attributes.Length > 0
            && (IsSupported(name) || (_legacy && LegacyNormalizer.Handles(name)))
            && (_legacy ? HasUnsupportedLegacyAttribute(element, name) : HasUnsupportedAttribute(element, name)))
        {
            _diagnostics.Add(
                HtmlDiagnosticSeverity.Info, HtmlDiagnosticCode.UnsupportedAttribute, name,
                $"Some attributes on '{name}' are not supported by the {ProfileName} profile.", "Attributes are ignored.");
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

    private static bool IsSupported(string name) =>
        name is "p" or "br" or "strong" or "em" or "u" or "ul" or "ol" or "li" or "a" or "span";

    private static bool HasUnsupportedAttribute(IElement element, string name)
    {
        string? allowed = name switch
        {
            "a" => "href",
            "span" => "style",
            "ol" => "start",
            _ => null,
        };

        foreach (var attribute in element.Attributes)
        {
            if (allowed == null || !string.Equals(attribute.Name, allowed, StringComparison.OrdinalIgnoreCase)) return true;
        }

        return false;
    }

    private string ProfileName => _legacy ? "LegacyIE" : "Strict";

    /// <summary>Attributs reconnus par le profil courant (Strict : voir <see cref="HasUnsupportedAttribute"/>).</summary>
    private bool HasUnsupportedLegacyAttribute(IElement element, string name)
    {
        foreach (var attribute in element.Attributes)
        {
            if (!LegacyNormalizer.IsAllowedAttribute(name, attribute.Name.ToLowerInvariant())) return true;
        }

        return false;
    }

    /// <summary>
    /// Profil LegacyIE : le normaliseur traduit l'élément (alias, attributs hérités, <c>style</c>) en forme canonique,
    /// puis le convertisseur construit le modèle. Retourne false si l'élément n'est pas concerné.
    /// </summary>
    private bool WalkLegacy(IElement element, string name, int depth)
    {
        if (!LegacyNormalizer.Handles(name)) return false;
        if (LegacyNormalizer.IsTableElement(name))
        {
            if (name == "table") WalkTable(element, depth);
            else FlattenTable(element, depth); // pièce de table hors table : le parseur HTML5 n'en laisse pas, par précaution
            return true;
        }

        if (name == "li" && _listBuilder == null) return false;

        var spec = _normalizer.Describe(name, element.GetAttribute);
        var style = new ResolvedStyle();
        style.Text.Overlay(spec.Format);
        style.Box.Overlay(spec.Box);
        style.Align = spec.Align;
        _styles.ApplyStyleAttribute(element.GetAttribute("style"), spec.Class, style);

        switch (spec.Kind)
        {
            case LegacyKind.Inline:
                WithFormat(style.Text, () => WalkChildren(element, depth));
                break;
            case LegacyKind.Link:
                string? url = ValidateLink(element.GetAttribute("href"));
                if (url == null) WithFormat(style.Text, () => WalkChildren(element, depth));
                else WalkWrapped(element, () => new LinkNode(url), depth, () => WithFormat(style.Text, () => WalkChildren(element, depth)));
                break;
            case LegacyKind.List:
                WithAlign(style.Align, () => WithFormat(style.Text, () => NotTight(() => WalkList(element, name == "ol", depth))));
                break;
            case LegacyKind.Item:
                WithAlign(style.Align, () => WithFormat(style.Text, () => NotTight(() => WalkItem(element, depth))));
                break;
            case LegacyKind.Rule:
                Flush();
                if (Count()) _target.Add(new RuleNode());
                break;
            default:
                WalkLegacyBlock(element, spec, style, depth);
                break;
        }

        return true;
    }

    private void WalkLegacyBlock(IElement element, ElementSpec spec, ResolvedStyle style, int depth)
    {
        Flush();
        var savedAlign = _align;
        bool savedTight = _tight;
        bool savedPreserve = _preserve;
        var outer = _target;

        if (style.Align != null) _align = style.Align;
        _tight = spec.Tight;
        if (spec.Preserve) _preserve = true;

        BoxNode? box = null;
        float savedInset = _insetUsed;
        if (!style.Box.IsEmpty)
        {
            LimitInset(style.Box);
            if (!style.Box.IsEmpty && Count())
            {
                box = new BoxNode(style.Box)
                {
                    Tight = spec.Tight, // la marge ou le remplissage de la boîte fournit la séparation voulue
                };
                _target = box.Blocks;
            }
        }

        WithFormat(style.Text, () => WalkChildren(element, depth));
        Flush();

        _target = outer;
        if (box != null && box.Blocks.Count > 0) _target.Add(box);
        _insetUsed = savedInset;
        _align = savedAlign;
        _tight = savedTight;
        _preserve = savedPreserve;
    }

    /// <summary>
    /// Plafonne le retrait horizontal cumulé des boîtes imbriquées : au-delà, marges et remplissages latéraux
    /// sont retirés (texte conservé), pour qu'une pile de blockquote ne rende jamais la largeur négative.
    /// </summary>
    private void LimitInset(BoxFormat box)
    {
        float inset = InsetPoints(box.MarginLeft) + InsetPoints(box.MarginRight) + InsetPoints(box.PaddingLeft) + InsetPoints(box.PaddingRight);
        if (_insetUsed + inset > MaxInset)
        {
            box.MarginLeft = box.MarginRight = box.PaddingLeft = box.PaddingRight = null;
            _diagnostics.Add(
                HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.TextDegradation, "box-inset",
                $"Nested margins and paddings exceed {MaxInset} pt of horizontal space.",
                "Further lateral margins and paddings are dropped; the text is kept.");
            inset = 0;
        }

        _insetUsed += inset;
    }

    private const float MaxInset = 300f;

    /// <summary>Retrait en points ; em compté sur 12 pt, la taille de base n'étant connue qu'au rendu.</summary>
    private static float InsetPoints(Length? length) =>
        length == null ? 0f : length.Value.Unit == LengthUnit.Em ? length.Value.Value * 12f : length.Value.Unit == LengthUnit.Point ? length.Value.Value : 0f;

    private void NotTight(Action inner)
    {
        bool saved = _tight;
        _tight = false;
        inner();
        _tight = saved;
    }

    private void WithAlign(TextAlign? align, Action inner)
    {
        var saved = _align;
        if (align != null) _align = align;
        inner();
        _align = saved;
    }

    /// <summary>Applique un format de texte aux feuilles créées pendant <paramref name="inner"/> ; sans effet si le format est vide.</summary>
    private void WithFormat(TextFormat format, Action inner)
    {
        if (format.IsEmpty)
        {
            inner();
            return;
        }

        PushActive(() => new FormatNode(format));
        inner();
        PopActive();
    }

    private void PushActive(Func<WrapperNode> create) => _active.Add(create);

    private void PopActive()
    {
        _active.RemoveAt(_active.Count - 1);
        if (_open.Count > _active.Count) _open.RemoveRange(_active.Count, _open.Count - _active.Count);
    }

    private void WalkChildren(IElement element, int depth)
    {
        foreach (var child in element.ChildNodes) Walk(child, depth + 1);
    }

    private void WalkWrapped(IElement element, Func<WrapperNode> create, int depth, Action? inner = null)
    {
        PushActive(create);
        if (inner == null) WalkChildren(element, depth);
        else inner();
        PopActive();
    }

    /// <summary>Suit les items d'une liste : crée le <see cref="ListNode"/> au premier item et numérote.</summary>
    private sealed class ListBuilder
    {
        private readonly bool _ordered;
        private readonly int _level;
        private readonly List<BlockNode> _container;
        private ListNode? _current;

        public ListBuilder(bool ordered, long start, int level, List<BlockNode> container)
        {
            _ordered = ordered;
            Next = start;
            _level = level;
            _container = container;
        }

        /// <summary>Numéro du prochain item (long : aucun dépassement possible).</summary>
        public long Next { get; private set; }

        /// <summary>Dernier item de la liste en cours, cible des listes imbriquées sans <c>li</c>.</summary>
        public ListItemNode? Last { get; private set; }

        public void Add(ListItemNode item)
        {
            if (_current == null)
            {
                _current = new ListNode(_ordered, Next, _level);
                _container.Add(_current);
            }

            _current.Items.Add(item);
            Last = item;
            Next++;
        }

        /// <summary>Du contenu étranger interrompt la liste ; la suivante continue la numérotation.</summary>
        public void Split()
        {
            _current = null;
            Last = null;
        }
    }

    private static bool IsHtmlBlank(string text)
    {
        foreach (char c in text)
        {
            if (c != ' ' && c != '\t' && c != '\n' && c != '\r' && c != '\f') return false;
        }

        return true;
    }

    private void WalkList(IElement element, bool ordered, int depth)
    {
        Flush();
        long start = 1;
        string? startAttribute = element.GetAttribute("start");
        if (ordered && startAttribute != null)
        {
            if (int.TryParse(startAttribute, System.Globalization.NumberStyles.AllowLeadingWhite | System.Globalization.NumberStyles.AllowTrailingWhite | System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out int parsed))
            {
                start = parsed;
            }
            else
            {
                _diagnostics.Add(
                    HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.UnsupportedAttribute, "ol[start]",
                    "The 'start' value is not a supported integer.", "The numbering starts at 1.");
            }
        }

        int level = _listLevel + 1;
        if (level == ListNode.MaxIndentedLevel + 1)
        {
            _diagnostics.Add(
                HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.TextDegradation, "list-indent",
                $"Lists nested deeper than {ListNode.MaxIndentedLevel} levels are not indented further.",
                "Deeper items are rendered without marker or extra indentation; their text is kept.");
        }

        var builder = new ListBuilder(ordered, start, level, _target);
        var savedBuilder = _listBuilder;
        _listLevel = level;
        foreach (var child in element.ChildNodes)
        {
            if (_stopped) break;
            if (child is not IElement && child is not IText) continue; // commentaires : sans effet sur la liste

            if (child is IElement { LocalName: "li" })
            {
                if (_current != null)
                {
                    // Contenu étranger en attente : il précède cet item et coupe la liste.
                    Flush();
                    builder.Split();
                }

                _listBuilder = builder;
                Walk(child, depth + 1);
                _listBuilder = null;
                Flush(); // texte d'un li au-delà de MaxDepth : jamais fusionné avec l'item suivant
            }
            else if (child is IElement { LocalName: "ul" or "ol" } && builder.Last != null && _current == null)
            {
                // Liste directement dans une liste (HTML hérité) : rendue indentée, sous l'item précédent.
                var outer = _target;
                _target = builder.Last.Blocks;
                Walk(child, depth + 1);
                Flush();
                _target = outer;
            }
            else
            {
                // Les blancs HTML isolés entre deux items sont sans effet ; tout autre texte est conservé.
                if (child is IText text && _current == null && IsHtmlBlank(text.Data)) continue;

                // Contenu étranger : conservé hors de la liste, les inlines contigus dans un seul paragraphe.
                builder.Split();
                Walk(child, depth + 1);
            }
        }

        Flush();
        _listLevel = level - 1;
        _listBuilder = savedBuilder;
    }

    private void WalkItem(IElement element, int depth)
    {
        var builder = _listBuilder!;
        _listBuilder = null; // un li imbriqué sans liste n'appartient pas à celle-ci
        Flush();
        if (!Count()) return;

        var item = new ListItemNode();
        builder.Add(item);
        var outer = _target;
        _target = item.Blocks;
        WalkChildren(element, depth);
        Flush();
        _target = outer;
    }

    /// <summary>Retourne l'URL si le schéma est autorisé (http, https, mailto), sinon null avec un diagnostic.</summary>
    private string? ValidateLink(string? href)
    {
        if (href == null) return Reject("(missing)", "The anchor has no href.");

        string url = href.Trim(' ', '\t', '\n', '\r', '\f');
        if (url.Length == 0) return Reject("(empty)", "The href is empty.");

        foreach (char c in url)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c) || c == '\\' || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format)
            {
                return Reject("(invalid)", "The href contains whitespace, control characters or backslashes.");
            }
        }

        int colon = url.IndexOf(':');
        bool hasScheme = colon > 0 && IsAsciiLetter(url[0]);
        for (int i = 1; hasScheme && i < colon; i++)
        {
            char c = url[i];
            hasScheme = IsAsciiLetter(c) || (c >= '0' && c <= '9') || c == '+' || c == '-' || c == '.';
        }

        if (!hasScheme) return Reject("(relative)", "The href is relative or has no scheme.");

        string scheme = url.Substring(0, colon).ToLowerInvariant();
        if (scheme != "http" && scheme != "https" && scheme != "mailto") return Reject(scheme, $"The scheme '{scheme}' is not allowed.");

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || !string.Equals(uri.Scheme, scheme, StringComparison.Ordinal)
            || (scheme != "mailto" && string.IsNullOrEmpty(uri.Host)))
        {
            return Reject("(invalid)", "The href is not a valid absolute URL.");
        }

        return url;
    }

    private string? Reject(string construction, string message)
    {
        _diagnostics.Add(
            HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.LinkRejected, construction,
            message, "The link is dropped and its text is kept.");
        return null;
    }

    private static bool IsAsciiLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

    /// <summary>Lit <c>color:#RRGGBB</c> dans un attribut style ; toute autre déclaration est signalée et ignorée.</summary>
    private string? ParseSpanColor(string? style)
    {
        if (string.IsNullOrWhiteSpace(style)) return null;

        string? color = null;
        foreach (string declaration in style!.Split(';'))
        {
            if (declaration.Trim().Length == 0) continue;

            int colon = declaration.IndexOf(':');
            string property = (colon < 0 ? declaration : declaration.Substring(0, colon)).Trim().ToLowerInvariant();
            string value = colon < 0 ? string.Empty : declaration.Substring(colon + 1).Trim();
            if (property.Length > 40) property = property.Substring(0, 40);

            if (property == "color" && IsHexColor(value))
            {
                color = value.ToUpperInvariant();
                continue;
            }

            _diagnostics.Add(
                HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.UnsupportedStyle, property,
                property == "color"
                    ? "Only '#RRGGBB' colors are supported by the Strict profile."
                    : $"The CSS property '{property}' is not supported by the Strict profile.",
                "The declaration is ignored and the text is kept.");
        }

        return color;
    }

    private static bool IsHexColor(string value)
    {
        if (value.Length != 7 || value[0] != '#') return false;
        for (int i = 1; i < 7; i++)
        {
            char c = value[i];
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return false;
        }

        return true;
    }

    /// <summary>Ajoute une feuille dans le paragraphe courant (créé si besoin) avec les styles actifs recréés.</summary>
    private void AddLeaf(InlineNode leaf)
    {
        if (leaf is TextNode { Text.Length: 0 }) return;
        if (!Count()) return;

        _current ??= new ParagraphNode { Align = _align, Tight = _tight, Preserve = _preserve };
        while (_open.Count < _active.Count)
        {
            if (!Count()) return;
            var wrapper = _active[_open.Count]();
            (_open.Count == 0 ? _current.Children : _open[_open.Count - 1].Children).Add(wrapper);
            _open.Add(wrapper);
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
        if (paragraph != null && WhitespaceCollapser.Normalize(paragraph)) _target.Add(paragraph);
    }
}
