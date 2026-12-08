using System.Numerics;
using System.Runtime.InteropServices;
using Silk.NET.Core;
using Silk.NET.Core.Native;
using Silk.NET.GLFW;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.EXT;
using Silk.NET.Vulkan.Extensions.KHR;
using Buffer = Silk.NET.Vulkan.Buffer;
using Semaphore = Silk.NET.Vulkan.Semaphore;
using VkImage = Silk.NET.Vulkan.Image;

namespace BlockCircuit.Graphics;

[StructLayout(LayoutKind.Sequential)]
struct Vertex { public Vector3 Position; public Vector2 TexCoord; public Color Color; }

[StructLayout(LayoutKind.Sequential)]
struct PushData { public Matrix4x4 Matrix; public Vector4 ViewPosition; public Vector4 FogRange; }

[Flags]
enum DrawState { None = 0, DepthTest = 1, DepthWrite = 2, Cull = 4, Lines = 8, Chunk = 16 }

/// <summary>
/// The Vulkan device and one frame in flight. Everything is drawn into an offscreen
/// target that is then copied to the window, so a screenshot is always available.
/// </summary>
static unsafe class Gpu
{
    const Format ColorFormat = Format.R8G8B8A8Unorm;

    sealed class Target
    {
        public VkImage Image;
        public DeviceMemory Memory;
        public ImageView View;
    }

    sealed class TextureEntry
    {
        public Target Target = null!;
        public Sampler Sampler;
        public DescriptorSet Set;
    }

    static Vk vk = null!;
    static Glfw glfw = null!;
    static WindowHandle* window;
    static Instance instance;
    static ExtDebugUtils? debugUtils;
    static DebugUtilsMessengerEXT messenger;
    static int validationErrors;
    static KhrSurface surfaceApi = null!;
    static KhrSwapchain swapchainApi = null!;
    static SurfaceKHR surface;
    static PhysicalDevice physical;
    static Device device;
    static Queue queue;
    static uint queueFamily;
    static CommandPool commandPool;
    static CommandBuffer commands;
    static Fence frameFence;
    static Semaphore acquired;
    static Semaphore[] rendered = [];
    static SwapchainKHR swapchain;
    static VkImage[] swapImages = [];
    static Extent2D swapExtent;
    static SampleCountFlags samples;
    static Format depthFormat;
    static RenderPass renderPass;
    static Framebuffer framebuffer;
    static Target color = null!, depth = null!, resolve = null!;
    static Extent2D extent;
    static DescriptorSetLayout setLayout;
    static DescriptorPool descriptorPool;
    static PipelineLayout pipelineLayout;
    static ShaderModule immediateVertex, immediateFragment, chunkVertex, chunkFragment;
    static readonly Dictionary<DrawState, Pipeline> pipelines = [];
    static MemoryPool memory = null!;
    static readonly Dictionary<uint, TextureEntry> textures = [];
    static uint nextTexture;
    static readonly List<GpuBuffer> retiredBuffers = [];
    static readonly List<TextureEntry> retiredTextures = [];

    // The immediate-mode stream for the current frame.
    static readonly List<GpuBuffer> streams = [];
    static int stream, streamUsed, batchStart;
    static DrawState batchState;
    static uint batchTexture;
    static PushData batchPush;
    const int StreamVertices = 65536;

    static bool recording, passOpen, ready;
    static Vector4 clearColor;
    static Rect2D? scissor;
    static Vector2 screen;

    public static string DeviceName { get; private set; } = "";

    public static void Check(Result result, string action)
    {
        if (result != Result.Success) throw new InvalidOperationException($"Vulkan could not {action}: {result}.");
    }

    public static void Initialize(Glfw api, WindowHandle* handle, int wantedSamples)
    {
        glfw = api;
        window = handle;
        vk = Vk.GetApi();
        validationErrors = 0;
        CreateInstance();
        VkNonDispatchableHandle surfaceHandle;
        int status = glfw.CreateWindowSurface(new VkHandle(instance.Handle), window, null, &surfaceHandle);
        if (status != 0) throw new InvalidOperationException("Vulkan could not create a window surface.");
        surface = surfaceHandle.ToSurface();
        CreateDevice();

        vk.GetPhysicalDeviceProperties(physical, out var properties);
        var supported = properties.Limits.FramebufferColorSampleCounts & properties.Limits.FramebufferDepthSampleCounts;
        samples = wantedSamples >= 4 && (supported & SampleCountFlags.Count4Bit) != 0 ? SampleCountFlags.Count4Bit : SampleCountFlags.Count1Bit;
        depthFormat = new[] { Format.D32Sfloat, Format.D24UnormS8Uint, Format.D16Unorm }.First(format =>
        {
            vk.GetPhysicalDeviceFormatProperties(physical, format, out var support);
            return (support.OptimalTilingFeatures & FormatFeatureFlags.DepthStencilAttachmentBit) != 0;
        });

        memory = new MemoryPool(vk, device, physical);
        var poolInfo = new CommandPoolCreateInfo { SType = StructureType.CommandPoolCreateInfo, Flags = CommandPoolCreateFlags.ResetCommandBufferBit, QueueFamilyIndex = queueFamily };
        Check(vk.CreateCommandPool(device, in poolInfo, null, out commandPool), "create a command pool");
        commands = AllocateCommands();
        var fenceInfo = new FenceCreateInfo { SType = StructureType.FenceCreateInfo, Flags = FenceCreateFlags.SignaledBit };
        Check(vk.CreateFence(device, in fenceInfo, null, out frameFence), "create a fence");
        acquired = CreateSemaphore();

        CreateDescriptors();
        CreateRenderPass();
        immediateVertex = Module(Shaders.Compile(Shaders.ImmediateVertex, true));
        immediateFragment = Module(Shaders.Compile(Shaders.ImmediateFragment, false));
        chunkVertex = Module(Shaders.Compile(Shaders.ChunkVertex, true));
        chunkFragment = Module(Shaders.Compile(Shaders.ChunkFragment, false));
        nextTexture = 0;
        // Texture 0 is plain white, for untextured shapes.
        CreateTexture(1, 1, [Color.White], TextureFilter.Point);
        ready = true;
        CreateSwapchain();
        CreateTargets();
    }

