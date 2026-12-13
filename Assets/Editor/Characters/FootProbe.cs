// Play-mode probe for the guide's feet: ankle angle, foot pitch / roll / toe-out, sole height above the floor,
// and close-up screenshots. CLI: unity command script eval 'return FootProbe.Measure("label");'
using System.Text;
using UnityEngine;

public static class FootProbe
{
    public static string Measure(string label, string shotDir = null)
    {
        var f = Object.FindFirstObjectByType<FootIK>(); if (!f) return "no FootIK";
        var a = f.GetComponent<Animator>(); var t = f.transform; var sb = new StringBuilder();
        sb.Append($"[{label}] footIK={(f.enabled ? "on" : "off")} speed={a.GetFloat("Speed"):F2} {f.debug}\n");
        foreach (var side in new[] { "L", "R" })
        {
            bool L = side == "L";
            var knee = a.GetBoneTransform(L ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            var foot = a.GetBoneTransform(L ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            var toes = a.GetBoneTransform(L ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            Vector3 shin = (foot.position - knee.position).normalized;
            Vector3 fwd = toes ? (toes.position - foot.position) : foot.forward;
            float len = fwd.magnitude; fwd.Normalize();
            float ankle = Vector3.Angle(-shin, fwd);                                   // ~90-110 standing
            float pitch = Mathf.Asin(Mathf.Clamp(fwd.y, -1, 1)) * Mathf.Rad2Deg;       // toes up +
            Vector3 fh = Vector3.ProjectOnPlane(fwd, Vector3.up).normalized;
            float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(t.forward, Vector3.up), fh, Vector3.up);
            // roll: the foot's side axis vs horizontal
            Vector3 side_ = Vector3.Cross(Vector3.up, fh).normalized; Vector3 footUp = Vector3.Cross(fwd, side_);
            Vector3 boneSide = toes ? Vector3.Cross(fwd, foot.rotation * Vector3.up).normalized : foot.right;
            float roll = Vector3.SignedAngle(side_, Vector3.ProjectOnPlane(boneSide, fwd), fwd);
            float floorY = float.NaN;
            if (Physics.Raycast(foot.position + Vector3.up * 0.5f, Vector3.down, out var h, 1.5f, 1 << 21)) floorY = h.point.y;
            float toeH = toes && Physics.Raycast(toes.position + Vector3.up * 0.5f, Vector3.down, out var h2, 1.5f, 1 << 21) ? toes.position.y - h2.point.y : float.NaN;
            sb.Append($"  {side}: ankle {ankle:F0}°  pitch {pitch:F0}°  toe-out {(L ? -yaw : yaw):F0}°  roll {roll:F0}°  ankle above floor {foot.position.y - floorY:F3}  toes above floor {toeH:F3}  foot len {len:F2}\n");
        }
        if (shotDir != null)
        {
            var go = new GameObject("probe cam") { hideFlags = HideFlags.HideAndDontSave }; var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f; cam.fieldOfView = 35;
            var rt = new RenderTexture(1000, 700, 24); cam.targetTexture = rt; var tex = new Texture2D(1000, 700, TextureFormat.RGB24, false);
            Vector3 c = t.position + Vector3.up * 0.15f;
            var views = new (string n, Vector3 off)[] { ("front", t.forward * 1.3f + Vector3.up * 0.35f), ("side", t.right * 1.3f + Vector3.up * 0.25f), ("back3q", (-t.forward + t.right) * 0.95f + Vector3.up * 0.5f) };
            foreach (var v in views)
            {
                go.transform.position = c + v.off; go.transform.LookAt(c); cam.Render(); RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1000, 700), 0, 0); RenderTexture.active = null;
                System.IO.File.WriteAllBytes($"{shotDir}/feet_{label}_{v.n}.png", tex.EncodeToPNG());
            }
            cam.targetTexture = null; Object.DestroyImmediate(go); Object.DestroyImmediate(rt);
        }
        return sb.ToString();
    }

