// Builds the invisible walkable collision geometry for the temple and the XR locomotion rig.
//   Tools > Walkable > Build colliders      reads Assets/Walkable/walkable_geometry.json (made by
//                                           /Users/sid/SplatData/temple/scripts/walkable_geometry.py from the splat)
//                                           and replaces the "Walkable" root in the open scene:
//                                             Floors   one MeshCollider (height field of the splat floors: colonnades,
//                                                      their stairs, stage, niche, stage-front wall; risers vertical)
//                                             Columns  CapsuleColliders at the 24 detected colonnade columns
//                                             Walls    BoxColliders: piers, wall faces, railings, the niche back wall
//                                           MeshRenderers are disabled (invisible); WalkableDebugView toggles them.
//   Tools > Walkable > Set up locomotion    CharacterController + XRI 3.7 locomotion on "XR Origin (VR)":
//                                           LocomotionMediator, XRBodyTransformer, ContinuousMoveProvider (left stick,
//                                           WASD in the Editor), SnapTurnProvider (right stick), ContinuousTurnProvider
//                                           (disabled alternative), GravityProvider.
//   Tools > Walkable > Toggle debug view    show / hide the colliders as a translucent overlay
//   Tools > Walkable > Verify               raycasts vs the splat floor heights, riser vs step offset, column blocking
// CLI: unity command script eval 'return WalkableBuilder.Build();'   (also SetupLocomotion(), Verify(), WalkTest())
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

public static class WalkableBuilder
{
    [System.Serializable]
    class Geo
    {
        public float[] floor_vertices;
        public int[] floor_triangles;
        public float[] column_x, column_z, column_r, column_floor;
        public float[] box_x0, box_x1, box_z0, box_z1, box_y0, box_y1;
        public float[] check_xyz, stair_check_xyz;
        public float max_riser_m;
    }

    const string Dir = "Assets/Walkable";
    const string JsonPath = Dir + "/walkable_geometry.json";
    const string GenDir = Dir + "/Generated";
    const float ColumnHeight = 7.0f;   // shaft + base + capital, metres above the column's floor
    public const float StepOffset = 0.30f;

    [MenuItem("Tools/Walkable/Build colliders")]
    static void BuildMenu() => Debug.Log(Build());

    [MenuItem("Tools/Walkable/Set up locomotion")]
    static void LocoMenu() => Debug.Log(SetupLocomotion());

    [MenuItem("Tools/Walkable/Toggle debug view")]
    static void ToggleMenu() => Debug.Log(ToggleDebug());

    [MenuItem("Tools/Walkable/Verify")]
    static void VerifyMenu() => Debug.Log(Verify());

    static Geo Load() => JsonUtility.FromJson<Geo>(File.ReadAllText(JsonPath));

