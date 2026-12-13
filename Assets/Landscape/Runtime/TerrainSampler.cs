// Reads the landscape at a point: ground position, normal, and the ground-layer weights the hill builder wrote
// into the terrain mesh's vertex colours (r grass, g path dirt, b rock, a cobble), plus whether the triangle is
// terrace paving. Used by the editor vegetation placement and by FoliageField at runtime (so grass and flowers
// follow exactly the same rules as the ground textures, with no extra data to store).
using System.Collections.Generic;
using UnityEngine;

public class TerrainSampler
{
    class Tile { public int[] tris; public Color[] col; public bool[] paving; }
    readonly Dictionary<Collider, Tile> tiles = new Dictionary<Collider, Tile>();
    readonly RaycastHit[] hits = new RaycastHit[24];

    public TerrainSampler(Transform root)
    {
        foreach (var mc in root.GetComponentsInChildren<MeshCollider>())
        {
            var mesh = mc.sharedMesh;
            if (!mesh || !mesh.isReadable) continue;
            var t = new Tile { tris = mesh.triangles, col = mesh.colors };
            if (t.col == null || t.col.Length != mesh.vertexCount) continue;
            var mr = mc.GetComponent<MeshRenderer>();
            t.paving = new bool[t.tris.Length / 3];
            int start = 0;   // mesh.triangles (and MeshCollider triangleIndex) concatenate the submeshes in order
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                int cnt = (int)mesh.GetIndexCount(s) / 3;
                var m = mr && s < mr.sharedMaterials.Length ? mr.sharedMaterials[s] : null;
                bool pav = m && m.name.StartsWith("Paving");
                for (int k = 0; k < cnt && start + k < t.paving.Length; k++) t.paving[start + k] = pav;
                start += cnt;
            }
            tiles[mc] = t;
        }
    }

    public int TileCount => tiles.Count;

    public bool Sample(float x, float z, out Vector3 pos, out Vector3 normal, out Color w, out bool paving)
    {
        pos = default; normal = Vector3.up; w = default; paving = false;
        int n = Physics.RaycastNonAlloc(new Ray(new Vector3(x, 1000f, z), Vector3.down), hits, 2000f, ~0, QueryTriggerInteraction.Ignore);
        int bi = -1; float best = float.MaxValue;
        for (int i = 0; i < n; i++)
            if (hits[i].distance < best && tiles.ContainsKey(hits[i].collider)) { best = hits[i].distance; bi = i; }
        if (bi < 0) return false;
        var h = hits[bi]; var t = tiles[h.collider];
        int ti = h.triangleIndex;
        if (ti < 0 || ti * 3 + 2 >= t.tris.Length) return false;
        var b = h.barycentricCoordinate;
        w = t.col[t.tris[ti * 3]] * b.x + t.col[t.tris[ti * 3 + 1]] * b.y + t.col[t.tris[ti * 3 + 2]] * b.z;
        pos = h.point; normal = h.normal; paving = t.paving[ti];
        return true;
    }
}
