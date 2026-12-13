// The opening of the DJ-set experience:
//   1 Call     you start on the meadow, ~200 m below the temple. The music is faint. The DJ calls you over the PA.
//   2 Wand     the wand waits in the old forest behind you, floating over a mossy rock in a clearing. Follow the
//              fireflies down the trail, reach out and squeeze grip or trigger near it (G on the keyboard, within 3.5 m).
//              You walk there yourself (the guide is your body: first or third person, see PlayerAvatar).
//   3 Mount    the wand flies into your right hand (gloved first-person hands, modelled in Blender), or in front
//              of you in keyboard mode. "Hold the trigger to fly."
//   4 Flight   a guided path over the hill (baked by JourneyBuilder). Trigger = throttle (analogue; Space in the
//              editor); let go and you glide to a hover. Speed has inertia, the wand banks and pitches with the path,
//              wind gets louder with speed, and a comfort vignette closes in as you speed up. The rig never turns:
//              you always face the temple and can look round freely.
//              Steering: you fly inside a corridor around the path (12 m each side, 2 m below to 9 m above). Point the
//              wand hand left/right/up/down to steer, or push the left thumbstick (keyboard A/D or arrows). Let go and
//              you drift back to the path; the corridor narrows to zero before the landing. Five rings hang along the
//              route, off to the side: fly through them for a chime. The view never rolls, the horizon stays level.
//   5 Landing  it slows down on its own before the plaza, puts you down, and gives your walking back.
//   6 Free     after the finale (BeatDrop), A (right controller; F on the keyboard) takes the wand again: fly anywhere
//              over the town and the temple. Point the wand where you want to go and hold the trigger (diving is a
//              little faster); walls and roofs make you slide along them; A again glides you down to the ground.
// Wand weight (9 Dec): the wand's head lags a few degrees behind fast hand moves and springs back (a damped spring on
// the visual parts only: the glove and the steering stay exactly on the controller).
// Keys (editor): G grab, Space/W fly, A/D or arrows steer, L skip to landing.
using UnityEngine;
using UnityEngine.InputSystem;

public class WandJourney : MonoBehaviour
{
    [Header("Rig")]
    public Transform xrOrigin;
    public Transform cameraOffset;
    public Camera head;
    public CharacterController body;
    public GameObject locomotion;              // Move / Turn / Gravity providers: off while flying
    [Tooltip("off = start on the plaza like before (no journey)")] public bool startOnMeadow = true;
    public JourneyStartScreen startScreen;     // title card: nothing starts until you press

    [Header("Path (baked by Tools > DJ Set > Build wand journey)")]
    public Vector3[] path;                     // rig-origin positions, evenly spaced
    public float spacing = 0.5f;
    public float facingYaw = 180f;

    [Header("Flight")]
    public float cruiseSpeed = 6.5f;           // ~35 s over the hill: long enough to feel like a scene
    public float accel = 2.5f;                 // m/s^2 while the trigger is held
    public float drag = 3f;                    // m/s^2 when you let go
    public float landingBrake = 2.2f;          // m/s^2 used to stop softly at the end
    [Tooltip("testing: >= 0 overrides the trigger")] public float debugThrottle = -1f;

    [Header("Steering (corridor around the path)")]
    public bool steering = true;
    public float corridorSide = 12f, corridorDown = 2f, corridorUp = 9f;   // metres from the baked path
    public float steerSpeed = 4.5f, climbSpeed = 2.5f;                     // m/s at full deflection
    public float returnRate = 0.35f;                                       // 1/s drift back to the path when not steering
    [Tooltip("hand points this many degrees off the rig forward = full steer")] public float pointFullDeg = 35f;
    public float clearance = 2.2f;                                         // never closer than this above the ground
    [Tooltip("faster steering at speed: steer speed x (0.6 + 0.6 x speed / cruise)")] public bool steerScalesWithSpeed = true;

    [Header("Free flight (after the finale: A to take off and to land)")]
    public float freeSpeed = 9f, freeAccel = 4f, freeDrag = 3f;
    public float freeClearance = 1.2f, freeCeiling = 60f;                 // metres above the ground below you
    public Vector2 freeBoundsX = new Vector2(-115f, 95f), freeBoundsZ = new Vector2(-25f, 240f);
    [HideInInspector] public bool freeFlightUnlocked;                     // BeatDrop sets it after the finale

    [Header("Wand weight (damped spring on the wand's head)")]
    public float wandStiffness = 350f, wandDamping = 24f, wandMaxLag = 9f;
    [Tooltip("testing: overrides the steering input when not zero")] public Vector2 debugSteer;

    [Header("First-person hands (Blender gloves)")]
    public GameObject leftHandModel, rightHandModel;   // open gloves; they ride the controller anchors (grip pose)
    public GameObject gripHandModel;                    // glove closed round the wand: a child of the wand, shown while held
    [Tooltip("keyboard mode: where the wand hand sits, from the eyes (rig space)")] public Vector3 desktopHoldOffset = new Vector3(0.13f, -0.42f, 0.30f);
    public Vector3 desktopHoldEuler = new Vector3(-8f, -6f, 0f);
    public Vector3 desktopLeftOffset = new Vector3(-0.22f, -0.40f, 0.30f), desktopLeftEuler = new Vector3(-25f, 15f, 20f);
    [Tooltip("VR: extra rotation of the gloves and the held wand on the controller, if they sit wrong in the headset (mirrored for the left glove)")]
    public Vector3 vrHoldEuler = Vector3.zero;
    Quaternion VrHold(bool left = false) => Quaternion.Euler(vrHoldEuler.x, left ? -vrHoldEuler.y : vrHoldEuler.y, left ? -vrHoldEuler.z : vrHoldEuler.z);

