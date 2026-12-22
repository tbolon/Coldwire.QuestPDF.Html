namespace Coldwire.QuestPDF.Html.Tests;

/// <summary>Tables du profil LegacyIE (palier B2) : arbre normalisé, diagnostics et limites. Contenu inventé.</summary>
public class TableTests
{
    private static string Table(string rows, string attributes = "") => $"<table{attributes}>{rows}</table>";

    [Fact]
    public void Simple_table_is_a_grid_of_cells() =>
        Assert.Equal(
            "table[cols=2 rows=2](cell[r0c0](p(\"a\")) cell[r0c1](p(\"b\")) cell[r1c0](p(\"c\")) cell[r1c1](p(\"d\")))",
            Legacy.Tree(Table("<tr><td>a</td><td>b</td></tr><tr><td>c</td><td>d</td></tr>")));

    [Fact]
    public void Row_groups_are_transparent_and_th_is_bold_and_centered()
    {
        var model = Legacy.Parse(Table("<thead><tr><th>H</th></tr></thead><tbody><tr><td>x</td></tr></tbody><tfoot><tr><td>f</td></tr></tfoot>"));
        Assert.Equal(
            "table[cols=1 rows=3](cell[r0c0 th](p[align=center](strong(\"H\"))) cell[r1c0](p(\"x\")) cell[r2c0](p(\"f\")))",
            model.ToTreeString());
        Assert.Empty(model.Diagnostics);
    }

    [Fact]
    public void Colspan_spans_columns() =>
        Assert.Equal(
            "table[cols=2 rows=2](cell[r0c0 cs=2](p(\"ab\")) cell[r1c0](p(\"c\")) cell[r1c1](p(\"d\")))",
            Legacy.Tree(Table("<tr><td colspan=2>ab</td></tr><tr><td>c</td><td>d</td></tr>")));

    [Fact]
    public void Rowspan_pushes_following_cells_to_the_next_free_column() =>
        Assert.Equal(
            "table[cols=2 rows=2](cell[r0c0 rs=2](p(\"a\")) cell[r0c1](p(\"b\")) cell[r1c1](p(\"c\")))",
            Legacy.Tree(Table("<tr><td rowspan=2>a</td><td>b</td></tr><tr><td>c</td></tr>")));

    [Fact]
    public void Colspan_and_rowspan_combine_without_overlap() =>
        Assert.Equal(
            "table[cols=3 rows=3](cell[r0c0 cs=2 rs=2](p(\"A\")) cell[r0c2](p(\"B\")) cell[r1c2](p(\"C\")) cell[r2c0](p(\"D\")) cell[r2c1](p(\"E\")) cell[r2c2](p(\"F\")))",
            Legacy.Tree(Table("<tr><td colspan=2 rowspan=2>A</td><td>B</td></tr><tr><td>C</td></tr><tr><td>D</td><td>E</td><td>F</td></tr>")));

    [Fact]
    public void Rowspan_beyond_the_last_row_is_clamped_to_the_table() =>
        Assert.Equal(
            "table[cols=2 rows=2](cell[r0c0 rs=2](p(\"a\")) cell[r0c1](p(\"b\")) cell[r1c1](p(\"c\")))",
            Legacy.Tree(Table("<tr><td rowspan=50>a</td><td>b</td></tr><tr><td>c</td></tr>")));

    [Fact]
    public void Missing_cells_leave_the_grid_coherent() =>
        Assert.Equal(
            "table[cols=3 rows=2](cell[r0c0](p(\"a\")) cell[r0c1](p(\"b\")) cell[r0c2](p(\"c\")) cell[r1c0](p(\"d\")))",
            Legacy.Tree(Table("<tr><td>a</td><td>b</td><td>c</td></tr><tr><td>d</td></tr>")));

