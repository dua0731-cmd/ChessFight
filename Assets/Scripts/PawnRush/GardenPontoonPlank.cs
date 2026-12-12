using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1056: one gold plank of the royal water garden's pontoon (GardenRelief, beat 6 of the easy way). It stands stowed
    // upright on the edge it is hinged at - the boarding quay's, or the north gunwale of a lane's boat on the pontoon's
    // line, riding that boat as it rows in - and once the boats either side lie still at their places it swings down
    // over the 1.2 m of water between them (FallSeconds, as a plank falls) and is walked on. A blue runner with the
    // plank's gold edges lies down its middle; when it is down the same runner shows across the boat it is hinged on,
    // so the way reads from the quay to the gate yard. Timed on the obstacle clock (GardenBoat.InPlaceAt), so every PC
    // lays it alike.
    public sealed class GardenPontoonPlank : MonoBehaviour
    {
        public const float Width = 3f, Overlap = .35f;        // m across; m it lies on the floor either side
        const float Board = .07f, Stowed = 80f, FallSeconds = .7f, Runner = 1.3f;

        GardenBoat south, north;
        Collider floor;
        GameObject deckRunner;

        // A plank hinged at `pivot` in `parent`'s frame (its length runs north from there, `length` m), between the boats
        // `south` and `north` (null for the quay or the gate yard: ready from the start). `onBoat` is the boat whose deck
        // gets the runner once the plank is down (null for none).
        public static GardenPontoonPlank Make(Transform parent, string name, Vector3 pivot, float length, GardenBoat south,
            GardenBoat north, Transform onBoat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot;
            var self = go.AddComponent<GardenPontoonPlank>();
            self.south = south;
            self.north = north;
            Material gold = GardenRelief.Mat("GC_gold", new Color(.9f, .72f, .3f)), blue = GardenRelief.Mat("GC_crown_blue", new Color(.3f, .43f, .8f));
            ReliefWay.Piece(go.transform, "Plank", new Vector3(0f, Board * .5f, length * .5f), new Vector3(Width, Board, length), gold, 1.5f);
            ReliefWay.Piece(go.transform, "Plank runner", new Vector3(0f, Board + .006f, length * .5f), new Vector3(Runner, .012f, length - .1f), blue, 2f);
            ReliefWay.Piece(go.transform, "Plank batten S", new Vector3(0f, -.03f, .25f), new Vector3(Width - .2f, .06f, .12f), gold, 1.5f);
            ReliefWay.Piece(go.transform, "Plank batten N", new Vector3(0f, -.03f, length - .25f), new Vector3(Width - .2f, .06f, .12f), gold, 1.5f);
            var box = new GameObject("Plank floor");
            box.transform.SetParent(go.transform, false);
            // its top the plank's, and deep enough under it that nothing steps through the joint
            box.transform.localPosition = new Vector3(0f, (Board - .25f) * .5f, length * .5f);
            var collider = box.AddComponent<BoxCollider>();
            collider.size = new Vector3(Width, Board + .25f, length);
            collider.enabled = false;
            box.AddComponent<CourseFloor>();
            box.AddComponent<NoClimbSurface>();
            self.floor = collider;
            if (onBoat != null)
            {
                self.deckRunner = new GameObject("Pontoon runner");
                self.deckRunner.transform.SetParent(onBoat, false);
                ReliefWay.Piece(self.deckRunner.transform, "Runner", new Vector3(0f, .035f, 0f), new Vector3(Runner, .012f, 2.3f), blue, 2f);
                ReliefWay.Piece(self.deckRunner.transform, "Runner edge W", new Vector3(-Runner * .5f - .04f, .035f, 0f), new Vector3(.08f, .014f, 2.3f), gold, 2f);
                ReliefWay.Piece(self.deckRunner.transform, "Runner edge E", new Vector3(Runner * .5f + .04f, .035f, 0f), new Vector3(.08f, .014f, 2.3f), gold, 2f);
                self.deckRunner.SetActive(false);
            }
            self.Lay(0f);
            return self;
        }

        // The obstacle-clock time both its ends lie still.
        double Ready => System.Math.Max(south != null ? south.InPlaceAt : double.MinValue, north != null ? north.InPlaceAt : double.MinValue);

        void Update()
        {
            double ready = Ready, now = ObstacleClock.Now;
            float u = now <= ready ? 0f : Mathf.Clamp01((float)((now - ready) / FallSeconds));
            Lay(u);
            if (u < 1f) return;
            floor.enabled = true;
            if (deckRunner != null) deckRunner.SetActive(true);
            enabled = false;
        }

        // u 0: stowed upright, 1: down - it falls as a plank does, faster as it goes.
        void Lay(float u) => transform.localRotation = Quaternion.Euler(-Stowed * (1f - u * u), 0f, 0f);
    }
}
