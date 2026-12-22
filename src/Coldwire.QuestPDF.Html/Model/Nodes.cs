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

internal sealed class StyleNode : InlineNode
{
    public StyleNode(InlineStyle style) => Style = style;

    public InlineStyle Style { get; }

    public List<InlineNode> Children { get; } = new();
}

internal sealed class ParagraphNode
{
    public List<InlineNode> Children { get; } = new();
}
