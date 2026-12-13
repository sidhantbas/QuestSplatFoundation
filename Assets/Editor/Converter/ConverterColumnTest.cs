// Converter test (branch converter-column-test) on ONE temple column. Three modes, all instant:
//   Original     the shipped splat
//   Splat + core the shipped splat stays the visible column; a closed mesh that follows the splat's own outline
//                (base, tapered shaft, capital), inset a few cm, sits inside it with the baked colour
//   Replacement  first test: the shaft's splats hidden and a textured cylinder in their place
// Shortcuts (Mac: Shift+Option):  Shift+Alt+M  original <-> splat + core
//                                 Shift+Alt+N  core inset 3 -> 8 -> 15 cm
//   Tools > Converter > Show replacement mesh (first test);  Tools > Converter > Go to view > 1-6
// Meshes, textures and placement come from ~/SplatData/temple/scripts/converter_column.py (converter/ folder).
// No .ply is edited: Replacement uses an editor-only second renderer that loads converter/temple_minus_column_01.ply
// by absolute path (never saved into the scene). Saving always writes the Original state, then restores the view.
using System.IO;
using GaussianSplatting.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ConverterColumnTest
{
    // Save guard: Replacement sets the Temple's opacity to 0 and every mode toggles test meshes. Whatever is on
    // screen, the scene is written in the Original state, then the on-screen mode is put back.
    static ConverterColumnTest()
    {
        EditorSceneManager.sceneSaving += (scene, path) =>
        {
            if (!GameObject.Find("Temple")) return;
            s_SavedMode = s_Mode; ApplyState(Mode.Original);
        };
        EditorSceneManager.sceneSaved += scene => { if (s_SavedMode != Mode.Original) { var m = s_SavedMode; EditorApplication.delayCall += () => Apply(m); } };
        // Play mode drops the editor-only temple copy (Replacement mode): enter Play in the original state, restore after
        s_Mode = (Mode)SessionState.GetInt("ConverterColumnTest.mode", 0); s_Inset = SessionState.GetInt("ConverterColumnTest.inset", 1);
        EditorApplication.playModeStateChanged += st =>
        {
            if (st == PlayModeStateChange.ExitingEditMode && s_Mode != Mode.Original && GameObject.Find("Temple")) ApplyState(Mode.Original);
            else if (st == PlayModeStateChange.EnteredEditMode && s_Mode != Mode.Original) { var m = s_Mode; EditorApplication.delayCall += () => Apply(m); }
        };
    }
    public enum Mode { Original, Core, Replacement }
    static Mode s_Mode = Mode.Original, s_SavedMode = Mode.Original;
    static readonly int[] Insets = { 3, 8, 15 };
    static int s_Inset = 1;
    static string CoreName(int cm) => $"Converter test: column_01 core inside splat ({cm} cm inset)";

    const string Dir = "Assets/Converter";
    const string Original = "Assets/Splats/Temple/temple_core_deblob_top4_backstage_vrclean.ply";
    const string ObjectName = "Converter test: column_01 (mesh)";
    static string Home => System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
    static string ConverterDir => Path.Combine(Home, "SplatData/temple/converter");
    static string HolePly => Path.Combine(ConverterDir, "temple_minus_column_01.ply");

    [System.Serializable] class Place { public float[] position; public float[] rotation_xyzw; public float radius_m; public float height_m; }

    public static string Setup()
    {
        string png = $"{Dir}/column_01_albedo.png", obj = $"{Dir}/column_01.obj";
        AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate); AssetDatabase.ImportAsset(obj, ImportAssetOptions.ForceUpdate);
        var ti = (TextureImporter)AssetImporter.GetAtPath(png);
        ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.maxTextureSize = 2048; ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;
        ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.anisoLevel = 4; ti.SaveAndReimport();
        var mi = (ModelImporter)AssetImporter.GetAtPath(obj);
        mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false; mi.globalScale = 1f; mi.useFileScale = false;
        mi.importNormals = ModelImporterNormals.Import; mi.isReadable = false; mi.SaveAndReimport();

        string matPath = $"{Dir}/column_01_unlit.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "column_01_unlit" }; AssetDatabase.CreateAsset(mat, matPath); }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png)); mat.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(mat);

        var place = JsonUtility.FromJson<Place>(File.ReadAllText(Path.Combine(ConverterDir, "column_01_place.json")));
        var old = GameObject.Find(ObjectName); if (old) Object.DestroyImmediate(old);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(obj));
        go.name = ObjectName;
        go.transform.SetPositionAndRotation(new Vector3(place.position[0], place.position[1], place.position[2]),
            new Quaternion(place.rotation_xyzw[0], place.rotation_xyzw[1], place.rotation_xyzw[2], place.rotation_xyzw[3]));
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
        { r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
        var mf = go.GetComponentInChildren<MeshFilter>();
        var b = mf.sharedMesh.bounds; var top = go.transform.TransformPoint(new Vector3(0, place.height_m, 0));
        // vertex with uv (0,0) should sit at local (+r, 0, 0): checks the OBJ handedness round trip
        var m = mf.sharedMesh; Vector3 v00 = Vector3.zero;
        var uvs = m.uv; var vs = m.vertices;
        for (int i = 0; i < uvs.Length; i++) if (uvs[i].sqrMagnitude < 1e-8f) { v00 = vs[i]; break; }
        go.SetActive(false);
        EditorSceneManager.MarkSceneDirty(go.scene);
        return $"mesh bounds {b.min:F3}..{b.max:F3}; top centre {top:F4}; uv(0,0) vertex {v00:F3}; tris {m.triangles.Length / 3}";
    }

    static GaussianSplatRenderer Temple => GameObject.Find("Temple").GetComponent<GaussianSplatRenderer>();
    const string HoleName = "Converter test: temple minus column_01 (editor only, not saved)";

    // Instant A/B: a second renderer holds the temple copy without the column. It is loaded once and never saved
    // (HideFlags.DontSave), so the scene and the shipped Temple keep their .ply. Switching only swaps opacity.
    static GaussianSplatRenderer EnsureHoleRenderer()
    {
        var t = Temple;
        var go = FindInactive(HoleName);
        if (!go)
        {
            go = new GameObject(HoleName) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(t.transform.parent, false);
            go.transform.localPosition = t.transform.localPosition; go.transform.localRotation = t.transform.localRotation;
            go.transform.localScale = t.transform.localScale;
            var r = go.AddComponent<GaussianSplatRenderer>();
            r.m_SplatScale = t.m_SplatScale; r.m_SHOrder = t.m_SHOrder; r.m_OpacityScale = 0f;
            r.m_SourcePath = HolePly; r.Reload();
        }
        return go.GetComponent<GaussianSplatRenderer>();
    }

    public static bool IsLoading => Temple.isLoading || EnsureHoleRenderer().isLoading;

    public static string SetupCores()
    {
        string png = $"{Dir}/column_01_core_albedo.png";
        AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
        var ti = (TextureImporter)AssetImporter.GetAtPath(png);
        ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.maxTextureSize = 2048; ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;
        ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.anisoLevel = 4; ti.SaveAndReimport();
        string matPath = $"{Dir}/column_01_core_unlit.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "column_01_core_unlit" }; AssetDatabase.CreateAsset(mat, matPath); }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png)); mat.SetColor("_BaseColor", Color.white); EditorUtility.SetDirty(mat);
        var sb = new System.Text.StringBuilder();
        foreach (int cm in Insets)
        {
            string obj = $"{Dir}/column_01_core{cm:00}.obj";
            AssetDatabase.ImportAsset(obj, ImportAssetOptions.ForceUpdate);
            var mi = (ModelImporter)AssetImporter.GetAtPath(obj);
            mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false; mi.globalScale = 1f; mi.useFileScale = false;
            mi.importNormals = ModelImporterNormals.Calculate; mi.SaveAndReimport();
            var place = JsonUtility.FromJson<Place>(File.ReadAllText(Path.Combine(ConverterDir, $"column_01_core{cm:00}_place.json")));
            var old = FindInactive(CoreName(cm)); if (old) Object.DestroyImmediate(old);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(obj));
            go.name = CoreName(cm);
            go.transform.SetPositionAndRotation(new Vector3(place.position[0], place.position[1], place.position[2]),
                new Quaternion(place.rotation_xyzw[0], place.rotation_xyzw[1], place.rotation_xyzw[2], place.rotation_xyzw[3]));
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            { r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            var b = go.GetComponentInChildren<MeshRenderer>().bounds;
            go.SetActive(false);
            sb.Append($"core {cm} cm: world bounds {b.min:F2}..{b.max:F2}; ");
        }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        return sb.ToString();
    }

    // sets the objects for a mode without touching s_Mode (used by the save guard too)
    static void ApplyState(Mode m)
    {
        var t = Temple;
        // undo the older path-swap mode; the structured v3 copy is a deliberate scene default (RoofCaps.MakeDefault), kept
        if (t.m_SourcePath != Original && !t.m_SourcePath.Contains("temple_structured_v3"))   /* also the StreamingAssets copy */ { t.m_SourcePath = Original; t.Reload(); }
        var holeGo = FindInactive(HoleName);
        GaussianSplatRenderer hole = m == Mode.Replacement ? EnsureHoleRenderer() : (holeGo ? holeGo.GetComponent<GaussianSplatRenderer>() : null);
        t.m_OpacityScale = m == Mode.Replacement ? 0f : 1f;
        if (hole) hole.m_OpacityScale = m == Mode.Replacement ? 1f : 0f;
        var rep = FindInactive(ObjectName); if (rep) rep.SetActive(m == Mode.Replacement);
        for (int i = 0; i < Insets.Length; i++) { var c = FindInactive(CoreName(Insets[i])); if (c) c.SetActive(m == Mode.Core && i == s_Inset); }
        t.InvalidateTemporalHistory(); SceneView.RepaintAll(); UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
    }

    public static string Apply(Mode m)
    {
        s_Mode = m; SessionState.SetInt("ConverterColumnTest.mode", (int)m); SessionState.SetInt("ConverterColumnTest.inset", s_Inset); ApplyState(m);
        var holeGo = FindInactive(HoleName);
        bool loading = m == Mode.Replacement && holeGo && holeGo.GetComponent<GaussianSplatRenderer>().isLoading;
        string label = m == Mode.Original ? "ORIGINAL splat" : m == Mode.Core ? $"SPLAT + CORE ({Insets[s_Inset]} cm inset)" : "REPLACEMENT mesh (first test)";
        return label + (loading ? " - temple copy still loading, give it a few seconds" : "");
    }

    public static string SetMode(bool meshVersion) => Apply(meshVersion ? Mode.Replacement : Mode.Original);
    public static string SetCore(int insetIndex) { s_Inset = insetIndex; return Apply(Mode.Core); }

    static void Notify(string msg) { Debug.Log(msg); SceneView.lastActiveSceneView?.ShowNotification(new GUIContent(msg), 1.5); }
    [MenuItem("Tools/Converter/Toggle original vs splat + core #&m")]
    static void MenuToggle() => Notify(Apply(s_Mode == Mode.Core ? Mode.Original : Mode.Core));
    [MenuItem("Tools/Converter/Next core inset (3, 8, 15 cm) #&n")]
    static void MenuInset() { s_Inset = (s_Inset + 1) % Insets.Length; Notify(Apply(Mode.Core)); }
    [MenuItem("Tools/Converter/Show replacement mesh (first test)")]
    static void MenuReplacement() => Notify(Apply(Mode.Replacement));
    [MenuItem("Tools/Converter/Show original")]
    static void MenuOriginal() => Notify(Apply(Mode.Original));

    static void GoTo(int i)
    {
        var sv = SceneView.lastActiveSceneView; if (!sv) return;
        var place = JsonUtility.FromJson<Place>(File.ReadAllText(Path.Combine(ConverterDir, "column_01_place.json")));
        var basePos = new Vector3(place.position[0], place.position[1], place.position[2]);
        var rot = new Quaternion(place.rotation_xyzw[0], place.rotation_xyzw[1], place.rotation_xyzw[2], place.rotation_xyzw[3]);
        var mid = basePos + rot * new Vector3(0, place.height_m * 0.5f, 0);
        var v = Views[i]; float y = 1.6f;
        if (Physics.Raycast(new Vector3(v.x, v.rayFrom, v.z), Vector3.down, out var hit, 60f)) y = hit.point.y + 1.6f;
        var tmp = new GameObject("tmp") { hideFlags = HideFlags.HideAndDontSave };
        tmp.transform.position = new Vector3(v.x, y, v.z); tmp.transform.LookAt(mid);
        sv.cameraSettings.fieldOfView = v.fov; sv.AlignViewToObject(tmp.transform); Object.DestroyImmediate(tmp);
        sv.ShowNotification(new GUIContent($"{v.name} ({Vector3.Distance(new Vector3(v.x, y, v.z), mid):F0} m) - Shift+Alt+M toggles splat/mesh"), 2);
    }
    [MenuItem("Tools/Converter/Go to view/1 Far terrace right")] static void G0() => GoTo(0);
    [MenuItem("Tools/Converter/Go to view/2 Far terrace left")] static void G1() => GoTo(1);
    [MenuItem("Tools/Converter/Go to view/3 Mid front")] static void G2() => GoTo(2);
    [MenuItem("Tools/Converter/Go to view/4 Mid left")] static void G3() => GoTo(3);
    [MenuItem("Tools/Converter/Go to view/5 Close front")] static void G4() => GoTo(4);
    [MenuItem("Tools/Converter/Go to view/6 Inside the colonnade")] static void G5() => GoTo(5);
    public static void GoToView(int i) => GoTo(i);

    static GameObject FindInactive(string name)
    {
        foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            if (go.name == name && go.scene.IsValid()) return go;
        return null;
    }


    // 6 judge viewpoints: eye 1.6 m above the floor under each point; all look at the shaft's middle
    static readonly (string name, float x, float z, float rayFrom, float fov)[] Views =
    {
        ("far_terrace_right", -8f, 34f, 30f, 50f), ("far_terrace_left", -38f, 30f, 30f, 50f),
        ("mid_front", -17f, 15f, 30f, 55f), ("mid_left", -29f, 13f, 30f, 55f),
        ("close_front", -20.3f, 7.2f, 30f, 70f), ("close_inside_colonnade", -23.6f, 0.6f, 6f, 75f),
    };

    public static string Capture(string suffix, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var place = JsonUtility.FromJson<Place>(File.ReadAllText(Path.Combine(ConverterDir, "column_01_place.json")));
        var basePos = new Vector3(place.position[0], place.position[1], place.position[2]);
        var rot = new Quaternion(place.rotation_xyzw[0], place.rotation_xyzw[1], place.rotation_xyzw[2], place.rotation_xyzw[3]);
        var mid = basePos + rot * new Vector3(0, place.height_m * 0.5f, 0);
        var go = new GameObject("TmpJudgeCam"); var cam = go.AddComponent<Camera>();
        cam.nearClipPlane = 0.1f; cam.farClipPlane = 2600f; cam.clearFlags = CameraClearFlags.Skybox;
        const int W = 1600, H = 900;
        var sb = new System.Text.StringBuilder("{");
        foreach (var v in Views)
        {
            float y = 1.6f;
            if (Physics.Raycast(new Vector3(v.x, v.rayFrom, v.z), Vector3.down, out var hit, 60f)) y = hit.point.y + 1.6f;
            go.transform.position = new Vector3(v.x, y, v.z); go.transform.LookAt(mid); cam.fieldOfView = v.fov;
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, $"{v.name}{suffix}.png"), tex.EncodeToPNG());
            cam.targetTexture = null; RenderTexture.active = null; rt.Release(); Object.DestroyImmediate(tex);
            var view = cam.worldToCameraMatrix; var proj = cam.projectionMatrix;   // OpenGL convention, y up
            sb.Append($"\"{v.name}\":{{\"eye\":[{go.transform.position.x},{go.transform.position.y},{go.transform.position.z}],\"view\":[");
            for (int i = 0; i < 16; i++) sb.Append((i > 0 ? "," : "") + view[i / 4, i % 4].ToString("R"));
            sb.Append("],\"proj\":[");
            for (int i = 0; i < 16; i++) sb.Append((i > 0 ? "," : "") + proj[i / 4, i % 4].ToString("R"));
            sb.Append($"],\"W\":{W},\"H\":{H},\"distance\":{Vector3.Distance(go.transform.position, mid)}}},");
        }
        Object.DestroyImmediate(go);
        sb.Length--; sb.Append("}");
        File.WriteAllText(Path.Combine(outDir, "cameras.json"), sb.ToString());
        return $"captured {Views.Length} views{suffix} into {outDir}";
    }
}
