using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Coldwire.QuestPDF.Html.Tests;

public class InheritedStyleTests
{
    static InheritedStyleTests() => global::QuestPDF.Settings.License = LicenseType.Community;

    private static byte[] Render(Action<IContainer> content) =>
        Document.Create(d => d.Page(p =>
        {
            p.Size(new PageSize(200, 60));
            p.Margin(8);
            content(p.Content());
        })).GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 96 }).Single();

    [Fact]
    public void Caller_default_text_style_reaches_the_text()
    {
        var style = (Func<TextStyle, TextStyle>)(x => x.FontSize(24).FontColor(Colors.Red.Medium));
        var expected = Render(c => c.DefaultTextStyle(style).Text("Bonjour"));
        var actual = Render(c => c.DefaultTextStyle(style).Html("<p>Bonjour</p>"));
        Assert.True(expected.AsSpan().SequenceEqual(actual), "Le style hérité du conteneur doit s'appliquer au texte HTML.");
    }

    [Fact]
    public void Caller_default_text_style_is_kept_under_inline_styles()
    {
        var style = (Func<TextStyle, TextStyle>)(x => x.FontSize(24).FontColor(Colors.Red.Medium));
        var expected = Render(c => c.DefaultTextStyle(style).Text(t => t.Span("Bonjour").Bold()));
        var actual = Render(c => c.DefaultTextStyle(style).Html("<p><strong>Bonjour</strong></p>"));
        Assert.True(expected.AsSpan().SequenceEqual(actual));
    }
}
