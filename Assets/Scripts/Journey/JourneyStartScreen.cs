// Title card + volume for the DJ-set experience (made for recording: nothing starts until you press).
//   - A floating panel on the meadow, under your view of the temple: "WAKE THE TEMPLE  -  press A or the trigger".
//     WandJourney waits (no DJ call, no music) until Started is true.
//   - Volume, any time: right thumbstick up / down (keyboard - / =), 10 % steps. A bar pops up in view for 1.5 s.
//     Sets the master volume (AudioListener.volume) and remembers it between runs.
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class JourneyStartScreen : MonoBehaviour
{
    public Transform xrOrigin;
    public Camera head;
    public float panelDistance = 2.2f;
    public bool Started { get; private set; }
    public void ForceStart() => Started = true;

    InputAction m_Start, m_Stick, m_VolKeys;
    TextMeshPro m_Title, m_Body, m_Popup; Transform m_Panel; float m_PopupTime = -10f, m_Repeat, m_Fade = 1f;
    const string Pref = "journey_volume";

    void Awake()
    {
        m_Start = new InputAction("start", InputActionType.Button);
        foreach (var b in new[] { "<XRController>{RightHand}/primaryButton", "<XRController>{LeftHand}/primaryButton", "<XRController>{RightHand}/triggerPressed",
                                  "<XRController>{LeftHand}/triggerPressed", "<Keyboard>/enter", "<Keyboard>/numpadEnter" }) m_Start.AddBinding(b);
        m_Stick = new InputAction("vol", InputActionType.Value, "<XRController>{RightHand}/thumbstick");
        m_VolKeys = new InputAction("volkeys", InputActionType.Value);
        m_VolKeys.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/minus").With("Positive", "<Keyboard>/equals");
        m_Start.Enable(); m_Stick.Enable(); m_VolKeys.Enable();
        AudioListener.volume = PlayerPrefs.GetFloat(Pref, 0.8f);
        BuildPanel();
    }

    void OnDestroy() { m_Start?.Dispose(); m_Stick?.Dispose(); m_VolKeys?.Dispose(); }

    TextMeshPro Text(Transform parent, string n, Vector3 pos, float size, FontStyles style)
    {
        var go = new GameObject(n); go.transform.SetParent(parent, false); go.transform.localPosition = pos;
        var t = go.AddComponent<TextMeshPro>(); t.fontSize = size * 1.25f; t.fontStyle = style; t.alignment = TextAlignmentOptions.Center;
        t.rectTransform.sizeDelta = new Vector2(2.4f, 0.5f); t.color = Color.white; t.outlineWidth = 0.18f; t.outlineColor = new Color(0.1f, 0f, 0.2f);
        t.enableWordWrapping = false; return t;
    }

    void BuildPanel()
    {
        m_Panel = new GameObject("start panel").transform;
        m_Title = Text(m_Panel, "title", new Vector3(0, 0.16f, 0), 1.5f, FontStyles.Bold);
        m_Title.text = "<color=#FFD966>WAKE THE TEMPLE</color>";   // game name (10 Dec); the venue in the story stays "the Temple of Music"
        m_Body = Text(m_Panel, "body", new Vector3(0, -0.12f, 0), 0.55f, FontStyles.Normal);
        m_Popup = Text(head.transform, "volume popup", new Vector3(0, -0.32f, 1.3f), 0.5f, FontStyles.Bold);
        m_Popup.gameObject.SetActive(false);
    }

    static string Bar(float v) { int n = Mathf.RoundToInt(v * 10); return "<color=#FFD966>" + new string('|', n) + "</color><color=#555555>" + new string('|', 10 - n) + "</color>"; }

    void Update()
    {
        // ---- volume ----
        float axis = m_Stick.ReadValue<Vector2>().y; float k = m_VolKeys.ReadValue<float>(); if (Mathf.Abs(k) > 0.5f) axis = k;
        m_Repeat -= Time.unscaledDeltaTime;
        if (Mathf.Abs(axis) > 0.7f && m_Repeat <= 0f)
        {
            AudioListener.volume = Mathf.Clamp01(Mathf.Round((AudioListener.volume + Mathf.Sign(axis) * 0.1f) * 10f) / 10f);
            PlayerPrefs.SetFloat(Pref, AudioListener.volume); m_Repeat = 0.28f; m_PopupTime = Time.unscaledTime;
        }
        else if (Mathf.Abs(axis) < 0.3f) m_Repeat = 0f;
        bool pop = Started && Time.unscaledTime - m_PopupTime < 1.5f;
        if (m_Popup.gameObject.activeSelf != pop) m_Popup.gameObject.SetActive(pop);
        if (pop) m_Popup.text = $"VOLUME  {Bar(AudioListener.volume)}  {Mathf.RoundToInt(AudioListener.volume * 100)}%";

        // ---- title card ----
        if (!m_Panel) return;
        if (!Started)
        {
            var fwd = xrOrigin.forward; float eye = Mathf.Max(1.2f, head.transform.position.y - xrOrigin.position.y);
            var hf = new Vector3(head.transform.position.x, xrOrigin.position.y, head.transform.position.z);
            m_Panel.SetPositionAndRotation(hf + fwd * panelDistance + Vector3.up * (eye - 0.45f), Quaternion.LookRotation(fwd));
            m_Body.text = $"Press  <b>A</b>  or the  <b>trigger</b>  to start\n<size=70%>volume  {Bar(AudioListener.volume)}  {Mathf.RoundToInt(AudioListener.volume * 100)}%   (right stick up / down)</size>";
            if (m_Start.WasPressedThisFrame()) Started = true;
        }
        else
        {
            m_Fade -= Time.deltaTime * 1.5f; m_Panel.localScale = Vector3.one * Mathf.Max(0f, m_Fade);
            if (m_Fade <= 0f) { Destroy(m_Panel.gameObject); m_Panel = null; }
        }
    }
}
