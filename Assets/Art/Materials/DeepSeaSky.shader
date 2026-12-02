// Gradient sky with a sun or moon disc and drifting cloud bands. No textures.
Shader "DeepSeaDive/Sky"
{
    Properties
    {
        _Top ("Zenith", Color) = (0.30, 0.50, 0.70, 1)
        _Horizon ("Horizon (match the fog)", Color) = (0.75, 0.70, 0.60, 1)
        _Sun ("Sun colour", Color) = (1, 0.85, 0.6, 1)
        _SunDir ("Towards the sun", Vector) = (0, 0.4, 1, 0)
        _SunSize ("Sun size", Range(0.001, 0.1)) = 0.012
        _Glow ("Sun glow", Range(0, 2)) = 0.6
        _Cloud ("Cloud colour", Color) = (0.9, 0.9, 0.9, 1)
        _Cover ("Cloud cover", Range(0, 1)) = 0.3
        _Speed ("Cloud speed", Float) = 0.01
        _Flash ("Lightning", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Top, _Horizon, _Sun, _SunDir, _Cloud;
                float _SunSize, _Glow, _Cover, _Speed, _Flash;
            CBUFFER_END

            struct V { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; };

            V vert(float4 os : POSITION)
            {
                V o;
                o.cs = TransformObjectToHClip(os.xyz);
                o.dir = os.xyz;
                return o;
            }

            float Noise(float2 p)
            {
                float2 c = floor(p), f = p - c; f = f * f * (3.0 - 2.0 * f);
                float4 h = frac(sin(float4(dot(c, float2(127.1, 311.7)), dot(c + float2(1, 0), float2(127.1, 311.7)),
                                          dot(c + float2(0, 1), float2(127.1, 311.7)), dot(c + float2(1, 1), float2(127.1, 311.7)))) * 43758.5453);
                return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
            }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = saturate(d.y);
                float3 c = lerp(_Horizon.rgb, _Top.rgb, pow(up, 0.55));
                float s = saturate(dot(d, normalize(_SunDir.xyz)));
                c += _Sun.rgb * (_Glow * 0.5 * pow(s, 24.0) + _Glow * 0.2 * pow(s, 4.0));
                c = lerp(c, _Sun.rgb * 1.6, smoothstep(1.0 - _SunSize * 0.12, 1.0 - _SunSize * 0.05, s));
                // clouds on a flat layer overhead, fading out at the horizon
                float2 p = d.xz / (d.y + 0.18) * 1.6 + _Time.y * _Speed * float2(1.0, 0.4);
                float n = Noise(p) * 0.55 + Noise(p * 2.3) * 0.3 + Noise(p * 5.1) * 0.15;
                float cloud = smoothstep(1.0 - _Cover, 1.25 - _Cover, n) * smoothstep(0.0, 0.16, d.y);
                c = lerp(c, _Cloud.rgb, cloud);
                c += _Flash * (0.25 + cloud * 0.9) * float3(0.75, 0.8, 1.0);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
