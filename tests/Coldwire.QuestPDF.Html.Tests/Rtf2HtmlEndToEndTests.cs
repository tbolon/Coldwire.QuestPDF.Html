using Coldwire.Rtf2Html;

namespace Coldwire.QuestPDF.Html.Tests;

/// <summary>Consomme la sortie du paquet NuGet Coldwire.Rtf2Html. Contenu inventé.</summary>
public class Rtf2HtmlEndToEndTests
{
    private const string Rtf =
        @"{\rtf1\ansi\deff0{\fonttbl{\f0 Arial;}}\f0\fs24 Bonjour {\b gras} {\i italique} {\ul souligne}.\par " +
        @"Seconde ligne\line apr\'e8s un saut, accents : \'e9\'e0\'fc et {\b\i gras italique}.\par}";

    [Fact]
    public void Rtf_output_is_consumed_without_loss()
    {
        var rtf = RtfConverter.ToHtml(Rtf);
        Assert.Empty(rtf.Diagnostics);

        var model = HtmlDocumentModel.Parse(rtf.Html);
        Assert.Empty(model.Diagnostics);

        var tree = model.ToTreeString();
        Assert.Contains("strong(\"gras\")", tree);
        Assert.Contains("em(\"italique\")", tree);
        Assert.Contains("u(\"souligne\")", tree);
        Assert.Contains("après un saut", tree);
        Assert.Contains("éàü", tree);
        Assert.Contains("\"Bonjour \" strong(\"gras\") \" \" em(\"italique\")", tree);
    }

    [Fact]
    public void Rtf_output_renders_to_a_snapshot() =>
        SnapshotHelper.Verify(
            nameof(Rtf_output_renders_to_a_snapshot),
            c => c.Html(RtfConverter.ToHtml(Rtf).Html));
}
