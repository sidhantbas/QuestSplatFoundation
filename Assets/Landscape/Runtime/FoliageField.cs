// Meadow grass and wildflowers, drawn GPU-instanced only near each camera.
// The ground is split into chunks; a chunk's instances are generated the first time a camera comes near
// (deterministic from the seed, a few chunks per frame), by sampling the terrain: density follows the terrain's
// grass weight (so nothing grows on the path, rock or terrace paving), clumped by noise. Instances shrink to
// nothing towards each layer's draw distance in the shader (Landscape/Foliage _Fade), so there is no popping.
// No colliders: you walk through grass. Cost: a few instanced draws per visible chunk, no per-frame allocation.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public class FoliageField : MonoBehaviour
{
    [System.Serializable]
    public class Layer
    {
        public string name;
        public Mesh mesh;
        public Material material;
        [Tooltip("Instances per m2 where the terrain weight is 1")] public float density = 1f;
        [Tooltip("Terrain weight channel: 0 grass, 1 path dirt, 2 rock, 3 cobble")] public int channel = 0;
        public float weightPower = 2f;
        [Tooltip("Clumping noise size (m)")] public float patchScale = 16f;
        [Tooltip("Density where the clumping noise is low (0-1)")] public float patchMin = 0.3f;
        [Tooltip("Noise below this grows nothing (for flower drifts)")] public float patchThreshold = 0f;
        public Vector2 scale = new Vector2(0.8f, 1.3f);
        [Tooltip("Matches the material's _Fade end")] public float drawDistance = 30f;
        public float maxSlope = 38f;
    }

    public Transform ground;
    public Layer[] layers;
    public float chunkSize = 12f;
    public int seed = 1;
    [Tooltip("Chunks generated per frame in Play mode")] public int chunksPerFrame = 3;
    [Tooltip("Nothing grows farther than this from the field's origin")] public float maxRadius = 400f;

    class Chunk { public Bounds bounds; public List<Matrix4x4>[] m; }
    readonly Dictionary<Vector2Int, Chunk> chunks = new Dictionary<Vector2Int, Chunk>();
    TerrainSampler sampler;
    readonly Plane[] planes = new Plane[6];

    void OnEnable() { chunks.Clear(); sampler = null; RenderPipelineManager.beginCameraRendering += Draw; }
    void OnDisable() { RenderPipelineManager.beginCameraRendering -= Draw; }
    public void Clear() { chunks.Clear(); sampler = null; }
    public int ChunkCount => chunks.Count;

    void Draw(ScriptableRenderContext ctx, Camera cam)
    {
        if (!ground || layers == null || layers.Length == 0) return;
        if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
        if (sampler == null) { sampler = new TerrainSampler(ground); if (sampler.TileCount == 0) { sampler = null; return; } }
        float maxD = 0; foreach (var l in layers) maxD = Mathf.Max(maxD, l.drawDistance);
        var cp = cam.transform.position;
        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        int r = Mathf.CeilToInt(maxD / chunkSize);
        int cx = Mathf.FloorToInt(cp.x / chunkSize), cz = Mathf.FloorToInt(cp.z / chunkSize);
        int made = 0;
        for (int dx = -r; dx <= r; dx++)
            for (int dz = -r; dz <= r; dz++)
            {
                var key = new Vector2Int(cx + dx, cz + dz);
                float x0 = key.x * chunkSize, z0 = key.y * chunkSize;
                float ex = Mathf.Max(x0 - cp.x, 0f, cp.x - (x0 + chunkSize)), ez = Mathf.Max(z0 - cp.z, 0f, cp.z - (z0 + chunkSize));
                float d = Mathf.Sqrt(ex * ex + ez * ez);
                if (d > maxD) continue;
                if (!chunks.TryGetValue(key, out var ch))
                {
                    if (Application.isPlaying && made >= chunksPerFrame) continue;
                    ch = Build(key); chunks[key] = ch; made++;
                }
                if (ch == null || !GeometryUtility.TestPlanesAABB(planes, ch.bounds)) continue;
                for (int i = 0; i < layers.Length; i++)
                {
                    var L = layers[i]; var list = ch.m[i];
                    if (list.Count == 0 || d > L.drawDistance || !L.mesh || !L.material) continue;
                    var rp = new RenderParams(L.material)
                    {
                        camera = cam, worldBounds = ch.bounds, layer = gameObject.layer,
                        shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true,
                        lightProbeUsage = LightProbeUsage.BlendProbes   // baked bounce/sky light at the chunk
                    };
                    Graphics.RenderMeshInstanced(rp, L.mesh, 0, list);
                }
            }
    }

    Chunk Build(Vector2Int key)
    {
        var rnd = new System.Random(seed * 73856093 ^ key.x * 19349663 ^ key.y * 83492791);
        float x0 = key.x * chunkSize, z0 = key.y * chunkSize, area = chunkSize * chunkSize;
        var origin = transform.position;
        var ch = new Chunk { m = new List<Matrix4x4>[layers.Length] };
        bool any = false; var b = new Bounds();
        for (int li = 0; li < layers.Length; li++)
        {
            var L = layers[li]; var list = new List<Matrix4x4>(); ch.m[li] = list;
            float cosMax = Mathf.Cos(L.maxSlope * Mathf.Deg2Rad);
            int n = Mathf.RoundToInt(L.density * area);
            for (int k = 0; k < n; k++)
            {
                float x = x0 + (float)rnd.NextDouble() * chunkSize, z = z0 + (float)rnd.NextDouble() * chunkSize;
                float keep = (float)rnd.NextDouble(), yaw = (float)rnd.NextDouble() * 360f, sc = Mathf.Lerp(L.scale.x, L.scale.y, (float)rnd.NextDouble());
                if (new Vector2(x - origin.x, z - origin.z).sqrMagnitude > maxRadius * maxRadius) continue;
                if (FoliageClearMask.AnyBlocks(x, z)) continue;                       // paved village ground, houses
                float patch = Mathf.PerlinNoise(x / L.patchScale + seed * 13.17f + li * 7.73f, z / L.patchScale + seed * 5.31f + li * 3.11f);
                if (patch < L.patchThreshold) continue;
                if (!sampler.Sample(x, z, out var p, out var nrm, out var w, out bool paving) || paving || nrm.y < cosMax) continue;
                float wt = Mathf.Pow(Mathf.Clamp01(w[L.channel]), L.weightPower);
                float pt = L.patchThreshold > 0f ? Mathf.InverseLerp(L.patchThreshold, 1f, patch) : patch;
                if (keep > wt * Mathf.Lerp(L.patchMin, 1f, Mathf.Clamp01(pt * 1.4f))) continue;
                var rot = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, nrm, 0.5f)) * Quaternion.Euler(0f, yaw, 0f);
                list.Add(Matrix4x4.TRS(p - Vector3.up * 0.02f, rot, Vector3.one * sc));
                var pb = new Bounds(p + Vector3.up * 0.5f, new Vector3(2f, 2f, 2f));
                if (!any) { b = pb; any = true; } else b.Encapsulate(pb);
            }
        }
        if (!any) b = new Bounds(new Vector3(x0 + chunkSize * 0.5f, origin.y, z0 + chunkSize * 0.5f), Vector3.one);
        ch.bounds = b;
        return ch;
    }
}
