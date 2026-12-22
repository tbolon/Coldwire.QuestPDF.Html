namespace Coldwire.QuestPDF.Html.Tests;

public class LegacyAliasTests
{
    [Theory]
    [InlineData("<p>a <b>gras</b> <i>ital</i> <s>barré</s> <strike>barré</strike> <del>barré</del></p>",
        "p(\"a \" strong(\"gras\") \" \" em(\"ital\") \" \" s(\"barré\") \" \" s(\"barré\") \" \" s(\"barré\"))")]
    [InlineData("<P>x <B>g</B> <I>i</I> <U>s</U></P>", "p(\"x \" strong(\"g\") \" \" em(\"i\") \" \" u(\"s\"))")]
    [InlineData("<p>H<sub>2</sub>O et x<sup>2</sup></p>", "p(\"H\" sub(\"2\") \"O et x\" sup(\"2\"))")]
    [InlineData("<b>a</b> <i>b</i>", "p(strong(\"a\") \" \" em(\"b\"))")]
    public void Inline_aliases_are_translated(string html, string expected) => Assert.Equal(expected, Legacy.Tree(html));

    [Fact]
    public void Aliases_are_still_unsupported_in_the_strict_profile()
    {
        var model = HtmlDocumentModel.Parse("<p><b>a</b> <i>b</i> <s>c</s> <sub>d</sub></p><div>e</div><hr><h1>f</h1>");
        Assert.Equal("p(\"a b c d\") p(\"e\") p(\"f\")", model.ToTreeString());
        Assert.All(new[] { "b", "i", "s", "sub", "div", "hr", "h1" }, n =>
            Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.UnsupportedElement && d.Construction == n));
    }

    [Fact]
    public void Strict_is_the_default_profile() => Assert.Equal(HtmlProfile.Strict, new HtmlParseOptions().Profile);

    [Fact]
    public void Legacy_aliases_produce_no_diagnostic()
    {
        Assert.Empty(Legacy.Parse("<p><b>a</b><i>b</i><s>c</s><sub>d</sub><sup>e</sup></p><div>f</div><center>g</center><hr><h1>h</h1><blockquote>i</blockquote>").Diagnostics);
    }

    [Theory]
    [InlineData("<font color=\"red\">x</font>", "p(color[#FF0000](\"x\"))")]
    [InlineData("<FONT COLOR=#336699>x</FONT>", "p(color[#336699](\"x\"))")]
    [InlineData("<font color=336699>x</font>", "p(color[#336699](\"x\"))")]
    [InlineData("<font size=5>x</font>", "p(fmt[size=base1.5](\"x\"))")]
    [InlineData("<font size=\"7\">x</font>", "p(fmt[size=base3](\"x\"))")]
    [InlineData("<font size=3>x</font>", "p(fmt[size=base1](\"x\"))")]
    [InlineData("<font size=\"+2\">x</font>", "p(fmt[size=base1.5](\"x\"))")]
    [InlineData("<font size=\"-2\">x</font>", "p(fmt[size=base0.63](\"x\"))")]
    [InlineData("<font size=\"+9\">x</font>", "p(fmt[size=base3](\"x\"))")]
    [InlineData("<font face=Lato color=blue>x</font>", "p(fmt[color=#0000FF family=Lato](\"x\"))")]
    [InlineData("<font>x</font>", "p(\"x\")")]
    public void Font_attributes_are_translated(string html, string expected) => Assert.Equal(expected, Legacy.Tree(html));

    [Fact]
    public void Adjacent_fonts_keep_the_space_between_them() =>
        Assert.Equal(
            "p(color[#FF0000](\"a\") \" \" color[#0000FF](\"b\"))",
            Legacy.Tree("<font color=red>a</font> <font color=blue>b</font>"));

    [Fact]
    public void Nested_fonts_inner_wins()
    {
        Assert.Equal(
            "p(color[#FF0000](\"a \" color[#0000FF](\"b\") \" c\"))",
            Legacy.Tree("<font color=red>a <font color=blue>b</font> c</font>"));
    }

    [Fact]
    public void Unregistered_font_face_is_ignored_with_a_diagnostic_and_no_io()
    {
        var model = Legacy.Parse("<font face=\"Nonexistent Face\" color=red>x</font> <font face=\"Nonexistent Face\">y</font>");
        Assert.Equal("p(color[#FF0000](\"x\") \" y\")", model.ToTreeString());
        Assert.Equal(new[] { "UnsupportedStyle:font-family:2" }, Legacy.Diags(model));
    }

    [Theory]
    [InlineData("<font size=\"abc\">x</font>", "UnsupportedAttribute:font[size]:1")]
    [InlineData("<font size=\"\">x</font>", "UnsupportedAttribute:font[size]:1")]
    [InlineData("<font color=\"hsl(0,100%,50%)\">x</font>", "UnsupportedStyle:color:hsl():1")]
    [InlineData("<font color=\"notacolor\">x</font>", "UnsupportedStyle:color:invalid:1")]
    public void Invalid_font_attribute_is_reported_and_text_kept(string html, string diagnostic)
    {
        var model = Legacy.Parse(html);
        Assert.Equal("p(\"x\")", model.ToTreeString());
        Assert.Equal(new[] { diagnostic }, Legacy.Diags(model));
    }

    [Fact]
    public void Font_style_attribute_wins_over_attributes() =>
        Assert.Equal("p(color[#0000FF](\"x\"))", Legacy.Tree("<font color=red style=\"color:blue\">x</font>"));

    [Theory]
    [InlineData("<div>a</div><div>b</div>", "p[tight](\"a\") p[tight](\"b\")")]
    [InlineData("<DIV>a<br>b</DIV>", "p[tight](\"a\" br \"b\")")]
    [InlineData("<div>x<br></div>", "p[tight](\"x\")")]
    [InlineData("<div>&nbsp;</div>", "p[tight](\"\\u00A0\")")]
    [InlineData("<div></div><div>b</div>", "p[tight](\"b\")")]
    [InlineData("<div><p>a</p></div>", "p(\"a\")")]
    [InlineData("<div>t<p>a</p>u</div>", "p[tight](\"t\") p(\"a\") p[tight](\"u\")")]
    [InlineData("<div><div>a</div><div>b</div></div>", "p[tight](\"a\") p[tight](\"b\")")]
    [InlineData("<p>a</p><div>b</div>", "p(\"a\") p[tight](\"b\")")]
    [InlineData("texte nu<div>a</div>", "p(\"texte nu\") p[tight](\"a\")")]
    public void Div_is_a_tight_block(string html, string expected) => Assert.Equal(expected, Legacy.Tree(html));

    [Theory]
    [InlineData("<center>a</center>", "p[align=center,tight](\"a\")")]
    [InlineData("<center>t<p>a</p></center>", "p[align=center,tight](\"t\") p[align=center](\"a\")")]
    [InlineData("<center><p>a</p><p style=\"text-align:left\">b</p></center><p>c</p>", "p[align=center](\"a\") p[align=left](\"b\") p(\"c\")")]
    [InlineData("<p align=\"right\">a</p>", "p[align=right](\"a\")")]
    [InlineData("<div ALIGN=center>a</div>", "p[align=center,tight](\"a\")")]
    [InlineData("<p align=\"justify\">a</p>", "p[align=justify](\"a\")")]
    [InlineData("<p align=\"CENTER\">a</p>", "p[align=center](\"a\")")]
    public void Alignment(string html, string expected) => Assert.Equal(expected, Legacy.Tree(html));

    [Fact]
    public void Invalid_align_attribute_is_reported()
    {
        var model = Legacy.Parse("<p align=\"diagonal\">a</p>");
        Assert.Equal("p(\"a\")", model.ToTreeString());
        Assert.Equal(new[] { "UnsupportedAttribute:align:1" }, Legacy.Diags(model));
    }

    [Theory]
    [InlineData("<h1>T</h1>", "p(fmt[b size=2em](\"T\"))")]
    [InlineData("<h2>T</h2>", "p(fmt[b size=1.5em](\"T\"))")]
    [InlineData("<h3>T</h3>", "p(fmt[b size=1.17em](\"T\"))")]
    [InlineData("<h4>T</h4>", "p(strong(\"T\"))")]
    [InlineData("<h5>T</h5>", "p(fmt[b size=0.83em](\"T\"))")]
    [InlineData("<H6>T</H6>", "p(fmt[b size=0.67em](\"T\"))")]
    [InlineData("<h1>a <i>b</i></h1><p>c</p>", "p(fmt[b size=2em](\"a \" em(\"b\"))) p(\"c\")")]
    [InlineData("<h2 style=\"text-align:center\">T</h2>", "p[align=center](fmt[b size=1.5em](\"T\"))")]
    public void Headings_are_proportional_to_the_base_size(string html, string expected)
    {
        // Les tailles sont relatives (em) : un titre suit la taille de base choisie à l'affichage.
        Assert.Equal(expected, Legacy.Tree(html));
    }

    [Fact]
    public void Heading_inside_a_list_item() =>
        Assert.Equal("ul(li(p(strong(\"T\"))))", Legacy.Tree("<ul><li><h4>T</h4></li></ul>"));

    [Theory]
    [InlineData("<blockquote>q</blockquote>", "box[mr=30pt ml=30pt](p(\"q\"))")]
    [InlineData("<blockquote><p>a</p><p>b</p></blockquote>", "box[mr=30pt ml=30pt](p(\"a\") p(\"b\"))")]
    [InlineData("<blockquote><blockquote>q</blockquote></blockquote>", "box[mr=30pt ml=30pt](box[mr=30pt ml=30pt](p(\"q\")))")]
    [InlineData("<blockquote style=\"margin-left:0\">q</blockquote>", "box[mr=30pt ml=0pt](p(\"q\"))")]
    public void Blockquote(string html, string expected) => Assert.Equal(expected, Legacy.Tree(html));

    [Theory]
    [InlineData("<pre>a  b\n   c</pre>", "pre(\"a  b\\n   c\")")]
    [InlineData("<pre>\nl1\n  l2\n</pre>", "pre(\"l1\\n  l2\")")]
    [InlineData("<pre>a<b>b</b>  c</pre>", "pre(\"a\" strong(\"b\") \"  c\")")]
    [InlineData("<pre>a\tb</pre>", "pre(\"a    b\")")]
    [InlineData("<pre>a<br>b</pre>", "pre(\"a\" br \"b\")")]
    [InlineData("<pre>   </pre>", "pre(\"   \")")]
    [InlineData("<pre></pre>", "")]
    [InlineData("<p>a  b</p><pre>a  b</pre><p>a  b</p>", "p(\"a b\") pre(\"a  b\") p(\"a b\")")]
    public void Pre_preserves_whitespace(string html, string expected) => Assert.Equal(expected, Legacy.Tree(html));

    [Fact]
    public void Pre_without_a_registered_monospace_font_is_reported()
    {
        var model = Legacy.Parse("<pre>a</pre><pre>b</pre>");
        Assert.Equal(new[] { "TextDegradation:pre-font:2" }, Legacy.Diags(model));
    }

    [Theory]
    [InlineData("<p>a</p><hr><p>b</p>", "p(\"a\") hr p(\"b\")")]
    [InlineData("<HR WIDTH=50% NOSHADE>", "hr")]
    [InlineData("a<hr/>b", "p(\"a\") hr p(\"b\")")]
    public void Horizontal_rule(string html, string expected) => Assert.Equal(expected, Legacy.Tree(html));

    [Fact]
    public void Tables_are_not_part_of_this_tier_and_keep_their_text()
    {
        var model = Legacy.Parse("<table><tr><td>a</td><td>b</td></tr></table>");
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.UnsupportedElement && d.Construction == "table");
        Assert.Contains("a", model.ToTreeString());
        Assert.Contains("b", model.ToTreeString());
    }

    [Fact]
    public void Unclosed_legacy_tags_stay_scoped_to_one_call()
    {
        Assert.Equal("p(strong(\"x\")) p(strong(\"y\"))", Legacy.Tree("<p><b>x<p>y"));
        Assert.Equal("p(\"z\")", Legacy.Tree("<p>z</p>"));
    }

    [Fact]
    public void Misnested_aliases_do_not_leak_into_the_next_block() =>
        Assert.Equal(
            "p(strong(\"gras \" em(\"it\")) em(\" encore\") \" normal\") p(\"autre\")",
            Legacy.Tree("<p><b>gras <i>it</b> encore</i> normal</p><p>autre</p>"));
}

public class LegacyTightBoxTests
{
    [Theory]
    [InlineData("<div style=\"background-color:#eee\">a</div><div style=\"background-color:#ddd\">b</div>")]
    [InlineData("<div style=\"padding:4pt\">a</div><center style=\"padding-top:3pt\">b</center>")]
    [InlineData("<div style=\"margin-bottom:5pt\">a</div><div style=\"margin-top:5pt\">b</div>")]
    public void Adjacent_div_boxes_stay_tight_whatever_their_vertical_space(string html)
    {
        var model = Legacy.Parse(html);
        Assert.Equal(2, model.Blocks.Count);
        Assert.All(model.Blocks, b => Assert.True(b.Tight));
    }

    [Fact]
    public void A_box_around_a_paragraph_is_not_tight() =>
        Assert.False(Legacy.Parse("<p style=\"background-color:#eee\">a</p>").Blocks[0].Tight);
}
