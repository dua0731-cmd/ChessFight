using ChessFight.Network;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ⑥ One of the great censers over the crossing (R1131 v4, 12-23): a level plate on a long chain, swinging along the way over on
    // the shared clock and the round's seed (RoyalChapelRules.CenserAt), carrying whoever stands on it (IMovingSurface).
    //   The body's origin is the middle of its plate's top; its parent is the frame of the way over (x to its right, z along
    //   it, heights the section's). The chain is a picture hung between its hub and the pivot it swings from.
    public sealed class ChapelCenser : ChapelMover
    {
        [SerializeField] int line, place;
        [SerializeField] Transform chain;               // from the pivot down (its -y) to the hub, 1 m long
        [SerializeField] Transform[] stays = new Transform[0];   // from the plate's rim up to the hub, 1 m long each
        [SerializeField] Vector3[] rims = new Vector3[0];

        // The hub the stays meet in, over the plate, along the chain.
        public const float Hub = 3.1f;

        public int Line => line;
        public int Place => place;

        public void Configure(ChapelRound seed, int whichLine, int whichPlace, Transform chainPicture, Transform[] stayPictures, Vector3[] rimPoints)
        {
            round = seed;
            line = whichLine;
            place = whichPlace;
            chain = chainPicture;
            stays = stayPictures;
            rims = rimPoints;
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            var frame = transform.parent;
            RC.CenserAt(time, Seed, line, place, out double s, out double top);
            var local = new Vector3((float)RC.LineD[line], (float)top, (float)s);
            position = frame != null ? frame.TransformPoint(local) : local;
            rotation = frame != null ? frame.rotation : Quaternion.identity;
        }

        // The chain and the stays, from where the plate is drawn now.
        void LateUpdate()
        {
            var frame = transform.parent;
            if (frame == null || chain == null) return;
            var pivot = transform.InverseTransformPoint(frame.TransformPoint(new Vector3((float)RC.LineD[line], (float)RC.PivotY(place), (float)RC.CenserMid(place))));
            var hub = pivot.normalized * Hub;
            Hang(chain, hub, pivot);
            for (int i = 0; i < stays.Length && i < rims.Length; i++)
                if (stays[i] != null) Hang(stays[i], rims[i], hub);
        }

        static void Hang(Transform rod, Vector3 from, Vector3 to)
        {
            var way = to - from;
            rod.localPosition = from;
            rod.localRotation = Quaternion.FromToRotation(Vector3.up, way);
            rod.localScale = new Vector3(1f, way.magnitude, 1f);
        }
    }
}
