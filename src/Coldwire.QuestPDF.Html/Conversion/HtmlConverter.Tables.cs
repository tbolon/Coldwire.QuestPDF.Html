using System.Globalization;
using AngleSharp.Dom;
using Coldwire.QuestPDF.Html.Model;

namespace Coldwire.QuestPDF.Html.Conversion;

/// <summary>Tables du profil LegacyIE (palier B2) : placement dans une grille sans chevauchement, avec limites.</summary>
internal sealed partial class HtmlConverter
{
    /// <summary>Tables imbriquées rendues en grille ; au-delà, leur texte est conservé en paragraphes.</summary>
    private const int MaxTableDepth = 5;

    private const float PixelToPoint = 0.75f;
    private const float MaxBorderPixels = 20f;
    private const float MaxCellPaddingPixels = 20f;

    /// <summary>Plafond du remplissage d'une cellule (style), pour que de grands remplissages ne fassent pas échouer la mise en page.</summary>
    private const float MaxCellPaddingPoints = MaxCellPaddingPixels * PixelToPoint;

    private int _tableDepth;

    private sealed class RowProps
    {
        public string? Background { get; set; }

        public TextAlign? Align { get; set; }

        public CellVAlign? VAlign { get; set; }
    }

    private sealed class TableBuilder
    {
        public TableBuilder(TableNode table, int maxCells)
        {
            Table = table;
            MaxCells = Math.Max(1, maxCells);
        }

        public TableNode Table { get; }

        public int MaxCells { get; }

        /// <summary>Pour chaque colonne, dernière ligne occupée par une cellule (rowspan compris) ; -1 si libre.</summary>
        public List<int> Until { get; } = new();

        public List<Length?> ColumnDefinitions { get; } = new();

        public TextAlign? DefaultAlign { get; set; }

        public int Row { get; set; } = -1;

        public int Column { get; set; }

        public TableCellNode? Last { get; set; }

        public bool Occupied(int column, int row) => column < Until.Count && Until[column] >= row;
    }

    private void WalkTable(IElement element, int depth)
    {
        Flush();
        if (_tableDepth >= MaxTableDepth)
        {
            _diagnostics.Add(
                HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.TextDegradation, "table-depth",
                $"Tables nested deeper than {MaxTableDepth} levels are not rendered as grids.",
                "Deeper tables become paragraphs; their text is kept.");
            FlattenTable(element, depth);
            return;
        }

        var table = new TableNode();
        var style = new ResolvedStyle();
        ReadTableAttributes(element, table);
        _styles.ApplyStyleAttribute(element.GetAttribute("style"), ElementClass.Cell, style);
        if (style.Box.Background != null) table.Background = style.Box.Background;
        if (style.Box.Width != null) table.Width = ToPoints(style.Box.Width.Value);
        if (table.Align == null && _align is TextAlign.Center or TextAlign.Right) table.Align = _align;
        IgnoreCellOnlyStyle(style, "table", width: false, verticalAlign: true);

        var builder = new TableBuilder(table, _options.MaxTableCells) { DefaultAlign = style.Align };
        _tableDepth++;
        WithFormat(style.Text, () => WalkTableChildren(element, builder, depth));
        _tableDepth--;

        if (builder.Table.Cells.Count == 0)
        {
            _target.AddRange(table.Caption); // une table sans cellule ne garde que sa légende
            return;
        }

        FinishTable(builder);
        _target.Add(table);
    }

    private void ReadTableAttributes(IElement element, TableNode table)
    {
        string? border = element.GetAttribute("border");
        if (border != null)
        {
            if (border.Trim().Length == 0) table.Border = PixelToPoint;
            else if (TryPixels(border, MaxBorderPixels, out float points, out bool clamped))
            {
                table.Border = points;
                if (clamped) OutOfRange("table[border]");
            }
            else Invalid("table", "border", "The border must be a non-negative number of pixels.");
        }

        string? padding = element.GetAttribute("cellpadding");
        if (padding != null)
        {
            if (TryPixels(padding, MaxCellPaddingPixels, out float points, out bool clamped))
            {
                table.CellPadding = points;
                if (clamped) OutOfRange("table[cellpadding]");
            }
            else Invalid("table", "cellpadding", "The cell padding must be a non-negative number of pixels.");
        }

        table.Width = ReadWidth(element, "table");
        table.Background = ReadBackground(element);
        var align = _normalizer.AlignAttribute("table", element.GetAttribute);
        if (align is TextAlign.Left or TextAlign.Center or TextAlign.Right) table.Align = align;
    }

