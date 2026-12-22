namespace Coldwire.QuestPDF.Html;

/// <summary>
/// Profil HTML pris en charge.
/// </summary>
public enum HtmlProfile
{
    /// <summary>Profil A et paliers A1-A3 : <c>p</c>, <c>br</c>, <c>strong</c>, <c>em</c>, <c>u</c>, <c>ul</c>, <c>ol</c>, <c>li</c>, <c>a[href]</c> (http, https, mailto), <c>span[style=color:#RRGGBB]</c>. Le reste est ignoré, texte conservé.</summary>
    Strict,

    /// <summary>
    /// <see cref="Strict"/> plus le HTML hérité d'Internet Explorer (paliers B1, B2 et B3) : alias <c>b i s strike del font div center h1-h6 blockquote pre hr sub sup</c>,
    /// attribut <c>style</c> étendu, et tables (<c>table tr td th</c>, <c>colspan</c>, <c>rowspan</c>, attributs IE).
    /// </summary>
    LegacyIE,
}

/// <summary>
/// Options d'analyse du HTML.
/// </summary>
public sealed class HtmlParseOptions
{
    /// <summary>Profil. Par défaut <see cref="HtmlProfile.Strict"/>.</summary>
    public HtmlProfile Profile { get; set; } = HtmlProfile.Strict;

    /// <summary>Longueur maximale de l'entrée en caractères. Au-delà, l'entrée est tronquée. Par défaut 5 000 000.</summary>
    public int MaxInputLength { get; set; } = 5_000_000;

    /// <summary>Profondeur maximale d'éléments traitée. Au-delà, seul le texte est conservé. Par défaut 64.</summary>
    public int MaxDepth { get; set; } = 64;

    /// <summary>Nombre maximal de nœuds produits. Au-delà, le contenu est tronqué. Par défaut 500 000.</summary>
    public int MaxNodes { get; set; } = 500_000;

    /// <summary>Nombre maximal de cellules de table conservées par table (profil <see cref="HtmlProfile.LegacyIE"/>). Au-delà, le contenu des cellules suivantes est replié dans la dernière cellule. Par défaut 10 000.</summary>
    public int MaxTableCells { get; set; } = 10_000;

    /// <summary>Nombre maximal de diagnostics distincts conservés. Par défaut 100.</summary>
    public int MaxDiagnostics { get; set; } = 100;

    /// <summary>Sévérité minimale des diagnostics conservés. Par défaut <see cref="HtmlDiagnosticSeverity.Warning"/>.</summary>
    public HtmlDiagnosticSeverity MinimumDiagnosticSeverity { get; set; } = HtmlDiagnosticSeverity.Warning;

    /// <summary>Rappel appelé une fois par diagnostic regroupé, à la fin de l'analyse.</summary>
    public Action<HtmlDiagnostic>? OnDiagnostic { get; set; }
}
