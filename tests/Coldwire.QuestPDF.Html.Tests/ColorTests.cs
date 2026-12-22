namespace Coldwire.QuestPDF.Html.Tests;

public class ColorTests
{
    private static string Tree(string html) => HtmlDocumentModel.Parse(html).ToTreeString();

    [Theory]
    [InlineData("color:#FF0000", "#FF0000")]
    [InlineData("color:#ff8800", "#FF8800")]
    [InlineData("  COLOR : #0000fF ; ", "#0000FF")]
    [InlineData("color:#123456;", "#123456")]
    public void Valid_hex_color(string style, string expected)
    {
        var model = HtmlDocumentModel.Parse($"<p>a <span style=\"{style}\">b</span> c</p>");
        Assert.Equal($"p(\"a \" color[{expected}](\"b\") \" c\")", model.ToTreeString());
        Assert.Empty(model.Diagnostics);
    }

    [Theory]
    [InlineData("color:red")]
    [InlineData("color:#f00")]
    [InlineData("color:#GG0000")]
    [InlineData("color:#FF00000")]
    [InlineData("color:#FF0000 !important")]
    [InlineData("color:rgb(255,0,0)")]
    [InlineData("color:")]
    [InlineData("color")]
    public void Invalid_color_is_ignored_with_a_diagnostic_and_text_is_kept(string style)
    {
        var model = HtmlDocumentModel.Parse($"<p><span style=\"{style}\">b</span></p>");
        Assert.Equal("p(\"b\")", model.ToTreeString());
        var d = Assert.Single(model.Diagnostics);
        Assert.Equal(HtmlDiagnosticCode.UnsupportedStyle, d.Code);
        Assert.Equal(HtmlDiagnosticSeverity.Warning, d.Severity);
    }

    [Fact]
    public void Other_declarations_are_reported_and_the_color_is_still_applied()
    {
        var model = HtmlDocumentModel.Parse("<p><span style=\"font-weight:bold; color:#00FF00\">b</span></p>");
        Assert.Equal("p(color[#00FF00](\"b\"))", model.ToTreeString());
        var d = Assert.Single(model.Diagnostics);
        Assert.Equal(HtmlDiagnosticCode.UnsupportedStyle, d.Code);
        Assert.Equal("font-weight", d.Construction);
    }

    [Fact]
    public void Last_valid_declaration_wins_and_invalid_one_does_not_cancel_the_previous()
    {
        Assert.Equal("p(color[#00FF00](\"b\"))", Tree("<p><span style=\"color:#FF0000;color:#00FF00\">b</span></p>"));
        Assert.Equal("p(color[#FF0000](\"b\"))", Tree("<p><span style=\"color:#FF0000;color:nope\">b</span></p>"));
    }

    [Fact]
    public void Span_without_style_is_transparent_and_silent()
    {
        var model = HtmlDocumentModel.Parse("<p>a<span>b</span> c</p>");
        Assert.Equal("p(\"ab c\")", model.ToTreeString());
        Assert.Empty(model.Diagnostics);
    }

    [Fact]
    public void Class_and_other_attributes_on_span_are_info()
    {
        var model = HtmlDocumentModel.Parse(
            "<span class=\"x\" style=\"color:#FF0000\">b</span>",
            new HtmlParseOptions { MinimumDiagnosticSeverity = HtmlDiagnosticSeverity.Info });
        var d = Assert.Single(model.Diagnostics);
        Assert.Equal(HtmlDiagnosticCode.UnsupportedAttribute, d.Code);
    }

    [Fact]
    public void Style_on_other_elements_is_not_interpreted()
    {
        Assert.Equal("p(\"a\")", Tree("<p style=\"color:#FF0000\">a</p>"));
        Assert.Equal("p(\"a\")", Tree("<div style=\"color:#FF0000\">a</div>"));
    }

    [Fact]
    public void Nested_colors_override_without_leaking()
    {
        Assert.Equal(
            "p(color[#FF0000](\"a \" color[#00FF00](\"b\") \" c\") \" d\")",
            Tree("<p><span style=\"color:#FF0000\">a <span style=\"color:#00FF00\">b</span> c</span> d</p>"));
    }

    [Fact]
    public void Color_does_not_leak_to_the_next_paragraph_or_item_and_combines_with_inline_styles()
    {
        Assert.Equal(
            "p(color[#FF0000](strong(\"a\"))) p(\"b\") ul(li(p(color[#0000FF](\"c\"))) li(p(\"d\")))",
            Tree("<p><span style=\"color:#FF0000\"><strong>a</strong></span></p><p>b</p>" +
                 "<ul><li><span style=\"color:#0000FF\">c</span></li><li>d</li></ul>"));
    }

    [Fact]
    public void Color_spanning_a_paragraph_break_is_scoped_to_its_element()
    {
        // Un span fermé après un <br> garde sa portée ; le texte suivant n'est pas coloré.
        Assert.Equal(
            "p(color[#FF0000](\"a\" br \"b\") \" c\")",
            Tree("<p><span style=\"color:#FF0000\">a<br>b</span> c</p>"));
    }
}
