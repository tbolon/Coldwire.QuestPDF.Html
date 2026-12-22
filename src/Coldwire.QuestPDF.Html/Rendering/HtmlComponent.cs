using Coldwire.QuestPDF.Html.Model;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Coldwire.QuestPDF.Html.Rendering;

/// <summary>
/// Rendu récursif du modèle : un <c>Column</c> de blocs ; paragraphe = <c>Text</c>,
/// liste = <c>Column</c> d'items, item = <c>Row(AutoItem puce, RelativeItem contenu)</c>.
/// </summary>
internal sealed class HtmlComponent : IComponent
{
    private const string LinkColor = "#0563C1";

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

        RenderBlocks(container, _model.Blocks, _options.ParagraphSpacing);
    }

    private void RenderBlocks(IContainer container, IReadOnlyList<BlockNode> blocks, float spacing)
    {
        if (blocks.Count == 0) return;

        container.Column(column =>
        {
            column.Spacing(spacing);
            foreach (var block in blocks)
            {
                switch (block)
                {
                    case ParagraphNode paragraph:
                        column.Item().Text(text => RenderParagraph(text, paragraph));
                        break;
                    case ListNode list:
                        RenderList(column.Item(), list);
                        break;
                }
            }
        });
    }

    private static string Marker(ListNode list, int index) =>
        list.Ordered
            ? (list.Start + index).ToString(System.Globalization.CultureInfo.InvariantCulture) + "."
            : "\u2022";

    /// <summary>Largeur de la colonne de puces, commune à tous les items : alignement stable même si les numéros changent de longueur.</summary>
    internal static float MarkerColumnWidth(ListNode list)
    {
        if (!list.Ordered) return 14f;

        int length = 0;
        if (list.Items.Count > 0)
        {
            length = Math.Max(Marker(list, 0).Length, Marker(list, list.Items.Count - 1).Length);
        }

        return 8f * (length + 1);
    }

    private void RenderList(IContainer container, ListNode list)
    {
        container.Column(column =>
        {
            column.Spacing(_options.ListItemSpacing);
            if (list.Flat)
            {
                // Retrait plafonné : au-delà, le texte est conservé sans puce ni indentation supplémentaire.
                foreach (var item in list.Items) RenderBlocks(column.Item(), item.Blocks, _options.ParagraphSpacing);
                return;
            }

            float width = MarkerColumnWidth(list);
            for (int i = 0; i < list.Items.Count; i++)
            {
                string marker = Marker(list, i);
                var blocks = list.Items[i].Blocks;
                column.Item().Row(row =>
                {
                    row.AutoItem().MinWidth(width).PaddingRight(4).AlignRight().Text(marker);
                    RenderBlocks(row.RelativeItem(), blocks, _options.ParagraphSpacing);
                });
            }
        });
    }

    private static void RenderParagraph(TextDescriptor text, ParagraphNode paragraph)
    {
        // Pile propre à chaque paragraphe : aucune fuite possible d'un paragraphe à l'autre.
        var styles = new StyleStack(TextStyle.Default);
        RenderInlines(text, paragraph.Children, styles, null);
        System.Diagnostics.Debug.Assert(styles.Depth == 0, "Style stack must be balanced.");
    }

    private static void RenderInlines(TextDescriptor text, List<InlineNode> nodes, StyleStack styles, string? link)
    {
        foreach (var node in nodes)
        {
            switch (node)
            {
                case TextNode t:
                    if (link == null) text.Span(t.Text).Style(styles.Current);
                    else text.Hyperlink(t.Text, link).Style(styles.Current);
                    break;
                case BreakNode:
                    text.Span("\n").Style(styles.Current);
                    break;
                case LinkNode l:
                    using (styles.Push(s => s.FontColor(Color.FromHex(LinkColor)).Underline()))
                    {
                        RenderInlines(text, l.Children, styles, l.Url);
                    }

                    break;
                case ColorNode c:
                    using (styles.Push(s => s.FontColor(Color.FromHex(c.Hex))))
                    {
                        RenderInlines(text, c.Children, styles, link);
                    }

                    break;
                case StyleNode s:
                    using (styles.Push(Apply(s.Style)))
                    {
                        RenderInlines(text, s.Children, styles, link);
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
