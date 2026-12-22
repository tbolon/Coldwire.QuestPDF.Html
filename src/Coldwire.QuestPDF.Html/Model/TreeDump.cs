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
                sb.Append("p(");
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
        }
    }

    private static void WriteBlocks(StringBuilder sb, List<BlockNode> blocks)
    {
        for (int i = 0; i < blocks.Count; i++)
        {
            if (i > 0) sb.Append(' ');
            Write(sb, blocks[i]);
        }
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
                        _ => "?",
                    }).Append('(');
                    WriteList(sb, w.Children);
                    sb.Append(')');
                    break;
            }
        }
    }
}
