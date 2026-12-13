// One stone palette for the whole temple (warm ivory limestone), applied through "Structure/Stone Lit".
// Every masonry material takes its colour from here; its texture or splat-sampled vertex colours only add light-dark
// detail (DetailMean = the source's mean linear luminance, measured once; DetailAmount = how much of its variation to
// keep: high for the near-flat attic/roof textures, low for the blotchy splat-sampled kit colours).
// The splat gets the same family: ~/SplatData/temple/scripts/recolor_v3.py (luminance curve + pull to the ivory hue).
//   Tools > Structure > Apply stone palette   (re-applies to the structure already in the scene)
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class StonePalette
{
    static Color S(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);      // sRGB, like the colour picker
    public static readonly Color Stone = S(208, 198, 178);    // walls, columns, entablature, balustrade, attic
    public static readonly Color Trim = S(224, 216, 198);     // copings, cornices, sills, keystone
    public static readonly Color Floor = S(198, 190, 174);    // stage tiers, apron, stair treads
    public static readonly Color Base = S(178, 168, 150);     // plinths
    public static readonly Color Roof = S(192, 186, 174);     // roof slabs
    public static readonly Color Accent = S(170, 142, 114);   // door surround: a deeper tone of the same stone
    public const float Exposure = 0.9f;                       // meshes sit with the recoloured splat at this

    const string LT = "Assets/Landscape/Textures/";
    public const string WhiteSandstone = LT + "white_sandstone_blocks_02_diff_1k.jpg", WhiteSandstoneN = LT + "white_sandstone_blocks_02_nor_1k.jpg";
    public const string LargeSandstone = LT + "large_sandstone_blocks_01_diff_1k.jpg", LargeSandstoneN = LT + "large_sandstone_blocks_01_nor_1k.jpg";
    public const string Planks = LT + "weathered_brown_planks_diff_1k.jpg", PlanksN = LT + "weathered_brown_planks_nor_1k.jpg";
    public const string Attic = "Assets/Structure/RoofCaps/attic_wall.png", RoofStone = "Assets/Structure/RoofCaps/roof_stone.png";
    // mean linear luminance of each source (measured on the files)
    public const float AtticMean = 0.2257f, RoofMean = 0.2848f, WhiteSandstoneMean = 0.3944f, LargeSandstoneMean = 0.2496f,
                       ColumnMean = 0.1266f, EntablatureMean = 0.069f, BalustradeMean = 0.094f, KitStairsMean = 0.165f;

    public static Material Make(string path, Color palette, string tex, float mean, float detail, string normal = null,
                                bool vertexColor = false, float unify = 1f, Color? tint = null)
    {
        var sh = Shader.Find("Structure/Stone Lit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { Directory.CreateDirectory(Path.GetDirectoryName(path)); m = new Material(sh) { enableInstancing = true }; AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetTexture("_BaseMap", tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(tex) : null);
        m.SetColor("_StoneColor", palette); m.SetColor("_Tint", tint ?? Color.white);
        m.SetFloat("_Unify", unify); m.SetFloat("_DetailMean", mean); m.SetFloat("_DetailAmount", detail);
        m.SetFloat("_Exposure", Exposure);
        m.SetFloat("_UseVertexColor", vertexColor ? 1 : 0);
        if (vertexColor) m.EnableKeyword("_VERTEXCOLOR"); else m.DisableKeyword("_VERTEXCOLOR");
        bool nm = normal != null;
        m.SetTexture("_BumpMap", nm ? AssetDatabase.LoadAssetAtPath<Texture2D>(normal) : null);
        m.SetFloat("_UseNormalMap", nm ? 1 : 0);
        if (nm) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(m);
        return m;
    }

    // the structure that RoofCaps builds (roof caps, 28 columns, entablature + balustrade + stairs kit)
    public static Material Columns() => Make("Assets/Structure/ColumnKit/column_kit_palette.mat", Stone, "Assets/Structure/ColumnKit/column_kit_albedo_even.png", ColumnMean, 0.6f);
    public static Material CapsRoof() => Make("Assets/Structure/RoofCaps/roof_stone_palette.mat", Roof, RoofStone, RoofMean, 2f);
    public static Material CapsWall() => Make("Assets/Structure/RoofCaps/attic_wall_palette.mat", Stone, Attic, AtticMean, 2f);
    public static Material Kit(string kind) => Make($"Assets/Structure/Kit2/kit_{kind}_palette.mat", kind == "stairs" ? Floor : Stone, null,
        kind == "entablature" ? EntablatureMean : kind == "balustrade" ? BalustradeMean : KitStairsMean, 0.55f, vertexColor: true);

    [MenuItem("Tools/Structure/Apply stone palette")]
    static void Menu() => Debug.Log(ApplyToScene());

    public static string ApplyToScene()
    {
        int n = 0;
        var cols = Find("Structure: columns (Ionic kit, 28)");
        if (cols) { var m = Columns(); foreach (var r in cols.GetComponentsInChildren<MeshRenderer>(true)) { r.sharedMaterial = m; n++; } }
        var caps = Find("Structure: roof caps (inferred)");
        if (caps)
        {
            var roof = CapsRoof(); var wall = CapsWall();
            foreach (var r in caps.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mats[i] && mats[i].name.StartsWith("attic") ? wall : roof;
                r.sharedMaterials = mats; n++;
            }
        }
        var kit = Find("Structure: entablature + balustrade + stairs (kit)");
        if (kit)
            foreach (var r in kit.GetComponentsInChildren<MeshRenderer>(true))
            {
                string kind = r.name.StartsWith("entablature") ? "entablature" : r.name.StartsWith("balustrade") ? "balustrade" : "stairs";
                r.sharedMaterial = Kit(kind); n++;
            }
        // the stage's back wall (Backstage builder: unlit, texture baked from the old greenish splat) and the plaster
        // around the stage door: same stone (renderer assignments only; the Backstage materials themselves stay)
        var niche = Find("NicheBacking");
        if (niche)
        {
            var nr = niche.GetComponent<MeshRenderer>();
            nr.sharedMaterial = Make("Assets/Backstage/NicheBacking_palette.mat", Stone, "Assets/Backstage/Textures/niche_backing.png", 0.3284f, 0.35f); n++;
        }
        var plaster = Make("Assets/Backstage/Plaster_palette.mat", Trim, null, 1f, 0f);
        foreach (var w in new[] { "FrontWall_L", "FrontWall_R", "FrontWall_Lintel" }) { var g = Find(w); if (g) { g.GetComponent<MeshRenderer>().sharedMaterial = plaster; n++; } }
        AssetDatabase.SaveAssets();
        string v3 = Find(TempleV3.RootName) ? TempleV3.Build() : "";
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        return $"stone palette on {n} structure renderers; {v3}";
    }

    static GameObject Find(string name)
    {
        var g = GameObject.Find(name); if (g) return g;
        foreach (var x in Resources.FindObjectsOfTypeAll<GameObject>()) if (x.name == name && x.scene.IsValid()) return x;
        return null;
    }
}
