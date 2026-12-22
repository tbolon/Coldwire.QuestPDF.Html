using Coldwire.QuestPDF.Html.Model;

namespace Coldwire.QuestPDF.Html.Conversion;

internal enum LegacyKind
{
    Inline,
    Link,
    Paragraph,
    Division,
    Heading,
    Quote,
    Preformatted,
    Rule,
    List,
    Item,
}

/// <summary>Forme canonique d'un élément du HTML hérité : ce que le convertisseur sait construire.</summary>
internal sealed class ElementSpec
{
    public ElementSpec(LegacyKind kind, ElementClass cls)
    {
        Kind = kind;
        Class = cls;
    }

    public LegacyKind Kind { get; }

    public ElementClass Class { get; }

    /// <summary>Format de texte propre à la balise (gras de <c>b</c>, taille de <c>h1</c>, attributs de <c>font</c>…).</summary>
    public TextFormat Format { get; } = new();

    /// <summary>Boîte par défaut de la balise (retrait de <c>blockquote</c>).</summary>
    public BoxFormat Box { get; } = new();

    public TextAlign? Align { get; set; }

    /// <summary>Sans marge propre (<c>div</c>, <c>center</c>).</summary>
    public bool Tight { get; set; }

    public bool Preserve { get; set; }
}

/// <summary>
/// Normaliseur du HTML hérité (profil LegacyIE) : traduit un élément et ses attributs hérités
/// (<c>b</c>, <c>font</c>, <c>center</c>, <c>align</c>…) vers la forme canonique que le convertisseur construit.
/// Il ne touche pas au DOM tiers : il reçoit le nom et un accès aux attributs.
/// </summary>
internal sealed class LegacyNormalizer
{
    private readonly DiagnosticCollector _diagnostics;
    private readonly StyleInterpreter _styles;
    private readonly FontCatalog _fonts;

    public LegacyNormalizer(DiagnosticCollector diagnostics, StyleInterpreter styles, FontCatalog fonts)
    {
        _diagnostics = diagnostics;
        _styles = styles;
        _fonts = fonts;
    }

    public static bool Handles(string name) => name switch
    {
        "p" or "strong" or "em" or "u" or "b" or "i" or "s" or "strike" or "del" or "sub" or "sup" or "span" or "font"
            or "a" or "div" or "center" or "blockquote" or "pre" or "hr" or "ul" or "ol" or "li"
            or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" => true,
        _ => IsTableElement(name),
    };

    /// <summary>Éléments de table (palier B2) : <c>table caption colgroup col thead tbody tfoot tr td th</c>.</summary>
    public static bool IsTableElement(string name) =>
        name is "table" or "caption" or "colgroup" or "col" or "thead" or "tbody" or "tfoot" or "tr" or "td" or "th";

    /// <summary>Attributs pris en compte par le profil LegacyIE ; les autres sont signalés au niveau Info.</summary>
    public static bool IsAllowedAttribute(string element, string attribute)
    {
        if (attribute == "style") return true;
        return element switch
        {
            "a" => attribute == "href",
            "ol" => attribute == "start",
            "font" => attribute is "face" or "color" or "size",
            "p" or "div" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" => attribute == "align",
            "table" => attribute is "border" or "cellpadding" or "bgcolor" or "width" or "align",
            "tr" => attribute is "bgcolor" or "align" or "valign",
            "td" or "th" => attribute is "colspan" or "rowspan" or "bgcolor" or "align" or "valign" or "width",
            "col" => attribute is "span" or "width",
            "colgroup" => attribute is "span" or "width",
            _ => false,
        };
    }

