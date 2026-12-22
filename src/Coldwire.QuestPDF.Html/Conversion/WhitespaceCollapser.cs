using Coldwire.QuestPDF.Html.Model;

namespace Coldwire.QuestPDF.Html.Conversion;

/// <summary>
/// Collapsing des espaces HTML sur l'arbre d'un paragraphe : espace, tab, CR, LF, FF.
/// U+00A0 n'est jamais touché. Un nœud blanc entre deux inlines reste une espace.
/// </summary>
internal static class WhitespaceCollapser
{
    private sealed class State
    {
        public bool AtLineStart = true;
        public bool PrevSpace;
        public TextNode? LastText;
    }

    /// <summary>Collapse puis élague ; retourne false si le paragraphe est vide et doit disparaître.</summary>
    public static bool Normalize(ParagraphNode paragraph)
    {
        if (paragraph.Preserve) return NormalizePreserved(paragraph);

        var state = new State();
        Collapse(paragraph.Children, state);
        TrimTrailingSpace(state);
        Prune(paragraph.Children);

        if (!HasText(paragraph.Children))
        {
            bool hadBreak = HasBreak(paragraph.Children);
            paragraph.Children.Clear();
            if (!hadBreak) return false;

            // <p><br></p> : une ligne vide, comme un navigateur.
            paragraph.Children.Add(new BreakNode());
            return true;
        }

        while (RemoveTrailingBreak(paragraph.Children))
        {
        }

        return true;
    }

    /// <summary>
    /// Texte préformaté : espaces et sauts de ligne conservés, tabulations ramenées à quatre espaces,
    /// un seul saut de ligne final retiré (comme un navigateur).
    /// </summary>
    private static bool NormalizePreserved(ParagraphNode paragraph)
    {
        ExpandTabs(paragraph.Children);
        Prune(paragraph.Children);
        TrimOneTrailingNewline(paragraph.Children);
        Prune(paragraph.Children);
        return paragraph.Children.Count > 0;
    }

    private static void ExpandTabs(List<InlineNode> nodes)
    {
        foreach (var node in nodes)
        {
            if (node is TextNode t) t.Text = t.Text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\t", "    ");
            else if (node is WrapperNode w) ExpandTabs(w.Children);
        }
    }

    private static bool TrimOneTrailingNewline(List<InlineNode> nodes)
    {
        for (int i = nodes.Count - 1; i >= 0; i--)
        {
            switch (nodes[i])
            {
                case TextNode t when t.Text.Length > 0:
                    if (t.Text.EndsWith("\n", StringComparison.Ordinal)) t.Text = t.Text.Substring(0, t.Text.Length - 1);
                    return true;
                case WrapperNode w:
                    if (TrimOneTrailingNewline(w.Children)) return true;
                    break;
                default:
                    return true;
            }
        }

        return false;
    }

    private static void Collapse(List<InlineNode> nodes, State state)
    {
        foreach (var node in nodes)
        {
            switch (node)
            {
                case TextNode text:
                    text.Text = CollapseText(text.Text, state, text);
                    break;
                case BreakNode:
                    TrimTrailingSpace(state);
                    state.AtLineStart = true;
                    state.PrevSpace = false;
                    state.LastText = null;
                    break;
                case WrapperNode style:
                    Collapse(style.Children, state);
                    break;
            }
        }
    }

    private static string CollapseText(string input, State state, TextNode owner)
    {
        var chars = new char[input.Length];
        int n = 0;
        foreach (char c in input)
        {
            if (IsHtmlSpace(c))
            {
                if (state.AtLineStart || state.PrevSpace) continue;
                chars[n++] = ' ';
                state.PrevSpace = true;
            }
            else
            {
                chars[n++] = c;
                state.PrevSpace = false;
                state.AtLineStart = false;
            }
        }

        if (n > 0) state.LastText = owner;
        return new string(chars, 0, n);
    }

    private static void TrimTrailingSpace(State state)
    {
        if (state.PrevSpace && state.LastText != null && state.LastText.Text.EndsWith(" ", StringComparison.Ordinal))
        {
            state.LastText.Text = state.LastText.Text.Substring(0, state.LastText.Text.Length - 1);
        }

        state.PrevSpace = false;
    }

    private static bool IsHtmlSpace(char c) => c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '\f';

    private static void Prune(List<InlineNode> nodes)
    {
        // Une seule passe : retire les nœuds vides et fusionne les nœuds texte adjacents
        // (balises ignorées, entités, etc.) sans concaténation répétée.
        int write = 0;
        System.Text.StringBuilder? merged = null;
        TextNode? head = null;
        for (int read = 0; read < nodes.Count; read++)
        {
            var node = nodes[read];
            if (node is WrapperNode s)
            {
                Prune(s.Children);
                if (s.Children.Count == 0) continue;
            }

            if (node is TextNode t)
            {
                if (t.Text.Length == 0) continue;
                if (head == null)
                {
                    head = t;
                    nodes[write++] = t;
                }
                else
                {
                    merged ??= new System.Text.StringBuilder(head.Text);
                    merged.Append(t.Text);
                }

                continue;
            }

            if (merged != null) { head!.Text = merged.ToString(); merged = null; }
            head = null;
            nodes[write++] = node;
        }

        if (merged != null) head!.Text = merged.ToString();
        if (write < nodes.Count) nodes.RemoveRange(write, nodes.Count - write);
    }

    private static bool HasText(List<InlineNode> nodes)
    {
        foreach (var node in nodes)
        {
            if (node is TextNode || (node is WrapperNode s && HasText(s.Children))) return true;
        }

        return false;
    }

    private static bool HasBreak(List<InlineNode> nodes)
    {
        foreach (var node in nodes)
        {
            if (node is BreakNode || (node is WrapperNode s && HasBreak(s.Children))) return true;
        }

        return false;
    }

    private static bool RemoveTrailingBreak(List<InlineNode> nodes)
    {
        if (nodes.Count == 0) return false;
        switch (nodes[nodes.Count - 1])
        {
            case BreakNode:
                nodes.RemoveAt(nodes.Count - 1);
                return true;
            case WrapperNode s:
                bool removed = RemoveTrailingBreak(s.Children);
                if (s.Children.Count == 0) nodes.RemoveAt(nodes.Count - 1);
                return removed;
            default:
                return false;
        }
    }
}
