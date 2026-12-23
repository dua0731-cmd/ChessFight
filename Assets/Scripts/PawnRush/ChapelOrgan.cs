using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ④ The organ, act 1 (R1131 v5, 12-24): one white key of its three keyboards, with the black key that stands on it. It goes down
    // when its note sounds and comes up again on the shared clock and the round's seed (RoyalChapelRules.KeyTop), carrying whoever
    // stands on it (IMovingSurface). Nothing else: what it tells and how it sounds is the keyboards' (ChapelKeyboards).
    //   The body's origin is the middle of its top; its parent is the organ's frame (x along the keyboards, z into the case).
    public sealed class ChapelKey : ChapelMover
    {
        [SerializeField] int key;

        public int Index => key;

        public void Configure(ChapelRound seed, int index)
        {
            round = seed;
            key = index;
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            var frame = transform.parent;
            var local = new Vector3((float)RC.KeyX(RC.KeyPlace(key)), (float)RC.KeyTop(time, Seed, key), (float)RC.KeyOn(RC.KeyBoard(key)));
            position = frame != null ? frame.TransformPoint(local) : local;
            rotation = frame != null ? frame.rotation : Quaternion.identity;
        }
    }

    // ④ What the keyboards tell (R1131 v5): the key about to sound wears amber - on its front down to where one will step on, and round
    // its top for whoever stands there -, the one that is down green, and while a key is down the great pipe over it glows green
    // too. All of it from the shared clock and the round's seed, on every PC.
    public sealed class ChapelKeyboards : MonoBehaviour
    {
        [SerializeField] ChapelRound round;
        [SerializeField] Renderer[] next = new Renderer[0], down = new Renderer[0];   // per key
        [SerializeField] Renderer[] pipes = new Renderer[0];                          // per place on a keyboard

        int Seed => round != null ? round.Seed : 1;

        public void Configure(ChapelRound seed, Renderer[] aboutToSound, Renderer[] sounding, Renderer[] overThem)
        {
            round = seed;
            next = aboutToSound;
            down = sounding;
            pipes = overThem;
            Show();
        }

        void OnEnable() => Show();
        void Update() => Show();

        void Show()
        {
            double now = ObstacleClock.Now;
            for (int i = 0; i < next.Length; i++)
            {
                var cue = RC.KeyCue(now, Seed, i);
                Draw(next[i], cue == RC.Cue.Warn);
                Draw(down[i], cue == RC.Cue.Go);
            }
            for (int k = 0; k < pipes.Length; k++) Draw(pipes[k], RC.PipeSounds(now, Seed, k));
        }

        static void Draw(Renderer look, bool drawn)
        {
            if (look != null && look.enabled != drawn) look.enabled = drawn;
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
