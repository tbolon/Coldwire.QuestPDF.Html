using System.Globalization;
using System.Text;
using Coldwire.QuestPDF.Html.Model;

namespace Coldwire.QuestPDF.Html.Conversion;

/// <summary>Famille d'élément qui reçoit un style : détermine ce qui est applicable.</summary>
internal enum ElementClass
{
    /// <summary>Inline : propriétés de texte, fond de texte.</summary>
    Inline,

    /// <summary>Bloc avec boîte : en plus, marges, remplissage, fond de bloc, largeur, alignement.</summary>
    Block,

    /// <summary>Liste ou item : propriétés de texte et alignement seulement.</summary>
    Other,

    /// <summary>Table, ligne ou cellule : texte, fond, largeur, remplissage, alignement horizontal et vertical (pas de marge).</summary>
    Cell,
}

/// <summary>Résultat de l'interprétation d'un élément : texte, boîte et alignement.</summary>
internal sealed class ResolvedStyle
{
    public TextFormat Text { get; } = new();

    public BoxFormat Box { get; } = new();

    public TextAlign? Align { get; set; }

    public CellVAlign? VAlign { get; set; }
}

/// <summary>
/// Lecteur de déclarations <c>style=""</c> minimal : pas de cascade, pas de sélecteurs, pas d'héritage calculé.
/// Toute déclaration refusée est signalée (<see cref="HtmlDiagnosticCode.UnsupportedStyle"/>) sans perdre de texte.
/// </summary>
internal sealed class StyleInterpreter
{
    internal const float MaxBoxLength = 300f;
    internal const float MaxWidth = 2000f;
    internal const float MaxFontSize = 300f;
    private const float MaxEm = 100f;

    private readonly DiagnosticCollector _diagnostics;
    private readonly FontCatalog _fonts;

    public StyleInterpreter(DiagnosticCollector diagnostics, FontCatalog fonts)
    {
        _diagnostics = diagnostics;
        _fonts = fonts;
    }

    public void ApplyStyleAttribute(string? style, ElementClass cls, ResolvedStyle target)
    {
        if (string.IsNullOrWhiteSpace(style)) return;

        foreach (string declaration in SplitDeclarations(style!))
        {
            string trimmed = declaration.Trim();
            if (trimmed.Length == 0) continue;

            int colon = trimmed.IndexOf(':');
            string property = (colon < 0 ? trimmed : trimmed.Substring(0, colon)).Trim().ToLowerInvariant();
            string value = colon < 0 ? string.Empty : trimmed.Substring(colon + 1).Trim();
            if (value.EndsWith("!important", StringComparison.OrdinalIgnoreCase))
            {
                value = value.Substring(0, value.Length - "!important".Length).TrimEnd();
            }

            if (property.Length > 40) property = property.Substring(0, 40);
            Apply(property, value, cls, target);
        }
    }

