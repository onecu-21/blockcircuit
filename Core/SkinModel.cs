using System.Numerics;
using BlockCircuit.Graphics;

namespace BlockCircuit;

/// <summary>A textured player model. One skin pixel is 1/32 of the 1.8-block body.</summary>
sealed class SkinModel : IDisposable
{
    const float Pixel = 1.8f / 32;
    readonly Texture2D texture;
    readonly bool slim, legacy;

    SkinModel(Image image, bool slim)
    {
        legacy = image.Height == SkinFile.Size / 2;
        this.slim = slim;
        texture = Gfx.LoadTextureFromImage(image);
    }

    public static SkinModel? Load(byte[] png)
    {
        if (!SkinFile.TryValidate(png, out int height)) return null;
        var image = Gfx.LoadImageFromMemory(png);
        if (image is null || image.Width != SkinFile.Size || image.Height != height) return null;
        // Slim (3-pixel arm) skins leave the fourth arm column empty.
        bool slim = height == SkinFile.Size && Gfx.GetImageColor(image, 54, 20).A == 0;
        return new SkinModel(image, slim);
    }

    /// <summary>An original default outfit painted into the standard layout.</summary>
    public static SkinModel Default()
    {
        var image = Gfx.GenImageColor(SkinFile.Size, SkinFile.Size, new Color(0, 0, 0, 0));
        var skin = new Color(211, 169, 129, 255);
        var hair = new Color(73, 55, 43, 255);
        var coat = new Color(48, 117, 145, 255);
        var trousers = new Color(40, 53, 73, 255);
        void Part(SkinPart part, Color color)
        {
            var faces = SkinFile.Faces(SkinFile.Box(part, false, false, false)!.Value);
            for (int i = 0; i < faces.Length; i++)
                Gfx.ImageDrawRectangle(image, faces[i].X, faces[i].Y, faces[i].Width, faces[i].Height,
                    i is 0 or 1 ? new Color((byte)(color.R * .85f), (byte)(color.G * .85f), (byte)(color.B * .85f), (byte)255) : color);
        }
        Part(SkinPart.Head, skin);
        Part(SkinPart.Body, coat);
        Part(SkinPart.RightArm, coat);
        Part(SkinPart.LeftArm, coat);
        Part(SkinPart.RightLeg, trousers);
        Part(SkinPart.LeftLeg, trousers);
        // Hair on top, back and sides, then the face and hands.
        Gfx.ImageDrawRectangle(image, 8, 0, 8, 8, hair);
        Gfx.ImageDrawRectangle(image, 24, 8, 8, 6, hair);
        Gfx.ImageDrawRectangle(image, 0, 8, 8, 3, hair);
        Gfx.ImageDrawRectangle(image, 16, 8, 8, 3, hair);
        Gfx.ImageDrawRectangle(image, 8, 8, 8, 2, hair);
        foreach (int x in new[] { 9, 13 })
        {
            Gfx.ImageDrawRectangle(image, x, 12, 2, 1, new Color(240, 244, 248, 255));
            Gfx.ImageDrawRectangle(image, x == 9 ? 10 : 13, 12, 1, 1, new Color(22, 29, 40, 255));
        }
        Gfx.ImageDrawRectangle(image, 11, 14, 2, 1, new Color(150, 100, 80, 255));
        foreach (var (x, y) in new[] { (40, 29), (32, 61) }) Gfx.ImageDrawRectangle(image, x, y, 16, 3, skin);
        return new SkinModel(image, false);
    }

    /// <summary>Draws at the feet position. Swing is the current leg angle in degrees.</summary>
    public void Draw(Vector3 feet, float yaw, float pitch, float swing, float height)
    {
        Imm.PushMatrix();
        try
        {
            Imm.Translatef(feet.X, feet.Y, feet.Z);
            Imm.Rotatef(yaw * 180f / MathF.PI, 0, 1, 0);
            // Sneaking shortens the body to its collision height.
            Imm.Scalef(Pixel, Pixel * (height / 1.8f), Pixel);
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
            Imm.PopMatrix();
        }
    }

    /// <summary>The right arm alone, pointing along -Z from the current matrix, for first person.</summary>
    public void DrawArm()
    {
        Imm.PushMatrix();
        try
        {
            Imm.Rotatef(90, 1, 0, 0);
            Imm.Scalef(.0625f, .0625f, .0625f);
            Emit(SkinPart.RightArm, false, Vector3.Zero);
            Emit(SkinPart.RightArm, true, Vector3.Zero);
        }
        finally
        {
            Imm.PopMatrix();
        }
    }

    void Limb(SkinPart part, Vector3 pivot, Vector3 center, float degrees)
    {
        Imm.PushMatrix();
        Imm.Translatef(pivot.X, pivot.Y, pivot.Z);
        Imm.Rotatef(degrees, 1, 0, 0);
        Emit(part, false, center);
        Emit(part, true, center);
        Imm.PopMatrix();
    }

    void Emit(SkinPart part, bool outer, Vector3 center)
    {
        if (SkinFile.Box(part, outer, slim, legacy) is not { } box) return;
        float grow = outer ? part == SkinPart.Head ? 1f : .5f : 0;
        var size = new Vector3(box.Width + grow, box.Height + grow, box.Depth + grow);
        var origin = center - size / 2;
        var faces = SkinFile.Faces(box);
        float rows = legacy ? SkinFile.Size / 2 : SkinFile.Size;
        Imm.SetTexture(texture.Id);
        Imm.Begin((int)DrawMode.Quads);
        for (int face = 0; face < 6; face++)
        {
            var area = faces[face];
            float u0 = area.X / (float)SkinFile.Size, u1 = (area.X + area.Width) / (float)SkinFile.Size;
            if (area.Mirrored) (u0, u1) = (u1, u0);
            float v0 = area.Y / rows, v1 = (area.Y + area.Height) / rows;
            byte light = face == 2 ? (byte)255 : face == 3 ? (byte)150 : face < 2 ? (byte)190 : (byte)225;
            Imm.Color4ub(light, light, light, 255);
            for (int corner = 0; corner < 4; corner++)
            {
                Imm.TexCoord2f(corner is 0 or 3 ? u0 : u1, corner < 2 ? v1 : v0);
                var vertex = origin + BlockRenderer.CubeFaces[face][corner] * size;
                Imm.Vertex3f(vertex.X, vertex.Y, vertex.Z);
            }
        }
        Imm.End();
        Imm.SetTexture(0);
    }

    public void Dispose() => Gfx.UnloadTexture(texture);
}
