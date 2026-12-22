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

    [Theory]
    [InlineData("-2", "ol[-2](li(p(\"a\")) li(p(\"b\")))")]
    [InlineData("0", "ol[0](li(p(\"a\")) li(p(\"b\")))")]
    [InlineData("1000001", "ol[1000001](li(p(\"a\")) li(p(\"b\")))")]
    [InlineData("2147483647", "ol[2147483647](li(p(\"a\")) li(p(\"b\")))")]
    [InlineData(" 5 ", "ol[5](li(p(\"a\")) li(p(\"b\")))")]
    public void Ordered_start_accepts_signed_integers_without_overflow(string start, string expected)
    {
        var model = HtmlDocumentModel.Parse($"<ol start=\"{start}\"><li>a</li><li>b</li></ol>");
        Assert.Equal(expected, model.ToTreeString());
        Assert.Empty(model.Diagnostics);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("99999999999")]
    [InlineData("1.5")]
    public void Ordered_start_refused_values_are_reported(string start)
    {
        var model = HtmlDocumentModel.Parse($"<ol start=\"{start}\"><li>a</li></ol>");
        Assert.Equal("ol(li(p(\"a\")))", model.ToTreeString());
        var d = Assert.Single(model.Diagnostics);
        Assert.Equal(HtmlDiagnosticCode.UnsupportedAttribute, d.Code);
        Assert.Equal("ol[start]", d.Construction);
        Assert.Equal(HtmlDiagnosticSeverity.Warning, d.Severity);
    }

    [Fact]
    public void Items_beyond_max_depth_keep_their_text_in_separate_paragraphs()
    {
        var model = HtmlDocumentModel.Parse("<ul><li>cat</li><li>dog</li></ul>", new HtmlParseOptions { MaxDepth = 1 });
        Assert.Equal("p(\"cat\") p(\"dog\")", model.ToTreeString());
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.LimitExceeded);
    }

    [Fact]
    public void Items_and_sub_lists_beyond_max_depth_never_merge()
    {
        var model = HtmlDocumentModel.Parse("<ul><li>a</li><ul><li>b</li></ul><li>c</li></ul>", new HtmlParseOptions { MaxDepth = 1 });
        Assert.Equal("p(\"a\") p(\"b\") p(\"c\")", model.ToTreeString());
    }

    [Fact]
    public void Comments_between_items_do_not_split_the_list_or_block_nesting()
    {
        Assert.Equal("ol(li(p(\"a\")) li(p(\"b\")))", Tree("<ol><li>a</li><!-- c --><li>b</li></ol>"));
        Assert.Equal(
            "ul(li(p(\"a\") ul(li(p(\"b\")))))",
            Tree("<ul><li>a</li><!-- c --><ul><li>b</li></ul></ul>"));
    }

    [Theory]
    [InlineData("\u2003")]
    [InlineData("\u202F")]
    [InlineData("\u00A0")]
    public void Non_html_whitespace_between_items_is_kept(string space)
    {
        var tree = Tree($"<ul>{space}<li>a</li></ul>");
        Assert.Equal($"p(\"{space.Replace("\u00A0", "\\u00A0")}\") ul(li(p(\"a\")))", tree);
    }

    [Fact]
    public void Contiguous_stray_inline_content_stays_in_one_paragraph()
    {
        Assert.Equal("p(\"pre\" strong(\"fix\")) ul(li(p(\"x\")))", Tree("<ul>pre<strong>fix</strong><li>x</li></ul>"));
        Assert.Equal(
            "p(\"a \" strong(\"b\") \" \" em(\"c\")) ul(li(p(\"x\")))",
            Tree("<ul>a <strong>b</strong> <em>c</em><li>x</li></ul>"));
        Assert.Equal(
            "ol(li(p(\"a\"))) p(\"m\" strong(\"n\")) ol[2](li(p(\"b\")))",
            Tree("<ol><li>a</li>m<strong>n</strong><li>b</li></ol>"));
    }

    [Fact]
    public void Stray_block_elements_are_separate_paragraphs()
    {
        Assert.Equal("p(\"pre\") p(\"blk\") ul(li(p(\"x\")))", Tree("<ul>pre<div>blk</div><li>x</li></ul>"));
    }

    [Fact]
    public void Marker_column_is_shared_by_the_whole_list()
    {
        var model = HtmlDocumentModel.Parse("<ol start=\"9\"><li>a</li><li>b</li><li>c</li></ol><ol><li>a</li><li>b</li></ol>");
        var late = (Model.ListNode)model.Blocks[0];
        var early = (Model.ListNode)model.Blocks[1];
        Assert.True(Rendering.HtmlComponent.MarkerColumnWidth(late) > Rendering.HtmlComponent.MarkerColumnWidth(early));
    }

    [Fact]
    public void Lists_nested_beyond_the_indentation_cap_are_reported_and_render()
    {
        var html = string.Concat(Enumerable.Repeat("<ul><li>niveau", 22)) + " fin";
        var model = HtmlDocumentModel.Parse(html);
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.TextDegradation);
        Assert.Contains("fin", model.ToTreeString());

        var pdf = SnapshotHelper.Pdf(html);
        Assert.NotEmpty(pdf);
    }

    [Fact]
    public void Lists_within_the_indentation_cap_have_no_degradation()
    {
        var html = string.Concat(Enumerable.Repeat("<ul><li>x", 8));
        Assert.Empty(HtmlDocumentModel.Parse(html).Diagnostics);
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
