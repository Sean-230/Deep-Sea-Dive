// Particles and glows: a soft dot or an angular shard drawn in the shader, tinted by the vertex colour.
Shader "DeepSeaDive/Mote"
{
    Properties
    {
        [HDR] _Color ("Tint", Color) = (1, 1, 1, 1)
        _Shard ("0 soft dot, 1 shard", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Source", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Destination", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend [_Src] [_Dst]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Shard, _Src, _Dst;
            CBUFFER_END

            struct A { float4 os : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float fog : TEXCOORD1; float near : TEXCOORD2; };

            V vert(A a)
            {
                V o;
                float3 ws = TransformObjectToWorld(a.os.xyz);
                o.cs = TransformWorldToHClip(ws);
                o.color = a.color * _Color;
                o.uv = a.uv;
                o.fog = ComputeFogFactor(o.cs.z);
                o.near = saturate((distance(ws, _WorldSpaceCameraPos) - 0.35) / 1.2);     // never a blob on the lens
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float dot_ = saturate(1.0 - length(p));
                float shard = step(abs(p.x) * 1.9 + abs(p.y + p.x * 0.5), 0.9);
                float4 c = i.color;
                c.a *= lerp(dot_ * dot_ * (3.0 - 2.0 * dot_), shard, _Shard) * i.near;
                // additive glows fade with the fog; blended specks take its colour
                if (_Dst == 1) c.a *= ComputeFogIntensity(i.fog) * 0.7 + 0.3;
                else c.rgb = MixFog(c.rgb, i.fog);
                return c;
            }
            ENDHLSL
        }
    }
}
