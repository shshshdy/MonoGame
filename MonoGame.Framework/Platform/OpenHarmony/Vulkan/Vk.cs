using System.Collections.Generic;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace OpenHarmony.VulkanGame.Vulkan;

/// <summary>
/// Vulkan 常量 / 枚举值（C ABI 数值，取自 Khronos vulkan_core.h 与 OpenHarmony vulkan_ohos.h）。
/// </summary>
internal static class Vk
{
    // ---------------------------------------------------------------- VkResult
    public const int VK_SUCCESS = 0;
    public const int VK_NOT_READY = 1;
    public const int VK_TIMEOUT = 2;
    public const int VK_SUBOPTIMAL_KHR = 1000001003;
    public const int VK_ERROR_OUT_OF_DATE_KHR = -1000001004;
    public const int VK_ERROR_SURFACE_LOST_KHR = -1000000000;
    public const int VK_ERROR_DEVICE_LOST = -4;
    public const int VK_ERROR_EXTENSION_NOT_PRESENT = -7;

    // ---------------------------------------------------------------- VkStructureType
    public const uint VK_STRUCTURE_TYPE_APPLICATION_INFO = 0;
    public const uint VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO = 1;
    public const uint VK_STRUCTURE_TYPE_DEVICE_QUEUE_CREATE_INFO = 2;
    public const uint VK_STRUCTURE_TYPE_DEVICE_CREATE_INFO = 3;
    public const uint VK_STRUCTURE_TYPE_SUBMIT_INFO = 4;
    public const uint VK_STRUCTURE_TYPE_MEMORY_ALLOCATE_INFO = 5;
    public const uint VK_STRUCTURE_TYPE_FENCE_CREATE_INFO = 8;
    public const uint VK_STRUCTURE_TYPE_SEMAPHORE_CREATE_INFO = 9;
    public const uint VK_STRUCTURE_TYPE_BUFFER_CREATE_INFO = 12;
    public const uint VK_STRUCTURE_TYPE_IMAGE_CREATE_INFO = 14;
    public const uint VK_STRUCTURE_TYPE_IMAGE_VIEW_CREATE_INFO = 15;
    public const uint VK_STRUCTURE_TYPE_SHADER_MODULE_CREATE_INFO = 16;
    public const uint VK_STRUCTURE_TYPE_PIPELINE_SHADER_STAGE_CREATE_INFO = 18;
    public const uint VK_STRUCTURE_TYPE_PIPELINE_VERTEX_INPUT_STATE_CREATE_INFO = 19;
    public const uint VK_STRUCTURE_TYPE_PIPELINE_INPUT_ASSEMBLY_STATE_CREATE_INFO = 20;
    public const uint VK_STRUCTURE_TYPE_PIPELINE_VIEWPORT_STATE_CREATE_INFO = 22;
    public const uint VK_STRUCTURE_TYPE_PIPELINE_RASTERIZATION_STATE_CREATE_INFO = 23;
    public const uint VK_STRUCTURE_TYPE_PIPELINE_MULTISAMPLE_STATE_CREATE_INFO = 24;
    public const uint VK_STRUCTURE_TYPE_PIPELINE_COLOR_BLEND_STATE_CREATE_INFO = 26;
    public const uint VK_STRUCTURE_TYPE_PIPELINE_DYNAMIC_STATE_CREATE_INFO = 27;
    public const uint VK_STRUCTURE_TYPE_GRAPHICS_PIPELINE_CREATE_INFO = 28;
    public const uint VK_STRUCTURE_TYPE_PIPELINE_LAYOUT_CREATE_INFO = 30;
    public const uint VK_STRUCTURE_TYPE_SAMPLER_CREATE_INFO = 31;
    public const uint VK_STRUCTURE_TYPE_DESCRIPTOR_SET_LAYOUT_CREATE_INFO = 32;
    public const uint VK_STRUCTURE_TYPE_DESCRIPTOR_POOL_CREATE_INFO = 33;
    public const uint VK_STRUCTURE_TYPE_DESCRIPTOR_SET_ALLOCATE_INFO = 34;
    public const uint VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET = 35;
    public const uint VK_STRUCTURE_TYPE_FRAMEBUFFER_CREATE_INFO = 37;
    public const uint VK_STRUCTURE_TYPE_RENDER_PASS_CREATE_INFO = 38;
    public const uint VK_STRUCTURE_TYPE_COMMAND_POOL_CREATE_INFO = 39;
    public const uint VK_STRUCTURE_TYPE_COMMAND_BUFFER_ALLOCATE_INFO = 40;
    public const uint VK_STRUCTURE_TYPE_COMMAND_BUFFER_BEGIN_INFO = 42;
    public const uint VK_STRUCTURE_TYPE_RENDER_PASS_BEGIN_INFO = 43;
    public const uint VK_STRUCTURE_TYPE_IMAGE_MEMORY_BARRIER = 45;
    public const uint VK_STRUCTURE_TYPE_SWAPCHAIN_CREATE_INFO_KHR = 1000001000;
    public const uint VK_STRUCTURE_TYPE_PRESENT_INFO_KHR = 1000001001;
    /// <summary>VK_OHOS_surface：VkSurfaceCreateInfoOHOS.sType。</summary>
    public const uint VK_STRUCTURE_TYPE_SURFACE_CREATE_INFO_OHOS = 1000685000;

