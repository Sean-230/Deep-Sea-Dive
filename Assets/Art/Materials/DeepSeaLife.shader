// Everything that grows or swims: vertex colours (alpha = glow), lit by sun, caustics and lamps, with fog.
// UV0.x is how far a point sways. Fish wiggle along their length, mantas and turtles flap, jellyfish pulse.
Shader "DeepSeaDive/Life"
{
    Properties
    {
        [HDR] _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Glow ("Glow strength", Float) = 1
        _Rim ("Rim glow", Float) = 0
        _Sway ("Sway metres", Float) = 0.35
        _Wiggle ("Tail wiggle metres", Float) = 0
        _WiggleRate ("Wiggle speed", Float) = 8
        _Flap ("Wing flap", Float) = 0
        _Pulse ("Bell pulse", Float) = 0
        _Stroke ("Flipper stroke", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float _Glow, _Rim, _Sway, _Wiggle, _WiggleRate, _Flap, _Pulse, _Stroke;
        CBUFFER_END

        struct A { float4 os : POSITION; float3 n : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

        float3 Move(float3 p, float2 uv)
        {
            float3 o = TransformObjectToWorld(float3(0, 0, 0));
            float seed = o.x * 1.7 + o.z * 2.3 + o.y;
            float t = _Time.y;
            p.x += _Wiggle * sin(t * _WiggleRate + seed - p.z * 2.2 / max(_Wiggle * 8, 0.35)) * saturate(0.35 - p.z / max(_Wiggle * 8, 0.35));
            p.y += _Flap * abs(p.x) * sin(t * 1.5 + seed - abs(p.x) * 0.35);
            p.y += _Stroke * uv.y * sin(t * 1.6 + abs(p.x) * 2.5);      // flipper tips (uv.y = 1) beat up and down
            p.xz *= 1 + _Pulse * sin(t * 2.2 + seed) * saturate(p.y + 0.4);
            float3 w = TransformObjectToWorld(p);
            float a = t * 0.9 + w.x * 0.22 + w.z * 0.17;
            w.x += uv.x * _Sway * (sin(a) + 0.35 * sin(a * 2.3 + w.y));
            w.z += uv.x * _Sway * 0.7 * cos(a * 0.8 + 1.3);
            // Plants part around the diver, so no leaf fills the screen.
            float3 away = w - _WorldSpaceCameraPos;
            float r = max(length(away), 0.01);
            w += away / r * max(1.3 - r, 0) * saturate(uv.x * 4);
            return w;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_COOKIES

            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float4 col : COLOR; float fog : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V vert(A i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.ws = Move(i.os.xyz, i.uv);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n);
                o.col = i.col;
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }

            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                InputData d = (InputData)0;
                d.positionWS = i.ws;
                d.normalWS = normalize(i.n) * (front ? 1 : -1);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = i.col.rgb * _Tint.rgb;
                s.alpha = 1;
                s.occlusion = 1;
                float rim = pow(1 - saturate(abs(dot(d.normalWS, d.viewDirectionWS))), 2.5);
                s.emission = s.albedo * (i.col.a * _Glow + rim * _Rim);
                half4 c = UniversalFragmentBlinnPhong(d, s);
                c.rgb = MixFog(c.rgb, i.fog);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 w = Move(i.os.xyz, i.uv);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(w, TransformObjectToWorldNormal(i.n), _LightDirection));
                #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            float4 vert(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformWorldToHClip(Move(i.os.xyz, i.uv)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
