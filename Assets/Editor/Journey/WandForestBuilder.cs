// Tools ▸ Journey ▸ Build wand forest + player body (open scene). Re-runnable: it deletes and rebuilds its own objects.
//   06_WandForest      a clearing ~30 m behind the meadow spawn: an old wood (the scene's own Tree / Cypress / Bush
//                      meshes, re-placed), a mossy rock where the wand waits, a firefly trail from the spawn to it.
//   Player body        the Guide becomes you: PlayerAvatar + AvatarHandIK, Player.controller, its companion / third-
//                      person control scripts off, a "Body space" next to the camera offset for the hand anchors.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class WandForestBuilder
{
    [MenuItem("Tools/Journey/Build wand forest + player body")]
    public static string Build()
    {
        var j = Object.FindFirstObjectByType<WandJourney>(FindObjectsInactive.Include);
        if (!j || j.path == null || j.path.Length < 2) return "no WandJourney with a path";
        var log = new System.Text.StringBuilder();
        var p0 = j.path[0];
        var back = Quaternion.Euler(0, j.facingYaw, 0) * Vector3.back;
        var right = Vector3.Cross(Vector3.up, back);
        var old = GameObject.Find("06_WandForest"); if (old) Object.DestroyImmediate(old);
        var root = new GameObject("06_WandForest").transform;
        var rng = new System.Random(11);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ---- clearing + rock ----
        var c = Ground(p0 + back * 30f + right * 3f);
        var rockSrc = GameObject.Find("Rocks").transform.Find("Rock 3");
        var rock = Object.Instantiate(rockSrc.gameObject, root); rock.name = "Wand rock";
        rock.transform.SetPositionAndRotation(c - Vector3.up * 0.25f, Quaternion.Euler(0, 35, 0)); rock.transform.localScale = rockSrc.localScale * 0.9f;
        var rb = rock.GetComponentInChildren<Renderer>().bounds;
        var ped = new GameObject("Wand pedestal (rock top)").transform; ped.SetParent(root); ped.position = new Vector3(c.x, rb.max.y, c.z);

        // ---- trees: the clearing's ring, then both sides of the trail ----
        var trees = GameObject.Find("Trees").transform;
        var src = new Dictionary<string, List<Transform>> { { "Tree", new List<Transform>() }, { "Cypress", new List<Transform>() }, { "Bush", new List<Transform>() } };
        foreach (Transform t in trees) foreach (var k in src.Keys) if (t.name == k || t.name.StartsWith(k + " ")) { src[k].Add(t); break; }
        var trailA = p0 + back * 2.5f; var trailB = c;
        var placed = new List<Vector3>();
        int n = 0;
        bool Free(Vector3 q, float trailGap)
        {
            if (DistToSeg(q, trailA, trailB) < trailGap) return false;
            if (Flat(q - c) < 6.5f) return false;
            foreach (var o in placed) if (Flat(o - q) < 2.4f) return false;
            return true;
        }
        void Plant(string kind, Vector3 q, float sMin, float sMax)
        {
            var list = src[kind]; if (list.Count == 0) return;
            var s = list[rng.Next(list.Count)];
            var go = Object.Instantiate(s.gameObject, root); go.name = $"Forest {kind} {n++}";
            go.transform.SetPositionAndRotation(Ground(q) - Vector3.up * 0.1f, Quaternion.Euler(0, R(0, 360), 0));
            go.transform.localScale = s.localScale * R(sMin, sMax);
            placed.Add(q);
        }
        for (int i = 0; i < 260 && n < 34; i++)          // the old wood around the clearing (thicker behind it)
        {
            float a = R(0, 2 * Mathf.PI), d = R(7.5f, 21f);
            var q = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d;
            if (Vector3.Dot(q - c, -back) > 6f && Mathf.Abs(Vector3.Dot(q - c, right)) < 5f) continue;   // keep the way in open
            if (!Free(q, 3.2f)) continue;
            Plant(rng.NextDouble() < 0.6 ? "Tree" : "Cypress", q, 1.2f, 1.9f);
        }
        for (float s = 6f; s < Flat(trailB - trailA) - 6f; s += 3.6f)   // the trail's two edges
            foreach (float side in new[] { -1f, 1f })
            {
                var q = Vector3.Lerp(trailA, trailB, s / Flat(trailB - trailA)) + right * side * R(3.6f, 5.5f) + back * R(-1f, 1f);
                if (!Free(q, 3.2f)) continue;
                Plant(rng.NextDouble() < 0.5 ? "Tree" : "Bush", q, 1.0f, 1.6f);
            }
        int trees_n = n;
        for (int i = 0; i < 200 && n < trees_n + 22; i++)   // undergrowth
        {
            float a = R(0, 2 * Mathf.PI), d = R(4f, 16f);
            var q = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d;
            if (DistToSeg(q, trailA, trailB) < 2.2f || Flat(q - c) < 3.8f) continue;
            Plant("Bush", q, 0.8f, 1.4f);
        }
        log.AppendLine($"forest: {trees_n} trees, {n - trees_n} bushes around {c:F1}");

        // ---- fireflies: along the trail and around the rock (hidden once you fly) ----
        var trail = new GameObject("Firefly trail").transform; trail.SetParent(root);
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/DJSet/Fireflies.mat");
        if (!mat)
        {
            mat = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/DJSet/Flight_motes.mat")); mat.name = "Fireflies";
            mat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.35f, 0.9f));
            AssetDatabase.CreateAsset(mat, "Assets/Materials/DJSet/Fireflies.mat");
        }
        var mid = Vector3.Lerp(trailA, trailB, 0.5f); mid.y = (Ground(trailA).y + trailB.y) * 0.5f + 1.3f;
        Fireflies(trail, "trail", mid, Quaternion.LookRotation(trailB - trailA), new Vector3(3f, 1.6f, Flat(trailB - trailA)), 30f, mat);
        Fireflies(trail, "clearing", ped.position + Vector3.up * 0.8f, Quaternion.identity, new Vector3(7f, 2.5f, 7f), 14f, mat);

        // ---- the player body ----
        var guide = GameObject.Find("05_Characters").transform.Find("Guide");
        if (!guide) guide = GameObject.Find("05_Characters").transform.Find("Player body (guide)");
        guide.name = "Player body (guide)"; guide.gameObject.SetActive(true);
        foreach (var b in guide.GetComponents<Behaviour>())
            if (b is GuideCompanion || b is GuideControl) b.enabled = false;
        var cc = guide.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
        var anim = guide.GetComponent<Animator>();
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Characters/Player/Player.controller");
        anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var ik = guide.GetComponent<AvatarHandIK>() ?? guide.gameObject.AddComponent<AvatarHandIK>();

        var bs = j.xrOrigin.Find("Body space");
        if (!bs) { bs = new GameObject("Body space").transform; bs.SetParent(j.xrOrigin, false); }
        bs.localPosition = j.cameraOffset.localPosition; bs.localRotation = j.cameraOffset.localRotation;

        var pa = j.GetComponent<PlayerAvatar>() ?? j.gameObject.AddComponent<PlayerAvatar>();
        pa.journey = j; pa.xrOrigin = j.xrOrigin; pa.cameraOffset = j.cameraOffset; pa.head = j.head; pa.body = anim; pa.bodySpace = bs;
        var headBone = anim.GetBoneTransform(HumanBodyBones.Head);
        pa.eyeHeight = headBone.position.y - guide.position.y + 0.1f;
        ik.avatar = pa;

        // ---- the journey ----
        j.wandPedestal = ped; j.forestTrail = trail.gameObject; j.bodySpace = bs;
        j.callClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Journey/dj_call_forest.wav");
        j.grabClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Journey/dj_grab_forest.wav");
        j.debugThrottle = -1f; j.debugSteer = Vector2.zero;                 // test overrides off
        foreach (var o in new Object[] { j, pa, ik, anim, guide.gameObject, bs }) EditorUtility.SetDirty(o);
        EditorSceneManager.MarkSceneDirty(j.gameObject.scene);
        log.AppendLine($"player body: eyeHeight {pa.eyeHeight:F2}, controller {anim.runtimeAnimatorController.name}, pedestal {ped.position:F1}");
        return log.ToString();
    }

    static void Fireflies(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 box, float rate, Material mat)
    {
        var go = new GameObject("fireflies " + name); go.transform.SetParent(parent); go.transform.SetPositionAndRotation(pos, rot);
        var ps = go.AddComponent<ParticleSystem>();
        var m = ps.main; m.loop = true; m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f); m.startSpeed = 0.05f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f); m.maxParticles = (int)(rate * 6); m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.4f), new Color(0.75f, 1f, 0.45f)); m.prewarm = true;
        var e = ps.emission; e.rateOverTime = rate;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
        var nz = ps.noise; nz.enabled = true; nz.strength = 0.35f; nz.frequency = 0.4f; nz.scrollSpeed = 0.2f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                                          new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.3f, 0.5f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
        col.color = g;   // they blink
        var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
    }

    static Vector3 Ground(Vector3 q)
    {
        bool any = false; var best = q; best.y = float.NegativeInfinity;
        foreach (var h in Physics.RaycastAll(q + Vector3.up * 40f, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
            if (h.collider.name.StartsWith("hill_tile") && h.point.y > best.y) { best = h.point; any = true; }
        return any ? best : q;
    }
    static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }
    static float DistToSeg(Vector3 p, Vector3 a, Vector3 b)
    {
        p.y = a.y = b.y = 0; var ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
        return Vector3.Distance(p, a + ab * t);
    }
}
