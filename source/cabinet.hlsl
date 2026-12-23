cbuffer Constants : register(b0) {
    row_major float4x4 mvp;
};

struct VSIn {
    float3 pos : POSITION;
    float2 uv  : TEXCOORD0;
    float4 col : COLOR0;
};

struct VSOut {
    float4 pos : SV_Position;
    float2 uv  : TEXCOORD0;
    float4 col : COLOR0;
};

VSOut VSMain(VSIn input) {
    VSOut o;
    o.pos = mul(float4(input.pos, 1.0f), mvp);
    o.uv  = input.uv;
    o.col = input.col;
    return o;
}

Texture2D tex0 : register(t0);
SamplerState samp0 : register(s0);

float4 PSColor(VSOut input) : SV_Target {
    return float4(input.col.rgb * input.col.a, input.col.a);
}

float4 PSTex(VSOut input) : SV_Target {
    float4 t = tex0.Sample(samp0, input.uv) * input.col;
    return float4(t.rgb * t.a, t.a);
}
