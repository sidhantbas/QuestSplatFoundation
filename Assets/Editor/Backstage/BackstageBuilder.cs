using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// Tools ▸ Backstage ▸ Build room: the bandmaster's dressing room behind the temple's stage door.
///
/// The door opening was measured in the splat (orthographic render of the niche back wall): x -0.59..0.75,
/// threshold on the top stage step y 1.72, head y 3.75; the wall face is at z ~ -1.66. The splat file
/// temple_core_deblob_top4_door.ply (SplatData/temple/scripts/door_cut.py) has the painted door panel and the haze
/// behind the wall removed. Everything here is new geometry under one root, "Backstage", rebuilt from scratch on every
/// run. Run it after Tools ▸ Walkable ▸ Build colliders (it switches off the Walkable wall boxes that close the doorway).
public static class BackstageBuilder
{
    const string Dir = "Assets/Backstage";
    const int InteriorLayer = 20;                       // the sun does not light this layer (the room has a roof)

    // measured, Unity metres
    const float F = 1.72f;                              // threshold = top stage step = room floor
    const float DX0 = -0.59f, DX1 = 0.75f, DY1 = 3.75f; // door opening
    const float WZ = -1.74f, WT = 0.22f;                // front wall: outer face z, thickness
    const float RX0 = -3.6f, RX1 = 3.6f, RZ0 = -8.2f, H = 3.2f;
    static float RZ1 => WZ - WT;                        // room inner face of the front wall (-1.96)
    static readonly Color WallOutside = new Color(0.72f, 0.77f, 0.72f);   // sampled from the splat wall
    static readonly Color DoorPaint = new Color(0.86f, 0.90f, 0.84f);   // a little lighter than the splat: the overcast sun darkens it