    private void WalkTableChildren(IElement element, TableBuilder b, int depth)
    {
        foreach (var child in element.ChildNodes)
        {
            if (_stopped) return;
            if (child is IElement e)
            {
                string name = e.LocalName;
                if (TooDeepInTable(e, depth + 1, b)) continue;
                switch (name)
                {
                    case "caption":
                        ReportUnreadAttributes(e, name);
                        WalkCaption(e, b, depth + 1);
                        break;
                    case "colgroup":
                        ReportUnreadAttributes(e, name);
                        ReadColgroup(e, b);
                        break;
                    case "col":
                        ReportUnreadAttributes(e, name);
                        ReadColumn(e, b, null);
                        break;
                    case "thead":
                    case "tbody":
                    case "tfoot":
                        ReportUnreadAttributes(e, name);
                        WalkRowGroup(e, b, depth + 1);
                        break;
                    case "tr":
                        WalkRow(e, b, depth + 1);
                        break;
                    default:
                        Loose(b, () => Walk(e, depth + 1));
                        break;
                }
            }
            else if (child is IText text && !IsHtmlBlank(text.Data))
            {
                Loose(b, () => Walk(text, depth + 1));
            }
        }
    }

    /// <summary>Contenu étranger à la grille (script, texte égaré) : conservé avec la légende, au-dessus de la table.</summary>
    private void Loose(TableBuilder b, Action walk)
    {
        var saved = _target;
        _target = b.Table.Caption;
        walk();
        Flush();
        _target = saved;
    }

    private bool TooDeepInTable(IElement element, int depth, TableBuilder b)
    {
        if (depth <= _options.MaxDepth) return false;

        Loose(b, () => TooDeep(element, depth));
        return true;
    }

    private void WalkCaption(IElement caption, TableBuilder b, int depth)
    {
        var savedTarget = _target;
        var savedAlign = _align;
        bool savedTight = _tight;
        _target = b.Table.Caption;
        _align = TextAlign.Center;
        _tight = false;
        WalkChildren(caption, depth);
        Flush();
        _target = savedTarget;
        _align = savedAlign;
        _tight = savedTight;
    }

    private void ReadColgroup(IElement group, TableBuilder b)
    {
        Length? width = ReadWidth(group, "colgroup");
        bool any = false;
        foreach (var child in group.Children)
        {
            if (child.LocalName != "col") continue;
            any = true;
            ReadColumn(child, b, width);
        }

        if (!any)
        {
            int span = ReadSpan(group, "colgroup", "span", TableNode.MaxColumns);
            AddColumnDefinitions(b, span, width);
        }
    }

    private void ReadColumn(IElement col, TableBuilder b, Length? inherited)
    {
        int span = ReadSpan(col, "col", "span", TableNode.MaxColumns);
        AddColumnDefinitions(b, span, ReadWidth(col, "col") ?? inherited);
    }

    private static void AddColumnDefinitions(TableBuilder b, int span, Length? width)
    {
        for (int i = 0; i < span && b.ColumnDefinitions.Count < TableNode.MaxColumns; i++) b.ColumnDefinitions.Add(width);
    }

    private void WalkRowGroup(IElement group, TableBuilder b, int depth)
    {
        foreach (var child in group.ChildNodes)
        {
            if (_stopped) return;
            if (child is IElement e)
            {
                if (TooDeepInTable(e, depth + 1, b)) continue;
                if (e.LocalName == "tr") WalkRow(e, b, depth + 1);
                else Loose(b, () => Walk(e, depth + 1));
            }
            else if (child is IText text && !IsHtmlBlank(text.Data))
            {
                Loose(b, () => Walk(text, depth + 1));
            }
        }
    }

