// Smooth walk surface: what the CharacterControllers (guide + XR rig) actually walk on.
//   Tools > Walkable > Build walk surface     reads the Walkable/Floors height field (the splat floor, 0.1 m cells,
//                                             bumpy, vertical risers) and makes Walkable/WalkSurface:
//                                               - edge-aware smoothing (Sigma): splat bumps average out (no
//                                                 more hopping / jitter), each step or tier up to ConnectMax
//                                                 becomes a smooth ramp (stairs, stage tiers, terrace edges)
//                                               - taller drops (stage front wall, piers, plinths) stay walls
//                                             The original Floors collider moves to layer "FloorDetail", which
//                                             collides with nothing but is still hit by raycasts, so FootIK keeps
//                                             planting the feet on the real treads. WalkSurface is on layer
//                                             "WalkSurface", which FootIK ignores.
//   Tools > Walkable > Remove walk surface    back to the original Floors collider.
//                                             Samples every MeshCollider under Walkable/Floors: children named
//                                             "kit ..." (the clean kit stairs, added by KitColliders) win over the
//                                             splat height field wherever they are hit.
// Re-run after Tools > Walkable > Build colliders. CLI: unity command script eval 'return WalkSurfaceBuilder.Build();'
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class WalkSurfaceBuilder
{
    public const int FloorDetailLayer = 21, WalkSurfaceLayer = 22;
    const float Cell = 0.1f;
    const float Sigma = 0.25f;         // smoothing radius (m): a 0.3 m step becomes a ~29 deg ramp
    const float ConnectMax = 0.60f;    // cells differing by more than this are not mixed (walls stay walls)
    const string MeshPath = "Assets/Walkable/Generated/walk_surface.asset";

    [MenuItem("Tools/Walkable/Build walk surface")]
    static void BuildMenu() => Debug.Log(Build());

    [MenuItem("Tools/Walkable/Remove walk surface")]
    static void RemoveMenu() => Debug.Log(Remove());

    public static string Remove()
    {
        var floors = GameObject.Find("Walkable/Floors");
        var ws = GameObject.Find("Walkable/WalkSurface");
        if (ws) Object.DestroyImmediate(ws);
        if (floors) floors.layer = 0;
        SetAisleSteps(true);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        return "walk surface removed; Floors back on the Default layer";
    }

    public static string Build()
    {
        var floorsGo = GameObject.Find("Walkable/Floors");
        if (!floorsGo) return "no Walkable/Floors in the open scene (run Tools > Walkable > Build colliders)";
        var floor = floorsGo.GetComponent<MeshCollider>();
        var kit = new List<MeshCollider>();
        foreach (var c in floorsGo.GetComponentsInChildren<MeshCollider>()) if (c != floor && c.name.StartsWith("kit")) kit.Add(c);
        EnsureLayers();
        floorsGo.layer = 0;
        // Floors may carry the trimmed mesh (KitColliders cuts the splat floor under the kit stairs for FootIK);
        // the walk surface falls back to the full, untrimmed splat floor so nothing is missing at the kit's edges.
        GameObject tmpSrc = null;
        var srcMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Walkable/Generated/WalkableFloor.asset");
        if (kit.Count > 0 && srcMesh && floor.sharedMesh != srcMesh)
        {
            tmpSrc = new GameObject("_untrimmed floor") { hideFlags = HideFlags.HideAndDontSave };
            tmpSrc.transform.SetPositionAndRotation(floorsGo.transform.position, floorsGo.transform.rotation);
            tmpSrc.transform.localScale = floorsGo.transform.lossyScale;
            floor = tmpSrc.AddComponent<MeshCollider>(); floor.sharedMesh = srcMesh;
        }
        Physics.SyncTransforms();

        // 1. sample the floor height field (kit stairs first, then the splat floor)
        var b = floor.bounds;
        foreach (var c in kit) b.Encapsulate(c.bounds);
        int nx = Mathf.CeilToInt(b.size.x / Cell) + 1, nz = Mathf.CeilToInt(b.size.z / Cell) + 1;
        float x0 = b.min.x, z0 = b.min.z, top = b.max.y + 1f;
        var h0 = new float[nx, nz];
        int valid = 0;
        for (int i = 0; i < nx; i++)
            for (int k = 0; k < nz; k++)
            {
                h0[i, k] = float.NaN;
                var o = new Vector3(x0 + i * Cell, top, z0 + k * Cell);
                float best = float.NaN;
                // kit stairs: any hit counts. A ray landing exactly on a (slightly leaning) riser hits the riser, at a
                // height between the two treads, and would miss the lower tread from inside the step.
                foreach (var c in kit)
                    if (c.Raycast(new Ray(o, Vector3.down), out var kh, b.size.y + 2f) && !(kh.point.y <= best)) best = kh.point.y;
                if (float.IsNaN(best))   // just past a kit edge: reach 6 cm so the surface runs right up to the visible edge
                    foreach (var off in new[] { new Vector3(0.06f, 0, 0), new Vector3(-0.06f, 0, 0), new Vector3(0, 0, 0.06f), new Vector3(0, 0, -0.06f) })
                        foreach (var c in kit)
                            if (c.Raycast(new Ray(o + off, Vector3.down), out var ke, b.size.y + 2f) && ke.normal.y > 0.5f && !(ke.point.y <= best)) best = ke.point.y;
                if (float.IsNaN(best) && floor.Raycast(new Ray(o, Vector3.down), out var hit, b.size.y + 2f) && hit.normal.y > 0.5f) best = hit.point.y;
                if (!float.IsNaN(best)) { h0[i, k] = best; valid++; }
            }

        if (tmpSrc) Object.DestroyImmediate(tmpSrc);

        // 2. edge-aware smoothing: each cell becomes the Gaussian-weighted mean of the cells within 3 sigma whose
        //    height is within ConnectMax of its own. A step of 0.3 m turns into a smooth ramp (about 29 deg at
        //    sigma 0.25 m), a flight of stairs into one slope, splat bumps average out; walls taller than ConnectMax
        //    (stage front, piers, plinths) are never mixed in, so they stay walls.
        int R = Mathf.CeilToInt(3f * Sigma / Cell);
        var wk = new float[2 * R + 1, 2 * R + 1];
        for (int a = -R; a <= R; a++)
            for (int e = -R; e <= R; e++)
                wk[a + R, e + R] = Mathf.Exp(-(a * a + e * e) * Cell * Cell / (2f * Sigma * Sigma));
        var h = new float[nx, nz];
        for (int i = 0; i < nx; i++)
            for (int k = 0; k < nz; k++)
            {
                float c = h0[i, k]; h[i, k] = c; if (float.IsNaN(c)) continue;
                double sw = 0, sh = 0;
                for (int a = -R; a <= R; a++)
                {
                    int p = i + a; if (p < 0 || p >= nx) continue;
                    for (int e = -R; e <= R; e++)
                    {
                        int q = k + e; if (q < 0 || q >= nz) continue;
                        float v = h0[p, q]; if (float.IsNaN(v) || Mathf.Abs(v - c) > ConnectMax) continue;
                        float wt = wk[a + R, e + R]; sw += wt; sh += wt * v;
                    }
                }
                h[i, k] = (float)(sh / sw);
            }

        // 4. mesh: one vertex per cell, two triangles per 2x2 block (one where a corner is missing).
        //    Cliffs become steep faces, which the controllers treat as walls.
        var idx = new int[nx, nz];
        var verts = new List<Vector3>(valid);
        for (int i = 0; i < nx; i++)
            for (int k = 0; k < nz; k++)
            {
                idx[i, k] = -1;
                if (!float.IsNaN(h[i, k])) { idx[i, k] = verts.Count; verts.Add(new Vector3(x0 + i * Cell, h[i, k], z0 + k * Cell)); }
            }
        var tris = new List<int>(valid * 6);
        for (int i = 0; i < nx - 1; i++)
            for (int k = 0; k < nz - 1; k++)
            {
                int a = idx[i, k], bb = idx[i + 1, k], c = idx[i + 1, k + 1], d = idx[i, k + 1];
                int n = (a >= 0 ? 1 : 0) + (bb >= 0 ? 1 : 0) + (c >= 0 ? 1 : 0) + (d >= 0 ? 1 : 0);
                if (n == 4) { tris.AddRange(new[] { a, d, c, a, c, bb }); }
                else if (n == 3)
                {
                    var t = new List<int>(3); foreach (var v in new[] { a, d, c, bb }) if (v >= 0) t.Add(v);
                    tris.AddRange(t);
                }
            }
        var mesh = new Mesh { name = "walk_surface", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        System.IO.Directory.CreateDirectory("Assets/Walkable/Generated");
        AssetDatabase.DeleteAsset(MeshPath);
        AssetDatabase.CreateAsset(mesh, MeshPath);

        // 5. scene objects
        var old = GameObject.Find("Walkable/WalkSurface"); if (old) Object.DestroyImmediate(old);
        var go = new GameObject("WalkSurface");
        go.transform.SetParent(floorsGo.transform.parent, false);
        go.layer = WalkSurfaceLayer;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();   // invisible; WalkableDebugView-style toggle via the renderer
        mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Walkable/Generated/WalkableFloor.mat");
        mr.enabled = false;
        floorsGo.layer = FloorDetailLayer;
        foreach (var c in kit) c.gameObject.layer = FloorDetailLayer;
        SetAisleSteps(false);                       // the ramps replace the stage-aisle half steps
        foreach (var fik in Object.FindObjectsByType<FootIK>(FindObjectsSortMode.None))
        { fik.groundMask = ~(1 << WalkSurfaceLayer); EditorUtility.SetDirty(fik); }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());

        int up = 0, down = 0;
        for (int i = 0; i < nx; i++)
            for (int k = 0; k < nz; k++)
            {
                if (float.IsNaN(h0[i, k])) continue;
                if (h[i, k] - h0[i, k] > 0.02f) up++; else if (h[i, k] - h0[i, k] < -0.02f) down++;
            }
        return $"walk surface: {nx}x{nz} cells, {valid} floor cells ({up} raised, {down} lowered by > 2 cm), " +
               $"{verts.Count} verts, {tris.Count / 3} tris -> {MeshPath}";
    }

    static void SetAisleSteps(bool on)
    {
        var aisle = GameObject.Find("Backstage/StageAisle");
        if (!aisle) return;
        foreach (var c in aisle.GetComponentsInChildren<Collider>(true)) c.enabled = on;
    }

    static void EnsureLayers()
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        void Name(int i, string n) { var p = layers.GetArrayElementAtIndex(i); if (string.IsNullOrEmpty(p.stringValue)) p.stringValue = n; }
        Name(20, "Interior"); Name(FloorDetailLayer, "FloorDetail"); Name(WalkSurfaceLayer, "WalkSurface");
        tm.ApplyModifiedProperties();
        for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(FloorDetailLayer, i, true);   // raycast-only layer
    }
}
