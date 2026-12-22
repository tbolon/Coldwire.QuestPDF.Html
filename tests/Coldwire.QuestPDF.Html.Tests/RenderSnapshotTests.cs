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
            c => c.Html("<div>Bloc <span style=\"color:red\">sans style</span></div><ul><li>un</li><li>deux</li></ul>"));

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
