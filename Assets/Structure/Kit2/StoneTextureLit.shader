// Textured stone with the same fixed sun-like light as "Structure/Stone Vertex Lit" (the kit meshes), so new masonry
// (annex, stage tiers, redesigned stairs) matches the kit and the splat's baked light instead of the scene's live sun.
// Texture x tint, box-projected UVs from Blender. Casts shadows (Lit's caster pass), receives none: cheap for Quest.
Shader "Structure/Stone Texture Lit"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _LightDir ("Light direction (world)", Vector) = (0.35, 0.85, 0.4, 0)
        _Ambient ("Ambient", Range(0,1)) = 0.72
        _Diffuse ("Diffuse", Range(0,1)) = 0.38
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; half4 _Tint; float4 _LightDir; half _Ambient; half _Diffuse;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 nrm : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half l : TEXCOORD1; half fog : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                float3 n = TransformObjectToWorldNormal(i.nrm);
                o.l = _Ambient + _Diffuse * saturate(dot(n, normalize(_LightDir.xyz))) - 0.08h * saturate(-n.y);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Tint.rgb * i.l;
                return half4(MixFog(c, i.fog), 1);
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
            // without this pass the meshes are missing from the depth texture when URP builds it with a depth-normals
            // prepass (SSAO etc.), and splats behind them then draw through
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
