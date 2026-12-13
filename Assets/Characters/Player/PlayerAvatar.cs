// PlayerAvatar: the guide is YOU. Its body stands under your head, its hands are the Blender gloves on your
// controllers (Animator IK pulls its arms to them, see AvatarHandIK), and it rides the wand when you fly.
//   First person : the camera is the guide's eyes; its head is hidden, so you see your own arms, hands, chest and
//                  legs when you look down, and both hands on/around the wand in flight.
//   Third person : your camera stays exactly where your head is (no extra camera motion = no added sickness);
//                  instead your whole body (avatar, gloves, wand) is shown a few metres in front of you, copying
//                  your movements. On a desktop it looks like a chase camera.
//   Toggle: left thumbstick click (VR) or V (keyboard).
// Flight: the guide leans into the wind with its legs trailing (the Fly clip), banks with your steering and bobs.
// Walking (9 Dec fix, measured with WalkSlipTest): the steps play at the speed you actually move, so the planted foot
// does not skate (the walk clip is 0.9 m/s; thumbstick walking is 1.4 m/s); the run clip only joins above `runFrom`;
// speed comes from the thumbstick (steady) or, for real steps, from your head averaged over 0.3 s (no head-bob jitter);
// and just before rendering the body is moved with the headset's final head pose, so it does not trail your view.
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

[DefaultExecutionOrder(100)]   // after WandJourney has moved the rig and the hands, before the Animator evaluates
public class PlayerAvatar : MonoBehaviour
{
    public enum View { First, Third }

    public WandJourney journey;
    public Transform xrOrigin, cameraOffset;
    public Camera head;
    public Animator body;                                   // the guide model (Humanoid, Player.controller)
    public Transform bodySpace;                             // mirrors the camera offset (+ the third-person shift)
    public View view = View.First;

    [Header("Third person (your body shown ahead of you)")]
    public Vector3 thirdWalk = new Vector3(0f, 0f, 2.6f);
    public Vector3 thirdFly = new Vector3(0f, -0.8f, 3.4f);
    public float shiftSmoothing = 5f;

    [Header("Body")]
    [Tooltip("the model's eye height at scale 1 (head bone + ~0.1 m)")] public float eyeHeight = 1.55f;
    public float neckBack = 0.12f;                          // the body stands this far behind your eyes
    public float turnDeadzone = 40f, turnRate = 240f;       // the body follows your head when you look this far away
    public float flyLean = 12f;

    [Header("Walking (steps match your speed)")]
    [Tooltip("ground speed of the walk clip (Strut Walking: 0.9 m/s)")] public float walkClipSpeed = 0.9f;
    [Tooltip("the run clip starts blending in above this speed")] public float runFrom = 2.6f;
    [Tooltip("speed the run clip is played for at rate 1 (not verified: the slip test cannot judge running)")] public float runClipSpeed = 3.2f;
    const float RunThreshold = 3.2f;                       // the run clip's position in the Player blend tree
    [Tooltip("fastest playback of the walk before the run takes over")] public float maxWalkRate = 2.9f;
    public ContinuousMoveProvider moveProvider;                // found automatically

    public static PlayerAvatar Instance { get; private set; }
    public Vector3 BodyShift => m_Shift;

    InputAction m_Toggle;
    Transform m_Head, m_LHandBone, m_RHandBone;
    SkinnedMeshRenderer[] m_Skins = new SkinnedMeshRenderer[0];
    Behaviour m_Foot;
    float m_Yaw, m_Speed, m_ToastT = -10f;
    Vector3 m_Shift, m_TrailLast; float m_ViewBlend, m_FlyBlend;
    Vector3 m_PlacedHead;                                  // head position the body was placed for (Update)
    readonly System.Collections.Generic.Queue<(float t, Vector3 p)> m_HeadTrail = new();
    TextMeshPro m_Toast;

    void Awake()
    {
        Instance = this;
        m_Toggle = new InputAction("view", InputActionType.Button, "<XRController>{LeftHand}/thumbstickClicked");
        m_Toggle.AddBinding("<Keyboard>/v"); m_Toggle.Enable();
        if (body)
        {
            m_Head = body.GetBoneTransform(HumanBodyBones.Head);
            m_LHandBone = body.GetBoneTransform(HumanBodyBones.LeftHand); m_RHandBone = body.GetBoneTransform(HumanBodyBones.RightHand);
            m_Skins = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            m_Foot = body.GetComponent("FootIK") as Behaviour;
            foreach (var s in m_Skins) s.updateWhenOffscreen = true;     // its bounds move with IK; never cull your own body
        }
        m_Yaw = xrOrigin ? xrOrigin.eulerAngles.y : 0f;
        if (!moveProvider) moveProvider = FindAnyObjectByType<ContinuousMoveProvider>();
    }

    void OnEnable() { Application.onBeforeRender += OnBeforeRender; }
    void OnDisable() { Application.onBeforeRender -= OnBeforeRender; }