    public ElementSpec Describe(string name, Func<string, string?> attribute)
    {
        ElementSpec spec;
        switch (name)
        {
            case "a":
                return new ElementSpec(LegacyKind.Link, ElementClass.Inline);
            case "ul":
            case "ol":
                return new ElementSpec(LegacyKind.List, ElementClass.Other);
            case "li":
                return new ElementSpec(LegacyKind.Item, ElementClass.Other);
            case "hr":
                return new ElementSpec(LegacyKind.Rule, ElementClass.Other);
            case "p":
                spec = new ElementSpec(LegacyKind.Paragraph, ElementClass.Block);
                spec.Align = AlignAttribute(name, attribute);
                return spec;
            case "div":
                spec = new ElementSpec(LegacyKind.Division, ElementClass.Block) { Tight = true };
                spec.Align = AlignAttribute(name, attribute);
                return spec;
            case "center":
                return new ElementSpec(LegacyKind.Division, ElementClass.Block) { Tight = true, Align = TextAlign.Center };
            case "blockquote":
                spec = new ElementSpec(LegacyKind.Quote, ElementClass.Block);
                spec.Box.MarginLeft = new Length(30, LengthUnit.Point);
                spec.Box.MarginRight = new Length(30, LengthUnit.Point);
                return spec;
            case "pre":
                spec = new ElementSpec(LegacyKind.Preformatted, ElementClass.Block) { Preserve = true };
                string? mono = _fonts.ResolveMonospace();
                if (mono != null)
                {
                    spec.Format.Family = mono;
                }
                else
                {
                    _diagnostics.Add(
                        HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.TextDegradation, "pre-font",
                        "No monospace font is registered with QuestPDF.",
                        "Preformatted text keeps its spaces and line breaks but uses the default font.");
                }

                return spec;
        }

        if (name.Length == 2 && name[0] == 'h' && name[1] >= '1' && name[1] <= '6')
        {
            spec = new ElementSpec(LegacyKind.Heading, ElementClass.Block);
            spec.Align = AlignAttribute(name, attribute);
            spec.Format.Bold = true;
            float? scale = name[1] switch { '1' => 2f, '2' => 1.5f, '3' => 1.17f, '5' => 0.83f, '6' => 0.67f, _ => null };
            if (scale != null) spec.Format.Size = new FontSize(scale.Value, FontSizeMode.Em);
            return spec;
        }

        spec = new ElementSpec(LegacyKind.Inline, ElementClass.Inline);
        switch (name)
        {
            case "strong":
            case "b":
                spec.Format.Bold = true;
                break;
            case "em":
            case "i":
                spec.Format.Italic = true;
                break;
            case "u":
                spec.Format.Underline = true;
                break;
            case "s":
            case "strike":
            case "del":
                spec.Format.Strike = true;
                break;
            case "sub":
                spec.Format.Script = TextScript.Subscript;
                break;
            case "sup":
                spec.Format.Script = TextScript.Superscript;
                break;
            case "font":
                DescribeFont(spec.Format, attribute);
                break;
        }

        return spec;
    }

    internal TextAlign? AlignAttribute(string element, Func<string, string?> attribute)
    {
        string? value = attribute("align");
        if (value == null) return null;
        if (StyleInterpreter.TryAttributeAlign(value, out TextAlign align)) return align;

        _diagnostics.Add(
            HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.UnsupportedAttribute, "align",
            $"The align value '{(value.Length > 30 ? value.Substring(0, 30) : value)}' on '{element}' is not supported.",
            "The attribute is ignored.");
        return null;
    }

    private void DescribeFont(TextFormat format, Func<string, string?> attribute)
    {
        string? face = attribute("face");
        if (face != null)
        {
            string? family = _styles.ResolveFamilyList(face);
            if (family != null) format.Family = family;
        }

        string? color = attribute("color");
        if (color != null && _styles.TryColor("color", color, legacyAttribute: true, out string hex)) format.Color = hex;

        string? size = attribute("size");
        if (size != null)
        {
            if (TryFontSizeAttribute(size, out float scale)) format.Size = new FontSize(scale, FontSizeMode.Base);
            else
            {
                _diagnostics.Add(
                    HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.UnsupportedAttribute, "font[size]",
                    "The font size must be 1 to 7, or a signed offset such as +1 or -2.", "The attribute is ignored.");
            }
        }
    }

    /// <summary>Tailles HTML 1 à 7 (3 = taille de base) et décalages <c>+n</c>/<c>-n</c>, bornés à 1..7.</summary>
    private static bool TryFontSizeAttribute(string value, out float scale)
    {
        scale = 1f;
        string v = value.Trim();
        if (v.Length == 0 || v.Length > 3) return false;

        bool relative = v[0] == '+' || v[0] == '-';
        string digits = relative ? v.Substring(1) : v;
        if (digits.Length == 0) return false;
        foreach (char c in digits)
        {
            if (c < '0' || c > '9') return false;
        }

        int n = int.Parse(digits, System.Globalization.CultureInfo.InvariantCulture);
        int level = relative ? 3 + (v[0] == '-' ? -n : n) : n;
        level = Math.Max(1, Math.Min(7, level));
        scale = level switch { 1 => 0.625f, 2 => 0.8125f, 3 => 1f, 4 => 1.125f, 5 => 1.5f, 6 => 2f, _ => 3f };
        return true;
    }
}
