// Landscape terrain: blends four ground textures by vertex colour (r grass, g path dirt, b rock, a cobble).
// - height blend: each layer's own luminance sharpens the transition (stones poke through grass, not a smear)
// - rock is triplanar (cliffs do not stretch); the others are planar in world XZ, sized in metres
// - a cheap procedural macro variation breaks up tiling at distance
// - main light + shadows + ambient (SH) + fog; single-pass stereo (Quest) ready; SRP-batcher compatible
Shader "Landscape/TerrainBlend"
{
    Properties
    {
        _GrassTex ("Grass", 2D) = "white" {}
        _DirtTex ("Path dirt", 2D) = "white" {}
        _RockTex ("Rock", 2D) = "white" {}
        _CobbleTex ("Cobble", 2D) = "white" {}
        _Sizes ("Tile size m (grass, dirt, rock, cobble)", Vector) = (2, 1.5, 12, 2.4)
        _GrassTint ("Grass tint", Color) = (1, 1, 1, 1)
        _DirtTint ("Dirt tint", Color) = (1, 1, 1, 1)
        _RockTint ("Rock tint", Color) = (1, 1, 1, 1)
        _CobbleTint ("Cobble tint", Color) = (1, 1, 1, 1)
        _BlendSharpness ("Blend sharpness", Range(0.02, 1)) = 0.25
        _Macro ("Macro variation (strength, scale m)", Vector) = (0.18, 45, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _GrassTex_ST, _DirtTex_ST, _RockTex_ST, _CobbleTex_ST;
            float4 _Sizes;
            half4 _GrassTint, _DirtTint, _RockTint, _CobbleTint;
            half _BlendSharpness;
            float4 _Macro;
        CBUFFER_END
        TEXTURE2D(_GrassTex); SAMPLER(sampler_GrassTex);
        TEXTURE2D(_DirtTex); SAMPLER(sampler_DirtTex);
        TEXTURE2D(_RockTex); SAMPLER(sampler_RockTex);
        TEXTURE2D(_CobbleTex); SAMPLER(sampler_CobbleTex);

        float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
        float vnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y);
        }
        // the blended ground colour at a world position (shared by the lit pass and the lightmapper's Meta pass)
        half3 TerrainAlbedo(float3 p, float3 n, half4 weights)
        {
            half3 g = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, p.xz / _Sizes.x).rgb * _GrassTint.rgb;
            half3 d = SAMPLE_TEXTURE2D(_DirtTex, sampler_DirtTex, p.xz / _Sizes.y).rgb * _DirtTint.rgb;
            half3 c = SAMPLE_TEXTURE2D(_CobbleTex, sampler_CobbleTex, p.xz / _Sizes.w).rgb * _CobbleTint.rgb;
            float3 tw = pow(abs(n), 4); tw /= (tw.x + tw.y + tw.z);
            half3 r = (SAMPLE_TEXTURE2D(_RockTex, sampler_RockTex, p.zy / _Sizes.z).rgb * tw.x +
                       SAMPLE_TEXTURE2D(_RockTex, sampler_RockTex, p.xz / _Sizes.z).rgb * tw.y +
                       SAMPLE_TEXTURE2D(_RockTex, sampler_RockTex, p.xy / _Sizes.z).rgb * tw.z) * _RockTint.rgb;
            // height blend: weight + layer luminance, keep only the top band
            half4 w = max(weights, 0);
            w /= max(w.r + w.g + w.b + w.a, 1e-4);
            half4 h = w + half4(Luminance(g), Luminance(d), Luminance(r), Luminance(c)) * 0.5 * saturate(w * 8);
            half top = max(max(h.r, h.g), max(h.b, h.a)) - _BlendSharpness;
            half4 b = max(h - top, 0); b /= max(b.r + b.g + b.b + b.a, 1e-4);
            half3 albedo = g * b.r + d * b.g + r * b.b + c * b.a;
            // macro variation (two octaves of value noise, metres)
            float m = vnoise(p.xz / _Macro.y) * 0.65 + vnoise(p.xz / (_Macro.y * 0.27)) * 0.35;
            return albedo * (1 + (m - 0.5) * 2 * _Macro.x);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 lightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 weights : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                float2 lightmapUV : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.weights = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.lightmapUV = v.lightmapUV * unity_LightmapST.xy + unity_LightmapST.zw;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                float3 p = i.positionWS;
                half3 albedo = TerrainAlbedo(p, n, i.weights);
            #if defined(LIGHTMAP_ON)
                half3 gi = SampleLightmap(i.lightmapUV, n);          // baked bounce light + sky (and AO)
                half4 shadowMask = SAMPLE_SHADOWMASK(i.lightmapUV);  // baked sun shadows beyond the shadow distance
            #else
                half3 gi = SampleSH(n);
                half4 shadowMask = half4(1, 1, 1, 1);
            #endif
                Light L = GetMainLight(TransformWorldToShadowCoord(p), p, shadowMask);
                half3 lit = albedo * (L.color * saturate(dot(n, L.direction)) * L.shadowAttenuation + gi);
                return half4(MixFog(lit, i.fogFactor), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A v) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A v) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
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
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half4 weights : TEXCOORD2; };
            V vert(A v)
            {
                V o; o.positionCS = UnityMetaVertexPosition(v.positionOS.xyz, v.uv1, v.uv2);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); o.weights = v.color;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UnityMetaInput m = (UnityMetaInput)0;
                m.Albedo = TerrainAlbedo(i.positionWS, normalize(i.normalWS), i.weights);
                return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
