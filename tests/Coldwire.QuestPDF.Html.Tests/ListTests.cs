namespace Coldwire.QuestPDF.Html.Tests;

public class ListTests
{
    private static string Tree(string html) => HtmlDocumentModel.Parse(html).ToTreeString();

    [Fact]
    public void Unordered_list() =>
        Assert.Equal("ul(li(p(\"un\")) li(p(\"deux\")))", Tree("<ul><li>un</li><li>deux</li></ul>"));

    [Fact]
    public void Ordered_list_and_start()
    {
        Assert.Equal("ol(li(p(\"a\")) li(p(\"b\")))", Tree("<ol><li>a</li><li>b</li></ol>"));
        Assert.Equal("ol[3](li(p(\"a\")))", Tree("<ol start=\"3\"><li>a</li></ol>"));
        Assert.Equal("ol(li(p(\"a\")))", Tree("<ol start=\"abc\"><li>a</li></ol>"));
    }

    [Fact]
    public void Unclosed_items_and_whitespace_between_items()
    {
        Assert.Equal("ul(li(p(\"a\")) li(p(\"b\")))", Tree("<ul><li>a<li>b</ul>"));
        Assert.Equal("ul(li(p(\"a\")) li(p(\"b\")))", Tree("<ul>\n  <li>a</li>\n  <li>b</li>\n</ul>\n"));
    }

    [Fact]
    public void Nested_lists_are_children_of_their_item()
    {
        Assert.Equal(
            "ul(li(p(\"a\") ol(li(p(\"a1\")) li(p(\"a2\")))) li(p(\"b\")))",
            Tree("<ul><li>a<ol><li>a1</li><li>a2</li></ol></li><li>b</li></ul>"));
        Assert.Equal(
            "ul(li(p(\"a\") ul(li(p(\"b\") ul(li(p(\"c\")))))))",
            Tree("<ul><li>a<ul><li>b<ul><li>c</ul></ul></ul>"));
    }

    [Fact]
    public void Paragraphs_inside_an_item_are_kept()
    {
        Assert.Equal(
            "ul(li(p(\"a\") p(\"b\")) li(p(\"c\")))",
            Tree("<ul><li><p>a</p><p>b</p></li><li><p>c</p></li></ul>"));
    }

    [Fact]
    public void Text_around_a_list_stays_in_separate_paragraphs()
    {
        Assert.Equal("p(\"x\") ul(li(p(\"a\"))) p(\"y\")", Tree("<p>x</p><ul><li>a</li></ul>y"));
    }

    [Fact]
    public void Inline_markup_and_space_inside_items()
    {
        Assert.Equal(
            "ul(li(p(strong(\"a\") \" \" em(\"b\") \" c\")))",
            Tree("<ul><li><strong>a</strong> <em>b</em> c</li></ul>"));
    }

    [Fact]
    public void Style_closed_in_an_item_does_not_leak_to_the_next_item_or_after_the_list()
    {
        Assert.Equal(
            "ul(li(p(strong(\"a\"))) li(p(\"b\"))) p(\"c\")",
            Tree("<ul><li><strong>a</strong></li><li>b</li></ul><p>c</p>"));
    }

    [Fact]
    public void Stray_text_in_a_list_is_kept_and_splits_the_list()
    {
        Assert.Equal("p(\"stray\") ul(li(p(\"a\")))", Tree("<ul>stray<li>a</li></ul>"));
        Assert.Equal(
            "ol(li(p(\"a\"))) p(\"stray\") ol[2](li(p(\"b\")))",
            Tree("<ol><li>a</li>stray<li>b</li></ol>"));
    }

    [Fact]
    public void Item_outside_a_list_is_reported_and_keeps_its_text()
    {
        var model = HtmlDocumentModel.Parse("<li>a</li>");
        Assert.Equal("p(\"a\")", model.ToTreeString());
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.UnsupportedElement && d.Construction == "li");
    }

    [Fact]
    public void Empty_item_is_kept()
    {
        Assert.Equal("ul(li())", Tree("<ul><li></li></ul>"));
    }

    [Fact]
    public void Clean_lists_have_no_diagnostics_and_attributes_are_info()
    {
        Assert.Empty(HtmlDocumentModel.Parse("<ul><li>a<ol start=\"2\"><li>b</li></ol></li></ul>").Diagnostics);

        var model = HtmlDocumentModel.Parse(
            "<ul type=\"square\"><li>a</li></ul>",
            new HtmlParseOptions { MinimumDiagnosticSeverity = HtmlDiagnosticSeverity.Info });
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.UnsupportedAttribute && d.Construction == "ul");
    }

    [Fact]
    public void List_directly_inside_a_list_is_nested_under_the_previous_item()
    {
        Assert.Equal(
            "ul(li(p(\"a\") ul(li(p(\"b\")))) li(p(\"c\")))",
            Tree("<ul><li>a</li><ul><li>b</li></ul><li>c</li></ul>"));
    }

    [Fact]
    public void Very_deep_lists_do_not_overflow_the_stack()
    {
        var html = string.Concat(Enumerable.Repeat("<ul><li>", 20_000)) + "x";
        var model = HtmlDocumentModel.Parse(html);
        Assert.Contains("\"x\"", model.ToTreeString());
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.LimitExceeded);
    }
}