    static void CreateInstance()
    {
        byte** required = glfw.GetRequiredInstanceExtensions(out uint count);
        if (required == null) throw new InvalidOperationException("This system has no Vulkan driver that can present to a window.");
        var extensions = SilkMarshal.PtrToStringArray((nint)required, (int)count).ToList();
        var layers = new List<string>();
        if (Environment.GetEnvironmentVariable("BLOCKCIRCUIT_VK_VALIDATION") == "1")
        {
            uint available = 0;
            vk.EnumerateInstanceLayerProperties(&available, null);
            var properties = new LayerProperties[available];
            fixed (LayerProperties* first = properties) vk.EnumerateInstanceLayerProperties(&available, first);
            const string validation = "VK_LAYER_KHRONOS_validation";
            if (!properties.Any(layer => SilkMarshal.PtrToString((nint)layer.LayerName) == validation))
                throw new InvalidOperationException("Vulkan validation was requested but the layer is not installed.");
            layers.Add(validation);
            extensions.Add(ExtDebugUtils.ExtensionName);
        }
        var application = new ApplicationInfo { SType = StructureType.ApplicationInfo, ApiVersion = Vk.Version11 };
        byte** extensionNames = (byte**)SilkMarshal.StringArrayToPtr(extensions.ToArray());
        byte** layerNames = (byte**)SilkMarshal.StringArrayToPtr(layers.ToArray());
        try
        {
            var info = new InstanceCreateInfo
            {
                SType = StructureType.InstanceCreateInfo, PApplicationInfo = &application,
                EnabledExtensionCount = (uint)extensions.Count, PpEnabledExtensionNames = extensionNames,
                EnabledLayerCount = (uint)layers.Count, PpEnabledLayerNames = layerNames
            };
            Check(vk.CreateInstance(in info, null, out instance), "create an instance (is a Vulkan 1.1 driver installed?)");
        }
        finally
        {
            SilkMarshal.Free((nint)extensionNames);
            SilkMarshal.Free((nint)layerNames);
        }
        if (!vk.TryGetInstanceExtension(instance, out surfaceApi)) throw new InvalidOperationException("Vulkan surface support is missing.");
        if (layers.Count > 0 && vk.TryGetInstanceExtension(instance, out debugUtils))
        {
            var debug = new DebugUtilsMessengerCreateInfoEXT
            {
                SType = StructureType.DebugUtilsMessengerCreateInfoExt,
                MessageSeverity = DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt,
                MessageType = DebugUtilsMessageTypeFlagsEXT.ValidationBitExt | DebugUtilsMessageTypeFlagsEXT.GeneralBitExt,
                PfnUserCallback = (PfnDebugUtilsMessengerCallbackEXT)Validation
            };
            Check(debugUtils!.CreateDebugUtilsMessenger(instance, in debug, null, out messenger), "attach validation");
        }
    }

    static uint Validation(DebugUtilsMessageSeverityFlagsEXT severity, DebugUtilsMessageTypeFlagsEXT type,
        DebugUtilsMessengerCallbackDataEXT* data, void* user)
    {
        if (validationErrors++ < 20) Console.Error.WriteLine("Vulkan validation: " + Marshal.PtrToStringUTF8((nint)data->PMessage));
        return 0;
    }

    static void CreateDevice()
    {
        uint count = 0;
        vk.EnumeratePhysicalDevices(instance, &count, null);
        var devices = new PhysicalDevice[count];
        fixed (PhysicalDevice* first = devices) vk.EnumeratePhysicalDevices(instance, &count, first);
        int best = -1;
        foreach (var candidate in devices)
        {
            vk.GetPhysicalDeviceProperties(candidate, out var properties);
            uint families = 0;
            vk.GetPhysicalDeviceQueueFamilyProperties(candidate, &families, null);
            var queues = new QueueFamilyProperties[families];
            fixed (QueueFamilyProperties* first = queues) vk.GetPhysicalDeviceQueueFamilyProperties(candidate, &families, first);
            for (uint family = 0; family < families; family++)
            {
                surfaceApi.GetPhysicalDeviceSurfaceSupport(candidate, family, surface, out var presents);
                if ((queues[family].QueueFlags & QueueFlags.GraphicsBit) == 0 || !presents) continue;
                int score = properties.DeviceType switch { PhysicalDeviceType.DiscreteGpu => 3, PhysicalDeviceType.IntegratedGpu => 2, _ => 1 };
                if (score <= best) continue;
                best = score; physical = candidate; queueFamily = family;
                DeviceName = SilkMarshal.PtrToString((nint)properties.DeviceName) ?? "";
            }
        }
        if (best < 0) throw new InvalidOperationException("No Vulkan graphics device can draw to this window.");

        float priority = 1;
        var queueInfo = new DeviceQueueCreateInfo { SType = StructureType.DeviceQueueCreateInfo, QueueFamilyIndex = queueFamily, QueueCount = 1, PQueuePriorities = &priority };
        byte** names = (byte**)SilkMarshal.StringArrayToPtr([KhrSwapchain.ExtensionName]);
        try
        {
            var info = new DeviceCreateInfo
            {
                SType = StructureType.DeviceCreateInfo, QueueCreateInfoCount = 1, PQueueCreateInfos = &queueInfo,
                EnabledExtensionCount = 1, PpEnabledExtensionNames = names
            };
            Check(vk.CreateDevice(physical, in info, null, out device), "create a device");
        }
        finally { SilkMarshal.Free((nint)names); }
        vk.GetDeviceQueue(device, queueFamily, 0, out queue);
        if (!vk.TryGetDeviceExtension(instance, device, out swapchainApi)) throw new InvalidOperationException("Vulkan swapchain support is missing.");
    }

    static CommandBuffer AllocateCommands()
    {
        var info = new CommandBufferAllocateInfo { SType = StructureType.CommandBufferAllocateInfo, CommandPool = commandPool, Level = CommandBufferLevel.Primary, CommandBufferCount = 1 };
        Check(vk.AllocateCommandBuffers(device, in info, out var result), "allocate a command buffer");
        return result;
    }

    static Semaphore CreateSemaphore()
    {
        var info = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
        Check(vk.CreateSemaphore(device, in info, null, out var result), "create a semaphore");
        return result;
    }

