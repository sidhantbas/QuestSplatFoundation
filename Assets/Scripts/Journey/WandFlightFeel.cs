// WandFlightFeel: makes the wand flight feel physical without ever moving the head camera.
// Everything "physical" goes on the hands, the wand, sound and the world (comfort rule: no camera roll,
// shake or FOV change). It reads WandJourney's state, so WandJourney needs no extra wiring:
//   - Haptics (Quest controllers via the Input System, no scene setup): a light rumble that grows with
//     speed^2 in the throttle hand, a thump at lift-off, a pulse for each ring, ticks at the corridor
//     edge, a thud on landing.
//   - The wand is alive: it dips and springs up at lift-off, vibrates a few millimetres at speed, and the
//     star glow swells with speed. (Bank and pitch that lead your steering are in WandJourney.Fly.)
//   - Pass-by whooshes: trees, lamps and rings near the route make a spatial "whoosh" (with Doppler) as you
//     fly past within a few metres. The sound is generated at start (filtered noise), so no audio asset.
//   - Air motes: up to 80 small world-fixed specks appear ahead, off the centre of view. You fly past them,
//     so the motion you see is the motion you are making (true optic flow); camera-velocity stretching turns
//     them into short streaks at speed.
// Approx. cost: < 0.1 ms CPU, 1 particle draw per eye, 3 audio voices.
// Ideas from an AI brainstorm (Gemini), checked and rewritten for this project; rejected for comfort or
// budget: speed surges at rings, brake-by-pitching-up (clashes with point-to-steer), lean steering.
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;

[DefaultExecutionOrder(-50)]   // runs before WandJourney, so last frame's wand offsets are removed first
public class WandFlightFeel : MonoBehaviour
{
    public WandJourney journey;

    [Header("Haptics")]
    public bool haptics = true;
    public float rumbleMin = 0.03f, rumbleMax = 0.22f;

    [Header("Wand")]
    public float jitterMillimetres = 3f, jitterDegrees = 0.8f;
    public float liftDip = 0.06f;                      // metres the wand dips at lift-off before springing back

    [Header("Pass-by whoosh")]
    public float whooshRadius = 8f, whooshMinSpeed = 3f;
    [Tooltip("only landmarks this close to the flight path are listened for")] public float landmarkRange = 22f;
    [Range(0, 1)] public float whooshVolume = 0.7f;

    [Header("Air motes")]
    public Material moteMaterial;
    public int maxMotes = 80;
    public float motesPerSecond = 26f;                 // at cruise speed

    Transform m_Wand, m_Glow; Vector3 m_GlowScale;
    Vector3 m_AppliedPos; Quaternion m_AppliedRot = Quaternion.identity;
    float m_PopY, m_PopV, m_RumbleT, m_EdgeT, m_MoteAcc, m_LastSpeed;
    WandJourney.Stage m_LastStage; int m_LastRings; bool m_LiftedOff;
    Vector3 m_LastPos, m_Vel;
    Vector3[] m_Marks = new Vector3[0]; float[] m_MarkCool = new float[0]; bool m_MarksBuilt;
    AudioSource[] m_Pool; int m_PoolNext; AudioClip m_Whoosh;
    ParticleSystem m_Motes;

    void Start()
    {
        if (!journey) journey = FindFirstObjectByType<WandJourney>();
        if (!journey || !journey.wand) { enabled = false; return; }
        m_Wand = journey.wand; m_Glow = m_Wand.Find("glow"); if (m_Glow) m_GlowScale = m_Glow.localScale;
        m_LastStage = journey.stage; m_LastPos = journey.xrOrigin.position;
        m_Whoosh = MakeWhoosh();
        m_Pool = new AudioSource[3];
        for (int i = 0; i < m_Pool.Length; i++)
        {
            var a = new GameObject("whoosh " + i).AddComponent<AudioSource>(); a.transform.SetParent(transform, false);
            a.playOnAwake = false; a.spatialBlend = 1f; a.dopplerLevel = 1f; a.rolloffMode = AudioRolloffMode.Logarithmic;
            a.minDistance = 2f; a.maxDistance = 30f; a.clip = m_Whoosh;
            if (journey.sfx) a.outputAudioMixerGroup = journey.sfx.outputAudioMixerGroup;
            m_Pool[i] = a;
        }
        if (moteMaterial) BuildMotes();
    }

    void Update()
    {   // take off what LateUpdate added last frame, so WandJourney always works on the clean pose
        if (!m_Wand) return;
        if (m_AppliedPos != Vector3.zero || m_AppliedRot != Quaternion.identity)
        {
            m_Wand.localPosition -= m_AppliedPos; m_Wand.localRotation *= Quaternion.Inverse(m_AppliedRot);
            m_AppliedPos = Vector3.zero; m_AppliedRot = Quaternion.identity;
        }
    }

