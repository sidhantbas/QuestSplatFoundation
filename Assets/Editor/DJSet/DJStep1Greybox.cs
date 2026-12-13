#if UNITY_EDITOR
// DJ set at the temple, Step 1: layout greybox (blocks only, to check positions and scale). See CONCERT_PLAN.md.
//   Tools > DJ Set > 1 Greybox layout     copies Assets/Scenes/TempleV4_Hybrid.unity -> Assets/Scenes/TempleV4_DJSet.unity
//                                          (once; the hybrid / lab scene is never changed) and (re)builds
//                                          "06_DJ_Set (Step 1 greybox)". Re-running replaces the group.
//   Tools > DJ Set > Step 1 review renders docs/screenshots/hybrid-gates/dj1_*.png + dj1_sheet.jpg
// Positions use the measured stage (HybridStage2Blockout): deck top 1.83 (z -1.7..4.6, x +-7.6), 5 steps down to the
// apron 0.93 (z 6.1..9.0), 8 steps (tread 0.35, rise 0.179) down to the plaza -0.50 (z 11.8). +z faces the plaza.
// People are capsules (1.75 m standing, 1.25 m sitting) coloured by role; Step 3 replaces them with animated characters.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DJStep1Greybox
{
    public const string Scene = "Assets/Scenes/TempleV4_DJSet.unity";
    const string Group = "06_DJ_Set (Step 1 greybox)", MatDir = "Assets/Materials/DJSet";
    const float Deck = 1.83f, Apron = 0.93f, Plaza = -0.50f, BoothH = 0.92f;
    const int EnvLayer = 23;                                   // EnvironmentCollider (Stage 4)

    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static Material Mat(string name, Color c, Color? emit = null)
    {
        if (mats.TryGetValue(name, out var m) && m) return m;
        Directory.CreateDirectory(MatDir); var path = $"{MatDir}/grey_{name}.mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.25f);
        if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
        else m.DisableKeyword("_EMISSION");
        EditorUtility.SetDirty(m); return mats[name] = m;
    }
    static Material Black => Mat("black", new Color(0.04f, 0.04f, 0.045f));
    static Material Metal => Mat("metal", new Color(0.55f, 0.56f, 0.58f));
    static Material Wood => Mat("wood", new Color(0.45f, 0.30f, 0.18f));
    static Material Canvas => Mat("canvas", new Color(0.92f, 0.91f, 0.88f));

    static Transform Node(Transform parent, string name) { var g = new GameObject(name); g.transform.SetParent(parent, false); return g.transform; }
    static GameObject Prim(PrimitiveType t, Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool keepCollider = false)
    {
        var g = GameObject.CreatePrimitive(t); g.name = name; g.transform.SetParent(parent, false);
        g.transform.position = pos; g.transform.localScale = size; g.GetComponent<MeshRenderer>().sharedMaterial = m;
        var c = g.GetComponent<Collider>(); if (keepCollider) g.layer = EnvLayer; else Object.DestroyImmediate(c);
        return g;
    }
    // box resting on a floor height: pos = centre of the footprint at floor level
    static GameObject Box(Transform p, string n, Vector3 floor, Vector3 size, Material m, bool col = false)
        => Prim(PrimitiveType.Cube, p, n, floor + Vector3.up * size.y * 0.5f, size, m, col);
    static GameObject Pole(Transform p, string n, Vector3 floor, float h, float r, Material m)
        => Prim(PrimitiveType.Cylinder, p, n, floor + Vector3.up * h * 0.5f, new Vector3(r * 2, h * 0.5f, r * 2), m);

    static float StepY(float z)        // top of the lower flight at z (apron -> plaza)
    {
        if (z < 9f) return Apron; int i = Mathf.Clamp(Mathf.FloorToInt((z - 9f) / 0.35f), 0, 7); return Apron - 1.43f / 8f * (i + 1);
    }

    static void Person(Transform p, string n, Vector3 floor, float yaw, string role, bool sitting = false)
    {
        var col = role == "dj" ? new Color(0.95f, 0.15f, 0.65f) : role == "dancer" ? new Color(1f, 0.55f, 0.1f) : role == "sit" ? new Color(0.2f, 0.7f, 1f) : new Color(0.3f, 0.85f, 0.35f);
        var m = Mat("person_" + role, col);
        float h = sitting ? 1.25f : 1.75f;
        var root = Node(p, $"{n} [{role}]"); root.position = floor; root.rotation = Quaternion.Euler(0, yaw, 0);
        var body = Prim(PrimitiveType.Capsule, root, "body", floor + Vector3.up * h * 0.5f, new Vector3(0.45f, h * 0.5f, 0.3f), m);
        body.transform.localRotation = Quaternion.identity;
        var nose = Prim(PrimitiveType.Cube, root, "facing", Vector3.zero, new Vector3(0.12f, 0.08f, 0.14f), m);   // shows which way they face
        nose.transform.localPosition = new Vector3(0f, h - 0.15f, 0.2f);
    }

    static void Festoon(Transform p, string n, Vector3 a, Vector3 b, float sag, float spacing = 0.6f)
    {
        var t = Node(p, n); var lr = t.gameObject.AddComponent<LineRenderer>();
        int segs = Mathf.Max(8, Mathf.CeilToInt(Vector3.Distance(a, b) / spacing)); lr.positionCount = segs + 1;
        lr.widthMultiplier = 0.015f; lr.sharedMaterial = Black; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var bulb = Mat("festoon_bulb", new Color(1f, 0.85f, 0.6f), new Color(2.4f, 1.6f, 0.7f));
        for (int i = 0; i <= segs; i++)
        {
            float s = i / (float)segs; var q = Vector3.Lerp(a, b, s) + Vector3.down * sag * 4f * s * (1f - s);
            lr.SetPosition(i, q);
            if (i > 0 && i < segs) Prim(PrimitiveType.Sphere, t, "bulb", q + Vector3.down * 0.07f, Vector3.one * 0.08f, bulb);
        }
    }

    [MenuItem("Tools/DJ Set/1 Greybox layout")]
    public static string Build()
    {
        if (!File.Exists(Scene)) { EditorSceneManager.SaveOpenScenes(); if (!AssetDatabase.CopyAsset(HybridStage1Setup.HybridScene, Scene)) return "copy failed"; }
        if (EditorSceneManager.GetActiveScene().path != Scene) { EditorSceneManager.SaveOpenScenes(); EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single); }
        var scene = EditorSceneManager.GetActiveScene();
        foreach (var r in scene.GetRootGameObjects()) if (r.name == Group) Object.DestroyImmediate(r);
        var root = new GameObject(Group).transform; mats.Clear();

        // 1 DJ booth under the arch (front edge at z 3.0, DJ behind it facing the plaza)
        var booth = Node(root, "DJ booth"); var bf = new Vector3(0f, Deck, 2.6f);
        Box(booth, "booth table (front panel)", bf, new Vector3(2.4f, BoothH, 0.8f), Black, true);
        var gear = bf + new Vector3(0f, BoothH, -0.17f);                         // gear at the back edge, where the DJ can reach
        Box(booth, "deck L", gear + new Vector3(-0.40f, 0f, 0f), new Vector3(0.32f, 0.1f, 0.42f), Metal);
        Box(booth, "mixer", gear, new Vector3(0.30f, 0.1f, 0.4f), Metal);
        Box(booth, "deck R", gear + new Vector3(0.40f, 0f, 0f), new Vector3(0.32f, 0.1f, 0.42f), Metal);
        var lap = Box(booth, "laptop on stand", gear + new Vector3(0.82f, 0f, 0.1f), new Vector3(0.30f, 0.22f, 0.25f), Mat("laptop", new Color(0.7f, 0.7f, 0.72f)));
        lap.transform.rotation = Quaternion.Euler(-20f, 0f, 0f);
        Box(booth, "booth light strip (front edge)", bf + new Vector3(0f, BoothH - 0.08f, 0.41f), new Vector3(2.3f, 0.04f, 0.02f), Mat("booth_led", Color.white, new Color(0.6f, 0.2f, 1.6f)));

        // 2 LED panel wall behind the DJ
        var led = Node(root, "LED wall");
        Box(led, "LED panel 4 x 2.25 m", new Vector3(0f, Deck + 0.35f, 0.4f), new Vector3(4f, 2.25f, 0.12f), Mat("led_screen", new Color(0.1f, 0.05f, 0.2f), new Color(0.5f, 0.15f, 1.2f)));
        Box(led, "LED stand base", new Vector3(0f, Deck, 0.4f), new Vector3(4.2f, 0.35f, 0.6f), Black);

        // 3 sound: sub + pole + top at both front corners of the deck
        var snd = Node(root, "Sound");
        foreach (var sx in new[] { -1f, 1f })
        {
            var f = new Vector3(5.6f * sx, Deck, 3.9f); string s = sx < 0 ? "L" : "R";
            Box(snd, $"sub {s}", f, new Vector3(0.55f, 0.6f, 0.65f), Black, true);
            Pole(snd, $"speaker pole {s}", f + Vector3.up * 0.6f, 1.0f, 0.02f, Metal);
            var top = Box(snd, $"top speaker {s}", f + Vector3.up * 1.6f, new Vector3(0.4f, 0.65f, 0.38f), Black);
            top.transform.rotation = Quaternion.Euler(0f, -12f * sx, 0f);                  // toed in towards the plaza centre
        }

        // 4 lights: two T-bar stands + uplights at the arch piers + haze machine
        var lit = Node(root, "Lights");
        foreach (var sx in new[] { -1f, 1f })
        {
            var f = new Vector3(3.6f * sx, Deck, 3.6f); string s = sx < 0 ? "L" : "R";
            Pole(lit, $"T-bar stand {s}", f, 2.8f, 0.025f, Metal);
            Box(lit, $"T-bar {s}", f + Vector3.up * 2.8f, new Vector3(1.2f, 0.05f, 0.05f), Metal);
            foreach (var dx in new[] { -0.45f, 0.45f })
                Box(lit, $"moving head {s}", f + new Vector3(dx, 2.6f, 0f), new Vector3(0.2f, 0.2f, 0.2f), Mat("fixture", new Color(0.08f, 0.08f, 0.08f), new Color(0.2f, 0.5f, 1.4f)));
            Box(lit, $"pier uplight {s}", new Vector3(7.4f * sx, Deck, 4.3f), new Vector3(0.25f, 0.2f, 0.25f), Mat("uplight", new Color(0.1f, 0.1f, 0.1f), new Color(1.5f, 0.4f, 0.9f)));
        }
        Box(lit, "haze machine", new Vector3(-2.6f, Deck, 0.9f), new Vector3(0.5f, 0.3f, 0.3f), Black);

        // 5 flight cases + cable run
        var cases = Node(root, "Flight cases");
        Box(cases, "case 1", new Vector3(-4.6f, Deck, 1.2f), new Vector3(1.0f, 0.7f, 0.6f), Black, true);
        Box(cases, "case 2 (stacked)", new Vector3(-4.6f, Deck + 0.7f, 1.2f), new Vector3(0.8f, 0.5f, 0.55f), Black);
        Box(cases, "case 3", new Vector3(4.8f, Deck, 1.0f), new Vector3(1.2f, 0.8f, 0.7f), Black, true);

        // 6 festoon string lights: plaza lamps -> arch piers, and lamp to lamp across the plaza
        var fes = Node(root, "Festoon lights");
        var lampL = new Vector3(-9f, 3.3f, 15f); var lampR = new Vector3(9f, 3.3f, 15f);
        Festoon(fes, "festoon L (lamp -> pier)", lampL, new Vector3(-8.2f, 4.6f, 4.8f), 0.6f);
        Festoon(fes, "festoon R (lamp -> pier)", lampR, new Vector3(8.2f, 4.6f, 4.8f), 0.6f);
        Festoon(fes, "festoon across (lamp -> lamp)", lampL, lampR, 1.0f);

        // 7 bar: gazebo with a counter at the plaza left, facing the stage side
        var bar = Node(root, "Bar gazebo"); var bc = new Vector3(-14f, Plaza, 16f);
        foreach (var c in new[] { new Vector2(-1.5f, -1.5f), new Vector2(1.5f, -1.5f), new Vector2(-1.5f, 1.5f), new Vector2(1.5f, 1.5f) })
            Pole(bar, "gazebo leg", bc + new Vector3(c.x, 0f, c.y), 2.4f, 0.03f, Metal);
        var roof = Prim(PrimitiveType.Cube, bar, "gazebo roof (3 x 3 m)", bc + Vector3.up * 2.55f, new Vector3(3.1f, 0.3f, 3.1f), Canvas);
        Box(bar, "bar counter", bc + new Vector3(0f, 0f, -0.6f), new Vector3(2.2f, 1.1f, 0.6f), Wood, true);
        Box(bar, "drinks cooler", bc + new Vector3(0.9f, 0f, 0.8f), new Vector3(0.7f, 0.85f, 0.5f), Mat("cooler", new Color(0.15f, 0.35f, 0.75f)));
        Box(bar, "high table 1", new Vector3(-10.5f, Plaza, 17.5f), new Vector3(0.6f, 1.1f, 0.6f), Wood, true);
        Box(bar, "high table 2", new Vector3(-11.5f, Plaza, 19.5f), new Vector3(0.6f, 1.1f, 0.6f), Wood, true);

        // 8 food truck (optional) at the plaza right, serving window towards the plaza centre (-x)
        var truck = Node(root, "Food truck (optional)"); var tc = new Vector3(18f, Plaza, 18f);
        Box(truck, "truck body 6 x 2.4 x 3 m", tc + Vector3.up * 0.4f, new Vector3(2.4f, 2.6f, 6f), Mat("truck", new Color(0.95f, 0.75f, 0.2f)), true);
        Box(truck, "serving window", tc + new Vector3(-1.21f, 1.5f, 0.5f), new Vector3(0.02f, 1.0f, 2.4f), Black);
        foreach (var wz in new[] { -2.2f, 2.0f }) foreach (var wx in new[] { -1.0f, 1.0f })
            Prim(PrimitiveType.Cylinder, truck, "wheel", tc + new Vector3(wx, 0.4f, wz), new Vector3(0.8f, 0.12f, 0.8f), Black).transform.rotation = Quaternion.Euler(0, 0, 90);

        // 9 people (9): DJ, 5 dancers on the apron, 2 sitting on the lower steps, 1 at the bar
        var ppl = Node(root, "People (placeholders)");
        if (!GameObject.Find("DJ (Tripo)")) Person(ppl, "DJ", new Vector3(0f, Deck, 2.0f), 0f, "dj");   // the real DJ replaces the placeholder
        var dancers = new[] { new Vector2(-2.6f, 7.1f), new Vector2(-0.9f, 7.8f), new Vector2(1.1f, 7.0f), new Vector2(2.7f, 7.9f), new Vector2(0.2f, 8.6f) };
        for (int i = 0; i < dancers.Length; i++)
        { var d = dancers[i]; float yaw = 180f + Mathf.Atan2(d.x, 8f - d.y) * Mathf.Rad2Deg * 0.5f + (i % 2 == 0 ? 15f : -15f); Person(ppl, $"dancer {i + 1}", new Vector3(d.x, Apron, d.y), yaw, "dancer"); }
        Person(ppl, "sitting 1", new Vector3(-5.6f, StepY(10.4f), 10.4f), 0f, "sit", true);
        Person(ppl, "sitting 2", new Vector3(5.2f, StepY(10.75f), 10.75f), -10f, "sit", true);
        Person(ppl, "at the bar", new Vector3(-14f, Plaza, 14.6f), 180f, "bar");

        Physics.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        int n = root.GetComponentsInChildren<MeshRenderer>().Length;
        return $"{Scene}: '{Group}' built, {n} blocks (booth, LED wall, 2 speaker stacks, 2 light stands + 2 uplights, 3 cases, 3 festoon lines, bar gazebo, food truck, 9 people)";
    }

    [MenuItem("Tools/DJ Set/Step 1 review renders")]
    public static string Review()
    {
        Directory.CreateDirectory("docs/screenshots/hybrid-gates");
        var splat = Object.FindAnyObjectByType<GaussianSplatting.Runtime.GaussianSplatRenderer>();
        if (splat && (splat.isLoading || splat.splatCount == 0)) return "splat still loading: run again in a few seconds";
        var camGo = new GameObject("dj cam") { hideFlags = HideFlags.DontSave }; var cam = camGo.AddComponent<Camera>();
        cam.farClipPlane = 600; cam.nearClipPlane = 0.05f; cam.fieldOfView = 70; var rt = new RenderTexture(1200, 700, 24); cam.targetTexture = rt;
        var tex = new Texture2D(1200, 700, TextureFormat.RGB24, false);
        var views = new (Vector3 pos, Vector3 look, string n)[] {
            (new Vector3(0f, 1.6f, 19f), new Vector3(0f, 2.6f, 4f), "plaza_eye"),
            (new Vector3(2.5f, 1.6f, 12.5f), new Vector3(0f, 2.6f, 3f), "near_steps"),
            (new Vector3(-16f, 9f, 24f), new Vector3(-2f, 1f, 8f), "overview"),
            (new Vector3(0.0f, Deck + 1.62f, 2.25f), new Vector3(0f, 1.0f, 14f), "dj_view") };
        foreach (var v in views)
        {
            camGo.transform.position = v.pos; camGo.transform.LookAt(v.look);
            for (int i = 0; i < 3; i++) cam.Render();
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1200, 700), 0, 0);
            File.WriteAllBytes($"docs/screenshots/hybrid-gates/dj1_{v.n}.png", tex.EncodeToPNG());
        }
        Object.DestroyImmediate(tex); RenderTexture.active = null; cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(camGo);
        return "docs/screenshots/hybrid-gates/dj1_{plaza_eye,near_steps,overview,dj_view}.png";
    }
}
#endif
