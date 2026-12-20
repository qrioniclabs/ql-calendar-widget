// Renders the original app icon (assets/app.ico, assets/logo-256.png, assets/logo-64.png and
// assets/logo.svg) from a few flat shapes. No third-party artwork involved. Run from the repository root:
//   dotnet run tools/generate-icon.cs
// The design follows the qrionic labs logo (same colours, stem weight and slanted cut): a calendar
// page on a dark rounded tile, with a blue header, two binder stems cut like the logo's stems and a
// small marker for today. All shapes sit on a 32-unit grid with even edges, so 16 and 32 px stay sharp.

using System.Globalization;
using System.IO.Compression;

var root = Directory.GetCurrentDirectory();
var assets = Path.Combine(root, "assets");
Directory.CreateDirectory(assets);

int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
var pngs = sizes.Select(s => (Size: s, Png: Png.Encode(s, s, Icon.Render(s)))).ToList();

File.WriteAllBytes(Path.Combine(assets, "logo-256.png"), pngs.Single(p => p.Size == 256).Png);
File.WriteAllBytes(Path.Combine(assets, "logo-64.png"), pngs.Single(p => p.Size == 64).Png);
File.WriteAllBytes(Path.Combine(assets, "app.ico"), Ico.Build(pngs));
File.WriteAllText(Path.Combine(assets, "logo.svg"), Icon.Svg());
Console.WriteLine($"Wrote {assets}\\app.ico ({sizes.Length} sizes), logo PNGs and logo.svg.");

static class Icon
{
    record struct Rgba(double R, double G, double B, double A);

    const double Grid = 32, TileRadius = 7;
    const string Tile = "#12161d", Ink = "#eef1f6", Accent = "#8fb3ff";

    // Painted in order on the tile. Each polygon is a list of (x, y) on the 32-unit grid.
    static readonly (string Color, (double X, double Y)[] Points)[] Shapes =
    [
        (Ink, Rect(4, 14, 8, 28)),                       // page: left side
        (Ink, Rect(24, 14, 28, 28)),                     // page: right side
        (Ink, Rect(8, 24, 24, 28)),                      // page: bottom
        (Accent, Rect(4, 8, 28, 14)),                    // header
        (Ink, [(8, 6), (12, 4), (12, 12), (8, 12)]),     // binder stems, top cut like the logo's stems
        (Ink, [(20, 6), (24, 4), (24, 12), (20, 12)]),
        (Accent, [(16, 18), (20, 16), (20, 20), (16, 20)]), // today
    ];

    static (double, double)[] Rect(double x0, double y0, double x1, double y1) => [(x0, y0), (x1, y0), (x1, y1), (x0, y1)];

    public static string Svg()
    {
        static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        var paths = string.Concat(Shapes.Select(s =>
            $"<path fill=\"{s.Color}\" d=\"M{string.Join('L', s.Points.Select(p => $"{N(p.X)} {N(p.Y)}"))}z\"/>"));
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 32 32\" role=\"img\" aria-label=\"ql Calendar Widget\">" +
               $"<rect width=\"32\" height=\"32\" rx=\"{N(TileRadius)}\" fill=\"{Tile}\"/>{paths}</svg>\n";
    }

    public static byte[] Render(int size)
    {
        const int ss = 8; // supersampling per axis
        var px = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                double r = 0, g = 0, b = 0, a = 0;
                for (var sy = 0; sy < ss; sy++)
                {
                    for (var sx = 0; sx < ss; sx++)
                    {
                        var u = (x + (sx + 0.5) / ss) / size * Grid;
                        var v = (y + (sy + 0.5) / ss) / size * Grid;
                        var c = Shade(u, v);
                        r += c.R * c.A; g += c.G * c.A; b += c.B * c.A; a += c.A;
                    }
                }

                var n = ss * ss;
                var i = (y * size + x) * 4;
                var alpha = a / n;
                px[i + 0] = To8(alpha > 0 ? r / a : 0);
                px[i + 1] = To8(alpha > 0 ? g / a : 0);
                px[i + 2] = To8(alpha > 0 ? b / a : 0);
                px[i + 3] = To8(alpha);
            }
        }

        return px;
    }

    static Rgba Shade(double u, double v)
    {
        if (!InRoundedTile(u, v)) return new Rgba(0, 0, 0, 0);
        var result = Hex(Tile);
        foreach (var (color, points) in Shapes)
        {
            if (Inside(points, u, v)) result = Hex(color);
        }

        return result;
    }

    static bool InRoundedTile(double u, double v)
    {
        var dx = Math.Max(Math.Max(TileRadius - u, u - (Grid - TileRadius)), 0);
        var dy = Math.Max(Math.Max(TileRadius - v, v - (Grid - TileRadius)), 0);
        return dx * dx + dy * dy <= TileRadius * TileRadius;
    }

    // Even-odd ray casting.
    static bool Inside((double X, double Y)[] p, double u, double v)
    {
        var inside = false;
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
        {
            if ((p[i].Y > v) != (p[j].Y > v) && u < (p[j].X - p[i].X) * (v - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    static Rgba Hex(string hex) => new(
        Convert.ToInt32(hex[1..3], 16) / 255.0, Convert.ToInt32(hex[3..5], 16) / 255.0, Convert.ToInt32(hex[5..7], 16) / 255.0, 1);

    static byte To8(double v) => (byte)Math.Clamp(Math.Round(v * 255), 0, 255);
}

static class Png
{
    static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(n =>
    {
        var c = (uint)n;
        for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    public static byte[] Encode(int width, int height, byte[] rgba)
    {
        using var ms = new MemoryStream();
        ms.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var ihdr = new byte[13];
        WriteBE(ihdr, 0, (uint)width); WriteBE(ihdr, 4, (uint)height);
        ihdr[8] = 8; ihdr[9] = 6; // 8-bit RGBA
        Chunk(ms, "IHDR", ihdr);

        using var raw = new MemoryStream();
        using (var z = new ZLibStream(raw, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            for (var y = 0; y < height; y++)
            {
                z.WriteByte(0);
                z.Write(rgba, y * width * 4, width * 4);
            }
        }

        Chunk(ms, "IDAT", raw.ToArray());
        Chunk(ms, "IEND", []);
        return ms.ToArray();
    }

    static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4]; WriteBE(len, 0, (uint)data.Length); s.Write(len);
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        s.Write(typeBytes); s.Write(data);
        var crc = 0xFFFFFFFFu;
        foreach (var b in typeBytes.Concat(data)) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        var crcBytes = new byte[4]; WriteBE(crcBytes, 0, crc ^ 0xFFFFFFFFu); s.Write(crcBytes);
    }

    static void WriteBE(byte[] b, int o, uint v)
    {
        b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v;
    }
}

static class Ico
{
    public static byte[] Build(IReadOnlyList<(int Size, byte[] Png)> images)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)images.Count);
        var offset = 6 + 16 * images.Count;
        foreach (var (size, png) in images)
        {
            w.Write((byte)(size >= 256 ? 0 : size)); w.Write((byte)(size >= 256 ? 0 : size));
            w.Write((byte)0); w.Write((byte)0);
            w.Write((ushort)1); w.Write((ushort)32);
            w.Write((uint)png.Length); w.Write((uint)offset);
            offset += png.Length;
        }

        foreach (var (_, png) in images) w.Write(png);
        return ms.ToArray();
    }
}
