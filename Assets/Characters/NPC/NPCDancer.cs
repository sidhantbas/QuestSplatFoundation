// One party NPC: plays its clip state in time with the DJ (bpm; clips are authored at 124 BPM and start on a beat),
// starting `startBeat` beats in so the crowd is not in lock-step, looks at the DJ now and then, and (sitting NPCs)
// lowers itself once so the hips rest on `seatY`. Built by Tools > DJ Set > Build NPCs (NPCBuilder.cs).
using UnityEngine;

[RequireComponent(typeof(Animator))]
public class NPCDancer : MonoBehaviour
{
    public string state = "Bounce";
    public int beatsInClip = 2;
    public float startBeat = 0f;
    public float bpm = 124f;
    public Transform lookTarget;               // usually the DJ's head
    [Range(0, 1)] public float lookWeight = 0.6f;
    [Tooltip("sitting: world height of the seat (the step tread); <= -99 = standing")] public float seatY = -100f;
    public float hipsAboveSeat = 0.10f;
    [Tooltip("standing: keep the lowest foot on the floor (the ground height where it was placed)")] public bool plantFeet = true;
    [Tooltip("foot bone above the sole, DJ_rigged at scale 1 (measured)")] public float ankleHeight = 0.098f;
    Animator anim; Transform hips, lFoot, rFoot; float groundY = float.NaN;

    void OnEnable()
    {
        anim = GetComponent<Animator>();
        if (float.IsNaN(groundY)) groundY = transform.position.y;   // placed with the soles on the floor
        anim.Play(state, 0, (startBeat % beatsInClip) / beatsInClip);
        if (!lookTarget) { var dj = GameObject.Find("DJ rigged"); if (dj) lookTarget = dj.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head); }
    }

    void Update()
    {
        if (!anim) return;
        anim.speed = (MusicClock.Running ? MusicClock.Bpm : bpm) / 124f;
        if (MusicClock.Running) DJController.Resync(anim, MusicClock.Beat + startBeat, beatsInClip);
    }

    void LateUpdate()
    {
        // Sitting: keep the hips on the seat every frame. A one-off drop at frame 3 went wrong on the Quest: the
        // player starts 200 m away, the animator is culled (CullUpdateTransforms), the hips were still in the standing
        // bind pose, and the body sank ~0.5 m into the steps. Re-measuring each frame corrects it as soon as the sit
        // pose is evaluated (same frame it first becomes visible).
        if (seatY > -99f)
        {
            if (!hips) hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            float dy = seatY + hipsAboveSeat - hips.position.y;
            if (Mathf.Abs(dy) > 0.002f) transform.position += Vector3.up * dy;
        }
        else if (plantFeet)
        {
            // Standing: the clips bend the knees on the beat but barely lower the body, so the feet lifted off the
            // floor and the dancers looked like they were floating. Keep the lowest foot on the ground they were placed on.
            if (!lFoot) { lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot); rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot); }
            if (!lFoot || !rFoot) return;
            float low = Mathf.Min(lFoot.position.y, rFoot.position.y);
            float dy = groundY + ankleHeight * transform.lossyScale.y - low;
            if (Mathf.Abs(dy) > 0.002f && Mathf.Abs(dy) < 0.6f) transform.position += Vector3.up * dy;   // guard: never jump far (e.g. bind pose while culled)
        }
    }

    void OnAnimatorIK(int layer)
    {
        if (!anim || !lookTarget) return;
        float beat = MusicClock.Beat + startBeat;
        float w = lookWeight * (0.6f + 0.4f * Mathf.Sin(beat * 0.37f));     // drifts: not staring all the time
        anim.SetLookAtWeight(w, 0.15f, 0.7f, 0f, 0.5f);
        anim.SetLookAtPosition(lookTarget.position);
    }
}
