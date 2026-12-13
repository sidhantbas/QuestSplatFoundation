// Roof caps (branch converter-column-test): clean slabs where the photos never looked - the attic top above the
// arch, the attic body (its walls were never photographed) and the two colonnade roof decks - plus a temple copy
// without the guessed splat debris there.
// Built by ~/SplatData/temple/scripts/roof_caps.py (structure/roof_caps/). Status: INFERRED (no photo saw these).
//   Shift+Alt+R (Mac: Shift+Option+R) or Tools > Structure > Toggle roof caps: original <-> caps + cleaned splat
// The shipped temple .ply is never edited: the cleaned copy loads in an editor-only renderer (never saved), and
// saving the scene always writes the original state, then restores what was on screen.
using System.IO;
using GaussianSplatting.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class RoofCaps
{
    const string Dir = "Assets/Structure/RoofCaps";
    const string CapsName = "Structure: roof caps (inferred)";
    const string CleanName = "Structure: temple without roof debris (editor only, not saved)";
    const string ColsName = "Structure: columns (Ionic kit, 28)";
    const string KitDir = "Assets/Structure/ColumnKit";
    static string KitSrc => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "SplatData/temple/structure/column_kit");
    // the cleaned copy: roof debris AND the 28 splat columns removed (column_kit_prep.py builds it on the roof cleanup)
    static string CleanPly => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "SplatData/temple/structure/v3/temple_structured_v3_ivory.ply");  // recolor_v3.py (brightened, stone palette) of v3 = v2 (roof debris, columns, balustrade, stairs removed) + cleanup_v3.py (plaza smears, annex blob, stage haze, column leftovers)
    const string Kit2Name = "Structure: entablature + balustrade + stairs (kit)"; const string Kit2Legacy = "Structure: balustrade + stairs (kit)";
    const string Kit2Dir = "Assets/Structure/Kit2";
    [System.Serializable] class Col { public string id; public float[] base_unity; public float scale_y; }
    [System.Serializable] class Kit { public float[] rotation_unity_xyzw; public Col[] columns; }
    static string SrcDir => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "SplatData/temple/structure/roof_caps");
    static bool s_On, s_WasOn, s_Waiting;
    // scene default: the Temple renderer itself loads the cleaned v3 copy (inside the project) and the structure meshes
    // stay active, so Play mode and saved scenes show the structured temple (Tools > Structure > Make structured temple
    // the scene default / Revert scene default to the original splat)
    const string OriginalPly = "Assets/Splats/Temple/temple_core_deblob_top4_backstage_vrclean.ply";
    const string DefaultPly = "Assets/Splats/Temple/temple_structured_v3_ivory.ply";
    static bool IsDefault { get { var go = GameObject.Find("Temple"); return go && go.GetComponent<GaussianSplatRenderer>().m_SourcePath.Contains("temple_structured_v3"); } }   // also the StreamingAssets copy (Splats/Temple/..., needed on Quest)

    const string StateKey = "RoofCaps.on";
    static RoofCaps()
    {
        s_On = SessionState.GetBool(StateKey, false);   // survives script reloads
        EditorSceneManager.sceneSaving += (scene, path) => { s_WasOn = s_On && !IsDefault; if (s_WasOn) Set(false, remember: false); };
        EditorSceneManager.sceneSaved += scene => { if (s_WasOn) EditorApplication.delayCall += () => Set(true); };
        // Play mode rebuilds the scene from a snapshot that never contains the editor-only cleaned temple, which left
        // the Temple invisible with nothing in its place. So: enter Play in the original state, restore afterwards.
        EditorApplication.playModeStateChanged += st =>
        {
            if (IsDefault) return;                                       // the scene itself is structured: nothing to swap
            if (st == PlayModeStateChange.ExitingEditMode && s_On) Set(false, remember: false);
            else if (st == PlayModeStateChange.EnteredEditMode && s_On) EditorApplication.delayCall += () => Set(true);
        };
        EditorApplication.delayCall += Heal;
    }

    // after a reload: if the caps are showing but the cleaned temple is missing, rebuild the pairing
    static void Heal()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var tg = GameObject.Find("Temple"); if (!tg) return;
        var caps = FindAny(CapsName);
        if (s_On || (caps && caps.activeSelf)) Set(true);
    }

    static GameObject FindAny(string name)
    {
        var go = GameObject.Find(name); if (go) return go;
        foreach (var g in Resources.FindObjectsOfTypeAll<GameObject>()) if (g.name == name && g.scene.IsValid()) return g;
        return null;
    }

    static GaussianSplatRenderer Temple => GameObject.Find("Temple").GetComponent<GaussianSplatRenderer>();

    public static string Setup()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Structure")) AssetDatabase.CreateFolder("Assets", "Structure");
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Structure", "RoofCaps");
        foreach (var f in new[] { "roof_caps.obj", "roof_stone.png", "attic_wall.png", "roof_caps.json" }) File.Copy(Path.Combine(SrcDir, f), Path.Combine(Dir, f), true);
        AssetDatabase.Refresh();
        foreach (var png in new[] { "roof_stone.png", "attic_wall.png" })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath($"{Dir}/{png}");
            ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 8; ti.SaveAndReimport();
        }
        var mi = (ModelImporter)AssetImporter.GetAtPath($"{Dir}/roof_caps.obj");
        mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.globalScale = 1f; mi.useFileScale = false; mi.importAnimation = false;
        mi.importNormals = ModelImporterNormals.Calculate; mi.SaveAndReimport();
        string matPath = $"{Dir}/roof_stone_unlit.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, matPath); }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/roof_stone.png")); EditorUtility.SetDirty(mat);
        string wallPath = $"{Dir}/attic_wall_unlit.mat";
        var wallMat = AssetDatabase.LoadAssetAtPath<Material>(wallPath);
        if (!wallMat) { wallMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(wallMat, wallPath); }
        wallMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/attic_wall.png")); EditorUtility.SetDirty(wallMat);
        var old = FindAny(CapsName); if (old) Object.DestroyImmediate(old);
        var caps = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/roof_caps.obj"));
        caps.name = CapsName; caps.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var sb = new System.Text.StringBuilder("caps: ");
        foreach (var r in caps.GetComponentsInChildren<MeshRenderer>())
        {
            r.sharedMaterial = r.name.Contains("attic_body") ? StonePalette.CapsWall() : StonePalette.CapsRoof();   // temple-wide palette r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            sb.Append($"{r.name} {r.bounds.min:F1}..{r.bounds.max:F1}; ");
        }
        caps.SetActive(false);
        sb.Append(SetupColumns());
        sb.Append(SetupKit2());
        var stale = FindAny(CleanName);
        if (stale) Object.DestroyImmediate(stale);                     // always reload: the cleaned PLY may have been rebuilt
        EditorSceneManager.MarkSceneDirty(caps.scene);
        return sb.ToString();
    }

    static string SetupColumns()
    {
        if (!AssetDatabase.IsValidFolder(KitDir)) AssetDatabase.CreateFolder("Assets/Structure", "ColumnKit");
        foreach (var f in new[] { "column_kit_ionic.obj", "column_kit_albedo_even.png", "columns.json" }) File.Copy(Path.Combine(KitSrc, f), Path.Combine(KitDir, f), true);
        AssetDatabase.Refresh();
        var ti = (TextureImporter)AssetImporter.GetAtPath($"{KitDir}/column_kit_albedo_even.png");
        ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp; ti.anisoLevel = 8;
        ti.maxTextureSize = 2048; ti.SaveAndReimport();
        var mi = (ModelImporter)AssetImporter.GetAtPath($"{KitDir}/column_kit_ionic.obj");
        mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.globalScale = 1f; mi.useFileScale = false; mi.importAnimation = false;
        mi.importNormals = ModelImporterNormals.Calculate; mi.normalSmoothingAngle = 35f; mi.SaveAndReimport();
        // evened texture + the kit's fixed light: every side of a column the same stone, shaded by its form (the old
        // column_kit_unlit.mat with the raw albedo stays in the folder, unused)
        string matPath = $"{KitDir}/column_kit_stone.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat) { mat = new Material(Shader.Find("Structure/Stone Texture Lit")); AssetDatabase.CreateAsset(mat, matPath); }
        mat.SetFloat("_Ambient", 0.8f); mat.SetFloat("_Diffuse", 0.32f);
        mat = StonePalette.Columns();                                   // the temple-wide stone palette (StonePalette.cs)
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{KitDir}/column_kit_albedo_even.png")); EditorUtility.SetDirty(mat);   // azimuth-evened (column_albedo_even.py): the back no longer darker
        var kit = JsonUtility.FromJson<Kit>(File.ReadAllText(Path.Combine(KitDir, "columns.json")));
        var rot = new Quaternion(kit.rotation_unity_xyzw[0], kit.rotation_unity_xyzw[1], kit.rotation_unity_xyzw[2], kit.rotation_unity_xyzw[3]);
        var old = FindAny(ColsName); if (old) Object.DestroyImmediate(old);
        var root = new GameObject(ColsName);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{KitDir}/column_kit_ionic.obj");
        foreach (var c in kit.columns)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            go.name = "column " + c.id;
            go.transform.SetPositionAndRotation(new Vector3(c.base_unity[0], c.base_unity[1], c.base_unity[2]), rot);
            if (c.scale_y > 0f) go.transform.localScale = new Vector3(1f, c.scale_y, 1f);   // capital meets the entablature soffit
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            { r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
        }
        root.SetActive(false);
        return $" columns: {kit.columns.Length} placed;";
    }

    // .kitmesh (kit2_build.py): 'KIT1', nv, ni, float3 pos[nv] (world), float3 nrm[nv], rgba8 col[nv], uint32 idx[ni]
    static Mesh ReadKitMesh(string path, string name, Mesh into = null)
    {
        using var br = new BinaryReader(File.OpenRead(path));
        if (new string(br.ReadChars(4)) != "KIT1") throw new System.Exception("not a kitmesh: " + path);
        int nv = br.ReadInt32(), ni = br.ReadInt32();
        var v = new Vector3[nv]; var n = new Vector3[nv]; var c = new Color32[nv]; var t = new int[ni];
        for (int i = 0; i < nv; i++) v[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        for (int i = 0; i < nv; i++) n[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        for (int i = 0; i < nv; i++) c[i] = new Color32(br.ReadByte(), br.ReadByte(), br.ReadByte(), br.ReadByte());
        for (int i = 0; i < ni; i++) t[i] = (int)br.ReadUInt32();
        var m = into ? into : new Mesh();                // refill an existing asset in place: CopySerialized left stale GPU buffers
        m.Clear(); m.name = name; m.indexFormat = nv > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
        return m;
    }

    static string SetupKit2()
    {
        string src = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "SplatData/temple/structure/kit2");
        var mat = AssetDatabase.LoadAssetAtPath<Material>($"{Kit2Dir}/stone_vertex_lit.mat");
        if (!mat) { mat = new Material(Shader.Find("Structure/Stone Vertex Lit")) { enableInstancing = true }; AssetDatabase.CreateAsset(mat, $"{Kit2Dir}/stone_vertex_lit.mat"); }
        var old = FindAny(Kit2Name); if (old) Object.DestroyImmediate(old);
        var legacy = FindAny(Kit2Legacy); if (legacy) Object.DestroyImmediate(legacy);
        var root = new GameObject(Kit2Name); int tris = 0;
        foreach (var kind in new[] { "entablature", "balustrade", "stairs" })
            foreach (var side in new[] { "left", "right" })
            {
                string ap = $"{Kit2Dir}/{kind}_{side}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(ap);
                var mesh = ReadKitMesh(Path.Combine(src, $"{kind}_{side}.kitmesh"), $"{kind}_{side}", existing);
                if (existing) EditorUtility.SetDirty(existing); else AssetDatabase.CreateAsset(mesh, ap);
                var go = new GameObject($"{kind} {side}"); go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = StonePalette.Kit(kind);   // temple-wide palette
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                tris += mesh.triangles.Length / 3;
            }
        AssetDatabase.SaveAssets();
        root.SetActive(false);
        return $" entablature + balustrade + stairs: 6 meshes, {tris} triangles;";
    }

    static GaussianSplatRenderer EnsureClean()
    {
        var go = FindAny(CleanName);
        if (!go)
        {
            var t = Temple;
            go = new GameObject(CleanName) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(t.transform.parent, false);
            go.transform.localPosition = t.transform.localPosition; go.transform.localRotation = t.transform.localRotation; go.transform.localScale = t.transform.localScale;
            var r = go.AddComponent<GaussianSplatRenderer>();
            r.m_SplatScale = t.m_SplatScale; r.m_SHOrder = t.m_SHOrder; r.m_OpacityScale = 0f;
            r.m_SourcePath = CleanPly; r.Reload();
        }
        var cr = go.GetComponent<GaussianSplatRenderer>();
        if (cr.m_SourcePath != CleanPly) { cr.m_SourcePath = CleanPly; cr.Reload(); }   // a newer cleaned copy (v2 -> v3)
        return cr;
    }

    public static bool IsLoading => EnsureClean().isLoading;
    public static bool IsOn => s_On;

    public static string Set(bool on, bool remember = true)
    {
        if (IsDefault)
        {
            Roots(true); Temple.m_OpacityScale = 1f;
            var c = FindAny(CleanName); if (c) Object.DestroyImmediate(c);
            return "STRUCTURED is the scene default (Temple loads " + DefaultPly + "); Tools > Structure > Revert scene default to go back";
        }
        var t = Temple; var clean = on ? EnsureClean() : FindAny(CleanName)?.GetComponent<GaussianSplatRenderer>();
        // never leave a gap: while the cleaned copy is still loading, keep showing the original, then swap
        bool ready = on && clean && !clean.isLoading && clean.splatCount > 0;
        t.m_OpacityScale = on && ready ? 0f : 1f;
        if (clean) clean.m_OpacityScale = on && ready ? 1f : 0f;
        if (on && !ready && !s_Waiting)
        {
            s_Waiting = true;
            EditorApplication.CallbackFunction wait = null;
            wait = () => { var c = FindAny(CleanName)?.GetComponent<GaussianSplatRenderer>();
                           if (!s_On) { s_Waiting = false; EditorApplication.update -= wait; return; }
                           if (c && !c.isLoading) { s_Waiting = false; EditorApplication.update -= wait; Set(true); } };
            EditorApplication.update += wait;
        }
        var caps = FindAny(CapsName); if (caps) caps.SetActive(on);
        var cols = FindAny(ColsName); if (cols) cols.SetActive(on);
        var kit2 = FindAny(Kit2Name); if (kit2) kit2.SetActive(on);
        var v3 = FindAny(TempleV3.RootName); if (v3) v3.SetActive(on);
        if (remember) { s_On = on; SessionState.SetBool(StateKey, on); }
        t.InvalidateTemporalHistory(); SceneView.RepaintAll(); UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        return (on ? "STRUCTURED: roof + attic + 28 columns + entablature + balustrade + stairs as meshes, splat without them" : "ORIGINAL splat")
               + (on && clean && clean.isLoading ? " (cleaned temple still loading, a few seconds)" : "");
    }

    static void Roots(bool on)
    {
        foreach (var n in new[] { CapsName, ColsName, Kit2Name, TempleV3.RootName }) { var g = FindAny(n); if (g) g.SetActive(on); }
    }

    [MenuItem("Tools/Structure/Make structured temple the scene default (Play mode, saved scene)")]
    public static string MakeDefault()
    {
        File.Copy(CleanPly, DefaultPly, true); AssetDatabase.ImportAsset(DefaultPly);
        var t = Temple; t.m_SourcePath = DefaultPly; t.m_OpacityScale = 1f; t.Reload();
        var c = FindAny(CleanName); if (c) Object.DestroyImmediate(c);
        Roots(true); s_On = true; SessionState.SetBool(StateKey, true);
        EditorSceneManager.MarkSceneDirty(t.gameObject.scene); EditorSceneManager.SaveScene(t.gameObject.scene);
        return $"Temple now loads {DefaultPly} (copy of {CleanPly}); structure meshes active and saved; scene saved";
    }

    [MenuItem("Tools/Structure/Revert scene default to the original splat")]
    public static string RevertDefault()
    {
        var t = Temple; t.m_SourcePath = OriginalPly; t.m_OpacityScale = 1f; t.Reload();
        Roots(false); s_On = false; SessionState.SetBool(StateKey, false);
        EditorSceneManager.MarkSceneDirty(t.gameObject.scene); EditorSceneManager.SaveScene(t.gameObject.scene);
        return $"Temple loads {OriginalPly} again; structure meshes hidden (toggle with Alt+Shift+R as before); scene saved";
    }

    [MenuItem("Tools/Structure/Toggle structured temple (roof + columns) #&r")]
    static void Toggle() { var m = Set(!s_On); Debug.Log(m); SceneView.lastActiveSceneView?.ShowNotification(new GUIContent(m), 1.5); }

    [MenuItem("Tools/Structure/Rebuild structure from SplatData")]
    static void Rebuild() { Debug.Log(Setup()); if (s_On) Set(true); }
}
