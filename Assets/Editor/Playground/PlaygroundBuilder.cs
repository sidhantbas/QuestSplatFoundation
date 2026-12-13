// Builds the playground around the temple from the planner's layout (Assets/Playground/layout.json).
//   Menu: Tools > Playground > Build from layout   (or CLI: unity command script eval 'return PlaygroundBuilder.Build();')
// Re-runnable: replaces the "Playground" object in the open Temple scene each time.
//  - captured assets (Assets/Playground/Assets/<asset>/<asset>.asset.json): parent at the layout position/yaw on the
//    ground, child "splat" with the asset's normalisation transform (upright, base at 0, metres, front +Z) and a
//    GaussianSplatRenderer on the Quest copy (<asset>_quest.ply) when present
//  - planned assets: a placeholder box/cylinder with the catalog footprint and height, tinted by kind
//  - y of every item comes from Assets/Playground/ground_height.json (ground of the temple capture, bilinear)
//  - the XR Origin moves to xr_start
using System.Collections.Generic;
using System.IO;
using GaussianSplatting.Runtime;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlaygroundBuilder
{
    [System.Serializable] class Start { public float x, z, yaw_deg; }
    [System.Serializable] class Item { public string id, asset; public float x, z, yaw_deg, scale = 1; }
    [System.Serializable] class Layout { public Start xr_start; public Item[] items; }
    [System.Serializable] class Manifest { public string splat, splat_quest; public float[] local_position, local_rotation_euler_deg, local_scale; }
    [System.Serializable] class Ground { public float x0, z0, step; public int cols, rows; public float[] flat, meshFlat; }

    const string Root = "Assets/Playground";
    // planned placeholders: footprint w x l, height h (metres), colour; same catalog as the planner page
    static readonly Dictionary<string, (float w, float l, float h, Color c, bool round)> Planned = new()
    {
        {"bench", (1.8f, 0.6f, 0.85f, new Color(0.50f, 0.64f, 0.42f), false)},
        {"tree", (5f, 5f, 8f, new Color(0.31f, 0.54f, 0.29f), true)},
        {"lamp", (0.5f, 0.5f, 4f, new Color(0.88f, 0.77f, 0.42f), true)},
        {"kiosk", (3f, 3f, 3f, new Color(0.79f, 0.55f, 0.35f), false)},
        {"sculpture", (1.5f, 1.5f, 2.5f, new Color(0.71f, 0.54f, 0.82f), false)},
        {"sign", (1.2f, 0.3f, 2f, new Color(0.82f, 0.84f, 0.86f), false)},
        {"viewpoint", (1f, 1f, 0.05f, new Color(1f, 0.62f, 0.37f), true)},
    };

    [MenuItem("Tools/Playground/Build from layout")]
    static void BuildMenu() => Debug.Log(Build());

    // Planner page: "Copy layout" -> in Unity: Tools > Playground > Build from clipboard (saves layout.json, then builds)
    [MenuItem("Tools/Playground/Build from clipboard")]
    static void BuildFromClipboard()
    {
        string txt = EditorGUIUtility.systemCopyBuffer;
        if (string.IsNullOrWhiteSpace(txt) || !txt.Contains("\"items\"") || !txt.Contains("\"xr_start\""))
        {
            Debug.LogError("The clipboard does not hold a playground layout. In the planner, press Copy layout first.");
            return;
        }
        File.WriteAllText($"{Root}/layout.json", txt);
        AssetDatabase.ImportAsset($"{Root}/layout.json");
        Debug.Log(Build());
    }

    public static string Build()
    {
        var layout = JsonUtility.FromJson<Layout>(File.ReadAllText($"{Root}/layout.json"));
        var ground = LoadGround($"{Root}/ground_height.json");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/Temple.unity") scene = EditorSceneManager.OpenScene("Assets/Scenes/Temple.unity");
        var old = GameObject.Find("Playground");
        if (old) Object.DestroyImmediate(old);
        var root = new GameObject("Playground");
        var log = new System.Text.StringBuilder();
        var mats = new Dictionary<string, Material>();
        if (ground != null)
        {
            var groundGo = BuildGround(root.transform, ground);
            log.AppendLine($"ground: {ground.cols}x{ground.rows} grid at {ground.step} m + skirt to 250 m, paving texture {PavingTex}");
            if (GameObject.Find("Landscape"))   // the hill blockout (Tools > Landscape) contains this ground
            { groundGo.SetActive(false); log.AppendLine("ground disabled: the Landscape hill replaces it"); }
            var oldPlane = GameObject.Find("PlazaMeshPlane (ProBuilder)");
            if (oldPlane) { oldPlane.SetActive(false); log.AppendLine("ProBuilder test plane disabled (the ground replaces it)"); }
        }
        foreach (var it in layout.items)
        {
            float y = Height(ground, it.x, it.z);
            var go = new GameObject(it.id);
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(new Vector3(it.x, y, it.z), Quaternion.Euler(0, it.yaw_deg, 0));
            go.transform.localScale = Vector3.one * (it.scale <= 0 ? 1 : it.scale);
            string man = $"{Root}/Assets/{it.asset}/{it.asset}.asset.json";
            if (File.Exists(man))
            {
                var m = JsonUtility.FromJson<Manifest>(File.ReadAllText(man));
                var child = new GameObject("splat");
                child.transform.SetParent(go.transform, false);
                child.transform.localPosition = V(m.local_position);
                child.transform.localRotation = Quaternion.Euler(V(m.local_rotation_euler_deg));
                child.transform.localScale = V(m.local_scale);
                var r = child.AddComponent<GaussianSplatRenderer>();
                string file = !string.IsNullOrEmpty(m.splat_quest) && File.Exists($"{Root}/Assets/{it.asset}/{m.splat_quest}") ? m.splat_quest : m.splat;
                r.m_SourcePath = $"{Root}/Assets/{it.asset}/{file}";
                log.AppendLine($"{it.id}: captured {it.asset} ({file}) at ({it.x:F1}, {y:F2}, {it.z:F1}) yaw {it.yaw_deg}");
            }
            else if (Planned.TryGetValue(it.asset, out var p))
            {
                var box = GameObject.CreatePrimitive(p.round ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                box.name = $"placeholder ({it.asset})";
                Object.DestroyImmediate(box.GetComponent<Collider>());
                box.transform.SetParent(go.transform, false);
                box.transform.localScale = p.round ? new Vector3(p.w, p.h / 2, p.l) : new Vector3(p.w, p.h, p.l);
                box.transform.localPosition = new Vector3(0, p.h / 2, 0);
                if (!mats.TryGetValue(it.asset, out var mat))
                {
                    mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = $"placeholder_{it.asset}" };
                    mat.SetColor("_BaseColor", p.c);
                    mats[it.asset] = mat;
                }
                box.GetComponent<MeshRenderer>().sharedMaterial = mat;
                log.AppendLine($"{it.id}: planned {it.asset} placeholder at ({it.x:F1}, {y:F2}, {it.z:F1})");
            }
            else log.AppendLine($"{it.id}: unknown asset '{it.asset}', left empty");
        }
        // placeholder materials as assets so the scene keeps them
        Directory.CreateDirectory($"{Root}/Materials");
        foreach (var kv in mats)
        {
            string path = $"{Root}/Materials/{kv.Value.name}.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(kv.Value, path);
        }
        var origin = Object.FindFirstObjectByType<XROrigin>();
        if (origin != null && layout.xr_start != null)
        {
            var s = layout.xr_start;
            origin.transform.SetPositionAndRotation(new Vector3(s.x, Height(ground, s.x, s.z), s.z), Quaternion.Euler(0, s.yaw_deg, 0));
            log.AppendLine($"XR Origin -> ({s.x:F1}, {origin.transform.position.y:F2}, {s.z:F1}) yaw {s.yaw_deg}");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    static Ground LoadGround(string path)
    {
        if (!File.Exists(path)) return null;
        string txt = File.ReadAllText(path);
        var g = JsonUtility.FromJson<Ground>(txt);
        g.flat = ParseGrid(txt, "\"heights\"");
        g.meshFlat = txt.Contains("\"mesh_heights\"") ? ParseGrid(txt, "\"mesh_heights\"") : g.flat;
        return g;
    }

    // JsonUtility cannot read nested arrays: parse "key": [[...],[...]] by hand into a flat row-major array
    static float[] ParseGrid(string txt, string key)
    {
        int i = txt.IndexOf(key);
        int a = txt.IndexOf('[', i), depth = 0, b = a;
        for (; b < txt.Length; b++) { if (txt[b] == '[') depth++; else if (txt[b] == ']' && --depth == 0) break; }
        var nums = txt.Substring(a, b - a + 1).Replace("[", " ").Replace("]", " ").Split(',');
        var f = new float[nums.Length];
        for (int k = 0; k < nums.Length; k++) f[k] = float.Parse(nums[k].Trim(), System.Globalization.CultureInfo.InvariantCulture);
        return f;
    }

    // Clean ground: a mesh on the smoothed ground grid (always a little under the splat floor), paving texture from a
    // real photo of the plaza (2 m tiles), plus a flat skirt out to 250 m so there is no visible edge.
    static GameObject BuildGround(Transform parent, Ground g)
    {
        int C = g.cols, R = g.rows;
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int r = 0; r < R; r++)
            for (int c = 0; c < C; c++)
            {
                var p = new Vector3(g.x0 + c * g.step, g.meshFlat[r * C + c], g.z0 + r * g.step);
                verts.Add(p); uvs.Add(new Vector2(p.x, p.z) / TileM);
            }
        for (int r = 0; r < R - 1; r++)
            for (int c = 0; c < C - 1; c++)
            {
                int i = r * C + c;
                tris.AddRange(new[] { i, i + C, i + 1, i + 1, i + C, i + C + 1 });
            }
        // skirt: one ring of vertices at 250 m, joined to the grid border
        float edgeY = 0; int n = 0;
        var border = new List<int>();
        for (int c = 0; c < C; c++) border.Add(c);
        for (int r = 1; r < R; r++) border.Add(r * C + C - 1);
        for (int c = C - 2; c >= 0; c--) border.Add((R - 1) * C + c);
        for (int r = R - 2; r >= 1; r--) border.Add(r * C);
        foreach (int i in border) { edgeY += verts[i].y; n++; }
        edgeY /= n;
        int ringStart = verts.Count;
        foreach (int i in border)
        {
            var d = new Vector3(verts[i].x, 0, verts[i].z);
            var far = d.normalized * 250f; far.y = edgeY - 0.05f;
            verts.Add(far); uvs.Add(new Vector2(far.x, far.z) / TileM);
        }
        for (int k = 0; k < border.Count; k++)
        {
            int a = border[k], b = border[(k + 1) % border.Count], fa = ringStart + k, fb = ringStart + (k + 1) % border.Count;
            tris.AddRange(new[] { a, b, fa, b, fb, fa });
        }
        var mesh = new Mesh { name = "PlaygroundGround", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        // make every triangle face up (winding is checked against +Y)
        var t = mesh.triangles;
        for (int k = 0; k < t.Length; k += 3)
        {
            var nrm = Vector3.Cross(verts[t[k + 1]] - verts[t[k]], verts[t[k + 2]] - verts[t[k]]);
            if (nrm.y < 0) { (t[k + 1], t[k + 2]) = (t[k + 2], t[k + 1]); }
        }
        mesh.triangles = t;
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        Directory.CreateDirectory($"{Root}/Generated");
        string mp = $"{Root}/Generated/PlaygroundGround.asset";
        AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
        var go = new GameObject("Ground (clean paving)");
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        string matPath = $"{Root}/Materials/Paving.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            Directory.CreateDirectory($"{Root}/Materials");
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Paving" };
            AssetDatabase.CreateAsset(mat, matPath);
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PavingTex);
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", PavingTint);
        mat.SetFloat("_Smoothness", 0.08f);
        EditorUtility.SetDirty(mat);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
        return go;
    }

    const float TileM = 2f;
    const string PavingTex = Root + "/Textures/paving_raw0616.png";
    // the texture's mean is sRGB (160, 158, 151); the plaza's median paving in the photos is (106, 107, 102)
    static readonly Color PavingTint = new Color(0.97f, 0.95f, 0.91f);   // warmed against the blue sky to match the sandstone splat floor

    static float Height(Ground g, float x, float z)
    {
        if (g == null) return 0;
        float c = Mathf.Clamp((x - g.x0) / g.step, 0, g.cols - 1.001f), r = Mathf.Clamp((z - g.z0) / g.step, 0, g.rows - 1.001f);
        int c0 = (int)c, r0 = (int)r; float fc = c - c0, fr = r - r0;
        float h(int rr, int cc) => g.meshFlat[rr * g.cols + cc] + 0.05f;   // stand on the visible ground (mesh is 5 cm under the floor)
        return Mathf.Lerp(Mathf.Lerp(h(r0, c0), h(r0, c0 + 1), fc), Mathf.Lerp(h(r0 + 1, c0), h(r0 + 1, c0 + 1), fc), fr);
    }

    static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);
}
