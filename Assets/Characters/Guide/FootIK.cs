using UnityEngine;

/// Plants the feet on the real floor (Walkable colliders, stairs, ramps) while the character stands: each foot goes
/// onto the tread under it, aligned to its slope, and the hips drop so a foot on a lower step can reach it. Fades out
/// as the character starts walking (procedural clips carry no foot-contact data; with mocap clips the same component
/// can stay on while walking, see Assets/Characters/ROADMAP.md). Needs the Animator layer's IK pass.
[RequireComponent(typeof(Animator))]
public class FootIK : MonoBehaviour
{
    [Tooltip("Height of the model's pivot above its soles (measured in Play mode: 0 for the Tripo ActionMan).")]
    public float pivotAboveSoles = 0f;
    [Tooltip("Animator 'Speed' below which the feet are fully planted (m/s).")]
    public float plantBelowSpeed = 0.25f;
    public float rayUp = 0.6f, rayDown = 0.6f, maxBodyDrop = 0.35f, smoothing = 10f;
    public LayerMask groundMask = ~0;
    [System.NonSerialized] public string debug;

    Animator anim;
    float ankleL, ankleR, bodyOffset;
    static readonly int SpeedId = Animator.StringToHash("Speed");

    void Start()
    {
        anim = GetComponent<Animator>();
        float sole = transform.position.y - pivotAboveSoles;
        ankleL = Mathf.Max(0.04f, anim.GetBoneTransform(HumanBodyBones.LeftFoot).position.y - sole);    // bind pose
        ankleR = Mathf.Max(0.04f, anim.GetBoneTransform(HumanBodyBones.RightFoot).position.y - sole);
    }

    void OnAnimatorIK(int layer)
    {
        if (!anim) return;
        float w = Mathf.Clamp01(1f - anim.GetFloat(SpeedId) / plantBelowSpeed);
        float sole = transform.position.y - pivotAboveSoles;
        bool hL = Floor(HumanBodyBones.LeftFoot, out var pL, out var nL);
        bool hR = Floor(HumanBodyBones.RightFoot, out var pR, out var nR);
        float want = 0f;
        if (hL) want = Mathf.Min(want, pL.y - sole);
        if (hR) want = Mathf.Min(want, pR.y - sole);
        want = Mathf.Max(want, -maxBodyDrop) * w;
        bodyOffset = Mathf.Lerp(bodyOffset, want, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
        anim.bodyPosition += Vector3.up * bodyOffset;
        Plant(AvatarIKGoal.LeftFoot, HumanBodyBones.LeftFoot, hL, pL, nL, ankleL, w);
        Plant(AvatarIKGoal.RightFoot, HumanBodyBones.RightFoot, hR, pR, nR, ankleR, w);
        debug = $"w {w:F2} body {bodyOffset:F2} floorL {(hL ? pL.y : float.NaN):F2} floorR {(hR ? pR.y : float.NaN):F2}";
    }

    bool Floor(HumanBodyBones foot, out Vector3 point, out Vector3 normal)
    {
        // horizontal position of the foot (last pose; good enough for a planted foot), vertical ray from above
        Vector3 p = anim.GetBoneTransform(foot).position;
        point = p; normal = Vector3.up;
        var origin = new Vector3(p.x, transform.position.y + rayUp, p.z);
        foreach (var h in Physics.RaycastAll(origin, Vector3.down, rayUp + rayDown, groundMask, QueryTriggerInteraction.Ignore))
        {
            if (h.transform.root == transform.root) continue;
            if (point == p || h.point.y > point.y) { point = h.point; normal = h.normal; }
        }
        return point != p;
    }

    void Plant(AvatarIKGoal goal, HumanBodyBones foot, bool hit, Vector3 floor, Vector3 normal, float ankle, float w)
    {
        if (!hit || w <= 0f) { anim.SetIKPositionWeight(goal, 0); anim.SetIKRotationWeight(goal, 0); return; }
        var bone = anim.GetBoneTransform(foot);
        anim.SetIKPosition(goal, new Vector3(bone.position.x, floor.y + ankle, bone.position.z));
        anim.SetIKRotation(goal, Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up), Vector3.up) * Quaternion.Inverse(transform.rotation) * bone.rotation);
        anim.SetIKPositionWeight(goal, w);
        anim.SetIKRotationWeight(goal, w * 0.5f);
    }
}
