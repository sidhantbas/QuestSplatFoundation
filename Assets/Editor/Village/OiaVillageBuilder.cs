// Tools > Village > Build Oia village
// Places Assets/Models/Village/oia_village.fbx (made in Blender by pipeline/village/blender/oia_village.py from real
// OpenStreetMap footprints of Oia, Santorini; kit pieces + live Bevel/Array/Screw/Solidify modifiers) on the hill
// between the meadow and the temple:
//   - Oia's caldera side (south) faces down the slope (+Z, towards the meadow), so the village climbs towards the temple
//   - every house (with its doors, windows, plants, stairs as children) and the windmill is dropped onto the hill
//   - footpaths + whitewashed courtyards are laid onto the ground vertex by vertex (copies saved as .asset)
//   - a FoliageClearMask stops grass and flowers growing through the paving
//   - trees / rocks inside a house or on the paving are switched off (remembered in VillageClearance)
//   - light probes off: the hill's baked probes sit inside the slope here and read near-black
// Evidence: footprints + path lines OBSERVED (OSM); heights, roofs, colours, details, windmill DESIGNED.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class OiaVillageBuilder
{
    const string Fbx = "Assets/Models/Village/oia_village.fbx";
    const string MatDir = "Assets/Models/Village/Materials";
    const string RootName = "08_Village (Oia, OSM)";
    // Blender lays the town out in scene coordinates (pipeline/village/avenue_layout.py: Blender x,y = world x,z),
    // along both sides of the hill road, so here it only needs the axis fix: Blender north -> world +Z, origin -> origin.
    static readonly Color RoadMix = new Color(0f, 0.30f, 0f, 0.70f);         // pavements + lanes: cobbles with dirt in the joints (r grass, g dirt, b rock, a cobble)
    static readonly Color HighStreetMix = new Color(0f, 0.08f, 0f, 0.92f);   // the high street itself: cobbled
    const float RoadClearance = 2f;                                        // metres kept free on each side of the hill road
    const float PlinthDepth = 3.9f;                                        // Blender builds 4 m of wall below ground

    // Palette matched to the temple (measured from a render of the splat: lit stone ~(0.67,0.61,0.53), shade olive-grey,
    // plaza (0.61,0.59,0.56)). Walls: limestone cream (most), temple sandstone, honey stone. Blue muted so it complements.
    static readonly Dictionary<string, (Color c, float smooth)> Colours = new Dictionary<string, (Color, float)>
    {
        { "plaster_white", (new Color(0.87f, 0.82f, 0.73f), 0.12f) },   // limestone cream (lighter than the temple, same hue)
        { "plaster_ochre", (new Color(0.74f, 0.66f, 0.55f), 0.10f) },   // temple sandstone
        { "plaster_rose",  (new Color(0.80f, 0.70f, 0.55f), 0.10f) },   // honey stone
        { "blue",          (new Color(0.19f, 0.31f, 0.44f), 0.30f) },   // weathered Aegean blue, muted
        { "glass",         (new Color(0.06f, 0.06f, 0.07f), 0.70f) },
        { "wood",          (new Color(0.38f, 0.27f, 0.18f), 0.20f) },
        { "paving",        (new Color(0.62f, 0.60f, 0.56f), 0.08f) },   // = the temple plaza
        { "bell",          (new Color(0.60f, 0.47f, 0.27f), 0.55f) },
        { "flower",        (new Color(0.70f, 0.22f, 0.42f), 0.15f) },
        { "leaf",          (new Color(0.24f, 0.34f, 0.18f), 0.10f) },   // olive, like the hill's cypresses
        { "terracotta",    (new Color(0.62f, 0.38f, 0.24f), 0.10f) },
        { "canvas",        (new Color(0.85f, 0.81f, 0.71f), 0.05f) },
        { "ground",        (new Color(0.74f, 0.71f, 0.65f), 0.06f) },   // courtyards: between the walls and the plaza
        { "iron",          (new Color(0.07f, 0.07f, 0.08f), 0.35f) },   // lamp posts, brackets, string-light cable
        { "lamp_glow",     (new Color(1.00f, 0.86f, 0.60f), 0.50f) },   // lanterns + bulbs (emissive)
        { "kerb",          (new Color(0.66f, 0.60f, 0.52f), 0.10f) },   // sandstone kerbs, planters, gate plinths (= temple stone)
    };

    [MenuItem("Tools/Village/Build Oia village")]
    public static void Build()
    {
        AssetDatabase.ImportAsset(Fbx, ImportAssetOptions.ForceUpdate);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        if (!model) { Debug.LogError("[Village] missing " + Fbx + " (run the Blender script first)"); return; }

        var hill = GameObject.Find("01_Watertight_Visual_Meshes/Landscape/Hill (blockout)");
        var terrace = GameObject.Find("01_Watertight_Visual_Meshes/Landscape/Terrace (blockout)");
        var veg = GameObject.Find("01_Watertight_Visual_Meshes/Landscape/Vegetation");
        var pathDressing = GameObject.Find("01_Watertight_Visual_Meshes/Landscape/Path dressing");
        if (!hill) { Debug.LogError("[Village] no Hill (blockout) in this scene"); return; }

        var old = GameObject.Find(RootName);                   // rebuild: switch the old clearance back on, remove the old village
        if (old)
        {
            var oc = old.GetComponent<VillageClearance>();
            if (oc) foreach (var g in oc.hidden) if (g) g.SetActive(true);
            Object.DestroyImmediate(old);
        }

        var root = new GameObject(RootName);
        var clearance = root.AddComponent<VillageClearance>();
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity; inst.transform.localScale = Vector3.one;

        // ---- orientation from Blender's axis markers (10 m east / 10 m north of the church)
        var mE = inst.transform.Find("Marker_East"); var mN = inst.transform.Find("Marker_North");
        Vector3 east = mE.localPosition / 10f, north = mN.localPosition / 10f;
        mE.gameObject.SetActive(false); mN.gameObject.SetActive(false);
        var rot = Quaternion.Euler(0, Vector3.SignedAngle(new Vector3(north.x, 0, north.z), Vector3.forward, Vector3.up), 0);   // turn about Y only: Blender y -> world z
        root.transform.rotation = rot; root.transform.position = Vector3.zero;
        Debug.Log($"[Village] axes: east(world)={(rot * east):F2} (expect 1,0,0)");

        // ---- materials
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Models/Village", "Materials");
        var mats = new Dictionary<string, Material>();
        foreach (var kv in Colours)
        {
            string p = $"{MatDir}/village_{kv.Key}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", kv.Value.c); m.SetFloat("_Smoothness", kv.Value.smooth); m.enableInstancing = true;
            if (kv.Key == "lamp_glow")
            {
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1.0f, 0.74f, 0.42f) * 2.2f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m); mats[kv.Key] = m;
        }

        bool Ground(Vector3 at, out float y)
        {
            y = float.MinValue; bool any = false;
            foreach (var h in Physics.RaycastAll(new Vector3(at.x, 400f, at.z), Vector3.down, 900f))
            {
                var t = h.collider.transform;
                if (!(t.IsChildOf(hill.transform) || (terrace && t.IsChildOf(terrace.transform)))) continue;
                if (h.point.y > y) { y = h.point.y; any = true; }
            }
            return any;
        }

        // ---- the hill road (dirt + cobbles, from the hill's own ground weights), widened by RoadClearance: nothing may stand on it
        var sampler = new TerrainSampler(hill.transform);
        var vb = new Bounds(root.transform.position, Vector3.zero);
        foreach (var r in inst.GetComponentsInChildren<MeshRenderer>()) vb.Encapsulate(r.bounds);
        float rx0 = vb.min.x - 10, rz0 = vb.min.z - 10; int rw = Mathf.CeilToInt(vb.size.x + 20), rh = Mathf.CeilToInt(vb.size.z + 20);
        var roadRaw = new bool[rw, rh]; var roadCore = new bool[rw, rh]; var road = new bool[rw, rh]; int rc = Mathf.CeilToInt(RoadClearance);
        for (int i = 0; i < rw; i++) for (int k = 0; k < rh; k++)
        {
            bool on = sampler.Sample(rx0 + i + 0.5f, rz0 + k + 0.5f, out _, out _, out Color rwgt, out bool rpav);
            roadRaw[i, k] = on && (rwgt.g + rwgt.a > 0.25f || rpav);
            roadCore[i, k] = on && (rwgt.g + rwgt.a > 0.8f || rpav);       // the solid middle: paving stops here, covering the grassy edge
        }
        for (int i = 0; i < rw; i++) for (int k = 0; k < rh; k++) if (roadRaw[i, k])
            for (int a = -rc; a <= rc; a++) for (int b = -rc; b <= rc; b++)
                if (a * a + b * b <= RoadClearance * RoadClearance + 1 && i + a >= 0 && k + b >= 0 && i + a < rw && k + b < rh) road[i + a, k + b] = true;
        bool OnRoad(Vector3 w) { int i = (int)(w.x - rx0), k = (int)(w.z - rz0); return i >= 0 && k >= 0 && i < rw && k < rh && road[i, k]; }
        bool OnRoadSurface(Vector3 w) { int i = (int)(w.x - rx0), k = (int)(w.z - rz0); return i >= 0 && k >= 0 && i < rw && k < rh && roadCore[i, k]; }
        bool FootOnRoad(Transform t, Mesh m)
        {
            var v = m.vertices; var tr = m.triangles;                 // the plinth's bottom face = the exact footprint
            for (int i = 0; i < tr.Length; i += 3)
            {
                Vector3 a = v[tr[i]], b = v[tr[i + 1]], c = v[tr[i + 2]];
                if (a.y > -3.5f || b.y > -3.5f || c.y > -3.5f) continue;
                for (float u = 0; u <= 1f; u += 0.1f) for (float w = 0; u + w <= 1f; w += 0.1f)
                {
                    var q = a + (b - a) * u + (c - a) * w;
                    if (OnRoad(t.TransformPoint(new Vector3(q.x, 0, q.z)))) return true;
                }
            }
            return false;
        }
        int offRoad = 0;

        // ---- every renderer: village materials, static, no light probes
        int tris = 0, objects = 0;
        foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
        {
            var r = mf.GetComponent<MeshRenderer>();
            r.sharedMaterials = r.sharedMaterials.Select(m => m && mats.TryGetValue(m.name.Replace(" (Instance)", ""), out var u) ? u : m).ToArray();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            GameObjectUtility.SetStaticEditorFlags(mf.gameObject, StaticEditorFlags.BatchingStatic);
            if (mf.gameObject.activeInHierarchy && mf.sharedMesh) { tris += mf.sharedMesh.triangles.Length / 3; objects++; }
        }

        // ---- houses, church, windmill: drop each onto the slope (children follow)
        var footprints = new List<Bounds>(); int buried = 0, missed = 0;
        var delta = new Dictionary<string, float>();          // how far each house / post moved onto the ground (string lights follow)
        foreach (Transform t in inst.transform)
        {
            string n = t.name;
            if (!(n.StartsWith("House_") || n.StartsWith("Church_") || n == "Windmill" || n == "Gate")) continue;
            var mf = t.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
            if (n == "Windmill")
            {
                var start = t.position;
                for (int k = 0; k < 60 && (FootOnRoad(t, mf.sharedMesh) || (pathDressing && Physics.OverlapSphere(t.position + Vector3.up * 2f, 4.5f).Any(c => c.transform.IsChildOf(pathDressing.transform)))); k++)
                    t.position = start + Quaternion.Euler(0, k * 47f, 0) * Vector3.forward * (2f + k * 0.6f);
            }
            if (FootOnRoad(t, mf.sharedMesh)) { t.gameObject.SetActive(false); offRoad++; continue; }   // never on the road
            var corners = mf.sharedMesh.vertices.Where(p => p.y < -3.5f).Select(p => new Vector3(p.x, 0, p.z)).Distinct().ToList();   // plinth bottom ring
            float gMax = float.MinValue, gMin = float.MaxValue; int hits = 0;
            foreach (var c in corners.Append(Vector3.zero))
            {
                if (Ground(t.TransformPoint(Vector3.Lerp(c, Vector3.zero, 0.08f)), out float gy)) { gMax = Mathf.Max(gMax, gy); gMin = Mathf.Min(gMin, gy); hits++; }
            }
            if (hits == 0) { missed++; continue; }
            float y = gMax - 0.1f;
            if (gMax - gMin > PlinthDepth) { y = gMin + PlinthDepth; buried++; }   // dug into the hill on the uphill side, like Oia's cave houses
            delta[n] = y - t.position.y;
            t.position = new Vector3(t.position.x, y, t.position.z);
            footprints.Add(mf.GetComponent<MeshRenderer>().bounds);
        }

        // ---- street furniture: stand each prop on the ground; anything that reaches the road (+2 m) is left out
        int propOff = 0, props = 0;
        foreach (Transform t in inst.transform)
        {
            if (!t.name.StartsWith("Prop_")) continue;
            var r = t.GetComponent<MeshRenderer>();
            if (!Ground(t.position, out float gy)) { t.gameObject.SetActive(false); propOff++; continue; }
            delta[t.name] = gy + 0.04f - t.position.y;
            t.position = new Vector3(t.position.x, gy + 0.04f, t.position.z);
            var b = r.bounds; bool hit = false;
            foreach (var q in new[] { b.center, new Vector3(b.min.x, 0, b.min.z), new Vector3(b.max.x, 0, b.min.z), new Vector3(b.min.x, 0, b.max.z), new Vector3(b.max.x, 0, b.max.z) })
                if (OnRoad(q)) { hit = true; break; }
            if (t.name.StartsWith("Prop_lamp_post")) hit = OnRoad(b.center);          // the lamp's arm leans over the pavement only
            if (hit) { t.gameObject.SetActive(false); propOff++; } else props++;
        }

        // ---- gate lanterns: real (unshadowed) point lights, the rest of the town glows by emission only (Quest budget)
        var gateT = inst.transform.Find("Gate");
        if (gateT && gateT.gameObject.activeSelf)
            foreach (Transform c in gateT)
                if (c.name.StartsWith("wall_lantern") && !c.GetComponentInChildren<Light>())
                {
                    var lg = new GameObject("Light"); lg.transform.SetParent(c, false); lg.transform.localPosition = new Vector3(0, 0.26f, 0.2f);
                    var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.78f, 0.5f); l.range = 7f; l.intensity = 1.6f; l.shadows = LightShadows.None;
                }

        // ---- string lights: shear each cable by how far its two posts moved; drop it if a post is gone or it hangs below 4.4 m
        int festoons = 0, festoonOff = 0; var festDir = "Assets/Models/Village/Festoons";
        if (AssetDatabase.IsValidFolder(festDir)) AssetDatabase.DeleteAsset(festDir);
        AssetDatabase.CreateFolder("Assets/Models/Village", "Festoons");
        foreach (Transform t in inst.transform)
        {
            if (!t.name.StartsWith("Festoon__")) continue;
            var parts = t.name.Split(new[] { "__" }, System.StringSplitOptions.None);
            var ta = inst.transform.Find(parts[1]); var tb = inst.transform.Find(parts[2]);
            if (!ta || !tb || !ta.gameObject.activeSelf || !tb.gameObject.activeSelf || !delta.ContainsKey(ta.name) || !delta.ContainsKey(tb.name))
            { t.gameObject.SetActive(false); festoonOff++; continue; }
            var fmf = t.GetComponent<MeshFilter>(); var fm = Object.Instantiate(fmf.sharedMesh); fm.name = t.name;
            var fv = fm.vertices; Vector2 A = new Vector2(ta.position.x, ta.position.z), B = new Vector2(tb.position.x, tb.position.z);
            float lowest = float.MaxValue;
            for (int i = 0; i < fv.Length; i++)
            {
                var w = t.TransformPoint(fv[i]); var q = new Vector2(w.x, w.z);
                float u = Mathf.Clamp01(Vector2.Dot(q - A, B - A) / Mathf.Max((B - A).sqrMagnitude, 1e-4f));
                w.y += Mathf.Lerp(delta[ta.name], delta[tb.name], u);
                if (u > 0.08f && u < 0.92f && Ground(w, out float gq)) lowest = Mathf.Min(lowest, w.y - gq);
                fv[i] = t.InverseTransformPoint(w);
            }
            if (lowest < 4.4f) { t.gameObject.SetActive(false); festoonOff++; continue; }
            fm.vertices = fv; fm.RecalculateBounds();
            AssetDatabase.CreateAsset(fm, $"{festDir}/{t.name.Replace('.', '_')}.asset"); fmf.sharedMesh = fm;
            t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            festoons++;
        }

        int flightOff = 0;                                     // safety net: no roof may reach into the wand-flight corridor
        var journey = Object.FindFirstObjectByType<WandJourney>();
        if (journey && journey.path != null)
            foreach (Transform t in inst.transform)
            {
                if (!t.gameObject.activeSelf || !(t.name.StartsWith("House_") || t.name.StartsWith("Church_") || t.name == "Windmill" ||
                                                  t.name == "Gate" || t.name.StartsWith("Prop_") || t.name.StartsWith("Festoon__"))) continue;
                var rs = t.GetComponentsInChildren<MeshRenderer>(); if (rs.Length == 0) continue;
                var bb = rs[0].bounds;                             // not the origin: string-light meshes sit at (0,0,0)
                foreach (var r in rs) bb.Encapsulate(r.bounds);
                foreach (var lp in journey.path)
                {
                    var p = journey.transform.TransformPoint(lp);
                    float dx = Mathf.Max(0, Mathf.Abs(p.x - bb.center.x) - bb.extents.x), dz = Mathf.Max(0, Mathf.Abs(p.z - bb.center.z) - bb.extents.z);
                    if (dx * dx + dz * dz <= journey.corridorSide * journey.corridorSide && bb.max.y > p.y - journey.corridorDown - 0.5f)
                    { t.gameObject.SetActive(false); flightOff++; break; }
                }
            }

        int kitOff = 0;                                        // stairs, pots, flowers that reach onto the road
        foreach (Transform t in inst.transform)
            foreach (Transform c in t)
            {
                var cr = c.GetComponent<MeshRenderer>();
                if (cr && c.gameObject.activeSelf && OnRoad(cr.bounds.center)) { c.gameObject.SetActive(false); kitOff++; }
            }

        // ---- paths + courtyards: lay every vertex on the ground (mesh copies saved as assets)
        var paved = new List<(Vector3, Vector3, Vector3)>();
        foreach (var (name, lift) in new[] { ("Paths_paving", 0.09f), ("Ground_paving", 0.05f), ("HighStreet_paving", 0.10f), ("HighStreet_kerbs", 0.13f) })
        {
            bool high = name.StartsWith("HighStreet"), kerbs = name == "HighStreet_kerbs";
            var t = inst.transform.Find(name); if (!t) continue;
            var pmf = t.GetComponent<MeshFilter>();
            var mesh = Object.Instantiate(pmf.sharedMesh); mesh.name = name + "_draped";
            var pv = mesh.vertices; var world = new Vector3[pv.Length];
            for (int i = 0; i < pv.Length; i++)
            {
                var w = t.TransformPoint(pv[i]);
                if (Ground(w, out float gy)) w.y = gy + lift;
                world[i] = w; pv[i] = t.InverseTransformPoint(w);
            }
            mesh.vertices = pv;
            for (int sm = 0; sm < mesh.subMeshCount && !high; sm++)   // pavements stop at the road's core (the high street covers it)
            {
                var st = mesh.GetTriangles(sm); var keep = new List<int>();
                for (int i = 0; i < st.Length; i += 3)
                    if (!OnRoadSurface((world[st[i]] + world[st[i + 1]] + world[st[i + 2]]) / 3f)) { keep.Add(st[i]); keep.Add(st[i + 1]); keep.Add(st[i + 2]); }
                mesh.SetTriangles(keep, sm);
            }
            // same surface as the main road: the hill's own terrain material, painted with the road's dirt/cobble mix
            // (measured on the road), fading to grass on the outer edge so lanes melt into the hillside like the road does
            var edgeCount = new Dictionary<(int, int), int>(); var allTri = new List<int>();
            var weld = new Dictionary<Vector3Int, int>(); var canon = new int[pv.Length];       // FBX import may split vertices
            for (int i = 0; i < pv.Length; i++)
            {
                var kq = Vector3Int.RoundToInt(new Vector3(pv[i].x, 0, pv[i].z) * 50f);
                if (!weld.TryGetValue(kq, out canon[i])) { weld[kq] = i; canon[i] = i; }
            }
            for (int sm = 0; sm < mesh.subMeshCount; sm++) allTri.AddRange(mesh.GetTriangles(sm));
            for (int i = 0; i < allTri.Count; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = canon[allTri[i + e]], b = canon[allTri[i + (e + 1) % 3]]; var key = a < b ? (a, b) : (b, a);
                    edgeCount[key] = edgeCount.TryGetValue(key, out int c) ? c + 1 : 1;
                }
            var rim = new HashSet<int>();
            foreach (var kv in edgeCount) if (kv.Value == 1) { rim.Add(kv.Key.Item1); rim.Add(kv.Key.Item2); }
            var cols = new Color[pv.Length];
            for (int i = 0; i < pv.Length; i++)
            {
                bool touchesRoad = OnRoadSurface(world[i] + Vector3.right * 0.8f) || OnRoadSurface(world[i] - Vector3.right * 0.8f) ||
                                   OnRoadSurface(world[i] + Vector3.forward * 0.8f) || OnRoadSurface(world[i] - Vector3.forward * 0.8f);
                cols[i] = high ? HighStreetMix : rim.Contains(canon[i]) && !touchesRoad ? Color.Lerp(RoadMix, new Color(1, 0, 0, 0), 0.65f) : RoadMix;
            }
            mesh.colors = cols; mesh.subMeshCount = 1; mesh.SetTriangles(allTri, 0);
            if (!kerbs) t.GetComponent<MeshRenderer>().sharedMaterials = new[] { hill.GetComponentInChildren<MeshRenderer>().sharedMaterial };
            else t.GetComponent<MeshRenderer>().sharedMaterials = new[] { mats["kerb"] };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string ap = $"Assets/Models/Village/{name.ToLower()}_draped.asset";
            AssetDatabase.DeleteAsset(ap); AssetDatabase.CreateAsset(mesh, ap);
            pmf.sharedMesh = mesh;
            t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var tr = mesh.triangles;
            for (int i = 0; i < tr.Length; i += 3) paved.Add((world[tr[i]], world[tr[i + 1]], world[tr[i + 2]]));
        }
        foreach (var b in footprints)                          // house footprints count as paved too
        {
            Vector3 a = new Vector3(b.min.x, 0, b.min.z), c = new Vector3(b.max.x, 0, b.max.z);
            paved.Add((a, new Vector3(c.x, 0, a.z), c)); paved.Add((a, c, new Vector3(a.x, 0, c.z)));
        }

        // ---- no-grass mask over the paving (1 m cells)
        var mask = root.AddComponent<FoliageClearMask>();
        float minX = paved.Min(p => Mathf.Min(p.Item1.x, p.Item2.x, p.Item3.x)) - 1, minZ = paved.Min(p => Mathf.Min(p.Item1.z, p.Item2.z, p.Item3.z)) - 1;
        float maxX = paved.Max(p => Mathf.Max(p.Item1.x, p.Item2.x, p.Item3.x)) + 1, maxZ = paved.Max(p => Mathf.Max(p.Item1.z, p.Item2.z, p.Item3.z)) + 1;
        mask.cell = 1f; mask.area = new Rect(minX, minZ, maxX - minX, maxZ - minZ);
        mask.cols = Mathf.CeilToInt(mask.area.width); mask.rows = Mathf.CeilToInt(mask.area.height);
        mask.cells = new byte[mask.cols * mask.rows];
        foreach (var (p0, p1, p2) in paved)
        {
            int c0 = Mathf.FloorToInt(Mathf.Min(p0.x, p1.x, p2.x) - minX), c1 = Mathf.CeilToInt(Mathf.Max(p0.x, p1.x, p2.x) - minX);
            int r0 = Mathf.FloorToInt(Mathf.Min(p0.z, p1.z, p2.z) - minZ), r1 = Mathf.CeilToInt(Mathf.Max(p0.z, p1.z, p2.z) - minZ);
            for (int r = Mathf.Max(r0, 0); r <= Mathf.Min(r1, mask.rows - 1); r++)
                for (int c = Mathf.Max(c0, 0); c <= Mathf.Min(c1, mask.cols - 1); c++)
                {
                    var q = new Vector2(minX + c + 0.5f, minZ + r + 0.5f);
                    if (InTri(q, p0, p1, p2, 0.6f)) mask.cells[r * mask.cols + c] = 1;
                }
        }
        int clearCells = mask.cells.Count(x => x != 0);

        // ---- clear trees / rocks standing in a house or on the paving
        if (veg)
            foreach (Transform group in veg.transform)
            {
                if (!(group.name == "Trees" || group.name == "Rocks")) continue;
                foreach (Transform it in group)
                {
                    if (!it.gameObject.activeSelf) continue;
                    var p = it.position;
                    bool hit = mask.Blocks(p.x, p.z);
                    if (!hit) foreach (var b in footprints) { var e = b; e.Expand(new Vector3(3f, 1000f, 3f)); if (e.Contains(new Vector3(p.x, b.center.y, p.z))) { hit = true; break; } }
                    if (hit) { it.gameObject.SetActive(false); clearance.hidden.Add(it.gameObject); }
                }
            }
        foreach (var ff in Object.FindObjectsByType<FoliageField>(FindObjectsSortMode.None)) ff.Clear();   // regrow grass around the new mask

        clearance.notes = "Oia, Santorini: footprints + footpaths from OpenStreetMap (c) OpenStreetMap contributors, ODbL. " +
                          "Laid along both sides of the hill road (pipeline/village/avenue_layout.py): the buildings of Oia's main street keep their real place along it; " +
                          "more real Oia footprints fill the rest of both sides. OBSERVED: footprints, street order. DESIGNED: placement of the fill, heights, roofs, colours, doors, windows, dome, plants, stairs, windmill. " +
                          $"Built {System.DateTime.Now:yyyy-MM-dd HH:mm}: {footprints.Count} buildings, {objects} objects, {tris} triangles, " +
                          $"{buried} dug into the slope, {missed} off the hill, {offRoad} left out + {kitOff} details hidden for the road, {props} props ({propOff} left out), {festoons} string lights ({festoonOff} dropped), {flightOff} left out for the flight corridor, {clearCells} m2 kept free of grass, {clearance.hidden.Count} trees/rocks hidden.";
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("[Village] " + clearance.notes);
    }

    static bool InTri(Vector2 p, Vector3 a3, Vector3 b3, Vector3 c3, float pad)
    {
        Vector2 a = new Vector2(a3.x, a3.z), b = new Vector2(b3.x, b3.z), c = new Vector2(c3.x, c3.z);
        float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
        if (!(neg && pos)) return true;
        return SegDist(p, a, b) < pad || SegDist(p, b, c) < pad || SegDist(p, c, a) < pad;   // cells half on the paving count too
    }
    static float Cross(Vector2 p, Vector2 a, Vector2 b) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
        return (p - (a + ab * t)).magnitude;
    }
}