    static Material DebugMaterial(string name, Color c)
    {
        Directory.CreateDirectory(GenDir);
        string path = $"{GenDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", c);
        mat.SetFloat("_Surface", 1);          // transparent
        mat.SetFloat("_Blend", 0);            // alpha
        mat.SetFloat("_Cull", (float)CullMode.Off);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent + 100;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static string Build()
    {
        var geo = Load();
        var log = new StringBuilder();
        var scene = EditorSceneManager.GetActiveScene();
        var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Walkable");
        bool show = old && old.TryGetComponent(out WalkableDebugView dv) && dv.ShowColliders;
        if (old) Object.DestroyImmediate(old);
        var root = new GameObject("Walkable");
        var view = root.AddComponent<WalkableDebugView>();

        var floorMat = DebugMaterial("WalkableFloor", new Color(0.1f, 1f, 0.3f, 0.35f));
        var wallMat = DebugMaterial("WalkableWall", new Color(1f, 0.15f, 0.1f, 0.45f));
        var colMat = DebugMaterial("WalkableColumn", new Color(1f, 0.6f, 0.0f, 0.5f));

        // floor mesh (saved as an asset so the scene references it instead of embedding it)
        int nv = geo.floor_vertices.Length / 3;
        var verts = new Vector3[nv];
        for (int i = 0; i < nv; i++)
            verts[i] = new Vector3(geo.floor_vertices[3 * i], geo.floor_vertices[3 * i + 1], geo.floor_vertices[3 * i + 2]);
        var mesh = new Mesh { name = "WalkableFloor", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = verts;
        mesh.triangles = geo.floor_triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        Directory.CreateDirectory(GenDir);
        string meshPath = $"{GenDir}/WalkableFloor.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (existing != null) { EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
        else AssetDatabase.CreateAsset(mesh, meshPath);
        var floors = new GameObject("Floors");
        floors.transform.SetParent(root.transform, false);
        floors.AddComponent<MeshFilter>().sharedMesh = mesh;
        floors.AddComponent<MeshRenderer>().sharedMaterial = floorMat;
        var mc = floors.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;
        log.AppendLine($"Floors: {nv} vertices, {geo.floor_triangles.Length / 3} triangles");

        var cols = new GameObject("Columns");
        cols.transform.SetParent(root.transform, false);
        for (int i = 0; i < geo.column_x.Length; i++)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            c.name = $"column_{i:00}";
            c.transform.SetParent(cols.transform, false);
            float r = geo.column_r[i], y0 = geo.column_floor[i] - 0.3f, h = ColumnHeight + 0.3f;
            c.transform.localPosition = new Vector3(geo.column_x[i], y0 + h / 2, geo.column_z[i]);
            c.transform.localScale = new Vector3(2 * r, h / 2, 2 * r);   // primitive capsule: radius 0.5, height 2
            c.GetComponent<MeshRenderer>().sharedMaterial = colMat;
        }
        log.AppendLine($"Columns: {geo.column_x.Length} capsules");

        var walls = new GameObject("Walls");
        walls.transform.SetParent(root.transform, false);
        for (int i = 0; i < geo.box_x0.Length; i++)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = $"wall_{i:000}";
            b.transform.SetParent(walls.transform, false);
            var size = new Vector3(geo.box_x1[i] - geo.box_x0[i], geo.box_y1[i] - geo.box_y0[i], geo.box_z1[i] - geo.box_z0[i]);
            var centre = new Vector3(geo.box_x0[i] + geo.box_x1[i], geo.box_y0[i] + geo.box_y1[i], geo.box_z0[i] + geo.box_z1[i]) / 2;
            b.transform.localPosition = centre;
            b.transform.localScale = new Vector3(Mathf.Max(size.x, 0.15f), size.y, Mathf.Max(size.z, 0.15f));
            b.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
        }
        log.AppendLine($"Walls: {geo.box_x0.Length} boxes");

