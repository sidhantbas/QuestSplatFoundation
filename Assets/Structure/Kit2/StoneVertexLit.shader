// Stone colour from the vertex (sampled from the splat), lit by one fixed sun-like direction so mouldings, balusters
// and step edges read. No textures, no real-time lights, no shadows: cheap enough for Quest.
Shader "Structure/Stone Vertex Lit"
{
    Properties
    {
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint; float4 _LightDir; half _Ambient; half _Diffuse;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 nrm : NORMAL; half4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; half3 col : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = TransformObjectToHClip(i.pos.xyz);
                float3 n = TransformObjectToWorldNormal(i.nrm);
                half l = _Ambient + _Diffuse * saturate(dot(n, normalize(_LightDir.xyz))) - 0.08h * saturate(-n.y);
                half3 c = i.col.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                c = SRGBToLinear(c);                       // vertex colours are stored as sRGB bytes (like the photos)
                #endif
                o.col = c * _Tint.rgb * l;
                return o;
            }
            half4 frag (V i) : SV_Target { return half4(i.col, 1); }
            ENDHLSL
        }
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
