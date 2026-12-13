// Procedural low-poly vegetation meshes for Landscape/Foliage (vertex colour rgb = albedo, a = wind bend).
// All in metres, origin at the root. Solid geometry (no alpha cut-outs), sized for Quest:
//   grass tuft ~40 tris, wildflower clump ~60, bush ~320-380, cypress ~300, round tree ~700.
using System.Collections.Generic;
using UnityEngine;

public static class FoliageMeshes
{
    class B
    {
        public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>();
        public List<Color> c = new List<Color>(); public List<int> t = new List<int>();
        public int V(Vector3 p, Vector3 nn, Color col) { v.Add(p); n.Add(nn); c.Add(col); return v.Count - 1; }
        public void T(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }
        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }
    }

    static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
    static Color Lerp(Color a, Color b, float t) => Color.Lerp(a, b, t);
    static float Hash(Vector3 p) { float h = Mathf.Sin(Vector3.Dot(p, new Vector3(12.9898f, 78.233f, 37.719f))) * 43758.5453f; return h - Mathf.Floor(h); }
    static float Noise3(Vector3 p, float f)
    {
        p *= f;
        return (Mathf.PerlinNoise(p.x + 11.3f, p.y + 7.1f) + Mathf.PerlinNoise(p.y + 3.7f, p.z + 19.4f) + Mathf.PerlinNoise(p.z + 5.9f, p.x + 2.3f)) / 3f;
    }

    // one blade: 2 segments, curved outward; colours root -> tip
    static void Blade(B b, System.Random r, Vector3 root, Vector2 dir, float h, float w, float lean, Color c0, Color c1, Color c2)
    {
        var d3 = new Vector3(dir.x, 0, dir.y);
        var side = Vector3.Cross(Vector3.up, d3).normalized;
        float tw = R(r, -0.6f, 0.6f); side = (side + d3 * tw).normalized;
        var mid = root + d3 * lean * h * 0.3f + Vector3.up * h * 0.55f;
        var tip = root + d3 * lean * h + Vector3.up * h * (1f - lean * 0.3f);
        var nn = Vector3.Cross(side, (tip - root).normalized).normalized; if (nn.y < 0) nn = -nn;
        c0.a = 0f; c1.a = 0.5f; c2.a = 1f;
        int a0 = b.V(root - side * w, nn, c0), a1 = b.V(root + side * w, nn, c0);
        int m0 = b.V(mid - side * w * 0.7f, nn, c1), m1 = b.V(mid + side * w * 0.7f, nn, c1);
        int tp = b.V(tip, nn, c2);
        b.T(a0, m0, a1); b.T(a1, m0, m1); b.T(m0, tp, m1);
    }

    public static Mesh GrassTuft(int seed)
    {
        var r = new System.Random(seed); var b = new B();
        int blades = 13;
        for (int i = 0; i < blades; i++)
        {
            float a = (i + R(r, -0.3f, 0.3f)) / blades * Mathf.PI * 2f;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var root = new Vector3(dir.x, 0, dir.y) * R(r, 0f, 0.06f);
            bool dry = r.NextDouble() < 0.18;
            var c0 = new Color(0.13f, 0.20f, 0.07f);
            var c1 = dry ? new Color(0.42f, 0.42f, 0.20f) : Lerp(new Color(0.26f, 0.38f, 0.12f), new Color(0.32f, 0.42f, 0.14f), R(r, 0, 1));
            var c2 = dry ? new Color(0.66f, 0.60f, 0.34f) : Lerp(new Color(0.44f, 0.54f, 0.20f), new Color(0.56f, 0.60f, 0.26f), R(r, 0, 1));
            Blade(b, r, root, dir, R(r, 0.22f, 0.5f), R(r, 0.009f, 0.015f), R(r, 0.2f, 0.6f), c0, c1, c2);
        }
        return b.Build($"grass_tuft_{seed}");
    }

    public static Mesh Wildflower(int seed, Color petal, Color centre)
    {
        var r = new System.Random(seed); var b = new B();
        var g0 = new Color(0.13f, 0.20f, 0.07f); var g1 = new Color(0.25f, 0.36f, 0.12f); var g2 = new Color(0.36f, 0.46f, 0.16f);
        for (int i = 0; i < 5; i++)   // leaves
        {
            float a = R(r, 0, Mathf.PI * 2f); var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Blade(b, r, Vector3.zero, dir, R(r, 0.12f, 0.22f), 0.02f, R(r, 0.4f, 0.7f), g0, g1, g2);
        }
        int stems = 3;
        for (int s = 0; s < stems; s++)
        {
            float a = R(r, 0, Mathf.PI * 2f); var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var root = new Vector3(dir.x, 0, dir.y) * R(r, 0f, 0.05f);
            float h = R(r, 0.32f, 0.55f), lean = R(r, 0.05f, 0.25f);
            Blade(b, r, root, dir, h, 0.006f, lean, g0, g1, g2);
            var d3 = new Vector3(dir.x, 0, dir.y);
            var head = root + d3 * lean * h + Vector3.up * h * (1f - lean * 0.3f);
            var up = (Vector3.up + d3 * 0.5f).normalized;
            var t1 = Vector3.Cross(up, Vector3.forward).sqrMagnitude > 0.01f ? Vector3.Cross(up, Vector3.forward).normalized : Vector3.right;
            var t2 = Vector3.Cross(up, t1);
            float rad = R(r, 0.028f, 0.045f);
            var cc = centre; cc.a = 1f; var pc = petal; pc.a = 1f;
            int ci = b.V(head + up * 0.004f, up, cc);
            int k = 10; var rim = new int[k];
            for (int j = 0; j < k; j++)
            {
                float aa = j / (float)k * Mathf.PI * 2f, rr = (j % 2 == 0) ? rad : rad * 0.45f;
                var col = Lerp(pc, pc * 0.85f, R(r, 0, 1)); col.a = 1f;
                rim[j] = b.V(head + (t1 * Mathf.Cos(aa) + t2 * Mathf.Sin(aa)) * rr - up * 0.004f, up, col);
            }
            for (int j = 0; j < k; j++) b.T(ci, rim[(j + 1) % k], rim[j]);
        }
        return b.Build($"wildflower_{seed}");
    }

    // icosphere, subdivided `sub` times
    static (List<Vector3> v, List<int> t) Ico(int sub)
    {
        float p = (1f + Mathf.Sqrt(5f)) / 2f;
        var v = new List<Vector3> { new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0), new Vector3(0, -1, p), new Vector3(0, 1, p),
                                    new Vector3(0, -1, -p), new Vector3(0, 1, -p), new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1) };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
        var t = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        for (int s = 0; s < sub; s++)
        {
            var cache = new Dictionary<long, int>(); var nt = new List<int>();
            int Mid(int a, int b) { long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; if (cache.TryGetValue(key, out int m)) return m; v.Add(((v[a] + v[b]) * 0.5f).normalized); cache[key] = v.Count - 1; return v.Count - 1; }
            for (int i = 0; i < t.Count; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            t = nt;
        }
        return (v, t);
    }

    // a lumpy foliage blob: displaced icosphere, darker underneath and inside, lighter on top
    static void Blob(B b, Vector3 centre, Vector3 radii, int sub, float lump, Color dark, Color light, float bendBase, float bendTop, float yMax, System.Random r)
    {
        var (v, t) = Ico(sub);
        int o = b.v.Count; float seedOff = R(r, 0, 100);
        foreach (var d in v)
        {
            float nz = Noise3(d + Vector3.one * seedOff, 2.2f);
            var p = centre + Vector3.Scale(d, radii) * (1f + (nz - 0.5f) * 2f * lump);
            float up01 = d.y * 0.5f + 0.5f;
            var col = Lerp(dark, light, Mathf.Clamp01(up01 * 0.8f + (nz - 0.5f) * 0.8f + 0.1f));
            col.a = Mathf.Lerp(bendBase, bendTop, Mathf.Clamp01(p.y / Mathf.Max(yMax, 0.01f)));
            b.V(p, Vector3.Scale(d, new Vector3(1f / radii.x, 1f / radii.y, 1f / radii.z)).normalized, col);
        }
        for (int i = 0; i < t.Count; i += 3) b.T(o + t[i], o + t[i + 2], o + t[i + 1]);
    }

    public static Mesh Bush(int seed, bool flowering, Color flower)
    {
        var r = new System.Random(seed); var b = new B();
        var dark = new Color(0.07f, 0.13f, 0.05f); var light = new Color(0.25f, 0.37f, 0.12f);
        if (seed % 3 == 1) { dark = new Color(0.08f, 0.12f, 0.06f); light = new Color(0.22f, 0.32f, 0.16f); }   // bluer box/yew
        int blobs = 4; float size = 1f;
        var tops = new List<(Vector3 c, Vector3 rad)>();
        for (int i = 0; i < blobs; i++)
        {
            float a = R(r, 0, Mathf.PI * 2f), d = i == 0 ? 0 : R(r, 0.2f, 0.42f) * size;
            var rad = Vector3.one * R(r, 0.32f, 0.48f) * size; rad.y *= R(r, 0.8f, 1.05f);
            var c = new Vector3(Mathf.Cos(a) * d, rad.y * 0.85f + R(r, 0f, 0.25f) * size, Mathf.Sin(a) * d);
            Blob(b, c, rad, 1, 0.22f, dark, light, 0f, 0.25f, 1.2f * size, r);
            tops.Add((c, rad));
        }
        if (flowering)
        {
            for (int k = 0; k < 28; k++)
            {
                var (c, rad) = tops[r.Next(tops.Count)];
                var d = new Vector3(R(r, -1, 1), R(r, -0.1f, 1), R(r, -1, 1)).normalized;
                var p = c + Vector3.Scale(d, rad) * 1.04f;
                var t1 = Vector3.Cross(d, Vector3.up).sqrMagnitude > 0.01f ? Vector3.Cross(d, Vector3.up).normalized : Vector3.right; var t2 = Vector3.Cross(d, t1);
                float s = R(r, 0.035f, 0.06f); var fc = Lerp(flower, Color.white, R(r, 0f, 0.25f)); fc.a = 0.25f;
                int a0 = b.V(p - t1 * s, d, fc), a1 = b.V(p + t2 * s, d, fc), a2 = b.V(p + t1 * s, d, fc), a3 = b.V(p - t2 * s, d, fc);
                b.T(a0, a1, a2); b.T(a0, a2, a3);
            }
        }
        return b.Build($"bush_{seed}{(flowering ? "_flowering" : "")}");
    }

    // Italian cypress: a lathe spindle with lumpy foliage, ~9 m tall
    public static Mesh Cypress(int seed)
    {
        var r = new System.Random(seed); var b = new B();
        float H = R(r, 8.5f, 10.5f), Rm = R(r, 0.85f, 1.1f);
        var bark = new Color(0.22f, 0.17f, 0.12f); bark.a = 0;
        int seg = 8;
        for (int i = 0; i < seg; i++)   // trunk stub
        {
            float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
            var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
            int p0 = b.V(d0 * 0.16f, d0, bark), p1 = b.V(d1 * 0.16f, d1, bark), p2 = b.V(d1 * 0.12f + Vector3.up * 0.9f, d1, bark), p3 = b.V(d0 * 0.12f + Vector3.up * 0.9f, d0, bark);
            b.T(p0, p2, p1); b.T(p0, p3, p2);
        }
        int rings = 16, segs = 10; float y0 = 0.5f; float off = R(r, 0, 50);
        var dark = new Color(0.05f, 0.10f, 0.04f); var light = new Color(0.16f, 0.25f, 0.09f);
        int start = b.v.Count;
        for (int k = 0; k <= rings; k++)
        {
            float t = k / (float)rings, y = Mathf.Lerp(y0, H, t);
            float prof = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Max(t, 0.02f), 0.75f)), 0.85f) * Rm;
            if (k == rings) prof = 0f;
            for (int s = 0; s < segs; s++)
            {
                float a = s / (float)segs * Mathf.PI * 2f + k * 0.31f;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float nz = Noise3(new Vector3(d.x * 2, t * 6, d.z * 2) + Vector3.one * off, 1.3f);
                var p = d * prof * (0.8f + nz * 0.45f) + Vector3.up * y;
                var col = Lerp(dark, light, Mathf.Clamp01(nz * 1.2f - 0.1f + t * 0.25f)); col.a = t * 0.6f;
                b.V(p, (d + Vector3.up * 0.25f).normalized, col);
            }
        }
        for (int k = 0; k < rings; k++)
            for (int s = 0; s < segs; s++)
            {
                int a = start + k * segs + s, bb = start + k * segs + (s + 1) % segs, c = a + segs, d = bb + segs;
                b.T(a, c, bb); b.T(bb, c, d);
            }
        int bot = b.V(Vector3.up * y0, Vector3.down, dark);
        for (int s = 0; s < segs; s++) b.T(bot, start + s, start + (s + 1) % segs);
        return b.Build($"cypress_{seed}");
    }

    // a rounded broadleaf tree (holm oak / plane): trunk, three limbs, 8 foliage blobs; ~6-8 m
    public static Mesh RoundTree(int seed)
    {
        var r = new System.Random(seed); var b = new B();
        var bark = new Color(0.24f, 0.19f, 0.14f); bark.a = 0;
        void Limb(Vector3 p0, Vector3 p1, float r0, float r1)
        {
            var ax = (p1 - p0).normalized; var u = Vector3.Cross(ax, Vector3.right).sqrMagnitude > 0.01f ? Vector3.Cross(ax, Vector3.right).normalized : Vector3.forward; var w = Vector3.Cross(ax, u);
            int seg = 6;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                var d0 = u * Mathf.Cos(a0) + w * Mathf.Sin(a0); var d1 = u * Mathf.Cos(a1) + w * Mathf.Sin(a1);
                var c0 = bark; c0.a = Mathf.Clamp01(p0.y / 8f) * 0.15f; var c1 = bark; c1.a = Mathf.Clamp01(p1.y / 8f) * 0.15f;
                int q0 = b.V(p0 + d0 * r0, d0, c0), q1 = b.V(p0 + d1 * r0, d1, c0), q2 = b.V(p1 + d1 * r1, d1, c1), q3 = b.V(p1 + d0 * r1, d0, c1);
                b.T(q0, q2, q1); b.T(q0, q3, q2);
            }
        }
        float th = R(r, 2.0f, 2.8f);
        var top = new Vector3(R(r, -0.3f, 0.3f), th, R(r, -0.3f, 0.3f));
        Limb(Vector3.zero, top, 0.26f, 0.18f);
        float cr = R(r, 2.2f, 3.0f), cy = th + R(r, 1.4f, 2.0f);
        for (int i = 0; i < 3; i++)
        {
            float a = i / 3f * Mathf.PI * 2f + R(r, -0.4f, 0.4f);
            Limb(top, top + new Vector3(Mathf.Cos(a) * cr * 0.55f, R(r, 1.2f, 1.8f), Mathf.Sin(a) * cr * 0.55f), 0.15f, 0.07f);
        }
        var dark = new Color(0.06f, 0.11f, 0.04f); var light = new Color(0.22f, 0.33f, 0.11f);
        if (seed % 2 == 0) { dark = new Color(0.07f, 0.12f, 0.05f); light = new Color(0.27f, 0.36f, 0.12f); }
        for (int i = 0; i < 8; i++)
        {
            float a = R(r, 0, Mathf.PI * 2f), d = i == 0 ? 0 : R(r, 0.45f, 1f) * cr;
            float rad = R(r, 1.1f, 1.6f) * (i == 0 ? 1.3f : 1f);
            var c = new Vector3(Mathf.Cos(a) * d, cy + R(r, -0.6f, 0.9f) - d * 0.25f, Mathf.Sin(a) * d) + new Vector3(top.x, 0, top.z);
            Blob(b, c, new Vector3(rad, rad * 0.8f, rad), 1, 0.25f, dark, light, 0.12f, 0.3f, cy + 2.5f, r);
        }
        return b.Build($"round_tree_{seed}");
    }
}
