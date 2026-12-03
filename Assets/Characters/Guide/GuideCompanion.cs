using UnityEngine;

/// "Conductor's lead" guide: walks ahead of the player along a route of stops around the temple, adapts its pace to
/// the player's distance, stops and looks back when the player falls behind, and at each stop turns to the feature,
/// points at it, then turns back to the player. Head tracking (Animator IK) follows whatever it is attending to.
/// Moves with a CharacterController + gravity, so it walks on the Walkable colliders (floors, steps, columns).
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(Animator))]
public class GuideCompanion : MonoBehaviour
{
    [System.Serializable]
    public class Stop
    {
        public string name;
        public Vector3 stand;      // where the guide stands (only x, z are used; gravity finds the floor)
        public Vector3 pointAt;    // what it points at (ignored when present = false)
        public bool present = true;
    }

    public Stop[] route;
    public Transform player;                 // defaults to Camera.main (the XR head)
    public float walkSpeed = 1.1f;
    public float maxSpeed = 1.6f;
    public float minSpeed = 0.6f;
    public float closeDistance = 1.8f;       // player this close -> guide walks at maxSpeed
    public float waitDistance = 6f;          // player further than this -> guide stops and waits
    public float resumeDistance = 3.5f;
    public float arriveDistance = 0.6f;
    public float presentSeconds = 4f;
    public float turnSpeed = 240f;           // deg / s
    public bool debugLog;

    enum Mode { Lead, Wait, Present }
    Mode mode = Mode.Lead;
    Animator anim;
    CharacterController cc;
    int stopIndex;
    float modeTime, vy, speed, stuckTime;
    bool triggered;
    Vector3 stuckRef;
    Vector3 lookTarget;
    float lookWeight, lookWeightTarget;
    float detourTime; int detours, detourSign = 1;

    public string Status => $"{mode} stop {stopIndex} ({(route != null && route.Length > 0 ? route[stopIndex].name : "-")}) speed {speed:F2}";

    void Start()
    {
        anim = GetComponent<Animator>();
        cc = GetComponent<CharacterController>();
        anim.applyRootMotion = false;
        stuckRef = transform.position;
    }

    void Update() => Step(Time.deltaTime);

    /// One behaviour tick (Update calls it; editor tests call it directly with a fixed dt).
    public void Step(float dt)
    {
        if (!anim) Start();
        if (!player && Camera.main) player = Camera.main.transform;
        if (route == null || route.Length == 0 || !player) return;
        modeTime += dt;
        var s = route[stopIndex];
        Vector3 pos = transform.position;
        Vector3 head = pos + Vector3.up * 1.6f;
        float dPlayer = Flat(player.position - pos).magnitude;
        Vector3 toStop = Flat(s.stand - pos);
        float targetSpeed = 0f;

        switch (mode)
        {
            case Mode.Lead:
                if (dPlayer > waitDistance) { SetMode(Mode.Wait); break; }
                if (toStop.magnitude < arriveDistance)
                {
                    if (s.present) SetMode(Mode.Present); else Advance();
                    break;
                }
                // pace: brisk when the player is right behind, slower as they drop back
                targetSpeed = Mathf.Lerp(maxSpeed, minSpeed, Mathf.InverseLerp(closeDistance, waitDistance, dPlayer));
                targetSpeed = Mathf.Min(targetSpeed, Mathf.Max(minSpeed, toStop.magnitude * 1.5f));   // ease into the stop
                Look(s.present ? s.pointAt : s.stand + Vector3.up * 1.5f, 0.35f);
                if (detourTime > 0)
                {   // sidestep around whatever blocked the straight line
                    detourTime -= dt;
                    Face(Quaternion.Euler(0, detourSign * 75f, 0) * toStop, dt * 2f);
                    targetSpeed = Mathf.Min(targetSpeed, walkSpeed);
                }
                else Face(toStop, dt);
                // stuck (blocked by a column, wall or kerb): sidestep left / right, then give up on this stop
                if ((pos - stuckRef).magnitude > 0.4f) { stuckRef = pos; stuckTime = 0; }
                else if ((stuckTime += dt) > 1.5f)
                {
                    stuckTime = 0; stuckRef = pos;
                    if (++detours > 4) { if (debugLog) Debug.Log($"[Guide] cannot reach {s.name}, skipping"); Advance(); }
                    else { detourSign = (detours % 2 == 1) ? 1 : -1; detourTime = 1.0f + 0.5f * detours; }
                }
                break;

            case Mode.Wait:
                Face(player.position - pos, dt);
                Look(player.position, 1f);
                if (!triggered && modeTime > 0.4f) { Trigger("LookBack"); triggered = true; }
                if (dPlayer < resumeDistance && modeTime > 1.5f) SetMode(Mode.Lead);
                break;

            case Mode.Present:
                bool showing = modeTime < presentSeconds * 0.65f;
                Face(showing ? s.pointAt - pos : player.position - pos, dt);
                Look(showing ? s.pointAt : player.position, 1f);
                if (!triggered && modeTime > 0.6f) { Trigger("Point"); triggered = true; }
                if (modeTime > presentSeconds && dPlayer < waitDistance) Advance();
                break;
        }

        speed = Mathf.MoveTowards(speed, targetSpeed, 2.5f * dt);
        vy = cc.isGrounded ? -1f : vy - 9.81f * dt;
        cc.Move((transform.forward * speed + Vector3.up * vy) * dt);
        if (Application.isPlaying)
        {
            anim.SetFloat("Speed", speed);
            anim.SetFloat("WalkRate", speed < 0.3f ? 1f : Mathf.Max(0.6f, speed / walkSpeed));   // idle at normal rate
        }
        lookWeight = Mathf.MoveTowards(lookWeight, lookWeightTarget, 2f * dt);
    }

    void Trigger(string t) { if (Application.isPlaying) anim.SetTrigger(t); }
    public int StopIndex => stopIndex;

    void Advance()
    {
        stopIndex = (stopIndex + 1) % route.Length;
        detours = 0; detourTime = 0;
        SetMode(Mode.Lead);
    }

    void SetMode(Mode m)
    {
        if (debugLog) Debug.Log($"[Guide] {mode} -> {m} at stop {stopIndex} ({route[stopIndex].name})");
        mode = m; modeTime = 0; triggered = false; stuckTime = 0; stuckRef = transform.position;
    }

    void Face(Vector3 dir, float dt)
    {
        dir = Flat(dir);
        if (dir.sqrMagnitude < 1e-4f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * dt);
    }

    void Look(Vector3 target, float weight)
    {
        lookTarget = Vector3.Lerp(lookTarget == Vector3.zero ? target : lookTarget, target, 0.15f);
        lookWeightTarget = weight;
    }

    void OnAnimatorIK(int layer)
    {
        if (!anim) return;
        anim.SetLookAtWeight(lookWeight, 0.25f, 0.85f, 1f, 0.6f);
        anim.SetLookAtPosition(lookTarget);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    void OnDrawGizmosSelected()
    {
        if (route == null) return;
        for (int i = 0; i < route.Length; i++)
        {
            Gizmos.color = route[i].present ? Color.yellow : Color.gray;
            Gizmos.DrawWireSphere(route[i].stand, 0.4f);
            Gizmos.DrawLine(route[i].stand, route[(i + 1) % route.Length].stand);
            if (route[i].present) { Gizmos.color = Color.cyan; Gizmos.DrawLine(route[i].stand + Vector3.up * 1.5f, route[i].pointAt); }
        }
    }
}
