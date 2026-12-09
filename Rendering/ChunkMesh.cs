using System.Numerics;
using BlockCircuit.Graphics;

namespace BlockCircuit;

/// <summary>What a chunk draw needs besides its vertices.</summary>
public struct ChunkMaterial
{
    public Texture2D Atlas;
    public Vector3 ViewPosition;
    public Vector2 FogRange;
}

/// <summary>
/// A persistent, non-indexed GPU mesh. The capacity is independent of the active
/// vertex count, so an edited chunk can reuse all three vertex buffers.
/// Created, updated, drawn and disposed only on the render thread.
/// </summary>
public sealed unsafe class ChunkMesh : IDisposable
{
    GpuBuffer? positions, texCoords, colors;
    int capacity;
    bool disposed;

    public int VertexCount { get; private set; }
    public int TriangleCount => VertexCount / 3;
    public int Capacity => capacity;
    public int BufferCount => capacity == 0 ? 0 : 3;
    public long UploadCount { get; private set; }
    public long AllocationCount { get; private set; }
    public long ReleasedMeshCount { get; private set; }

    /// <summary>Call between BeginDrawing and the mesh's first draw of that frame.</summary>
    public void Update(CpuMeshData data)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(data);
        int count = data.VertexCount;
        if (count % 3 != 0 || data.Positions.Length != count * 3 ||
            data.TexCoords.Length != count * 2 || data.Colors.Length != count * 4)
            throw new ArgumentException("Malformed triangle mesh.", nameof(data));

        if (count == 0)
        {
            // Keep capacity for the next edit, but issue no draw or GPU upload.
            VertexCount = 0;
            return;
        }

        if (count > capacity)
        {
            int nextCapacity = Math.Max(96, capacity);
            while (nextCapacity < count) nextCapacity = checked(nextCapacity * 2);
            if (capacity != 0)
            {
                Release();
                ReleasedMeshCount++;
            }
            positions = Gpu.CreateBuffer((ulong)(nextCapacity * 3 * sizeof(float)));
            texCoords = Gpu.CreateBuffer((ulong)(nextCapacity * 2 * sizeof(float)));
            colors = Gpu.CreateBuffer((ulong)(nextCapacity * 4));
            capacity = nextCapacity;
            AllocationCount++;
        }

        data.Positions.AsSpan().CopyTo(new Span<float>(positions!.Mapped, data.Positions.Length));
        data.TexCoords.AsSpan().CopyTo(new Span<float>(texCoords!.Mapped, data.TexCoords.Length));
        data.Colors.AsSpan().CopyTo(new Span<byte>(colors!.Mapped, data.Colors.Length));
        VertexCount = count;
        UploadCount++;
    }

    public void Draw(in ChunkMaterial material, bool writeDepth = true)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (VertexCount == 0) return;
        var push = new PushData
        {
            Matrix = Gfx.CurrentMatrix,
            ViewPosition = new(material.ViewPosition, 0),
            FogRange = new(material.FogRange, 0, 0)
        };
        var state = DrawState.Cull | DrawState.DepthTest | (writeDepth ? DrawState.DepthWrite : 0);
        Gpu.DrawChunk(positions!, texCoords!, colors!, VertexCount, state, material.Atlas.Id, push);
    }

    void Release()
    {
        Gpu.Retire(positions!);
        Gpu.Retire(texCoords!);
        Gpu.Retire(colors!);
        positions = texCoords = colors = null;
    }

    public void Dispose()
    {
        if (disposed) return;
        if (capacity != 0)
        {
            Release();
            ReleasedMeshCount++;
        }
        VertexCount = capacity = 0;
        disposed = true;
    }
}
