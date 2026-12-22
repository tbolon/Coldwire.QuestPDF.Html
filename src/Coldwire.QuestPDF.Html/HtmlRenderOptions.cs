namespace Coldwire.QuestPDF.Html;

/// <summary>
/// Options de rendu QuestPDF.
/// </summary>
public sealed class HtmlRenderOptions
{
    /// <summary>Police par défaut ; null conserve celle du contexte QuestPDF.</summary>
    public string? DefaultFontFamily { get; set; }

    /// <summary>Taille de police par défaut en points ; null conserve celle du contexte QuestPDF.</summary>
    public float? DefaultFontSize { get; set; }

    /// <summary>Espace vertical entre deux items de liste, en points. Par défaut 2.</summary>
    public float ListItemSpacing { get; set; } = 2f;

    /// <summary>Espace vertical entre deux paragraphes, en points. Par défaut 6.</summary>
    public float ParagraphSpacing { get; set; } = 6f;

    /// <summary>Options d'analyse utilisées par <c>Html(string)</c>.</summary>
    public HtmlParseOptions? ParseOptions { get; set; }
}
