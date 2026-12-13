#if UNITY_EDITOR
// Hybrid temple, Stage 4: decoupled VR colliders for the ProBuilder blockout + walk test + audit.
//   Tools > Hybrid Temple > 4 Build VR colliders   (re-running replaces them)
//     02_VR_Physics_Colliders/Hybrid colliders (Stage 4), layer "EnvironmentCollider" (23), no renderers, primitives only:
//       - BoxColliders for the plaza slab, both colonnade decks and the attic block (they are boxes)
//       - stage: deck box + apron box + TWO smooth ramp boxes whose top runs through the step nosings
//         (1.83 -> 0.93 over 1.5 m = 31 deg, 0.93 -> -0.50 over 2.8 m = 27 deg; CharacterController slope limit 45)
//     Existing colliders kept: 28 column capsules + 28 plinth boxes, 229 wall boxes (36 on the curved niche/back wall).
//     The scene's smooth WalkSurface (what the rig and the Guide walk on, built from the v3 floor) gets a hybrid copy with
//     the stage and colonnade-deck footprints cut out, so the new colliders alone decide the floor there. The old v3 stage
//     detail collider is disabled; the new stage mesh becomes the FootIK detail collider (layer FloorDetail, raycast-only).
//   Tools > Hybrid Temple > Gate 4b walk profile   downward raycasts every 5 cm along walking lines (what a
//     CharacterController can stand on): reports the largest up-step (stepOffset 0.3) and steepest 0.5 m slope (45 deg).
//   Tools > Hybrid Temple > Gate 4 audit           splats, triangles, colliders (by type, mesh-collider triangles).
using System.Collections.Generic;
using System.Linq;
using GaussianSplatting.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HybridStage4Colliders
{
    const int EnvLayer = 23, FloorDetailLayer = 21, WalkSurfaceLayer = 22;
    const string EnvLayerName = "EnvironmentCollider", GroupName = "Hybrid colliders (Stage 4)";
    const string WalkCopyPath = "Assets/Walkable/Generated/WalkSurface_hybrid.asset";
    const string OriginalWalkPath = "Assets/Walkable/Generated/walk_surface.asset";
    // stage profile (same numbers as HybridStage2Blockout): x -7.6..7.6, base -0.80
    const float SX = 7.6f, Base = -0.80f;
    // cut 10 cm INSIDE the new colliders so old and new overlap (no seams to fall into); the stage cut runs on to z 12.6 to
    // remove the old v3 stage front (a 0.76 m ridge at z 12.4) -> in front of the new steps the paving collider is the floor
    static readonly Rect[] CutRects = { Rect.MinMaxRect(-7.5f, -1.6f, 7.5f, 12.6f), Rect.MinMaxRect(-32.3f, -3.2f, -10.6f, 4.8f), Rect.MinMaxRect(10.6f, -3.2f, 32.3f, 4.8f),
                                                Rect.MinMaxRect(-35.8f, 12.6f, 35.8f, 24.3f) };   // plaza slab: its box collider is the floor  // (x, z)

    static void EnsureLayer()
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers"); var p = layers.GetArrayElementAtIndex(EnvLayer);
        if (p.stringValue != EnvLayerName) { if (!string.IsNullOrEmpty(p.stringValue)) throw new System.Exception($"layer {EnvLayer} is taken by {p.stringValue}"); p.stringValue = EnvLayerName; tm.ApplyModifiedProperties(); }
    }

    static GameObject Col(Transform parent, string name)
    {
        var go = new GameObject(name) { layer = EnvLayer }; go.transform.SetParent(parent, false); return go;
    }
    static void BoxFromBounds(Transform parent, string name, Bounds b) { var c = Col(parent, name).AddComponent<BoxCollider>(); c.center = b.center; c.size = b.size; }
    static void BoxMinMax(Transform parent, string name, Vector3 min, Vector3 max) { var b = new Bounds(); b.SetMinMax(min, max); BoxFromBounds(parent, name, b); }
    // ramp: top face along the line (z0,y0) -> (z1,y1), full stage width, `thick` below the line
    static void Ramp(Transform parent, string name, float z0, float y0, float z1, float y1, float thick)
    {
        var go = Col(parent, name); float dz = z1 - z0, dy = y1 - y0, len = Mathf.Sqrt(dz * dz + dy * dy);
        float ang = Mathf.Atan2(-dy, dz) * Mathf.Rad2Deg;                       // descending along +z -> positive X rotation
        go.transform.rotation = Quaternion.Euler(ang, 0f, 0f);
        var mid = new Vector3(0f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
        go.transform.position = mid - go.transform.up * (thick * 0.5f);
        var c = go.AddComponent<BoxCollider>(); c.size = new Vector3(2f * SX, thick, len);
    }

    [MenuItem("Tools/Hybrid Temple/4 Build VR colliders")]
    public static string Build()
    {
        EnsureLayer();
        var root = GameObject.Find("02_VR_Physics_Colliders"); if (!root) return "run 1 Setup first";
        var old = root.transform.Find(GroupName); if (old) Object.DestroyImmediate(old.gameObject);
        var g = new GameObject(GroupName) { layer = EnvLayer }; g.transform.SetParent(root.transform, false); var t = g.transform;
        var sb = new System.Text.StringBuilder();
        foreach (var n in new[] { "PB plaza floor slab", "PB colonnade deck L", "PB colonnade deck R", "PB attic + roof cap" })
        {
            var mr = GameObject.Find(n)?.GetComponent<MeshRenderer>(); if (!mr) { sb.AppendLine("missing " + n); continue; }
            BoxFromBounds(t, "col " + n.Replace("PB ", ""), mr.bounds);
        }
        BoxMinMax(t, "col stage deck", new Vector3(-SX, Base, -1.7f), new Vector3(SX, 1.83f, 4.6f));
        Ramp(t, "col stage ramp upper (1.83 -> 0.93)", 4.6f, 1.83f, 6.1f, 0.93f, 1.4f);
        BoxMinMax(t, "col stage apron", new Vector3(-SX, Base, 5.8f), new Vector3(SX, 0.93f, 9.0f));
        Ramp(t, "col stage ramp lower (0.93 -> -0.50)", 9.0f, 0.93f, 11.8f, -0.50f, 1.4f);
        sb.AppendLine($"{t.childCount} primitive colliders on layer {EnvLayerName}");

        // WalkSurface: hybrid copy with the new footprints cut out
        var ws = GameObject.Find("WalkSurface")?.GetComponent<MeshCollider>();
        if (ws && ws.sharedMesh)
        {
            // always cut from the ORIGINAL walk surface (WalkSurfaceBuilder's asset), never from an earlier hybrid copy
            var src = AssetDatabase.LoadAssetAtPath<Mesh>(OriginalWalkPath);
            if (!src) return sb + "original walk surface " + OriginalWalkPath + " not found";
            var v = src.vertices; var tri = src.triangles; var keep = new List<int>(tri.Length); var M = ws.transform.localToWorldMatrix; int cut = 0;
            for (int i = 0; i < tri.Length; i += 3)
            {
                var c = M.MultiplyPoint3x4((v[tri[i]] + v[tri[i + 1]] + v[tri[i + 2]]) / 3f);
                if (CutRects.Any(r => r.Contains(new Vector2(c.x, c.z)))) { cut++; continue; }
                keep.Add(tri[i]); keep.Add(tri[i + 1]); keep.Add(tri[i + 2]);
            }
            var m = new Mesh { name = "WalkSurface_hybrid", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.vertices = v; m.triangles = keep.ToArray(); m.RecalculateBounds();
            AssetDatabase.DeleteAsset(WalkCopyPath); AssetDatabase.CreateAsset(m, WalkCopyPath);
            Undo.RecordObject(ws, "walk surface"); ws.sharedMesh = m;
            sb.AppendLine($"WalkSurface: hybrid copy {WalkCopyPath}, {cut} of {tri.Length / 3} triangles cut (stage + decks), {keep.Count / 3} left");
        }
        // FootIK detail: old v3 stage off, new stage mesh on (raycast-only layer)
        var oldStage = GameObject.Find("kit stage stage__TempleStone")?.GetComponent<MeshCollider>();
        if (oldStage) { Undo.RecordObject(oldStage, "old stage"); oldStage.enabled = false; sb.AppendLine("old v3 stage detail collider disabled"); }
        var stageMesh = GameObject.Find("PB stage deck + front steps")?.GetComponent<MeshFilter>();
        if (stageMesh)
        {
            var d = new GameObject("FootIK detail: stage steps (raycast-only)") { layer = FloorDetailLayer }; d.transform.SetParent(t, false);
            d.transform.SetPositionAndRotation(stageMesh.transform.position, stageMesh.transform.rotation); d.transform.localScale = stageMesh.transform.lossyScale;
            d.AddComponent<MeshCollider>().sharedMesh = stageMesh.sharedMesh; sb.AppendLine($"FootIK detail collider: stage mesh ({stageMesh.sharedMesh.triangles.Length / 3} tris) on FloorDetail");
        }
        EditorSceneManager.MarkSceneDirty(g.scene); EditorSceneManager.SaveScene(g.scene); AssetDatabase.SaveAssets();
        return sb.ToString();
    }

    // ---------- Gate 4b ----------
    [MenuItem("Tools/Hybrid Temple/Gate 4b walk profile")]
    public static string WalkProfile()
    {
        Physics.SyncTransforms();
        int mask = ~((1 << 2) | (1 << FloorDetailLayer));                 // what a CharacterController stands on
        var lines = new (string n, Vector3 a, Vector3 b)[] {
            ("plaza -> stage centre (x 0)", new Vector3(0f, 0, 20f), new Vector3(0f, 0, -1.2f)),
            ("plaza -> stage side (x 5)", new Vector3(5f, 0, 20f), new Vector3(5f, 0, -1.2f)),
            ("plaza -> colonnade L (x -20)", new Vector3(-20f, 0, 16f), new Vector3(-20f, 0, -2f)),
            ("plaza -> colonnade R (x 20)", new Vector3(20f, 0, 16f), new Vector3(20f, 0, -2f)),
            ("across plaza (z 16)", new Vector3(-30f, 0, 16f), new Vector3(30f, 0, 16f)) };
        var sb = new System.Text.StringBuilder("line | samples | max up-step m | steepest 0.5 m slope deg | gaps | result\n"); bool all = true;
        foreach (var l in lines)
        {
            var ys = new List<float>(); int gaps = 0; float len = Vector3.Distance(l.a, l.b);
            for (float s = 0; s <= len; s += 0.05f)
            {
                var p = Vector3.Lerp(l.a, l.b, s / len);
                // start just above the highest walkable level so roofs and entablatures above do not count
                if (Physics.Raycast(new Vector3(p.x, 3.2f, p.z), Vector3.down, out var h, 8f, mask, QueryTriggerInteraction.Ignore)) ys.Add(h.point.y); else { gaps++; ys.Add(float.NaN); }
            }
            float up = 0, slope = 0;
            for (int i = 1; i < ys.Count; i++) if (!float.IsNaN(ys[i]) && !float.IsNaN(ys[i - 1])) up = Mathf.Max(up, Mathf.Abs(ys[i] - ys[i - 1]));
            for (int i = 10; i < ys.Count; i++) if (!float.IsNaN(ys[i]) && !float.IsNaN(ys[i - 10])) slope = Mathf.Max(slope, Mathf.Atan2(Mathf.Abs(ys[i] - ys[i - 10]), 0.5f) * Mathf.Rad2Deg);
            bool ok = up <= 0.3f && slope <= 45f && gaps == 0; all &= ok;
            sb.AppendLine($"{l.n} | {ys.Count} | {up:0.00} | {slope:0} | {gaps} | {(ok ? "PASS" : "CHECK")}");
        }
        sb.AppendLine(all ? "walk profile PASS (stepOffset 0.3 m, slope limit 45 deg)" : "walk profile: see CHECK rows (a sustained >45 deg or a >0.3 m jump is a wall to a CharacterController)");
        return sb.ToString();
    }

    // ---------- Gate 4 ----------
    [MenuItem("Tools/Hybrid Temple/Gate 4 audit")]
    public static string Audit()
    {
        var sb = new System.Text.StringBuilder();
        var splats = Object.FindObjectsByType<GaussianSplatRenderer>(FindObjectsSortMode.None).Where(s => s.isActiveAndEnabled).ToArray();
        int splatTotal = splats.Sum(s => s.splatCount);
        sb.AppendLine($"splats: {splatTotal:N0} active ({string.Join(", ", splats.Select(s => $"{s.name} {s.splatCount / 1000}k SH{s.m_SHOrder}"))})");
        long tris = 0; int rcount = 0;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.gameObject.activeInHierarchy))
        { var mf = r.GetComponent<MeshFilter>(); if (mf && mf.sharedMesh) { tris += mf.sharedMesh.triangles.LongLength / 3; rcount++; } }
        foreach (var r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.gameObject.activeInHierarchy && r.sharedMesh))
        { tris += r.sharedMesh.triangles.LongLength / 3; rcount++; }
        sb.AppendLine($"mesh triangles drawn (before culling): {tris:N0} in {rcount} renderers");
        var cols = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c => c.enabled && c.gameObject.activeInHierarchy).ToArray();
        sb.AppendLine($"colliders: {cols.Length} ({string.Join(", ", cols.GroupBy(c => c.GetType().Name).Select(gr => gr.Key + " " + gr.Count()))})");
        foreach (var mc in cols.OfType<MeshCollider>().Where(m => m.sharedMesh).OrderByDescending(m => m.sharedMesh.triangles.Length))
            sb.AppendLine($"   mesh collider {mc.name} [{LayerMask.LayerToName(mc.gameObject.layer)}]: {mc.sharedMesh.triangles.Length / 3:N0} tris{(Physics.GetIgnoreLayerCollision(mc.gameObject.layer, 0) ? " (raycast-only)" : "")}");
        var env = cols.Count(c => c.gameObject.layer == EnvLayer);
        sb.AppendLine($"EnvironmentCollider layer: {env} primitives");
        bool splatOk = splatTotal <= 350000, triOk = tris <= 750000;
        var heavy = cols.OfType<MeshCollider>().Where(m => m.sharedMesh && m.sharedMesh.triangles.Length / 3 > 5000 && !Physics.GetIgnoreLayerCollision(m.gameObject.layer, 0)).ToArray();
        sb.AppendLine($"budget (Quest 2, multi-pass): splats <= 350k {(splatOk ? "OK" : "OVER")}, triangles <= 750k {(triOk ? "OK" : "OVER")}, " +
                      $"solid mesh colliders > 5k tris: {(heavy.Length == 0 ? "none" : string.Join(", ", heavy.Select(h => h.name)))}");
        sb.AppendLine("This is a scene budget check, not a measurement: FPS has to be read on the headset (QuestPerf HUD).");
        return sb.ToString();
    }
}
#endif
