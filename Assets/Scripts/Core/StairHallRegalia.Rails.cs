using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    using V3 = StairHallVault.V3;
    using Part = StairHallVault.Part;
    using Kind = StairHallVault.Kind;

    // The hall's railings (R1191; the user, 12-25: "난간이 없어. 기획 의도상 서로 밀고 다이빙하며 바닥으로 떨구기 위해 난간이 없는
    // 편이 더 좋지만, '대계단 현관홀'이란 컨셉에서, 계단에 난간이 없이 바닥만 있는건 외관상 어색해"): the way a palace lines the
    // route of its guests - gilt posts with velvet ropes between them. They close every open edge to the eye and nothing to
    // a pawn: no colliders, the ropes give way (RopeRail) and whoever is shoved goes over the side as before. The posts
    // stand just outside the walked edge, on the cornice.
    //
    // Left open: where the way goes on over a gap (the stones, the dive gaps, the jump), where the two hammers swing
    // through, in front of the two fans, and where the last stair runs out onto the dais.
    public static partial class StairHallRegalia
    {
        public enum PostKind { Slim, Newel, Lantern, Mast }

        // `At` the walked edge's point the post stands beside, `Out` away from the floor (at a corner the two sides' sum),
        // `Face` the way its front looks.
        public struct Post
        {
            public V3 At, Out, Face;
            public PostKind Kind;
            public V3 Foot => At + Out * (Kind == PostKind.Slim ? LedgeOut : Kind == PostKind.Mast ? MastOut : NewelOut);
        }

        // Posts in a row with ropes from each to the next.
        public sealed class Rail
        {
            public string Name;
            public readonly List<Post> Posts = new List<Post>();
        }

        public const double RopeHigh = .9, RopeLow = .52, RopeSag = .17, PostSpacing = 2.15, NewelOut = .17, NewelHalf = .16;

        public static List<Rail> Rails()
        {
            var all = new List<Rail>();
            Landing(all);
            Func<string, Rail> New = name => { var r = new Rail { Name = name }; all.Add(r); return r; };
            // the curving stair's open side, broken where each hammer swings out over it
            Along(New("curving stair 1"), Curving, -1, 298.6, 318.6, PostKind.Slim, PostKind.Newel);
            Along(New("curving stair 2"), Curving, -1, 325.4, 346.6, PostKind.Newel, PostKind.Newel);
            Along(New("curving stair 3"), Curving, -1, 353.4, 371.6, PostKind.Newel, PostKind.Lantern);
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? " inner" : " outer";
                Along(New("north landing" + tag), North, side, 440.5, 481.5, PostKind.Newel, PostKind.Newel);
                for (int i = 0; i < 2; i++) Along(New(Dives[i].Name + tag), Dives[i], side, Dives[i].A + .6, Dives[i].B - .6, PostKind.Newel, PostKind.Newel);
            }
            // the third dive landing, the windy way and the last stair are one run: one newel where the stair begins
            var outer = New("windy way outer");
            Along(outer, Dives[2], 1, 560.9, 574.6, PostKind.Newel, PostKind.Slim);
            Along(outer, Windy, 1, 581.4, 633.9, PostKind.Slim, PostKind.Slim);
            Along(outer, Last, 1, 641.4, 708.6, PostKind.Newel, PostKind.Slim);
            // round the stair's end and the doorstep's free corner to the dais, and along the dais to the crystal bridge
            CornerPost(outer, Polar(Last.To, Last.Outer(Last.To), DaisTop), Out(Last.To), On(Last.To));
            V3 e = StepWay, n = StepNorth;
            outer.Posts.Add(new Post { At = Doorstep(StepLong, StairEndOnStep), Out = e + On(Last.To), Face = On(Last.To), Kind = PostKind.Slim });
            outer.Posts.Add(new Post { At = Doorstep(StepLong, StepHalf), Out = e + n, Face = n, Kind = PostKind.Newel });
            Dais(outer, 11.6, MastAngle, PostKind.Lantern, PostKind.Mast);
            var inner = New("windy way inner 1");
            Along(inner, Dives[2], -1, 560.9, 574.6, PostKind.Newel, PostKind.Slim);
            Along(inner, Windy, -1, 580.6, 586.8, PostKind.Slim, PostKind.Newel);
            Along(New("windy way inner 2"), Windy, -1, 601.2, 613.6, PostKind.Newel, PostKind.Newel);
            inner = New("last stair inner");
            Along(inner, Windy, -1, 628.4, 633.2, PostKind.Newel, PostKind.Slim);
            Along(inner, Last, -1, 641.4, 692, PostKind.Newel, PostKind.Lantern);
            Dais(New("dais west"), 180 - MastAngle, 331, PostKind.Mast, PostKind.Lantern);
            // the balcony's front, either side of the crystal bridge
            for (int side = -1; side <= 1; side += 2)
                Line(New(side < 0 ? "balcony west" : "balcony east"), new V3(side * BalconyMast, DaisTop, BalconyFront), new V3(side * 7.35, DaisTop, BalconyFront), new V3(0, 0, -1), PostKind.Mast, PostKind.Newel, true);
            return all;
        }

        // The central landing (x -14..14, z 51..66) and the spiral's foot off its corner; the podium and the stair's newels
        // close the rest.
        static void Landing(List<Rail> all)
        {
            V3 south = new V3(0, 0, -1), north = new V3(0, 0, 1), east = new V3(1, 0, 0), west = new V3(-1, 0, 0);
            const double y = StairHallVault.LandingFloor;
            var a = new Rail { Name = "landing west" };
            Line(a, new V3(-9.35, y, 51), new V3(-13.6, y, 51), south, PostKind.Newel, PostKind.Slim, true);
            CornerPost(a, new V3(-14, y, 51), south, west);
            Line(a, new V3(-14, y, 53.0), new V3(-14, y, 64.0), west, PostKind.Slim, PostKind.Slim, true);
            CornerPost(a, new V3(-14, y, 66), west, north);
            Line(a, new V3(-12.0, y, 66), new V3(3.4, y, 66), north, PostKind.Slim, PostKind.Newel, true);
            all.Add(a);
            var b = new Rail { Name = "landing foot" };
            Line(b, new V3(4, y, 66.6), new V3(4, y, 67.8), west, PostKind.Newel, PostKind.Newel, false);
            b.Posts.RemoveAt(1);
            CornerPost(b, new V3(4, y, StairFootNorth), west, north);
            Line(b, new V3(6.0, y, StairFootNorth), new V3(11.6, y, StairFootNorth), north, PostKind.Slim, PostKind.Newel, true);
            all.Add(b);
            var c = new Rail { Name = "landing east" };
            Line(c, new V3(14, y, 58.3), new V3(14, y, 63.1), east, PostKind.Newel, PostKind.Lantern, true);
            all.Add(c);
        }

        public const double StairFootNorth = 68.39;   // GrandStairHallBuilder.SpiralFootNorth

        static void CornerPost(Rail rail, V3 at, V3 before, V3 after) =>
            rail.Posts.Add(new Post { At = at, Out = before + after, Face = before, Kind = PostKind.Lantern });

        static void Line(Rail rail, V3 a, V3 b, V3 o, PostKind first, PostKind last, bool fill)
        {
            int n = fill ? Math.Max(1, (int)Math.Round((b - a).Length / PostSpacing)) : 1;
            for (int i = 0; i <= n; i++)
                rail.Posts.Add(new Post { At = a + (b - a) * (i / (double)n), Out = o, Face = o, Kind = i == 0 ? first : i == n ? last : PostKind.Slim });
        }

        // Along a floor's inner (-1) or outer (1) edge from angle a to b.
        static void Along(Rail rail, Deck d, int side, double a, double b, PostKind first, PostKind last)
        {
            double r = side < 0 ? d.Inner((a + b) * .5) : d.Outer((a + b) * .5), length = (b - a) * Math.PI / 180 * r;
            int n = Math.Max(1, (int)Math.Round(length / PostSpacing));
            for (int i = 0; i <= n; i++)
            {
                double phi = a + (b - a) * i / n;
                rail.Posts.Add(new Post
                {
                    At = Polar(phi, side < 0 ? d.Inner(phi) : d.Outer(phi), d.Top(phi)), Out = Out(phi) * side, Face = Out(phi) * side,
                    Kind = i == 0 ? first : i == n ? last : PostKind.Slim,
                });
            }
        }

        // Where the last stair's end meets the doorstep's outer side, metres north of the doorstep's middle.
        const double StairEndOnStep = .345;

        const double DaisEdge = 8.0;

        static void Dais(Rail rail, double a, double b, PostKind first, PostKind last)
        {
            int n = (int)Math.Ceiling((b - a) * Math.PI / 180 * DaisEdge / PostSpacing - .2);
            for (int i = 0; i <= n; i++)
            {
                double phi = a + (b - a) * i / n;
                rail.Posts.Add(new Post { At = Polar(phi, DaisEdge, DaisTop), Out = Out(phi), Face = Out(phi), Kind = i == 0 ? first : i == n ? last : PostKind.Slim });
            }
        }

        // ------------------------------------------------------------------ the posts

        // `near`: turned and carved in full; else its outline.
        public static void Build(Post post, Part stone, Part gold, Part globe, bool near)
        {
            V3 o = post.Face.Unit, t = V3.Cross(Up, o), foot = post.Foot;
            if (post.Kind == PostKind.Slim) Stanchion(stone, gold, foot, t, o, near);
            else Newel(stone, gold, globe, foot, t, o, near, post.Kind);
        }

        // Where a rope `high` over the edge that goes on to `next` leaves a post: from a slim one's collar, from a newel's side.
        public static V3 Hook(Post post, V3 next, double high)
        {
            V3 d = next - post.Foot;
            d.Y = 0;
            d = d.Unit;
            V3 o = post.Face.Unit, t = V3.Cross(Up, o);
            double r = post.Kind == PostKind.Slim ? .055 : (Half(post.Kind) - .012) / Math.Max(Math.Abs(V3.Dot(d, o)), Math.Abs(V3.Dot(d, t)));
            return post.Foot + d * r + Up * high;
        }

        // The rope's gilt end at its hook: a cup the velvet goes into, a boss on a newel's stone.
        public static void Ferrule(Part gold, Post post, V3 next, double high, bool near)
        {
            V3 at = Hook(post, next, high), d = at - (post.Foot + Up * high);
            d = d.Unit;
            V3 y = V3.Cross(d, Up);
            if (post.Kind != PostKind.Slim)
                HallMason.Lathe(gold, at - d * .005, Up, d, y, near ? new[] { .075, 0, .075, .012, .05, .025, .04, .03 } : new[] { .075, 0, .04, .03 }, near ? 12 : 6, 50);
            HallMason.Lathe(gold, at, Up, d, y, near
                ? new[] { .022, 0, .03, .02, .047, .03, .05, .045, .05, .1, .056, .105, .056, .125, .036, .13 }
                : new[] { .022, 0, .05, .04, .05, .125, .036, .13 }, near ? 10 : 6, 50);
        }

        // A gilt baluster on a stone foot, the grand stair's own turned shape, with two collars for the ropes.
        static void Stanchion(Part stone, Part gold, V3 foot, V3 t, V3 o, bool near)
        {
            if (!near)
            {
                HallMason.Pier(stone, foot, t, Up, o, .08, .08, new[] { 0.0, -LedgeDown, 0, .16 }, 38, true);
                HallMason.Lathe(gold, foot, t, Up, o, new[] { .07, .16, .03, .25, .062, .42, .028, .68, .055, .88, .055, .94, 0, 1.06 }, 6, 80);
                return;
            }
            HallMason.Pier(stone, foot, t, Up, o, .08, .08, new[] { 0.0, -LedgeDown, 0, .1, .016, .115, .016, .145, -.005, .165 });
            HallMason.Lathe(gold, foot, t, Up, o, new[]
            {
                .07, .165, .074, .18, .05, .205, .033, .235, .036, .25, .05, .3, .06, .37, .063, .43, .056, .49, .042, .56, .03, .64,
                .026, .71, .03, .775, .044, .79, .048, .805, .044, .82, .03, .835, .03, .86,
            }, 12, 50);
            HallMason.Lathe(gold, foot, t, Up, o, HallMason.Join(
                new[] { .03, .855, .052, .87 }, HallMason.Arc(.05, RopeHigh, .018, .024, -80, 80, 4), new[] { .05, .93, .03, .945, .022, .965 },
                HallMason.Arc(0, 1.0, .046, .046, -60, 90, 5)), 12, 60);
            HallMason.Ring(gold, foot + Up * RopeLow, t, Up, o, .056, .017, 12, 5);
        }

        // A stone newel on a bracket under the cornice, gold frames on its faces as the grand stair's have, a gilt ball or a
        // crown lantern on top.
        static double Half(PostKind kind) => kind == PostKind.Mast ? MastHalf : NewelHalf;

        static void Newel(Part stone, Part gold, Part globe, V3 foot, V3 t, V3 o, bool near, PostKind kind)
        {
            double h = Half(kind);
            HallMason.Pier(stone, foot, t, Up, o, h, h, near
                ? new[] { -.13, -.66, -.1, -.6, -.08, -.5, -.02, -.38, .013, -.3, .013, -.12, .03, -.1, .03, .1, .01, .12, -.01, .135, -.01, .96, .01, .975, .045, 1.0, .045, 1.05, .02, 1.07 }
                : new[] { -.1, -.6, .013, -.3, .03, .1, -.01, .135, -.01, .96, .045, 1.0, .045, 1.06 });
            if (near)
                for (int w = 0; w < 4; w++)
                {
                    V3 n = w == 0 ? t : w == 1 ? o : w == 2 ? t * -1 : o * -1, u = V3.Cross(Up, n);
                    var f = new HallMason.Frame(foot + n * (h - .012), u, Up);
                    Border(gold, f, n, .06 - h, h - .06, .22, .87, .022, .012);
                }
            HallMason.Pier(gold, foot, t, Up, o, h, h, new[] { -.02, .945, .02, .95, .02, .975, -.02, .98 }, 38, false);
            V3 top = foot + Up * 1.06;
            if (kind == PostKind.Mast) return;   // a lamp standard stands on it (Bridge)
            if (kind == PostKind.Lantern) CrownLantern(gold, globe, top, t, o, 1, near);
            else
            {
                HallMason.Lathe(gold, top, t, Up, o, near ? new[] { .09, 0, .09, .02, .05, .04, .035, .07 } : new[] { .09, 0, .035, .07 }, near ? 12 : 6, 50);
                HallMason.Lathe(gold, top, t, Up, o, HallMason.Arc(0, .165, .105, .105, -75, 90, near ? 7 : 4), near ? 14 : 7, 80);
            }
        }

        // A flat gold frame on a face, x0..x1 by y0..y1 in f, `w` broad, `d` proud of it.
        static void Border(Part gold, HallMason.Frame f, V3 n, double x0, double x1, double y0, double y1, double w, double d)
        {
            Action<double, double, double, double> Bar = (a, b, c, e) =>
            {
                HallMason.Slab4(gold, f[(a + b) * .5, (c + e) * .5] + n * d, f.U * ((b - a) * .5), f.V * ((e - c) * .5), n);
            };
            Bar(x0, x1, y0, y0 + w); Bar(x0, x1, y1 - w, y1); Bar(x0, x0 + w, y0 + w, y1 - w); Bar(x1 - w, x1, y0 + w, y1 - w);
            // the frame's outer and inner edges, seen from the side
            Action<double, double, double, double, V3> Rim = (a, c, b, e, m) =>
                gold.Quad(f[a, c], f[b, e], f[b, e] + n * d, f[a, c] + n * d, m);
            Rim(x0, y0, x1, y0, Down); Rim(x0, y1, x1, y1, Up); Rim(x0, y0, x0, y1, f.U * -1); Rim(x1, y0, x1, y1, f.U);
        }

        // The grand stair's crown lantern: a gilt cup, a glowing globe in a cage of gilt bands, a crown.
        static void CrownLantern(Part gold, Part globe, V3 foot, V3 t, V3 o, double k, bool near)
        {
            int n = near ? 16 : 8;
            HallMason.Lathe(gold, foot, t, Up, o, near
                ? new[] { .1 * k, 0, .1 * k, .03 * k, .06 * k, .05 * k, .045 * k, .09 * k, .05 * k, .12 * k, .09 * k, .16 * k, .125 * k, .19 * k, .13 * k, .215 * k, .11 * k, .225 * k }
                : new[] { .1 * k, 0, .045 * k, .09 * k, .13 * k, .2 * k, .1 * k, .225 * k }, n, 50);
            V3 c = foot + Up * (.36 * k);
            HallMason.Lathe(globe, c, t, Up, o, HallMason.Arc(0, 0, .155 * k, .155 * k, -70, 75, near ? 8 : 5), n, 80);
            if (near)
                for (int i = 0; i < 3; i++)
                {
                    double a = Math.PI * i / 3;
                    V3 u = t * Math.Cos(a) + o * Math.Sin(a);
                    HallMason.Ring(gold, c, u, V3.Cross(u, Up), Up, .16 * k, .009 * k, 24, 4);
                }
            V3 crown = foot + Up * (.5 * k);
            HallMason.Lathe(gold, crown, t, Up, o, new[] { .085 * k, 0, .098 * k, .005 * k, .104 * k, .045 * k, .095 * k, .05 * k }, n, 50);
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI * i / 3;
                V3 e = t * Math.Cos(a) + o * Math.Sin(a), s = V3.Cross(Up, e), b = crown + Up * (.045 * k) + e * (.1 * k), tip = b + Up * (.075 * k) + e * (.022 * k);
                gold.Quad(b - s * (.045 * k), b + s * (.045 * k), tip, b - s * (.045 * k), e);
                gold.Quad(b - s * (.045 * k), b + s * (.045 * k), tip, b - s * (.045 * k), e * -1);
                if (near) HallMason.Ball(gold, tip, .014 * k, 6, 4);
            }
            HallMason.Lathe(gold, crown + Up * (.04 * k), t, Up, o, HallMason.Arc(0, 0, .088 * k, .1 * k, 0, 90, near ? 5 : 3), n, 80);
            HallMason.Ball(gold, crown + Up * (.155 * k), .022 * k, near ? 8 : 5, near ? 5 : 3);
        }
    }
}
