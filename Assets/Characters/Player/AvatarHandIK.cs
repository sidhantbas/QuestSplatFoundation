// AvatarHandIK: pulls the guide's arms to the Blender gloves (Animator IK, Humanoid). Sits on the guide's Animator
// object; the controller's base layer has the IK pass on. The guide's own hand bones are hidden while the gloves are
// shown (PlayerAvatar), so only the wrist position matters here: the glove's bracer covers the join.
using UnityEngine;

[RequireComponent(typeof(Animator))]
public class AvatarHandIK : MonoBehaviour
{
    public PlayerAvatar avatar;
    [Tooltip("wrist behind the glove's grip point, in glove space (metres)")] public Vector3 wristOffset = new Vector3(0f, -0.01f, -0.085f);
    public float blendSpeed = 6f;
    Animator m_Anim; float m_WL, m_WR;

    void Awake() { m_Anim = GetComponent<Animator>(); }

    void OnAnimatorIK(int layer)
    {
        if (!avatar) return;
        float dt = Time.deltaTime;
        Reach(AvatarIKGoal.LeftHand, AvatarIKHint.LeftElbow, avatar.GloveFor(true), ref m_WL, -1f, dt);
        Reach(AvatarIKGoal.RightHand, AvatarIKHint.RightElbow, avatar.GloveFor(false), ref m_WR, 1f, dt);
    }

    void Reach(AvatarIKGoal goal, AvatarIKHint hint, Transform glove, ref float w, float side, float dt)
    {
        w = Mathf.MoveTowards(w, glove ? 1f : 0f, blendSpeed * dt);
        m_Anim.SetIKPositionWeight(goal, w); m_Anim.SetIKHintPositionWeight(hint, w * 0.8f);
        if (!glove) return;
        var wrist = glove.TransformPoint(wristOffset);
        m_Anim.SetIKPosition(goal, wrist);
        // elbows down and a little out, like holding a broom handle
        var t = transform; var shoulder = m_Anim.GetBoneTransform(goal == AvatarIKGoal.LeftHand ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        var mid = shoulder ? Vector3.Lerp(shoulder.position, wrist, 0.5f) : wrist;
        m_Anim.SetIKHintPosition(hint, mid - t.up * 0.25f + t.right * (0.18f * side) - t.forward * 0.05f);
    }
}
