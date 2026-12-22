namespace Coldwire.QuestPDF.Html.Model;

internal enum InlineStyle
{
    Bold,
    Italic,
    Underline,
}

internal abstract class InlineNode
{
}

internal sealed class TextNode : InlineNode
{
    public TextNode(string text) => Text = text;

    public string Text { get; set; }
}

internal sealed class BreakNode : InlineNode
{
}

/// <summary>Inline qui enveloppe des enfants et leur applique un style ou un lien.</summary>
internal abstract class WrapperNode : InlineNode
{
    public List<InlineNode> Children { get; } = new();
}

internal sealed class StyleNode : WrapperNode
{
    public StyleNode(InlineStyle style) => Style = style;

    public InlineStyle Style { get; }
}

/// <summary>Couleur de texte, toujours au format <c>#RRGGBB</c> en majuscules.</summary>
internal sealed class ColorNode : WrapperNode
{
    public ColorNode(string hex) => Hex = hex;

    public string Hex { get; }
}

/// <summary>Lien dont l'URL a déjà été validée par la politique de schémas.</summary>
internal sealed class LinkNode : WrapperNode
{
    public LinkNode(string url) => Url = url;

    public string Url { get; }
}

internal abstract class BlockNode
{
    /// <summary>Bloc issu d'un <c>div</c> ou <c>center</c> : sans marge propre, deux blocs « serrés » consécutifs ne sont pas espacés.</summary>
    public bool Tight { get; set; }
}

internal sealed class ParagraphNode : BlockNode
{
    /// <summary>Alignement du texte ; null laisse le défaut du rendu.</summary>
    public TextAlign? Align { get; set; }

    /// <summary>Espaces et sauts de ligne conservés (<c>pre</c>).</summary>
    public bool Preserve { get; set; }

    public List<InlineNode> Children { get; } = new();
}

internal sealed class ListNode : BlockNode
{
    /// <summary>Niveaux d'imbrication de liste rendus avec retrait ; au-delà, les items sont aplatis.</summary>
    public const int MaxIndentedLevel = 8;

    public ListNode(bool ordered, long start, int level)
    {
        Ordered = ordered;
        Start = start;
        Level = level;
    }

    public bool Ordered { get; }

    /// <summary>Numéro du premier item (listes ordonnées).</summary>
    public long Start { get; }

    /// <summary>Niveau d'imbrication, à partir de 1.</summary>
    public int Level { get; }

    public bool Flat => Level > MaxIndentedLevel;

    public List<ListItemNode> Items { get; } = new();
}

internal sealed class ListItemNode
{
    public List<BlockNode> Blocks { get; } = new();
}

internal enum LengthUnit
{
    Point,
    Em,
    Percent,
}

/// <summary>Longueur CSS réduite à ce que le rendu sait résoudre : points, em (relatif à la taille de base) ou pourcentage.</summary>
internal readonly struct Length
{
    public Length(float value, LengthUnit unit)
    {
        Value = value;
        Unit = unit;
    }

    public float Value { get; }

    public LengthUnit Unit { get; }

    public override string ToString() =>
        Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
        + Unit switch { LengthUnit.Em => "em", LengthUnit.Percent => "%", _ => "pt" };
}

internal enum FontSizeMode
{
    /// <summary>Points absolus.</summary>
    Point,

    /// <summary>Multiple de la taille héritée.</summary>
    Em,

    /// <summary>Multiple de la taille de base du rendu (mots-clés <c>small</c>, <c>large</c>, <c>font size</c>…).</summary>
    Base,
}

internal readonly struct FontSize
{
    public FontSize(float value, FontSizeMode mode)
    {
        Value = value;
        Mode = mode;
    }

    public float Value { get; }

    public FontSizeMode Mode { get; }

    public override string ToString() =>
        (Mode == FontSizeMode.Base ? "base" : string.Empty)
        + Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
        + Mode switch { FontSizeMode.Point => "pt", FontSizeMode.Em => "em", _ => string.Empty };
}

