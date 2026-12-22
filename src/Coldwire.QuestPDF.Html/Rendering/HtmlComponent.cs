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
            case TableNode table:
                RenderTable(container, table);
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

    private const string TableBorderColor = "#808080";

    /// <summary>Remplissage de cellule par défaut d'Internet Explorer : 1 px.</summary>
    private const float DefaultCellPadding = 0.75f;

    /// <summary>Au-delà de ce nombre d'emplacements, les trous de la grille ne reçoivent pas de bordure (taille de rendu bornée).</summary>
    private const int MaxGapSlots = 50_000;

    /// <summary>Somme maximale des colonnes de largeur fixe (points) ; environ la largeur utile d'une page A4.</summary>
    private const float MaxFixedColumnsWidth = 480f;

    private void RenderTable(IContainer container, TableNode table)
    {
        if (table.Caption.Count > 0)
        {
            container.Column(column =>
            {
                column.Spacing(_options.ParagraphSpacing);
                RenderBlocks(column.Item(), table.Caption, _options.ParagraphSpacing);
                RenderTableBox(column.Item(), table);
            });
            return;
        }

        RenderTableBox(container, table);
    }

    /// <summary>Largeur et position du tableau : sans largeur, il occupe toute la largeur disponible.</summary>
    private void RenderTableBox(IContainer container, TableNode table)
    {
        var align = table.Align ?? TextAlign.Left;
        if (table.Width is { Unit: LengthUnit.Percent } percent && percent.Value < 100f)
        {
            float rest = 100f - percent.Value;
            float before = align == TextAlign.Center ? rest / 2f : align == TextAlign.Right ? rest : 0f;
            container.Row(row =>
            {
                if (before > 0f) row.RelativeItem(before);
                RenderGrid(row.RelativeItem(percent.Value), table);
                if (rest - before > 0f) row.RelativeItem(rest - before);
            });
        }
        else if (table.Width is { Unit: LengthUnit.Point } width)
        {
            if (align == TextAlign.Center) container = container.AlignCenter();
            else if (align == TextAlign.Right) container = container.AlignRight();
            RenderGrid(container.MaxWidth(width.Value), table);
        }
        else
        {
            RenderGrid(container, table);
        }
    }

    private void RenderGrid(IContainer container, TableNode table)
    {
        float outer = table.Border ?? 0f;
        float inner = outer > 0f ? Math.Min(outer, DefaultCellPadding) : 0f;
        float padding = table.CellPadding ?? DefaultCellPadding;
        bool bordered = outer > 0f;
        var border = Color.FromHex(TableBorderColor);

        // Emplacements non couverts : rendus (bordure, fond) pour que la grille reste continue.
        bool[,]? covered = null;
        if ((bordered || table.Background != null) && (long)table.Rows * table.Columns <= MaxGapSlots)
        {
            covered = new bool[table.Rows, table.Columns];
            foreach (var cell in table.Cells)
            {
                for (int r = cell.Row; r < cell.Row + cell.RowSpan; r++)
                {
                    for (int c = cell.Column; c < cell.Column + cell.ColSpan; c++) covered[r, c] = true;
                }
            }
        }

        container.Table(grid =>
        {
            grid.ColumnsDefinition(columns => DefineColumns(columns, table));

            void Frame(IContainer slot, int row, int column, int rowSpan, int columnSpan, string? background, Action<IContainer> content)
            {
                var framed = slot;
                string? fill = background ?? table.Background;
                if (fill != null) framed = framed.Background(Color.FromHex(fill));
                if (bordered)
                {
                    float left = column == 0 ? outer : inner;
                    float top = row == 0 ? outer : inner;
                    float right = column + columnSpan == table.Columns ? outer : 0f;
                    float bottom = row + rowSpan == table.Rows ? outer : 0f;
                    framed = framed.BorderColor(border);
                    if (left > 0f) framed = framed.BorderLeft(left);
                    if (top > 0f) framed = framed.BorderTop(top);
                    if (right > 0f) framed = framed.BorderRight(right);
                    if (bottom > 0f) framed = framed.BorderBottom(bottom);
                }

                content(framed);
            }

            foreach (var cell in table.Cells)
            {
                var slot = grid.Cell().Row((uint)cell.Row + 1).Column((uint)cell.Column + 1)
                    .RowSpan((uint)cell.RowSpan).ColumnSpan((uint)cell.ColSpan);
                var node = cell;
                Frame(slot, cell.Row, cell.Column, cell.RowSpan, cell.ColSpan, cell.Background, framed =>
                {
                    var padded = framed
                        .PaddingTop(node.Padding.Top ?? padding).PaddingRight(node.Padding.Right ?? padding)
                        .PaddingBottom(node.Padding.Bottom ?? padding).PaddingLeft(node.Padding.Left ?? padding);
                    padded = node.VAlign switch
                    {
                        CellVAlign.Top => padded.AlignTop(),
                        CellVAlign.Bottom => padded.AlignBottom(),
                        _ => padded.AlignMiddle(),
                    };
                    RenderBlocks(padded, node.Blocks, _options.ParagraphSpacing);
                });
            }

            if (covered == null) return;
            for (int r = 0; r < table.Rows; r++)
            {
                bool rowUsed = false;
                for (int c = 0; c < table.Columns && !rowUsed; c++) rowUsed = covered[r, c];
                if (!rowUsed) continue;

                for (int c = 0; c < table.Columns; c++)
                {
                    if (covered[r, c]) continue;
                    var slot = grid.Cell().Row((uint)r + 1).Column((uint)c + 1);
                    Frame(slot, r, c, 1, 1, null, framed => framed.PaddingVertical(padding).PaddingHorizontal(padding));
                }
            }
        });
    }

    /// <summary>Colonnes : largeurs en points constantes, pourcentages et colonnes libres se partagent le reste proportionnellement.</summary>
    private static void DefineColumns(TableColumnsDefinitionDescriptor columns, TableNode table)
    {
        float percentSum = 0f;
        int free = 0;
        foreach (var width in table.ColumnWidths)
        {
            if (width is { Unit: LengthUnit.Percent } p) percentSum += p.Value;
            else if (width is not { Unit: LengthUnit.Point }) free++;
        }

        // Largeurs fixes cumulées au-delà d'une largeur de page courante : réduites proportionnellement pour ne jamais déborder.
        float fixedSum = 0f;
        foreach (var width in table.ColumnWidths)
        {
            if (width is { Unit: LengthUnit.Point } p) fixedSum += Math.Max(p.Value, 1f);
        }

        float scale = fixedSum > MaxFixedColumnsWidth ? MaxFixedColumnsWidth / fixedSum : 1f;
        float freeWeight = free == 0 ? 0f : Math.Max(100f - percentSum, 10f * free) / free;
        for (int i = 0; i < table.Columns; i++)
        {
            var width = i < table.ColumnWidths.Count ? table.ColumnWidths[i] : null;
            if (width is { Unit: LengthUnit.Point } points) columns.ConstantColumn(Math.Max(points.Value, 1f) * scale);
            else if (width is { Unit: LengthUnit.Percent } percent) columns.RelativeColumn(Math.Max(percent.Value, 1f));
            else columns.RelativeColumn(freeWeight);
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
