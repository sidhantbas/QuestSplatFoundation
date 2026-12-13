// Benchmark run of the wand journey, for measuring FPS on the Quest without wearing it.
// Turned on by a flag file (deleted at start, so the next normal launch is normal):
//   adb shell touch /sdcard/Android/data/<package>/files/bench      (in the editor: tick `forceInEditor`)
//   adb shell am broadcast -a com.oculus.vrpowermanager.prox_close   (keeps the display on with nobody wearing it)
//   cost breakdown: write "cost" into the flag file (see AB()). Otherwise:
// It presses Start, grabs the wand, flies at full throttle with the view locked forward at eye height, then looks
// round the plaza for 20 s. Every second it logs:  [Bench] t stage dist pos fps worstMs
using UnityEngine;

public class JourneyBench : MonoBehaviour
{
    public WandJourney journey;
    public JourneyStartScreen startScreen;
    public bool forceInEditor;
    bool m_On, m_AB, m_Cost; float m_Acc, m_Worst, m_T, m_LandedAt = -1; int m_Frames;

    void Awake()
    {
        var flag = System.IO.Path.Combine(Application.persistentDataPath, "bench");
        m_On = (Application.isEditor && forceInEditor) || System.IO.File.Exists(flag);
        if (System.IO.File.Exists(flag)) { var txt = System.IO.File.ReadAllText(flag); m_AB = txt.Contains("ab") || txt.Contains("cost"); m_Cost = txt.Contains("cost"); System.IO.File.Delete(flag); }
        if (!m_On) { enabled = false; return; }
        var tpd = journey.head.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>(); if (tpd) tpd.enabled = false;
        Debug.Log("[Bench] start " + Application.version + (m_AB ? " A/B" : ""));
        if (m_AB) { journey.enabled = false; if (journey.body) journey.body.enabled = false; if (journey.locomotion) journey.locomotion.SetActive(false); if (journey.wand) journey.wand.gameObject.SetActive(false); StartCoroutine(AB()); }
    }

    void LateUpdate()
    {
        if (m_AB) return;
        var cam = journey.head.transform; cam.localPosition = new Vector3(0, 1.6f, 0);
        float yaw = m_LandedAt > 0 ? (Time.time - m_LandedAt) * 18f : 0f;                    // look round the plaza
        cam.localRotation = Quaternion.Euler(m_LandedAt > 0 ? 5f : 8f, yaw, 0);
        if (startScreen && !startScreen.Started && Time.time > 3f) startScreen.ForceStart();
        if (journey.stage == WandJourney.Stage.Wand && Time.time > 1f) journey.ForceMount();
        journey.debugThrottle = 1f;
        if (journey.stage == WandJourney.Stage.Landed && m_LandedAt < 0) m_LandedAt = Time.time;

        float dt = Time.unscaledDeltaTime; m_Acc += dt; m_Frames++; m_Worst = Mathf.Max(m_Worst, dt); m_T += dt;
        if (m_Acc >= 1f)
        {
            Debug.Log($"[Bench] t={m_T:0} stage={journey.stage} dist={journey.distance:0} pos={journey.xrOrigin.position:F0} fps={m_Frames / m_Acc:0.0} worstMs={m_Worst * 1000f:0}");
            m_Acc = 0; m_Frames = 0; m_Worst = 0;
        }
        if (m_LandedAt > 0 && Time.time - m_LandedAt > 22f) { Debug.Log("[Bench] done"); enabled = false; }
    }

