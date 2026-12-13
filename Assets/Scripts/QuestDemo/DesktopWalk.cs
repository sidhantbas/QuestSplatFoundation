using UnityEngine;
using UnityEngine.InputSystem;

/// First-person keyboard + mouse walking for the XR rig when no headset is connected (Play mode on the Mac).
/// Does nothing when a headset is running, so the Quest build is unaffected.
///   WASD / arrows  move        Shift  run         right-drag mouse  look      Q / E  turn
///   F  fly on/off (Space up, Ctrl down while flying)                          C  guide character (GuideControl)
/// Put it on the XR Origin. It turns off the rig's own move / turn / gravity providers while it drives.
[RequireComponent(typeof(CharacterController))]
public class DesktopWalk : MonoBehaviour
{
    public float walkSpeed = 2.2f, runSpeed = 5f, flySpeed = 6f, eyeHeight = 1.6f;
    public float lookSensitivity = 0.12f, keyTurnSpeed = 90f, gravity = -9.81f;
    [Tooltip("how quickly the view catches up with the mouse (higher = snappier); smooths uneven mouse samples")] public float lookSmoothing = 18f;
    [Tooltip("walking speed change per second: no instant starts and stops")] public float acceleration = 9f;
    public bool showHint = true;

    CharacterController cc;
    Transform cam, camOffset;
    GuideControl guideCtl;
    WandJourney journey;
    Behaviour[] rigProviders = new Behaviour[0];
    bool active, flying;
    float pitch, vy, camYaw, pendingYaw, pendingPitch;
    Vector3 moveVel;

    void Start()
    {
        if (HeadsetRunning()) { enabled = false; return; }
        cc = GetComponent<CharacterController>();
        var origin = GetComponent<Unity.XR.CoreUtils.XROrigin>();
        cam = origin && origin.Camera ? origin.Camera.transform : Camera.main.transform;
        camOffset = origin && origin.CameraFloorOffsetObject ? origin.CameraFloorOffsetObject.transform : cam.parent;
        guideCtl = FindFirstObjectByType<GuideControl>();

        var list = new System.Collections.Generic.List<Behaviour>();
        foreach (var b in GetComponentsInChildren<Behaviour>())
        {
            var n = b.GetType().Name;
            if (b.enabled && (n.Contains("MoveProvider") || n.Contains("TurnProvider") || n == "GravityProvider")) { b.enabled = false; list.Add(b); }
        }
        rigProviders = list.ToArray();
        active = true;
    }

    void OnDisable() { foreach (var b in rigProviders) if (b) b.enabled = true; }

    void Update()
    {
        if (!active) return;
        // No tracking on desktop: hold the camera at standing eye height above the rig's feet.
        if (camOffset) camOffset.localPosition = new Vector3(0, eyeHeight, 0);
        cam.localPosition = Vector3.zero;

        if (guideCtl && guideCtl.Controlled) return;   // C hands the keys to the guide character
        var kb = Keyboard.current; var mouse = Mouse.current;
        if (kb == null) return;
        float dt = Time.deltaTime;

        if (kb.fKey.wasPressedThisFrame && cc.enabled) { flying = !flying; vy = 0; }

        // look
        float yawDelta = 0, pitchDelta = 0;
        if (mouse != null && mouse.rightButton.isPressed)
        {
            var d = mouse.delta.ReadValue() * lookSensitivity;
            yawDelta += d.x; pitchDelta -= d.y;
        }
        if (kb.qKey.isPressed) yawDelta -= keyTurnSpeed * dt;
        if (kb.eKey.isPressed) yawDelta += keyTurnSpeed * dt;
        // eased look: input goes into a pending amount, a fixed fraction of it is applied per second
        pendingYaw += yawDelta; pendingPitch += pitchDelta;
        float lk = 1f - Mathf.Exp(-lookSmoothing * dt);
        yawDelta = pendingYaw * lk; pitchDelta = pendingPitch * lk; pendingYaw -= yawDelta; pendingPitch -= pitchDelta;
        pitch = Mathf.Clamp(pitch + pitchDelta, -85f, 85f);
        if (!cc.enabled)
        {
            // the wand journey is flying the rig: look around with the camera only, no walking
            camYaw += yawDelta; moveVel = Vector3.zero;
            cam.localRotation = Quaternion.Euler(pitch, camYaw, 0);
            return;
        }
        if (camYaw != 0) { transform.Rotate(0, camYaw, 0, Space.World); camYaw = 0; }   // landed: fold the look direction back into the rig
        transform.Rotate(0, yawDelta, 0, Space.World);
        cam.localRotation = Quaternion.Euler(pitch, 0, 0);

        // move
        Vector2 m = Vector2.zero;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) m.y += 1;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) m.y -= 1;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) m.x += 1;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) m.x -= 1;
        m = Vector2.ClampMagnitude(m, 1f);
        float speed = flying ? flySpeed : walkSpeed;
        if (kb.leftShiftKey.isPressed) speed = flying ? flySpeed * 3f : runSpeed;

        Vector3 fwd = transform.forward, right = transform.right;
        if (flying) fwd = cam.forward;   // fly where you look
        Vector3 target = (fwd * m.y + right * m.x) * speed;
        moveVel = Vector3.MoveTowards(moveVel, target, acceleration * Mathf.Max(1f, speed / walkSpeed) * dt);   // eased start / stop
        Vector3 v = moveVel;

        if (flying)
        {
            if (kb.spaceKey.isPressed) v.y += speed;
            if (kb.leftCtrlKey.isPressed) v.y -= speed;
            vy = 0;
        }
        else
        {
            vy = cc.isGrounded ? -1f : vy + gravity * dt;
            v.y = vy;
        }
        cc.Move(v * dt);
    }

    static bool HeadsetRunning()
    {
        var displays = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();
        SubsystemManager.GetSubsystems(displays);
        foreach (var d in displays) if (d.running) return true;
        return false;
    }

    void OnGUI()
    {
        if (!showHint || !active || (guideCtl && guideCtl.Controlled)) return;
        var r = new Rect(12, 40, 640, 24);
        var j = journey ? journey : (journey = FindFirstObjectByType<WandJourney>());
        string t = j && j.enabled && j.stage == WandJourney.Stage.Title ? "Enter  start  ·  - / =  volume"
                 : j && j.enabled && (j.stage == WandJourney.Stage.Wand || j.stage == WandJourney.Stage.Call) ? (j.NearWand ? "G  take the wand" : "Turn around: follow the fireflies to the wand  ·  WASD walk  ·  right-drag look  ·  V first / third person")
                 : !cc.enabled ? "WAND FLIGHT  ·  hold Space or W to fly  ·  A/D or arrows steer  ·  L skip to landing  ·  right-drag look"
                 : flying ? "FLYING  ·  WASD move where you look  ·  Space up  ·  Ctrl down  ·  Shift fast  ·  F walk"
                          : "WASD walk  ·  Shift run  ·  right-drag look  ·  Q/E turn  ·  F fly";
        GUI.color = new Color(0, 0, 0, 0.55f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white;
        GUI.Label(new Rect(r.x + 8, r.y + 3, r.width, r.height), t);
    }
}
