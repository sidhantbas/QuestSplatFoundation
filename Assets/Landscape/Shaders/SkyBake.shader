// Editor-only: paints the sky into an equirectangular panorama (Skybox/Panoramic layout) once, so the headset only
// samples a texture. Soft gradient from the horizon haze (= the scene fog colour, so hills fade into the sky
// without a seam) to a clear zenith, a glow round the sun, and soft fair-weather cumulus with a lit side and a
// shaded base, thinning towards the horizon. Drawn with Graphics.Blit by SkyBuilder.
Shader "Hidden/Landscape/SkyBake"
{
    Properties
    {
        _SunDir ("Direction to the sun", Vector) = (0, 0.8, 0.6, 0)
        _Horizon ("Horizon haze (sRGB)", Color) = (0.68, 0.75, 0.83, 1)
        _Zenith ("Zenith (sRGB)", Color) = (0.30, 0.50, 0.80, 1)
        _SunColor ("Sun glow (sRGB)", Color) = (1, 0.93, 0.80, 1)
        _Cloud ("Clouds (coverage, softness, scale, seed)", Vector) = (0.30, 0.16, 1.1, 7)
        _CloudLit ("Cloud lit (sRGB)", Color) = (0.98, 0.97, 0.95, 1)
        _CloudShade ("Cloud shade (sRGB)", Color) = (0.62, 0.67, 0.76, 1)
    }
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _SunDir, _Cloud;
            float4 _Horizon, _Zenith, _SunColor, _CloudLit, _CloudShade;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(appdata_img v) { V o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            float fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 7; k++) { s += a * vnoise(p); p = p * 2.03 + 17.1; a *= 0.5; } return s; }
            float3 lin(float3 c) { return GammaToLinearSpace(c); }

            float4 frag(V i) : SV_Target
            {
                // inverse of Skybox/Panoramic: u = 0.5 - atan2(z, x) / 2pi, v = 1 - acos(y) / pi
                float lon = (0.5 - i.uv.x) * 2 * UNITY_PI, lat = (1 - i.uv.y) * UNITY_PI;
                float3 d = float3(sin(lat) * cos(lon), cos(lat), sin(lat) * sin(lon));
                float3 sun = normalize(_SunDir.xyz);
                float y = d.y;
                float3 hor = lin(_Horizon.rgb), zen = lin(_Zenith.rgb);
                float3 sky = lerp(hor, zen, pow(saturate(y), 0.5));
                sky = lerp(sky, hor, saturate(1 - y * 9) * 0.6);              // thicker haze band at the horizon
                if (y < 0) sky = hor * (1 - saturate(-y * 3) * 0.12);            // below the horizon: haze
                float mu = saturate(dot(d, sun));
                float3 sc = lin(_SunColor.rgb);
                sky += sc * (0.06 * pow(mu, 6) + 0.18 * pow(mu, 48) + 2.0 * smoothstep(0.9993, 0.9997, mu));

                // clouds on a flat layer: project the direction onto it
                if (y > 0.015)
                {
                    float2 p = d.xz / (y + 0.06) * _Cloud.z + _Cloud.w * 3.1;
                    float2 warp = float2(fbm(p * 0.5 + 3.7), fbm(p * 0.5 + 9.2));
                    float n = fbm(p + warp * 0.6);
                    float cov = smoothstep(1 - _Cloud.x - _Cloud.y, 1 - _Cloud.x + _Cloud.y, n);
                    float n2 = fbm(p + warp * 0.6 + sun.xz * 0.35);                    // towards the sun: self-shadow
                    float lit = saturate(0.55 + (n - n2) * 4.0);
                    float base = saturate((n - (1 - _Cloud.x)) * 2.5);                 // thick parts darker underneath
                    float3 cc = lerp(lin(_CloudLit.rgb), lin(_CloudShade.rgb), saturate(1 - lit + base * 0.5));
                    cc += sc * pow(mu, 8) * 0.35;                                       // silver lining near the sun
                    float fade = smoothstep(0.015, 0.22, y);                           // thin out towards the horizon
                    sky = lerp(sky, lerp(hor, cc, fade * 0.85 + 0.15), cov * fade);
                }
                return float4(LinearToGammaSpace(max(sky, 0)), 1);   // the panorama is stored as sRGB bytes
            }
            ENDCG
        }
    }
}
