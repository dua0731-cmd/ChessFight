using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ⑥ One of the great censers of the cradle over the crossing (R1131 v5, 12-24): a round bowl under a plate, hung on a long chain; the
    // two at the ends swing, the others only hang there. On the shared clock and the round's seed (RoyalChapelRules.CenserAt),
    // carrying whoever stands on it (IMovingSurface).
    //   The body's origin is the middle of its plate's top; its parent is the frame of the way over (x to its right, z along it,
    //   heights the section's). The chain is a picture hung between its ring and the pivot it swings from.
    public sealed class ChapelCenser : ChapelMover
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
            RC.CenserAt(time, Seed, place, out double s, out double plate, out double lean);
            var local = new Vector3(0f, (float)plate, (float)s);
            var turn = Quaternion.Euler(-(float)lean, 0f, 0f);
            position = frame != null ? frame.TransformPoint(local) : local;
            rotation = frame != null ? frame.rotation * turn : turn;
        }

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

    // ⑥ The cradle's blows (R1131 v5): every RC.BlowEvery one end strikes the row, and for a moment the rims are red. Whoever has his
    // feet on a censer in that moment is thrown up and off to the side he stands on (Launch: no knockdown), judged where the characters
    // are simulated, once a blow; only the one that flies out keeps its riders (RC.BlowOut) - the last one's rim is green until then.
    // On every PC the other rims blink before the blow, a star flashes where it strikes, and smoke trails from the two that swing.
    //   This object's frame is the way over's.
    public sealed class ChapelCradle : MonoBehaviour
    {
        [SerializeField] ChapelRound round;
        [SerializeField] Renderer[] rims = new Renderer[0];        // per censer: the ring on its plate
        [SerializeField] Transform[] stars = new Transform[0];     // per end: the flash where it strikes
        [SerializeField] Transform[] puffs = new Transform[0];     // the smoke, PuffsEach to an end censer

        public const int PuffsEach = 7;
        const float PuffEvery = .16f, Flash = .3f, SmokeUp = 4.4f;

        readonly List<ICharacterDriver> found = new List<ICharacterDriver>();
        readonly HashSet<ICharacterDriver> hit = new HashSet<ICharacterDriver>(), aloft = new HashSet<ICharacterDriver>();
        long judged = long.MinValue;

        int Seed => round != null ? round.Seed : 1;

        // Pawns thrown since the round began, and pawns that were over the cradle at a blow and in the air (on the PC that simulates them).
        public int Thrown { get; private set; }
        public int Saved { get; private set; }

        // Somebody is about to be thrown off a censer (its place), on the PC that simulates them.
        public event Action<ICharacterDriver, int> Threw;

        public void Configure(ChapelRound seed, Renderer[] rings, Transform[] flashes, Transform[] smoke)
        {
            round = seed;
            rims = rings;
            stars = flashes;
            puffs = smoke;
        }

        // The censer a character's feet are on - the one its hips are nearest to -, or -1.
        public int FeetOn(ICharacterDriver who, double now)
        {
            var at = transform.InverseTransformPoint(ChapelReach.Hips(who));
            int on = -1;
            double nearest = RC.CenserR + .05;
            for (int i = 0; i < RC.CenserCount; i++)
            {
                RC.CenserAt(now, Seed, i, out double s, out double top, out double lean);
                double along = at.z - s, up = at.y - top - along * RC.Sin(lean);
                if (Math.Abs(along) > nearest || Math.Abs(at.x) > RC.PlateR + .15 || up <= -.3 || up >= RC.FeetOff) continue;
                nearest = Math.Abs(along);
                on = i;
            }
            return on;
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now, since = RC.BlowSince(now, Seed);
            if (since < RC.BlowGrace) return;
            if (since >= RC.BlowRed)
            {
                Saved += aloft.Count;
                aloft.Clear();
                return;
            }
            long blow = RC.BlowNumber(now, Seed);
            if (judged != blow)
            {
                judged = blow;
                hit.Clear();
                aloft.Clear();
            }
            foreach (var who in Reach())
            {
                if (hit.Contains(who)) continue;
                int on = FeetOn(who, now);
                if (on < 0) { aloft.Add(who); continue; }
                if (on == RC.BlowOut(blow)) continue;       // it goes with it
                hit.Add(who);
                aloft.Remove(who);
                Threw?.Invoke(who, on);
                float side = transform.InverseTransformPoint(ChapelReach.Hips(who)).x;
                if (Mathf.Abs(side) < .05f) side = (Thrown & 1) == 0 ? 1f : -1f;
                ChapelReach.Launch(who, transform.TransformDirection(new Vector3(Mathf.Sign(side) * (float)RC.BlowSide, (float)RC.BlowUp, 0f)));
                Thrown++;
            }
        }

        // Everybody over the cradle.
        List<ICharacterDriver> Reach()
        {
            float half = (float)RC.BridgeRun * .5f, low = (float)RC.CenserLow0, high = (float)(RC.CenserLow(RC.CenserCount - 1) + RC.SwingRise) + 2f;
            return ChapelReach.In(transform.TransformPoint(new Vector3(0f, (low + high) * .5f, half)), new Vector3((float)RC.CenserR + .3f, (high - low) * .5f + .4f, half - .5f), transform.rotation, found);
        }

        void Update()
        {
            double now = ObstacleClock.Now, since = RC.BlowSince(now, Seed);
            for (int i = 0; i < rims.Length; i++)
            {
                if (rims[i] == null) continue;
                var cue = RC.BlowCue(now, Seed, i);
                bool drawn = cue == RC.Cue.Go || cue == RC.Cue.Stop || cue == RC.Cue.Warn && RoyalVaultRules.Blink(now);
                if (rims[i].enabled != drawn) rims[i].enabled = drawn;
                var colour = cue == RC.Cue.Go ? ChapelLook.CueGreen : ChapelLook.CueRed;
                if (drawn && rims[i].sharedMaterial != colour) rims[i].sharedMaterial = colour;
            }
            int end = RC.BlowEnd(RC.BlowNumber(now, Seed));
            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null) continue;
                bool flash = i == end && since < Flash;
                if (stars[i].gameObject.activeSelf != flash) stars[i].gameObject.SetActive(flash);
                if (flash) stars[i].localScale = Vector3.one * Mathf.Lerp(.55f, 1.15f, Mathf.Sqrt((float)since / Flash));
            }
            // Smoke: where the lid was a moment ago, drifting up and growing.
            for (int i = 0; i < puffs.Length; i++)
            {
                if (puffs[i] == null) continue;
                int censer = i < PuffsEach ? 0 : RC.CenserCount - 1;
                double old = (i % PuffsEach + RC.Wrap(now / PuffEvery, 1)) * PuffEvery;
                RC.CenserAt(now - old, Seed, censer, out double s, out double top, out _);
                double angle = RC.CenserAngle(RC.CradleBeat(now - old, Seed), censer);
                float age = (float)(old / (PuffsEach * PuffEvery)), up = SmokeUp + .9f * age;
                puffs[i].localPosition = new Vector3(.12f * Mathf.Sin(i * 2.4f) * age, (float)top + up * (float)RC.Cos(angle), (float)s - up * (float)RC.Sin(angle));
                puffs[i].localScale = Vector3.one * (.35f + 1.05f * age) * Mathf.Clamp01((1f - age) * 4f);
            }
        }
    }
}
