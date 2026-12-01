using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's catch-up beat (R969, design v0.2 7 "into the wardrobe"): on each storey of the terraces two
    // wardrobes stand alike, a ladder in each and a shut roof door over it. Which of the two is true comes from the section's
    // seed (RoyalWardrobeRules.TrueWest): the same for the whole round and on every PC, as GuessBridge and LooseChandeliers
    // do it. Nothing tells them apart until someone is JudgeAt up a ladder - a pawn wholly on it:
    //
    //   true    its roof door swings up and stays up; whoever climbs on comes out on the gallery above. A lamp over its
    //           doorway is lit from then on (the builder's lamp reads Proven).
    //   false   its hat boxes come down: whoever is in the wardrobe lets go, is thrown out of the doorway and lies for a
    //           moment (a hit that lets go: IHitReceiver.ApplyHit), and the pile comes forward and fills the wardrobe for
    //           the rest of the round - the blocked doorway tells everyone behind which one not to take.
    //
    // A wardrobe is judged because someone climbs, not on the shared clock: the authority (offline, or the host) decides,
    // and online the host sends each storey's two wardrobes in one byte of the course state (ISectionNetPart; four bits a
    // wardrobe, RoyalWardrobeRules.DoorCode: untouched, or the tenths of a second since). Roof doors and piles are kinematic
    // bodies every PC moves from the time since the judgement (LidShare, PileShare). The section's relief (Relieve): every
    // true roof door opens and no pile comes down any more.
    public sealed class WardrobeDoors : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        [Tooltip("Per wardrobe (storey * 2, + 1 for the east one): the band of its ladder over JudgeAt")]
        [SerializeField] BoxCollider[] judges = new BoxCollider[0];
        [Tooltip("Per wardrobe: its inside (whoever is here when it spills is thrown out)")]
        [SerializeField] BoxCollider[] rooms = new BoxCollider[0];
        [Tooltip("Per wardrobe: its roof door, hinged on its root's z axis")]
        [SerializeField] Rigidbody[] lids = new Rigidbody[0];
        [Tooltip("Per wardrobe: its hat-box pile, at rest behind the back wall; it comes forward along its root's -z")]
        [SerializeField] Rigidbody[] piles = new Rigidbody[0];

        bool[] trueWest;                    // per storey
        float[] judgedAt;                   // per wardrobe: Time.time, or negative infinity
        Vector3[] pileHome;                 // per wardrobe, in its parent's frame
        Quaternion[] lidHome;
        bool relieved;
        static readonly Collider[] found = new Collider[128];
        readonly HashSet<ICharacterDriver> thrown = new HashSet<ICharacterDriver>();

        public int Storeys => judges.Length / 2;
        public bool Relieved => relieved;
        // Roof doors opened and piles brought down since the round began (on this PC).
        public int Opened { get; private set; }
        public int Spills { get; private set; }

        public static int Index(int storey, int side) => storey * 2 + (side < 0 ? 0 : 1);
        static int Side(int index) => index % 2 == 0 ? RoyalWardrobeRules.SideWest : RoyalWardrobeRules.SideEast;

        public bool True(int storey, int side) => trueWest != null && storey >= 0 && storey < trueWest.Length && trueWest[storey] == (side < 0);
        public bool Judged(int storey, int side) => Judged(Index(storey, side));
        // The true wardrobe of a storey, found: its lamp is lit.
        public bool Proven(int storey, int side) => True(storey, side) && Judged(storey, side);
        // The false one, spilled: its doorway is blocked.
        public bool Blocked(int storey, int side) => !True(storey, side) && Judged(storey, side);
        // Seconds since a wardrobe was judged (negative: untouched).
        public float Since(int storey, int side)
        {
            int i = Index(storey, side);
            return Judged(i) ? Time.time - judgedAt[i] : -1f;
        }

        bool Judged(int index) => judgedAt != null && index >= 0 && index < judgedAt.Length && !float.IsNegativeInfinity(judgedAt[index]);

        // For the builder: on an inactive object, before Awake.
        public void Configure(BoxCollider[] judgeBoxes, BoxCollider[] roomBoxes, Rigidbody[] roofDoors, Rigidbody[] hatBoxPiles)
        {
            judges = judgeBoxes;
            rooms = roomBoxes;
            lids = roofDoors;
            piles = hatBoxPiles;
        }

        void Awake() => Ready();

        // The roof doors and the piles are where the builder put them the first time this runs (nothing judged yet).
        void Ready()
        {
            int n = judges.Length;
            if (judgedAt != null && judgedAt.Length == n) return;
            trueWest = new bool[n / 2];
            judgedAt = new float[n];
            pileHome = new Vector3[n];
            lidHome = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                judgedAt[i] = float.NegativeInfinity;
                if (i < piles.Length && piles[i] != null) pileHome[i] = piles[i].transform.localPosition;
                if (i < lids.Length && lids[i] != null) lidHome[i] = lids[i].transform.localRotation;
            }
        }

        public void OnSection(PawnRushSection section)
        {
            Ready();
            for (int k = 0; k < trueWest.Length; k++) trueWest[k] = RoyalWardrobeRules.TrueWest(k, section.Seed);
            relieved = false;
            Opened = Spills = 0;
            for (int i = 0; i < judgedAt.Length; i++)
            {
                judgedAt[i] = float.NegativeInfinity;
                Place(i, -1f, true);
            }
        }

        // ------------------------------------------------------------------ judging

        // What a pawn JudgeAt up the ladder does. `at` is the Time.time it happened; the authority throws out whoever is in
        // a false wardrobe. The checks call it to try a wardrobe without a pawn.
        public void Judge(int storey, int side) => Judge(Index(storey, side), Time.time, ObstacleClock.Authority);

        void Judge(int index, float at, bool throwOut)
        {
            if (index < 0 || index >= judgedAt.Length || Judged(index)) return;
            judgedAt[index] = at;
            if (trueWest[index / 2] == (Side(index) < 0)) { Opened++; return; }
            Spills++;
            if (throwOut) ThrowOut(index);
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

        // The section's relief: every true roof door opens (its lamp is lit), and no false wardrobe spills any more.
        public void Relieve()
        {
            Ready();
            relieved = true;
            for (int i = 0; i < judgedAt.Length; i++)
                if (!Judged(i) && trueWest[i / 2] == (Side(i) < 0)) Judge(i, Time.time, false);
        }

        void FixedUpdate()
        {
            if (judgedAt == null) return;
            float now = Time.time;
            bool authority = ObstacleClock.Authority;
            for (int i = 0; i < judgedAt.Length; i++)
            {
                if (!Judged(i))
                {
                    // A relieved stretch's false wardrobes stay as they are.
                    bool isTrue = trueWest[i / 2] == (Side(i) < 0);
                    if (authority && !(relieved && !isTrue) && SomeoneIn(judges[i])) Judge(i, now, true);
                    if (!Judged(i)) continue;
                }
                Place(i, now - judgedAt[i], false);
            }
        }

        // A wardrobe's roof door and pile `since` seconds after it was judged (negative: untouched). `at once`: put there
        // without sweeping (a new round).
        void Place(int index, float since, bool atOnce)
        {
            int side = Side(index);
            bool isTrue = trueWest[index / 2] == (side < 0);
            var lid = index < lids.Length ? lids[index] : null;
            if (lid != null)
            {
                // Hinged on its outer edge: the west one's board points east and swings up with a positive turn about z.
                float angle = isTrue ? -side * (float)(RoyalWardrobeRules.LidOpen * RoyalWardrobeRules.LidShare(since)) : 0f;
                var parent = lid.transform.parent;
                var local = lidHome[index] * Quaternion.Euler(0f, 0f, angle);
                var world = parent != null ? parent.rotation * local : local;
                if (atOnce) lid.transform.rotation = world;
                else lid.MoveRotation(world);
            }
            var pile = index < piles.Length ? piles[index] : null;
            if (pile != null)
            {
                float out1 = isTrue ? 0f : (float)(RoyalWardrobeRules.WardrobeIn * RoyalWardrobeRules.PileShare(since));
                var parent = pile.transform.parent;
                var local = pileHome[index] + pile.transform.localRotation * Vector3.back * out1;
                var world = parent != null ? parent.TransformPoint(local) : local;
                if (atOnce) pile.transform.position = world;
                else pile.MovePosition(world);
            }
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => Storeys;

        public void WriteNet(ref NetBlock block)
        {
            for (int k = 0; k < Storeys; k++)
            {
                int west = Code(k * 2), east = Code(k * 2 + 1);
                block.U8(west | (east << 4));
            }
        }

        int Code(int index) => RoyalWardrobeRules.DoorCode(Judged(index) ? Time.time - judgedAt[index] : -1);

        // Not the host: the host's wardrobes. One judged there is judged here (counted from when it was there); one
        // untouched there (a new round) is shut again here.
        public void ReadNet(ref NetBlock block)
        {
            for (int k = 0; k < Storeys; k++)
            {
                int v = block.ReadU8();
                if (judgedAt == null) continue;
                for (int half = 0; half < 2; half++)
                {
                    int index = k * 2 + half, code = half == 0 ? v & 15 : (v >> 4) & 15;
                    if (code == 0)
                    {
                        // A relieved stretch's roof doors stay open here (the host's open in its next state).
                        if (Judged(index) && !relieved)
                        {
                            judgedAt[index] = float.NegativeInfinity;
                            Place(index, -1f, true);
                        }
                        continue;
                    }
                    float at = Time.time - (float)RoyalWardrobeRules.DoorSince(code);
                    if (!Judged(index)) Judge(index, at, false);
                    else if (code < RoyalWardrobeRules.DoorSettled && Mathf.Abs(judgedAt[index] - at) > .3f) judgedAt[index] = at;
                }
            }
        }
    }
}