    private void WalkRow(IElement tr, TableBuilder b, int depth)
    {
        ReportUnreadAttributes(tr, "tr");
        b.Row++;
        b.Column = 0;
        if (b.Row == TableNode.MaxRows)
        {
            Limit("MaxTableRows", "A table exceeds the maximum number of rows.", "Cells in the extra rows are merged into the last cell; the text is kept.");
        }

        var style = new ResolvedStyle();
        var row = new RowProps
        {
            Background = ReadBackground(tr),
            Align = _normalizer.AlignAttribute("tr", tr.GetAttribute),
            VAlign = ReadVAlign(tr, "tr"),
        };
        _styles.ApplyStyleAttribute(tr.GetAttribute("style"), ElementClass.Cell, style);
        row.Background = style.Box.Background ?? row.Background;
        row.Align = style.Align ?? row.Align;
        row.VAlign = style.VAlign ?? row.VAlign;
        IgnoreCellOnlyStyle(style, "tr", width: true, verticalAlign: false);

        WithFormat(style.Text, () =>
        {
            foreach (var child in tr.ChildNodes)
            {
                if (_stopped) return;
                if (child is IElement e)
                {
                    if (TooDeepInTable(e, depth + 1, b)) continue;
                    if (e.LocalName is "td" or "th") WalkCell(e, b, row, depth + 1);
                    else Loose(b, () => Walk(e, depth + 1));
                }
                else if (child is IText text && !IsHtmlBlank(text.Data))
                {
                    Loose(b, () => Walk(text, depth + 1));
                }
            }
        });
    }

    private void WalkCell(IElement td, TableBuilder b, RowProps row, int depth)
    {
        string name = td.LocalName;
        ReportUnreadAttributes(td, name);
        bool header = name == "th";
        int colspan = ReadSpan(td, name, "colspan", TableNode.MaxColumns);
        int rowspan = ReadSpan(td, name, "rowspan", TableNode.MaxRowSpan);

        var style = new ResolvedStyle();
        var valign = ReadVAlign(td, name) ?? row.VAlign;
        Length? width = ReadWidth(td, name);
        string? background = ReadBackground(td) ?? row.Background;
        var align = _normalizer.AlignAttribute(name, td.GetAttribute);
        _styles.ApplyStyleAttribute(td.GetAttribute("style"), ElementClass.Cell, style);
        valign = style.VAlign ?? valign;
        background = style.Box.Background ?? background;
        if (style.Box.Width != null) width = ToPoints(style.Box.Width.Value);
        align = style.Align ?? align;
        var contentAlign = align ?? (header ? TextAlign.Center : row.Align) ?? b.DefaultAlign;
        if (header && style.Text.Bold == null) style.Text.Bold = true;

        // Les cellules en trop sont repliées dans la dernière : le texte reste, la grille reste bornée.
        int gridRow = Math.Min(b.Row, TableNode.MaxRows - 1); // aucune cellule au-delà de la dernière ligne autorisée
        string? foldReason = null;
        if (b.Last != null && b.Table.Cells.Count >= b.MaxCells) foldReason = nameof(HtmlParseOptions.MaxTableCells);
        else if (b.Last != null && b.Row >= TableNode.MaxRows) foldReason = "MaxTableRows";

        int column = b.Column;
        while (foldReason == null && b.Occupied(column, gridRow)) column++;
        if (foldReason == null && column >= TableNode.MaxColumns && b.Last != null) foldReason = "MaxTableColumns";

        if (foldReason != null)
        {
            Limit(foldReason, "A table exceeds the configured size.", "The content of the extra cells is merged into the last cell; the text is kept.");
            WalkCellContent(td, b.Last!.Blocks, contentAlign, style.Text, depth);
            return;
        }

        int fit = 1;
        bool limited = false;
        while (fit < colspan)
        {
            if (column + fit >= TableNode.MaxColumns) { limited = true; break; }
            if (b.Occupied(column + fit, gridRow)) break;
            fit++;
        }

        if (fit < colspan)
        {
            if (limited) Limit("colspan", "A colspan exceeds the maximum number of columns.", "The colspan is reduced; the text is kept.");
            else
            {
                _diagnostics.Add(
                    HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.TextDegradation, "colspan-overlap",
                    "A colspan would overlap a cell spanning from a previous row.", "The colspan is reduced to the free columns; the text is kept.");
            }
        }

        if (!Count()) return;

        var cell = new TableCellNode
        {
            Row = gridRow,
            Column = column,
            ColSpan = fit,
            RowSpan = rowspan,
            Header = header,
            VAlign = valign,
            Background = background,
            Width = width,
        };
        cell.Padding.Top = CellInset(style.Box.PaddingTop);
        cell.Padding.Right = CellInset(style.Box.PaddingRight);
        cell.Padding.Bottom = CellInset(style.Box.PaddingBottom);
        cell.Padding.Left = CellInset(style.Box.PaddingLeft);
        if (cell.Padding.Top > MaxCellPaddingPoints || cell.Padding.Right > MaxCellPaddingPoints
            || cell.Padding.Bottom > MaxCellPaddingPoints || cell.Padding.Left > MaxCellPaddingPoints)
        {
            cell.Padding.Top = Cap(cell.Padding.Top);
            cell.Padding.Right = Cap(cell.Padding.Right);
            cell.Padding.Bottom = Cap(cell.Padding.Bottom);
            cell.Padding.Left = Cap(cell.Padding.Left);
            _diagnostics.Add(
                HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.UnsupportedStyle, "padding:out-of-range",
                $"A cell padding is above the supported maximum of {MaxCellPaddingPoints} pt.", "The padding is clamped.");
        }

        for (int i = column; i < column + fit; i++)
        {
            while (b.Until.Count <= i) b.Until.Add(-1);
            b.Until[i] = gridRow + rowspan - 1;
        }

        b.Column = column + fit;
        b.Last = cell;
        b.Table.Cells.Add(cell);
        WalkCellContent(td, cell.Blocks, contentAlign, style.Text, depth);
    }