    static Transform root;
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    [MenuItem("Tools/Backstage/Build room")]
    public static string Build()
    {
        Directory.CreateDirectory(Dir + "/Materials");
        Directory.CreateDirectory(Dir + "/Textures");
        var old = GameObject.Find("Backstage");
        if (old) Object.DestroyImmediate(old);
        mats.Clear();
        var report = new List<string>();

        // 1. aisle half-steps up the stage tiers (raycast the existing floor before adding anything)
        var aisle = AisleSteps(report);

        root = new GameObject("Backstage").transform;
        MakeMaterials();
        var shell = Group("Shell");
        var cols = Group("Colliders");
        var props = Group("Props");

        // 2. shell: front wall with the door hole (painted plaster; an unlit skin in the splat wall colour behind
        //    the splat wall, so the wall reads as solid from the stage), side / back walls, floor, ceiling
        float yTop = F + H;
        Box(shell, "FrontWall_L", new Vector3((RX0 - 0.2f + DX0) / 2, (F - 0.3f + yTop + 0.2f) / 2, WZ - WT / 2), new Vector3(DX0 - RX0 + 0.2f, H + 0.5f, WT), "Plaster", true);
        Box(shell, "FrontWall_R", new Vector3((DX1 + RX1 + 0.2f) / 2, (F - 0.3f + yTop + 0.2f) / 2, WZ - WT / 2), new Vector3(RX1 + 0.2f - DX1, H + 0.5f, WT), "Plaster", true);
        Box(shell, "FrontWall_Lintel", new Vector3((DX0 + DX1) / 2, (DY1 + yTop + 0.2f) / 2, WZ - WT / 2), new Vector3(DX1 - DX0, yTop + 0.2f - DY1, WT), "Plaster", true);
        Box(shell, "Threshold", new Vector3((DX0 + DX1) / 2, F - 0.15f, WZ - WT / 2), new Vector3(DX1 - DX0, 0.3f, WT), "Stone", true);
        // niche backing: the niche back wall in the splat is a stack of semi-transparent sheets; this opaque curved
        // wall just behind it (r 8.19 about the niche axis) carries a capture of that wall seen from the axis
        // (Textures/niche_backing.png, SplatData/temple/scripts/niche_backing_capture.md), so the wall reads the
        // same from the stage while the sheets around the door can go
        NicheBacking(shell);

        var inner = Group("Interior", shell);
        float w = RX1 - RX0, d = RZ1 - RZ0;
        Vector3 c = new Vector3((RX0 + RX1) / 2, F, (RZ0 + RZ1) / 2);
        Quad(inner, "Floor", c + Vector3.up * 0.001f, Vector3.right, Vector3.forward, w, d, "Planks", 2f, true);
        Quad(inner, "Ceiling", new Vector3(c.x, yTop, c.z), Vector3.right, Vector3.back, w, d, "Ceiling", 2f, true);
        // walls: wainscot (0..1 m) + wallpaper above, each wall as (centre, inward normal, width)
        var walls = new (string, Vector3, Vector3, float)[]
        {
            ("Back", new Vector3(c.x, 0, RZ0), Vector3.forward, w),
            ("Left", new Vector3(RX0, 0, c.z), Vector3.right, d),
            ("Right", new Vector3(RX1, 0, c.z), Vector3.left, d),
        };
        foreach (var (n, p, nrm, width) in walls)
        {
            Vector3 right = Vector3.Cross(nrm, Vector3.up);   // as seen from inside the room
            Quad(inner, n + "_Wainscot", new Vector3(p.x, F + 0.5f, p.z) + nrm * 0.02f, right, Vector3.up, width, 1f, "Wainscot", 1f, true);
            Quad(inner, n + "_Paper", new Vector3(p.x, F + 1f + (H - 1f) / 2, p.z) + nrm * 0.001f, right, Vector3.up, width, H - 1f, "Wallpaper", 0.6f, true);
            Box(inner, n + "_Rail", new Vector3(p.x, F + 1.0f, p.z) + nrm * 0.03f, Abs(right) * width + Abs(nrm) * 0.06f + Vector3.up * 0.06f, "Wood", true);
            Box(inner, n + "_Crown", new Vector3(p.x, yTop - 0.06f, p.z) + nrm * 0.03f, Abs(right) * width + Abs(nrm) * 0.06f + Vector3.up * 0.12f, "Trim", true);
        }
        // the front wall's inside face (around the door)
        foreach (var (n, x0, x1) in new[] { ("FrontIn_L", RX0, DX0), ("FrontIn_R", DX1, RX1) })
        {
            float cx = (x0 + x1) / 2, ww = x1 - x0;
            Quad(inner, n + "_Wainscot", new Vector3(cx, F + 0.5f, RZ1 - 0.02f), Vector3.right, Vector3.up, ww, 1f, "Wainscot", 1f, true);
            Quad(inner, n + "_Paper", new Vector3(cx, F + 1f + (H - 1f) / 2, RZ1 - 0.001f), Vector3.right, Vector3.up, ww, H - 1f, "Wallpaper", 0.6f, true);
            Box(inner, n + "_Rail", new Vector3(cx, F + 1f, RZ1 - 0.03f), new Vector3(ww, 0.06f, 0.06f), "Wood", true);
        }
        Quad(inner, "FrontIn_Over", new Vector3((DX0 + DX1) / 2, (DY1 + yTop) / 2, RZ1 - 0.001f), Vector3.right, Vector3.up, DX1 - DX0, yTop - DY1, "Wallpaper", 0.6f, true);
        Box(inner, "FrontIn_Crown", new Vector3(c.x, yTop - 0.06f, RZ1 - 0.03f), new Vector3(w, 0.12f, 0.06f), "Trim", true);
        // inside door casing
        Box(inner, "Casing_L", new Vector3(DX0 - 0.06f, (F + DY1) / 2, RZ1 - 0.02f), new Vector3(0.12f, DY1 - F + 0.06f, 0.04f), "Wood", true);
        Box(inner, "Casing_R", new Vector3(DX1 + 0.06f, (F + DY1) / 2, RZ1 - 0.02f), new Vector3(0.12f, DY1 - F + 0.06f, 0.04f), "Wood", true);
        Box(inner, "Casing_T", new Vector3((DX0 + DX1) / 2, DY1 + 0.06f, RZ1 - 0.02f), new Vector3(DX1 - DX0 + 0.36f, 0.12f, 0.04f), "Wood", true);

        // 3. colliders (invisible): floor, walls, ceiling, landing in front of the door
        Col(cols, "Floor", new Vector3(c.x, F - 0.25f, c.z), new Vector3(w + 0.4f, 0.5f, d + 0.4f));
        Col(cols, "Ceiling", new Vector3(c.x, yTop + 0.1f, c.z), new Vector3(w + 0.4f, 0.2f, d + 0.4f));
        Col(cols, "Back", new Vector3(c.x, F + H / 2, RZ0 - 0.1f), new Vector3(w + 0.4f, H, 0.2f));
        Col(cols, "Left", new Vector3(RX0 - 0.1f, F + H / 2, c.z), new Vector3(0.2f, H, d + 0.4f));
        Col(cols, "Right", new Vector3(RX1 + 0.1f, F + H / 2, c.z), new Vector3(0.2f, H, d + 0.4f));
        Col(cols, "Front_L", new Vector3((RX0 + DX0) / 2, F + H / 2, WZ - WT / 2), new Vector3(DX0 - RX0, H, WT));
        Col(cols, "Front_R", new Vector3((DX1 + RX1) / 2, F + H / 2, WZ - WT / 2), new Vector3(RX1 - DX1, H, WT));
        Col(cols, "Front_Lintel", new Vector3((DX0 + DX1) / 2, (DY1 + F + H) / 2, WZ - WT / 2), new Vector3(DX1 - DX0, F + H - DY1, WT));
        Col(cols, "Landing", new Vector3(0.15f, F - 0.4f, (WZ + 0.35f) / 2), new Vector3(2.3f, 0.8f, 0.35f - WZ));
        aisle.SetParent(root, true);

        // 4. the door
        var door = new GameObject("StageDoor").transform;
        door.SetParent(root, false);
        door.position = new Vector3((DX0 + DX1) / 2, F, WZ - 0.06f);
        var hinge = new GameObject("Hinge").transform;
        hinge.SetParent(door, false);
        hinge.position = new Vector3(DX1 - 0.01f, F, WZ - 0.06f);
        float lw = DX1 - DX0 - 0.02f, lh = DY1 - F - 0.01f;
        var leaf = new GameObject("Leaf").transform;
        leaf.SetParent(hinge, false);
        leaf.position = new Vector3(DX1 - 0.01f - lw / 2, F + lh / 2, WZ - 0.06f);
        leaf.gameObject.AddComponent<BoxCollider>().size = new Vector3(lw, lh, 0.05f);
        Box(leaf, "Slab", leaf.position, new Vector3(lw, lh, 0.05f), "DoorPaint", false);
        foreach (float y in new[] { 0.55f, 1.45f })
            foreach (float s in new[] { 1f, -1f })
                Box(leaf, "Panel", leaf.position + new Vector3(0, y - lh / 2, s * 0.03f), new Vector3(lw - 0.3f, 0.7f, 0.012f), "DoorPanel", false);
        foreach (float s in new[] { 1f, -1f })
            Sphere(leaf, "Knob", new Vector3(DX0 + 0.12f, F + 1.0f, WZ - 0.06f + s * 0.06f), 0.06f, "Brass");
        var sd = door.gameObject.AddComponent<StageDoor>();
        sd.leaf = hinge;
        var guide = GameObject.Find("Guide");
        if (guide) sd.visitors = new[] { guide.transform };

        // 5. props (placeholder geometry in PropSlot_* groups; replace each with a splat prop later)
        BuildProps(props);

        // 6. lights: warm, no shadows (Quest); the sun skips the interior layer
        AddLight(root, "Light_Centre", new Vector3(0.1f, yTop - 0.5f, -4.3f), 2.6f, 7f);
        AddLight(root, "Light_Back", new Vector3(0f, yTop - 0.6f, -7.0f), 1.6f, 5f);
        AddLight(root, "Light_Vanity", new Vector3(-2.8f, F + 1.5f, -4.2f), 1.2f, 3f);
        Pendant(root, new Vector3(0.1f, yTop, -4.3f));
        Pendant(root, new Vector3(0f, yTop, -7.0f));
        SetLayer(root, InteriorLayer);
        SetLayer(door, 0);       // the door is seen from the stage too: let the daylight reach it
        SetLayer(aisle, 0);
        SetLayer(shell.Find("NicheBacking"), 0);
        SetLayer(cols.Find("Landing"), 0);
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional && (l.cullingMask & (1 << InteriorLayer)) != 0)
            {
                Undo.RecordObject(l, "Backstage sun mask");
                l.cullingMask &= ~(1 << InteriorLayer);
                report.Add($"sun '{l.name}' no longer lights layer {InteriorLayer}");
            }

