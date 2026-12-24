using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ⑥ One of the seven great censers over the crossing (R1131 v4; v8, 12-25: every one of them swings, square to the way over, from side
    // to side): a round bowl under a plate, hung on a long chain. On the shared clock and the round's seed (RoyalChapelRules.CenserAt),
    // carrying whoever stands on it (IMovingSurface); it leans with its chain, and at the ends of its swing whoever only stands there
    // slides to its low side (CenserSlide).
    //   The body's origin is the middle of its plate's top; its parent is the frame of the way over (x to its right, z along it,
    //   heights the section's). The chain is a picture hung between its ring and the pivot it swings from.
    public sealed class ChapelCenser : ChapelMover, IMovingSurface
    {
        [SerializeField] int place;
        [SerializeField] Transform chain;                        // from the ring up to the pivot, 1 m long
        [SerializeField] Transform top;                          // the ring and the lid, along the chain
        [SerializeField] Transform[] stays = new Transform[0];   // from the plate's rim up to the ring, 1 m long each
        [SerializeField] Vector3[] rims = new Vector3[0];

        // The ring the stays meet in, this far from the plate along the chain, over a pawn's camera.
        public const float Ring = 6f;

        public int Place => place;

        public void Configure(ChapelRound seed, int which, Transform chainPicture, Transform ringAndLid, Transform[] stayPictures, Vector3[] rimPoints)
        {
            round = seed;
            place = which;
            chain = chainPicture;
            top = ringAndLid;
            stays = stayPictures;
            rims = rimPoints;
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            var frame = transform.parent;
            RC.CenserAt(time, Seed, place, out double d, out double plate, out double lean);
            var local = new Vector3((float)d, (float)plate, (float)RC.CenserMid(place));
            var turn = Quaternion.Euler(0f, 0f, (float)lean);
            position = frame != null ? frame.TransformPoint(local) : local;
            rotation = frame != null ? frame.rotation * turn : turn;
        }

        // How its smooth grille carries whoever stands at a world point down the lean.
        Vector3 SlideAt(Vector3 worldPoint)
        {
            RC.CenserAt(ObstacleClock.Now, Seed, place, out _, out _, out double lean);
            float slide = (float)RC.CenserSlide(lean);
            if (slide == 0f) return Vector3.zero;
            var at = transform.InverseTransformPoint(worldPoint);
            const float edge = (float)RC.PlateR + .1f;
            return at.y < -.12f || at.x * at.x + at.z * at.z > edge * edge ? Vector3.zero : transform.right * slide;
        }

        Vector3 IMovingSurface.PointVelocity(Vector3 worldPoint) => PointVelocity(worldPoint) + SlideAt(worldPoint);

        // Its lean turns nobody round.
        Quaternion IMovingSurface.DeltaRotation => Quaternion.identity;

        // The chain, the lid and the stays, from where the plate is drawn now.
        void LateUpdate()
        {
            var frame = transform.parent;
            if (frame == null || chain == null) return;
            var pivot = transform.InverseTransformPoint(frame.TransformPoint(new Vector3(0f, (float)RC.PivotY(place), (float)RC.CenserMid(place))));
            var ring = pivot.normalized * Ring;
            Hang(chain, ring, pivot);
            if (top != null)
            {
                top.localPosition = ring;
                top.localRotation = Quaternion.FromToRotation(Vector3.up, pivot);
            }
            for (int i = 0; i < stays.Length && i < rims.Length; i++)
                if (stays[i] != null) Hang(stays[i], rims[i], ring);
        }

        static void Hang(Transform rod, Vector3 from, Vector3 to)
        {
            var way = to - from;
            rod.localPosition = from;
            rod.localRotation = Quaternion.FromToRotation(Vector3.up, way);
            rod.localScale = new Vector3(1f, way.magnitude, 1f);
        }
    }

    // ⑥ The smoke the censers trail (a picture: where each lid was a moment ago, drifting up and growing): one reads from it which way
    // each of them is going. This object's frame is the way over's.
    public sealed class ChapelSmoke : MonoBehaviour
    {
        [SerializeField] ChapelRound round;
        [SerializeField] Transform[] puffs = new Transform[0];     // PuffsEach to a censer

        public const int PuffsEach = 4;
        const float PuffEvery = .3f, SmokeUp = 4.4f;

        public void Configure(ChapelRound seed, Transform[] smoke)
        {
            round = seed;
            puffs = smoke;
        }

        void Update()
        {
            double now = ObstacleClock.Now;
            int seed = round != null ? round.Seed : 1;
            for (int i = 0; i < puffs.Length; i++)
            {
                if (puffs[i] == null) continue;
                int censer = i / PuffsEach;
                double old = (i % PuffsEach + RC.Wrap(now / PuffEvery + censer * .37, 1)) * PuffEvery;
                RC.CenserAt(now - old, seed, censer, out double d, out double top, out double lean);
                float age = (float)(old / (PuffsEach * PuffEvery)), up = SmokeUp + .9f * age;
                puffs[i].localPosition = new Vector3((float)(d - up * RC.Sin(lean)) + .12f * Mathf.Sin(i * 2.4f) * age, (float)top + up * (float)RC.Cos(lean), (float)RC.CenserMid(censer) + .1f * Mathf.Cos(i * 1.7f) * age);
                puffs[i].localScale = Vector3.one * (.3f + .85f * age) * Mathf.Clamp01((1f - age) * 4f);
            }
        }
    }
}