    [Fact]
    public void Overlapping_colspan_is_truncated_to_the_free_columns()
    {
        // La cellule A occupe les lignes 0 et 1 de la colonne 1 ; C (colspan=3) ne peut pas la recouvrir.
        var model = Legacy.Parse(Table("<tr><td>x</td><td rowspan=2>A</td></tr><tr><td colspan=3>C</td></tr>"));
        Assert.Equal(
            "table[cols=2 rows=2](cell[r0c0](p(\"x\")) cell[r0c1 rs=2](p(\"A\")) cell[r1c0](p(\"C\")))",
            model.ToTreeString());
        Assert.Equal(new[] { "TextDegradation:colspan-overlap:1" }, Legacy.Diags(model));
    }

    [Fact]
    public void Invalid_span_values_become_one_with_a_grouped_diagnostic()
    {
        var model = Legacy.Parse(Table("<tr><td colspan=\"abc\">a</td><td colspan=\"0\">b</td><th rowspan=\"x\">c</th><td rowspan=\"-2\">d</td></tr>"));
        Assert.Equal(
            "table[cols=4 rows=1](cell[r0c0](p(\"a\")) cell[r0c1](p(\"b\")) cell[r0c2 th](p[align=center](strong(\"c\"))) cell[r0c3](p(\"d\")))",
            model.ToTreeString());
        Assert.Equal(
            new[] { "UnsupportedAttribute:td[colspan]:2", "UnsupportedAttribute:th[rowspan]:1", "UnsupportedAttribute:td[rowspan]:1" },
            Legacy.Diags(model));
    }

    [Fact]
    public void Oversized_colspan_and_rowspan_are_bounded()
    {
        var model = Legacy.Parse(Table("<tr><td colspan=\"100000\" rowspan=\"99999\">a</td></tr>"));
        Assert.Equal("table[cols=64 rows=1](cell[r0c0 cs=64](p(\"a\")))", model.ToTreeString());
        Assert.Equal(new[] { "LimitExceeded:colspan:1", "LimitExceeded:rowspan:1" }, Legacy.Diags(model));
    }

    [Fact]
    public void Too_many_columns_fold_the_extra_cells_into_the_last_column()
    {
        string cells = string.Concat(Enumerable.Range(1, 70).Select(i => $"<td>c{i}</td>"));
        var model = Legacy.Parse(Table("<tr>" + cells + "</tr>"));
        string tree = model.ToTreeString();
        Assert.StartsWith("table[cols=64 rows=1](", tree);
        Assert.Equal(64, tree.Split(new[] { "cell[" }, StringSplitOptions.None).Length - 1);
        Assert.Contains("p(\"c64\") p(\"c65\")", tree);
        Assert.Contains("p(\"c70\")", tree);
        Assert.Equal(new[] { "LimitExceeded:MaxTableColumns:6" }, Legacy.Diags(model));
    }

    [Fact]
    public void Cell_limit_folds_the_remaining_cells_and_keeps_their_text()
    {
        var options = new HtmlParseOptions { Profile = HtmlProfile.LegacyIE, MaxTableCells = 4 };
        var model = HtmlDocumentModel.Parse(
            Table("<tr><td>1</td><td>2</td><td>3</td></tr><tr><td>4</td><td>5</td><td>6</td></tr><tr><td>7</td><td>8</td><td>9</td></tr>"), options);
        Assert.Equal(
            "table[cols=3 rows=2](cell[r0c0](p(\"1\")) cell[r0c1](p(\"2\")) cell[r0c2](p(\"3\")) cell[r1c0](p(\"4\") p(\"5\") p(\"6\") p(\"7\") p(\"8\") p(\"9\")))",
            model.ToTreeString());
        Assert.Equal(new[] { "LimitExceeded:MaxTableCells:5" }, Legacy.Diags(model));
    }

    [Theory]
    [InlineData("<table></table>")]
    [InlineData("<table><tr></tr></table>")]
    [InlineData("<table><tbody></tbody><thead></thead></table>")]
    [InlineData("<table> \n </table>")]
    public void Empty_tables_render_nothing(string html)
    {
        var model = Legacy.Parse(html);
        Assert.Equal(string.Empty, model.ToTreeString());
        Assert.Empty(model.Diagnostics);
    }

