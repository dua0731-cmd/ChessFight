using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1057: one step board of the Royal Carriage Yard's giant waterwheel crossing (YardRelief, beat 2 of the easy way).
    // Hinged at the end of a walkway before the wheel's gap, it stands upright from the moment the way opened, held on two
    // chains from a timber gallows that stands in the canal behind it; once the wheel stands still
    // (HorizontalWaterwheel.StillAt) the chains pay out and it comes down over the gap to the walkway beyond
    // (LowerSeconds, slow at both ends, as a winch lets a drawbridge down) and is walked on. It lies outside the stopped
    // spokes (CarriageYardEasyRules: they cross the deck 0.15 m inside its inner edge) and passes between them on its way
    // down. Timed on the obstacle clock, so every PC lets it down alike.
    public sealed class YardStepBoard : MonoBehaviour
    {
        public const float Overlap = .35f;     // m it lies on each walkway
        const float Board = .08f, Stowed = 80f, LowerSeconds = 2.4f, Settle = .3f;
        // The gallows: m behind the hinge, its beam's height over the deck, how far out of the walkway's edges its posts
        // stand (in the water), the chains' hooks in from the board's edges.
        const float GallowsBack = .6f, BeamHigh = 5f, PostOut = .22f, ChainIn = .16f;

        HorizontalWaterwheel wheel;
        Collider floor;
        float width, length;
        readonly Transform[] chains = new Transform[2];
        readonly Vector3[] hooks = new Vector3[2];

        // A board `x0`..`x1` across (in `parent`'s frame, the walkways' own: y up, z along them), hinged at `hingeZ` on the
        // deck `deckY`, `length` m long towards +z, let down once `wheel` stands still. `walkX0`..`walkX1` is the walkway
        // it stands on (its gallows' posts stand just outside it), `waterY` the canal's surface.
        public static YardStepBoard Make(Transform parent, string name, float x0, float x1, float deckY, float hingeZ, float length,
            float walkX0, float walkX1, float waterY, HorizontalWaterwheel wheel)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            float cx = (x0 + x1) * .5f;
            go.transform.localPosition = new Vector3(cx, deckY + .005f, hingeZ);
            var self = go.AddComponent<YardStepBoard>();
            self.wheel = wheel;
            self.width = x1 - x0;
            self.length = length;
            Material oak = YardRelief.Mat("RCY_Oak", YardKit.WoodLight), timber = YardRelief.Mat("RCY_Timber", YardKit.WoodDark),
                     iron = YardRelief.Mat("RCY_Iron", YardKit.Iron);
            float w = self.width;
            // Oak planks laid across, two timber stringers under them, iron straps at both ends, the hinge's knuckles.
            ReliefWay.Piece(go.transform, "Board", new Vector3(0f, Board * .5f, length * .5f), new Vector3(w, Board, length), oak, 1.2f);
            for (float z = .32f; z < length - .1f; z += .32f)
                ReliefWay.Piece(go.transform, "Board seam", new Vector3(0f, Board + .002f, z), new Vector3(w - .04f, .004f, .018f), timber, 1f);
            foreach (float s in new[] { -1f, 1f })
            {
                ReliefWay.Piece(go.transform, "Stringer", new Vector3(s * (w * .5f - .3f), -.05f, length * .5f), new Vector3(.14f, .1f, length - .2f), timber, 1.2f);
                ReliefWay.Piece(go.transform, "Hinge knuckle", new Vector3(s * (w * .5f - .4f), .02f, .02f), new Vector3(.34f, .1f, .1f), iron, 1f);
                ReliefWay.Piece(go.transform, "Chain ring", new Vector3(s * (w * .5f - ChainIn), Board + .03f, length - .12f), new Vector3(.08f, .06f, .12f), iron, 1f);
            }
            foreach (float z in new[] { .16f, length - .16f })
                ReliefWay.Piece(go.transform, "Board strap", new Vector3(0f, Board + .006f, z), new Vector3(w + .01f, .012f, .1f), iron, 1f);

            // What is walked on, once it is down: its top the board's, deep enough under it that nothing steps through.
            var box = new GameObject("Board floor");
            box.transform.SetParent(go.transform, false);
            box.transform.localPosition = new Vector3(0f, (Board - .25f) * .5f, length * .5f);
            var collider = box.AddComponent<BoxCollider>();
            collider.size = new Vector3(w, Board + .25f, length);
            collider.enabled = false;
            box.AddComponent<CourseFloor>();
            box.AddComponent<NoClimbSurface>();
            self.floor = collider;

            // The gallows in the canal behind it: two posts out of the water either side of the walkway, a beam over it
            // with a block over each chain. Drawn only: nobody walks there.
            var gallows = new GameObject(name + " gallows").transform;
            gallows.SetParent(parent, false);
            float gz = hingeZ - GallowsBack, beam = deckY + BeamHigh, foot = waterY - .4f;
            foreach (float px in new[] { walkX0 - PostOut, walkX1 + PostOut })
            {
                ReliefWay.Piece(gallows, "Gallows post", new Vector3(px, (foot + beam) * .5f, gz), new Vector3(.24f, beam - foot, .24f), timber, 1.2f);
                ReliefWay.Piece(gallows, "Gallows post band", new Vector3(px, deckY + .5f, gz), new Vector3(.27f, .08f, .27f), iron, 1f);
            }
            float b0 = walkX0 - PostOut - .2f, b1 = walkX1 + PostOut + .2f;
            ReliefWay.Piece(gallows, "Gallows beam", new Vector3((b0 + b1) * .5f, beam + .14f, gz), new Vector3(b1 - b0, .28f, .28f), timber, 1.2f);
            for (int i = 0; i < 2; i++)
            {
                float hx = i == 0 ? x0 + ChainIn : x1 - ChainIn;
                ReliefWay.Piece(gallows, "Chain block", new Vector3(hx, beam - .1f, gz), new Vector3(.16f, .2f, .16f), iron, 1f);
                self.hooks[i] = new Vector3(hx, beam - .2f, gz);
                var chain = new GameObject("Chain");
                chain.transform.SetParent(gallows, false);
                // A unit-long link run, stretched to the board's corner each frame it moves.
                ReliefWay.Piece(chain.transform, "Links", new Vector3(0f, 0f, .5f), new Vector3(.045f, .045f, 1f), iron, 1f);
                self.chains[i] = chain.transform;
            }
            self.Lay(0f);
            return self;
        }

        void Update()
        {
            double ready = wheel != null ? wheel.StillAt + Settle : double.PositiveInfinity, now = ObstacleClock.Now;
            float u = now <= ready ? 0f : Mathf.Clamp01((float)((now - ready) / LowerSeconds));
            Lay(u);
            if (u < 1f) return;
            floor.enabled = true;
            enabled = false;
        }

        // u 0: stowed upright, 1: down - paid out evenly, easing in and out as a winch does. The chains follow its corners.
        void Lay(float u)
        {
            float s = u * u * (3f - 2f * u);
            transform.localRotation = Quaternion.Euler(-Stowed * (1f - s), 0f, 0f);
            var parent = transform.parent;
            for (int i = 0; i < 2; i++)
            {
                if (chains[i] == null) continue;
                var corner = new Vector3(i == 0 ? -width * .5f + ChainIn : width * .5f - ChainIn, Board + .03f, length - .12f);
                var end = parent.InverseTransformPoint(transform.TransformPoint(corner));
                var run = end - hooks[i];
                float d = run.magnitude;
                if (d < 1e-3f) continue;
                chains[i].localPosition = hooks[i];
                chains[i].localRotation = Quaternion.LookRotation(run / d, Vector3.up);
                chains[i].localScale = new Vector3(1f, 1f, d);
            }
        }
    }
}
