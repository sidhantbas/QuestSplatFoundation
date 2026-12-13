// WalkSlipTest (dev tool, Play mode only): walks the XR rig straight ahead at `speed` for `seconds` and measures how
// much the player's planted foot slides along the ground ("foot skating"). Added at runtime by a script; never in a scene.
//   result: slip = mean horizontal speed of the lower foot (m/s) while the body moves at `speed`. 0 = feet planted.
//           jitter = mean frame-to-frame change of the Animator "Speed" parameter (gait switching).
using UnityEngine;

public class WalkSlipTest : MonoBehaviour
{
    public float speed = 1.4f, seconds = 6f, warmup = 1.5f;
    public static string Result = "";
    Transform m_Rig, m_LFoot, m_RFoot; Animator m_Body;
    Vector3 m_PrevL, m_PrevR, m_Start, m_HeadPrev; float m_HeadPath; float m_T, m_Slip, m_PrevParam, m_Jit; int m_N, m_J;

    void Start()
    {
        var pa = FindAnyObjectByType<PlayerAvatar>();
        m_Rig = pa.xrOrigin; m_Body = pa.body;
        m_LFoot = m_Body.GetBoneTransform(HumanBodyBones.LeftFoot); m_RFoot = m_Body.GetBoneTransform(HumanBodyBones.RightFoot);
        Result = "running";
    }

    void Update()
    {
        var fwd = m_Rig.forward; fwd.y = 0f; fwd.Normalize();
        m_Rig.position += fwd * speed * Time.deltaTime;
    }

    void LateUpdate()      // after the Animator and foot IK
    {
        m_T += Time.deltaTime;
        Vector3 l = m_LFoot.position, r = m_RFoot.position;
        var hp = FindAnyObjectByType<PlayerAvatar>().head.transform.position;
        if (m_T > warmup)
        {
            if (m_N == 0) m_Start = m_Rig.position; else { var d = hp - m_HeadPrev; d.y = 0f; m_HeadPath += d.magnitude; }
            var planted = l.y < r.y ? l - m_PrevL : r - m_PrevR; planted.y = 0f;     // the lower foot carries the weight
            m_Slip += planted.magnitude / Mathf.Max(Time.deltaTime, 1e-4f); m_N++;
            float p = m_Body.GetFloat("Speed"); m_Jit += Mathf.Abs(p - m_PrevParam); m_J++; m_PrevParam = p;
        }
        else m_PrevParam = m_Body.GetFloat("Speed");
        m_PrevL = l; m_PrevR = r; m_HeadPrev = hp;
        if (m_T > warmup + seconds)
        {
            Result = $"speed={speed:0.0} slip={m_Slip / m_N:0.00} m/s ({100f * m_Slip / m_N / speed:0}% of body speed) jitter={m_Jit / m_J:0.0000} param={m_Body.GetFloat("Speed"):0.00} rate={m_Body.GetFloat("WalkRate"):0.00} frames={m_N} rigNet={Vector3.Distance(m_Rig.position, m_Start) / seconds:0.00} headPath={m_HeadPath / seconds:0.00}";
            Debug.Log("[WalkSlip] " + Result); Destroy(this);
        }
    }
}