    void LateUpdate()
    {
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        var st = journey.stage; float speed = journey.speed, k = Mathf.Clamp01(speed / Mathf.Max(journey.cruiseSpeed, 0.1f));
        var pos = journey.xrOrigin.position; m_Vel = Vector3.Lerp(m_Vel, (pos - m_LastPos) / dt, dt * 4f); m_LastPos = pos;
        var chest = pos + Vector3.up * 1.2f;

        // ---- events from the journey's state ----
        if (st == WandJourney.Stage.Flight && !m_LiftedOff && speed > 0.8f)
        {
            m_LiftedOff = true; m_PopY = -liftDip; m_PopV = 0f;
            Pulse(0.7f, 0.18f, 0.7f); Whoosh(chest + Vector3.down * 0.5f, 0.75f, 0.9f);
        }
        if (journey.ringsPassed > m_LastRings) { m_LastRings = journey.ringsPassed; Pulse(0.5f, 0.12f, 1f); }
        if (st == WandJourney.Stage.Landed && (m_LastStage == WandJourney.Stage.Flight || m_LastStage == WandJourney.Stage.Free)) Pulse(0.8f, 0.22f, 1f);
        if (journey.bumped && m_EdgeT <= 0f) { Pulse(0.45f, 0.06f, 1f); m_EdgeT = 0.15f; }           // brushing a wall or roof
        m_LastStage = st;

        if (!journey.Airborne)
        {
            if (m_Glow && m_Wand.gameObject.activeInHierarchy && st != WandJourney.Stage.Landed) m_Glow.localScale = m_GlowScale;
            return;
        }
        if (!m_MarksBuilt) BuildLandmarks();

        // ---- haptics: rumble with speed^2 in the throttle hand, ticks at the corridor edge ----
        m_RumbleT -= dt; m_EdgeT -= dt;
        if (m_RumbleT <= 0f && speed > 0.3f)
        {
            m_RumbleT = 0.1f;
            float amp = Mathf.Lerp(rumbleMin, rumbleMax, k * k);
            var (main, _) = Hands(); Rumble(main, amp, 0.12f);
        }
        if (journey.atCorridorEdge && m_EdgeT <= 0f) { m_EdgeT = 0.25f; var (main, off) = Hands(); Rumble(main, 0.3f, 0.04f); Rumble(off, 0.2f, 0.04f); }

        // ---- the wand: lift-off spring, micro-vibration at speed, glow swells with speed ----
        m_PopV += (-140f * m_PopY - 14f * m_PopV) * dt; m_PopY += m_PopV * dt;
        float shake = Mathf.Clamp01((k - 0.3f) / 0.7f), t = Time.time * 26f;
        var jitter = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * (2f * jitterMillimetres * 0.001f * shake);
        m_AppliedPos = new Vector3(jitter.x, m_PopY + jitter.y, 0f);
        m_AppliedRot = Quaternion.Euler((Mathf.PerlinNoise(t, 5.1f) - 0.5f) * 2f * jitterDegrees * shake, 0f, (Mathf.PerlinNoise(9.3f, t) - 0.5f) * 2f * jitterDegrees * shake);
        m_Wand.localPosition += m_AppliedPos; m_Wand.localRotation *= m_AppliedRot;
        if (m_Glow)
        {
            float surge = Mathf.Clamp01((speed - m_LastSpeed) / dt / 2.5f);   // accelerating = brighter
            m_Glow.localScale = m_GlowScale * (1f + 0.15f * k + 0.12f * surge + 0.04f * Mathf.Sin(Time.time * 9f));   // kept small: a big glow reads as a pink blob
        }
        m_LastSpeed = speed;

        // ---- pass-by whooshes ----
        if (speed >= whooshMinSpeed)
        {
            float r2 = whooshRadius * whooshRadius;
            for (int i = 0; i < m_Marks.Length; i++)
            {
                if (m_MarkCool[i] > 0f) { m_MarkCool[i] -= dt; continue; }
                if ((m_Marks[i] - chest).sqrMagnitude < r2) { m_MarkCool[i] = 6f; Whoosh(m_Marks[i], Mathf.Lerp(0.9f, 1.3f, k), Mathf.Lerp(0.4f, 1f, k)); }
            }
        }

        // ---- air motes ahead, off the centre of view ----
        if (m_Motes && m_Vel.sqrMagnitude > 4f)
        {
            m_MoteAcc += motesPerSecond * k * dt;
            var fwd = m_Vel.normalized; var side = Vector3.Cross(Vector3.up, fwd).normalized; if (side.sqrMagnitude < 0.5f) side = Vector3.right;
            var up = Vector3.Cross(fwd, side);
            var ep = new ParticleSystem.EmitParams();
            while (m_MoteAcc >= 1f)
            {
                m_MoteAcc -= 1f;
                float a = Random.value * Mathf.PI * 2f, rad = Random.Range(2.5f, 7f), ahead = Random.Range(12f, 22f);
                ep.position = chest + fwd * ahead + (side * Mathf.Cos(a) + up * Mathf.Sin(a) * 0.7f) * rad;
                ep.startSize = Random.Range(0.07f, 0.12f);
                m_Motes.Emit(ep, 1);
            }
        }
    }

