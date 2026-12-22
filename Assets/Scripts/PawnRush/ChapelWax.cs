using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ③ The Royal Chapel's wax (R1131): the drips from the candle beams over the chute and its foot, and the two hot
    // wicks standing up out of the wax. All on the shared clock and the round's seed (RoyalChapelRules: DripUntil,
    // WickLit), so nothing is sent; every PC draws them alike, and the PC that simulates the characters judges them:
    //   a drop lands: whoever is within DripRadius of where it lands, on the floor or just over it, loses footing
    //                 DripStagger (IStatusReceiver.Stagger) and is pushed a little away from it.
    //   a lit wick:   whoever steps on it is thrown on down the chute (WickUp, WickForward), not again for WickRest.
    // Pictures: each beam's falling drop (a ball) and its ring on the floor (shown while the drop falls, a splash after);
    // each wick's flame (a lamp, RoyalChapelRules.WickCue). This object's parent is the chute's frame (x across it, z down
    // it, y the section's height).
    public sealed class ChapelWax : MonoBehaviour
    {
        [SerializeField] ChapelRound round;
        [SerializeField] Transform[] drops = new Transform[0];      // per beam: the falling drop
        [SerializeField] Transform[] rings = new Transform[0];      // per beam: the ring where it lands
        [SerializeField] Renderer[] ringPictures = new Renderer[0];
        [SerializeField] Renderer[] dropPictures = new Renderer[0];

        double judgedTo = double.NaN;
        readonly List<ICharacterDriver> found = new List<ICharacterDriver>();
        readonly Dictionary<ICharacterDriver, float> thrownAt = new Dictionary<ICharacterDriver, float>();
        readonly List<ICharacterDriver> stale = new List<ICharacterDriver>();

        int Seed => round != null ? round.Seed : 1;
        Transform Frame => transform.parent != null ? transform.parent : transform;

        // Drops that caught somebody and pawns thrown by a wick, since the round began (on this PC).
        public int Dripped { get; private set; }
        public int Thrown { get; private set; }

        public void Configure(ChapelRound seed, Transform[] dropBalls, Renderer[] dropLooks, Transform[] landingRings, Renderer[] ringLooks)
        {
            round = seed;
            drops = dropBalls;
            dropPictures = dropLooks;
            rings = landingRings;
            ringPictures = ringLooks;
        }

        void OnEnable() => judgedTo = double.NaN;

        void Update() => Show(ObstacleClock.Now);

        // Each beam's drop and ring where the clock puts them.
        void Show(double now)
        {
            int seed = Seed;
            var frame = Frame;
            for (int beam = 0; beam < RC.BeamCount && beam < drops.Length; beam++)
            {
                double until = RC.DripUntil(now, seed, beam, out int candle);
                long last = RC.DripCycle(now, seed, beam);
                bool falling = until <= RC.DripWarn;
                bool splash = !falling && now - RC.DripLands(last, seed, beam) < RC.DripSplash;
                if (splash) candle = RC.DripCandle(seed, beam, last);
                float x = (float)RC.CandleX[candle], z = (float)RC.BeamOn[beam], floor = (float)RC.ChuteY(RC.BeamOn[beam]), top = (float)RC.BeamY(beam) - .5f;
                if (drops[beam] != null)
                {
                    float y = floor + .2f + (top - floor - .2f) * (float)RC.DripHeight(until);
                    drops[beam].position = frame.TransformPoint(new Vector3(x, y, z));
                    if (beam < dropPictures.Length && dropPictures[beam] != null) dropPictures[beam].enabled = falling;
                }
                if (beam < rings.Length && rings[beam] != null)
                {
                    rings[beam].position = frame.TransformPoint(new Vector3(x, floor + .03f, z));
                    if (beam < ringPictures.Length && ringPictures[beam] != null) ringPictures[beam].enabled = falling || splash;
                }
            }
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            if (double.IsNaN(judgedTo) || now - judgedTo > 1 || now < judgedTo) judgedTo = now;
            int seed = Seed;
            for (int beam = 0; beam < RC.BeamCount; beam++)
            {
                long last = RC.DripCycle(now, seed, beam);
                double lands = RC.DripLands(last, seed, beam);
                if (lands > judgedTo && lands <= now) Drip(beam, RC.DripCandle(seed, beam, last));
            }
            judgedTo = now;
            Wicks(now, seed);
        }

        // A drop lands: whoever is in its ring loses footing.
        void Drip(int beam, int candle)
        {
            var frame = Frame;
            Vector3 at = frame.TransformPoint(new Vector3((float)RC.CandleX[candle], (float)RC.ChuteY(RC.BeamOn[beam]), (float)RC.BeamOn[beam]));
            float r = (float)RC.DripRadius;
            bool any = false;
            foreach (var who in ChapelReach.In(at + Vector3.up * 1.1f, new Vector3(r, 1.2f, r), frame.rotation, found))
            {
                var away = ChapelReach.Hips(who) - at;
                away.y = 0f;
                if (away.sqrMagnitude > r * r || ChapelReach.Down(who)) continue;
                var status = ChapelReach.Part<IStatusReceiver>(who);
                var push = (away.sqrMagnitude > 1e-4f ? away.normalized : frame.forward) * (float)RC.DripPush;
                if (status != null && status.Stagger((float)RC.DripStagger)) ChapelReach.Part<IMiniGamePawn>(who)?.AddVelocity(push);
                else if (status == null) ChapelReach.Hit(who, this, push, 0f);
                any = true;
            }
            if (any) Dripped++;
        }

        // A lit wick throws on whoever steps on it.
        void Wicks(double now, int seed)
        {
            var frame = Frame;
            float clock = Time.time, r = (float)RC.WickRadius;
            for (int w = 0; w < RC.WickCount; w++)
            {
                if (!RC.WickLit(now, seed, w)) continue;
                float floor = (float)RC.ChuteY(RC.WickOn[w]);
                Vector3 at = frame.TransformPoint(new Vector3((float)RC.WickX[w], floor, (float)RC.WickOn[w]));
                foreach (var who in ChapelReach.In(at + Vector3.up * .6f, new Vector3(r, .6f, r), frame.rotation, found))
                {
                    var flat = ChapelReach.Hips(who) - at;
                    flat.y = 0f;
                    if (flat.sqrMagnitude > r * r || ChapelReach.Down(who)) continue;
                    if (thrownAt.TryGetValue(who, out float when) && clock - when < RC.WickRest) continue;
                    thrownAt[who] = clock;
                    ChapelReach.Launch(who, frame.TransformDirection(new Vector3(0f, (float)RC.WickUp, (float)RC.WickForward)));
                    Thrown++;
                }
            }
            stale.Clear();
            foreach (var kv in thrownAt)
                if (clock - kv.Value > RC.WickRest + 1f) stale.Add(kv.Key);
            foreach (var who in stale) thrownAt.Remove(who);
        }
    }
}
