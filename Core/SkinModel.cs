using System.Numerics;
using Raylib_cs;

namespace BlockCircuit;

/// <summary>A textured player model. One skin pixel is 1/32 of the 1.8-block body.</summary>
sealed class SkinModel : IDisposable
{
    const float Pixel = 1.8f / 32;
    // Transparent skin pixels must not write depth, or the outer layer would hide what is behind it.
    const string Cutout = """
        #version 330
        in vec2 fragTexCoord;
        in vec4 fragColor;
        uniform sampler2D texture0;
        out vec4 finalColor;
        void main()
        {
            vec4 texel = texture(texture0, fragTexCoord);
            if (texel.a < 0.1) discard;
            finalColor = texel * fragColor;
        }
        """;
    static Shader shader;
    static bool shaderReady;
    readonly Texture2D texture;
    readonly bool slim, legacy;

    SkinModel(Image image, bool slim)
    {
        legacy = image.Height == SkinFile.Size / 2;
        this.slim = slim;
        texture = Raylib.LoadTextureFromImage(image);
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
    }

    public static unsafe SkinModel? Load(byte[] png)
    {
        if (!SkinFile.TryValidate(png, out int height)) return null;
        Image image;
        fixed (byte* data = png)
        {
            Span<byte> type = ".png\0"u8.ToArray();
            fixed (byte* name = type) image = Raylib.LoadImageFromMemory((sbyte*)name, data, png.Length);
        }
        if (image.Data is null || image.Width != SkinFile.Size || image.Height != height) return null;
        try
        {
            // Slim (3-pixel arm) skins leave the fourth arm column empty.
            bool slim = height == SkinFile.Size && Raylib.GetImageColor(image, 54, 20).A == 0;
            return new SkinModel(image, slim);
        }
        finally { Raylib.UnloadImage(image); }
    }

    /// <summary>An original default outfit painted into the standard layout.</summary>
    public static SkinModel Default()
    {
        var image = Raylib.GenImageColor(SkinFile.Size, SkinFile.Size, new Color(0, 0, 0, 0));
        var skin = new Color(211, 169, 129, 255);
        var hair = new Color(73, 55, 43, 255);
        var coat = new Color(48, 117, 145, 255);
        var trousers = new Color(40, 53, 73, 255);
        void Part(SkinPart part, Color color)
        {
            var faces = SkinFile.Faces(SkinFile.Box(part, false, false, false)!.Value);
            for (int i = 0; i < faces.Length; i++)
                Raylib.ImageDrawRectangle(ref image, faces[i].X, faces[i].Y, faces[i].Width, faces[i].Height,
                    i is 0 or 1 ? new Color((byte)(color.R * .85f), (byte)(color.G * .85f), (byte)(color.B * .85f), (byte)255) : color);
        }
        Part(SkinPart.Head, skin);
        Part(SkinPart.Body, coat);
        Part(SkinPart.RightArm, coat);
        Part(SkinPart.LeftArm, coat);
        Part(SkinPart.RightLeg, trousers);
        Part(SkinPart.LeftLeg, trousers);
        // Hair on top, back and sides, then the face and hands.
        Raylib.ImageDrawRectangle(ref image, 8, 0, 8, 8, hair);
        Raylib.ImageDrawRectangle(ref image, 24, 8, 8, 6, hair);
        Raylib.ImageDrawRectangle(ref image, 0, 8, 8, 3, hair);
        Raylib.ImageDrawRectangle(ref image, 16, 8, 8, 3, hair);
        Raylib.ImageDrawRectangle(ref image, 8, 8, 8, 2, hair);
        foreach (int x in new[] { 9, 13 })
        {
            Raylib.ImageDrawRectangle(ref image, x, 12, 2, 1, new Color(240, 244, 248, 255));
            Raylib.ImageDrawRectangle(ref image, x == 9 ? 10 : 13, 12, 1, 1, new Color(22, 29, 40, 255));
        }
        Raylib.ImageDrawRectangle(ref image, 11, 14, 2, 1, new Color(150, 100, 80, 255));
        foreach (var (x, y) in new[] { (40, 29), (32, 61) }) Raylib.ImageDrawRectangle(ref image, x, y, 16, 3, skin);
        try { return new SkinModel(image, false); }
        finally { Raylib.UnloadImage(image); }
    }

