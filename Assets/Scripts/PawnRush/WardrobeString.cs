using UnityEngine;

namespace ChessFight.PawnRush
{
    // The string of one of the royal wardrobe's pearl strings (R968; R1055: the pearls are fixed): a picture only - a line
    // from the top gallery's face through the middles of its pearls to the clasp platform's face, following them as a shake
    // dips them (WardrobePearls moves the pearls; this only reads where they are). Nobody stands on a string: it has no
    // collider. The line is drawn in its own frame, which sits at the section's origin.
    [RequireComponent(typeof(LineRenderer))]
    public sealed class WardrobeString : MonoBehaviour
    {
        [Tooltip("The string's pearls, south to north (their roots: each ball's middle)")]
        [SerializeField] Transform[] beads = new Transform[0];
        [Tooltip("Where the string leaves the gallery and where it meets the platform, in this object's frame")]
        [SerializeField] Vector3 from, to;

        LineRenderer line;
        Vector3[] points;

        public void Configure(Transform[] beads, Vector3 from, Vector3 to)
        {
            this.beads = beads;
            this.from = from;
            this.to = to;
        }

        void Awake()
        {
            line = GetComponent<LineRenderer>();
            line.useWorldSpace = false;
            points = new Vector3[beads.Length + 2];
            line.positionCount = points.Length;
            Draw();
        }

        void LateUpdate() => Draw();

        void Draw()
        {
            if (line == null) return;
            points[0] = from;
            for (int i = 0; i < beads.Length; i++) points[i + 1] = beads[i] != null ? transform.InverseTransformPoint(beads[i].position) : points[i];
            points[points.Length - 1] = to;
            line.SetPositions(points);
        }
    }
}
