using System.Text;

namespace Coldwire.QuestPDF.Html.Model;

/// <summary>Représentation textuelle compacte de l'arbre, utilisée par les tests.</summary>
internal static class TreeDump
{
    public static void Write(StringBuilder sb, BlockNode block)
    {
        switch (block)
        {
            case ParagraphNode paragraph:
                sb.Append(paragraph.Preserve ? "pre" : "p");
                var flags = new List<string>();
                if (paragraph.Align != null) flags.Add("align=" + paragraph.Align.Value.ToString().ToLowerInvariant());
                if (paragraph.Tight) flags.Add("tight");
                if (flags.Count > 0) sb.Append('[').Append(string.Join(",", flags)).Append(']');
                sb.Append('(');
                WriteList(sb, paragraph.Children);
                sb.Append(')');
                break;
            case ListNode list:
                sb.Append(list.Ordered ? "ol" : "ul");
                if (list.Ordered && list.Start != 1) sb.Append('[').Append(list.Start).Append(']');
                sb.Append('(');
                for (int i = 0; i < list.Items.Count; i++)
                {
                    if (i > 0) sb.Append(' ');
                    sb.Append("li(");
                    WriteBlocks(sb, list.Items[i].Blocks);
                    sb.Append(')');
                }

                sb.Append(')');
                break;
            case BoxNode box:
                sb.Append("box[").Append(BoxTokens(box.Format)).Append("](");
                WriteBlocks(sb, box.Blocks);
                sb.Append(')');
                break;
            case RuleNode:
                sb.Append("hr");
                break;
            case TableNode table:
                WriteTable(sb, table);
                break;
        }
    }

    private static void WriteTable(StringBuilder sb, TableNode table)
    {
        sb.Append("table[cols=").Append(table.Columns).Append(" rows=").Append(table.Rows);
        if (table.Border != null) sb.Append(" border=").Append(new Length(table.Border.Value, LengthUnit.Point));
        if (table.CellPadding != null) sb.Append(" cp=").Append(new Length(table.CellPadding.Value, LengthUnit.Point));
        if (table.Background != null) sb.Append(" bg=").Append(table.Background);
        if (table.Width != null) sb.Append(" w=").Append(table.Width.Value);
        if (table.Align != null) sb.Append(" align=").Append(table.Align.Value.ToString().ToLowerInvariant());
        if (table.ColumnWidths.Any(w => w != null))
        {
            sb.Append(" cw=").Append(string.Join("/", table.ColumnWidths.Select(w => w == null ? "-" : w.Value.ToString())));
        }

        sb.Append("](");
        bool first = true;
        if (table.Caption.Count > 0)
        {
            sb.Append("caption(");
            WriteBlocks(sb, table.Caption);
            sb.Append(')');
            first = false;
        }

        foreach (var cell in table.Cells)
        {
            if (!first) sb.Append(' ');
            first = false;
            sb.Append("cell[r").Append(cell.Row).Append('c').Append(cell.Column);
            if (cell.ColSpan != 1) sb.Append(" cs=").Append(cell.ColSpan);
            if (cell.RowSpan != 1) sb.Append(" rs=").Append(cell.RowSpan);
            if (cell.Header) sb.Append(" th");
            if (cell.VAlign != null) sb.Append(" va=").Append(cell.VAlign.Value.ToString().ToLowerInvariant());
            if (cell.Background != null) sb.Append(" bg=").Append(cell.Background);
            if (cell.Width != null) sb.Append(" w=").Append(cell.Width.Value);
            if (!cell.Padding.IsEmpty) sb.Append(" pad=").Append(InsetTokens(cell.Padding));
            sb.Append("](");
            WriteBlocks(sb, cell.Blocks);
            sb.Append(')');
        }

        sb.Append(')');
    }

    private static string InsetTokens(CellInsets p)
    {
        string Pt(float? v) => v == null ? "-" : new Length(v.Value, LengthUnit.Point).ToString();
        if (p.Top != null && p.Top == p.Right && p.Top == p.Bottom && p.Top == p.Left) return Pt(p.Top);
        return Pt(p.Top) + "/" + Pt(p.Right) + "/" + Pt(p.Bottom) + "/" + Pt(p.Left);
    }