        foreach (var col in root.GetComponentsInChildren<Collider>()) col.gameObject.isStatic = true;
        view.ShowColliders = show;
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        log.AppendLine($"debug view: {(show ? "on" : "off")}");
        return log.ToString();
    }

    public static string ToggleDebug()
    {
        var root = GameObject.Find("Walkable");
        if (!root) return "No Walkable root: run Tools > Walkable > Build colliders first.";
        var v = root.GetComponent<WalkableDebugView>();
        v.ShowColliders = !v.ShowColliders;
        EditorSceneManager.MarkSceneDirty(root.scene);
        return $"Walkable debug view {(v.ShowColliders ? "on" : "off")}";
    }

    static InputAction StickAction(string name, string hand, bool wasd)
    {
        var a = new InputAction(name, InputActionType.Value, expectedControlType: "Vector2");
        a.AddBinding($"<XRController>{{{hand}}}/{{Primary2DAxis}}");
        a.AddBinding($"<XRController>{{{hand}}}/thumbstick");
        if (wasd)
            a.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        else
            a.AddCompositeBinding("2DVector").With("Left", "<Keyboard>/q").With("Right", "<Keyboard>/e");
        return a;
    }

    static T Ensure<T>(GameObject go) where T : Component => go.TryGetComponent(out T c) ? c : go.AddComponent<T>();

    public static string SetupLocomotion()
    {
        var origin = Object.FindFirstObjectByType<XROrigin>();
        if (!origin) return "No XROrigin in the scene.";
        var go = origin.gameObject;
        var log = new StringBuilder();
        var cc = Ensure<CharacterController>(go);
        cc.radius = 0.2f;
        cc.height = 1.6f;
        cc.center = new Vector3(0, 0.8f + cc.skinWidth, 0);
        cc.stepOffset = StepOffset;
        cc.slopeLimit = 45f;
        cc.skinWidth = 0.02f;
        cc.minMoveDistance = 0f;

        var old = go.transform.Find("Locomotion");
        if (old) Object.DestroyImmediate(old.gameObject);
        var loco = new GameObject("Locomotion");
        loco.transform.SetParent(go.transform, false);
        var mediator = loco.AddComponent<LocomotionMediator>();
        var body = Ensure<XRBodyTransformer>(loco);   // LocomotionMediator already requires (adds) one
        body.xrOrigin = origin;
        body.useCharacterControllerIfExists = true;

        var cam = origin.Camera ? origin.Camera.transform : null;

        var gravityGo = new GameObject("Gravity");
        gravityGo.transform.SetParent(loco.transform, false);
        var gravity = gravityGo.AddComponent<GravityProvider>();
        gravity.mediator = mediator;
        gravity.useGravity = true;
        // The grounded sphere cast must not hit the player's own CharacterController (an initial overlap counts as a
        // hit, so the rig would never fall off a step or an edge): the rig root goes on Ignore Raycast, which the
        // cast skips.
        go.layer = 2;
        gravity.sphereCastLayerMask = ~(1 << 2);

        var moveGo = new GameObject("Move");
        moveGo.transform.SetParent(loco.transform, false);
        var move = moveGo.AddComponent<ContinuousMoveProvider>();
        move.mediator = mediator;
        move.moveSpeed = 1.4f;
        move.enableStrafe = true;
        move.enableFly = false;
        move.forwardSource = cam;
        move.gravityProvider = gravity;
        move.leftHandMoveInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputAction;
        move.leftHandMoveInput.inputAction = StickAction("Left Hand Move", "LeftHand", true);
        move.rightHandMoveInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;

        var turnGo = new GameObject("Turn");
        turnGo.transform.SetParent(loco.transform, false);
        var snap = turnGo.AddComponent<SnapTurnProvider>();
        snap.mediator = mediator;
        snap.turnAmount = 45f;
        snap.enableTurnAround = false;
        snap.rightHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputAction;
        snap.rightHandTurnInput.inputAction = StickAction("Right Hand Snap Turn", "RightHand", false);
        snap.leftHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
        var smooth = turnGo.AddComponent<ContinuousTurnProvider>();
        smooth.mediator = mediator;
        smooth.turnSpeed = 60f;
        smooth.rightHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.InputAction;
        smooth.rightHandTurnInput.inputAction = StickAction("Right Hand Smooth Turn", "RightHand", false);
        smooth.leftHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
        smooth.enabled = false;   // enable this and disable SnapTurnProvider for smooth turning

        EditorSceneManager.MarkSceneDirty(go.scene);
        log.AppendLine($"XR Origin '{go.name}': CharacterController r {cc.radius} stepOffset {cc.stepOffset} slope {cc.slopeLimit}");
        log.AppendLine("Locomotion: LocomotionMediator + XRBodyTransformer (uses the CharacterController), GravityProvider,");
        log.AppendLine("  ContinuousMoveProvider 1.4 m/s (left stick / WASD), SnapTurnProvider 45 deg (right stick / Q E),");
        log.AppendLine("  ContinuousTurnProvider 60 deg/s (disabled alternative)");
        return log.ToString();
    }

    static Transform WalkRoot() { var r = GameObject.Find("Walkable"); return r ? r.transform : null; }

    static bool RayWalkable(Vector3 from, float dist, out RaycastHit best, out RaycastHit any)
    {
        best = default; any = default;
        var hits = Physics.RaycastAll(from, Vector3.down, dist, ~0, QueryTriggerInteraction.Ignore);
        var root = WalkRoot();
        bool found = false, foundAny = false;
        float bestD = float.MaxValue, anyD = float.MaxValue;
        foreach (var h in hits)
        {
            if (h.distance < anyD) { anyD = h.distance; any = h; foundAny = true; }
            if (root && h.collider.transform.IsChildOf(root) && h.collider.name == "Floors" && h.distance < bestD)
            { bestD = h.distance; best = h; found = true; }
        }
        return found && foundAny;
    }

    static string Stats(List<float> e)
    {
        if (e.Count == 0) return "n/a";
        var s = e.Select(Mathf.Abs).OrderBy(v => v).ToList();
        float med = s[s.Count / 2], p90 = s[(int)(0.9f * (s.Count - 1))], mx = s[s.Count - 1];
        float le5 = s.Count(v => v <= 0.05f) / (float)s.Count;
        return $"n {s.Count}  median |err| {med * 100:F1} cm  p90 {p90 * 100:F1} cm  max {mx * 100:F1} cm  <=5 cm {le5 * 100:F0}%";
    }

    public static string Verify()
    {
        Physics.SyncTransforms();
        var geo = Load();
        var log = new StringBuilder();
        foreach (var (name, arr) in new[] { ("flat floors", geo.check_xyz), ("stair treads", geo.stair_check_xyz) })
        {
            var err = new List<float>();
            var errTop = new List<float>();
            int miss = 0, covered = 0;
            for (int i = 0; i + 2 < arr.Length; i += 3)
            {
                var p = new Vector3(arr[i], arr[i + 1], arr[i + 2]);
                if (RayWalkable(p + Vector3.up * 1.0f, 3f, out var hit, out var top))
                {
                    err.Add(hit.point.y - p.y);
                    errTop.Add(top.point.y - p.y);
                    if (top.collider != hit.collider && top.point.y > hit.point.y + 0.05f) covered++;
                }
                else miss++;
            }
            log.AppendLine($"{name} (walkable floor collider vs splat floor): {Stats(err)}  misses {miss}");
            log.AppendLine($"{name} (first collider hit, incl. playground ground): {Stats(errTop)}  points where another collider sits >5 cm above: {covered}");
        }
        var origin = Object.FindFirstObjectByType<XROrigin>();
        float step = origin && origin.TryGetComponent(out CharacterController cc) ? cc.stepOffset : StepOffset;
        log.AppendLine($"max stair riser {geo.max_riser_m * 100:F1} cm vs CharacterController stepOffset {step * 100:F0} cm -> {(geo.max_riser_m <= step ? "climbable" : "TOO HIGH")}");
        return log.ToString();
    }

    // Edit-mode walk test with a temporary CharacterController (same settings as the rig): gravity + horizontal moves
    // along scripted paths; reports where it ends up. Removes the temporary object afterwards.
    public static string WalkPath(float x, float y, float z, float dx, float dz, float dist) =>
        WalkTest(new[] { ("custom", new Vector3(x, y, z), new Vector3(dx, 0, dz).normalized, dist) });

    public static string WalkTest() => WalkTest(null);

    static string WalkTest((string name, Vector3 start, Vector3 dir, float dist)[] custom)
    {
        Physics.SyncTransforms();
        var log = new StringBuilder();
        var paths = custom ?? new (string name, Vector3 start, Vector3 dir, float dist)[]
        {
            ("plaza -> right colonnade stairs -> colonnade floor", new Vector3(23.0f, 0.5f, 9.0f), Vector3.back, 7.0f),
            ("plaza -> left colonnade stairs -> colonnade floor", new Vector3(-23.2f, 0.5f, 9.0f), Vector3.back, 7.0f),
            ("colonnade floor -> front column (should block)", new Vector3(18.75f, 1.6f, 1.2f), Vector3.forward, 4.0f),
            ("colonnade floor along the row", new Vector3(14.0f, 1.6f, 1.0f), Vector3.right, 14.0f),
            ("stage floor -> back wall (should block)", new Vector3(0f, 1.8f, 7.0f), Vector3.back, 12.0f),
            ("stage -> right pier (should block)", new Vector3(4f, 1.8f, 4.0f), Vector3.right, 10.0f),
            ("terrace -> stage front wall (should block, 0.8 m)", new Vector3(0f, 0.6f, 14.0f), Vector3.back, 4.0f),
            ("right end stairs up", new Vector3(36.0f, 0.3f, 1.5f), Vector3.left, 7.0f),
            ("terrace -> left stage side stairs -> stage", new Vector3(-7.3f, 0.4f, 13.0f), Vector3.back, 5.5f),
            ("terrace -> right stage side stairs -> stage", new Vector3(7.1f, 0.4f, 13.0f), Vector3.back, 5.5f),
            ("terrace start (XR origin) -> stage front", new Vector3(0f, 0.5f, 19.5f), Vector3.back, 6.0f),
        };
        foreach (var p in paths)
        {
            var go = new GameObject("_walk_test");
            var cc = go.AddComponent<CharacterController>();
            cc.radius = 0.2f; cc.height = 1.6f; cc.center = new Vector3(0, 0.82f, 0); cc.stepOffset = StepOffset;
            cc.slopeLimit = 45f; cc.skinWidth = 0.02f; cc.minMoveDistance = 0f;
            go.transform.position = p.start;
            Physics.SyncTransforms();
            float vy = 0f, walked = 0f, dt = 1f / 72f, speed = 1.4f;
            float maxY = float.MinValue, minY = float.MaxValue;
            int steps = Mathf.CeilToInt(p.dist / (speed * dt));
            for (int k = 0; k < 120; k++) { vy = cc.isGrounded ? -1f : vy - 9.81f * dt; cc.Move(new Vector3(0, vy * dt, 0)); }
            var startPos = go.transform.position;
            for (int k = 0; k < steps; k++)
            {
                vy = cc.isGrounded ? -1f : vy - 9.81f * dt;
                var before = go.transform.position;
                cc.Move(p.dir * speed * dt + new Vector3(0, vy * dt, 0));
                var d = go.transform.position - before; d.y = 0;
                walked += d.magnitude;
                maxY = Mathf.Max(maxY, go.transform.position.y); minY = Mathf.Min(minY, go.transform.position.y);
            }
            var end = go.transform.position;
            log.AppendLine($"{p.name}: start {startPos:F2} end {end:F2}  walked {walked:F2}/{p.dist:F1} m  feet y {minY:F2}..{maxY:F2}");
            Object.DestroyImmediate(go);
        }
        return log.ToString();
    }
}
