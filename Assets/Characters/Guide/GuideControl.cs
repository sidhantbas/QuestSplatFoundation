using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// Desktop "take control" mode for the guide character. Starts automatically when Play mode runs without a headset
/// (no XR display running); otherwise press C.
///   WASD / arrows / gamepad left stick  move (camera-relative)      Shift / right trigger   run
///   right mouse drag / Q E / gamepad right stick  orbit camera       mouse wheel            zoom
///   Space / gamepad A  point            B / gamepad B  beckon         C / gamepad Y          back to guide mode
/// While controlled, GuideCompanion (the autonomous lead) is paused and the XR rig's own move / turn providers are
/// disabled so the same keys do not also move the player camera. A third-person follow camera renders the Game view.
[RequireComponent(typeof(CharacterController))]
public class GuideControl : MonoBehaviour
{
    public float walkSpeed = 1.8f, runSpeed = 4.2f, turnSpeed = 720f, acceleration = 10f;
    [Tooltip("Speed of the run clip (the blend tree's top threshold); faster speeds play it faster.")]
    public float runClipSpeed = 3.2f;
    [Tooltip("Take control automatically when Play mode starts without a headset.")]
    public bool autoControlWithoutHeadset = true;
    public bool showHint = true;
    public float camDistance = 3.6f, camHeight = 1.65f, camPitch = 12f, orbitSensitivity = 0.2f;
    public bool startControlled;

    public bool Controlled { get; private set; }
    CharacterController cc;
    Animator anim;
    GuideCompanion guide;
    Camera cam;
    Behaviour[] rigProviders = new Behaviour[0];
    float speed, vy, yaw, pitch, dist;

    void Start()
    {
        cc = GetComponent<CharacterController>();
        anim = GetComponent<Animator>();
        guide = GetComponent<GuideCompanion>();
        yaw = transform.eulerAngles.y; pitch = camPitch; dist = camDistance;
        if (startControlled || (autoControlWithoutHeadset && !HeadsetRunning())) SetControlled(true);
    }

    void SetControlled(bool on)
    {
        Controlled = on;
        if (guide) guide.enabled = !on;
        if (on)
        {
            var list = new System.Collections.Generic.List<Behaviour>();
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin)
                foreach (var b in origin.GetComponentsInChildren<Behaviour>())
                {
                    var n = b.GetType().Name;
                    if (b.enabled && (n.Contains("MoveProvider") || n.Contains("TurnProvider"))) { b.enabled = false; list.Add(b); }
                }
            rigProviders = list.ToArray();
            if (!cam)
            {
                var go = new GameObject("Character Follow Camera");
                cam = go.AddComponent<Camera>();
                cam.nearClipPlane = 0.05f; cam.farClipPlane = 2000f; cam.fieldOfView = 60f;
            }
            cam.depth = 100;   // over the XR camera in the Game view
            cam.gameObject.SetActive(true);
            yaw = transform.eulerAngles.y;
        }
        else
        {
            foreach (var b in rigProviders) if (b) b.enabled = true;
            rigProviders = new Behaviour[0];
            if (cam) cam.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (Pressed(KeyToggle())) SetControlled(!Controlled);
        if (!Controlled) return;
        float dt = Time.deltaTime;

        // camera orbit / zoom
        Vector2 look = LookInput();
        yaw += look.x * orbitSensitivity * 10f;
        pitch = Mathf.Clamp(pitch - look.y * orbitSensitivity * 10f, -10f, 60f);
        dist = Mathf.Clamp(dist - ScrollInput() * 0.002f, 1.5f, 8f);

        // movement relative to the camera
        Vector2 mv = MoveInput();
        Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward, right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
        Vector3 dir = Vector3.ClampMagnitude(fwd * mv.y + right * mv.x, 1f);
        float target = dir.magnitude * (RunHeld() ? runSpeed : walkSpeed);
        speed = Mathf.MoveTowards(speed, target, acceleration * dt);
        if (dir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * dt);
        bool wasGrounded = cc.isGrounded;
        vy = wasGrounded ? -2f : vy - 9.81f * dt;
        cc.Move((transform.forward * speed + Vector3.up * vy) * dt);
        // ground snap: walking down a step or over a dip should not launch the character into the air
        if (wasGrounded && !cc.isGrounded && vy <= 0f &&
            Physics.SphereCast(transform.position + Vector3.up * (cc.radius + 0.05f), cc.radius * 0.9f, Vector3.down, out var g,
                               cc.stepOffset + 0.1f, ~0, QueryTriggerInteraction.Ignore) && g.normal.y > 0.6f)
            cc.Move(Vector3.down * (g.distance - 0.05f + cc.skinWidth));

        anim.SetFloat("Speed", Mathf.Min(speed, runClipSpeed));
        anim.SetFloat("WalkRate", Mathf.Max(1f, speed / runClipSpeed));   // run clip plays faster above its own speed
        if (Pressed(KeyPoint())) anim.SetTrigger("Point");
        if (Pressed(KeyBeckon())) anim.SetTrigger("LookBack");
    }

