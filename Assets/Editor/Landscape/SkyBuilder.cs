// Step 6 of the landscape: sky, far mountains, haze.
//   Tools > Landscape > Bake sky and far mountains   (also run at the end of Build hill blockout)
// - Sky: Hidden/Landscape/SkyBake paints a 4096x2048 equirectangular panorama once (gradient from the horizon haze
//   to the zenith, sun glow, soft cumulus). Saved to Assets/Landscape/Sky/sky_panorama.png and used through a
//   Skybox/Panoramic material, so the headset only samples a texture. Ambient light comes from it.
//   The previous skybox (TempleOvercastSky) is left untouched; set it back in Lighting > Environment to undo.
// - Far mountains: four rings of ridge silhouettes beyond the terrain (1.65-1.95 km), each one taller, paler and
//   bluer than the one in front, with misty valleys (vertex colours fade to the haze colour downwards).
//   Unlit (Landscape/Backdrop), about 33k tris in total, one draw call each.
// - Haze: the fog colour is the sky's horizon colour, so the hills fade into the mountains and sky with no seam.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SkyBuilder
{
    const string Dir = "Assets/Landscape/Sky";
    public static readonly Color Horizon = new Color(0.68f, 0.75f, 0.83f);   // = the scene fog colour (sRGB)
    static readonly Vector3 Centre = new Vector3(0f, 0f, 40f);
    const float EyeY = 2f, FarPlane = 2600f;

    // radius m, lowest and highest ridge angle seen from the terrace (deg), colour (sRGB), haze 0-1, ridge frequency
    static readonly (float r, float a0, float a1, Color col, float haze, float freq)[] Layers =
    {
        (1650f, 1.2f, 4.2f, new Color(0.36f, 0.46f, 0.45f), 0.45f, 3.2f),
        (1750f, 2.0f, 6.0f, new Color(0.45f, 0.54f, 0.60f), 0.60f, 2.6f),
        (1850f, 2.8f, 7.8f, new Color(0.54f, 0.62f, 0.71f), 0.74f, 2.1f),
        (1950f, 3.4f, 9.4f, new Color(0.62f, 0.69f, 0.79f), 0.85f, 1.7f),
    };

    [MenuItem("Tools/Landscape/Bake sky and far mountains")]
    static void Menu() => Debug.Log(Build());

    public static string Build()
    {
        Directory.CreateDirectory(Dir);
        var sunGo = GameObject.Find("Sun (overcast)");
        var sun = sunGo ? -sunGo.transform.forward : new Vector3(0f, 0.8f, 0.6f).normalized;

        // 1. sky panorama
        var bake = new Material(Shader.Find("Hidden/Landscape/SkyBake"));
        bake.SetVector("_SunDir", sun); bake.SetColor("_Horizon", Horizon);
        const int W = 4096, H = 2048;
        var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(W, H, RenderTextureFormat.ARGB32, 0) { sRGB = true });
        Graphics.Blit(null, rt, bake);
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(bake);
        var horizonPx = tex.GetPixel(W / 4, H / 2 + 4);
        string png = $"{Dir}/sky_panorama.png";
        File.WriteAllBytes(png, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(png);
        imp.sRGBTexture = true; imp.mipmapEnabled = false; imp.wrapModeU = TextureWrapMode.Repeat; imp.wrapModeV = TextureWrapMode.Clamp;
        imp.maxTextureSize = 4096; imp.textureCompression = TextureImporterCompression.CompressedHQ; imp.npotScale = TextureImporterNPOTScale.None;
        imp.SaveAndReimport();
        var skyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(png);

        string matPath = $"{Dir}/SkyPanorama.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!sky) { sky = new Material(Shader.Find("Skybox/Panoramic")) { name = "SkyPanorama" }; AssetDatabase.CreateAsset(sky, matPath); }
        sky.SetTexture("_MainTex", skyTex); sky.SetFloat("_Mapping", 1); sky.SetFloat("_ImageType", 0); sky.SetFloat("_Exposure", 1f);
        sky.SetFloat("_Rotation", 0f); sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox; RenderSettings.ambientIntensity = 1f;
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
        RenderSettings.fogColor = Horizon;
        DynamicGI.UpdateEnvironment();

        // 2. far mountains
        var root = GameObject.Find("Landscape");
        if (!root) root = new GameObject("Landscape");
        var old = root.transform.Find("Backdrop (far mountains)"); if (old) Object.DestroyImmediate(old.gameObject);
        var bd = new GameObject("Backdrop (far mountains)"); bd.transform.SetParent(root.transform, false);
        var mat = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/Backdrop.mat");
        if (!mat) { mat = new Material(Shader.Find("Landscape/Backdrop")) { name = "Backdrop" }; AssetDatabase.CreateAsset(mat, $"{Dir}/Backdrop.mat"); }
        mat.shader = Shader.Find("Landscape/Backdrop"); mat.enableInstancing = true; EditorUtility.SetDirty(mat);
        int tris = 0;
        for (int li = 0; li < Layers.Length; li++)
        {
            var L = Layers[li]; const int N = 1024;
            // ridge profile: broad rolling base + one ridged octave for crests + a little detail, then smoothed
            var raw = new float[N];
            for (int j = 0; j < N; j++)
            {
                float th = j / (float)N * Mathf.PI * 2f, c = Mathf.Cos(th), s = Mathf.Sin(th);
                float P(float f, float o) => Mathf.PerlinNoise(31.7f * (li + 1) + o + c * f, 17.3f * (li + 1) + o + s * f);
                float ridge = 1f - Mathf.Abs(2f * P(L.freq * 2.2f, 5f) - 1f);
                raw[j] = Mathf.Clamp01((0.62f * P(L.freq, 0f) + 0.28f * ridge * ridge + 0.10f * P(L.freq * 6f, 9f) - 0.18f) * 1.45f);
            }
            var h = new float[N];
            for (int j = 0; j < N; j++)
            {
                float m = 0; for (int k = -3; k <= 3; k++) m += raw[(j + k + N) % N]; m /= 7f;
                h[j] = EyeY + Mathf.Tan(Mathf.Lerp(L.a0, L.a1, Mathf.Pow(m, 1.15f)) * Mathf.Deg2Rad) * L.r;
            }
            // shading from the slope along the ridge (sunlit vs shaded faces), smoothed so columns don't stripe
            var shadeRaw = new float[N];
            for (int j = 0; j < N; j++)
            {
                float th = j / (float)N * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Sin(th), 0f, Mathf.Cos(th)); var t = new Vector3(Mathf.Cos(th), 0f, -Mathf.Sin(th));
                float slope = (h[(j + 2) % N] - h[(j + N - 2) % N]) / (4f * Mathf.PI * 2f * L.r / N);
                var nrm = (-d * 0.8f + Vector3.up * 0.6f - t * slope * 2f).normalized;
                shadeRaw[j] = Mathf.Clamp(0.9f + 0.18f * Vector3.Dot(nrm, sun), 0.78f, 1.06f);
            }
            const int Rows = 5;   // top, then four steps down into the valley haze
            float[] rowT = { 0f, 0.12f, 0.35f, 0.7f, 1f }; float[] rowHaze = { 0f, 0.22f, 0.55f, 0.85f, 1f };
            var verts = new Vector3[N * Rows]; var cols = new Color[N * Rows]; var idx = new int[N * (Rows - 1) * 6];
            for (int j = 0; j < N; j++)
            {
                float th = j / (float)N * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Sin(th), 0f, Mathf.Cos(th));
                float shade = 0; for (int k = -6; k <= 6; k++) shade += shadeRaw[(j + k + N) % N]; shade /= 13f;
                var p = Centre + d * L.r;
                var cTop = Color.Lerp(L.col * shade, Horizon, L.haze); cTop.a = 1;
                for (int r = 0; r < Rows; r++)
                {
                    float y = r == Rows - 1 ? -500f : Mathf.Lerp(h[j], EyeY - 0.004f * L.r, rowT[r]);
                    verts[j * Rows + r] = new Vector3(p.x, y, p.z);
                    var c = Color.Lerp(cTop, Horizon, rowHaze[r]); c.a = 1; cols[j * Rows + r] = c;
                }
                int jn = (j + 1) % N;
                for (int r = 0; r < Rows - 1; r++)
                {
                    int a = j * Rows + r, b = jn * Rows + r, k = (j * (Rows - 1) + r) * 6;
                    idx[k] = a; idx[k + 1] = b; idx[k + 2] = a + 1; idx[k + 3] = b; idx[k + 4] = b + 1; idx[k + 5] = a + 1;
                }
            }
            var mesh = new Mesh { name = $"far_mountains_{li + 1}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.colors = cols; mesh.triangles = idx; mesh.RecalculateBounds();
            string mp = $"{Dir}/{mesh.name}.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
            var go = new GameObject($"Range {li + 1} ({L.r / 1000f:F2} km)"); go.transform.SetParent(bd.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            tris += idx.Length / 3;
        }
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (cam.farClipPlane < FarPlane) { cam.farClipPlane = FarPlane; EditorUtility.SetDirty(cam); }

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        return $"sky: {W}x{H} panorama baked (horizon pixel {horizonPx}, fog colour {Horizon}), skybox + ambient from it; " +
               $"far mountains: {Layers.Length} ranges at {Layers[0].r / 1000f:F2}-{Layers[Layers.Length - 1].r / 1000f:F2} km, {tris / 1000}k tris; camera far planes {FarPlane} m";
    }
}
