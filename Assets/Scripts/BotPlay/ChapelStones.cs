using System;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.BotPlay
{
    // The Royal Chapel's things to leap over (R1186 on the prepared ways, R1152): the font's thirty dishes and shells in three rings
    // that go against each other, change places and run back; the organ's six trumpets that blare by a score; the seven censers that
    // swing across the way. All of it is the clock's and the round's seed's (RoyalChapelRules), and in the course's own frame.
    public abstract class ChapelStones : Stones
    {
        int seed = 1;
        public int Seed { get => seed; set { if (value != seed) { seed = value; Forget(); } } }     // (the round's)
        protected const float Back = .95f;            // m before the brink one waits: room for the run up to it

        protected ChapelStones(float ahead) : base(ahead) { }

        protected static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        protected static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);

        protected static Vector3 Disc(Vector3 c, Vector3 to, float r)
        {
            float dx = to.x - c.x, dz = to.z - c.z, d = Mathf.Sqrt(dx * dx + dz * dz), k = d > r ? r / d : 1f;
            return new Vector3(c.x + dx * k, c.y, c.z + dz * k);
        }
    }

    // ① From the entry's balcony by the wide ring's shells and the outer dishes to the inner ones, round the ends of the two walls
    // of water, and out again to the east landing or the west one.
    public sealed class DishStones : ChapelStones
    {
        const int Side = 8, East = RC.DishCount + Side, West = East + 1;
        const float R = (float)RC.DishR, Y = (float)RC.DishTop, LaneApart = 1.4f, RankApart = 1.15f;
        // m from a wall's middle line: there it takes a body (12-26: sixteen bots swept off, all of them from .4 to .63); what a leap keeps
        // off it on its way, as it comes down, and a step further on, for it slides that far; where a dish begins to shy from it.
        const float WallTakes = .64f, WallBy = .75f, WallLand = 1.05f, WallSlide = .8f, WallNear = 2.1f, WallIn = (float)RC.WallIn, FontX = (float)RC.FontX, FontZ = (float)RC.FontZ;
        static readonly float wallSin = (float)Math.Sin(RC.WallA * Math.PI / 180), wallCos = (float)Math.Cos(RC.WallA * Math.PI / 180);

        // (RoyalChapelRules.WallOff, asked for some ten thousand times a second here)
        static float WallOff(float x, float z)
        {
            float px = Mathf.Abs(x - FontX), pz = z - FontZ, side = px * wallCos - pz * wallSin, over = Mathf.Max(0f, WallIn - px * wallSin - pz * wallCos);
            return over <= 0f ? Mathf.Abs(side) : Mathf.Sqrt(side * side + over * over);
        }

        public DishStones() : base(18f) { }

        public override string Name => "떠다니는 접시 밟고 건너기";
        public override int Count => RC.DishCount;
        public override int Lanes => Side;
        public override int All => West + 1;
        protected override float Reach => 5.6f;
        protected override float Wide => 9.5f;
        protected override float Fall => 24f;
        public override int Room => 2;

        static float Lane(int k) => (k % Side - (Side - 1f) * .5f) * LaneApart;

        static Vector3 Point(double a, double r, double y)
        {
            RC.FontPoint(a, r, out double x, out double z);
            return V(x, y, z);
        }

        public override Vector3 At(int k, double t)
        {
            if (Sets(k)) return V(Lane(k - Count), RC.Ground, RC.BalconyZ1);
            if (Over(k)) return Point(k == East ? 90 + RC.LandingYaw : 270 - RC.LandingYaw, RC.LandingMid, RC.LandingY);
            var s = RC.DishAtTime(t, Seed, k);
            return Point(s.Angle, s.Out, RC.DishTop);
        }

        public override Vector3 Nearest(int k, Vector3 to, double t, float inside)
        {
            if (Sets(k)) return new Vector3(Mathf.Clamp(to.x, Lane(k - Count) - .6f, Lane(k - Count) + .6f), (float)RC.Ground, Mathf.Clamp(to.z, 1.2f, (float)RC.BalconyZ1 - inside));
            if (k < Count)
            {
                var c = Where(k, t);
                var p = Disc(c, to, R - inside);
                float off = WallLand + .05f - WallOff(p.x, p.z);
                return off <= 0f || inside < Inside ? p : Disc(c, p + Away(p) * off, R - inside);
            }
            RC.FontPolar(RC.FontX + Math.Abs(to.x - RC.FontX), to.z, out double a, out double r);
            if (a > 180) a = RC.LandingA0;
            a = Math.Max(RC.LandingA0 + 1.5, Math.Min(RC.LandingA1 - 1.5, a));
            r = Math.Max(RC.LandingIn + inside, Math.Min(19, r));
            return Point(k == East ? a : 360 - a, r, RC.LandingY);
        }

        public override bool On(int k, Vector3 p, double t)
        {
            if (p.y > Y + .55f || p.y < Y - .5f) return false;
            return Flat(p - Where(k, t)) < R + .14f;
        }

        // (it goes round like a horse on a carousel, and turns as it does)
        public override Vector3 Carried(int k, Vector3 p, double t)
        {
            if (k >= Count) return default;
            var c = Where(k, t);
            var v = (Where(k, t + .1) - Where(k, t - .1)) * 5f;
            float x = c.x - FontX, z = c.z - FontZ, w = (v.x * z - v.z * x) / Mathf.Max(1f, x * x + z * z);
            return new Vector3(v.x + w * (p.z - c.z), 0f, v.z - w * (p.x - c.x));
        }

        protected override float Yet(int k, Vector3 at)
        {
            if (Sets(k)) return 14f;
            RC.FontPolar(RC.FontX + Math.Abs(at.x - RC.FontX), at.z, out double a, out double r);
            bool past = a < RC.WallA;
            return past ? 2.5f + (float)Math.Max(0, RC.WideR - r) * .3f + (float)Math.Max(0, 78 - a) * .05f : 6f + (float)Math.Max(0, r - RC.InnerR) * .35f;
        }

        protected override bool Bad(int k, Vector3 at, double t) => WallOff(at.x, at.z) < WallTakes;

        protected override bool Barred(Vector3 from, Vector3 to, double t)
        {
            if (WallOff(to.x, to.z) < WallLand) return true;
            var way = to - from;
            for (int i = 1; i <= 4; i++)
            {
                var p = from + way * (i * .2f);
                if (WallOff(p.x, p.z) < WallBy) return true;
            }
            var on = to + way * (.4f / Mathf.Max(.5f, Flat(way)));
            return WallOff(on.x, on.z) < WallSlide;
        }

        // Straight away from the nearer wall, there.
        static Vector3 Away(Vector3 p)
        {
            var d = new Vector3(WallOff(p.x + .1f, p.z) - WallOff(p.x - .1f, p.z), 0f, WallOff(p.x, p.z + .1f) - WallOff(p.x, p.z - .1f));
            float m = Flat(d);
            return m > 1e-4f ? d * (1f / m) : default;
        }

        // Off the wall it is about to go through.
        public override Vector3 Shy(int k, double t)
        {
            if (k >= Count) return default;
            var c = Where(k, t);
            float off = WallOff(c.x, c.z);
            return off > WallNear ? default : Away(c) * Mathf.Min(.9f, WallNear - off);
        }

        public override int Places => 16;
        public override Vector3 Place(int i) => new Vector3(Lane(i), (float)RC.Ground, (float)RC.BalconyZ1 - Back - RankApart * (i / Side));
        public override bool Near(Vector3 p) => p.y > -1.6f && p.y < 1f && Mathf.Abs(p.x - FontX) < 17f && p.z > 1f && p.z < FontZ + 17f;
        public override bool Before(Vector3 p) => Mathf.Abs(p.y) < .6f && p.z > 1.2f && p.z < (float)RC.BalconyZ1 + .2f && Mathf.Abs(p.x) < (float)RC.EntryHalf;
    }

    // ④ From the organ's walk south from trumpet to trumpet, each a step higher, to the west gallery.
    public sealed class TrumpetStones : ChapelStones
    {
        const int Walk = RC.TrumpetCount, Gallery = Walk + 1;
        const float Half = (float)RC.TrumpetWide * .5f, X0 = (float)RC.TrumpetX0 + .4f;
        // The grille beside the gallery: whoever leaps from the last one is past its corner by then.
        const float GrilleZ = (float)RC.GrilleZ1 + .32f, GrilleX = (float)RC.GalleryX1 - .33f;

        public TrumpetStones() : base(12f) { }

        public override string Name => "나팔관 건너기";
        public override int Count => RC.TrumpetCount;
        public override int Lanes => 1;
        public override int All => RC.TrumpetCount + 2;
        protected override float Reach => 3f;
        protected override float Fall => 20f;
        protected override int Lead => 0;
        public override int Room => 4;
        public override float Breadth => .95f;
        protected override float Early => .3f;        // (each a step up: one is in what comes out of it sooner)

        // How far out one stands on each of them: the way bends to the gallery, which reaches less far.
        static float Stays(int k) => (float)RC.TrumpetX1 - .6f - .52f * k;
        public override Vector3 Shy(int k, double t) => k < Count ? new Vector3((X0 + Stays(k)) * .5f - (float)RC.TrumpetMid, 0f, 0f) : default;
        public override float Keeps(int k) => k < Count ? (Stays(k) - X0) * .5f : 0f;

        public override Vector3 At(int k, double t) => k == Walk ? V(RC.TrumpetMid, RC.LedgeY, RC.LedgeSouth) : k == Gallery ? V(-27, RC.GalleryY, RC.GalleryZ1)
            : V(RC.TrumpetMid, RC.TrumpetTop(k), RC.TrumpetZ(k));

        public override Vector3 Nearest(int k, Vector3 to, double t, float inside)
        {
            float x1 = k < Count ? Mathf.Min((float)RC.TrumpetEnd(k) - .4f, Stays(k) + .5f) : (float)(k == Walk ? RC.TrumpetX1 : RC.GalleryX1) - .5f,
                  x = Mathf.Clamp(to.x, k == Walk ? X0 - 1.2f : X0, x1);
            if (k == Walk) return new Vector3(x, (float)RC.LedgeY, Mathf.Clamp(to.z, (float)RC.LedgeSouth + inside, (float)(RC.LedgeSouth + RC.LedgeWalk)));
            if (k == Gallery) return new Vector3(x, (float)RC.GalleryY, Mathf.Min(to.z, (float)RC.GalleryZ1 - inside));
            float z = (float)RC.TrumpetZ(k), h = Mathf.Max(.12f, Half - inside);
            return new Vector3(x, (float)RC.TrumpetTop(k), Mathf.Clamp(to.z, z - h, z + h));
        }

        public override bool On(int k, Vector3 p, double t)
        {
            float y = (float)RC.TrumpetTop(k);
            return p.y > y - .4f && p.y < y + .5f && Mathf.Abs(p.z - (float)RC.TrumpetZ(k)) < Half + .14f && p.x < (float)RC.TrumpetEnd(k) + .15f;
        }

        public override Vector3 Carried(int k, Vector3 p, double t) => default;
        protected override float Yet(int k, Vector3 at) => (k == Walk ? Count + 1 : Count - k) * 1.55f;
        // (and until one is up out of it)
        protected override bool Bad(int k, Vector3 at, double t) => RC.TrumpetUntil(t, Seed, k) < .22;
        protected override bool Barred(Vector3 from, Vector3 to, double t)
        {
            if (to.z > GrilleZ || from.z < GrilleZ) return false;
            return from.x + (to.x - from.x) * (from.z - GrilleZ) / (from.z - to.z) > GrilleX;
        }

        public override int Places => 5;
        public override Vector3 Ahead => Vector3.back;
        public override Vector3 Place(int i) => new Vector3((float)RC.TrumpetMid + (2 - i) * .85f, (float)RC.LedgeY, (float)RC.LedgeSouth + Back * .9f);
        public override int Rank(int place) => 0;
        public override int LaneOf(int place) => Walk;
        public override bool Near(Vector3 p) => p.y > (float)RC.LedgeY - 1f && p.y < (float)RC.GalleryY + 1f && p.x < (float)RC.TrumpetX1 + 1f
            && p.z > (float)RC.GalleryZ1 - 1f && p.z < (float)RC.LedgeSouth + 1.7f;
        public override bool Before(Vector3 p) => Mathf.Abs(p.y - (float)RC.LedgeY) < .5f && p.z > (float)RC.LedgeSouth - .15f && p.z < (float)RC.LedgeSouth + 1.6f && p.x < (float)RC.TrumpetX1 + .6f;
    }

    // ⑥ From the east gallery's ledge over the crossing from censer to censer as they draw level, to the ledge before the altar.
    public sealed class CenserStones : ChapelStones
    {
        const int From = RC.CenserCount, Side = 4, To = From + Side;
        const float R = (float)RC.PlateR;

        public CenserStones() : base(13f) { }

        public override string Name => "흔들리는 향로 건너기";
        public override int Count => RC.CenserCount;
        public override int Lanes => Side;
        public override int All => To + 1;
        protected override float Reach => 4.6f;
        protected override float Fall => 26f;
        public override int Room => 2;

        static double Lane(int k) => -2.2 + 1.55 * (k % Side);

        static Vector3 On(double s, double d, double y)
        {
            RC.BridgeFrame.To(d, s, out double x, out double z);
            return V(x, y, z);
        }

        static double Far => RC.BridgeRun - RC.CenserLedge;

        public override Vector3 At(int k, double t)
        {
            if (Sets(k)) return On(RC.CenserLedge, Lane(k - From), RC.GalleryY);
            if (Over(k)) return On(Far, 0, RC.AltarY);
            RC.CenserAt(t, Seed, k, out double d, out double top, out _);
            return On(RC.CenserMid(k), d, top);
        }

        public override Vector3 Nearest(int k, Vector3 to, double t, float inside)
        {
            if (k < From) return Disc(Where(k, t), to, R - inside);
            RC.OnBridge(to.x, to.z, out double s, out double d);
            if (Over(k)) return On(Math.Max(Far + inside, s), Math.Max(RC.LedgeLeft + .4, Math.Min(RC.LedgeRight - .4, d)), RC.AltarY);
            return On(Math.Max(0, Math.Min(RC.CenserLedge - inside, s)), Math.Max(Lane(k - From) - .7, Math.Min(Lane(k - From) + .7, d)), RC.GalleryY);
        }

        public override bool On(int k, Vector3 p, double t)
        {
            var c = Where(k, t);
            return p.y > c.y - .5f && p.y < c.y + .55f && Flat(p - c) < R + .14f;
        }

        protected override float Yet(int k, Vector3 at) => (Sets(k) ? Count + 1 : Count - k) * 1.5f;

        public override int Places => 8;
        public override Vector3 Ahead => new Vector3((float)RC.BridgeFrame.Fx, 0f, (float)RC.BridgeFrame.Fz);
        public override Vector3 Place(int i) => On(RC.CenserLedge - Back - 1.15 * (i / Side), Lane(i), RC.GalleryY);
        public override bool Near(Vector3 p)
        {
            if (p.y < (float)RC.GalleryY - 1.5f || p.y > (float)RC.AltarY + 1f) return false;
            RC.OnBridge(p.x, p.z, out double s, out double d);
            return s > 0 && s < RC.BridgeRun && Math.Abs(d) < 8;
        }

        public override bool Before(Vector3 p)
        {
            RC.OnBridge(p.x, p.z, out double s, out double d);
            return Mathf.Abs(p.y - (float)RC.GalleryY) < .6f && s > .2 && s < RC.CenserLedge + .2 && d > RC.LedgeLeft - .3 && d < RC.LedgeRight + .3;
        }
    }
}