    // ---------------------------------------------------------------- 扩展名
    public const string VK_KHR_SURFACE_EXTENSION_NAME = "VK_KHR_surface";
    public const string VK_OHOS_SURFACE_EXTENSION_NAME = "VK_OHOS_surface";
    public const string VK_KHR_SWAPCHAIN_EXTENSION_NAME = "VK_KHR_swapchain";

    // ---------------------------------------------------------------- 标志 / 枚举
    public const uint VK_QUEUE_GRAPHICS_BIT = 0x00000001;
    public const uint VK_QUEUE_COMPUTE_BIT = 0x00000002;
    public const uint VK_QUEUE_TRANSFER_BIT = 0x00000004;

    public const uint VK_SUBPASS_EXTERNAL = 0xFFFFFFFF;

    // VkFormat
    public const uint VK_FORMAT_UNDEFINED = 0;
    public const uint VK_FORMAT_R8G8B8A8_UNORM = 37;
    public const uint VK_FORMAT_R8G8B8A8_SRGB = 43;
    public const uint VK_FORMAT_B8G8R8A8_UNORM = 44;
    public const uint VK_FORMAT_B8G8R8A8_SRGB = 50;
    public const uint VK_FORMAT_R32G32_SFLOAT = 103;
    public const uint VK_FORMAT_R32G32B32A32_SFLOAT = 109;

    // VkPresentModeKHR
    public const uint VK_PRESENT_MODE_IMMEDIATE_KHR = 0;
    public const uint VK_PRESENT_MODE_MAILBOX_KHR = 1;
    public const uint VK_PRESENT_MODE_FIFO_KHR = 2;

    // VkImageUsageFlagBits
    public const uint VK_IMAGE_USAGE_TRANSFER_SRC_BIT = 0x1;
    public const uint VK_IMAGE_USAGE_TRANSFER_DST_BIT = 0x2;
    public const uint VK_IMAGE_USAGE_SAMPLED_BIT = 0x4;
    public const uint VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT = 0x10;

    // VkBufferUsageFlagBits
    public const uint VK_BUFFER_USAGE_TRANSFER_SRC_BIT = 0x1;
    public const uint VK_BUFFER_USAGE_TRANSFER_DST_BIT = 0x2;
    public const uint VK_BUFFER_USAGE_VERTEX_BUFFER_BIT = 0x80;
    public const uint VK_BUFFER_USAGE_INDEX_BUFFER_BIT = 0x40;

    // VkSharingMode
    public const uint VK_SHARING_MODE_EXCLUSIVE = 0;
    public const uint VK_SHARING_MODE_CONCURRENT = 1;

