using QuestPDF.Fluent;

namespace Coldwire.QuestPDF.Html.Tests;

public class RenderSnapshotTests
{
    [Fact]
    public void Paragraphs_and_inline_styles_with_spaces() =>
        SnapshotHelper.Verify(
            nameof(Paragraphs_and_inline_styles_with_spaces),
            c => c.Html("<p>Texte <strong>gras</strong> <em>italique</em> <u>souligné</u> fin.</p><p>Second paragraphe.</p>"));

    [Fact]
    public void Line_breaks_and_nbsp() =>
        SnapshotHelper.Verify(
            nameof(Line_breaks_and_nbsp),
            c => c.Html("<p>ligne un<br>ligne deux<br><br>après une ligne vide</p><p>a\u00A0\u00A0\u00A0\u00A0b (4 insécables)</p><p>&nbsp;</p><p>fin</p>"),
            height: 200);

    [Fact]
    public void Nested_and_misnested_styles() =>
        SnapshotHelper.Verify(
            nameof(Nested_and_misnested_styles),
            c => c.Html("<p><strong>gras <em>gras italique <u>et souligné</u></em></strong> normal</p><p><strong>mal <em>imbriqué</strong> suite</em> normal</p>"));

    [Fact]
    public void Unsupported_markup_keeps_text() =>
        SnapshotHelper.Verify(
            nameof(Unsupported_markup_keeps_text),
            c => c.Html("<div>Bloc <font color=\"red\">sans style</font></div><dl><dt>terme</dt><dd>définition</dd></dl>"));

    [Fact]
    public void Style_does_not_leak_between_two_html_calls() =>
        SnapshotHelper.Verify(
            nameof(Style_does_not_leak_between_two_html_calls),
            c => c.Column(col =>
            {
                col.Item().Html("<p><strong>Gras jamais fermé");
                col.Item().Html("<p>Ce texte est normal.</p>");
            }));


    [Fact]
    public void Lists_simple_and_nested() =>
        SnapshotHelper.Verify(
            nameof(Lists_simple_and_nested),
            c => c.Html("<p>Courses :</p><ul><li>Pommes</li><li>Poires<ul><li>Williams</li><li>Conférence<ul><li>Bio</li></ul></li></ul></li><li>Cerises</li></ul><p>Fin.</p>"),
            height: 200);

    [Fact]
    public void Ordered_lists() =>
        SnapshotHelper.Verify(
            nameof(Ordered_lists),
            c => c.Html("<ol><li>Premier</li><li>Deuxième<ol><li>Sous-point</li><li>Autre sous-point</li></ol></li><li>Troisième</li></ol><ol start=\"9\"><li>Neuf</li><li>Dix</li><li>Onze</li></ol>"),
            height: 220);

    [Fact]
    public void List_items_with_paragraphs_and_inline_styles() =>
        SnapshotHelper.Verify(
            nameof(List_items_with_paragraphs_and_inline_styles),
            c => c.Html("<ul><li><p>Premier paragraphe.</p><p>Second paragraphe du même item.</p></li><li><strong>Gras</strong> <em>italique</em> et texte long qui passe à la ligne pour montrer que le retrait de la puce est conservé.</li></ul><p>Après la liste, style normal.</p>"),
            height: 200);

    [Fact]
    public void Empty_items_and_empty_lists_render() =>
        SnapshotHelper.Verify(
            nameof(Empty_items_and_empty_lists_render),
            c => c.Html("<ul><li></li><li>a<ul><li>b</li></ul></li></ul><ol></ol><p>fin</p>"),
            height: 100);

    [Fact]
    public void Links_are_blue_and_underlined_and_rejected_ones_are_plain() =>
        SnapshotHelper.Verify(
            nameof(Links_are_blue_and_underlined_and_rejected_ones_are_plain),
            c => c.Html("<p>Voir <a href=\"https://example.org/doc\">la documentation</a>, écrire à <a href=\"mailto:alice@example.org\">Alice</a> ou <a href=\"javascript:alert(1)\">ce faux lien</a> et <a href=\"page.html\">celui-ci</a>.</p><p><a href=\"https://example.org\"><strong>Lien gras</strong> et normal</a> puis texte.</p>"),
            height: 160);

    [Fact]
    public void Color_spans() =>
        SnapshotHelper.Verify(
            nameof(Color_spans),
            c => c.Html("<p>Normal <span style=\"color:#CC0000\">rouge <span style=\"color:#006600\">vert imbriqué</span> rouge</span> normal <span style=\"color:red\">nom refusé</span> <span style=\"color:#0000CC\"><strong>bleu gras</strong></span>.</p><ul><li><span style=\"color:#CC6600\">orange</span> puis normal</li></ul>"),
            height: 160);

    [Fact]
    public void Color_and_link_do_not_leak_between_html_calls() =>
        SnapshotHelper.Verify(
            nameof(Color_and_link_do_not_leak_between_html_calls),
            c => c.Column(col =>
            {
                col.Item().Html("<p><span style=\"color:#CC0000\">Rouge jamais fermé <a href=\"https://example.org\">lien jamais fermé");
                col.Item().Html("<p>Ce texte est normal.</p>");
            }));

    [Fact]
    public void Long_text_wraps() =>
        SnapshotHelper.Verify(
            nameof(Long_text_wraps),
            c => c.Html("<p>" + string.Join(" ", Enumerable.Repeat("Lorem ipsum <strong>dolor</strong> sit amet", 4)) + "</p>"),
            height: 120);

    [Fact]
    public void Render_options_apply() =>
        SnapshotHelper.Verify(
            nameof(Render_options_apply),
            c => c.Html("<p>Premier</p><p>Second</p>", new HtmlRenderOptions { DefaultFontSize = 18, ParagraphSpacing = 20 }));

    [Fact]
    public void Model_can_be_rendered_twice()
    {
        var model = HtmlDocumentModel.Parse("<p>Réutilisé <em>deux</em> fois</p>");
        SnapshotHelper.Verify(nameof(Model_can_be_rendered_twice), c => c.Html(model), height: 60);
        SnapshotHelper.Verify(nameof(Model_can_be_rendered_twice), c => c.Html(model), height: 60);
    }

    [Fact]
    public void Empty_html_renders_nothing() =>
        SnapshotHelper.Verify(nameof(Empty_html_renders_nothing), c => c.Html(""), height: 40);
}