    static ShaderModule Module(byte[] code)
    {
        fixed (byte* bytes = code)
        {
            var info = new ShaderModuleCreateInfo { SType = StructureType.ShaderModuleCreateInfo, CodeSize = (nuint)code.Length, PCode = (uint*)bytes };
            Check(vk.CreateShaderModule(device, in info, null, out var module), "load a shader");
            return module;
        }
    }

    static void CreateDescriptors()
    {
        var binding = new DescriptorSetLayoutBinding { Binding = 0, DescriptorType = DescriptorType.CombinedImageSampler, DescriptorCount = 1, StageFlags = ShaderStageFlags.FragmentBit };
        var layoutInfo = new DescriptorSetLayoutCreateInfo { SType = StructureType.DescriptorSetLayoutCreateInfo, BindingCount = 1, PBindings = &binding };
        Check(vk.CreateDescriptorSetLayout(device, in layoutInfo, null, out setLayout), "create a descriptor layout");
        var size = new DescriptorPoolSize { Type = DescriptorType.CombinedImageSampler, DescriptorCount = 1024 };
        var poolInfo = new DescriptorPoolCreateInfo { SType = StructureType.DescriptorPoolCreateInfo, Flags = DescriptorPoolCreateFlags.FreeDescriptorSetBit, MaxSets = 1024, PoolSizeCount = 1, PPoolSizes = &size };
        Check(vk.CreateDescriptorPool(device, in poolInfo, null, out descriptorPool), "create a descriptor pool");
        var range = new PushConstantRange { StageFlags = ShaderStageFlags.VertexBit | ShaderStageFlags.FragmentBit, Size = (uint)sizeof(PushData) };
        var layout = setLayout;
        var pipelineInfo = new PipelineLayoutCreateInfo { SType = StructureType.PipelineLayoutCreateInfo, SetLayoutCount = 1, PSetLayouts = &layout, PushConstantRangeCount = 1, PPushConstantRanges = &range };
        Check(vk.CreatePipelineLayout(device, in pipelineInfo, null, out pipelineLayout), "create a pipeline layout");
    }

    static void CreateRenderPass()
    {
        bool multisampled = samples != SampleCountFlags.Count1Bit;
        var attachments = stackalloc AttachmentDescription[3];
        attachments[0] = new AttachmentDescription
        {
            Format = ColorFormat, Samples = samples, LoadOp = AttachmentLoadOp.Clear,
            StoreOp = multisampled ? AttachmentStoreOp.DontCare : AttachmentStoreOp.Store,
            StencilLoadOp = AttachmentLoadOp.DontCare, StencilStoreOp = AttachmentStoreOp.DontCare,
            InitialLayout = ImageLayout.Undefined,
            FinalLayout = multisampled ? ImageLayout.ColorAttachmentOptimal : ImageLayout.TransferSrcOptimal
        };
        attachments[1] = new AttachmentDescription
        {
            Format = depthFormat, Samples = samples, LoadOp = AttachmentLoadOp.Clear, StoreOp = AttachmentStoreOp.DontCare,
            StencilLoadOp = AttachmentLoadOp.DontCare, StencilStoreOp = AttachmentStoreOp.DontCare,
            InitialLayout = ImageLayout.Undefined, FinalLayout = ImageLayout.DepthStencilAttachmentOptimal
        };
        attachments[2] = new AttachmentDescription
        {
            Format = ColorFormat, Samples = SampleCountFlags.Count1Bit, LoadOp = AttachmentLoadOp.DontCare, StoreOp = AttachmentStoreOp.Store,
            StencilLoadOp = AttachmentLoadOp.DontCare, StencilStoreOp = AttachmentStoreOp.DontCare,
            InitialLayout = ImageLayout.Undefined, FinalLayout = ImageLayout.TransferSrcOptimal
        };
        var colorReference = new AttachmentReference(0, ImageLayout.ColorAttachmentOptimal);
        var depthReference = new AttachmentReference(1, ImageLayout.DepthStencilAttachmentOptimal);
        var resolveReference = new AttachmentReference(2, ImageLayout.ColorAttachmentOptimal);
        var subpass = new SubpassDescription
        {
            PipelineBindPoint = PipelineBindPoint.Graphics, ColorAttachmentCount = 1, PColorAttachments = &colorReference,
            PDepthStencilAttachment = &depthReference, PResolveAttachments = multisampled ? &resolveReference : null
        };
        var dependencies = stackalloc SubpassDependency[2];
        var attachmentStages = PipelineStageFlags.ColorAttachmentOutputBit | PipelineStageFlags.EarlyFragmentTestsBit | PipelineStageFlags.LateFragmentTestsBit;
        var attachmentWrites = AccessFlags.ColorAttachmentWriteBit | AccessFlags.DepthStencilAttachmentWriteBit;
        dependencies[0] = new SubpassDependency
        {
            SrcSubpass = Vk.SubpassExternal, DstSubpass = 0,
            SrcStageMask = attachmentStages | PipelineStageFlags.TransferBit, DstStageMask = attachmentStages,
            SrcAccessMask = attachmentWrites, DstAccessMask = attachmentWrites | AccessFlags.ColorAttachmentReadBit | AccessFlags.DepthStencilAttachmentReadBit
        };
        dependencies[1] = new SubpassDependency
        {
            SrcSubpass = 0, DstSubpass = Vk.SubpassExternal,
            SrcStageMask = PipelineStageFlags.ColorAttachmentOutputBit, DstStageMask = PipelineStageFlags.TransferBit,
            SrcAccessMask = AccessFlags.ColorAttachmentWriteBit, DstAccessMask = AccessFlags.TransferReadBit
        };
        var info = new RenderPassCreateInfo
        {
            SType = StructureType.RenderPassCreateInfo, AttachmentCount = multisampled ? 3u : 2u, PAttachments = attachments,
            SubpassCount = 1, PSubpasses = &subpass, DependencyCount = 2, PDependencies = dependencies
        };
        Check(vk.CreateRenderPass(device, in info, null, out renderPass), "create a render pass");
    }

