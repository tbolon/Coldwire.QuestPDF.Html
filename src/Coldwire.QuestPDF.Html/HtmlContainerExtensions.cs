using Coldwire.QuestPDF.Html.Rendering;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace Coldwire.QuestPDF.Html;

/// <summary>
/// Extensions QuestPDF pour insérer du HTML.
/// </summary>
/// <remarks>
/// La bibliothèque ne configure jamais la licence QuestPDF : l'application doit définir
/// <c>QuestPDF.Settings.License</c>.
/// </remarks>
public static class HtmlContainerExtensions
{
    /// <summary>Analyse puis rend un fragment HTML dans le conteneur.</summary>
    /// <param name="container">Conteneur QuestPDF.</param>
    /// <param name="html">Fragment HTML (profil A et A1-A3 : <c>p br strong em u ul ol li a span</c>).</param>
    /// <param name="options">Options de rendu ; null utilise les valeurs par défaut.</param>
    /// <exception cref="ArgumentNullException"><paramref name="container"/> ou <paramref name="html"/> est null.</exception>
    public static void Html(this IContainer container, string html, HtmlRenderOptions? options = null)
    {
        if (container == null) throw new ArgumentNullException(nameof(container));
        if (html == null) throw new ArgumentNullException(nameof(html));

        container.Html(HtmlDocumentModel.Parse(html, options?.ParseOptions), options);
    }

    /// <summary>Rend un modèle déjà analysé dans le conteneur.</summary>
    /// <param name="container">Conteneur QuestPDF.</param>
    /// <param name="model">Modèle issu de <see cref="HtmlDocumentModel.Parse"/>.</param>
    /// <param name="options">Options de rendu ; null utilise les valeurs par défaut.</param>
    /// <exception cref="ArgumentNullException"><paramref name="container"/> ou <paramref name="model"/> est null.</exception>
    public static void Html(this IContainer container, HtmlDocumentModel model, HtmlRenderOptions? options = null)
    {
        if (container == null) throw new ArgumentNullException(nameof(container));
        if (model == null) throw new ArgumentNullException(nameof(model));

        container.Component(new HtmlComponent(model, options ?? new HtmlRenderOptions()));
    }
}
