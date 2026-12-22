using QuestPDF.Fluent;

namespace Coldwire.QuestPDF.Html.Tests;

public class LinkTests
{
    private static string Tree(string html) => HtmlDocumentModel.Parse(html).ToTreeString();

    [Theory]
    [InlineData("https://example.org/a?b=1#c")]
    [InlineData("http://example.org")]
    [InlineData("HTTPS://example.org/x")]
    [InlineData("mailto:alice@example.org")]
    [InlineData("  https://example.org/x  ")]
    public void Allowed_schemes_become_links(string href)
    {
        var model = HtmlDocumentModel.Parse($"<p><a href=\"{href}\">texte</a></p>");
        Assert.Equal($"p(a[{href.Trim()}](\"texte\"))", model.ToTreeString());
        Assert.Empty(model.Diagnostics);
    }

    [Theory]
    [InlineData("javascript:alert(1)", "javascript")]
    [InlineData("JaVaScRiPt:alert(1)", "javascript")]
    [InlineData("  javascript:alert(1)", "javascript")]
    [InlineData("java\tscript:alert(1)", "(invalid)")]
    [InlineData("java&#x0A;script:alert(1)", "(invalid)")]
    [InlineData("jav&#x61;script:alert(1)", "javascript")]
    [InlineData("&#1;javascript:alert(1)", "(invalid)")]
    [InlineData("vbscript:msgbox(1)", "vbscript")]
    [InlineData("data:text/html;base64,PHNjcmlwdD4=", "data")]
    [InlineData("file:///etc/passwd", "file")]
    [InlineData("ftp://example.org/x", "ftp")]
    [InlineData("//evil.example/x", "(relative)")]
    [InlineData("\\\\evil.example\\x", "(invalid)")]
    [InlineData("page.html", "(relative)")]
    [InlineData("#haut", "(relative)")]
    [InlineData("https://exa mple.org", "(invalid)")]
    [InlineData("https:", "(invalid)")]
    [InlineData("", "(empty)")]
    public void Rejected_hrefs_keep_the_text_without_a_link(string href, string construction)
    {
        var model = HtmlDocumentModel.Parse($"<p>avant <a href=\"{href}\">texte</a> après</p>");
        Assert.Equal("p(\"avant texte après\")", model.ToTreeString());
        var d = Assert.Single(model.Diagnostics);
        Assert.Equal(HtmlDiagnosticCode.LinkRejected, d.Code);
        Assert.Equal(HtmlDiagnosticSeverity.Warning, d.Severity);
        Assert.Equal(construction, d.Construction);
    }


    [Theory]
    [InlineData("https://example.org/a\u00A0b")]
    [InlineData("https://example.org/a\u2003b")]
    [InlineData("https://example.org/a\u202Fb")]
    [InlineData("https://example.org/a\u200Bb")]
    [InlineData("https://example.org/a\u0085b")]
    [InlineData("mailto:a\u00A0b@example.org")]
    public void Unicode_whitespace_and_controls_in_href_are_rejected(string href)
    {
        var model = HtmlDocumentModel.Parse($"<p><a href=\"{href}\">t</a></p>");
        Assert.Equal("p(\"t\")", model.ToTreeString());
        var d = Assert.Single(model.Diagnostics);
        Assert.Equal(HtmlDiagnosticCode.LinkRejected, d.Code);
    }

    [Fact]
    public void Anchor_without_href_keeps_text_and_is_reported()
    {
        var model = HtmlDocumentModel.Parse("<p><a name=\"x\">texte</a></p>");
        Assert.Equal("p(\"texte\")", model.ToTreeString());
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.LinkRejected && d.Construction == "(missing)");
    }

    [Fact]
    public void Rejected_links_are_grouped()
    {
        var model = HtmlDocumentModel.Parse("<p><a href=\"javascript:a()\">x</a> <a href=\"javascript:b()\">y</a></p>");
        var d = Assert.Single(model.Diagnostics);
        Assert.Equal(2, d.Count);
    }

    [Fact]
    public void Space_around_links_and_nested_styles_are_kept()
    {
        Assert.Equal(
            "p(\"x \" a[https://e.org](strong(\"y\") \" z\") \" w\")",
            Tree("<p>x <a href=\"https://e.org\"><strong>y</strong> z</a> w</p>"));
    }

    [Fact]
    public void Link_does_not_leak_to_following_text_or_paragraphs()
    {
        Assert.Equal(
            "p(a[https://e.org](\"a\") \" b\") p(\"c\")",
            Tree("<p><a href=\"https://e.org\">a</a> b</p><p>c</p>"));
    }

    [Fact]
    public void Link_in_a_list_item()
    {
        Assert.Equal(
            "ul(li(p(a[https://e.org](\"a\"))) li(p(\"b\")))",
            Tree("<ul><li><a href=\"https://e.org\">a</a></li><li>b</li></ul>"));
    }

    [Fact]
    public void Other_attributes_on_a_are_info()
    {
        var model = HtmlDocumentModel.Parse(
            "<a href=\"https://e.org\" target=\"_blank\">x</a>",
            new HtmlParseOptions { MinimumDiagnosticSeverity = HtmlDiagnosticSeverity.Info });
        var d = Assert.Single(model.Diagnostics);
        Assert.Equal(HtmlDiagnosticCode.UnsupportedAttribute, d.Code);
    }


    private static bool Contains(byte[] data, string text) =>
        System.Text.Encoding.ASCII.GetString(data).Contains(text);

    [Fact]
    public void Dangerous_href_never_reaches_the_pdf()
    {
        var pdf = SnapshotHelper.Pdf("<p><a href=\"javascript:alert(1)\">piège</a></p>");
        Assert.False(Contains(pdf, "javascript"));
    }

    [Fact]
    public void Allowed_href_reaches_the_pdf_as_an_annotation()
    {
        var pdf = SnapshotHelper.Pdf("<p><a href=\"https://example.org/doc\">lien</a></p>");
        Assert.True(Contains(pdf, "https://example.org/doc"));
    }
}
