// Evidence card: the label for one structural element (e.g. a temple column).
//   near (closeHide .. showCard m): a card that faces the camera, just outside the column on the camera's side
//   far  (beyond showCard m):       a small status dot in its place, so the colonnade reads at a glance
// Both face whichever camera is rendering (Scene view, Game view, headset). The card body is opaque and its text
// renders in the opaque pass, so the splat (drawn after opaques) covers cards that are behind stone.
// Visibility is switched, not scaled: TextMeshPro text stays sharp only at the scale it was built at.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public class EvidenceCard : MonoBehaviour
{
    public Transform card;
    public Transform dot;
    public float height = 2.35f;     // card centre above the element's base
    public float offset = 0.95f;     // pushed toward the camera, out of the column
    public float showCard = 14f;     // card within this distance (m), dot beyond
    public float closeHide = 3.0f;   // nothing this close (it would fill the view)

    static readonly List<EvidenceCard> All = new List<EvidenceCard>();
    Renderer[] cardR, dotR;

    void OnEnable()
    {
        if (All.Count == 0) RenderPipelineManager.beginCameraRendering += OnCamera;
        All.Add(this);
    }

    void OnDisable()
    {
        All.Remove(this);
        if (All.Count == 0) RenderPipelineManager.beginCameraRendering -= OnCamera;
    }

    static void OnCamera(ScriptableRenderContext ctx, Camera cam)
    {
        var cp = cam.transform.position;
        for (int i = 0; i < All.Count; i++) All[i].Place(cp);
    }

    static void Show(Renderer[] rs, bool on) { for (int i = 0; i < rs.Length; i++) if (rs[i] && rs[i].enabled != on) rs[i].enabled = on; }

    void Place(Vector3 camPos)
    {
        // cached lazily: card/dot may be assigned after OnEnable (AddComponent runs OnEnable before fields are set)
        if ((cardR == null || cardR.Length == 0) && card) cardR = card.GetComponentsInChildren<Renderer>(true);
        if ((dotR == null || dotR.Length == 0) && dot) dotR = dot.GetComponentsInChildren<Renderer>(true);
        cardR ??= new Renderer[0]; dotR ??= new Renderer[0];
        var basePos = transform.position;
        var to = camPos - basePos; to.y = 0;
        float d = to.magnitude; if (d < 1e-3f) return;
        to /= d;
        var pos = basePos + Vector3.up * height + to * offset;
        var rot = Quaternion.LookRotation(-to, Vector3.up);
        bool near = d <= showCard, tooClose = d < closeHide;
        if (card) { card.SetPositionAndRotation(pos, rot); Show(cardR, near && !tooClose); }
        if (dot) { dot.SetPositionAndRotation(pos, rot); Show(dotR, !near); }
    }
}
