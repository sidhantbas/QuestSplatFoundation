#if UNITY_EDITOR
// Hybrid temple, Stage 1: scene copy, hierarchy, splat + XR settings, occlusion gate.
//   Tools > Hybrid Temple > 1 Setup scene      copies Assets/Scenes/Temple.unity (the lab APK scene, left untouched) to
//                                                Assets/Scenes/TempleV4_Hybrid.unity and organises it:
//       00_Environment_Splats      v4 temple splat (identity transform, origin lock) + playground splat
//       01_Watertight_Visual_Meshes  Backstage, Landscape, new ProBuilder blockout (Stage 2); the v3 Blender structure
//                                  is kept here but switched OFF (the v4 splat has real columns, stairs, roof)
//       02_VR_Physics_Colliders    the existing Walkable colliders (floors, walls, 56 column colliders)
//       03_Lighting_And_Sky        sun
//       04_XR_Rig                  XR Origin
//       05_Characters              Guide
//       _EditorOnly (off)          converter tests, evidence / dissection views
//     XR: enables OpenXR FoveatedRenderingFeature (Android). Stereo stays MULTI-PASS: UnityGaussianSplatting renders
//     one eye per pass (xr.multipassId / one texture-array slice); Single-Pass Instanced would leave one eye without splats.
//   Tools > Hybrid Temple > Gate 1 occlusion test  half-buried red cube at a v4 column, 3 renders (with / without the
//     cube) to docs/screenshots/hybrid-gates/, then the cube is removed. Splats draw with the camera depth buffer bound and the default
//     ZTest LEqual (GaussianSplats.shader, GaussianSplatURPFeature: BeforeRenderingTransparents), so opaque meshes hide them.
using System.IO;
using System.Linq;
using GaussianSplatting.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HybridStage1Setup
{
    public const string SourceScene = "Assets/Scenes/Temple.unity";
    public const string HybridScene = "Assets/Scenes/TempleV4_Hybrid.unity";
    public const string SplatName = "TempleV4 splat";
    public const string SplatPath = "Splats/TempleV4/v4m_quest_300k_stagefix.ply";   // StreamingAssets-relative (loads on Quest); stage smear trimmed by scripts/v4_stage_trim.py
    public static readonly string[] Groups = { "00_Environment_Splats", "01_Watertight_Visual_Meshes", "02_VR_Physics_Colliders", "03_Lighting_And_Sky", "04_XR_Rig", "05_Characters", "_EditorOnly (off)" };
    const string GateDir = "docs/screenshots/hybrid-gates";

    static GameObject Root(string n) => EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == n);
    static GameObject Group(string n) { var g = Root(n); if (!g) { g = new GameObject(n); Undo.RegisterCreatedObjectUndo(g, n); } return g; }
    static void Into(string obj, string group, bool? active = null)
    {
        var g = Root(obj); if (!g) return;
        Undo.SetTransformParent(g.transform, Group(group).transform, true, "hybrid hierarchy");
        if (active.HasValue) g.SetActive(active.Value);
    }

    [MenuItem("Tools/Hybrid Temple/1 Setup scene (copy Temple -> TempleV4_Hybrid)")]
    public static string Setup()
    {
        if (!File.Exists(HybridScene)) { if (!AssetDatabase.CopyAsset(SourceScene, HybridScene)) return "copy failed"; }
        EditorSceneManager.SaveOpenScenes();
        EditorSceneManager.OpenScene(HybridScene, OpenSceneMode.Single);
        foreach (var n in Groups) Group(n);

        // v4 splat: the old "Temple" object becomes the v4 renderer. Renamed, so the v3 editor tools (RoofCaps,
        // ConverterColumnTest: they look up "Temple") never touch this scene.
        var t = Root("Temple") ?? Root(SplatName);
        var r = t.GetComponent<GaussianSplatRenderer>();
        Undo.RecordObject(t, "v4 splat"); Undo.RecordObject(t.transform, "v4 splat"); Undo.RecordObject(r, "v4 splat");
        t.name = SplatName; t.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); t.transform.localScale = Vector3.one;
        r.m_SourcePath = SplatPath; r.m_OpacityScale = 1f; r.m_SplatScale = 1f; r.m_SHOrder = 1; r.Reload();
        Into(SplatName, Groups[0]);
        Into("Playground", Groups[0]);

        foreach (var g in EditorSceneManager.GetActiveScene().GetRootGameObjects().Where(g => g.name.StartsWith("Structure:")).ToArray())
            Into(g.name, Groups[1], false);
        Into("Backstage", Groups[1]); Into("Landscape", Groups[1]); Into("PlazaMeshPlane (ProBuilder)", Groups[1]);
        Into("Walkable", Groups[2]);
        Into("Sun (overcast)", Groups[3]);
        Into("XR Origin (VR)", Groups[4]);
        Into("Guide", Groups[5]);
        foreach (var g in EditorSceneManager.GetActiveScene().GetRootGameObjects().Where(g => g.name.StartsWith("Converter test") || g.name.Contains("(editor only)")).ToArray())
            Into(g.name, Groups[6], false);
        Group(Groups[6]).SetActive(false);

        // XR: foveation on (Android), stereo stays multi-pass
        var xr = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        var fov = xr.GetFeatures().FirstOrDefault(f => f.GetType().Name == "FoveatedRenderingFeature");
        if (fov && !fov.enabled) { fov.enabled = true; EditorUtility.SetDirty(fov); EditorUtility.SetDirty(xr); }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        return $"{HybridScene}: hierarchy built; {SplatName} loads {SplatPath} at the origin (SH 1); " +
               $"foveation {(fov ? (fov.enabled ? "ON" : "off") : "feature missing")}; stereo {xr.renderMode} (kept: plugin is multi-pass only)";
    }

    [MenuItem("Tools/Hybrid Temple/Gate 1 occlusion test")]
    public static string Gate1()
    {
        Directory.CreateDirectory(GateDir);
        var splat = Root(Groups[0])?.transform.Find(SplatName)?.GetComponent<GaussianSplatRenderer>();
        if (!splat || splat.isLoading || splat.splatCount == 0) return "splat not loaded yet: run again in a few seconds";
        // half-buried in v4 column left_front_04 (centre about x -21.6, z 3.5, radius 0.8): the cube centre sits on its front face
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); cube.name = "GATE1 cube (temporary)"; cube.hideFlags = HideFlags.DontSave;
        cube.transform.position = new Vector3(-21.6f, 3.0f, 4.3f); cube.transform.localScale = Vector3.one;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.red }; mat.renderQueue = 2000;
        cube.GetComponent<MeshRenderer>().sharedMaterial = mat;
        var camGo = new GameObject("GATE1 cam") { hideFlags = HideFlags.DontSave }; var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 50; cam.nearClipPlane = 0.05f; var rt = new RenderTexture(960, 720, 24); cam.targetTexture = rt;
        var views = new (Vector3 pos, string name)[] { (new Vector3(-21.6f, 3.2f, 9.5f), "front"), (new Vector3(-16.5f, 3.6f, 7.5f), "oblique"), (new Vector3(-21.6f, 7.5f, 7.0f), "above") };
        var report = new System.Text.StringBuilder();
        foreach (var v in views)
        {
            camGo.transform.position = v.pos; camGo.transform.LookAt(cube.transform.position);
            foreach (var show in new[] { true, false })
            {
                cube.SetActive(show); for (int i = 0; i < 3; i++) cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                var file = $"{GateDir}/gate1_{v.name}_{(show ? "cube" : "nocube")}.png"; File.WriteAllBytes(file, tex.EncodeToPNG());
                if (show) { int red = tex.GetPixels32().Count(p => p.r > 200 && p.g < 40 && p.b < 40); report.AppendLine($"{v.name}: {red} pure-red cube pixels -> {file}"); }
                Object.DestroyImmediate(tex);
            }
        }
        RenderTexture.active = null; cam.targetTexture = null; rt.Release();
        Object.DestroyImmediate(camGo); Object.DestroyImmediate(cube); Object.DestroyImmediate(mat);
        return report.ToString() + "Pass = in every view the red cube is crisp where it is in front, and the column splats it is buried in vanish behind it (no splats painted over the red).";
    }
}
#endif
