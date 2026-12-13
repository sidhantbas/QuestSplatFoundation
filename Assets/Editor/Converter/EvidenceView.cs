// Evidence view (branch converter-column-test): every temple column marked by what we know about it:
//   a slim ring on the floor in the status colour + a card (Assets/Evidence/EvidenceCard.cs) that faces you and grows in from ~15 m.
//   blue  = observed  (the training photos saw its shaft well)
//   amber = inferred  (weak photo evidence: shape would come from the repeat rule)
//   green = verified  (rebuilt piece matches held-out photos; none yet)
//   white label line "BUILT" = a structured piece exists (column_01 core), with what it was checked against
// Data: ~/SplatData/temple/structure/structure.json, written by scripts/evidence_columns.py.
// Shift+Alt+E (Mac: Shift+Option+E) or Tools > Evidence > Toggle evidence view. Tagged EditorOnly: never in a build.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class EvidenceView
{
    const string RootName = "Evidence view (editor only)";
    const string MatDir = "Assets/Converter/Evidence";

    [System.Serializable] class Obs { public int shaft_splats; public float photos_median; public float photo_support_median; }
    [System.Serializable] class Inf { public string rule; public string source; public string reason; }
    [System.Serializable] class Built { public string kind; public string checked_against; public string note; }
    [System.Serializable] class Elem { public string id; public string status; public float[] position_unity; public Obs observed; public Inf inferred; public Built built; public string found_by; }
    [System.Serializable] class Doc { public Elem[] elements; }

    static string JsonPath => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "SplatData/temple/structure/structure.json");

    static Material Mat(string name, Color c)
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Converter", "Evidence");
        string p = $"{MatDir}/evidence_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, p); }
        m.SetColor("_BaseColor", c); EditorUtility.SetDirty(m); return m;
    }

    static readonly Color Blue = new Color(0.25f, 0.55f, 1f), Amber = new Color(1f, 0.68f, 0.1f), Green = new Color(0.2f, 0.9f, 0.35f);

    static readonly Color CardBg = new Color(0.075f, 0.082f, 0.10f);

    static Mesh RoundedRect(float w, float h, float r, int seg = 6)
    {
        var pts = new List<Vector3>();
        var corners = new[] { new Vector2(w / 2 - r, h / 2 - r), new Vector2(-w / 2 + r, h / 2 - r), new Vector2(-w / 2 + r, -h / 2 + r), new Vector2(w / 2 - r, -h / 2 + r) };
        for (int c = 0; c < 4; c++)
            for (int i = 0; i <= seg; i++) { float a = (c * 90f + 90f * i / seg) * Mathf.Deg2Rad; pts.Add(new Vector3(corners[c].x + r * Mathf.Cos(a), corners[c].y + r * Mathf.Sin(a), 0)); }
        var v = new List<Vector3> { Vector3.zero }; v.AddRange(pts);
        var t = new List<int>();
        for (int i = 1; i <= pts.Count; i++) { int j = i % pts.Count + 1; t.Add(0); t.Add(j); t.Add(i); }
        var m = new Mesh { name = "rounded rect" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static Mesh Annulus(float rIn, float rOut, int seg = 96)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= seg; i++) { float a = 2 * Mathf.PI * i / seg; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); v.Add(d * rIn); v.Add(d * rOut); }
        for (int i = 0; i < seg; i++) { int k = 2 * i; t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); }
        var m = new Mesh { name = "status ring" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static GameObject MeshObj(string name, Transform parent, Mesh mesh, Material mat)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        return go;
    }

    static Material TextMat(TMPro.TMP_FontAsset font)
    {
        string p = $"{MatDir}/evidence_text.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(font.material); AssetDatabase.CreateAsset(m, p); }
        m.renderQueue = 2460;   // opaque pass, after the card body, before the splats
        EditorUtility.SetDirty(m); return m;
    }

    static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    public static string Build()
    {
        var doc = JsonUtility.FromJson<Doc>(File.ReadAllText(JsonPath));
        var old = GameObject.Find(RootName);
        if (!old) foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>()) if (go.name == RootName && go.scene.IsValid()) { old = go; break; }
        if (old) Object.DestroyImmediate(old);
        var root = new GameObject(RootName) { tag = "EditorOnly" };
        var stat = new Dictionary<string, (Material mat, Color c)> {
            { "observed", (Mat("observed", Blue), Blue) }, { "inferred", (Mat("inferred", Amber), Amber) }, { "verified", (Mat("verified", Green), Green) } };
        var bgMat = Mat("card", CardBg);
        var font = TMPro.TMP_Settings.defaultFontAsset;
        var textMat = TextMat(font);
        var ring = Annulus(0.84f, 0.93f); var dotMesh = RoundedRect(0.34f, 0.34f, 0.17f, 10);
        int nObs = 0, nInf = 0, nVer = 0;
        foreach (var e in doc.elements)
        {
            var p = new Vector3(e.position_unity[0], e.position_unity[1], e.position_unity[2]);
            var (mat, colr) = stat.TryGetValue(e.status, out var sm) ? sm : stat["inferred"];
            if (e.status == "observed") nObs++; else if (e.status == "verified") nVer++; else nInf++;
            var g = new GameObject(e.id); g.transform.SetParent(root.transform, false); g.transform.position = p;
            MeshObj("status ring", g.transform, ring, mat).transform.localPosition = new Vector3(0, 0.05f, 0);

            string name = e.id.Replace(" (column_01)", "").Replace("_", " ");
            name = char.ToUpper(name[0]) + name.Substring(1);
            string title = $"<b>{name}</b>" + (e.id.Contains("column_01") ? "  <color=#9aa3ad>column_01</color>" : "");
            string status = $"<color={Hex(colr)}><b>{e.status.ToUpper()}</b></color>";
            string facts = $"<color=#c9ced6>{e.observed.photos_median:0} photos  ·  support {e.observed.photo_support_median:0.00}</color>";
            var extra = new List<string>();
            if (e.inferred != null && !string.IsNullOrEmpty(e.inferred.rule)) extra.Add($"Shape from the {e.inferred.rule} rule: weak photo evidence");
            if (!string.IsNullOrEmpty(e.found_by) && e.found_by.StartsWith("repeat")) extra.Add("Found via the repeat rule");
            if (e.built != null && !string.IsNullOrEmpty(e.built.kind)) extra.Add("Built: core inside the splat\nChecked against the splat, not yet the photos");
            string body = title + "\n" + status + "\n" + facts + (extra.Count > 0 ? "\n<size=82%><color=#9aa3ad>" + string.Join("\n", extra) + "</color></size>" : "");

            var cardGo = new GameObject("card"); cardGo.transform.SetParent(g.transform, false);
            var textGo = new GameObject("text"); textGo.transform.SetParent(cardGo.transform, false);
            var tmp = textGo.AddComponent<TMPro.TextMeshPro>();
            tmp.font = font; tmp.fontSharedMaterial = textMat; tmp.richText = true; tmp.text = body;
            tmp.fontSize = 1.15f; tmp.lineSpacing = 8; tmp.alignment = TMPro.TextAlignmentOptions.TopLeft;
            tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap; tmp.color = Color.white;
            var pref = tmp.GetPreferredValues(body);
            float pad = 0.09f, accent = 0.035f, gap = 0.05f;
            float w = Mathf.Max(pref.x, 1.0f) + 2 * pad + accent + gap, h = pref.y + 2 * pad;
            tmp.rectTransform.pivot = new Vector2(0, 1);
            tmp.rectTransform.sizeDelta = new Vector2(pref.x + 0.02f, pref.y);
            tmp.rectTransform.localPosition = new Vector3(-w / 2 + pad + accent + gap, h / 2 - pad, -0.004f);
            MeshObj("body", cardGo.transform, RoundedRect(w, h, 0.06f), bgMat);
            MeshObj("accent", cardGo.transform, RoundedRect(accent, h - 2 * pad, accent / 2), mat).transform.localPosition = new Vector3(-w / 2 + pad + accent / 2, 0, -0.002f);
            textGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var dotGo = new GameObject("dot"); dotGo.transform.SetParent(g.transform, false);
            MeshObj("dot rim", dotGo.transform, RoundedRect(0.42f, 0.42f, 0.21f, 10), bgMat);
            MeshObj("dot fill", dotGo.transform, dotMesh, mat).transform.localPosition = new Vector3(0, 0, -0.003f);
            var ec = g.AddComponent<EvidenceCard>(); ec.card = cardGo.transform; ec.dot = dotGo.transform;
            ec.height = e.id.Contains("_back_") ? 2.55f : 2.35f;
        }
        root.SetActive(true);
        if (!EditorApplication.isPlaying) EditorSceneManager.MarkSceneDirty(root.scene);
        return $"evidence view: {doc.elements.Length} columns - {nObs} observed (blue), {nInf} inferred (amber), {nVer} verified (green)";
    }

    [MenuItem("Tools/Evidence/Toggle evidence view #&e")]
    static void Toggle()
    {
        var root = GameObject.Find(RootName);
        if (!root) { foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>()) if (go.name == RootName && go.scene.IsValid()) { root = go; break; } }
        string msg;
        if (!root) msg = Build();
        else { root.SetActive(!root.activeSelf); msg = "evidence view " + (root.activeSelf ? "on" : "off"); }
        Debug.Log(msg); SceneView.lastActiveSceneView?.ShowNotification(new GUIContent(msg), 1.5);
    }

    [MenuItem("Tools/Evidence/Rebuild from structure.json")]
    static void Rebuild() { var msg = Build(); Debug.Log(msg); SceneView.lastActiveSceneView?.ShowNotification(new GUIContent(msg), 1.5); }

    public static string Frame()
    {
        var sv = SceneView.lastActiveSceneView; if (!sv) return "no scene view";
        sv.cameraSettings.fieldOfView = 60;
        sv.LookAt(new Vector3(0, 6, 1), Quaternion.LookRotation(new Vector3(0, -0.18f, -1)), 26f, false, true);
        sv.Repaint();
        return "framed the colonnades from the front";
    }
}
