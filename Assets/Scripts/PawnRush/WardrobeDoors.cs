using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's first course, into the wardrobe (R969; R1055: the first course, and every wardrobe goes back as it
    // was - the user, 12-10: "플레이어가 진짜 서랍이든 가짜 서랍이든 통과 or 실패를 해도 그 서랍이 다시 원상태로 돌아가"). On each
    // storey of the terraces its wardrobes stand alike (RoyalWardrobeRules.WardrobeCount), a ladder in each and a shut roof door
    // over it; which of them are true comes from the section's seed (TrueWardrobe), the same for the whole round and on every
    // PC. Nothing tells them apart until someone is JudgeAt up a ladder - a pawn wholly on it:
    //
    //   true    its roof door swings up (LidSeconds) and stays up while anyone is in the wardrobe, on its ladder or in the
    //           roof door's opening, and HoldOpen after; then it swings shut. Whoever comes back reopens it from where it is.
    //   false   its hat boxes come down: whoever is in the wardrobe lets go, is thrown out of the doorway and lies for a
    //           moment (a hit that lets go: IHitReceiver.ApplyHit); the pile comes forward and fills the wardrobe, stays
    //           PileHold and goes back (PileShare): SpillCycle after, the wardrobe is as it was, and false still.
    //
    // So a lamp over a doorway shows only what its wardrobe does now (green open, red spilling): who watches learns which one
    // is true; who does not, does not. A wardrobe is judged because someone climbs, not on the shared clock (a
    // StateDrivenMover): the authority (offline, or the host) decides, and online the host sends each wardrobe in one byte of
    // the course state (ISectionNetPart; RoyalWardrobeRules.DoorCode: its phase and the time since it began). Roof doors and
    // piles are kinematic bodies every PC moves from the phase and the time into it (LidShare, PileShare). The section's
    // relief (Relieve): every true roof door opens for good, and no false wardrobe spills any more.
    public sealed class WardrobeDoors : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        [Tooltip("Per wardrobe (RoyalWardrobeRules.WardrobeIndex): the band of its ladder over JudgeAt")]
        [SerializeField] BoxCollider[] judges = new BoxCollider[0];
        [Tooltip("Per wardrobe: its inside (whoever is here when it spills is thrown out)")]
        [SerializeField] BoxCollider[] rooms = new BoxCollider[0];
        [Tooltip("Per wardrobe: its roof door's opening and the air over it (whoever climbs out through it)")]
        [SerializeField] BoxCollider[] hatches = new BoxCollider[0];
        [Tooltip("Per wardrobe: its roof door, hinged on its root's z axis")]
        [SerializeField] Rigidbody[] lids = new Rigidbody[0];
        [Tooltip("Per wardrobe: the side of the roof door's hinge (-1 west, +1 east): the board swings up away from it")]
        [SerializeField] int[] hinges = new int[0];
        [Tooltip("Per wardrobe: its hat-box pile, at rest behind the back wall; it comes forward along its root's -z")]
        [SerializeField] Rigidbody[] piles = new Rigidbody[0];

        bool[] isTrue;
        int[] phase;
        float[] phaseAt;                    // Time.time the phase began
        float[] seenAt;                     // a true one: when someone was last in it
        Vector3[] pileHome;                 // in its parent's frame
        Quaternion[] lidHome;
        bool relieved;
        static readonly Collider[] found = new Collider[128];
        readonly HashSet<ICharacterDriver> thrown = new HashSet<ICharacterDriver>();

        public int Count => judges.Length;
        public bool Relieved => relieved;
        // Roof doors opened and piles brought down since the round began (on this PC).
        public int Opened { get; private set; }
        public int Spills { get; private set; }

        public bool True(int index) => isTrue != null && index >= 0 && index < isTrue.Length && isTrue[index];
        public int Phase(int index) => phase != null && index >= 0 && index < phase.Length ? phase[index] : RoyalWardrobeRules.DoorRest;
        // Seconds into its phase (0 at rest).
        public float Since(int index) => Phase(index) == RoyalWardrobeRules.DoorRest ? 0f : Time.time - phaseAt[index];
        // A true one swinging open or standing open; a false one spilling.
        public bool Open(int index) => True(index) && Phase(index) != RoyalWardrobeRules.DoorRest;
        public bool Spilling(int index) => !True(index) && Phase(index) == RoyalWardrobeRules.DoorOpen;
        // The lamp over its doorway: green while a true one is open, red while a false one spills, dark at rest.
        public RoyalWardrobeRules.Cue Lamp(int index) =>
            Open(index) ? RoyalWardrobeRules.Cue.Go : Spilling(index) ? RoyalWardrobeRules.Cue.Stop : RoyalWardrobeRules.Cue.Off;

        // For the builder: on an inactive object, before Awake.
        public void Configure(BoxCollider[] judgeBoxes, BoxCollider[] roomBoxes, BoxCollider[] hatchBoxes, Rigidbody[] roofDoors, int[] hingeSides,
                              Rigidbody[] hatBoxPiles)
        {
            judges = judgeBoxes;
            rooms = roomBoxes;
            hatches = hatchBoxes;
            lids = roofDoors;
            hinges = hingeSides;
            piles = hatBoxPiles;
        }

        void Awake() => Ready();

        // The roof doors and the piles are where the builder put them the first time this runs (nothing judged yet).
        void Ready()
        {
            int n = judges.Length;
            if (phase != null && phase.Length == n) return;
            isTrue = new bool[n];
            phase = new int[n];
            phaseAt = new float[n];
            seenAt = new float[n];
            pileHome = new Vector3[n];
            lidHome = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                if (i < piles.Length && piles[i] != null) pileHome[i] = piles[i].transform.localPosition;
                if (i < lids.Length && lids[i] != null) lidHome[i] = lids[i].transform.localRotation;
            }
        }

        public void OnSection(PawnRushSection section)
        {
            Ready();
            for (int i = 0; i < isTrue.Length; i++)
            {
                int storey = RoyalWardrobeRules.WardrobeStorey(i);
                isTrue[i] = storey >= 0 && RoyalWardrobeRules.TrueWardrobe(storey, RoyalWardrobeRules.WardrobeSlot(i), section.Seed);
            }
            relieved = false;
            Opened = Spills = 0;
            for (int i = 0; i < phase.Length; i++)
            {
                phase[i] = RoyalWardrobeRules.DoorRest;
                Place(i, true);
            }
        }

        // ------------------------------------------------------------------ judging

        // What a pawn JudgeAt up the ladder does (the authority throws out whoever is in a false wardrobe). The checks call it
        // to try a wardrobe without a pawn.
        public void Judge(int index) => Judge(index, Time.time, ObstacleClock.Authority);

        void Judge(int index, float now, bool throwOut)
        {
            if (index < 0 || index >= phase.Length) return;
            if (isTrue[index])
            {
                seenAt[index] = now;
                if (phase[index] == RoyalWardrobeRules.DoorOpen) return;
                // Shut, it opens; swinging shut, it opens again from where it is.
                float share = phase[index] == RoyalWardrobeRules.DoorClosing ? (float)RoyalWardrobeRules.LidShare(phase[index], now - phaseAt[index]) : 0f;
                if (phase[index] == RoyalWardrobeRules.DoorRest) Opened++;
                Enter(index, RoyalWardrobeRules.DoorOpen, now - (float)RoyalWardrobeRules.LidReopenSince(share));
                return;
            }
            if (phase[index] != RoyalWardrobeRules.DoorRest || relieved) return;
            Spills++;
            Enter(index, RoyalWardrobeRules.DoorOpen, now);
            if (throwOut) ThrowOut(index);
        }

        void Enter(int index, int newPhase, float at)
        {
            phase[index] = newPhase;
            phaseAt[index] = at;
        }

        // Whoever is inside a false wardrobe, on its ladder or on its floor: lets go, out of the doorway, down a moment.
        void ThrowOut(int index)
        {
            thrown.Clear();
            var judge = judges[index];
            if (judge == null) return;
            Vector3 push = judge.transform.TransformDirection(Vector3.back) * (float)RoyalWardrobeRules.SpillPush;
            float down = (float)RoyalWardrobeRules.SpillDown;
            foreach (var box in new[] { judge, index < rooms.Length ? rooms[index] : null })
            {
                if (box == null) continue;
                int n = Overlap(box);
                for (int i = 0; i < n; i++)
                {
                    var driver = found[i].GetComponentInParent<ICharacterDriver>();
                    if (driver == null || !thrown.Add(driver)) continue;
                    var hits = found[i].GetComponentInParent<IHitReceiver>();
                    if (hits == null) continue;
                    hits.ApplyHit(push, down, 0f, true);
                    YardKit.ReportHit(driver, this, push, down);
                }
            }
        }

        static int Overlap(BoxCollider box)
        {
            var t = box.transform;
            Vector3 centre = t.TransformPoint(box.center), half = Vector3.Scale(box.size, YardKit.Abs(t.lossyScale)) * .5f;
            return Physics.OverlapBoxNonAlloc(centre, half, found, t.rotation, ~0, QueryTriggerInteraction.Ignore);
        }

        bool SomeoneIn(BoxCollider box)
        {
            if (box == null) return false;
            int n = Overlap(box);
            for (int i = 0; i < n; i++)
                if (found[i].GetComponentInParent<ICharacterDriver>() != null) return true;
            return false;
        }

        // Anyone in a true wardrobe, on its ladder or climbing out through its roof door.
        bool Occupied(int index) =>
            SomeoneIn(judges[index]) || (index < rooms.Length && SomeoneIn(rooms[index])) || (index < hatches.Length && SomeoneIn(hatches[index]));

        // The section's relief: every true roof door opens for good, and no false wardrobe spills any more.
        public void Relieve()
        {
            Ready();
            relieved = true;
            for (int i = 0; i < phase.Length; i++)
                if (isTrue[i] && phase[i] != RoyalWardrobeRules.DoorOpen) Judge(i, Time.time, false);
        }

        void FixedUpdate()
        {
            if (phase == null) return;
            float now = Time.time;
            bool authority = ObstacleClock.Authority;
            GoByTheClock();
            for (int i = 0; i < phase.Length; i++)
            {
                if (authority) Step(i, now);
                Place(i, false);
            }
        }

        // R1194 (12-27): the phases are kept in this PC's own time, but a PC that hears the host draws the pawns by the course's clock,
        // and that one stands while no word comes, leaps when they come again and runs a little quicker to catch up. The hat boxes went on
        // alone meanwhile (90 cm in half a second). So by what that clock gains on this PC's time or loses, their beginnings are moved. A
        // word is read after that (ReadNet): the leap would count twice, once in the word and once here. But a new host's clock leaps
        // by as long as nobody was host, while his boxes go on from where they are drawn: from the change (Cut) till his first word they
        // do not leap with it. (A host's own go by its own time, as they did.)
        const double Leap = .1, Silence = 5;   // s: more than the clock gains otherwise; more than any silence (then it is another clock)
        double gainWas = double.NaN;
        bool newHost;
        int cuts;

        void GoByTheClock()
        {
            double gain = ObstacleClock.Now - Time.timeAsDouble, more = gain - gainWas;
            gainWas = gain;
            if (ObstacleClock.Cut(ref cuts)) newHost = true;
            if (ObstacleClock.Authority) { newHost = false; return; }
            if (!(System.Math.Abs(more) < Silence) || newHost && more > Leap) return;
            for (int i = 0; i < phase.Length; i++)
            {
                phaseAt[i] -= (float)more;
                seenAt[i] -= (float)more;
            }
        }

        // The authority's step of wardrobe i: judge whoever is up its ladder, keep a true one open while it is used, and
        // bring each phase to its end.
        void Step(int i, float now)
        {
            float since = now - phaseAt[i];
            if (isTrue[i])
            {
                switch (phase[i])
                {
                    case RoyalWardrobeRules.DoorRest:
                        if (SomeoneIn(judges[i])) Judge(i, now, true);
                        break;
                    case RoyalWardrobeRules.DoorOpen:
                        if (Occupied(i)) seenAt[i] = now;
                        else if (!relieved && since >= RoyalWardrobeRules.LidSeconds && now - seenAt[i] >= RoyalWardrobeRules.HoldOpen)
                            Enter(i, RoyalWardrobeRules.DoorClosing, now);
                        break;
                    case RoyalWardrobeRules.DoorClosing:
                        if (Occupied(i)) Judge(i, now, true);
                        else if (since >= RoyalWardrobeRules.LidSeconds) Enter(i, RoyalWardrobeRules.DoorRest, now);
                        break;
                }
                return;
            }
            if (phase[i] == RoyalWardrobeRules.DoorRest)
            {
                if (SomeoneIn(judges[i])) Judge(i, now, true);
            }
            else if (since >= RoyalWardrobeRules.SpillCycle) Enter(i, RoyalWardrobeRules.DoorRest, now);
        }

        // A wardrobe's roof door and pile where its phase puts them. `at once`: put there without sweeping (a new round).
        void Place(int index, bool atOnce)
        {
            float since = Since(index);
            var lid = index < lids.Length ? lids[index] : null;
            if (lid != null)
            {
                // Hinged on one edge: the board swings up away from its hinge.
                int hinge = index < hinges.Length ? hinges[index] : RoyalWardrobeRules.SideEast;
                float angle = isTrue[index] ? -hinge * (float)(RoyalWardrobeRules.LidOpen * RoyalWardrobeRules.LidShare(phase[index], since)) : 0f;
                var parent = lid.transform.parent;
                var local = lidHome[index] * Quaternion.Euler(0f, 0f, angle);
                var world = parent != null ? parent.rotation * local : local;
                if (atOnce) lid.transform.rotation = world;
                else lid.MoveRotation(world);
            }
            var pile = index < piles.Length ? piles[index] : null;
            if (pile != null)
            {
                float out1 = !isTrue[index] && phase[index] == RoyalWardrobeRules.DoorOpen
                    ? (float)(RoyalWardrobeRules.WardrobeIn * RoyalWardrobeRules.PileShare(since)) : 0f;
                var parent = pile.transform.parent;
                var local = pileHome[index] + pile.transform.localRotation * Vector3.back * out1;
                var world = parent != null ? parent.TransformPoint(local) : local;
                if (atOnce) pile.transform.position = world;
                else pile.MovePosition(world);
            }
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => judges.Length;

        public void WriteNet(ref NetBlock block)
        {
            for (int i = 0; i < judges.Length; i++)
                block.U8(phase != null ? RoyalWardrobeRules.DoorCode(phase[i], Since(i)) : 0);
        }

        // Not the host: the host's wardrobes, each in its phase from when it began there (a door this PC has moved
        // within DoorSlack of that keeps its own time, so it does not jitter). R1194: the byte says the least time it has been in its
        // phase, and news that has it further on than DoorFineSlack moves it on: right to a hundredth while it swings, and at each
        // coarse step after (it was the middle of that step: a PC that had lost the first words stayed .07 s off, 18 cm of the
        // boxes' way). Only on: news is never early, so what says it is further on came the quicker, and a late one cannot pull a door back.
        const float DoorSlack = .3f, DoorFineSlack = .02f;

        public void ReadNet(ref NetBlock block)
        {
            if (phase != null) GoByTheClock();
            newHost = false;
            for (int i = 0; i < judges.Length; i++)
            {
                int code = block.ReadU8();
                if (phase == null) continue;
                int p = RoyalWardrobeRules.DoorPhase(code);
                float at = Time.time - (float)RoyalWardrobeRules.DoorSince(code);
                // R1194: a PC that becomes the host holds an open one HoldOpen from the last it heard of it (it had never seen anyone in it,
                // and shut the door over whoever was just out of it at once).
                if (p == RoyalWardrobeRules.DoorOpen) seenAt[i] = Time.time;
                if (p != phase[i]) Enter(i, p, p == RoyalWardrobeRules.DoorRest ? Time.time : at);
                else if (p != RoyalWardrobeRules.DoorRest && code < (p << 6 | RoyalWardrobeRules.DoorTimeCap))
                {
                    float over = DoorSlack + (RoyalWardrobeRules.DoorIsFine(code) ? 0f : (float)RoyalWardrobeRules.DoorCoarseTick);
                    if (phaseAt[i] - at > DoorFineSlack || at - phaseAt[i] > over) phaseAt[i] = at;
                }
            }
        }
    }
}
