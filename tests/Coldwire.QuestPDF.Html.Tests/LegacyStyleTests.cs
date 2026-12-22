namespace Coldwire.QuestPDF.Html.Tests;

public class LegacyStyleTests
{
    private static string Span(string style) => Legacy.Tree($"<span style=\"{style.Replace("\"", "&quot;")}\">x</span>");

    [Theory]
    [InlineData("font-size:14px", "p(fmt[size=10.5pt](\"x\"))")]
    [InlineData("font-size:12pt", "p(fmt[size=12pt](\"x\"))")]
    [InlineData("font-size: 9.5PT ", "p(fmt[size=9.5pt](\"x\"))")]
    [InlineData("font-size:1.5em", "p(fmt[size=1.5em](\"x\"))")]
    [InlineData("font-size:150%", "p(fmt[size=1.5em](\"x\"))")]
    [InlineData("font-size:large", "p(fmt[size=base1.2](\"x\"))")]
    [InlineData("font-size:medium", "p(fmt[size=base1](\"x\"))")]
    [InlineData("font-size:X-Small", "p(fmt[size=base0.75](\"x\"))")]
    [InlineData("font-size:xx-large", "p(fmt[size=base2](\"x\"))")]
    [InlineData("font-size:smaller", "p(fmt[size=0.83em](\"x\"))")]
    [InlineData("font-size:larger", "p(fmt[size=1.2em](\"x\"))")]
    public void Font_size_units_and_keywords(string style, string expected) => Assert.Equal(expected, Span(style));

    [Theory]
    [InlineData("font-size:0")]
    [InlineData("font-size:-3px")]
    [InlineData("font-size:12")]
    [InlineData("font-size:big")]
    [InlineData("font-size:")]
    [InlineData("font-size:1e3px")]
    [InlineData("font-size:NaNpx")]
    [InlineData("font-size:12px 14px")]
    [InlineData("font-size:calc(1em + 2px)")]
    public void Invalid_font_size_is_ignored_with_a_diagnostic(string style)
    {
        var model = Legacy.Parse($"<span style=\"{style}\">x</span>");
        Assert.Equal("p(\"x\")", model.ToTreeString());
        Assert.Equal(new[] { "UnsupportedStyle:font-size:1" }, Legacy.Diags(model));
    }

    [Fact]
    public void Huge_font_size_is_clamped_with_a_diagnostic()
    {
        var model = Legacy.Parse("<span style=\"font-size:99999pt\">x</span>");
        Assert.Equal("p(fmt[size=300pt](\"x\"))", model.ToTreeString());
        Assert.Equal(new[] { "UnsupportedStyle:font-size:out-of-range:1" }, Legacy.Diags(model));
    }

    [Theory]
    [InlineData("font-weight:bold", "p(strong(\"x\"))")]
    [InlineData("font-weight:BOLDER", "p(strong(\"x\"))")]
    [InlineData("font-weight:700", "p(strong(\"x\"))")]
    [InlineData("font-weight:600", "p(strong(\"x\"))")]
    [InlineData("font-weight:normal", "p(fmt[!b](\"x\"))")]
    [InlineData("font-weight:400", "p(fmt[!b](\"x\"))")]
    [InlineData("font-weight:lighter", "p(fmt[!b](\"x\"))")]
    [InlineData("font-style:italic", "p(em(\"x\"))")]
    [InlineData("font-style:oblique", "p(em(\"x\"))")]
    [InlineData("font-style:normal", "p(fmt[!i](\"x\"))")]
    [InlineData("text-decoration:underline", "p(u(\"x\"))")]
    [InlineData("text-decoration:line-through", "p(s(\"x\"))")]
    [InlineData("text-decoration:underline line-through", "p(fmt[u s](\"x\"))")]
    [InlineData("text-decoration:none", "p(fmt[!u !s](\"x\"))")]
    [InlineData("font-family:Lato, sans-serif", "p(fmt[family=Lato](\"x\"))")]
    [InlineData("font-family:'Unknown One', \"lato\"", "p(fmt[family=Lato](\"x\"))")]
    [InlineData("background-color:#ff0", "p(fmt[bg=#FFFF00](\"x\"))")]
    [InlineData("background:yellow", "p(fmt[bg=#FFFF00](\"x\"))")]
    [InlineData("color:red;font-weight:bold", "p(fmt[b color=#FF0000](\"x\"))")]
    [InlineData("color:red;color:blue", "p(color[#0000FF](\"x\"))")]
    [InlineData("color:red ; /* note */ ; font-style:italic;", "p(fmt[i color=#FF0000](\"x\"))")]
    public void Text_properties(string style, string expected) => Assert.Equal(expected, Span(style));

    [Theory]
    [InlineData("font-weight:heavy", "font-weight")]
    [InlineData("font-weight:850", "font-weight")]
    [InlineData("font-style:slanted", "font-style")]
    [InlineData("text-decoration:overline", "text-decoration")]
    [InlineData("text-decoration:blink", "text-decoration")]
    [InlineData("font-family:sans-serif", "font-family")]
    [InlineData("font-family:Unknown One, Other", "font-family")]
    [InlineData("font-family:", "font-family")]
    [InlineData("text-transform:uppercase", "text-transform")]
    [InlineData("line-height:2", "line-height")]
    [InlineData("position:absolute", "position")]
    [InlineData("font:12px Arial", "font")]
    [InlineData("background:url(x.png)", "background")]
    [InlineData("text-align:center", "text-align")]
    [InlineData("margin:4px", "margin")]
    [InlineData("width:10px", "width")]
    public void Unsupported_property_or_value_is_reported_and_text_kept(string style, string construction)
    {
        var model = Legacy.Parse($"<span style=\"{style}\">x</span>");
        Assert.Equal("p(\"x\")", model.ToTreeString());
        var d = Assert.Single(model.Diagnostics);
        Assert.Equal(HtmlDiagnosticCode.UnsupportedStyle, d.Code);
        Assert.StartsWith(construction, d.Construction);
    }

    [Theory]
    [InlineData("color:#f00", "#FF0000")]
    [InlineData("color:#FfAa00", "#FFAA00")]
    [InlineData("color:Red", "#FF0000")]
    [InlineData("color:DarkSlateGrey", "#2F4F4F")]
    [InlineData("color:rebeccapurple", "#663399")]
    [InlineData("color:rgb(0, 128, 255)", "#0080FF")]
    [InlineData("color:RGB(0,128,255)", "#0080FF")]
    [InlineData("color:rgb(100%, 0%, 50%)", "#FF0080")]
    [InlineData("color:rgb(300, -5, 0)", "#FF0000")]
    public void Supported_color_forms(string style, string hex) =>
        Assert.Equal($"p(color[{hex}](\"x\"))", Span(style));

    [Theory]
    [InlineData("color:hsl(0,100%,50%)", "color:hsl()")]
    [InlineData("color:HSLA(0,100%,50%,1)", "color:hsl()")]
    [InlineData("color:rgba(255,0,0,0.5)", "color:rgba()")]
    [InlineData("color:rgb(255,0,0,0.5)", "color:rgba()")]
    [InlineData("color:windowtext", "color:windowtext")]
    [InlineData("color:WindowText", "color:windowtext")]
    [InlineData("color:transparent", "color:keyword")]
    [InlineData("color:inherit", "color:keyword")]
    [InlineData("color:currentColor", "color:keyword")]
    [InlineData("color:#12", "color:invalid")]
    [InlineData("color:#GGGGGG", "color:invalid")]
    [InlineData("color:#12345678", "color:invalid")]
    [InlineData("color:rgb(1,2)", "color:invalid")]
    [InlineData("color:rgb(a,b,c)", "color:invalid")]
    [InlineData("color:notacolor", "color:invalid")]
    [InlineData("color:red blue", "color:invalid")]
    [InlineData("background-color:hsl(0,100%,50%)", "background-color:hsl()")]
    public void Refused_colors_are_never_guessed(string style, string construction)
    {
        var model = Legacy.Parse($"<span style=\"{style}\">x</span>");
        Assert.Equal("p(\"x\")", model.ToTreeString());
        Assert.Equal(new[] { $"UnsupportedStyle:{construction}:1" }, Legacy.Diags(model));
    }

    [Fact]
    public void Refused_colors_are_grouped()
    {
        var model = Legacy.Parse(
            "<p><span style=\"color:hsl(0,100%,50%)\">a</span><span style=\"color:hsl(120,100%,50%)\">b</span><span style=\"color:rgba(0,0,0,.5)\">c</span></p>");
        Assert.Equal(new[] { "UnsupportedStyle:color:hsl():2", "UnsupportedStyle:color:rgba():1" }, Legacy.Diags(model));
    }

    [Fact]
    public void An_invalid_declaration_does_not_cancel_a_previous_valid_one() =>
        Assert.Equal("p(color[#FF0000](\"x\"))", Span("color:red;color:hsl(0,100%,50%)"));

    [Fact]
    public void Same_diagnostic_construction_in_strict_profile_is_unchanged()
    {
        // Le profil Strict garde exactement son comportement : seul #RRGGBB, seul span.
        var model = HtmlDocumentModel.Parse("<p><span style=\"color:red;font-size:14px\">x</span><b style=\"color:#FF0000\">y</b></p>");
        Assert.Equal("p(\"xy\")", model.ToTreeString());
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.UnsupportedStyle && d.Construction == "color");
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.UnsupportedStyle && d.Construction == "font-size");
    }

    [Fact]
    public void Style_on_bold_alias_merges_into_one_format() =>
        Assert.Equal("p(fmt[b color=#FF0000](\"x\"))", Legacy.Tree("<b style=\"color:red\">x</b>"));

    [Fact]
    public void Style_on_link_is_inside_the_link() =>
        Assert.Equal(
            "p(a[https://example.test/](color[#FF0000](\"t\")))",
            Legacy.Tree("<a href=\"https://example.test/\" style=\"color:red\">t</a>"));

    [Fact]
    public void Style_on_list_and_item_applies_to_the_text()
    {
        Assert.Equal("ul(li(p(color[#FF0000](\"a\"))))", Legacy.Tree("<ul style=\"color:red\"><li>a</li></ul>"));
        Assert.Equal("ul(li(p(strong(\"a\"))) li(p(\"b\")))", Legacy.Tree("<ul><li style=\"font-weight:bold\">a</li><li>b</li></ul>"));
    }

    [Fact]
    public void Style_on_block_applies_to_all_nested_text()
    {
        Assert.Equal(
            "p[tight](color[#FF0000](\"a\")) p(color[#FF0000](\"b\")) p[tight](\"c\")",
            Legacy.Tree("<div style=\"color:red\">a<p>b</p></div><div>c</div>"));
    }

    [Fact]
    public void Style_never_leaks_between_siblings_or_calls()
    {
        Assert.Equal(
            "p(strong(\"a\") \"b\" color[#FF0000](\"c\") \"d\")",
            Legacy.Tree("<span style=\"font-weight:bold\">a</span>b<span style=\"color:red\">c</span>d"));
        Assert.Equal("p(color[#FF0000](\"a\")) p(\"b\")", Legacy.Tree("<p><span style=\"color:red\">a</p><p>b</p>"));
        Assert.Equal("p(\"b\")", Legacy.Tree("<p>b</p>"));
    }

    [Fact]
    public void Space_between_styled_spans_is_kept() =>
        Assert.Equal(
            "p(color[#FF0000](\"rouge\") \" \" color[#00FF00](\"vert\"))",
            Legacy.Tree("<span style=\"color:red\">rouge</span> <span style=\"color:#0f0\">vert</span>"));

    [Theory]
    [InlineData("text-align:center", "p[align=center](\"x\")")]
    [InlineData("TEXT-ALIGN: Right", "p[align=right](\"x\")")]
    [InlineData("text-align:left", "p[align=left](\"x\")")]
    [InlineData("text-align:justify", "p[align=justify](\"x\")")]
    [InlineData("text-align:start", "p[align=left](\"x\")")]
    [InlineData("margin-left:20px", "box[ml=15pt](p(\"x\"))")]
    [InlineData("margin:10px 20px", "box[mt=7.5pt mr=15pt mb=7.5pt ml=15pt](p(\"x\"))")]
    [InlineData("margin:0 1px 2px 3px", "box[mt=0pt mr=0.75pt mb=1.5pt ml=2.25pt](p(\"x\"))")]
    [InlineData("margin:6pt", "box[mt=6pt mr=6pt mb=6pt ml=6pt](p(\"x\"))")]
    [InlineData("margin-top:1em;margin-bottom:2em", "box[mt=1em mb=2em](p(\"x\"))")]
    [InlineData("padding:4pt", "box[pt=4pt pr=4pt pb=4pt pl=4pt](p(\"x\"))")]
    [InlineData("padding:4pt 8pt;padding-left:0", "box[pt=4pt pr=8pt pb=4pt pl=0pt](p(\"x\"))")]
    [InlineData("background-color:#eee", "box[bg=#EEEEEE](p(\"x\"))")]
    [InlineData("width:200px", "box[w=150pt](p(\"x\"))")]
    [InlineData("width:50%", "box[w=50%](p(\"x\"))")]
    [InlineData("width:20em", "box[w=20em](p(\"x\"))")]
    [InlineData("background-color:#eee;padding:2pt;width:100pt;margin-bottom:3pt", "box[bg=#EEEEEE mb=3pt pt=2pt pr=2pt pb=2pt pl=2pt w=100pt](p(\"x\"))")]
    public void Block_properties(string style, string expected) =>
        Assert.Equal(expected, Legacy.Tree($"<p style=\"{style}\">x</p>"));

    [Fact]
    public void Block_box_on_div_keeps_the_div_tight_content() =>
        Assert.Equal("box[bg=#EEEEEE](p[tight](\"x\"))", Legacy.Tree("<div style=\"background-color:#eee\">x</div>"));

    [Theory]
    [InlineData("margin:-4px", "margin")]
    [InlineData("margin:auto", "margin")]
    [InlineData("margin:5%", "margin")]
    [InlineData("margin:1px 2px 3px 4px 5px", "margin")]
    [InlineData("padding:-1pt", "padding")]
    [InlineData("padding-left:abc", "padding-left")]
    [InlineData("width:-5px", "width")]
    [InlineData("width:auto", "width")]
    [InlineData("width:0", "width")]
    [InlineData("width:150%", "width")]
    [InlineData("text-align:diagonal", "text-align")]
    public void Invalid_block_values_are_reported(string style, string construction)
    {
        var model = Legacy.Parse($"<p style=\"{style}\">x</p>");
        Assert.Equal("p(\"x\")", model.ToTreeString());
        var d = Assert.Single(model.Diagnostics);
        Assert.Equal(HtmlDiagnosticCode.UnsupportedStyle, d.Code);
        Assert.StartsWith(construction, d.Construction);
    }

    [Fact]
    public void Huge_box_lengths_are_clamped_and_reported()
    {
        var model = Legacy.Parse("<p style=\"margin-left:99999pt\">x</p>");
        Assert.Equal("box[ml=300pt](p(\"x\"))", model.ToTreeString());
        Assert.Equal(new[] { "UnsupportedStyle:margin-left:out-of-range:1" }, Legacy.Diags(model));
    }

    [Fact]
    public void Deeply_nested_insets_are_capped_with_a_diagnostic_and_render()
    {
        string html = string.Concat(Enumerable.Repeat("<blockquote>", 12)) + "profond" + string.Concat(Enumerable.Repeat("</blockquote>", 12));
        var model = Legacy.Parse(html);
        Assert.Contains("profond", model.ToTreeString());
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.TextDegradation && d.Construction == "box-inset");
        Assert.NotEmpty(SnapshotHelper.Pdf(html, HtmlProfile.LegacyIE));
    }

    [Fact]
    public void Box_properties_on_inline_elements_are_reported_and_text_kept()
    {
        var model = Legacy.Parse("<span style=\"padding:2px;width:10px\">x</span><ul style=\"margin:0\"><li>a</li></ul>");
        Assert.Equal("p(\"x\") ul(li(p(\"a\")))", model.ToTreeString());
        Assert.Equal(new[] { "UnsupportedStyle:padding:1", "UnsupportedStyle:width:1", "UnsupportedStyle:margin:1" }, Legacy.Diags(model));
    }

    [Fact]
    public void Style_attribute_is_bounded_by_the_input_limit()
    {
        string style = string.Concat(Enumerable.Repeat("color:red;", 50_000));
        var model = HtmlDocumentModel.Parse($"<span style=\"{style}\">x</span>", new HtmlParseOptions { Profile = HtmlProfile.LegacyIE, MaxInputLength = 1000 });
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.LimitExceeded);
    }

    [Fact]
    public void Hostile_nesting_and_limits_apply_to_the_legacy_profile()
    {
        string deep = string.Concat(Enumerable.Repeat("<div style=\"margin-left:1pt\"><font size=7>", 20_000)) + "fond";
        var model = Legacy.Parse(deep);
        Assert.Contains("fond", model.ToTreeString());
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.LimitExceeded && d.Construction == "MaxDepth");
        Assert.NotEmpty(SnapshotHelper.Pdf(deep, HtmlProfile.LegacyIE));

        var limited = HtmlDocumentModel.Parse(string.Concat(Enumerable.Repeat("<b>x</b>", 100)), new HtmlParseOptions { Profile = HtmlProfile.LegacyIE, MaxNodes = 10 });
        Assert.Contains(limited.Diagnostics, d => d.Construction == "MaxNodes");
    }

    [Fact]
    public void Garbage_style_values_never_throw()
    {
        foreach (string style in new[] { ";;;", ":", "::::", "color", "color:;", "\"'(", "font-size:(((", "margin:)))", "a:b:c;d", "/*", "color:/**/red", "color:rgb(", "font-family:'abc" })
        {
            var model = Legacy.Parse($"<span style=\"{style.Replace("\"", "&quot;")}\">x</span>");
            Assert.Contains("\"x\"", model.ToTreeString());
        }
    }

    [Fact]
    public void Nesting_relative_sizes_does_not_overflow_when_rendered()
    {
        string html = string.Concat(Enumerable.Repeat("<span style=\"font-size:300%\">", 30)) + "x" + string.Concat(Enumerable.Repeat("</span>", 30));
        Assert.NotEmpty(SnapshotHelper.Pdf(html, HtmlProfile.LegacyIE));
    }
}
