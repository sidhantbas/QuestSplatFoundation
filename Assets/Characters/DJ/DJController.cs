// DJ behaviour: the groove clip (head nod, knee bounce, sway; DJ_Groove.anim, 2 beats at 124 BPM) plays at `bpm`,
// and Animator IK puts the hands on the booth: left hand on deck L (small jog / scratch moves), right hand moving
// between the mixer and deck R, a right-hand fist pump in beats 13-15 of every 16 (4 bars). Head looks at the plaza.
// Targets are found by name on the booth ("deck L", "mixer", "deck R") or assigned in the Inspector.
// Needs the Animator layer's IK Pass on (DJ.controller, built by Tools > DJ Set > Build DJ animation).
using UnityEngine;

[ExecuteAlways, RequireComponent(typeof(Animator))]
public class DJController : MonoBehaviour
{
    public float bpm = 124f;
    public Transform deckL, mixer, deckR;
    public Vector3 lookAt = new Vector3(0f, 1.2f, 16f);
    [Range(0, 1)] public float handWeight = 1f;
    [Tooltip("hand height above the top of the gear (palm thickness)")] public float handLift = 0.05f;
    [Tooltip("seconds, for previews; < 0 = use Time.time")] public float timeOverride = -1f;
    Animator anim;

    void OnEnable()
    {
        anim = GetComponent<Animator>();
        var booth = GameObject.Find("DJ booth");
        if (booth)
        {
            if (!deckL) deckL = booth.transform.Find("deck L");
            if (!mixer) mixer = booth.transform.Find("mixer");
            if (!deckR) deckR = booth.transform.Find("deck R");
        }
    }

    void Update()
    {
        if (!anim || !Application.isPlaying) return;
        anim.speed = (MusicClock.Running ? MusicClock.Bpm : bpm) / 124f;
        if (MusicClock.Running) Resync(anim, MusicClock.Beat, 2);            // stay on the beat of the music you hear
    }

    /// <summary>Snap a looping single-state animator back onto the music when it drifts more than ~1/30 of the loop.</summary>
    public static void Resync(Animator a, float beat, int beatsInClip)
    {
        float want = (beat % beatsInClip) / beatsInClip, have = a.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f;
        float d = Mathf.Abs(want - have); if (Mathf.Min(d, 1f - d) > 0.033f) a.Play(0, 0, want);
    }

    static Vector3 Top(Transform t, float lift) => t.position + Vector3.up * (t.lossyScale.y * 0.5f + lift);

    public void OnAnimatorIK(int layer)
    {
        if (!anim || !deckL || !mixer || !deckR) return;
        float beat = timeOverride >= 0 ? timeOverride * bpm / 60f : MusicClock.Running ? MusicClock.Beat : Time.time * bpm / 60f;
        float b16 = beat % 16f, ph = beat % 1f;
        // left hand: on deck L, a small forward-back jog every beat, a quicker scratch in beats 6-8
        var l = Top(deckL, handLift) + new Vector3(0.03f, 0f, -0.10f);              // wrist sits behind the fingers on the platter
        float jog = b16 > 6f && b16 < 8f ? Mathf.Sin(beat * Mathf.PI * 4f) * 0.05f : Mathf.Sin(ph * Mathf.PI * 2f) * 0.015f;
        l += new Vector3(jog * 0.5f, 0f, jog);
        // right hand: mixer (bars 1-2) -> deck R (bar 3) -> fist pump (beats 13-15) -> back to the mixer
        var rMix = Top(mixer, handLift) + new Vector3(0.05f, 0f, -0.11f) + new Vector3(Mathf.Sin(beat * 0.9f) * 0.05f, 0f, 0f);
        var rDeck = Top(deckR, handLift) + new Vector3(-0.03f, 0f, -0.10f);
        var shoulder = anim.GetBoneTransform(HumanBodyBones.RightUpperArm).position;
        var rPump = shoulder + transform.TransformDirection(new Vector3(0.12f, 0.55f + 0.06f * Mathf.Sin(ph * Mathf.PI * 2f), 0.18f));
        Vector3 r;
        if (b16 < 8f) r = rMix;
        else if (b16 < 12f) r = Vector3.Lerp(rMix, rDeck, Mathf.SmoothStep(0, 1, (b16 - 8f) / 0.8f));
        else if (b16 < 15.2f) r = Vector3.Lerp(rDeck, rPump, Mathf.SmoothStep(0, 1, (b16 - 12f) / 0.7f));
        else r = Vector3.Lerp(rPump, rMix, Mathf.SmoothStep(0, 1, (b16 - 15.2f) / 0.8f));
        anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, handWeight); anim.SetIKPosition(AvatarIKGoal.LeftHand, l);
        anim.SetIKPositionWeight(AvatarIKGoal.RightHand, handWeight); anim.SetIKPosition(AvatarIKGoal.RightHand, r);
        // elbows out and slightly back, like leaning on a booth
        anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, handWeight);
        anim.SetIKHintPosition(AvatarIKHint.LeftElbow, transform.TransformPoint(new Vector3(-0.42f, 0.95f, -0.05f)));
        anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, handWeight);
        anim.SetIKHintPosition(AvatarIKHint.RightElbow, transform.TransformPoint(new Vector3(0.42f, 0.95f, -0.05f)));
        // look mostly down at the gear, glancing up at the plaza on the downbeat of each bar
        float glance = Mathf.SmoothStep(0, 1, 1f - Mathf.Clamp01(Mathf.Abs((beat % 4f) - 0.5f) / 0.8f));
        var gear = Top(mixer, 0f);
        anim.SetLookAtWeight(1f, 0.25f, 0.8f, 0f, 0.6f);
        anim.SetLookAtPosition(Vector3.Lerp(gear, lookAt, 0.35f + 0.65f * glance));
    }
}
