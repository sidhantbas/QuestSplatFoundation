using UnityEngine;

/// Foot placement for the guide, solved on the bones in LateUpdate (after the Animator has written this frame's pose).
/// While the character stands, each foot is planted on the real floor (layer FloorDetail: exact treads, risers and the
/// kit stairs, not the smoothed WalkSurface the controller rides on):
///   - targets start from this frame's animated foot (bone pose before any IK), so the clip's toe-out and foot pitch
///     are kept and only the floor difference is added
///   - heel and toe are probed separately: on a slope the foot pitches with the tread, on a stair nosing it stays level
///     on the end that has support instead of tipping into the riser; roll follows the tread normal (clamped)
///   - the hips drop just enough for the lower foot to reach its tread; each leg is a two-bone solve (knee keeps the
///     clip's bend plane), then the foot is turned onto the tread
///   - a planted foot stays locked to the floor while the body turns or sways; once it is pulled further than
///     releaseDistance / releaseAngle it lifts and is set down at the new spot (one foot at a time, short arc)
///   - everything fades with the Animator 'Speed' parameter, so walking plays the clip unchanged
/// Why not the Animator's IK pass: the guide's procedural clips carry no IK-goal curves, so GetIKPosition/Rotation return
/// a placeholder at the hips, and reading the bones there returns last frame's IK result (a feedback loop). That
/// feedback is what twisted the feet 70-110 degrees sideways at rest in the previous version.
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(Animator))]
public class FootIK : MonoBehaviour
{
    [Tooltip("Height of the model's pivot above its soles (0: the guide's CharacterController puts the soles on the pivot).")]
    public float pivotAboveSoles = 0f;
    [Tooltip("Animator 'Speed' below which the feet are fully planted (m/s).")]
    public float plantBelowSpeed = 0.25f;
    public float rayUp = 0.6f, rayDown = 0.6f, maxBodyDrop = 0.35f, smoothing = 12f;
    [Tooltip("Sole probes, metres from the ankle along the foot (heel behind, toe ahead).")]
    public float heelBack = 0.07f, toeAhead = 0.19f;
    [Tooltip("Height difference between heel and toe probes above which they are on different treads (a stair edge).")]
    public float edgeStep = 0.05f;
    public float maxPitch = 25f, maxRoll = 12f;
    [Tooltip("A locked foot steps once the animated foot is this far (m) or this rotated (deg) from it.")]
    public float releaseDistance = 0.12f, releaseAngle = 25f;
    public float stepTime = 0.28f, stepHeight = 0.07f;
    public LayerMask groundMask = ~0;
    [System.NonSerialized] public string debug;

    class Leg
    {
        public HumanBodyBones upperB, lowerB, footB, toesB;
        public Transform upper, lower, foot, toes;
        public bool locked, stepping, hit; public float t;
        public Vector3 fkPos, tPos, pos, from, outPos;
        public Quaternion fkRot, tRot, rot, fromRot, outRot;
    }

    Animator anim;
    Transform hips;
    float bodyOffset;
    readonly Leg L = new Leg { upperB = HumanBodyBones.LeftUpperLeg, lowerB = HumanBodyBones.LeftLowerLeg, footB = HumanBodyBones.LeftFoot, toesB = HumanBodyBones.LeftToes };
    readonly Leg R = new Leg { upperB = HumanBodyBones.RightUpperLeg, lowerB = HumanBodyBones.RightLowerLeg, footB = HumanBodyBones.RightFoot, toesB = HumanBodyBones.RightToes };
    static readonly int SpeedId = Animator.StringToHash("Speed");

    void Start()
    {
        anim = GetComponent<Animator>();
        if (!anim.isHuman) { enabled = false; return; }
        hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        foreach (var g in new[] { L, R })
        {
            g.upper = anim.GetBoneTransform(g.upperB); g.lower = anim.GetBoneTransform(g.lowerB);
            g.foot = anim.GetBoneTransform(g.footB); g.toes = anim.GetBoneTransform(g.toesB);
        }
    }

    void OnDisable() { L.locked = R.locked = L.stepping = R.stepping = false; bodyOffset = 0; }

