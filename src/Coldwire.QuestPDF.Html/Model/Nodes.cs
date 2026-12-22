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
}

internal sealed class ParagraphNode : BlockNode
{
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
