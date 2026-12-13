// Temple v3: back annex, clean stage tiers and garden props (all modelled in Blender: ~/SplatData/temple/scripts/
// blender_v3.py -> structure/v3/*.obj) plus the cleaned splat structure/v3/temple_structured_v3.ply (cleanup_v3.py).
//   Tools > Structure > Build v3 (annex, stage, garden)
//     annex    the backstage building behind the arch (inferred), box colliders on its walls
//     stage    clean tiers in the niche; Walkable/Floors gets them as "kit stage" (KitColliders) so the feet and the
//              walk surface follow them
//     garden   4 stone urn planters with a small round tree (where the smeared splat urns stood), 2 hedge beds planted
//              with the Landscape bush assets, park benches and lamp posts replacing the Playground placeholders
//   Materials: the project's own textures (temple attic stone, terrace sandstone, planks) and Landscape materials.
// CLI: unity command script eval 'return TempleV3.Build();'
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using P = StonePalette;

public static class TempleV3
{
    public const string RootName = "Structure: annex + stage + garden (v3)";
    const string Dir = "Assets/Structure/V3";
    static string Src => Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "SplatData/temple/structure/v3");
    static readonly string[] Parts = { "annex", "stage", "urn", "bench", "bed", "lamp", "stairs_left", "stairs_right" };

    [MenuItem("Tools/Structure/Build v3 (annex, stage, garden)")]
    static void Menu() => Debug.Log(Build());

    // ------------------------------------------------------------------ materials
    static Texture2D Tex(string p) => AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    static Material Lit(string name, string baseMap, Color tint, string normal = null, float smooth = 0.12f, float metallic = 0f)
    {
        Directory.CreateDirectory($"{Dir}/Materials");
        string path = $"{Dir}/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, path); }
        if (baseMap != null) m.SetTexture("_BaseMap", Tex(baseMap));
        m.SetColor("_BaseColor", tint);
        if (normal != null) { m.SetTexture("_BumpMap", Tex(normal)); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 0.6f); }
        m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(m); return m;
    }
    // masonry: the kit's fixed-light stone shader, textured; tints bring each texture's mean to the splat's own stone
    // colour (sRGB means measured on temple_structured_v3: arch back 108/108/101, wing stairs 111/113/113), then warmed and
    // lifted by eye against the rendered splat (which shows brighter than its DC colour)
    static Material Stone(string name, string baseMap, Color tint, float ambient = 0.72f, float diffuse = 0.38f)
    {
        Directory.CreateDirectory($"{Dir}/Materials");
        string path = $"{Dir}/Materials/{name}.mat";
        var sh = Shader.Find("Structure/Stone Texture Lit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
        m.shader = sh; m.SetTexture("_BaseMap", Tex(baseMap)); m.SetColor("_Tint", tint);
        m.SetFloat("_Ambient", ambient); m.SetFloat("_Diffuse", diffuse);
        EditorUtility.SetDirty(m); return m;
    }
    static Dictionary<string, Material> Materials()
    {
        const string M = Dir + "/Materials";
        var d = new Dictionary<string, Material>
        {
            // one palette (StonePalette): every masonry part is the same ivory stone family, textures give detail only
            ["AnnexStone"] = P.Make($"{M}/AnnexStone.mat", P.Stone, P.Attic, P.AtticMean, 2f),
            ["AnnexPlinth"] = P.Make($"{M}/AnnexPlinth.mat", P.Base, P.LargeSandstone, P.LargeSandstoneMean, 0.8f, P.LargeSandstoneN),
            ["AnnexBrick"] = P.Make($"{M}/AnnexBrick.mat", P.Accent, P.WhiteSandstone, P.WhiteSandstoneMean, 0.8f, P.WhiteSandstoneN),
            ["AnnexTrim"] = P.Make($"{M}/AnnexTrim.mat", P.Trim, P.WhiteSandstone, P.WhiteSandstoneMean, 0.5f, P.WhiteSandstoneN),
            ["AnnexDoor"] = P.Make($"{M}/AnnexDoor.mat", P.Stone, P.Planks, 0.0823f, 1f, P.PlanksN, unify: 0f, tint: new Color(0.85f, 0.78f, 0.72f)),
            ["AnnexGlass"] = Lit("AnnexGlass", null, new Color(0.05f, 0.06f, 0.075f), null, 0.9f),
            ["AnnexRoof"] = P.Make($"{M}/AnnexRoof.mat", P.Roof, P.RoofStone, P.RoofMean, 2f),
            ["TempleStone"] = P.Make($"{M}/TempleStone.mat", P.Floor, P.WhiteSandstone, P.WhiteSandstoneMean, 0.7f, P.WhiteSandstoneN),
            ["StairStone"] = P.Make($"{M}/StairStone.mat", P.Floor, P.WhiteSandstone, P.WhiteSandstoneMean, 0.7f, P.WhiteSandstoneN),
        };
        foreach (var n in new[] { "Coping", "PlantingBed", "FenceWood", "LampIron", "LanternGlow" })
            d[n] = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Landscape/Materials/{n}.mat");
        AssetDatabase.SaveAssets();
        return d;
    }

    // ------------------------------------------------------------------ import
    static GameObject Model(string part)
    {
        string f = Path.Combine(Src, part + ".obj"); if (!File.Exists(f)) return null;
        Directory.CreateDirectory(Dir);
        string ap = $"{Dir}/{part}.obj";
        File.Copy(f, ap, true); AssetDatabase.ImportAsset(ap, ImportAssetOptions.ForceUpdate);
        var mi = (ModelImporter)AssetImporter.GetAtPath(ap);
        mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.globalScale = 1f; mi.useFileScale = false; mi.importAnimation = false;
        mi.importNormals = ModelImporterNormals.Import; mi.generateSecondaryUV = true; mi.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<GameObject>(ap);
    }
    static GameObject Place(GameObject model, Transform parent, string name, Vector3 pos, float yaw, Dictionary<string, Material> mats, bool isStatic = true, Dictionary<string, string> remap = null)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = name; go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
        {
            string key = r.name.Contains("__") ? r.name.Substring(r.name.IndexOf("__") + 2) : r.name;
            if (remap != null && remap.TryGetValue(key, out var k2)) key = k2;
            if (mats.TryGetValue(key, out var m) && m) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
        }
        if (isStatic) foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
        return go;
    }
    static float Ground(float x, float z)
    {
        foreach (var h in Physics.RaycastAll(new Vector3(x, 40f, z), Vector3.down, 80f, 1).OrderBy(h => h.distance))
            if (h.collider.name.StartsWith("hill_tile")) return h.point.y;
        return 0f;
    }
    static void Box(GameObject go, Vector3 min, Vector3 max)
    {
        var b = go.AddComponent<BoxCollider>(); var inv = go.transform.worldToLocalMatrix;
        b.center = inv.MultiplyPoint3x4((min + max) / 2); b.size = (max - min);
    }

    public static string Build()
    {
        var log = new StringBuilder();
        var mats = Materials();
        var models = Parts.ToDictionary(p => p, Model);
        Physics.SyncTransforms();
        var old = GameObject.Find(RootName); if (old) Object.DestroyImmediate(old);
        var root = new GameObject(RootName).transform;

        // annex + stage (modelled in place, Unity frame)
        var annex = Place(models["annex"], root, "back annex (inferred)", Vector3.zero, 0, mats, remap: new Dictionary<string, string> { ["Coping"] = "AnnexTrim" });
        Box(annex, new Vector3(-11.75f, -0.7f, -17.55f), new Vector3(-11.15f, 6.45f, -2.4f));
        Box(annex, new Vector3(11.15f, -0.7f, -17.55f), new Vector3(11.75f, 6.45f, -2.4f));
        Box(annex, new Vector3(-11.75f, -0.7f, -17.55f), new Vector3(11.75f, 6.45f, -16.95f));
        var stage = Place(models["stage"], root, "stage tiers", Vector3.zero, 0, mats);
        // redesigned stairs (bullnose nosings, textured stone) replace the kit's splat-coloured stairs on screen; the kit
        // objects stay (their meshes are the walk colliders), only their renderers are switched off while v3 shows
        var stairsRoot = new GameObject("stairs (bullnose, textured)").transform; stairsRoot.SetParent(root, false);
        foreach (var side in new[] { "left", "right" })
        {
            if (models["stairs_" + side]) Place(models["stairs_" + side], stairsRoot, "stairs " + side, Vector3.zero, 0, mats);
            var kitStairs = GameObject.Find("Structure: entablature + balustrade + stairs (kit)/stairs " + side);
            if (kitStairs && models["stairs_" + side]) kitStairs.GetComponent<MeshRenderer>().enabled = false;
        }
        log.AppendLine($"annex + stage placed ({annex.GetComponentsInChildren<MeshFilter>().Sum(m => m.sharedMesh.triangles.Length / 3)} + {stage.GetComponentsInChildren<MeshFilter>().Sum(m => m.sharedMesh.triangles.Length / 3)} tris)");

        // urn planters with a small round tree, where the splat urns stood
        var garden = new GameObject("garden").transform; garden.SetParent(root, false);
        var tree = new[] { "round_tree_1", "round_tree_2" }.Select(n => AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Landscape/Vegetation/{n}.asset")).ToArray();
        var foliageTree = AssetDatabase.LoadAssetAtPath<Material>("Assets/Landscape/Materials/FoliageTree.mat");
        var foliageBush = AssetDatabase.LoadAssetAtPath<Material>("Assets/Landscape/Materials/FoliageBush.mat");
        var foliageFlower = AssetDatabase.LoadAssetAtPath<Material>("Assets/Landscape/Materials/FoliageFlowers.mat");
        int i = 0;
        foreach (var p in new[] { new Vector2(-34.0f, 18.3f), new Vector2(-14.05f, 18.95f), new Vector2(14.05f, 18.95f), new Vector2(34.0f, 18.3f) })
        {
            float gy = Ground(p.x, p.y);
            var urn = Place(models["urn"], garden, $"urn planter {++i}", new Vector3(p.x, gy, p.y), 0, mats);
            var cap = urn.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0, 0.95f, 0); cap.radius = 0.75f; cap.height = 1.9f;
            var t = new GameObject("tree (Landscape round_tree)") { isStatic = true };
            t.transform.SetParent(urn.transform, false); t.transform.localPosition = new Vector3(0, 1.62f, 0);
            t.transform.localRotation = Quaternion.Euler(0, i * 77f, 0); t.transform.localScale = Vector3.one * 0.29f;
            t.AddComponent<MeshFilter>().sharedMesh = tree[i % 2]; t.AddComponent<MeshRenderer>().sharedMaterial = foliageTree;
        }
        // hedge beds planted with the bush assets
        var bushes = new[] { "bush_1", "bush_2", "bush_4", "bush_5_flowering", "bush_7_flowering" }.Select(n => AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Landscape/Vegetation/{n}.asset")).ToArray();
        var rng = new System.Random(7); int nb = 0;
        foreach (var cx in new[] { -27.5f, 27.5f })
        {
            const float cz = 19.1f; float gy = Ground(cx, cz);
            var bed = Place(models["bed"], garden, $"hedge bed {(cx < 0 ? "left" : "right")}", new Vector3(cx, gy, cz), 0, mats);
            Box(bed, new Vector3(cx - 7.1f, gy - 0.3f, cz - 1.9f), new Vector3(cx + 7.1f, gy + 1.2f, cz + 1.9f));
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 12; k++)
                {
                    int bi = rng.Next(bushes.Length);
                    var b = new GameObject($"bush {row}-{k}") { isStatic = true }; b.transform.SetParent(bed.transform, false);
                    b.transform.localPosition = new Vector3(-6.25f + k * 1.136f + (float)(rng.NextDouble() - 0.5) * 0.25f, 0.28f, row == 0 ? -0.72f : 0.72f);
                    b.transform.localRotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                    b.transform.localScale = Vector3.one * (0.95f + (float)rng.NextDouble() * 0.25f);
                    b.AddComponent<MeshFilter>().sharedMesh = bushes[bi];
                    b.AddComponent<MeshRenderer>().sharedMaterial = bi >= 3 && foliageFlower ? foliageFlower : foliageBush; nb++;
                }
        }
        log.AppendLine($"garden: 4 urn planters with trees, 2 hedge beds with {nb} bushes");

        // benches and lamps replace the Playground placeholders (the placeholder objects are switched off, not deleted)
        var pathLight = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(l => l.transform.parent && l.transform.parent.name == "Lamp");
        foreach (var n in new[] { "bench-1", "bench-2", "lamp-1", "lamp-2" })
        {
            var slot = GameObject.Find("Playground/" + n); if (!slot) continue;
            foreach (Transform c in slot.transform) if (c.name.StartsWith("placeholder")) c.gameObject.SetActive(false);
            var oldRep = slot.transform.Find("v3 " + n.Split('-')[0]); if (oldRep) Object.DestroyImmediate(oldRep.gameObject);
            var pos = slot.transform.position; pos.y = Ground(pos.x, pos.z);
            bool bench = n.StartsWith("bench");
            var go = Place(models[bench ? "bench" : "lamp"], slot.transform, "v3 " + (bench ? "bench" : "lamp"), pos, slot.transform.eulerAngles.y, mats);
            if (bench) Box(go, pos + new Vector3(-0.9f, 0, -0.3f), pos + new Vector3(0.9f, 0.9f, 0.32f));
            else
            {
                var cap = go.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0, 1.5f, 0); cap.radius = 0.2f; cap.height = 3f;
                var lg = new GameObject("Light"); lg.transform.SetParent(go.transform, false); lg.transform.localPosition = new Vector3(0, 3.38f, 0);
                var l = lg.AddComponent<Light>(); l.type = LightType.Point;
                if (pathLight) { l.color = pathLight.color; l.intensity = pathLight.intensity; l.range = pathLight.range; l.lightmapBakeType = pathLight.lightmapBakeType; }
                else { l.range = 9f; l.intensity = 2f; l.color = new Color(1f, 0.85f, 0.6f); l.lightmapBakeType = LightmapBakeType.Baked; }
                l.shadows = LightShadows.None;
            }
        }
        log.AppendLine("benches + lamp posts replace the Playground placeholders (placeholders switched off)");
        root.gameObject.SetActive(RoofCaps.IsOn);
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        AssetDatabase.SaveAssets();
        return log.ToString();
    }
}