    /// <summary>Draws at the feet position. Swing is the current leg angle in degrees.</summary>
    public void Draw(Vector3 feet, float yaw, float pitch, float swing, float height)
    {
        BeginCutout();
        Rlgl.PushMatrix();
        try
        {
            Rlgl.Translatef(feet.X, feet.Y, feet.Z);
            Rlgl.Rotatef(yaw * 180f / MathF.PI, 0, 1, 0);
            // Sneaking shortens the body to its collision height.
            Rlgl.Scalef(Pixel, Pixel * (height / 1.8f), Pixel);
            float armWidth = slim ? 3 : 4;
            float armX = 4 + armWidth / 2;
            Limb(SkinPart.Body, new(0, 24, 0), new(0, -6, 0), 0);
            Limb(SkinPart.RightArm, new(-armX, 22, 0), new(0, -4, 0), -swing);
            Limb(SkinPart.LeftArm, new(armX, 22, 0), new(0, -4, 0), swing);
            Limb(SkinPart.RightLeg, new(-2, 12, 0), new(0, -6, 0), swing);
            Limb(SkinPart.LeftLeg, new(2, 12, 0), new(0, -6, 0), -swing);
            Limb(SkinPart.Head, new(0, 24, 0), new(0, 4, 0), -pitch * 180f / MathF.PI);
        }
        finally
        {
            Rlgl.PopMatrix();
            EndCutout();
        }
    }

    /// <summary>The right arm alone, pointing along -Z from the current matrix, for first person.</summary>
    public void DrawArm()
    {
        BeginCutout();
        Rlgl.PushMatrix();
        try
        {
            Rlgl.Rotatef(90, 1, 0, 0);
            Rlgl.Scalef(.0625f, .0625f, .0625f);
            Emit(SkinPart.RightArm, false, Vector3.Zero);
            Emit(SkinPart.RightArm, true, Vector3.Zero);
        }
        finally
        {
            Rlgl.PopMatrix();
            EndCutout();
        }
    }

    void Limb(SkinPart part, Vector3 pivot, Vector3 center, float degrees)
    {
        Rlgl.PushMatrix();
        Rlgl.Translatef(pivot.X, pivot.Y, pivot.Z);
        Rlgl.Rotatef(degrees, 1, 0, 0);
        Emit(part, false, center);
        Emit(part, true, center);
        Rlgl.PopMatrix();
    }

    void Emit(SkinPart part, bool outer, Vector3 center)
    {
        if (SkinFile.Box(part, outer, slim, legacy) is not { } box) return;
        float grow = outer ? part == SkinPart.Head ? 1f : .5f : 0;
        var size = new Vector3(box.Width + grow, box.Height + grow, box.Depth + grow);
        var origin = center - size / 2;
        var faces = SkinFile.Faces(box);
        float rows = legacy ? SkinFile.Size / 2 : SkinFile.Size;
        Rlgl.SetTexture(texture.Id);
        Rlgl.Begin((int)DrawMode.Quads);
        for (int face = 0; face < 6; face++)
        {
            var area = faces[face];
            float u0 = area.X / (float)SkinFile.Size, u1 = (area.X + area.Width) / (float)SkinFile.Size;
            if (area.Mirrored) (u0, u1) = (u1, u0);
            float v0 = area.Y / rows, v1 = (area.Y + area.Height) / rows;
            byte light = face == 2 ? (byte)255 : face == 3 ? (byte)150 : face < 2 ? (byte)190 : (byte)225;
            Rlgl.Color4ub(light, light, light, 255);
            for (int corner = 0; corner < 4; corner++)
            {
                Rlgl.TexCoord2f(corner is 0 or 3 ? u0 : u1, corner < 2 ? v1 : v0);
                var vertex = origin + BlockRenderer.CubeFaces[face][corner] * size;
                Rlgl.Vertex3f(vertex.X, vertex.Y, vertex.Z);
            }
        }
        Rlgl.End();
        Rlgl.SetTexture(0);
    }

    static void BeginCutout()
    {
        if (!shaderReady)
        {
            shader = Raylib.LoadShaderFromMemory(null, Cutout);
            shaderReady = true;
        }
        Raylib.BeginShaderMode(shader);
    }

    static void EndCutout() => Raylib.EndShaderMode();

    public void Dispose() => Raylib.UnloadTexture(texture);
}
