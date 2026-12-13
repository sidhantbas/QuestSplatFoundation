#if UNITY_EDITOR
// Hybrid temple, Stage 2: watertight ProBuilder starter blockout at the v4 splat's measured coordinates + validator.
//   Tools > Hybrid Temple > 2 Spawn ProBuilder blockout   (re-running replaces the previous blockout)
//   Tools > Hybrid Temple > Gate 2 validate watertight     (blockout, or the current selection)
// Heights were measured from the v4 splat (scripts: dominant surface of solid splats, Unity metres, 2026-12-07):
//   plaza ground -0.50 | colonnade deck 0.63 (left) / 0.73 (right) | stage deck 1.83 | stage apron 0.93
//   attic block x +-10.8, y 19.1..23.5, z -6.4..6.1
// Every piece is a closed solid: boxes from ShapeGenerator.GenerateCube, the stage as a stepped side profile extruded
// across its width (AppendElements.CreateShapeFromPolygon: two caps + one quad per profile edge). Step nosings get a
// 0.015 m bevel (ProBuilder bevels are single-segment; the 2-3 segment round needs Blender or a chamfer pass).
// These are STARTERS: refine in ProBuilder (vertex snap to the splat), then re-run Gate 2.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using UnityEngine.Rendering;

public static class HybridStage2Blockout
{
    const string GroupName = "ProBuilder blockout (Stage 2)";
    const string MatPath = "Assets/Materials/Hybrid/HybridStone_blockout.mat";
    // measured (see header)
    const float Plaza = -0.50f, DeckL = 0.63f, DeckR = 0.73f, Stage = 1.83f, Apron = 0.93f, Base = -0.80f;

