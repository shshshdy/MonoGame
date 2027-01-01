using System;
using System.Runtime.InteropServices;

namespace OpenHarmony.VulkanGame.Vulkan;

[StructLayout(LayoutKind.Sequential)]
internal struct VkViewport
{
    public float x;
    public float y;
    public float width;
    public float height;
    public float minDepth;
    public float maxDepth;
}

/// <summary>
/// Vulkan 函数表：全部使用非托管函数指针（NativeAOT 友好，无反射/无运行时封送）。
/// 通过 <c>vkGetInstanceProcAddr</c> 从 <c>libvulkan.so</c> 解析。
/// </summary>
internal sealed unsafe class VkFunctions
{
    // ---- 全局（instance == null）
    public delegate* unmanaged[Cdecl]<VkInstanceCreateInfo*, IntPtr, ulong*, int> CreateInstance;
    public delegate* unmanaged[Cdecl]<byte*, uint*, VkExtensionProperties*, int> EnumerateInstanceExtensionProperties;

    // ---- Instance 级
    public delegate* unmanaged[Cdecl]<ulong, IntPtr, void> DestroyInstance;
    public delegate* unmanaged[Cdecl]<ulong, uint*, ulong*, int> EnumeratePhysicalDevices;
    public delegate* unmanaged[Cdecl]<ulong, uint*, VkQueueFamilyProperties*, void> GetPhysicalDeviceQueueFamilyProperties;
    public delegate* unmanaged[Cdecl]<ulong, VkPhysicalDeviceProperties*, void> GetPhysicalDeviceProperties;
    public delegate* unmanaged[Cdecl]<ulong, VkPhysicalDeviceMemoryProperties*, void> GetPhysicalDeviceMemoryProperties;
    public delegate* unmanaged[Cdecl]<ulong, byte*, uint*, VkExtensionProperties*, int> EnumerateDeviceExtensionProperties;
    public delegate* unmanaged[Cdecl]<ulong, uint, ulong, uint*, int> GetPhysicalDeviceSurfaceSupportKHR;
    public delegate* unmanaged[Cdecl]<ulong, ulong, VkSurfaceCapabilitiesKHR*, int> GetPhysicalDeviceSurfaceCapabilitiesKHR;
    public delegate* unmanaged[Cdecl]<ulong, ulong, uint*, VkSurfaceFormatKHR*, int> GetPhysicalDeviceSurfaceFormatsKHR;
    public delegate* unmanaged[Cdecl]<ulong, ulong, uint*, uint*, int> GetPhysicalDeviceSurfacePresentModesKHR;
    public delegate* unmanaged[Cdecl]<ulong, VkDeviceCreateInfo*, IntPtr, ulong*, int> CreateDevice;
    public delegate* unmanaged[Cdecl]<ulong, VkSurfaceCreateInfoOHOS*, IntPtr, ulong*, int> CreateSurfaceOHOS;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroySurfaceKHR;

