using System.Globalization;

namespace Coldwire.QuestPDF.Html.Conversion;

/// <summary>
/// Lecture des couleurs CSS : <c>#rgb</c>, <c>#rrggbb</c>, noms CSS, <c>rgb()</c>.
/// <c>hsl()</c>, <c>rgba()</c> et <c>windowtext</c> sont refusés (jamais devinés).
/// </summary>
internal static class CssColor
{
    private const string Table =
        "aliceblue:F0F8FF antiquewhite:FAEBD7 aqua:00FFFF aquamarine:7FFFD4 azure:F0FFFF beige:F5F5DC " +
        "bisque:FFE4C4 black:000000 blanchedalmond:FFEBCD blue:0000FF blueviolet:8A2BE2 brown:A52A2A " +
        "burlywood:DEB887 cadetblue:5F9EA0 chartreuse:7FFF00 chocolate:D2691E coral:FF7F50 " +
        "cornflowerblue:6495ED cornsilk:FFF8DC crimson:DC143C cyan:00FFFF darkblue:00008B darkcyan:008B8B " +
        "darkgoldenrod:B8860B darkgray:A9A9A9 darkgreen:006400 darkgrey:A9A9A9 darkkhaki:BDB76B " +
        "darkmagenta:8B008B darkolivegreen:556B2F darkorange:FF8C00 darkorchid:9932CC darkred:8B0000 " +
        "darksalmon:E9967A darkseagreen:8FBC8F darkslateblue:483D8B darkslategray:2F4F4F darkslategrey:2F4F4F " +
        "darkturquoise:00CED1 darkviolet:9400D3 deeppink:FF1493 deepskyblue:00BFFF dimgray:696969 " +
        "dimgrey:696969 dodgerblue:1E90FF firebrick:B22222 floralwhite:FFFAF0 forestgreen:228B22 " +
        "fuchsia:FF00FF gainsboro:DCDCDC ghostwhite:F8F8FF gold:FFD700 goldenrod:DAA520 gray:808080 " +
        "green:008000 greenyellow:ADFF2F grey:808080 honeydew:F0FFF0 hotpink:FF69B4 indianred:CD5C5C " +
        "indigo:4B0082 ivory:FFFFF0 khaki:F0E68C lavender:E6E6FA lavenderblush:FFF0F5 lawngreen:7CFC00 " +
        "lemonchiffon:FFFACD lightblue:ADD8E6 lightcoral:F08080 lightcyan:E0FFFF lightgoldenrodyellow:FAFAD2 " +
        "lightgray:D3D3D3 lightgreen:90EE90 lightgrey:D3D3D3 lightpink:FFB6C1 lightsalmon:FFA07A " +
        "lightseagreen:20B2AA lightskyblue:87CEFA lightslategray:778899 lightslategrey:778899 " +
        "lightsteelblue:B0C4DE lightyellow:FFFFE0 lime:00FF00 limegreen:32CD32 linen:FAF0E6 magenta:FF00FF " +
        "maroon:800000 mediumaquamarine:66CDAA mediumblue:0000CD mediumorchid:BA55D3 mediumpurple:9370DB " +
        "mediumseagreen:3CB371 mediumslateblue:7B68EE mediumspringgreen:00FA9A mediumturquoise:48D1CC " +
        "mediumvioletred:C71585 midnightblue:191970 mintcream:F5FFFA mistyrose:FFE4E1 moccasin:FFE4B5 " +
        "navajowhite:FFDEAD navy:000080 oldlace:FDF5E6 olive:808000 olivedrab:6B8E23 orange:FFA500 " +
        "orangered:FF4500 orchid:DA70D6 palegoldenrod:EEE8AA palegreen:98FB98 paleturquoise:AFEEEE " +
        "palevioletred:DB7093 papayawhip:FFEFD5 peachpuff:FFDAB9 peru:CD853F pink:FFC0CB plum:DDA0DD " +
        "powderblue:B0E0E6 purple:800080 red:FF0000 rosybrown:BC8F8F royalblue:4169E1 saddlebrown:8B4513 " +
        "salmon:FA8072 sandybrown:F4A460 seagreen:2E8B57 seashell:FFF5EE sienna:A0522D silver:C0C0C0 " +
        "skyblue:87CEEB slateblue:6A5ACD slategray:708090 slategrey:708090 snow:FFFAFA springgreen:00FF7F " +
        "steelblue:4682B4 tan:D2B48C teal:008080 thistle:D8BFD8 tomato:FF6347 turquoise:40E0D0 violet:EE82EE " +
        "wheat:F5DEB3 white:FFFFFF whitesmoke:F5F5F5 yellow:FFFF00 yellowgreen:9ACD32 rebeccapurple:663399";

