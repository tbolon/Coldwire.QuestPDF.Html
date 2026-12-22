namespace Coldwire.QuestPDF.Html;

/// <summary>
/// Sévérité d'un diagnostic.
/// </summary>
public enum HtmlDiagnosticSeverity
{
    /// <summary>Normalisation sans perte de texte visible.</summary>
    Info,

    /// <summary>Perte locale récupérable.</summary>
    Warning,

    /// <summary>Dégradation plus grave (limite dépassée, contenu tronqué).</summary>
    Error,
}

/// <summary>
/// Famille stable d'anomalie.
/// </summary>
public enum HtmlDiagnosticCode
{
    /// <summary>Balise non prise en charge par le profil ; son texte est conservé.</summary>
    UnsupportedElement,

    /// <summary>Attribut non pris en charge, ignoré.</summary>
    UnsupportedAttribute,

    /// <summary>Contenu non visible ou non rendu, omis (script, style…).</summary>
    OmittedContent,

    /// <summary>Image non rendue.</summary>
    ImageSkipped,

    /// <summary>Une limite configurée a été dépassée.</summary>
    LimitExceeded,

    /// <summary>Lien refusé (schéma non autorisé, URL relative ou invalide) ; le texte est conservé sans lien.</summary>
    LinkRejected,

    /// <summary>Déclaration de style ignorée (propriété ou valeur non prise en charge) ; le texte est conservé.</summary>
    UnsupportedStyle,

    /// <summary>Mise en forme simplifiée sans perte de texte (par exemple retrait de liste plafonné).</summary>
    TextDegradation,
}

/// <summary>
/// Décrit une perte locale, une normalisation ou une construction ignorée.
/// </summary>
/// <remarks>
/// Les diagnostics identiques (même code et même construction) sont regroupés ;
/// <see cref="Count"/> donne le nombre d'occurrences. Un diagnostic ne signifie pas que le rendu a échoué.
/// </remarks>
public sealed class HtmlDiagnostic
{
    internal HtmlDiagnostic(
        HtmlDiagnosticSeverity severity,
        HtmlDiagnosticCode code,
        string construction,
        string message,
        string action)
    {
        Severity = severity;
        Code = code;
        Construction = construction;
        Message = message;
        Action = action;
        Count = 1;
    }

    /// <summary>Sévérité.</summary>
    public HtmlDiagnosticSeverity Severity { get; }

    /// <summary>Famille stable de l'anomalie.</summary>
    public HtmlDiagnosticCode Code { get; }

    /// <summary>Construction concernée (nom de balise, nom de limite…).</summary>
    public string Construction { get; }

    /// <summary>Description lisible, non contractuelle.</summary>
    public string Message { get; }

    /// <summary>Action appliquée, non contractuelle.</summary>
    public string Action { get; }

    /// <summary>Nombre d'occurrences regroupées.</summary>
    public int Count { get; internal set; }
}
