using System.Collections.Generic;
using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenHarmony.VulkanGame.Platform;

namespace OpenHarmony.VulkanGame.Vulkan;

/// <summary>
/// HarmonyOS Vulkan 图形后端。
/// 数据通路：OH_NativeXComponent OnSurfaceCreated 传入的 OHNativeWindow* → VK_OHOS_surface（vkCreateSurfaceOHOS）
/// → VkSwapchainKHR → RenderPass(FIFO) → SpriteBatch 管线（SPIR-V, push constant 视口尺寸, 单张采样纹理）。
/// 全部 Vulkan 调用通过 <c>libvulkan.so</c> 的 <c>vkGetInstanceProcAddr</c> 函数指针完成，不依赖 SDL / EGL。
/// </summary>
internal sealed unsafe partial class VulkanContext : IGraphicsBackend
{
    private const int MaxFramesInFlight = 2;
    private const int DefaultVertexCapacity = 8192;
    private const int DefaultIndexCapacity = 12288;

    private readonly VkFunctions _vk;
    private readonly IntPtr _libHandle;
    private ulong _instance;
    private ulong _physicalDevice;
    private ulong _device;
    private ulong _surface;
    private ulong _queue;
    private uint _queueFamily;
    private VkPhysicalDeviceMemoryProperties _memoryProperties;
    private ulong _descriptorSetLayout;
    private ulong _pipelineLayout;
    private ulong _descriptorPool;
    private ulong _commandPool;

    private readonly ulong[] _commandBuffers = new ulong[MaxFramesInFlight];
    private readonly ulong[] _imageAvailableSemaphores = new ulong[MaxFramesInFlight];
    private readonly ulong[] _inFlightFences = new ulong[MaxFramesInFlight];

    private ulong[] _swapchainImages = Array.Empty<ulong>();
    private ulong[] _swapchainImageViews = Array.Empty<ulong>();
    private ulong[] _framebuffers = Array.Empty<ulong>();
    private ulong[] _renderFinishedSemaphores = Array.Empty<ulong>();

    private ulong _swapchain;
    private ulong _renderPass;
    private ulong _mainLoadRenderPass;
    private ulong _targetRenderPass;
    private readonly Dictionary<ulong, ulong> _mainPipelines = new();
    private readonly Dictionary<ulong, ulong> _targetPipelines = new();
    private uint _swapchainFormat;
    private uint _swapchainColorSpace;
    private VkExtent2D _extent;

    private ulong _vertexBuffer;
    private ulong _vertexMemory;
    private IntPtr _vertexMapped;
    private int _vertexCapacity;
    private ulong _indexBuffer;
    private ulong _indexMemory;
    private IntPtr _indexMapped;
    private int _indexCapacity;

    private int _width;
    private int _height;
    /// <summary>当前表面旋转（VkSurfaceTransformFlagBitsKHR）：应用按它做 Vulkan 预旋转，避免合成器再转一次。</summary>
    private uint _surfaceTransform = Vk.VK_SURFACE_TRANSFORM_IDENTITY_BIT_KHR;
    private byte[] _mainVertexMask = Array.Empty<byte>();
    private int _frameIndex;
    private bool _needRecreate;
    private bool _disposed;
    private string _description = "Vulkan";

    public bool IsHardware => true;
    public string Description => _description;
    public int Width => _width;
    public int Height => _height;
    public bool SupportsRenderTarget => true;
    public bool SupportsShaders => true;
    public string DeviceName { get; }
    public int VendorId { get; }
    public int DeviceId { get; }

    public static VulkanContext? TryCreate(IntPtr nativeWindow, int width, int height, out string? error)
    {
        VulkanContext? context = null;
        try
        {
            context = new VulkanContext(nativeWindow, width, height, out error);
            return context;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            context?.Dispose();
            return null;
        }
    }

    private VulkanContext(IntPtr nativeWindow, int width, int height, out string? error)
    {
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);

        var vk = VkFunctions.TryLoad(out _libHandle);
        if (vk == null)
            throw new InvalidOperationException("无法加载 libvulkan.so（模拟器/设备需要系统 Vulkan loader）");
        _vk = vk;

