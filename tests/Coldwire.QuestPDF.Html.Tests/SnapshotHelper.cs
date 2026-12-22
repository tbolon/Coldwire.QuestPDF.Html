using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Coldwire.QuestPDF.Html.Tests;

/// <summary>
/// Snapshots visuels PNG, comparés octet à octet.
/// Régénération : variable d'environnement <c>UPDATE_SNAPSHOTS=1</c>. Un écart écrit <c>*.received.png</c> (ignoré par git).
/// </summary>
internal static class SnapshotHelper
{
    static SnapshotHelper()
    {
        // Licence Community pour les tests de ce dépôt uniquement ; la bibliothèque ne la définit jamais.
        global::QuestPDF.Settings.License = LicenseType.Community;
    }

    public static byte[] Pdf(string html, HtmlProfile profile = HtmlProfile.Strict)
    {
        var options = new HtmlRenderOptions { ParseOptions = new HtmlParseOptions { Profile = profile } };
        return Document.Create(c => c.Page(p => p.Content().Html(html, options))).GeneratePdf();
    }

    /// <summary>Force l'initialisation statique (licence de test).</summary>
    public static void EnsureLicense()
    {
    }

    public static void Verify(string name, Action<IContainer> content, float width = 320, float height = 140)
    {
        var document = Document.Create(container => container.Page(page =>
        {
            page.Size(new PageSize(width, height));
            page.Margin(12);
            page.DefaultTextStyle(x => x.FontSize(12));
            content(page.Content());
        }));

        var images = document.GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 96 }).ToList();
        Assert.Single(images);
        Compare(name, images[0]);
    }

    private static string SnapshotDirectory([System.Runtime.CompilerServices.CallerFilePath] string path = "") =>
        Path.Combine(Path.GetDirectoryName(path)!, "Snapshots");

    private static void Compare(string name, byte[] actual)
    {
        var dir = SnapshotDirectory();
        var verified = Path.Combine(dir, name + ".verified.png");
        var received = Path.Combine(dir, name + ".received.png");

        if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1")
        {
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(verified, actual);
            if (File.Exists(received)) File.Delete(received);
            return;
        }

        if (!File.Exists(verified))
        {
            File.WriteAllBytes(received, actual);
            Assert.Fail($"Snapshot manquant : {name}. Vérifier {received} puis relancer avec UPDATE_SNAPSHOTS=1.");
        }

        if (!File.ReadAllBytes(verified).AsSpan().SequenceEqual(actual))
        {
            File.WriteAllBytes(received, actual);
            Assert.Fail($"Snapshot différent : {name}. Comparer {received} et {verified}.");
        }

        if (File.Exists(received)) File.Delete(received);
    }
}