    /// <summary>Contenu d'une cellule : pile de blocs propre, aucun paragraphe ni style ouvert ne passe d'une cellule à l'autre.</summary>
    private void WalkCellContent(IElement td, List<BlockNode> target, TextAlign? align, TextFormat format, int depth)
    {
        Flush();
        var savedTarget = _target;
        var savedAlign = _align;
        bool savedTight = _tight;
        var savedBuilder = _listBuilder;
        _target = target;
        _align = align;
        _tight = false;
        _listBuilder = null;

        WithFormat(format, () => WalkChildren(td, depth));
        Flush();

        _target = savedTarget;
        _align = savedAlign;
        _tight = savedTight;
        _listBuilder = savedBuilder;
    }

    private static void FinishTable(TableBuilder b)
    {
        var table = b.Table;
        int totalRows = Math.Min(b.Row + 1, TableNode.MaxRows);
        foreach (var cell in table.Cells)
        {
            cell.RowSpan = Math.Max(1, Math.Min(cell.RowSpan, totalRows - cell.Row));
            table.Rows = Math.Max(table.Rows, cell.Row + cell.RowSpan);
            table.Columns = Math.Max(table.Columns, cell.Column + cell.ColSpan);
        }

        for (int i = 0; i < table.Columns; i++)
        {
            Length? width = i < b.ColumnDefinitions.Count ? b.ColumnDefinitions[i] : null;
            if (width == null)
            {
                foreach (var cell in table.Cells)
                {
                    if (cell.Column == i && cell.ColSpan == 1 && cell.Width != null)
                    {
                        width = cell.Width;
                        break;
                    }
                }
            }

            table.ColumnWidths.Add(width);
        }
    }

    /// <summary>Table trop profonde ou pièce de table égarée : chaque cellule devient des paragraphes, le texte est conservé.</summary>
    private void FlattenTable(IElement element, int depth)
    {
        Flush();
        foreach (var child in element.ChildNodes)
        {
            if (_stopped) return;
            if (child is IElement e)
            {
                if (e.LocalName == "col") continue;
                if (LegacyNormalizer.IsTableElement(e.LocalName) && depth + 1 <= _options.MaxDepth)
                {
                    Flush();
                    FlattenTable(e, depth + 1);
                    Flush();
                    continue;
                }
            }

            Walk(child, depth + 1);
        }

        Flush();
    }

    private static Length ToPoints(Length length) =>
        length.Unit == LengthUnit.Em ? new Length(length.Value * 12f, LengthUnit.Point) : length;

    private static float? Cap(float? points) => points == null ? null : Math.Min(points.Value, MaxCellPaddingPoints);

    private static float? CellInset(Length? length) =>
        length == null || length.Value.Unit == LengthUnit.Percent ? null : ToPoints(length.Value).Value;