internal enum TextScript
{
    Normal,
    Subscript,
    Superscript,
}

internal enum TextAlign
{
    Left,
    Center,
    Right,
    Justify,
}

/// <summary>Propriétés de texte appliquées à un inline ; null signifie « inchangé » (héritage).</summary>
internal sealed class TextFormat
{
    public bool? Bold { get; set; }

    public bool? Italic { get; set; }

    public bool? Underline { get; set; }

    public bool? Strike { get; set; }

    /// <summary>Couleur <c>#RRGGBB</c> en majuscules.</summary>
    public string? Color { get; set; }

    /// <summary>Couleur de fond <c>#RRGGBB</c> en majuscules.</summary>
    public string? Background { get; set; }

    public FontSize? Size { get; set; }

    /// <summary>Famille déjà vérifiée comme enregistrée dans QuestPDF.</summary>
    public string? Family { get; set; }

    public TextScript? Script { get; set; }

    public bool IsEmpty =>
        Bold == null && Italic == null && Underline == null && Strike == null && Color == null
        && Background == null && Size == null && Family == null && Script == null;

    /// <summary>Applique <paramref name="over"/> par-dessus ce format : ses valeurs définies l'emportent.</summary>
    public void Overlay(TextFormat over)
    {
        Bold = over.Bold ?? Bold;
        Italic = over.Italic ?? Italic;
        Underline = over.Underline ?? Underline;
        Strike = over.Strike ?? Strike;
        Color = over.Color ?? Color;
        Background = over.Background ?? Background;
        Size = over.Size ?? Size;
        Family = over.Family ?? Family;
        Script = over.Script ?? Script;
    }

    public TextFormat Clone()
    {
        var copy = new TextFormat();
        copy.Overlay(this);
        return copy;
    }
}

/// <summary>Inline qui applique un <see cref="TextFormat"/> (profil LegacyIE).</summary>
internal sealed class FormatNode : WrapperNode
{
    public FormatNode(TextFormat format) => Format = format;

    public TextFormat Format { get; }
}

/// <summary>Propriétés de boîte d'un bloc ; null signifie « non défini ».</summary>
internal sealed class BoxFormat
{
    public Length? MarginTop { get; set; }

    public Length? MarginRight { get; set; }

    public Length? MarginBottom { get; set; }

    public Length? MarginLeft { get; set; }

    public Length? PaddingTop { get; set; }

    public Length? PaddingRight { get; set; }

    public Length? PaddingBottom { get; set; }

    public Length? PaddingLeft { get; set; }

    public Length? Width { get; set; }

    public string? Background { get; set; }

    public bool IsEmpty =>
        MarginTop == null && MarginRight == null && MarginBottom == null && MarginLeft == null
        && PaddingTop == null && PaddingRight == null && PaddingBottom == null && PaddingLeft == null
        && Width == null && Background == null;

    public void Overlay(BoxFormat over)
    {
        MarginTop = over.MarginTop ?? MarginTop;
        MarginRight = over.MarginRight ?? MarginRight;
        MarginBottom = over.MarginBottom ?? MarginBottom;
        MarginLeft = over.MarginLeft ?? MarginLeft;
        PaddingTop = over.PaddingTop ?? PaddingTop;
        PaddingRight = over.PaddingRight ?? PaddingRight;
        PaddingBottom = over.PaddingBottom ?? PaddingBottom;
        PaddingLeft = over.PaddingLeft ?? PaddingLeft;
        Width = over.Width ?? Width;
        Background = over.Background ?? Background;
    }
}

/// <summary>Bloc conteneur avec marges, remplissage, fond ou largeur (div, blockquote, éléments avec style de boîte).</summary>
internal sealed class BoxNode : BlockNode
{
    public BoxNode(BoxFormat format) => Format = format;

    public BoxFormat Format { get; }

    public List<BlockNode> Blocks { get; } = new();
}

/// <summary>Filet horizontal (<c>hr</c>).</summary>
internal sealed class RuleNode : BlockNode
{
}