    [Header("Forest quest")]
    public Transform wandPedestal;                      // where the wand waits (the top of the rock in the clearing)
    public GameObject forestTrail;                      // fireflies along the trail; hidden once you fly
    public float grabReach = 3.5f;                      // keyboard / fallback grab range
    public float startBlend = 35f;                      // metres of flight over which you join the baked path
    [Tooltip("hand anchors live here (PlayerAvatar shifts it for third person); empty = the camera offset")] public Transform bodySpace;
    [HideInInspector] public Vector3 bodyShift;          // world offset of your body from the tracked pose (third person)

    [Header("Rings")]
    public int ringCount = 5;
    public float ringRadius = 2.4f;
    public Material ringMaterial;                                          // empty = the wand star material

    [Header("Wand")]
    public Transform wand;                     // pivot at the grip; +Z = towards the star
    public TrailRenderer sparkles;
    public Material vignetteMaterial;          // transparent, vertex-colour (made by the builder)

    [Header("Audio")]
    [Range(0, 1)] public float flightSoundtrack = 0.6f;   // level of the 2D song layer while flying
    public AudioSource voice, wind, sfx;
    public System.Action<int, int> onRing;         // (ring index along the path, rings passed so far): FestivalLights listens
    [HideInInspector] public bool welcomeOverride; // BeatDrop greets you with your score instead of the plain welcome
    public int RingCount => m_Rings != null ? m_Rings.Length : 0;
    public AudioClip callClip, grabClip, flyClip, welcomeClip, chimeClip;

    public enum Stage { Title, Call, Wand, Mount, Flight, Landed, Free }
    public bool Airborne => stage == Stage.Flight || stage == Stage.Free;
    public Stage stage { get; private set; }
    public float speed { get; private set; }
    public float distance { get; private set; }
    public float Length => path == null || path.Length < 2 ? 0 : (path.Length - 1) * spacing;

    InputAction m_LPos, m_RPos, m_LGrip, m_RGrip, m_LTrig, m_RTrig, m_LRot, m_RRot, m_LStick;
    Vector2 m_Off, m_OffVel;                               // x = right of the path, y = above it (metres)
    public Vector2 steerOffset => m_Off;
    public Vector2 steerInput { get; private set; }
    public float bank => m_Bank;                              // wand / body roll in degrees (for the avatar)
    public Vector3 flightDir { get; private set; } = Vector3.forward;
    public bool NearWand => wand && wand.gameObject.activeInHierarchy && stage == Stage.Wand && FlatDist(EyeWorld, wand.position) < grabReach;
    Vector3 EyeWorld => head.transform.position + bodyShift;
    static float FlatDist(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }
    Vector3 m_StartOff; bool m_SaidGrab, m_MusicOn;          // this frame's steering (-1..1), after the corridor fade
    public bool atCorridorEdge { get; private set; }         // pushing against the corridor wall (WandFlightFeel ticks)
    float m_PitchS;
    public int ringsPassed { get; private set; }
    struct Ring { public Transform t; public LineRenderer lr; public float s; public Vector2 off; public bool hit; public float hitTime; }
    Ring[] m_Rings = new Ring[0];
    Transform m_LHand, m_RHand; float m_StageTime, m_WaitTime; Vector3 m_WandFrom; Quaternion m_WandFromRot;
    Transform m_Vignette; Material m_VigMat; float m_Vig; Vector3 m_PrevDir; float m_Bank;

    void Awake()
    {
        InputAction A(string n, string bind, InputActionType t = InputActionType.Value) { var a = new InputAction(n, t, bind); a.Enable(); return a; }
        m_LPos = A("lpos", "<XRController>{LeftHand}/devicePosition"); m_RPos = A("rpos", "<XRController>{RightHand}/devicePosition");
        m_LGrip = A("lgrip", "<XRController>{LeftHand}/grip"); m_RGrip = A("rgrip", "<XRController>{RightHand}/grip");
        m_LTrig = A("ltrig", "<XRController>{LeftHand}/trigger"); m_RTrig = A("rtrig", "<XRController>{RightHand}/trigger");
        m_LRot = A("lrot", "<XRController>{LeftHand}/deviceRotation"); m_RRot = A("rrot", "<XRController>{RightHand}/deviceRotation");
        m_LStick = A("lstick", "<XRController>{LeftHand}/thumbstick");
        m_LHand = Hand("left hand (journey)"); m_RHand = Hand("right hand (journey)");
        if (vignetteMaterial) BuildVignette();
        foreach (var (model, anchor) in new[] { (leftHandModel, m_LHand), (rightHandModel, m_RHand) })
        {   // the glove replaces the orb: grip pose of the controller = the glove's own frame
            if (!model) continue;
            model.transform.SetParent(anchor, false); model.transform.localPosition = Vector3.zero; model.transform.localRotation = VrHold(anchor == m_LHand);
            if (anchor.childCount > 0) anchor.GetChild(0).gameObject.SetActive(false);
        }
        if (gripHandModel) gripHandModel.SetActive(false);
    }

    bool Tracked => UnityEngine.XR.XRSettings.isDeviceActive && m_RPos.controls.Count > 0;
    bool Held => stage == Stage.Flight || stage == Stage.Free || (stage == Stage.Mount && m_StageTime > 0.45f);
    // where the wand is held: your right controller in VR, a fixed pose in front of you in keyboard mode
    (Vector3 pos, Quaternion rot) HoldPose()
    {
        if (Tracked) return (m_RHand.position, m_RHand.rotation * VrHold());
        var local = xrOrigin.InverseTransformPoint(EyeWorld) + desktopHoldOffset;
        return (xrOrigin.TransformPoint(local), xrOrigin.rotation * Quaternion.Euler(desktopHoldEuler));
    }

