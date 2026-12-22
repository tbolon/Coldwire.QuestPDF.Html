using System.Text;

namespace Coldwire.QuestPDF.Html.Model;

/// <summary>Représentation textuelle compacte de l'arbre, utilisée par les tests.</summary>
internal static class TreeDump
{
    public static void Write(StringBuilder sb, ParagraphNode paragraph)
    {
        sb.Append("p(");
        WriteList(sb, paragraph.Children);
        sb.Append(')');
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
                case StyleNode s:
                    sb.Append(s.Style switch
                    {
                        InlineStyle.Bold => "strong",
                        InlineStyle.Italic => "em",
                        _ => "u",
                    }).Append('(');
                    WriteList(sb, s.Children);
                    sb.Append(')');
                    break;
            }
        }
    }
}