    static Target CreateImage(uint width, uint height, Format format, SampleCountFlags count, ImageUsageFlags usage, ImageAspectFlags aspect)
    {
        var result = new Target();
        var info = new ImageCreateInfo
        {
            SType = StructureType.ImageCreateInfo, ImageType = ImageType.Type2D, Format = format, Extent = new(width, height, 1),
            MipLevels = 1, ArrayLayers = 1, Samples = count, Tiling = ImageTiling.Optimal, Usage = usage,
            SharingMode = SharingMode.Exclusive, InitialLayout = ImageLayout.Undefined
        };
        Check(vk.CreateImage(device, in info, null, out result.Image), "create an image");
        vk.GetImageMemoryRequirements(device, result.Image, out var needs);
        var allocate = new MemoryAllocateInfo { SType = StructureType.MemoryAllocateInfo, AllocationSize = needs.Size, MemoryTypeIndex = memory.FindType(needs.MemoryTypeBits, MemoryPropertyFlags.DeviceLocalBit) };
        Check(vk.AllocateMemory(device, in allocate, null, out result.Memory), "allocate image memory");
        Check(vk.BindImageMemory(device, result.Image, result.Memory, 0), "bind image memory");
        var view = new ImageViewCreateInfo
        {
            SType = StructureType.ImageViewCreateInfo, Image = result.Image, ViewType = ImageViewType.Type2D, Format = format,
            SubresourceRange = new(aspect, 0, 1, 0, 1)
        };
        Check(vk.CreateImageView(device, in view, null, out result.View), "create an image view");
        return result;
    }

    static void DestroyImage(Target target)
    {
        vk.DestroyImageView(device, target.View, null);
        vk.DestroyImage(device, target.Image, null);
        vk.FreeMemory(device, target.Memory, null);
    }

    static void CreateSwapchain()
    {
        Check(surfaceApi.GetPhysicalDeviceSurfaceCapabilities(physical, surface, out var capabilities), "query the window surface");
        glfw.GetFramebufferSize(window, out int width, out int height);
        var size = capabilities.CurrentExtent.Width != uint.MaxValue ? capabilities.CurrentExtent : new Extent2D(
            Math.Clamp((uint)width, capabilities.MinImageExtent.Width, capabilities.MaxImageExtent.Width),
            Math.Clamp((uint)height, capabilities.MinImageExtent.Height, capabilities.MaxImageExtent.Height));
        if (size.Width == 0 || size.Height == 0) return;

        uint formats = 0;
        surfaceApi.GetPhysicalDeviceSurfaceFormats(physical, surface, &formats, null);
        var available = new SurfaceFormatKHR[formats];
        fixed (SurfaceFormatKHR* first = available) surfaceApi.GetPhysicalDeviceSurfaceFormats(physical, surface, &formats, first);
        // A UNORM target keeps colours exactly as the game specifies them.
        var format = available.FirstOrDefault(f => f.Format is Format.B8G8R8A8Unorm or Format.R8G8B8A8Unorm);
        if (format.Format == Format.Undefined) format = available[0];

        uint modes = 0;
        surfaceApi.GetPhysicalDeviceSurfacePresentModes(physical, surface, &modes, null);
        var present = new PresentModeKHR[modes];
        fixed (PresentModeKHR* first = present) surfaceApi.GetPhysicalDeviceSurfacePresentModes(physical, surface, &modes, first);
        // The game limits its own frame rate, as it did without vertical sync.
        var mode = present.Contains(PresentModeKHR.MailboxKhr) ? PresentModeKHR.MailboxKhr
            : present.Contains(PresentModeKHR.ImmediateKhr) ? PresentModeKHR.ImmediateKhr : PresentModeKHR.FifoKhr;

        uint images = capabilities.MinImageCount + 1;
        if (capabilities.MaxImageCount > 0) images = Math.Min(images, capabilities.MaxImageCount);
        var old = swapchain;
        var info = new SwapchainCreateInfoKHR
        {
            SType = StructureType.SwapchainCreateInfoKhr, Surface = surface, MinImageCount = images,
            ImageFormat = format.Format, ImageColorSpace = format.ColorSpace, ImageExtent = size, ImageArrayLayers = 1,
            ImageUsage = ImageUsageFlags.TransferDstBit, ImageSharingMode = SharingMode.Exclusive,
            PreTransform = capabilities.CurrentTransform,
            CompositeAlpha = (capabilities.SupportedCompositeAlpha & CompositeAlphaFlagsKHR.OpaqueBitKhr) != 0 ? CompositeAlphaFlagsKHR.OpaqueBitKhr : CompositeAlphaFlagsKHR.InheritBitKhr,
            PresentMode = mode, Clipped = true, OldSwapchain = old
        };
        Check(swapchainApi.CreateSwapchain(device, in info, null, out swapchain), "create a swapchain");
        if (old.Handle != 0) swapchainApi.DestroySwapchain(device, old, null);
        swapExtent = size;
        uint count = 0;
        swapchainApi.GetSwapchainImages(device, swapchain, &count, null);
        swapImages = new VkImage[count];
        fixed (VkImage* first = swapImages) swapchainApi.GetSwapchainImages(device, swapchain, &count, first);
        foreach (var semaphore in rendered) vk.DestroySemaphore(device, semaphore, null);
        rendered = Enumerable.Range(0, (int)count).Select(_ => CreateSemaphore()).ToArray();
    }

    static void CreateTargets()
    {
        glfw.GetFramebufferSize(window, out int width, out int height);
        extent = new((uint)Math.Max(1, width), (uint)Math.Max(1, height));
        bool multisampled = samples != SampleCountFlags.Count1Bit;
        var outputUsage = ImageUsageFlags.ColorAttachmentBit | ImageUsageFlags.TransferSrcBit;
        color = CreateImage(extent.Width, extent.Height, ColorFormat, samples, multisampled ? ImageUsageFlags.ColorAttachmentBit : outputUsage, ImageAspectFlags.ColorBit);
        depth = CreateImage(extent.Width, extent.Height, depthFormat, samples, ImageUsageFlags.DepthStencilAttachmentBit, ImageAspectFlags.DepthBit);
        resolve = multisampled ? CreateImage(extent.Width, extent.Height, ColorFormat, SampleCountFlags.Count1Bit, outputUsage, ImageAspectFlags.ColorBit) : color;
        var views = stackalloc ImageView[3] { color.View, depth.View, resolve.View };
        var info = new FramebufferCreateInfo
        {
            SType = StructureType.FramebufferCreateInfo, RenderPass = renderPass, AttachmentCount = multisampled ? 3u : 2u,
            PAttachments = views, Width = extent.Width, Height = extent.Height, Layers = 1
        };
        Check(vk.CreateFramebuffer(device, in info, null, out framebuffer), "create a framebuffer");
    }