    // The headset updates the camera once more just before drawing (TrackedPoseDriver "Update and Before Render"); the
    // body was placed in Update with the older head pose, so move it by the difference: it stays under your view.
    [BeforeRenderOrder(110)]
    void OnBeforeRender()
    {
        if (!body || !head) return;
        var d = head.transform.position - m_PlacedHead;
        if (!Flying) d.y = 0f;                                 // walking: the feet stay on the floor
        if (d.sqrMagnitude < 0.09f) body.transform.position += d;      // never carry a teleport or a snap
        m_PlacedHead = head.transform.position;
    }

    // how fast you are walking, without head bob: the thumbstick when it is used, else your head over the last 0.3 s
    float WalkSpeed(float dt)
    {
        var hp = head.transform.position; hp.y = 0f; float now = Time.time;
        if (m_HeadTrail.Count > 0 && (hp - m_TrailLast).sqrMagnitude > 0.36f) m_HeadTrail.Clear();   // a teleport / snap, not a step
        m_HeadTrail.Enqueue((now, hp)); m_TrailLast = hp;
        while (m_HeadTrail.Count > 2 && now - m_HeadTrail.Peek().t > 0.3f) m_HeadTrail.Dequeue();
        if (Flying) return 0f;
        if (moveProvider && moveProvider.isActiveAndEnabled && Tracked)
        {
            var a = moveProvider.leftHandMoveInput.ReadValue(); var b = moveProvider.rightHandMoveInput.ReadValue();
            float stick = Mathf.Clamp01(Mathf.Max(a.magnitude, b.magnitude));
            if (stick > 0.15f) return moveProvider.moveSpeed * stick;
        }
        var first = m_HeadTrail.Peek(); float span = now - first.t;
        if (span < 0.05f) return 0f;
        float v = (hp - first.p).magnitude / span;
        return v < 0.25f ? 0f : v;                              // standing still: small head sway is not a step
    }

    // blend-tree speed and playback rate so the planted foot keeps still on the ground
    void Gait(float s, out float param, out float rate)
    {
        if (s <= walkClipSpeed) { param = s; rate = 1f; return; }                                  // idle -> walk
        float walkTop = Mathf.Min(runFrom, walkClipSpeed * maxWalkRate);
        if (s <= walkTop) { param = walkClipSpeed; rate = s / walkClipSpeed; return; }             // walk, sped up
        if (s < runClipSpeed)
        {
            float t = (s - walkTop) / (runClipSpeed - walkTop);                                     // walk -> run
            param = Mathf.Lerp(walkClipSpeed, RunThreshold, t); rate = Mathf.Lerp(walkTop / walkClipSpeed, 1f, t); return;
        }
        param = RunThreshold; rate = s / runClipSpeed;                                              // run, sped up
    }

    void OnDestroy() { m_Toggle?.Dispose(); if (Instance == this) Instance = null; }

    static bool Tracked => UnityEngine.XR.XRSettings.isDeviceActive;
    bool Flying => journey && (journey.Airborne || journey.stage == WandJourney.Stage.Mount);

    void Update()
    {
        if (!body || !head) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        if (m_Toggle.WasPressedThisFrame()) { view = view == View.First ? View.Third : View.First; Toast(view == View.First ? "First person" : "Third person"); }

        // ---- which way the body faces ----
        var hf = head.transform.forward; hf.y = 0f; float headYaw = hf.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(hf).eulerAngles.y : m_Yaw;
        if (Flying)
        {
            var d = journey.flightDir; d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) m_Yaw = Mathf.MoveTowardsAngle(m_Yaw, Quaternion.LookRotation(d).eulerAngles.y, turnRate * dt);
        }
        else if (!Tracked) m_Yaw = headYaw;      // keyboard: the body always faces where the camera looks
        else
        {   // VR: the body only turns when you look well away, or walk (like a real neck)
            float off = Mathf.DeltaAngle(m_Yaw, headYaw);
            if (Mathf.Abs(off) > turnDeadzone || m_Speed > 0.4f) m_Yaw = Mathf.MoveTowardsAngle(m_Yaw, headYaw, turnRate * dt * (m_Speed > 0.4f ? 1.5f : 1f));
        }
        var yawRot = Quaternion.Euler(0f, m_Yaw, 0f);

        // ---- third person: the body (and hands, wand) shown ahead of you ----
        // the offset follows the camera's heading exactly on the keyboard (body stays centred in view, like a chase
        // camera), the body's heading in VR; only the switch itself (first <-> third, walk <-> fly) is eased
        float k = 1f - Mathf.Exp(-shiftSmoothing * dt);
        m_ViewBlend = Mathf.Lerp(m_ViewBlend, view == View.Third ? 1f : 0f, k);
        m_FlyBlend = Mathf.Lerp(m_FlyBlend, Flying ? 1f : 0f, k);
        if (m_ViewBlend < 0.001f) m_ViewBlend = 0f;
        m_Shift = Quaternion.Euler(0f, Tracked ? m_Yaw : headYaw, 0f) * Vector3.Lerp(thirdWalk, thirdFly, m_FlyBlend) * m_ViewBlend;
        if (journey) journey.bodyShift = m_Shift;
        if (bodySpace && cameraOffset && xrOrigin)
        {
            bodySpace.localPosition = cameraOffset.localPosition + xrOrigin.InverseTransformVector(m_Shift);
            bodySpace.localRotation = cameraOffset.localRotation;
        }

