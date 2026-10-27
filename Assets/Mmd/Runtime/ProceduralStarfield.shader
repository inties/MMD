// Deterministic project-made space backdrop; no original game sky texture was supplied.
Shader "MmdStudio/Procedural Starfield"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"
            struct Varyings { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings Vertex(float4 vertex : POSITION)
            {
                Varyings o; o.position = UnityObjectToClipPos(vertex); o.direction = vertex.xyz; return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 cell = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x), lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }
            float Stars(float2 uv, float2 size, float seed, float threshold, float brightness)
            {
                float2 grid = uv * size, cell = floor(grid);
                float2 offset = float2(Hash(cell + seed + 17), Hash(cell + seed + 43));
                float radius = lerp(0.025, 0.09, pow(Hash(cell + seed + 67), 4));
                float edge = max(fwidth(grid.x), fwidth(grid.y)) * 0.65;
                float starValue = 1 - smoothstep(radius, radius + edge, length(frac(grid) - offset));
                return starValue * step(threshold, Hash(cell + seed)) * lerp(0.15, brightness, Hash(cell + seed + 89));
            }
            float4 Fragment(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float2 uv = float2(atan2(d.z, d.x) / 6.2831853 + 0.5, asin(d.y) / 3.1415927 + 0.5);
                float cloud = Noise(uv * float2(12, 6)) * 0.6 + Noise(uv * float2(32, 16)) * 0.3 + Noise(uv * float2(80, 40)) * 0.1;
                float band = exp(-pow((uv.y - 0.5 - 0.12 * sin(uv.x * 12.566)) / 0.2, 2));
                float density = 0.25 * pow(saturate((cloud - 0.30) * 2), 3);
                float3 color = float3(0.002, 0.004, 0.012) + band * density * float3(0.30, 0.50, 1.0);
                color += band * pow(saturate(cloud - 0.50) * 2, 2) * float3(0.12, 0.025, 0.14);
                color += Stars(uv, float2(1500, 750), 0, 0.96, 0.5) * float3(0.7, 0.8, 1);
                color += Stars(uv, float2(600, 300), 117, 0.99, 1.1) * float3(1, 0.9, 0.8);
                return float4(color, 1);
            }
            ENDHLSL
        }
    }
}