    static void DestroyTargets()
    {
        vk.DestroyFramebuffer(device, framebuffer, null);
        if (samples != SampleCountFlags.Count1Bit) DestroyImage(resolve);
        DestroyImage(color);
        DestroyImage(depth);
    }

    // ---- Resources ----

    public static GpuBuffer CreateBuffer(ulong size) => memory.Create(size, BufferUsageFlags.VertexBufferBit);

    /// <summary>The buffer is destroyed once no submitted frame can still read it.</summary>
    public static void Retire(GpuBuffer buffer) { if (ready) retiredBuffers.Add(buffer); }

    public static uint CreateTexture(int width, int height, Color[] pixels, TextureFilter filter)
    {
        if (width < 1 || height < 1 || pixels.Length != width * height) throw new ArgumentException("Invalid texture data.");
        var entry = new TextureEntry
        {
            Target = CreateImage((uint)width, (uint)height, ColorFormat, SampleCountFlags.Count1Bit,
                ImageUsageFlags.TransferDstBit | ImageUsageFlags.SampledBit, ImageAspectFlags.ColorBit)
        };
        var staging = memory.Create((ulong)(width * height * 4), BufferUsageFlags.TransferSrcBit);
        pixels.AsSpan().CopyTo(new Span<Color>(staging.Mapped, pixels.Length));
        OneShot(cmd =>
        {
            Barrier(cmd, entry.Target.Image, ImageLayout.Undefined, ImageLayout.TransferDstOptimal);
            var region = new BufferImageCopy { ImageSubresource = new(ImageAspectFlags.ColorBit, 0, 0, 1), ImageExtent = new((uint)width, (uint)height, 1) };
            vk.CmdCopyBufferToImage(cmd, staging.Handle, entry.Target.Image, ImageLayout.TransferDstOptimal, 1, in region);
            Barrier(cmd, entry.Target.Image, ImageLayout.TransferDstOptimal, ImageLayout.ShaderReadOnlyOptimal);
        });
        memory.Release(staging);

        var allocate = new DescriptorSetAllocateInfo { SType = StructureType.DescriptorSetAllocateInfo, DescriptorPool = descriptorPool, DescriptorSetCount = 1 };
        var layout = setLayout;
        allocate.PSetLayouts = &layout;
        Check(vk.AllocateDescriptorSets(device, in allocate, out entry.Set), "allocate a texture descriptor");
        uint id = nextTexture++;
        textures[id] = entry;
        SetSampler(entry, filter);
        return id;
    }

    public static void SetFilter(uint id, TextureFilter filter)
    {
        vk.DeviceWaitIdle(device);
        SetSampler(textures[id], filter);
    }

    static void SetSampler(TextureEntry entry, TextureFilter filter)
    {
        if (entry.Sampler.Handle != 0) vk.DestroySampler(device, entry.Sampler, null);
        var mode = filter == TextureFilter.Point ? Filter.Nearest : Filter.Linear;
        var info = new SamplerCreateInfo
        {
            SType = StructureType.SamplerCreateInfo, MagFilter = mode, MinFilter = mode,
            AddressModeU = SamplerAddressMode.ClampToEdge, AddressModeV = SamplerAddressMode.ClampToEdge, AddressModeW = SamplerAddressMode.ClampToEdge
        };
        Check(vk.CreateSampler(device, in info, null, out entry.Sampler), "create a sampler");
        var image = new DescriptorImageInfo { Sampler = entry.Sampler, ImageView = entry.Target.View, ImageLayout = ImageLayout.ShaderReadOnlyOptimal };
        var write = new WriteDescriptorSet { SType = StructureType.WriteDescriptorSet, DstSet = entry.Set, DescriptorCount = 1, DescriptorType = DescriptorType.CombinedImageSampler, PImageInfo = &image };
        vk.UpdateDescriptorSets(device, 1, in write, 0, null);
    }

    public static void RetireTexture(uint id)
    {
        if (!ready || id == 0 || !textures.ContainsKey(id)) return;
        // Draws already queued in this frame still refer to it.
        if (batchTexture == id) Flush();
        textures.Remove(id, out var entry);
        retiredTextures.Add(entry!);
    }

    static void DestroyTexture(TextureEntry entry)
    {
        var set = entry.Set;
        vk.FreeDescriptorSets(device, descriptorPool, 1, in set);
        vk.DestroySampler(device, entry.Sampler, null);
        DestroyImage(entry.Target);
    }

    static void CollectRetired()
    {
        foreach (var buffer in retiredBuffers) memory.Release(buffer);
        retiredBuffers.Clear();
        foreach (var texture in retiredTextures) DestroyTexture(texture);
        retiredTextures.Clear();
    }

    static void OneShot(Action<CommandBuffer> record)
    {
        var cmd = AllocateCommands();
        var begin = new CommandBufferBeginInfo { SType = StructureType.CommandBufferBeginInfo, Flags = CommandBufferUsageFlags.OneTimeSubmitBit };
        Check(vk.BeginCommandBuffer(cmd, in begin), "record commands");
        record(cmd);
        Check(vk.EndCommandBuffer(cmd), "record commands");
        var submit = new SubmitInfo { SType = StructureType.SubmitInfo, CommandBufferCount = 1, PCommandBuffers = &cmd };
        Check(vk.QueueSubmit(queue, 1, in submit, default), "submit commands");
        Check(vk.QueueWaitIdle(queue), "finish commands");
        vk.FreeCommandBuffers(device, commandPool, 1, in cmd);
    }

