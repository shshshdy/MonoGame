#version 450
// SpriteBatch 顶点着色器（Vulkan）：输入为像素坐标顶点，push constant 传入 viewportSize 转为 NDC。
layout(push_constant) uniform PushConstants {
    vec2 viewportSize;
} pc;

layout(location = 0) in vec2 inPosition;
layout(location = 1) in vec2 inTexCoord;
layout(location = 2) in vec4 inColor;

layout(location = 0) out vec2 vTexCoord;
layout(location = 1) out vec4 vColor;

void main()
{
    vec2 ndc = (inPosition / pc.viewportSize) * 2.0 - 1.0;
    gl_Position = vec4(ndc, 0.0, 1.0);
    vTexCoord = inTexCoord;
    vColor = inColor;
}