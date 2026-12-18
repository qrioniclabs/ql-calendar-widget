using System.Globalization;

namespace Qrionic.CalendarWidget.Core.Ics;

/// <summary>
/// Parses colour values as used by RFC 7986 (<c>COLOR</c> = CSS3 colour name) and common
/// vendor extensions (<c>#RRGGBB</c>). Always yields normalized upper-case <c>#RRGGBB</c>.
/// </summary>
public static class CssColor
{
    // CSS Color Module Level 3/4 named colours (W3C spec data).
    private const string NamedColors =
        "aliceblue=F0F8FF,antiquewhite=FAEBD7,aqua=00FFFF,aquamarine=7FFFD4,azure=F0FFFF,beige=F5F5DC,bisque=FFE4C4," +
        "black=000000,blanchedalmond=FFEBCD,blue=0000FF,blueviolet=8A2BE2,brown=A52A2A,burlywood=DEB887,cadetblue=5F9EA0," +
        "chartreuse=7FFF00,chocolate=D2691E,coral=FF7F50,cornflowerblue=6495ED,cornsilk=FFF8DC,crimson=DC143C,cyan=00FFFF," +
        "darkblue=00008B,darkcyan=008B8B,darkgoldenrod=B8860B,darkgray=A9A9A9,darkgreen=006400,darkgrey=A9A9A9," +
        "darkkhaki=BDB76B,darkmagenta=8B008B,darkolivegreen=556B2F,darkorange=FF8C00,darkorchid=9932CC,darkred=8B0000," +
        "darksalmon=E9967A,darkseagreen=8FBC8F,darkslateblue=483D8B,darkslategray=2F4F4F,darkslategrey=2F4F4F," +
        "darkturquoise=00CED1,darkviolet=9400D3,deeppink=FF1493,deepskyblue=00BFFF,dimgray=696969,dimgrey=696969," +
        "dodgerblue=1E90FF,firebrick=B22222,floralwhite=FFFAF0,forestgreen=228B22,fuchsia=FF00FF,gainsboro=DCDCDC," +
        "ghostwhite=F8F8FF,gold=FFD700,goldenrod=DAA520,gray=808080,green=008000,greenyellow=ADFF2F,grey=808080," +
        "honeydew=F0FFF0,hotpink=FF69B4,indianred=CD5C5C,indigo=4B0082,ivory=FFFFF0,khaki=F0E68C,lavender=E6E6FA," +
        "lavenderblush=FFF0F5,lawngreen=7CFC00,lemonchiffon=FFFACD,lightblue=ADD8E6,lightcoral=F08080,lightcyan=E0FFFF," +
        "lightgoldenrodyellow=FAFAD2,lightgray=D3D3D3,lightgreen=90EE90,lightgrey=D3D3D3,lightpink=FFB6C1," +
        "lightsalmon=FFA07A,lightseagreen=20B2AA,lightskyblue=87CEFA,lightslategray=778899,lightslategrey=778899," +
        "lightsteelblue=B0C4DE,lightyellow=FFFFE0,lime=00FF00,limegreen=32CD32,linen=FAF0E6,magenta=FF00FF," +
        "maroon=800000,mediumaquamarine=66CDAA,mediumblue=0000CD,mediumorchid=BA55D3,mediumpurple=9370DB," +
        "mediumseagreen=3CB371,mediumslateblue=7B68EE,mediumspringgreen=00FA9A,mediumturquoise=48D1CC," +
        "mediumvioletred=C71585,midnightblue=191970,mintcream=F5FFFA,mistyrose=FFE4E1,moccasin=FFE4B5," +
        "navajowhite=FFDEAD,navy=000080,oldlace=FDF5E6,olive=808000,olivedrab=6B8E23,orange=FFA500,orangered=FF4500," +
        "orchid=DA70D6,palegoldenrod=EEE8AA,palegreen=98FB98,paleturquoise=AFEEEE,palevioletred=DB7093," +
        "papayawhip=FFEFD5,peachpuff=FFDAB9,peru=CD853F,pink=FFC0CB,plum=DDA0DD,powderblue=B0E0E6,purple=800080," +
        "rebeccapurple=663399,red=FF0000,rosybrown=BC8F8F,royalblue=4169E1,saddlebrown=8B4513,salmon=FA8072," +
        "sandybrown=F4A460,seagreen=2E8B57,seashell=FFF5EE,sienna=A0522D,silver=C0C0C0,skyblue=87CEEB," +
        "slateblue=6A5ACD,slategray=708090,slategrey=708090,snow=FFFAFA,springgreen=00FF7F,steelblue=4682B4," +
        "tan=D2B48C,teal=008080,thistle=D8BFD8,tomato=FF6347,turquoise=40E0D0,violet=EE82EE,wheat=F5DEB3," +
        "white=FFFFFF,whitesmoke=F5F5F5,yellow=FFFF00,yellowgreen=9ACD32";

    private static readonly Dictionary<string, string> Names = BuildNames();

    /// <summary>Tries to parse a CSS colour name or hex value into <c>#RRGGBB</c>.</summary>
    public static bool TryParse(string? value, out string hex)
    {
        hex = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var v = value.Trim();
        if (v.StartsWith('#'))
        {
            var digits = v[1..];
            if (digits.Length == 3 && IsHex(digits))
            {
                hex = string.Concat("#", digits[0], digits[0], digits[1], digits[1], digits[2], digits[2]).ToUpperInvariant();
                return true;
            }

            if ((digits.Length == 6 || digits.Length == 8) && IsHex(digits))
            {
                // #RRGGBBAA: alpha is ignored, the UI derives its own tints.
                hex = "#" + digits[..6].ToUpperInvariant();
                return true;
            }

            return false;
        }

        if (Names.TryGetValue(v, out var named))
        {
            hex = "#" + named;
            return true;
        }

        return false;
    }

    /// <summary>Splits a normalized <c>#RRGGBB</c> into its components.</summary>
    public static (byte R, byte G, byte B) ToRgb(string hex)
    {
        if (!TryParse(hex, out var normalized))
        {
            throw new FormatException("Not a colour: " + hex);
        }

        var value = int.Parse(normalized.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return ((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    private static bool IsHex(string s)
    {
        foreach (var c in s)
        {
            if (!char.IsAsciiHexDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private static Dictionary<string, string> BuildNames()
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in NamedColors.Split(','))
        {
            var idx = pair.IndexOf('=', StringComparison.Ordinal);
            dict[pair[..idx]] = pair[(idx + 1)..];
        }

        return dict;
    }
}