    [Fact]
    public void Empty_cells_are_kept_in_the_grid() =>
        Assert.Equal(
            "table[cols=2 rows=1](cell[r0c0]() cell[r0c1](p(\"x\")))",
            Legacy.Tree(Table("<tr><td></td><td> x </td></tr>")));

    [Fact]
    public void Caption_is_kept_above_the_table_even_without_cells()
    {
        Assert.Equal(
            "table[cols=1 rows=1](caption(p[align=center](\"Titre\")) cell[r0c0](p(\"a\")))",
            Legacy.Tree("<table><caption>Titre</caption><tr><td>a</td></tr></table>"));
        Assert.Equal("p[align=center](\"Seul\")", Legacy.Tree("<table><caption>Seul</caption></table>"));
    }

    [Fact]
    public void Text_placed_directly_in_a_table_is_kept_before_it() =>
        Assert.Equal(
            "p(\"foo\") table[cols=1 rows=1](cell[r0c0](p(\"a\")))",
            Legacy.Tree("<table>foo<tr><td>a</td></tr></table>"));

    [Fact]
    public void Table_interrupts_paragraphs_and_lives_in_list_items()
    {
        Assert.Equal(
            "p(\"x\") table[cols=1 rows=1](cell[r0c0](p(\"a\"))) p(\"y\")",
            Legacy.Tree("<p>x</p><table><tr><td>a</td></tr></table><p>y</p>"));
        Assert.Equal(
            "ul(li(p(\"a\") table[cols=1 rows=1](cell[r0c0](p(\"b\")))) li(p(\"c\")))",
            Legacy.Tree("<ul><li>a<table><tr><td>b</td></tr></table></li><li>c</li></ul>"));
    }

    [Theory]
    [InlineData("<tr><td>x</td><td>y</td></tr>", "p(\"xy\")")]
    [InlineData("<td>x</td><td>y</td>", "p(\"xy\")")]
    [InlineData("<tbody><tr><th>x</th></tr></tbody>", "p(\"x\")")]
    public void Table_parts_outside_a_table_keep_their_text(string html, string expected) =>
        Assert.Equal(expected, Legacy.Tree(html));

    [Fact]
    public void Blocks_and_inlines_in_a_cell_stay_distinct()
    {
        Assert.Equal(
            "table[cols=1 rows=1](cell[r0c0](p(\"one\") p(\"two\") ul(li(p(\"x\"))) p(\"tail\")))",
            Legacy.Tree(Table("<tr><td><p>one</p><p>two</p><ul><li>x</li></ul>tail</td></tr>")));
        Assert.Equal(
            "table[cols=1 rows=1](cell[r0c0](p[tight](\"A\") p[tight](\"B\")))",
            Legacy.Tree(Table("<tr><td><DIV>A</DIV><DIV>B</DIV></td></tr>")));
        Assert.Equal(
            "table[cols=1 rows=1](cell[r0c0](p(\"text\" br \"more\") p[tight](\"blk\")))",
            Legacy.Tree(Table("<tr><td>text<br>more<div>blk</div></td></tr>")));
    }

    [Fact]
    public void Styles_do_not_leak_between_cells_or_out_of_the_table()
    {
        Assert.Equal(
            "table[cols=2 rows=1](cell[r0c0](p(strong(\"bold\"))) cell[r0c1](p(\"plain\"))) p(\"after\")",
            Legacy.Tree(Table("<tr><td><b>bold<td>plain</tr>") + "after"));
        Assert.Equal(
            "table[cols=2 rows=1](cell[r0c0](p(color[#FF0000](\"a\"))) cell[r0c1](p(\"b\"))) p(\"c\")",
            Legacy.Tree(Table("<tr><td><font color=red>a</td><td>b</td></tr>") + "c"));
    }

    [Fact]
    public void Text_style_around_a_table_is_inherited_inside_but_closed_after()
    {
        Assert.Equal(
            "p(strong(\"x\")) table[cols=1 rows=1](cell[r0c0](p(strong(\"y\")))) p(strong(\"z\"))",
            Legacy.Tree("<b>x<table><tr><td>y</td></tr></table>z</b>"));
    }