    void OnDestroy() { foreach (var a in new[] { m_LPos, m_RPos, m_LGrip, m_RGrip, m_LTrig, m_RTrig, m_LRot, m_RRot, m_LStick }) a?.Dispose(); }

    Transform Hand(string n)
    {   // a small glowing orb so you can see where your hands are (the rig has no hand models)
        var t = new GameObject(n).transform; t.SetParent(bodySpace ? bodySpace : cameraOffset, false);
        var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(orb.GetComponent<Collider>());
        orb.transform.SetParent(t, false); orb.transform.localScale = Vector3.one * 0.035f;
        if (wand) { var star = wand.Find("star"); if (star) orb.GetComponent<MeshRenderer>().sharedMaterial = star.GetComponent<MeshRenderer>().sharedMaterial; }
        t.gameObject.SetActive(false); return t;
    }

    void Start()
    {
        if (!startOnMeadow || path == null || path.Length < 2) { if (wand) wand.gameObject.SetActive(false); if (MusicClock.Instance) MusicClock.Instance.Play(); stage = Stage.Landed; enabled = false; return; }
        SetFlying(true);                                                              // no walking under the title card
        xrOrigin.SetPositionAndRotation(path[0], Quaternion.Euler(0, facingYaw, 0));
        wand.gameObject.SetActive(false); if (sparkles) sparkles.emitting = false;
        if (steering) BuildRings();
        Go(startScreen ? Stage.Title : Stage.Call);
    }

    void Go(Stage s) { stage = s; m_StageTime = 0; }

    void SetFlying(bool on)
    {
        if (body) body.enabled = !on;
        if (locomotion) locomotion.SetActive(!on);
    }

    void Say(AudioClip c) { if (!c || !voice) return; voice.clip = c; voice.Play(); Subtitles.Say(c); }
    bool Talking => voice && voice.isPlaying;

    float Throttle()
    {
        float t = Mathf.Max(m_LTrig.ReadValue<float>(), m_RTrig.ReadValue<float>());
        if (Keyboard.current != null && (Keyboard.current.spaceKey.isPressed || Keyboard.current.wKey.isPressed)) t = 1f;
        if (debugThrottle >= 0) t = debugThrottle;
        return t;
    }

    void Update()
    {
        m_StageTime += Time.deltaTime;
        if (MusicClock.Instance) MusicClock.Instance.Duck(Talking);
        TrackHands();
        if (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame && stage < Stage.Landed) { if (stage < Stage.Flight) Mount(true); distance = Length - 0.01f; }
        switch (stage)
        {
            case Stage.Title: if (startScreen.Started) { Go(Stage.Call); if (wandPedestal) { SetFlying(false); ShowWand(); } } break;
            case Stage.Call:
                if (m_StageTime > 1.5f && m_StageTime < 2f && !Talking && voice.clip != callClip) Say(callClip);
                if (wandPedestal) { WandHover(); if (m_StageTime > 2.2f) Go(Stage.Wand); }       // you can set off while the DJ talks
                else if (m_StageTime > 2.5f && !Talking) { if (MusicClock.Instance) MusicClock.Instance.Play(); Say(grabClip); ShowWand(); Go(Stage.Wand); }
                break;
            case Stage.Wand:
                WandHover(); TryGrab();
                if (wandPedestal && !m_MusicOn && !Talking) { m_MusicOn = true; if (MusicClock.Instance) MusicClock.Instance.Play(); }
                if (wandPedestal && !m_SaidGrab && NearWand && !Talking) { m_SaidGrab = true; Say(grabClip); }   // "there it is!"
                break;
            case Stage.Mount: MountMotion(); break;
            case Stage.Flight: Fly(); break;
            case Stage.Landed: if (freeFlightUnlocked && PressedA()) StartFreeFlight(); break;
            case Stage.Free: if (PressedA() && !m_FreeLanding) { m_FreeLanding = true; Subtitles.Show("Landing...", 2f); } FreeFly(); break;
        }
        UpdateVignette();
        if (wind) { float k = speed / cruiseSpeed; wind.volume = Mathf.Lerp(wind.volume, stage == Stage.Landed ? 0f : 0.05f + 0.3f * k, Time.deltaTime * 3f); wind.pitch = 0.75f + 0.5f * k; }
    }

    // ---------- hands ----------
    void TrackHands()
    {
        bool tracked = UnityEngine.XR.XRSettings.isDeviceActive, held = Held;
        foreach (var (h, p, r) in new[] { (m_LHand, m_LPos, m_LRot), (m_RHand, m_RPos, m_RRot) })
        {
            bool on = tracked && p.controls.Count > 0;
            if (h.gameObject.activeSelf != on) h.gameObject.SetActive(on);
            if (on) { h.localPosition = p.ReadValue<Vector3>(); if (r.controls.Count > 0) h.localRotation = r.ReadValue<Quaternion>(); }
        }
        if (!tracked && leftHandModel)
        {   // keyboard mode: show the free left hand in front of you while you ride, like the reference shot
            bool on = held; if (m_LHand.gameObject.activeSelf != on) m_LHand.gameObject.SetActive(on);
            if (on) { m_LHand.localPosition = head.transform.localPosition + desktopLeftOffset; m_LHand.localRotation = Quaternion.Euler(desktopLeftEuler); }
        }
        if (rightHandModel && rightHandModel.activeSelf == held) rightHandModel.SetActive(!held);   // the right glove moves onto the wand
        if (gripHandModel && gripHandModel.activeSelf != held) gripHandModel.SetActive(held);
    }

