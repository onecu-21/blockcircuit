using System.Numerics;
using StbImageSharp;
using StbImageWriteSharp;

namespace BlockCircuit.Graphics;

public static partial class Gfx
{
    static bool in3D;
    static Matrix4x4 projection2D, viewProjection;

    internal static Matrix4x4 CurrentMatrix => in3D ? viewProjection : projection2D;
    internal static DrawState CurrentState => in3D
        ? DrawState.Cull | (Imm.DepthTest ? DrawState.DepthTest : 0) | (Imm.DepthTest && Imm.DepthMask ? DrawState.DepthWrite : 0)
        : DrawState.None;

    public static void BeginDrawing()
    {
        Gpu.BeginFrame();
        in3D = false;
        projection2D = Matrix4x4.CreateOrthographicOffCenter(0, GetScreenWidth(), GetScreenHeight(), 0, 0, 1);
        Imm.Reset();
    }

    public static void ClearBackground(Color color) => Gpu.Clear(color);

    static Matrix4x4 ViewProjection(Camera3D camera, float aspect) =>
        Matrix4x4.CreateLookAt(camera.Position, camera.Target, camera.Up) *
        Matrix4x4.CreatePerspectiveFieldOfView(camera.FovY * MathF.PI / 180f, aspect, .01f, 1000f);

    public static void BeginMode3D(Camera3D camera)
    {
        Gpu.Flush();
        viewProjection = ViewProjection(camera, GetScreenWidth() / (float)GetScreenHeight());
        in3D = true;
    }

    public static void EndMode3D()
    {
        Gpu.Flush();
        in3D = false;
    }

    public static Vector2 GetWorldToScreen(Vector3 position, Camera3D camera)
    {
        int width = GetScreenWidth(), height = GetScreenHeight();
        var clip = Vector4.Transform(new Vector4(position, 1), ViewProjection(camera, width / (float)height));
        if (clip.W == 0) return default;
        return new((clip.X / clip.W + 1) * .5f * width, (1 - clip.Y / clip.W) * .5f * height);
    }

    public static bool CheckCollisionPointRec(Vector2 point, Rectangle r) =>
        point.X >= r.X && point.X < r.X + r.Width && point.Y >= r.Y && point.Y < r.Y + r.Height;

    public static void BeginScissorMode(int x, int y, int width, int height) => Gpu.SetScissor(x, y, width, height);
    public static void EndScissorMode() => Gpu.SetScissor();

    // ---- 2D shapes ----