    [Fact]
    public void Table_attributes_are_normalized()
    {
        var model = Legacy.Parse(Table("<tr><td>a</td></tr>", " border=2 cellpadding=5 bgcolor=\"#EEEEEE\" width=\"80%\" align=center"));
        Assert.Equal(
            "table[cols=1 rows=1 border=1.5pt cp=3.75pt bg=#EEEEEE w=80% align=center](cell[r0c0](p(\"a\")))",
            model.ToTreeString());
        Assert.Empty(model.Diagnostics);
    }

    [Theory]
    [InlineData(" border", "border=0.75pt")]
    [InlineData(" border=\"\"", "border=0.75pt")]
    [InlineData(" border=1", "border=0.75pt")]
    [InlineData(" border=0", "border=0pt")]
    [InlineData(" width=200", "w=150pt")]
    [InlineData(" width=\"200px\"", "w=150pt")]
    [InlineData(" cellpadding=0", "cp=0pt")]
    public void Table_dimensions_are_read_in_pixels_or_percent(string attributes, string token)
    {
        string tree = Legacy.Tree(Table("<tr><td>a</td></tr>", attributes));
        Assert.StartsWith("table[cols=1 rows=1 " + token + "]", tree);
    }

    [Fact]
    public void Invalid_table_attributes_are_reported_and_ignored()
    {
        var model = Legacy.Parse(Table("<tr><td>a</td></tr>", " border=abc cellpadding=-1 width=wide bgcolor=zzz align=sideways"));
        Assert.Equal("table[cols=1 rows=1](cell[r0c0](p(\"a\")))", model.ToTreeString());
        Assert.Equal(
            new[]
            {
                "UnsupportedAttribute:table[border]:1", "UnsupportedAttribute:table[cellpadding]:1", "UnsupportedAttribute:table[width]:1",
                "UnsupportedStyle:bgcolor:invalid:1", "UnsupportedAttribute:align:1",
            },
            Legacy.Diags(model));
    }

    [Fact]
    public void Unread_table_attributes_are_info_only()
    {
        var model = Legacy.Parse(Table("<tr><td nowrap height=20>a</td></tr>", " cellspacing=3 summary=x"), HtmlDiagnosticSeverity.Info);
        Assert.Equal(new[] { "UnsupportedAttribute:table:1", "UnsupportedAttribute:td:1" }, Legacy.Diags(model));
        Assert.Empty(Legacy.Parse(Table("<tr><td nowrap height=20>a</td></tr>", " cellspacing=3 summary=x")).Diagnostics);
    }

    [Fact]
    public void Cell_attributes_are_normalized()
    {
        var model = Legacy.Parse(Table("<tr><td align=right valign=bottom bgcolor=yellow width=30>x</td><td valign=middle width=\"25%\">y</td></tr>"));
        Assert.Equal(
            "table[cols=2 rows=1 cw=22.5pt/25%](cell[r0c0 va=bottom bg=#FFFF00 w=22.5pt](p[align=right](\"x\")) cell[r0c1 va=middle w=25%](p(\"y\")))",
            model.ToTreeString());
        Assert.Empty(model.Diagnostics);
    }

    [Fact]
    public void Row_attributes_apply_to_cells_unless_overridden() =>
        Assert.Equal(
            "table[cols=2 rows=1](cell[r0c0 va=top bg=#FF0000](p[align=center](\"a\")) cell[r0c1 va=bottom bg=#0000FF](p[align=left](\"b\")))",
            Legacy.Tree(Table("<tr bgcolor=red align=center valign=top><td>a</td><td align=left valign=bottom bgcolor=blue>b</td></tr>")));

