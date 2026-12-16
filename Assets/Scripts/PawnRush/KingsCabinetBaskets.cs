using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using T = ChessFight.PawnRush.KingsCabinetTimes;

namespace ChessFight.PawnRush
{
    // ⑥ A department basket (국왕 집무실, R1111 design v0.1 ⑥, the catch-up stretch). It hangs at the end of a plank over the
    // document well - four off the ledge (13.2 m), three off the sill (17.6 m) - and goes up only with someone in it: a
    // winch feels the weight and hauls it BoardS later (whoever steps in meanwhile goes too), over the well to its window
    // and, after StayS there, lowers it back to its plank empty, Cycle after that first step. Of each place's baskets one
    // goes on (to the sill; to the King's room's hatch) and the others to the wrong offices' windows, where a 'rejected'
    // latch tips them out: down the well (the 8 m rule) to the place's checkpoint. The ropes cross in the dark overhead, so
    // which basket goes where is not seen. A rejected basket keeps a red flag on its pulley for the round; a basket that
    // took someone to the right window comes back with its gold approval plate up and a gold rope.
    // Every PC starts a basket when it sees someone in it (a puppet too: the pictures follow), and every PC knows from the
    // seed which basket is the right one, so the trip and the tip look the same everywhere; who rode what - the flags - is
    // judged only by the PC that simulates the characters (ObstacleClock.Authority) and sent in DepartmentBaskets' 2 bytes.
    // This object is the basket's floor middle at its plank, its parent the cabinet's frame.
    public sealed class DepartmentBasket : RampartMover, ICabinetPicture
    {
        public const float Size = 1.5f, Rim = .9f, Floor = .12f;
        public const float BoardS = 2f, RideS = 4.5f, StayS = 1.5f, BackS = 2f, Cycle = BoardS + RideS + StayS + BackS;
        public const float Over = 3.5f, TipAt = .25f, TipS = .45f, TipDeg = 95f, FloorGone = 1.2f, TipPush = 2.2f, TipKnock = .8f;
        public const float RopeTop = 26f;

        [SerializeField] int index, place;
        [SerializeField] Collider floor;
        [SerializeField] Renderer plate, flag, rope;
        [SerializeField] Material ropePlain, ropeGold;
        [SerializeField] Vector3 home;

        readonly List<ILaunchable> riders = new List<ILaunchable>();
        Vector3 dest;
        bool right, judged;
        double startedAt = double.NaN;

        public int Index => index;
        public int Place => place;
        public bool Right => right;
        public Vector3 Home => home;
        public Vector3 Destination => dest;
        public bool Approved { get; internal set; }
        public bool Rejected { get; internal set; }
        public int Riders { get; private set; }
        public int Trips { get; private set; }
        public int Tipped { get; private set; }
        public bool Moving => !double.IsNaN(startedAt) && ObstacleClock.Now - startedAt < Cycle;
        public event Action<Vector3> Dropped;

        public void Configure(int i, int placeIndex, Collider basketFloor, Renderer approvalPlate, Renderer rejectedFlag, Renderer ropePicture,
                              Material plainRope, Material goldRope, Vector3 homeFloor)
        {
            index = i;
            place = placeIndex;
            floor = basketFloor;
            plate = approvalPlate;
            flag = rejectedFlag;
            rope = ropePicture;
            ropePlain = plainRope;
            ropeGold = goldRope;
            home = homeFloor;
            dest = homeFloor;
        }

        // This round's trip (DepartmentBaskets, from the seed).
        public void SetTrip(Vector3 destination, bool rightOne)
        {
            dest = destination;
            right = rightOne;
        }

        public void Clear()
        {
            startedAt = double.NaN;
            judged = false;
            Approved = Rejected = false;
        }

        // Where the basket's floor middle is u seconds into a trip (parent's frame): at its plank for BoardS, up, over and
        // down to the window in RideS, StayS there, back the same way in BackS.
        public Vector3 Path(float u)
        {
            if (u < BoardS) return home;
            u -= BoardS;
            if (u < RideS) return Leg(u / RideS, home, dest);
            u -= RideS;
            if (u < StayS) return dest;
            u -= StayS;
            return Leg(Mathf.Clamp01(u / BackS), dest, home);
        }