    static void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd, uint texture = 0,
        Vector2 ta = default, Vector2 tb = default, Vector2 tc = default, Vector2 td = default)
    {
        Span<Vertex> v =
        [
            new() { Position = new(a, 0), TexCoord = ta, Color = ca }, new() { Position = new(b, 0), TexCoord = tb, Color = cb },
            new() { Position = new(c, 0), TexCoord = tc, Color = cc }, new() { Position = new(a, 0), TexCoord = ta, Color = ca },
            new() { Position = new(c, 0), TexCoord = tc, Color = cc }, new() { Position = new(d, 0), TexCoord = td, Color = cd }
        ];
        Gpu.Draw(v, CurrentState, texture, CurrentMatrix);
    }

    static void Fill(float x, float y, float width, float height, Color top, Color bottom) =>
        Quad(new(x, y), new(x, y + height), new(x + width, y + height), new(x + width, y), top, bottom, bottom, top);

    public static void DrawRectangle(int x, int y, int width, int height, Color color) => Fill(x, y, width, height, color, color);
    public static void DrawRectangleRec(Rectangle r, Color color) => Fill(r.X, r.Y, r.Width, r.Height, color, color);
    public static void DrawRectangleGradientV(int x, int y, int width, int height, Color top, Color bottom) => Fill(x, y, width, height, top, bottom);

    public static void DrawRectangleLines(int x, int y, int width, int height, Color color) =>
        DrawRectangleLinesEx(new(x, y, width, height), 1, color);

    public static void DrawRectangleLinesEx(Rectangle r, float thick, Color color)
    {
        Fill(r.X, r.Y, r.Width, thick, color, color);
        Fill(r.X, r.Y + r.Height - thick, r.Width, thick, color, color);
        Fill(r.X, r.Y + thick, thick, r.Height - thick * 2, color, color);
        Fill(r.X + r.Width - thick, r.Y + thick, thick, r.Height - thick * 2, color, color);
    }

    static void Fan(Vector2 center, float radius, float startDegrees, float sweepDegrees, int segments, Color inner, Color outer)
    {
        var v = new Vertex[segments * 3];
        Vector2 At(int i)
        {
            float angle = (startDegrees + sweepDegrees * i / segments) * MathF.PI / 180f;
            return center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
        }
        for (int i = 0; i < segments; i++)
        {
            v[i * 3] = new() { Position = new(center, 0), Color = inner };
            v[i * 3 + 1] = new() { Position = new(At(i + 1), 0), Color = outer };
            v[i * 3 + 2] = new() { Position = new(At(i), 0), Color = outer };
        }
        Gpu.Draw(v, CurrentState, 0, CurrentMatrix);
    }

    public static void DrawCircle(int x, int y, float radius, Color color) => Fan(new(x, y), radius, 0, 360, 36, color, color);
    public static void DrawCircleV(Vector2 center, float radius, Color color) => Fan(center, radius, 0, 360, 36, color, color);
    public static void DrawCircleGradient(int x, int y, float radius, Color inner, Color outer) => Fan(new(x, y), radius, 0, 360, 36, inner, outer);

    public static void DrawCircleLines(int x, int y, float radius, Color color)
    {
        Vector2 At(int i) => new Vector2(x, y) + new Vector2(MathF.Cos(i * MathF.Tau / 36), MathF.Sin(i * MathF.Tau / 36)) * radius;
        for (int i = 0; i < 36; i++)
        {
            var from = At(i); var to = At(i + 1);
            var side = Vector2.Normalize(new Vector2(from.Y - to.Y, to.X - from.X)) * .5f;
            Quad(from - side, from + side, to + side, to - side, color, color, color, color);
        }
    }

    public static void DrawRectangleRounded(Rectangle r, float roundness, int segments, Color color)
    {
        float radius = Math.Clamp(roundness, 0, 1) * Math.Min(r.Width, r.Height) / 2;
        if (radius < 1) { DrawRectangleRec(r, color); return; }
        Fill(r.X + radius, r.Y, r.Width - radius * 2, r.Height, color, color);
        Fill(r.X, r.Y + radius, radius, r.Height - radius * 2, color, color);
        Fill(r.X + r.Width - radius, r.Y + radius, radius, r.Height - radius * 2, color, color);
        int steps = Math.Max(4, segments);
        Fan(new(r.X + radius, r.Y + radius), radius, 180, 90, steps, color, color);
        Fan(new(r.X + r.Width - radius, r.Y + radius), radius, 270, 90, steps, color, color);
        Fan(new(r.X + r.Width - radius, r.Y + r.Height - radius), radius, 0, 90, steps, color, color);
        Fan(new(r.X + radius, r.Y + r.Height - radius), radius, 90, 90, steps, color, color);
    }

    public static void DrawTexturePro(Texture2D texture, Rectangle source, Rectangle destination, Vector2 origin, float rotation, Color tint)
    {
        float u0 = source.X / texture.Width, v0 = source.Y / texture.Height;
        float u1 = (source.X + source.Width) / texture.Width, v1 = (source.Y + source.Height) / texture.Height;
        var turn = Matrix3x2.CreateRotation(rotation * MathF.PI / 180f);
        Vector2 Corner(float x, float y) => Vector2.Transform(new Vector2(x, y) - origin, turn) + new Vector2(destination.X, destination.Y);
        Quad(Corner(0, 0), Corner(0, destination.Height), Corner(destination.Width, destination.Height), Corner(destination.Width, 0),
            tint, tint, tint, tint, texture.Id, new(u0, v0), new(u0, v1), new(u1, v1), new(u1, v0));
    }

    internal static void GlyphQuad(Texture2D texture, Rectangle source, Rectangle destination, Color color) =>
        DrawTexturePro(texture, source, destination, Vector2.Zero, 0, color);

    // ---- 3D shapes ----

    static readonly Vector3[][] Faces =
    [
        [new(1,0,1),new(1,0,0),new(1,1,0),new(1,1,1)], [new(0,0,0),new(0,0,1),new(0,1,1),new(0,1,0)],
        [new(0,1,1),new(1,1,1),new(1,1,0),new(0,1,0)], [new(0,0,0),new(1,0,0),new(1,0,1),new(0,0,1)],
        [new(0,0,1),new(1,0,1),new(1,1,1),new(0,1,1)], [new(1,0,0),new(0,0,0),new(0,1,0),new(1,1,0)]
    ];

    public static void DrawCube(Vector3 position, float width, float height, float length, Color color)
    {
        var size = new Vector3(width, height, length);
        Imm.SetTexture(0);
        Imm.Begin((int)DrawMode.Quads);
        Imm.Color4ub(color.R, color.G, color.B, color.A);
        foreach (var face in Faces)
            foreach (var corner in face)
            {
                var v = position + (corner - new Vector3(.5f)) * size;
                Imm.Vertex3f(v.X, v.Y, v.Z);
            }
        Imm.End();
    }

    static void Lines(ReadOnlySpan<Vertex> vertices) => Gpu.Draw(vertices, CurrentState & ~DrawState.Cull | DrawState.Lines, 0, CurrentMatrix);

    public static void DrawLine3D(Vector3 from, Vector3 to, Color color) =>
        Lines([new() { Position = Imm.Apply(from), Color = color }, new() { Position = Imm.Apply(to), Color = color }]);

    public static void DrawCubeWires(Vector3 position, float width, float height, float length, Color color)
    {
        var half = new Vector3(width, height, length) / 2;
        Vector3 Corner(int i) => position + new Vector3((i & 1) == 0 ? -half.X : half.X, (i & 2) == 0 ? -half.Y : half.Y, (i & 4) == 0 ? -half.Z : half.Z);
        for (int i = 0; i < 8; i++)
            for (int bit = 1; bit < 8; bit <<= 1)
                if ((i & bit) == 0) DrawLine3D(Corner(i), Corner(i | bit), color);
    }

    public static void DrawCylinderEx(Vector3 start, Vector3 end, float startRadius, float endRadius, int sides, Color color)
    {
        var axis = Vector3.Normalize(end - start);
        var right = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) < .9f ? Vector3.UnitY : Vector3.UnitX));
        var up = Vector3.Cross(right, axis);
        Vector3 Around(Vector3 center, float radius, int i) => center + (right * MathF.Cos(i * MathF.Tau / sides) + up * MathF.Sin(i * MathF.Tau / sides)) * radius;
        var v = new List<Vertex>(sides * 12);
        void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            v.Add(new() { Position = Imm.Apply(a), Color = color });
            v.Add(new() { Position = Imm.Apply(b), Color = color });
            v.Add(new() { Position = Imm.Apply(c), Color = color });
        }
        for (int i = 0; i < sides; i++)
        {
            var a = Around(start, startRadius, i); var b = Around(start, startRadius, i + 1);
            var c = Around(end, endRadius, i + 1); var d = Around(end, endRadius, i);
            Triangle(a, b, c); Triangle(a, c, d);
            Triangle(start, b, a); Triangle(end, d, c);
        }
        Gpu.Draw(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(v), CurrentState, 0, CurrentMatrix);
    }

    // ---- Images and textures ----

    public static Image GenImageColor(int width, int height, Color color)
    {
        var pixels = new Color[width * height];
        Array.Fill(pixels, color);
        return new(width, height, pixels);
    }

    /// <summary>Null when the data cannot be decoded. Callers check sizes before trusting a file.</summary>
    public static Image? LoadImageFromMemory(byte[] data)
    {
        try
        {
            var decoded = ImageResult.FromMemory(data, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
            var pixels = new Color[decoded.Width * decoded.Height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new(decoded.Data[i * 4], decoded.Data[i * 4 + 1], decoded.Data[i * 4 + 2], decoded.Data[i * 4 + 3]);
            return new(decoded.Width, decoded.Height, pixels);
        }
        catch (Exception) { return null; }
    }

    public static Color GetImageColor(Image image, int x, int y) =>
        (uint)x < image.Width && (uint)y < image.Height ? image.Pixels[y * image.Width + x] : default;

    public static void ImageDrawRectangle(Image image, int x, int y, int width, int height, Color color)
    {
        for (int row = Math.Max(0, y); row < Math.Min(image.Height, y + height); row++)
            for (int column = Math.Max(0, x); column < Math.Min(image.Width, x + width); column++)
                image.Pixels[row * image.Width + column] = color;
    }

    public static void ExportImage(Image image, string path)
    {
        var data = new byte[image.Pixels.Length * 4];
        for (int i = 0; i < image.Pixels.Length; i++)
        {
            var p = image.Pixels[i];
            data[i * 4] = p.R; data[i * 4 + 1] = p.G; data[i * 4 + 2] = p.B; data[i * 4 + 3] = p.A;
        }
        using var stream = File.Create(path);
        new ImageWriter().WritePng(data, image.Width, image.Height, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, stream);
    }

    /// <summary>Saves the last finished frame as a PNG.</summary>
    public static void TakeScreenshot(string path) => ExportImage(Gpu.ReadFrame(), path);

    public static Texture2D LoadTextureFromImage(Image image, TextureFilter filter = TextureFilter.Point) =>
        new(Gpu.CreateTexture(image.Width, image.Height, image.Pixels, filter), image.Width, image.Height);

    public static void UnloadTexture(Texture2D texture) => Gpu.RetireTexture(texture.Id);
}
