#if UNITY_EDITOR
// Hybrid temple, Stage 3: matte limestone materials matched to what the splat actually shows, + lighting/fog for mixing.
//   Tools > Hybrid Temple > 3a Make limestone materials   tileable micro-normal + cavity AO (generated, 512 px, periodic
//       value-noise fBm), one URP Lit material per blockout mesh (Smoothness 0.15, Metallic 0, opaque queue 2000)
//   Tools > Hybrid Temple > 3b Match colours to splat     CLOSED LOOP per mesh, 4 iterations:
//       target   = median colour of the RENDERED splat inside the screen silhouette of a reference box of good stone
//                  (the stored SH colours are not what is displayed: e.g. pier DC reads 30/24/21 but renders light)
//       measured = median colour of the lit mesh alone (same lights, sky ambient, the temple shadow proxy as caster)
//       base colour (linear) *= target / measured, per channel. Renders without post-processing, so both are compared
//       in the same space. Residual per mesh is reported (sRGB 0-255 distance).
//       Exception: the plaza slab and the stage + steps copy (stage: matching the pier splat gave a dark khaki that
//       clashed with the plaza seen from above; the stage splat itself is a smear, so there is no stage target).
//       Plaza: the Landscape "Paving" material (the paving crosses the slab plane; the
//       plaza splat was cleaned away), so plaza = one continuous surface.
//   Tools > Hybrid Temple > 3c Lighting for mixing         overcast lighting kept (the sun fit from splat shading was
//       rejected: rmse 0.188 vs 0.191 with no sun, i.e. the capture was overcast), shadow strength 0.5, and fog pushed
//       past the temple (splats are never fogged; fog on meshes only would open a seam at distance)
//   Tools > Hybrid Temple > Gate 3 seam renders            stage / attic / colonnade views, blockout on vs off -> docs/screenshots/hybrid-gates/
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GaussianSplatting.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;

public static class HybridStage3Materials
{
    const string Dir = "Assets/Materials/Hybrid";
    const string NormalPath = Dir + "/limestone_micro_normal.png", AoPath = Dir + "/limestone_micro_ao.png";
    const string GateDir = "docs/screenshots/hybrid-gates";
    const int MaskLayer = 30, SplatLayer = 29;

    // reference stone (world boxes) and player-like views, per blockout mesh
    struct Ref { public string mesh; public Bounds box; public Vector3[] views; public bool paving; }
    static Bounds B(Vector3 min, Vector3 max) { var b = new Bounds(); b.SetMinMax(min, max); return b; }
    static readonly Ref[] Refs =
    {
        new Ref { mesh = "PB colonnade deck L", box = B(new Vector3(-30f, 0.45f, -2.5f), new Vector3(-12f, 0.95f, 4.5f)), views = new[] { new Vector3(-21f, 1.7f, 9f), new Vector3(-14f, 1.7f, 7f) } },
        new Ref { mesh = "PB colonnade deck R", box = B(new Vector3(12f, 0.55f, -2.5f), new Vector3(30f, 1.05f, 4.5f)), views = new[] { new Vector3(21f, 1.7f, 9f), new Vector3(14f, 1.7f, 7f) } },
        new Ref { mesh = "PB plaza floor slab", paving = true, box = B(new Vector3(-30f, -0.6f, 5f), new Vector3(-12f, 0.8f, 8.4f)), views = new[] { new Vector3(-21f, 1.7f, 13f), new Vector3(-16f, 1.7f, 12f) } },
        new Ref { mesh = "PB stage deck + front steps", paving = true, box = B(new Vector3(8f, 1.5f, -1f), new Vector3(11.5f, 8f, 4f)), views = new[] { new Vector3(2f, 1.7f, 16f), new Vector3(6f, 1.7f, 12f) } },
        new Ref { mesh = "PB attic + roof cap", box = B(new Vector3(-10.8f, 19.1f, -6.4f), new Vector3(10.8f, 23.5f, 6.1f)), views = new[] { new Vector3(0f, 1.7f, 26f), new Vector3(-12f, 1.7f, 24f) } },
    };

