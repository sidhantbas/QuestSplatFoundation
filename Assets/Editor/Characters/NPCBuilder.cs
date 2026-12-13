#if UNITY_EDITOR
// Party NPCs for the DJ set.
//   Tools > DJ Set > Build NPCs
//     1 clips (humanoid muscle curves at 124 BPM, every clip starts on a beat): Bounce, HandsUp, SideStep, Groove
//       (dancers), Sit (seated head-nod), Bar (standing with a drink) -> Assets/Characters/NPC/Anim/, NPC.controller
//     2 materials: the DJ body's material with a recoloured base map per variant
//       (Assets/Characters/NPC/Textures/npc_<name>_basecolor.jpg, made by tools/npc_recolor.py)
//     3 spawns 8 NPCs under 05_Characters/NPCs at the greybox people spots (5 dancers on the apron facing the DJ,
//       2 sitting on the lower steps, 1 at the bar with a cup), each with its own variant, height and start beat;
//       hides the greybox placeholders. Re-running replaces them.
// Body: Assets/Characters/DJ/DJ_rigged.fbx (8.8k tris). 8 NPCs = 70k skinned tris.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class NPCBuilder
{
    const string Dir = "Assets/Characters/NPC", Body = "Assets/Characters/DJ/DJ_rigged.fbx";
    const float Fps = 30f, Bpm = 124f, Beat = 60f / Bpm;
    const float Deck = 1.83f, Apron = 0.93f, Plaza = -0.50f;

    static void Add(float[] m, string n, float v) { int i = System.Array.IndexOf(HumanTrait.MuscleName, n); if (i >= 0) m[i] += v; else Debug.LogWarning("muscle? " + n); }
    static void Both(float[] m, string n, float l, float r) { Add(m, "Left " + n, l); Add(m, "Right " + n, r); }

    delegate void PoseFn(float beat, float[] m, ref float rootDY, ref float rootDX);
    static AnimationClip Clip(string name, int beats, HumanPose rest, PoseFn f)
    {
        float len = beats * Beat; int n = Mathf.RoundToInt(len * Fps) + 1, mc = HumanTrait.MuscleCount;
        var cv = new List<Keyframe>[mc]; for (int i = 0; i < mc; i++) cv[i] = new List<Keyframe>();
        var rx = new List<Keyframe>(); var ry = new List<Keyframe>();
        for (int k = 0; k < n; k++)
        {
            float t = k == n - 1 ? len : k / Fps, b = (k == n - 1 ? 0f : t) / Beat;
            var m = new float[mc]; float dy = 0, dx = 0; f(b, m, ref dy, ref dx);
            if (name != "Sit") RestLegs(m, rest);   // standing clips: leg values are offsets from the standing pose (muscle 0 is a bent leg on this rig)
            for (int i = 0; i < mc; i++) cv[i].Add(new Keyframe(t, Mathf.Clamp(m[i], -1.5f, 1.5f)));
            ry.Add(new Keyframe(t, rest.bodyPosition.y + dy)); rx.Add(new Keyframe(t, rest.bodyPosition.x + dx));
        }
        var clip = new AnimationClip { name = "NPC_" + name, frameRate = Fps };
        for (int i = 0; i < mc; i++) AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), HumanTrait.MuscleName[i]), new AnimationCurve(cv[i].ToArray()));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.x"), new AnimationCurve(rx.ToArray()));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.y"), new AnimationCurve(ry.ToArray()));
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.z"), AnimationCurve.Constant(0, len, rest.bodyPosition.z));
        var q = rest.bodyRotation;
        foreach (var (c, v) in new[] { ("x", q.x), ("y", q.y), ("z", q.z), ("w", q.w) })
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), "RootQ." + c), AnimationCurve.Constant(0, len, v));
        var st = AnimationUtility.GetAnimationClipSettings(clip); st.loopTime = true; st.keepOriginalPositionY = true; st.loopBlendPositionY = true;
        st.keepOriginalPositionXZ = true; st.keepOriginalOrientation = true; st.loopBlendOrientation = true; st.loopBlendPositionXZ = true;
        AnimationUtility.SetAnimationClipSettings(clip, st);
        var path = $"{Dir}/Anim/NPC_{name}.anim"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(clip, path); return clip;
    }

    static readonly string[] LegMuscles = { "Upper Leg Front-Back", "Upper Leg In-Out", "Upper Leg Twist In-Out", "Lower Leg Stretch", "Lower Leg Twist In-Out", "Foot Up-Down", "Foot Twist In-Out", "Toes Up-Down" };
    static void RestLegs(float[] m, HumanPose rest)
    {
        foreach (var side in new[] { "Left ", "Right " }) foreach (var l in LegMuscles)
        { int i = System.Array.IndexOf(HumanTrait.MuscleName, side + l); if (i >= 0) m[i] += rest.muscles[i]; }
    }

    static float Hit(float b) => Mathf.Exp(-(b % 1f) * 8f);                       // accent on each beat
    static float Dip(float b) => 0.5f + 0.5f * Mathf.Cos((b % 1f) * 2f * Mathf.PI); // 1 on the beat (knees down), 0 between

    static void ArmsRelaxed(float[] m) { Both(m, "Arm Down-Up", -0.6f, -0.6f); Both(m, "Forearm Stretch", -0.5f, -0.5f); Both(m, "Arm Front-Back", 0.2f, 0.2f); }

    public static Dictionary<string, AnimationClip> BuildClips(HumanPose rest)
    {
        if (!AssetDatabase.IsValidFolder(Dir + "/Anim")) AssetDatabase.CreateFolder(Dir, "Anim");
        var c = new Dictionary<string, AnimationClip>();
        c["Bounce"] = Clip("Bounce", 2, rest, (float b, float[] m, ref float dy, ref float dx) =>
        {
            ArmsRelaxed(m); float d = Dip(b), s = Mathf.Sin(b * Mathf.PI);           // s: one swing per beat pair
            Both(m, "Upper Leg Front-Back", -0.15f * d, -0.15f * d); Both(m, "Lower Leg Stretch", -0.3f * d, -0.3f * d); Both(m, "Foot Up-Down", 0.1f * d, 0.1f * d);
            Both(m, "Arm Front-Back", 0.25f * s, -0.25f * s); Both(m, "Forearm Stretch", -0.25f * d, -0.25f * d);
            Both(m, "Shoulder Down-Up", 0.25f * d, 0.25f * d);
            Add(m, "Head Nod Down-Up", -0.3f * Hit(b)); Add(m, "Spine Front-Back", 0.06f * d);
            dy = -0.05f * d;
        });
        c["HandsUp"] = Clip("HandsUp", 4, rest, (float b, float[] m, ref float dy, ref float dx) =>
        {
            float d = Dip(b), wave = Mathf.Sin(b * Mathf.PI * 0.5f);              // sway over 4 beats
            Both(m, "Arm Down-Up", 1.0f, 1.0f); Both(m, "Arm Front-Back", 0.35f, 0.35f); Both(m, "Forearm Stretch", 0.2f - 0.3f * d, 0.2f - 0.3f * d);
            Both(m, "Hand Down-Up", 0.4f * d, 0.4f * d);
            Add(m, "Spine Left-Right", 0.15f * wave); Add(m, "Chest Left-Right", 0.15f * wave); Add(m, "Head Tilt Left-Right", -0.1f * wave);
            Both(m, "Upper Leg Front-Back", -0.18f * d, -0.18f * d); Both(m, "Lower Leg Stretch", -0.35f * d, -0.35f * d); Both(m, "Foot Up-Down", 0.12f * d, 0.12f * d);
            Add(m, "Head Nod Down-Up", -0.25f * Hit(b) + 0.15f);
            dy = -0.06f * d;
        });
        c["SideStep"] = Clip("SideStep", 4, rest, (float b, float[] m, ref float dy, ref float dx) =>
        {
            ArmsRelaxed(m); float side = Mathf.Sin(b * Mathf.PI * 0.5f), d = Dip(b);  // left over 2 beats, right over 2
            float L = Mathf.Max(0, side), R = Mathf.Max(0, -side);
            Both(m, "Upper Leg In-Out", 0.25f * L, 0.25f * R); Both(m, "Lower Leg Stretch", -0.35f * R - 0.1f * d, -0.35f * L - 0.1f * d);
            Both(m, "Arm Front-Back", 0.35f * side, -0.35f * side); Both(m, "Forearm Stretch", -0.3f, -0.3f);
            Add(m, "Spine Left-Right", -0.12f * side); Add(m, "Spine Twist Left-Right", 0.15f * side); Add(m, "Head Nod Down-Up", -0.25f * Hit(b));
            Both(m, "Shoulder Down-Up", 0.2f * d, 0.2f * d);
            dx = 0.12f * side; dy = -0.04f * d;
        });
        c["Groove"] = Clip("Groove", 4, rest, (float b, float[] m, ref float dy, ref float dx) =>
        {
            float d = Dip(b), hip = Mathf.Sin(b * Mathf.PI);
            Both(m, "Arm Down-Up", -0.35f, -0.35f); Both(m, "Arm Front-Back", 0.45f + 0.2f * hip, 0.45f - 0.2f * hip); Both(m, "Forearm Stretch", -0.85f, -0.85f);
            Both(m, "Hand In-Out", 0.3f * d, 0.3f * d);                                  // fists pumping in front
            Add(m, "Spine Left-Right", 0.14f * hip); Add(m, "Spine Twist Left-Right", -0.1f * hip); Add(m, "Chest Front-Back", 0.1f * d);
            Both(m, "Upper Leg Front-Back", -0.12f * d, -0.12f * d); Both(m, "Lower Leg Stretch", -0.25f * d, -0.25f * d);
            Add(m, "Head Nod Down-Up", -0.35f * Hit(b)); Add(m, "Neck Nod Down-Up", -0.15f * Hit(b));
            dx = 0.04f * hip; dy = -0.045f * d;
        });
        c["Sit"] = Clip("Sit", 2, rest, (float b, float[] m, ref float dy, ref float dx) =>
        {
            Both(m, "Upper Leg Front-Back", -0.55f, -0.55f); Both(m, "Lower Leg Stretch", -0.05f, -0.05f);   // DJ_rigged: NEGATIVE Front-Back = thigh forward (measured) Both(m, "Upper Leg In-Out", 0.12f, 0.12f);
            Both(m, "Arm Down-Up", -0.5f, -0.5f); Both(m, "Arm Front-Back", 0.55f, 0.55f); Both(m, "Forearm Stretch", -0.45f, -0.45f);   // forearms on the knees
            Add(m, "Spine Front-Back", 0.18f); Add(m, "Head Nod Down-Up", -0.25f * Hit(b) + 0.1f); Add(m, "Chest Left-Right", 0.05f * Mathf.Sin(b * Mathf.PI));
        });
        c["Bar"] = Clip("Bar", 4, rest, (float b, float[] m, ref float dy, ref float dx) =>
        {
            float w = Mathf.Sin(b * Mathf.PI * 0.5f);
            Add(m, "Left Arm Down-Up", -0.75f); Add(m, "Left Forearm Stretch", -0.2f);
            Add(m, "Right Arm Down-Up", -0.6f); Add(m, "Right Arm Front-Back", 0.3f); Add(m, "Right Forearm Stretch", -0.95f);    // cup at chest height
            Add(m, "Right Hand In-Out", 0.2f);
            Both(m, "Upper Leg In-Out", 0.05f, -0.05f); Add(m, "Spine Left-Right", 0.06f * w); Add(m, "Head Nod Down-Up", -0.2f * Hit(b));
            Both(m, "Lower Leg Stretch", -0.08f * Dip(b), -0.08f * Dip(b));
        });
        return c;
    }

    static readonly (string role, Vector3 pos, string variant, float height, int beat)[] Spots = {
        ("Bounce",   new Vector3(-2.6f, Apron, 7.1f), "pink",   1.70f, 0),
        ("HandsUp",  new Vector3(-0.9f, Apron, 7.8f), "yellow", 1.80f, 1),
        ("Groove",   new Vector3( 1.1f, Apron, 7.0f), "teal",   1.66f, 2),
        ("SideStep", new Vector3( 2.7f, Apron, 7.9f), "orange", 1.84f, 0),
        ("Bounce",   new Vector3( 0.2f, Apron, 8.6f), "purple", 1.74f, 1),
        ("Sit",      new Vector3(-5.6f, 0f, 10.4f),   "lime",   1.72f, 0),
        ("Sit",      new Vector3( 5.2f, 0f, 10.75f),  "white",  1.68f, 1),
        ("Bar",      new Vector3(-14f, Plaza, 14.6f), "red",    1.78f, 0) };

    static float StepY(float z) { if (z < 9f) return Apron; int i = Mathf.Clamp(Mathf.FloorToInt((z - 9f) / 0.35f), 0, 7); return Apron - 1.43f / 8f * (i + 1); }

    [MenuItem("Tools/DJ Set/Build NPCs")]
    public static string Build()
    {
        Avatar av = null; foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Body)) if (o is Avatar a) av = a;
        var bodyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Body);
        var tmp = (GameObject)Object.Instantiate(bodyPrefab); var hph = new HumanPoseHandler(av, tmp.transform); var rest = new HumanPose(); hph.GetHumanPose(ref rest); hph.Dispose(); Object.DestroyImmediate(tmp);
        var clips = BuildClips(rest);

        var ctrlPath = Dir + "/NPC.controller"; AssetDatabase.DeleteAsset(ctrlPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        var ls = ctrl.layers; ls[0].iKPass = true; ctrl.layers = ls;
        foreach (var kv in clips) ctrl.layers[0].stateMachine.AddState(kv.Key).motion = kv.Value;

        // materials: DJ material with the variant base map
        var djMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/DJ/source_tripo_static/Materials/3f128991-6bdb-4f8d-aab0-d3af25baf664.mat");
        if (!AssetDatabase.IsValidFolder(Dir + "/Materials")) AssetDatabase.CreateFolder(Dir, "Materials");
        Material Mat(string v)
        {
            var p = $"{Dir}/Materials/NPC_{v}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(djMat); AssetDatabase.CreateAsset(m, p); }
            m.CopyPropertiesFromMaterial(djMat); m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Textures/npc_{v}_basecolor.jpg")); EditorUtility.SetDirty(m); return m;
        }

        var chars = GameObject.Find("05_Characters"); var old = chars.transform.Find("NPCs"); if (old) Object.DestroyImmediate(old.gameObject);
        var root = new GameObject("NPCs").transform; root.SetParent(chars.transform, false);
        var djHead = GameObject.Find("DJ rigged")?.transform.position + Vector3.up * 1.5f ?? new Vector3(0, 3.3f, 2f);
        var cupMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.85f, 0.1f, 0.1f) };
        var cupPath = $"{Dir}/Materials/NPC_cup.mat"; AssetDatabase.DeleteAsset(cupPath); AssetDatabase.CreateAsset(cupMat, cupPath);
        var log = new System.Text.StringBuilder(); int idx = 0;
        foreach (var s in Spots)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(bodyPrefab, root); go.name = $"NPC {++idx} {s.role} ({s.variant})";
            bool sit = s.role == "Sit"; var pos = s.pos; if (sit) pos.y = StepY(s.pos.z + 0.35f);        // feet one tread lower than the seat
            float yaw = sit ? 0f : s.role == "Bar" ? 180f : Mathf.Atan2(0f - pos.x, 2f - pos.z) * Mathf.Rad2Deg; // dancers face the DJ
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0)); go.transform.localScale = Vector3.one * (s.height / 1.78f);
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) r.sharedMaterial = Mat(s.variant);
            var an = go.GetComponent<Animator>(); an.runtimeAnimatorController = ctrl; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var d = go.AddComponent<NPCDancer>(); d.state = s.role; d.beatsInClip = s.role == "Bounce" || s.role == "Sit" ? 2 : 4; d.startBeat = s.beat;
            d.lookWeight = s.role == "Bar" ? 0.35f : 0.6f;
            if (sit) d.seatY = StepY(s.pos.z);
            if (s.role == "Bar")
            {
                var hand = an.GetBoneTransform(HumanBodyBones.RightHand);
                var cup = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(cup.GetComponent<Collider>()); cup.name = "cup";
                cup.transform.SetParent(hand, false); cup.transform.localPosition = new Vector3(0f, 0.08f, 0.03f); cup.transform.localRotation = Quaternion.identity;
                cup.transform.localScale = new Vector3(0.08f, 0.06f, 0.08f) / go.transform.localScale.x; cup.GetComponent<MeshRenderer>().sharedMaterial = cupMat;
            }
            log.AppendLine($"{go.name}: at {pos:F2} yaw {yaw:0} height {s.height} start beat {s.beat}{(sit ? $" seat {d.seatY:F2}" : "")}");
        }
        var ppl = GameObject.Find("People (placeholders)"); if (ppl) ppl.SetActive(false);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(root.gameObject.scene); AssetDatabase.SaveAssets();
        return log.ToString();
    }
}
#endif