    // ---- Device 级
    public delegate* unmanaged[Cdecl]<ulong, IntPtr, void> DestroyDevice;
    public delegate* unmanaged[Cdecl]<ulong, uint, uint, ulong*, void> GetDeviceQueue;
    public delegate* unmanaged[Cdecl]<ulong, int> DeviceWaitIdle;
    public delegate* unmanaged[Cdecl]<ulong, int> QueueWaitIdle;
    public delegate* unmanaged[Cdecl]<ulong, uint, VkSubmitInfo*, ulong, int> QueueSubmit;
    public delegate* unmanaged[Cdecl]<ulong, VkPresentInfoKHR*, int> QueuePresentKHR;
    public delegate* unmanaged[Cdecl]<ulong, VkSwapchainCreateInfoKHR*, IntPtr, ulong*, int> CreateSwapchainKHR;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroySwapchainKHR;
    public delegate* unmanaged[Cdecl]<ulong, ulong, uint*, ulong*, int> GetSwapchainImagesKHR;
    public delegate* unmanaged[Cdecl]<ulong, ulong, ulong, ulong, ulong, uint*, int> AcquireNextImageKHR;
    public delegate* unmanaged[Cdecl]<ulong, VkImageViewCreateInfo*, IntPtr, ulong*, int> CreateImageView;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroyImageView;
    public delegate* unmanaged[Cdecl]<ulong, VkRenderPassCreateInfo*, IntPtr, ulong*, int> CreateRenderPass;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroyRenderPass;
    public delegate* unmanaged[Cdecl]<ulong, VkFramebufferCreateInfo*, IntPtr, ulong*, int> CreateFramebuffer;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroyFramebuffer;
    public delegate* unmanaged[Cdecl]<ulong, VkShaderModuleCreateInfo*, IntPtr, ulong*, int> CreateShaderModule;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroyShaderModule;
    public delegate* unmanaged[Cdecl]<ulong, VkPipelineLayoutCreateInfo*, IntPtr, ulong*, int> CreatePipelineLayout;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroyPipelineLayout;
    public delegate* unmanaged[Cdecl]<ulong, ulong, uint, VkGraphicsPipelineCreateInfo*, IntPtr, ulong*, int> CreateGraphicsPipelines;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroyPipeline;
    public delegate* unmanaged[Cdecl]<ulong, VkDescriptorSetLayoutCreateInfo*, IntPtr, ulong*, int> CreateDescriptorSetLayout;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroyDescriptorSetLayout;
    public delegate* unmanaged[Cdecl]<ulong, VkDescriptorPoolCreateInfo*, IntPtr, ulong*, int> CreateDescriptorPool;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroyDescriptorPool;
    public delegate* unmanaged[Cdecl]<ulong, VkDescriptorSetAllocateInfo*, ulong*, int> AllocateDescriptorSets;
    public delegate* unmanaged[Cdecl]<ulong, ulong, uint, ulong*, int> FreeDescriptorSets;
    public delegate* unmanaged[Cdecl]<ulong, ulong, uint, int> ResetDescriptorPool;
    public delegate* unmanaged[Cdecl]<ulong, uint, VkWriteDescriptorSet*, uint, IntPtr, void> UpdateDescriptorSets;
    public delegate* unmanaged[Cdecl]<ulong, VkCommandPoolCreateInfo*, IntPtr, ulong*, int> CreateCommandPool;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroyCommandPool;
    public delegate* unmanaged[Cdecl]<ulong, VkCommandBufferAllocateInfo*, ulong*, int> AllocateCommandBuffers;
    public delegate* unmanaged[Cdecl]<ulong, ulong, uint, ulong*, void> FreeCommandBuffers;
    public delegate* unmanaged[Cdecl]<ulong, uint, int> ResetCommandBuffer;
    public delegate* unmanaged[Cdecl]<ulong, VkCommandBufferBeginInfo*, int> BeginCommandBuffer;
    public delegate* unmanaged[Cdecl]<ulong, int> EndCommandBuffer;
    public delegate* unmanaged[Cdecl]<ulong, VkRenderPassBeginInfo*, uint, void> CmdBeginRenderPass;
    public delegate* unmanaged[Cdecl]<ulong, void> CmdEndRenderPass;
    public delegate* unmanaged[Cdecl]<ulong, uint, ulong, void> CmdBindPipeline;
    public delegate* unmanaged[Cdecl]<ulong, uint, ulong, uint, uint, ulong*, uint, uint*, void> CmdBindDescriptorSets;
    public delegate* unmanaged[Cdecl]<ulong, uint, uint, ulong*, ulong*, void> CmdBindVertexBuffers;
    public delegate* unmanaged[Cdecl]<ulong, ulong, ulong, uint, void> CmdBindIndexBuffer;
    public delegate* unmanaged[Cdecl]<ulong, ulong, uint, uint, uint, void*, void> CmdPushConstants;
    public delegate* unmanaged[Cdecl]<ulong, uint, uint, VkViewport*, void> CmdSetViewport;
    public delegate* unmanaged[Cdecl]<ulong, uint, uint, VkRect2D*, void> CmdSetScissor;
    public delegate* unmanaged[Cdecl]<ulong, uint, uint, uint, int, uint, void> CmdDrawIndexed;
    public delegate* unmanaged[Cdecl]<ulong, uint, uint, uint, void> CmdDraw;
    public delegate* unmanaged[Cdecl]<ulong, float*, void> CmdSetBlendConstants;
    public delegate* unmanaged[Cdecl]<ulong, uint, uint, uint, uint, IntPtr, uint, IntPtr, uint, VkImageMemoryBarrier*, void> CmdPipelineBarrier;
    public delegate* unmanaged[Cdecl]<ulong, ulong, ulong, uint, uint, VkBufferImageCopy*, void> CmdCopyBufferToImage;
    public delegate* unmanaged[Cdecl]<ulong, VkBufferCreateInfo*, IntPtr, ulong*, int> CreateBuffer;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroyBuffer;
    public delegate* unmanaged[Cdecl]<ulong, ulong, VkMemoryRequirements*, void> GetBufferMemoryRequirements;
    public delegate* unmanaged[Cdecl]<ulong, ulong, ulong, ulong, int> BindBufferMemory;
    public delegate* unmanaged[Cdecl]<ulong, VkImageCreateInfo*, IntPtr, ulong*, int> CreateImage;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroyImage;
    public delegate* unmanaged[Cdecl]<ulong, ulong, VkMemoryRequirements*, void> GetImageMemoryRequirements;
    public delegate* unmanaged[Cdecl]<ulong, ulong, ulong, ulong, int> BindImageMemory;
    public delegate* unmanaged[Cdecl]<ulong, VkMemoryAllocateInfo*, IntPtr, ulong*, int> AllocateMemory;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> FreeMemory;
    public delegate* unmanaged[Cdecl]<ulong, ulong, ulong, ulong, uint, void**, int> MapMemory;
    public delegate* unmanaged[Cdecl]<ulong, ulong, void> UnmapMemory;
    public delegate* unmanaged[Cdecl]<ulong, VkSamplerCreateInfo*, IntPtr, ulong*, int> CreateSampler;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroySampler;
    public delegate* unmanaged[Cdecl]<ulong, VkSemaphoreCreateInfo*, IntPtr, ulong*, int> CreateSemaphore;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroySemaphore;
    public delegate* unmanaged[Cdecl]<ulong, VkFenceCreateInfo*, IntPtr, ulong*, int> CreateFence;
    public delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void> DestroyFence;
    public delegate* unmanaged[Cdecl]<ulong, uint, ulong*, uint, ulong, int> WaitForFences;
    public delegate* unmanaged[Cdecl]<ulong, uint, ulong*, int> ResetFences;

