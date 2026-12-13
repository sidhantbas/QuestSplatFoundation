// Tools ▸ Characters ▸ Build player body: the guide becomes the player (PlayerAvatar).
//   Guide_Fly.anim   procedural flying pose (lean into the wind, legs trailing, slow sway), retargets to any Humanoid
//   Player.controller  copy of Guide.controller + a "Flying" bool and a Fly state (IK pass on, for AvatarHandIK)
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class PlayerBuilder
{
    const string Fbx = "Assets/Characters/ActionMan/action_man_3d_model.fbx";
    const string Dir = "Assets/Characters/Player";

    [MenuItem("Tools/Characters/Build player body")]
    public static string Build()
    {
        Avatar av = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Fbx)) if (o is Avatar a) av = a;
        if (av == null || !av.isHuman) return "no humanoid avatar";
        var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
        var hph = new HumanPoseHandler(av, go.transform); var rest = new HumanPose(); hph.GetHumanPose(ref rest); hph.Dispose(); Object.DestroyImmediate(go);
        var baseM = (float[])rest.muscles.Clone();
        GuideBuilder.Set(baseM, "Left Arm Down-Up", -0.2f); GuideBuilder.Set(baseM, "Right Arm Down-Up", -0.2f);
        GuideBuilder.Set(baseM, "Left Forearm Stretch", 0.5f); GuideBuilder.Set(baseM, "Right Forearm Stretch", 0.5f);
        GuideBuilder.Set(baseM, "Left Arm Front-Back", 0.4f); GuideBuilder.Set(baseM, "Right Arm Front-Back", 0.4f);

        var fly = GuideBuilder.Clip("Guide_Fly", 3f, true, rest, baseM, (float t, float[] m, ref Vector3 root) =>
        {
            float w = t / 3f * 2f * Mathf.PI, s = Mathf.Sin(w), c = Mathf.Cos(w);
            // legs trail behind, knees soft, one leg a little ahead (a skier's / rider's stance), slow sway
            GuideBuilder.Add(m, "Left Upper Leg Front-Back", -0.30f + 0.05f * s);  GuideBuilder.Add(m, "Right Upper Leg Front-Back", -0.10f - 0.05f * s);
            GuideBuilder.Add(m, "Left Lower Leg Stretch", -0.35f + 0.06f * c);      GuideBuilder.Add(m, "Right Lower Leg Stretch", -0.55f - 0.06f * c);
            GuideBuilder.Add(m, "Left Upper Leg In-Out", 0.08f); GuideBuilder.Add(m, "Right Upper Leg In-Out", 0.08f);
            GuideBuilder.Add(m, "Left Foot Up-Down", -0.4f); GuideBuilder.Add(m, "Right Foot Up-Down", -0.35f);   // toes point back
            GuideBuilder.Add(m, "Spine Front-Back", 0.12f); GuideBuilder.Add(m, "Chest Front-Back", -0.08f);        // chest up into the wind
            GuideBuilder.Add(m, "Head Nod Down-Up", -0.1f);
            GuideBuilder.Add(m, "Spine Left-Right", 0.02f * s);
            root.y += 0.015f * c;
        });

        var src = Dir.Replace("Player", "Guide") + "/Guide.controller"; var dst = Dir + "/Player.controller";
        AssetDatabase.DeleteAsset(dst); AssetDatabase.CopyAsset(src, dst);
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(dst);
        ctrl.AddParameter("Flying", AnimatorControllerParameterType.Bool);
        var layers = ctrl.layers; layers[0].iKPass = true; ctrl.layers = layers;
        var sm = ctrl.layers[0].stateMachine; AnimatorState loco = null;
        foreach (var st in sm.states) if (st.state.name == "Locomotion") loco = st.state;
        var flyState = sm.AddState("Fly"); flyState.motion = fly;
        var tin = sm.AddAnyStateTransition(flyState); tin.AddCondition(AnimatorConditionMode.If, 0, "Flying"); tin.hasExitTime = false; tin.duration = 0.5f; tin.canTransitionToSelf = false;
        var tout = flyState.AddTransition(loco); tout.AddCondition(AnimatorConditionMode.IfNot, 0, "Flying"); tout.hasExitTime = false; tout.duration = 0.4f;
        AssetDatabase.SaveAssets();
        return "Guide_Fly + Player.controller built";
    }
}