    // ---------- wand ----------
    Vector3 HeadFloor => new Vector3(head.transform.position.x, xrOrigin.position.y, head.transform.position.z);
    float HeadHeight => Mathf.Max(1.0f, head.transform.position.y - xrOrigin.position.y);

    void ShowWand()
    {
        var fwd = xrOrigin.forward;
        wand.position = wandPedestal ? wandPedestal.position + Vector3.up * 0.9f : HeadFloor + fwd * 0.55f + Vector3.up * (HeadHeight - 0.4f);
        wand.rotation = Quaternion.LookRotation(Vector3.up, -fwd);         // standing up, star on top
        wand.localScale = Vector3.one * 0.01f; wand.gameObject.SetActive(true);
        if (sfx && chimeClip) sfx.PlayOneShot(chimeClip, 0.8f);
    }

    void WandHover()
    {
        m_WaitTime += Time.deltaTime;
        wand.localScale = Vector3.one * Mathf.Min(1f, wand.localScale.x + Time.deltaTime * 2f);
        var basePos = wandPedestal ? wandPedestal.position + Vector3.up * 0.9f : HeadFloor + xrOrigin.forward * 0.55f + Vector3.up * (HeadHeight - 0.4f);
        wand.position = Vector3.Lerp(wand.position, basePos + Vector3.up * 0.04f * Mathf.Sin(Time.time * 2f), Time.deltaTime * 4f);
        wand.rotation = Quaternion.AngleAxis(40f * Time.deltaTime, Vector3.up) * wand.rotation;
    }

