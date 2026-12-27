using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ① The fountain court (분수 안뜰, R1186 v3, 12-23; v8, 12-25: under the open sky, the same to the left and the right): an octagon
    // filled by the font. Its walls stand up to a cornice and end there for the eye; what goes on up to the roof wears the sky, and so does
    // the roof. In the north the chapel's front with its three doors. The entry balcony in the south; the pool (a floor far
    // under the water's face, no WaterZone: a KillVolume) with its rim, a ledge nobody climbs onto, out to the walls; the two
    // rings of candle dishes, the wide ring of shells round them (ChapelDish, moved by the clock, changing rings, leaning to their riders),
    // the two walls of water between the entry and either landing (v9: Aqueduct) and the angel's basin in the middle, all looked after by
    // ChapelFont (the lean, the lives, the jet); on either side a landing from which a stair goes up along the wall (Stair) to the terrace before the doors. Everything in the section's frame;
    // angles are RoyalChapelRules' (degrees from north, the way the clock goes).
    public static partial class RoyalChapelBuilder
    {
        static Material foam, flare;

        // What is white and half seen through: the whirl's marks on the water, the angel's jet, the organ's breath.
        static Material Foam => See(ref foam, "M_ChapelFoam", new Color(.97f, .99f, 1f, .62f));

        // A dish's candles as it changes rings: a gold that stands out from the cue red of its slipping wax.
        static Material Flare
        {
            get
            {
                if (flare != null) return flare;
                flare = LitMaterials.NewUnlit(new Color(1f, .78f, .2f));
                flare.name = "M_ChapelFlare";
                return flare;
            }
        }

        static Material See(ref Material kept, string name, Color color)
        {
            if (kept != null) return kept;
            kept = LitMaterials.NewUnlit(color);
            kept.name = name;
            LitMaterials.MakeTransparent(kept);
            return kept;
        }

        // A point of the font's plan (the east half's angles; `Handed` turns a plan into the west's).
        static Vector2 P(double a, double r)
        {
            RC.FontPoint(a, r, out double x, out double z);
            return new Vector2(F(x), F(z));
        }

        // A plan of the east half as it lies on `side` (0 east, 1 west: its mirror image in the font's middle line).
        static Vector2[] Handed(int side, params Vector2[] plan)
        {
            if (side == 1)
                for (int i = 0; i < plan.Length; i++) plan[i] = Handed(plan[i], side);
            return plan;
        }

        static Vector2 Handed(Vector2 p, int side) => side == 1 ? new Vector2(2f * F(RC.FontX) - p.x, p.y) : p;

        // A root for pictures drawn with the east half's places, turned over for the west (never for a collider).
        static Transform Mirrored(CourseBuilder b, string name, int side)
        {
            var root = Root(b, name, V(side == 1 ? 2f * F(RC.FontX) : 0f, 0f, 0f));
            if (side == 1) root.localScale = V(-1f, 1f, 1f);
            return root;
        }

        static string Hand(int side) => side == 0 ? "E" : "W";

        // A solid on a convex plan, never climbed; a floor unless it is said not to be.
        static GameObject Prism(CourseBuilder b, string name, Vector2[] plan, float y0, bool floor, params float[] top)
        {
            var go = Shape(b.parent, name, ChapelMesh.Prism(name, plan, y0, top), Vector3.zero, Solid.NoClimb);
            if (!floor) return go;
            bool sloped = false;
            foreach (float y in top) sloped |= Mathf.Abs(y - top[0]) > 1e-3f;
            return Walkable(go, sloped);
        }

        static void Court(CourseBuilder b, ChapelRound round)
        {
            CourtWalls(b);
            Facade(b);
            float foot = F(RC.PoolY) - SlabDeep, half = F(RC.EntryHalf), z1 = F(RC.BalconyZ1);
            Slab(b, Names.Balcony, -half, half, 0f, z1, F(RC.Ground));
            Block(b, "RC entry balcony mass", -half, half, foot, F(RC.Ground) - SlabDeep, 0f, z1);
            float pool = F(RC.WaterR) + .7f, fz = F(RC.FontZ);
            FloorNC(b, Names.Pool, -pool, pool, foot, F(RC.PoolY), z1 - 1f, fz + pool);
            Terrace(b, foot);
            for (int side = 0; side < RC.StairCount; side++)
            {
                Rim(b, foot, side);
                Landing(b, foot, side);
                WaterStair(b, round, foot, side);
            }
            WaterPictures(b, out var face, out var onward, out var back);
            Font(b, round, face, onward, back);
        }

        // Where the court's walls end for the eye, and the chapel's front (its gable stands over that: Dress).
        const float CorniceY = 12.4f, FrontTop = 17.6f;

        // The octagon's walls, each a wall up to the cornice and the sky from there; the threshold in the south one.
        static void CourtWalls(CourseBuilder b)
        {
            float inn = F(RC.RoomIn), wall = F(RC.WallThick), corner = F(RC.RoomCorner) + .25f, top = F(RC.ShellTop), foot = F(RC.PoolY) - SlabDeep;
            float entry = F(RC.EntryHalf), lintel = F(RC.EntryLintelY), z0 = F(RC.RoomZ0);
            for (int i = 1; i < 8; i++)
            {
                if (i == 4) continue;
                var side = new CourseBuilder(b.kit, Root(b, "RC court side " + i, V(F(RC.FontX), 0f, F(RC.FontZ)), 45f * i));
                Block(side, "RC court wall " + i, -corner, corner, foot, CorniceY, inn, inn + wall);
                Block(side, "RC sky wall " + i, -corner, corner, CorniceY, top, inn, inn + wall);
            }
            // South: the threshold, a passage through the wall.
            Block(b, "RC entrance W", -corner, -entry, foot, CorniceY, -wall, z0);
            Block(b, "RC entrance E", entry, corner, foot, CorniceY, -wall, z0);
            Block(b, "RC entrance lintel", -entry, entry, lintel, CorniceY, -wall, z0);
            Block(b, "RC entrance foot", -entry, entry, foot, F(RC.Ground) - SlabDeep, -wall, 0f);
            Block(b, "RC sky wall 4", -corner, corner, CorniceY, top, -wall, z0);
        }

        // North: the chapel's front, which is the porch's south wall too, open before each of the three doors.
        static void Facade(CourseBuilder b)
        {
            float z0 = F(RC.FacadeZ), z1 = z0 + F(RC.WallThick), foot = F(RC.PoolY) - SlabDeep, loft = F(RC.LoftY), wide = F(RC.LoftHalf) + F(RC.WallThick), door = F(RC.DoorHalf), head = loft + F(RC.DoorTall);
            Block(b, "RC front foot", -wide, wide, foot, loft - SlabDeep, z0, z1);
            float x = -wide;
            for (int k = 0; k <= RC.DrumCount; k++)
            {
                float to = k < RC.DrumCount ? F(RC.DrumX[k]) - door : wide;
                Block(b, "RC front pier " + k, x, to, loft - SlabDeep, head, z0, z1);
                if (k < RC.DrumCount) x = F(RC.DrumX[k]) + door;
            }
            Block(b, "RC front wall", -wide, wide, head, FrontTop, z0, z1);
            Block(b, "RC sky wall 0", -wide, wide, FrontTop, F(RC.ShellTop), z0, z1);
        }

        // The rim round the pool on one side: from the landing the way the clock goes to the entry balcony out to the walls; under the
        // stair and the terrace only its inner ledge.
        static void Rim(CourseBuilder b, float foot, int side)
        {
            double r = RC.WaterR, gapA = Mathf.Asin(F(RC.EntryHalf / RC.WaterR)) * RC.Rad, end = 180 - gapA;   // where the balcony's side meets the pool
            float rim = F(RC.RimY);
            void Piece(double a0, double a1, double o0, double o1) => Prism(b, Names.Rim, Handed(side, P(a0, r), P(a0, o0), P(a1, o1), P(a1, r)), foot, true, rim);
            Piece(RC.LandingA1, 112.5, RC.WallAt(RC.LandingA1), RC.WallAt(112.5));
            for (double a = 112.5; a < end; a += 7.5) Piece(a, System.Math.Min(a + 7.5, end), RC.WallAt(a), RC.WallAt(System.Math.Min(a + 7.5, end)));
            // Under the stair, and before the terrace's foot, which stands just clear of the pool in the middle.
            for (double a = RC.StairA1; a < RC.LandingA0 - .1; a += 9.5) Piece(a, System.Math.Min(a + 9.5, RC.LandingA0), RC.StairIn, RC.StairIn);
            double Front(double a) => (RC.TerraceZ0 - RC.FontZ) / RC.Cos(a) + .05;
            for (int i = 0; i < 4; i++) Piece(RC.StairA1 * i / 4, RC.StairA1 * (i + 1) / 4, Front(RC.StairA1 * i / 4), Front(RC.StairA1 * (i + 1) / 4));
            // The corner beside the balcony.
            float x = F(RC.EntryHalf), z = F(RC.RoomZ0);
            Vector2 pool = P(end, r), wall = P(end, RC.WallAt(end));
            var plan = end > 157.5 ? new[] { new Vector2(x, z), wall, pool } : new[] { new Vector2(x, z), new Vector2(F(RC.RoomCorner), z), wall, pool };
            Prism(b, Names.Rim + " corner " + Hand(side), Handed(side, plan), foot, true, rim);
        }

        // The foot of one stair.
        static void Landing(CourseBuilder b, float foot, int side)
        {
            double la = RC.LandingA0, lb = RC.LandingA1, li = RC.LandingIn;
            for (int i = 0; i < 3; i++)
            {
                double a0 = la + (lb - la) * i / 3, a1 = la + (lb - la) * (i + 1) / 3;
                Prism(b, Names.Landing(side), Handed(side, P(a0, li), P(a0, RC.WallAt(a0)), P(a1, RC.WallAt(a1)), P(a1, li)), foot, true, F(RC.LandingY));
            }
        }

        // The terrace between the two stairs' heads, before the doors; towards the pool a balustrade, open where the jet's riders come down.
        static void Terrace(CourseBuilder b, float foot)
        {
            float half = F(RC.TerraceHalf), z0 = F(RC.TerraceZ0), z1 = F(RC.FacadeZ), loft = F(RC.LoftY), gap = F(RC.JetGapHalf), rail = F(RC.RailThick), corner = F(RC.RoomCorner);
            var head = P(RC.StairA1, RC.WallAt(RC.StairA1));
            Prism(b, Names.Terrace, new[] { new Vector2(-half, z0), new Vector2(half, z0), head, new Vector2(corner, z1), new Vector2(-corner, z1), Handed(head, 1) }, foot, true, loft);
            Rail(b, "RC terrace rail W", -half, -gap, z0, z0 + rail, loft);
            Rail(b, "RC terrace rail E", gap, half, z0, z0 + rail, loft);
        }

        // The water's face - out under the rim - and the whirl's marks on it, trailing the one way and the other (ChapelFont turns them
        // with the water).
        static void WaterPictures(CourseBuilder b, out Renderer face, out Renderer onward, out Renderer back)
        {
            double gapA = Mathf.Asin(F(RC.EntryHalf / RC.WaterR)) * RC.Rad, far = RC.WaterR + .2;
            var outline = new List<Vector2>();
            for (double a = 180 + gapA; a < 540 - gapA; a += 5) outline.Add(P(a, far));
            outline.Add(P(180 - gapA, far));
            outline.Add(new Vector2(F(RC.EntryHalf), F(RC.BalconyZ1) - .1f));
            outline.Add(new Vector2(-F(RC.EntryHalf), F(RC.BalconyZ1) - .1f));
            face = Shape(b.parent, "Cue water", ChapelMesh.Sheet("Cue water", new Vector2(F(RC.FontX), F(RC.FontZ)), outline, F(RC.WaterY)), Vector3.zero, Solid.None, ChapelLook.Water(V(F(RC.FontX), 0f, F(RC.FontZ)))).GetComponent<Renderer>();
            onward = WhirlMarks(b, 1f);
            back = WhirlMarks(b, -1f);
            back.enabled = false;
        }

        static Renderer WhirlMarks(CourseBuilder b, float way)
        {
            string name = way > 0f ? "Cue whirl" : "Cue whirl back";
            var arms = new List<Vector2[]>();
            for (int arm = 0; arm < 9; arm++)
            {
                var line = new Vector2[28];
                for (int i = 0; i < line.Length; i++)
                {
                    float u = i / (line.Length - 1f), r = Mathf.Lerp(2.2f, F(RC.WaterR) - .5f, u), a = way * (360f / 9f * arm - 150f * u) * Mathf.Deg2Rad;
                    line[i] = new Vector2(r * Mathf.Sin(a), r * Mathf.Cos(a));
                }
                arms.Add(line);
            }
            return Shape(b.parent, name, ChapelMesh.Ribbons(name, arms, .2f, 0f), V(F(RC.FontX), F(RC.WaterY) + .02f, F(RC.FontZ)), Solid.None, Foam).GetComponent<Renderer>();
        }

        // ------------------------------------------------------------------ the two walls of water

        // How far out the curtain hangs (it ends at the rim's inner edge), the channel's half width and height, where its two piers stand:
        // one in the pool between the outer ring's dishes and the wide ring's shells, one on the rim.
        const float CurtainOut = 15.85f, ChannelHalf = .42f, ChannelTall = .62f, PoolPierR = 10.9f, PoolPierThick = .36f, RimPierR = 17.1f, RimPierHalf = .62f, BracketHalf = .2f;

        // One of them (0 to the east, 1 to the west): in a frame of its own, the font's middle its origin, z out along it.
        static KillVolume Aqueduct(CourseBuilder b, int side)
        {
            string of = " " + Hand(side);
            var root = Root(b, "RC water wall" + of, V(F(RC.FontX), 0f, F(RC.FontZ)), (side == 0 ? 1f : -1f) * F(RC.WallA));
            var own = new CourseBuilder(b.kit, root);
            float inn = F(RC.WallIn), y = F(RC.ChannelY), water = F(RC.WaterY), half = F(RC.WallHalf);
            // What stands in the way of a pawn: the two piers. The channel is far over everybody's head.
            float pool = F(RC.PoolY);
            YardKit.Cylinder(root, "RC aqueduct pier" + of, V(0f, (pool + y) * .5f, PoolPierR), Vector3.up, 2f * PoolPierThick, y - pool, Grey, Solid.NoClimb);
            Block(own, "RC aqueduct tower" + of, -RimPierHalf, RimPierHalf, F(RC.RimY) - .2f, y + 1.1f, RimPierR - RimPierHalf, RimPierR + RimPierHalf);
            var m = new ChapelMason(root, "RC dress aqueduct" + of);
            Channel(m, inn, y);
            m.Raise();
            var fall = new GameObject("Cue water wall" + of);
            fall.transform.SetParent(root, false);
            fall.AddComponent<MeshFilter>().sharedMesh = ChapelMesh.Curtain("Cue water wall", half, inn, CurtainOut, y + .02f, water + .03f);
            fall.AddComponent<MeshRenderer>().sharedMaterials = new[] { ChapelLook.FloodDepth, ChapelLook.Flood };
            // (Turned with its parent: the box is read along its own axes. A little slimmer than what one sees.)
            return own.Trigger<KillVolume>(Names.Wall(side), V(-half + .02f, F(RC.DrownY) - .1f, inn), V(half - .02f, y - .1f, CurtainOut));
        }

        // The marble channel on its two piers, a gold edge along it, a crown over the tower the water comes from, a golden ball at its end.
        static void Channel(ChapelMason m, float inn, float y)
        {
            Material marble = ChapelLook.Marble, gold = ChapelLook.Gold;
            float top = y + ChannelTall, from = inn - .12f, to = RimPierR - RimPierHalf + .05f;
            foreach (int s in new[] { -1, 1 })
            {
                // Its two sides (the water runs between them), a cornice and a foot along each.
                m.Box(marble, V(s * .27f, y, from), V(s * ChannelHalf, top, to));
                m.Box(gold, V(s * .23f, top, from - .04f), V(s * (ChannelHalf + .05f), top + .07f, to));
                m.Box(gold, V(s * .25f, y - .05f, from - .03f), V(s * (ChannelHalf + .04f), y + .03f, to));
                for (int k = 0; k < 6; k++) Star(m, V(s * ChannelHalf, y + ChannelTall * .52f, Mathf.Lerp(from + .9f, to - .7f, k / 5f)), RightOf(V(s, 0f, 0f)), V(s, 0f, 0f), .19f);
            }
            m.Box(marble, V(-ChannelHalf, y, from - .14f), V(ChannelHalf, top, from));
            m.Box(gold, V(-ChannelHalf - .05f, top, from - .19f), V(ChannelHalf + .05f, top + .07f, from - .04f));
            m.Ball(gold, V(0f, top + .26f, from - .05f), .22f);
            m.Box(ChapelLook.Pool, V(-.27f, y + .1f, from), V(.27f, top - .14f, to));
            // The pier in the pool: a ring at the water, a spreading head that carries the channel both ways.
            var foot = V(0f, F(RC.WaterY) - .1f, PoolPierR);
            float r = PoolPierThick, tall = y - foot.y;
            m.Lathe(marble, foot, Vector3.up, 14, new Vector2(r + .1f, 0f), new Vector2(r + .1f, .2f), new Vector2(r + .1f, .2f), new Vector2(r + .02f, .34f));
            m.Lathe(gold, foot + Vector3.up * (tall - .95f), Vector3.up, 14, new Vector2(r + .01f, 0f), new Vector2(r + .07f, .05f), new Vector2(r + .07f, .13f), new Vector2(r + .01f, .18f));
            m.Lathe(marble, foot + Vector3.up * (tall - .75f), Vector3.up, 14, new Vector2(r + .01f, 0f), new Vector2(r + .06f, .3f), new Vector2(ChannelHalf + .1f, .7f), new Vector2(ChannelHalf + .1f, .7f), new Vector2(0f, .72f));
            foreach (int s in new[] { -1, 1 })
                for (int i = 0; i < 9; i++)
                {
                    // A bracket either way under the channel, a quarter of a circle.
                    Vector3 At(float x, float f, bool low) => V(x, y - .04f - (low ? .07f + 1.05f * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - (1f - f) * (1f - f)))) : 0f), PoolPierR + s * (r - .04f + 1.5f * f));
                    float u = s > 0 ? i / 9f : (i + 1f) / 9f, v = s > 0 ? (i + 1f) / 9f : i / 9f;       // u the one nearer the font's middle
                    const float w = BracketHalf;
                    m.Face(marble, At(w, u, true), At(w, u, false), At(w, v, false), At(w, v, true));
                    m.Face(marble, At(-w, v, true), At(-w, v, false), At(-w, u, false), At(-w, u, true));
                    m.Face(marble, At(-w, u, true), At(w, u, true), At(w, v, true), At(-w, v, true));
                }
            // The tower on the rim.
            float rim = F(RC.RimY), head = y + 1.1f, h = RimPierHalf;
            var mid = V(0f, 0f, RimPierR);
            m.Box(marble, mid + V(-h - .1f, rim - .05f, -h - .1f), mid + V(h + .1f, rim + .4f, h + .1f));
            m.Box(gold, mid + V(-h - .06f, rim + .4f, -h - .06f), mid + V(h + .06f, rim + .47f, h + .06f));
            m.Box(marble, mid + V(-h - .14f, head - .2f, -h - .14f), mid + V(h + .14f, head + .08f, h + .14f));
            m.Box(gold, mid + V(-h - .18f, head + .08f, -h - .18f), mid + V(h + .18f, head + .16f, h + .18f));
            foreach (int s in new[] { -1, 1 })
            {
                var side = V(s, 0f, 0f);
                m.Fill(ChapelLook.Blue, mid + V(s * h, rim + .75f, 0f), RightOf(side), side, ChapelMason.Opening(.34f, 1.5f, .45f), .02f);
                m.Moulding(gold, mid + V(s * h, rim + .75f, 0f), RightOf(side), side, ChapelMason.Opening(.34f, 1.5f, .45f), .06f, .06f);
            }
            m.Crown(mid + V(0f, head + .16f, 0f), .5f);
        }

        // The dishes, the angel's basin, the water's kill volume and what looks after them.
        static void Font(CourseBuilder b, ChapelRound round, Renderer face, Renderer onward, Renderer back)
        {
            var root = Root(b, Names.Font, V(F(RC.FontX), 0f, F(RC.FontZ)));
            float pool = F(RC.WaterR) + .5f, fz = F(RC.FontZ);
            var water = b.Trigger<KillVolume>(Names.Water, V(-pool, F(RC.PoolY) - .5f, F(RC.BalconyZ1)), V(pool, F(RC.DrownY), fz + pool));
            var dishes = new ChapelDish[RC.DishCount];
            float r = F(RC.DishR), deep = F(RC.DishDeep), slip = F(RC.SlipIn);
            Mesh lotus = ChapelMesh.Lotus("RC lotus", r - .05f, 12, .34f, .2f), wax = ChapelMesh.Sector("RC dish wax", slip, r - .06f, 0f, 360f, 0f, .02f);
            var shell = Shell(root, r);
            for (int i = 0; i < dishes.Length; i++)
            {
                bool wide = i >= RC.RingDishes;
                RC.DishPoint(0, 0, i, out double x, out double z);
                var body = Body(root, Names.Dish(i));
                body.transform.localPosition = V(F(x - RC.FontX), F(RC.DishTop), F(z - RC.FontZ));
                var plate = YardKit.Cylinder(body.transform, Names.Dish(i) + " plate", V(0f, -deep * .5f, 0f), Vector3.up, 2f * r, deep, Grey, Solid.NoClimb);
                plate.AddComponent<CourseFloor>();
                if (wide)
                {
                    var look = Object.Instantiate(shell, body.transform, false);
                    look.name = "RC shell look";
                    look.SetActive(true);
                }
                else Shape(body.transform, "RC dish lotus", lotus, V(0f, -.12f, 0f), Solid.None);
                // Its candles, whose flames (a ball each) flare up when it is about to change rings.
                var flames = new List<Renderer>();
                foreach (float a in wide ? new float[0] : new[] { 0f, 120f, 240f })
                {
                    var at = Quaternion.Euler(0f, a, 0f) * V(0f, .16f, r + .06f);
                    YardKit.Cylinder(body.transform, "RC dish candle", at, Vector3.up, .12f, .34f, Grey, Solid.None);
                    var flame = YardKit.Ball(body.transform, "Cue dish flame " + i, at + V(0f, .32f, 0f), .3f, Flare, Solid.None).GetComponent<Renderer>();
                    flame.enabled = false;
                    flames.Add(flame);
                }
                var edge = Shape(body.transform, "Cue dish wax " + i, wax, V(0f, .01f, 0f), Solid.None, ChapelLook.CueRed).GetComponent<Renderer>();
                edge.enabled = false;
                dishes[i] = body.gameObject.AddComponent<ChapelDish>();
                dishes[i].Configure(round, i, edge, flames.ToArray());
            }
            Object.DestroyImmediate(shell);
            // The basin the angel stands in: a floor out of reach from the water.
            float basin = F(RC.BasinR), top = F(RC.BasinTop), foot = F(RC.PoolY);
            Walkable(YardKit.Cylinder(root, Names.Basin, V(0f, (foot + top) * .5f, 0f), Vector3.up, 2f * basin, top - foot, Grey, Solid.NoClimb));
            YardKit.Ring(root, "RC basin lip", V(0f, top - .06f, 0f), Vector3.up, basin + .06f, .14f, .16f, 24, Grey, Solid.None);
            YardKit.Cylinder(root, "RC angel plinth", V(0f, top + .35f, 0f), Vector3.up, .7f, .7f, Grey, Solid.NoClimb);
            // The angel (pictures: whoever stands round it is thrown up past it): a column, two great wings, a ring of light.
            YardKit.Cylinder(root, "RC angel column", V(0f, top + 1.45f, 0f), Vector3.up, .34f, 1.5f, Grey, Solid.None);
            foreach (int s in new[] { -1, 1 })
                for (int k = 0; k < 3; k++)
                    Part(root, "RC angel wing", V(s * (.38f + .2f * k), top + 1.9f + .22f * k, -.08f * k), V(.2f, 1.5f - .3f * k, .08f), Solid.None, Quaternion.Euler(0f, 0f, s * (-24f - 16f * k)));
            YardKit.Ring(root, "RC angel halo", V(0f, top + 2.75f, 0f), new Vector3(0f, 1f, .35f), .32f, .06f, .06f, 20, Grey, Solid.None);
            var jet = YardKit.Cylinder(root, "Cue jet", V(0f, top + .5f, 0f), Vector3.up, 2.3f, 1f, Foam, Solid.None);
            var font = root.gameObject.AddComponent<ChapelFont>();
            font.Configure(round, dishes, water, new[] { Aqueduct(b, 0), Aqueduct(b, 1) }, face, onward, back, jet.transform);
            // The angel's five candles, held up round it where every dish and the entry see them: one lit for each life.
            for (int k = 0; k < RC.JetSouls; k++)
            {
                int soul = k;
                var at = Quaternion.Euler(0f, 180f + 360f / RC.JetSouls * k, 0f) * V(0f, top + 3.35f, .85f);
                YardKit.Cylinder(root, "RC angel candle", at - V(0f, .42f, 0f), Vector3.up, .16f, .5f, Grey, Solid.None);
                Lamp(root, "Cue soul " + k, at, .42f, () => font.SoulCue(soul));
            }
            YardKit.Ring(root, "RC angel candle ring", V(0f, top + 2.68f, 0f), Vector3.up, .85f, .08f, .08f, 24, Grey, Solid.None);
            for (int k = 0; k < 4; k++)
            {
                var at = Quaternion.Euler(0f, 45f + 90f * k, 0f) * V(0f, top + .12f, basin - .1f);
                Lamp(root, "Cue jet lamp " + k, at, .26f, () => font.JetCue);
            }
        }

        // What makes a floating dish one of the wide ring's shells: ribs of white and rose on its face, a scalloped hem round it, a gilded
        // rim. One picture for all fifteen.
        static GameObject Shell(Transform parent, float r)
        {
            var one = new GameObject("RC shell");
            one.transform.SetParent(parent, false);
            var m = new ChapelMason(one.transform, "RC shell");
            const int ribs = 20;
            Vector3 At(float turn, float far, float up) => V(Mathf.Sin(turn) * far, up, Mathf.Cos(turn) * far);
            for (int k = 0; k < ribs; k++)
            {
                float a = 2f * Mathf.PI * k / ribs, z = 2f * Mathf.PI * (k + 1) / ribs, mid = (a + z) * .5f;
                var wears = k % 2 == 0 ? ChapelLook.Scallop : ChapelLook.ScallopRose;
                m.Face(wears, At(a, .28f, .012f), At(a, r - .09f, .012f), At(mid, r - .06f, .012f), At(z, r - .09f, .012f), At(z, .28f, .012f));
                // The hem: out over the water and up a little, seen from above and from the side.
                Vector3 p = At(a, r - .02f, -.03f), q = At(z, r - .02f, -.03f), tip = At(mid, r + .24f, .05f), low = At(mid, r + .10f, -.30f), pl = At(a, r - .02f, -.40f), ql = At(z, r - .02f, -.40f);
                m.Face(wears, p, tip, q);
                m.Face(wears, tip, p, pl, low);
                m.Face(wears, q, tip, low, ql);
            }
            m.Lathe(ChapelLook.Gold, Vector3.zero, Vector3.up, 20, new Vector2(.30f, .012f), new Vector2(.26f, .03f), new Vector2(0f, .034f));
            Hoop(m, ChapelLook.Gold, V(0f, .0f, 0f), r - .03f, .035f, 40);
            m.Raise();
            one.SetActive(false);
            return one;
        }
    }
}