    private void IgnoreCellOnlyStyle(ResolvedStyle style, string element, bool width, bool verticalAlign)
    {
        if (verticalAlign && style.VAlign != null)
        {
            _diagnostics.Add(
                HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.UnsupportedStyle, "vertical-align",
                $"Vertical alignment only applies to table rows and cells, not to '{element}'.", "The declaration is ignored and the text is kept.");
        }

        var box = style.Box;
        if (box.PaddingTop != null || box.PaddingRight != null || box.PaddingBottom != null || box.PaddingLeft != null)
        {
            _diagnostics.Add(
                HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.UnsupportedStyle, "padding",
                $"Padding only applies to table cells, not to '{element}'.", "The declaration is ignored and the text is kept.");
        }

        if (width && box.Width != null)
        {
            _diagnostics.Add(
                HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.UnsupportedStyle, "width",
                $"Width does not apply to '{element}'.", "The declaration is ignored and the text is kept.");
        }
    }

    private void Invalid(string element, string attribute, string message) =>
        _diagnostics.Add(
            HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.UnsupportedAttribute, element + "[" + attribute + "]",
            message, "The attribute is ignored.");

    private void OutOfRange(string construction) =>
        _diagnostics.Add(
            HtmlDiagnosticSeverity.Warning, HtmlDiagnosticCode.UnsupportedAttribute, construction + ":out-of-range",
            "The value is above the supported maximum.", "The value is clamped.");

    /// <summary>Entier ou décimal non négatif en pixels (unité <c>px</c> facultative), converti en points et plafonné.</summary>
    private static bool TryPixels(string text, float maxPixels, out float points, out bool clamped)
    {
        points = 0;
        clamped = false;
        if (!StyleInterpreter.TryNumberWithUnit(text.Trim().ToLowerInvariant(), out float number, out string unit)
            || number < 0 || (unit.Length != 0 && unit != "px"))
        {
            return false;
        }

        if (number > maxPixels)
        {
            number = maxPixels;
            clamped = true;
        }

        points = number * PixelToPoint;
        return true;
    }

    private Length? ReadWidth(IElement element, string name)
    {
        string? raw = element.GetAttribute("width");
        if (raw == null) return null;

        if (!StyleInterpreter.TryNumberWithUnit(raw.Trim().ToLowerInvariant(), out float number, out string unit)
            || number <= 0 || (unit.Length != 0 && unit != "px" && unit != "%") || (unit == "%" && number > 100))
        {
            Invalid(name, "width", "The width must be a positive number of pixels or a percentage up to 100%.");
            return null;
        }

        if (unit == "%") return new Length(number, LengthUnit.Percent);

        float points = number * PixelToPoint;
        if (points > StyleInterpreter.MaxWidth)
        {
            points = StyleInterpreter.MaxWidth;
            OutOfRange(name + "[width]");
        }

        return new Length(points, LengthUnit.Point);
    }

    private string? ReadBackground(IElement element)
    {
        string? raw = element.GetAttribute("bgcolor");
        return raw != null && _styles.TryColor("bgcolor", raw, legacyAttribute: true, out string hex) ? hex : null;
    }

    private CellVAlign? ReadVAlign(IElement element, string name)
    {
        string? raw = element.GetAttribute("valign");
        if (raw == null) return null;
        if (StyleInterpreter.TryVerticalAlign(raw, out CellVAlign align)) return align;

        Invalid(name, "valign", "The vertical alignment must be top, middle or bottom.");
        return null;
    }

    /// <summary>Lit un <c>colspan</c>, <c>rowspan</c> ou <c>span</c> : entier de 1 à <paramref name="max"/>, sinon 1 ou plafond, avec diagnostic.</summary>
    private int ReadSpan(IElement element, string name, string attribute, int max)
    {
        string? raw = element.GetAttribute(attribute);
        if (raw == null) return 1;

        string value = raw.Trim();
        bool digits = value.Length > 0;
        foreach (char c in value)
        {
            if (c < '0' || c > '9') digits = false;
        }

        int number = 0;
        if (digits && !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number)) number = int.MaxValue;

        if (number < 1)
        {
            Invalid(name, attribute, $"The {attribute} must be a positive integer.");
            return 1;
        }

        if (number > max)
        {
            Limit(attribute == "span" ? name + "[span]" : attribute, $"The {attribute} exceeds the supported maximum of {max}.", "The value is reduced; the text is kept.");
            return max;
        }

        return number;
    }
}
