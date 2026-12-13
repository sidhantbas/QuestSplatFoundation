#if UNITY_EDITOR
// Hybrid temple: Quest 2 landscape budget pass (hybrid scene only; Temple.unity and the original meshes are untouched).
//   Tools > Hybrid Temple > Quest optimise landscape
//     - far hill tiles (nearest edge > FarTileM from the plaza): drawn with a 1-in-4 grid copy (16x16 cells instead of
//       64x64) + a 10 m skirt round the edge that hides cracks against full-res neighbours. Normals / UVs / colours are
//       copied from the original vertices (normals were computed on the whole grid, so shading stays seamless).
//       The MeshCollider keeps the ORIGINAL mesh; only the MeshFilter changes. Copies: Assets/Landscape/Generated/Quest/
//     - vegetation (rocks, boulders, bushes) goes on layer 24 "FarCull"; QuestPerf sets the camera's per-layer cull
//       distance for it (HIGH 150 m, MEDIUM 90 m, LOW 60 m), so far rocks are not drawn at all.
//     - plaza: hill tiles under the slab footprint are clamped below it (copies *_plaza.asset, renderer + collider)
//   Re-running is safe: it always starts from the original tile meshes.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HybridQuestOptimize
{
    public const int FarCullLayer = 24;
    const string FarCullName = "FarCull", OutDir = "Assets/Landscape/Generated/Quest", SrcDir = "Assets/Landscape/Generated";
    const float FarTileM = 120f, Skirt = 10f; const int N = 65, Stride = 4;
    static readonly Vector2 Plaza = new Vector2(0f, 12f);

    static void EnsureLayer()
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var p = tm.FindProperty("layers").GetArrayElementAtIndex(FarCullLayer);
        if (p.stringValue != FarCullName) { if (!string.IsNullOrEmpty(p.stringValue)) throw new System.Exception($"layer {FarCullLayer} is {p.stringValue}"); p.stringValue = FarCullName; tm.ApplyModifiedProperties(); }
    }

    // the Landscape paving rose above the plaza slab in places (a round raised patch in front of the stairs, a wedge on
    // the left): same material, different UVs and normals -> visible patches. Inside the slab footprint, clamp it under.
    static readonly Rect PlazaRect = Rect.MinMaxRect(-36f, 8.5f, 36f, 24.5f); const float UnderSlab = -0.56f;
    static Mesh FlattenUnderPlaza(Mesh src, Transform t)
    {
        var v = src.vertices; bool any = false;
        for (int i = 0; i < v.Length; i++)
        {
            var w = t.TransformPoint(v[i]);
            if (PlazaRect.Contains(new Vector2(w.x, w.z)) && w.y > UnderSlab) { w.y = UnderSlab; v[i] = t.InverseTransformPoint(w); any = true; }
        }
        if (!any) return null;
        var m = Object.Instantiate(src); m.name = src.name + "_plaza"; m.vertices = v; m.RecalculateBounds(); return m;
    }

    static Mesh Coarse(Mesh src)
    {
        var v = src.vertices; var nrm = src.normals; var uv = src.uv; var uv2 = src.uv2; var col = src.colors32;
        if (v.Length != N * N) return null;
        int n = (N - 1) / Stride + 1;                                    // 17
        var V = new List<Vector3>(); var Nn = new List<Vector3>(); var U = new List<Vector2>(); var U2 = new List<Vector2>(); var C = new List<Color32>();
        void Add(int i, float dy) { V.Add(v[i] + Vector3.down * dy); Nn.Add(nrm[i]); U.Add(uv[i]); if (uv2.Length > 0) U2.Add(uv2[i]); if (col.Length > 0) C.Add(col[i]); }
        for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) Add(r * Stride * N + c * Stride, 0f);
        var T = new List<int>();
        for (int r = 0; r < n - 1; r++) for (int c = 0; c < n - 1; c++)
        { int a = r * n + c, b = a + 1, d = a + n, e = d + 1; T.AddRange(new[] { a, d, b, b, d, e }); }   // same winding as the source (0,65,1)
        // skirt: walk the border once, counter-clockwise seen from above, and hang a strip below each edge
        var ring = new List<int>();
        for (int c = 0; c < n; c++) ring.Add(c);
        for (int r = 1; r < n; r++) ring.Add(r * n + n - 1);
        for (int c = n - 2; c >= 0; c--) ring.Add((n - 1) * n + c);
        for (int r = n - 2; r >= 1; r--) ring.Add(r * n);
        int baseIdx = V.Count;
        foreach (var k in ring) { int r = k / n, c = k % n; Add(r * Stride * N + c * Stride, Skirt); }
        for (int i = 0; i < ring.Count; i++)
        {
            int j = (i + 1) % ring.Count; int a = ring[i], b = ring[j], la = baseIdx + i, lb = baseIdx + j;
            T.AddRange(new[] { a, b, la, b, lb, la, a, la, b, b, la, lb });   // both sides: cheap, no culling surprises
        }
        var m = new Mesh { name = src.name + "_quest" };
        m.SetVertices(V); m.SetNormals(Nn); m.SetUVs(0, U); if (U2.Count > 0) m.SetUVs(1, U2); if (C.Count > 0) m.SetColors(C);
        m.SetTriangles(T, 0); m.RecalculateBounds(); return m;
    }

    [MenuItem("Tools/Hybrid Temple/Quest optimise landscape")]
    public static string Run()
    {
        if (EditorSceneManager.GetActiveScene().path != HybridStage1Setup.HybridScene) return "open " + HybridStage1Setup.HybridScene + " first";
        EnsureLayer(); Directory.CreateDirectory(OutDir);
        var land = GameObject.Find("Landscape"); var sb = new System.Text.StringBuilder();
        long before = 0, after = 0; int far = 0, flattened = 0;
        foreach (var mf in land.transform.Find("Hill (blockout)").GetComponentsInChildren<MeshFilter>(true))
        {
            var orig = AssetDatabase.LoadAssetAtPath<Mesh>($"{SrcDir}/{mf.name}.asset") ?? mf.sharedMesh;
            var flat = FlattenUnderPlaza(orig, mf.transform); if (flat) { var fp = $"{OutDir}/{mf.name}_plaza.asset"; AssetDatabase.DeleteAsset(fp); AssetDatabase.CreateAsset(flat, fp); orig = flat; flattened++; }
            var b = mf.GetComponent<MeshRenderer>().bounds;
            float edge = Mathf.Max(0f, Vector2.Distance(new Vector2(b.center.x, b.center.z), Plaza) - new Vector2(b.extents.x, b.extents.z).magnitude);
            before += orig.triangles.Length / 3;
            Mesh use = orig;
            if (edge > FarTileM)
            {
                var path = $"{OutDir}/{mf.name}_quest.asset"; var q = Coarse(orig);
                if (q) { AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(q, path); use = q; far++; }
            }
            Undo.RecordObject(mf, "quest tiles"); mf.sharedMesh = use; after += use.triangles.Length / 3;
            var mc = mf.GetComponent<MeshCollider>(); if (mc && mc.sharedMesh != orig) { Undo.RecordObject(mc, "quest tiles"); mc.sharedMesh = orig; }
        }
        sb.AppendLine($"hill: {far} far tiles (> {FarTileM} m) coarse + skirt: {before:N0} -> {after:N0} tris (colliders keep the full mesh)");
        sb.AppendLine($"plaza: {flattened} hill tiles pushed below the slab inside its footprint (one floor, no patches)");
        int moved = 0;
        foreach (var r in land.transform.Find("Vegetation").GetComponentsInChildren<MeshRenderer>(true))
        { if (r.gameObject.layer != FarCullLayer) { Undo.RecordObject(r.gameObject, "far cull"); r.gameObject.layer = FarCullLayer; moved++; } }
        sb.AppendLine($"vegetation: {moved} objects on layer {FarCullName} (QuestPerf cull: HIGH 150 / MEDIUM 90 / LOW 60 m)");
        EditorSceneManager.MarkSceneDirty(land.scene); EditorSceneManager.SaveScene(land.scene); AssetDatabase.SaveAssets();
        return sb.ToString();
    }

    // triangles a camera at the plaza would draw for the given FarCull distance (no frustum culling: worst case, all directions)
    public static string Budget(float cull)
    {
        var eye = new Vector3(0f, 1.7f, 14f); long tris = 0, veg = 0;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.gameObject.activeInHierarchy))
        {
            var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
            if (r.gameObject.layer == FarCullLayer && Vector3.Distance(r.bounds.ClosestPoint(eye), eye) > cull) continue;   // Unity culls by bounds distance
            long t = mf.sharedMesh.triangles.LongLength / 3; tris += t; if (r.gameObject.layer == FarCullLayer) veg += t;
        }
        return $"cull {cull} m: {tris:N0} tris all directions (vegetation {veg:N0})";
    }
}
#endif
