// Quest controller models: lit in the vertex shader so a moving part costs one
// constant buffer, not a rebuilt vertex buffer. Pixel shader: PSColor in cabinet.hlsl.
// Compile: fxc /nologo /T vs_4_0 /E VSQuest /Vn g_quest_vs /Fh quest_shaders.h quest.hlsl
cbuffer QuestConstants : register(b0) {
    row_major float4x4 mvp;      // part -> clip
    row_major float4x4 toLight;  // part normal -> the frame the lights are given in
    float4 light1;
    float4 light2;
    float4 color;                // linear rgb, alpha
};

struct VSIn {
    float3 pos : POSITION;
    float3 nrm : NORMAL;
};

struct VSOut {
    float4 pos : SV_Position;
    float2 uv  : TEXCOORD0;
    float4 col : COLOR0;
};

VSOut VSQuest(VSIn input) {
    VSOut o;
    o.pos = mul(float4(input.pos, 1.0f), mvp);
    float3 n = normalize(mul(float4(input.nrm, 0.0f), toLight).xyz);
    float shade = min(1.12f, 0.30f + 0.58f * abs(dot(n, light1.xyz)) + 0.20f * abs(dot(n, light2.xyz)));
    o.uv = float2(0.0f, 0.0f);
    o.col = float4(min(color.rgb * shade, 1.0f), color.a);
    return o;
}
