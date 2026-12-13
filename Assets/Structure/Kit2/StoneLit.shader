// "Structure/Stone Lit": the shader for every temple mesh (columns, entablature, balustrade, stairs, roof caps, annex,
// stage tiers). Replaces the fixed-light "Stone Texture Lit" / "Stone Vertex Lit" look with real lighting that still
// sits with the splat (whose light is baked into its colours from overcast photos):
//   - the scene's sun (direction, colour, realtime shadows softened by _ShadowStrength) with wrapped diffuse, so the
//     side away from the sun stays readable stone instead of going black
//   - sky light from the scene's light probes / ambient (SampleSH) plus a sky-ground hemisphere term
//   - optional normal map (block joints and tooling catch the light), a soft stone sheen and a faint rim
//   - one palette: with _Unify = 1 the surface takes _StoneColor and the texture / splat colours only give light-dark
//     detail (their luminance relative to _DetailMean, scaled by _DetailAmount), so every part of the temple is the
//     same stone however different its sources; _Unify = 0 is plain texture x tint (wood, iron accents)
//   - texture x tint, or splat-sampled vertex colours (_VERTEXCOLOR, the kit meshes), then _Exposure
// No fog (the splat has none). One light, one shadow tap: cheap enough for Quest.
Shader "Structure/Stone Lit"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _StoneColor ("Palette colour", Color) = (0.816, 0.776, 0.698, 1)
        _Unify ("Use palette colour (0 = texture colour x tint)", Range(0, 1)) = 1
        _DetailMean ("Source mean luminance (linear)", Float) = 0.2
        _DetailAmount ("Detail from the source", Range(0, 2)) = 1
        [Toggle(_VERTEXCOLOR)] _UseVertexColor ("Use vertex colour (splat-sampled)", Float) = 0
        [Toggle(_NORMALMAP)] _UseNormalMap ("Use normal map", Float) = 0
        [Normal] _BumpMap ("Normal map", 2D) = "bump" {}
        _BumpScale ("Normal strength", Range(0, 2)) = 0.8
        _Exposure ("Exposure", Range(0.5, 2.5)) = 1.0
        _SunStrength ("Sun", Range(0, 2)) = 0.85
        _Wrap ("Light wrap", Range(0, 1)) = 0.45
        _ShadowStrength ("Shadow strength", Range(0, 1)) = 0.55
        _SkyColor ("Sky light", Color) = (0.80, 0.84, 0.90, 1)
        _GroundColor ("Ground bounce", Color) = (0.62, 0.58, 0.52, 1)
        _Hemi ("Hemisphere light", Range(0, 2)) = 0.55
        _Ambient ("Probe ambient", Range(0, 2)) = 0.6
        _Spec ("Sheen", Range(0, 1)) = 0.08
        _Gloss ("Sheen tightness", Range(2, 64)) = 12
        _Rim ("Rim", Range(0, 1)) = 0.08
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma shader_feature_local _VERTEXCOLOR
            #pragma shader_feature_local _NORMALMAP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; float4 _BumpMap_ST; half4 _Tint; half4 _StoneColor; half _Unify; half _DetailMean; half _DetailAmount; half _UseVertexColor; half _UseNormalMap; half _BumpScale;
                half _Exposure; half _SunStrength; half _Wrap; half _ShadowStrength; half4 _SkyColor; half4 _GroundColor;
                half _Hemi; half _Ambient; half _Spec; half _Gloss; half _Rim;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 nrm : NORMAL; float4 tan : TANGENT; float2 uv : TEXCOORD0; half4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V
            {
                float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; half3 nWS : TEXCOORD2;
                #if defined(_NORMALMAP)
                half4 tWS : TEXCOORD3;
                #endif
                half3 col : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            V vert (A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(i.pos.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(i.nrm, i.tan);
                o.pos = p.positionCS; o.posWS = p.positionWS; o.nWS = n.normalWS; o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                #if defined(_NORMALMAP)
                o.tWS = half4(n.tangentWS, i.tan.w * GetOddNegativeScale());
                #endif
                half3 c = 1;
                #if defined(_VERTEXCOLOR)
                c = i.col.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                c = SRGBToLinear(c);                                  // splat-sampled colours are stored as sRGB bytes
                #endif
                #endif
                o.col = c;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 src = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * i.col;
                half d = clamp(1.0h + (Luminance(src) / max(_DetailMean, 1e-3h) - 1.0h) * _DetailAmount, 0.35h, 1.6h);
                half3 albedo = lerp(src * _Tint.rgb, _StoneColor.rgb * d, _Unify);
                half3 N = normalize(i.nWS);
                #if defined(_NORMALMAP)
                half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 T = normalize(i.tWS.xyz); half3 B = cross(N, T) * i.tWS.w;
                N = normalize(tn.x * T + tn.y * B + tn.z * N);
                #endif
                half3 Vd = normalize(GetWorldSpaceViewDir(i.posWS));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.posWS));
                half shadow = lerp(1.0h, sun.shadowAttenuation, _ShadowStrength);
                half ndl = dot(N, sun.direction);
                half wrap = saturate((ndl + _Wrap) / (1.0h + _Wrap));
                half3 direct = sun.color * (wrap * shadow * _SunStrength);
                half3 hemi = lerp(_GroundColor.rgb, _SkyColor.rgb, N.y * 0.5h + 0.5h) * _Hemi;
                half3 probe = max(SampleSH(N), 0) * _Ambient;
                half3 ambient = (hemi + probe) * (1.0h - 0.12h * saturate(-N.y));        // undersides a touch darker
                half3 H = normalize(sun.direction + Vd);
                half sheen = pow(saturate(dot(N, H)), _Gloss) * _Spec * shadow * saturate(ndl * 4.0h);
                half rim = pow(1.0h - saturate(dot(N, Vd)), 4.0h) * _Rim;
                half3 c = albedo * (direct + ambient) + sun.color * sheen + ambient * albedo * rim;
                return half4(c * _Exposure, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.pos = TransformObjectToHClip(i.pos.xyz); return o; }
            half4 frag (V i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            // keeps the meshes in the depth texture when URP renders a depth-normals prepass (else splats draw through)
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 pos : POSITION; float3 nrm : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 n : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.pos = TransformObjectToHClip(i.pos.xyz); o.n = TransformObjectToWorldNormal(i.nrm); return o; }
            half4 frag (V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
}