    void LateUpdate()
    {
        if (!Controlled || !cam) return;
        Vector3 pivot = transform.position + Vector3.up * camHeight;
        Vector3 want = pivot - Quaternion.Euler(pitch, yaw, 0) * Vector3.forward * dist;
        // keep the camera out of walls and columns
        if (Physics.SphereCast(pivot, 0.2f, (want - pivot).normalized, out var hit, dist, ~0, QueryTriggerInteraction.Ignore) && hit.collider.transform.root != transform)
            want = pivot + (want - pivot).normalized * Mathf.Max(0.6f, hit.distance - 0.1f);
        cam.transform.position = Vector3.Lerp(cam.transform.position, want, 1f - Mathf.Exp(-12f * Time.deltaTime));
        cam.transform.LookAt(pivot);
    }

    void OnDisable() { if (Controlled) SetControlled(false); }

    static bool HeadsetRunning()
    {
        var displays = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();
        SubsystemManager.GetSubsystems(displays);
        foreach (var d in displays) if (d.running) return true;
        return false;
    }

    void OnGUI()
    {
        if (!showHint) return;
        var r = new Rect(12, 12, 520, 24);
        string t = Controlled ? "WASD move  ·  Shift run  ·  right-drag or Q/E camera  ·  wheel zoom  ·  Space point  ·  C guide mode"
                              : "C: take control of the guide";
        GUI.color = new Color(0, 0, 0, 0.55f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white;
        GUI.Label(new Rect(r.x + 8, r.y + 3, r.width, r.height), t);
    }

    // ---- input (new Input System, with the legacy manager as fallback) ----
    enum K { Toggle, Point, Beckon }
    static K KeyToggle() => K.Toggle;
    static K KeyPoint() => K.Point;
    static K KeyBeckon() => K.Beckon;

    static bool Pressed(K k)
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current; var gp = Gamepad.current;
        switch (k)
        {
            case K.Toggle: return (kb != null && kb.cKey.wasPressedThisFrame) || (gp != null && gp.buttonNorth.wasPressedThisFrame);
            case K.Point: return (kb != null && kb.spaceKey.wasPressedThisFrame) || (gp != null && gp.buttonSouth.wasPressedThisFrame);
            default: return (kb != null && kb.bKey.wasPressedThisFrame) || (gp != null && gp.buttonEast.wasPressedThisFrame);
        }
#else
        return Input.GetKeyDown(k == K.Toggle ? KeyCode.C : k == K.Point ? KeyCode.Space : KeyCode.B);
#endif
    }

    static Vector2 MoveInput()
    {
#if ENABLE_INPUT_SYSTEM
        Vector2 v = Vector2.zero; var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1;
        }
        if (Gamepad.current != null) v += Gamepad.current.leftStick.ReadValue();
        return Vector2.ClampMagnitude(v, 1f);
#else
        return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
    }

    static Vector2 LookInput()
    {
#if ENABLE_INPUT_SYSTEM
        Vector2 v = Vector2.zero;
        if (Mouse.current != null && Mouse.current.rightButton.isPressed) v += Mouse.current.delta.ReadValue() * 0.1f;
        var kb = Keyboard.current;
        if (kb != null) { if (kb.qKey.isPressed) v.x -= 1.2f; if (kb.eKey.isPressed) v.x += 1.2f; }
        if (Gamepad.current != null) v += Gamepad.current.rightStick.ReadValue() * 1.5f;
        return v;
#else
        return Input.GetMouseButton(1) ? new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) : Vector2.zero;
#endif
    }

    static float ScrollInput()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
#else
        return Input.mouseScrollDelta.y * 120f;
#endif
    }

    static bool RunHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed) || (Gamepad.current != null && Gamepad.current.rightTrigger.isPressed);
#else
        return Input.GetKey(KeyCode.LeftShift);
#endif
    }
}