        // 7. open the doorway in the Walkable colliders
        var passage = new Bounds(new Vector3((DX0 + DX1) / 2, (F + DY1) / 2, -1.6f), new Vector3(DX1 - DX0 - 0.1f, DY1 - F - 0.2f, 1.4f));
        var walk = GameObject.Find("Walkable");
        if (walk)
            foreach (var col in walk.GetComponentsInChildren<Collider>())
                if (col.enabled && col.bounds.Intersects(passage) && col.transform.parent && col.transform.parent.name == "Walls")
                {
                    Undo.RecordObject(col.gameObject, "Backstage doorway");
                    col.gameObject.SetActive(false);
                    report.Add("doorway: switched off Walkable/" + col.transform.parent.name + "/" + col.name);
                }

        AssetDatabase.SaveAssets();
        EditorUtility.SetDirty(root.gameObject);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        return "Backstage built\n" + string.Join("\n", report);
    }

    // ---------------------------------------------------------------- stage aisle
    /// The stage tiers rise 0.27..0.35 m, at or above the 0.30 m the character controllers step. Along a 1.4 m aisle
    /// from the stage front to the door, every riser over 0.18 m gets an invisible half-height step in front of it.
    static Transform AisleSteps(List<string> report)
    {
        var g = new GameObject("StageAisle").transform;
        const float x0 = -0.35f, x1 = 1.05f, zFrom = 11.6f, zTo = 0.4f, dz = 0.05f;
        var hs = new List<(float z, float h)>();
        for (float z = zFrom; z >= zTo; z -= dz)
        {
            float best = float.NegativeInfinity;
            for (float x = x0; x <= x1 + 1e-3f; x += 0.35f)
                foreach (var hit in Physics.RaycastAll(new Vector3(x, 4.5f, z), Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.collider.GetComponentInParent<CharacterController>() == null && hit.point.y < 2.4f && hit.normal.y > 0.7f)
                        best = Mathf.Max(best, hit.point.y);
            if (!float.IsNegativeInfinity(best)) hs.Add((z, best));
        }
        // median of 5 against collider noise
        var sm = new List<(float z, float h)>();
        for (int i = 0; i < hs.Count; i++)
        {
            var win = new List<float>();
            for (int k = Mathf.Max(0, i - 2); k <= Mathf.Min(hs.Count - 1, i + 2); k++) win.Add(hs[k].h);
            win.Sort();
            sm.Add((hs[i].z, win[win.Count / 2]));
        }
        int n = 0;
        for (int i = 1; i < sm.Count; i++)
        {
            float lo = sm[i - 1].h, hi = sm[i].h, rise = hi - lo;
            if (rise < 0.18f || rise > 0.5f) continue;
            float zr = (sm[i - 1].z + sm[i].z) / 2, top = lo + rise / 2;
            var go = new GameObject("HalfStep_" + n++);
            go.transform.SetParent(g, false);
            go.transform.position = new Vector3((x0 + x1) / 2, top - 0.25f, zr + 0.14f);
            go.AddComponent<BoxCollider>().size = new Vector3(x1 - x0, 0.5f, 0.28f);
            report.Add($"aisle: riser at z {zr:F2} ({lo:F2} -> {hi:F2} m) gets a half step at {top:F2}");
        }
        return g;
    }

    // ---------------------------------------------------------------- niche backing
    const float NR = 8.19f, NCX = 0.05f, NCZ = 6.5f, NY0 = 1.2f, NY1 = 6.6f;   // must match niche_backing.png

    static void NicheBacking(Transform parent)
    {
        var th = new List<float>();
        for (float a = -90f; a <= 90.001f; a += 1f) th.Add(a);
        foreach (float x in new[] { DX0, DX1 }) th.Add(Mathf.Asin((x - NCX) / NR) * Mathf.Rad2Deg);
        th.Sort();
        var ys = new List<float>();
        for (float y = NY0; y <= NY1 + 1e-3f; y += 0.3f) ys.Add(y);
        ys.Add(F); ys.Add(DY1); ys.Add(NY1);
        ys.Sort();
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        int nc = th.Count;
        foreach (float y in ys)
            foreach (float a in th)
            {
                float r = a * Mathf.Deg2Rad;
                verts.Add(new Vector3(NCX + NR * Mathf.Sin(r), y, NCZ - NR * Mathf.Cos(r)));
                uvs.Add(new Vector2((a + 90f) / 180f, (y - NY0) / (NY1 - NY0)));
            }
        for (int j = 0; j + 1 < ys.Count; j++)
            for (int i = 0; i + 1 < nc; i++)
            {
                if (ys[j + 1] - ys[j] < 1e-4f || th[i + 1] - th[i] < 1e-4f) continue;
                Vector3 mid = (verts[j * nc + i] + verts[(j + 1) * nc + i + 1]) / 2;
                if (mid.x > DX0 && mid.x < DX1 && mid.y > F && mid.y < DY1) continue;   // the doorway
                int a0 = j * nc + i, a1 = a0 + 1, b0 = a0 + nc, b1 = b0 + 1;
                tris.AddRange(new[] { a0, a1, b1, a0, b1, b0 });                       // faces the axis (the stage)
            }
        var m = new Mesh { name = "NicheBacking", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        var g = new GameObject("NicheBacking");
        g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = m;
        var mr = g.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mats["NicheBacking"];
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        g.layer = 0;
    }

    // ---------------------------------------------------------------- props
    static void BuildProps(Transform props)
    {
        // vanity with bulb mirror (left wall)
        var v = Slot(props, "PropSlot_Vanity", new Vector3(-3.3f, F, -4.2f), new Vector3(0.6f, 2.3f, 1.6f));
        Box(v, "Top", new Vector3(-3.3f, F + 0.76f, -4.2f), new Vector3(0.55f, 0.05f, 1.5f), "Wood", false);
        foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
            Box(v, "Leg", new Vector3(-3.3f + sx * 0.22f, F + 0.37f, -4.2f + sz * 0.68f), new Vector3(0.05f, 0.74f, 0.05f), "Wood", false);
        Box(v, "Drawer", new Vector3(-3.3f, F + 0.66f, -4.2f), new Vector3(0.5f, 0.14f, 1.4f), "Wood", false);
        Box(v, "MirrorFrame", new Vector3(-3.57f, F + 1.45f, -4.2f), new Vector3(0.04f, 0.95f, 1.2f), "Trim", false);
        Box(v, "Mirror", new Vector3(-3.545f, F + 1.45f, -4.2f), new Vector3(0.01f, 0.8f, 1.05f), "Mirror", false);
        for (int i = 0; i < 6; i++)
        {
            float t = i / 5f;
            Sphere(v, "Bulb", new Vector3(-3.53f, F + 1.92f, -4.75f + t * 1.1f), 0.07f, "Bulb");
            if (i == 0 || i == 5) for (int k = 1; k < 4; k++) Sphere(v, "Bulb", new Vector3(-3.53f, F + 1.92f - k * 0.24f, -4.75f + t * 1.1f), 0.07f, "Bulb");
        }
        // the bandmaster's cap on the table
        Cyl(v, "CapCrown", new Vector3(-3.25f, F + 0.86f, -3.75f), new Vector3(0.22f, 0.07f, 0.22f), "Navy");
        Cyl(v, "CapPeak", new Vector3(-3.25f, F + 0.795f, -3.75f), new Vector3(0.26f, 0.006f, 0.26f), "Leather");
        Cyl(v, "CapBand", new Vector3(-3.25f, F + 0.81f, -3.75f), new Vector3(0.225f, 0.02f, 0.225f), "Gold");
        var st = Slot(props, "PropSlot_Stool", new Vector3(-2.75f, F, -4.2f), new Vector3(0.45f, 0.5f, 0.45f));
        Cyl(st, "Seat", new Vector3(-2.75f, F + 0.46f, -4.2f), new Vector3(0.42f, 0.04f, 0.42f), "Velvet");
        Cyl(st, "Post", new Vector3(-2.75f, F + 0.22f, -4.2f), new Vector3(0.06f, 0.22f, 0.06f), "Brass");

        // costume rack (right side)
        var r = Slot(props, "PropSlot_CostumeRack", new Vector3(2.95f, F, -4.4f), new Vector3(0.6f, 1.9f, 2.2f));
        foreach (float z in new[] { -3.4f, -5.4f })
        {
            Cyl(r, "Upright", new Vector3(2.95f, F + 0.9f, z), new Vector3(0.04f, 0.9f, 0.04f), "Brass");
            Box(r, "Foot", new Vector3(2.95f, F + 0.02f, z), new Vector3(0.5f, 0.04f, 0.06f), "Brass");
        }
        var bar = Cyl(r, "Bar", new Vector3(2.95f, F + 1.78f, -4.4f), new Vector3(0.03f, 1.0f, 0.03f), "Brass");
        bar.transform.rotation = Quaternion.Euler(90, 0, 0);
        string[] coats = { "Red", "Navy", "Red", "Cream", "Navy" };
        for (int i = 0; i < coats.Length; i++)
        {
            float z = -3.65f - i * 0.37f;
            Box(r, "Coat_" + coats[i], new Vector3(2.95f, F + 1.25f, z), new Vector3(0.5f, 1.0f, 0.1f), coats[i], false);
            Box(r, "Shoulders", new Vector3(2.95f, F + 1.73f, z), new Vector3(0.44f, 0.04f, 0.04f), "Wood", false);
            if (coats[i] != "Cream") Box(r, "Braid", new Vector3(2.95f, F + 1.5f, z + 0.052f), new Vector3(0.36f, 0.04f, 0.005f), "Gold", false);
        }

        // steamer trunk (back right)
        var t2 = Slot(props, "PropSlot_Trunk", new Vector3(2.7f, F, -7.6f), new Vector3(1.0f, 0.62f, 0.6f));
        Box(t2, "Body", new Vector3(2.7f, F + 0.3f, -7.6f), new Vector3(1.0f, 0.6f, 0.58f), "Leather", false);
        foreach (float x in new[] { 2.35f, 3.05f }) Box(t2, "Band", new Vector3(x, F + 0.3f, -7.6f), new Vector3(0.05f, 0.62f, 0.6f), "Brass", false);

        // chaise along the back wall
        var s = Slot(props, "PropSlot_Chaise", new Vector3(0f, F, -7.75f), new Vector3(2.1f, 0.9f, 0.8f));
        Box(s, "Seat", new Vector3(0f, F + 0.3f, -7.7f), new Vector3(2.0f, 0.2f, 0.7f), "Velvet", false);
        Box(s, "Back", new Vector3(0f, F + 0.6f, -8.02f), new Vector3(2.0f, 0.6f, 0.14f), "Velvet", false);
        foreach (float x in new[] { -1.0f, 1.0f }) Box(s, "Arm", new Vector3(x, F + 0.45f, -7.7f), new Vector3(0.12f, 0.35f, 0.7f), "Velvet", false);
        Box(s, "Base", new Vector3(0f, F + 0.1f, -7.7f), new Vector3(1.9f, 0.2f, 0.6f), "Wood", false);

        // instrument cases (back left)
        var ic = Slot(props, "PropSlot_InstrumentCases", new Vector3(-2.6f, F, -7.55f), new Vector3(1.2f, 1.1f, 0.7f));
        Box(ic, "TubaCase", new Vector3(-2.75f, F + 0.5f, -7.6f), new Vector3(0.75f, 1.0f, 0.55f), "Leather", false);
        Box(ic, "TrumpetCase", new Vector3(-2.2f, F + 0.13f, -7.45f), new Vector3(0.62f, 0.26f, 0.28f), "Navy", false);
        Box(ic, "Latch", new Vector3(-2.75f, F + 0.75f, -7.32f), new Vector3(0.12f, 0.04f, 0.01f), "Brass", false);

        // music stand with a sheet
        var ms = Slot(props, "PropSlot_MusicStand", new Vector3(1.1f, F, -5.7f), new Vector3(0.6f, 1.3f, 0.5f));
        Cyl(ms, "Pole", new Vector3(1.1f, F + 0.6f, -5.7f), new Vector3(0.025f, 0.6f, 0.025f), "Iron");
        Cyl(ms, "Base", new Vector3(1.1f, F + 0.01f, -5.7f), new Vector3(0.45f, 0.01f, 0.45f), "Iron");
        var desk = Box(ms, "Desk", new Vector3(1.1f, F + 1.25f, -5.65f), new Vector3(0.5f, 0.36f, 0.015f), "Iron", false);
        desk.transform.rotation = Quaternion.Euler(-20, 0, 0);
        var sheet = Box(ms, "Sheet", new Vector3(1.1f, F + 1.27f, -5.64f), new Vector3(0.42f, 0.3f, 0.004f), "Paper", false);
        sheet.transform.rotation = Quaternion.Euler(-20, 0, 0);

        // rug and framed posters
        var rug = Slot(props, "PropSlot_Rug", new Vector3(0.1f, F, -4.8f), Vector3.zero);
        Quad(rug, "Rug", new Vector3(0.1f, F + 0.006f, -4.8f), Vector3.right, Vector3.forward, 2.8f, 2.0f, "Rug", 2.8f, true, 2.0f);
        var pz = Slot(props, "PropSlot_Posters", new Vector3(0f, F + 1.9f, -8.1f), Vector3.zero);
        foreach (var (pos, nrm, colr) in new[] {
            (new Vector3(-1.9f, F + 1.85f, RZ0 + 0.03f), Vector3.forward, "Red"),
            (new Vector3(1.9f, F + 1.85f, RZ0 + 0.03f), Vector3.forward, "Navy"),
            (new Vector3(RX1 - 0.03f, F + 1.95f, -6.6f), Vector3.left, "Cream") })
        {
            Vector3 right = Vector3.Cross(Vector3.up, nrm);
            Box(pz, "Frame", pos, Abs(right) * 0.7f + Vector3.up * 0.95f + Abs(nrm) * 0.03f, "Gold", false);
            Box(pz, "Poster", pos + nrm * 0.016f, Abs(right) * 0.6f + Vector3.up * 0.85f + Abs(nrm) * 0.005f, colr, false);
        }
    }

    // ---------------------------------------------------------------- materials / textures
    static void MakeMaterials()
    {
        Lit("Plaster", WallOutside * 0.95f, 0.15f);
        Lit("Stone", new Color(0.62f, 0.62f, 0.6f), 0.1f);
        Unlit("WallOutside", WallOutside);
        var nbPath = Dir + "/Textures/niche_backing.png";
        if (AssetImporter.GetAtPath(nbPath) is TextureImporter nbi && (nbi.maxTextureSize != 4096 || nbi.wrapMode != TextureWrapMode.Clamp))
        { nbi.maxTextureSize = 4096; nbi.wrapMode = TextureWrapMode.Clamp; nbi.SaveAndReimport(); }
        var nb = Unlit("NicheBacking", Color.white);
        nb.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Textures/niche_backing.png"));
        Lit("DoorPaint", DoorPaint, 0.35f);
        Lit("DoorPanel", DoorPaint * 0.93f, 0.35f);
        Lit("Planks", Color.white, 0.45f, Tex("planks", 512, Planks));
        Lit("Wallpaper", Color.white, 0.1f, Tex("wallpaper", 256, Wallpaper));
        Lit("Rug", Color.white, 0.05f, Tex("rug", 256, Rug));
        Lit("Ceiling", new Color(0.93f, 0.9f, 0.84f), 0.05f);
        Lit("Wainscot", Color.white, 0.4f, Tex("wainscot", 256, Wainscot));
        Lit("Wood", new Color(0.30f, 0.18f, 0.10f), 0.5f);
        Lit("Trim", new Color(0.86f, 0.82f, 0.72f), 0.3f);
        Lit("Brass", new Color(0.78f, 0.6f, 0.28f), 0.75f, null, 1f);
        Lit("Gold", new Color(0.85f, 0.68f, 0.25f), 0.7f, null, 1f);
        Lit("Iron", new Color(0.12f, 0.12f, 0.13f), 0.5f, null, 0.8f);
        Lit("Mirror", new Color(0.55f, 0.6f, 0.62f), 0.97f, null, 1f);
        Lit("Velvet", new Color(0.18f, 0.32f, 0.22f), 0.15f);
        Lit("Leather", new Color(0.33f, 0.18f, 0.09f), 0.35f);
        Lit("Red", new Color(0.62f, 0.08f, 0.08f), 0.2f);
        Lit("Navy", new Color(0.08f, 0.11f, 0.25f), 0.2f);
        Lit("Cream", new Color(0.92f, 0.88f, 0.78f), 0.2f);
        Lit("Paper", new Color(0.95f, 0.93f, 0.86f), 0.05f);
        var bulb = Lit("Bulb", new Color(1f, 0.92f, 0.75f), 0.5f);
        bulb.EnableKeyword("_EMISSION");
        bulb.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.6f) * 2.2f);
        bulb.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
    }

    static Material Lit(string n, Color col, float smooth, Texture2D tex = null, float metal = 0f)
    {
        var m = Mat(n, "Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", col);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        if (tex) m.SetTexture("_BaseMap", tex);
        return m;
    }

    static Material Unlit(string n, Color col)
    {
        var m = Mat(n, "Universal Render Pipeline/Unlit");
        m.SetColor("_BaseColor", col);
        return m;
    }

    static Material Mat(string n, string shader)
    {
        string path = $"{Dir}/Materials/{n}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
        else m.shader = Shader.Find(shader);
        EditorUtility.SetDirty(m);
        mats[n] = m;
        return m;
    }

    delegate Color PixelFn(int x, int y, int size);

    static Texture2D Tex(string n, int size, PixelFn fn)
    {
        string path = $"{Dir}/Textures/{n}.png";
        var t = new Texture2D(size, size, TextureFormat.RGB24, false);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) t.SetPixel(x, y, fn(x, y, size));
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = TextureWrapMode.Repeat; imp.mipmapEnabled = true; imp.maxTextureSize = size;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static float Hash(int a, int b) { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return (h & 0xffffff) / (float)0xffffff; }

    // 512 px = 2 m of floor: 8 boards across, staggered joints, grain
    static Color Planks(int x, int y, int s)
    {
        int board = x / (s / 8);
        int off = (int)(Hash(board, 7) * s);
        int len = s / 2, seg = ((y + off) % s) / len;
        float tone = 0.8f + 0.35f * Hash(board, seg);
        float grain = Mathf.PerlinNoise(x * 0.9f / s * 40f + board * 13f, y * 0.04f) * 0.25f + Mathf.PerlinNoise(x * 0.3f, y * 0.01f) * 0.1f;
        bool gap = x % (s / 8) < 2 || (y + off) % len < 2;
        var baseC = new Color(0.42f, 0.27f, 0.15f) * (tone - grain);
        return gap ? baseC * 0.45f : baseC;
    }

    // 256 px = 0.6 m: cream stripes with a small diamond motif
    static Color Wallpaper(int x, int y, int s)
    {
        var a = new Color(0.86f, 0.80f, 0.64f); var b = new Color(0.74f, 0.66f, 0.48f);
        float u = (x % 64) / 64f;
        bool stripe = u > 0.44f && u < 0.56f;
        int cx = (x % 64) - 32, cy = (y % 64) - 32;
        bool diamond = Mathf.Abs(cx) + Mathf.Abs(cy) < 10 && Mathf.Abs(cx) + Mathf.Abs(cy) > 6;
        float n = Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 0.06f;
        return (stripe ? Color.Lerp(a, b, 0.5f) : diamond ? b : a) * (1f - n);
    }

    static Color Wainscot(int x, int y, int s)
    {
        var w = new Color(0.25f, 0.15f, 0.08f);
        int px = x % 128, py = y;
        bool frame = px < 14 || px > 114 || py < 22 || py > 234;
        bool bevel = !frame && (px < 20 || px > 108 || py < 28 || py > 228);
        float grain = Mathf.PerlinNoise(x * 0.02f, y * 0.4f) * 0.2f;
        return w * (frame ? 1.0f : bevel ? 0.7f : 1.15f) * (1f - grain);
    }

    static Color Rug(int x, int y, int s)
    {
        float u = x / (float)s, v = y / (float)s;
        float edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
        var red = new Color(0.45f, 0.06f, 0.07f); var gold = new Color(0.72f, 0.55f, 0.22f); var navy = new Color(0.08f, 0.1f, 0.22f);
        if (edge < 0.04f) return navy;
        if (edge < 0.06f) return gold;
        if (edge < 0.12f) return ((x / 8 + y / 8) % 2 == 0) ? red * 0.8f : navy;
        float r = Mathf.Abs(u - 0.5f) + Mathf.Abs(v - 0.5f);
        if (r < 0.18f && r > 0.14f) return gold;
        return red * (0.9f + 0.1f * Mathf.PerlinNoise(x * 0.1f, y * 0.1f));
    }

    // ---------------------------------------------------------------- geometry helpers
    static Transform Group(string n, Transform parent = null)
    {
        var t = new GameObject(n).transform;
        t.SetParent(parent ? parent : root, false);
        return t;
    }

    static Transform Slot(Transform parent, string n, Vector3 pos, Vector3 colliderSize)
    {
        var t = new GameObject(n).transform;
        t.SetParent(parent, false);
        t.position = pos;
        if (colliderSize != Vector3.zero)
        {
            var bc = t.gameObject.AddComponent<BoxCollider>();
            bc.size = colliderSize; bc.center = Vector3.up * colliderSize.y / 2;
        }
        return t;
    }

    static GameObject Box(Transform parent, string n, Vector3 pos, Vector3 size, string mat, bool keepCollider = false, bool collider = false)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = n;
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        g.transform.localScale = size;
        if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
        g.GetComponent<MeshRenderer>().sharedMaterial = mats[mat];
        g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    static GameObject Cyl(Transform parent, string n, Vector3 pos, Vector3 scale, string mat) => Prim(PrimitiveType.Cylinder, parent, n, pos, scale, mat);
    static GameObject Sphere(Transform parent, string n, Vector3 pos, float dia, string mat) => Prim(PrimitiveType.Sphere, parent, n, pos, Vector3.one * dia, mat);

    static GameObject Prim(PrimitiveType type, Transform parent, string n, Vector3 pos, Vector3 scale, string mat)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = n;
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        g.transform.localScale = scale;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.GetComponent<MeshRenderer>().sharedMaterial = mats[mat];
        g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    /// One-sided quad facing `right x up`, UVs in metres / uvSize (so textures keep their real-world size).
    static GameObject Quad(Transform parent, string n, Vector3 centre, Vector3 right, Vector3 up, float w, float h, string mat, float uvSize, bool lit, float uvSizeV = -1)
    {
        if (uvSizeV < 0) uvSizeV = uvSize;
        var g = new GameObject(n);
        g.transform.SetParent(parent, false);
        var m = new Mesh { name = n };
        Vector3 r = right.normalized * w / 2, u = up.normalized * h / 2;
        m.vertices = new[] { centre - r - u, centre + r - u, centre + r + u, centre - r + u };
        m.uv = new[] { new Vector2(0, 0), new Vector2(w / uvSize, 0), new Vector2(w / uvSize, h / uvSizeV), new Vector2(0, h / uvSizeV) };
        Vector3 nrm = Vector3.Cross(up, right).normalized;   // faces the viewer for (right, up) as seen from the front
        m.normals = new[] { nrm, nrm, nrm, nrm };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateBounds();
        m.RecalculateTangents();
        g.AddComponent<MeshFilter>().sharedMesh = m;
        var mr = g.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mats[mat];
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    static void Col(Transform parent, string n, Vector3 centre, Vector3 size)
    {
        var g = new GameObject(n);
        g.transform.SetParent(parent, false);
        g.transform.position = centre;
        g.AddComponent<BoxCollider>().size = size;
    }

    static void AddLight(Transform parent, string n, Vector3 pos, float intensity, float range)
    {
        var g = new GameObject(n);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        var l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.8f, 0.58f);
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
    }

    static void Pendant(Transform parent, Vector3 ceiling)
    {
        var g = Group("Pendant", parent);
        Cyl(g, "Cord", ceiling + Vector3.down * 0.25f, new Vector3(0.015f, 0.25f, 0.015f), "Iron");
        Sphere(g, "Globe", ceiling + Vector3.down * 0.6f, 0.3f, "Bulb");
        Cyl(g, "Cap", ceiling + Vector3.down * 0.47f, new Vector3(0.14f, 0.03f, 0.14f), "Brass");
    }

    static void SetLayer(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform c in t) SetLayer(c, layer);
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
