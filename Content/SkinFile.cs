using System.Buffers.Binary;

namespace BlockCircuit;

public enum SkinPart { Head, Body, RightArm, LeftArm, RightLeg, LeftLeg }
/// <summary>A pixel rectangle in a skin image; a mirrored face is read right to left.</summary>
public readonly record struct SkinFace(int X, int Y, int Width, int Height, bool Mirrored = false);
/// <summary>A model box in skin pixels, with its unfolded texture origin.</summary>
public readonly record struct SkinBox(int U, int V, int Width, int Height, int Depth, bool Mirrored = false);

/// <summary>The Minecraft Java skin layout: 64x64, or the older 64x32 that mirrors the right limbs.</summary>
public static class SkinFile
{
    public const int Size = 64;
    public const int MaximumBytes = 48 * 1024;

    /// <summary>Checks the size and PNG header before any decoding, so oversized images are never expanded.</summary>
    public static bool TryValidate(ReadOnlySpan<byte> png, out int height)
    {
        height = 0;
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (png.Length is < 45 or > MaximumBytes || !png.StartsWith(signature) || !png.Slice(12, 4).SequenceEqual("IHDR"u8)) return false;
        int width = BinaryPrimitives.ReadInt32BigEndian(png[16..]);
        int rows = BinaryPrimitives.ReadInt32BigEndian(png[20..]);
        if (width != Size || rows is not (Size or Size / 2)) return false;
        height = rows;
        return true;
    }

    /// <summary>The base box or its outer layer. Null when this image has no such layer.</summary>
    public static SkinBox? Box(SkinPart part, bool outer, bool slim, bool legacy)
    {
        int arm = slim ? 3 : 4;
        if (legacy)
        {
            if (outer) return part == SkinPart.Head ? new(32, 0, 8, 8, 8) : null;
            if (part == SkinPart.LeftArm) return new(40, 16, 4, 12, 4, true);
            if (part == SkinPart.LeftLeg) return new(0, 16, 4, 12, 4, true);
        }
        return part switch
        {
            SkinPart.Head => new(outer ? 32 : 0, 0, 8, 8, 8),
            SkinPart.Body => new(16, outer ? 32 : 16, 8, 12, 4),
            SkinPart.RightArm => new(40, outer ? 32 : 16, arm, 12, 4),
            SkinPart.LeftArm => new(outer ? 48 : 32, 48, arm, 12, 4),
            SkinPart.RightLeg => new(0, outer ? 32 : 16, 4, 12, 4),
            _ => new(outer ? 0 : 16, 48, 4, 12, 4)
        };
    }

    /// <summary>Faces in +X, -X, +Y, -Y, +Z (front), -Z order. The character's right hand is toward -X.</summary>
    public static SkinFace[] Faces(SkinBox box)
    {
        var (u, v, w, h, d, mirrored) = box;
        SkinFace[] faces =
        [
            new(u + d + w, v + d, d, h), new(u, v + d, d, h), new(u + d, v, w, d), new(u + d + w, v, w, d),
            new(u + d, v + d, w, h), new(u + d + w + d, v + d, w, h)
        ];
        if (!mirrored) return faces;
        (faces[0], faces[1]) = (faces[1], faces[0]);
        return faces.Select(face => face with { Mirrored = true }).ToArray();
    }
}
