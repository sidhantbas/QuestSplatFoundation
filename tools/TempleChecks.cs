// Editor checks for the Temple scene (Phase 2, C6/C7): renders test cameras to PNG and reports splat GPU memory.
//   unity command script run --file tools/TempleChecks.cs --entry TempleChecks.Run --args '["docs/screenshots/phase2"]'
using System.IO;
using System.Reflection;
using GaussianSplatting.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class TempleChecks
{
    static Texture2D Render(Camera cam, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
        else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = prev; rt.Release(); Object.DestroyImmediate(rt);
        return tex;
    }

    static Camera MakeCam(string name, Vector3 pos, Vector3 euler, float fov)
    {
        var go = new GameObject(name);
        var c = go.AddComponent<Camera>();
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
        c.fieldOfView = fov; c.nearClipPlane = 0.05f; c.farClipPlane = 500f; c.clearFlags = CameraClearFlags.Skybox;
        return c;
    }

    static long BufBytes(object r, string field)
    {
        var f = typeof(GaussianSplatRenderer).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
        var b = f?.GetValue(r) as GraphicsBuffer;
        return b == null ? 0 : (long)b.count * b.stride;
    }

    public static string Run(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var r = Object.FindFirstObjectByType<GaussianSplatRenderer>();
        var plane = GameObject.Find("PlazaMeshPlane (ProBuilder)");
        var log = new System.Text.StringBuilder();
        log.AppendLine($"splats={r.splatCount} loading={r.isLoading} err={r.loadError}");
        long gpu = BufBytes(r, "m_GpuPosData") + BufBytes(r, "m_GpuOtherData") + BufBytes(r, "m_GpuSHData") + BufBytes(r, "m_GpuColorData");
        log.AppendLine($"splat data GPU buffers: {gpu / 1048576.0:F1} MiB (pos {BufBytes(r, "m_GpuPosData") / 1048576.0:F1}, other {BufBytes(r, "m_GpuOtherData") / 1048576.0:F1}, SH {BufBytes(r, "m_GpuSHData") / 1048576.0:F1}, color {BufBytes(r, "m_GpuColorData") / 1048576.0:F1})");
        log.AppendLine($"graphics driver allocated (whole Editor): {UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576.0:F0} MiB");

        // 1. mesh-splat test from the XR origin at eye height, looking down at the terrace and the steps
        var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>().transform.position;
        var c1 = MakeCam("Check_mesh", origin + new Vector3(0, 1.6f, 0), new Vector3(28, 180, 0), 90);
        var a1 = Render(c1, 1600, 900); var a2 = Render(c1, 1600, 900);
        File.WriteAllBytes(Path.Combine(outDir, "mesh_test_with_plane.png"), a1.EncodeToPNG());
        plane.SetActive(false);
        var b1 = Render(c1, 1600, 900);
        File.WriteAllBytes(Path.Combine(outDir, "mesh_test_without_plane.png"), b1.EncodeToPNG());
        plane.SetActive(true);
        int maxDiff = 0, changed = 0; var p1 = a1.GetPixels32(); var p2 = a2.GetPixels32();
        for (int i = 0; i < p1.Length; i++) { int d = Mathf.Max(Mathf.Abs(p1[i].r - p2[i].r), Mathf.Abs(p1[i].g - p2[i].g), Mathf.Abs(p1[i].b - p2[i].b)); if (d > maxDiff) maxDiff = d; if (d > 2) changed++; }
        int filled = 0; var pb = b1.GetPixels32();
        for (int i = 0; i < p1.Length; i++) { int d = Mathf.Abs(p1[i].r - pb[i].r) + Mathf.Abs(p1[i].g - pb[i].g) + Mathf.Abs(p1[i].b - pb[i].b); if (d > 30) filled++; }
        log.AppendLine($"mesh test: two consecutive renders max pixel difference {maxDiff} ({changed} px > 2); pixels changed by the plane {100.0 * filled / p1.Length:F1}%");

        // 2. stage door at eye height: standing on the stage floor 4 m in front of the door, looking level
        var door = new Vector3(-0.58f, 1.75f, 0.2f);
        var c2 = MakeCam("Check_door", door + new Vector3(0, 1.6f, 4.0f), new Vector3(0, 180, 0), 60);
        var d1 = Render(c2, 1200, 900);
        var px = d1.GetPixels32(); int midRow = 450;
        for (int x = 0; x < 1200; x += 2) px[midRow * 1200 + x] = new Color32(255, 0, 0, 255);   // eye-height horizon (level view)
        d1.SetPixels32(px); d1.Apply();
        File.WriteAllBytes(Path.Combine(outDir, "door_eye_height.png"), d1.EncodeToPNG());

        // 3. arch from the XR origin at eye height, level
        var c3 = MakeCam("Check_origin", origin + new Vector3(0, 1.6f, 0), new Vector3(0, 180, 0), 90);
        File.WriteAllBytes(Path.Combine(outDir, "xr_origin_eye_level.png"), Render(c3, 1600, 900).EncodeToPNG());

        foreach (var c in new[] { c1, c2, c3 }) Object.DestroyImmediate(c.gameObject);
        return log.ToString();
    }
}
