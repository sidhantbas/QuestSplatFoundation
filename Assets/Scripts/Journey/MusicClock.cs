// The DJ set's music. Every source (the two PA speakers + the 2D "soundtrack" layer) is started on the same DSP tick,
// and Beat follows the song, so the DJ and the dancers move in time with what you hear (DJController / NPCDancer).
// PA volume falls off with distance (custom rolloff + low-pass, set up by JourneyBuilder): faint and muffled on the
// meadow, loud on the plaza. The soundtrack layer is non-spatial; WandJourney swells it during the flight.
// Duck() lowers everything while the DJ talks.
using UnityEngine;

public class MusicClock : MonoBehaviour
{
    public float bpm = 127.6f;
    [Tooltip("seconds from the start of the clip to the first beat")] public float firstBeat = 0.163f;
    public AudioSource[] speakers;
    public AudioSource soundtrack;             // 2D layer, same clip
    [Tooltip("start as soon as the scene loads (off: WandJourney starts it after the DJ's call)")] public bool playOnStart = true;
    [Range(0, 1)] public float volume = 1f;
    [Range(0, 1)] public float duckedVolume = 0.45f;
    [Range(0, 1)] public float soundtrackLevel = 0f;   // set by WandJourney
    public static MusicClock Instance { get; private set; }
    public static bool Running => Instance && Instance.m_StartDsp > 0 && AudioSettings.dspTime >= Instance.m_StartDsp + Instance.firstBeat;
    public static float Bpm => Instance ? Instance.bpm : 124f;
    /// <summary>Beats since the song's first beat; falls back to scene time when no music runs.</summary>
    public static float Beat => Running ? (float)((AudioSettings.dspTime - Instance.m_StartDsp - Instance.firstBeat) * Instance.bpm / 60.0) : Time.time * 124f / 60f;
    double m_StartDsp; float m_Duck = 1f, m_DuckTarget = 1f, m_Track;

    void OnEnable() { Instance = this; }
    void OnDisable() { if (Instance == this) Instance = null; }
    void Start() { foreach (var s in All()) if (s) s.volume = 0; if (playOnStart) Play(); }

    System.Collections.Generic.IEnumerable<AudioSource> All() { foreach (var s in speakers) yield return s; if (soundtrack) yield return soundtrack; }

    public bool Started => m_StartDsp > 0;
    public void Play()
    {
        if (Started) return;
        m_StartDsp = AudioSettings.dspTime + 0.3;
        foreach (var s in All()) if (s) { s.loop = true; s.PlayScheduled(m_StartDsp); }
    }

    public void Duck(bool on) { m_DuckTarget = on ? duckedVolume : 1f; }

    void Update()
    {
        m_Duck = Mathf.MoveTowards(m_Duck, m_DuckTarget, Time.deltaTime * 1.5f);
        m_Track = Mathf.MoveTowards(m_Track, soundtrackLevel, Time.deltaTime * 0.25f);     // slow, cinematic swells
        foreach (var s in speakers) if (s) s.volume = volume * m_Duck;
        if (soundtrack) soundtrack.volume = volume * m_Duck * m_Track;
    }
}