    // ---------- A/B: switch one thing off at a time, at 4 spots, and log the frame rate ----------
    System.Collections.IEnumerator AB()
    {
        yield return new WaitForSeconds(4f);
        if (startScreen) startScreen.ForceStart();
        var cam = journey.head.transform; var rig = journey.xrOrigin;
        var path = journey.path; int n = path.Length;
        var spots = new (string name, Vector3 pos)[] { ("meadow", path[0]), ("midair", path[n / 2]), ("approach", path[(int)(n * 0.9f)]), ("plaza", path[n - 1]) };
        var splats = FindObjectsByType<GaussianSplatting.Runtime.GaussianSplatRenderer>(FindObjectsSortMode.None);
        var sun = System.Array.Find(FindObjectsByType<Light>(FindObjectsSortMode.None), l => l.type == LightType.Directional);
        var grass = FindAnyObjectByType<FoliageField>();
        var chars = GameObject.Find("05_Characters"); var veg = GameObject.Find("Vegetation"); var hill = GameObject.Find("Hill (blockout)");
        var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        var displays = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>(); SubsystemManager.GetSubsystems(displays);
        void Fov(float f) { foreach (var d in displays) d.foveatedRenderingLevel = f; }
        float scale0 = urp ? urp.renderScale : 1f; var shadows0 = sun ? sun.shadows : LightShadows.None;
        var opt = GaussianSplatting.Runtime.GaussianSplatRenderingOptions.instance;
        var main = System.Array.Find(splats, r => r.m_SourcePath != null && r.m_SourcePath.Contains("TempleV4"));
        string src0 = main ? main.m_SourcePath : null; int sh0 = main ? main.m_SHOrder : 1;
        System.Collections.IEnumerator Src(string p) { if (!main || main.m_SourcePath == p) yield break; main.m_SourcePath = p; yield return null; float w = 0; while (main.isLoading && w < 15f) { w += Time.unscaledDeltaTime; yield return null; } }
        void Mode(bool sto, GaussianSplatting.Runtime.StochasticTemporalFilter f) { opt.m_Transparency = sto ? GaussianSplatting.Runtime.TransparencyMode.Stochastic : GaussianSplatting.Runtime.TransparencyMode.SortedBlended; opt.m_TemporalFilter = f; }
        string half = src0 != null ? src0.Replace("300k", "150k") : null;
        var None = GaussianSplatting.Runtime.StochasticTemporalFilter.None; var Simple = GaussianSplatting.Runtime.StochasticTemporalFilter.SimpleAccumulation;
        var cfgs = new (string name, string src, int sh, bool sto, GaussianSplatting.Runtime.StochasticTemporalFilter f, float scale)[] {
            ("base_300k_sh1", src0, sh0, false, None, 1f),
            ("300k_sh0", src0, 0, false, None, 1f),
            ("300k_stoch", src0, sh0, true, None, 1f),
            ("300k_stoch_acc", src0, sh0, true, Simple, 1f),
            ("150k_sh1", half, sh0, false, None, 1f),
            ("150k_sh0", half, 0, false, None, 1f),
            ("150k_stoch_sh0", half, 0, true, None, 1f),
            ("150k_sh0_scale0.8", half, 0, false, None, 0.8f),
        };
        spots = new[] { spots[0], spots[2], spots[3] };
        if (m_Cost)
        {
            // Cost breakdown: switch ONE thing off at a time (then everything but the splat), log fps at each spot.
            // "adb shell 'echo cost > /sdcard/Android/data/<package>/files/bench'"  -- headset on the desk, never worn.
            var mainGo = main ? main.gameObject : null;
            var steps = new (string name, System.Action off, System.Action on)[] {
                ("baseline", () => { }, () => { }),
                ("no_splat", () => { foreach (var r in splats) r.gameObject.SetActive(false); }, () => { foreach (var r in splats) r.gameObject.SetActive(true); }),
                ("no_shadows", () => { if (sun) sun.shadows = LightShadows.None; }, () => { if (sun) sun.shadows = shadows0; }),
                ("no_vegetation", () => { if (veg) veg.SetActive(false); }, () => { if (veg) veg.SetActive(true); }),
                ("no_grass", () => { if (grass) grass.gameObject.SetActive(false); }, () => { if (grass) grass.gameObject.SetActive(true); }),
                ("no_hill", () => { if (hill) hill.SetActive(false); }, () => { if (hill) hill.SetActive(true); }),
                ("no_characters", () => { if (chars) chars.SetActive(false); }, () => { if (chars) chars.SetActive(true); }),
                ("ffr_high", () => Fov(1f), () => Fov(0f)),
                ("splat_only", () => { if (sun) sun.shadows = LightShadows.None; if (veg) veg.SetActive(false); if (hill) hill.SetActive(false); if (chars) chars.SetActive(false); },
                               () => { if (sun) sun.shadows = shadows0; if (veg) veg.SetActive(true); if (hill) hill.SetActive(true); if (chars) chars.SetActive(true); }),
            };
            foreach (var spot in spots)
            {
                rig.position = spot.pos; var to = new Vector3(0, 0, 2) - spot.pos; to.y = 0;
                rig.rotation = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : Vector3.back);
                cam.localPosition = new Vector3(0, 1.6f, 0); cam.localRotation = Quaternion.Euler(spot.name == "plaza" ? 2f : 6f, 0, 0);
                foreach (var st in steps)
                {
                    st.off(); yield return new WaitForSeconds(1.0f);
                    int f = 0; float t = 0, worst = 0; while (t < 2.5f) { float d = Time.unscaledDeltaTime; t += d; f++; worst = Mathf.Max(worst, d); yield return null; }
                    Debug.Log($"[COST] {spot.name,-8} {st.name,-14} fps={f / t:0.0} ms={1000f * t / f:0.0} worstMs={worst * 1000f:0}");
                    st.on(); yield return null;
                }
            }
            Debug.Log("[Bench] done");
            yield break;
        }
        foreach (var c in cfgs)
        {
            yield return Src(c.src);
            foreach (var spot in spots)
            {
                rig.position = spot.pos; var to = new Vector3(0, 0, 2) - spot.pos; to.y = 0;
                rig.rotation = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : Vector3.back);
                cam.localPosition = new Vector3(0, 1.6f, 0); cam.localRotation = Quaternion.Euler(spot.name == "plaza" ? 2f : 6f, 0, 0);
                foreach (var r in splats) { if (r == main) { r.m_SHOrder = c.sh; r.m_SplatScale = c.scale; } }
                Mode(c.sto, c.f);
                yield return new WaitForSeconds(1.2f);
                int f = 0; float t = 0; while (t < 2f) { t += Time.unscaledDeltaTime; f++; yield return null; }
                Debug.Log($"[AB] {spot.name,-8} {c.name,-18} fps={f / t:0.0}");
            }
        }
        if (main) { main.m_SHOrder = sh0; main.m_SplatScale = 1f; } Mode(false, None);
        Debug.Log("[Bench] done");
    }
}