    private static readonly Dictionary<string, string> Named = BuildTable();

    /// <summary>Noms CSS vers <c>#RRGGBB</c> ; exposé pour les tests.</summary>
    internal static IReadOnlyDictionary<string, string> NamedColors => Named;

    private static Dictionary<string, string> BuildTable()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string entry in Table.Split(' '))
        {
            int colon = entry.IndexOf(':');
            map[entry.Substring(0, colon)] = "#" + entry.Substring(colon + 1);
        }

        return map;
    }

    /// <summary>
    /// Analyse une valeur de couleur. En cas d'échec, <paramref name="failure"/> vaut <c>hsl()</c>, <c>rgba()</c>,
    /// <c>windowtext</c>, <c>keyword</c> (transparent, inherit, currentcolor…) ou <c>invalid</c>.
    /// </summary>
    public static bool TryParse(string value, out string hex, out string? failure)
    {
        hex = string.Empty;
        failure = null;
        string v = value.Trim().ToLowerInvariant();

        if (v.Length > 0 && v[0] == '#')
        {
            if (TryHex(v.Substring(1), out hex)) return true;
            failure = "invalid";
            return false;
        }

        if (Named.TryGetValue(v, out string? named))
        {
            hex = named;
            return true;
        }

        switch (v)
        {
            case "windowtext":
                failure = "windowtext";
                return false;
            case "transparent":
            case "inherit":
            case "initial":
            case "unset":
            case "currentcolor":
                failure = "keyword";
                return false;
        }

        int open = v.IndexOf('(');
        if (open > 0 && v.EndsWith(")", StringComparison.Ordinal))
        {
            string function = v.Substring(0, open).Trim();
            string arguments = v.Substring(open + 1, v.Length - open - 2);
            if (function is "hsl" or "hsla")
            {
                failure = "hsl()";
                return false;
            }

            if (function == "rgba")
            {
                failure = "rgba()";
                return false;
            }

            if (function == "rgb")
            {
                string[] parts = arguments.Split(',');
                if (parts.Length == 4)
                {
                    failure = "rgba()";
                    return false;
                }

                if (parts.Length == 3 && TryChannel(parts[0], out int r) && TryChannel(parts[1], out int g) && TryChannel(parts[2], out int b))
                {
                    hex = "#" + r.ToString("X2", CultureInfo.InvariantCulture) + g.ToString("X2", CultureInfo.InvariantCulture) + b.ToString("X2", CultureInfo.InvariantCulture);
                    return true;
                }
            }
        }

        failure = "invalid";
        return false;
    }

    /// <summary>Valeur d'attribut <c>font color</c> : comme CSS, plus <c>RRGGBB</c> sans dièse (HTML hérité).</summary>
    public static bool TryParseAttribute(string value, out string hex, out string? failure)
    {
        string v = value.Trim();
        if (v.Length == 6 && TryHex(v, out hex))
        {
            failure = null;
            return true;
        }

        return TryParse(value, out hex, out failure);
    }

    private static bool TryHex(string digits, out string hex)
    {
        hex = string.Empty;
        if (digits.Length != 3 && digits.Length != 6) return false;
        foreach (char c in digits)
        {
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return false;
        }

        hex = digits.Length == 3
            ? "#" + new string(new[] { digits[0], digits[0], digits[1], digits[1], digits[2], digits[2] }).ToUpperInvariant()
            : "#" + digits.ToUpperInvariant();
        return true;
    }

    private static bool TryChannel(string text, out int channel)
    {
        channel = 0;
        string t = text.Trim();
        bool percent = t.EndsWith("%", StringComparison.Ordinal);
        if (percent) t = t.Substring(0, t.Length - 1);
        if (t.Length == 0 || t.Length > 12) return false;
        foreach (char c in t)
        {
            if (!((c >= '0' && c <= '9') || c == '.' || c == '-' || c == '+')) return false;
        }

        if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || double.IsNaN(number) || double.IsInfinity(number)) return false;
        if (percent) number = number * 255 / 100;
        channel = (int)Math.Round(Math.Max(0, Math.Min(255, number)), MidpointRounding.AwayFromZero);
        return true;
    }
}