    // VkImageTiling / VkImageType / VkImageViewType
    public const uint VK_IMAGE_TILING_OPTIMAL = 0;
    public const uint VK_IMAGE_TILING_LINEAR = 1;
    public const uint VK_IMAGE_TYPE_2D = 1;
    public const uint VK_IMAGE_VIEW_TYPE_2D = 1;

    // VkImageAspectFlagBits
    public const uint VK_IMAGE_ASPECT_COLOR_BIT = 0x1;

    // VkImageLayout
    public const uint VK_IMAGE_LAYOUT_UNDEFINED = 0;
    public const uint VK_IMAGE_LAYOUT_GENERAL = 1;
    public const uint VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL = 2;
    public const uint VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL = 5;
    public const uint VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL = 6;
    public const uint VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL = 7;
    public const uint VK_IMAGE_LAYOUT_PRESENT_SRC_KHR = 1000001002;

    // VkAttachmentLoadOp / VkAttachmentStoreOp
    public const uint VK_ATTACHMENT_LOAD_OP_LOAD = 0;
    public const uint VK_ATTACHMENT_LOAD_OP_CLEAR = 1;
    public const uint VK_ATTACHMENT_LOAD_OP_DONT_CARE = 2;
    public const uint VK_ATTACHMENT_STORE_OP_STORE = 0;
    public const uint VK_ATTACHMENT_STORE_OP_DONT_CARE = 1;

    // VkSampleCountFlagBits
    public const uint VK_SAMPLE_COUNT_1_BIT = 1;

    // VkCompositeAlphaFlagBitsKHR / VkSurfaceTransformFlagBitsKHR
    public const uint VK_COMPOSITE_ALPHA_OPAQUE_BIT_KHR = 0x1;
    public const uint VK_COMPOSITE_ALPHA_PRE_MULTIPLIED_BIT_KHR = 0x2;
    public const uint VK_COMPOSITE_ALPHA_POST_MULTIPLIED_BIT_KHR = 0x4;
    public const uint VK_COMPOSITE_ALPHA_INHERIT_BIT_KHR = 0x8;
    public const uint VK_SURFACE_TRANSFORM_IDENTITY_BIT_KHR = 0x1;
    public const uint VK_SURFACE_TRANSFORM_ROTATE_90_BIT_KHR = 0x2;
    public const uint VK_SURFACE_TRANSFORM_ROTATE_180_BIT_KHR = 0x4;
    public const uint VK_SURFACE_TRANSFORM_ROTATE_270_BIT_KHR = 0x8;

    // VkPipelineBindPoint
    public const uint VK_PIPELINE_BIND_POINT_GRAPHICS = 0;

    // VkShaderStageFlagBits
    public const uint VK_SHADER_STAGE_VERTEX_BIT = 0x1;
    public const uint VK_SHADER_STAGE_FRAGMENT_BIT = 0x10;

    // VkPipelineStageFlagBits
    public const uint VK_PIPELINE_STAGE_TOP_OF_PIPE_BIT = 0x1;
    public const uint VK_PIPELINE_STAGE_COLOR_ATTACHMENT_OUTPUT_BIT = 0x400;
    public const uint VK_PIPELINE_STAGE_FRAGMENT_SHADER_BIT = 0x80;
    public const uint VK_PIPELINE_STAGE_TRANSFER_BIT = 0x1000;
    public const uint VK_PIPELINE_STAGE_BOTTOM_OF_PIPE_BIT = 0x2000;

    // VkAccessFlagBits
    public const uint VK_ACCESS_SHADER_READ_BIT = 0x20;
    public const uint VK_ACCESS_COLOR_ATTACHMENT_WRITE_BIT = 0x400;
    public const uint VK_ACCESS_TRANSFER_WRITE_BIT = 0x1000;

    // VkPrimitiveTopology
    public const uint VK_PRIMITIVE_TOPOLOGY_TRIANGLE_LIST = 3;

    // VkPolygonMode / VkCullModeFlagBits / VkFrontFace
    public const uint VK_POLYGON_MODE_FILL = 0;
    public const uint VK_CULL_MODE_NONE = 0;
    public const uint VK_FRONT_FACE_COUNTER_CLOCKWISE = 0;

