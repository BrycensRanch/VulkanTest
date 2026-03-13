using System.Runtime.InteropServices;
using Matrix4x4 = Silk.NET.Maths.Matrix4X4<float>;
using VkSemaphore = Silk.NET.Vulkan.Semaphore;
using VulkanBuffer = Silk.NET.Vulkan.Buffer;

var options = WindowOptions.DefaultVulkan with
{
    Size = new(800, 600),
    Title = "Vulkan 1.4 Spinning Cube",
};
using var window = Window.Create(options);

Vk vk = Vk.GetApi();
KhrSwapchain khrSwapchain = null!;
KhrSurface khrSurface = null!;
Instance instance = default;
SurfaceKHR surface = default;
PhysicalDevice physicalDevice = default;
Device device = default;
Queue graphicsQueue = default;
SwapchainKHR swapchain = default;
Image[] swapchainImages = Array.Empty<Image>();
ImageView[] swapchainImageViews = Array.Empty<ImageView>();
PipelineLayout pipelineLayout = default;
Pipeline pipeline = default;
CommandPool commandPool = default;
CommandBuffer commandBuffer = default;
VkSemaphore imageAvailableSemaphore = default;
VkSemaphore renderFinishedSemaphore = default;
Fence inFlightFence = default;
string deviceName = "";

VulkanBuffer vertexBuffer = default;
VulkanBuffer indexBuffer = default;
DeviceMemory vertexMemory = default;
DeviceMemory indexMemory = default;

float[] vertices = new float[]
{
    // Front face (red)
    -0.5f,
    -0.5f,
    0.5f,
    1.0f,
    0.0f,
    0.0f,
    0.5f,
    -0.5f,
    0.5f,
    1.0f,
    0.0f,
    0.0f,
    0.5f,
    0.5f,
    0.5f,
    1.0f,
    0.0f,
    0.0f,
    -0.5f,
    0.5f,
    0.5f,
    1.0f,
    0.0f,
    0.0f,
    // Back face (green)
    -0.5f,
    -0.5f,
    -0.5f,
    0.0f,
    1.0f,
    0.0f,
    0.5f,
    -0.5f,
    -0.5f,
    0.0f,
    1.0f,
    0.0f,
    0.5f,
    0.5f,
    -0.5f,
    0.0f,
    1.0f,
    0.0f,
    -0.5f,
    0.5f,
    -0.5f,
    0.0f,
    1.0f,
    0.0f,
    // Left face (blue)
    -0.5f,
    -0.5f,
    -0.5f,
    0.0f,
    0.0f,
    1.0f,
    -0.5f,
    -0.5f,
    0.5f,
    0.0f,
    0.0f,
    1.0f,
    -0.5f,
    0.5f,
    0.5f,
    0.0f,
    0.0f,
    1.0f,
    -0.5f,
    0.5f,
    -0.5f,
    0.0f,
    0.0f,
    1.0f,
    // Right face (yellow)
    0.5f,
    -0.5f,
    -0.5f,
    1.0f,
    1.0f,
    0.0f,
    0.5f,
    -0.5f,
    0.5f,
    1.0f,
    1.0f,
    0.0f,
    0.5f,
    0.5f,
    0.5f,
    1.0f,
    1.0f,
    0.0f,
    0.5f,
    0.5f,
    -0.5f,
    1.0f,
    1.0f,
    0.0f,
    // Top face (cyan)
    -0.5f,
    0.5f,
    -0.5f,
    0.0f,
    1.0f,
    1.0f,
    -0.5f,
    0.5f,
    0.5f,
    0.0f,
    1.0f,
    1.0f,
    0.5f,
    0.5f,
    0.5f,
    0.0f,
    1.0f,
    1.0f,
    0.5f,
    0.5f,
    -0.5f,
    0.0f,
    1.0f,
    1.0f,
    // Bottom face (magenta)
    -0.5f,
    -0.5f,
    -0.5f,
    1.0f,
    0.0f,
    1.0f,
    -0.5f,
    -0.5f,
    0.5f,
    1.0f,
    0.0f,
    1.0f,
    0.5f,
    -0.5f,
    0.5f,
    1.0f,
    0.0f,
    1.0f,
    0.5f,
    -0.5f,
    -0.5f,
    1.0f,
    0.0f,
    1.0f,
};

