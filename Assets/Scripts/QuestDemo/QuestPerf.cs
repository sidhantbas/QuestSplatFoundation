// QuestPerf: on-headset performance HUD + quality presets for the lab test (Quest 2), added by itself at startup
// (no scene edits). Right B = cycle preset High / Medium / Low; Left Y = show / hide the HUD.
//   High   : splat SH 3, render scale 1.0, no foveation, all splats
//   Medium : splat SH 1, render scale 0.9, foveation 0.5, truck hidden, rocks to 90 m
//   Low    : 150k splat file, SH 0, render scale 0.75, foveation 1, truck hidden, rocks to 60 m
//   Lite   : 75k splat file (quest_decimate.py), SH 0, splats 0.8x size, render scale 0.7, foveation 1, no sun shadows, rocks to 50 m   (start preset)
//   (9 Dec: Lite is the default after the Quest cost test: the splat is ~80% of the frame; see Logs/evidence/2026-12-09_flicker_incident.md)
//   The chosen preset is saved (PlayerPrefs) and used again at the next launch.
//   (High: rocks to 150 m. Rock cull = camera layerCullDistances on layer 24 "FarCull", hybrid scene only)
// The HUD shows FPS (0.5 s average), the slowest frame, the preset and the splats drawn. Render scale and foveation
// are applied only in a player build (in the Editor they would change the shared URP asset).
using System.Collections.Generic;
using System.Linq;
using GaussianSplatting.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

public class QuestPerf : MonoBehaviour
{
    struct Preset { public string name; public int sh; public float scale, fov, cull, splat; public bool truck, shadows; public string file; }   // file: replaces "_300k" in the splat path (null = keep 300k)
    static readonly Preset[] Presets =
    {
        new Preset { name = "HIGH",   sh = 3, splat = 1f,    scale = 1.00f, fov = 0f,   cull = 150f, truck = true,  shadows = true },
        new Preset { name = "MEDIUM", sh = 1, splat = 1f,    scale = 0.90f, fov = 0.5f, cull = 90f,  truck = false, shadows = true },
        new Preset { name = "LOW",    sh = 0, splat = 1f,    scale = 0.75f, fov = 1f,   cull = 60f,  truck = false, shadows = true, file = "_150k" },
        new Preset { name = "LITE",   sh = 0, splat = 0.8f,  scale = 0.70f, fov = 1f,   cull = 50f,  truck = false, shadows = false, file = "_75k" },   // 75k splat, no sun shadows
    };
    const int StartPreset = 3;   // LITE

