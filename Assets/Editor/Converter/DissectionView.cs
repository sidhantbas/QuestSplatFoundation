// Dissection view: the temple cut into ~400 small parts, each outlined by a thin coloured frame and labelled with
// what the observation found (structure/dissection/dissection.json, written by scripts/dissect_temple.py).
//   green  = clean      the splat already matches the photos here
//   yellow = light      one problem (a bit blobby / streaky / hazy / a hole / softer than the photo)
//   orange = heavy      two or more problems: clean it or replace it with a kit mesh
//   red    = rebuild    the splat is missing here, or the photos barely saw it (shape must be inferred)
//   blue   = built      a clean mesh already replaces it (columns, roof decks, attic)
// Label cards appear within 9 m. Shift+Option+D toggles; "Only problems" hides green and blue frames.
// Tagged EditorOnly: never in a build.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DissectionView
{
    const string RootName = "Dissection view (editor only)";
    const string MatDir = "Assets/Converter/Evidence";

    [System.Serializable] class Obs { public int splats; public float photo_support; public int photos; public float coverage; public float detail_cm; }
    [System.Serializable] class Photo { public string camera; public float psnr; public float sharpness; }
    [System.Serializable] class Elem { public string id; public string group; public string kind; public float[] box; public string grade; public string status; public string[] issues; public string action; public Obs obs; public Photo photo; }
    [System.Serializable] class Doc { public float[] rotation_unity_xyzw; public Elem[] elements; }

    static string JsonPath => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "SplatData/temple/structure/dissection/dissection.json");

    static readonly Dictionary<string, Color> GradeColor = new Dictionary<string, Color> {
        { "clean", new Color(0.30f, 0.85f, 0.42f) }, { "light", new Color(1f, 0.84f, 0.22f) }, { "heavy", new Color(1f, 0.47f, 0.15f) },
        { "rebuild", new Color(0.95f, 0.18f, 0.30f) }, { "built", new Color(0.30f, 0.60f, 1f) } };
    static readonly Dictionary<string, string> GradeWord = new Dictionary<string, string> {
        { "clean", "CLEAN" }, { "light", "LIGHT CLEANUP" }, { "heavy", "HEAVY CLEANUP" }, { "rebuild", "REBUILD" }, { "built", "BUILT (mesh)" } };

    static Material Mat(string name, Color c)
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Converter", "Evidence");
        string p = $"{MatDir}/dissect_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, p); }
        m.SetColor("_BaseColor", c); EditorUtility.SetDirty(m); return m;
    }

    // one mesh per grade: every part's 12 edges as thin square bars (visible at any angle, depth-tested)
    static Mesh FrameMesh(List<(Vector3[] c, float t)> boxes)
    {
        var v = new List<Vector3>(); var tri = new List<int>();
        int[,] edges = { { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 }, { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 }, { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 } };
        foreach (var (c, t) in boxes)
            for (int e = 0; e < 12; e++)
            {
                Vector3 a = c[edges[e, 0]], b = c[edges[e, 1]], d = (b - a).normalized;
                var u = Vector3.Cross(d, Mathf.Abs(Vector3.Dot(d, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up).normalized * t;
                var w = Vector3.Cross(d, u).normalized * t;
                int o = v.Count;
                foreach (var p in new[] { a, b })
                { v.Add(p + u + w); v.Add(p - u + w); v.Add(p - u - w); v.Add(p + u - w); }
                for (int k = 0; k < 4; k++) { int k2 = (k + 1) % 4; tri.AddRange(new[] { o + k, o + 4 + k, o + 4 + k2, o + k, o + 4 + k2, o + k2 }); }
            }
        var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, name = "part frames" };
        m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static Mesh RoundedRect(float w, float h, float r, int seg = 6)
    {
        var pts = new List<Vector3>();
        var corners = new[] { new Vector2(w / 2 - r, h / 2 - r), new Vector2(-w / 2 + r, h / 2 - r), new Vector2(-w / 2 + r, -h / 2 + r), new Vector2(w / 2 - r, -h / 2 + r) };
        for (int c = 0; c < 4; c++)
            for (int i = 0; i <= seg; i++) { float a = (c * 90f + 90f * i / seg) * Mathf.Deg2Rad; pts.Add(new Vector3(corners[c].x + r * Mathf.Cos(a), corners[c].y + r * Mathf.Sin(a), 0)); }
        var v = new List<Vector3> { Vector3.zero }; v.AddRange(pts);
        var t = new List<int>();
        for (int i = 1; i <= pts.Count; i++) { int j = i % pts.Count + 1; t.Add(0); t.Add(j); t.Add(i); }
        var m = new Mesh { name = "rounded rect" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); return m;
    }

    static GameObject MeshObj(string name, Transform parent, Mesh mesh, Material mat)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        return go;
    }

    static GameObject Find()
    {
        var g = GameObject.Find(RootName); if (g) return g;
        foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>()) if (go.name == RootName && go.scene.IsValid()) return go;
        return null;
    }

    static string Pretty(string id) { var s = id.Replace("_", " "); return char.ToUpper(s[0]) + s.Substring(1); }

    public static string Build(bool onlyProblems)
    {
        var doc = JsonUtility.FromJson<Doc>(File.ReadAllText(JsonPath));
        var old = Find(); if (old) Object.DestroyImmediate(old);
        var root = new GameObject(RootName) { tag = "EditorOnly" };
        var q = doc.rotation_unity_xyzw; var rot = new Quaternion(q[0], q[1], q[2], q[3]);
        var byGrade = new Dictionary<string, List<(Vector3[], float)>>();
        var font = TMPro.TMP_Settings.defaultFontAsset;
        var textMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/evidence_text.mat");
        if (!textMat) { textMat = new Material(font.material) { renderQueue = 2460 }; AssetDatabase.CreateAsset(textMat, $"{MatDir}/evidence_text.mat"); }
        var bg = Mat("card", new Color(0.075f, 0.082f, 0.10f));
        var gradeMat = new Dictionary<string, Material>(); foreach (var kv in GradeColor) gradeMat[kv.Key] = Mat(kv.Key, kv.Value);
        var cards = new GameObject("labels"); cards.transform.SetParent(root.transform, false);
        var counts = new Dictionary<string, int>();
        foreach (var e in doc.elements)
        {
            counts[e.grade] = counts.TryGetValue(e.grade, out var n) ? n + 1 : 1;
            if (onlyProblems && (e.grade == "clean" || e.grade == "built")) continue;
            float g = 0.03f;   // pull frames in a little so neighbours' edges don't overlap
            var b = e.box; var c = new Vector3[8]; int i = 0;
            foreach (var x in new[] { b[0] + g, b[1] - g }) foreach (var y in new[] { b[2] + g, b[3] - g }) foreach (var z in new[] { b[4] + g, b[5] - g })
                        c[i++] = rot * new Vector3(x, y, z);
            if (!byGrade.ContainsKey(e.grade)) byGrade[e.grade] = new List<(Vector3[], float)>();
            byGrade[e.grade].Add((c, e.kind.StartsWith("open air") ? 0.008f : 0.014f));

            // label card at the part's centre
            var col = GradeColor.TryGetValue(e.grade, out var cc) ? cc : Color.white;
            var lines = new List<string> {
                $"<b>{Pretty(e.id)}</b>",
                $"<color=#{ColorUtility.ToHtmlStringRGB(col)}><b>{(GradeWord.TryGetValue(e.grade, out var gw) ? gw : e.grade)}</b></color>   <color=#9aa3ad>{e.status} · {e.obs.photos} photos · support {e.obs.photo_support:0.00}</color>" };
            int shown = 0;
            if (e.issues != null) foreach (var s in e.issues) { if (shown++ == 3) break; lines.Add("<color=#c9ced6>• " + s.Replace("weak evidence: ", "weak evidence: ") + "</color>"); }
            if (!string.IsNullOrEmpty(e.action)) lines.Add($"<size=85%><color=#9aa3ad>→ {e.action}</color></size>");
            string body = string.Join("\n", lines);
            var holder = new GameObject(e.id); holder.transform.SetParent(cards.transform, false);
            var ctr = rot * new Vector3((b[0] + b[1]) / 2, (b[2] + b[3]) / 2, (b[4] + b[5]) / 2);
            holder.transform.position = ctr;
            var cardGo = new GameObject("card"); cardGo.transform.SetParent(holder.transform, false);
            var textGo = new GameObject("text"); textGo.transform.SetParent(cardGo.transform, false);
            var tmp = textGo.AddComponent<TMPro.TextMeshPro>();
            tmp.font = font; tmp.fontSharedMaterial = textMat; tmp.richText = true; tmp.text = body;
            tmp.fontSize = 0.62f; tmp.lineSpacing = 6; tmp.alignment = TMPro.TextAlignmentOptions.TopLeft; tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            var pref = tmp.GetPreferredValues(body);
            float pad = 0.05f, accent = 0.022f, gap = 0.03f, w = pref.x + 2 * pad + accent + gap, h = pref.y + 2 * pad;
            tmp.rectTransform.pivot = new Vector2(0, 1); tmp.rectTransform.sizeDelta = new Vector2(pref.x + 0.02f, pref.y);
            tmp.rectTransform.localPosition = new Vector3(-w / 2 + pad + accent + gap, h / 2 - pad, -0.003f);
            textGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MeshObj("body", cardGo.transform, RoundedRect(w, h, 0.035f), bg);
            MeshObj("accent", cardGo.transform, RoundedRect(accent, h - 2 * pad, accent / 2), gradeMat.TryGetValue(e.grade, out var gm) ? gm : bg).transform.localPosition = new Vector3(-w / 2 + pad + accent / 2, 0, -0.0015f);
            var ec = holder.AddComponent<EvidenceCard>(); ec.card = cardGo.transform; ec.dot = null;
            float halfSpan = Mathf.Max(b[1] - b[0], b[5] - b[4]) / 2;
            ec.height = 0f; ec.offset = Mathf.Min(halfSpan, 1.2f) + 0.15f; ec.showCard = 9f; ec.closeHide = 1.5f;
        }
        foreach (var kv in byGrade)
            MeshObj($"frames: {kv.Key} ({kv.Value.Count})", root.transform, FrameMesh(kv.Value), gradeMat[kv.Key]);
        if (!EditorApplication.isPlaying) EditorSceneManager.MarkSceneDirty(root.scene);
        SessionState.SetBool("DissectionView.onlyProblems", onlyProblems);
        string Cnt(string k) => counts.TryGetValue(k, out var v) ? v.ToString() : "0";
        return $"dissection: {doc.elements.Length} parts - clean {Cnt("clean")} (green), light {Cnt("light")} (yellow), heavy {Cnt("heavy")} (orange), rebuild {Cnt("rebuild")} (red), built {Cnt("built")} (blue)"
               + (onlyProblems ? " - showing problems only" : "");
    }

    static void Note(string msg) { Debug.Log(msg); SceneView.lastActiveSceneView?.ShowNotification(new GUIContent(msg), 2.0); }

    [MenuItem("Tools/Structure/Dissection/Toggle dissection view #&d")]
    static void Toggle()
    {
        var root = Find();
        if (!root) { Note(Build(SessionState.GetBool("DissectionView.onlyProblems", false))); return; }
        root.SetActive(!root.activeSelf); Note("dissection view " + (root.activeSelf ? "on" : "off"));
    }

    [MenuItem("Tools/Structure/Dissection/Show all parts")]
    static void ShowAll() => Note(Build(false));

    [MenuItem("Tools/Structure/Dissection/Show only problems (yellow, orange, red)")]
    static void OnlyProblems() => Note(Build(true));
}
