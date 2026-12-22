using Coldwire.QuestPDF.Html.Model;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Coldwire.QuestPDF.Html.Rendering;

/// <summary>Rendu récursif du modèle : un <c>Column</c> de paragraphes, chaque paragraphe un <c>Text</c>.</summary>
internal sealed class HtmlComponent : IComponent
{
    private readonly HtmlDocumentModel _model;
    private readonly HtmlRenderOptions _options;

    public HtmlComponent(HtmlDocumentModel model, HtmlRenderOptions options)
    {
        _model = model;
        _options = options;
    }

    public void Compose(IContainer container)
    {
        if (_model.Blocks.Count == 0) return;

        container = container.DefaultTextStyle(style =>
        {
            if (_options.DefaultFontFamily != null) style = style.FontFamily(_options.DefaultFontFamily);
            if (_options.DefaultFontSize != null) style = style.FontSize(_options.DefaultFontSize.Value);
            return style;
        });

        container.Column(column =>
        {
            column.Spacing(_options.ParagraphSpacing);
            foreach (var paragraph in _model.Blocks)
            {
                column.Item().Text(text => RenderParagraph(text, paragraph));
            }
        });
    }

    private static void RenderParagraph(TextDescriptor text, ParagraphNode paragraph)
    {
        // Pile propre à chaque paragraphe : aucune fuite possible d'un paragraphe à l'autre.
        var styles = new StyleStack(TextStyle.Default);
        RenderInlines(text, paragraph.Children, styles);
        System.Diagnostics.Debug.Assert(styles.Depth == 0, "Style stack must be balanced.");
    }

    private static void RenderInlines(TextDescriptor text, List<InlineNode> nodes, StyleStack styles)
    {
        foreach (var node in nodes)
        {
            switch (node)
            {
                case TextNode t:
                    text.Span(t.Text).Style(styles.Current);
                    break;
                case BreakNode:
                    text.Span("\n").Style(styles.Current);
                    break;
                case StyleNode s:
                    using (styles.Push(Apply(s.Style)))
                    {
                        RenderInlines(text, s.Children, styles);
                    }

                    break;
            }
        }
    }

    private static Func<TextStyle, TextStyle> Apply(InlineStyle style) => style switch
    {
        InlineStyle.Bold => s => s.Bold(),
        InlineStyle.Italic => s => s.Italic(),
        _ => s => s.Underline(),
    };
}