    void TryGrab()
    {
        bool inReach = !wandPedestal || FlatDist(EyeWorld, wand.position) < grabReach;
        if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame && inReach) { Mount(); return; }
        float lp = Mathf.Max(m_LGrip.ReadValue<float>(), m_LTrig.ReadValue<float>()), rp = Mathf.Max(m_RGrip.ReadValue<float>(), m_RTrig.ReadValue<float>());
        bool lNear = m_LHand.gameObject.activeSelf && Vector3.Distance(m_LHand.position, wand.position) < 0.45f;
        bool rNear = m_RHand.gameObject.activeSelf && Vector3.Distance(m_RHand.position, wand.position) < 0.45f;
        if ((lNear && lp > 0.5f) || (rNear && rp > 0.5f) || (inReach && m_WaitTime > 10f && Mathf.Max(lp, rp) > 0.5f)) Mount();
    }


    public void ForceMount() { if (stage == Stage.Wand || stage == Stage.Call) Mount(); }

    void Mount(bool instant = false)
    {
        if (!wand.gameObject.activeSelf) { ShowWand(); }
        SetFlying(true);
        // a snap turn (like the XRI snap turn) so you face the way you will fly; the take-off point blends into the path
        var hf = head.transform.forward; hf.y = 0; var df = Dir(0); df.y = 0;
        if (hf.sqrMagnitude > 1e-4f && df.sqrMagnitude > 1e-4f) xrOrigin.RotateAround(head.transform.position, Vector3.up, Vector3.SignedAngle(hf, df, Vector3.up));
        m_StartOff = xrOrigin.position - path[0];
        if (forestTrail) forestTrail.SetActive(false);
        m_WandFrom = wand.position; m_WandFromRot = wand.rotation; wand.localScale = Vector3.one;
        wand.SetParent(xrOrigin, true);
        if (sfx && chimeClip) sfx.PlayOneShot(chimeClip, 1f);
        Say(flyClip); Go(Stage.Mount);
        if (MusicClock.Instance) { MusicClock.Instance.Play(); MusicClock.Instance.soundtrackLevel = flightSoundtrack; }
        if (instant) { m_StageTime = 99f; MountMotion(); }
    }

    void MountMotion()
    {
        float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(m_StageTime / 0.9f));
        var (to, toRot) = HoldPose();
        wand.SetPositionAndRotation(Vector3.Lerp(m_WandFrom, to, k) + Vector3.up * 0.25f * Mathf.Sin(k * Mathf.PI), Quaternion.Slerp(m_WandFromRot, toRot, k));
        if (k >= 1f) { if (sparkles) { sparkles.Clear(); sparkles.emitting = true; } m_PrevDir = Dir(0); Go(Stage.Flight); }
    }

    // ---------- flight ----------
    Vector3 Sample(float s)
    {
        float f = Mathf.Clamp(s / spacing, 0, path.Length - 1.001f); int i = (int)f;
        return Vector3.Lerp(path[i], path[i + 1], f - i);
    }
    Vector3 Dir(float s) { var d = Sample(s + 1.5f) - Sample(s - 1.5f); return d.sqrMagnitude > 1e-6f ? d.normalized : xrOrigin.forward; }

    void Fly()
    {
        float dt = Time.deltaTime, left = Length - distance, t = Throttle();
        float target = t * cruiseSpeed;
        speed = speed < target ? Mathf.MoveTowards(speed, target, accel * dt) : Mathf.MoveTowards(speed, target, drag * dt);
        speed = Mathf.Min(speed, Mathf.Sqrt(2f * landingBrake * Mathf.Max(left, 0f)) + 0.35f);   // soft landing
        if (left < 6f) speed = Mathf.Max(speed, 0.6f);                                             // always finishes
        distance = Mathf.Min(Length, distance + speed * dt);

        float hover = 1f - Mathf.Clamp01(speed / 3f), ground = Mathf.Clamp01(left / 4f) * Mathf.Clamp01(distance / 3f);
        var pos = Sample(distance) + Vector3.up * (0.06f * Mathf.Sin(Time.time * 1.6f) * hover * ground)
                  + m_StartOff * (1f - Mathf.SmoothStep(0f, 1f, distance / Mathf.Max(startBlend, 1f)));   // from where you took off
        pos += Steer(dt, distance, left, pos);
        xrOrigin.position = pos;
        UpdateRings(pos + Vector3.up * 1.2f);

        // wand banks into turns and pitches with the climb (purely visual: the view does not roll)
        var dir = Dir(distance); var flat = new Vector3(dir.x, 0, dir.z); flightDir = dir;
        float turn = Vector3.SignedAngle(new Vector3(m_PrevDir.x, 0, m_PrevDir.z), flat, Vector3.up) / Mathf.Max(dt, 1e-4f); m_PrevDir = dir;
        m_Bank = Mathf.Lerp(m_Bank, Mathf.Clamp(-turn * 0.35f - steerInput.x * 24f - m_OffVel.x * 1.5f, -32f, 32f), dt * 6f);   // the wand leads the turn
        m_PitchS = Mathf.Lerp(m_PitchS, -steerInput.y * 12f - m_OffVel.y * 1.5f, dt * 6f);
        float pitch = -Mathf.Asin(Mathf.Clamp(dir.y, -1, 1)) * Mathf.Rad2Deg * 0.6f + m_PitchS;
        if (Tracked) WandFollow(m_RHand.position, m_RHand.rotation * VrHold(), dt);                         // in your hand: the grip exactly, the head with a little weight
        else
        {
            var (hp, hr) = HoldPose();
            wand.localPosition = Vector3.Lerp(wand.localPosition, xrOrigin.InverseTransformPoint(hp), dt * 8f);
            wand.rotation = hr * Quaternion.Euler(pitch * 0.5f - speed * 0.2f, 0, m_Bank * 0.6f);
        }
        if (sparkles) sparkles.time = Mathf.Lerp(0.7f, 1.8f, speed / cruiseSpeed);   // the trail stretches with speed

        if (distance >= Length - 0.001f) Land();
    }

    void Land()
    {
        speed = 0; xrOrigin.position = path[path.Length - 1]; m_Off = m_OffVel = Vector2.zero;
        foreach (var r in m_Rings) if (r.t) r.t.gameObject.SetActive(false);
        SetFlying(false);
        if (sparkles) sparkles.emitting = false;
        if (!welcomeOverride) Say(welcomeClip);
        if (sfx && chimeClip) { sfx.pitch = 1f; sfx.PlayOneShot(chimeClip, 1f); }
        Debug.Log($"[Journey] landed, rings {ringsPassed}/{m_Rings.Length}");
        if (MusicClock.Instance) MusicClock.Instance.soundtrackLevel = 0f;          // the stage PA takes over
        StartCoroutine(Vanish());
        Go(Stage.Landed);
    }

    System.Collections.IEnumerator Vanish()
    {
        wand.SetParent(null, true); var p0 = wand.position;
        for (float t = 0; t < 1.2f; t += Time.deltaTime)
        {
            float k = t / 1.2f; wand.position = p0 + Vector3.up * 1.5f * k * k; wand.localScale = Vector3.one * (1f - k);
            wand.Rotate(0, 0, 400f * Time.deltaTime, Space.Self); yield return null;
        }
        wand.gameObject.SetActive(false);
    }

    // ---------- free flight ----------
    InputAction m_A; Vector3 m_FreeVel, m_FreePrevVel; bool m_FreeLanding;
    public bool bumped { get; private set; }               // touched a wall or roof this frame (WandFlightFeel can tick)

    bool PressedA()
    {
        m_A ??= MakeA();
        return m_A.WasPressedThisFrame() || (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame);
    }
    static InputAction MakeA() { var a = new InputAction("freeA", InputActionType.Button, "<XRController>{RightHand}/primaryButton"); a.Enable(); return a; }

    public void StartFreeFlight()
    {
        if (stage != Stage.Landed) return;
        wand.gameObject.SetActive(true); wand.localScale = Vector3.one; wand.SetParent(xrOrigin, true);
        SetFlying(true); m_FreeVel = m_FreePrevVel = Vector3.zero; speed = 0; m_FreeLanding = false; m_WandRotInit = false;
        if (sparkles) { sparkles.Clear(); sparkles.emitting = true; }
        if (sfx && chimeClip) { sfx.pitch = 1.2f; sfx.PlayOneShot(chimeClip, 1f); }
        Subtitles.Show("Free flight! Point the wand where you want to go and hold the trigger. Press A to land.", 6f);
        Go(Stage.Free);
    }

    void FreeFly()
    {
        float dt = Mathf.Max(Time.deltaTime, 1e-4f), t = Throttle();
        Vector3 aim;
        if (Tracked && m_RHand.gameObject.activeSelf) aim = m_RHand.rotation * Quaternion.Euler(-15f, 0f, 0f) * Vector3.forward;   // a resting hand points ~15 deg down = level
        else { var st = SteerInput(); aim = Quaternion.AngleAxis(st.x * 35f, Vector3.up) * head.transform.forward; aim.y += st.y * 0.5f; }
        aim.Normalize();
        Vector3 target;
        if (m_FreeLanding) { var f = new Vector3(aim.x, 0f, aim.z); target = f.normalized * 1.5f + Vector3.down * 3.5f; t = 1f; }
        else target = aim * t * freeSpeed * (1f + 0.35f * Mathf.Clamp01(-aim.y));                              // diving is a little faster
        m_FreeVel = Vector3.MoveTowards(m_FreeVel, target, (t > 0.05f ? freeAccel : freeDrag) * dt);

        // move the body (a 0.45 m sphere at chest height) and slide along anything it touches
        var chest = xrOrigin.position + Vector3.up; var move = m_FreeVel * dt; bumped = false;
        for (int k = 0; k < 3 && move.sqrMagnitude > 1e-8f; k++)
        {
            if (Physics.SphereCast(chest, 0.45f, move.normalized, out var hit, move.magnitude + 0.05f, ~0, QueryTriggerInteraction.Ignore))
            {
                float d = Mathf.Max(0f, hit.distance - 0.05f); chest += move.normalized * d;
                move = Vector3.ProjectOnPlane(move - move.normalized * d, hit.normal);
                m_FreeVel = Vector3.ProjectOnPlane(m_FreeVel, hit.normal) * 0.9f; bumped = true;
            }
            else { chest += move; move = Vector3.zero; }
        }
        var pos = chest - Vector3.up;
        if (Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out var g, 400f, ~0, QueryTriggerInteraction.Ignore))
        {
            float floorY = g.point.y;
            if (m_FreeLanding && pos.y - floorY < 0.15f) { pos.y = floorY; xrOrigin.position = pos; FinishFreeLanding(); return; }
            float minY = floorY + (m_FreeLanding ? 0f : freeClearance);
            if (pos.y < minY) { pos.y = minY; m_FreeVel.y = Mathf.Max(0f, m_FreeVel.y); }
            if (pos.y > floorY + freeCeiling) { pos.y = floorY + freeCeiling; m_FreeVel.y = Mathf.Min(0f, m_FreeVel.y); }
        }
        pos.x = Mathf.Clamp(pos.x, freeBoundsX.x, freeBoundsX.y); pos.z = Mathf.Clamp(pos.z, freeBoundsZ.x, freeBoundsZ.y);
        xrOrigin.position = pos;

        speed = m_FreeVel.magnitude;
        if (speed > 0.3f) flightDir = m_FreeVel / speed;
        var right = head.transform.right; right.y = 0f; right.Normalize();
        float lateral = Vector3.Dot(m_FreeVel - m_FreePrevVel, right) / dt; m_FreePrevVel = m_FreeVel;
        m_Bank = Mathf.Lerp(m_Bank, Mathf.Clamp(-lateral * 5f, -30f, 30f), dt * 5f);
        if (Tracked) WandFollow(m_RHand.position, m_RHand.rotation * VrHold(), dt);
        else
        {
            var (hp, hr) = HoldPose();
            wand.localPosition = Vector3.Lerp(wand.localPosition, xrOrigin.InverseTransformPoint(hp), dt * 8f);
            wand.rotation = hr * Quaternion.Euler(-speed * 0.2f, 0, m_Bank * 0.6f);
        }
        if (sparkles) sparkles.time = Mathf.Lerp(0.7f, 1.8f, speed / freeSpeed);
    }

    public void LandFreeFlight() { if (stage == Stage.Free) m_FreeLanding = true; }      // tests (players press A)

    void FinishFreeLanding()
    {
        m_FreeVel = Vector3.zero; speed = 0; m_FreeLanding = false;
        SetFlying(false); if (sparkles) sparkles.emitting = false; wand.gameObject.SetActive(false);
        Subtitles.Show("Landed. Press A to fly again.", 3f);
        Go(Stage.Landed);
    }

    // ---------- wand weight ----------
    Quaternion m_WandRot; Vector3 m_WandAngVel; bool m_WandRotInit;
    (Transform t, Vector3 p, Quaternion r)[] m_WandParts;

    // the grip sits exactly in the hand; the wand's visual parts follow a damped spring around the grip, so the head
    // lags a few degrees behind quick moves and wobbles back (never more than wandMaxLag; the glove is not part of it)
    void WandFollow(Vector3 pos, Quaternion target, float dt)
    {
        wand.SetPositionAndRotation(pos, target);
        if (m_WandParts == null)
        {
            var list = new System.Collections.Generic.List<(Transform, Vector3, Quaternion)>();
            foreach (Transform c in wand) if (!(gripHandModel && c == gripHandModel.transform)) list.Add((c, c.localPosition, c.localRotation));
            m_WandParts = list.ToArray();
        }
        if (!m_WandRotInit) { m_WandRot = target; m_WandAngVel = Vector3.zero; m_WandRotInit = true; }
        (target * Quaternion.Inverse(m_WandRot)).ToAngleAxis(out float ang, out var axis);
        if (ang > 180f) ang -= 360f;
        var err = float.IsNaN(axis.x) || Mathf.Abs(ang) < 1e-3f ? Vector3.zero : axis * ang;
        m_WandAngVel += (err * wandStiffness - m_WandAngVel * wandDamping) * dt;
        float step = m_WandAngVel.magnitude * dt;
        if (step > 1e-5f) m_WandRot = Quaternion.AngleAxis(step, m_WandAngVel.normalized) * m_WandRot;
        if (Quaternion.Angle(m_WandRot, target) > wandMaxLag) m_WandRot = Quaternion.RotateTowards(target, m_WandRot, wandMaxLag);
        var lag = Quaternion.Inverse(target) * m_WandRot;              // in the wand's own frame, around the grip
        foreach (var (t, p, r) in m_WandParts) if (t) { t.localPosition = lag * p; t.localRotation = lag * r; }
    }

    // ---------- steering ----------
    Vector2 SteerInput()
    {
        if (debugSteer != Vector2.zero) return debugSteer;
        var v = m_LStick.ReadValue<Vector2>();
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1; if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1;
            if (kb.upArrowKey.isPressed) v.y += 1; if (kb.downArrowKey.isPressed) v.y -= 1;
        }
        if (v.sqrMagnitude > 0.03f) return Vector2.ClampMagnitude(v, 1f);
        // point to steer: the hand on the trigger (the stronger one) aims; relative to the rig, which never turns
        bool right = gripHandModel || m_RTrig.ReadValue<float>() >= m_LTrig.ReadValue<float>();   // the wand hand aims
        var rot = (right ? m_RRot : m_LRot); if (rot.controls.Count == 0 || !UnityEngine.XR.XRSettings.isDeviceActive) return Vector2.zero;
        var fwd = rot.ReadValue<Quaternion>() * Vector3.forward;                       // tracking space = rig space
        float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg, pitchUp = Mathf.Asin(Mathf.Clamp(fwd.y, -1, 1)) * Mathf.Rad2Deg + 15f;   // resting hand points ~15 deg down
        float Dz(float a) { float m = Mathf.Abs(a); return m < 8f ? 0 : Mathf.Sign(a) * Mathf.Clamp01((m - 8f) / (pointFullDeg - 8f)); }
        if (Mathf.Abs(yaw) > 100f) return Vector2.zero;                               // hand pointing backwards: ignore
        return new Vector2(Dz(yaw), Dz(pitchUp));
    }

    Vector3 Steer(float dt, float s, float left, Vector3 onPath)
    {
        bumped = false;
        if (!steering) { steerInput = Vector2.zero; atCorridorEdge = false; return Vector3.zero; }
        var dir = Dir(s); var rightV = Vector3.Cross(Vector3.up, new Vector3(dir.x, 0, dir.z)).normalized;
        // the corridor opens after take-off and closes before the landing, so the start and end stay exact
        float open = Mathf.Clamp01((s - 4f) / 20f) * Mathf.Clamp01((left - 6f) / 30f);
        var inp = SteerInput() * open; steerInput = inp;
        float agility = steerScalesWithSpeed ? 0.6f + 0.6f * Mathf.Clamp01(speed / cruiseSpeed) : 1f;   // sharper turns when you are fast
        var targetVel = new Vector2(inp.x * steerSpeed * agility, inp.y * climbSpeed * agility);
        if (inp.sqrMagnitude < 0.01f) targetVel += -m_Off * returnRate;                     // drift home
        m_OffVel = Vector2.MoveTowards(m_OffVel, targetVel, 6f * dt);                      // smooth, no jerks
        var next = m_Off + m_OffVel * dt;
        next.x = Mathf.Clamp(next.x, -corridorSide * open, corridorSide * open);
        next.y = Mathf.Clamp(next.y, -corridorDown * open, corridorUp * open);
        // keep clear of the ground and of walls: test the move with a capsule-sized sphere
        var from = onPath + rightV * m_Off.x + Vector3.up * (m_Off.y + 1f);
        var to = onPath + rightV * next.x + Vector3.up * (next.y + 1f);
        if ((to - from).sqrMagnitude > 1e-6f && Physics.SphereCast(from, 0.45f, (to - from).normalized, out _, (to - from).magnitude + 0.05f, ~0, QueryTriggerInteraction.Ignore))
        {   // slide: keep whichever axis is still free (side or height) instead of stopping dead
            var sideOnly = onPath + rightV * next.x + Vector3.up * (m_Off.y + 1f); var upOnly = onPath + rightV * m_Off.x + Vector3.up * (next.y + 1f);
            bool sideFree = !Physics.CheckSphere(sideOnly, 0.45f, ~0, QueryTriggerInteraction.Ignore), upFree = !Physics.CheckSphere(upOnly, 0.45f, ~0, QueryTriggerInteraction.Ignore);
            if (sideFree) { next.y = m_Off.y; m_OffVel.y *= -0.2f; }
            else if (upFree) { next.x = m_Off.x; m_OffVel.x *= -0.2f; }
            else { next = m_Off; m_OffVel *= -0.2f; }                                     // a soft bounce, not a dead stop
            bumped = true;
        }
        if (Physics.Raycast(onPath + rightV * next.x + Vector3.up * (next.y + 30f), Vector3.down, out var g, 60f, ~0, QueryTriggerInteraction.Ignore))
        {
            float minY = g.point.y + clearance - onPath.y; if (next.y < minY) { next.y = Mathf.Min(minY, corridorUp); m_OffVel.y = Mathf.Max(m_OffVel.y, 0); }
        }
        atCorridorEdge = open > 0.5f && ((Mathf.Abs(next.x) >= corridorSide * open - 0.05f && Mathf.Abs(inp.x) > 0.3f)
                                       || (next.y >= corridorUp * open - 0.05f && inp.y > 0.3f));
        m_Off = next;
        return rightV * m_Off.x + Vector3.up * m_Off.y;
    }

    // ---------- rings: fly through them for a chime ----------
    void BuildRings()
    {
        if (ringCount <= 0 || Length < 60f) return;
        var mat = ringMaterial; if (!mat && wand) { var star = wand.Find("star"); if (star) mat = star.GetComponent<MeshRenderer>().sharedMaterial; }
        var root = new GameObject("Flight rings (runtime)").transform;
        m_Rings = new Ring[ringCount];
        for (int i = 0; i < ringCount; i++)
        {
            float s = Mathf.Lerp(0.2f, 0.78f, ringCount == 1 ? 0.5f : i / (float)(ringCount - 1)) * Length;
            var off = new Vector2((i % 2 == 0 ? 1 : -1) * Mathf.Lerp(4f, 7f, i / (float)ringCount), 1.5f + (i % 3) * 1.2f);
            var dir = Dir(s); var rightV = Vector3.Cross(Vector3.up, new Vector3(dir.x, 0, dir.z)).normalized;
            // keep every ring reachable: lifted clear of the ground, but inside the corridor (else move it towards the path)
            Vector3 c = default; float side = off.x, up0 = off.y;
            foreach (float k in new[] { 1f, 0.6f, 0.3f, 0f })
            {
                off = new Vector2(side * k, up0); c = Sample(s) + rightV * off.x + Vector3.up * (off.y + 1.2f);
                if (Physics.Raycast(c + Vector3.up * 30f, Vector3.down, out var g, 60f, ~0, QueryTriggerInteraction.Ignore) && c.y - ringRadius < g.point.y + 0.5f)
                { float lift = g.point.y + 0.5f + ringRadius - c.y; c.y += lift; off.y += lift; }
                if (off.y <= corridorUp - 1.5f) break;
            }
            var t = new GameObject("ring " + (i + 1)).transform; t.SetParent(root, false);
            t.SetPositionAndRotation(c, Quaternion.LookRotation(new Vector3(dir.x, 0, dir.z)));
            var lr = t.gameObject.AddComponent<LineRenderer>();
            lr.useWorldSpace = false; lr.loop = true; lr.positionCount = 32; lr.widthMultiplier = 0.14f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
            if (mat) lr.sharedMaterial = mat;
            for (int k = 0; k < 32; k++) { float a = k / 32f * Mathf.PI * 2f; lr.SetPosition(k, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * ringRadius); }
            m_Rings[i] = new Ring { t = t, lr = lr, s = s, off = off, hitTime = -1 };
        }
    }

    void UpdateRings(Vector3 chest)
    {
        for (int i = 0; i < m_Rings.Length; i++)
        {
            ref var r = ref m_Rings[i]; if (!r.t) continue;
            r.t.Rotate(0, 0, 25f * Time.deltaTime, Space.Self);
            if (r.hit)
            {   // passed: grow and fade out
                float k = (Time.time - r.hitTime) / 0.8f; r.t.localScale = Vector3.one * (1f + k * 0.6f);
                r.lr.widthMultiplier = 0.14f * Mathf.Clamp01(1f - k); if (k >= 1f) r.t.gameObject.SetActive(false);
                continue;
            }
            var local = r.t.InverseTransformPoint(chest);
            if (Mathf.Abs(local.z) < 1.2f && new Vector2(local.x, local.y).magnitude < ringRadius)
            {
                r.hit = true; r.hitTime = Time.time; ringsPassed++;
                onRing?.Invoke(i, ringsPassed);
                Subtitles.Show($"Ring {ringsPassed} / {m_Rings.Length}: the town lights up!", 2f);
                if (sfx && chimeClip) { sfx.pitch = 1f + 0.12f * ringsPassed; sfx.PlayOneShot(chimeClip, 0.8f); }
            }
            else if (distance > r.s + 3f) { r.hit = true; r.hitTime = Time.time - 0.4f; }   // missed: fade away quietly
        }
    }

    // ---------- comfort vignette ----------
    void BuildVignette()
    {
        const int seg = 48; const float d = 0.3f, r0 = 0.17f, r1 = 0.3f, r2 = 0.9f;  // clear centre -> soft edge -> black
        var v = new Vector3[seg * 3]; var c = new Color[seg * 3]; var tri = new int[seg * 12];
        for (int i = 0; i < seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg; var u = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
            v[i] = u * r0 + Vector3.forward * d; v[seg + i] = u * r1 + Vector3.forward * d; v[2 * seg + i] = u * r2 + Vector3.forward * d;
            c[i] = new Color(0, 0, 0, 0); c[seg + i] = c[2 * seg + i] = Color.black;
            int j = (i + 1) % seg, k = i * 12;
            foreach (var (ring, o) in new[] { (0, 0), (1, 6) })
            {
                int a0 = ring * seg + i, a1 = ring * seg + j, b0 = (ring + 1) * seg + i, b1 = (ring + 1) * seg + j;
                tri[k + o] = a0; tri[k + o + 1] = b0; tri[k + o + 2] = a1; tri[k + o + 3] = a1; tri[k + o + 4] = b0; tri[k + o + 5] = b1;
            }
        }
        var m = new Mesh { name = "comfort vignette", vertices = v, colors = c, triangles = tri }; m.bounds = new Bounds(Vector3.forward * d, Vector3.one * 3f);
        var go = new GameObject("comfort vignette"); m_Vignette = go.transform; m_Vignette.SetParent(head.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>();
        m_VigMat = new Material(vignetteMaterial); mr.sharedMaterial = m_VigMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.SetActive(false);
    }

    void UpdateVignette()
    {
        if (!m_Vignette) return;
        float target = Airborne ? Mathf.Clamp01((speed - 1.5f) / ((stage == Stage.Free ? freeSpeed : cruiseSpeed) - 1.5f)) * 0.85f : 0f;
        m_Vig = Mathf.MoveTowards(m_Vig, target, Time.deltaTime * 1.2f);
        bool on = m_Vig > 0.01f; if (m_Vignette.gameObject.activeSelf != on) m_Vignette.gameObject.SetActive(on);
        if (on) { var col = m_VigMat.GetColor("_BaseColor"); col.a = m_Vig; m_VigMat.SetColor("_BaseColor", col); }
    }
}
