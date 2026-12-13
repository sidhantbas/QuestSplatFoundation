using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// Tools > Characters > Build guide clips: procedural humanoid clips (idle, walk, beckon, point) for any Humanoid
/// avatar, written as muscle curves so they retarget to any humanoid character, plus an Animator Controller.
/// Tools > Characters > Place guide in scene: the ActionMan prefab as "Guide" with CharacterController, the controller
/// and GuideCompanion with the temple route (Unity metres, see Assets/Walkable).
public static class GuideBuilder
{
    const string Fbx = "Assets/Characters/ActionMan/action_man_3d_model.fbx";
    const string Prefab = "Assets/Characters/ActionMan/ActionMan.prefab";
    const string Dir = "Assets/Characters/Guide";
    const float Fps = 30f;

    [MenuItem("Tools/Characters/Build guide clips")]
    public static string BuildClips()
    {
        Avatar av = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Fbx)) if (o is Avatar a) av = a;
        if (av == null || !av.isHuman) return "no humanoid avatar on " + Fbx;
        // rest pose (body position / rotation and muscles) from the avatar itself
        var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
        var hph = new HumanPoseHandler(av, go.transform);
        var rest = new HumanPose();
        hph.GetHumanPose(ref rest);
        hph.Dispose();
        Object.DestroyImmediate(go);

        var baseM = (float[])rest.muscles.Clone();
        Set(baseM, "Left Arm Down-Up", -0.55f); Set(baseM, "Right Arm Down-Up", -0.55f);
        Set(baseM, "Left Forearm Stretch", 0.8f); Set(baseM, "Right Forearm Stretch", 0.8f);
        Set(baseM, "Left Arm Front-Back", 0.1f); Set(baseM, "Right Arm Front-Back", 0.1f);

        if (!AssetDatabase.IsValidFolder(Dir + "/Anim")) AssetDatabase.CreateFolder(Dir, "Anim");
        var idle = Clip("Guide_Idle", 4f, true, rest, baseM, (float t, float[] m, ref Vector3 root) =>
        {
            float w = 2 * Mathf.PI * t / 4f;
            Add(m, "Chest Front-Back", 0.04f * Mathf.Sin(w));                       // breathing
            Add(m, "Spine Left-Right", 0.02f * Mathf.Sin(w));                       // weight shift
            Add(m, "Left Upper Leg In-Out", 0.03f * Mathf.Sin(w)); Add(m, "Right Upper Leg In-Out", -0.03f * Mathf.Sin(w));
            Add(m, "Head Turn Left-Right", 0.06f * Mathf.Sin(w + 1f));
            Add(m, "Left Arm Front-Back", 0.02f * Mathf.Sin(w)); Add(m, "Right Arm Front-Back", 0.02f * Mathf.Sin(w + 0.5f));
        });
        var walk = Clip("Guide_Walk", 1.0f, true, rest, baseM, (float t, float[] m, ref Vector3 root) =>
        {
            float p = 2 * Mathf.PI * t / 1.0f;
            float s = Mathf.Sin(p), c = Mathf.Cos(p);
            Add(m, "Left Upper Leg Front-Back", 0.32f * s);  Add(m, "Right Upper Leg Front-Back", -0.32f * s);
            Add(m, "Left Lower Leg Stretch", -0.42f * Mathf.Max(0, c) - 0.06f); Add(m, "Right Lower Leg Stretch", -0.42f * Mathf.Max(0, -c) - 0.06f);
            Add(m, "Left Foot Up-Down", 0.15f * Mathf.Max(0, c)); Add(m, "Right Foot Up-Down", 0.15f * Mathf.Max(0, -c));
            Add(m, "Left Arm Front-Back", -0.28f * s);  Add(m, "Right Arm Front-Back", 0.28f * s);
            Add(m, "Left Forearm Stretch", -0.1f * Mathf.Max(0, -s)); Add(m, "Right Forearm Stretch", -0.1f * Mathf.Max(0, s));
            Add(m, "Spine Twist Left-Right", 0.05f * s); Add(m, "Chest Twist Left-Right", -0.05f * s);
            Add(m, "Spine Left-Right", 0.03f * s);
            Add(m, "Spine Front-Back", 0.06f);                                       // slight forward lean
            root.y += -0.012f * Mathf.Cos(2 * p);                                     // bob: lowest at heel strike
        });
        var run = Clip("Guide_Run", 0.68f, true, rest, baseM, (float t, float[] m, ref Vector3 root) =>
        {
            float p = 2 * Mathf.PI * t / 0.68f;
            float s = Mathf.Sin(p), c = Mathf.Cos(p);
            Add(m, "Left Upper Leg Front-Back", 0.55f * s - 0.05f);  Add(m, "Right Upper Leg Front-Back", -0.55f * s - 0.05f);
            Add(m, "Left Lower Leg Stretch", -0.85f * Mathf.Max(0, c) - 0.2f); Add(m, "Right Lower Leg Stretch", -0.85f * Mathf.Max(0, -c) - 0.2f);
            Add(m, "Left Foot Up-Down", 0.2f * Mathf.Max(0, c)); Add(m, "Right Foot Up-Down", 0.2f * Mathf.Max(0, -c));
            Add(m, "Left Arm Front-Back", -0.5f * s + 0.1f);  Add(m, "Right Arm Front-Back", 0.5f * s + 0.1f);
            Add(m, "Left Arm Down-Up", 0.1f); Add(m, "Right Arm Down-Up", 0.1f);
            Add(m, "Left Forearm Stretch", -1.0f); Add(m, "Right Forearm Stretch", -1.0f);              // elbows bent
            Add(m, "Spine Twist Left-Right", 0.08f * s); Add(m, "Chest Twist Left-Right", -0.1f * s);
            Add(m, "Spine Front-Back", 0.22f); Add(m, "Chest Front-Back", 0.05f);                       // lean into the run
            Add(m, "Head Nod Down-Up", -0.1f);
            root.y += 0.03f * Mathf.Abs(Mathf.Sin(p)) - 0.04f;                                          // flight phase, lower stance
        });
        var beckon = Clip("Guide_Beckon", 2.4f, false, rest, baseM, (float t, float[] m, ref Vector3 root) =>
        {
            float e = Env(t, 0.45f, 1.8f, 2.4f);
            Add(m, "Right Arm Down-Up", 0.55f * e); Add(m, "Right Arm Front-Back", 0.45f * e);
            Add(m, "Right Forearm Stretch", (-0.9f + 0.35f * Mathf.Sin(2 * Mathf.PI * 2.2f * t)) * e);   // "come on" wave
            Add(m, "Right Hand Down-Up", -0.3f * e);
            Add(m, "Head Nod Down-Up", -0.1f * e);
        });
        var point = Clip("Guide_Point", 3.2f, false, rest, baseM, (float t, float[] m, ref Vector3 root) =>
        {
            float e = Env(t, 0.5f, 2.5f, 3.2f);
            Add(m, "Right Arm Down-Up", 0.85f * e); Add(m, "Right Arm Front-Back", 1.05f * e);
            Add(m, "Right Forearm Stretch", 0.2f * e); Add(m, "Right Hand Down-Up", 0.1f * e);
            foreach (var f in new[] { "Middle", "Ring", "Little" })
                for (int k = 1; k <= 3; k++) Add(m, $"Right {f} {k} Stretched", -1.4f * e);
            Add(m, "Right Thumb 2 Stretched", -0.6f * e);
            Add(m, "Spine Twist Left-Right", -0.08f * e);
        });

        var ctrlPath = Dir + "/Guide.controller";
        AssetDatabase.DeleteAsset(ctrlPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("WalkRate", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Point", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("LookBack", AnimatorControllerParameterType.Trigger);
        var layers = ctrl.layers;
        layers[0].iKPass = true;
        ctrl.layers = layers;
        var sm = ctrl.layers[0].stateMachine;
        var loco = ctrl.CreateBlendTreeInController("Locomotion", out var tree, 0);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(idle, 0f);
        // a mocap walk (Assets/Characters/Mixamo/*Walk*.fbx, Humanoid) replaces the procedural one, at its own speed
        var (mWalk, mSpeed) = MocapClip("Walk");
        tree.AddChild(mWalk ? mWalk : walk, mWalk ? mSpeed : 1.1f);
        tree.AddChild(run, 3.2f);
        loco.speedParameter = "WalkRate";
        loco.speedParameterActive = true;
        sm.defaultState = loco;
        foreach (var (name, clip) in new[] { ("Point", point), ("LookBack", beckon) })
        {
            var st = sm.AddState(name == "LookBack" ? "Beckon" : name);
            st.motion = clip;
            var tin = loco.AddTransition(st);
            tin.AddCondition(AnimatorConditionMode.If, 0, name);
            tin.hasExitTime = false; tin.duration = 0.25f;
            var tout = st.AddTransition(loco);
            tout.hasExitTime = true; tout.exitTime = 0.95f; tout.duration = 0.3f;
        }
        AssetDatabase.SaveAssets();
        return $"clips + controller written to {Dir} (rest body y {rest.bodyPosition.y:F3})";
    }

    [MenuItem("Tools/Characters/Place guide in scene")]
    public static string PlaceGuide()
    {
        var old = GameObject.Find("Guide");
        if (old) Object.DestroyImmediate(old);
        var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
        g.name = "Guide";
        g.transform.SetPositionAndRotation(new Vector3(1.2f, 0.2f, 15.5f), Quaternion.Euler(0, 180, 0));
        var anim = g.GetComponent<Animator>();
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Dir + "/Guide.controller");
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var cc = g.GetComponent<CharacterController>(); if (!cc) cc = g.AddComponent<CharacterController>();
        // A CharacterController rests with its capsule bottom one skinWidth above the ground, so the capsule bottom
        // sits skinWidth below the pivot: the pivot (= the soles) then lands exactly on the floor.
        // (These settings used to sit inside a // comment, so the default 0.08 m skin left the guide floating ~7 cm.)
        cc.height = 1.8f; cc.radius = 0.25f; cc.stepOffset = 0.3f; cc.slopeLimit = 45f; cc.skinWidth = 0.03f;
        cc.center = new Vector3(0, cc.height / 2 - cc.skinWidth, 0);
        var gc = g.GetComponent<GuideCompanion>(); if (!gc) gc = g.AddComponent<GuideCompanion>();
        gc.route = Route();
        var (mw, ms) = MocapClip("Walk");
        if (mw) { gc.walkSpeed = ms; gc.minSpeed = Mathf.Min(0.5f, ms * 0.6f); gc.maxSpeed = ms * 1.45f; }   // pace around the clip's own speed
        var ctl = g.GetComponent<GuideControl>();
        if (ctl && mw) ctl.walkSpeed = ms;
        if (!g.GetComponent<GuideControl>()) g.AddComponent<GuideControl>();
        if (!g.GetComponent<FootIK>()) g.AddComponent<FootIK>();
        EditorUtility.SetDirty(g);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(g.scene);
        return $"Guide placed with {gc.route.Length} stops";
    }

    // Temple route in Unity metres: arch faces +Z, terrace y ~ 0, colonnade columns at z 3.6 (front) / -1.4 (back),
    // front stairs x 17.9..26.6 (both wings), colonnade floor ~0.7 m.
    static GuideCompanion.Stop[] Route() => new[]
    {
        // terrace (y ~ 0) spans x -10..10, z 13..20; the stage apron (0.8 m high) curves in front of the arch at
        // z ~12.5; the lower plaza bowl (~ -1 m, ramped) lies between the terrace and the colonnade steps (z 5..8).
        S("Welcome: the Temple of Music", 0, 15.5f, new Vector3(0, 13, 1)),
        S("The bandstand stage", 0, 13.8f, new Vector3(0, 3, 4)),
        // backstage visit (Assets/Backstage): up the stage-end ramp, along the centre aisle (half steps on the tiers),
        // through the stage door into the bandmaster's dressing room, and back out
        P("to the stage ramp", 7.0f, 12.3f),
        P("up the stage ramp", 6.5f, 9.3f),
        P("stage, centre aisle", 0.4f, 8.6f),
        S("The stage door", 0.3f, 1.0f, new Vector3(0.08f, 2.8f, -1.7f)),
        S("Backstage: the bandmaster's dressing room", 0.1f, -4.0f, new Vector3(-3.3f, 3.2f, -4.2f)),
        P("back out through the stage door", 0.2f, 0.8f),
        P("down the stage aisle", 0.4f, 8.6f),
        P("down the stage ramp", 6.5f, 9.3f),
        P("terrace, right", 8, 13.5f),
        P("down to the plaza", 12.5f, 9.6f),
        P("towards the right steps", 16.5f, 8.4f),
        S("Right colonnade steps", 20.2f, 8.2f, new Vector3(20.2f, 5, 3.6f)),
        S("Inside the right colonnade", 20.2f, 1.1f, new Vector3(30, 3.5f, 1.1f)),
        P("down the steps", 20.2f, 8.2f),
        P("back across the plaza", 16.5f, 8.4f),
        P("up to the terrace", 12.5f, 9.6f),
        P("terrace, right", 6, 14.5f),
        P("terrace, left", -6, 14.5f),
        P("down to the plaza", -12.5f, 9.6f),
        P("towards the left steps", -16.5f, 7.5f),
        S("Left colonnade steps", -20.2f, 7.2f, new Vector3(-20.2f, 5, 3.6f)),
        S("Inside the left colonnade", -20.2f, 1.1f, new Vector3(-30, 3.5f, 1.1f)),
        P("down the steps", -20.2f, 7.2f),
        P("back across the plaza", -16.5f, 7.5f),
        P("up to the terrace", -12.5f, 9.6f),
        P("terrace, left", -6, 14.5f),
    };

    static GuideCompanion.Stop S(string n, float x, float z, Vector3 at) => new GuideCompanion.Stop { name = n, stand = new Vector3(x, 0, z), pointAt = at, present = true };
    static GuideCompanion.Stop P(string n, float x, float z) => new GuideCompanion.Stop { name = n, stand = new Vector3(x, 0, z), present = false };

    /// First looping humanoid clip in Assets/Characters/Mixamo whose file name contains `key`, with its root speed (m/s).
    public static (AnimationClip, float) MocapClip(string key)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Characters/Mixamo" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path).IndexOf(key, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is AnimationClip c && !c.name.StartsWith("__preview") && c.humanMotion)
                    return (c, Mathf.Max(0.3f, new Vector2(c.averageSpeed.x, c.averageSpeed.z).magnitude));
        }
        return (null, 0f);
    }

    // ---- clip helpers ----
    static float Env(float t, float a, float b, float end) =>
        t < a ? Mathf.SmoothStep(0, 1, t / a) : t < b ? 1f : Mathf.SmoothStep(1, 0, (t - b) / (end - b));

    internal static void Set(float[] m, string name, float v) { int i = System.Array.IndexOf(HumanTrait.MuscleName, name); if (i >= 0) m[i] = v; else Debug.LogWarning("muscle? " + name); }
    internal static void Add(float[] m, string name, float v) { int i = System.Array.IndexOf(HumanTrait.MuscleName, name); if (i >= 0) m[i] += v; else Debug.LogWarning("muscle? " + name); }

    internal delegate void PoseFn(float t, float[] muscles, ref Vector3 root);
    internal static AnimationClip Clip(string name, float length, bool loop, HumanPose rest, float[] baseM, PoseFn f)
    {
        int n = Mathf.RoundToInt(length * Fps) + 1;
        int mc = HumanTrait.MuscleCount;
        var curves = new List<Keyframe>[mc];
        for (int i = 0; i < mc; i++) curves[i] = new List<Keyframe>();
        var rx = new List<Keyframe>(); var ry = new List<Keyframe>(); var rz = new List<Keyframe>();
        for (int k = 0; k < n; k++)
        {
            float t = k / Fps;
            if (k == n - 1) t = length;
            var m = (float[])baseM.Clone();
            var root = rest.bodyPosition;
            f(loop ? t % length : t, m, ref root);
            if (loop && k == n - 1) { m = (float[])baseM.Clone(); root = rest.bodyPosition; f(0f, m, ref root); }   // exact loop
            for (int i = 0; i < mc; i++) curves[i].Add(new Keyframe(t, Mathf.Clamp(m[i], -1.5f, 1.5f)));
            rx.Add(new Keyframe(t, root.x)); ry.Add(new Keyframe(t, root.y)); rz.Add(new Keyframe(t, root.z));
        }
        var clip = new AnimationClip { name = name, frameRate = Fps };
        for (int i = 0; i < mc; i++)
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), HumanTrait.MuscleName[i]), new AnimationCurve(curves[i].ToArray()));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.x"), new AnimationCurve(rx.ToArray()));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.y"), new AnimationCurve(ry.ToArray()));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.z"), new AnimationCurve(rz.ToArray()));
        var q = rest.bodyRotation;
        foreach (var (c, v) in new[] { ("x", q.x), ("y", q.y), ("z", q.z), ("w", q.w) })
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootQ." + c), AnimationCurve.Constant(0, length, v));
        var st = AnimationUtility.GetAnimationClipSettings(clip);
        st.loopTime = loop;
        st.keepOriginalPositionY = true; st.loopBlendPositionY = true; st.loopBlendOrientation = true; st.loopBlendPositionXZ = true;
        AnimationUtility.SetAnimationClipSettings(clip, st);
        var path = $"{Dir}/Anim/{name}.anim";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }
}