        // Up out of one place, over, and straight down into the other: a curve through the points Over above each end.
        static Vector3 Leg(float k, Vector3 from, Vector3 to)
        {
            float high = Mathf.Max(from.y, to.y) + Over, s = T.Ease(k), r = 1f - s;
            Vector3 p1 = new Vector3(from.x, high, from.z), p2 = new Vector3(to.x, high, to.z);
            return r * r * r * from + 3f * r * r * s * p1 + 3f * r * s * s * p2 + s * s * s * to;
        }

        // 0 .. 1: how far a wrong basket is tipped, u seconds into its trip.
        float Tip(float u)
        {
            if (right) return 0f;
            float a = u - BoardS - RideS - TipAt;
            if (a < 0f || a > StayS - TipAt) return 0f;
            return a < TipS ? T.Ease(a / TipS) : 1f - T.Ease((a - TipS) / (StayS - TipAt - TipS));
        }

        // The way a wrong basket tips out: away from its window, toward the well's middle (parent's frame).
        Vector3 Outward()
        {
            Vector3 d = home - dest;
            d.y = 0f;
            return d.sqrMagnitude > .01f ? d.normalized : Vector3.forward;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = Vector3.zero;
            turn = Quaternion.identity;
            if (double.IsNaN(startedAt)) return;
            float u = (float)(time - startedAt);
            if (u < 0f || u >= Cycle) return;
            offset = Path(u) - home;
            float tip = Tip(u);
            if (tip > 0f) turn = Quaternion.AngleAxis(TipDeg * tip, Vector3.Cross(Vector3.up, Outward()));
        }

        // Characters whose feet are in the basket.
        int CountRiders(List<ILaunchable> who)
        {
            Vector3 centre = transform.position + transform.up * (Rim * .5f + .3f), half = new Vector3(Size * .5f, Rim * .5f + .7f, Size * .5f);
            int count = 0;
            foreach (var one in CabinetReach.Launchables(centre, half, transform.rotation))
            {
                Vector3 local = transform.InverseTransformPoint(one.LaunchFrom);
                if (Mathf.Abs(local.x) > Size * .5f || Mathf.Abs(local.z) > Size * .5f || local.y < -.3f || local.y > Rim + .4f) continue;
                count++;
                who?.Add(one);
            }
            return count;
        }

        protected override void FixedUpdate()
        {
            double now = ObstacleClock.Now + phase;
            float u = double.IsNaN(startedAt) ? -1f : (float)(now - startedAt);
            bool idle = u < 0f || u >= Cycle;
            riders.Clear();
            Riders = CountRiders(riders);
            if (idle && Riders > 0)
            {
                startedAt = now;
                judged = false;
                idle = false;
                u = 0f;
                Trips++;
            }
            if (!idle && !judged && u >= BoardS + RideS)
            {
                judged = true;
                if (ObstacleClock.Authority && Riders > 0)
                {
                    if (right) Approved = true;
                    else
                    {
                        Rejected = true;
                        Vector3 push = transform.parent.TransformDirection(Outward() * TipPush + Vector3.down);
                        foreach (var one in riders)
                        {
                            var hits = (one as Component)?.GetComponentInParent<IHitReceiver>();
                            if (hits == null) continue;
                            hits.ApplyHit(push, TipKnock, 0f, true);
                            Tipped++;
                            Dropped?.Invoke(one.LaunchFrom);
                        }
                    }
                }
            }
            float a = u - BoardS - RideS - TipAt;
            if (floor != null) floor.enabled = right || idle || a < 0f || a > FloorGone;
            base.FixedUpdate();
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            if (plate != null) plate.enabled = Approved;
            if (flag != null) flag.enabled = Rejected;
            if (rope == null) return;
            Vector3 top = transform.localPosition + Vector3.up * (Rim + .05f);
            rope.transform.localPosition = new Vector3(top.x, (top.y + RopeTop) * .5f, top.z);
            rope.transform.localScale = new Vector3(.05f, Mathf.Max(.05f, (RopeTop - top.y) * .5f), .05f);
            var m = Approved ? ropeGold : ropePlain;
            if (m != null) rope.sharedMaterial = m;
        }

