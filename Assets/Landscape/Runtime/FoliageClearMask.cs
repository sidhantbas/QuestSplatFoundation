// A "no grass here" map for FoliageField: a grid of cells over a world-space rectangle (XZ). 1 = keep clear.
// The Oia village builder fills it from the paved ground, so grass and flowers never grow through the paving or houses.
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class FoliageClearMask : MonoBehaviour
{
    public static readonly List<FoliageClearMask> Active = new List<FoliageClearMask>();

    public Rect area;                 // world XZ: x = min X, y = min Z, width, height
    public float cell = 1f;           // metres per cell
    public int cols, rows;
    [HideInInspector] public byte[] cells;

    void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    public bool Blocks(float x, float z)
    {
        if (cells == null || !area.Contains(new Vector2(x, z))) return false;
        int c = Mathf.Clamp((int)((x - area.x) / cell), 0, cols - 1), r = Mathf.Clamp((int)((z - area.y) / cell), 0, rows - 1);
        return cells[r * cols + c] != 0;
    }

    public static bool AnyBlocks(float x, float z)
    {
        for (int i = 0; i < Active.Count; i++) if (Active[i] && Active[i].Blocks(x, z)) return true;
        return false;
    }
}
