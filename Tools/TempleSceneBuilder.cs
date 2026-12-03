// Builds Assets/Scenes/Temple.unity (Phase 2). Run from the CLI, no domain reload:
//   unity command script run --file Tools/TempleSceneBuilder.cs --entry TempleSceneBuilder.Build \
//       --args '["Assets/Splats/Temple/<handoff>.ply"]'
// Everything comes from Assets/Splats/Temple/temple_transform.json (made by scripts/unity_transform.py in the
// SplatData folder). Nothing is baked into the .ply: the Temple GameObject carries the whole transform
// (rotation, scale (k, k, -k) for COLMAP right-handed -> Unity left-handed, metres, ground at y = 0, arch facing +Z).
using System.IO;
using GaussianSplatting.Runtime;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;

public static class TempleSceneBuilder
{
    [System.Serializable]
    class TransformJson
    {
        public float metres_per_unit;
        public float[] unity_position;
        public float[] unity_rotation_euler_deg;
        public float[] unity_scale;
        public float[] xr_origin_unity;
        public float[] mesh_plane_centre;
        public float[] mesh_plane_size_x_z;
    }

    const string ScenePath = "Assets/Scenes/Temple.unity";
    const string Dir = "Assets/Splats/Temple";
    static readonly Color32 Stone = new Color32(106, 107, 102, 255); // median paving colour of the real frames

    public static string Build(string splatPath)
    {
        AssetDatabase.Refresh();
        foreach (var old in new[] { $"{Dir}/Sky/TempleOvercastSky.mat", $"{Dir}/PlazaStone.mat" })
            AssetDatabase.DeleteAsset(old);
        var t = JsonUtility.FromJson<TransformJson>(File.ReadAllText(Path.Combine(Dir, "temple_transform.json")));
        // start from the Phase 1 scene: same XR Origin (VR) rig
        var src = EditorSceneManager.OpenScene("Assets/Scenes/SplatTest.unity", OpenSceneMode.Single);
        EditorSceneManager.SaveScene(src, ScenePath, true);
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "TestSplat") Object.DestroyImmediate(go);

        // Temple splat
        var temple = new GameObject("Temple");
        temple.transform.SetPositionAndRotation(V(t.unity_position), Quaternion.Euler(V(t.unity_rotation_euler_deg)));
        temple.transform.localScale = V(t.unity_scale);
        var r = temple.AddComponent<GaussianSplatRenderer>();
        r.m_SourcePath = splatPath;   // relative to the project folder in the Editor; plain 3DGS rendering (no mip mode in 2.0.0)
        r.m_SHOrder = 3;

        // XR Origin: floor-level tracking, on the plaza in front of the steps, facing the arch (-Z)
        var origin = Object.FindFirstObjectByType<XROrigin>();
        origin.transform.SetPositionAndRotation(V(t.xr_origin_unity), Quaternion.Euler(0, 180, 0));
        origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
        origin.CameraYOffset = 1.6f;   // used only if the runtime falls back to device tracking

        // Overcast skybox matching RGB (247, 250, 255) at the horizon
        var sky = new Material(Shader.Find("Skybox/6 Sided"));
        foreach (var (prop, face) in new[] { ("_FrontTex", "front"), ("_BackTex", "back"), ("_LeftTex", "left"),
                                             ("_RightTex", "right"), ("_UpTex", "up"), ("_DownTex", "down") })
        {
            string p = $"{Dir}/Sky/overcast_{face}.png";
            var imp = (TextureImporter)AssetImporter.GetAtPath(p);
            imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = false; imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            sky.SetTexture(prop, AssetDatabase.LoadAssetAtPath<Texture2D>(p));
        }
        sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        sky.SetFloat("_Exposure", 1f);
        AssetDatabase.CreateAsset(sky, $"{Dir}/Sky/TempleOvercastSky.mat");
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1f;
        var cam = origin.Camera;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 500f;

        // Soft directional light, weak shadows (lights only the mesh plane; splats are unlit)
        var lightGo = new GameObject("Sun (overcast)");
        lightGo.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(1f, 0.98f, 0.95f);
        light.intensity = 0.9f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.3f;

        // Mesh-splat test: one ProBuilder plane 3 cm under the upper plaza terrace (covers the terrace only)
        var pb = ShapeGenerator.GeneratePlane(PivotLocation.Center, t.mesh_plane_size_x_z[0], t.mesh_plane_size_x_z[1], 0, 0, Axis.Up);
        pb.gameObject.name = "PlazaMeshPlane (ProBuilder)";
        pb.transform.position = V(t.mesh_plane_centre);
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", Stone);
        mat.SetFloat("_Smoothness", 0.1f);
        AssetDatabase.CreateAsset(mat, $"{Dir}/PlazaStone.mat");
        pb.GetComponent<MeshRenderer>().sharedMaterial = mat;
        pb.ToMesh(); pb.Refresh();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        // build list: Temple first and enabled; Phase 1 SplatTest kept but disabled
        var list = new System.Collections.Generic.List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
        foreach (var s in EditorBuildSettings.scenes)
            if (s.path != ScenePath) list.Add(new EditorBuildSettingsScene(s.path, false));
        EditorBuildSettings.scenes = list.ToArray();
        AssetDatabase.SaveAssets();
        return $"Temple scene saved: splat {splatPath}, pos {temple.transform.position}, rot {temple.transform.eulerAngles}, " +
               $"scale {temple.transform.localScale}, XR origin {origin.transform.position}";
    }

    static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);
}
