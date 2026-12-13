// Remembers the scene trees and rocks the Oia village builder switched off (they stood inside a house or on a path),
// so a rebuild can switch them back on first. Nothing runs at play time.
using System.Collections.Generic;
using UnityEngine;

public class VillageClearance : MonoBehaviour
{
    public List<GameObject> hidden = new List<GameObject>();
    [TextArea(3, 8)] public string notes;
}