        CreateInstance();
        CreateSurface(nativeWindow);
        PickPhysicalDevice(out var deviceName, out var vendorId, out var deviceId, out var apiVersion, out var deviceDescription);
        DeviceName = deviceName;
        VendorId = vendorId;
        DeviceId = deviceId;
        _description = deviceDescription;
        CreateLogicalDevice();
        GetPhysicalDeviceMemoryProperties();
        CreateDescriptorResources();
        CreateCommandResources();
        CreateSyncObjects();
        EnsureDynamicBuffers(DefaultVertexCapacity, DefaultIndexCapacity);
        CreateSwapchainResources();
        error = null;
        Log.Info($"Vulkan 初始化成功: {_description}, 交换链 {_extent.width}x{_extent.height}, 格式 {_swapchainFormat}, API {apiVersion}");
    }

    // ================================================================ 初始化步骤

    private void CreateInstance()
    {
        var available = EnumerateInstanceExtensions();
        if (!available.Contains(Vk.VK_OHOS_SURFACE_EXTENSION_NAME))
            throw new InvalidOperationException("Vulkan loader 不支持扩展 VK_OHOS_surface");
        if (!available.Contains(Vk.VK_KHR_SURFACE_EXTENSION_NAME))
            throw new InvalidOperationException("Vulkan loader 不支持扩展 VK_KHR_surface");

        IntPtr appName = Marshal.StringToHGlobalAnsi("OpenHarmony.VulkanGame");
        IntPtr engineName = Marshal.StringToHGlobalAnsi("OpenHarmony.VulkanGame");
        IntPtr extSurface = Marshal.StringToHGlobalAnsi(Vk.VK_KHR_SURFACE_EXTENSION_NAME);
        IntPtr extOhos = Marshal.StringToHGlobalAnsi(Vk.VK_OHOS_SURFACE_EXTENSION_NAME);
        IntPtr* extensions = stackalloc IntPtr[2];
        extensions[0] = extSurface;
        extensions[1] = extOhos;
        try
        {
            var appInfo = new VkApplicationInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_APPLICATION_INFO,
                pNext = IntPtr.Zero,
                pApplicationName = appName,
                applicationVersion = MakeVersion(1, 0, 0),
                pEngineName = engineName,
                engineVersion = MakeVersion(1, 0, 0),
                apiVersion = MakeVersion(1, 0, 0),
            };
            var createInfo = new VkInstanceCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO,
                pNext = IntPtr.Zero,
                flags = 0,
                pApplicationInfo = &appInfo,
                enabledLayerCount = 0,
                ppEnabledLayerNames = IntPtr.Zero,
                enabledExtensionCount = 2,
                ppEnabledExtensionNames = (IntPtr)extensions,
            };
            ulong instance = 0;
            int res = _vk.CreateInstance(&createInfo, IntPtr.Zero, &instance);
            Check(res, "vkCreateInstance");
            _instance = instance;
        }
        finally
        {
            Marshal.FreeHGlobal(appName);
            Marshal.FreeHGlobal(engineName);
            Marshal.FreeHGlobal(extSurface);
            Marshal.FreeHGlobal(extOhos);
        }

        _vk.LoadInstanceFunctions(_instance);
        if (_vk.CreateDevice == null || _vk.CreateSwapchainKHR == null || _vk.CreateSurfaceOHOS == null)
            throw new InvalidOperationException("Vulkan 实例函数解析不完整（缺少 vkCreateDevice / vkCreateSwapchainKHR / vkCreateSurfaceOHOS）");
    }

    private void CreateSurface(IntPtr nativeWindow)
    {
        if (nativeWindow == IntPtr.Zero)
            throw new InvalidOperationException("OHNativeWindow 为空，无法创建 VK_OHOS_surface");
        if (_vk.CreateSurfaceOHOS == null)
            throw new InvalidOperationException("vkCreateSurfaceOHOS 不存在");

        var info = new VkSurfaceCreateInfoOHOS
        {
            sType = Vk.VK_STRUCTURE_TYPE_SURFACE_CREATE_INFO_OHOS,
            pNext = IntPtr.Zero,
            flags = 0,
            window = nativeWindow,
        };
        ulong surface = 0;
        int res = _vk.CreateSurfaceOHOS(_instance, &info, IntPtr.Zero, &surface);
        Check(res, "vkCreateSurfaceOHOS");
        _surface = surface;
    }

    private void PickPhysicalDevice(out string deviceName, out int vendorId, out int deviceId, out string apiVersionText, out string description)
    {
        uint deviceCount = 0;
        Check(_vk.EnumeratePhysicalDevices(_instance, &deviceCount, null), "vkEnumeratePhysicalDevices(count)");
        if (deviceCount == 0)
            throw new InvalidOperationException("没有可用的 Vulkan 物理设备");

        var devices = new ulong[deviceCount];
        fixed (ulong* pDevices = devices)
            Check(_vk.EnumeratePhysicalDevices(_instance, &deviceCount, pDevices), "vkEnumeratePhysicalDevices");

        ulong bestDevice = 0;
        uint bestFamily = 0;
        int bestScore = -1;

        foreach (var pd in devices)
        {
            uint familyCount = 0;
            _vk.GetPhysicalDeviceQueueFamilyProperties(pd, &familyCount, null);
            if (familyCount == 0)
                continue;
            var families = new VkQueueFamilyProperties[familyCount];
            fixed (VkQueueFamilyProperties* pFamilies = families)
                _vk.GetPhysicalDeviceQueueFamilyProperties(pd, &familyCount, pFamilies);

            if (!HasDeviceExtension(pd, Vk.VK_KHR_SWAPCHAIN_EXTENSION_NAME))
                continue;

            for (uint i = 0; i < familyCount; i++)
            {
                if ((families[i].queueFlags & Vk.VK_QUEUE_GRAPHICS_BIT) == 0 || families[i].queueCount == 0)
                    continue;
                uint present = 0;
                int supportRes = _vk.GetPhysicalDeviceSurfaceSupportKHR(pd, i, _surface, &present);
                if (supportRes != Vk.VK_SUCCESS || present == 0)
                    continue;

                VkPhysicalDeviceProperties props = default;
                _vk.GetPhysicalDeviceProperties(pd, &props);
                int score = props.deviceType == 2 /*DISCRETE_GPU*/ ? 2 : 1;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDevice = pd;
                    bestFamily = i;
                }
                break;
            }
        }

        if (bestDevice == 0)
            throw new InvalidOperationException("没有同时支持图形队列与窗口呈现（VK_KHR_swapchain）的 Vulkan 物理设备");

        _physicalDevice = bestDevice;
        _queueFamily = bestFamily;

        VkPhysicalDeviceProperties chosenProps = default;
        _vk.GetPhysicalDeviceProperties(bestDevice, &chosenProps);
        deviceName = Marshal.PtrToStringUTF8((IntPtr)chosenProps.deviceName) ?? "Unknown";
        vendorId = (int)chosenProps.vendorID;
        deviceId = (int)chosenProps.deviceID;
        uint major = (chosenProps.apiVersion >> 22) & 0x7F;
        uint minor = (chosenProps.apiVersion >> 12) & 0x3FF;
        uint patch = chosenProps.apiVersion & 0xFFF;
        apiVersionText = $"{major}.{minor}.{patch}";
        description = $"{deviceName} · Vulkan {apiVersionText}";
    }

    private void GetPhysicalDeviceMemoryProperties()
    {
        VkPhysicalDeviceMemoryProperties props = default;
        _vk.GetPhysicalDeviceMemoryProperties(_physicalDevice, &props);
        _memoryProperties = props;
    }

    private void CreateLogicalDevice()
    {
        float priority = 1f;
        var queueInfo = new VkDeviceQueueCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_DEVICE_QUEUE_CREATE_INFO,
            pNext = IntPtr.Zero,
            flags = 0,
            queueFamilyIndex = _queueFamily,
            queueCount = 1,
            pQueuePriorities = &priority,
        };
        IntPtr extSwapchain = Marshal.StringToHGlobalAnsi(Vk.VK_KHR_SWAPCHAIN_EXTENSION_NAME);
        try
        {
            IntPtr* extensions = stackalloc IntPtr[1];
            extensions[0] = extSwapchain;
            var info = new VkDeviceCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_DEVICE_CREATE_INFO,
                pNext = IntPtr.Zero,
                flags = 0,
                queueCreateInfoCount = 1,
                pQueueCreateInfos = &queueInfo,
                enabledLayerCount = 0,
                ppEnabledLayerNames = IntPtr.Zero,
                enabledExtensionCount = 1,
                ppEnabledExtensionNames = (IntPtr)extensions,
                pEnabledFeatures = IntPtr.Zero,
            };
            ulong device = 0;
            Check(_vk.CreateDevice(_physicalDevice, &info, IntPtr.Zero, &device), "vkCreateDevice");
            _device = device;
        }
        finally
        {
            Marshal.FreeHGlobal(extSwapchain);
        }

        ulong queue = 0;
        _vk.GetDeviceQueue(_device, _queueFamily, 0, &queue);
        _queue = queue;
    }

    private void CreateDescriptorResources()
    {
        var binding = new VkDescriptorSetLayoutBinding
        {
            binding = 0,
            descriptorType = Vk.VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER,
            descriptorCount = 1,
            stageFlags = Vk.VK_SHADER_STAGE_FRAGMENT_BIT,
            pImmutableSamplers = IntPtr.Zero,
        };
        var setLayoutInfo = new VkDescriptorSetLayoutCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_DESCRIPTOR_SET_LAYOUT_CREATE_INFO,
            pNext = IntPtr.Zero,
            flags = 0,
            bindingCount = 1,
            pBindings = &binding,
        };
        ulong setLayout = 0;
        Check(_vk.CreateDescriptorSetLayout(_device, &setLayoutInfo, IntPtr.Zero, &setLayout), "vkCreateDescriptorSetLayout");
        _descriptorSetLayout = setLayout;

        var pushRange = new VkPushConstantRange
        {
            stageFlags = Vk.VK_SHADER_STAGE_VERTEX_BIT,
            offset = 0,
            size = 8, // vec2 viewportSize
        };
        ulong setLayoutLocal = _descriptorSetLayout;
        var layoutInfo = new VkPipelineLayoutCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_LAYOUT_CREATE_INFO,
            pNext = IntPtr.Zero,
            flags = 0,
            setLayoutCount = 1,
            pSetLayouts = &setLayoutLocal,
            pushConstantRangeCount = 1,
            pPushConstantRanges = &pushRange,
        };
        ulong pipelineLayout = 0;
        Check(_vk.CreatePipelineLayout(_device, &layoutInfo, IntPtr.Zero, &pipelineLayout), "vkCreatePipelineLayout");
        _pipelineLayout = pipelineLayout;

        var poolSize = new VkDescriptorPoolSize
        {
            type = Vk.VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER,
            descriptorCount = 4096,
        };
        var poolInfo = new VkDescriptorPoolCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_DESCRIPTOR_POOL_CREATE_INFO,
            pNext = IntPtr.Zero,
            flags = Vk.VK_DESCRIPTOR_POOL_CREATE_FREE_DESCRIPTOR_SET_BIT,
            maxSets = 4096, // 每张纹理占线性/点采样两套 DescriptorSet
            poolSizeCount = 1,
            pPoolSizes = &poolSize,
        };
        ulong pool = 0;
        Check(_vk.CreateDescriptorPool(_device, &poolInfo, IntPtr.Zero, &pool), "vkCreateDescriptorPool");
        _descriptorPool = pool;
    }

    private void CreateCommandResources()
    {
        var poolInfo = new VkCommandPoolCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_COMMAND_POOL_CREATE_INFO,
            pNext = IntPtr.Zero,
            flags = Vk.VK_COMMAND_POOL_CREATE_RESET_COMMAND_BUFFER_BIT,
            queueFamilyIndex = _queueFamily,
        };
        ulong pool = 0;
        Check(_vk.CreateCommandPool(_device, &poolInfo, IntPtr.Zero, &pool), "vkCreateCommandPool");
        _commandPool = pool;

        var allocInfo = new VkCommandBufferAllocateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_COMMAND_BUFFER_ALLOCATE_INFO,
            pNext = IntPtr.Zero,
            commandPool = _commandPool,
            level = Vk.VK_COMMAND_BUFFER_LEVEL_PRIMARY,
            commandBufferCount = MaxFramesInFlight,
        };
        fixed (ulong* pCmds = _commandBuffers)
            Check(_vk.AllocateCommandBuffers(_device, &allocInfo, pCmds), "vkAllocateCommandBuffers");
    }

    private void CreateSyncObjects()
    {
        var semInfo = new VkSemaphoreCreateInfo { sType = Vk.VK_STRUCTURE_TYPE_SEMAPHORE_CREATE_INFO };
        var fenceInfo = new VkFenceCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_FENCE_CREATE_INFO,
            flags = Vk.VK_FENCE_CREATE_SIGNALED_BIT, // 首帧 wait 直接通过
        };
        for (int i = 0; i < MaxFramesInFlight; i++)
        {
            ulong sem = 0;
            Check(_vk.CreateSemaphore(_device, &semInfo, IntPtr.Zero, &sem), "vkCreateSemaphore(imageAvailable)");
            _imageAvailableSemaphores[i] = sem;

            ulong fence = 0;
            Check(_vk.CreateFence(_device, &fenceInfo, IntPtr.Zero, &fence), "vkCreateFence");
            _inFlightFences[i] = fence;
        }
    }

    // ================================================================ 交换链 / 渲染通道 / 管线

    private void CreateSwapchainResources()
    {
        VkSurfaceCapabilitiesKHR caps = default;
        Check(_vk.GetPhysicalDeviceSurfaceCapabilitiesKHR(_physicalDevice, _surface, &caps), "vkGetPhysicalDeviceSurfaceCapabilitiesKHR");

        uint transform = caps.currentTransform != 0 ? caps.currentTransform : Vk.VK_SURFACE_TRANSFORM_IDENTITY_BIT_KHR;
        bool quarterTurn = (transform & (Vk.VK_SURFACE_TRANSFORM_ROTATE_90_BIT_KHR | Vk.VK_SURFACE_TRANSFORM_ROTATE_270_BIT_KHR)) != 0;

        // OHOS 上 XComponent 的窗口逻辑尺寸来自 PlatformHost.WindowWidth/Height；
        // 旋转 90/270 时 swapchain 缓冲（面板自然方向）与窗口逻辑方向宽高相反。
        // 若拿不到窗口尺寸再退回 caps.currentExtent（按自然方向处理）。
        VkExtent2D logicalExtent;
        if (PlatformHost.WindowWidth > 0 && PlatformHost.WindowHeight > 0)
        {
            uint ww = (uint)PlatformHost.WindowWidth;
            uint wh = (uint)PlatformHost.WindowHeight;
            // 冷启动首个 OnSurfaceCreated 时窗口尺寸尚未按旋转更新（仍是面板自然竖向 1260x2720）；
            // 若此时表面带 90/270 旋转，则逻辑方向应取旋转后的横向（长边为宽），
            // 否则首帧逻辑尺寸会短暂停在竖向并触发一次多余的交换链重建/布局抖动。
            if (quarterTurn && wh > ww)
            {
                (ww, wh) = (wh, ww);
            }
            logicalExtent.width = ww;
            logicalExtent.height = wh;
        }
        else if (caps.currentExtent.width != 0xFFFFFFFF && caps.currentExtent.width > 0 && caps.currentExtent.height > 0)
        {
            logicalExtent = quarterTurn
                ? new VkExtent2D { width = caps.currentExtent.height, height = caps.currentExtent.width }
                : caps.currentExtent;
        }
        else
        {
            logicalExtent.width = (uint)Math.Max(1, _width);
            logicalExtent.height = (uint)Math.Max(1, _height);
        }
        VkExtent2D extent = quarterTurn
            ? new VkExtent2D { width = logicalExtent.height, height = logicalExtent.width }
            : logicalExtent;
        extent.width = (uint)Math.Clamp(extent.width, caps.minImageExtent.width, caps.maxImageExtent.width);
        extent.height = (uint)Math.Clamp(extent.height, caps.minImageExtent.height, caps.maxImageExtent.height);
        _extent = extent;
        _surfaceTransform = transform;
        // 对外（GraphicsDevice / UIContext 等）暴露的始终是逻辑方向尺寸
        _width = (int)logicalExtent.width;
        _height = (int)logicalExtent.height;
        Log.Info($"交换链尺寸: caps.currentExtent={caps.currentExtent.width}x{caps.currentExtent.height}, " +
                 $"transform=0x{transform:X}, window={PlatformHost.WindowWidth}x{PlatformHost.WindowHeight}, " +
                 $"extent={_extent.width}x{_extent.height}, logical={_width}x{_height}");

        // 表面格式：优先 B8G8R8A8_UNORM / R8G8B8A8_UNORM
        uint formatCount = 0;
        Check(_vk.GetPhysicalDeviceSurfaceFormatsKHR(_physicalDevice, _surface, &formatCount, null), "vkGetPhysicalDeviceSurfaceFormatsKHR(count)");
        if (formatCount == 0)
            throw new InvalidOperationException("VkSurface 没有可用格式");
        var formats = new VkSurfaceFormatKHR[formatCount];
        fixed (VkSurfaceFormatKHR* pFormats = formats)
            Check(_vk.GetPhysicalDeviceSurfaceFormatsKHR(_physicalDevice, _surface, &formatCount, pFormats), "vkGetPhysicalDeviceSurfaceFormatsKHR");

        VkSurfaceFormatKHR chosen = formats[0];
        bool found = false;
        foreach (var f in formats)
        {
            if (f.format == Vk.VK_FORMAT_B8G8R8A8_UNORM)
            {
                chosen = f;
                found = true;
                break;
            }
            if (f.format == Vk.VK_FORMAT_R8G8B8A8_UNORM)
            {
                chosen = f;
                found = true;
            }
        }
        if (!found)
        {
            foreach (var f in formats)
            {
                if (f.format == Vk.VK_FORMAT_B8G8R8A8_SRGB || f.format == Vk.VK_FORMAT_R8G8B8A8_SRGB)
                {
                    chosen = f;
                    break;
                }
            }
        }
        _swapchainFormat = chosen.format;
        _swapchainColorSpace = chosen.colorSpace;

        uint imageCount = caps.minImageCount + 1;
        if (caps.maxImageCount > 0 && imageCount > caps.maxImageCount)
            imageCount = caps.maxImageCount;

        uint compositeAlpha = Vk.VK_COMPOSITE_ALPHA_OPAQUE_BIT_KHR;
        if ((caps.supportedCompositeAlpha & Vk.VK_COMPOSITE_ALPHA_OPAQUE_BIT_KHR) == 0)
        {
            compositeAlpha = 0;
            for (uint bit = 0; bit < 8; bit++)
            {
                uint candidate = 1u << (int)bit;
                if ((caps.supportedCompositeAlpha & candidate) != 0)
                {
                    compositeAlpha = candidate;
                    break;
                }
            }
        }

        var swapInfo = new VkSwapchainCreateInfoKHR
        {
            sType = Vk.VK_STRUCTURE_TYPE_SWAPCHAIN_CREATE_INFO_KHR,
            pNext = IntPtr.Zero,
            flags = 0,
            surface = _surface,
            minImageCount = imageCount,
            imageFormat = _swapchainFormat,
            imageColorSpace = _swapchainColorSpace,
            imageExtent = extent,
            imageArrayLayers = 1,
            imageUsage = Vk.VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT,
            imageSharingMode = Vk.VK_SHARING_MODE_EXCLUSIVE,
            queueFamilyIndexCount = 0,
            pQueueFamilyIndices = null,
            preTransform = transform,
            compositeAlpha = compositeAlpha,
            presentMode = Vk.VK_PRESENT_MODE_FIFO_KHR,
            clipped = Vk.VK_TRUE,
            oldSwapchain = 0,
        };
        ulong swapchain = 0;
        Check(_vk.CreateSwapchainKHR(_device, &swapInfo, IntPtr.Zero, &swapchain), "vkCreateSwapchainKHR");
        _swapchain = swapchain;

        uint actualCount = 0;
        Check(_vk.GetSwapchainImagesKHR(_device, _swapchain, &actualCount, null), "vkGetSwapchainImagesKHR(count)");
        _swapchainImages = new ulong[actualCount];
        fixed (ulong* pImages = _swapchainImages)
            Check(_vk.GetSwapchainImagesKHR(_device, _swapchain, &actualCount, pImages), "vkGetSwapchainImagesKHR");

        CreateImageViews();
        CreateRenderPassIfNeeded();
        CreateFramebuffers();
        CreateRenderFinishedSemaphores();
        // 非 Identity 旋转：主画面先画到逻辑尺寸离屏目标，帧末旋转合成到交换链（见 VulkanContext.Effect.cs）
        CreateLogicalMainTargetIfNeeded();
    }

    private void CreateImageViews()
    {
        _swapchainImageViews = new ulong[_swapchainImages.Length];
        for (int i = 0; i < _swapchainImages.Length; i++)
        {
            var viewInfo = new VkImageViewCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_IMAGE_VIEW_CREATE_INFO,
                pNext = IntPtr.Zero,
                flags = 0,
                image = _swapchainImages[i],
                viewType = Vk.VK_IMAGE_VIEW_TYPE_2D,
                format = _swapchainFormat,
                components = new VkComponentMapping { r = 0, g = 0, b = 0, a = 0 }, // IDENTITY swizzle
                subresourceRange = new VkImageSubresourceRange
                {
                    aspectMask = Vk.VK_IMAGE_ASPECT_COLOR_BIT,
                    baseMipLevel = 0,
                    levelCount = 1,
                    baseArrayLayer = 0,
                    layerCount = 1,
                },
            };
            ulong view = 0;
            Check(_vk.CreateImageView(_device, &viewInfo, IntPtr.Zero, &view), "vkCreateImageView(swapchain)");
            _swapchainImageViews[i] = view;
        }
    }

    private void CreateRenderPassIfNeeded()
    {
        if (_renderPass != 0)
            return;
        _renderPass = CreateColorRenderPass(
            _swapchainFormat,
            Vk.VK_ATTACHMENT_LOAD_OP_CLEAR,
            Vk.VK_IMAGE_LAYOUT_UNDEFINED,
            Vk.VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL);
        // 同一帧里从离屏目标切回主帧缓冲时用 LOAD（保留已画内容）
        _mainLoadRenderPass = CreateColorRenderPass(
            _swapchainFormat,
            Vk.VK_ATTACHMENT_LOAD_OP_LOAD,
            Vk.VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL,
            Vk.VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL);
    }

    /// <summary>离屏目标专用 RenderPass：CLEAR + 结束后自动转到 SHADER_READ_ONLY_OPTIMAL，可立即被采样。</summary>
    private void CreateTargetRenderPassIfNeeded()
    {
        if (_targetRenderPass != 0)
            return;
        _targetRenderPass = CreateColorRenderPass(
            Vk.VK_FORMAT_R8G8B8A8_UNORM,
            Vk.VK_ATTACHMENT_LOAD_OP_CLEAR,
            Vk.VK_IMAGE_LAYOUT_UNDEFINED,
            Vk.VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL);
        // 逻辑主目标（预旋转时充当主帧缓冲）：一帧内从离屏目标切回主画面时用 LOAD 版本续画。
        _targetLoadRenderPass = CreateColorRenderPass(
            Vk.VK_FORMAT_R8G8B8A8_UNORM,
            Vk.VK_ATTACHMENT_LOAD_OP_LOAD,
            Vk.VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL,
            Vk.VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL);
    }

    private ulong CreateColorRenderPass(uint format, uint loadOp, uint initialLayout, uint finalLayout)
    {
        var attachment = new VkAttachmentDescription
        {
            flags = 0,
            format = format,
            samples = Vk.VK_SAMPLE_COUNT_1_BIT,
            loadOp = loadOp,
            storeOp = Vk.VK_ATTACHMENT_STORE_OP_STORE,
            stencilLoadOp = Vk.VK_ATTACHMENT_LOAD_OP_DONT_CARE,
            stencilStoreOp = Vk.VK_ATTACHMENT_STORE_OP_DONT_CARE,
            initialLayout = initialLayout,
            finalLayout = finalLayout,
        };
        var colorRef = new VkAttachmentReference
        {
            attachment = 0,
            layout = Vk.VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL,
        };
        var subpass = new VkSubpassDescription
        {
            flags = 0,
            pipelineBindPoint = Vk.VK_PIPELINE_BIND_POINT_GRAPHICS,
            inputAttachmentCount = 0,
            pInputAttachments = null,
            colorAttachmentCount = 1,
            pColorAttachments = &colorRef,
            pResolveAttachments = null,
            pDepthStencilAttachment = null,
            preserveAttachmentCount = 0,
            pPreserveAttachments = null,
        };
        var dependency = new VkSubpassDependency
        {
            srcSubpass = Vk.VK_SUBPASS_EXTERNAL,
            dstSubpass = 0,
            srcStageMask = Vk.VK_PIPELINE_STAGE_COLOR_ATTACHMENT_OUTPUT_BIT,
            dstStageMask = Vk.VK_PIPELINE_STAGE_COLOR_ATTACHMENT_OUTPUT_BIT,
            srcAccessMask = Vk.VK_ACCESS_COLOR_ATTACHMENT_WRITE_BIT,
            dstAccessMask = Vk.VK_ACCESS_COLOR_ATTACHMENT_WRITE_BIT,
            dependencyFlags = 0,
        };
        var info = new VkRenderPassCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_RENDER_PASS_CREATE_INFO,
            pNext = IntPtr.Zero,
            flags = 0,
            attachmentCount = 1,
            pAttachments = &attachment,
            subpassCount = 1,
            pSubpasses = &subpass,
            dependencyCount = 1,
            pDependencies = &dependency,
        };
        ulong renderPass = 0;
        Check(_vk.CreateRenderPass(_device, &info, IntPtr.Zero, &renderPass), "vkCreateRenderPass");
        return renderPass;
    }

    private static ulong PipelineKey(SpriteBlendSetup blend, bool rtSource) =>
        (ulong)blend.SrcColor |
        ((ulong)blend.DstColor << 4) |
        ((ulong)blend.SrcAlpha << 8) |
        ((ulong)blend.DstAlpha << 12) |
        (rtSource ? 1UL << 18 : 0UL);

    private ulong GetPipeline(bool targetPass, SpriteBlendSetup blend, bool rtSource)
    {
        var cache = targetPass ? _targetPipelines : _mainPipelines;
        ulong key = PipelineKey(blend, rtSource);
        if (cache.TryGetValue(key, out ulong cached))
            return cached;

        ulong renderPass;
        if (targetPass)
        {
            CreateTargetRenderPassIfNeeded();
            renderPass = _targetRenderPass;
        }
        else
        {
            renderPass = _renderPass;
            if (renderPass == 0)
                return 0;
        }

        ulong pipeline = CreateGraphicsPipeline(renderPass, blend, rtSource);
        cache[key] = pipeline;
        return pipeline;
    }

    /// <summary>
    /// 把 MonoGame 共享核心的 <see cref="Microsoft.Xna.Framework.Graphics.Blend"/> 枚举值映射为 VkBlendFactor 常量。
    /// 旧自包含实现的枚举字节值恰好等于 VkBlendFactor，但共享核心枚举顺序不同（One=0, Zero=1, SourceAlpha=4…），
    /// 不能直接强转，必须显式映射。
    /// </summary>
    private static uint ToVkBlendFactor(byte value)
    {
        switch ((Microsoft.Xna.Framework.Graphics.Blend)value)
        {
            case Microsoft.Xna.Framework.Graphics.Blend.One: return Vk.VK_BLEND_FACTOR_ONE;
            case Microsoft.Xna.Framework.Graphics.Blend.Zero: return Vk.VK_BLEND_FACTOR_ZERO;
            case Microsoft.Xna.Framework.Graphics.Blend.SourceColor: return Vk.VK_BLEND_FACTOR_SRC_COLOR;
            case Microsoft.Xna.Framework.Graphics.Blend.InverseSourceColor: return Vk.VK_BLEND_FACTOR_ONE_MINUS_SRC_COLOR;
            case Microsoft.Xna.Framework.Graphics.Blend.SourceAlpha: return Vk.VK_BLEND_FACTOR_SRC_ALPHA;
            case Microsoft.Xna.Framework.Graphics.Blend.InverseSourceAlpha: return Vk.VK_BLEND_FACTOR_ONE_MINUS_SRC_ALPHA;
            case Microsoft.Xna.Framework.Graphics.Blend.DestinationColor: return Vk.VK_BLEND_FACTOR_DST_COLOR;
            case Microsoft.Xna.Framework.Graphics.Blend.InverseDestinationColor: return Vk.VK_BLEND_FACTOR_ONE_MINUS_DST_COLOR;
            case Microsoft.Xna.Framework.Graphics.Blend.DestinationAlpha: return Vk.VK_BLEND_FACTOR_DST_ALPHA;
            case Microsoft.Xna.Framework.Graphics.Blend.InverseDestinationAlpha: return Vk.VK_BLEND_FACTOR_ONE_MINUS_DST_ALPHA;
            case Microsoft.Xna.Framework.Graphics.Blend.BlendFactor: return 10; // VK_BLEND_FACTOR_CONSTANT_COLOR
            case Microsoft.Xna.Framework.Graphics.Blend.InverseBlendFactor: return 11; // VK_BLEND_FACTOR_ONE_MINUS_CONSTANT_COLOR
            case Microsoft.Xna.Framework.Graphics.Blend.SourceAlphaSaturation: return 14; // VK_BLEND_FACTOR_SRC_ALPHA_SATURATE
            default: return Vk.VK_BLEND_FACTOR_ONE;
        }
    }

    private ulong CreateGraphicsPipeline(ulong renderPass, SpriteBlendSetup blend, bool rtSource)
    {
        ulong vertModule = CreateShaderModule(Shaders.SpriteVert);
        // 仅保留标准 SpriteBatch 片段着色器；从离屏目标采样时用 sprite_rt.frag 先反预乘。
        uint[] fragCode = rtSource ? Shaders.SpriteRtFrag : Shaders.SpriteFrag;
        ulong fragModule = CreateShaderModule(fragCode);
        IntPtr mainName = Marshal.StringToHGlobalAnsi("main");
        try
        {
            var stages = stackalloc VkPipelineShaderStageCreateInfo[2];
            stages[0] = new VkPipelineShaderStageCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_SHADER_STAGE_CREATE_INFO,
                stage = Vk.VK_SHADER_STAGE_VERTEX_BIT,
                module = vertModule,
                pName = mainName,
            };
            stages[1] = new VkPipelineShaderStageCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_SHADER_STAGE_CREATE_INFO,
                stage = Vk.VK_SHADER_STAGE_FRAGMENT_BIT,
                module = fragModule,
                pName = mainName,
            };

            var bindingDesc = new VkVertexInputBindingDescription
            {
                binding = 0,
                stride = 20, // sizeof(SpriteVertex)
                inputRate = Vk.VK_VERTEX_INPUT_RATE_VERTEX,
            };
            var attributes = stackalloc VkVertexInputAttributeDescription[3];
            attributes[0] = new VkVertexInputAttributeDescription { location = 0, binding = 0, format = Vk.VK_FORMAT_R32G32_SFLOAT, offset = 0 };
            attributes[1] = new VkVertexInputAttributeDescription { location = 1, binding = 0, format = Vk.VK_FORMAT_R32G32_SFLOAT, offset = 8 };
            attributes[2] = new VkVertexInputAttributeDescription { location = 2, binding = 0, format = Vk.VK_FORMAT_R8G8B8A8_UNORM, offset = 16 };

            var vertexInput = new VkPipelineVertexInputStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_VERTEX_INPUT_STATE_CREATE_INFO,
                vertexBindingDescriptionCount = 1,
                pVertexBindingDescriptions = &bindingDesc,
                vertexAttributeDescriptionCount = 3,
                pVertexAttributeDescriptions = attributes,
            };
            var inputAssembly = new VkPipelineInputAssemblyStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_INPUT_ASSEMBLY_STATE_CREATE_INFO,
                topology = Vk.VK_PRIMITIVE_TOPOLOGY_TRIANGLE_LIST,
                primitiveRestartEnable = Vk.VK_FALSE,
            };
            var viewportState = new VkPipelineViewportStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_VIEWPORT_STATE_CREATE_INFO,
                viewportCount = 1,
                pViewports = IntPtr.Zero,
                scissorCount = 1,
                pScissors = IntPtr.Zero,
            };
            var raster = new VkPipelineRasterizationStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_RASTERIZATION_STATE_CREATE_INFO,
                depthClampEnable = Vk.VK_FALSE,
                rasterizerDiscardEnable = Vk.VK_FALSE,
                polygonMode = Vk.VK_POLYGON_MODE_FILL,
                cullMode = Vk.VK_CULL_MODE_NONE,
                frontFace = Vk.VK_FRONT_FACE_COUNTER_CLOCKWISE,
                depthBiasEnable = Vk.VK_FALSE,
                lineWidth = 1f,
            };
            var multisample = new VkPipelineMultisampleStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_MULTISAMPLE_STATE_CREATE_INFO,
                rasterizationSamples = Vk.VK_SAMPLE_COUNT_1_BIT,
                sampleShadingEnable = Vk.VK_FALSE,
            };
            var colorBlendAttachment = new VkPipelineColorBlendAttachmentState
            {
                blendEnable = Vk.VK_TRUE,
                srcColorBlendFactor = ToVkBlendFactor(blend.SrcColor),
                dstColorBlendFactor = ToVkBlendFactor(blend.DstColor),
                colorBlendOp = Vk.VK_BLEND_OP_ADD,
                srcAlphaBlendFactor = ToVkBlendFactor(blend.SrcAlpha),
                dstAlphaBlendFactor = ToVkBlendFactor(blend.DstAlpha),
                alphaBlendOp = Vk.VK_BLEND_OP_ADD,
                colorWriteMask = Vk.VK_COLOR_COMPONENT_RGBA_BITS,
            };
            var colorBlend = new VkPipelineColorBlendStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_COLOR_BLEND_STATE_CREATE_INFO,
                logicOpEnable = Vk.VK_FALSE,
                logicOp = Vk.VK_LOGIC_OP_COPY,
                attachmentCount = 1,
                pAttachments = &colorBlendAttachment,
            };
            var dynamicStates = stackalloc uint[2];
            dynamicStates[0] = Vk.VK_DYNAMIC_STATE_VIEWPORT;
            dynamicStates[1] = Vk.VK_DYNAMIC_STATE_SCISSOR;
            var dynamicState = new VkPipelineDynamicStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_DYNAMIC_STATE_CREATE_INFO,
                dynamicStateCount = 2,
                pDynamicStates = dynamicStates,
            };
            var pipelineInfo = new VkGraphicsPipelineCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_GRAPHICS_PIPELINE_CREATE_INFO,
                stageCount = 2,
                pStages = stages,
                pVertexInputState = &vertexInput,
                pInputAssemblyState = &inputAssembly,
                pTessellationState = IntPtr.Zero,
                pViewportState = &viewportState,
                pRasterizationState = &raster,
                pMultisampleState = &multisample,
                pDepthStencilState = IntPtr.Zero,
                pColorBlendState = &colorBlend,
                pDynamicState = &dynamicState,
                layout = _pipelineLayout,
                renderPass = renderPass,
                subpass = 0,
            };
            ulong pipeline = 0;
            Check(_vk.CreateGraphicsPipelines(_device, 0, 1, &pipelineInfo, IntPtr.Zero, &pipeline), "vkCreateGraphicsPipelines");
            return pipeline;
        }
        finally
        {
            Marshal.FreeHGlobal(mainName);
            _vk.DestroyShaderModule(_device, vertModule, IntPtr.Zero);
            _vk.DestroyShaderModule(_device, fragModule, IntPtr.Zero);
        }
    }

    private ulong CreateShaderModule(uint[] spirv)
    {
        fixed (uint* pCode = spirv)
        {
            var info = new VkShaderModuleCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_SHADER_MODULE_CREATE_INFO,
                pNext = IntPtr.Zero,
                flags = 0,
                codeSize = (nuint)(spirv.Length * sizeof(uint)),
                pCode = pCode,
            };
            ulong module = 0;
            Check(_vk.CreateShaderModule(_device, &info, IntPtr.Zero, &module), "vkCreateShaderModule");
            return module;
        }
    }

    private void CreateFramebuffers()
    {
        _framebuffers = new ulong[_swapchainImageViews.Length];
        for (int i = 0; i < _swapchainImageViews.Length; i++)
        {
            ulong attachment = _swapchainImageViews[i];
            var info = new VkFramebufferCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_FRAMEBUFFER_CREATE_INFO,
                pNext = IntPtr.Zero,
                flags = 0,
                renderPass = _renderPass,
                attachmentCount = 1,
                pAttachments = &attachment,
                width = _extent.width,
                height = _extent.height,
                layers = 1,
            };
            ulong fb = 0;
            Check(_vk.CreateFramebuffer(_device, &info, IntPtr.Zero, &fb), "vkCreateFramebuffer");
            _framebuffers[i] = fb;
        }
    }

    private void CreateRenderFinishedSemaphores()
    {
        _renderFinishedSemaphores = new ulong[_swapchainImages.Length];
        var semInfo = new VkSemaphoreCreateInfo { sType = Vk.VK_STRUCTURE_TYPE_SEMAPHORE_CREATE_INFO };
        for (int i = 0; i < _renderFinishedSemaphores.Length; i++)
        {
            ulong sem = 0;
            Check(_vk.CreateSemaphore(_device, &semInfo, IntPtr.Zero, &sem), "vkCreateSemaphore(renderFinished)");
            _renderFinishedSemaphores[i] = sem;
        }
    }

    private void DestroySwapchainResources()
    {
        DestroyLogicalMainTarget();
        // 主 RenderPass（_renderPass）即将重建/销毁：引用它的 Effect 管线缓存与主缓冲管线一起失效。
        DestroyEffectPipelinesForMainRenderPass();
        for (int i = 0; i < _renderFinishedSemaphores.Length; i++)
            _vk.DestroySemaphore(_device, _renderFinishedSemaphores[i], IntPtr.Zero);
        _renderFinishedSemaphores = Array.Empty<ulong>();

        for (int i = 0; i < _framebuffers.Length; i++)
            _vk.DestroyFramebuffer(_device, _framebuffers[i], IntPtr.Zero);
        _framebuffers = Array.Empty<ulong>();

        for (int i = 0; i < _swapchainImageViews.Length; i++)
            _vk.DestroyImageView(_device, _swapchainImageViews[i], IntPtr.Zero);
        _swapchainImageViews = Array.Empty<ulong>();
        _swapchainImages = Array.Empty<ulong>();

        foreach (ulong pipeline in _mainPipelines.Values)
            _vk.DestroyPipeline(_device, pipeline, IntPtr.Zero);
        _mainPipelines.Clear();
        if (_renderPass != 0)
        {
            _vk.DestroyRenderPass(_device, _renderPass, IntPtr.Zero);
            _renderPass = 0;
        }
        if (_mainLoadRenderPass != 0)
        {
            _vk.DestroyRenderPass(_device, _mainLoadRenderPass, IntPtr.Zero);
            _mainLoadRenderPass = 0;
        }
        if (_swapchain != 0)
        {
            _vk.DestroySwapchainKHR(_device, _swapchain, IntPtr.Zero);
            _swapchain = 0;
        }
    }

    // ================================================================ 动态顶点/索引缓冲

    private void EnsureDynamicBuffers(int vertexCount, int indexCount)
    {
        if (vertexCount > _vertexCapacity)
        {
            int newCapacity = Math.Max(vertexCount, Math.Max(DefaultVertexCapacity, _vertexCapacity * 2));
            DestroyDynamicBuffer(ref _vertexBuffer, ref _vertexMemory, ref _vertexMapped);
            CreateHostBuffer((ulong)newCapacity * 20, Vk.VK_BUFFER_USAGE_VERTEX_BUFFER_BIT, out _vertexBuffer, out _vertexMemory, out _vertexMapped);
            _vertexCapacity = newCapacity;
        }
        if (indexCount > _indexCapacity)
        {
            int newCapacity = Math.Max(indexCount, Math.Max(DefaultIndexCapacity, _indexCapacity * 2));
            DestroyDynamicBuffer(ref _indexBuffer, ref _indexMemory, ref _indexMapped);
            CreateHostBuffer((ulong)newCapacity * sizeof(ushort), Vk.VK_BUFFER_USAGE_INDEX_BUFFER_BIT, out _indexBuffer, out _indexMemory, out _indexMapped);
            _indexCapacity = newCapacity;
        }
    }

    private void DestroyDynamicBuffer(ref ulong buffer, ref ulong memory, ref IntPtr mapped)
    {
        if (mapped != IntPtr.Zero)
        {
            _vk.UnmapMemory(_device, memory);
            mapped = IntPtr.Zero;
        }
        if (buffer != 0)
        {
            _vk.DestroyBuffer(_device, buffer, IntPtr.Zero);
            buffer = 0;
        }
        if (memory != 0)
        {
            _vk.FreeMemory(_device, memory, IntPtr.Zero);
            memory = 0;
        }
    }

    private void CreateHostBuffer(ulong size, uint usage, out ulong buffer, out ulong memory, out IntPtr mapped)
    {
        var info = new VkBufferCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_BUFFER_CREATE_INFO,
            pNext = IntPtr.Zero,
            flags = 0,
            size = size,
            usage = usage,
            sharingMode = Vk.VK_SHARING_MODE_EXCLUSIVE,
            queueFamilyIndexCount = 0,
            pQueueFamilyIndices = null,
        };
        ulong localBuffer = 0;
        Check(_vk.CreateBuffer(_device, &info, IntPtr.Zero, &localBuffer), "vkCreateBuffer");
        buffer = localBuffer;
        VkMemoryRequirements req;
        _vk.GetBufferMemoryRequirements(_device, buffer, &req);
        uint typeIndex = FindMemoryType(req.memoryTypeBits, Vk.VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT | Vk.VK_MEMORY_PROPERTY_HOST_COHERENT_BIT);
        var allocInfo = new VkMemoryAllocateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_MEMORY_ALLOCATE_INFO,
            allocationSize = (ulong)req.size,
            memoryTypeIndex = typeIndex,
        };
        ulong localMemory = 0;
        Check(_vk.AllocateMemory(_device, &allocInfo, IntPtr.Zero, &localMemory), "vkAllocateMemory(host buffer)");
        memory = localMemory;
        Check(_vk.BindBufferMemory(_device, buffer, memory, 0), "vkBindBufferMemory");
        void* data = null;
        Check(_vk.MapMemory(_device, memory, 0, Vk.VK_WHOLE_SIZE, 0, &data), "vkMapMemory");
        mapped = (IntPtr)data;
    }

    private uint FindMemoryType(uint typeBits, uint requiredProperties)
    {
        uint count = _memoryProperties.memoryTypeCount;
        var types = _memoryProperties.memoryTypes;
        for (uint i = 0; i < count && i < 32; i++)
        {
            if ((typeBits & (1u << (int)i)) != 0 && (types[(int)i].propertyFlags & requiredProperties) == requiredProperties)
                return i;
        }
        throw new InvalidOperationException($"找不到满足属性 0x{requiredProperties:X} 的 Vulkan 显存类型");
    }

    // ================================================================ 纹理

    public ITextureResource CreateTexture(int width, int height, ReadOnlySpan<byte> rgba)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(VulkanContext));
        if (width <= 0 || height <= 0)
            throw new ArgumentException("纹理尺寸必须大于 0");

        int byteCount = width * height * 4;
        var pixels = new byte[byteCount];
        int copyCount = Math.Min(rgba.Length, byteCount);
        rgba.Slice(0, copyCount).CopyTo(pixels);

        // 1) 创建设备本地图像
        var imageInfo = new VkImageCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_IMAGE_CREATE_INFO,
            pNext = IntPtr.Zero,
            flags = 0,
            imageType = Vk.VK_IMAGE_TYPE_2D,
            format = Vk.VK_FORMAT_R8G8B8A8_UNORM,
            extent = new VkExtent3D { width = (uint)width, height = (uint)height, depth = 1 },
            mipLevels = 1,
            arrayLayers = 1,
            samples = Vk.VK_SAMPLE_COUNT_1_BIT,
            tiling = Vk.VK_IMAGE_TILING_OPTIMAL,
            usage = Vk.VK_IMAGE_USAGE_TRANSFER_DST_BIT | Vk.VK_IMAGE_USAGE_SAMPLED_BIT,
            sharingMode = Vk.VK_SHARING_MODE_EXCLUSIVE,
            queueFamilyIndexCount = 0,
            pQueueFamilyIndices = null,
            initialLayout = Vk.VK_IMAGE_LAYOUT_UNDEFINED,
        };
        ulong image = 0;
        Check(_vk.CreateImage(_device, &imageInfo, IntPtr.Zero, &image), "vkCreateImage(texture)");

        VkMemoryRequirements req;
        _vk.GetImageMemoryRequirements(_device, image, &req);
        uint typeIndex = FindMemoryType(req.memoryTypeBits, Vk.VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT);
        var allocInfo = new VkMemoryAllocateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_MEMORY_ALLOCATE_INFO,
            allocationSize = (ulong)req.size,
            memoryTypeIndex = typeIndex,
        };
        ulong memory = 0;
        Check(_vk.AllocateMemory(_device, &allocInfo, IntPtr.Zero, &memory), "vkAllocateMemory(texture)");
        Check(_vk.BindImageMemory(_device, image, memory, 0), "vkBindImageMemory");

        // 2) 暂存缓冲 → vkCmdCopyBufferToImage
        ulong stagingBuffer = 0, stagingMemory = 0;
        IntPtr stagingMapped = IntPtr.Zero;
        CreateHostBuffer((ulong)byteCount, Vk.VK_BUFFER_USAGE_TRANSFER_SRC_BIT, out stagingBuffer, out stagingMemory, out stagingMapped);
        fixed (byte* src = pixels)
            Buffer.MemoryCopy(src, (void*)stagingMapped, byteCount, byteCount);

        ulong cmd = BeginSingleTimeCommands();
        try
        {
            var barrier = new VkImageMemoryBarrier
            {
                sType = Vk.VK_STRUCTURE_TYPE_IMAGE_MEMORY_BARRIER,
                srcAccessMask = 0,
                dstAccessMask = Vk.VK_ACCESS_TRANSFER_WRITE_BIT,
                oldLayout = Vk.VK_IMAGE_LAYOUT_UNDEFINED,
                newLayout = Vk.VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL,
                srcQueueFamilyIndex = Vk.VK_QUEUE_FAMILY_IGNORED,
                dstQueueFamilyIndex = Vk.VK_QUEUE_FAMILY_IGNORED,
                image = image,
                subresourceRange = new VkImageSubresourceRange
                {
                    aspectMask = Vk.VK_IMAGE_ASPECT_COLOR_BIT,
                    baseMipLevel = 0,
                    levelCount = 1,
                    baseArrayLayer = 0,
                    layerCount = 1,
                },
            };
            _vk.CmdPipelineBarrier(cmd, Vk.VK_PIPELINE_STAGE_TOP_OF_PIPE_BIT, Vk.VK_PIPELINE_STAGE_TRANSFER_BIT, 0, 0, IntPtr.Zero, 0, IntPtr.Zero, 1, &barrier);

            var region = new VkBufferImageCopy
            {
                bufferOffset = 0,
                bufferRowLength = 0,
                bufferImageHeight = 0,
                imageSubresource = new VkImageSubresourceLayers
                {
                    aspectMask = Vk.VK_IMAGE_ASPECT_COLOR_BIT,
                    mipLevel = 0,
                    baseArrayLayer = 0,
                    layerCount = 1,
                },
                imageOffset = new VkOffset3D { x = 0, y = 0, z = 0 },
                imageExtent = new VkExtent3D { width = (uint)width, height = (uint)height, depth = 1 },
            };
            _vk.CmdCopyBufferToImage(cmd, stagingBuffer, image, Vk.VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL, 1, &region);

            barrier.srcAccessMask = Vk.VK_ACCESS_TRANSFER_WRITE_BIT;
            barrier.dstAccessMask = Vk.VK_ACCESS_SHADER_READ_BIT;
            barrier.oldLayout = Vk.VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL;
            barrier.newLayout = Vk.VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;
            _vk.CmdPipelineBarrier(cmd, Vk.VK_PIPELINE_STAGE_TRANSFER_BIT, Vk.VK_PIPELINE_STAGE_FRAGMENT_SHADER_BIT, 0, 0, IntPtr.Zero, 0, IntPtr.Zero, 1, &barrier);
        }
        finally
        {
            EndSingleTimeCommands(cmd);
            DestroyDynamicBuffer(ref stagingBuffer, ref stagingMemory, ref stagingMapped);
        }

        // 3) ImageView
        var viewInfo = new VkImageViewCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_IMAGE_VIEW_CREATE_INFO,
            image = image,
            viewType = Vk.VK_IMAGE_VIEW_TYPE_2D,
            format = Vk.VK_FORMAT_R8G8B8A8_UNORM,
            components = new VkComponentMapping { r = 0, g = 0, b = 0, a = 0 },
            subresourceRange = new VkImageSubresourceRange
            {
                aspectMask = Vk.VK_IMAGE_ASPECT_COLOR_BIT,
                baseMipLevel = 0,
                levelCount = 1,
                baseArrayLayer = 0,
                layerCount = 1,
            },
        };
        ulong view = 0;
        Check(_vk.CreateImageView(_device, &viewInfo, IntPtr.Zero, &view), "vkCreateImageView(texture)");

        CreateImageSamplingResources(view, out ulong samplerLinear, out ulong samplerPoint, out ulong setLinear, out ulong setPoint);
        return new VkTexture(this, width, height, image, memory, view, samplerLinear, samplerPoint, setLinear, setPoint);
    }

    /// <summary>为一张 ImageView 建立线性/点采样两套 Sampler + DescriptorSet（SpriteBatch 按 pass 的采样状态选用）。</summary>
    private void CreateImageSamplingResources(
        ulong view,
        out ulong samplerLinear,
        out ulong samplerPoint,
        out ulong setLinear,
        out ulong setPoint)
    {
        samplerLinear = CreateSampler(Vk.VK_FILTER_LINEAR);
        samplerPoint = CreateSampler(Vk.VK_FILTER_NEAREST);

        ulong setLayout = _descriptorSetLayout;
        var layouts = stackalloc ulong[2];
        layouts[0] = setLayout;
        layouts[1] = setLayout;
        var allocSetInfo = new VkDescriptorSetAllocateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_DESCRIPTOR_SET_ALLOCATE_INFO,
            descriptorPool = _descriptorPool,
            descriptorSetCount = 2,
            pSetLayouts = layouts,
        };
        var sets = stackalloc ulong[2];
        Check(_vk.AllocateDescriptorSets(_device, &allocSetInfo, sets), "vkAllocateDescriptorSets");
        setLinear = sets[0];
        setPoint = sets[1];

        var infos = stackalloc VkDescriptorImageInfo[2];
        infos[0] = new VkDescriptorImageInfo
        {
            sampler = samplerLinear,
            imageView = view,
            imageLayout = Vk.VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL,
        };
        infos[1] = new VkDescriptorImageInfo
        {
            sampler = samplerPoint,
            imageView = view,
            imageLayout = Vk.VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL,
        };
        var writes = stackalloc VkWriteDescriptorSet[2];
        for (int i = 0; i < 2; i++)
        {
            writes[i] = new VkWriteDescriptorSet
            {
                sType = Vk.VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET,
                dstSet = sets[i],
                dstBinding = 0,
                dstArrayElement = 0,
                descriptorCount = 1,
                descriptorType = Vk.VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER,
                pImageInfo = &infos[i],
            };
        }
        _vk.UpdateDescriptorSets(_device, 2, writes, 0, IntPtr.Zero);
    }

    private ulong CreateSampler(uint filter)
    {
        var samplerInfo = new VkSamplerCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_SAMPLER_CREATE_INFO,
            magFilter = filter,
            minFilter = filter,
            mipmapMode = Vk.VK_SAMPLER_MIPMAP_MODE_NEAREST,
            addressModeU = Vk.VK_SAMPLER_ADDRESS_MODE_CLAMP_TO_EDGE,
            addressModeV = Vk.VK_SAMPLER_ADDRESS_MODE_CLAMP_TO_EDGE,
            addressModeW = Vk.VK_SAMPLER_ADDRESS_MODE_CLAMP_TO_EDGE,
            mipLodBias = 0f,
            anisotropyEnable = Vk.VK_FALSE,
            maxAnisotropy = 1f,
            compareEnable = Vk.VK_FALSE,
            compareOp = Vk.VK_COMPARE_OP_ALWAYS,
            minLod = 0f,
            maxLod = 0f,
            borderColor = Vk.VK_BORDER_COLOR_FLOAT_OPAQUE_BLACK,
            unnormalizedCoordinates = Vk.VK_FALSE,
        };
        ulong sampler = 0;
        Check(_vk.CreateSampler(_device, &samplerInfo, IntPtr.Zero, &sampler), "vkCreateSampler");
        return sampler;
    }

    public ITextureResource CreateRenderTarget(int width, int height)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(VulkanContext));
        if (width <= 0 || height <= 0)
            throw new ArgumentException("渲染目标尺寸必须大于 0");

        CreateTargetRenderPassIfNeeded();

        var imageInfo = new VkImageCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_IMAGE_CREATE_INFO,
            pNext = IntPtr.Zero,
            flags = 0,
            imageType = Vk.VK_IMAGE_TYPE_2D,
            format = Vk.VK_FORMAT_R8G8B8A8_UNORM,
            extent = new VkExtent3D { width = (uint)width, height = (uint)height, depth = 1 },
            mipLevels = 1,
            arrayLayers = 1,
            samples = Vk.VK_SAMPLE_COUNT_1_BIT,
            tiling = Vk.VK_IMAGE_TILING_OPTIMAL,
            usage = Vk.VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT | Vk.VK_IMAGE_USAGE_SAMPLED_BIT,
            sharingMode = Vk.VK_SHARING_MODE_EXCLUSIVE,
            queueFamilyIndexCount = 0,
            pQueueFamilyIndices = null,
            initialLayout = Vk.VK_IMAGE_LAYOUT_UNDEFINED,
        };
        ulong image = 0;
        Check(_vk.CreateImage(_device, &imageInfo, IntPtr.Zero, &image), "vkCreateImage(render target)");

        VkMemoryRequirements req;
        _vk.GetImageMemoryRequirements(_device, image, &req);
        uint typeIndex = FindMemoryType(req.memoryTypeBits, Vk.VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT);
        var allocInfo = new VkMemoryAllocateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_MEMORY_ALLOCATE_INFO,
            allocationSize = (ulong)req.size,
            memoryTypeIndex = typeIndex,
        };
        ulong memory = 0;
        Check(_vk.AllocateMemory(_device, &allocInfo, IntPtr.Zero, &memory), "vkAllocateMemory(render target)");
        Check(_vk.BindImageMemory(_device, image, memory, 0), "vkBindImageMemory(render target)");

        var viewInfo = new VkImageViewCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_IMAGE_VIEW_CREATE_INFO,
            image = image,
            viewType = Vk.VK_IMAGE_VIEW_TYPE_2D,
            format = Vk.VK_FORMAT_R8G8B8A8_UNORM,
            components = new VkComponentMapping { r = 0, g = 0, b = 0, a = 0 },
            subresourceRange = new VkImageSubresourceRange
            {
                aspectMask = Vk.VK_IMAGE_ASPECT_COLOR_BIT,
                baseMipLevel = 0,
                levelCount = 1,
                baseArrayLayer = 0,
                layerCount = 1,
            },
        };
        ulong view = 0;
        Check(_vk.CreateImageView(_device, &viewInfo, IntPtr.Zero, &view), "vkCreateImageView(render target)");

        CreateImageSamplingResources(view, out ulong samplerLinear, out ulong samplerPoint, out ulong setLinear, out ulong setPoint);

        ulong attachment = view;
        var fbInfo = new VkFramebufferCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_FRAMEBUFFER_CREATE_INFO,
            pNext = IntPtr.Zero,
            flags = 0,
            renderPass = _targetRenderPass,
            attachmentCount = 1,
            pAttachments = &attachment,
            width = (uint)width,
            height = (uint)height,
            layers = 1,
        };
        ulong framebuffer = 0;
        Check(_vk.CreateFramebuffer(_device, &fbInfo, IntPtr.Zero, &framebuffer), "vkCreateFramebuffer(render target)");

        return new VkRenderTarget(this, width, height, image, memory, view, samplerLinear, samplerPoint, setLinear, setPoint, framebuffer);
    }

    private void DestroyTexture(VkTexture texture)
    {
        if (_disposed)
            return;
        _vk.QueueWaitIdle(_queue);
        var sets = stackalloc ulong[2];
        int setCount = 0;
        if (texture.DescriptorSetLinear != 0) sets[setCount++] = texture.DescriptorSetLinear;
        if (texture.DescriptorSetPoint != 0) sets[setCount++] = texture.DescriptorSetPoint;
        if (setCount > 0)
            _vk.FreeDescriptorSets(_device, _descriptorPool, (uint)setCount, sets);
        if (texture.SamplerLinear != 0)
            _vk.DestroySampler(_device, texture.SamplerLinear, IntPtr.Zero);
        if (texture.SamplerPoint != 0)
            _vk.DestroySampler(_device, texture.SamplerPoint, IntPtr.Zero);
        if (texture.Framebuffer != 0)
            _vk.DestroyFramebuffer(_device, texture.Framebuffer, IntPtr.Zero);
        if (texture.View != 0)
            _vk.DestroyImageView(_device, texture.View, IntPtr.Zero);
        if (texture.Image != 0)
            _vk.DestroyImage(_device, texture.Image, IntPtr.Zero);
        if (texture.Memory != 0)
            _vk.FreeMemory(_device, texture.Memory, IntPtr.Zero);
    }

    private ulong BeginSingleTimeCommands()
    {
        var allocInfo = new VkCommandBufferAllocateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_COMMAND_BUFFER_ALLOCATE_INFO,
            commandPool = _commandPool,
            level = Vk.VK_COMMAND_BUFFER_LEVEL_PRIMARY,
            commandBufferCount = 1,
        };
        ulong cmd = 0;
        Check(_vk.AllocateCommandBuffers(_device, &allocInfo, &cmd), "vkAllocateCommandBuffers(one-time)");
        var beginInfo = new VkCommandBufferBeginInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_COMMAND_BUFFER_BEGIN_INFO,
            flags = Vk.VK_COMMAND_BUFFER_USAGE_ONE_TIME_SUBMIT_BIT,
        };
        Check(_vk.BeginCommandBuffer(cmd, &beginInfo), "vkBeginCommandBuffer(one-time)");
        return cmd;
    }

    private void EndSingleTimeCommands(ulong cmd)
    {
        Check(_vk.EndCommandBuffer(cmd), "vkEndCommandBuffer(one-time)");
        var submit = new VkSubmitInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_SUBMIT_INFO,
            commandBufferCount = 1,
            pCommandBuffers = &cmd,
        };
        Check(_vk.QueueSubmit(_queue, 1, &submit, 0), "vkQueueSubmit(one-time)");
        Check(_vk.QueueWaitIdle(_queue), "vkQueueWaitIdle");
        _vk.FreeCommandBuffers(_device, _commandPool, 1, &cmd);
    }

    // ================================================================ 每帧渲染

    public void Resize(int width, int height)
    {
        if (width <= 0 || height <= 0)
            return;
        _width = width;
        _height = height;
        _needRecreate = true;
    }

    private void RebuildSwapchain()
    {
        if (_disposed || _width <= 0 || _height <= 0)
            return;
        Check(_vk.DeviceWaitIdle(_device), "vkDeviceWaitIdle");
        DestroySwapchainResources();
        try
        {
            CreateSwapchainResources();
        }
        catch (Exception ex)
        {
            Log.Error($"重建交换链失败: {ex.Message}");
            _swapchain = 0;
        }
    }

    private enum GeometryBinding : byte
    {
        Sprite = 0,
        Effect = 1,
    }

    public void RenderFrame(
        Color clearColor,
        ReadOnlySpan<SpriteVertex> vertices,
        ReadOnlySpan<ushort> indices,
        IReadOnlyList<SpriteDrawCall> calls,
        IReadOnlyList<FrameCommand> commands,
        IReadOnlyList<EffectDrawCall> effectCalls)
    {
        if (_disposed)
            return;
        if (_needRecreate && _width > 0 && _height > 0)
        {
            _needRecreate = false;
            RebuildSwapchain();
        }
        if (_swapchain == 0)
            return;

        // 预旋转表面：所有主帧缓冲绘制先落到逻辑尺寸离屏目标，帧末再统一旋转合成到交换链。
        bool useLogicalMain = _logicalMainTarget != null;
        int quadVertexBase = vertices.Length;
        int quadIndexBase = indices.Length;
        int requiredVertices = vertices.Length + (useLogicalMain ? 4 : 0);
        int requiredIndices = indices.Length + (useLogicalMain ? 6 : 0);
        if (requiredVertices > _vertexCapacity || requiredIndices > _indexCapacity)
            EnsureDynamicBuffers(requiredVertices, requiredIndices);

        int frame = _frameIndex;
        ulong fence = _inFlightFences[frame];
        _vk.WaitForFences(_device, 1, &fence, Vk.VK_TRUE, ulong.MaxValue);

        uint imageIndex = 0;
        int res = _vk.AcquireNextImageKHR(_device, _swapchain, ulong.MaxValue, _imageAvailableSemaphores[frame], 0, &imageIndex);
        if (res == Vk.VK_ERROR_OUT_OF_DATE_KHR)
        {
            _needRecreate = true;
            return;
        }
        if (res != Vk.VK_SUCCESS && res != Vk.VK_SUBOPTIMAL_KHR)
        {
            Log.Warn($"vkAcquireNextImageKHR 返回 {res}");
            _needRecreate = true;
            return;
        }
        if (imageIndex >= _framebuffers.Length)
        {
            _needRecreate = true;
            return;
        }
        if (res == Vk.VK_SUBOPTIMAL_KHR)
            _needRecreate = true;

        _vk.ResetFences(_device, 1, &fence);

        // 预创建本帧用到的 sprite 管线（混合/离屏目标 RenderPass 各一份，缓存复用）
        for (int i = 0; i < calls.Count; i++)
        {
            var call = calls[i];
            if (call.IndexCount <= 0 || call.Texture is not VkTexture)
                continue;
            // 预旋转时主画面绘制在逻辑尺寸离屏目标（R8G8B8A8_UNORM / _targetRenderPass），sprite 管线也须按离屏目标 RenderPass 创建。
            GetPipeline(call.Target is not null || useLogicalMain, call.Blend, call.Texture is IRenderTargetResource);
        }

        // 上传本帧 sprite 顶点 / 索引（HostVisible | HostCoherent，映射指针直写）
        if (vertices.Length > 0)
        {
            fixed (SpriteVertex* pVertices = vertices)
                Buffer.MemoryCopy(pVertices, (void*)_vertexMapped, (long)_vertexCapacity * 20, (long)vertices.Length * 20);
        }
        if (indices.Length > 0)
        {
            fixed (ushort* pIndices = indices)
                Buffer.MemoryCopy(pIndices, (void*)_indexMapped, (long)_indexCapacity * sizeof(ushort), (long)indices.Length * sizeof(ushort));
        }
        if (useLogicalMain)
            WriteLogicalMainCompositeQuad(quadVertexBase, quadIndexBase);

        // Effect 帧资源：重置本帧描述符池，上传 Effect 顶点/索引/常量缓冲（必须在等待本帧 fence 之后）
        PrepareEffectFrame(frame, effectCalls, out var preparedEffect);

        ulong cmd = _commandBuffers[frame];
        _vk.ResetCommandBuffer(cmd, 0);
        var beginInfo = new VkCommandBufferBeginInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_COMMAND_BUFFER_BEGIN_INFO,
            flags = Vk.VK_COMMAND_BUFFER_USAGE_ONE_TIME_SUBMIT_BIT,
        };
        Check(_vk.BeginCommandBuffer(cmd, &beginInfo), "vkBeginCommandBuffer");

        // 先按本帧清屏色开启主 RenderPass（CLEAR）；后续从离屏目标切回时用 LOAD 版本续画。
        BeginMainPass(cmd, imageIndex, true, clearColor);
        bool activeIsTarget = false;
        VkRenderTarget? activeTarget = null;
        ulong activePipeline = 0;
        GeometryBinding activeGeometry = GeometryBinding.Sprite;

        for (int ci = 0; ci < commands.Count; ci++)
        {
            FrameCommand fc = commands[ci];
            ITextureResource? target;
            int callIndex = -1;
            if (fc.Kind == FrameCommandKind.ClearTarget)
            {
                target = fc.Target;
            }
            else if (fc.Kind == FrameCommandKind.Draw)
            {
                callIndex = fc.CallIndex;
                if (callIndex < 0 || callIndex >= calls.Count)
                    continue;
                target = calls[callIndex].Target;
            }
            else // FrameCommandKind.EffectDraw
            {
                callIndex = fc.CallIndex;
                if (callIndex < 0 || callIndex >= effectCalls.Count)
                    continue;
                target = effectCalls[callIndex].Target;
            }

            ITextureResource? active = activeIsTarget ? activeTarget : null;
            if (!ReferenceEquals(target, active))
            {
                if (activeIsTarget)
                    FinishTargetPass(cmd, activeTarget!);
                else
                    _vk.CmdEndRenderPass(cmd);
                activePipeline = 0;

                if (target is VkRenderTarget rt)
                {
                    BeginTargetPass(cmd, rt);
                    activeIsTarget = true;
                    activeTarget = rt;
                }
                else
                {
                    BeginMainPass(cmd, imageIndex, false, default);
                    activeIsTarget = false;
                    activeTarget = null;
                }
                activeGeometry = GeometryBinding.Sprite;
            }

            if (fc.Kind == FrameCommandKind.Draw)
            {
                SpriteDrawCall call = calls[callIndex];
                if (call.IndexCount <= 0 || call.Texture is not VkTexture texture)
                    continue;
                if (activeGeometry != GeometryBinding.Sprite)
                {
                    BindGeometry(cmd);
                    activeGeometry = GeometryBinding.Sprite;
                }

                bool targetPassPipeline = activeIsTarget || _logicalMainTarget != null;
                ulong pipeline = GetPipeline(targetPassPipeline, call.Blend, call.Texture is IRenderTargetResource);
                if (pipeline == 0)
                    continue;
                if (pipeline != activePipeline)
                {
                    _vk.CmdBindPipeline(cmd, Vk.VK_PIPELINE_BIND_POINT_GRAPHICS, pipeline);
                    activePipeline = pipeline;
                }
                ulong set = call.PointSampler ? texture.DescriptorSetPoint : texture.DescriptorSetLinear;
                _vk.CmdBindDescriptorSets(cmd, Vk.VK_PIPELINE_BIND_POINT_GRAPHICS, _pipelineLayout, 0, 1, &set, 0, null);
                _vk.CmdDrawIndexed(cmd, (uint)call.IndexCount, 1, (uint)call.FirstIndex, 0, 0);
            }
            else if (fc.Kind == FrameCommandKind.EffectDraw)
            {
                // 预旋转时主画面走逻辑目标的 _targetRenderPass，Effect 管线同样按离屏目标 RenderPass 建。
                ExecuteEffectDraw(cmd, activeIsTarget || _logicalMainTarget != null, effectCalls[callIndex], preparedEffect[callIndex],
                    ref activePipeline, ref activeGeometry);
            }
        }

        if (activeIsTarget)
            FinishTargetPass(cmd, activeTarget!);
        else
            _vk.CmdEndRenderPass(cmd);

        if (useLogicalMain)
        {
            // 逻辑主目标 RenderPass 的 finalLayout 已是 SHADER_READ_ONLY_OPTIMAL；补可见性屏障后旋转合成到交换链。
            BarrierImageColorWriteToShaderRead(cmd, _logicalMainTarget!.Image);
            CompositeLogicalMain(cmd, imageIndex, quadVertexBase, quadIndexBase);
        }

        // 主帧缓冲：COLOR_ATTACHMENT_OPTIMAL → PRESENT_SRC_KHR
        var presentBarrier = new VkImageMemoryBarrier
        {
            sType = Vk.VK_STRUCTURE_TYPE_IMAGE_MEMORY_BARRIER,
            pNext = IntPtr.Zero,
            srcAccessMask = Vk.VK_ACCESS_COLOR_ATTACHMENT_WRITE_BIT,
            dstAccessMask = 0,
            oldLayout = Vk.VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL,
            newLayout = Vk.VK_IMAGE_LAYOUT_PRESENT_SRC_KHR,
            srcQueueFamilyIndex = Vk.VK_QUEUE_FAMILY_IGNORED,
            dstQueueFamilyIndex = Vk.VK_QUEUE_FAMILY_IGNORED,
            image = _swapchainImages[imageIndex],
            subresourceRange = new VkImageSubresourceRange
            {
                aspectMask = Vk.VK_IMAGE_ASPECT_COLOR_BIT,
                baseMipLevel = 0,
                levelCount = 1,
                baseArrayLayer = 0,
                layerCount = 1,
            },
        };
        _vk.CmdPipelineBarrier(
            cmd,
            Vk.VK_PIPELINE_STAGE_COLOR_ATTACHMENT_OUTPUT_BIT,
            Vk.VK_PIPELINE_STAGE_BOTTOM_OF_PIPE_BIT,
            0, 0, IntPtr.Zero, 0, IntPtr.Zero, 1, &presentBarrier);

        Check(_vk.EndCommandBuffer(cmd), "vkEndCommandBuffer");

        uint waitStage = Vk.VK_PIPELINE_STAGE_COLOR_ATTACHMENT_OUTPUT_BIT;
        ulong waitSemaphore = _imageAvailableSemaphores[frame];
        ulong signalSemaphore = _renderFinishedSemaphores[imageIndex];
        var submitInfo = new VkSubmitInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_SUBMIT_INFO,
            waitSemaphoreCount = 1,
            pWaitSemaphores = &waitSemaphore,
            pWaitDstStageMask = &waitStage,
            commandBufferCount = 1,
            pCommandBuffers = &cmd,
            signalSemaphoreCount = 1,
            pSignalSemaphores = &signalSemaphore,
        };
        res = _vk.QueueSubmit(_queue, 1, &submitInfo, fence);
        if (res != Vk.VK_SUCCESS)
        {
            Log.Error($"vkQueueSubmit 失败: {res}");
            return;
        }

        ulong swapchain = _swapchain;
        var presentInfo = new VkPresentInfoKHR
        {
            sType = Vk.VK_STRUCTURE_TYPE_PRESENT_INFO_KHR,
            waitSemaphoreCount = 1,
            pWaitSemaphores = &signalSemaphore,
            swapchainCount = 1,
            pSwapchains = &swapchain,
            pImageIndices = &imageIndex,
        };
        res = _vk.QueuePresentKHR(_queue, &presentInfo);
        if (res == Vk.VK_ERROR_OUT_OF_DATE_KHR || res == Vk.VK_SUBOPTIMAL_KHR)
            _needRecreate = true;
        else if (res != Vk.VK_SUCCESS)
            Log.Warn($"vkQueuePresentKHR 返回 {res}");

        _frameIndex = (_frameIndex + 1) % MaxFramesInFlight;
    }

    private static void FillClearValue(ref VkClearValue value, Color color)
    {
        value = default;
        value.color.float32[0] = color.R / 255f;
        value.color.float32[1] = color.G / 255f;
        value.color.float32[2] = color.B / 255f;
        value.color.float32[3] = color.A / 255f;
    }

    private void BeginMainPass(ulong cmd, uint imageIndex, bool clear, Color clearColor)
    {
        VkClearValue clearValue = default;
        FillClearValue(ref clearValue, clearColor);
        VkClearValue* pClear = null;
        if (clear)
            pClear = &clearValue;

        if (_logicalMainTarget != null)
        {
            // 预旋转：主画面画到逻辑尺寸离屏目标（_targetRenderPass CLEAR / _targetLoadRenderPass LOAD，帧末统一合成）。
            var logicalBegin = new VkRenderPassBeginInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_RENDER_PASS_BEGIN_INFO,
                pNext = IntPtr.Zero,
                renderPass = clear ? _targetRenderPass : _targetLoadRenderPass,
                framebuffer = _logicalMainTarget.Framebuffer,
                renderArea = new VkRect2D { x = 0, y = 0, width = (uint)_width, height = (uint)_height },
                clearValueCount = clear ? 1u : 0u,
                pClearValues = pClear,
            };
            _vk.CmdBeginRenderPass(cmd, &logicalBegin, 1 /* VK_SUBPASS_CONTENTS_INLINE */);
            SetPassViewport(cmd, (uint)_width, (uint)_height);
            BindGeometry(cmd);
            return;
        }

        var renderPassBegin = new VkRenderPassBeginInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_RENDER_PASS_BEGIN_INFO,
            pNext = IntPtr.Zero,
            renderPass = clear ? _renderPass : _mainLoadRenderPass,
            framebuffer = _framebuffers[imageIndex],
            renderArea = new VkRect2D { x = 0, y = 0, width = _extent.width, height = _extent.height },
            clearValueCount = clear ? 1u : 0u,
            pClearValues = pClear,
        };
        _vk.CmdBeginRenderPass(cmd, &renderPassBegin, 1 /* VK_SUBPASS_CONTENTS_INLINE */);
        SetPassViewport(cmd, _extent.width, _extent.height);
        BindGeometry(cmd);
    }

    private void BeginTargetPass(ulong cmd, VkRenderTarget target)
    {
        VkClearValue clearValue = default;
        FillClearValue(ref clearValue, target.ClearColor);
        uint w = (uint)target.Width;
        uint h = (uint)target.Height;
        var renderPassBegin = new VkRenderPassBeginInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_RENDER_PASS_BEGIN_INFO,
            pNext = IntPtr.Zero,
            renderPass = _targetRenderPass,
            framebuffer = target.Framebuffer,
            renderArea = new VkRect2D { x = 0, y = 0, width = w, height = h },
            clearValueCount = 1,
            pClearValues = &clearValue,
        };
        _vk.CmdBeginRenderPass(cmd, &renderPassBegin, 1);
        SetPassViewport(cmd, w, h);
        BindGeometry(cmd);
    }

    private void SetPassViewport(ulong cmd, uint width, uint height)
    {
        var viewport = new VkViewport
        {
            x = 0f,
            y = 0f,
            width = width,
            height = height,
            minDepth = 0f,
            maxDepth = 1f,
        };
        _vk.CmdSetViewport(cmd, 0, 1, &viewport);
        var scissor = new VkRect2D { x = 0, y = 0, width = width, height = height };
        _vk.CmdSetScissor(cmd, 0, 1, &scissor);

        float* push = stackalloc float[2];
        push[0] = width;
        push[1] = height;
        _vk.CmdPushConstants(cmd, _pipelineLayout, Vk.VK_SHADER_STAGE_VERTEX_BIT, 0, 8, push);
    }

    private void BindGeometry(ulong cmd)
    {
        ulong vertexBuffer = _vertexBuffer;
        ulong vertexOffset = 0;
        _vk.CmdBindVertexBuffers(cmd, 0, 1, &vertexBuffer, &vertexOffset);
        _vk.CmdBindIndexBuffer(cmd, _indexBuffer, 0, 0 /* VK_INDEX_TYPE_UINT16 */);
    }

    private void FinishTargetPass(ulong cmd, VkRenderTarget target)
    {
        _vk.CmdEndRenderPass(cmd);
        // RenderPass finalLayout 已转到 SHADER_READ_ONLY_OPTIMAL；补一次内存可见性屏障，供后续主通道采样。
        BarrierImageColorWriteToShaderRead(cmd, target.Image);
    }

    private void BarrierImageColorWriteToShaderRead(ulong cmd, ulong image)
    {
        var barrier = new VkImageMemoryBarrier
        {
            sType = Vk.VK_STRUCTURE_TYPE_IMAGE_MEMORY_BARRIER,
            pNext = IntPtr.Zero,
            srcAccessMask = Vk.VK_ACCESS_COLOR_ATTACHMENT_WRITE_BIT,
            dstAccessMask = Vk.VK_ACCESS_SHADER_READ_BIT,
            oldLayout = Vk.VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL,
            newLayout = Vk.VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL,
            srcQueueFamilyIndex = Vk.VK_QUEUE_FAMILY_IGNORED,
            dstQueueFamilyIndex = Vk.VK_QUEUE_FAMILY_IGNORED,
            image = image,
            subresourceRange = new VkImageSubresourceRange
            {
                aspectMask = Vk.VK_IMAGE_ASPECT_COLOR_BIT,
                baseMipLevel = 0,
                levelCount = 1,
                baseArrayLayer = 0,
                layerCount = 1,
            },
        };
        _vk.CmdPipelineBarrier(
            cmd,
            Vk.VK_PIPELINE_STAGE_COLOR_ATTACHMENT_OUTPUT_BIT,
            Vk.VK_PIPELINE_STAGE_FRAGMENT_SHADER_BIT,
            0, 0, IntPtr.Zero, 0, IntPtr.Zero, 1, &barrier);
    }

    // ================================================================ 工具

    private bool HasDeviceExtension(ulong physicalDevice, string name)
    {
        uint count = 0;
        if (_vk.EnumerateDeviceExtensionProperties(physicalDevice, null, &count, null) != Vk.VK_SUCCESS || count == 0)
            return false;
        var props = new VkExtensionProperties[count];
        fixed (VkExtensionProperties* pProps = props)
            if (_vk.EnumerateDeviceExtensionProperties(physicalDevice, null, &count, pProps) != Vk.VK_SUCCESS)
                return false;
        for (int i = 0; i < count; i++)
        {
            var ext = ReadExtensionName(props[i]);
            if (ext == name)
                return true;
        }
        return false;
    }

    private static string ReadExtensionName(VkExtensionProperties props)
    {
        byte* p = props.extensionName;
        int len = 0;
        while (len < 256 && p[len] != 0)
            len++;
        return Marshal.PtrToStringUTF8((IntPtr)p, len) ?? string.Empty;
    }

    private List<string> EnumerateInstanceExtensions()
    {
        var result = new List<string>();
        uint count = 0;
        if (_vk.EnumerateInstanceExtensionProperties(null, &count, null) != Vk.VK_SUCCESS || count == 0)
            return result;
        var props = new VkExtensionProperties[count];
        fixed (VkExtensionProperties* pProps = props)
            if (_vk.EnumerateInstanceExtensionProperties(null, &count, pProps) != Vk.VK_SUCCESS)
                return result;
        for (int i = 0; i < count; i++)
            result.Add(ReadExtensionName(props[i]));
        return result;
    }

    private static uint MakeVersion(uint major, uint minor, uint patch) => (major << 22) | (minor << 12) | patch;

    private static void Check(int result, string what)
    {
        if (result != Vk.VK_SUCCESS)
            throw new InvalidOperationException($"{what} 失败 (VkResult = {result})");
    }

    // ================================================================ 释放

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        try
        {
            if (_device != 0 && _vk.DeviceWaitIdle != null)
                _vk.DeviceWaitIdle(_device);

            DestroyDynamicBuffer(ref _vertexBuffer, ref _vertexMemory, ref _vertexMapped);
            DestroyDynamicBuffer(ref _indexBuffer, ref _indexMemory, ref _indexMapped);

            if (_device != 0)
            {
                DestroySwapchainResources();
                DestroyEffectResources();
                for (int i = 0; i < MaxFramesInFlight; i++)
                {
                    if (_imageAvailableSemaphores[i] != 0)
                        _vk.DestroySemaphore(_device, _imageAvailableSemaphores[i], IntPtr.Zero);
                    if (_inFlightFences[i] != 0)
                        _vk.DestroyFence(_device, _inFlightFences[i], IntPtr.Zero);
                }
                if (_commandPool != 0)
                    _vk.DestroyCommandPool(_device, _commandPool, IntPtr.Zero);
                if (_descriptorPool != 0)
                    _vk.DestroyDescriptorPool(_device, _descriptorPool, IntPtr.Zero);
                foreach (ulong pipeline in _targetPipelines.Values)
                    _vk.DestroyPipeline(_device, pipeline, IntPtr.Zero);
                _targetPipelines.Clear();
                if (_targetLoadRenderPass != 0)
                {
                    _vk.DestroyRenderPass(_device, _targetLoadRenderPass, IntPtr.Zero);
                    _targetLoadRenderPass = 0;
                }
                if (_targetRenderPass != 0)
                {
                    _vk.DestroyRenderPass(_device, _targetRenderPass, IntPtr.Zero);
                    _targetRenderPass = 0;
                }
                if (_pipelineLayout != 0)
                    _vk.DestroyPipelineLayout(_device, _pipelineLayout, IntPtr.Zero);
                if (_descriptorSetLayout != 0)
                    _vk.DestroyDescriptorSetLayout(_device, _descriptorSetLayout, IntPtr.Zero);
                _vk.DestroyDevice(_device, IntPtr.Zero);
            }
            if (_surface != 0 && _vk.DestroySurfaceKHR != null)
                _vk.DestroySurfaceKHR(_instance, _surface, IntPtr.Zero);
            if (_instance != 0 && _vk.DestroyInstance != null)
                _vk.DestroyInstance(_instance, IntPtr.Zero);
            if (_libHandle != IntPtr.Zero)
                NativeLibrary.Free(_libHandle);
        }
        catch (Exception ex)
        {
            Log.Warn($"Vulkan 释放资源时出现异常: {ex.Message}");
        }
    }

    /// <summary>Vulkan 纹理/渲染目标对象：保存 GPU 资源句柄、线性/点采样两套 Sampler + DescriptorSet。</summary>
    internal class VkTexture : ITextureResource
    {
        private readonly VulkanContext? _context;

        public int Width { get; }
        public int Height { get; }
        public ulong Image { get; }
        public ulong Memory { get; }
        public ulong View { get; }
        public ulong SamplerLinear { get; }
        public ulong SamplerPoint { get; }
        public ulong DescriptorSetLinear { get; }
        public ulong DescriptorSetPoint { get; }
        /// <summary>离屏渲染目标的 Framebuffer；普通纹理为 0。</summary>
        public ulong Framebuffer { get; }

        public VkTexture(
            VulkanContext context,
            int width,
            int height,
            ulong image,
            ulong memory,
            ulong view,
            ulong samplerLinear,
            ulong samplerPoint,
            ulong descriptorSetLinear,
            ulong descriptorSetPoint,
            ulong framebuffer = 0)
        {
            _context = context;
            Width = width;
            Height = height;
            Image = image;
            Memory = memory;
            View = view;
            SamplerLinear = samplerLinear;
            SamplerPoint = samplerPoint;
            DescriptorSetLinear = descriptorSetLinear;
            DescriptorSetPoint = descriptorSetPoint;
            Framebuffer = framebuffer;
        }

        public void Dispose()
        {
            _context?.DestroyTexture(this);
        }
    }

    /// <summary>Vulkan 离屏渲染目标：COLOR_ATTACHMENT|SAMPLED 图像 + 专用 Framebuffer，可被 SpriteBatch 采样。</summary>
    internal sealed class VkRenderTarget : VkTexture, IRenderTargetResource
    {
        public Color ClearColor { get; set; } = Color.Transparent;

        public VkRenderTarget(
            VulkanContext context,
            int width,
            int height,
            ulong image,
            ulong memory,
            ulong view,
            ulong samplerLinear,
            ulong samplerPoint,
            ulong descriptorSetLinear,
            ulong descriptorSetPoint,
            ulong framebuffer)
            : base(context, width, height, image, memory, view, samplerLinear, samplerPoint, descriptorSetLinear, descriptorSetPoint, framebuffer)
        {
        }
    }
}
