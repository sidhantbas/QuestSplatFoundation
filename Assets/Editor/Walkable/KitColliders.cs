// Walk colliders from the clean kit: replaces the splat-derived pieces where the kit meshes now stand.
//   Tools > Walkable > Colliders from kit
//     Columns    one collider set per kit column (all 28): plinth box + shaft capsule, measured from the column mesh
//                (the splat detection only found 24 columns)
//                (and the tall wall boxes the splat pass used for the 4 columns it missed are removed)
//     Floors     the splat floor height field minus its triangles under the kit stairs (-> WalkableFloor_kit.asset,
//                the original WalkableFloor.asset is left alone), plus the kit stairs meshes themselves as
//                MeshColliders "kit stairs left/right" (exact treads and risers: what FootIK plants the feet on)
//                and "kit stage ..." (the v3 stage tiers + apron from TempleV3, when present)
//     WalkSurface rebuilt from that floor (WalkSurfaceBuilder: smoothed ramps, kit stairs take priority)
//     XR Origin  CharacterController enabled (it was saved disabled, so the rig moved without collision)
//   Then reports how far the walk colliders sit from the visible kit meshes.
// Re-run after Tools > Walkable > Build colliders (that rebuilds Floors / Columns from the splat json).
// CLI: unity command script eval 'return KitColliders.Build();'   (also Check())
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class KitColliders
{
    const string ColumnsRoot = "Structure: columns (Ionic kit, 28)";
    const string KitRoot = "Structure: entablature + balustrade + stairs (kit)";
    const string SourceFloor = "Assets/Walkable/Generated/WalkableFloor.asset";
    const string KitFloor = "Assets/Walkable/Generated/WalkableFloor_kit.asset";

    [MenuItem("Tools/Walkable/Colliders from kit")]
    static void Menu() => Debug.Log(Build());

    public static string Build()
    {
        var log = new StringBuilder();
        var walk = GameObject.Find("Walkable");
        if (!walk) return "no Walkable root (run Tools > Walkable > Build colliders first)";
        bool show = walk.TryGetComponent(out WalkableDebugView dv) && dv.ShowColliders;
        log.AppendLine(Columns(walk.transform, show));
        log.AppendLine(Floors(walk.transform, show));
        log.AppendLine(WalkSurfaceBuilder.Build());

        var origin = Object.FindFirstObjectByType<XROrigin>();
        if (origin && origin.TryGetComponent(out CharacterController rigCc))
        { rigCc.enabled = true; EditorUtility.SetDirty(rigCc); log.AppendLine("XR Origin CharacterController: enabled"); }
        var guide = Object.FindFirstObjectByType<GuideCompanion>(FindObjectsInactive.Include);
        if (guide && guide.TryGetComponent(out CharacterController gcc))
        {
            gcc.skinWidth = 0.03f; gcc.stepOffset = 0.3f; gcc.slopeLimit = 45f;
            gcc.center = new Vector3(0, gcc.height / 2 - gcc.skinWidth, 0);
            EditorUtility.SetDirty(gcc);
            log.AppendLine($"Guide CharacterController: skin {gcc.skinWidth} center {gcc.center.y:F2} (soles on the floor)");
        }
        EditorSceneManager.MarkSceneDirty(walk.scene);
        AssetDatabase.SaveAssets();
        log.Append(Check());
        return log.ToString();
    }

    // ---- columns: plinth box + shaft capsule per kit column, in the column's own (tilted, scaled) frame
    static string Columns(Transform walk, bool show)
    {
        var kit = GameObject.Find(ColumnsRoot);
        if (!kit) return "no kit columns in the scene";
        var root = walk.Find("Columns");
        if (root) Object.DestroyImmediate(root.gameObject);
        root = new GameObject("Columns").transform;
        root.SetParent(walk, false);
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Walkable/Generated/WalkableColumn.mat");
        int n = 0;
        foreach (Transform c in kit.transform)
        {
            var mf = c.GetComponentInChildren<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
            var M = mf.transform.localToWorldMatrix;
            var local = mf.sharedMesh.vertices.Select(v => c.InverseTransformPoint(M.MultiplyPoint3x4(v))).ToArray();
            float y0 = local.Min(v => v.y), y1 = local.Max(v => v.y);
            // plinth: the square block at the foot (vertices more than 0.53 m out, within the bottom 0.8 m)
            var foot = local.Where(v => v.y < y0 + 0.8f && Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.z)) > 0.53f).ToArray();
            float px = foot.Length > 0 ? foot.Max(v => Mathf.Abs(v.x)) : 0.6f, pz = foot.Length > 0 ? foot.Max(v => Mathf.Abs(v.z)) : 0.6f;
            float ptop = foot.Length > 0 ? foot.Max(v => v.y) : y0 + 0.4f;
            // shaft: median radius of the middle third
            var mid = local.Where(v => v.y > y0 + (y1 - y0) * 0.33f && v.y < y0 + (y1 - y0) * 0.66f).Select(v => new Vector2(v.x, v.z).magnitude).OrderBy(r => r).ToArray();
            float rs = mid.Length > 0 ? mid[(int)(mid.Length * 0.9f)] : 0.5f;

            var go = new GameObject(c.name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(c.position, c.rotation);
            go.transform.localScale = c.lossyScale;
            go.isStatic = true;
            var box = go.AddComponent<BoxCollider>();
            float bh = ptop - y0 + 0.3f;                                          // 0.3 m into the floor
            box.size = new Vector3(2 * px, bh, 2 * pz); box.center = new Vector3(0, ptop - bh / 2, 0);
            var cap = go.AddComponent<CapsuleCollider>();
            cap.direction = 1; cap.radius = rs; cap.height = y1 - ptop + 2 * rs; cap.center = new Vector3(0, (ptop + y1) / 2, 0);
            // debug view: a scaled primitive capsule mesh (WalkableDebugView toggles renderers under Walkable)
            var vis = new GameObject("debug shape"); vis.transform.SetParent(go.transform, false);
            vis.transform.localPosition = cap.center; vis.transform.localScale = new Vector3(2 * rs, (y1 - ptop) / 2, 2 * rs);
            vis.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("New-Capsule.fbx");
            var r = vis.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.enabled = show;
            n++;
        }
        // the splat pass covered the columns it could not detect with tall thin wall boxes; the kit columns replace them
        int removed = 0;
        var walls = walk.Find("Walls");
        if (walls)
            foreach (var w in walls.Cast<Transform>().ToList())
            {
                var b = w.GetComponent<Collider>().bounds; if (b.size.y < 2f) continue;
                foreach (Transform c in kit.transform)
                {
                    float dx = Mathf.Max(Mathf.Abs(b.min.x - c.position.x), Mathf.Abs(b.max.x - c.position.x));
                    float dz = Mathf.Max(Mathf.Abs(b.min.z - c.position.z), Mathf.Abs(b.max.z - c.position.z));
                    if (Mathf.Max(dx, dz) < 0.8f) { Object.DestroyImmediate(w.gameObject); removed++; break; }
                }
            }
        return $"Columns: {n} kit columns -> plinth box + shaft capsule each (was 24 splat-detected capsules); " +
               $"{removed} wall boxes that stood in for undetected columns removed";
    }

    // ---- floors: splat height field minus what the kit stairs cover, plus the kit stairs as exact colliders
    static string Floors(Transform walk, bool show)
    {
        var floorsT = walk.Find("Floors");
        var kit = GameObject.Find(KitRoot);
        if (!floorsT || !kit) return "no Walkable/Floors or kit root";
        var src = AssetDatabase.LoadAssetAtPath<Mesh>(SourceFloor);
        if (!src) return "missing " + SourceFloor;
        foreach (var old in floorsT.Cast<Transform>().Where(t => t.name.StartsWith("kit")).ToList()) Object.DestroyImmediate(old.gameObject);
        var floorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Walkable/Generated/WalkableFloor.mat");

        var stairs = new List<MeshCollider>();
        foreach (var side in new[] { "left", "right" })
        {
            var s = kit.transform.Find("stairs " + side);
            var mesh = s ? s.GetComponent<MeshFilter>().sharedMesh : null; if (!mesh) continue;
            var go = new GameObject("kit stairs " + side) { layer = WalkSurfaceBuilder.FloorDetailLayer, isStatic = true };
            go.transform.SetParent(floorsT, true);
            go.transform.SetPositionAndRotation(s.position, s.rotation); go.transform.localScale = s.lossyScale;
            var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; stairs.Add(mc);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = floorMat; r.enabled = show;
        }
        // the v3 stage tiers + apron (TempleV3, Blender): exact colliders like the stairs, the splat floor under them goes
        var stage = GameObject.Find(TempleV3.RootName + "/stage tiers");
        if (stage)
            foreach (var mf in stage.GetComponentsInChildren<MeshFilter>())
            {
                var go = new GameObject("kit stage " + mf.name) { layer = WalkSurfaceBuilder.FloorDetailLayer, isStatic = true };
                go.transform.SetParent(floorsT, true);
                go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); go.transform.localScale = mf.transform.lossyScale;
                var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; stairs.Add(mc);
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = floorMat; r.enabled = show;
            }
        Physics.SyncTransforms();

        // drop the splat floor triangles whose centre lies over a kit stair (vertical ray hits it)
        var v = src.vertices; var t = src.triangles; var F = floorsT.localToWorldMatrix;
        var keep = new List<int>(t.Length); int cut = 0;
        for (int i = 0; i < t.Length; i += 3)
        {
            var c = F.MultiplyPoint3x4((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f);
            bool covered = KitY(stairs, c, out _);
            // a triangle straddling the stairs' edge also goes if a corner pokes up through a kit step (FootIK would
            // plant a foot on that invisible lip)
            for (int k = 0; k < 3 && !covered; k++)
            {
                var p = F.MultiplyPoint3x4(v[t[i + k]]);
                if (KitY(stairs, p, out float ky) && p.y > ky + 0.03f) covered = true;
            }
            if (covered) { cut++; continue; }
            keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]);
        }
        var dst = AssetDatabase.LoadAssetAtPath<Mesh>(KitFloor);
        bool create = !dst;
        if (create) dst = new Mesh();
        dst.Clear(); dst.name = "WalkableFloor_kit"; dst.indexFormat = IndexFormat.UInt32;
        dst.vertices = v; dst.triangles = keep.ToArray(); dst.RecalculateNormals(); dst.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(dst, KitFloor); else EditorUtility.SetDirty(dst);
        floorsT.GetComponent<MeshFilter>().sharedMesh = dst;
        var fc = floorsT.GetComponent<MeshCollider>(); fc.sharedMesh = null; fc.sharedMesh = dst;
        return $"Floors: kit stairs colliders {stairs.Count} ({string.Join(", ", stairs.Select(s => s.sharedMesh.triangles.Length / 3 + " tris"))}); " +
               $"splat floor {t.Length / 3} tris -> {keep.Count / 3} ({cut} under the kit stairs removed) -> {KitFloor}";
    }

    static bool KitY(List<MeshCollider> stairs, Vector3 p, out float y)
    {
        y = float.MinValue; bool any = false;
        var ray = new Ray(new Vector3(p.x, p.y + 6f, p.z), Vector3.down);
        foreach (var mc in stairs) if (mc.Raycast(ray, out var h, 14f)) { any = true; y = Mathf.Max(y, h.point.y); }
        return any;
    }

    // ---- how far the walk colliders sit from the visible kit stairs, and that every column blocks
    public static string Check()
    {
        Physics.SyncTransforms();
        var sb = new StringBuilder();
        var kit = GameObject.Find(KitRoot);
        var temps = new List<GameObject>();
        foreach (var n in new[] { "stairs left", "stairs right" })
        {
            var s = kit.transform.Find(n);
            var t = new GameObject("_vis " + n) { hideFlags = HideFlags.HideAndDontSave, layer = 31 };
            t.transform.SetPositionAndRotation(s.position, s.rotation); t.transform.localScale = s.lossyScale;
            t.AddComponent<MeshCollider>().sharedMesh = s.GetComponent<MeshFilter>().sharedMesh; temps.Add(t);
        }
        Physics.SyncTransforms();
        var eDetail = new List<float>(); var eWalk = new List<float>(); int noWalk = 0;
        for (float x = -34f; x <= 34f; x += 0.5f)
        {
            if (Mathf.Abs(x) < 10.5f) continue;
            for (float z = -6f; z <= 10f; z += 0.25f)
            {
                var o = new Vector3(x, 8f, z);
                if (!Physics.Raycast(o, Vector3.down, out var hv, 16f, 1 << 31)) continue;
                if (Physics.Raycast(o, Vector3.down, out var hd, 16f, 1 << WalkSurfaceBuilder.FloorDetailLayer)) eDetail.Add(hd.point.y - hv.point.y);
                if (Physics.Raycast(o, Vector3.down, out var hw, 16f, 1 << WalkSurfaceBuilder.WalkSurfaceLayer)) eWalk.Add(hw.point.y - hv.point.y); else noWalk++;
            }
        }
        foreach (var t in temps) Object.DestroyImmediate(t);
        sb.AppendLine($"vs the visible kit stairs: foot-placement floor {Stats(eDetail)}");
        sb.AppendLine($"                           walk surface (smoothed) {Stats(eWalk)}  no walk surface: {noWalk}");

        // every kit column blocks a capsule walking into it from the front
        var cols = GameObject.Find(ColumnsRoot); int blocked = 0; var open = new List<string>();
        foreach (Transform c in cols.transform)
        {
            var p = c.position + Vector3.up * 1.2f;
            var hit = Physics.CapsuleCast(p + Vector3.forward * 2f + Vector3.up * 0.3f, p + Vector3.forward * 2f - Vector3.up * 0.3f, 0.2f, Vector3.back, out var h, 3f, ~((1 << 2) | (1 << WalkSurfaceBuilder.FloorDetailLayer)), QueryTriggerInteraction.Ignore);
            if (hit && h.collider.transform.parent && h.collider.transform.parent.name == "Columns") blocked++; else open.Add(c.name + (hit ? " (hit " + h.collider.name + ")" : ""));
        }
        sb.AppendLine($"columns that block a walker: {blocked}/{cols.transform.childCount}" + (open.Count > 0 ? "  not: " + string.Join(", ", open) : ""));
        return sb.ToString();
    }

    static string Stats(List<float> e)
    {
        if (e.Count == 0) return "n/a";
        var s = e.Select(Mathf.Abs).OrderBy(x => x).ToList();
        return $"n {s.Count}  median {s[s.Count / 2] * 100:F1} cm  p90 {s[(int)(0.9f * (s.Count - 1))] * 100:F1} cm  max {s[s.Count - 1] * 100:F1} cm  >12 cm {s.Count(x => x > 0.12f) * 100f / s.Count:F0}%";
    }
}
