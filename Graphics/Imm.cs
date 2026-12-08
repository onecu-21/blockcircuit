using System.Numerics;

namespace BlockCircuit.Graphics;

/// <summary>Immediate-mode quads with a CPU matrix stack.</summary>
public static class Imm
{
    static readonly Stack<Matrix4x4> stack = new();
    static Matrix4x4 model = Matrix4x4.Identity;
    static readonly Vertex[] quad = new Vertex[4];
    static readonly List<Vertex> pending = [];
    static int corners;
    static uint texture;
    static Vector2 texCoord;
    static Color color = Color.White;

    internal static bool DepthTest { get; private set; } = true;
    internal static bool DepthMask { get; private set; } = true;

    internal static void Reset()
    {
        stack.Clear();
        model = Matrix4x4.Identity;
        pending.Clear();
        corners = 0;
        texture = 0;
        color = Color.White;
        DepthTest = DepthMask = true;
    }

    internal static Vector3 Apply(Vector3 value) => Vector3.Transform(value, model);

    public static void PushMatrix() => stack.Push(model);
    public static void PopMatrix() => model = stack.Pop();
    public static void Translatef(float x, float y, float z) => model = Matrix4x4.CreateTranslation(x, y, z) * model;
    public static void Rotatef(float degrees, float x, float y, float z) =>
        model = Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(new(x, y, z)), degrees * MathF.PI / 180f) * model;
    public static void Scalef(float x, float y, float z) => model = Matrix4x4.CreateScale(x, y, z) * model;

    public static void SetTexture(uint id) => texture = id;

    public static void Begin(int mode)
    {
        if (mode != (int)DrawMode.Quads) throw new NotSupportedException("Only quads are drawn this way.");
        pending.Clear();
        corners = 0;
    }

    public static void Color4ub(byte r, byte g, byte b, byte a) => color = new(r, g, b, a);
    public static void TexCoord2f(float u, float v) => texCoord = new(u, v);

    public static void Vertex3f(float x, float y, float z)
    {
        quad[corners++] = new() { Position = Apply(new(x, y, z)), TexCoord = texture == 0 ? default : texCoord, Color = color };
        if (corners < 4) return;
        corners = 0;
        pending.Add(quad[0]); pending.Add(quad[1]); pending.Add(quad[2]);
        pending.Add(quad[0]); pending.Add(quad[2]); pending.Add(quad[3]);
    }

    public static void End()
    {
        Gpu.Draw(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(pending), Gfx.CurrentState, texture, Gfx.CurrentMatrix);
        pending.Clear();
    }

    /// <summary>Draws queued so far keep their order relative to what follows.</summary>
    public static void DrawRenderBatchActive() => Gpu.Flush();
    public static void EnableDepthTest() => DepthTest = true;
    public static void DisableDepthTest() => DepthTest = false;
    public static void EnableDepthMask() => DepthMask = true;
    public static void DisableDepthMask() => DepthMask = false;
}