        // ---- place the body under the (shifted) eyes ----
        var eye = head.transform.position + m_Shift;
        float eyeAboveFloor = Mathf.Max(0.9f, head.transform.position.y - xrOrigin.position.y);
        float scale = Mathf.Clamp(eyeAboveFloor / eyeHeight, 0.85f, 1.25f);
        body.transform.localScale = Vector3.one * scale;
        var fwd = yawRot * Vector3.forward;
        var root = eye - fwd * neckBack * scale;
        Quaternion rot;
        if (Flying)
        {
            root.y = eye.y - eyeHeight * scale * 0.97f + 0.04f * Mathf.Sin(Time.time * 1.3f);       // hangs from your head, gentle bob
            float lean = flyLean + journey.speed * 1.2f;
            rot = yawRot * Quaternion.Euler(lean, 0f, journey.bank * 0.6f);
            root -= fwd * Mathf.Sin(lean * Mathf.Deg2Rad) * eyeHeight * scale;                      // lean around the shoulders: they stay behind your eyes
        }
        else
        {
            root.y = xrOrigin.position.y + m_Shift.y;
            rot = yawRot;
        }
        body.transform.SetPositionAndRotation(root, rot);
        m_PlacedHead = head.transform.position;

        // ---- animation ----
        // walking speed from YOUR movement (thumbstick or real steps), not the body's: the third-person slide and turning are not steps
        float v = WalkSpeed(dt);
        m_Speed = Mathf.Lerp(m_Speed, Mathf.Min(v, 6f), 1f - Mathf.Exp(-6f * dt));
        Gait(m_Speed, out float param, out float rate);
        body.SetFloat("Speed", param); body.SetFloat("WalkRate", rate);
        body.SetBool("Flying", Flying);
        if (m_Foot && m_Foot.enabled == Flying) m_Foot.enabled = !Flying;          // no foot planting in the air

        // your shadow only in third person (in first person it would be headless)
        var mode = view == View.Third ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        foreach (var s in m_Skins) if (s.shadowCastingMode != mode) s.shadowCastingMode = mode;

        UpdateToast();
    }

    void LateUpdate()
    {
        if (!body) return;
        // first person: no head in front of your eyes. The gloves replace the guide's own hands while they are shown.
        if (m_Head) m_Head.localScale = Vector3.one * (view == View.First ? 1e-4f : 1f);
        bool lGlove = journey && journey.leftHandModel && journey.leftHandModel.activeInHierarchy;
        bool rGlove = journey && ((journey.rightHandModel && journey.rightHandModel.activeInHierarchy) || (journey.gripHandModel && journey.gripHandModel.activeInHierarchy));
        if (m_LHandBone) m_LHandBone.localScale = Vector3.one * (lGlove ? 1e-4f : 1f);
        if (m_RHandBone) m_RHandBone.localScale = Vector3.one * (rGlove ? 1e-4f : 1f);
    }

    // the glove the guide's hand should reach for (null = no IK, let the animation move the arm)
    public Transform GloveFor(bool left)
    {
        if (!journey) return null;
        if (left) return journey.leftHandModel && journey.leftHandModel.activeInHierarchy ? journey.leftHandModel.transform : null;
        if (journey.gripHandModel && journey.gripHandModel.activeInHierarchy) return journey.gripHandModel.transform;
        return journey.rightHandModel && journey.rightHandModel.activeInHierarchy ? journey.rightHandModel.transform : null;
    }

    void Toast(string text)
    {
        if (!m_Toast)
        {
            var go = new GameObject("view toast"); go.transform.SetParent(head.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.18f, 1.1f);
            m_Toast = go.AddComponent<TextMeshPro>(); m_Toast.fontSize = 0.5f; m_Toast.alignment = TextAlignmentOptions.Center;
            m_Toast.rectTransform.sizeDelta = new Vector2(1f, 0.2f); m_Toast.outlineWidth = 0.2f; m_Toast.outlineColor = Color.black;
        }
        m_Toast.text = text; m_ToastT = Time.time; m_Toast.gameObject.SetActive(true);
    }

    void UpdateToast()
    {
        if (!m_Toast || !m_Toast.gameObject.activeSelf) return;
        float a = 1f - Mathf.Clamp01((Time.time - m_ToastT - 0.9f) / 0.4f);
        m_Toast.color = new Color(1f, 1f, 1f, a); if (a <= 0f) m_Toast.gameObject.SetActive(false);
    }
}