    /// <summary>Découpe sur <c>;</c> hors guillemets et parenthèses, après retrait des commentaires.</summary>
    private static List<string> SplitDeclarations(string style)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        char quote = '\0';
        int parentheses = 0;
        for (int i = 0; i < style.Length; i++)
        {
            char c = style[i];
            if (quote == '\0' && c == '/' && i + 1 < style.Length && style[i + 1] == '*')
            {
                int end = style.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (end < 0) break;
                i = end + 1;
                continue;
            }

            if (quote != '\0')
            {
                if (c == quote) quote = '\0';
            }
            else if (c == '"' || c == '\'')
            {
                quote = c;
            }
            else if (c == '(')
            {
                parentheses++;
            }
            else if (c == ')' && parentheses > 0)
            {
                parentheses--;
            }
            else if (c == ';' && parentheses == 0)
            {
                result.Add(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(c);
        }

        result.Add(current.ToString());
        return result;
    }

    private void Apply(string property, string value, ElementClass cls, ResolvedStyle target)
    {
        switch (property)
        {
            case "color":
                if (TryColor(property, value, out string color)) target.Text.Color = color;
                break;
            case "background-color":
                ApplyBackground(property, value, cls, target, shorthand: false);
                break;
            case "background":
                ApplyBackground(property, value, cls, target, shorthand: true);
                break;
            case "font-size":
                if (TryFontSize(value, out FontSize size)) target.Text.Size = size;
                break;
            case "font-weight":
                if (TryFontWeight(value, out bool bold)) target.Text.Bold = bold;
                else Report(property, $"The font-weight '{Shorten(value)}' is not supported.");
                break;
            case "font-style":
                switch (value.ToLowerInvariant())
                {
                    case "italic":
                    case "oblique":
                        target.Text.Italic = true;
                        break;
                    case "normal":
                        target.Text.Italic = false;
                        break;
                    default:
                        Report(property, $"The font-style '{Shorten(value)}' is not supported.");
                        break;
                }

                break;
            case "text-decoration":
                ApplyDecoration(value, target);
                break;
            case "font-family":
                ApplyFamily(value, target);
                break;
            case "text-align":
                if (cls == ElementClass.Inline)
                {
                    Report(property, "The 'text-align' property only applies to block elements.");
                }
                else if (TryAlign(value, out TextAlign align))
                {
                    target.Align = align;
                }
                else
                {
                    Report(property, $"The text-align '{Shorten(value)}' is not supported.");
                }

                break;
            case "vertical-align":
                if (cls != ElementClass.Cell) Report(property, "The 'vertical-align' property only applies to table cells.");
                else if (TryVerticalAlign(value, out CellVAlign valign)) target.VAlign = valign;
                else Report(property, $"The vertical-align '{Shorten(value)}' is not supported.");
                break;
            case "margin":
            case "margin-top":
            case "margin-right":
            case "margin-bottom":
            case "margin-left":
                if (cls == ElementClass.Cell) Report(property, "Table cells have no margin.");
                else if (RequireBlock(property, cls)) ApplySides(property, value, target.Box);
                break;
            case "padding":
            case "padding-top":
            case "padding-right":
            case "padding-bottom":
            case "padding-left":
                if (RequireBlock(property, cls)) ApplySides(property, value, target.Box);
                break;
            case "width":
                if (RequireBlock(property, cls)) ApplyWidth(value, target.Box);
                break;
            default:
                Report(property, $"The CSS property '{property}' is not supported.");
                break;
        }
    }

    private bool RequireBlock(string property, ElementClass cls)
    {
        if (cls == ElementClass.Block || cls == ElementClass.Cell) return true;
        Report(property, $"The '{property}' property only applies to block elements (p, div, headings, blockquote, pre, center).");
        return false;
    }

    private void Report(string construction, string message) =>
        _diagnostics.Add(
            HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.UnsupportedStyle, construction, message,
            "The declaration is ignored and the text is kept.");

    private static string Shorten(string value) => value.Length <= 30 ? value : value.Substring(0, 30);

    /// <summary>Lit une couleur ; refuse <c>hsl()</c>, <c>rgba()</c>, <c>windowtext</c>… avec un diagnostic.</summary>
    internal bool TryColor(string property, string value, out string hex) => TryColor(property, value, false, out hex);

    internal bool TryColor(string property, string value, bool legacyAttribute, out string hex)
    {
        bool ok = legacyAttribute
            ? CssColor.TryParseAttribute(value, out hex, out string? failure)
            : CssColor.TryParse(value, out hex, out failure);
        if (ok) return true;

        Report(
            property + ":" + failure,
            failure switch
            {
                "hsl()" => "hsl() colors are not supported.",
                "rgba()" => "Colors with an alpha channel are not supported.",
                "windowtext" => "System colors such as 'windowtext' are not supported.",
                "keyword" => $"The color keyword '{Shorten(value)}' is not supported.",
                _ => $"The color '{Shorten(value)}' is not valid.",
            });
        return false;
    }

    private void ApplyBackground(string property, string value, ElementClass cls, ResolvedStyle target, bool shorthand)
    {
        if (cls == ElementClass.Other)
        {
            Report(property, "Backgrounds only apply to block and inline elements, not to lists.");
            return;
        }

        if (shorthand && !CssColor.TryParse(value, out _, out string? failure))
        {
            // Le raccourci porte aussi des images, positions… : seul un fond uni est lu.
            if (failure == "invalid") Report(property, "Only a plain color is supported in 'background'.");
            else TryColor(property, value, out _);
            return;
        }

        if (!TryColor(property, value, out string hex)) return;
        if (cls == ElementClass.Block || cls == ElementClass.Cell) target.Box.Background = hex;
        else target.Text.Background = hex;
    }

    private static bool TryFontWeight(string value, out bool bold)
    {
        bold = false;
        switch (value.ToLowerInvariant())
        {
            case "bold":
            case "bolder":
                bold = true;
                return true;
            case "normal":
            case "lighter":
                return true;
        }

        if (value.Length == 3 && value[1] == '0' && value[2] == '0' && value[0] >= '1' && value[0] <= '9')
        {
            bold = value[0] >= '6';
            return true;
        }

        return false;
    }

    private void ApplyDecoration(string value, ResolvedStyle target)
    {
        string[] tokens = value.ToLowerInvariant().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        bool underline = false, strike = false, none = false, valid = tokens.Length > 0;
        foreach (string token in tokens)
        {
            switch (token)
            {
                case "underline": underline = true; break;
                case "line-through": strike = true; break;
                case "none": none = true; break;
                default: valid = false; break;
            }
        }

        if (!valid || (none && (underline || strike)))
        {
            Report("text-decoration", $"The text-decoration '{Shorten(value)}' is not supported.");
            return;
        }

        if (none)
        {
            target.Text.Underline = false;
            target.Text.Strike = false;
            return;
        }

        if (underline) target.Text.Underline = true;
        if (strike) target.Text.Strike = true;
    }

    private void ApplyFamily(string value, ResolvedStyle target)
    {
        string? family = ResolveFamilyList(value);
        if (family != null) target.Text.Family = family;
    }

    /// <summary>Retourne la première famille enregistrée de la liste ; sinon null avec un diagnostic.</summary>
    internal string? ResolveFamilyList(string value)
    {
        foreach (string raw in SplitFamilies(value))
        {
            string name = raw.Trim();
            if (name.Length >= 2 && (name[0] == '"' || name[0] == '\'') && name[name.Length - 1] == name[0]) name = name.Substring(1, name.Length - 2).Trim();
            if (name.Length == 0 || name.Length > 100) continue;

            string? registered = _fonts.Resolve(name);
            if (registered != null) return registered;
        }

        Report("font-family", "None of the requested font families is registered with QuestPDF; the default font is kept.");
        return null;
    }

    private static List<string> SplitFamilies(string value)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        char quote = '\0';
        foreach (char c in value)
        {
            if (quote != '\0')
            {
                if (c == quote) quote = '\0';
            }
            else if (c == '"' || c == '\'')
            {
                quote = c;
            }
            else if (c == ',')
            {
                result.Add(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(c);
        }

        result.Add(current.ToString());
        return result;
    }

    private static bool TryAlign(string value, out TextAlign align)
    {
        align = TextAlign.Left;
        switch (value.ToLowerInvariant())
        {
            case "left":
            case "start":
                return true;
            case "right":
                align = TextAlign.Right;
                return true;
            case "center":
                align = TextAlign.Center;
                return true;
            case "justify":
                align = TextAlign.Justify;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Alignement vertical d'une cellule ; <c>baseline</c> est ramené à <c>top</c>.</summary>
    internal static bool TryVerticalAlign(string value, out CellVAlign align)
    {
        align = CellVAlign.Top;
        switch (value.Trim().ToLowerInvariant())
        {
            case "top":
            case "baseline":
                return true;
            case "middle":
                align = CellVAlign.Middle;
                return true;
            case "bottom":
                align = CellVAlign.Bottom;
                return true;
            default:
                return false;
        }
    }

    internal static bool TryAttributeAlign(string value, out TextAlign align) => TryAlign(value.Trim(), out align);

    private bool TryFontSize(string value, out FontSize size)
    {
        size = default;
        string v = value.Trim().ToLowerInvariant();
        float? keyword = v switch
        {
            "xx-small" => 0.6f,
            "x-small" => 0.75f,
            "small" => 8f / 9f,
            "medium" => 1f,
            "large" => 1.2f,
            "x-large" => 1.5f,
            "xx-large" => 2f,
            "xxx-large" => 3f,
            _ => null,
        };
        if (keyword != null)
        {
            size = new FontSize(keyword.Value, FontSizeMode.Base);
            return true;
        }

        if (v == "smaller" || v == "larger")
        {
            size = new FontSize(v == "smaller" ? 1f / 1.2f : 1.2f, FontSizeMode.Em);
            return true;
        }

        if (!TryNumberWithUnit(v, out float number, out string unit) || number <= 0 || unit.Length == 0)
        {
            Report("font-size", $"The font-size '{Shorten(value)}' is not valid.");
            return false;
        }

        bool clamped = false;
        if (unit == "em" || unit == "%")
        {
            float em = unit == "%" ? number / 100f : number;
            if (em > MaxEm)
            {
                em = MaxEm;
                clamped = true;
            }

            size = new FontSize(em, FontSizeMode.Em);
        }
        else if (TryAbsolute(number, unit, out float points))
        {
            if (points > MaxFontSize)
            {
                points = MaxFontSize;
                clamped = true;
            }

            size = new FontSize(points, FontSizeMode.Point);
        }
        else
        {
            Report("font-size", $"The font-size unit '{unit}' is not supported.");
            return false;
        }

        if (clamped) Report("font-size:out-of-range", "The font-size is above the supported maximum and was clamped.");
        return true;
    }

    private void ApplySides(string property, string value, BoxFormat box)
    {
        string[] parts = value.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts.Length > 4)
        {
            Report(property, $"The value of '{property}' is not valid.");
            return;
        }

        var lengths = new Length[parts.Length];
        bool clamped = false;
        for (int i = 0; i < parts.Length; i++)
        {
            if (!TryLength(parts[i], false, MaxBoxLength, out lengths[i], out bool wasClamped))
            {
                Report(property, $"The value '{Shorten(parts[i])}' of '{property}' is not a supported non-negative length.");
                return;
            }

            clamped |= wasClamped;
        }

        bool margin = property.StartsWith("margin", StringComparison.Ordinal);
        Length? top = null, right = null, bottom = null, left = null;
        string side = property.IndexOf('-') >= 0 ? property.Substring(property.IndexOf('-') + 1) : string.Empty;
        switch (side)
        {
            case "top": top = lengths[0]; break;
            case "right": right = lengths[0]; break;
            case "bottom": bottom = lengths[0]; break;
            case "left": left = lengths[0]; break;
            default:
                top = lengths[0];
                right = lengths.Length > 1 ? lengths[1] : lengths[0];
                bottom = lengths.Length > 2 ? lengths[2] : lengths[0];
                left = lengths.Length > 3 ? lengths[3] : right;
                break;
        }

        if (side.Length > 0 && parts.Length > 1)
        {
            Report(property, $"The value of '{property}' is not valid.");
            return;
        }

        if (margin)
        {
            box.MarginTop = top ?? box.MarginTop;
            box.MarginRight = right ?? box.MarginRight;
            box.MarginBottom = bottom ?? box.MarginBottom;
            box.MarginLeft = left ?? box.MarginLeft;
        }
        else
        {
            box.PaddingTop = top ?? box.PaddingTop;
            box.PaddingRight = right ?? box.PaddingRight;
            box.PaddingBottom = bottom ?? box.PaddingBottom;
            box.PaddingLeft = left ?? box.PaddingLeft;
        }

        if (clamped) Report(property + ":out-of-range", $"The value of '{property}' is above the supported maximum and was clamped.");
    }

    private void ApplyWidth(string value, BoxFormat box)
    {
        if (!TryLength(value.Trim(), true, MaxWidth, out Length length, out bool clamped)
            || length.Value <= 0
            || (length.Unit == LengthUnit.Percent && length.Value > 100))
        {
            Report("width", $"The width '{Shorten(value)}' is not a supported positive length or percentage up to 100%.");
            return;
        }

        box.Width = length;
        if (clamped) Report("width:out-of-range", "The width is above the supported maximum and was clamped.");
    }

    /// <summary>Longueur non négative : px, pt, pc, in, cm, mm, em, et % si autorisé ; <c>0</c> sans unité accepté.</summary>
    private static bool TryLength(string text, bool allowPercent, float maxPoints, out Length length, out bool clamped)
    {
        length = default;
        clamped = false;
        if (!TryNumberWithUnit(text.ToLowerInvariant(), out float number, out string unit) || number < 0) return false;

        if (unit.Length == 0)
        {
            if (number != 0) return false;
            length = new Length(0, LengthUnit.Point);
            return true;
        }

        if (unit == "%")
        {
            if (!allowPercent) return false;
            length = new Length(number, LengthUnit.Percent);
            return true;
        }

        if (unit == "em")
        {
            if (number > MaxEm)
            {
                number = MaxEm;
                clamped = true;
            }

            length = new Length(number, LengthUnit.Em);
            return true;
        }

        if (!TryAbsolute(number, unit, out float points)) return false;
        if (points > maxPoints)
        {
            points = maxPoints;
            clamped = true;
        }

        length = new Length(points, LengthUnit.Point);
        return true;
    }

    private static bool TryAbsolute(float number, string unit, out float points)
    {
        switch (unit)
        {
            case "pt": points = number; return true;
            case "px": points = number * 0.75f; return true;
            case "pc": points = number * 12f; return true;
            case "in": points = number * 72f; return true;
            case "cm": points = number * 72f / 2.54f; return true;
            case "mm": points = number * 72f / 25.4f; return true;
            default: points = 0; return false;
        }
    }

    /// <summary>Nombre décimal (signe optionnel, pas d'exposant) suivi d'une unité alphabétique ou <c>%</c>.</summary>
    internal static bool TryNumberWithUnit(string text, out float number, out string unit)
    {
        number = 0;
        unit = string.Empty;
        string t = text.Trim();
        int i = 0;
        if (i < t.Length && (t[i] == '+' || t[i] == '-')) i++;
        int digitsStart = i;
        bool dot = false;
        while (i < t.Length && ((t[i] >= '0' && t[i] <= '9') || (t[i] == '.' && !dot)))
        {
            if (t[i] == '.') dot = true;
            i++;
        }

        if (i == digitsStart || i > 20) return false;
        if (!double.TryParse(t.Substring(0, i), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) || double.IsNaN(parsed) || double.IsInfinity(parsed) || Math.Abs(parsed) > 1e9) return false;

        string rest = t.Substring(i);
        foreach (char c in rest)
        {
            if (!((c >= 'a' && c <= 'z') || c == '%')) return false;
        }

        number = (float)parsed;
        unit = rest;
        return rest.Length <= 3;
    }
}
