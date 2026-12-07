// The surface masks submerged geometry from above and retains the existing light from below.
Shader "DeepSeaDive/Water"
{
    Properties
    {
        _Deep ("From above, looking down", Color) = (0.07, 0.24, 0.29, 0.93)
        _Sky ("From above, grazing", Color) = (0.38, 0.52, 0.57, 0.97)
        _Light ("From below, looking up", Color) = (0.62, 0.90, 0.85, 0.85)
        _Shade ("From below, grazing", Color) = (0.10, 0.34, 0.38, 0.95)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Deep, _Sky, _Light, _Shade;
            CBUFFER_END

            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };

            V vert(float4 os : POSITION)
            {
                V o;
                o.ws = TransformObjectToWorld(os.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                return o;
            }

            float Noise(float2 p)
            {
                float2 c = floor(p), f = p - c; f = f * f * (3.0 - 2.0 * f);
                float4 h = frac(sin(float4(dot(c, float2(127.1, 311.7)), dot(c + float2(1, 0), float2(127.1, 311.7)),
                                          dot(c + float2(0, 1), float2(127.1, 311.7)), dot(c + float2(1, 1), float2(127.1, 311.7)))) * 43758.5453);
                return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
            }

            float Waves(float2 p)
            {
                float t = _Time.y;
                return Noise(p * 0.28 + t * float2(0.22, 0.09)) + 0.5 * Noise(p.yx * 0.71 - t * float2(0.17, 0.31));
            }

            half4 frag(V i) : SV_Target
            {
                float2 p = i.ws.xz;
                float h = Waves(p);
                float2 s = float2(Waves(p + float2(0.25, 0)) - h, Waves(p + float2(0, 0.25)) - h) * 4.0;
                float3 view = normalize(_WorldSpaceCameraPos - i.ws);
                float dist = distance(_WorldSpaceCameraPos, i.ws);
                s *= 0.22 * saturate(1.0 - dist / 160.0);       // calm far away, no shimmering
                float3 n = normalize(float3(-s.x, 1.0, -s.y));
                float4 c;
                if (_WorldSpaceCameraPos.y >= i.ws.y)
                {
                    float f = pow(1.0 - saturate(dot(n, view)), 3.0);
                    c = lerp(_Deep, _Sky, f);
                    c.rgb *= 1.0 + (h - 0.75) * 0.12 * saturate(1.0 - dist / 115.0);
                    c.a = 1.0;
                }
                else
                {
                    float up = saturate(dot(-n, view));
                    c = lerp(_Shade, _Light, smoothstep(0.35, 0.95, up));
                    c.rgb += _Light.rgb * 0.2 * pow(saturate(length(s) * 4.0), 2.0) * up;
                }
                float fog = ComputeFogFactor(TransformWorldToHClip(i.ws).z);
                c.rgb = MixFog(c.rgb, fog);
                return c;
            }
            ENDHLSL
        }
    }
}