    // VkBlendFactor / VkBlendOp / VkLogicOp / VkColorComponentFlagBits
    public const uint VK_BLEND_FACTOR_ZERO = 0;
    public const uint VK_BLEND_FACTOR_ONE = 1;
    public const uint VK_BLEND_FACTOR_SRC_COLOR = 2;
    public const uint VK_BLEND_FACTOR_ONE_MINUS_SRC_COLOR = 3;
    public const uint VK_BLEND_FACTOR_DST_COLOR = 4;
    public const uint VK_BLEND_FACTOR_ONE_MINUS_DST_COLOR = 5;
    public const uint VK_BLEND_FACTOR_SRC_ALPHA = 6;
    public const uint VK_BLEND_FACTOR_ONE_MINUS_SRC_ALPHA = 7;
    public const uint VK_BLEND_FACTOR_DST_ALPHA = 8;
    public const uint VK_BLEND_FACTOR_ONE_MINUS_DST_ALPHA = 9;
    public const uint VK_BLEND_OP_ADD = 0;
    public const uint VK_LOGIC_OP_COPY = 3;
    public const uint VK_COLOR_COMPONENT_R_BIT = 0x1;
    public const uint VK_COLOR_COMPONENT_G_BIT = 0x2;
    public const uint VK_COLOR_COMPONENT_B_BIT = 0x4;
    public const uint VK_COLOR_COMPONENT_A_BIT = 0x8;
    public const uint VK_COLOR_COMPONENT_RGBA_BITS = 0xF;

    // VkVertexInputRate
    public const uint VK_VERTEX_INPUT_RATE_VERTEX = 0;

    // VkFilter / VkSamplerMipmapMode / VkSamplerAddressMode / VkBorderColor
    public const uint VK_FILTER_NEAREST = 0;
    public const uint VK_FILTER_LINEAR = 1;
    public const uint VK_SAMPLER_MIPMAP_MODE_NEAREST = 0;
    public const uint VK_SAMPLER_ADDRESS_MODE_REPEAT = 0;
    public const uint VK_SAMPLER_ADDRESS_MODE_CLAMP_TO_EDGE = 2;
    public const uint VK_BORDER_COLOR_FLOAT_OPAQUE_BLACK = 2;
    public const uint VK_COMPARE_OP_ALWAYS = 7;

    // VkDescriptorType / VkDescriptorPoolCreateFlagBits
    public const uint VK_DESCRIPTOR_TYPE_SAMPLER = 0;
    public const uint VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER = 1;
    public const uint VK_DESCRIPTOR_TYPE_SAMPLED_IMAGE = 2;
    public const uint VK_DESCRIPTOR_TYPE_UNIFORM_BUFFER_DYNAMIC = 8;
    public const uint VK_DESCRIPTOR_POOL_CREATE_FREE_DESCRIPTOR_SET_BIT = 0x1;
    public const uint VK_BUFFER_USAGE_UNIFORM_BUFFER_BIT = 0x10;
    public const uint VK_BLEND_OP_SUBTRACT = 1;
    public const uint VK_BLEND_OP_REVERSE_SUBTRACT = 2;
    public const uint VK_BLEND_OP_MIN = 3;
    public const uint VK_BLEND_OP_MAX = 4;
    public const uint VK_BLEND_FACTOR_CONSTANT_COLOR = 10;
    public const uint VK_BLEND_FACTOR_ONE_MINUS_CONSTANT_COLOR = 11;
    public const uint VK_BLEND_FACTOR_CONSTANT_ALPHA = 12;
    public const uint VK_BLEND_FACTOR_ONE_MINUS_CONSTANT_ALPHA = 13;
    public const uint VK_BLEND_FACTOR_SRC_ALPHA_SATURATE = 14;
    public const uint VK_CULL_MODE_FRONT_BIT = 0x1;
    public const uint VK_CULL_MODE_BACK_BIT = 0x2;
    public const uint VK_FRONT_FACE_CLOCKWISE = 1;
    public const uint VK_POLYGON_MODE_LINE = 1;
    public const uint VK_SAMPLER_ADDRESS_MODE_MIRRORED_REPEAT = 1;
    public const uint VK_SAMPLER_ADDRESS_MODE_CLAMP_TO_BORDER = 3;
    public const uint VK_SAMPLER_MIPMAP_MODE_LINEAR = 1;
    public const uint VK_BORDER_COLOR_FLOAT_TRANSPARENT_BLACK = 0;
    public const uint VK_BORDER_COLOR_FLOAT_OPAQUE_WHITE = 4;
    public const uint VK_DYNAMIC_STATE_BLEND_CONSTANTS = 4;
    public const uint VK_INDEX_TYPE_UINT32 = 1;
    public const uint VK_VERTEX_INPUT_RATE_INSTANCE = 1;

