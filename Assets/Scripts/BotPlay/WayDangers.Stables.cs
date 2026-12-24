using ChessFight.PawnRush;
using UnityEngine;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.BotPlay
{
    // The knight stables' devices for the prepared ways (RouteCourse), each by the game's own law (KnightStablesTimes: a function
    // of the clock alone). The way planner has none of them: it knows no way through the stables, there the route's rules have
    // the bots (PawnRushBotRunner.Stables.cs). (12-24: 114 of the first match's 136 knock-downs were at the hay stair's foot, at
    // the very moments its bales come down.)
    public abstract class StablesDanger : KindDanger
    {
        protected const float Body = .3f;
        protected readonly Transform At;
        Bounds all;

        protected StablesDanger(Behaviour of) : base(of)
        {
            At = of.transform;
            Box = new Bounds(At.position + Vector3.down * 1000f, Vector3.zero);
        }

        protected void Reach(Vector3 lo, Vector3 hi) => all = WayDangers.BoxOf(At, lo, hi);

        public override Bounds RouteBox => all;

        public override void MarkRoute(IWayMarks into, double t, double half)
        {
            if (Off || !(into is IRouteMarks route)) return;
            into.Where(all, p => Hit(At.InverseTransformPoint(p), t, half, route.Air, route.Hands), false);
        }

        // Feet at `p` (the device's own frame) at some moment of [t - half, t + half]; off the floor, on a wall by the hands.
        protected abstract bool Hit(Vector3 p, double t, double half, bool air, bool hands);
    }

    // The hay stair's loose bales, two piles of three columns taken away and thrown back every 15 s: solid and a step up while
    // they are there, nothing to stand on or to climb while they are gone, and coming down they floor whoever is on their spot.
    public sealed class HayDanger : StablesDanger
    {
        const float In = .15f;                         // m inside a column's sides from which a body is in it or on it
        readonly Vector3[] lo, hi;

        public HayDanger(HayPiles piles) : base(piles)
        {
            Vector3[] centres = WayDangers.Read<Vector3[]>(piles, "centres"), sizes = WayDangers.Read<Vector3[]>(piles, "sizes");
            lo = new Vector3[centres.Length];
            hi = new Vector3[centres.Length];
            Vector3 a = centres[0], b = a;
            for (int k = 0; k < centres.Length; k++)
            {
                lo[k] = centres[k] - sizes[k] * .5f;
                hi[k] = centres[k] + sizes[k] * .5f;
                a = Vector3.Min(a, lo[k]);
                b = Vector3.Max(b, hi[k]);
            }
            Reach(a - new Vector3(Body, .5f, .8f), b + new Vector3(Body, 2.3f, Body));
        }

        protected override bool Hit(Vector3 p, double t, double half, bool air, bool hands)
        {
            for (int k = 0; k < lo.Length; k++)
            {
                Vector3 a = lo[k], b = hi[k];
                if (p.z < a.z - .8f || p.z > b.z + Body || p.x < a.x - Body || p.x > b.x + Body || p.y > b.y + 2.3f || p.y < a.y - .5f) continue;
                int pile = k / T.HayLoose, c = k % T.HayLoose;
                // (HayPiles strikes once as a bale is .4 down, from the spot's foot to 2.2 m over its top; then it lands)
                double fall = T.Mod(t - T.HayAt[pile], T.HayCycle) - T.HayThrow[T.HayLoose - 1 - c] - T.HayLift;
                if (p.z > a.z - Body && fall + half > T.HayFall * .3 && fall - half < T.HayFall + .1) return true;
                bool over = p.z > a.z + In && p.z < b.z - In;
                bool was = T.HayColumn(pile, c, t - half, out _) == 0, still = T.HayColumn(pile, c, t + half, out _) == 0;
                if (was && still)
                {
                    if (over && p.y < b.y - .3f) return true;
                }
                else if (!was && !still)
                {
                    if (over && !air && !hands && Mathf.Abs(p.y - b.y) < .2f) return true;
                    if (hands && p.z <= a.z + .05f && p.y + .35f < b.y) return true;
                }
            }
            return false;
        }
    }

    // The loft's four hatches: no floor while the lid hangs open, and the broom that sweeps whoever is before it into the hole.
    public sealed class HatchDanger : StablesDanger
    {
        readonly float x0, x1, y;

        public HatchDanger(HayHatches hatches) : base(hatches)
        {
            x0 = WayDangers.Read<float>(hatches, "walkX0");
            x1 = WayDangers.Read<float>(hatches, "walkX1");
            y = WayDangers.Read<float>(hatches, "floorY");
            Reach(new Vector3(x0 - Body, y - .5f, T.HatchZ[0] - T.HatchL - T.SweepL - 1f), new Vector3(x1 + Body, y + 2f, T.HatchZ[T.HatchZ.Length - 1] + T.HatchL));
        }

        protected override bool Hit(Vector3 p, double t, double half, bool air, bool hands)
        {
            for (int i = 0; i < T.HatchZ.Length; i++)
            {
                float south = T.HatchZ[i] - T.HatchL * .5f, north = T.HatchZ[i] + T.HatchL * .5f;
                if (p.z > north || p.z < south - T.SweepL - 1.2f) continue;
                int a = T.Hatch(i, t - half, out _), b = T.Hatch(i, t + half, out _);
                if (a >= 2 && b >= 2 && !air && !hands && p.z > south + .2f && p.z < north - .2f && p.y < y + .4f) return true;
                if (a != 3 && b != 3) continue;
                // (the head goes over 1.5 m in half a second; HayHatches.Sweep's box: 0.3 m each side of it, 2 m up)
                float rest = south - T.SweepL - .3f, u = rest + T.Broom(i, t - half, out _), v = rest + T.Broom(i, t + half, out _);
                if (p.z > Mathf.Min(u, v) - .3f - Body && p.z < Mathf.Max(u, v) + .3f + Body) return true;
            }
            return false;
        }
    }

    // The forge's three chimneys: sparks over 3 m of the catwalk, whoever is in them goes down the roof.
    public sealed class ChimneyDanger : StablesDanger
    {
        readonly float x0, x1, y;

        public ChimneyDanger(ForgeChimneys forge) : base(forge)
        {
            x0 = WayDangers.Read<float>(forge, "walkX0") - .1f - Body;
            x1 = WayDangers.Read<float>(forge, "walkX1") + .1f + Body;
            y = WayDangers.Read<float>(forge, "floorY");
            Reach(new Vector3(x0, y - .5f, T.ChimneyZ[0] - T.GustL), new Vector3(x1, y + 2f, T.ChimneyZ[T.ChimneyZ.Length - 1] + T.GustL));
        }

        protected override bool Hit(Vector3 p, double t, double half, bool air, bool hands)
        {
            for (int i = 0; i < T.ChimneyZ.Length; i++)
                if (Mathf.Abs(p.z - T.ChimneyZ[i]) < T.GustL * .5f + Body && (T.Chimney(i, t - half) == 2 || T.Chimney(i, t + half) == 2)) return true;
            return false;
        }
    }

    // The tack wall: a strap that is lifted away shakes off whoever is on it or beside it, and its place holds nobody for 4 s.
    public sealed class TackDanger : StablesDanger
    {
        readonly Vector3[] face;                       // each strap's middle, the wall's frame

        public TackDanger(TackWall wall) : base(wall)
        {
            var straps = WayDangers.Read<Collider[]>(wall, "straps");
            face = new Vector3[straps.Length];
            Vector3 a = Vector3.positiveInfinity, b = Vector3.negativeInfinity;
            for (int k = 0; k < straps.Length; k++)
            {
                face[k] = At.InverseTransformPoint(straps[k].transform.position);
                a = Vector3.Min(a, face[k]);
                b = Vector3.Max(b, face[k]);
            }
            Reach(a - new Vector3(1.2f, 1.7f, 1.4f), b + new Vector3(1.2f, .8f, .3f));
        }

        protected override bool Hit(Vector3 p, double t, double half, bool air, bool hands)
        {
            if (!hands) return false;
            for (int k = 0; k < face.Length; k++)
            {
                int c = k / T.TackRows, r = k % T.TackRows;
                float x = Mathf.Abs(p.x - face[k].x), up = Mathf.Abs(p.y + .5f - face[k].y - .05f);
                if (x > .9f || up > 1.1f) continue;
                bool gone = T.Tack(c, r, t + half) == 2;
                if (!gone) continue;
                if (T.Tack(c, r, t - half) != 2) { if (x < .7f + .2f && up < .6f + .45f) return true; }
                else if (x < .55f + .2f && up < (KnightStablesBuilder.RowH - .14f) * .5f + .45f) return true;
            }
            return false;
        }
    }

    public static partial class WayDangers
    {
        static void BuildStables(PawnRushRound round, BotWorld world, System.Collections.Generic.List<WayDanger> into)
        {
            Add<HayPiles>(round, world, into, c => new HayDanger(c));
            Add<HayHatches>(round, world, into, c => new HatchDanger(c));
            Add<ForgeChimneys>(round, world, into, c => new ChimneyDanger(c));
            Add<TackWall>(round, world, into, c => new TackDanger(c));
        }
    }
}