    static void Barrier(CommandBuffer cmd, VkImage image, ImageLayout from, ImageLayout to)
    {
        var barrier = new ImageMemoryBarrier
        {
            SType = StructureType.ImageMemoryBarrier, OldLayout = from, NewLayout = to,
            SrcQueueFamilyIndex = Vk.QueueFamilyIgnored, DstQueueFamilyIndex = Vk.QueueFamilyIgnored,
            Image = image, SubresourceRange = new(ImageAspectFlags.ColorBit, 0, 1, 0, 1),
            SrcAccessMask = from == ImageLayout.TransferDstOptimal ? AccessFlags.TransferWriteBit : AccessFlags.None,
            DstAccessMask = to switch
            {
                ImageLayout.TransferDstOptimal => AccessFlags.TransferWriteBit,
                ImageLayout.ShaderReadOnlyOptimal => AccessFlags.ShaderReadBit,
                _ => AccessFlags.None
            }
        };
        // The swapchain barrier must chain with the acquire semaphore, which is waited on at the transfer stage.
        var source = PipelineStageFlags.TransferBit;
        var destination = to == ImageLayout.ShaderReadOnlyOptimal ? PipelineStageFlags.FragmentShaderBit
            : to == ImageLayout.PresentSrcKhr ? PipelineStageFlags.BottomOfPipeBit : PipelineStageFlags.TransferBit;
        vk.CmdPipelineBarrier(cmd, source, destination, 0, 0, null, 0, null, 1, in barrier);
    }

    // ---- Frame ----

    public static void BeginFrame()
    {
        if (recording) return;
        Check(vk.WaitForFences(device, 1, in frameFence, true, ulong.MaxValue), "wait for the previous frame");
        CollectRetired();
        glfw.GetFramebufferSize(window, out int width, out int height);
        if (width > 0 && height > 0 && (width != extent.Width || height != extent.Height))
        {
            vk.DeviceWaitIdle(device);
            DestroyTargets();
            CreateTargets();
            CreateSwapchain();
        }
        Check(vk.ResetCommandBuffer(commands, 0), "reset commands");
        var begin = new CommandBufferBeginInfo { SType = StructureType.CommandBufferBeginInfo, Flags = CommandBufferUsageFlags.OneTimeSubmitBit };
        Check(vk.BeginCommandBuffer(commands, in begin), "record a frame");
        recording = true;
        passOpen = false;
        stream = streamUsed = batchStart = 0;
        scissor = null;
        screen = new(Gfx.GetScreenWidth(), Gfx.GetScreenHeight());
        clearColor = new(0, 0, 0, 1);
    }

    public static void Clear(Color value)
    {
        var rgba = new Vector4(value.R / 255f, value.G / 255f, value.B / 255f, value.A / 255f);
        if (!passOpen) { clearColor = rgba; return; }
        Flush();
        var attachments = stackalloc ClearAttachment[2];
        attachments[0] = new ClearAttachment(ImageAspectFlags.ColorBit, 0, new ClearValue(new ClearColorValue(rgba.X, rgba.Y, rgba.Z, rgba.W)));
        attachments[1] = new ClearAttachment(ImageAspectFlags.DepthBit, 0, new ClearValue(depthStencil: new ClearDepthStencilValue(1, 0)));
        var area = new ClearRect(new Rect2D(new Offset2D(0, 0), extent), 0, 1);
        vk.CmdClearAttachments(commands, 2, attachments, 1, &area);
    }

    static void OpenPass()
    {
        if (passOpen) return;
        var clears = stackalloc ClearValue[3];
        clears[0] = new ClearValue(new ClearColorValue(clearColor.X, clearColor.Y, clearColor.Z, clearColor.W));
        clears[1] = new ClearValue(depthStencil: new ClearDepthStencilValue(1, 0));
        clears[2] = clears[0];
        var info = new RenderPassBeginInfo
        {
            SType = StructureType.RenderPassBeginInfo, RenderPass = renderPass, Framebuffer = framebuffer,
            RenderArea = new Rect2D(new Offset2D(0, 0), extent), ClearValueCount = samples != SampleCountFlags.Count1Bit ? 3u : 2u, PClearValues = clears
        };
        vk.CmdBeginRenderPass(commands, in info, SubpassContents.Inline);
        // A negative height keeps Y pointing up in clip space, with counter-clockwise front faces.
        var viewport = new Viewport(0, extent.Height, extent.Width, -(float)extent.Height, 0, 1);
        vk.CmdSetViewport(commands, 0, 1, in viewport);
        passOpen = true;
        ApplyScissor();
    }

    public static void SetScissor(int? x = null, int y = 0, int width = 0, int height = 0)
    {
        Flush();
        if (x is null) scissor = null;
        else
        {
            float sx = extent.Width / screen.X, sy = extent.Height / screen.Y;
            int left = Math.Clamp((int)(x.Value * sx), 0, (int)extent.Width), top = Math.Clamp((int)(y * sy), 0, (int)extent.Height);
            int right = Math.Clamp((int)((x.Value + width) * sx), left, (int)extent.Width), bottom = Math.Clamp((int)((y + height) * sy), top, (int)extent.Height);
            scissor = new Rect2D(new Offset2D(left, top), new Extent2D((uint)(right - left), (uint)(bottom - top)));
        }
        if (passOpen) ApplyScissor();
    }

    static void ApplyScissor()
    {
        var area = scissor ?? new Rect2D(new Offset2D(0, 0), extent);
        vk.CmdSetScissor(commands, 0, 1, in area);
    }

    /// <summary>Appends triangles (or line pairs) that share one state; adjacent calls are merged.</summary>
    public static void Draw(ReadOnlySpan<Vertex> vertices, DrawState state, uint texture, in Matrix4x4 matrix)
    {
        if (!recording || vertices.IsEmpty) return;
        if (!textures.ContainsKey(texture)) texture = 0;
        if (state != batchState || texture != batchTexture || matrix != batchPush.Matrix) Flush();
        if (streamUsed + vertices.Length > StreamVertices) { Flush(); stream++; streamUsed = batchStart = 0; }
        if (vertices.Length > StreamVertices) throw new ArgumentException("A single shape is too large.");
        while (streams.Count <= stream) streams.Add(CreateBuffer((ulong)(StreamVertices * sizeof(Vertex))));
        vertices.CopyTo(new Span<Vertex>(streams[stream].Mapped + streamUsed * sizeof(Vertex), vertices.Length));
        streamUsed += vertices.Length;
        batchState = state;
        batchTexture = texture;
        batchPush.Matrix = matrix;
    }

    public static void Flush()
    {
        if (!recording || streamUsed <= batchStart) { batchStart = streamUsed; return; }
        OpenPass();
        Bind(batchState, batchTexture, batchPush);
        var buffer = streams[stream].Handle;
        ulong offset = 0;
        vk.CmdBindVertexBuffers(commands, 0, 1, in buffer, in offset);
        vk.CmdDraw(commands, (uint)(streamUsed - batchStart), 1, (uint)batchStart, 0);
        batchStart = streamUsed;
    }