    [Fact]
    public void Invalid_cell_attributes_are_reported()
    {
        var model = Legacy.Parse(Table("<tr><td valign=sideways width=wide bgcolor=zzz>x</td></tr>"));
        Assert.Equal("table[cols=1 rows=1](cell[r0c0](p(\"x\")))", model.ToTreeString());
        Assert.Equal(
            new[] { "UnsupportedAttribute:td[valign]:1", "UnsupportedAttribute:td[width]:1", "UnsupportedStyle:bgcolor:invalid:1" },
            Legacy.Diags(model));
    }

    [Fact]
    public void Col_widths_and_spans_define_the_columns()
    {
        Assert.Equal(
            "table[cols=3 rows=1 cw=75pt/30%/-](cell[r0c0](p(\"a\")) cell[r0c1](p(\"b\")) cell[r0c2](p(\"c\")))",
            Legacy.Tree(Table("<col width=100><col width=\"30%\"><tr><td>a</td><td>b</td><td>c</td></tr>")));
        Assert.Equal(
            "table[cols=3 rows=1 cw=37.5pt/37.5pt/-](cell[r0c0](p(\"a\")) cell[r0c1](p(\"b\")) cell[r0c2](p(\"c\")))",
            Legacy.Tree(Table("<colgroup><col span=2 width=50></colgroup><tr><td>a</td><td>b</td><td>c</td></tr>")));
        Assert.Equal(
            "table[cols=2 rows=1 cw=15pt/-](cell[r0c0](p(\"a\")) cell[r0c1](p(\"b\")))",
            Legacy.Tree(Table("<colgroup width=20></colgroup><tr><td>a</td><td>b</td></tr>")));
    }

    [Fact]
    public void Cell_width_defines_a_column_when_col_does_not()
    {
        Assert.Equal(
            "table[cols=2 rows=2 cw=40%/-](cell[r0c0 w=40%](p(\"a\")) cell[r0c1](p(\"b\")) cell[r1c0 w=10%](p(\"c\")) cell[r1c1](p(\"d\")))",
            Legacy.Tree(Table("<tr><td width=40%>a</td><td>b</td></tr><tr><td width=10%>c</td><td>d</td></tr>")));
        Assert.Equal(
            "table[cols=2 rows=1 cw=75pt/-](cell[r0c0 w=22.5pt](p(\"a\")) cell[r0c1](p(\"b\")))",
            Legacy.Tree(Table("<col width=100><tr><td width=30>a</td><td>b</td></tr>")));
    }

    [Fact]
    public void Cell_style_is_read_and_unsupported_parts_are_reported()
    {
        var model = Legacy.Parse(Table("<tr><td style=\"width:50pt;background-color:#FFEEDD;text-align:right;vertical-align:top;padding:2pt;margin:3pt;font-weight:bold;float:left\">x</td></tr>"));
        Assert.Equal(
            "table[cols=1 rows=1 cw=50pt](cell[r0c0 va=top bg=#FFEEDD w=50pt pad=2pt](p[align=right](strong(\"x\"))))",
            model.ToTreeString());
        Assert.Equal(new[] { "UnsupportedStyle:margin:1", "UnsupportedStyle:float:1" }, Legacy.Diags(model));
    }

    [Fact]
    public void Vertical_align_style_is_unsupported_outside_cells()
    {
        var model = Legacy.Parse("<p style=\"vertical-align:top\">x</p>");
        Assert.Equal("p(\"x\")", model.ToTreeString());
        Assert.Equal(new[] { "UnsupportedStyle:vertical-align:1" }, Legacy.Diags(model));
    }

    [Fact]
    public void Nested_tables_are_kept()
    {
        Assert.Equal(
            "table[cols=1 rows=1](cell[r0c0](p(\"a\") table[cols=1 rows=1](cell[r0c0](p(\"b\"))) p(\"c\")))",
            Legacy.Tree(Table("<tr><td>a" + Table("<tr><td>b</td></tr>") + "c</td></tr>")));
    }