ushort[] indices =
{
    // Front face
    0,
    1,
    2,
    2,
    3,
    0,
    // Back face
    4,
    5,
    6,
    6,
    7,
    4,
    // Left face
    8,
    9,
    10,
    10,
    11,
    8,
    // Right face
    12,
    13,
    14,
    14,
    15,
    12,
    // Top face
    16,
    17,
    18,
    18,
    19,
    16,
    20,
    21,
    22,
    22,
    23,
    20,
};

bool CheckShaderFiles()
{
    if (!File.Exists("vert.spv"))
    {
        Console.WriteLine("ERROR: vert.spv not found!");
        return false;
    }
    if (!File.Exists("frag.spv"))
    {
        Console.WriteLine("ERROR: frag.spv not found!");
        return false;
    }

    var vertSize = new FileInfo("vert.spv").Length;
    var fragSize = new FileInfo("frag.spv").Length;
    Console.WriteLine($"vert.spv size: {vertSize} bytes");
    Console.WriteLine($"frag.spv size: {fragSize} bytes");

    if (vertSize == 0 || fragSize == 0)
    {
        Console.WriteLine("ERROR: Shader files are empty!");
        return false;
    }

    return true;
}

uint FindMemoryType(uint typeFilter, MemoryPropertyFlags properties)
{
    unsafe
    {
        vk.GetPhysicalDeviceMemoryProperties(physicalDevice, out var memProperties);
        for (int i = 0; i < memProperties.MemoryTypeCount; i++)
        {
            if (
                (typeFilter & (1 << i)) != 0
                && (memProperties.MemoryTypes[i].PropertyFlags & properties) == properties
            )
            {
                return (uint)i;
            }
        }
        throw new Exception("Failed to find suitable memory type!");
    }
}

void CreateBuffer(
    nuint size,
    BufferUsageFlags usage,
    MemoryPropertyFlags properties,
    out VulkanBuffer buffer,
    out DeviceMemory memory
)
{
    unsafe
    {
        var bufferInfo = new BufferCreateInfo
        {
            SType = StructureType.BufferCreateInfo,
            Size = size,
            Usage = usage,
            SharingMode = SharingMode.Exclusive,
        };
        vk.CreateBuffer(device, ref bufferInfo, null, out buffer);

        vk.GetBufferMemoryRequirements(device, buffer, out var memRequirements);
        var allocInfo = new MemoryAllocateInfo
        {
            SType = StructureType.MemoryAllocateInfo,
            AllocationSize = memRequirements.Size,
            MemoryTypeIndex = FindMemoryType(memRequirements.MemoryTypeBits, properties),
        };
        vk.AllocateMemory(device, ref allocInfo, null, out memory);
        vk.BindBufferMemory(device, buffer, memory, 0);
    }
}

void CopyDataToMemory<T>(DeviceMemory memory, T[] data)
    where T : unmanaged
{
    unsafe
    {
        void* mappedData;
        vk.MapMemory(device, memory, 0, (nuint)(data.Length * sizeof(T)), 0, &mappedData);
        fixed (T* dataPtr = data)
        {
            Buffer.MemoryCopy(
                dataPtr,
                mappedData,
                (nuint)(data.Length * sizeof(T)),
                (nuint)(data.Length * sizeof(T))
            );
        }
        vk.UnmapMemory(device, memory);
    }
}