    public static void DrawChunk(GpuBuffer positions, GpuBuffer texCoords, GpuBuffer colors, int count, DrawState state, uint texture, in PushData push)
    {
        if (!recording || count == 0) return;
        Flush();
        OpenPass();
        Bind(state | DrawState.Chunk, texture, push);
        var buffers = stackalloc Buffer[3] { positions.Handle, texCoords.Handle, colors.Handle };
        var offsets = stackalloc ulong[3] { 0, 0, 0 };
        vk.CmdBindVertexBuffers(commands, 0, 3, buffers, offsets);
        vk.CmdDraw(commands, (uint)count, 1, 0, 0);
    }

    static void Bind(DrawState state, uint texture, in PushData push)
    {
        vk.CmdBindPipeline(commands, PipelineBindPoint.Graphics, PipelineFor(state));
        var set = textures[textures.ContainsKey(texture) ? texture : 0].Set;
        vk.CmdBindDescriptorSets(commands, PipelineBindPoint.Graphics, pipelineLayout, 0, 1, in set, 0, null);
        var data = push;
        vk.CmdPushConstants(commands, pipelineLayout, ShaderStageFlags.VertexBit | ShaderStageFlags.FragmentBit, 0, (uint)sizeof(PushData), &data);
    }

    public static void EndFrame()
    {
        if (!recording) return;
        Flush();
        OpenPass();
        vk.CmdEndRenderPass(commands);
        recording = false;

        uint image = 0;
        bool present = swapchain.Handle != 0 && glfw.GetWindowAttrib(window, WindowAttributeGetter.Iconified) == false;
        if (present)
        {
            var result = swapchainApi.AcquireNextImage(device, swapchain, ulong.MaxValue, acquired, default, ref image);
            if (result == Result.ErrorOutOfDateKhr)
            {
                vk.DeviceWaitIdle(device);
                CreateSwapchain();
                present = false;
            }
            else if (result != Result.SuboptimalKhr) Check(result, "acquire a window image");
        }
        if (present)
        {
            var target = swapImages[image];
            Barrier(commands, target, ImageLayout.Undefined, ImageLayout.TransferDstOptimal);
            var blit = new ImageBlit
            {
                SrcSubresource = new(ImageAspectFlags.ColorBit, 0, 0, 1),
                DstSubresource = new(ImageAspectFlags.ColorBit, 0, 0, 1)
            };
            blit.SrcOffsets[1] = new Offset3D((int)extent.Width, (int)extent.Height, 1);
            blit.DstOffsets[1] = new Offset3D((int)swapExtent.Width, (int)swapExtent.Height, 1);
            vk.CmdBlitImage(commands, resolve.Image, ImageLayout.TransferSrcOptimal, target, ImageLayout.TransferDstOptimal, 1, in blit, Filter.Linear);
            Barrier(commands, target, ImageLayout.TransferDstOptimal, ImageLayout.PresentSrcKhr);
        }
        Check(vk.EndCommandBuffer(commands), "finish a frame");

        Check(vk.ResetFences(device, 1, in frameFence), "reset the frame fence");
        var cmd = commands;
        var wait = acquired;
        var waitStage = PipelineStageFlags.TransferBit;
        var signal = present ? rendered[image] : default;
        var submit = new SubmitInfo
        {
            SType = StructureType.SubmitInfo, CommandBufferCount = 1, PCommandBuffers = &cmd,
            WaitSemaphoreCount = present ? 1u : 0, PWaitSemaphores = &wait, PWaitDstStageMask = &waitStage,
            SignalSemaphoreCount = present ? 1u : 0, PSignalSemaphores = &signal
        };
        Check(vk.QueueSubmit(queue, 1, in submit, frameFence), "submit a frame");
        if (!present) return;
        var chain = swapchain;
        var info = new PresentInfoKHR { SType = StructureType.PresentInfoKhr, WaitSemaphoreCount = 1, PWaitSemaphores = &signal, SwapchainCount = 1, PSwapchains = &chain, PImageIndices = &image };
        var presented = swapchainApi.QueuePresent(queue, in info);
        if (presented is Result.ErrorOutOfDateKhr or Result.SuboptimalKhr)
        {
            vk.DeviceWaitIdle(device);
            CreateSwapchain();
        }
        else Check(presented, "present a frame");
    }

    /// <summary>The pixels of the last finished frame.</summary>
    public static Image ReadFrame()
    {
        if (recording) throw new InvalidOperationException("Finish the frame before reading it.");
        vk.DeviceWaitIdle(device);
        int width = (int)extent.Width, height = (int)extent.Height;
        var buffer = memory.Create((ulong)(width * height * 4), BufferUsageFlags.TransferDstBit);
        OneShot(cmd =>
        {
            var region = new BufferImageCopy { ImageSubresource = new(ImageAspectFlags.ColorBit, 0, 0, 1), ImageExtent = new(extent.Width, extent.Height, 1) };
            vk.CmdCopyImageToBuffer(cmd, resolve.Image, ImageLayout.TransferSrcOptimal, buffer.Handle, 1, in region);
        });
        var pixels = new Color[width * height];
        new ReadOnlySpan<Color>(buffer.Mapped, pixels.Length).CopyTo(pixels);
        for (int i = 0; i < pixels.Length; i++) pixels[i].A = 255;
        memory.Release(buffer);
        return new Image(width, height, pixels);
    }

    // ---- Pipelines ----