    [Fact]
    public void Table_depth_is_bounded_and_the_text_is_kept()
    {
        string html = "deep";
        for (int i = 0; i < 9; i++) html = $"<table><tr><td>l{i}{html}</td></tr></table>";

        var model = Legacy.Parse(html);
        string tree = model.ToTreeString();
        Assert.Equal(5, tree.Split(new[] { "table[" }, StringSplitOptions.None).Length - 1);
        Assert.Contains("deep", tree);
        for (int i = 0; i < 9; i++) Assert.Contains($"l{i}", tree);
        Assert.Equal(new[] { "TextDegradation:table-depth:1" }, Legacy.Diags(model).Where(d => d.StartsWith("TextDegradation", StringComparison.Ordinal)).ToArray());
        Assert.DoesNotContain(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.UnsupportedElement);
    }

    [Fact]
    public void Element_depth_inside_a_cell_is_bounded_and_the_text_is_kept()
    {
        string html = Table("<tr><td>" + string.Concat(Enumerable.Repeat("<div>", 80)) + "bottom" + string.Concat(Enumerable.Repeat("</div>", 80)) + "</td></tr>");
        var model = Legacy.Parse(html);
        Assert.Contains("\"bottom\"", model.ToTreeString());
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.LimitExceeded && d.Construction == nameof(HtmlParseOptions.MaxDepth));
    }

    [Fact]
    public void Tables_stay_unsupported_in_the_strict_profile()
    {
        var model = HtmlDocumentModel.Parse("<table><tr><td>a</td><td>b</td></tr></table>");
        Assert.Equal("p(\"a\") p(\"b\")", model.ToTreeString());
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.UnsupportedElement && d.Construction == "table");
    }

    [Fact]
    public void Table_cell_limit_has_a_default() =>
        Assert.Equal(10_000, new HtmlParseOptions().MaxTableCells);

    [Fact]
    public void Every_prefix_of_a_table_document_parses_and_keeps_going()
    {
        const string html =
            "<table border=1 cellpadding=2><caption>Cap</caption><colgroup><col width=30%><col></colgroup><thead><tr><th colspan=2>T</th></tr></thead>"
            + "<tr><td rowspan=2>a<ul><li>b</ul></td><td><table><tr><td>n</td></tr></table></td></tr><tr><td><p>c<td>d</tr></table>tail";
        for (int i = 0; i <= html.Length; i++)
        {
            var model = Legacy.Parse(html.Substring(0, i));
            Assert.NotNull(model.ToTreeString());
        }
    }

    [Fact]
    public void A_grid_with_gaps_and_spans_renders_to_pdf()
    {
        const string html =
            "<table border=1 cellpadding=3 width=90%><col width=20%><tr><td rowspan=2>a</td><td colspan=2>b</td></tr><tr><td>c</td></tr><tr><td>d</td></tr></table>";
        Assert.True(SnapshotHelper.Pdf(html, HtmlProfile.LegacyIE).Length > 100);
    }

    [Theory]
    [InlineData("<table border=1 width=2000><col width=900><col width=900><tr><td>a</td><td>b</td><td>c</td></tr></table>")]
    [InlineData("<table border=1 cellpadding=50 width=100%><tr><td>a</td><td>b</td><td>c</td><td>d</td></tr></table>")]
    [InlineData("<table border=1><tr><td width=60%>a</td><td width=60%>b</td><td width=60%>c</td></tr></table>")]
    [InlineData("<table border=1><tr><td style=\"padding:300pt\">a</td><td>b</td></tr></table>")]
    [InlineData("<table border=1 width=30><tr><td>a very long unbreakable-word-here</td><td>b</td></tr></table>")]
    public void Awkward_widths_never_fail_the_layout(string html) =>
        Assert.True(SnapshotHelper.Pdf(html, HtmlProfile.LegacyIE).Length > 100);

    [Fact]
    public void Cell_padding_is_bounded_with_a_diagnostic()
    {
        var model = Legacy.Parse(Table("<tr><td style=\"padding:300pt\">a</td></tr>", " cellpadding=500"));
        Assert.Equal("table[cols=1 rows=1 cp=15pt](cell[r0c0 pad=15pt](p(\"a\")))", model.ToTreeString());
        Assert.Equal(new[] { "UnsupportedAttribute:table[cellpadding]:out-of-range:1", "UnsupportedStyle:padding:out-of-range:1" }, Legacy.Diags(model));
    }

    [Fact]
    public void A_table_in_a_centered_block_is_centered_when_narrower_than_the_page() =>
        Assert.StartsWith("table[cols=1 rows=1 w=50% align=center]", Legacy.Tree("<center><table width=50%><tr><td>a</td></tr></table></center>"));

    [Fact]
    public void A_large_table_within_limits_renders_and_keeps_every_cell()
    {
        string rows = string.Concat(Enumerable.Range(0, 200).Select(r => "<tr>" + string.Concat(Enumerable.Range(0, 10).Select(c => $"<td>r{r}c{c}</td>")) + "</tr>"));
        var model = Legacy.Parse(Table(rows, " border=1"));
        Assert.Empty(model.Diagnostics);
        Assert.Equal(2000, model.ToTreeString().Split(new[] { "cell[" }, StringSplitOptions.None).Length - 1);
        Assert.True(SnapshotHelper.Pdf(Table(rows, " border=1"), HtmlProfile.LegacyIE).Length > 1000);
    }

    [Fact]
    public void Many_empty_rows_before_the_first_cell_keep_the_grid_bounded()
    {
        var model = Legacy.Parse(Table(string.Concat(Enumerable.Repeat("<tr></tr>", 2500)) + "<tr><td>x</td></tr>"));
        Assert.Equal("table[cols=1 rows=2000](cell[r1999c0](p(\"x\")))", model.ToTreeString());
        Assert.Equal(new[] { "LimitExceeded:MaxTableRows:1" }, Legacy.Diags(model));
    }

    [Fact]
    public void Huge_rowspan_near_the_row_limit_and_rows_after_it_stay_bounded_and_keep_their_text()
    {
        string rows = string.Concat(Enumerable.Range(0, 1999).Select(i => "<tr><td>.</td></tr>"))
            + "<tr><td rowspan=\"1000\">big</td></tr>"
            + string.Concat(Enumerable.Range(0, 3000).Select(i => $"<tr></tr>")) + "<tr><td>after</td></tr>";
        var model = Legacy.Parse(Table(rows));
        string tree = model.ToTreeString();
        Assert.StartsWith("table[cols=1 rows=2000](", tree);
        Assert.Contains("cell[r1999c0](p(\"big\") p(\"after\"))", tree);
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.LimitExceeded && d.Construction == "MaxTableRows");
    }

    [Fact]
    public void Cells_after_the_row_limit_are_folded_and_keep_their_text()
    {
        string rows = string.Concat(Enumerable.Range(0, 2100).Select(i => $"<tr><td>t{i}</td></tr>"));
        var model = Legacy.Parse(Table(rows));
        string tree = model.ToTreeString();
        Assert.StartsWith("table[cols=1 rows=2000](", tree);
        Assert.Contains("p(\"t2099\")", tree);
        Assert.Contains(model.Diagnostics, d => d.Code == HtmlDiagnosticCode.LimitExceeded && d.Construction == "MaxTableRows");
    }

    [Fact]
    public void Huge_colspan_in_a_late_column_stays_within_the_column_limit()
    {
        var model = Legacy.Parse(Table("<tr><td>a</td><td colspan=\"999999999999\">b</td></tr>"));
        Assert.Equal("table[cols=64 rows=1](cell[r0c0](p(\"a\")) cell[r0c1 cs=63](p(\"b\")))", model.ToTreeString());
        Assert.Equal(new[] { "LimitExceeded:colspan:2" }, Legacy.Diags(model));
    }

    [Fact]
    public void Vertical_align_style_on_a_table_is_reported()
    {
        var model = Legacy.Parse(Table("<tr><td>a</td></tr>", " style=\"vertical-align:top\""));
        Assert.Equal("table[cols=1 rows=1](cell[r0c0](p(\"a\")))", model.ToTreeString());
        Assert.Equal(new[] { "UnsupportedStyle:vertical-align:1" }, Legacy.Diags(model));
    }
}