window.Load += () =>
{
    unsafe
    {
        if (!CheckShaderFiles())
        {
            Environment.Exit(1);
        }

        var appInfo = new ApplicationInfo
        {
            SType = StructureType.ApplicationInfo,
            ApiVersion = (1 << 22) | (4 << 12),
        };
        var extensions = window.VkSurface!.GetRequiredExtensions(out var extCount);
        var instInfo = new InstanceCreateInfo
        {
            SType = StructureType.InstanceCreateInfo,
            PApplicationInfo = &appInfo,
            EnabledExtensionCount = extCount,
            PpEnabledExtensionNames = extensions,
        };
        vk.CreateInstance(ref instInfo, null, out instance);

        if (!vk.TryGetInstanceExtension(instance, out khrSurface))
        {
            throw new Exception("KHR_surface extension not available");
        }

        var rawSurface = window.VkSurface!.Create<AllocationCallbacks>(
            new Silk.NET.Core.Native.VkHandle(instance.Handle),
            null
        );
        surface = new SurfaceKHR(rawSurface.Handle);

        uint devCount = 0;
        vk.EnumeratePhysicalDevices(instance, ref devCount, null);
        var devs = stackalloc PhysicalDevice[(int)devCount];
        vk.EnumeratePhysicalDevices(instance, ref devCount, devs);
        physicalDevice = devs[0];
        vk.GetPhysicalDeviceProperties(physicalDevice, out var props);
        deviceName = Marshal.PtrToStringAnsi((IntPtr)props.DeviceName)!;
        Console.WriteLine($"Using device: {deviceName}");

        float priority = 1.0f;
        var queueInfo = new DeviceQueueCreateInfo
        {
            SType = StructureType.DeviceQueueCreateInfo,
            QueueFamilyIndex = 0,
            QueueCount = 1,
            PQueuePriorities = &priority,
        };
        var dynamicRenderingFeature = new PhysicalDeviceDynamicRenderingFeatures
        {
            SType = StructureType.PhysicalDeviceDynamicRenderingFeatures,
            DynamicRendering = true,
        };
        var devExts = stackalloc[] { (byte*)Marshal.StringToHGlobalAnsi("VK_KHR_swapchain") };
        var deviceInfo = new DeviceCreateInfo
        {
            SType = StructureType.DeviceCreateInfo,
            PNext = &dynamicRenderingFeature,
            QueueCreateInfoCount = 1,
            PQueueCreateInfos = &queueInfo,
            EnabledExtensionCount = 1,
            PpEnabledExtensionNames = devExts,
        };
        vk.CreateDevice(physicalDevice, ref deviceInfo, null, out device);
        vk.GetDeviceQueue(device, 0, 0, out graphicsQueue);
        vk.TryGetDeviceExtension(instance, device, out khrSwapchain);

        var swapInfo = new SwapchainCreateInfoKHR
        {
            SType = StructureType.SwapchainCreateInfoKhr,
            Surface = surface,
            MinImageCount = 3,
            ImageFormat = Format.B8G8R8A8Unorm,
            ImageColorSpace = ColorSpaceKHR.SpaceSrgbNonlinearKhr,
            ImageExtent = new((uint)window.Size.X, (uint)window.Size.Y),
            ImageArrayLayers = 1,
            ImageUsage = ImageUsageFlags.ColorAttachmentBit,
            ImageSharingMode = SharingMode.Exclusive,
            PreTransform = SurfaceTransformFlagsKHR.IdentityBitKhr,
            CompositeAlpha = CompositeAlphaFlagsKHR.OpaqueBitKhr,
            PresentMode = PresentModeKHR.FifoKhr,
            Clipped = true,
        };
        khrSwapchain.CreateSwapchain(device, ref swapInfo, null, out swapchain);
        uint imgCount = 0;
        khrSwapchain.GetSwapchainImages(device, swapchain, ref imgCount, null);
        swapchainImages = new Image[imgCount];
        fixed (Image* imagesPtr = swapchainImages)
        {
            khrSwapchain.GetSwapchainImages(device, swapchain, ref imgCount, imagesPtr);
        }

        swapchainImageViews = new ImageView[imgCount];
        for (int i = 0; i < imgCount; i++)
        {
            var viewInfo = new ImageViewCreateInfo
            {
                SType = StructureType.ImageViewCreateInfo,
                Image = swapchainImages[i],
                ViewType = ImageViewType.Type2D,
                Format = Format.B8G8R8A8Unorm,
                SubresourceRange = new(ImageAspectFlags.ColorBit, 0, 1, 0, 1),
            };
            vk.CreateImageView(device, ref viewInfo, null, out swapchainImageViews[i]);
        }

        var pushRange = new PushConstantRange
        {
            StageFlags = ShaderStageFlags.VertexBit,
            Offset = 0,
            Size = (uint)sizeof(Matrix4x4),
        };
        var layoutInfo = new PipelineLayoutCreateInfo
        {
            SType = StructureType.PipelineLayoutCreateInfo,
            PushConstantRangeCount = 1,
            PPushConstantRanges = &pushRange,
        };
        vk.CreatePipelineLayout(device, ref layoutInfo, null, out pipelineLayout);

        Console.WriteLine($"Creating vertex buffer with {vertices.Length} floats");
        CreateBuffer(
            (nuint)(vertices.Length * sizeof(float)),
            BufferUsageFlags.VertexBufferBit,
            MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit,
            out vertexBuffer,
            out vertexMemory
        );
        CopyDataToMemory(vertexMemory, vertices);
        Console.WriteLine("Vertex buffer created and data copied");

        Console.WriteLine($"Creating index buffer with {indices.Length} indices");
        CreateBuffer(
            (nuint)(indices.Length * sizeof(ushort)),
            BufferUsageFlags.IndexBufferBit,
            MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit,
            out indexBuffer,
            out indexMemory
        );
        CopyDataToMemory(indexMemory, indices);
        Console.WriteLine("Index buffer created and data copied");

        byte[] vertCode = File.ReadAllBytes("vert.spv");
        byte[] fragCode = File.ReadAllBytes("frag.spv");
        Console.WriteLine($"vert.spv size: {vertCode.Length}, frag.spv size: {fragCode.Length}");

        fixed (
            byte* pV = vertCode,
                pF = fragCode
        )
        {
            var vModuleInfo = new ShaderModuleCreateInfo
            {
                SType = StructureType.ShaderModuleCreateInfo,
                CodeSize = (nuint)vertCode.Length,
                PCode = (uint*)pV,
            };
            var fModuleInfo = new ShaderModuleCreateInfo
            {
                SType = StructureType.ShaderModuleCreateInfo,
                CodeSize = (nuint)fragCode.Length,
                PCode = (uint*)pF,
            };
            vk.CreateShaderModule(device, ref vModuleInfo, null, out var vModule);
            vk.CreateShaderModule(device, ref fModuleInfo, null, out var fModule);
            Console.WriteLine("Shader modules created");

            var stages = stackalloc PipelineShaderStageCreateInfo[2];
            stages[0] = new()
            {
                SType = StructureType.PipelineShaderStageCreateInfo,
                Stage = ShaderStageFlags.VertexBit,
                Module = vModule,
                PName = (byte*)Marshal.StringToHGlobalAnsi("main"),
            };
            stages[1] = new()
            {
                SType = StructureType.PipelineShaderStageCreateInfo,
                Stage = ShaderStageFlags.FragmentBit,
                Module = fModule,
                PName = (byte*)Marshal.StringToHGlobalAnsi("main"),
            };

            var vertexBinding = new VertexInputBindingDescription
            {
                Binding = 0,
                Stride = 6 * sizeof(float),
                InputRate = VertexInputRate.Vertex,
            };

            var vertexAttributes = stackalloc VertexInputAttributeDescription[2];
            vertexAttributes[0] = new()
            {
                Location = 0,
                Binding = 0,
                Format = Format.R32G32B32Sfloat,
                Offset = 0,
            };
            vertexAttributes[1] = new()
            {
                Location = 1,
                Binding = 0,
                Format = Format.R32G32B32Sfloat,
                Offset = 3 * sizeof(float),
            };

            var vertexInput = new PipelineVertexInputStateCreateInfo
            {
                SType = StructureType.PipelineVertexInputStateCreateInfo,
                VertexBindingDescriptionCount = 1,
                PVertexBindingDescriptions = &vertexBinding,
                VertexAttributeDescriptionCount = 2,
                PVertexAttributeDescriptions = vertexAttributes,
            };

            var inputAssembly = new PipelineInputAssemblyStateCreateInfo
            {
                SType = StructureType.PipelineInputAssemblyStateCreateInfo,
                Topology = PrimitiveTopology.TriangleList,
            };
            var viewportState = new PipelineViewportStateCreateInfo
            {
                SType = StructureType.PipelineViewportStateCreateInfo,
                ViewportCount = 1,
                ScissorCount = 1,
            };
            var rasterizer = new PipelineRasterizationStateCreateInfo
            {
                SType = StructureType.PipelineRasterizationStateCreateInfo,
                LineWidth = 1.0f,
                CullMode = CullModeFlags.None,
                FrontFace = FrontFace.Clockwise,
            };
            var multisample = new PipelineMultisampleStateCreateInfo
            {
                SType = StructureType.PipelineMultisampleStateCreateInfo,
                RasterizationSamples = SampleCountFlags.Count1Bit,
            };
            var colorBlendAttach = new PipelineColorBlendAttachmentState
            {
                ColorWriteMask =
                    ColorComponentFlags.RBit
                    | ColorComponentFlags.GBit
                    | ColorComponentFlags.BBit
                    | ColorComponentFlags.ABit,
            };
            var colorBlend = new PipelineColorBlendStateCreateInfo
            {
                SType = StructureType.PipelineColorBlendStateCreateInfo,
                AttachmentCount = 1,
                PAttachments = &colorBlendAttach,
            };
            var dynamicStates = stackalloc[] { DynamicState.Viewport, DynamicState.Scissor };
            var dynamicState = new PipelineDynamicStateCreateInfo
            {
                SType = StructureType.PipelineDynamicStateCreateInfo,
                DynamicStateCount = 2,
                PDynamicStates = dynamicStates,
            };
            var colorFormat = Format.B8G8R8A8Unorm;
            var pipelineRendering = new PipelineRenderingCreateInfo
            {
                SType = StructureType.PipelineRenderingCreateInfo,
                ColorAttachmentCount = 1,
                PColorAttachmentFormats = &colorFormat,
            };

            var pipeInfo = new GraphicsPipelineCreateInfo
            {
                SType = StructureType.GraphicsPipelineCreateInfo,
                PNext = &pipelineRendering,
                StageCount = 2,
                PStages = stages,
                PVertexInputState = &vertexInput,
                PInputAssemblyState = &inputAssembly,
                PViewportState = &viewportState,
                PRasterizationState = &rasterizer,
                PMultisampleState = &multisample,
                PColorBlendState = &colorBlend,
                PDynamicState = &dynamicState,
                Layout = pipelineLayout,
            };

            var result = vk.CreateGraphicsPipelines(
                device,
                default,
                1,
                ref pipeInfo,
                null,
                out pipeline
            );
            if (result != Result.Success)
            {
                Console.WriteLine($"Failed to create graphics pipeline: {result}");
                throw new Exception("Pipeline creation failed");
            }
            Console.WriteLine("Graphics pipeline created successfully");
        }

        var semInfo = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
        vk.CreateSemaphore(device, ref semInfo, null, out imageAvailableSemaphore);
        vk.CreateSemaphore(device, ref semInfo, null, out renderFinishedSemaphore);
        var fenceInfo = new FenceCreateInfo
        {
            SType = StructureType.FenceCreateInfo,
            Flags = FenceCreateFlags.SignaledBit,
        };
        vk.CreateFence(device, ref fenceInfo, null, out inFlightFence);
        var poolInfo = new CommandPoolCreateInfo
        {
            SType = StructureType.CommandPoolCreateInfo,
            QueueFamilyIndex = 0,
            Flags = CommandPoolCreateFlags.ResetCommandBufferBit,
        };
        vk.CreateCommandPool(device, ref poolInfo, null, out commandPool);
        var allocInfo = new CommandBufferAllocateInfo
        {
            SType = StructureType.CommandBufferAllocateInfo,
            CommandPool = commandPool,
            Level = CommandBufferLevel.Primary,
            CommandBufferCount = 1,
        };
        vk.AllocateCommandBuffers(device, ref allocInfo, out commandBuffer);

        Console.WriteLine("Initialization complete!");
    }
};

