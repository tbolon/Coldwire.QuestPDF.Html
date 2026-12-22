using System.Reflection;
using AngleSharp.Html.Parser;
using Coldwire.QuestPDF.Html.Model;

namespace Coldwire.QuestPDF.Html.Tests;

/// <summary>
/// Petit corpus de HTML de style Internet Explorer / MSHTML (balises en majuscules, <c>FONT</c>, attributs sans guillemets,
/// <c>&lt;P&gt;&amp;nbsp;&lt;/P&gt;</c>…). Contenu entièrement inventé.
/// </summary>
public class LegacyCorpusTests
{
    public static IEnumerable<object[]> Files() =>
        new[]
        {
            "bulletin-quartier", "compte-rendu-atelier", "fiche-recette", "message-court", "couleurs-et-tailles", "liens-et-listes", "planning-benevoles", "tableau-budget",
        }.Select(n => new object[] { n });

    private static string Load(string name)
    {
        var assembly = typeof(LegacyCorpusTests).Assembly;
        string resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith("." + name + ".html", StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!, System.Text.Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static string Squash(string text) => new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray());

    private static string ExpectedVisibleText(string html)
    {
        var document = new HtmlParser().ParseDocument("<html><body>" + html + "</body></html>");
        foreach (var e in document.QuerySelectorAll("script,style,head,title,template").ToList()) e.Remove();
        foreach (var img in document.QuerySelectorAll("img").ToList())
        {
            img.Parent!.ReplaceChild(document.CreateTextNode(img.GetAttribute("alt") ?? string.Empty), img);
        }

        return Squash(document.Body!.TextContent);
    }

    private static void CollectText(IEnumerable<BlockNode> blocks, System.Text.StringBuilder sb)
    {
        foreach (var block in blocks)
        {
            switch (block)
            {
                case ParagraphNode p: CollectText(p.Children, sb); break;
                case ListNode l:
                    foreach (var item in l.Items) CollectText(item.Blocks, sb);
                    break;
                case BoxNode b: CollectText(b.Blocks, sb); break;
                case TableNode t:
                    CollectText(t.Caption, sb);
                    foreach (var cell in t.Cells) CollectText(cell.Blocks, sb);
                    break;
            }
        }
    }

    private static void CollectText(IEnumerable<InlineNode> nodes, System.Text.StringBuilder sb)
    {
        foreach (var node in nodes)
        {
            if (node is TextNode t) sb.Append(t.Text);
            else if (node is WrapperNode w) CollectText(w.Children, sb);
        }
    }

    private static string ModelText(HtmlDocumentModel model)
    {
        var sb = new System.Text.StringBuilder();
        CollectText(model.Blocks, sb);
        return Squash(sb.ToString());
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Visible_text_is_preserved_in_both_profiles(string name)
    {
        string html = Load(name);
        string expected = ExpectedVisibleText(html);
        Assert.NotEmpty(expected);
        Assert.Equal(expected, ModelText(HtmlDocumentModel.Parse(html)));
        Assert.Equal(expected, ModelText(Legacy.Parse(html)));
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Renders_to_a_pdf_without_exception(string name)
    {
        Assert.NotEmpty(SnapshotHelper.Pdf(Load(name), HtmlProfile.LegacyIE));
        Assert.NotEmpty(SnapshotHelper.Pdf(Load(name), HtmlProfile.Strict));
    }

    [Theory]
    [InlineData("bulletin-quartier", "UnsupportedStyle:font-family:1")]
    [InlineData("compte-rendu-atelier", "UnsupportedStyle:mso-bidi-font-size:1|UnsupportedStyle:font-family:1|UnsupportedElement:o:p:1")]
    [InlineData("fiche-recette", "TextDegradation:pre-font:1")]
    [InlineData("message-court", "UnsupportedStyle:font-family:5|UnsupportedStyle:color:windowtext:1")]
    [InlineData("couleurs-et-tailles", "UnsupportedStyle:color:hsl():1|UnsupportedStyle:color:rgba():1")]
    [InlineData("liens-et-listes", "LinkRejected:javascript:1|ImageSkipped:img:1")]
    [InlineData("planning-benevoles", "UnsupportedStyle:font-family:1")]
    [InlineData("tableau-budget", "UnsupportedStyle:border-collapse:1|UnsupportedStyle:border:4|UnsupportedStyle:mso-border-alt:1|UnsupportedStyle:mso-yfti-irow:3|UnsupportedStyle:border-left:1|UnsupportedStyle:border-top:2|UnsupportedElement:o:p:1")]
    public void Diagnostics_are_grouped_and_stable(string name, string expected) =>
        Assert.Equal(expected, string.Join("|", Legacy.Diags(Load(name))));

    [Fact]
    public void Mshtml_idioms_in_the_tree()
    {
        var tree = Legacy.Tree("<DIV>&nbsp;</DIV><DIV>x<BR>y</DIV>");
        Assert.Equal("p[tight](\"\\u00A0\") p[tight](\"x\" br \"y\")", tree);
    }

    [Fact]
    public void Empty_paragraph_with_nbsp_keeps_its_line() =>
        Assert.Equal("p(\"a\") p(\"\\u00A0\") p(\"b\")", Legacy.Tree("<P>a</P><P>&nbsp;</P><P>b</P>"));
}
