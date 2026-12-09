using System.Numerics;

namespace BlockCircuit.Graphics;

public struct Color(int r, int g, int b, int a)
{
    public byte R = (byte)r, G = (byte)g, B = (byte)b, A = (byte)a;
    public static Color White => new(255, 255, 255, 255);
    public static Color Black => new(0, 0, 0, 255);
    public static Color Blank => new(0, 0, 0, 0);
    public static Color Magenta => new(255, 0, 255, 255);
}

public struct Rectangle(float x, float y, float width, float height)
{
    public float X = x, Y = y, Width = width, Height = height;
}

public enum CameraProjection { Perspective }

public struct Camera3D
{
    public Vector3 Position, Target, Up;
    public float FovY;
    public CameraProjection Projection;
}

/// <summary>GLFW key codes.</summary>
public enum KeyboardKey
{
    Null = 0, Space = 32, Slash = 47, One = 49, Two = 50,
    A = 65, C = 67, D = 68, E = 69, H = 72, O = 79, Q = 81, S = 83, T = 84, V = 86, W = 87, Y = 89, Z = 90,
    Escape = 256, Enter = 257, Tab = 258, Backspace = 259, Delete = 261, Right = 262, Left = 263, Down = 264, Up = 265,
    PageUp = 266, PageDown = 267, Home = 268, End = 269,
    F1 = 290, F2 = 291, F3 = 292, F4 = 293, F5 = 294, F6 = 295, F8 = 297, F10 = 299,
    LeftShift = 340, LeftControl = 341, RightShift = 344, RightControl = 345
}

public enum MouseButton { Left = 0, Right = 1, Middle = 2 }

[Flags]
public enum ConfigFlags { ResizableWindow = 4, Msaa4xHint = 32 }

public enum DrawMode { Quads = 7 }
public enum TextureFilter { Point, Bilinear }

public readonly record struct Texture2D(uint Id, int Width, int Height);

/// <summary>RGBA pixels in CPU memory.</summary>
public sealed class Image(int width, int height, Color[] pixels)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public Color[] Pixels { get; } = pixels;
}
