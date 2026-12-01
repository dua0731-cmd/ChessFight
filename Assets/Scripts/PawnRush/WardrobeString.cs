using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The string of one of the royal wardrobe's pearl necklaces (R968, beat 6): a picture only - a line through the middles
    // of where its pearls ride, swaying as they do (RoyalWardrobeRules.PearlX / PearlZ / PearlTop at the obstacle clock, the
    // same on every PC). Nobody stands on a bare string: it has no collider. The line is drawn in this object's parent's
    // frame (the section's), so it sits at the section's origin.
    [RequireComponent(typeof(LineRenderer))]
    public sealed class WardrobeString : MonoBehaviour
    {
        const int Points = 25;

        [Tooltip("0 the west string, 1 the east one")]
        [SerializeField] int neck;

        LineRenderer line;
        readonly Vector3[] points = new Vector3[Points];

        public void Configure(int neck) => this.neck = neck;

        void Awake()
        {
            line = GetComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = Points;
            Draw();
        }

        void Update() => Draw();

        void Draw()
        {
            if (line == null) return;
            double now = ObstacleClock.Now, length = RoyalWardrobeRules.NeckLength;
            float drop = (float)RoyalWardrobeRules.PearlFlatRise;
            for (int i = 0; i < Points; i++)
            {
                double along = length * i / (Points - 1);
                points[i] = new Vector3((float)RoyalWardrobeRules.PearlX(neck, along, now), (float)RoyalWardrobeRules.PearlTop(along) - drop,
                                        (float)RoyalWardrobeRules.PearlZ(neck, along, now));
            }
            line.SetPositions(points);
        }
    }
}