    // the saved choice belongs to this app version: every new build starts on the default (LITE), so a preset picked
    // with B while testing an older build can never slow down a demo or a benchmark (9 Dec: v8.4 measured 13 fps that way)
    static string PrefKey => "QuestPerf.preset." + Application.version;
    int m_Preset = StartPreset;
    readonly Dictionary<GaussianSplatRenderer, string> m_Src = new();   // original (300k) source per splat
    Light m_Sun; LightShadows m_SunShadows;
    TextMeshPro m_Text;
    InputAction m_Cycle, m_Toggle;
    float m_Acc, m_Worst; int m_Frames;
    float m_ShownFps, m_ShownWorstMs;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindAnyObjectByType<QuestPerf>()) return;
        var go = new GameObject("QuestPerf (runtime)"); DontDestroyOnLoad(go); go.AddComponent<QuestPerf>();
    }

    void Start()
    {
        m_Cycle = new InputAction("cycle", InputActionType.Button, "<XRController>{RightHand}/secondaryButton");
        m_Cycle.AddBinding("<Keyboard>/p");
        m_Toggle = new InputAction("hud", InputActionType.Button, "<XRController>{LeftHand}/secondaryButton");
        m_Toggle.AddBinding("<Keyboard>/h");
        m_Cycle.Enable(); m_Toggle.Enable();
        Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;   // XR compositor paces frames
        m_Sun = RenderSettings.sun ? RenderSettings.sun : FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
        if (m_Sun) m_SunShadows = m_Sun.shadows;
        m_Preset = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, StartPreset), 0, Presets.Length - 1);   // the preset picked last time stays
        Apply();
    }

    void OnDestroy() { m_Cycle?.Dispose(); m_Toggle?.Dispose(); }

    void EnsureHud()
    {
        if (m_Text) return;
        var cam = Camera.main; if (!cam) return;
        var go = new GameObject("QuestPerf HUD");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, -0.28f, 1.2f);
        m_Text = go.AddComponent<TextMeshPro>();
        m_Text.fontSize = 0.6f; m_Text.alignment = TextAlignmentOptions.Center;
        m_Text.rectTransform.sizeDelta = new Vector2(1.2f, 0.3f);
        m_Text.color = Color.white; m_Text.outlineWidth = 0.2f; m_Text.outlineColor = Color.black;
        if (FindAnyObjectByType<WandJourney>()) m_Text.gameObject.SetActive(false);   // DJ set is recorded: HUD starts hidden (Y shows it)
    }

    void Apply()
    {
        var p = Presets[m_Preset];
        Debug.Log($"[QuestPerf] preset {p.name} (splat file {(p.file ?? "_300k")}, SH {p.sh}, splat size {p.splat}, render scale {p.scale}, shadows {p.shadows})");
        foreach (var r in FindObjectsByType<GaussianSplatRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            r.m_SHOrder = p.sh; r.m_SplatScale = p.splat;
            if (r.m_SourcePath != null && r.m_SourcePath.Contains("_300k"))
            {
                if (!m_Src.ContainsKey(r)) m_Src[r] = r.m_SourcePath;
                string want = p.file != null ? m_Src[r].Replace("_300k", p.file) : m_Src[r];
                if (r.m_SourcePath != want) r.m_SourcePath = want;     // the renderer reloads the file when the path changes
            }
            else if (m_Src.TryGetValue(r, out var orig) && p.file == null) r.m_SourcePath = orig;
            if (r.m_SourcePath != null && r.m_SourcePath.Contains("truck")) r.gameObject.SetActive(p.truck);
        }
        // layer 24 "FarCull" (rocks, boulders, bushes; set by HybridQuestOptimize): not drawn beyond p.cull metres
        if (m_Sun) m_Sun.shadows = p.shadows ? m_SunShadows : LightShadows.None;
        var cam = Camera.main;
        if (cam) { var d = new float[32]; d[24] = p.cull; cam.layerCullDistances = d; }
        if (!Application.isEditor)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.renderScale = p.scale;
            var displays = new List<XRDisplaySubsystem>(); SubsystemManager.GetSubsystems(displays);
            foreach (var d in displays)
            {
                d.foveatedRenderingFlags = XRDisplaySubsystem.FoveatedRenderingFlags.None;
                d.foveatedRenderingLevel = p.fov;
            }
        }
    }

    void Update()
    {
        if (m_Cycle.WasPressedThisFrame()) { m_Preset = (m_Preset + 1) % Presets.Length; PlayerPrefs.SetInt(PrefKey, m_Preset); PlayerPrefs.Save(); Apply(); }
        EnsureHud();
        if (m_Toggle.WasPressedThisFrame() && m_Text) m_Text.gameObject.SetActive(!m_Text.gameObject.activeSelf);

        float dt = Time.unscaledDeltaTime; m_Acc += dt; m_Frames++; m_Worst = Mathf.Max(m_Worst, dt);
        if (m_Acc >= 0.5f)
        {
            m_ShownFps = m_Frames / m_Acc; m_ShownWorstMs = m_Worst * 1000f;
            m_Acc = 0f; m_Frames = 0; m_Worst = 0f;
            if (m_Text && m_Text.gameObject.activeSelf)
            {
                int splats = FindObjectsByType<GaussianSplatRenderer>(FindObjectsSortMode.None).Where(r => r.isActiveAndEnabled).Sum(r => r.splatCount);
                string col = m_ShownFps >= 70f ? "#7CFC00" : m_ShownFps >= 55f ? "#FFD700" : "#FF5050";
                m_Text.text = $"<color={col}>{m_ShownFps:0} FPS</color>  worst {m_ShownWorstMs:0} ms\n" +
                              $"{Presets[m_Preset].name}  {splats / 1000}k splats   B: quality  Y: hide";
            }
        }
    }
}