    private delegate* unmanaged[Cdecl]<IntPtr, byte*, IntPtr> _getInstanceProcAddr;

    public static VkFunctions? TryLoad(out IntPtr libraryHandle)
    {
        libraryHandle = IntPtr.Zero;
        IntPtr lib = IntPtr.Zero;
        // 鸿蒙只提供 libvulkan.so；桌面 Linux 常见 libvulkan.so.1
        if (!NativeLibrary.TryLoad("libvulkan.so", out lib) && !NativeLibrary.TryLoad("libvulkan.so.1", out lib))
            return null;
        if (!NativeLibrary.TryGetExport(lib, "vkGetInstanceProcAddr", out var gipaPtr))
        {
            NativeLibrary.Free(lib);
            return null;
        }

        var functions = new VkFunctions
        {
            _getInstanceProcAddr = (delegate* unmanaged[Cdecl]<IntPtr, byte*, IntPtr>)gipaPtr,
        };

        functions.CreateInstance = (delegate* unmanaged[Cdecl]<VkInstanceCreateInfo*, IntPtr, ulong*, int>)functions.Resolve(IntPtr.Zero, "vkCreateInstance");
        functions.EnumerateInstanceExtensionProperties = (delegate* unmanaged[Cdecl]<byte*, uint*, VkExtensionProperties*, int>)functions.Resolve(IntPtr.Zero, "vkEnumerateInstanceExtensionProperties");
        // vkGetInstanceProcAddr 本身从库直接导出
        if (functions.CreateInstance == null || functions.EnumerateInstanceExtensionProperties == null)
        {
            NativeLibrary.Free(lib);
            return null;
        }

        libraryHandle = lib;
        return functions;
    }