    // ---------- 3a ----------
    static float Hash(int x, int y, int seed) { unchecked { int h = x * 374761393 + y * 668265263 + seed * 69069; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
    static float ValueNoise(float x, float y, int period, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y); float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        int X0 = ((x0 % period) + period) % period, Y0 = ((y0 % period) + period) % period, X1 = (X0 + 1) % period, Y1 = (Y0 + 1) % period;
        return Mathf.Lerp(Mathf.Lerp(Hash(X0, Y0, seed), Hash(X1, Y0, seed), fx), Mathf.Lerp(Hash(X0, Y1, seed), Hash(X1, Y1, seed), fx), fy);
    }

    static void MakeTextures()
    {
        const int N = 512; var h = new float[N, N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float v = 0, amp = 0.5f; int period = 8;
            for (int o = 0; o < 6; o++) { v += amp * ValueNoise(x * period / (float)N, y * period / (float)N, period, 17 + o); amp *= 0.5f; period *= 2; }
            h[x, y] = v;
        }
        var nTex = new Texture2D(N, N, TextureFormat.RGB24, false, true); var aTex = new Texture2D(N, N, TextureFormat.RGB24, false, true);
        const float strength = 6f;
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float dx = (h[(x + 1) % N, y] - h[(x - 1 + N) % N, y]) * strength, dy = (h[x, (y + 1) % N] - h[x, (y - 1 + N) % N]) * strength;
            var n = new Vector3(-dx, -dy, 1f).normalized; nTex.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f));
            float avg = 0; for (int k = -3; k <= 3; k++) avg += h[(x + k + N) % N, y] + h[x, (y + k + N) % N]; avg /= 14f;
            float ao = Mathf.Clamp01(1f - 2.5f * Mathf.Max(0f, avg - h[x, y])); aTex.SetPixel(x, y, new Color(ao, ao, ao));
        }
        Directory.CreateDirectory(Dir);
        File.WriteAllBytes(NormalPath, nTex.EncodeToPNG()); File.WriteAllBytes(AoPath, aTex.EncodeToPNG());
        AssetDatabase.ImportAsset(NormalPath); AssetDatabase.ImportAsset(AoPath);
        var ni = (TextureImporter)AssetImporter.GetAtPath(NormalPath); ni.textureType = TextureImporterType.NormalMap; ni.wrapMode = TextureWrapMode.Repeat; ni.maxTextureSize = 512; ni.SaveAndReimport();
        var ai = (TextureImporter)AssetImporter.GetAtPath(AoPath); ai.sRGBTexture = false; ai.wrapMode = TextureWrapMode.Repeat; ai.maxTextureSize = 512; ai.SaveAndReimport();
    }

    static string MatPath(string mesh) => $"{Dir}/HybridStone_{mesh.Replace("PB ", "").Replace(" + ", "_").Replace(" ", "_")}.mat";

    [MenuItem("Tools/Hybrid Temple/3a Make limestone materials")]
    public static string MakeMaterials()
    {
        if (!File.Exists(NormalPath) || !File.Exists(AoPath)) MakeTextures();
        var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath); var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(AoPath);
        var sb = new System.Text.StringBuilder();
        foreach (var r in Refs)
        {
            var go = GameObject.Find(r.mesh); if (!go) { sb.AppendLine("missing " + r.mesh); continue; }
            var path = MatPath(r.mesh); var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (r.paving)
            {   // the plaza splat was cleaned away; the Landscape paving (hill_tile, "Paving") already shows the plaza and the
                // raised round platform, crossing the slab plane -> same material on the slab = one continuous surface
                var pav = GameObject.Find("hill_tile_192_192")?.GetComponent<MeshRenderer>()?.sharedMaterial;
                if (pav) { AssetDatabase.DeleteAsset(path); m = new Material(pav) { renderQueue = (int)RenderQueue.Geometry }; AssetDatabase.CreateAsset(m, path);
                           go.GetComponent<MeshRenderer>().sharedMaterial = m; sb.AppendLine($"{r.mesh} -> {path} (copy of Paving)"); continue; }
            }
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(208 / 255f, 198 / 255f, 178 / 255f));
            m.SetFloat("_Smoothness", 0.15f); m.SetFloat("_Metallic", 0f); m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 0.6f); m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_OcclusionMap", ao); m.SetFloat("_OcclusionStrength", 0.6f); m.EnableKeyword("_OCCLUSIONMAP");
            m.SetTextureScale("_BaseMap", new Vector2(2f, 2f));                     // ProBuilder UVs are ~1 per metre -> 0.5 m micro tile
            m.renderQueue = (int)RenderQueue.Geometry; EditorUtility.SetDirty(m);
            go.GetComponent<MeshRenderer>().sharedMaterial = m; sb.AppendLine($"{r.mesh} -> {path}");
        }
        AssetDatabase.SaveAssets(); return sb.ToString();
    }

    // ---------- 3b ----------
    static Color MedianLinear(Texture2D colour, Texture2D mask, float minLum)
    {
        var c = colour.GetPixels(); var k = mask.GetPixels(); var rs = new List<float>(); var gs = new List<float>(); var bs = new List<float>();
        for (int i = 0; i < c.Length; i++)
        {
            if (k[i].r < 0.5f) continue; var p = c[i]; if (p.r + p.g + p.b < minLum * 3f) continue;
            rs.Add(Mathf.GammaToLinearSpace(p.r)); gs.Add(Mathf.GammaToLinearSpace(p.g)); bs.Add(Mathf.GammaToLinearSpace(p.b));
        }
        if (rs.Count < 200) return new Color(-1, -1, -1);
        float Med(List<float> l) { l.Sort(); return l[l.Count / 2]; }
        return new Color(Med(rs), Med(gs), Med(bs));
    }

    static Texture2D Shot(Camera cam, RenderTexture rt)
    {
        for (int i = 0; i < 2; i++) cam.Render();
        RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); RenderTexture.active = null; return t;
    }

    [MenuItem("Tools/Hybrid Temple/3b Match colours to splat")]
    public static string MatchColours()
    {
        var splats = Object.FindObjectsByType<GaussianSplatRenderer>(FindObjectsSortMode.None);
        if (splats.Any(s => s.isLoading)) return "splats still loading: run again";
        var proxy = GameObject.Find("Temple shadow (splat-derived, never drawn)");
        var unlit = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.white };
        var camGo = new GameObject("MATCH cam") { hideFlags = HideFlags.DontSave }; var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 60; cam.nearClipPlane = 0.05f; cam.farClipPlane = 600; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        var rt = new RenderTexture(640, 360, 24); cam.targetTexture = rt;
        var opac = splats.ToDictionary(s => s, s => s.m_OpacityScale); var layers = splats.ToDictionary(s => s, s => s.gameObject.layer);
        int proxyLayer = proxy ? proxy.layer : 0; var sb = new System.Text.StringBuilder("mesh | target sRGB | final mesh sRGB | residual (0-255 distance) | base colour sRGB\n");
        var results = new Dictionary<string, Color>();
        try
        {
            foreach (var s in splats) s.gameObject.layer = SplatLayer;
            foreach (var r in Refs)
            {
                if (r.paving) { sb.AppendLine($"{r.mesh} | uses the Landscape Paving material (no colour loop)"); continue; }
                var go = GameObject.Find(r.mesh); if (!go) continue; var mr = go.GetComponent<MeshRenderer>(); var mat = mr.sharedMaterial; int goLayer = go.layer;
                // target: rendered splat inside the silhouette of the reference box
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.hideFlags = HideFlags.DontSave; Object.DestroyImmediate(box.GetComponent<Collider>());
                box.transform.position = r.box.center; box.transform.localScale = r.box.size; box.layer = MaskLayer; box.GetComponent<MeshRenderer>().sharedMaterial = unlit;
                var tgts = new List<Color>();
                foreach (var v in r.views)
                {
                    camGo.transform.position = v; camGo.transform.LookAt(r.box.center);
                    foreach (var s in splats) s.m_OpacityScale = 0f; cam.cullingMask = 1 << MaskLayer; var mask = Shot(cam, rt);
                    foreach (var s in splats) s.m_OpacityScale = opac[s]; box.SetActive(false); cam.cullingMask = 1 << SplatLayer; var col = Shot(cam, rt); box.SetActive(true);
                    var t = MedianLinear(col, mask, 0.03f); if (t.r >= 0) tgts.Add(t);
                    Object.DestroyImmediate(mask); Object.DestroyImmediate(col);
                }
                Object.DestroyImmediate(box);
                if (tgts.Count == 0) { sb.AppendLine($"{r.mesh} | no splat pixels in reference box: skipped"); continue; }
                var target = new Color(tgts.Average(c => c.r), tgts.Average(c => c.g), tgts.Average(c => c.b));
                // closed loop on the lit mesh alone
                go.layer = MaskLayer; if (proxy) proxy.layer = MaskLayer; foreach (var s in splats) s.m_OpacityScale = 0f; cam.cullingMask = 1 << MaskLayer;
                Color meas = Color.black;
                for (int it = 0; it < 4; it++)
                {
                    var ms = new List<Color>();
                    foreach (var v in r.views)
                    {
                        camGo.transform.position = v; camGo.transform.LookAt(mr.bounds.ClosestPoint(v) * 0.5f + mr.bounds.center * 0.5f);
                        var lit = Shot(cam, rt); mr.sharedMaterial = unlit; var mask = Shot(cam, rt); mr.sharedMaterial = mat;
                        var mm = MedianLinear(lit, mask, 0.0f); if (mm.r >= 0) ms.Add(mm); Object.DestroyImmediate(lit); Object.DestroyImmediate(mask);
                    }
                    if (ms.Count == 0) break;
                    meas = new Color(ms.Average(c => c.r), ms.Average(c => c.g), ms.Average(c => c.b));
                    if (it == 3) break;
                    var bc = mat.GetColor("_BaseColor").linear;
                    bc = new Color(Mathf.Clamp(bc.r * target.r / Mathf.Max(meas.r, 1e-4f), 0.02f, 1f), Mathf.Clamp(bc.g * target.g / Mathf.Max(meas.g, 1e-4f), 0.02f, 1f), Mathf.Clamp(bc.b * target.b / Mathf.Max(meas.b, 1e-4f), 0.02f, 1f));
                    mat.SetColor("_BaseColor", bc.gamma); EditorUtility.SetDirty(mat);
                }
                go.layer = goLayer; if (proxy) proxy.layer = proxyLayer; foreach (var s in splats) s.m_OpacityScale = opac[s];
                Color32 T = target.gamma, M = meas.gamma, BC = mat.GetColor("_BaseColor");
                float res = Mathf.Sqrt((T.r - M.r) * (T.r - M.r) + (T.g - M.g) * (T.g - M.g) + (T.b - M.b) * (T.b - M.b));
                sb.AppendLine($"{r.mesh} | {T.r},{T.g},{T.b} | {M.r},{M.g},{M.b} | {res:0.0} | {BC.r},{BC.g},{BC.b}");
            }
        }
        finally
        {
            foreach (var s in splats) { s.gameObject.layer = layers[s]; s.m_OpacityScale = opac[s]; }
            if (proxy) proxy.layer = proxyLayer;
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(camGo); Object.DestroyImmediate(unlit);
            AssetDatabase.SaveAssets();
        }
        return sb.ToString();
    }

    // ---------- 3c ----------
    [MenuItem("Tools/Hybrid Temple/3c Lighting for mixing")]
    public static string Lighting()
    {
        var sun = GameObject.Find("Sun (overcast)")?.GetComponent<Light>(); var sb = new System.Text.StringBuilder();
        if (sun) { Undo.RecordObject(sun, "sun"); sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.5f; sb.AppendLine($"sun kept at {sun.transform.eulerAngles} (overcast capture: no reliable sun direction), shadow strength 0.5"); }
        sb.AppendLine($"fog before: {RenderSettings.fog} {RenderSettings.fogMode} density {RenderSettings.fogDensity} start {RenderSettings.fogStartDistance} end {RenderSettings.fogEndDistance}");
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = Mathf.Max(RenderSettings.fogStartDistance, 120f); RenderSettings.fogEndDistance = Mathf.Max(RenderSettings.fogEndDistance, 900f);
        sb.AppendLine("fog now: linear, starts >= 120 m (nothing inside the temple area is fogged, the far landscape still hazes)");
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        return sb.ToString();
    }

    // ---------- Gate 3 ----------
    [MenuItem("Tools/Hybrid Temple/Gate 3 seam renders")]
    public static string Gate3()
    {
        Directory.CreateDirectory(GateDir);
        var group = GameObject.Find("ProBuilder blockout (Stage 2)");
        var camGo = new GameObject("GATE3 cam") { hideFlags = HideFlags.DontSave }; var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 65; cam.nearClipPlane = 0.05f; cam.farClipPlane = 900;
        var rt = new RenderTexture(960, 540, 24); cam.targetTexture = rt; var files = new List<string>();
        var views = new (Vector3 p, Vector3 l, string n)[] { (new Vector3(-3f, 1.7f, 13f), new Vector3(0f, 2.5f, 2f), "stage"), (new Vector3(4f, 1.7f, 24f), new Vector3(0f, 21f, 0f), "attic"),
                                                             (new Vector3(-19f, 1.7f, 8.5f), new Vector3(-22f, 1.5f, 1f), "colonnade"), (new Vector3(0f, 1.7f, 30f), new Vector3(0f, 6f, 0f), "plaza") };
        foreach (var v in views) foreach (var on in new[] { true, false })
        {
            if (group) group.SetActive(on); camGo.transform.position = v.p; camGo.transform.LookAt(v.l);
            var t = Shot(cam, rt); var f = $"{GateDir}/gate3_{v.n}_{(on ? "meshes" : "splat_only")}.png"; File.WriteAllBytes(f, t.EncodeToPNG()); files.Add(f); Object.DestroyImmediate(t);
        }
        if (group) group.SetActive(true); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(camGo);
        return string.Join("\n", files);
    }
}
#endif
