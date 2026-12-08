using Silk.NET.Vulkan;
using Buffer = Silk.NET.Vulkan.Buffer;

namespace BlockCircuit.Graphics;

/// <summary>A host-visible buffer carved out of a shared memory block and kept mapped.</summary>
sealed unsafe class GpuBuffer
{
    public Buffer Handle;
    public byte* Mapped;
    public ulong Size;
    internal MemoryBlock Block = null!;
    internal ulong Offset, Length;
}

sealed unsafe class MemoryBlock
{
    public DeviceMemory Memory;
    public byte* Mapped;
    public readonly List<(ulong Offset, ulong Length)> Free = [];
}

/// <summary>Drivers limit the number of allocations (often 4096), far fewer than one per chunk buffer.</summary>
sealed unsafe class MemoryPool(Vk vk, Device device, PhysicalDevice physical)
{
    const ulong BlockSize = 32 * 1024 * 1024;
    readonly List<MemoryBlock> blocks = [];

    public uint FindType(uint allowed, MemoryPropertyFlags wanted)
    {
        vk.GetPhysicalDeviceMemoryProperties(physical, out var properties);
        for (int i = 0; i < properties.MemoryTypeCount; i++)
            if ((allowed & (1u << i)) != 0 && (properties.MemoryTypes[i].PropertyFlags & wanted) == wanted) return (uint)i;
        throw new InvalidOperationException("The graphics device has no suitable memory type.");
    }

    public GpuBuffer Create(ulong size, BufferUsageFlags usage)
    {
        var info = new BufferCreateInfo { SType = StructureType.BufferCreateInfo, Size = size, Usage = usage, SharingMode = SharingMode.Exclusive };
        Gpu.Check(vk.CreateBuffer(device, in info, null, out var handle), "create a buffer");
        vk.GetBufferMemoryRequirements(device, handle, out var needs);
        ulong alignment = Math.Max(256, needs.Alignment);
        ulong length = (needs.Size + alignment - 1) / alignment * alignment;

        MemoryBlock? owner = null;
        ulong offset = 0;
        foreach (var block in blocks)
        {
            for (int i = 0; i < block.Free.Count && owner is null; i++)
            {
                var (start, available) = block.Free[i];
                ulong aligned = (start + alignment - 1) / alignment * alignment;
                if (aligned + length > start + available) continue;
                block.Free.RemoveAt(i);
                if (aligned > start) block.Free.Add((start, aligned - start));
                if (start + available > aligned + length) block.Free.Add((aligned + length, start + available - aligned - length));
                owner = block;
                offset = aligned;
            }
            if (owner is not null) break;
        }
        if (owner is null)
        {
            ulong capacity = Math.Max(BlockSize, length);
            var allocate = new MemoryAllocateInfo
            {
                SType = StructureType.MemoryAllocateInfo,
                AllocationSize = capacity,
                MemoryTypeIndex = FindType(needs.MemoryTypeBits, MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit)
            };
            Gpu.Check(vk.AllocateMemory(device, in allocate, null, out var memory), "allocate buffer memory");
            void* mapped;
            Gpu.Check(vk.MapMemory(device, memory, 0, capacity, 0, &mapped), "map buffer memory");
            owner = new MemoryBlock { Memory = memory, Mapped = (byte*)mapped };
            blocks.Add(owner);
            if (capacity > length) owner.Free.Add((length, capacity - length));
        }
        Gpu.Check(vk.BindBufferMemory(device, handle, owner.Memory, offset), "bind buffer memory");
        return new GpuBuffer { Handle = handle, Mapped = owner.Mapped + offset, Size = size, Block = owner, Offset = offset, Length = length };
    }

    public void Release(GpuBuffer buffer)
    {
        vk.DestroyBuffer(device, buffer.Handle, null);
        var free = buffer.Block.Free;
        free.Add((buffer.Offset, buffer.Length));
        free.Sort(static (a, b) => a.Offset.CompareTo(b.Offset));
        for (int i = free.Count - 2; i >= 0; i--)
            if (free[i].Offset + free[i].Length == free[i + 1].Offset)
            {
                free[i] = (free[i].Offset, free[i].Length + free[i + 1].Length);
                free.RemoveAt(i + 1);
            }
    }

    public void Dispose()
    {
        foreach (var block in blocks) vk.FreeMemory(device, block.Memory, null);
        blocks.Clear();
    }
}