    public void LoadInstanceFunctions(ulong instance)
    {
        var inst = (IntPtr)instance;
        DestroyInstance = (delegate* unmanaged[Cdecl]<ulong, IntPtr, void>)Resolve(inst, "vkDestroyInstance");
        EnumeratePhysicalDevices = (delegate* unmanaged[Cdecl]<ulong, uint*, ulong*, int>)Resolve(inst, "vkEnumeratePhysicalDevices");
        GetPhysicalDeviceQueueFamilyProperties = (delegate* unmanaged[Cdecl]<ulong, uint*, VkQueueFamilyProperties*, void>)Resolve(inst, "vkGetPhysicalDeviceQueueFamilyProperties");
        GetPhysicalDeviceProperties = (delegate* unmanaged[Cdecl]<ulong, VkPhysicalDeviceProperties*, void>)Resolve(inst, "vkGetPhysicalDeviceProperties");
        GetPhysicalDeviceMemoryProperties = (delegate* unmanaged[Cdecl]<ulong, VkPhysicalDeviceMemoryProperties*, void>)Resolve(inst, "vkGetPhysicalDeviceMemoryProperties");
        EnumerateDeviceExtensionProperties = (delegate* unmanaged[Cdecl]<ulong, byte*, uint*, VkExtensionProperties*, int>)Resolve(inst, "vkEnumerateDeviceExtensionProperties");
        GetPhysicalDeviceSurfaceSupportKHR = (delegate* unmanaged[Cdecl]<ulong, uint, ulong, uint*, int>)Resolve(inst, "vkGetPhysicalDeviceSurfaceSupportKHR");
        GetPhysicalDeviceSurfaceCapabilitiesKHR = (delegate* unmanaged[Cdecl]<ulong, ulong, VkSurfaceCapabilitiesKHR*, int>)Resolve(inst, "vkGetPhysicalDeviceSurfaceCapabilitiesKHR");
        GetPhysicalDeviceSurfaceFormatsKHR = (delegate* unmanaged[Cdecl]<ulong, ulong, uint*, VkSurfaceFormatKHR*, int>)Resolve(inst, "vkGetPhysicalDeviceSurfaceFormatsKHR");
        GetPhysicalDeviceSurfacePresentModesKHR = (delegate* unmanaged[Cdecl]<ulong, ulong, uint*, uint*, int>)Resolve(inst, "vkGetPhysicalDeviceSurfacePresentModesKHR");
        CreateDevice = (delegate* unmanaged[Cdecl]<ulong, VkDeviceCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateDevice");
        CreateSurfaceOHOS = (delegate* unmanaged[Cdecl]<ulong, VkSurfaceCreateInfoOHOS*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateSurfaceOHOS");
        DestroySurfaceKHR = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroySurfaceKHR");

        DestroyDevice = (delegate* unmanaged[Cdecl]<ulong, IntPtr, void>)Resolve(inst, "vkDestroyDevice");
        GetDeviceQueue = (delegate* unmanaged[Cdecl]<ulong, uint, uint, ulong*, void>)Resolve(inst, "vkGetDeviceQueue");
        DeviceWaitIdle = (delegate* unmanaged[Cdecl]<ulong, int>)Resolve(inst, "vkDeviceWaitIdle");
        QueueWaitIdle = (delegate* unmanaged[Cdecl]<ulong, int>)Resolve(inst, "vkQueueWaitIdle");
        QueueSubmit = (delegate* unmanaged[Cdecl]<ulong, uint, VkSubmitInfo*, ulong, int>)Resolve(inst, "vkQueueSubmit");
        QueuePresentKHR = (delegate* unmanaged[Cdecl]<ulong, VkPresentInfoKHR*, int>)Resolve(inst, "vkQueuePresentKHR");
        CreateSwapchainKHR = (delegate* unmanaged[Cdecl]<ulong, VkSwapchainCreateInfoKHR*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateSwapchainKHR");
        DestroySwapchainKHR = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroySwapchainKHR");
        GetSwapchainImagesKHR = (delegate* unmanaged[Cdecl]<ulong, ulong, uint*, ulong*, int>)Resolve(inst, "vkGetSwapchainImagesKHR");
        AcquireNextImageKHR = (delegate* unmanaged[Cdecl]<ulong, ulong, ulong, ulong, ulong, uint*, int>)Resolve(inst, "vkAcquireNextImageKHR");
        CreateImageView = (delegate* unmanaged[Cdecl]<ulong, VkImageViewCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateImageView");
        DestroyImageView = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroyImageView");
        CreateRenderPass = (delegate* unmanaged[Cdecl]<ulong, VkRenderPassCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateRenderPass");
        DestroyRenderPass = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroyRenderPass");
        CreateFramebuffer = (delegate* unmanaged[Cdecl]<ulong, VkFramebufferCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateFramebuffer");
        DestroyFramebuffer = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroyFramebuffer");
        CreateShaderModule = (delegate* unmanaged[Cdecl]<ulong, VkShaderModuleCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateShaderModule");
        DestroyShaderModule = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroyShaderModule");
        CreatePipelineLayout = (delegate* unmanaged[Cdecl]<ulong, VkPipelineLayoutCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreatePipelineLayout");
        DestroyPipelineLayout = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroyPipelineLayout");
        CreateGraphicsPipelines = (delegate* unmanaged[Cdecl]<ulong, ulong, uint, VkGraphicsPipelineCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateGraphicsPipelines");
        DestroyPipeline = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroyPipeline");
        CreateDescriptorSetLayout = (delegate* unmanaged[Cdecl]<ulong, VkDescriptorSetLayoutCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateDescriptorSetLayout");
        DestroyDescriptorSetLayout = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroyDescriptorSetLayout");
        CreateDescriptorPool = (delegate* unmanaged[Cdecl]<ulong, VkDescriptorPoolCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateDescriptorPool");
        DestroyDescriptorPool = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroyDescriptorPool");
        AllocateDescriptorSets = (delegate* unmanaged[Cdecl]<ulong, VkDescriptorSetAllocateInfo*, ulong*, int>)Resolve(inst, "vkAllocateDescriptorSets");
        FreeDescriptorSets = (delegate* unmanaged[Cdecl]<ulong, ulong, uint, ulong*, int>)Resolve(inst, "vkFreeDescriptorSets");
        ResetDescriptorPool = (delegate* unmanaged[Cdecl]<ulong, ulong, uint, int>)Resolve(inst, "vkResetDescriptorPool");
        UpdateDescriptorSets = (delegate* unmanaged[Cdecl]<ulong, uint, VkWriteDescriptorSet*, uint, IntPtr, void>)Resolve(inst, "vkUpdateDescriptorSets");
        CreateCommandPool = (delegate* unmanaged[Cdecl]<ulong, VkCommandPoolCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateCommandPool");
        DestroyCommandPool = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroyCommandPool");
        AllocateCommandBuffers = (delegate* unmanaged[Cdecl]<ulong, VkCommandBufferAllocateInfo*, ulong*, int>)Resolve(inst, "vkAllocateCommandBuffers");
        FreeCommandBuffers = (delegate* unmanaged[Cdecl]<ulong, ulong, uint, ulong*, void>)Resolve(inst, "vkFreeCommandBuffers");
        ResetCommandBuffer = (delegate* unmanaged[Cdecl]<ulong, uint, int>)Resolve(inst, "vkResetCommandBuffer");
        BeginCommandBuffer = (delegate* unmanaged[Cdecl]<ulong, VkCommandBufferBeginInfo*, int>)Resolve(inst, "vkBeginCommandBuffer");
        EndCommandBuffer = (delegate* unmanaged[Cdecl]<ulong, int>)Resolve(inst, "vkEndCommandBuffer");
        CmdBeginRenderPass = (delegate* unmanaged[Cdecl]<ulong, VkRenderPassBeginInfo*, uint, void>)Resolve(inst, "vkCmdBeginRenderPass");
        CmdEndRenderPass = (delegate* unmanaged[Cdecl]<ulong, void>)Resolve(inst, "vkCmdEndRenderPass");
        CmdBindPipeline = (delegate* unmanaged[Cdecl]<ulong, uint, ulong, void>)Resolve(inst, "vkCmdBindPipeline");
        CmdBindDescriptorSets = (delegate* unmanaged[Cdecl]<ulong, uint, ulong, uint, uint, ulong*, uint, uint*, void>)Resolve(inst, "vkCmdBindDescriptorSets");
        CmdBindVertexBuffers = (delegate* unmanaged[Cdecl]<ulong, uint, uint, ulong*, ulong*, void>)Resolve(inst, "vkCmdBindVertexBuffers");
        CmdBindIndexBuffer = (delegate* unmanaged[Cdecl]<ulong, ulong, ulong, uint, void>)Resolve(inst, "vkCmdBindIndexBuffer");
        CmdPushConstants = (delegate* unmanaged[Cdecl]<ulong, ulong, uint, uint, uint, void*, void>)Resolve(inst, "vkCmdPushConstants");
        CmdSetViewport = (delegate* unmanaged[Cdecl]<ulong, uint, uint, VkViewport*, void>)Resolve(inst, "vkCmdSetViewport");
        CmdSetScissor = (delegate* unmanaged[Cdecl]<ulong, uint, uint, VkRect2D*, void>)Resolve(inst, "vkCmdSetScissor");
        CmdDraw = (delegate* unmanaged[Cdecl]<ulong, uint, uint, uint, void>)Resolve(inst, "vkCmdDraw");
        CmdDrawIndexed = (delegate* unmanaged[Cdecl]<ulong, uint, uint, uint, int, uint, void>)Resolve(inst, "vkCmdDrawIndexed");
        CmdSetBlendConstants = (delegate* unmanaged[Cdecl]<ulong, float*, void>)Resolve(inst, "vkCmdSetBlendConstants");
        CmdPipelineBarrier = (delegate* unmanaged[Cdecl]<ulong, uint, uint, uint, uint, IntPtr, uint, IntPtr, uint, VkImageMemoryBarrier*, void>)Resolve(inst, "vkCmdPipelineBarrier");
        CmdCopyBufferToImage = (delegate* unmanaged[Cdecl]<ulong, ulong, ulong, uint, uint, VkBufferImageCopy*, void>)Resolve(inst, "vkCmdCopyBufferToImage");
        CreateBuffer = (delegate* unmanaged[Cdecl]<ulong, VkBufferCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateBuffer");
        DestroyBuffer = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroyBuffer");
        GetBufferMemoryRequirements = (delegate* unmanaged[Cdecl]<ulong, ulong, VkMemoryRequirements*, void>)Resolve(inst, "vkGetBufferMemoryRequirements");
        BindBufferMemory = (delegate* unmanaged[Cdecl]<ulong, ulong, ulong, ulong, int>)Resolve(inst, "vkBindBufferMemory");
        CreateImage = (delegate* unmanaged[Cdecl]<ulong, VkImageCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateImage");
        DestroyImage = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroyImage");
        GetImageMemoryRequirements = (delegate* unmanaged[Cdecl]<ulong, ulong, VkMemoryRequirements*, void>)Resolve(inst, "vkGetImageMemoryRequirements");
        BindImageMemory = (delegate* unmanaged[Cdecl]<ulong, ulong, ulong, ulong, int>)Resolve(inst, "vkBindImageMemory");
        AllocateMemory = (delegate* unmanaged[Cdecl]<ulong, VkMemoryAllocateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkAllocateMemory");
        FreeMemory = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkFreeMemory");
        MapMemory = (delegate* unmanaged[Cdecl]<ulong, ulong, ulong, ulong, uint, void**, int>)Resolve(inst, "vkMapMemory");
        UnmapMemory = (delegate* unmanaged[Cdecl]<ulong, ulong, void>)Resolve(inst, "vkUnmapMemory");
        CreateSampler = (delegate* unmanaged[Cdecl]<ulong, VkSamplerCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateSampler");
        DestroySampler = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroySampler");
        CreateSemaphore = (delegate* unmanaged[Cdecl]<ulong, VkSemaphoreCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateSemaphore");
        DestroySemaphore = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroySemaphore");
        CreateFence = (delegate* unmanaged[Cdecl]<ulong, VkFenceCreateInfo*, IntPtr, ulong*, int>)Resolve(inst, "vkCreateFence");
        DestroyFence = (delegate* unmanaged[Cdecl]<ulong, ulong, IntPtr, void>)Resolve(inst, "vkDestroyFence");
        WaitForFences = (delegate* unmanaged[Cdecl]<ulong, uint, ulong*, uint, ulong, int>)Resolve(inst, "vkWaitForFences");
        ResetFences = (delegate* unmanaged[Cdecl]<ulong, uint, ulong*, int>)Resolve(inst, "vkResetFences");
    }

    private IntPtr Resolve(IntPtr instance, string name)
    {
        byte* buffer = stackalloc byte[128];
        int len = Math.Min(name.Length, 127);
        for (int i = 0; i < len; i++)
            buffer[i] = (byte)name[i];
        buffer[len] = 0;
        return _getInstanceProcAddr(instance, buffer);
    }

    public bool IsDeviceFunctionTableValid() =>
        DestroyDevice != null && QueueSubmit != null && QueuePresentKHR != null && CreateSwapchainKHR != null &&
        AcquireNextImageKHR != null && CmdDrawIndexed != null && CreateGraphicsPipelines != null;
}