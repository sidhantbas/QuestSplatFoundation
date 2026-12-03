// Debug view for the invisible walkable colliders (built by Assets/Editor/Walkable/WalkableBuilder.cs).
// Tick "Show Colliders" (or Tools > Walkable > Toggle debug view) to draw every collider under this root with a
// translucent overlay; untick to hide them again. The colliders work either way.
using UnityEngine;

[ExecuteAlways]
public class WalkableDebugView : MonoBehaviour
{
    [SerializeField] bool showColliders;

    public bool ShowColliders
    {
        get => showColliders;
        set { showColliders = value; Apply(); }
    }

    void OnEnable() => Apply();
    void OnValidate() => Apply();

    public void Apply()
    {
        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            r.enabled = showColliders;
    }
}
