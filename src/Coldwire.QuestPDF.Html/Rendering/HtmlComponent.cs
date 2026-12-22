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
    private readonly Conversion.FontCatalog _fonts = new();
    private readonly float _baseSize;

    public HtmlComponent(HtmlDocumentModel model, HtmlRenderOptions options)
    {
        _model = model;
        _options = options;
        _baseSize = options.DefaultFontSize ?? DefaultBaseSize;
    }

    /// <summary>Taille par défaut de QuestPDF, utilisée quand aucune taille de base n'est fournie.</summary>
    private const float DefaultBaseSize = 12f;
    private const float MinFontSize = 1f;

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

        // Espacement uniforme (cas courant) : Column.Spacing. Sinon, deux blocs « serrés » consécutifs (div, center)
        // ne sont pas séparés, comme dans IE : l'espace est alors porté item par item.
        bool uniform = true;
        for (int i = 1; i < blocks.Count && uniform; i++) uniform = !(blocks[i - 1].Tight && blocks[i].Tight);

        container.Column(column =>
        {
            if (uniform) column.Spacing(spacing);
            for (int i = 0; i < blocks.Count; i++)
            {
                var item = column.Item();
                if (!uniform && i > 0 && !(blocks[i - 1].Tight && blocks[i].Tight)) item = item.PaddingTop(spacing);
                RenderBlock(item, blocks[i]);
            }
        });
    }

    private void RenderBlock(IContainer container, BlockNode block)
    {
        switch (block)
        {
            case ParagraphNode paragraph:
                container.Text(text => RenderParagraph(text, paragraph));
                break;
            case ListNode list:
                RenderList(container, list);
                break;
            case BoxNode box:
                RenderBox(container, box);
                break;
            case RuleNode:
                container.PaddingVertical(2).LineHorizontal(1).LineColor(Colors.Grey.Medium);
                break;
        }
    }

    private float Points(Length? length) => length == null ? 0f
        : length.Value.Unit == LengthUnit.Em ? length.Value.Value * _baseSize
        : length.Value.Unit == LengthUnit.Point ? length.Value.Value
        : 0f;

    private void RenderBox(IContainer container, BoxNode box)
    {
        var f = box.Format;
        float left = Points(f.PaddingLeft), right = Points(f.PaddingRight);
        container = container
            .PaddingTop(Points(f.MarginTop)).PaddingBottom(Points(f.MarginBottom))
            .PaddingLeft(Points(f.MarginLeft)).PaddingRight(Points(f.MarginRight));

        void Inner(IContainer inner)
        {
            if (f.Background != null) inner = inner.Background(Color.FromHex(f.Background));
            inner = inner.PaddingTop(Points(f.PaddingTop)).PaddingBottom(Points(f.PaddingBottom)).PaddingLeft(left).PaddingRight(right);
            RenderBlocks(inner, box.Blocks, _options.ParagraphSpacing);
        }

        if (f.Width is { Unit: LengthUnit.Percent } percent && percent.Value < 100f)
        {
            container.Row(row =>
            {
                Inner(row.RelativeItem(percent.Value));
                row.RelativeItem(100f - percent.Value);
            });
        }
        else if (f.Width is { Unit: not LengthUnit.Percent } width)
        {
            Inner(container.MaxWidth(Points(width) + left + right));
        }
        else
        {
            Inner(container);
        }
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

    private void RenderParagraph(TextDescriptor text, ParagraphNode paragraph)
    {
        switch (paragraph.Align)
        {
            case TextAlign.Left: text.AlignLeft(); break;
            case TextAlign.Center: text.AlignCenter(); break;
            case TextAlign.Right: text.AlignRight(); break;
            case TextAlign.Justify: text.Justify(); break;
        }

        // Pile propre à chaque paragraphe : aucune fuite possible d'un paragraphe à l'autre.
        var styles = new StyleStack(TextStyle.Default);
        RenderInlines(text, paragraph.Children, styles, null, _baseSize);
        System.Diagnostics.Debug.Assert(styles.Depth == 0, "Style stack must be balanced.");
    }

    private void RenderInlines(TextDescriptor text, List<InlineNode> nodes, StyleStack styles, string? link, float size)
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
                        RenderInlines(text, l.Children, styles, l.Url, size);
                    }

                    break;
                case ColorNode c:
                    using (styles.Push(s => s.FontColor(Color.FromHex(c.Hex))))
                    {
                        RenderInlines(text, c.Children, styles, link, size);
                    }

                    break;
                case StyleNode s:
                    using (styles.Push(Apply(s.Style)))
                    {
                        RenderInlines(text, s.Children, styles, link, size);
                    }

                    break;
                case FormatNode f:
                    float next = ResolveSize(f.Format.Size, size);
                    using (styles.Push(s => ApplyFormat(s, f.Format, next)))
                    {
                        RenderInlines(text, f.Children, styles, link, next);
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

    private float ResolveSize(FontSize? size, float current)
    {
        if (size == null) return current;
        float value = size.Value.Mode switch
        {
            FontSizeMode.Point => size.Value.Value,
            FontSizeMode.Em => current * size.Value.Value,
            _ => _baseSize * size.Value.Value,
        };

        // Bornes : aucune imbrication de tailles relatives ne peut produire une taille absurde.
        return Math.Max(MinFontSize, Math.Min(Conversion.StyleInterpreter.MaxFontSize, value));
    }

    private TextStyle ApplyFormat(TextStyle style, TextFormat format, float size)
    {
        if (format.Bold != null) style = format.Bold.Value ? style.Bold() : style.NormalWeight();
        if (format.Italic != null) style = style.Italic(format.Italic.Value);
        if (format.Underline != null) style = style.Underline(format.Underline.Value);
        if (format.Strike != null) style = style.Strikethrough(format.Strike.Value);
        if (format.Color != null) style = style.FontColor(Color.FromHex(format.Color));
        if (format.Background != null) style = style.BackgroundColor(Color.FromHex(format.Background));
        if (format.Size != null) style = style.FontSize(size);
        if (format.Family != null && _fonts.Resolve(format.Family) is { } family) style = style.FontFamily(family);
        if (format.Script == TextScript.Subscript) style = style.Subscript();
        else if (format.Script == TextScript.Superscript) style = style.Superscript();
        return style;
    }
}
