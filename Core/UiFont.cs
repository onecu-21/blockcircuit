using System.Numerics;
using Raylib_cs;

namespace BlockCircuit;

/// <summary>IBM Plex Sans text, rasterized once per on-screen size. Sizes keep their layout meaning.</summary>
static class Ui
{
    static readonly Dictionary<(int Size, bool Bold), Font> Fonts = [];
    // Latin-1 plus the few symbols the interface uses.
    static readonly int[] Glyphs = [.. Enumerable.Range(32, 95), .. Enumerable.Range(160, 96), 0x2013, 0x2014, 0x2018, 0x2019, 0x2022, 0x221E];

    // Outline fonts look smaller than raylib's bitmap font at the same size, and anything under 14px is hard to read.
    static int Pixels(int size) => Math.Max(14, (int)MathF.Round(size * 1.15f));

    static unsafe Font Get(int size)
    {
        int pixels = Pixels(size);
        var key = (pixels, size >= 20);
        if (Fonts.TryGetValue(key, out var font)) return font;
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "fonts", key.Item2 ? "IBMPlexSans-SemiBold.ttf" : "IBMPlexSans-Medium.ttf");
        if (File.Exists(path))
        {
            font = Raylib.LoadFontEx(path, pixels, Glyphs, Glyphs.Length);
            Raylib.SetTextureFilter(font.Texture, TextureFilter.Bilinear);
        }
        else font = Raylib.GetFontDefault();
        Fonts[key] = font;
        return font;
    }

    public static int Measure(string text, int size) => (int)MathF.Ceiling(Raylib.MeasureTextEx(Get(size), text, Pixels(size), 0).X);

    public static void Text(string text, int x, int y, int size, Color color) =>
        Raylib.DrawTextEx(Get(size), text, new Vector2(x, y - (Pixels(size) - size) / 2), Pixels(size), 0, color);

    /// <summary>Text over the 3D world stays readable on both sky and terrain.</summary>
    public static void Shadowed(string text, int x, int y, int size, Color color)
    {
        Text(text, x + 1, y + 2, size, new Color(0, 0, 0, 190));
        Text(text, x, y, size, color);
    }

    public static void Pill(string text, int centerX, int y, int size, Color color)
    {
        int width = Measure(text, size) + 24;
        Raylib.DrawRectangleRounded(new(centerX - width / 2, y, width, size + 14), .35f, 6, new Color(12, 17, 24, 215));
        Text(text, centerX - width / 2 + 12, y + 7, size, color);
    }
}
