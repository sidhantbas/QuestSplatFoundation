#if UNITY_EDITOR
// Tools > DJ Set > Build wand journey   (run in Assets/Scenes/TempleV4_DJSet.unity)
//   - audio import settings for Assets/Audio/Journey (made by tools/make_journey_audio.py)
//   - "07_Music + Journey": two speaker AudioSources on the PA tops playing the loop, synced by MusicClock.
//     Volume: custom rolloff (full within 8 m, ~35% at 50 m, ~6% at 200 m) + low-pass with distance, so the music is
//     faint and muffled on the meadow and loud and bright on the plaza.
//   - "Wand journey": WandJourney + 2D voice / wind / sfx sources, the magic wand (primitives), materials, and the
//     flight path baked from the meadow (z 214, ~32 m below the temple) over the hill to the plaza (z 17.5):
//     14 m above the local high ground, smoothed, at least 3 m over ground and tree tops, soft take-off and landing.
//   - hides the walking guide in this scene (the DJ is the one who calls you here).
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class JourneyBuilder
{
    const string AudioDir = "Assets/Audio/Journey", MatDir = "Assets/Materials/DJSet";
    // Cinematic route (rig feet; eyes 1.6 m higher). You always face the temple (-Z). A crane-like climb off the meadow
    // until the temple clears the hill crest (~z 160), a high glide at +6..+8 m (the temple's full height in view, with
    // side drift for parallax), then a straight, centred descent onto the plaza.
    static readonly Vector3[] Ctrl = { new(2, -32.5f, 214), new(2, -31f, 208), new(1, -24f, 196), new(-3, -12f, 180), new(-9, 0f, 160), new(-12, 6f, 138),
                                       new(-6, 8f, 112), new(6, 8f, 88), new(8, 6.5f, 64), new(3, 4f, 44), new(0, 1.2f, 28), new(0, -0.5f, 17.5f) };
    const float Spacing = 0.5f, Cruise = 14f;

    static AudioClip Clip(string n, bool music)
    {
        var p = $"{AudioDir}/{n}.wav"; var imp = (AudioImporter)AssetImporter.GetAtPath(p);
        imp.forceToMono = !music; imp.loadInBackground = false;
        var s = imp.defaultSampleSettings; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = music ? 0.6f : 0.45f;
        s.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad; s.preloadAudioData = true;
        imp.defaultSampleSettings = s; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<AudioClip>(p);
    }

    static AudioClip Song(string n)
    {
        var p = $"{AudioDir}/{n}.mp3"; var imp = (AudioImporter)AssetImporter.GetAtPath(p);
        imp.forceToMono = false; imp.loadInBackground = true;
        var st = imp.defaultSampleSettings; st.compressionFormat = AudioCompressionFormat.Vorbis; st.quality = 0.5f;
        st.loadType = AudioClipLoadType.CompressedInMemory; st.preloadAudioData = true; imp.defaultSampleSettings = st; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<AudioClip>(p);
    }

    static Material Mat(string n, Shader sh, System.Action<Material> f)
    {
        var p = $"{MatDir}/{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } else m.shader = sh;
        f(m); EditorUtility.SetDirty(m); return m;
    }

    static void Transparent(Material m, bool additive, int queue)
    {
        m.SetFloat("_Surface", 1); m.SetFloat("_Blend", additive ? 2 : 0); m.SetFloat("_ZWrite", 0);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_Cull", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = queue;
    }

    static AudioSource Src(Transform parent, string n, Vector3 pos, AudioClip c, bool spatial, bool loop, float vol)
    {
        var go = new GameObject(n); go.transform.SetParent(parent, false); go.transform.position = pos;
        var a = go.AddComponent<AudioSource>(); a.clip = c; a.loop = loop; a.playOnAwake = false; a.volume = vol; a.dopplerLevel = 0; a.priority = spatial ? 0 : 10;
        a.spatialBlend = spatial ? 1 : 0; return a;
    }

    [MenuItem("Tools/DJ Set/Build wand journey")]
    public static string Build()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!scene.path.EndsWith("TempleV4_DJSet.unity")) return "open Assets/Scenes/TempleV4_DJSet.unity first";
        var log = new System.Text.StringBuilder();
        var music = Song("let_it_happen");
        var old = GameObject.Find("07_Music + Journey"); if (old) Object.DestroyImmediate(old);
        var root = new GameObject("07_Music + Journey").transform;

        // ---------- music on the PA ----------
        var rolloff = new AnimationCurve(new Keyframe(0, 1), new Keyframe(8f / 260, 1), new Keyframe(20f / 260, 0.72f), new Keyframe(50f / 260, 0.36f),
                                         new Keyframe(100f / 260, 0.16f), new Keyframe(200f / 260, 0.065f), new Keyframe(1, 0.03f));
        for (int i = 0; i < rolloff.length; i++) rolloff.SmoothTangents(i, 0);
        var cutoff = new AnimationCurve(new Keyframe(0, 1), new Keyframe(15f / 260, 1), new Keyframe(60f / 260, 0.25f), new Keyframe(150f / 260, 0.09f), new Keyframe(1, 0.06f));
        var speakers = new List<AudioSource>();
        foreach (var x in new[] { -5.6f, 5.6f })
        {
            var a = Src(root, $"PA music {(x < 0 ? "L" : "R")}", new Vector3(x, 1.83f + 2.2f, 3.9f), music, true, true, 1f);
            a.rolloffMode = AudioRolloffMode.Custom; a.maxDistance = 260; a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, rolloff); a.spread = 70;
            var lpf = a.gameObject.AddComponent<AudioLowPassFilter>(); lpf.customCutoffCurve = cutoff; lpf.lowpassResonanceQ = 1;
            speakers.Add(a);
        }
        var clock = root.gameObject.AddComponent<MusicClock>(); clock.speakers = speakers.ToArray(); clock.bpm = 127.6f; clock.firstBeat = 0.163f; clock.playOnStart = false;
        clock.soundtrack = Src(root, "soundtrack (2D, swells in flight)", Vector3.zero, music, false, true, 0f);
        log.AppendLine($"music: {music.name} ({music.length:0} s), 2 PA sources (rolloff to 260 m + low-pass) + 2D soundtrack layer, MusicClock 127.6 BPM");

        // ---------- materials ----------
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Materials", "DJSet");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit"); var lit = Shader.Find("Universal Render Pipeline/Lit"); var part = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var gold = Mat("Wand_star", unlit, m => m.SetColor("_BaseColor", new Color(1f, 0.85f, 0.35f)));
        var glowPink = Mat("Wand_glow", part, m => { m.SetColor("_BaseColor", new Color(1f, 0.45f, 0.9f, 0.55f)); Transparent(m, true, 3100); });
        var shaftM = Mat("Wand_shaft", lit, m => { m.SetColor("_BaseColor", new Color(0.18f, 0.08f, 0.28f)); m.SetFloat("_Smoothness", 0.7f); m.SetFloat("_Metallic", 0.2f); });
        var bandM = Mat("Wand_band", lit, m => { m.SetColor("_BaseColor", new Color(0.95f, 0.75f, 0.3f)); m.SetFloat("_Smoothness", 0.8f); m.SetFloat("_Metallic", 1f); });
        var trailM = Mat("Wand_trail", part, m => { m.SetColor("_BaseColor", Color.white); Transparent(m, true, 3100); });
        var vigM = Mat("Comfort_vignette", part, m => { m.SetColor("_BaseColor", new Color(0, 0, 0, 0)); Transparent(m, false, 4000); });

        // ---------- the wand (pivot at the grip, +Z to the star) ----------
        var j = new GameObject("Wand journey").transform; j.SetParent(root, false);
        var wand = new GameObject("Magic wand").transform; wand.SetParent(j, false);
        GameObject Part(string n, PrimitiveType t, Vector3 p, Vector3 s, Material m, Vector3 euler = default)
        {
            var g = GameObject.CreatePrimitive(t); g.name = n; Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(wand, false);
            g.transform.localPosition = p; g.transform.localScale = s; g.transform.localEulerAngles = euler; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; return g;
        }
        Part("shaft", PrimitiveType.Cylinder, new Vector3(0, 0, 0.2f), new Vector3(0.032f, 0.65f, 0.032f), shaftM, new Vector3(90, 0, 0));
        foreach (var z in new[] { -0.08f, 0.08f, 0.62f }) Part("band", PrimitiveType.Cylinder, new Vector3(0, 0, z), new Vector3(0.04f, 0.012f, 0.04f), bandM, new Vector3(90, 0, 0));
        Part("star", PrimitiveType.Sphere, new Vector3(0, 0, 0.88f), Vector3.one * 0.07f, gold);
        Part("star ray A", PrimitiveType.Cube, new Vector3(0, 0, 0.88f), new Vector3(0.22f, 0.018f, 0.018f), gold, new Vector3(0, 0, 45));
        Part("star ray B", PrimitiveType.Cube, new Vector3(0, 0, 0.88f), new Vector3(0.22f, 0.018f, 0.018f), gold, new Vector3(0, 0, -45));
        Part("star ray C", PrimitiveType.Cube, new Vector3(0, 0, 0.88f), new Vector3(0.018f, 0.2f, 0.018f), gold);
        Part("glow", PrimitiveType.Sphere, new Vector3(0, 0, 0.88f), Vector3.one * 0.2f, glowPink);
        var tail = new GameObject("sparkle trail").transform; tail.SetParent(wand, false); tail.localPosition = new Vector3(0, 0, -0.47f);
        var tr = tail.gameObject.AddComponent<TrailRenderer>(); tr.sharedMaterial = trailM; tr.time = 1.4f; tr.minVertexDistance = 0.15f; tr.widthMultiplier = 0.09f;
        tr.widthCurve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0)); tr.shadowCastingMode = ShadowCastingMode.Off; tr.emitting = false;
        tr.colorGradient = new Gradient { colorKeys = new[] { new GradientColorKey(new Color(1f, 0.9f, 0.5f), 0), new GradientColorKey(new Color(1f, 0.4f, 0.9f), 0.5f), new GradientColorKey(new Color(0.5f, 0.4f, 1f), 1) },
                                          alphaKeys = new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0f, 1) } };

        // ---------- journey component ----------
        var xr = GameObject.Find("XR Origin (VR)");
        var wj = j.gameObject.AddComponent<WandJourney>();
        wj.xrOrigin = xr.transform; wj.cameraOffset = xr.transform.Find("Camera Offset"); wj.head = wj.cameraOffset.Find("Main Camera").GetComponent<Camera>();
        wj.body = xr.GetComponent<CharacterController>(); wj.locomotion = xr.transform.Find("Locomotion").gameObject;
        wj.wand = wand; wj.sparkles = tr; wj.vignetteMaterial = vigM;
        wj.voice = Src(j, "voice (DJ on the PA)", Vector3.zero, null, false, false, 1f);
        wj.wind = Src(j, "wind", Vector3.zero, Clip("wind_loop", false), false, true, 0f); wj.wind.playOnAwake = true;
        wj.sfx = Src(j, "sfx", Vector3.zero, null, false, false, 0.9f);
        wj.callClip = Clip("dj_call", false); wj.grabClip = Clip("dj_grab", false); wj.flyClip = Clip("dj_fly", false); wj.welcomeClip = Clip("dj_welcome", false); wj.chimeClip = Clip("wand_chime", false);

        // ---------- flight path ----------
        wj.path = BakePath(xr.transform, log); wj.spacing = Spacing; wj.facingYaw = 180f;
        wand.position = wj.path[0] + new Vector3(0, 1.2f, -0.6f);

        // title card + volume, and the benchmark runner
        var ss = j.gameObject.AddComponent<JourneyStartScreen>(); ss.xrOrigin = wj.xrOrigin; ss.head = wj.head; wj.startScreen = ss;
        var bench = j.gameObject.AddComponent<JourneyBench>(); bench.journey = wj; bench.startScreen = ss;
        // right stick down = volume down, so no snap "turn around" on it
        foreach (var st in xr.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.SnapTurnProvider>(true)) { st.enableTurnAround = false; EditorUtility.SetDirty(st); }
        log.AppendLine(TrimShadows());

        // the walking guide would try to follow you from 200 m away: hide it in this scene
        foreach (var g in Object.FindObjectsByType<GuideCompanion>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) { g.gameObject.SetActive(false); log.AppendLine("hid guide: " + g.name); }

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        return log.ToString();
    }

    // Quest: small props (festoon bulbs, knobs, cups, bands...) do not need to cast shadows.
    // The shadow pass then draws far fewer objects. Characters, the booth, speakers and the temple keep theirs.
    public static string TrimShadows()
    {
        int off = 0, kept = 0;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.shadowCastingMode == ShadowCastingMode.Off) continue;
            var b = r.bounds; float size = b.size.magnitude;
            if (size < 0.6f) { r.shadowCastingMode = ShadowCastingMode.Off; EditorUtility.SetDirty(r); off++; } else kept++;
        }
        return $"shadows: turned off on {off} small renderers, {kept} still cast";
    }

    static float Ground(Vector3 p, Transform ignore)
    {
        float best = -999;
        foreach (var h in Physics.RaycastAll(new Vector3(p.x, 300, p.z), Vector3.down, 600, ~(1 << 2), QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(ignore) && h.point.y > best) best = h.point.y;
        return best;
    }

    static Vector3[] BakePath(Transform rig, System.Text.StringBuilder log)
    {
        // Catmull-Rom through the 3D control points, resampled every Spacing metres
        var dense = new List<Vector3>();
        for (int i = 0; i < Ctrl.Length - 1; i++)
        {
            Vector3 p0 = Ctrl[Mathf.Max(i - 1, 0)], p1 = Ctrl[i], p2 = Ctrl[i + 1], p3 = Ctrl[Mathf.Min(i + 2, Ctrl.Length - 1)];
            for (int k = 0; k < 80; k++) { float t = k / 80f, t2 = t * t, t3 = t2 * t; dense.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3)); }
        }
        dense.Add(Ctrl[^1]);
        var pts = new List<Vector3> { dense[0] }; float acc = 0;
        for (int i = 1; i < dense.Count; i++)
        {
            float d = Vector3.Distance(dense[i - 1], dense[i]); acc += d;
            while (acc >= Spacing) { acc -= Spacing; pts.Add(Vector3.Lerp(dense[i - 1], dense[i], 1f - acc / Mathf.Max(d, 1e-5f))); }
        }
        pts[^1] = Ctrl[^1];
        int n = pts.Count; float L = (n - 1) * Spacing;
        var trees = new List<Bounds>(); var veg = GameObject.Find("Vegetation");
        if (veg) foreach (var r in veg.GetComponentsInChildren<Renderer>()) trees.Add(r.bounds);
        float minClear = 999, maxAbove = 0; int lifted = 0;
        var g = new float[n]; var top = new float[n];
        for (int i = 0; i < n; i++)
        {
            g[i] = Ground(pts[i], rig); top[i] = g[i];
            foreach (var b in trees) if (Vector2.Distance(new Vector2(b.center.x, b.center.z), new Vector2(pts[i].x, pts[i].z)) < Mathf.Max(b.extents.x, b.extents.z) + 4f) top[i] = Mathf.Max(top[i], b.max.y);
        }
        // keep >= 3 m over ground and tree tops away from the two ends (smooth bump, not a step)
        var need = new float[n];
        for (int i = 0; i < n; i++) { float s = i * Spacing; need[i] = (s > 8f && L - s > 10f) ? Mathf.Max(0, Mathf.Max(top[i], g[i]) + 3f - pts[i].y) : 0; }
        for (int i = 0; i < n; i++)
        {
            float best = 0; for (int k = -30; k <= 30; k++) { int q = i + k; if (q < 0 || q >= n) continue; best = Mathf.Max(best, need[q] * (1f - Mathf.Abs(k) / 31f)); }
            if (best > 0) { pts[i] += Vector3.up * best; lifted++; }
        }
        for (int i = 0; i < n; i++)
        {
            float s = i * Spacing; if (s > 8f && L - s > 10f) minClear = Mathf.Min(minClear, pts[i].y - top[i]); maxAbove = Mathf.Max(maxAbove, pts[i].y - g[i]);
        }
        pts[0] = new Vector3(pts[0].x, g[0], pts[0].z); pts[n - 1] = new Vector3(pts[n - 1].x, g[n - 1], pts[n - 1].z);
        log.AppendLine($"route: {L:0} m, {n} points, start {pts[0]:F1} -> land {pts[n - 1]:F1}; highest {maxAbove:0.0} m above ground; min clearance {minClear:0.0} m; {lifted} points lifted for clearance");
        return pts.ToArray();
    }
}
#endif
