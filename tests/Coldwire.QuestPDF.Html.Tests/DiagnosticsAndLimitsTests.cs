namespace Coldwire.QuestPDF.Html.Tests;

public class DiagnosticsAndLimitsTests
{
    [Fact]
    public void Clean_profile_A_input_has_no_diagnostics()
    {
        var model = HtmlDocumentModel.Parse("<p>a <strong>b</strong> <em>c</em> <u>d</u><br>e</p>");
        Assert.Empty(model.Diagnostics);
    }

    [Fact]
    public void Unsupported_elements_are_grouped_with_a_count()
    {
        var model = HtmlDocumentModel.Parse("<p><font>a</font> <font>b</font> <font>c</font><center>d</center></p>");
        var span = Assert.Single(model.Diagnostics, d => d.Construction == "font");
        Assert.Equal(HtmlDiagnosticCode.UnsupportedElement, span.Code);
        Assert.Equal(HtmlDiagnosticSeverity.Warning, span.Severity);
        Assert.Equal(3, span.Count);
        Assert.Equal(new[] { "font", "center" }, model.Diagnostics.Select(d => d.Construction));
    }

    [Fact]
    public void Attributes_are_info_and_hidden_by_default()
    {
        const string html = "<p style=\"color:red\">a</p>";
        Assert.Empty(HtmlDocumentModel.Parse(html).Diagnostics);

        var model = HtmlDocumentModel.Parse(html, new HtmlParseOptions { MinimumDiagnosticSeverity = HtmlDiagnosticSeverity.Info });
        var d = Assert.Single(model.Diagnostics);
        Assert.Equal(HtmlDiagnosticCode.UnsupportedAttribute, d.Code);
        Assert.Equal(HtmlDiagnosticSeverity.Info, d.Severity);
    }

    [Fact]
    public void Omitted_content_and_images_are_reported()
    {
        var model = HtmlDocumentModel.Parse("<p>a<script>x()</script><img src=\"u.png\"></p>");
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.OmittedContent && d.Construction == "script");
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.ImageSkipped);
    }

    [Fact]
    public void Callback_receives_each_grouped_diagnostic_once()
    {
        var seen = new List<HtmlDiagnostic>();
        HtmlDocumentModel.Parse("<div>a</div><div>b</div>", new HtmlParseOptions { OnDiagnostic = seen.Add });
        var d = Assert.Single(seen);
        Assert.Equal(2, d.Count);
    }

    [Fact]
    public void Diagnostic_count_is_capped()
    {
        var html = string.Concat(Enumerable.Range(0, 50).Select(i => $"<x{i}>a</x{i}>"));
        var model = HtmlDocumentModel.Parse(html, new HtmlParseOptions { MaxDiagnostics = 5 });
        Assert.Equal(6, model.Diagnostics.Count);
        var last = model.Diagnostics[^1];
        Assert.Equal(HtmlDiagnosticCode.LimitExceeded, last.Code);
        Assert.Equal(HtmlDiagnosticSeverity.Error, last.Severity);
    }

    [Fact]
    public void Deep_nesting_keeps_text_and_reports_an_error()
    {
        var html = string.Concat(Enumerable.Repeat("<div>", 200)) + "profond";
        var model = HtmlDocumentModel.Parse(html, new HtmlParseOptions { MaxDepth = 10 });
        Assert.Contains("profond", model.ToTreeString());
        var d = Assert.Single(model.Diagnostics, x => x.Code == HtmlDiagnosticCode.LimitExceeded);
        Assert.Equal(nameof(HtmlParseOptions.MaxDepth), d.Construction);
        Assert.Equal(HtmlDiagnosticSeverity.Error, d.Severity);
    }

    [Fact]
    public void Beyond_max_depth_omitted_elements_are_not_rendered_as_text()
    {
        var html = "<div><div><div><div>" + "<div>visible<script>secret()</script><style>.x{}</style><template>tpl</template><p>suite</p></div>" + "</div></div></div></div>";
        var model = HtmlDocumentModel.Parse(html, new HtmlParseOptions { MaxDepth = 3 });
        var tree = model.ToTreeString();
        Assert.Contains("visible", tree);
        Assert.Contains("suite", tree);
        Assert.DoesNotContain("secret", tree);
        Assert.DoesNotContain(".x{}", tree);
        Assert.DoesNotContain("tpl", tree);
    }

    [Fact]
    public void Many_adjacent_text_nodes_are_merged_in_linear_time()
    {
        var html = "<p>" + string.Concat(Enumerable.Repeat("<span>x</span>", 100_000)) + "</p>";
        var options = new HtmlParseOptions { MaxNodes = 1_000_000, MaxInputLength = 10_000_000 };
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var model = HtmlDocumentModel.Parse(html, options);
        sw.Stop();
        Assert.Contains(new string('x', 100_000), model.ToTreeString());
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"Trop lent : {sw.Elapsed}");
    }

    [Fact]
    public void Very_deep_nesting_does_not_overflow_the_stack()
    {
        var html = string.Concat(Enumerable.Repeat("<div>", 100_000)) + "x";
        var model = HtmlDocumentModel.Parse(html);
        Assert.Contains("x", model.ToTreeString());
    }

    [Fact]
    public void Input_longer_than_limit_is_truncated_with_an_error()
    {
        var model = HtmlDocumentModel.Parse("<p>abcdefghij</p>", new HtmlParseOptions { MaxInputLength = 8 });
        Assert.Equal("p(\"abcde\")", model.ToTreeString());
        Assert.Contains(model.Diagnostics, d => d.Construction == nameof(HtmlParseOptions.MaxInputLength));
    }

    [Fact]
    public void Node_limit_truncates_with_an_error()
    {
        var html = string.Concat(Enumerable.Repeat("<p>x</p>", 100));
        var model = HtmlDocumentModel.Parse(html, new HtmlParseOptions { MaxNodes = 10 });
        Assert.Contains(model.Diagnostics, d => d.Construction == nameof(HtmlParseOptions.MaxNodes));
        Assert.True(model.Blocks.Count <= 10);
    }
}
