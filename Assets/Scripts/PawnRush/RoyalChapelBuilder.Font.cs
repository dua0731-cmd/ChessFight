using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ① The baptistery (R1131 v3, 12-23): an octagon filled by the font. The entry balcony in the south; the pool (a floor far
    // under the water's face, no WaterZone: a KillVolume) with its rim, a ledge nobody climbs onto, out to the walls; the two
    // rings of candle dishes (ChapelDish, moved by the clock, changing rings, leaning to their riders) and the angel's basin in
    // the middle, both looked after by ChapelFont (the lean, the lives, the jet); the east landing and the stair along the wall up to the north
    // balcony, whose door leads to the loft. Everything in the section's frame; angles are RoyalChapelRules' (degrees from
    // north, the way the clock goes).
    public static partial class RoyalChapelBuilder
    {
        static Material water, foam, flare;

        // The font's water in the grey box: see-through grey, its marks and the angel's jet a paler one.
        static Material Water => See(ref water, "M_ChapelWater", new Color(.55f, .6f, .62f, .55f));
        static Material Foam => See(ref foam, "M_ChapelFoam", new Color(.93f, .95f, .96f, .6f));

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

        // A point of the font's plan.
        static Vector2 P(double a, double r)
        {
            RC.FontPoint(a, r, out double x, out double z);
            return new Vector2(F(x), F(z));
        }

        // A solid on a convex plan, never climbed; a floor unless it is said not to be.
        static GameObject Prism(CourseBuilder b, string name, Vector2[] plan, float y0, bool floor, params float[] top)
        {
            var go = Shape(b.parent, name, ChapelMesh.Prism(name, plan, y0, top), Vector3.zero, Solid.NoClimb);
            if (!floor) return go;
            bool sloped = false;
            foreach (float y in top) sloped |= Mathf.Abs(y - top[0]) > 1e-3f;
            return Walkable(go, sloped);
        }

        static void Baptistery(CourseBuilder b, ChapelRound round)
        {
            BaptisteryWalls(b);
            float foot = F(RC.PoolY) - SlabDeep, half = F(RC.EntryHalf), z1 = F(RC.BalconyZ1);
            Slab(b, Names.Balcony, -half, half, 0f, z1, F(RC.Ground));
            Block(b, "RC entry balcony mass", -half, half, foot, F(RC.Ground) - SlabDeep, 0f, z1);
            float pool = F(RC.WaterR) + .7f, fz = F(RC.FontZ);
            FloorNC(b, Names.Pool, -pool, pool, foot, F(RC.PoolY), z1 - 1f, fz + pool);
            Rim(b, foot);
            EastSide(b, foot);
            WaterPictures(b, out var whirl);
            Font(b, round, whirl);
        }

        // The octagon's walls; the threshold in the south one, the door to the loft in the north one.
        static void BaptisteryWalls(CourseBuilder b)
        {
            float inn = F(RC.RoomIn), wall = F(RC.WallThick), corner = F(RC.RoomCorner) + .25f, top = F(RC.ShellTop), foot = F(RC.PoolY) - SlabDeep;
            float entry = F(RC.EntryHalf), lintel = F(RC.EntryLintelY), z0 = F(RC.RoomZ0), z1 = F(RC.RoomZ1), loft = F(RC.LoftY), wide = F(RC.LoftHalf) + wall;
            float doorTop = loft + 7.5f, d0 = F(RC.NorthX0), d1 = F(RC.DoorX1);
            for (int i = 1; i < 8; i++)
            {
                if (i == 4) continue;
                var side = new CourseBuilder(b.kit, Root(b, "RC baptistery side " + i, V(F(RC.FontX), 0f, F(RC.FontZ)), 45f * i));
                Block(side, "RC baptistery wall " + i, -corner, corner, foot, top, inn, inn + wall);
            }
            // South: the threshold, a passage through the wall.
            Block(b, "RC entrance W", -corner, -entry, foot, top, -wall, z0);
            Block(b, "RC entrance E", entry, corner, foot, top, -wall, z0);
            Block(b, "RC entrance lintel", -entry, entry, lintel, top, -wall, z0);
            Block(b, "RC entrance foot", -entry, entry, foot, F(RC.Ground) - SlabDeep, -wall, 0f);
            // North: the door from the balcony to the loft (the wall is the loft's south wall too).
            Block(b, "RC baptistery wall N-W", -wide, d0, foot, top, z1, z1 + wall);
            Block(b, "RC baptistery wall N-E", d1, wide, foot, top, z1, z1 + wall);
            Block(b, "RC baptistery wall N-under", d0, d1, foot, loft - SlabDeep, z1, z1 + wall);
            Block(b, "RC loft door lintel", d0, d1, doorTop, top, z1, z1 + wall);
        }

        // The rim round the pool: from the east landing the way the clock goes to the north balcony out to the walls, cut by the
        // entry balcony; under the stair only its inner ledge.
        static void Rim(CourseBuilder b, float foot)
        {
            double r = RC.WaterR, gapA = Mathf.Asin(F(RC.EntryHalf / RC.WaterR)) * RC.Rad;   // where the balcony's sides meet the pool
            float rim = F(RC.RimY);
            void Piece(double a0, double a1, bool ledge)
            {
                double o0 = ledge ? RC.StairIn : RC.WallAt(a0), o1 = ledge ? RC.StairIn : RC.WallAt(a1);
                Prism(b, Names.Rim, new[] { P(a0, r), P(a0, o0), P(a1, o1), P(a1, r) }, foot, true, rim);
            }
            Piece(RC.LandingA1, 112.5, false);
            for (double a = 112.5; a < 180 - gapA; a += 7.5) Piece(a, System.Math.Min(a + 7.5, 180 - gapA), false);
            Piece(180 + gapA, 217.5, false);
            for (double a = 217.5; a < 367; a += 7.5) Piece(a, a + 7.5, false);
            for (double a = 7.5; a < RC.LandingA0 - .1; a += 7.5) Piece(a, System.Math.Min(a + 7.5, RC.LandingA0), true);
            float x = F(RC.EntryHalf), z = F(RC.RoomZ0), c = F(RC.RoomCorner);
            foreach (int s in new[] { -1, 1 })
            {
                Vector2 pool = P(180 - s * gapA, r), wall = P(180 - s * gapA, RC.WallAt(180 - gapA));
                Prism(b, Names.Rim + " corner " + (s < 0 ? "W" : "E"), new[] { new Vector2(s * x, z), new Vector2(s * c, z), wall, pool }, foot, true, rim);
            }
        }

        // The east landing, the stair along the wall (wedges, its steps drawn on them) and the north balcony with its rails.
        static void EastSide(CourseBuilder b, float foot)
        {
            float y0 = F(RC.LandingY), loft = F(RC.LoftY);
            double la = RC.LandingA0, lb = RC.LandingA1, li = RC.LandingIn;
            for (int i = 0; i < 3; i++)
            {
                double a0 = la + (lb - la) * i / 3, a1 = la + (lb - la) * (i + 1) / 3;
                Prism(b, Names.Landing, new[] { P(a0, li), P(a0, RC.WallAt(a0)), P(a1, RC.WallAt(a1)), P(a1, li) }, foot, true, y0);
            }
            double[] cut = { RC.StairA0, 75.75, 67.5, 60, 52.5, 45, 37.5, 30, 22.5, 16.25, RC.StairA1 };
            for (int i = 0; i + 1 < cut.Length; i++)
            {
                float h0 = F(RC.StairY(cut[i])), h1 = F(RC.StairY(cut[i + 1]));
                Prism(b, Names.Stair, new[] { P(cut[i], RC.StairIn), P(cut[i], RC.WallAt(cut[i])), P(cut[i + 1], RC.WallAt(cut[i + 1])), P(cut[i + 1], RC.StairIn) },
                      foot, true, h0, h0, h1, h1);
            }
            // The steps' edges (pictures on the ramp).
            const int steps = 26;
            for (int i = 1; i < steps; i++)
            {
                double a = RC.StairA0 + (RC.StairA1 - RC.StairA0) * i / steps, mid = (RC.StairIn + RC.WallAt(a)) / 2, wide = RC.WallAt(a) - RC.StairIn - .1;
                var at = P(a, mid);
                Part(b.parent, "RC stair step", V(at.x, F(RC.StairY(a)) + .01f, at.y), V(.12f, .1f, F(wide)), Solid.None, Quaternion.Euler(0f, F(a), 0f));
            }
            float x0 = F(RC.NorthX0), z0 = F(RC.NorthZ0), z1 = F(RC.RoomZ1), rail = F(RC.RailThick), t = Mathf.Tan(F(RC.StairA1) * Mathf.Deg2Rad), fz = F(RC.FontZ);
            Prism(b, Names.NorthBalcony, new[] { new Vector2(x0, z0), new Vector2(x0, z1), new Vector2(t * (z1 - fz), z1), new Vector2(t * (z0 - fz), z0) }, foot, true, loft);
            Rail(b, "RC north balcony rail W", x0, x0 + rail, z0, z1, loft);
            Rail(b, "RC north balcony rail S", x0, F(RC.JetGapX0), z0, z0 + rail, loft);
        }

        // The water's face and the whirl's marks on it (ChapelFont turns them with the water).
        static void WaterPictures(CourseBuilder b, out Transform whirl)
        {
            double gapA = Mathf.Asin(F(RC.EntryHalf / RC.WaterR)) * RC.Rad;
            var outline = new List<Vector2>();
            for (double a = 180 + gapA; a < 540 - gapA; a += 5) outline.Add(P(a, RC.WaterR));
            outline.Add(P(180 - gapA, RC.WaterR));
            outline.Add(new Vector2(F(RC.EntryHalf), F(RC.BalconyZ1)));
            outline.Add(new Vector2(-F(RC.EntryHalf), F(RC.BalconyZ1)));
            Shape(b.parent, "Cue water", ChapelMesh.Sheet("Cue water", new Vector2(F(RC.FontX), F(RC.FontZ)), outline, F(RC.WaterY)), Vector3.zero, Solid.None, Water);
            var arms = new List<Vector2[]>();
            for (int arm = 0; arm < 7; arm++)
            {
                var line = new Vector2[22];
                for (int i = 0; i < line.Length; i++)
                {
                    float u = i / (line.Length - 1f), r = Mathf.Lerp(2.2f, F(RC.WaterR) - .5f, u), a = (360f / 7f * arm - 130f * u) * Mathf.Deg2Rad;
                    line[i] = new Vector2(r * Mathf.Sin(a), r * Mathf.Cos(a));
                }
                arms.Add(line);
            }
            whirl = Root(b, "RC whirl", V(F(RC.FontX), F(RC.WaterY) + .02f, F(RC.FontZ)));
            Shape(whirl, "Cue whirl", ChapelMesh.Ribbons("Cue whirl", arms, .16f, 0f), Vector3.zero, Solid.None, Foam);
        }

        // The dishes, the angel's basin, the water's kill volume and what looks after them.
        static void Font(CourseBuilder b, ChapelRound round, Transform whirl)
        {
            var root = Root(b, Names.Font, V(F(RC.FontX), 0f, F(RC.FontZ)));
            float pool = F(RC.WaterR) + .5f, fz = F(RC.FontZ);
            var water = b.Trigger<KillVolume>(Names.Water, V(-pool, F(RC.PoolY) - .5f, F(RC.BalconyZ1)), V(pool, F(RC.DrownY), fz + pool));
            var dishes = new ChapelDish[RC.DishCount];
            float r = F(RC.DishR), deep = F(RC.DishDeep), slip = F(RC.SlipIn);
            Mesh lotus = ChapelMesh.Lotus("RC lotus", r - .05f, 12, .34f, .2f), wax = ChapelMesh.Sector("RC dish wax", slip, r - .06f, 0f, 360f, 0f, .02f);
            for (int i = 0; i < dishes.Length; i++)
            {
                RC.DishPoint(0, 0, i, out double x, out double z);
                var body = Body(root, Names.Dish(i));
                body.transform.localPosition = V(F(x - RC.FontX), F(RC.DishTop), F(z - RC.FontZ));
                var plate = YardKit.Cylinder(body.transform, Names.Dish(i) + " plate", V(0f, -deep * .5f, 0f), Vector3.up, 2f * r, deep, Grey, Solid.NoClimb);
                plate.AddComponent<CourseFloor>();
                Shape(body.transform, "RC dish lotus", lotus, V(0f, -.12f, 0f), Solid.None);
                // Its candles, whose flames (a ball each) flare up when it is about to change rings.
                var flames = new List<Renderer>();
                foreach (float a in new[] { 0f, 120f, 240f })
                {
                    var at = Quaternion.Euler(0f, a, 0f) * V(0f, .16f, r + .06f);
                    YardKit.Cylinder(body.transform, "RC dish candle", at, Vector3.up, .12f, .34f, Grey, Solid.None);
                    var flame = YardKit.Ball(body.transform, "Cue dish flame " + i, at + V(0f, .32f, 0f), .3f, Flare, Solid.None).GetComponent<Renderer>();
                    flame.enabled = false;
                    flames.Add(flame);
                }
                var edge = Shape(body.transform, "Cue dish wax " + i, wax, V(0f, .01f, 0f), Solid.None, RoyalVaultLook.CueRed).GetComponent<Renderer>();
                edge.enabled = false;
                dishes[i] = body.gameObject.AddComponent<ChapelDish>();
                dishes[i].Configure(round, i, edge, flames.ToArray());
            }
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
            font.Configure(round, dishes, water, whirl, jet.transform);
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
    }
}
