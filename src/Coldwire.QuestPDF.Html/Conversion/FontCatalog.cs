using QuestPDF.Drawing;

namespace Coldwire.QuestPDF.Html.Conversion;

/// <summary>
/// Polices enregistrées auprès de QuestPDF (lecture seule, aucune E/S : l'inventaire vient de <c>FontManager</c>).
/// Une police absente lèverait une exception au rendu : elle n'est donc jamais retenue.
/// </summary>
internal sealed class FontCatalog
{
    private static readonly string[] Monospace =
    {
        "Consolas", "Courier New", "Courier", "Lucida Console", "DejaVu Sans Mono", "Liberation Mono", "Menlo", "Monaco",
    };

    private Dictionary<string, string>? _families;

    /// <summary>Retourne le nom enregistré (casse du fichier de police) ou null.</summary>
    public string? Resolve(string name)
    {
        _families ??= Load();
        return _families.TryGetValue(name.Trim(), out string? registered) ? registered : null;
    }

    public string? ResolveMonospace()
    {
        foreach (string candidate in Monospace)
        {
            string? family = Resolve(candidate);
            if (family != null) return family;
        }

        return null;
    }

    private static Dictionary<string, string> Load()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var font in FontManager.GetRegisteredFonts())
            {
                if (!string.IsNullOrEmpty(font.FamilyName) && !map.ContainsKey(font.FamilyName)) map[font.FamilyName] = font.FamilyName;
            }
        }
        catch (Exception)
        {
            // Inventaire indisponible : aucune police n'est retenue, le rendu garde la police par défaut.
        }

        return map;
    }
}
