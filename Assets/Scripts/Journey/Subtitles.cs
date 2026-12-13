// Subtitles: a caption for every announcement (the DJ's lines over the PA) and short game messages.
//   Subtitles.Say(clip)            caption for a voice clip, timed to its length (long lines are split into parts)
//   Subtitles.Show(text, seconds)  any caption
// The caption floats 1.6 m ahead and a little below the centre of your view, on a dark box, and follows your view
// lazily (it only catches up when you look more than 18 degrees away), so it never jitters with your head.
// Created on first use; nothing in the scene. Works in VR and on the desktop.
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class Subtitles : MonoBehaviour
{
    // the words of every voice clip (the clips were made from these, see Tools/make_*_lines.py)
    static readonly Dictionary<string, string> Lines = new()
    {
        { "dj_call_forest", "Hey! You, on the meadow! The party at the temple of music is starting, and we need you here! But nobody walks to the temple. Turn around. The old forest behind you keeps a magic wand. Follow the fireflies, and bring it to life!" },
        { "dj_call", "Hey! You! Up on the meadow! Yes, you! The party at the temple of music is starting, and we need you here!" },
        { "dj_grab_forest", "There it is! Reach out, and take the wand!" },
        { "dj_grab", "Grab the magic wand in front of you!" },
        { "dj_fly", "That's it! Hold the trigger to fly. Follow the music!" },
        { "dj_welcome", "Welcome to the temple of music! Make some noise!" },
        { "dj_score_all", "Welcome to the temple of music! Five out of five, you lit up the whole town! Now come to the front of the stage, and drop the beat!" },
        { "dj_score_some", "Welcome to the temple of music! Now let's wake up the whole town. Come to the front of the stage, and drop the beat!" },
        { "dj_prompt", "Hit the glowing button!" },
        { "dj_drop", "Three! Two! One! Make some noise!" },
    };

    public const string Speaker = "<color=#FFC86B>DJ:</color> ";
    const float Distance = 1.6f, Below = 0.42f, CatchUpAngle = 18f, MaxChars = 80;

    static Subtitles s_I;
    TextMeshPro m_Text;
    readonly Queue<(string text, float seconds)> m_Parts = new();
    float m_Until, m_Shown; bool m_Placed, m_Follow; Vector3 m_Dir;

    public static void Say(AudioClip clip)
    {
        if (!clip || !Lines.TryGetValue(clip.name, out var words)) return;
        Show(Speaker + words, clip.length);
    }

    public static void Show(string text, float seconds)
    {
        if (!s_I) s_I = new GameObject("Subtitles (runtime)").AddComponent<Subtitles>();
        s_I.Set(text, seconds);
    }

    void Set(string text, float seconds)
    {
        Ensure(); m_Parts.Clear();
        // split long lines at sentence ends into parts of <= MaxChars, each shown for its share of the time
        string prefix = text.StartsWith(Speaker) ? Speaker : "";
        string body = text.Substring(prefix.Length);
        var parts = new List<string>(); var cur = "";
        foreach (var sentence in SplitSentences(body))
        {
            if (cur.Length > 0 && cur.Length + sentence.Length > MaxChars) { parts.Add(cur.Trim()); cur = ""; }
            cur += sentence;
        }
        if (cur.Trim().Length > 0) parts.Add(cur.Trim());
        float total = 0; foreach (var p in parts) total += p.Length;
        foreach (var p in parts) m_Parts.Enqueue((prefix + p, Mathf.Max(1.2f, seconds * p.Length / Mathf.Max(1f, total))));
        Next();
    }

    static IEnumerable<string> SplitSentences(string s)
    {
        int start = 0;
        for (int i = 0; i < s.Length; i++)
            if ((s[i] == '.' || s[i] == '!' || s[i] == '?') && (i + 1 == s.Length || s[i + 1] == ' ')) { yield return s.Substring(start, i + 1 - start) + " "; start = i + 1; }
        if (start < s.Length) yield return s.Substring(start);
    }

    void Next()
    {
        if (m_Parts.Count == 0) return;
        var (text, seconds) = m_Parts.Dequeue();
        m_Text.text = $"<mark=#000000E0 padding=\"22,22,10,10\">{text}</mark>";
        m_Shown = Time.time; m_Until = Time.time + seconds;
        m_Text.gameObject.SetActive(true);
    }

    void Ensure()
    {
        if (m_Text) return;
        var go = new GameObject("caption"); go.transform.SetParent(transform, false);
        m_Text = go.AddComponent<TextMeshPro>();
        m_Text.fontSize = 0.6f; m_Text.alignment = TextAlignmentOptions.Center;
        m_Text.rectTransform.sizeDelta = new Vector2(1.7f, 0.5f);
        m_Text.textWrappingMode = TextWrappingModes.Normal;
        m_Text.color = Color.white; m_Text.sortingOrder = 100;
        m_Text.outlineWidth = 0.25f; m_Text.outlineColor = Color.black;      // readable over bright sky too
    }

    void LateUpdate()
    {
        if (!m_Text || !m_Text.gameObject.activeSelf) return;
        if (Time.time > m_Until) { if (m_Parts.Count > 0) Next(); else { m_Text.gameObject.SetActive(false); return; } }
        var cam = Camera.main; if (!cam) return;
        var f = cam.transform.forward; f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
        if (!m_Placed) { m_Dir = f; m_Placed = true; }
        float off = Vector3.Angle(m_Dir, f);
        if (off > CatchUpAngle) m_Follow = true; else if (off < 2f) m_Follow = false;
        if (m_Follow) m_Dir = Vector3.Slerp(m_Dir, f, 1f - Mathf.Exp(-5f * Time.deltaTime)).normalized;
        var pos = cam.transform.position + m_Dir * Distance + Vector3.down * Below;
        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - cam.transform.position));
        float a = Mathf.Clamp01((Time.time - m_Shown) / 0.2f) * Mathf.Clamp01((m_Until - Time.time) / 0.25f + (m_Parts.Count > 0 ? 1f : 0f));
        m_Text.alpha = a;
    }
}
