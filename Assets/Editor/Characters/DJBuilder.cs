#if UNITY_EDITOR
// DJ character setup (rigged in Blender by tools/rig_tripo_humanoid.py from the static Tripo model).
//   Tools > DJ Set > Build DJ animation   builds Assets/Characters/DJ/Anim/DJ_Groove.anim (muscle curves: head nod,
//     knee bounce, sway, 2 beats at 124 BPM, looping) + DJ.controller (one state, IK Pass on), and sets up
//     "DJ rigged" in the open scene: Animator (controller, no root motion, cull when off-screen) + DJController.
//   Tools > DJ Set > DJ preview renders   poses the DJ at 4 moments of the 16-beat cycle (edit mode) ->
//     docs/screenshots/hybrid-gates/djanim_*.png
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class DJBuilder
{
    const string Dir = "Assets/Characters/DJ", Fbx = Dir + "/DJ_rigged.fbx";
    const float Fps = 30f, Bpm = 124f;

    static void Add(float[] m, string name, float v) { int i = System.Array.IndexOf(HumanTrait.MuscleName, name); if (i >= 0) m[i] += v; else Debug.LogWarning("muscle? " + name); }
    static void Set(float[] m, string name, float v) { int i = System.Array.IndexOf(HumanTrait.MuscleName, name); if (i >= 0) m[i] = v; else Debug.LogWarning("muscle? " + name); }

    [MenuItem("Tools/DJ Set/Build DJ animation")]
    public static string Build()
    {
        Avatar av = null; foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Fbx)) if (o is Avatar a) av = a;
        if (!av || !av.isHuman) return "no humanoid avatar on " + Fbx;
        var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
        var hph = new HumanPoseHandler(av, go.transform); var rest = new HumanPose(); hph.GetHumanPose(ref rest); hph.Dispose(); Object.DestroyImmediate(go);

        var baseM = new float[HumanTrait.MuscleCount];                 // neutral muscle pose (0 = Unity's reference pose)
        // arms forward and bent (IK then places the hands exactly)
        Set(baseM, "Left Arm Down-Up", -0.55f); Set(baseM, "Right Arm Down-Up", -0.55f);
        Set(baseM, "Left Arm Front-Back", 0.35f); Set(baseM, "Right Arm Front-Back", 0.35f);
        Set(baseM, "Left Forearm Stretch", -0.35f); Set(baseM, "Right Forearm Stretch", -0.35f);
        Set(baseM, "Spine Front-Back", 0.12f);                        // lean over the booth

        if (!AssetDatabase.IsValidFolder(Dir + "/Anim")) AssetDatabase.CreateFolder(Dir, "Anim");
        float beat = 60f / Bpm, len = 2f * beat;
        int n = Mathf.RoundToInt(len * Fps) + 1, mc = HumanTrait.MuscleCount;
        var curves = new List<Keyframe>[mc]; for (int i = 0; i < mc; i++) curves[i] = new List<Keyframe>();
        var ry = new List<Keyframe>();
        for (int k = 0; k < n; k++)
        {
            float t = k == n - 1 ? len : k / Fps; float tt = k == n - 1 ? 0f : t;
            float ph = (tt / beat) % 1f, two = tt / len;                 // phase in the beat / in the 2-beat loop
            float bounce = 0.5f - 0.5f * Mathf.Cos(ph * 2f * Mathf.PI); // 0 on the beat, 1 half way
            float hit = Mathf.Exp(-ph * 9f);                              // sharp accent on each beat
            var m = (float[])baseM.Clone();
            Add(m, "Head Nod Down-Up", -0.35f * hit + 0.05f);              // nod down on the beat
            Add(m, "Neck Nod Down-Up", -0.18f * hit);
            Add(m, "Spine Front-Back", 0.05f * hit);
            Add(m, "Chest Left-Right", 0.06f * Mathf.Sin(two * 2f * Mathf.PI));   // sway over 2 beats
            Add(m, "Head Tilt Left-Right", 0.05f * Mathf.Sin(two * 2f * Mathf.PI));
            foreach (var s in new[] { "Left", "Right" })
            {
                Add(m, s + " Upper Leg Front-Back", 0.10f * (1f - bounce));   // knees bend on the beat
                Add(m, s + " Lower Leg Stretch", -0.20f * (1f - bounce));
                Add(m, s + " Foot Up-Down", 0.08f * (1f - bounce));
            }
            for (int i = 0; i < mc; i++) curves[i].Add(new Keyframe(t, Mathf.Clamp(m[i], -1.5f, 1.5f)));
            ry.Add(new Keyframe(t, rest.bodyPosition.y - 0.035f * (1f - bounce)));
        }
        var clip = new AnimationClip { name = "DJ_Groove", frameRate = Fps };
        for (int i = 0; i < mc; i++) AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), HumanTrait.MuscleName[i]), new AnimationCurve(curves[i].ToArray()));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.x"), AnimationCurve.Constant(0, len, rest.bodyPosition.x));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.y"), new AnimationCurve(ry.ToArray()));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.z"), AnimationCurve.Constant(0, len, rest.bodyPosition.z));
        var q = rest.bodyRotation;
        foreach (var (c, v) in new[] { ("x", q.x), ("y", q.y), ("z", q.z), ("w", q.w) })
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootQ." + c), AnimationCurve.Constant(0, len, v));
        var st = AnimationUtility.GetAnimationClipSettings(clip); st.loopTime = true; st.keepOriginalPositionY = true; st.loopBlendPositionY = true; st.keepOriginalPositionXZ = true; st.keepOriginalOrientation = true;
        st.loopBlendOrientation = true; st.loopBlendPositionXZ = true; AnimationUtility.SetAnimationClipSettings(clip, st);
        var clipPath = Dir + "/Anim/DJ_Groove.anim"; AssetDatabase.DeleteAsset(clipPath); AssetDatabase.CreateAsset(clip, clipPath);

        var ctrlPath = Dir + "/DJ.controller"; AssetDatabase.DeleteAsset(ctrlPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        var layers = ctrl.layers; layers[0].iKPass = true; ctrl.layers = layers;
        ctrl.layers[0].stateMachine.AddState("Groove").motion = clip;

        var dj = GameObject.Find("DJ rigged"); string placed = "no 'DJ rigged' in the open scene";
        if (dj)
        {
            var an = dj.GetComponent<Animator>(); an.runtimeAnimatorController = ctrl; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (!dj.GetComponent<DJController>()) dj.AddComponent<DJController>();
            EditorUtility.SetDirty(dj); UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(dj.scene); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(dj.scene);
            placed = "DJ rigged: controller + DJController set";
        }
        AssetDatabase.SaveAssets();
        return $"{clipPath} ({len:0.000} s = 2 beats at {Bpm} BPM), {ctrlPath} (IK pass on); {placed}";
    }

    [MenuItem("Tools/DJ Set/DJ preview renders")]
    public static string Preview()
    {
        var dj = GameObject.Find("DJ rigged"); if (!dj) return "no DJ";
        var an = dj.GetComponent<Animator>(); var ctl = dj.GetComponent<DJController>(); ctl.SendMessage("OnEnable");
        Directory.CreateDirectory("docs/screenshots/hybrid-gates");
        var camGo = new GameObject("c") { hideFlags = HideFlags.DontSave }; var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.fieldOfView = 40;
        var rt = new RenderTexture(560, 640, 24); cam.targetTexture = rt; var tex = new Texture2D(560, 640, TextureFormat.RGB24, false);
        var c = dj.transform.position + Vector3.up * 1.2f; var log = new System.Text.StringBuilder();
        float beat = 60f / Bpm; var moments = new[] { (0.0f, "b1_mixer"), (0.5f, "b1_offbeat"), (10.0f, "b11_deckR"), (13.5f, "b14_fistpump") };
        an.Rebind();
        foreach (var (b, name) in moments)
        {
            ctl.timeOverride = b * beat;
            an.Rebind(); an.Update(0f); an.Update(b * beat % (2f * beat)); an.Update(0f);
            // manual Camera.Render in edit mode does not re-skin: bake the current pose into a temporary mesh
            var smr = dj.GetComponentInChildren<SkinnedMeshRenderer>(); var baked = new Mesh(); smr.BakeMesh(baked, true);
            var proxy = new GameObject("pose proxy") { hideFlags = HideFlags.DontSave }; proxy.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
            proxy.AddComponent<MeshFilter>().sharedMesh = baked; proxy.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials; smr.enabled = false;
            foreach (var (pos, tag) in new[] { (c + new Vector3(1.4f, 0.5f, 2.6f), "front"), (c + new Vector3(2.6f, 0.2f, 0.2f), "side") })
            {
                camGo.transform.position = pos; camGo.transform.LookAt(c + Vector3.up * 0.1f);
                for (int i = 0; i < 2; i++) cam.Render();
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 560, 640), 0, 0); File.WriteAllBytes($"docs/screenshots/hybrid-gates/djanim_{name}_{tag}.png", tex.EncodeToPNG());
            }
            smr.enabled = true; Object.DestroyImmediate(proxy); Object.DestroyImmediate(baked);
            var lh = an.GetBoneTransform(HumanBodyBones.LeftHand).position; var rh = an.GetBoneTransform(HumanBodyBones.RightHand).position;
            log.AppendLine($"{name}: left hand {lh:F2}, right hand {rh:F2}, head {an.GetBoneTransform(HumanBodyBones.Head).position:F2}");
        }
        ctl.timeOverride = -1f; an.Rebind(); an.Update(0f);
        Object.DestroyImmediate(tex); RenderTexture.active = null; cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(camGo);
        return log.ToString();
    }
}
#endif
