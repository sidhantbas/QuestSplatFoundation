using UnityEngine;

/// The temple's stage door: swings open into the backstage room when the player's head (Camera.main) or any of the
/// `visitors` (e.g. the guide) comes within `openDistance`, and closes again `closeDelay` seconds after everyone has
/// left. The leaf carries its own BoxCollider, so it blocks while closed and moves aside while open.
public class StageDoor : MonoBehaviour
{
    public Transform leaf;                 // hinge pivot; the leaf geometry is its child
    public float openAngle = -100f;        // negative = swings inward (into the room, -Z)
    public float openDistance = 2.3f;
    public float closeDelay = 2.5f;
    public float speed = 140f;             // deg / s
    public Transform[] visitors = new Transform[0];

    float angle, lastNear = -99f;

    void Update()
    {
        bool near = Camera.main && Near(Camera.main.transform.position);
        foreach (var v in visitors) if (v && Near(v.position)) near = true;
        if (near) lastNear = Time.time;
        float target = Time.time - lastNear < closeDelay ? openAngle : 0f;
        angle = Mathf.MoveTowards(angle, target, speed * Time.deltaTime);
        if (leaf) leaf.localRotation = Quaternion.Euler(0, angle, 0);
    }

    bool Near(Vector3 p)
    {
        Vector3 d = p - transform.position;
        float dy = d.y; d.y = 0;
        return d.magnitude < openDistance && dy > -0.5f && dy < 2.6f;
    }

    public bool IsOpen => Mathf.Abs(angle) > 60f;
}
