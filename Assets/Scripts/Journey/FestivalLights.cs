// FestivalLights: the town's lights are the goal of the flight.
//   - At the start the village is dark: festoon bulbs, lamp posts and wall lanterns (every renderer using the
//     village_lamp_glow material) show an unlit glass, and their point lights are off.
//   - The town is split into `sections` along the road, from the meadow end (high z) to the temple end. Flying
//     through ring i lights section i (WandJourney.onRing), so the street wakes up right where you are.
//   - Missed rings leave their section dark until the beat drop at the stage, which lights everything (LightAll).
// Only used when the journey starts on the meadow; otherwise the lights stay as they are.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FestivalLights : MonoBehaviour
{
    public WandJourney journey;
    public int sections = 5;
    [Tooltip("only lights beyond this z belong to the town (the plaza lamps keep burning)")] public float townStartZ = 55f;
    public float fadeIn = 0.9f;

    public static FestivalLights Instance { get; private set; }
    public int SectionsLit { get; private set; }

    struct Glow { public Renderer r; public int slot; }
    struct Lamp { public Light l; public float intensity; }
    List<Glow>[] m_Glows; List<Lamp>[] m_Lamps; bool[] m_Lit;
    Material m_On, m_Off;

    void Awake() { Instance = this; }

    void Start()
    {
        if (!journey) journey = FindAnyObjectByType<WandJourney>();
        if (!journey || !journey.startOnMeadow || !journey.enabled) { enabled = false; return; }
        m_Glows = new List<Glow>[sections]; m_Lamps = new List<Lamp>[sections]; m_Lit = new bool[sections];
        for (int i = 0; i < sections; i++) { m_Glows[i] = new(); m_Lamps[i] = new(); }

        // gather: glowing glass, then the point lights of lamps and lanterns
        var glows = new List<(Glow g, float z)>(); var lamps = new List<(Lamp l, float z)>();
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            var mats = r.sharedMaterials;
            for (int k = 0; k < mats.Length; k++)
                if (mats[k] && mats[k].name.StartsWith("village_lamp_glow") && r.bounds.center.z > townStartZ)
                { m_On ??= mats[k]; glows.Add((new Glow { r = r, slot = k }, r.bounds.center.z)); }
        }
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Point || !l.transform.parent || l.transform.position.z <= townStartZ) continue;
            string p = l.transform.parent.name;
            if (p.StartsWith("Lamp") || p.StartsWith("wall_lantern")) lamps.Add((new Lamp { l = l, intensity = l.intensity }, l.transform.position.z));
        }
        if (m_On == null) { enabled = false; return; }
        float zMax = float.MinValue, zMin = float.MaxValue;
        foreach (var g in glows) { zMax = Mathf.Max(zMax, g.z); zMin = Mathf.Min(zMin, g.z); }
        foreach (var l in lamps) { zMax = Mathf.Max(zMax, l.z); zMin = Mathf.Min(zMin, l.z); }
        int Sec(float z) => Mathf.Clamp((int)((zMax - z) / Mathf.Max(1f, zMax - zMin) * sections), 0, sections - 1);
        foreach (var g in glows) m_Glows[Sec(g.z)].Add(g.g);
        foreach (var l in lamps) m_Lamps[Sec(l.z)].Add(l.l);

        // the unlit glass: same colour, dimmer, no emission
        m_Off = new Material(m_On) { name = "village_lamp_glow (off)" };
        m_Off.DisableKeyword("_EMISSION"); m_Off.SetColor("_EmissionColor", Color.black);
        if (m_Off.HasProperty("_BaseColor")) m_Off.SetColor("_BaseColor", m_On.GetColor("_BaseColor") * 0.35f);
        for (int i = 0; i < sections; i++) Apply(i, 0f);
        Debug.Log($"[Festival] {glows.Count} glowing parts and {lamps.Count} lamps in {sections} sections, all dark");

        journey.onRing += (index, passed) => LightSection(index);
    }

    void Apply(int i, float k)      // k: 0 dark, 1 lit
    {
        foreach (var g in m_Glows[i])
        {
            if (!g.r) continue;
            var mats = g.r.sharedMaterials; var want = k > 0.5f ? m_On : m_Off;
            if (mats[g.slot] != want) { mats[g.slot] = want; g.r.sharedMaterials = mats; }
        }
        foreach (var l in m_Lamps[i]) if (l.l) { l.l.enabled = k > 0f; l.l.intensity = l.intensity * k; }
    }

    public void LightSection(int i)
    {
        if (!enabled || i < 0 || i >= sections || m_Lit[i]) return;
        m_Lit[i] = true; SectionsLit++;
        StartCoroutine(Fade(i, 0f));
    }

    public void LightAll()
    {
        if (!enabled) return;
        for (int i = 0; i < sections; i++)
            if (!m_Lit[i]) { m_Lit[i] = true; SectionsLit++; StartCoroutine(Fade(i, 0.25f * i)); }
    }

    IEnumerator Fade(int i, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        for (float t = 0; t < fadeIn; t += Time.deltaTime) { Apply(i, t / fadeIn); yield return null; }
        Apply(i, 1f);
    }
}
