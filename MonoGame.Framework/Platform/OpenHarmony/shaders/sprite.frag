#version 450
// SpriteBatch 片段着色器（Vulkan）：采样 combined image sampler 并乘顶点色。
layout(set = 0, binding = 0) uniform sampler2D uTexture;

layout(location = 0) in vec2 vTexCoord;
layout(location = 1) in vec4 vColor;

layout(location = 0) out vec4 oColor;

void main()
{
    oColor = texture(uTexture, vTexCoord) * vColor;
}