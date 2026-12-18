// Renders the original app icon (assets/app.ico + assets/logo-256.png) from simple vector shapes.
// No third-party artwork involved. Run from the repository root:
//   dotnet run tools/generate-icon.cs
// The design: rounded indigo→cyan tile with a white "agenda sheet" showing two colour-striped rows.

using System.IO.Compression;

var root = Directory.GetCurrentDirectory();
var assets = Path.Combine(root, "assets");
Directory.CreateDirectory(assets);

int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
var pngs = sizes.Select(s => (Size: s, Png: Png.Encode(s, s, Icon.Render(s)))).ToList();

File.WriteAllBytes(Path.Combine(assets, "logo-256.png"), pngs.Single(p => p.Size == 256).Png);
File.WriteAllBytes(Path.Combine(assets, "logo-64.png"), pngs.Single(p => p.Size == 64).Png);
File.WriteAllBytes(Path.Combine(assets, "app.ico"), Ico.Build(pngs));
Console.WriteLine($"Wrote {assets}\\app.ico ({sizes.Length} sizes) and logo PNGs.");

static class Icon
{
    record struct Rgba(double R, double G, double B, double A);

    public static byte[] Render(int size)
    {
        const int ss = 4; // supersampling per axis
        var px = new byte[size * size * 4];
        var small = size <= 24;
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                double r = 0, g = 0, b = 0, a = 0;
                for (var sy = 0; sy < ss; sy++)
                {
                    for (var sx = 0; sx < ss; sx++)
                    {
                        var u = (x + (sx + 0.5) / ss) / size;
                        var v = (y + (sy + 0.5) / ss) / size;
                        var c = Shade(u, v, small);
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

    static Rgba Shade(double u, double v, bool small)
    {
        var result = new Rgba(0, 0, 0, 0);

        // Background tile with diagonal gradient indigo (#4F46E5) → cyan (#06B6D4).
        if (RoundBox(u, v, 0.04, 0.04, 0.96, 0.96, 0.22) <= 0)
        {
            var t = Math.Clamp((u + v) / 2, 0, 1);
            result = new Rgba(Lerp(0x4F, 0x06, t) / 255.0, Lerp(0x46, 0xB6, t) / 255.0, Lerp(0xE5, 0xD4, t) / 255.0, 1);
        }

        // Agenda sheet.
        var (x0, y0, x1, y1) = small ? (0.18, 0.20, 0.82, 0.82) : (0.22, 0.23, 0.78, 0.80);
        if (RoundBox(u, v, x0, y0, x1, y1, 0.09) <= 0)
        {
            result = Over(result, new Rgba(1, 1, 1, 0.97));

            // Header band.
            if (v < y0 + (y1 - y0) * (small ? 0.26 : 0.22))
            {
                result = Over(result, new Rgba(0x1E / 255.0, 0x1B / 255.0, 0x4B / 255.0, 0.92));
            }

            var rows = small
                ? new[] { (0.50, 0.62, 0xF5, 0x9E, 0x0B, 0.70) }
                : new[] { (0.44, 0.53, 0xF5, 0x9E, 0x0B, 0.70), (0.61, 0.70, 0x10, 0xB9, 0x81, 0.60) };
            foreach (var (ry0, ry1, cr, cg, cb, len) in rows)
            {
                var sx0 = x0 + (small ? 0.09 : 0.07);
                if (RoundBox(u, v, sx0, ry0, sx0 + (small ? 0.08 : 0.045), ry1, 0.02) <= 0)
                {
                    result = Over(result, new Rgba(cr / 255.0, cg / 255.0, cb / 255.0, 1));
                }

                var bx0 = sx0 + (small ? 0.13 : 0.08);
                if (RoundBox(u, v, bx0, ry0 + 0.012, bx0 + (x1 - bx0 - 0.07) * len / 0.7, ry1 - 0.012, 0.03) <= 0)
                {
                    result = Over(result, new Rgba(0xCB / 255.0, 0xD5 / 255.0, 0xE1 / 255.0, 1));
                }
            }
        }

        return result;
    }

    static double RoundBox(double u, double v, double x0, double y0, double x1, double y1, double radius)
    {
        var cx = (x0 + x1) / 2; var cy = (y0 + y1) / 2;
        var hx = (x1 - x0) / 2 - radius; var hy = (y1 - y0) / 2 - radius;
        var dx = Math.Max(Math.Abs(u - cx) - hx, 0); var dy = Math.Max(Math.Abs(v - cy) - hy, 0);
        var inside = Math.Min(Math.Max(Math.Abs(u - cx) - hx, Math.Abs(v - cy) - hy), 0);
        return Math.Sqrt(dx * dx + dy * dy) + inside - radius;
    }

    static Rgba Over(Rgba dst, Rgba src)
    {
        var a = src.A + dst.A * (1 - src.A);
        if (a <= 0) return new Rgba(0, 0, 0, 0);
        return new Rgba(
            (src.R * src.A + dst.R * dst.A * (1 - src.A)) / a,
            (src.G * src.A + dst.G * dst.A * (1 - src.A)) / a,
            (src.B * src.A + dst.B * dst.A * (1 - src.A)) / a,
            a);
    }

    static double Lerp(double a, double b, double t) => a + (b - a) * t;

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