window.Render += (delta) =>
{
    unsafe
    {
        vk.WaitForFences(device, 1, ref inFlightFence, true, ulong.MaxValue);
        vk.ResetFences(device, 1, ref inFlightFence);

        uint imageIndex = 0;
        var result = khrSwapchain.AcquireNextImage(
            device,
            swapchain,
            ulong.MaxValue,
            imageAvailableSemaphore,
            default,
            ref imageIndex
        );

        if (result != Result.Success)
        {
            Console.WriteLine($"Failed to acquire next image: {result}");
            return;
        }

        vk.ResetCommandBuffer(commandBuffer, 0);
        var beginInfo = new CommandBufferBeginInfo { SType = StructureType.CommandBufferBeginInfo };
        vk.BeginCommandBuffer(commandBuffer, ref beginInfo);

        var barrier = new ImageMemoryBarrier
        {
            SType = StructureType.ImageMemoryBarrier,
            OldLayout = ImageLayout.Undefined,
            NewLayout = ImageLayout.ColorAttachmentOptimal,
            Image = swapchainImages[imageIndex],
            SubresourceRange = new(ImageAspectFlags.ColorBit, 0, 1, 0, 1),
            DstAccessMask = AccessFlags.ColorAttachmentWriteBit,
        };
        vk.CmdPipelineBarrier(
            commandBuffer,
            PipelineStageFlags.TopOfPipeBit,
            PipelineStageFlags.ColorAttachmentOutputBit,
            0,
            0,
            null,
            0,
            null,
            1,
            &barrier
        );

        var colorClear = new ClearColorValue
        {
            Float32_0 = 0.1f,
            Float32_1 = 0.1f,
            Float32_2 = 0.1f,
            Float32_3 = 1.0f,
        };
        var colorAttach = new RenderingAttachmentInfo
        {
            SType = StructureType.RenderingAttachmentInfo,
            ImageView = swapchainImageViews[imageIndex],
            ImageLayout = ImageLayout.AttachmentOptimal,
            LoadOp = AttachmentLoadOp.Clear,
            StoreOp = AttachmentStoreOp.Store,
            ClearValue = new() { Color = colorClear },
        };
        var renderInfo = new RenderingInfo
        {
            SType = StructureType.RenderingInfo,
            RenderArea = new(new(0, 0), new((uint)window.Size.X, (uint)window.Size.Y)),
            LayerCount = 1,
            ColorAttachmentCount = 1,
            PColorAttachments = &colorAttach,
        };

        vk.CmdBeginRendering(commandBuffer, ref renderInfo);
        vk.CmdBindPipeline(commandBuffer, PipelineBindPoint.Graphics, pipeline);

        var viewport = new Viewport(0, 0, window.Size.X, window.Size.Y, 0, 1);
        vk.CmdSetViewport(commandBuffer, 0, 1, ref viewport);

        var scissor = new Rect2D(
            new Offset2D(0, 0),
            new Extent2D((uint)window.Size.X, (uint)window.Size.Y)
        );
        vk.CmdSetScissor(commandBuffer, 0, 1, ref scissor);

        ulong offset = 0;
        vk.CmdBindVertexBuffers(commandBuffer, 0, 1, ref vertexBuffer, ref offset);
        vk.CmdBindIndexBuffer(commandBuffer, indexBuffer, 0, IndexType.Uint16);

        float time = (float)window.Time;
        var model =
            Matrix4X4.CreateRotationY<float>(time) * Matrix4X4.CreateRotationX<float>(time * 0.5f);

        var view = Matrix4X4.CreateLookAt<float>(new(2, 1, 2), new(0, 0, 0), new(0, 1, 0));

        var proj = Matrix4X4.CreatePerspectiveFieldOfView<float>(
            MathF.PI / 3f,
            (float)window.Size.X / window.Size.Y,
            0.01f,
            100f
        );
        proj.M22 *= -1;

        var mvp = proj * view * model;
        vk.CmdPushConstants(
            commandBuffer,
            pipelineLayout,
            ShaderStageFlags.VertexBit,
            0,
            (uint)sizeof(Matrix4x4),
            &mvp
        );

        vk.CmdDrawIndexed(commandBuffer, (uint)indices.Length, 1, 0, 0, 0);

        vk.CmdEndRendering(commandBuffer);

        var presentBarrier = new ImageMemoryBarrier
        {
            SType = StructureType.ImageMemoryBarrier,
            OldLayout = ImageLayout.ColorAttachmentOptimal,
            NewLayout = ImageLayout.PresentSrcKhr,
            Image = swapchainImages[imageIndex],
            SubresourceRange = new(ImageAspectFlags.ColorBit, 0, 1, 0, 1),
            SrcAccessMask = AccessFlags.ColorAttachmentWriteBit,
        };
        vk.CmdPipelineBarrier(
            commandBuffer,
            PipelineStageFlags.ColorAttachmentOutputBit,
            PipelineStageFlags.BottomOfPipeBit,
            0,
            0,
            null,
            0,
            null,
            1,
            &presentBarrier
        );

        vk.EndCommandBuffer(commandBuffer);

        var waitSems = stackalloc[] { imageAvailableSemaphore };
        var sigSems = stackalloc[] { renderFinishedSemaphore };
        var stages = stackalloc[] { PipelineStageFlags.ColorAttachmentOutputBit };
        var bufs = stackalloc[] { commandBuffer };
        var submitInfo = new SubmitInfo
        {
            SType = StructureType.SubmitInfo,
            WaitSemaphoreCount = 1,
            PWaitSemaphores = waitSems,
            PWaitDstStageMask = stages,
            CommandBufferCount = 1,
            PCommandBuffers = bufs,
            SignalSemaphoreCount = 1,
            PSignalSemaphores = sigSems,
        };

        vk.QueueSubmit(graphicsQueue, 1, ref submitInfo, inFlightFence);

        var swps = stackalloc[] { swapchain };
        var pIdx = stackalloc[] { imageIndex };
        var presentInfo = new PresentInfoKHR
        {
            SType = StructureType.PresentInfoKhr,
            WaitSemaphoreCount = 1,
            PWaitSemaphores = sigSems,
            SwapchainCount = 1,
            PSwapchains = swps,
            PImageIndices = pIdx,
        };

        result = khrSwapchain.QueuePresent(graphicsQueue, ref presentInfo);
        if (result != Result.Success)
        {
            Console.WriteLine($"Queue present failed: {result}");
        }

        window.Title =
            $"Vulkan 1.4 | {deviceName} | FPS: {(int)(1.0 / delta)} | Spin: {time % 360:F1}°";
    }
};

window.Closing += () =>
{
    unsafe
    {
        vk.DeviceWaitIdle(device);

        vk.DestroyBuffer(device, vertexBuffer, null);
        vk.FreeMemory(device, vertexMemory, null);
        vk.DestroyBuffer(device, indexBuffer, null);
        vk.FreeMemory(device, indexMemory, null);

        vk.DestroyPipeline(device, pipeline, null);
        vk.DestroyPipelineLayout(device, pipelineLayout, null);
        foreach (var imageView in swapchainImageViews)
            vk.DestroyImageView(device, imageView, null);
        khrSwapchain.DestroySwapchain(device, swapchain, null);
        vk.DestroyCommandPool(device, commandPool, null);
        vk.DestroySemaphore(device, imageAvailableSemaphore, null);
        vk.DestroySemaphore(device, renderFinishedSemaphore, null);
        vk.DestroyFence(device, inFlightFence, null);
        vk.DestroyDevice(device, null);

        if (khrSurface != null)
        {
            khrSurface.DestroySurface(instance, surface, null);
        }

        vk.DestroyInstance(instance, null);

        Console.WriteLine("Cleanup complete");
    }
};

window.Run();
