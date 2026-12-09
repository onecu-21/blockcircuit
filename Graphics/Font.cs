using System.Numerics;
using static StbTrueTypeSharp.StbTrueType;

namespace BlockCircuit.Graphics;

/// <summary>A TrueType face rasterized into a texture at one pixel height.</summary>
public sealed class Font
{
    public readonly record struct Glyph(Rectangle Source, Vector2 Offset, float Advance);
    readonly Dictionary<int, Glyph> glyphs = [];
    public Texture2D Texture { get; private set; }

    public static unsafe Font Load(string path, int pixels, IReadOnlyList<int> codepoints)
    {
        byte[] data;
        if (File.Exists(path)) data = File.ReadAllBytes(path);
        else
        {
            // Single-file releases ship without an Assets folder.
            using var stream = typeof(Font).Assembly.GetManifestResourceStream("BlockCircuit.font." + Path.GetFileName(path))
                ?? throw new FileNotFoundException("Font is missing.", path);
            using var copy = new MemoryStream(); stream.CopyTo(copy); data = copy.ToArray();
        }
        var font = new Font();
        int size = 256;
        while (size * size < codepoints.Count * pixels * pixels) size *= 2;
        var image = Gfx.GenImageColor(size, size, new Color(255, 255, 255, 0));
        fixed (byte* file = data)
        {
            var info = new stbtt_fontinfo();
            if (stbtt_InitFont(info, file, 0) == 0) throw new InvalidDataException("Unreadable font: " + path);
            float scale = stbtt_ScaleForPixelHeight(info, pixels);
            int ascent;
            stbtt_GetFontVMetrics(info, &ascent, null, null);
            int x = 1, y = 1, rowHeight = 0;
            foreach (int codepoint in codepoints)
            {
                int width, height, left, top, advance;
                byte* bitmap = stbtt_GetCodepointBitmap(info, scale, scale, codepoint, &width, &height, &left, &top);
                stbtt_GetCodepointHMetrics(info, codepoint, &advance, null);
                if (x + width + 1 >= size) { x = 1; y += rowHeight + 1; rowHeight = 0; }
                if (y + height + 1 >= size) throw new InvalidOperationException("Font atlas is too small.");
                for (int row = 0; row < height; row++)
                    for (int column = 0; column < width; column++)
                        image.Pixels[(y + row) * size + x + column] = new(255, 255, 255, bitmap[row * width + column]);
                if (bitmap != null) stbtt_FreeBitmap(bitmap, null);
                font.glyphs[codepoint] = new(new(x, y, width, height), new(left, top + (int)(ascent * scale)), (int)(advance * scale));
                x += width + 1;
                rowHeight = Math.Max(rowHeight, height);
            }
        }
        font.Texture = Gfx.LoadTextureFromImage(image, TextureFilter.Bilinear);
        return font;
    }

    Glyph Get(char c) => glyphs.TryGetValue(c, out var glyph) ? glyph : glyphs['?'];

    public float Measure(string text)
    {
        float width = 0;
        foreach (char c in text) width += Get(c).Advance;
        return width;
    }

    public void Draw(string text, Vector2 position, Color color)
    {
        float x = position.X;
        foreach (char c in text)
        {
            var glyph = Get(c);
            if (c != ' ' && glyph.Source.Width > 0)
                Gfx.GlyphQuad(Texture, glyph.Source, new(x + glyph.Offset.X, position.Y + glyph.Offset.Y, glyph.Source.Width, glyph.Source.Height), color);
            x += glyph.Advance;
        }
    }
}
