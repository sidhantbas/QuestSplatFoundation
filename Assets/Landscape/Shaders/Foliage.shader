// Low-poly vegetation (grass tufts, wildflowers, bushes, trees) for Quest: solid geometry, no alpha test.
// - colour from the mesh's vertex colours (rgb, authored in sRGB, converted here); vertex alpha = how much the vertex bends in the wind (0 at the root)
// - wind: two sines plus a slow gust wave in world space, scaled by bend^power
// - _Fade (start, end m): instances shrink to nothing between these camera distances (FoliageField grass), 0 = off
// - lighting: wrapped diffuse + light through the leaves (translucency) + ambient SH + main-light shadows + fog
// - leaf speckle: a per-cell random brightness in world space, so blobs read as many leaves
// GPU instancing (Graphics.RenderMeshInstanced), SRP batcher and static batching compatible; single-pass stereo.
Shader "Landscape/Foliage"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Wind ("Wind (strength m, speed, gust size m, bend power)", Vector) = (0.06, 1.6, 18, 2)
        _Fade ("Fade distance (start, end) m; 0 = off", Vector) = (0, 0, 0, 0)
        _Translucency ("Translucency", Range(0, 1)) = 0.35
        _NormalUp ("Bend normals up", Range(0, 1)) = 0.5
        _Speckle ("Leaf speckle (strength, cell size m)", Vector) = (0, 0.1, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float4 _Wind;
            float4 _Fade;
            half _Translucency;
            half _NormalUp;
            float4 _Speckle;
            float _Cull;
        CBUFFER_END

        float3 WindOffset(float3 p, float bend)
        {
            float t = _Time.y * _Wind.y;
            float ph = dot(p.xz, float2(0.13, 0.17));
            float gust = sin(t * 0.37 + p.x / _Wind.z + p.z / (_Wind.z * 1.7)) * 0.5 + 0.5;
            float s = (sin(t + ph) * 0.5 + sin(t * 2.3 + ph * 1.7) * 0.2 + gust * 0.8) * _Wind.x * pow(saturate(bend), _Wind.w);
            return float3(s, -abs(s) * 0.15, s * 0.55);
        }
        float FadeScale()
        {
            if (_Fade.y <= 0) return 1;
            float3 o = TransformObjectToWorld(float3(0, 0, 0));
            return 1 - smoothstep(_Fade.x, _Fade.y, distance(o, GetCameraPositionWS()));
        }
        float3 DeformWS(float3 posOS, float bend)
        {
            float f = FadeScale();
            float3 p = TransformObjectToWorld(posOS * f);
            return p + WindOffset(p, bend) * f;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2; half fog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            V vert(A v)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = DeformWS(v.positionOS.xyz, v.color.a);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = normalize(lerp(TransformObjectToWorldNormal(v.normalOS), float3(0, 1, 0), _NormalUp));
                o.color = v.color; o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float hash31(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                if (!front) n.xz = -n.xz;
                half3 albedo = SRGBToLinear(i.color.rgb) * _Tint.rgb;   // vertex colours are authored in sRGB
                if (_Speckle.x > 0) albedo *= 1 - _Speckle.x + 2 * _Speckle.x * hash31(floor(i.positionWS / _Speckle.y));
                // trees and bushes are lit by light probes: SampleSH below is the baked bounce + sky at this spot, and
                // the probes' occlusion (shadowmask) carries the baked sun shadow beyond the realtime shadow distance
                half4 shadowMask = SAMPLE_SHADOWMASK(0);   // (URP's macro carries its own semicolon)
                Light L = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, shadowMask);
                half ndl = dot(n, L.direction);
                half3 light = L.color * L.shadowAttenuation * (saturate(ndl * 0.6 + 0.4) + saturate(-ndl) * _Translucency);
                half3 c = albedo * (light + SampleSH(n));
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };
            V vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v);
                float3 p = DeformWS(v.positionOS.xyz, v.color.a);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(p, TransformObjectToWorldNormal(v.normalOS), _LightDirection));
                #if UNITY_REVERSED_Z
                    o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            half4 frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A v) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.positionCS = TransformWorldToHClip(DeformWS(v.positionOS.xyz, v.color.a)); return o; }
            half frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A v) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.positionCS = TransformWorldToHClip(DeformWS(v.positionOS.xyz, v.color.a)); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct A { float4 positionOS : POSITION; half4 color : COLOR; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; };
            struct V { float4 positionCS : SV_POSITION; half4 color : TEXCOORD0; };
            V vert(A v) { V o; o.positionCS = UnityMetaVertexPosition(v.positionOS.xyz, v.uv1, v.uv2); o.color = v.color; return o; }
            half4 frag(V i) : SV_Target
            {
                UnityMetaInput m = (UnityMetaInput)0;
                m.Albedo = SRGBToLinear(i.color.rgb) * _Tint.rgb;   // leaves bounce green light onto the ground
                return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