    void LateUpdate()
    {
        if (!anim || !hips) return;
        float w = Mathf.Clamp01(1f - anim.GetFloat(SpeedId) / plantBelowSpeed);
        float sole = transform.position.y - pivotAboveSoles;

        // 1. this frame's animated pose, then where each foot should stand
        foreach (var g in new[] { L, R }) { g.fkPos = g.foot.position; g.fkRot = g.foot.rotation; Target(g, sole); }
        Lock(L, w, R.stepping);
        Lock(R, w, L.stepping);

        // 2. hips: drop so the lower foot can reach (never raise: the controller already stands on the highest support)
        float want = 0f;
        if (L.hit) want = Mathf.Min(want, L.outPos.y - L.fkPos.y);
        if (R.hit) want = Mathf.Min(want, R.outPos.y - R.fkPos.y);
        want = Mathf.Max(want, -maxBodyDrop) * w;
        bodyOffset = Mathf.Lerp(bodyOffset, want, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
        if (Mathf.Abs(bodyOffset) < 1e-4f && w <= 0f) { debug = "walking: clip only"; return; }
        hips.position += Vector3.up * bodyOffset;

        // 3. legs: two-bone solve to the target ankle, then the foot onto the tread
        foreach (var g in new[] { L, R })
        {
            bool use = g.hit && w > 0f;
            Solve(g, use ? Vector3.Lerp(g.fkPos, g.outPos, w) : g.fkPos);
            g.foot.rotation = use ? Quaternion.Slerp(g.fkRot, g.outRot, w) : g.fkRot;
        }
        debug = $"w {w:F2} body {bodyOffset:F3} L {State(L)} R {State(R)}";
    }

    static string State(Leg g) => !g.hit ? "no floor" : g.stepping ? "step" : g.locked ? "lock" : "free";

    // Where the foot would stand this frame: the animated foot moved onto the floor under it.
    void Target(Leg g, float sole)
    {
        Vector3 a = g.fkPos; Quaternion q = g.fkRot;
        g.tPos = a; g.tRot = q; g.hit = false;
        Vector3 fwd = g.toes ? g.toes.position - a : transform.forward;
        fwd = Vector3.ProjectOnPlane(fwd, Vector3.up);
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        fwd.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, fwd);
        Vector3 flat = new Vector3(a.x, sole, a.z);
        bool hh = Probe(flat - fwd * heelBack, sole, out float yh, out _);
        bool ht = Probe(flat + fwd * toeAhead, sole, out float yt, out _);
        bool hb = Probe(flat + fwd * (toeAhead * 0.6f), sole, out float yb, out Vector3 nb);
        if (!hh && !ht && !hb) return;
        g.hit = true;
        float lift = a.y - sole;                     // ankle height above the ground in the clip (incl. any lift)
        float floor; Vector3 n = Vector3.up;
        if (hh && ht && Mathf.Abs(yt - yh) <= edgeStep)
        {
            // one surface: pitch with it (heel -> toe), roll from the ball probe's normal
            float pitch = Mathf.Clamp(Mathf.Atan2(yt - yh, heelBack + toeAhead) * Mathf.Rad2Deg, -maxPitch, maxPitch);
            float roll = hb ? Mathf.Clamp(Vector3.SignedAngle(Vector3.up, Vector3.ProjectOnPlane(nb, fwd), fwd), -maxRoll, maxRoll) : 0f;
            n = Quaternion.AngleAxis(roll, fwd) * Quaternion.AngleAxis(-pitch, side) * Vector3.up;
            floor = Mathf.Lerp(yh, yt, heelBack / (heelBack + toeAhead));
        }
        else
        {
            // stair edge (or only part of the sole over the floor): stay level on the highest support
            floor = Mathf.Max(hh ? yh : float.MinValue, Mathf.Max(ht ? yt : float.MinValue, hb ? yb : float.MinValue));
        }
        g.tPos = new Vector3(a.x, floor + lift, a.z);
        g.tRot = Quaternion.FromToRotation(Vector3.up, n) * q;
    }

    bool Probe(Vector3 at, float sole, out float y, out Vector3 normal)
    {
        y = 0; normal = Vector3.up; float best = float.MaxValue; bool any = false;
        var origin = new Vector3(at.x, sole + rayUp, at.z);
        foreach (var h in Physics.RaycastAll(origin, Vector3.down, rayUp + rayDown, groundMask & ~(1 << 2), QueryTriggerInteraction.Ignore))
        {
            if (h.transform.root == transform.root || h.normal.y < 0.5f || h.distance >= best) continue;
            best = h.distance; y = h.point.y; normal = h.normal; any = true;
        }
        return any;
    }

    // Foot locking: a standing foot keeps its spot on the floor; when the body has turned or moved away it steps.
    void Lock(Leg g, float w, bool otherStepping)
    {
        if (!g.hit || w < 0.6f) { g.locked = g.stepping = false; g.outPos = g.tPos; g.outRot = g.tRot; return; }   // walking: the clip leads
        if (!g.locked) { g.locked = true; g.pos = g.tPos; g.rot = g.tRot; }
        if (g.stepping)
        {
            g.t += Time.deltaTime / stepTime;
            float u = Mathf.Clamp01(g.t), s = Mathf.SmoothStep(0f, 1f, u);
            g.outPos = Vector3.Lerp(g.from, g.tPos, s) + Vector3.up * (stepHeight * Mathf.Sin(Mathf.PI * u));
            g.outRot = Quaternion.Slerp(g.fromRot, g.tRot, s);
            if (u >= 1f) { g.stepping = false; g.pos = g.tPos; g.rot = g.tRot; }
            return;
        }
        Vector3 d = g.tPos - g.pos; d.y = 0;
        float ang = Quaternion.Angle(g.rot, g.tRot);
        if (d.magnitude > 0.8f) { g.pos = g.tPos; g.rot = g.tRot; }                    // teleported: just re-plant
        else if (!otherStepping && (d.magnitude > releaseDistance || ang > releaseAngle))
        { g.stepping = true; g.t = 0f; g.from = g.pos; g.fromRot = g.rot; }
        g.outPos = g.pos; g.outRot = g.rot;
    }

    // Two-bone IK: set the knee angle so hip->ankle has the target length, then swing the thigh onto the target.
    void Solve(Leg g, Vector3 target)
    {
        Vector3 a = g.upper.position, b = g.lower.position, c = g.foot.position;
        float lab = (b - a).magnitude, lbc = (c - b).magnitude;
        float lat = Mathf.Clamp((target - a).magnitude, Mathf.Abs(lab - lbc) + 0.01f, lab + lbc - 0.002f);
        Vector3 u = a - b, v = c - b;
        float cur = Vector3.Angle(u, v);
        float want = Mathf.Acos(Mathf.Clamp((lab * lab + lbc * lbc - lat * lat) / (2f * lab * lbc), -1f, 1f)) * Mathf.Rad2Deg;
        Vector3 axis = Vector3.Cross(u, v);
        if (axis.sqrMagnitude < 1e-8f) axis = -transform.right;                       // straight leg: knee bends forward
        g.lower.rotation = Quaternion.AngleAxis(want - cur, axis.normalized) * g.lower.rotation;
        g.upper.rotation = Quaternion.FromToRotation(g.foot.position - a, target - a) * g.upper.rotation;
    }
}