        // Edit mode only (the validation's pictures): a trip as if started `ago` seconds before `time`.
        public void PretendForPicture(float ago, double time, bool approved, bool rejected)
        {
            if (Application.isPlaying) return;
            startedAt = ago < 0f ? double.NaN : time - ago;
            Approved = approved;
            Rejected = rejected;
        }
    }

    // ⑥ The department baskets together: which basket of each place goes on (from the section's seed, OnSection: the
    // same on every PC for the round; the C# draw is not the layout script's Python one) and, online, the flags (2 bytes:
    // each basket's 'rejected' and 'approved').
    public sealed class DepartmentBaskets : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        public static readonly int[] PerPlace = { 4, 3 };

        [SerializeField] DepartmentBasket[] baskets = new DepartmentBasket[0];   // the ledge's four, then the sill's three
        [SerializeField] Vector3[] rightWindows = new Vector3[0];                // [place]: where the right basket goes
        [SerializeField] Vector3[] wrongLedge = new Vector3[0], wrongSill = new Vector3[0];
        [SerializeField] int salt = 1111;

        int[] rightOf;

        public int Count => baskets.Length;
        public DepartmentBasket this[int k] => baskets[k];
        public int RightOf(int place) { Ready(); return rightOf[place]; }

        public void Configure(DepartmentBasket[] all, Vector3[] right, Vector3[] wrongFromLedge, Vector3[] wrongFromSill)
        {
            baskets = all;
            rightWindows = right;
            wrongLedge = wrongFromLedge;
            wrongSill = wrongFromSill;
        }

        void Awake() => Ready();

        void Ready()
        {
            if (rightOf != null) return;
            rightOf = new int[PerPlace.Length];
            Draw(1);
        }

        // The right basket of each place from a seed; the others go to the place's wrong windows in turn.
        public void Draw(int seed)
        {
            if (rightOf == null) rightOf = new int[PerPlace.Length];
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            int k = 0;
            for (int place = 0; place < PerPlace.Length; place++)
            {
                rightOf[place] = rng.Next(PerPlace[place]);
                var wrong = place == 0 ? wrongLedge : wrongSill;
                int w = 0;
                for (int i = 0; i < PerPlace[place]; i++, k++)
                {
                    bool right = i == rightOf[place];
                    Vector3 to = right ? rightWindows[place] : wrong[Mathf.Min(w++, wrong.Length - 1)];
                    if (k < baskets.Length && baskets[k] != null) baskets[k].SetTrip(to, right);
                }
            }
        }

        public void OnSection(PawnRushSection section)
        {
            Ready();
            Draw(section.Seed);
            foreach (var basket in baskets)
                if (basket != null) basket.Clear();
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => 2;

        public void WriteNet(ref NetBlock block)
        {
            int bits = 0;
            for (int k = 0; k < baskets.Length && k < 7; k++)
            {
                if (baskets[k] == null) continue;
                if (baskets[k].Rejected) bits |= 1 << k;
                if (baskets[k].Approved) bits |= 1 << (7 + k);
            }
            block.U8(bits & 255);
            block.U8((bits >> 8) & 255);
        }

        // Not the host: the host's flags, for the pictures (a new round there clears them here).
        public void ReadNet(ref NetBlock block)
        {
            int b0 = block.ReadU8();
            int b1 = block.ReadU8();
            int bits = b0 | (b1 << 8);
            for (int k = 0; k < baskets.Length && k < 7; k++)
            {
                if (baskets[k] == null) continue;
                baskets[k].Rejected = (bits & (1 << k)) != 0;
                baskets[k].Approved = (bits & (1 << (7 + k))) != 0;
            }
        }
    }
}