    static Material StoneMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (m) return m;
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(MatPath));
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "HybridStone_blockout" };
        m.SetColor("_BaseColor", new Color(208 / 255f, 198 / 255f, 178 / 255f)); m.SetFloat("_Smoothness", 0.15f); m.SetFloat("_Metallic", 0f);
        m.renderQueue = (int)RenderQueue.Geometry;                       // 2000: opaque, writes depth -> hides splats behind
        AssetDatabase.CreateAsset(m, MatPath); return m;
    }

    static Transform Parent()
    {
        var vis = GameObject.Find("01_Watertight_Visual_Meshes");
        if (!vis) throw new System.Exception("run Tools > Hybrid Temple > 1 Setup scene first");
        var old = vis.transform.Find(GroupName); if (old) Undo.DestroyObjectImmediate(old.gameObject);
        var g = new GameObject(GroupName); Undo.RegisterCreatedObjectUndo(g, GroupName); g.transform.SetParent(vis.transform, false); return g.transform;
    }

    static ProBuilderMesh Finish(ProBuilderMesh pb, string name, Transform parent, Material mat)
    {
        pb.gameObject.name = name; pb.transform.SetParent(parent, true);
        foreach (var c in pb.GetComponents<Collider>()) Object.DestroyImmediate(c);      // colliders are Stage 4's job
        pb.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (SignedVolume(pb) < 0) { foreach (var f in pb.faces) f.Reverse(); }         // outward normals
        pb.ToMesh(); pb.Refresh();
        Undo.RegisterCreatedObjectUndo(pb.gameObject, name); return pb;
    }

    static ProBuilderMesh Box(string name, Vector3 min, Vector3 max, Transform parent, Material mat)
    {
        var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, max - min);
        pb.transform.position = (min + max) * 0.5f; return Finish(pb, name, parent, mat);
    }

    // side profile in (z, y), extruded along +x from xMin to xMax
    static ProBuilderMesh Prism(string name, List<Vector2> zy, float xMin, float xMax, Transform parent, Material mat)
    {
        var pb = ProBuilderMesh.Create(); pb.transform.position = Vector3.zero;
        var pts = zy.Select(p => new Vector3(0f, p.y, p.x)).ToList();
        var res = pb.CreateShapeFromPolygon(pts, xMax - xMin, false);
        if (res.status != ActionResult.Status.Success) throw new System.Exception(name + ": " + res.notification);
        var lo = pb.positions.Min(p => p.x);
        pb.transform.position = new Vector3(xMin - lo, 0f, 0f);
        return Finish(pb, name, parent, mat);
    }

    static void Descend(List<Vector2> p, ref float z, ref float y, float toY, int steps, float tread)
    {
        float rise = (y - toY) / steps;
        for (int i = 0; i < steps; i++) { y -= rise; p.Add(new Vector2(z, y)); z += tread; p.Add(new Vector2(z, y)); }
    }

    static int BevelNosings(ProBuilderMesh pb, float amount)
    {
        var picks = new List<Edge>();
        foreach (var we in WingedEdge.GetWingedEdges(pb, pb.faces))
        {
            if (we.opposite == null || we.edge.local.a > we.edge.local.b) continue;        // each shared edge once
            var n1 = UnityEngine.ProBuilder.Math.Normal(pb, we.face); var n2 = UnityEngine.ProBuilder.Math.Normal(pb, we.opposite.face);
            Face riser = Vector3.Dot(n1, Vector3.forward) > 0.9f && Vector3.Dot(n2, Vector3.up) > 0.9f ? we.face
                       : Vector3.Dot(n2, Vector3.forward) > 0.9f && Vector3.Dot(n1, Vector3.up) > 0.9f ? we.opposite.face : null;
            if (riser == null) continue;
            float edgeY = (pb.positions[we.edge.local.a].y + pb.positions[we.edge.local.b].y) * 0.5f;
            float riserTop = riser.distinctIndexes.Max(i => pb.positions[i].y);
            if (Mathf.Abs(edgeY - riserTop) < 1e-3f) picks.Add(we.edge.local);             // convex nosing, not the inner corner
        }
        if (picks.Count == 0) return 0;
        var made = Bevel.BevelEdges(pb, picks, amount);
        pb.ToMesh(); pb.Refresh();
        return made == null ? -1 : picks.Count;
    }

    [MenuItem("Tools/Hybrid Temple/2 Spawn ProBuilder blockout")]
    public static string Spawn()
    {
        var parent = Parent(); var mat = StoneMaterial(); var log = new System.Text.StringBuilder();
        // 1 plaza + colonnade floor: closed slabs; deck tops = base of the column plinths
        Box("PB plaza floor slab", new Vector3(-36f, Plaza - 0.3f, 8.5f), new Vector3(36f, Plaza, 24.5f), parent, mat);
        Box("PB colonnade deck L", new Vector3(-32.4f, Base, -3.3f), new Vector3(-10.5f, DeckL, 4.9f), parent, mat);
        Box("PB colonnade deck R", new Vector3(10.5f, Base, -3.3f), new Vector3(32.4f, DeckR, 4.9f), parent, mat);
        // 2 stage deck + front steps: deck 1.83 -> 5 steps -> apron 0.93 -> 8 steps -> plaza -0.50
        var p = new List<Vector2> { new Vector2(-1.7f, Base), new Vector2(-1.7f, Stage) };
        float z = 4.6f, y = Stage; p.Add(new Vector2(z, y));
        Descend(p, ref z, ref y, Apron, 5, 0.30f);
        z = 9.0f; p.Add(new Vector2(z, y));
        Descend(p, ref z, ref y, Plaza, 8, 0.35f);
        p.Add(new Vector2(z, Base));
        var stage = Prism("PB stage deck + front steps", p, -7.6f, 7.6f, parent, mat);
        int bev = BevelNosings(stage, 0.015f);
        log.AppendLine(bev > 0 ? $"stage: {bev} step nosings bevelled 0.015 m" : bev == 0 ? "stage: no nosing edges found" : "stage: bevel failed, left sharp");
        // 3 attic block + roof cap over the hazy cornice
        Box("PB attic + roof cap", new Vector3(-10.8f, 19.1f, -6.4f), new Vector3(10.8f, 23.5f, 6.1f), parent, mat);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(parent.gameObject.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(parent.gameObject.scene);
        return log + Validate(parent.GetComponentsInChildren<MeshFilter>());
    }

    // ---------- Gate 2 ----------
    static float SignedVolume(ProBuilderMesh pb)
    {
        double v = 0; var pos = pb.positions;
        foreach (var f in pb.faces) { var t = f.indexes; for (int i = 0; i < t.Count; i += 3) v += Vector3.Dot(pos[t[i]], Vector3.Cross(pos[t[i + 1]], pos[t[i + 2]])); }
        return (float)(v / 6.0);
    }

    [MenuItem("Tools/Hybrid Temple/Gate 2 validate watertight")]
    public static string ValidateMenu()
    {
        var sel = Selection.gameObjects.SelectMany(g => g.GetComponentsInChildren<MeshFilter>()).ToArray();
        if (sel.Length == 0) { var g = GameObject.Find(GroupName); if (g) sel = g.GetComponentsInChildren<MeshFilter>(); }
        var r = Validate(sel); Debug.Log(r); return r;
    }

    public static string Validate(IEnumerable<MeshFilter> filters)
    {
        var sb = new System.Text.StringBuilder("Gate 2 (weld 0.1 mm): name | tris | naked edges | non-manifold edges | flipped-winding edges | zero-area tris | volume m3 | result\n");
        bool all = true;
        foreach (var mf in filters)
        {
            var m = mf.sharedMesh; if (!m) continue;
            var v = m.vertices; var weld = new int[v.Length]; var key = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++) { var k = Vector3Int.RoundToInt(v[i] * 10000f); if (!key.TryGetValue(k, out var id)) key[k] = id = key.Count; weld[i] = id; }
            var tri = m.triangles; var und = new Dictionary<(int, int), int>(); var dir = new Dictionary<(int, int), int>();
            int zero = 0; double vol = 0;
            for (int i = 0; i < tri.Length; i += 3)
            {
                Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
                if (Vector3.Cross(b - a, c - a).magnitude < 1e-8f) zero++;
                vol += Vector3.Dot(a, Vector3.Cross(b, c)) / 6.0;
                int[] w = { weld[tri[i]], weld[tri[i + 1]], weld[tri[i + 2]] };
                for (int e = 0; e < 3; e++)
                {
                    int p = w[e], q = w[(e + 1) % 3]; if (p == q) continue;
                    var u = p < q ? (p, q) : (q, p); und[u] = und.TryGetValue(u, out var n) ? n + 1 : 1;
                    dir[(p, q)] = dir.TryGetValue((p, q), out var d) ? d + 1 : 1;
                }
            }
            int naked = und.Values.Count(n => n == 1), nonman = und.Values.Count(n => n > 2), flip = dir.Values.Count(n => n > 1);
            var s = mf.transform.lossyScale; vol *= s.x * s.y * s.z;
            bool ok = naked == 0 && nonman == 0 && flip == 0 && zero == 0 && vol > 0; all &= ok;
            sb.AppendLine($"{mf.name} | {tri.Length / 3} | {naked} | {nonman} | {flip} | {zero} | {vol:0.00} | {(ok ? "PASS" : "FAIL")}");
        }
        sb.AppendLine(all ? "GATE 2 PASS: all meshes closed, manifold, consistently wound, outward (positive volume)" : "GATE 2 FAIL: see rows above");
        return sb.ToString();
    }
}
#endif
