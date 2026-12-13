// BeatDrop: the finale of the journey.
//   After you land, the DJ greets you with your score (all five rings, or not) and asks you to drop the beat. A stone
//   pedestal with a glowing button stands in front of the stage. Walk up and press it: touch it with a glove and
//   squeeze trigger or grip, or squeeze anywhere within `pressReach` (G on the keyboard, same reach).
//   Then the DJ counts in, and on the next bar the whole town lights up (FestivalLights.LightAll), confetti bursts over
//   the stage, the music swells, and an end card shows your rings, the lights you lit yourself and your time.
// The button pulses gently with the beat (size, not brightness: no flashing). Everything is built at runtime.
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class BeatDrop : MonoBehaviour
{
    public WandJourney journey;
    public AudioClip scoreAllClip, scoreSomeClip, promptClip, dropClip;
    [Tooltip("floor point in front of the stage (the plaza slab)")] public Vector3 spot = new Vector3(0f, -0.5f, 12.8f);
    public float pressReach = 2.2f, touchReach = 0.35f, promptDistance = 5f;
    public Material pedestalMaterial, confettiMaterial;

    public enum State { Waiting, Greeting, Armed, Dropping, Done }
    public State state { get; private set; }

    Transform m_Button; Material m_ButtonMat; TMPro.TextMeshPro m_Label; ParticleSystem m_Confetti;
    InputAction m_LT, m_RT, m_LG, m_RG;
    float m_JourneyStart = -1f, m_Prompted = -100f, m_PressPrev;
    int m_LitByRings;

    void Awake()
    {
        InputAction A(string n, string b) { var a = new InputAction(n, InputActionType.Value, b); a.Enable(); return a; }
        m_LT = A("bd_lt", "<XRController>{LeftHand}/trigger"); m_RT = A("bd_rt", "<XRController>{RightHand}/trigger");
        m_LG = A("bd_lg", "<XRController>{LeftHand}/grip"); m_RG = A("bd_rg", "<XRController>{RightHand}/grip");
    }

    void OnDestroy() { m_LT?.Dispose(); m_RT?.Dispose(); m_LG?.Dispose(); m_RG?.Dispose(); }

    void Start()
    {
        if (!journey) journey = FindAnyObjectByType<WandJourney>();
        if (!journey || !journey.startOnMeadow || !journey.enabled) { enabled = false; return; }
        journey.welcomeOverride = true;          // the score line replaces the plain welcome
    }

    void Update()
    {
        if (m_JourneyStart < 0f && journey.stage != WandJourney.Stage.Title) m_JourneyStart = Time.time;
        switch (state)
        {
            case State.Waiting:
                if (journey.stage == WandJourney.Stage.Landed) StartCoroutine(Greet());
                break;
            case State.Armed:
                Pulse();
                float near = Vector3.Distance(Flat(journey.head.transform.position), Flat(m_Button.position));
                bool djTalking = journey.voice && journey.voice.isPlaying;
                if (near < promptDistance && !djTalking && Time.time - m_Prompted > 12f)
                {
                    m_Prompted = Time.time; Say(promptClip);
                }
                if (Pressed(near)) StartCoroutine(Drop());
                break;
        }
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // tests and the benchmark: press the button from code (only while it is waiting to be pressed)
    public void Press() { if (state == State.Armed) StartCoroutine(Drop()); }

    IEnumerator Greet()
    {
        state = State.Greeting;
        m_LitByRings = FestivalLights.Instance ? FestivalLights.Instance.SectionsLit : journey.ringsPassed;
        yield return new WaitForSeconds(0.6f);
        Say(journey.ringsPassed >= journey.RingCount ? scoreAllClip : scoreSomeClip);
        Build();
        m_Prompted = Time.time - 9f;          // the prompt comes ~3 s after the DJ finishes, if you are near and have not pressed
        state = State.Armed;
    }

    bool Pressed(float headDistance)
    {
        float v = Mathf.Max(Mathf.Max(m_LT.ReadValue<float>(), m_RT.ReadValue<float>()), Mathf.Max(m_LG.ReadValue<float>(), m_RG.ReadValue<float>()));
        bool key = Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame;
        bool edge = v > 0.6f && m_PressPrev <= 0.6f; m_PressPrev = v;
        if (!edge && !key) return false;
        if (headDistance < pressReach) return true;
        foreach (var h in new[] { journey.leftHandModel, journey.rightHandModel })
            if (h && h.activeInHierarchy && Vector3.Distance(h.transform.position, m_Button.position) < touchReach) return true;
        return false;
    }

    IEnumerator Drop()
    {
        state = State.Dropping;
        Say(dropClip);
        m_ButtonMat.color = new Color(1f, 0.85f, 0.4f); m_Button.localScale = new Vector3(0.34f, 0.025f, 0.34f);   // pressed in
        if (m_Label) m_Label.gameObject.SetActive(false);
        yield return new WaitForSeconds(dropClip ? dropClip.length * 0.72f : 2.6f);      // "... Make some noise!"
        if (FestivalLights.Instance) FestivalLights.Instance.LightAll();
        if (m_Confetti) m_Confetti.Play();
        if (MusicClock.Instance) { MusicClock.Instance.volume = 1f; MusicClock.Instance.soundtrackLevel = 0.5f; }
        if (journey.sfx && journey.chimeClip) { journey.sfx.pitch = 1.6f; journey.sfx.PlayOneShot(journey.chimeClip, 1f); }
        yield return new WaitForSeconds(3.5f);
        float secs = Time.time - Mathf.Max(0f, m_JourneyStart);
        int rings = journey.ringsPassed, total = journey.RingCount;
        string stars = new string('*', rings) + new string('-', total - rings);
        Subtitles.Show($"<size=140%><color=#FFC86B>THE FESTIVAL IS AWAKE</color></size>\nRings {rings} / {total}  [{stars}]   Town lit by you: {100 * m_LitByRings / Mathf.Max(1, total)}%   Time {(int)secs / 60}:{(int)secs % 60:00}", 9f);
        Debug.Log($"[Game] finale: rings {rings}/{total}, sections lit by rings {m_LitByRings}, time {secs:0} s");
        state = State.Done;
        journey.freeFlightUnlocked = true;
        yield return new WaitForSeconds(9.2f);
        Subtitles.Show("Press A to fly freely over the town and the temple.", 6f);
    }

    void Say(AudioClip c)
    {
        if (!c) return;
        if (journey.voice) { journey.voice.clip = c; journey.voice.Play(); }
        Subtitles.Say(c);
    }

    void Pulse()
    {
        float beat = MusicClock.Beat % 1f;
        float k = 1f + 0.08f * Mathf.Exp(-6f * beat);                 // a soft kick on every beat
        m_Button.localScale = new Vector3(0.34f * k, 0.06f, 0.34f * k);
        if (m_Label) m_Label.transform.rotation = Quaternion.LookRotation(m_Label.transform.position - journey.head.transform.position);
    }

    void Build()
    {
        // the floor: snap to whatever is under the spot
        var p = spot;
        if (Physics.Raycast(spot + Vector3.up * 3f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
        var root = new GameObject("Beat drop pedestal").transform; root.position = p;

        var ped = GameObject.CreatePrimitive(PrimitiveType.Cylinder); ped.name = "pedestal";
        ped.transform.SetParent(root, false); ped.transform.localPosition = new Vector3(0f, 0.5f, 0f); ped.transform.localScale = new Vector3(0.55f, 0.5f, 0.55f);
        var pr = ped.GetComponent<Renderer>(); if (pedestalMaterial) pr.sharedMaterial = pedestalMaterial;

        var btn = GameObject.CreatePrimitive(PrimitiveType.Cylinder); btn.name = "button";
        Destroy(btn.GetComponent<Collider>());
        m_Button = btn.transform; m_Button.SetParent(root, false); m_Button.localPosition = new Vector3(0f, 1.03f, 0f);
        m_Button.localScale = new Vector3(0.34f, 0.06f, 0.34f);
        var br = btn.GetComponent<Renderer>();
        m_ButtonMat = new Material(pedestalMaterial ? pedestalMaterial : br.sharedMaterial) { name = "beat button" };
        m_ButtonMat.color = new Color(1f, 0.25f, 0.2f);
        if (m_ButtonMat.HasProperty("_EmissionColor")) { m_ButtonMat.EnableKeyword("_EMISSION"); m_ButtonMat.SetColor("_EmissionColor", new Color(1f, 0.2f, 0.12f)); }
        br.sharedMaterial = m_ButtonMat;

        var light = new GameObject("glow").AddComponent<Light>(); light.transform.SetParent(root, false);
        light.transform.localPosition = new Vector3(0f, 1.4f, 0f); light.type = LightType.Point; light.range = 3f; light.intensity = 1.2f;
        light.color = new Color(1f, 0.35f, 0.25f); light.shadows = LightShadows.None;

        var label = new GameObject("label"); label.transform.SetParent(root, false); label.transform.localPosition = new Vector3(0f, 2.05f, 0f);
        m_Label = label.AddComponent<TMPro.TextMeshPro>();
        m_Label.text = "<mark=#000000A0 padding=\"14,14,6,6\">DROP THE BEAT</mark>"; m_Label.fontSize = 1.3f;
        m_Label.outlineWidth = 0.25f; m_Label.outlineColor = Color.black;
        m_Label.alignment = TMPro.TextAlignmentOptions.Center; m_Label.rectTransform.sizeDelta = new Vector2(2f, 0.4f);

        // confetti over the stage, launched on the drop
        var cgo = new GameObject("confetti"); cgo.transform.SetParent(root, false); cgo.transform.position = new Vector3(0f, p.y + 3.5f, 8f);
        m_Confetti = cgo.AddComponent<ParticleSystem>(); m_Confetti.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = m_Confetti.main; main.playOnAwake = false; main.loop = false; main.duration = 1f; main.startLifetime = 5f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f); main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
        main.gravityModifier = 0.25f; main.maxParticles = 600;
        main.startColor = new ParticleSystem.MinMaxGradient(new Gradient
        {
            colorKeys = new[] { new GradientColorKey(new Color(1f, 0.3f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.85f, 0.3f), 0.33f), new GradientColorKey(new Color(0.3f, 0.8f, 1f), 0.66f), new GradientColorKey(new Color(0.6f, 1f, 0.4f), 1f) },
            alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
        }) { mode = ParticleSystemGradientMode.RandomColor };
        var em = m_Confetti.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 350), new ParticleSystem.Burst(0.45f, 200) });
        var sh = m_Confetti.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 1.5f;
        cgo.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);       // shoot upwards, then drift down
        var rot = m_Confetti.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
        var vel = m_Confetti.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f); vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        var pr2 = m_Confetti.GetComponent<ParticleSystemRenderer>(); if (confettiMaterial) pr2.sharedMaterial = confettiMaterial;
    }
}
