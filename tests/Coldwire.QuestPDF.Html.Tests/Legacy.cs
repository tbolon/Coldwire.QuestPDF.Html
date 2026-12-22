namespace Coldwire.QuestPDF.Html.Tests;

/// <summary>Aides communes aux tests du profil LegacyIE.</summary>
internal static class Legacy
{
    public static HtmlDocumentModel Parse(string html, HtmlDiagnosticSeverity minimum = HtmlDiagnosticSeverity.Warning) =>
        HtmlDocumentModel.Parse(html, new HtmlParseOptions { Profile = HtmlProfile.LegacyIE, MinimumDiagnosticSeverity = minimum });

    public static string Tree(string html) => Parse(html).ToTreeString();

    /// <summary>Diagnostics sous la forme <c>Code:construction:count</c>.</summary>
    public static string[] Diags(HtmlDocumentModel model) =>
        model.Diagnostics.Select(d => $"{d.Code}:{d.Construction}:{d.Count}").ToArray();

    public static string[] Diags(string html) => Diags(Parse(html));
}