    // ---------- helpers ----------
    (XRController main, XRController off) Hands()
    {
        var r = XRController.rightHand; var l = XRController.leftHand;
        float tr = Trig(r), tl = Trig(l);
        return tr >= tl ? (r, l) : (l, r);
    }
    static float Trig(XRController c) => c != null && c.TryGetChildControl<AxisControl>("trigger") is AxisControl a ? a.ReadValue() : 0f;
    void Rumble(XRController c, float amp, float dur) { if (haptics && c is XRControllerWithRumble r) r.SendImpulse(Mathf.Clamp01(amp), dur); }
    void Pulse(float amp, float dur, float offHand) { var (m, o) = Hands(); Rumble(m, amp, dur); Rumble(o, amp * offHand, dur); }

    void Whoosh(Vector3 at, float pitch, float vol)
    {
        var a = m_Pool[m_PoolNext]; m_PoolNext = (m_PoolNext + 1) % m_Pool.Length;
        a.transform.position = at; a.pitch = pitch * Random.Range(0.95f, 1.05f); a.volume = vol * whooshVolume; a.Play();
    }

    void BuildLandmarks()
    {   // trees, lamps and the flight rings that sit near the route
        m_MarksBuilt = true;
        var path = journey.path; if (path == null || path.Length < 2) return;
        var list = new System.Collections.Generic.List<Vector3>();
        void Consider(Vector3 p)
        {
            float best = float.MaxValue; for (int i = 0; i < path.Length; i += 8) best = Mathf.Min(best, (path[i] - p).sqrMagnitude);
            if (best < landmarkRange * landmarkRange) list.Add(p);
        }
        var trees = GameObject.Find("Trees");
        if (trees) foreach (Transform t in trees.transform) { var r = t.GetComponentInChildren<Renderer>(); Consider(r ? r.bounds.center : t.position); }
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (r.name.IndexOf("lamp", System.StringComparison.OrdinalIgnoreCase) >= 0) Consider(r.bounds.center);
        var rings = GameObject.Find("Flight rings (runtime)");
        if (rings) foreach (Transform t in rings.transform) list.Add(t.position);
        m_Marks = list.ToArray(); m_MarkCool = new float[m_Marks.Length];
    }

    AudioClip MakeWhoosh()
    {   // 0.9 s of filtered noise: the filter opens as it swells and closes as it fades (a "swish")
        const int rate = 44100; int n = (int)(rate * 0.9f); var d = new float[n];
        var rng = new System.Random(7); float lp = 0f, lp2 = 0f, peak = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = i / (float)n, env = x < 0.4f ? Mathf.SmoothStep(0, 1, x / 0.4f) : Mathf.Pow(1f - (x - 0.4f) / 0.6f, 2f);
            float cut = Mathf.Lerp(0.02f, 0.25f, env);
            float w = (float)(rng.NextDouble() * 2 - 1);
            lp += cut * (w - lp); lp2 += cut * (lp - lp2);
            d[i] = lp2 * env; peak = Mathf.Max(peak, Mathf.Abs(d[i]));
        }
        for (int i = 0; i < n; i++) d[i] *= 0.8f / Mathf.Max(peak, 1e-4f);
        var clip = AudioClip.Create("whoosh (generated)", n, 1, rate, false); clip.SetData(d, 0); return clip;
    }

    void BuildMotes()
    {
        var go = new GameObject("Air motes (runtime)"); m_Motes = go.AddComponent<ParticleSystem>();
        m_Motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = m_Motes.main; main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 3.5f; main.startSpeed = 0f; main.maxParticles = maxMotes; main.startColor = new Color(1f, 1f, 1f, 0.7f);
        var em = m_Motes.emission; em.rateOverTime = 0f;
        var sh = m_Motes.shape; sh.enabled = false;
        var col = m_Motes.colorOverLifetime; col.enabled = true;
        var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.cameraVelocityScale = 0.06f; r.velocityScale = 0f; r.lengthScale = 1f;
        r.sharedMaterial = moteMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        m_Motes.Play();
    }
}