    static Pipeline PipelineFor(DrawState state)
    {
        if (pipelines.TryGetValue(state, out var existing)) return existing;
        bool chunk = (state & DrawState.Chunk) != 0;
        var entry = (byte*)SilkMarshal.StringToPtr("main");
        var stages = stackalloc PipelineShaderStageCreateInfo[2];
        stages[0] = new PipelineShaderStageCreateInfo { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.VertexBit, Module = chunk ? chunkVertex : immediateVertex, PName = entry };
        stages[1] = new PipelineShaderStageCreateInfo { SType = StructureType.PipelineShaderStageCreateInfo, Stage = ShaderStageFlags.FragmentBit, Module = chunk ? chunkFragment : immediateFragment, PName = entry };

        var bindings = stackalloc VertexInputBindingDescription[3];
        var attributes = stackalloc VertexInputAttributeDescription[3];
        if (chunk)
        {
            bindings[0] = new(0, 12, VertexInputRate.Vertex);
            bindings[1] = new(1, 8, VertexInputRate.Vertex);
            bindings[2] = new(2, 4, VertexInputRate.Vertex);
            attributes[0] = new(0, 0, Format.R32G32B32Sfloat, 0);
            attributes[1] = new(1, 1, Format.R32G32Sfloat, 0);
            attributes[2] = new(2, 2, Format.R8G8B8A8Unorm, 0);
        }
        else
        {
            bindings[0] = new(0, (uint)sizeof(Vertex), VertexInputRate.Vertex);
            attributes[0] = new(0, 0, Format.R32G32B32Sfloat, 0);
            attributes[1] = new(1, 0, Format.R32G32Sfloat, 12);
            attributes[2] = new(2, 0, Format.R8G8B8A8Unorm, 20);
        }
        var input = new PipelineVertexInputStateCreateInfo
        {
            SType = StructureType.PipelineVertexInputStateCreateInfo, VertexBindingDescriptionCount = chunk ? 3u : 1u, PVertexBindingDescriptions = bindings,
            VertexAttributeDescriptionCount = 3, PVertexAttributeDescriptions = attributes
        };
        var assembly = new PipelineInputAssemblyStateCreateInfo { SType = StructureType.PipelineInputAssemblyStateCreateInfo, Topology = (state & DrawState.Lines) != 0 ? PrimitiveTopology.LineList : PrimitiveTopology.TriangleList };
        var viewport = new PipelineViewportStateCreateInfo { SType = StructureType.PipelineViewportStateCreateInfo, ViewportCount = 1, ScissorCount = 1 };
        var raster = new PipelineRasterizationStateCreateInfo
        {
            SType = StructureType.PipelineRasterizationStateCreateInfo, PolygonMode = PolygonMode.Fill, LineWidth = 1,
            CullMode = (state & DrawState.Cull) != 0 ? CullModeFlags.BackBit : CullModeFlags.None, FrontFace = FrontFace.CounterClockwise
        };
        var multisample = new PipelineMultisampleStateCreateInfo { SType = StructureType.PipelineMultisampleStateCreateInfo, RasterizationSamples = samples };
        var depthState = new PipelineDepthStencilStateCreateInfo
        {
            SType = StructureType.PipelineDepthStencilStateCreateInfo, DepthTestEnable = (state & DrawState.DepthTest) != 0,
            DepthWriteEnable = (state & DrawState.DepthWrite) != 0, DepthCompareOp = CompareOp.LessOrEqual
        };
        var attachment = new PipelineColorBlendAttachmentState
        {
            BlendEnable = true, SrcColorBlendFactor = BlendFactor.SrcAlpha, DstColorBlendFactor = BlendFactor.OneMinusSrcAlpha, ColorBlendOp = BlendOp.Add,
            SrcAlphaBlendFactor = BlendFactor.One, DstAlphaBlendFactor = BlendFactor.OneMinusSrcAlpha, AlphaBlendOp = BlendOp.Add,
            ColorWriteMask = ColorComponentFlags.RBit | ColorComponentFlags.GBit | ColorComponentFlags.BBit | ColorComponentFlags.ABit
        };
        var blend = new PipelineColorBlendStateCreateInfo { SType = StructureType.PipelineColorBlendStateCreateInfo, AttachmentCount = 1, PAttachments = &attachment };
        var dynamicStates = stackalloc DynamicState[2] { DynamicState.Viewport, DynamicState.Scissor };
        var dynamic = new PipelineDynamicStateCreateInfo { SType = StructureType.PipelineDynamicStateCreateInfo, DynamicStateCount = 2, PDynamicStates = dynamicStates };
        var info = new GraphicsPipelineCreateInfo
        {
            SType = StructureType.GraphicsPipelineCreateInfo, StageCount = 2, PStages = stages, PVertexInputState = &input,
            PInputAssemblyState = &assembly, PViewportState = &viewport, PRasterizationState = &raster, PMultisampleState = &multisample,
            PDepthStencilState = &depthState, PColorBlendState = &blend, PDynamicState = &dynamic, Layout = pipelineLayout, RenderPass = renderPass
        };
        Pipeline pipeline;
        Check(vk.CreateGraphicsPipelines(device, default, 1, &info, null, &pipeline), "create a pipeline");
        SilkMarshal.Free((nint)entry);
        return pipelines[state] = pipeline;
    }

    public static void Shutdown()
    {
        if (!ready) return;
        vk.DeviceWaitIdle(device);
        ready = false;
        recording = false;
        foreach (var buffer in streams) memory.Release(buffer);
        streams.Clear();
        CollectRetired();
        foreach (var texture in textures.Values) DestroyTexture(texture);
        textures.Clear();
        foreach (var pipeline in pipelines.Values) vk.DestroyPipeline(device, pipeline, null);
        pipelines.Clear();
        foreach (var module in new[] { immediateVertex, immediateFragment, chunkVertex, chunkFragment }) vk.DestroyShaderModule(device, module, null);
        DestroyTargets();
        vk.DestroyRenderPass(device, renderPass, null);
        vk.DestroyPipelineLayout(device, pipelineLayout, null);
        vk.DestroyDescriptorPool(device, descriptorPool, null);
        vk.DestroyDescriptorSetLayout(device, setLayout, null);
        memory.Dispose();
        foreach (var semaphore in rendered) vk.DestroySemaphore(device, semaphore, null);
        rendered = [];
        vk.DestroySemaphore(device, acquired, null);
        vk.DestroyFence(device, frameFence, null);
        vk.DestroyCommandPool(device, commandPool, null);
        if (swapchain.Handle != 0) swapchainApi.DestroySwapchain(device, swapchain, null);
        swapchain = default;
        vk.DestroyDevice(device, null);
        surfaceApi.DestroySurface(instance, surface, null);
        if (messenger.Handle != 0) debugUtils!.DestroyDebugUtilsMessenger(instance, messenger, null);
        messenger = default;
        vk.DestroyInstance(instance, null);
        if (validationErrors > 0) throw new InvalidOperationException($"Vulkan validation reported {validationErrors} error(s).");
    }
}