    // VkCommandPoolCreateFlagBits / VkCommandBufferUsageFlags / VkCommandBufferLevel
    public const uint VK_COMMAND_POOL_CREATE_RESET_COMMAND_BUFFER_BIT = 0x2;
    public const uint VK_COMMAND_BUFFER_LEVEL_PRIMARY = 0;
    public const uint VK_COMMAND_BUFFER_USAGE_ONE_TIME_SUBMIT_BIT = 0x1;

    // VkDynamicState
    public const uint VK_DYNAMIC_STATE_VIEWPORT = 0;
    public const uint VK_DYNAMIC_STATE_SCISSOR = 1;

    // VkFenceCreateFlagBits
    public const uint VK_FENCE_CREATE_SIGNALED_BIT = 0x1;

    // VkMemoryPropertyFlagBits / VkMemoryHeapFlagBits
    public const uint VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT = 0x1;
    public const uint VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT = 0x2;
    public const uint VK_MEMORY_PROPERTY_HOST_COHERENT_BIT = 0x4;
    public const uint VK_MEMORY_PROPERTY_HOST_CACHED_BIT = 0x8;

    public const uint VK_WHOLE_SIZE = 0xFFFFFFFF;
    public const uint VK_QUEUE_FAMILY_IGNORED = 0xFFFFFFFF;
    public const uint VK_TRUE = 1;
    public const uint VK_FALSE = 0;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkApplicationInfo
{
    public uint sType;
    public IntPtr pNext;
    public IntPtr pApplicationName;
    public uint applicationVersion;
    public IntPtr pEngineName;
    public uint engineVersion;
    public uint apiVersion;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkInstanceCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public VkApplicationInfo* pApplicationInfo;
    public uint enabledLayerCount;
    public IntPtr ppEnabledLayerNames;
    public uint enabledExtensionCount;
    public IntPtr ppEnabledExtensionNames;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkExtensionProperties
{
    public fixed byte extensionName[256];
    public uint specVersion;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkExtent2D
{
    public uint width;
    public uint height;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkExtent3D
{
    public uint width;
    public uint height;
    public uint depth;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkOffset3D
{
    public int x;
    public int y;
    public int z;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkRect2D
{
    public int x;
    public int y;
    public uint width;
    public uint height;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkSurfaceCapabilitiesKHR
{
    public uint minImageCount;
    public uint maxImageCount;
    public VkExtent2D currentExtent;
    public VkExtent2D minImageExtent;
    public VkExtent2D maxImageExtent;
    public uint maxImageArrayLayers;
    public uint supportedTransforms;
    public uint currentTransform;
    public uint supportedCompositeAlpha;
    public uint supportedUsageFlags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkSurfaceFormatKHR
{
    public uint format;
    public uint colorSpace;
}

/// <summary>VK_OHOS_surface：把 OHNativeWindow 包装为 VkSurfaceKHR。</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkSurfaceCreateInfoOHOS
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public IntPtr window; // OHNativeWindow*
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkQueueFamilyProperties
{
    public uint queueFlags;
    public uint queueCount;
    public uint timestampValidBits;
    public uint minImageTransferGranularityWidth;
    public uint minImageTransferGranularityHeight;
    public uint minImageTransferGranularityDepth;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPhysicalDeviceProperties
{
    public uint apiVersion;
    public uint driverVersion;
    public uint vendorID;
    public uint deviceID;
    public uint deviceType;
    public fixed byte deviceName[256];
    public fixed byte pipelineCacheUUID[16];
    // 之后是 VkPhysicalDeviceLimits + VkPhysicalDeviceSparseProperties，占位足够长即可（调用方只读取上面的字段）。
    public fixed byte remainder[1024];
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkDeviceQueueCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint queueFamilyIndex;
    public uint queueCount;
    public float* pQueuePriorities;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkDeviceCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint queueCreateInfoCount;
    public VkDeviceQueueCreateInfo* pQueueCreateInfos;
    public uint enabledLayerCount;
    public IntPtr ppEnabledLayerNames;
    public uint enabledExtensionCount;
    public IntPtr ppEnabledExtensionNames;
    public IntPtr pEnabledFeatures;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkSwapchainCreateInfoKHR
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public ulong surface;
    public uint minImageCount;
    public uint imageFormat;
    public uint imageColorSpace;
    public VkExtent2D imageExtent;
    public uint imageArrayLayers;
    public uint imageUsage;
    public uint imageSharingMode;
    public uint queueFamilyIndexCount;
    public uint* pQueueFamilyIndices;
    public uint preTransform;
    public uint compositeAlpha;
    public uint presentMode;
    public uint clipped;
    public ulong oldSwapchain;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkComponentMapping
{
    public uint r;
    public uint g;
    public uint b;
    public uint a;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkImageSubresourceRange
{
    public uint aspectMask;
    public uint baseMipLevel;
    public uint levelCount;
    public uint baseArrayLayer;
    public uint layerCount;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkImageSubresourceLayers
{
    public uint aspectMask;
    public uint mipLevel;
    public uint baseArrayLayer;
    public uint layerCount;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkImageViewCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public ulong image;
    public uint viewType;
    public uint format;
    public VkComponentMapping components;
    public VkImageSubresourceRange subresourceRange;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkAttachmentDescription
{
    public uint flags;
    public uint format;
    public uint samples;
    public uint loadOp;
    public uint storeOp;
    public uint stencilLoadOp;
    public uint stencilStoreOp;
    public uint initialLayout;
    public uint finalLayout;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkAttachmentReference
{
    public uint attachment;
    public uint layout;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkSubpassDescription
{
    public uint flags;
    public uint pipelineBindPoint;
    public uint inputAttachmentCount;
    public VkAttachmentReference* pInputAttachments;
    public uint colorAttachmentCount;
    public VkAttachmentReference* pColorAttachments;
    public VkAttachmentReference* pResolveAttachments;
    public VkAttachmentReference* pDepthStencilAttachment;
    public uint preserveAttachmentCount;
    public uint* pPreserveAttachments;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkSubpassDependency
{
    public uint srcSubpass;
    public uint dstSubpass;
    public uint srcStageMask;
    public uint dstStageMask;
    public uint srcAccessMask;
    public uint dstAccessMask;
    public uint dependencyFlags;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkRenderPassCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint attachmentCount;
    public VkAttachmentDescription* pAttachments;
    public uint subpassCount;
    public VkSubpassDescription* pSubpasses;
    public uint dependencyCount;
    public VkSubpassDependency* pDependencies;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkFramebufferCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public ulong renderPass;
    public uint attachmentCount;
    public ulong* pAttachments;
    public uint width;
    public uint height;
    public uint layers;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkShaderModuleCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public nuint codeSize;
    public uint* pCode;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineShaderStageCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint stage;
    public ulong module;
    public IntPtr pName;
    public IntPtr pSpecializationInfo;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkVertexInputBindingDescription
{
    public uint binding;
    public uint stride;
    public uint inputRate;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkVertexInputAttributeDescription
{
    public uint location;
    public uint binding;
    public uint format;
    public uint offset;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineVertexInputStateCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint vertexBindingDescriptionCount;
    public VkVertexInputBindingDescription* pVertexBindingDescriptions;
    public uint vertexAttributeDescriptionCount;
    public VkVertexInputAttributeDescription* pVertexAttributeDescriptions;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineInputAssemblyStateCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint topology;
    public uint primitiveRestartEnable;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineViewportStateCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint viewportCount;
    public IntPtr pViewports;
    public uint scissorCount;
    public IntPtr pScissors;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkPipelineRasterizationStateCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint depthClampEnable;
    public uint rasterizerDiscardEnable;
    public uint polygonMode;
    public uint cullMode;
    public uint frontFace;
    public uint depthBiasEnable;
    public float depthBiasConstantFactor;
    public float depthBiasClamp;
    public float depthBiasSlopeFactor;
    public float lineWidth;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineMultisampleStateCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint rasterizationSamples;
    public uint sampleShadingEnable;
    public float minSampleShading;
    public uint* pSampleMask;
    public uint alphaToCoverageEnable;
    public uint alphaToOneEnable;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkPipelineColorBlendAttachmentState
{
    public uint blendEnable;
    public uint srcColorBlendFactor;
    public uint dstColorBlendFactor;
    public uint colorBlendOp;
    public uint srcAlphaBlendFactor;
    public uint dstAlphaBlendFactor;
    public uint alphaBlendOp;
    public uint colorWriteMask;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineColorBlendStateCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint logicOpEnable;
    public uint logicOp;
    public uint attachmentCount;
    public VkPipelineColorBlendAttachmentState* pAttachments;
    public fixed float blendConstants[4];
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineDynamicStateCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint dynamicStateCount;
    public uint* pDynamicStates;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkGraphicsPipelineCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint stageCount;
    public VkPipelineShaderStageCreateInfo* pStages;
    public VkPipelineVertexInputStateCreateInfo* pVertexInputState;
    public VkPipelineInputAssemblyStateCreateInfo* pInputAssemblyState;
    public IntPtr pTessellationState;
    public VkPipelineViewportStateCreateInfo* pViewportState;
    public VkPipelineRasterizationStateCreateInfo* pRasterizationState;
    public VkPipelineMultisampleStateCreateInfo* pMultisampleState;
    public IntPtr pDepthStencilState;
    public VkPipelineColorBlendStateCreateInfo* pColorBlendState;
    public VkPipelineDynamicStateCreateInfo* pDynamicState;
    public ulong layout;
    public ulong renderPass;
    public uint subpass;
    public ulong basePipelineHandle;
    public int basePipelineIndex;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineLayoutCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint setLayoutCount;
    public ulong* pSetLayouts;
    public uint pushConstantRangeCount;
    public VkPushConstantRange* pPushConstantRanges;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkPushConstantRange
{
    public uint stageFlags;
    public uint offset;
    public uint size;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkDescriptorSetLayoutBinding
{
    public uint binding;
    public uint descriptorType;
    public uint descriptorCount;
    public uint stageFlags;
    public IntPtr pImmutableSamplers;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkDescriptorSetLayoutCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint bindingCount;
    public VkDescriptorSetLayoutBinding* pBindings;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkDescriptorPoolSize
{
    public uint type;
    public uint descriptorCount;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkDescriptorPoolCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint maxSets;
    public uint poolSizeCount;
    public VkDescriptorPoolSize* pPoolSizes;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkDescriptorSetAllocateInfo
{
    public uint sType;
    public IntPtr pNext;
    public ulong descriptorPool;
    public uint descriptorSetCount;
    public ulong* pSetLayouts;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkDescriptorImageInfo
{
    public ulong sampler;
    public ulong imageView;
    public uint imageLayout;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkWriteDescriptorSet
{
    public uint sType;
    public IntPtr pNext;
    public ulong dstSet;
    public uint dstBinding;
    public uint dstArrayElement;
    public uint descriptorCount;
    public uint descriptorType;
    public VkDescriptorImageInfo* pImageInfo;
    public IntPtr pBufferInfo;
    public IntPtr pTexelBufferView;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkSamplerCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint magFilter;
    public uint minFilter;
    public uint mipmapMode;
    public uint addressModeU;
    public uint addressModeV;
    public uint addressModeW;
    public float mipLodBias;
    public uint anisotropyEnable;
    public float maxAnisotropy;
    public uint compareEnable;
    public uint compareOp;
    public float minLod;
    public float maxLod;
    public uint borderColor;
    public uint unnormalizedCoordinates;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkCommandPoolCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint queueFamilyIndex;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkCommandBufferAllocateInfo
{
    public uint sType;
    public IntPtr pNext;
    public ulong commandPool;
    public uint level;
    public uint commandBufferCount;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkCommandBufferBeginInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public IntPtr pInheritanceInfo;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkClearColorValue
{
    public fixed float float32[4];
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkClearValue
{
    public VkClearColorValue color;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkRenderPassBeginInfo
{
    public uint sType;
    public IntPtr pNext;
    public ulong renderPass;
    public ulong framebuffer;
    public VkRect2D renderArea;
    public uint clearValueCount;
    public VkClearValue* pClearValues;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkImageCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public uint imageType;
    public uint format;
    public VkExtent3D extent;
    public uint mipLevels;
    public uint arrayLayers;
    public uint samples;
    public uint tiling;
    public uint usage;
    public uint sharingMode;
    public uint queueFamilyIndexCount;
    public uint* pQueueFamilyIndices;
    public uint initialLayout;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkMemoryRequirements
{
    public nuint size;
    public nuint alignment;
    public uint memoryTypeBits;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkMemoryAllocateInfo
{
    public uint sType;
    public IntPtr pNext;
    public ulong allocationSize;
    public uint memoryTypeIndex;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkBufferCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
    public ulong size;
    public uint usage;
    public uint sharingMode;
    public uint queueFamilyIndexCount;
    public uint* pQueueFamilyIndices;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkImageMemoryBarrier
{
    public uint sType;
    public IntPtr pNext;
    public uint srcAccessMask;
    public uint dstAccessMask;
    public uint oldLayout;
    public uint newLayout;
    public uint srcQueueFamilyIndex;
    public uint dstQueueFamilyIndex;
    public ulong image;
    public VkImageSubresourceRange subresourceRange;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkBufferImageCopy
{
    public ulong bufferOffset;
    public uint bufferRowLength;
    public uint bufferImageHeight;
    public VkImageSubresourceLayers imageSubresource;
    public VkOffset3D imageOffset;
    public VkExtent3D imageExtent;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkSubmitInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint waitSemaphoreCount;
    public ulong* pWaitSemaphores;
    public uint* pWaitDstStageMask;
    public uint commandBufferCount;
    public ulong* pCommandBuffers;
    public uint signalSemaphoreCount;
    public ulong* pSignalSemaphores;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPresentInfoKHR
{
    public uint sType;
    public IntPtr pNext;
    public uint waitSemaphoreCount;
    public ulong* pWaitSemaphores;
    public uint swapchainCount;
    public ulong* pSwapchains;
    public uint* pImageIndices;
    public int* pResults;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkFenceCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkSemaphoreCreateInfo
{
    public uint sType;
    public IntPtr pNext;
    public uint flags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkMemoryType
{
    public uint propertyFlags;
    public uint heapIndex;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkMemoryHeap
{
    public ulong size;
    public uint flags;
}

[InlineArray(32)]
internal struct VkMemoryTypeArray
{
    private VkMemoryType _element0;
}

[InlineArray(16)]
internal struct VkMemoryHeapArray
{
    private VkMemoryHeap _element0;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkPhysicalDeviceMemoryProperties
{
    public uint memoryTypeCount;
    public VkMemoryTypeArray memoryTypes;
    public uint memoryHeapCount;
    public VkMemoryHeapArray memoryHeaps;
}
[StructLayout(LayoutKind.Sequential)]
internal struct VkDescriptorBufferInfo
{
    public ulong buffer;
    public ulong offset;
    public ulong range;
}
