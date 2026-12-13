// Step 5 of the landscape: rocks and plants (called by HillBuilder.Build after the path dressing).
//   - rocks: 8 Poly Haven CC0 scans decimated to 1.1-1.8k tris (pipeline/landscape/blender/decimate_rocks.py),
//     on the rocky slopes (terrain rock weight) and in a few meadow clusters, partly sunk, convex colliders
//   - trees: procedural Italian cypresses and round broadleaf trees in groves away from the path, 4 formal
//     cypresses at the stair foot; trunk colliders
//   - planting bed on the terrace wall: hedge bushes (some flowering) and drifts of flowers, combined into a few
//     meshes; an invisible barrier along the bed's inner kerb so nobody walks through the plants
//   - meadow grass and wildflowers: a runtime FoliageField (GPU-instanced near the camera, follows the terrain's
//     grass weight), so nothing is stored per blade
// Everything is deterministic from hill_design.json's seed.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class HillBuilder
{
    const string VegDir = Dir + "/Vegetation", RockDir = Dir + "/Rocks";

    static string BuildVegetation(Transform root, Transform hill, List<Vector2> path, float[] ph)
    {
        var veg = new GameObject("Vegetation"); veg.transform.SetParent(root, false);
        var ts = new TerrainSampler(hill);
        var rnd = new System.Random(D.seed * 7919 + 17);
        float Rn(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        float hw = D.path_half_width_m;
        float PathDist(Vector2 q) { float best = 1e12f; for (int n = 0; n < path.Count; n += 2) best = Mathf.Min(best, (path[n] - q).sqrMagnitude); return Mathf.Sqrt(best); }
        var stairFoot = new Vector2(0, stairFootZ);
        const StaticEditorFlags Static = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccludeeStatic;

        // ---- meshes and materials
        Directory.CreateDirectory(VegDir);
        Mesh Save(Mesh m) { string p = $"{VegDir}/{m.name}.asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p); return m; }
        var grass = new[] { Save(FoliageMeshes.GrassTuft(1)), Save(FoliageMeshes.GrassTuft(2)), Save(FoliageMeshes.GrassTuft(3)) };
        var flowerCols = new[] { (new Color(0.95f, 0.78f, 0.14f), new Color(0.80f, 0.50f, 0.08f)),   // buttercup
                                 (new Color(0.96f, 0.96f, 0.92f), new Color(0.95f, 0.78f, 0.15f)),   // daisy
                                 (new Color(0.60f, 0.48f, 0.86f), new Color(0.92f, 0.86f, 0.40f)),   // lavender / aster
                                 (new Color(0.86f, 0.16f, 0.10f), new Color(0.10f, 0.08f, 0.06f)) }; // poppy
        var flowers = flowerCols.Select((fc, i) => Save(FoliageMeshes.Wildflower(10 + i, fc.Item1, fc.Item2))).ToArray();
        var bushes = new[] { Save(FoliageMeshes.Bush(1, false, default)), Save(FoliageMeshes.Bush(2, false, default)), Save(FoliageMeshes.Bush(4, false, default)),
                             Save(FoliageMeshes.Bush(5, true, new Color(0.92f, 0.45f, 0.62f))), Save(FoliageMeshes.Bush(7, true, new Color(0.96f, 0.94f, 0.88f))) };
        var cypress = new[] { Save(FoliageMeshes.Cypress(1)), Save(FoliageMeshes.Cypress(2)), Save(FoliageMeshes.Cypress(3)) };
        var rounds = new[] { Save(FoliageMeshes.RoundTree(1)), Save(FoliageMeshes.RoundTree(2)), Save(FoliageMeshes.RoundTree(3)), Save(FoliageMeshes.RoundTree(4)) };

        var mGrass = FoliageMat("FoliageGrass", 0, new Vector2(18f, 24f), new Vector4(0.07f, 1.6f, 18f, 2f), Vector2.zero, 0.75f, 0.45f);
        var mFlower = FoliageMat("FoliageFlowers", 0, new Vector2(26f, 34f), new Vector4(0.06f, 1.6f, 18f, 2f), Vector2.zero, 0.6f, 0.4f);
        var mBedFlower = FoliageMat("FoliageBedFlowers", 0, Vector2.zero, new Vector4(0.05f, 1.6f, 18f, 2f), Vector2.zero, 0.6f, 0.4f);
        var mBush = FoliageMat("FoliageBush", 2, Vector2.zero, new Vector4(0.025f, 1.2f, 18f, 1.5f), new Vector2(0.14f, 0.05f), 0.3f, 0.3f);
        var mTree = FoliageMat("FoliageTree", 2, Vector2.zero, new Vector4(0.12f, 0.9f, 25f, 1.5f), new Vector2(0.12f, 0.07f), 0.3f, 0.3f);

        // ---- rocks
        var rockMeshes = new List<(Mesh mesh, Mesh lod1, Material mat, bool large)>();
        Mesh LoadFbxMesh(string ap)
        {
            var imp = AssetImporter.GetAtPath(ap) as ModelImporter;
            if (imp != null && (imp.materialImportMode != ModelImporterMaterialImportMode.None || imp.importAnimation))
            { imp.materialImportMode = ModelImporterMaterialImportMode.None; imp.importAnimation = false; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAllAssetsAtPath(ap).OfType<Mesh>().FirstOrDefault();
        }
        foreach (var f in Directory.GetFiles(RockDir, "*.fbx").Where(s => !s.EndsWith("_lod1.fbx")).OrderBy(s => s))
        {
            string ap = f.Replace('\\', '/');
            var mesh = LoadFbxMesh(ap);
            if (!mesh) continue;
            var lod1 = File.Exists(ap.Replace(".fbx", "_lod1.fbx")) ? LoadFbxMesh(ap.Replace(".fbx", "_lod1.fbx")) : null;
            string name = System.IO.Path.GetFileNameWithoutExtension(ap);
            string slug = name.StartsWith("rock_moss_set_01") ? "rock_moss_set_01" : name;
            rockMeshes.Add((mesh, lod1, RockMat(slug), Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.z) > 2f));
        }
        var rocksGo = new GameObject("Rocks"); rocksGo.transform.SetParent(veg.transform, false);
        var placedRocks = new List<(Vector2 p, float r)>();
        int rockCount = 0, rockTris = 0;
        void PlaceRock((Mesh mesh, Mesh lod1, Material mat, bool large) rm, Vector3 pos, Vector3 nrm, float s)
        {
            var rot = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, nrm, 0.65f)) * Quaternion.Euler(Rn(-8f, 8f), Rn(0f, 360f), Rn(-8f, 8f));
            float sink = rm.mesh.bounds.size.y * s * Rn(0.15f, 0.35f);
            var go = new GameObject($"Rock {rockCount}"); go.transform.SetParent(rocksGo.transform, false);
            go.transform.SetPositionAndRotation(pos - nrm * sink, rot); go.transform.localScale = Vector3.one * s;
            go.AddComponent<MeshFilter>().sharedMesh = rm.mesh; var r0 = go.AddComponent<MeshRenderer>(); r0.sharedMaterial = rm.mat;
            var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = rm.lod1 ? rm.lod1 : rm.mesh; mc.convex = true;
            GameObjectUtility.SetStaticEditorFlags(go, Static);
            // LODs: full scan up close, ~300 tris in the distance, culled when tiny on screen
            var lg = go.AddComponent<LODGroup>();
            if (rm.lod1)
            {
                var l1 = new GameObject("LOD1"); l1.transform.SetParent(go.transform, false);
                l1.AddComponent<MeshFilter>().sharedMesh = rm.lod1; var r1 = l1.AddComponent<MeshRenderer>(); r1.sharedMaterial = rm.mat;
                GameObjectUtility.SetStaticEditorFlags(l1, Static);
                lg.SetLODs(new[] { new LOD(0.12f, new Renderer[] { r0 }), new LOD(0.012f, new Renderer[] { r1 }) });
            }
            else lg.SetLODs(new[] { new LOD(0.012f, new Renderer[] { r0 }) });
            lg.RecalculateBounds();
            placedRocks.Add((new Vector2(pos.x, pos.z), Mathf.Max(rm.mesh.bounds.extents.x, rm.mesh.bounds.extents.z) * s));
            rockCount++; rockTris += (int)rm.mesh.GetIndexCount(0) / 3;
        }
        bool RockFree(Vector2 q, float r) { foreach (var pr in placedRocks) if ((pr.p - q).magnitude < (r + pr.r) * 0.8f) return false; return true; }
        if (rockMeshes.Count > 0)
            for (int k = 0; k < 12000 && rockCount < 260; k++)
            {
                float x = Rn(-240f, 240f), z = Rn(-210f, 330f);
                if (PlatformD(x, z) > -2.5f || (new Vector2(x, z) - stairFoot).magnitude < 10f) continue;
                if (!ts.Sample(x, z, out var pos, out var nrm, out var w, out bool pav) || pav) continue;
                var q = new Vector2(x, z);
                if (PathDist(q) < hw + 1.8f) continue;
                float cluster = Mathf.PerlinNoise(ox + 40f + x / 35f, oz + 70f + z / 35f);
                float p = w.b > 0.25f ? 0.05f + 0.35f * w.b : 0.03f * Smooth01((cluster - 0.62f) / 0.15f);
                if (rnd.NextDouble() > p) continue;
                bool big = w.b > 0.4f && rnd.NextDouble() < 0.5;
                var pool = rockMeshes.Where(rm => rm.large == big).ToList(); if (pool.Count == 0) pool = rockMeshes;
                var pick = pool[rnd.Next(pool.Count)];
                float s = big ? Rn(1.0f, 2.2f) : Rn(0.5f, 1.3f);
                float rr = Mathf.Max(pick.mesh.bounds.extents.x, pick.mesh.bounds.extents.z) * s;
                if (!RockFree(q, rr)) continue;
                PlaceRock(pick, pos, nrm, s);
                int comp = s > 1f ? rnd.Next(1, 4) : rnd.Next(0, 2);
                for (int c = 0; c < comp; c++)   // a few smaller companions
                {
                    float a = Rn(0f, Mathf.PI * 2f), d = rr + Rn(0.6f, 2.2f);
                    var q2 = q + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                    if (PathDist(q2) < hw + 1.8f || PlatformD(q2.x, q2.y) > -2.5f) continue;
                    if (!ts.Sample(q2.x, q2.y, out var p2, out var n2, out _, out bool pv2) || pv2) continue;
                    var small = rockMeshes.Where(rm => !rm.large).ToList(); var sp = small[rnd.Next(small.Count)];
                    float s2 = Rn(0.3f, 0.7f);
                    if (RockFree(q2, Mathf.Max(sp.mesh.bounds.extents.x, sp.mesh.bounds.extents.z) * s2)) PlaceRock(sp, p2, n2, s2);
                }
            }

        // ---- trees
        var treesGo = new GameObject("Trees"); treesGo.transform.SetParent(veg.transform, false);
        var placedTrees = new List<Vector2>(); int nCyp = 0, nRound = 0, nUnder = 0;
        void PlaceTree(Mesh mesh, bool isCypress, Vector3 pos, float s, string label)
        {
            var go = new GameObject(label); go.transform.SetParent(treesGo.transform, false);
            go.transform.SetPositionAndRotation(pos - Vector3.up * 0.15f, Quaternion.Euler(0f, Rn(0f, 360f), 0f)); go.transform.localScale = Vector3.one * s;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mTree;
            var cap = go.AddComponent<CapsuleCollider>(); cap.radius = isCypress ? 0.55f : 0.3f; cap.height = 3f; cap.center = Vector3.up * 1.5f;
            GameObjectUtility.SetStaticEditorFlags(go, Static);
            var lg = go.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(0.006f, new Renderer[] { go.GetComponent<MeshRenderer>() }) }); lg.RecalculateBounds();
            placedTrees.Add(new Vector2(pos.x, pos.z)); if (isCypress) nCyp++; else nRound++;
        }
        foreach (float sx in new[] { -1f, 1f })   // formal pairs flanking the stair foot
            foreach (float dz in new[] { 0.8f, 5.6f })
            {
                float x = sx * 12.5f, z = stairFootZ + dz;
                if (ts.Sample(x, z, out var pos, out _, out _, out _)) PlaceTree(cypress[nCyp % cypress.Length], true, pos, Rn(0.9f, 1.05f), "Cypress (stair foot)");
            }
        for (int k = 0; k < 14000 && placedTrees.Count < 115; k++)
        {
            float x = Rn(-290f, 290f), z = Rn(-230f, 350f);
            if (PlatformD(x, z) > -7f || (new Vector2(x, z) - stairFoot).magnitude < 18f) continue;
            if (!ts.Sample(x, z, out var pos, out var nrm, out var w, out bool pav) || pav) continue;
            if (nrm.y < Mathf.Cos(24f * Mathf.Deg2Rad) || w.b > 0.15f) continue;
            var q = new Vector2(x, z);
            if (PathDist(q) < hw + 5f || placedTrees.Any(t => (t - q).sqrMagnitude < 36f)) continue;
            float grove = Mathf.PerlinNoise(ox + 200f + x / 70f, oz + 50f + z / 70f);
            bool flank = new Vector2(x, z - 10f).magnitude < 160f;   // the hill's own slopes: frame the temple like the concept
            if (rnd.NextDouble() > (grove > (flank ? 0.5f : 0.58f) ? 0.32f : flank ? 0.04f : 0.012f)) continue;
            bool cyp = Mathf.PerlinNoise(ox + 9f + x / 40f, oz + 3f + z / 40f) > 0.62f || rnd.NextDouble() < 0.15;
            if (cyp) PlaceTree(cypress[rnd.Next(cypress.Length)], true, pos, Rn(0.8f, 1.2f), "Cypress");
            else PlaceTree(rounds[rnd.Next(rounds.Length)], false, pos, Rn(0.8f, 1.25f), "Tree");
            for (int u = rnd.Next(0, 3); u > 0; u--)   // understory bushes
            {
                float a = Rn(0f, Mathf.PI * 2f), d = Rn(2.5f, 4.5f);
                var q2 = q + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                if (PathDist(q2) < hw + 2f || !ts.Sample(q2.x, q2.y, out var p2, out var n2, out _, out bool pv) || pv) continue;
                var go = new GameObject("Bush"); go.transform.SetParent(treesGo.transform, false);
                go.transform.SetPositionAndRotation(p2 - Vector3.up * 0.1f, Quaternion.Euler(0f, Rn(0f, 360f), 0f)); go.transform.localScale = Vector3.one * Rn(0.8f, 1.4f);
                go.AddComponent<MeshFilter>().sharedMesh = bushes[rnd.Next(bushes.Length)]; go.AddComponent<MeshRenderer>().sharedMaterial = mBush;
                var cap = go.AddComponent<CapsuleCollider>(); cap.radius = 0.45f; cap.height = 1.2f; cap.center = Vector3.up * 0.6f;
                GameObjectUtility.SetStaticEditorFlags(go, Static); nUnder++;
                var blg = go.AddComponent<LODGroup>(); blg.SetLODs(new[] { new LOD(0.01f, new Renderer[] { go.GetComponent<MeshRenderer>() }) }); blg.RecalculateBounds();
            }
        }

        // ---- planting bed: bushes and flower drifts, combined into a few meshes; barrier along the inner kerb
        var outline = Outline();
        float W = D.stair_width_m * 0.5f, bedW = D.wall_bed_m;
        bool Opening(Vector2 p) => p.y >= D.platform_front - 0.01f && Mathf.Abs(p.x) < W + 0.4f;
        var wallCol = root.Find("Terrace (blockout)/Wall")?.GetComponent<Collider>();
        float BedY(Vector2 q, float fallback)
        {
            if (wallCol && wallCol.Raycast(new Ray(new Vector3(q.x, 60f, q.y), Vector3.down), out var hit, 200f)) return hit.point.y;
            return fallback;
        }
        int groups = 6; var bushCI = new List<CombineInstance>[groups]; var flowCI = new List<CombineInstance>[groups];
        for (int g = 0; g < groups; g++) { bushCI[g] = new List<CombineInstance>(); flowCI[g] = new List<CombineInstance>(); }
        float arc = 0, nextBush = 0, nextFlower = 0; int nBedBush = 0, nBedFlower = 0;
        for (int i = 0; i < outline.Count; i++)
        {
            var (p, n) = outline[i]; var (pn, _) = outline[(i + 1) % outline.Count];
            float seg = Vector2.Distance(p, pn); arc += seg;
            if (Opening(p)) continue;
            int g = Mathf.Min(groups - 1, i * groups / outline.Count);
            if (arc >= nextBush)
            {
                nextBush = arc + Rn(0.8f, 1.0f);
                var q = p - n * (1.3f + Rn(-0.15f, 0.15f));
                float y = BedY(q, 0f);
                int bi = (nBedBush % 4 == 3) ? 3 + rnd.Next(2) : rnd.Next(3);
                bushCI[g].Add(new CombineInstance { mesh = bushes[bi], transform = Matrix4x4.TRS(new Vector3(q.x, y - 0.08f, q.y), Quaternion.Euler(0f, Rn(0f, 360f), 0f), Vector3.one * Rn(0.9f, 1.2f)) });
                nBedBush++;
            }
            if (arc >= nextFlower)
            {
                nextFlower = arc + Rn(0.35f, 0.5f);
                var q = p - n * (2.35f + Rn(-0.25f, 0.3f));
                float y = BedY(q, 0f);
                int drift = Mathf.FloorToInt(arc / 9f + Mathf.PerlinNoise(arc * 0.05f, 3.3f) * 2f) % flowers.Length;
                flowCI[g].Add(new CombineInstance { mesh = flowers[drift], transform = Matrix4x4.TRS(new Vector3(q.x, y - 0.02f, q.y), Quaternion.Euler(0f, Rn(0f, 360f), 0f), Vector3.one * Rn(1.3f, 1.7f)) });
                nBedFlower++;
            }
        }
        var bedGo = new GameObject("Planting bed"); bedGo.transform.SetParent(veg.transform, false);
        int bedVerts = 0;
        for (int g = 0; g < groups; g++)
            foreach (var (cis, mat, label) in new[] { (bushCI[g], mBush, "bushes"), (flowCI[g], mBedFlower, "flowers") })
            {
                if (cis.Count == 0) continue;
                var m = new Mesh { name = $"bed_{label}_{g}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.CombineMeshes(cis.ToArray(), true, true); m.RecalculateBounds(); Save(m); bedVerts += m.vertexCount;
                var go = new GameObject($"Bed {label} {g}"); go.transform.SetParent(bedGo.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                GameObjectUtility.SetStaticEditorFlags(go, Static);
            }
        // barrier: one run round the bed's inner kerb, starting just past the stair opening
        int iStart = outline.FindIndex(o => o.p.y >= D.platform_front - 0.01f && o.p.x > W + 0.4f);
        var bc = new List<Vector2>(); var bn = new List<Vector2>(); var bb = new List<float>(); var bt = new List<float>();
        for (int k = 0; k < outline.Count; k++)
        {
            var (p, n) = outline[(iStart + k) % outline.Count];
            if (Opening(p)) continue;
            var q = p - n * (bedW - 0.1f); float y = BedY(p - n * 2f, 0f);
            bc.Add(q); bn.Add(n); bb.Add(y - 0.8f); bt.Add(y + 1.0f);
        }
        var bar = new MB(1); Ribbon(bar, 0, bc, bn, bb, bt, 0.06f, true, false);
        var barMesh = bar.Build("bed_barrier"); Save(barMesh);
        var barGo = new GameObject("Bed barrier (invisible)"); barGo.transform.SetParent(bedGo.transform, false);
        barGo.AddComponent<MeshCollider>().sharedMesh = barMesh;

        // ---- meadow grass and wildflowers (runtime, GPU-instanced near the camera)
        var ffGo = new GameObject("Meadow grass and flowers (runtime)"); ffGo.transform.SetParent(veg.transform, false);
        ffGo.transform.position = new Vector3(0f, 0f, 60f);
        var ff = ffGo.AddComponent<FoliageField>();
        ff.ground = hill; ff.seed = D.seed; ff.chunkSize = 12f; ff.maxRadius = 420f;
        var layers = new List<FoliageField.Layer>();
        for (int i = 0; i < grass.Length; i++)
            layers.Add(new FoliageField.Layer { name = $"grass {i + 1}", mesh = grass[i], material = mGrass, density = 0.55f, channel = 0, weightPower = 2f,
                                                patchScale = 14f, patchMin = 0.2f, scale = new Vector2(0.75f, 1.35f), drawDistance = 24f, maxSlope = 40f });
        for (int i = 0; i < flowers.Length; i++)
            layers.Add(new FoliageField.Layer { name = $"wildflowers {i + 1}", mesh = flowers[i], material = mFlower, density = 0.25f, channel = 0, weightPower = 2f,
                                                patchScale = 9f, patchThreshold = 0.5f, scale = new Vector2(0.85f, 1.25f), drawDistance = 34f, maxSlope = 30f });
        ff.layers = layers.ToArray();

        return $"vegetation: {rockCount} rocks ({rockTris / 1000}k tris), {nCyp} cypresses + {nRound} round trees + {nUnder} bushes under them, " +
               $"planting bed {nBedBush} bushes + {nBedFlower} flower clumps ({bedVerts / 1000}k verts, barrier on the inner kerb), meadow grass/flowers at runtime (draw 24/34 m)";
    }

    static Material FoliageMat(string name, int cull, Vector2 fade, Vector4 wind, Vector2 speckle, float normalUp, float translucency)
    {
        string p = $"{MatDir}/{name}.mat";
        var sh = Shader.Find("Landscape/Foliage");
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, p); }
        m.shader = sh; m.enableInstancing = true;
        m.SetFloat("_Cull", cull); m.SetVector("_Fade", new Vector4(fade.x, fade.y, 0, 0)); m.SetVector("_Wind", wind);
        m.SetVector("_Speckle", new Vector4(speckle.x, speckle.y, 0, 0)); m.SetFloat("_NormalUp", normalUp); m.SetFloat("_Translucency", translucency);
        m.SetColor("_Tint", Color.white);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material RockMat(string slug)
    {
        string tdir = RockDir + "/Textures";
        Texture2D T(string suffix, bool normal)
        {
            string path = $"{tdir}/{slug}_{suffix}_1k.jpg";
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && normal && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        var m = Mat("Rock_" + slug, RockTints.TryGetValue(slug, out var c) ? c : Color.white);
        m.SetTexture("_BaseMap", T("diff", false));
        m.SetTexture("_BumpMap", T("nor_gl", true)); m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_Smoothness", 0.1f); m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }
    // the Namaqualand scans are warm granite; pull them towards the grey limestone of the temple and the cliffs
    static readonly Dictionary<string, Color> RockTints = new Dictionary<string, Color>
    {
        { "namaqualand_boulder_02", new Color(0.86f, 0.92f, 1.02f) }, { "namaqualand_boulder_03", new Color(0.86f, 0.92f, 1.02f) },
        { "namaqualand_boulder_05", new Color(0.86f, 0.92f, 1.02f) },
    };
}
