using System.Numerics;
using BlockCircuit.Graphics;

namespace BlockCircuit;

/// <summary>IBM Plex Sans text, rasterized once per on-screen size. Sizes keep their layout meaning.</summary>
static class Ui
{
    static readonly Dictionary<(int Size, bool Bold), Font> Fonts = [];
    static int generation;
    // Latin-1 plus the few symbols the interface uses.
    static readonly int[] Glyphs = [.. Enumerable.Range(32, 95), .. Enumerable.Range(160, 96), 0x2013, 0x2014, 0x2018, 0x2019, 0x2022, 0x221E];

    // Layout sizes are drawn slightly larger, and anything under 14px is hard to read.
    static int Pixels(int size) => Math.Max(14, (int)MathF.Round(size * 1.15f));

    static Font Get(int size)
    {
        // A reopened window has a new graphics device.
        if (generation != Gfx.Generation) { Fonts.Clear(); generation = Gfx.Generation; }
        int pixels = Pixels(size);
        var key = (pixels, size >= 20);
        if (Fonts.TryGetValue(key, out var font)) return font!;
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "fonts", key.Item2 ? "IBMPlexSans-SemiBold.ttf" : "IBMPlexSans-Medium.ttf");
        font = Font.Load(path, pixels, Glyphs);
        Fonts[key] = font;
        return font;
    }

    public static int Measure(string text, int size) => (int)MathF.Ceiling(Get(size).Measure(text));

    public static void Text(string text, int x, int y, int size, Color color) =>
        Get(size).Draw(text, new Vector2(x, y - (Pixels(size) - size) / 2), color);

    /// <summary>Text over the 3D world stays readable on both sky and terrain.</summary>
    public static void Shadowed(string text, int x, int y, int size, Color color)
    {
        Text(text, x + 1, y + 2, size, new Color(0, 0, 0, 190));
        Text(text, x, y, size, color);
    }

    public static void Pill(string text, int centerX, int y, int size, Color color)
    {
        int width = Measure(text, size) + 24;
        Gfx.DrawRectangleRounded(new(centerX - width / 2, y, width, size + 14), .35f, 6, new Color(12, 17, 24, 215));
        Text(text, centerX - width / 2 + 12, y + 7, size, color);
    }
}
