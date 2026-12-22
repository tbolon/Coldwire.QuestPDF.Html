using System.Text;
using Coldwire.QuestPDF.Html.Conversion;
using Coldwire.QuestPDF.Html.Model;

namespace Coldwire.QuestPDF.Html;

/// <summary>
/// Résultat d'analyse d'un fragment HTML, réutilisable pour plusieurs rendus.
/// </summary>
/// <remarks>L'instance est immuable après <see cref="Parse"/> et peut être lue depuis plusieurs threads.</remarks>
public sealed class HtmlDocumentModel
{
    internal HtmlDocumentModel(IReadOnlyList<ParagraphNode> blocks, IReadOnlyList<HtmlDiagnostic> diagnostics)
    {
        Blocks = blocks;
        Diagnostics = diagnostics;
    }

    internal IReadOnlyList<ParagraphNode> Blocks { get; }

    /// <summary>Diagnostics regroupés, dans l'ordre de première occurrence.</summary>
    public IReadOnlyList<HtmlDiagnostic> Diagnostics { get; }

    /// <summary>
    /// Analyse un fragment HTML. Une chaîne vide donne un modèle vide.
    /// </summary>
    /// <param name="html">Fragment HTML, sans <c>&lt;html&gt;</c> ni <c>&lt;body&gt;</c>.</param>
    /// <param name="options">Options ; null utilise les valeurs par défaut.</param>
    /// <exception cref="ArgumentNullException"><paramref name="html"/> est null.</exception>
    public static HtmlDocumentModel Parse(string html, HtmlParseOptions? options = null)
    {
        if (html == null) throw new ArgumentNullException(nameof(html));
        return HtmlConverter.Convert(html, options ?? new HtmlParseOptions());
    }

    internal string ToTreeString()
    {
        var sb = new StringBuilder();
        foreach (var block in Blocks)
        {
            if (sb.Length > 0) sb.Append(' ');
            TreeDump.Write(sb, block);
        }

        return sb.ToString();
    }
}