    /// sole contact from the skinned mesh: lowest shoe vertex, heel and toe heights above the floor under them
    public static string Soles()
    {
        var f = Object.FindFirstObjectByType<FootIK>(); var a = f.GetComponent<Animator>(); var sb = new StringBuilder();
        var mask = f.groundMask;
        foreach (var smr in f.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var m = new Mesh(); smr.BakeMesh(m, true); var M = smr.transform.localToWorldMatrix; var vs = m.vertices;
            foreach (var L in new[] { true, false })
            {
                var foot = a.GetBoneTransform(L ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot).position;
                var toes = a.GetBoneTransform(L ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                Vector3 fwd = Vector3.ProjectOnPlane(toes ? toes.position - foot : f.transform.forward, Vector3.up).normalized;
                float minY = 1e9f, heelY = 1e9f, toeY = 1e9f, minA = 1e9f, maxA = -1e9f; int n = 0;
                foreach (var v0 in vs)
                {
                    var v = M.MultiplyPoint3x4(v0); var d = v - foot; if (d.y > 0.02f) continue;
                    float along = Vector3.Dot(d, fwd); float across = Vector3.Dot(d, Vector3.Cross(Vector3.up, fwd));
                    if (Mathf.Abs(across) > 0.09f || along < -0.15f || along > 0.30f) continue;
                    n++; minY = Mathf.Min(minY, v.y); minA = Mathf.Min(minA, along); maxA = Mathf.Max(maxA, along);
                }
                foreach (var v0 in vs)
                {
                    var v = M.MultiplyPoint3x4(v0); var d = v - foot; if (d.y > 0.02f) continue;
                    float along = Vector3.Dot(d, fwd); float across = Vector3.Dot(d, Vector3.Cross(Vector3.up, fwd));
                    if (Mathf.Abs(across) > 0.09f || along < -0.15f || along > 0.30f) continue;
                    if (along < minA + 0.04f) heelY = Mathf.Min(heelY, v.y);
                    if (along > maxA - 0.05f) toeY = Mathf.Min(toeY, v.y);
                }
                float floorY = float.NaN;
                foreach (var h in Physics.RaycastAll(foot + Vector3.up * 0.6f, Vector3.down, 1.5f, mask, QueryTriggerInteraction.Ignore))
                    if (h.transform.root != f.transform.root && (float.IsNaN(floorY) || h.point.y > floorY)) floorY = h.point.y;
                sb.Append($"{(L ? "L" : "R")}: verts {n}  ankle above sole {foot.y - minY:F3}  heel {heelY - floorY:+0.000;-0.000}  toe {toeY - floorY:+0.000;-0.000}  above floor  (foot length {maxA - minA:F2}, heel {-minA:F2} behind ankle)\n");
            }
            Object.DestroyImmediate(m);
        }
        sb.Append($"pivot y {f.transform.position.y:F3}  feetBottomHeight {a.leftFeetBottomHeight:F3} x humanScale {a.humanScale:F3}\n");
        return sb.ToString();
    }

    /// park the guide standing still at (x, z) facing yaw, on the walk surface (companion + desktop control paused)
    public static string Hold(float x, float z, float yaw)
    {
        var g = Object.FindFirstObjectByType<GuideCompanion>(FindObjectsInactive.Include);
        if (g.TryGetComponent(out GuideControl ctl)) ctl.enabled = false;   // (disabling it hands control back to the companion)
        g.enabled = false;
        var a = g.GetComponent<Animator>(); a.SetFloat("Speed", 0f);
        var cc = g.GetComponent<CharacterController>(); cc.enabled = false;
        float y = g.transform.position.y;
        if (Physics.Raycast(new Vector3(x, 12f, z), Vector3.down, out var h, 30f, (1 << 22) | 1, QueryTriggerInteraction.Ignore)) y = h.point.y;
        g.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0, yaw, 0));
        cc.enabled = true; Physics.SyncTransforms();
        return $"guide held at {g.transform.position:F2} yaw {yaw} (standing on {(h.collider ? h.collider.name : "?")})";
    }

    public static string Turn(float deg)
    {
        var g = Object.FindFirstObjectByType<GuideCompanion>(FindObjectsInactive.Include);
        g.transform.Rotate(0, deg, 0, Space.World);
        var f = g.GetComponent<FootIK>(); return $"yaw {g.transform.eulerAngles.y:F0}  {f.debug}";
    }

    public static string SetFootIK(bool on) { var f = Object.FindFirstObjectByType<FootIK>(); f.enabled = on; return "footIK " + on; }
}
