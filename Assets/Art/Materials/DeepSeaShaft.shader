// A shaft of sunlight in the water: an additive card with soft edges that shimmers slowly.
Shader "DeepSeaDive/Shaft"
{
    Properties
    {
        [HDR] _Color ("Light", Color) = (0.5, 0.8, 0.75, 0.2)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
            CBUFFER_END

            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; };

            V vert(float4 os : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0)
            {
                V o;
                o.ws = TransformObjectToWorld(os.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(n);
                o.uv = uv;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float x = i.uv.x, y = i.uv.y, t = _Time.y;
                float edge = pow(saturate(1.0 - abs(x * 2.0 - 1.0)), 1.6);
                float fall = smoothstep(0.0, 0.65, y) * smoothstep(1.0, 0.88, y);       // strong near the surface, gone near the sand
                float ray = 0.55 + 0.25 * sin(x * 17.0 + t * 0.7 + i.ws.x) + 0.2 * sin(x * 41.0 - t * 1.1 + i.ws.z);
                float3 view = normalize(_WorldSpaceCameraPos - i.ws);
                float facing = saturate(abs(dot(view, normalize(i.n))) * 1.6);          // no hard line when seen edge on
                float dist = distance(_WorldSpaceCameraPos, i.ws);
                float range = saturate((dist - 1.0) / 4.0) * saturate(1.0 - (dist - 14.0) / 26.0);
                return half4(_Color.rgb, _Color.a * edge * fall * ray * facing * range);
            }
            ENDHLSL
        }
    }
}
