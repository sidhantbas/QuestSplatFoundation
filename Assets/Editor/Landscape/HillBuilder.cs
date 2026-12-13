// Hill blockout: the landscape around the temple, from Assets/Landscape/hill_design.json.
//   Tools > Landscape > Build hill blockout     (re)builds the "Landscape" root in the open scene:
//     - captured ground (Assets/Playground/ground_height.json) is kept vertex for vertex where the temple splat
//       covers the ground (found by a top-down render of the splat) and on a rounded terrace in front; paving there
//     - a rounded plateau around it, then slopes by direction: a gentle front meadow (with the winding path),
//       steep rocky sides, a cliff at the back; a valley, then a ring of far hills
//     - the path is a graded bench cut into the slope (max grade from the design), with soft shoulders
//     - one mesh grid, 1 m cells near the temple and the path, growing to ~100 m at the horizon, split in tiles
//       (MeshCollider on the walkable ones); flat-colour blockout materials: paving (the real plaza texture),
//       grass, path dirt, rock (slopes over 40 deg)
//     - soft-light setup: distance fog, camera far planes
//   It disables Playground/Ground (clean paving), which the landscape replaces (and contains).
// CLI: unity command script eval 'return HillBuilder.Build();'
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class HillBuilder
{
    [System.Serializable]
    class Design
    {
        public int seed;
        public float plateau_y, plateau_front, plateau_back, plateau_side, plateau_power, plateau_edge_noise;
        public float platform_half_width, platform_front, platform_back, platform_corner;
        public float wall_parapet_m, wall_coping_m, wall_bed_m, bed_raise_m;
        public float stair_width_m, stair_rise_m, stair_tread_m, stair_landing_m, stair_cheek_m;
        public float[] sector_angle_deg, sector_depth_m, sector_width_m, sector_cliff_m, sector_rough;
        public float far_rise_m, far_start_m, far_end_m, radius_m;
        public float[] path_x, path_z;
        public float path_half_width_m, path_shoulder_m, path_max_grade;
    }

    const string Dir = "Assets/Landscape";
    const string DesignPath = Dir + "/hill_design.json";
    const string GenDir = Dir + "/Generated";
    const string MatDir = Dir + "/Materials";
    const int TileCells = 64;
    const float RockSlopeDeg = 40f, ColliderRadius = 450f;

    // captured plaza grid
    static float gx0, gz0, gstep; static int gcols, grows; static float[] gh;
    static bool[,] footprint;   // per captured cell: the temple splat covers the ground here
    static float[,] terrace;    // terrace surface per captured cell: captured height near the splat, smooth and level elsewhere
    // staircase (computed): top / landing height, number of steps, actual rise, foot z and lawn height there
    static float stairTop, stairRise, stairFootZ, stairFootY; static int stairSteps;
    static Design D;
    static float ox, oz;   // noise offsets

    [MenuItem("Tools/Landscape/Build hill blockout")]
    static void Menu() => Debug.Log(Build());

    public static string Build()
    {
        D = JsonUtility.FromJson<Design>(File.ReadAllText(DesignPath));
        LoadCapture();
        var rnd = new System.Random(D.seed); ox = (float)rnd.NextDouble() * 1000f; oz = (float)rnd.NextDouble() * 1000f;
        int covered = BuildFootprint();
        // staircase: from the landing (terrace level just inside the front edge) down to the lawn
        stairTop = TerraceH(0, D.platform_front - D.stair_landing_m - 1f);
        stairSteps = 1;
        for (int it = 0; it < 4; it++)
        {
            stairFootZ = D.platform_front + stairSteps * D.stair_tread_m;
            stairFootY = Landscape(0, stairFootZ);
            stairSteps = Mathf.Max(1, Mathf.RoundToInt((stairTop - stairFootY) / D.stair_rise_m));
        }
        stairFootZ = D.platform_front + stairSteps * D.stair_tread_m;
        stairFootY = Landscape(0, stairFootZ);
        stairRise = (stairTop - stairFootY) / stairSteps;
        D.path_x[0] = 0; D.path_z[0] = stairFootZ + 1f;   // the path starts at the foot of the stairs
        int tooClose = 0;
        for (int c = 0; c < gcols; c++) for (int r = 0; r < grows; r++)
            if (footprint[c, r] && PlatformD(gx0 + c * gstep, gz0 + r * gstep) < D.wall_bed_m + 1f) tooClose++;

        // 1. grid axes (nonuniform, no cracks)
        var X = Axis(-60, 60, D.radius_m);
        var Z = Axis(-60, 215, D.radius_m);
        int nx = X.Count, nz = Z.Count;
        var H = new float[nx, nz];
        for (int i = 0; i < nx; i++) for (int k = 0; k < nz; k++) H[i, k] = BaseHeight(X[i], Z[k]);

        // 2. path: smooth curve, height = natural ground smoothed along the path, grade-limited, then carved in
        var path = Path(out float pathLen);
        var ph = new float[path.Count];
        for (int n = 0; n < path.Count; n++) ph[n] = BaseHeight(path[n].x, path[n].y);
        ph = Smooth(ph, 15);
        ph[0] = BaseHeight(path[0].x, path[0].y);
        float g = D.path_max_grade * 0.5f;   // samples are 0.5 m apart
        for (int n = 1; n < ph.Length; n++) ph[n] = Mathf.Clamp(ph[n], ph[n - 1] - g, ph[n - 1] + g);
        for (int n = ph.Length - 2; n >= 0; n--) ph[n] = Mathf.Clamp(ph[n], ph[n + 1] - g, ph[n + 1] + g);
        var pathDist = new float[nx, nz]; var pathS = new float[nx, nz];
        for (int i = 0; i < nx; i++) for (int k = 0; k < nz; k++) { pathDist[i, k] = 1e9f; pathS[i, k] = -1f; }
        Vector2 pmin = Vector2.positiveInfinity, pmax = Vector2.negativeInfinity;
        foreach (var p in path) { pmin = Vector2.Min(pmin, p); pmax = Vector2.Max(pmax, p); }
        float reach = D.path_half_width_m + D.path_shoulder_m;
        for (int i = 0; i < nx; i++)
        {
            if (X[i] < pmin.x - reach || X[i] > pmax.x + reach) continue;
            for (int k = 0; k < nz; k++)
            {
                if (Z[k] < pmin.y - reach || Z[k] > pmax.y + reach) continue;
                if (PlatformD(X[i], Z[k]) >= 0f) continue;
                var q = new Vector2(X[i], Z[k]);
                float best = float.MaxValue, bh = 0, bs = 0;
                for (int n = 0; n < path.Count - 1; n++)
                {
                    Vector2 a = path[n], b = path[n + 1], ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                    float dd = (a + ab * t - q).sqrMagnitude;
                    if (dd < best) { best = dd; bh = Mathf.Lerp(ph[n], ph[n + 1], t); bs = (n + t) * 0.5f; }
                }
                float dist = Mathf.Sqrt(best);
                if (dist > reach) continue;
                float w = 1f - Smooth01((dist - D.path_half_width_m) / D.path_shoulder_m);
                H[i, k] = Mathf.Lerp(H[i, k], bh - (dist < D.path_half_width_m ? 0.04f : 0f), w);
                pathDist[i, k] = dist; pathS[i, k] = bs;
            }
        }

        // 3. normals from the whole grid (no seams between tiles)
        var N = new Vector3[nx, nz];
        for (int i = 0; i < nx; i++)
            for (int k = 0; k < nz; k++)
            {
                int i0 = Mathf.Max(i - 1, 0), i1 = Mathf.Min(i + 1, nx - 1), k0 = Mathf.Max(k - 1, 0), k1 = Mathf.Min(k + 1, nz - 1);
                float dx = (H[i1, k] - H[i0, k]) / (X[i1] - X[i0]), dz = (H[i, k1] - H[i, k0]) / (Z[k1] - Z[k0]);
                N[i, k] = new Vector3(-dx, 1, -dz).normalized;
            }

        // 3b. ground layer weights per vertex (r grass, g path dirt, b rock, a cobble) for Landscape/TerrainBlend
        var Wt = new Color[nx, nz];
        float pathL = (path.Count - 1) * 0.5f, hw = D.path_half_width_m;
        var foot = new Vector2(0, stairFootZ + 0.5f);
        for (int i = 0; i < nx; i++)
            for (int k = 0; k < nz; k++)
            {
                float x = X[i], z = Z[k];
                float slopeDeg = Vector3.Angle(N[i, k], Vector3.up);
                float nr = Mathf.PerlinNoise(ox + x * 0.08f, oz + z * 0.08f);
                float rock = Smooth01((slopeDeg - 27f - 10f * (nr - 0.5f)) / 12f);
                float jit = (Mathf.PerlinNoise(ox * 0.7f + x * 0.35f, oz * 0.7f + z * 0.35f) - 0.5f) * 0.9f;
                float wpath = 1f - Smooth01((pathDist[i, k] + jit - (hw - 0.4f)) / 1.3f);
                float sp = pathS[i, k];
                float cobT = sp < 0 ? 0 : Mathf.Max(1f - Smooth01((sp - 14f) / 14f), Smooth01((sp - (pathL - 40f)) / 18f));
                float apron = 1f - Smooth01((Vector2.Distance(new Vector2(x, z), foot) - 5f + jit * 2f) / 2.5f);
                float cob = Mathf.Max(wpath * cobT, apron);
                float dirt = wpath * (1f - cobT) * (1f - apron);
                float patch = Smooth01((Mathf.PerlinNoise(ox + 31f + x * 0.045f, oz + 17f + z * 0.045f) - 0.76f) / 0.12f) * 0.3f;
                dirt = Mathf.Max(dirt, patch * (1f - cob) * (1f - rock));
                rock *= 1f - Mathf.Max(wpath, apron);
                Wt[i, k] = new Color(Mathf.Max(0f, 1f - dirt - cob - rock), dirt, rock, cob);
            }

        // 4. materials, tiles
        Directory.CreateDirectory(GenDir); Directory.CreateDirectory(MatDir);
        var paving = AssetDatabase.LoadAssetAtPath<Material>("Assets/Playground/Materials/Paving.mat");
        var mats = new[] { paving, TerrainMat() };
        var old = GameObject.Find("Landscape"); if (old) Object.DestroyImmediate(old);
        foreach (var f in Directory.GetFiles(GenDir, "hill_tile_*.asset")) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
        var root = new GameObject("Landscape");
        var hill = new GameObject("Hill (blockout)"); hill.transform.SetParent(root.transform, false);
        int tiles = 0, colliders = 0; var area = new double[2];
        for (int ti = 0; ti < nx - 1; ti += TileCells)
            for (int tk = 0; tk < nz - 1; tk += TileCells)
            {
                int ci = Mathf.Min(TileCells, nx - 1 - ti), ck = Mathf.Min(TileCells, nz - 1 - tk);
                var verts = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>();
                for (int k = 0; k <= ck; k++)
                    for (int i = 0; i <= ci; i++)
                    {
                        var p = new Vector3(X[ti + i], H[ti + i, tk + k], Z[tk + k]);
                        verts.Add(p); nrm.Add(N[ti + i, tk + k]); uv.Add(new Vector2(p.x, p.z) / 2f); col.Add(Wt[ti + i, tk + k]);
                    }
                var sub = new[] { new List<int>(), new List<int>() };
                int W = ci + 1;
                for (int k = 0; k < ck; k++)
                    for (int i = 0; i < ci; i++)
                    {
                        int a = k * W + i, b = a + 1, c = a + W, d = c + 1;   // a=(i,k) b=(i+1,k) c=(i,k+1) d=(i+1,k+1)
                        // same diagonal as the captured ground mesh: b-c
                        foreach (var tri in new[] { new[] { a, c, b }, new[] { b, c, d } })
                        {
                            Vector3 A = verts[tri[0]], B = verts[tri[1]], C = verts[tri[2]];
                            var cen = (A + B + C) / 3f; var fn = Vector3.Cross(B - A, C - A); float ar = fn.magnitude * 0.5f; fn.Normalize();
                            int m = PlatformD(cen.x, cen.z) >= 0f ? 0 : 1;   // paving inside the terrace wall, blended ground outside
                            sub[m].AddRange(tri); area[m] += ar;
                        }
                    }
                var mesh = new Mesh { name = $"hill_tile_{ti}_{tk}", indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.SetVertices(verts); mesh.SetNormals(nrm); mesh.SetUVs(0, uv); mesh.SetColors(col);
                var used = new List<Material>(); int sm = 0;
                for (int m = 0; m < 2; m++) if (sub[m].Count > 0) sm++;
                mesh.subMeshCount = sm; sm = 0;
                for (int m = 0; m < 2; m++) if (sub[m].Count > 0) { mesh.SetTriangles(sub[m], sm++); used.Add(mats[m]); }
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, $"{GenDir}/{mesh.name}.asset");
                var go = new GameObject(mesh.name);
                go.transform.SetParent(hill.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = used.ToArray();
                var bnd = mesh.bounds;
                float near = new Vector2(Mathf.Max(Mathf.Abs(bnd.center.x) - bnd.extents.x, 0), Mathf.Max(Mathf.Abs(bnd.center.z - 60) - bnd.extents.z, 0)).magnitude;
                if (near < ColliderRadius) { go.AddComponent<MeshCollider>().sharedMesh = mesh; colliders++; }
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                tiles++;
            }

        string terrace = BuildTerrace(root.transform);
        Physics.SyncTransforms();
        string dressing = BuildPathDressing(root.transform, hill.transform, path, ph);
        Physics.SyncTransforms();
        string vegetation = BuildVegetation(root.transform, hill.transform, path, ph);

        // 5. path start marker (foot of the terrace staircase) and the old ground
        var start = new GameObject("PathStart"); start.transform.SetParent(root.transform, false);
        start.transform.position = new Vector3(path[0].x, ph[0], path[0].y);
        var oldGround = GameObject.Find("Playground/Ground (clean paving)");
        if (oldGround) oldGround.SetActive(false);

        // re-seat playground items on the new ground (the lawn round the terrace is lower than the old flat ground)
        int reseated = 0; Physics.SyncTransforms();
        var pg = GameObject.Find("Playground");
        if (pg)
            foreach (Transform it in pg.transform)
            {
                if (it.name.StartsWith("Ground")) continue;
                var o0 = new Vector3(it.position.x, 60f, it.position.z);
                foreach (var hit in Physics.RaycastAll(o0, Vector3.down, 200f, 1 << 0, QueryTriggerInteraction.Ignore))
                    if (hit.collider.transform.IsChildOf(root.transform))
                    { it.position = new Vector3(it.position.x, hit.point.y, it.position.z); reseated++; break; }
            }

        // 6. soft light: sun high and from the front (behind a visitor looking at the temple, like the splat's lighting),
        //    distance fog, far planes
        var sunGo = GameObject.Find("Sun (overcast)");
        if (sunGo) { sunGo.transform.rotation = Quaternion.Euler(52f, 160f, 0f); EditorUtility.SetDirty(sunGo.transform); }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 120f; RenderSettings.fogEndDistance = 1600f;
        RenderSettings.fogColor = new Color(0.68f, 0.75f, 0.83f);
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (cam.farClipPlane < 2000f) { cam.farClipPlane = 2000f; EditorUtility.SetDirty(cam); }

        string skyInfo = SkyBuilder.Build();   // step 6: sky panorama, far mountains, haze (fog colour = sky horizon)
        skyInfo += "\n" + LightingBuilder.Prepare();   // step 7: lightmap UVs, GI flags, probes, temple shadow (bake: Tools > Landscape > Bake lighting)

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        float maxGrade = 0, drop = ph[0] - ph[ph.Length - 1];
        for (int n = 1; n < ph.Length; n++) maxGrade = Mathf.Max(maxGrade, Mathf.Abs(ph[n] - ph[n - 1]) / 0.5f);
        return $"splat footprint: {covered} m2; cells closer than bed + 1 m to the wall: {tooClose}\n" + terrace + "\n" +
               dressing + "\n" + vegetation + "\n" +
               $"hill: grid {nx}x{nz} ({nx * nz} verts), {tiles} tiles, {colliders} with colliders\n" +
               $"path: {pathLen:F0} m, from y {ph[0]:F1} to {ph[ph.Length - 1]:F1} (drop {drop:F1} m), max grade {maxGrade * 100:F0}%\n" +
               $"area: terrace paving {area[0]:F0} m2, blended ground {area[1] / 1e4:F1} ha (grass / path dirt / rock / cobble by vertex weights)\n" +
               $"{reseated} playground items re-seated; sun from the front (52, 160); Playground/Ground (clean paving) disabled (replaced by the landscape); fog on\n" + skyInfo;
    }

    // ---- height field ----------------------------------------------------------------------------------------
    // Inside the terrace wall: the captured ground (exact under the splat), flattened to the landing height in front
    // of the staircase. Outside, and in a band under the planting bed along the wall top (where the ground steps
    // down to the lawn, hidden by the bed): the landscape.
    static float BaseHeight(float x, float z)
    {
        float d = PlatformD(x, z);
        bool opening = Mathf.Abs(x) < D.stair_width_m * 0.5f && z > 0f;
        if (d >= (opening ? 0f : 1.45f) && InCapture(x, z))
        {
            float h = TerraceH(x, z);
            float dx = Mathf.Max(Mathf.Abs(x) - D.stair_width_m * 0.5f, 0f);
            float dz = Mathf.Max(D.platform_front - D.stair_landing_m - z, 0f, z - D.platform_front);
            float lw = 1f - Smooth01(Mathf.Sqrt(dx * dx + dz * dz) / 4f);
            return Mathf.Lerp(h, stairTop, lw);
        }
        return Landscape(x, z);
    }

    // signed distance to the terrace wall outline (rounded rectangle), positive inside
    static float PlatformD(float x, float z)
    {
        float r = D.platform_corner, cz = (D.platform_front + D.platform_back) * 0.5f;
        float hx = D.platform_half_width - r, hz = (D.platform_front - D.platform_back) * 0.5f - r;
        float qx = Mathf.Abs(x) - hx, qz = Mathf.Abs(z - cz) - hz;
        float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qz, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qz), 0) - r;
        return -outside;
    }

    static float Landscape(float x, float z)
    {
        float h = D.plateau_y + 0.35f * Fbm(x * 0.03f, z * 0.03f, 3);

        // distance beyond the plateau edge (rounded rectangle, wobbly)
        float r = Mathf.Sqrt(x * x + z * z);
        float ang = Mathf.Atan2(x, z);
        float wob = 1f + D.plateau_edge_noise * 2f * (Mathf.PerlinNoise(ox + Mathf.Cos(ang) * 1.6f, oz + Mathf.Sin(ang) * 1.6f) - 0.5f);
        float a = D.plateau_side * wob, b = (z >= 0 ? D.plateau_front : D.plateau_back) * wob;
        float n = Mathf.Pow(Mathf.Pow(Mathf.Abs(x) / a, D.plateau_power) + Mathf.Pow(Mathf.Abs(z) / b, D.plateau_power), 1f / D.plateau_power);
        if (n <= 1f) return h;
        float d = r * (1f - 1f / n);

        // slope profile by direction (front gentle, sides steep, back cliff); slight asymmetry from noise
        float deg = Mathf.Abs(ang * Mathf.Rad2Deg) + 12f * (Mathf.PerlinNoise(ox * 0.5f + x * 0.004f, oz * 0.5f + z * 0.004f) - 0.5f);
        float depth = Key(D.sector_depth_m, deg), width = Key(D.sector_width_m, deg), cliff = Key(D.sector_cliff_m, deg), rough = Key(D.sector_rough, deg);
        float drop = cliff * Smooth01(d / 5f) + (depth - cliff) * Smooth01(d / width);
        h -= drop;
        // slope texture: rolling noise growing away from the plateau, plus rocky ledges on the steep sectors
        float slopeZone = Smooth01(d / 30f) * (1f - 0.6f * Smooth01((d - width) / 80f));
        h += rough * 3.0f * Fbm(x * 0.02f, z * 0.02f, 4) * Smooth01(d / 25f);
        float ridge = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(ox + x * 0.035f, oz + z * 0.035f) - 1f);
        h += rough * 2.2f * Mathf.Max(0f, ridge - 0.55f) / 0.45f * slopeZone * Mathf.InverseLerp(0.6f, 1.2f, rough);
        // valley floor undulation and the ring of far hills
        h += 4f * Fbm(x * 0.006f, z * 0.006f, 3) * Smooth01((d - width) / 60f);
        h += D.far_rise_m * Smooth01((r - D.far_start_m) / (D.far_end_m - D.far_start_m)) * (0.55f + 0.9f * Fbm(x * 0.0025f, z * 0.0025f, 4));
        return h;
    }

    static float Key(float[] v, float deg)
    {
        var A = D.sector_angle_deg; deg = Mathf.Clamp(deg, A[0], A[A.Length - 1]);
        for (int i = 0; i < A.Length - 1; i++)
            if (deg <= A[i + 1]) return Mathf.Lerp(v[i], v[i + 1], Smooth01((deg - A[i]) / (A[i + 1] - A[i])));
        return v[v.Length - 1];
    }

    static float Fbm(float x, float z, int oct)
    {
        float s = 0, amp = 1, f = 1, norm = 0;
        for (int o = 0; o < oct; o++) { s += amp * (Mathf.PerlinNoise(ox + x * f, oz + z * f) - 0.5f) * 2f; norm += amp; amp *= 0.5f; f *= 2.03f; }
        return s / norm;
    }

    static float Smooth01(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    // ---- captured plaza grid --------------------------------------------------------------------------------
    static void LoadCapture()
    {
        string txt = File.ReadAllText("Assets/Playground/ground_height.json");
        var j = JsonUtility.FromJson<CaptureHeader>(txt);
        gx0 = j.x0; gz0 = j.z0; gstep = j.step; gcols = j.cols; grows = j.rows;
        int i = txt.IndexOf("\"mesh_heights\""), a = txt.IndexOf('[', i), depth = 0, b = a;
        for (; b < txt.Length; b++) { if (txt[b] == '[') depth++; else if (txt[b] == ']' && --depth == 0) break; }
        var nums = txt.Substring(a, b - a + 1).Replace("[", " ").Replace("]", " ").Split(',');
        gh = new float[nums.Length];
        for (int k = 0; k < nums.Length; k++) gh[k] = float.Parse(nums[k].Trim(), System.Globalization.CultureInfo.InvariantCulture);
    }
    [System.Serializable] class CaptureHeader { public float x0, z0, step; public int cols, rows; }

    static bool InCapture(float x, float z) =>
        x >= gx0 - 1e-3f && z >= gz0 - 1e-3f && x <= gx0 + (gcols - 1) * gstep + 1e-3f && z <= gz0 + (grows - 1) * gstep + 1e-3f;

    static float Capture(float x, float z)
    {
        float c = Mathf.Clamp((x - gx0) / gstep, 0, gcols - 1.0001f), r = Mathf.Clamp((z - gz0) / gstep, 0, grows - 1.0001f);
        int c0 = (int)c, r0 = (int)r; float fc = c - c0, fr = r - r0;
        float h(int rr, int cc) => gh[rr * gcols + cc];
        return Mathf.Lerp(Mathf.Lerp(h(r0, c0), h(r0, c0 + 1), fc), Mathf.Lerp(h(r0 + 1, c0), h(r0 + 1, c0 + 1), fc), fr);
    }

    // Where the temple splat covers the ground: top-down render of the splat alone (used to check the wall clears it)
    static int BuildFootprint()
    {
        var B = new bool[gcols, grows];
        int covered = 0;
        var hide = new List<GameObject>();
        foreach (var n in new[] { "Landscape", "Playground", "Guide", "Backstage", "Walkable", "XR Origin (VR)" })
        { var o = GameObject.Find(n); if (o && o.activeSelf) { o.SetActive(false); hide.Add(o); } }
        var go = new GameObject("FootprintCam"); var cam = go.AddComponent<Camera>();
        int ppm = 4, S = gcols * ppm; float half = gcols * gstep * 0.5f, cx = gx0 + (gcols - 1) * gstep * 0.5f, cz = gz0 + (grows - 1) * gstep * 0.5f;
        cam.orthographic = true; cam.orthographicSize = half; cam.aspect = 1; cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(1, 0, 1, 1); cam.nearClipPlane = 0.1f; cam.farClipPlane = 200;
        go.transform.SetPositionAndRotation(new Vector3(cx, 60, cz), Quaternion.Euler(90, 0, 0));
        var rt = new RenderTexture(S, S, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(S, S, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, S, S), 0, 0); tex.Apply();
        cam.targetTexture = null; RenderTexture.active = null; rt.Release(); Object.DestroyImmediate(go);
        foreach (var o in hide) o.SetActive(true);
        // the splat loads asynchronously (e.g. just after a recompile): if it drew nothing, use the last good footprint
        const string Cache = GenDir + "/temple_footprint.png";
        var px = tex.GetPixels32();   // row 0 = bottom = low z
        int drawn = 0; foreach (var p0 in px) if (Mathf.Abs(p0.r - 255) + p0.g + Mathf.Abs(p0.b - 255) > 90) drawn++;
        if (drawn > S * S / 50) { Directory.CreateDirectory(GenDir); File.WriteAllBytes(Cache, tex.EncodeToPNG()); }
        else if (File.Exists(Cache)) { tex.LoadImage(File.ReadAllBytes(Cache)); px = tex.GetPixels32(); Debug.Log("HillBuilder: splat not drawn yet, using cached footprint " + Cache); }
        else Debug.LogWarning("HillBuilder: the temple splat did not draw (still loading?) and there is no cached footprint; run the build again in a few seconds");
        for (int c = 0; c < gcols; c++)
            for (int r = 0; r < grows; r++)
            {
                int hits = 0;
                for (int a = 0; a < ppm; a++)
                    for (int b = 0; b < ppm; b++)
                    {
                        var p = px[(r * ppm + b) * S + c * ppm + a];
                        if (Mathf.Abs(p.r - 255) + p.g + Mathf.Abs(p.b - 255) > 90) hits++;
                    }
                if (hits >= 4) { B[c, r] = true; covered++; }
            }
        Object.DestroyImmediate(tex);
        footprint = B;
        // terrace surface: the captured ground within 1 m of the splat footprint (exact), blending over 4 m into a smooth
        // level surface (Gaussian-weighted mean of the captured heights at the footprint, sigma 10 m)
        var dist = new float[gcols, grows];
        for (int c = 0; c < gcols; c++) for (int r = 0; r < grows; r++) dist[c, r] = B[c, r] ? 0 : 1e9f;
        Chamfer(dist);
        float sig = 10f; int R = 30; double sumAll = 0; int nAll = 0;
        for (int c = 0; c < gcols; c++) for (int r = 0; r < grows; r++) if (dist[c, r] <= 1f) { sumAll += gh[r * gcols + c]; nAll++; }
        float mean = nAll > 0 ? (float)(sumAll / nAll) : 0f;
        terrace = new float[gcols, grows];
        for (int c = 0; c < gcols; c++)
            for (int r = 0; r < grows; r++)
            {
                double sw = 0, sh = 0;
                for (int a = Mathf.Max(0, c - R); a <= Mathf.Min(gcols - 1, c + R); a++)
                    for (int b = Mathf.Max(0, r - R); b <= Mathf.Min(grows - 1, r + R); b++)
                    {
                        if (dist[a, b] > 1f) continue;
                        float w = Mathf.Exp(-((a - c) * (a - c) + (b - r) * (b - r)) * gstep * gstep / (2 * sig * sig));
                        sw += w; sh += w * gh[b * gcols + a];
                    }
                float T = sw > 1e-3 ? (float)(sh / sw) : mean;
                float wf = 1f - Smooth01((dist[c, r] * gstep - 1f) / 4f);
                terrace[c, r] = Mathf.Lerp(T, gh[r * gcols + c], wf);
            }
        return covered;
    }

    static void Chamfer(float[,] d)
    {
        int W = d.GetLength(0), Hh = d.GetLength(1); const float s2 = 1.4142f;
        for (int r = 0; r < Hh; r++) for (int c = 0; c < W; c++)
        {
            float v = d[c, r];
            if (c > 0) v = Mathf.Min(v, d[c - 1, r] + 1); if (r > 0) v = Mathf.Min(v, d[c, r - 1] + 1);
            if (c > 0 && r > 0) v = Mathf.Min(v, d[c - 1, r - 1] + s2); if (c < W - 1 && r > 0) v = Mathf.Min(v, d[c + 1, r - 1] + s2);
            d[c, r] = v;
        }
        for (int r = Hh - 1; r >= 0; r--) for (int c = W - 1; c >= 0; c--)
        {
            float v = d[c, r];
            if (c < W - 1) v = Mathf.Min(v, d[c + 1, r] + 1); if (r < Hh - 1) v = Mathf.Min(v, d[c, r + 1] + 1);
            if (c < W - 1 && r < Hh - 1) v = Mathf.Min(v, d[c + 1, r + 1] + s2); if (c > 0 && r < Hh - 1) v = Mathf.Min(v, d[c - 1, r + 1] + s2);
            d[c, r] = v;
        }
    }

    static float TerraceH(float x, float z)
    {
        float c = Mathf.Clamp((x - gx0) / gstep, 0, gcols - 1.0001f), r = Mathf.Clamp((z - gz0) / gstep, 0, grows - 1.0001f);
        int c0 = (int)c, r0 = (int)r; float fc = c - c0, fr = r - r0;
        return Mathf.Lerp(Mathf.Lerp(terrace[c0, r0], terrace[c0 + 1, r0], fc), Mathf.Lerp(terrace[c0, r0 + 1], terrace[c0 + 1, r0 + 1], fc), fr);
    }

    // ---- terrace wall and staircase ----------------------------------------------------------------------------
    class MB
    {
        public List<Vector3> v = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>();
        public List<int>[] sub; public MB(int n) { sub = new List<int>[n]; for (int i = 0; i < n; i++) sub[i] = new List<int>(); }
        // quad a b c d (in order round the edge), wound so its normal points along `want`
        public void Quad(int m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 want)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), want) < 0) { (b, d) = (d, b); }
            int i = v.Count; v.AddRange(new[] { a, b, c, d });
            var t = Mathf.Abs(want.y) > 0.7f ? Vector3.right : Vector3.Cross(Vector3.up, want).normalized;
            foreach (var p in new[] { a, b, c, d }) uv.Add(new Vector2(Vector3.Dot(p, t), Mathf.Abs(want.y) > 0.7f ? p.z : p.y) / 2f);
            sub[m].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.subMeshCount = sub.Length;
            for (int i = 0; i < sub.Length; i++) mesh.SetTriangles(sub[i], i);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
    }

    // outline of the wall: rounded rectangle, samples about every 0.5 m, with exact points at the staircase opening
    static List<(Vector2 p, Vector2 n)> Outline()
    {
        var o = new List<(Vector2, Vector2)>();
        float r = D.platform_corner, hx = D.platform_half_width, z0 = D.platform_back, z1 = D.platform_front, W = D.stair_width_m * 0.5f;
        void Line(Vector2 a, Vector2 b, Vector2 n, params float[] cuts)
        {
            var ts = new List<float>(); int k = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 0.5f));
            for (int i = 0; i < k; i++) ts.Add(i / (float)k);
            foreach (var c in cuts) ts.Add(c);
            ts.Sort(); foreach (var t in ts) o.Add((Vector2.Lerp(a, b, t), n));
        }
        void Arc(Vector2 c, float a0, float a1)
        {
            int k = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(a1 - a0) * Mathf.Deg2Rad * r / 0.5f));
            for (int i = 0; i < k; i++) { float a = Mathf.Lerp(a0, a1, i / (float)k) * Mathf.Deg2Rad; var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); o.Add((c + n * r, n)); }
        }
        float L = 2f * (hx - r);
        Line(new Vector2(-(hx - r), z1), new Vector2(hx - r, z1), Vector2.up, ((hx - r) - W) / L, ((hx - r) + W) / L);
        Arc(new Vector2(hx - r, z1 - r), 90, 0);
        Line(new Vector2(hx, z1 - r), new Vector2(hx, z0 + r), Vector2.right);
        Arc(new Vector2(hx - r, z0 + r), 0, -90);
        Line(new Vector2(hx - r, z0), new Vector2(-(hx - r), z0), Vector2.down);
        Arc(new Vector2(-(hx - r), z0 + r), -90, -180);
        Line(new Vector2(-hx, z0 + r), new Vector2(-hx, z1 - r), Vector2.left);
        Arc(new Vector2(-(hx - r), z1 - r), 180, 90);
        return o;
    }

    static string BuildTerrace(Transform root)
    {
        const int STONE = 0, COPING = 1, BED = 2, STAIR = 3;
        // textured stone (Poly Haven CC0, 1K): UVs are world metres / 2, so tiling = 2 / texture size in metres
        var mats = new[] { TexMat("WallStone", "large_sandstone_blocks_01", 3.0f, WallTint), TexMat("Coping", "white_sandstone_blocks_02", 2.0f, CopingTint),
                           TexMat("PlantingBed", "brown_mud_leaves_01", 1.3f, Color.white), TexMat("StairStone", "white_sandstone_blocks_02", 2.0f, CopingTint) };
        var tr = new GameObject("Terrace (blockout)"); tr.transform.SetParent(root, false);
        float par = D.wall_parapet_m, cop = D.wall_coping_m, bedW = D.wall_bed_m, bed = D.bed_raise_m, W = D.stair_width_m * 0.5f;
        Vector3 P(Vector2 p, Vector2 n, float off, float y) => new Vector3(p.x - n.x * off, y, p.y - n.y * off);

        // wall: outer face, coping, parapet inner face, planting bed, kerb down to the terrace
        var wall = new MB(4);
        var o = Outline();
        var top = new float[o.Count]; var bot = new float[o.Count];
        for (int i = 0; i < o.Count; i++)
        {
            var (p, n) = o[i];
            top[i] = TerraceH(p.x - n.x * bedW, p.y - n.y * bedW);
            bot[i] = Landscape(p.x + n.x * 0.6f, p.y + n.y * 0.6f) - 0.8f;
        }
        // level wall top: running max, then running mean, over +-5 m along the outline (never below the terrace)
        int win = 10; var mx = new float[o.Count];
        for (int i = 0; i < o.Count; i++) { float m = -99; for (int k = -win; k <= win; k++) m = Mathf.Max(m, top[(i + k + o.Count) % o.Count]); mx[i] = m; }
        for (int i = 0; i < o.Count; i++) { float sm = 0; for (int k = -win; k <= win; k++) sm += mx[(i + k + o.Count) % o.Count]; top[i] = sm / (2 * win + 1); }
        float minH = 99, maxH = 0; int segs = 0;
        for (int i = 0; i < o.Count; i++)
        {
            int j = (i + 1) % o.Count;
            var (pi, ni) = o[i]; var (pj, nj) = o[j];
            bool open = pi.y >= D.platform_front - 1e-3f && pj.y >= D.platform_front - 1e-3f && Mathf.Abs(pi.x) <= W + 1e-3f && Mathf.Abs(pj.x) <= W + 1e-3f;
            if (open) continue;
            segs++;
            var nm = ((ni + nj) * 0.5f).normalized; var out3 = new Vector3(nm.x, 0, nm.y);
            float ti = top[i], tj = top[j], bi = bot[i], bj = bot[j];
            minH = Mathf.Min(minH, ti - bi - 0.8f); maxH = Mathf.Max(maxH, ti - bi - 0.8f);
            wall.Quad(STONE, P(pi, ni, 0, bi), P(pi, ni, 0, ti + par), P(pj, nj, 0, tj + par), P(pj, nj, 0, bj), out3);
            wall.Quad(COPING, P(pi, ni, 0, ti + par), P(pi, ni, cop, ti + par), P(pj, nj, cop, tj + par), P(pj, nj, 0, tj + par), Vector3.up);
            wall.Quad(STONE, P(pi, ni, cop, ti + par), P(pi, ni, cop, ti + bed), P(pj, nj, cop, tj + bed), P(pj, nj, cop, tj + par), -out3);
            wall.Quad(BED, P(pi, ni, cop, ti + bed), P(pi, ni, bedW, ti + bed), P(pj, nj, bedW, tj + bed), P(pj, nj, cop, tj + bed), Vector3.up);
            wall.Quad(STONE, P(pi, ni, bedW, ti + bed), P(pi, ni, bedW, ti - 0.2f), P(pj, nj, bedW, tj - 0.2f), P(pj, nj, bedW, tj + bed), -out3);
        }
        // end caps facing the staircase opening
        for (int i = 0; i < o.Count; i++)
        {
            var (p, n) = o[i];
            if (Mathf.Abs(p.y - D.platform_front) > 1e-3f || Mathf.Abs(Mathf.Abs(p.x) - W) > 1e-3f) continue;
            var face = new Vector3(-Mathf.Sign(p.x), 0, 0);
            wall.Quad(STONE, P(p, n, 0, bot[i]), P(p, n, 0, top[i] + par), P(p, n, cop, top[i] + par), P(p, n, cop, bot[i]), face);
            wall.Quad(STONE, P(p, n, cop, bot[i]), P(p, n, cop, top[i] + bed), P(p, n, bedW, top[i] + bed), P(p, n, bedW, bot[i]), face);
        }
        var wmesh = wall.Build("terrace_wall");
        AssetDatabase.DeleteAsset($"{GenDir}/terrace_wall.asset"); AssetDatabase.CreateAsset(wmesh, $"{GenDir}/terrace_wall.asset");
        var wgo = new GameObject("Wall"); wgo.transform.SetParent(tr.transform, false);
        wgo.AddComponent<MeshFilter>().sharedMesh = wmesh; wgo.AddComponent<MeshRenderer>().sharedMaterials = mats;
        wgo.AddComponent<MeshCollider>().sharedMesh = wmesh;

        // staircase: landing, steps; cheek walls; an invisible ramp on the WalkSurface layer to walk on
        float zf = D.platform_front, tread = D.stair_tread_m, cw = D.stair_cheek_m;
        var st = new MB(4);
        st.Quad(STAIR, new Vector3(-W, stairTop + 0.02f, zf - D.stair_landing_m), new Vector3(W, stairTop + 0.02f, zf - D.stair_landing_m),
                new Vector3(W, stairTop + 0.02f, zf), new Vector3(-W, stairTop + 0.02f, zf), Vector3.up);
        float yPrev = stairTop + 0.02f;
        for (int i = 0; i < stairSteps; i++)
        {
            float z = zf + i * tread, y = stairTop - (i + 1) * stairRise;
            st.Quad(STAIR, new Vector3(-W, yPrev, z), new Vector3(W, yPrev, z), new Vector3(W, y, z), new Vector3(-W, y, z), Vector3.forward);
            st.Quad(STAIR, new Vector3(-W, y, z), new Vector3(W, y, z), new Vector3(W, y, z + tread), new Vector3(-W, y, z + tread), Vector3.up);
            yPrev = y;
        }
        var smesh = st.Build("terrace_stairs");
        AssetDatabase.DeleteAsset($"{GenDir}/terrace_stairs.asset"); AssetDatabase.CreateAsset(smesh, $"{GenDir}/terrace_stairs.asset");
        var sgo = new GameObject("Stairs"); sgo.transform.SetParent(tr.transform, false);
        sgo.AddComponent<MeshFilter>().sharedMesh = smesh; sgo.AddComponent<MeshRenderer>().sharedMaterials = mats;
        sgo.AddComponent<MeshCollider>().sharedMesh = smesh;
        sgo.layer = WalkSurfaceBuilder.FloorDetailLayer;   // raycasts only: FootIK plants the feet on the real steps

        var ch = new MB(4);
        float zEnd = stairFootZ + 0.3f, slope = stairRise / tread, cb = stairFootY - 1f;
        float Ytop(float z) => stairTop + par - Mathf.Max(0f, z - zf) * slope;
        foreach (float s in new[] { -1f, 1f })
        {
            float xi = s * W, xo = s * (W + cw);
            var a0 = new Vector3(xi, Ytop(zf), zf); var a1 = new Vector3(xi, Ytop(zEnd), zEnd);
            var b0 = new Vector3(xo, Ytop(zf), zf); var b1 = new Vector3(xo, Ytop(zEnd), zEnd);
            ch.Quad(COPING, a0, b0, b1, a1, Vector3.up);
            ch.Quad(STONE, new Vector3(xi, cb, zf), a0, a1, new Vector3(xi, cb, zEnd), new Vector3(-s, 0, 0));
            ch.Quad(STONE, new Vector3(xo, cb, zf), b0, b1, new Vector3(xo, cb, zEnd), new Vector3(s, 0, 0));
            ch.Quad(STONE, new Vector3(xi, cb, zEnd), a1, b1, new Vector3(xo, cb, zEnd), Vector3.forward);
        }
        var cmesh = ch.Build("terrace_stair_cheeks");
        AssetDatabase.DeleteAsset($"{GenDir}/terrace_stair_cheeks.asset"); AssetDatabase.CreateAsset(cmesh, $"{GenDir}/terrace_stair_cheeks.asset");
        var cgo = new GameObject("Stair cheek walls"); cgo.transform.SetParent(tr.transform, false);
        cgo.AddComponent<MeshFilter>().sharedMesh = cmesh; cgo.AddComponent<MeshRenderer>().sharedMaterials = mats;
        cgo.AddComponent<MeshCollider>().sharedMesh = cmesh;

        float run = stairFootZ - zf, drop = stairTop - stairFootY, len = Mathf.Sqrt(run * run + drop * drop), ang = Mathf.Atan2(drop, run) * Mathf.Rad2Deg;
        var ramp = new GameObject("Stair ramp (walk surface)"); ramp.transform.SetParent(tr.transform, false);
        ramp.layer = WalkSurfaceBuilder.WalkSurfaceLayer;
        ramp.transform.position = new Vector3(0, (stairTop + stairFootY) * 0.5f, zf + run * 0.5f);
        ramp.transform.rotation = Quaternion.Euler(ang, 0, 0);
        ramp.transform.position += ramp.transform.up * -0.15f;
        var bc = ramp.AddComponent<BoxCollider>(); bc.size = new Vector3(W * 2f, 0.3f, len + 0.4f);
        foreach (var go in new[] { wgo, sgo, cgo })
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

        return $"terrace wall: {segs} segments round x ±{D.platform_half_width}, z {D.platform_back}..{D.platform_front}, " +
               $"{minH:F1}-{maxH:F1} m above the lawn (+{par} m parapet), {bedW} m planting bed on top\n" +
               $"staircase: {D.stair_width_m} m wide, {stairSteps} steps of {stairRise * 100:F1} cm x {tread * 100:F0} cm, " +
               $"from y {stairTop:F2} (landing) to {stairFootY:F2} at z {stairFootZ:F1} ({ang:F0} deg)";
    }

    // ---- path dressing: dry-stone walls, rail fences, lamps, signposts -----------------------------------------
    // Walks the finished path in 0.5 m samples. On each side it measures the ground 6 m from the path centre (the
    // path mostly runs on a raised ridge, so most edges fall away):
    //   - drops more than ParapetDrop -> a low dry-stone parapet wall on the edge (steep embankment below)
    //   - drops more than FenceDrop   -> a wooden post-and-rail fence on the edge
    //   - rises more than WallRise    -> a dry-stone retaining wall at the foot of the bank
    // Lamps every LampEvery m (alternating sides, never in a wall), two at the stair foot, one at the bottom;
    // signposts at both ends. Everything solid has a collider (the fence an invisible 1.2 m slab, too high to step).
    const float WallRise = 1.0f, FenceDrop = 0.8f, ParapetDrop = 2.0f, LampEvery = 30f;

    static string BuildPathDressing(Transform root, Transform hill, List<Vector2> path, float[] ph)
    {
        var dr = new GameObject("Path dressing"); dr.transform.SetParent(root, false);
        float hw = D.path_half_width_m;
        float G(Vector2 q)
        {
            foreach (var hit in Physics.RaycastAll(new Vector3(q.x, 200f, q.y), Vector3.down, 400f, 1 << 0, QueryTriggerInteraction.Ignore))
                if (hit.collider.transform.IsChildOf(hill)) return hit.point.y;
            return Landscape(q.x, q.y);
        }
        int N = path.Count;
        var tan = new Vector2[N]; var nor = new Vector2[N];
        for (int n = 0; n < N; n++)
        {
            var t = (path[Mathf.Min(n + 1, N - 1)] - path[Mathf.Max(n - 1, 0)]).normalized;
            tan[n] = t; nor[n] = new Vector2(-t.y, t.x);   // left of the walking-down direction
        }

        // 1. classify each side: 1 retaining wall, 2 parapet wall, -1 fence, 0 nothing; majority filter, fill short
        //    gaps, drop short runs
        var kind = new int[2, N];
        for (int si = 0; si < 2; si++)
        {
            float sd = si == 0 ? 1f : -1f;
            var raw = new int[N];
            for (int n = 0; n < N; n++)
            {
                float sm = n * 0.5f;
                if (sm < 6f || sm > (N - 1) * 0.5f - 3f || PlatformD(path[n].x, path[n].y) > -1f) continue;
                float v = G(path[n] + nor[n] * sd * 6f) - ph[n];
                raw[n] = v > WallRise ? 1 : v < -ParapetDrop ? 2 : v < -FenceDrop ? -1 : 0;
            }
            for (int n = 0; n < N; n++)
            {
                int[] c = new int[4];
                for (int j = Mathf.Max(0, n - 4); j <= Mathf.Min(N - 1, n + 4); j++) c[raw[j] + 1]++;
                kind[si, n] = c[2] >= 5 ? 1 : c[3] >= 5 ? 2 : c[0] + c[3] >= 5 ? -1 : 0;
            }
            foreach (int want in new[] { 1, 2, -1 })
            {
                for (int n = 0; n < N;)   // fill gaps shorter than 3 m
                {
                    if (kind[si, n] != 0) { n++; continue; }
                    int e = n; while (e < N && kind[si, e] == 0) e++;
                    if (n > 0 && e < N && kind[si, n - 1] == want && kind[si, e] == want && e - n < 6) for (int j = n; j < e; j++) kind[si, j] = want;
                    n = e;
                }
                for (int n = 0; n < N;)   // drop runs shorter than 4 m
                {
                    if (kind[si, n] != want) { n++; continue; }
                    int e = n; while (e < N && kind[si, e] == want) e++;
                    if (e - n < 8) for (int j = n; j < e; j++) kind[si, j] = 0;
                    n = e;
                }
            }
        }

        // 2. meshes
        const int STONE = 0, WOOD = 1, BOARD = 2, IRON = 3, GLOW = 4;
        var vis = new MB(5); var fenceCol = new MB(1);
        int walls = 0, parapets = 0, fences = 0, posts = 0; float wallLen = 0, fenceLen = 0, wallMaxH = 0;
        for (int si = 0; si < 2; si++)
        {
            float sd = si == 0 ? 1f : -1f;
            for (int n = 0; n < N;)
            {
                int k = kind[si, n]; if (k == 0) { n++; continue; }
                int e = n; while (e < N && kind[si, e] == k) e++;
                if (k >= 1)
                {
                    // dry-stone wall 0.6 m thick. Retaining (1): face 0.35 m off the path edge, top just above the bank
                    // behind it. Parapet (2): on the edge, 0.55 m above the path, footing down to the falling ground.
                    var c = new List<Vector2>(); var nn = new List<Vector2>(); var bot = new List<float>(); var top = new List<float>();
                    for (int j = n; j < e; j += 2)
                    {
                        Vector2 q = path[j] + nor[j] * sd * (hw + (k == 1 ? 0.65f : 0.45f));
                        float rough = (Mathf.PerlinNoise(ox + q.x * 0.9f, oz + q.y * 0.9f) - 0.5f) * 0.12f;
                        float tp, bt;
                        if (k == 1)
                        {
                            float bank = G(path[j] + nor[j] * sd * (hw + 3.0f));
                            tp = Mathf.Clamp(bank + 0.25f + rough, ph[j] + 0.55f, ph[j] + 1.9f); bt = ph[j] - 0.4f;
                            float taper = Mathf.Min(Smooth01((j - n) / 4f), Smooth01((e - 1 - j) / 4f));   // ends step down over 2 m
                            tp = Mathf.Lerp(ph[j] + 0.45f, tp, taper);
                        }
                        else
                        {
                            tp = ph[j] + 0.5f + rough;
                            bt = Mathf.Min(ph[j], G(q + nor[j] * sd * 0.35f)) - 0.4f;
                        }
                        c.Add(q); nn.Add(nor[j] * sd); bot.Add(bt); top.Add(tp);
                        wallMaxH = Mathf.Max(wallMaxH, tp - ph[j]);
                    }
                    if (c.Count >= 2) { Ribbon(vis, STONE, c, nn, bot, top, k == 1 ? 0.3f : 0.22f, true, false); if (k == 1) walls++; else parapets++; wallLen += (e - n) * 0.5f; }
                }
                else
                {
                    // post-and-rail fence 0.45 m off the path edge: posts every 2.5 m, two rails
                    var pp = new List<Vector3>();
                    for (int j = n; j < e; j += 5) { var q = path[j] + nor[j] * sd * (hw + 0.45f); pp.Add(new Vector3(q.x, G(q), q.y)); }
                    if (pp.Count >= 2)
                    {
                        var cc = new List<Vector2>(); var cn = new List<Vector2>(); var cb = new List<float>(); var ct = new List<float>();
                        for (int j = 0; j < pp.Count; j++)
                        {
                            var dir = (j < pp.Count - 1 ? pp[j + 1] - pp[j] : pp[j] - pp[j - 1]); var d2 = new Vector2(dir.x, dir.z).normalized;
                            Box(vis, WOOD, pp[j] + Vector3.up * 0.42f, d2, 0.13f, 1.25f, 0.13f); posts++;
                            cc.Add(new Vector2(pp[j].x, pp[j].z)); cn.Add(new Vector2(-d2.y, d2.x)); cb.Add(pp[j].y - 0.3f); ct.Add(pp[j].y + 1.2f);
                            if (j == pp.Count - 1) break;
                            foreach (float hgt in new[] { 0.5f, 0.95f })
                            {
                                var a3 = pp[j] + Vector3.up * hgt; var b3 = pp[j + 1] + Vector3.up * hgt;
                                var rn = new Vector2(-d2.y, d2.x);
                                Ribbon(vis, WOOD, new List<Vector2> { new Vector2(a3.x, a3.z), new Vector2(b3.x, b3.z) }, new List<Vector2> { rn, rn },
                                       new List<float> { a3.y - 0.06f, b3.y - 0.06f }, new List<float> { a3.y + 0.06f, b3.y + 0.06f }, 0.035f, true, true);
                            }
                        }
                        Ribbon(fenceCol, 0, cc, cn, cb, ct, 0.1f, true, false);
                        fences++; fenceLen += (e - n) * 0.5f;
                    }
                }
                n = e;
            }
        }

        // 3. lamps: along the path (alternating sides, never where a wall is), at the stair foot, at the bottom
        var lampAt = new List<(Vector3 p, Vector2 face)>();
        float pathLen = (N - 1) * 0.5f; int side = 0;
        for (float sm = 12f; sm < pathLen - 8f; sm += LampEvery)
        {
            int n = Mathf.RoundToInt(sm * 2f);
            int si = side; if (kind[si, n] == 1) si = 1 - si;
            if (kind[si, n] == 1) continue;
            float sd = si == 0 ? 1f : -1f;
            var q = path[n] + nor[n] * sd * (hw + 0.15f);
            lampAt.Add((new Vector3(q.x, G(q), q.y), -nor[n] * sd)); side = 1 - side;
        }
        float cheekX = D.stair_width_m * 0.5f + D.stair_cheek_m + 0.6f;
        foreach (float sx in new[] { -1f, 1f })
        {
            var q = new Vector2(sx * cheekX, stairFootZ + 0.3f);
            lampAt.Add((new Vector3(q.x, G(q), q.y), Vector2.up));
        }
        {
            int n = N - 1; var q = path[n] + nor[n] * (hw + 0.6f);
            lampAt.Add((new Vector3(q.x, G(q), q.y), -nor[n]));
        }
        var lamps = new GameObject("Lamps"); lamps.transform.SetParent(dr.transform, false);
        foreach (var (lp, face) in lampAt)
        {
            Box(vis, IRON, lp + Vector3.up * 0.2f, face, 0.32f, 0.5f, 0.32f);            // plinth
            Box(vis, IRON, lp + Vector3.up * 1.7f, face, 0.11f, 2.8f, 0.11f);            // post
            Box(vis, IRON, lp + Vector3.up * 3.14f, face, 0.26f, 0.08f, 0.26f);          // lantern base
            Box(vis, GLOW, lp + Vector3.up * 3.38f, face, 0.22f, 0.40f, 0.22f);          // lantern
            Box(vis, IRON, lp + Vector3.up * 3.62f, face, 0.34f, 0.08f, 0.34f);          // cap
            var lg = new GameObject("Lamp"); lg.transform.SetParent(lamps.transform, false); lg.transform.position = lp;
            var cap = lg.AddComponent<CapsuleCollider>(); cap.center = Vector3.up * 1.6f; cap.height = 3.2f; cap.radius = 0.18f;
            var lt = new GameObject("Light"); lt.transform.SetParent(lg.transform, false); lt.transform.localPosition = Vector3.up * 3.38f;
            var L = lt.AddComponent<Light>(); L.type = LightType.Point; L.range = 9f; L.intensity = 2f; L.color = new Color(1f, 0.78f, 0.52f);
            L.lightmapBakeType = LightmapBakeType.Baked; L.shadows = LightShadows.Soft;   // free at runtime; used by the light bake (step 7)
        }

        // 4. signposts: stair foot (reads TEMPLE OF MUSIC to someone coming up, the path to someone going down) and bottom
        var signs = new GameObject("Signposts"); signs.transform.SetParent(dr.transform, false);
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var textMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/SignText.mat");
        if (!textMat) { textMat = new Material(Shader.Find("Landscape/SignText")) { name = "SignText" }; AssetDatabase.CreateAsset(textMat, $"{MatDir}/SignText.mat"); }
        textMat.shader = Shader.Find("Landscape/SignText"); textMat.mainTexture = font.material.mainTexture; EditorUtility.SetDirty(textMat);
        void Sign(Vector2 at, Vector2 face, string front, string back)
        {
            var b = new Vector3(at.x, G(at), at.y);
            var right = new Vector2(face.y, -face.x);
            Box(vis, WOOD, b + Vector3.up * 0.95f, right, 0.14f, 2.3f, 0.14f);
            foreach (var fd in new[] { face, -face })   // one board on each face of the post
                Box(vis, BOARD, b + Vector3.up * 1.75f + new Vector3(fd.x, 0, fd.y) * 0.1f, right, 1.6f, 0.42f, 0.06f);
            var sg = new GameObject("Signpost"); sg.transform.SetParent(signs.transform, false); sg.transform.position = b;
            var bc = sg.AddComponent<BoxCollider>(); bc.center = Vector3.up * 1.1f; bc.size = new Vector3(0.3f, 2.2f, 0.3f);
            foreach (var (txt, dir) in new[] { (front, face), (back, -face) })
            {
                var tg = new GameObject("Text"); tg.transform.SetParent(sg.transform, false);
                tg.transform.position = b + Vector3.up * 1.75f + new Vector3(dir.x, 0, dir.y) * 0.135f;
                tg.transform.rotation = Quaternion.LookRotation(new Vector3(-dir.x, 0, -dir.y), Vector3.up);
                var tm = tg.AddComponent<TextMesh>(); tm.text = txt; tm.font = font; tm.fontSize = 96; tm.characterSize = 0.015f;
                tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = new Color(0.93f, 0.88f, 0.76f);
                tg.GetComponent<MeshRenderer>().sharedMaterial = textMat;
            }
        }
        float total = Mathf.Round(pathLen / 10f) * 10f;
        Sign(new Vector2(cheekX + 2.2f, stairFootZ + 3.0f), Vector2.up, "TEMPLE OF MUSIC", $"MEADOW PATH  {total:F0} m");
        { int n = N - 1; var at = path[n] - nor[n] * (hw + 0.8f); Sign(at, tan[n], "TEMPLE OF MUSIC", $"UP  {total:F0} m"); }

        // 5. objects
        var mats = new[] { TexMat("DryStone", "rustic_stone_wall_02", 1.5f, new Color(0.95f, 0.95f, 0.95f)),
                           TexMat("FenceWood", "rough_wood", 1.0f, new Color(0.85f, 0.8f, 0.72f)),
                           TexMat("SignBoard", "weathered_brown_planks", 1.8f, Color.white),
                           Mat("LampIron", new Color(0.09f, 0.09f, 0.1f)), Glow("LanternGlow", new Color(1f, 0.74f, 0.42f)) };
        var mesh = vis.Build("path_dressing");
        AssetDatabase.DeleteAsset($"{GenDir}/path_dressing.asset"); AssetDatabase.CreateAsset(mesh, $"{GenDir}/path_dressing.asset");
        var vg = new GameObject("Walls, fences, lamps, signs"); vg.transform.SetParent(dr.transform, false);
        vg.AddComponent<MeshFilter>().sharedMesh = mesh; vg.AddComponent<MeshRenderer>().sharedMaterials = mats;
        // collider: only the walls (submesh 0) solid from this mesh; fences use their slab, lamps and signs primitives
        var wmesh = new Mesh { name = "path_walls_collider", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        wmesh.SetVertices(vis.v); wmesh.SetTriangles(vis.sub[STONE], 0); wmesh.RecalculateBounds();
        AssetDatabase.DeleteAsset($"{GenDir}/path_walls_collider.asset"); AssetDatabase.CreateAsset(wmesh, $"{GenDir}/path_walls_collider.asset");
        if (vis.sub[STONE].Count > 0) vg.AddComponent<MeshCollider>().sharedMesh = wmesh;
        var fmesh = fenceCol.Build("path_fence_collider");
        AssetDatabase.DeleteAsset($"{GenDir}/path_fence_collider.asset"); AssetDatabase.CreateAsset(fmesh, $"{GenDir}/path_fence_collider.asset");
        var fg = new GameObject("Fence collider (invisible)"); fg.transform.SetParent(dr.transform, false);
        if (fenceCol.sub[0].Count > 0) fg.AddComponent<MeshCollider>().sharedMesh = fmesh;
        GameObjectUtility.SetStaticEditorFlags(vg, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccludeeStatic);

        return $"path dressing: {parapets} dry-stone parapets + {walls} retaining walls ({wallLen:F0} m, up to {wallMaxH:F1} m above the path), {fences} fences ({fenceLen:F0} m, {posts} posts), " +
               $"{lampAt.Count} lamps, 2 signposts; {mesh.vertexCount} verts";
    }

    // a strip of boxes along points c (normals n pointing to the +side), from bot to top, halfT either side
    static void Ribbon(MB mb, int m, List<Vector2> c, List<Vector2> n, List<float> bot, List<float> top, float halfT, bool caps, bool bottom)
    {
        Vector3 P(Vector2 q, float y) => new Vector3(q.x, y, q.y);
        for (int j = 0; j < c.Count - 1; j++)
        {
            Vector2 L0 = c[j] + n[j] * halfT, L1 = c[j + 1] + n[j + 1] * halfT, R0 = c[j] - n[j] * halfT, R1 = c[j + 1] - n[j + 1] * halfT;
            var nm = (n[j] + n[j + 1]).normalized; var n3 = new Vector3(nm.x, 0, nm.y);
            mb.Quad(m, P(L0, bot[j]), P(L1, bot[j + 1]), P(L1, top[j + 1]), P(L0, top[j]), n3);
            mb.Quad(m, P(R0, bot[j]), P(R1, bot[j + 1]), P(R1, top[j + 1]), P(R0, top[j]), -n3);
            mb.Quad(m, P(L0, top[j]), P(L1, top[j + 1]), P(R1, top[j + 1]), P(R0, top[j]), Vector3.up);
            if (bottom) mb.Quad(m, P(L0, bot[j]), P(L1, bot[j + 1]), P(R1, bot[j + 1]), P(R0, bot[j]), Vector3.down);
        }
        if (!caps) return;
        int e = c.Count - 1;
        var t0 = c[0] - c[1]; var t1 = c[e] - c[e - 1];
        mb.Quad(m, P(c[0] + n[0] * halfT, bot[0]), P(c[0] - n[0] * halfT, bot[0]), P(c[0] - n[0] * halfT, top[0]), P(c[0] + n[0] * halfT, top[0]), new Vector3(t0.x, 0, t0.y));
        mb.Quad(m, P(c[e] + n[e] * halfT, bot[e]), P(c[e] - n[e] * halfT, bot[e]), P(c[e] - n[e] * halfT, top[e]), P(c[e] + n[e] * halfT, top[e]), new Vector3(t1.x, 0, t1.y));
    }

    // an upright box centred at c: sx along `along`, sy tall, sz across it
    static void Box(MB mb, int m, Vector3 c, Vector2 along, float sx, float sy, float sz)
    {
        along = along.normalized; var across = new Vector2(-along.y, along.x); var c2 = new Vector2(c.x, c.z);
        Ribbon(mb, m, new List<Vector2> { c2 - along * sx * 0.5f, c2 + along * sx * 0.5f }, new List<Vector2> { across, across },
               new List<float> { c.y - sy * 0.5f, c.y - sy * 0.5f }, new List<float> { c.y + sy * 0.5f, c.y + sy * 0.5f }, sz * 0.5f, true, true);
    }

    static Material Glow(string name, Color c)
    {
        var m = Mat(name, c);
        m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 1.1f);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---- textures and materials ---------------------------------------------------------------------------------
    const string TexDir = Dir + "/Textures";
    // tints calibrated 2026-12-03: texture means measured, wall matched to the splat facade (grey limestone, not
    // orange), grass to a natural mid green (the raw leafy_grass is olive-brown and read lime under the sun)
    static readonly Color WallTint = new Color(0.93f, 0.97f, 1.04f), CopingTint = new Color(0.95f, 0.96f, 0.97f);
    static readonly Color GrassTint = new Color(0.68f, 0.86f, 0.52f), DirtTint = new Color(1.35f, 1.25f, 1.12f);
    static readonly Color RockTint = new Color(1.05f, 1.07f, 1.15f), CobbleTint = new Color(1.1f, 1.1f, 1.12f);

    static Texture2D Tex(string slug, bool normal)
    {
        string path = $"{TexDir}/{slug}_{(normal ? "nor" : "diff")}_1k.jpg";
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null)
        {
            bool dirty = false;
            if (normal && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; dirty = true; }
            if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; dirty = true; }
            if (imp.anisoLevel != 4) { imp.anisoLevel = 4; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material TexMat(string name, string slug, float sizeM, Color tint)
    {
        var m = Mat(name, tint);
        m.SetTexture("_BaseMap", Tex(slug, false));
        m.SetTexture("_BumpMap", Tex(slug, true)); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f);
        m.SetTextureScale("_BaseMap", Vector2.one * (2f / sizeM));
        m.SetFloat("_Smoothness", 0.12f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material TerrainMat()
    {
        string p = $"{MatDir}/Terrain.mat";
        var sh = Shader.Find("Landscape/TerrainBlend");
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(sh) { name = "Terrain" }; AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        m.SetTexture("_GrassTex", Tex("leafy_grass", false)); m.SetTexture("_DirtTex", Tex("grass_path_3", false));
        m.SetTexture("_RockTex", Tex("aerial_rocks_02", false)); m.SetTexture("_CobbleTex", Tex("cobblestone_05", false));
        m.SetVector("_Sizes", new Vector4(2.0f, 1.2f, 12f, 2.4f));
        m.SetVector("_Macro", new Vector4(0.28f, 40f, 0, 0)); m.SetFloat("_BlendSharpness", 0.3f);
        m.SetColor("_GrassTint", GrassTint); m.SetColor("_DirtTint", DirtTint); m.SetColor("_RockTint", RockTint); m.SetColor("_CobbleTint", CobbleTint);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---- helpers ----------------------------------------------------------------------------------------------
    // 1 m steps on [inner0, inner1], 2 m out to 300 m, then growing 15 % per step out to the radius
    static List<float> Axis(int inner0, int inner1, float radius)
    {
        var lo = new List<float>(); float s = 2f, p = inner0;
        while (p > -radius) { p -= s; lo.Add(Mathf.Max(p, -radius)); if (p < -300f) s *= 1.15f; }
        lo.Reverse();
        var ax = new List<float>(lo);
        for (int v = inner0; v <= inner1; v++) ax.Add(v);
        s = 2f; p = inner1;
        while (p < radius) { p += s; ax.Add(Mathf.Min(p, radius)); if (p > 300f) s *= 1.15f; }
        return ax;
    }

    static List<Vector2> Path(out float len)
    {
        var w = new List<Vector2>();
        for (int i = 0; i < D.path_x.Length; i++) w.Add(new Vector2(D.path_x[i], D.path_z[i]));
        var dense = new List<Vector2>();
        for (int i = 0; i < w.Count - 1; i++)
        {
            Vector2 p0 = w[Mathf.Max(i - 1, 0)], p1 = w[i], p2 = w[i + 1], p3 = w[Mathf.Min(i + 2, w.Count - 1)];
            for (int s = 0; s < 40; s++)
            {
                float t = s / 40f, t2 = t * t, t3 = t2 * t;
                dense.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
            }
        }
        dense.Add(w[w.Count - 1]);
        // resample every 0.5 m
        var res = new List<Vector2> { dense[0] }; float acc = 0; len = 0;
        for (int i = 1; i < dense.Count; i++)
        {
            float seg = Vector2.Distance(dense[i - 1], dense[i]); len += seg; acc += seg;
            while (acc >= 0.5f) { acc -= 0.5f; res.Add(Vector2.Lerp(dense[i], dense[i - 1], acc / Mathf.Max(seg, 1e-5f))); }
        }
        return res;
    }

    static float[] Smooth(float[] v, int half)
    {
        var o = new float[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            float s = 0; int n = 0;
            for (int j = Mathf.Max(0, i - half * 2); j <= Mathf.Min(v.Length - 1, i + half * 2); j++) { s += v[j]; n++; }
            o[i] = s / n;
        }
        return o;
    }

    static Material Mat(string name, Color c)
    {
        string p = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, p); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.05f); m.SetFloat("_EnvironmentReflections", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }
}