    private static string BoxTokens(BoxFormat f)
    {
        var tokens = new List<string>();
        if (f.Background != null) tokens.Add("bg=" + f.Background);
        Add(tokens, "mt", f.MarginTop);
        Add(tokens, "mr", f.MarginRight);
        Add(tokens, "mb", f.MarginBottom);
        Add(tokens, "ml", f.MarginLeft);
        Add(tokens, "pt", f.PaddingTop);
        Add(tokens, "pr", f.PaddingRight);
        Add(tokens, "pb", f.PaddingBottom);
        Add(tokens, "pl", f.PaddingLeft);
        Add(tokens, "w", f.Width);
        return string.Join(" ", tokens);
    }

    private static void Add(List<string> tokens, string key, Length? length)
    {
        if (length != null) tokens.Add(key + "=" + length.Value);
    }

    private static void WriteBlocks(StringBuilder sb, List<BlockNode> blocks)
    {
        for (int i = 0; i < blocks.Count; i++)
        {
            if (i > 0) sb.Append(' ');
            Write(sb, blocks[i]);
        }
    }

    private static string FormatName(TextFormat f)
    {
        // Les formats à une seule propriété prennent le nom de la balise canonique.
        if (f.Bold == true && f.Italic == null && f.Underline == null && f.Strike == null && f.Color == null && f.Background == null && f.Size == null && f.Family == null && f.Script == null) return "strong";
        if (f.Italic == true && f.Bold == null && f.Underline == null && f.Strike == null && f.Color == null && f.Background == null && f.Size == null && f.Family == null && f.Script == null) return "em";
        if (f.Underline == true && f.Bold == null && f.Italic == null && f.Strike == null && f.Color == null && f.Background == null && f.Size == null && f.Family == null && f.Script == null) return "u";
        if (f.Strike == true && f.Bold == null && f.Italic == null && f.Underline == null && f.Color == null && f.Background == null && f.Size == null && f.Family == null && f.Script == null) return "s";
        if (f.Script == TextScript.Subscript && f.Bold == null && f.Italic == null && f.Underline == null && f.Strike == null && f.Color == null && f.Background == null && f.Size == null && f.Family == null) return "sub";
        if (f.Script == TextScript.Superscript && f.Bold == null && f.Italic == null && f.Underline == null && f.Strike == null && f.Color == null && f.Background == null && f.Size == null && f.Family == null) return "sup";
        if (f.Color != null && f.Bold == null && f.Italic == null && f.Underline == null && f.Strike == null && f.Background == null && f.Size == null && f.Family == null && f.Script == null) return "color[" + f.Color + "]";

        var tokens = new List<string>();
        Flag(tokens, "b", f.Bold);
        Flag(tokens, "i", f.Italic);
        Flag(tokens, "u", f.Underline);
        Flag(tokens, "s", f.Strike);
        if (f.Color != null) tokens.Add("color=" + f.Color);
        if (f.Background != null) tokens.Add("bg=" + f.Background);
        if (f.Size != null) tokens.Add("size=" + f.Size.Value);
        if (f.Family != null) tokens.Add("family=" + f.Family);
        if (f.Script != null) tokens.Add(f.Script == TextScript.Subscript ? "sub" : f.Script == TextScript.Superscript ? "sup" : "normal");
        return "fmt[" + string.Join(" ", tokens) + "]";
    }

    private static void Flag(List<string> tokens, string name, bool? value)
    {
        if (value != null) tokens.Add((value.Value ? string.Empty : "!") + name);
    }

    private static void WriteList(StringBuilder sb, List<InlineNode> nodes)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (i > 0) sb.Append(' ');
            switch (nodes[i])
            {
                case TextNode t:
                    sb.Append('"').Append(t.Text.Replace("\u00A0", "\\u00A0").Replace("\n", "\\n")).Append('"');
                    break;
                case BreakNode:
                    sb.Append("br");
                    break;
                case WrapperNode w:
                    sb.Append(w switch
                    {
                        StyleNode { Style: InlineStyle.Bold } => "strong",
                        StyleNode { Style: InlineStyle.Italic } => "em",
                        StyleNode => "u",
                        ColorNode c => "color[" + c.Hex + "]",
                        LinkNode l => "a[" + l.Url + "]",
                        FormatNode f => FormatName(f.Format),
                        _ => "?",
                    }).Append('(');
                    WriteList(sb, w.Children);
                    sb.Append(')');
                    break;
            }
        }
    }
}
