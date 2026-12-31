#version 450
// 片段着色器（Vulkan）：采样离屏渲染目标（内容按预乘累积）→ 反预乘回直通 alpha → 乘顶点色。
layout(set = 0, binding = 0) uniform sampler2D uTexture;

layout(location = 0) in vec2 vTexCoord;
layout(location = 1) in vec4 vColor;

layout(location = 0) out vec4 oColor;

void main()
{
    vec4 t = texture(uTexture, vTexCoord);
    t.rgb = clamp(t.rgb / max(t.a, 0.0001), 0.0, 1.0);
    oColor = t * vColor;
}
