using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ④ The organ, act 1 (R1131 v4, 12-23): one of its rising pipes. It slides up and down on the shared clock
    // (RoyalChapelRules.PipeTop) and carries whoever stands on it (IMovingSurface); at the top its breath throws whoever is still
    // on it back off the front (IHitReceiver, no knockdown) - judged where the characters are simulated, once a round of the
    // pipe. Its lip (a frame on its top) is green while it rests and takes riders, blinks red before it blows and burns red until
    // it is down; its breath is a plume over it.
    //   The body's origin is the middle of the pipe's top; its parent is the organ's frame (x along the front, z into the case).
    public sealed class ChapelPipe : ChapelMover
    {
        [SerializeField] int pipe;
        [SerializeField] Renderer lip, plume;

        readonly List<ICharacterDriver> found = new List<ICharacterDriver>();
        readonly HashSet<ICharacterDriver> blown = new HashSet<ICharacterDriver>();
        long blew = long.MinValue;
        RC.Cue shown = (RC.Cue)(-1);

        public int Index => pipe;
        // Riders thrown off since the round began (on this PC).
        public int Blown { get; private set; }
        public double Since => RC.PipeSince(ObstacleClock.Now, Seed, pipe);

        public void Configure(ChapelRound seed, int index, Renderer lipLook, Renderer plumeLook)
        {
            round = seed;
            pipe = index;
            lip = lipLook;
            plume = plumeLook;
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            var frame = transform.parent;
            int rank = RC.PipeRank(pipe);
            var local = new Vector3((float)RC.PipeX(rank, RC.PipeColumn(pipe)), (float)RC.PipeTop(time, Seed, pipe), (float)RC.PipeOn(rank));
            position = frame != null ? frame.TransformPoint(local) : local;
            rotation = frame != null ? frame.rotation : Quaternion.identity;
        }

        void Update()
        {
            double now = ObstacleClock.Now, since = Since;
            var cue = RC.PipeCue(since);
            if (lip != null)
            {
                if (cue != shown)
                {
                    shown = cue;
                    if (cue != RC.Cue.Off) lip.sharedMaterial = cue == RC.Cue.Go ? ChapelLook.CueGreen : ChapelLook.CueRed;
                }
                bool drawn = cue == RC.Cue.Go || cue == RC.Cue.Stop || cue == RC.Cue.Warn && RoyalVaultRules.Blink(now);
                if (lip.enabled != drawn) lip.enabled = drawn;
            }
            bool blows = RC.PipeBlows(since);
            if (plume != null && plume.enabled != blows) plume.enabled = blows;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            if (!RC.PipeBlows(RC.PipeSince(now, Seed, pipe))) return;
            long round = RC.PipeRound(now, Seed, pipe);
            if (blew != round)
            {
                blew = round;
                blown.Clear();
            }
            var half = new Vector3((float)RC.PipeWide * .5f, .55f, (float)RC.PipeDeep * .5f);
            foreach (var who in ChapelReach.In(transform.TransformPoint(new Vector3(0f, half.y + .02f, 0f)), half, transform.rotation, found))
            {
                var at = transform.InverseTransformPoint(ChapelReach.Hips(who));
                if (Mathf.Abs(at.x) > half.x || Mathf.Abs(at.z) > half.z || at.y < -.1f || at.y > .9f || !blown.Add(who)) continue;
                ChapelReach.Hit(who, this, transform.TransformDirection(new Vector3(0f, (float)RC.PipeUp, -(float)RC.PipeBack)), 0f);
                Blown++;
            }
        }
    }

    // ④ The organ, act 2: the trumpets (R1131 v4, 12-23). The organ plays its score on the shared clock and the round's seed
    // (RoyalChapelRules.TrumpetUntil), alike on every PC. A trumpet whose turn is coming trembles, more and more, its lamps
    // blinking; as it blares, whoever stands on it is thrown out along it over the pit (IHitReceiver, no knockdown), once a blast,
    // judged where the characters are simulated. What is stood on never moves: only the picture trembles.
    //   This object's frame is the section's.
    public sealed class ChapelTrumpets : MonoBehaviour
    {
        [SerializeField] ChapelRound round;
        [SerializeField] Transform[] horns = new Transform[0];       // a trumpet's picture, trembling about where it hangs
        [SerializeField] Renderer[] blasts = new Renderer[0];        // what comes out of its bell

        const float Shake = .035f, Roll = 2.2f;

        readonly List<ICharacterDriver> found = new List<ICharacterDriver>();
        readonly HashSet<ICharacterDriver>[] thrown = new HashSet<ICharacterDriver>[RC.TrumpetCount];
        readonly long[] beat = new long[RC.TrumpetCount];
        Vector3[] rest = new Vector3[0];

        // Pawns thrown off since the round began (on this PC).
        public int Thrown { get; private set; }

        int Seed => round != null ? round.Seed : 1;
        public RC.Cue Cue(double now, int trumpet) => RC.TrumpetCue(now, Seed, trumpet);

        public void Configure(ChapelRound seed, Transform[] pictures, Renderer[] blastLooks)
        {
            round = seed;
            horns = pictures;
            blasts = blastLooks;
        }

        void OnEnable()
        {
            rest = new Vector3[horns.Length];
            for (int k = 0; k < horns.Length; k++) rest[k] = horns[k] != null ? horns[k].localPosition : Vector3.zero;
            for (int k = 0; k < thrown.Length; k++)
            {
                thrown[k] = thrown[k] ?? new HashSet<ICharacterDriver>();
                thrown[k].Clear();
                beat[k] = long.MinValue;
            }
        }

        void Update()
        {
            double now = ObstacleClock.Now;
            for (int k = 0; k < horns.Length; k++)
            {
                if (horns[k] == null) continue;
                float hard = (float)RC.TrumpetTremble(now, Seed, k), t = (float)(now % 60.0) * 62f + k * 9f;
                horns[k].localPosition = rest[k] + new Vector3(0f, Mathf.Sin(t) * Shake, Mathf.Sin(t * 1.31f) * Shake * .6f) * hard;
                horns[k].localRotation = Quaternion.Euler(Mathf.Sin(t * .83f) * Roll * hard, 0f, 0f);
                if (k < blasts.Length && blasts[k] != null) blasts[k].enabled = RC.TrumpetBlares(now, Seed, k);
            }
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            for (int k = 0; k < RC.TrumpetCount; k++)
            {
                if (!RC.TrumpetBlares(now, Seed, k)) continue;
                long n = RC.TrumpetBeat(now, Seed);
                if (beat[k] != n)
                {
                    beat[k] = n;
                    thrown[k].Clear();
                }
                float x0 = (float)RC.TrumpetX0, x1 = (float)RC.TrumpetEnd(k), top = (float)RC.TrumpetTop(k), wide = (float)RC.TrumpetWide * .5f + .12f;
                var centre = new Vector3((x0 + x1) * .5f, top + .45f, (float)RC.TrumpetZ(k));
                foreach (var who in ChapelReach.In(transform.TransformPoint(centre), new Vector3((x1 - x0) * .5f, .5f, wide), transform.rotation, found))
                {
                    var at = transform.InverseTransformPoint(ChapelReach.Hips(who)) - centre;
                    if (Mathf.Abs(at.z) > wide || at.y < -.45f || at.y > .3f || !thrown[k].Add(who)) continue;
                    ChapelReach.Hit(who, this, transform.TransformDirection(new Vector3((float)RC.BlastOut, (float)RC.BlastUp, 0f)), 0f);
                    Thrown++;
                }
            }
        }
    }
}
