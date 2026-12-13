// Step 7 of the landscape: baked lighting.
//   Tools > Landscape > Prepare lighting   (also run at the end of Build hill blockout; quick)
//   Tools > Landscape > Bake lighting      (prepare + bake in the background; minutes)
// Mode: Distance Shadowmask. Near the player (inside the URP shadow distance) the sun's shadows stay realtime, so the
// guide, the playground props and the grass are shadowed correctly; beyond it the sun's shadows come from the baked
// shadowmask. Bounce light and sky light are baked everywhere (lightmaps for the ground and walls, light probes for
// everything that moves or is small), with ambient occlusion in the lightmaps for contact shading.
// - Lightmapped: terrain tiles (planar lightmap UVs; texel density falls off with distance from the hill), the
//   terrace wall + stairs, the path walls / fences / lamps (lightmap UVs unwrapped here).
// - Light probes: rocks, trees, bushes, the planting bed, the guide, playground props, the meadow grass. The probe
//   group is generated: a grid over the hill (denser near the path and terrace), the terrace, and every tree.
// - The temple is a splat, so it casts no shadow by itself. A shadow-only stand-in voxelised from the splat
//   (pipeline/landscape/temple_shadow_proxy.py -> Lighting/temple_shadow_proxy.bytes) casts its shadow, baked and
//   realtime. It is never drawn (Shadows Only; a normal caster only while baking, because the GPU lightmapper skips
//   Shadows Only renderers).
// - Lamp lights are baked (warm pools of light on the path), without shadows (the light sits inside the lantern).
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class LightingBuilder
{
    const string Dir = "Assets/Landscape/Lighting";
    const float TexelsPerMetre = 2f;
    static readonly Vector3 HillCentre = new Vector3(0f, 0f, 40f);

    [MenuItem("Tools/Landscape/Prepare lighting")]
    static void MenuPrepare() => Debug.Log(Prepare());

    [MenuItem("Tools/Landscape/Bake lighting")]
    static void MenuBake() { Debug.Log(Prepare()); Debug.Log(StartBake()); }

    const string ProxyName = "Temple shadow (splat-derived, never drawn)";

    // The GPU lightmapper skips Shadows Only renderers, so the temple stand-in is a normal caster during the bake
    // (it gets no lightmap space: it is probe-lit) and goes back to Shadows Only when the bake finishes.
    public static string StartBake()
    {
        SetProxyBakeMode(true);
        Lightmapping.bakeCompleted -= AfterBake; Lightmapping.bakeCompleted += AfterBake;
        return Lightmapping.BakeAsync() ? "lighting bake started (background); watch Lightmapping.isRunning" : "bake did not start";
    }

    public static void AfterBake()
    {
        Lightmapping.bakeCompleted -= AfterBake;
        SetProxyBakeMode(false);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
    }

    static void SetProxyBakeMode(bool baking)
    {
        var land = GameObject.Find("Landscape"); var p = land ? land.transform.Find(ProxyName) : null;
        if (p) p.GetComponent<MeshRenderer>().shadowCastingMode = baking ? ShadowCastingMode.TwoSided : ShadowCastingMode.ShadowsOnly;
    }

    public static string Prepare()
    {
        Directory.CreateDirectory(Dir);
        var log = new System.Text.StringBuilder();
        Lightmapping.Clear();   // the old bake belongs to meshes the hill build just replaced

        // 1. settings
        string lsPath = $"{Dir}/TempleLighting.lighting";
        var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath);
        if (!ls) { ls = new LightingSettings { name = "TempleLighting" }; AssetDatabase.CreateAsset(ls, lsPath); }
        ls.bakedGI = true; ls.realtimeGI = false;
        ls.mixedBakeMode = MixedLightingMode.Shadowmask;
        ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
        ls.lightmapResolution = TexelsPerMetre; ls.lightmapPadding = 4; ls.lightmapMaxSize = 2048;
        ls.lightmapCompression = LightmapCompression.NormalQuality;
        ls.directionalityMode = LightmapsMode.NonDirectional;   // half the memory; the ground is mostly flat-lit anyway
        ls.ao = true; ls.aoMaxDistance = 1.2f; ls.aoExponentIndirect = 1f; ls.aoExponentDirect = 0f;
        ls.directSampleCount = 32; ls.indirectSampleCount = 256; ls.environmentSampleCount = 256; ls.maxBounces = 2;
        ls.filteringMode = LightingSettings.FilterMode.Auto;
        ls.albedoBoost = 1f; ls.indirectScale = 1f;
        EditorUtility.SetDirty(ls);
        Lightmapping.lightingSettings = ls;
        QualitySettings.shadowmaskMode = ShadowmaskMode.DistanceShadowmask;

        // 2. lights
        var sunGo = GameObject.Find("Sun (overcast)");
        if (sunGo)
        {
            var sun = sunGo.GetComponent<Light>();
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.shadowAngle = 2.5f;      // soft baked penumbrae (soft light)
            sun.shadowStrength = 0.65f;  // was 0.3: with baked sky light and AO the shade stays soft, but shadows now ground things
            EditorUtility.SetDirty(sun);
        }
        var land = GameObject.Find("Landscape");
        int lamps = 0;
        foreach (var l in land.GetComponentsInChildren<Light>(true))
            if (l.type == LightType.Point) { l.lightmapBakeType = LightmapBakeType.Baked; l.shadows = LightShadows.None; EditorUtility.SetDirty(l); lamps++; }

        // 3. what is lightmapped, what uses probes
        float texels = 0; int lm = 0, pr = 0;
        var hill = land.transform.Find("Hill (blockout)");
        foreach (Transform t in hill)
        {
            var mr = t.GetComponent<MeshRenderer>(); var mf = t.GetComponent<MeshFilter>(); if (!mr || !mf) continue;
            PlanarLightmapUV(mf.sharedMesh);
            var b = mr.bounds;
            float dx = Mathf.Max(b.min.x - HillCentre.x, 0f, HillCentre.x - b.max.x), dz = Mathf.Max(b.min.z - HillCentre.z, 0f, HillCentre.z - b.max.z);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            float scale = d < 30f ? 2f : d < 120f ? 1f : d < 250f ? 0.4f : 0.02f;
            texels += Lightmapped(mr, scale); lm++;
        }
        foreach (var name in new[] { "Terrace (blockout)", "Path dressing" })
        {
            var g = land.transform.Find(name); if (!g) continue;
            foreach (var mr in g.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh || mr.GetComponent<TextMesh>()) continue;
                Unwrap(mf.sharedMesh);
                texels += Lightmapped(mr, 2f); lm++;
            }
        }
        var veg = land.transform.Find("Vegetation");
        if (veg) foreach (var r in veg.GetComponentsInChildren<MeshRenderer>(true)) { ProbeLit(r); pr++; }
        foreach (var root in new[] { "Playground", "Guide" })
        {
            var g = GameObject.Find(root); if (!g) continue;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.lightProbeUsage = LightProbeUsage.BlendProbes;
        }

        // 4. the temple's shadow
        string proxyInfo = BuildTempleShadowProxy(land.transform);

        // 5. light probes
        int probes = BuildProbes(land.transform, hill, veg);

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        float side = Mathf.Sqrt(texels);
        return $"lighting prepared: Distance Shadowmask, sun Mixed (baked shadow angle 2.5 deg), {lamps} lamp lights baked; " +
               $"{lm} renderers lightmapped (~{texels / 1e6f:F1}M texels, about {Mathf.CeilToInt(texels / (2048f * 2048f * 0.75f))} x 2048 maps), {pr} probe-lit; " +
               $"{probes} light probes; {proxyInfo}";
    }

    // ground tiles are height fields: a top-down projection is a clean, seam-free lightmap UV
    static void PlanarLightmapUV(Mesh m)
    {
        var v = m.vertices; var b = m.bounds; var uv = new Vector2[v.Length];
        float s = Mathf.Max(b.size.x, b.size.z);
        for (int i = 0; i < v.Length; i++) uv[i] = new Vector2((v[i].x - b.min.x) / s, (v[i].z - b.min.z) / s);
        m.uv2 = uv; MarkMesh(m);
    }

    static void Unwrap(Mesh m)
    {
        var p = new UnwrapParam(); UnwrapParam.SetDefaults(out p); p.packMargin = 0.02f;
        Unwrapping.GenerateSecondaryUVSet(m, p); MarkMesh(m);
    }

    static void MarkMesh(Mesh m) { if (!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(m))) EditorUtility.SetDirty(m); }

    static float Lightmapped(MeshRenderer mr, float scale)
    {
        var f = GameObjectUtility.GetStaticEditorFlags(mr.gameObject) | StaticEditorFlags.ContributeGI;
        GameObjectUtility.SetStaticEditorFlags(mr.gameObject, f);
        mr.receiveGI = ReceiveGI.Lightmaps;
        var so = new SerializedObject(mr); so.FindProperty("m_ScaleInLightmap").floatValue = scale; so.ApplyModifiedPropertiesWithoutUndo();
        return SurfaceArea(mr) * (TexelsPerMetre * scale) * (TexelsPerMetre * scale);
    }

    // the lightmapper silently skips meshes with no UVs at all (they cast no baked shadow): give them a planar set
    static void EnsureUV(Mesh m)
    {
        if (!m || m.uv.Length == m.vertexCount) return;
        var v = m.vertices; var uv = new Vector2[v.Length];
        for (int i = 0; i < v.Length; i++) uv[i] = new Vector2(v[i].x + v[i].z, v[i].y);
        m.uv = uv; MarkMesh(m);
    }

    static void ProbeLit(Renderer r)
    {
        var mf = r.GetComponent<MeshFilter>(); if (mf) EnsureUV(mf.sharedMesh);
        var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject) | StaticEditorFlags.ContributeGI;   // still casts baked shadows
        GameObjectUtility.SetStaticEditorFlags(r.gameObject, f);
        if (r is MeshRenderer m) m.receiveGI = ReceiveGI.LightProbes;
        r.lightProbeUsage = LightProbeUsage.BlendProbes;
    }

    static float SurfaceArea(MeshRenderer mr)
    {
        var m = mr.GetComponent<MeshFilter>().sharedMesh; var v = m.vertices; var t = m.triangles; var M = mr.transform.localToWorldMatrix;
        double a = 0;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 p0 = M.MultiplyPoint3x4(v[t[i]]), p1 = M.MultiplyPoint3x4(v[t[i + 1]]), p2 = M.MultiplyPoint3x4(v[t[i + 2]]);
            a += Vector3.Cross(p1 - p0, p2 - p0).magnitude * 0.5;
        }
        return (float)a;
    }

    static string BuildTempleShadowProxy(Transform land)
    {
        string bytes = $"{Dir}/temple_shadow_proxy.bytes";
        var old = land.Find(ProxyName); if (old) Object.DestroyImmediate(old.gameObject);
        if (!File.Exists(bytes)) return "temple shadow proxy missing (run pipeline/landscape/temple_shadow_proxy.py)";
        var data = File.ReadAllBytes(bytes);
        int nv = System.BitConverter.ToInt32(data, 0), ni = System.BitConverter.ToInt32(data, 4);
        var verts = new Vector3[nv]; var idx = new int[ni]; int o = 8;
        for (int i = 0; i < nv; i++, o += 12) verts[i] = new Vector3(System.BitConverter.ToSingle(data, o), System.BitConverter.ToSingle(data, o + 4), System.BitConverter.ToSingle(data, o + 8));
        for (int i = 0; i < ni; i++, o += 4) idx[i] = System.BitConverter.ToInt32(data, o);
        var mesh = new Mesh { name = "temple_shadow_proxy", indexFormat = nv > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };   // 16-bit when it fits
        mesh.vertices = verts; mesh.triangles = idx; mesh.RecalculateNormals(); mesh.RecalculateBounds(); EnsureUV(mesh);
        string mp = $"{Dir}/temple_shadow_proxy.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
        string matPath = $"{Dir}/ShadowOnly.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "ShadowOnly" }; AssetDatabase.CreateAsset(mat, matPath); }
        mat.SetFloat("_Cull", 0f); mat.SetColor("_BaseColor", new Color(0.75f, 0.73f, 0.68f)); EditorUtility.SetDirty(mat);   // both faces cast; stone-ish albedo for bounce
        var go = new GameObject(ProxyName);
        go.transform.SetParent(land, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly; mr.receiveShadows = false;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI);   // not an occluder: it is invisible
        mr.receiveGI = ReceiveGI.LightProbes;
        return $"temple shadow proxy {ni / 3 / 1000}k tris (shadow only)";
    }

    static int BuildProbes(Transform land, Transform hill, Transform veg)
    {
        var old = land.Find("Light probes"); if (old) Object.DestroyImmediate(old.gameObject);
        int mask = 1 << hill.GetChild(0).gameObject.layer;
        var floors = GameObject.Find("Walkable/Floors"); if (floors) mask |= 1 << floors.layer;
        var pts = new List<Vector3>();
        void Column(float x, float z, float a, float b)
        {
            if (!Physics.Raycast(new Vector3(x, 400f, z), Vector3.down, out var hit, 800f, mask, QueryTriggerInteraction.Ignore)) return;
            pts.Add(hit.point + Vector3.up * a); pts.Add(hit.point + Vector3.up * b);
        }
        // hill: 8 m grid near the hill top and the path, 16 m out to 260 m
        for (float x = -260f; x <= 260f; x += 8f)
            for (float z = -260f; z <= 260f; z += 8f)
            {
                float d = new Vector2(x, z).magnitude;
                if (d > 260f) continue;
                bool near = d < 90f;
                if (!near && (Mathf.Repeat(x, 16f) > 0.1f || Mathf.Repeat(z, 16f) > 0.1f)) continue;
                Column(HillCentre.x + x, HillCentre.z + z, 0.6f, 3f);
            }
        // terrace and the temple floor: 4 m grid, at hip and head height
        for (float x = -40f; x <= 40f; x += 4f)
            for (float z = -18f; z <= 42f; z += 4f) Column(x + 2f, z + 2f, 0.9f, 2.2f);
        // every tree: under the crown and in it
        if (veg)
            foreach (var lg in veg.GetComponentsInChildren<LODGroup>(true))
            {
                var col = lg.GetComponent<CapsuleCollider>(); if (!col) continue;
                var p = lg.transform.position; pts.Add(p + Vector3.up * 1.2f); pts.Add(p + Vector3.up * Mathf.Max(3f, col.height * lg.transform.lossyScale.y * 0.6f));
            }
        var go = new GameObject("Light probes"); go.transform.SetParent(land, false);
        go.AddComponent<LightProbeGroup>().probePositions = pts.ToArray();
        return pts.Count;
    }
}
