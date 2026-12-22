namespace Coldwire.QuestPDF.Html.Tests;

public class TreeTests
{
    private static string Tree(string html) => HtmlDocumentModel.Parse(html).ToTreeString();

    [Theory]
    [InlineData("<p>Bonjour</p>", "p(\"Bonjour\")")]
    [InlineData("", "")]
    [InlineData("<p>a</p><p>b</p>", "p(\"a\") p(\"b\")")]
    [InlineData("<p>l1<br>l2</p>", "p(\"l1\" br \"l2\")")]
    [InlineData("<P>x<BR/>y</P><STRONG>z</STRONG>", "p(\"x\" br \"y\") p(strong(\"z\"))")]
    public void Basic_profile_A(string html, string expected) => Assert.Equal(expected, Tree(html));

    [Fact]
    public void Space_between_inlines_is_kept()
    {
        Assert.Equal(
            "p(\"Texte \" strong(\"gras\") \" \" em(\"italique\") \" \" u(\"souligné\"))",
            Tree("<p>Texte <strong>gras</strong> <em>italique</em> <u>souligné</u></p>"));
    }

    [Fact]
    public void Space_inside_style_next_to_space_outside_is_collapsed_once()
    {
        Assert.Equal("p(\"a \" strong(\"b\"))", Tree("<p>a <strong> b</strong></p>"));
    }

    [Fact]
    public void Nbsp_is_preserved_and_never_collapsed()
    {
        Assert.Equal("p(\"a\\u00A0\\u00A0b\\u00A0\")", Tree("<p>a\u00A0\u00A0b\u00A0</p>"));
        Assert.Equal("p(\"a\\u00A0\\u00A0b\")", Tree("<p>a&nbsp;&nbsp;b</p>"));
    }

    [Fact]
    public void Nbsp_only_paragraph_is_kept_but_empty_paragraph_is_not()
    {
        Assert.Equal("p(\"\\u00A0\")", Tree("<p>&nbsp;</p>"));
        Assert.Equal("p(\"y\")", Tree("<p></p><p>y</p>"));
        Assert.Equal("p(\"y\")", Tree("<p>  \n </p><p>y</p>"));
    }

    [Fact]
    public void Ascii_whitespace_is_collapsed_and_trimmed()
    {
        Assert.Equal("p(\"a b c\")", Tree("<p>\n  a \t\r\n b   c  </p>"));
    }

    [Fact]
    public void Spaces_around_br_are_removed()
    {
        Assert.Equal("p(\"a\" br \"b\")", Tree("<p>a <br> b</p>"));
    }

    [Fact]
    public void Trailing_br_adds_no_extra_line_but_lone_br_is_a_blank_line()
    {
        Assert.Equal("p(\"x\")", Tree("<p>x<br></p>"));
        Assert.Equal("p(\"x\" br br \"y\")", Tree("<p>x<br><br>y</p>"));
        Assert.Equal("p(br)", Tree("<p><br></p>"));
    }

    [Fact]
    public void Entities_are_decoded()
    {
        Assert.Equal("p(\"a & <c> é € &unknown;\")", Tree("<p>a &amp; &lt;c&gt; &eacute; &#x20AC; &unknown;</p>"));
    }

    [Fact]
    public void Text_without_tag_becomes_a_paragraph()
    {
        Assert.Equal("p(\"avant\" br \"après\")", Tree("avant<br>après"));
    }

    // Mal imbriqué : récupération HTML5 par AngleSharp (comme un navigateur), aucune fuite hors de la structure.
    [Fact]
    public void Misnested_styles_follow_html5_recovery()
    {
        Assert.Equal(
            "p(strong(\"gras \" em(\"it\")) em(\" encore\") \" normal\") p(\"autre\")",
            Tree("<p><strong>gras <em>it</strong> encore</em> normal</p><p>autre</p>"));
    }

    [Fact]
    public void Unclosed_strong_continues_in_next_paragraphs_like_a_browser()
    {
        Assert.Equal(
            "p(strong(\"non fermé\")) p(strong(\"suite\")) p(strong(\"fin\"))",
            Tree("<p><strong>non fermé<p>suite</p><p>fin</p>"));
    }

    [Fact]
    public void Unclosed_style_does_not_leak_between_separately_parsed_fragments()
    {
        Assert.Equal("p(strong(\"a\"))", Tree("<p><strong>a"));
        Assert.Equal("p(\"b\")", Tree("<p>b</p>"));
    }

    [Fact]
    public void Block_inside_inline_splits_paragraphs_and_keeps_style()
    {
        Assert.Equal(
            "p(strong(\"a\")) p(strong(\"b\")) p(strong(\"c\"))",
            Tree("<strong>a<p>b</p>c</strong>"));
    }

    [Fact]
    public void Nested_styles_are_a_real_tree()
    {
        Assert.Equal(
            "p(strong(\"a \" em(\"b \" u(\"c\")) \" d\"))",
            Tree("<p><strong>a <em>b <u>c</u></em> d</strong></p>"));
    }

    [Fact]
    public void Unclosed_paragraphs_are_closed()
    {
        Assert.Equal("p(\"un\") p(\"deux\") p(\"x\") p(\"fin\")", Tree("<p>un<p>deux<div>x</div>fin"));
    }

    [Fact]
    public void Unsupported_tags_keep_their_text_and_blocks_stay_separate()
    {
        Assert.Equal("p(\"a\") p(\"b\")", Tree("<div>a</div><div>b</div>"));
        Assert.Equal("p(\"un \" strong(\"deux\"))", Tree("<p><span style=\"color:red\">un</span> <strong>deux</strong></p>"));
        Assert.Equal("p(\"x\") p(\"y\")", Tree("<table><tr><td>x</td><td>y</td></tr></table>"));
        Assert.Equal("p(\"a\") p(\"b\")", Tree("<ul><li>a<li>b</ul>"));
    }

    [Fact]
    public void Ie_style_markup_is_kept_as_text_in_strict_profile()
    {
        Assert.Equal(
            "p(\"Titre x\") p(\"centré\")",
            Tree("<FONT FACE=Arial SIZE=2 COLOR=#336699><B>Titre</B> <I>x</I></FONT><P ALIGN=center>centré"));
    }

    [Fact]
    public void Script_style_and_comments_are_dropped()
    {
        Assert.Equal("p(\"ab\")", Tree("<p>a<!-- c --><script>if(a<b){x()}</script><style>p{}</style>b</p>"));
    }

    [Fact]
    public void Image_is_replaced_by_its_alt_text()
    {
        Assert.Equal("p(\"Logo\")", Tree("<p><img src=\"x.png\" alt=\"Logo\"></p>"));
    }

    [Fact]
    public void Model_is_reusable_and_stable()
    {
        var model = HtmlDocumentModel.Parse("<p>a <strong>b</strong></p>");
        Assert.Equal(model.ToTreeString(), model.ToTreeString());
    }

    [Fact]
    public void Null_html_throws() => Assert.Throws<ArgumentNullException>(() => HtmlDocumentModel.Parse(null!));
}
