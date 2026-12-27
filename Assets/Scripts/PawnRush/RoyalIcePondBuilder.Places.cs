using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // The royal ice pond's middle and far side: the jetty, the floes and the pavilion (④), the arch bridge and its glaze (⑤),
    // the east bank's stone strip and the ice house (⑥), the north bank and the slide tower (⑦).
    public static partial class RoyalIcePondBuilder
    {
        // The north yard's east wall starts where the east bank's strip (r 50) meets x NorthX: south of it the strip runs
        // into the yard (R1120 grey box: from z 98 the wall cut the way).
        public const float NorthWestX = -8f, NorthEastWallZ0 = 107.5f, GateR = 19.6f, GateH = 4.6f;

        // ------------------------------------------------------------------ ④ the jetty, the pavilion and its eave's snow sweep

        static void Pavilion(CourseBuilder b)
        {
            var at = b.Group("IP pavilion");
            // The jetty: an uncut tongue of ice at 95°, from the band to the pavilion's moat.
            var jetty = YardKit.Box(at, "IP jetty", OnRadius(T.JettyA, (T.RMoat + T.RIceIn + .5f) * .5f, 0f, -T.IceThick * .5f),
                                    V(T.JettyW, T.IceThick, T.RIceIn + .5f - T.RMoat), Ice, YardKit.Solid.NoClimb, Radial(T.JettyA));
            jetty.AddComponent<CourseFloor>();
            jetty.AddComponent<PondIce>();
            // The jetty's gate where it leaves the band: two mooring posts in the moat either side of it, a beam across and a
            // pennant over the middle - seen ahead along the skating yard's arc, where the pavilion itself is off to the right
            // (R1120 grey box: the next beat's landmark in frame at the rest's start). Pictures: the posts stand in the water.
            for (int side = -1; side <= 1; side += 2)
                PictureSpan(at, "IP jetty gate's post", OnRadius(T.JettyA, GateR, side * (T.JettyW * .5f + .45f), -1f) + V(-.18f, 0f, -.18f),
                            OnRadius(T.JettyA, GateR, side * (T.JettyW * .5f + .45f), GateH) + V(.18f, 0f, .18f), Wood);
            Picture(at, "IP jetty gate's beam", OnRadius(T.JettyA, GateR, 0f, GateH - .2f), V(T.JettyW + 1.6f, .35f, .35f), Wood, Radial(T.JettyA));
            PictureSpan(at, "IP jetty gate's pole", OnRadius(T.JettyA, GateR, 0f, GateH) + V(-.06f, 0f, -.06f), OnRadius(T.JettyA, GateR, 0f, GateH + 2f) + V(.06f, 0f, .06f), Brass);
            Picture(at, "IP jetty gate's pennant", OnRadius(T.JettyA, GateR, .9f, GateH + 1.4f), V(1.7f, 1f, .06f), YardKit.Banner, Radial(T.JettyA));
            // The wall: a lattice (held, orange) from under the water to the eave; the roof a 12° cone of snow (walked, not held).
            YardKit.Cylinder(at, "IP pavilion wall (lattice, held)", V(T.C.x, (T.EaveY - 1.2f) * .5f, T.C.y), Vector3.up, 2f * T.RPav, T.EaveY + 1.2f,
                             Look.Climb, YardKit.Solid.Solid);
            var roof = YardKit.Cone(at, "IP pavilion roof", V(T.C.x, T.EaveY, T.C.y), 2f * T.RPav, T.RoofTop - T.EaveY, Snow);
            var hull = roof.AddComponent<MeshCollider>();
            hull.sharedMesh = roof.GetComponent<MeshFilter>().sharedMesh;
            hull.convex = true;
            roof.AddComponent<NoClimbSurface>();
            roof.AddComponent<CourseFloor>().sloped = true;
            var crown = YardKit.Cone(at, "IP pavilion roof's crown", V(T.C.x, T.PavCrownBase, T.C.y), 2f * T.PavCrownR, T.PavCrownTop - T.PavCrownBase, Snow);
            var crownHull = crown.AddComponent<MeshCollider>();
            crownHull.sharedMesh = crown.GetComponent<MeshFilter>().sharedMesh;
            crownHull.convex = true;
            crown.AddComponent<NoClimbSurface>();
            crown.AddComponent<CourseFloor>().sloped = true;

            // The eave's snow sweep (EaveSnow at the pavilion's middle on the ice): the finial's wind vane, the sweep cart on its
            // ring rail, the snow it pushes over the eave, the two paddle wheels under the pavilion that turn the floes' water.
            var sweep = new GameObject("IP eave snow sweep");
            sweep.transform.SetParent(at, false);
            sweep.transform.localPosition = V(T.C.x, 0f, T.C.y);
            var s = sweep.transform;
            PictureSpan(s, "IP finial", V(-.12f, T.PavCrownTop, -.12f), V(.12f, T.PavCrownTop + 1.6f, .12f), Brass);
            var vane = new GameObject("IP wind vane").transform;
            vane.SetParent(s, false);
            vane.localPosition = V(0f, T.PavCrownTop + 1.6f, 0f);
            Picture(vane, "IP wind vane arrow", V(0f, 0f, .35f), V(.08f, .35f, 1.2f), Brass);
            float railY = T.RoofTop - (T.RoofTop - T.EaveY) * T.SnowR / T.RPav + .04f;
            YardKit.Ring(s, "IP sweep rail", V(0f, railY, 0f), Vector3.up, T.SnowR, .12f, .06f, 36, Iron, YardKit.Solid.None);
            var cart = new GameObject("IP sweep cart").transform;
            cart.SetParent(s, false);
            Picture(cart, "IP sweep cart", V(0f, 0f, 0f), V(.9f, .5f, 1.1f), Iron);
            Picture(cart, "IP sweep cart's blade", V(0f, -.05f, .65f), V(1.4f, .4f, .1f), Wood);
            var curtain = Picture(s, "IP falling snow", Vector3.zero, V(T.SnowSpan * Mathf.Deg2Rad * (T.RPav + .35f), T.EaveY - .2f, .15f), Mist).transform;
            var paddles = new Transform[2];
            for (int k = 0; k < 2; k++)
            {
                float a = 200f + 160f * k;
                var axle = new GameObject("IP paddle wheel axle").transform;
                axle.SetParent(s, false);
                axle.localPosition = T.P(T.RPav + .5f, a, -.1f) - V(T.C.x, 0f, T.C.y);
                axle.localRotation = Radial(a);
                paddles[k] = new GameObject("IP paddle wheel").transform;
                paddles[k].SetParent(axle, false);
                Picture(paddles[k], "IP paddle", Vector3.zero, V(.9f, .12f, .25f), Wood);
                Picture(paddles[k], "IP paddle", Vector3.zero, V(.12f, .9f, .25f), Wood);
            }
            sweep.AddComponent<EaveSnow>().Configure(cart, curtain, vane, paddles);
        }

        // ④ Two rings of floes in the pavilion's moat: each body at the pond's middle on the ice (PondFloe moves it).
        static void Floes(CourseBuilder b)
        {
            var at = b.Group("IP floes");
            for (int ring = 0; ring < T.RingR.Length; ring++)
                for (int k = 0; k < T.RingN[ring]; k++)
                {
                    var floe = new GameObject("IP floe " + (ring == 0 ? "out " : "in ") + (k + 1));
                    floe.transform.SetParent(at, false);
                    floe.transform.localPosition = V(T.C.x, 0f, T.C.y);
                    var slab = YardKit.Box(floe.transform, "IP floe ice", V(0f, .05f - T.FloeThick * .5f, 0f), V(T.Floe, T.FloeThick, T.Floe), Ice, YardKit.Solid.NoClimb);
                    slab.AddComponent<CourseFloor>();
                    slab.AddComponent<PondIce>();
                    floe.AddComponent<PondFloe>().Configure(ring, k);
                }
        }

        // ------------------------------------------------------------------ ⑤ the arch bridge and the glaze under its crown

        static void Bridge(CourseBuilder b)
        {
            var at = b.Group("IP arch bridge");
            for (int i = 1; i < T.Bridge.Length; i++)
            {
                Vector3 from = T.P(T.Bridge[i - 1].x, T.BridgeA, T.Bridge[i - 1].y), to = T.P(T.Bridge[i].x, T.BridgeA, T.Bridge[i].y);
                var deck = b.SlopeBetween("IP bridge deck", from, to, T.BridgeW, .6f, 0f, Stone, true);
                deck.AddComponent<CourseFloor>().sloped = true;
                deck.transform.SetParent(at, true);
            }
            foreach (float r in new[] { 9f, 18f, 27f, 36f })
            {
                float top = T.BridgeY(r) - .6f, bottom = T.WaterY - 1f;
                Picture(at, "IP bridge pier", OnRadius(T.BridgeA, r, 0f, (top + bottom) * .5f), V(T.BridgeW - .4f, top - bottom, 1.2f), Stone, Radial(T.BridgeA));
            }
            // The glaze (GlazeBridge at its foot on the bridge's middle line, local z up the bridge): a patch a metre, a rail
            // beside each edge of the deck and the cart on it (the user, 12-25: the ice on the right, the sand on the left).
            var glaze = new GameObject("IP glaze (sprinkler and sand cart)");
            glaze.transform.SetParent(at, false);
            glaze.transform.localPosition = T.P(T.GlazeR0, T.BridgeA, T.GlazeY0);
            glaze.transform.localRotation = Radial(T.BridgeA);
            var g = glaze.transform;
            float len = T.GlazeLen, rise = T.CrownY - T.GlazeY0, pitch = Mathf.Atan2(rise, len) * Mathf.Rad2Deg, slant = Mathf.Sqrt(len * len + rise * rise);
            var patches = new Renderer[Mathf.CeilToInt(len)];
            for (int k = 0; k < patches.Length; k++)
            {
                float z = len - (k + .5f);
                patches[k] = Picture(g, "IP glaze", V(0f, rise * z / len + .03f, z), V(T.BridgeW - .2f, .03f, 1.02f), Glaze, Quaternion.Euler(-pitch, 0f, 0f))
                    .GetComponent<Renderer>();
            }
            foreach (float x in new[] { T.CartRail, -T.CartRail })
                Picture(g, "IP glaze cart rail", V(x, rise * .5f + .02f, len * .5f), V(.12f, .08f, slant + 1f), Iron, Quaternion.Euler(-pitch, 0f, 0f));
            var spray = new GameObject("IP sprinkler cart").transform;
            spray.SetParent(g, false);
            Picture(spray, "IP sprinkler cart", V(0f, .35f, 0f), V(.7f, .7f, .9f), Iron);
            Picture(spray, "IP sprinkler's barrel", V(0f, .85f, 0f), V(.6f, .4f, .6f), Wood);
            var sand = new GameObject("IP sand cart").transform;
            sand.SetParent(g, false);
            Picture(sand, "IP sand cart", V(0f, .35f, 0f), V(.7f, .7f, .9f), Wood);
            Picture(sand, "IP sand cart's load", V(0f, .78f, 0f), V(.6f, .25f, .8f), Sand);
            // Their moving parts, no grey box of their own (ip_z3_glaze.py PIVOTS, in the carts' frames): the flap over the
            // sprinkler's mouth, the tipping hopper with its gate and load, the disc that slings the sand.
            Transform Part(Transform on, string name, Vector3 pivot)
            {
                var part = new GameObject(name).transform;
                part.SetParent(on, false);
                part.localPosition = pivot;
                return part;
            }
            var flap = Part(spray, "IP sprinkler flap", V(-.642f, .644f, -.130f));
            var hopper = Part(sand, "IP sand hopper", V(0f, .698f, -.140f));
            var gate = Part(hopper, "IP sand gate", V(.229f, -.046f, 0f));
            var load = Part(hopper, "IP sand load", V(0f, -.03f, 0f));
            var disc = Part(sand, "IP sand disc", V(.515f, .225f, -.057f));
            var bridge = glaze.AddComponent<GlazeBridge>();
            bridge.Configure(patches, spray, sand, rise);
            bridge.ConfigureParts(flap, hopper, gate, load, disc, pitch);
        }

        // ------------------------------------------------------------------ the east bank's stone strip

        static void EastBank(CourseBuilder b)
        {
            var at = b.Group("IP east bank");
            FloorSector(at, "IP east bank strip", T.StripR0, T.StripR1, 8f, T.VaultA0, T.BankY, 1f, Stone);
            FloorSector(at, "IP east bank strip", T.StripR0, T.StripR1, T.VaultA1, 72f, T.BankY, 1f, Stone);
        }

        // ------------------------------------------------------------------ ⑥ the ice house: ribs, boards, the avalanche's wedge

        static void IceHouse(CourseBuilder b)
        {
            var at = b.Group("IP ice house");
            float a0 = T.VaultA0, a1 = T.VaultA1, top = T.VaultY, low = T.TankFloorY, end = T.Deg(.3f);
            // The walls: the pond side (into the water, not held), the drift side, the two ends (no door).
            Sector(at, "IP ice house pond wall", T.StripR0, T.StripR0 + .5f, a0, a1, low, top, Look.NoClimb, YardKit.Solid.NoClimb, 2f);
            Sector(at, "IP ice house drift wall", T.StripR1 - .5f, T.StripR1, a0, a1, low, top, Look.NoClimb, YardKit.Solid.NoClimb, 2f);
            Sector(at, "IP ice house end wall (south-east)", T.StripR0, T.StripR1, a0 - end, a0, low, top, Look.NoClimb, YardKit.Solid.NoClimb);
            Sector(at, "IP ice house end wall (north-west)", T.StripR0, T.StripR1, a1, a1 + end, low, top, Look.NoClimb, YardKit.Solid.NoClimb);
            // The tank (the user 12-20, "가 안: 얼음물": no chute carrying the fallen out): ice water 4 m under the mats with
            // blocks floating in it; a picture only since 12-25 (Course: nobody can fall in).
            FloorSector(at, "IP ice house tank floor", T.StripR0 + .5f, T.StripR1 - .5f, a0, a1, T.TankFloorY, .4f, Look.NoClimb);
            Sector(at, "IP ice house tank water", T.StripR0 + .5f, T.StripR1 - .5f, a0, a1, T.TankY - .05f, T.TankY, YardKit.Water, YardKit.Solid.None);
            for (int k = 0; k < 4; k++)
                Picture(at, "IP ice block", T.P(45f + .9f * (k % 2), a0 + T.Deg(4f + 4.5f * k), T.TankY + .1f), V(.8f, .7f, .8f), Ice, Ring(a0 + T.Deg(4f + 4.5f * k)));

            // The roof: six stone ribs and five rows of boards between them.
            for (int k = 0; k <= T.Rows; k++)
            {
                float am = T.RibA(k) + T.Deg(T.RibD * .5f);
                var rib = YardKit.Box(at, "IP ice house rib " + (k + 1), T.P(T.BankRun, am, top - T.RoofThick * .5f),
                                      V(T.StripR1 - T.StripR0, T.RoofThick, T.RibD + .06f), Stone, YardKit.Solid.NoClimb, Ring(am));
                rib.AddComponent<CourseFloor>();
            }
            // (R1120 12-22: whole boards from wall to wall where the hatches and their straw mats were.)
            for (int row = 0; row < T.Rows; row++)
            {
                float am = T.RowA(row) + T.Deg(T.MatD * .5f);
                var boards = YardKit.Box(at, "IP ice house roof boards " + (row + 1), T.P(T.BankRun, am, top - .06f),
                                         V(T.StripR1 - T.StripR0, .2f, T.MatD * T.StripR1 / T.BankRun + .12f), Snow, YardKit.Solid.NoClimb, Ring(am));
                boards.AddComponent<CourseFloor>();
            }
            // The avalanche off the drift (RoofAvalanche, at the pond's middle on the ice) and the log wedge up the drift that
            // parts it and keeps the middle of the roof clear.
            var slide = new GameObject("IP roof avalanche");
            slide.transform.SetParent(at, false);
            slide.transform.localPosition = V(T.C.x, 0f, T.C.y);
            slide.AddComponent<RoofAvalanche>();
            float half = (T.SlideS0[1] - T.SlideS1[0]) * .5f, mid = (T.SlideS0[1] + T.SlideS1[0]) * .5f;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 foot = T.P(WedgeFoot, T.VaultA0 + T.Deg(mid + side * (half - .15f)), T.VaultY), tip = T.P(WedgeTip, T.VaultA0 + T.Deg(mid + side * .12f), T.VaultY);
                foot.y += (WedgeFoot - T.StripR1) * Mathf.Tan(DriftDeg * Mathf.Deg2Rad);
                tip.y += (WedgeTip - T.StripR1) * Mathf.Tan(DriftDeg * Mathf.Deg2Rad);
                YardKit.Slab(at, "IP avalanche wedge", foot + Vector3.up * WedgeHigh, tip + Vector3.up * WedgeHigh, .3f, WedgeHigh + .4f, Wood, YardKit.Solid.NoClimb);
            }

            // The side stair up to rib 1's drift end (south-east): nine steps outward, 0.3 - 3.3 m in front of the end wall, so
            // nobody runs at the mats - they step onto rib 1 from its side.
            float sa = a0 - T.Deg(1.8f), run = StairRun / StairSteps, rise = (T.VaultY - T.BankY) / StairSteps;
            for (int k = 0; k < StairSteps; k++)
            {
                float r0 = StairIn + k * run, stepTop = T.BankY + (k + 1) * rise;
                var step = YardKit.Box(at, "IP ice house side stair", T.P(r0 + run * .5f, sa, (T.BankY - .5f + stepTop) * .5f),
                                       V(run + .02f, stepTop - (T.BankY - .5f), 3f), Stone, YardKit.Solid.NoClimb, Ring(sa));
                step.AddComponent<CourseFloor>();
            }
            // The steps down at the north-west end, along the bank.
            float s0 = a1 + end, s1 = a1 + T.StairDeg;
            for (int k = 0; k < StairSteps; k++)
            {
                float stepTop = T.VaultY - (k + 1) * (T.VaultY - T.BankY) / (StairSteps + 1f);
                FloorSector(at, "IP ice house steps (north-west)", T.StripR0, T.StripR1, s0 + (s1 - s0) * k / StairSteps, s0 + (s1 - s0) * (k + 1) / StairSteps,
                            stepTop, stepTop - (T.BankY - 1f), Stone);
            }
        }

        // ------------------------------------------------------------------ the north bank

        static void NorthBank(CourseBuilder b)
        {
            var at = b.Group("IP north bank");
            Deck(b, "IP north yard", NorthWestX, NorthX, NorthZ0, T.ExitZ, T.BankY, 1f, Stone).transform.SetParent(at, true);
            // Down to the bank wall (r 42.7 .. 43.2) in strips that never reach out over the water (Z3, 12-21: the old straight
            // edge at z 105 stood 1.7 m out over the pond): each strip starts on the wall's inner face at its nearer side, so
            // its farther corner leaves a wedge of at most .4 m, under the wall's top.
            const float rIn = 42.75f;
            for (float x = NorthWestX; x < NorthX - .01f; )
            {
                float mid = Mathf.Abs(x) + 2f;   // the farthest the strip can reach, so the wedge bound holds on both sides
                float w = Mathf.Min(2f, NorthX - x, .4f * Mathf.Sqrt(rIn * rIn - mid * mid) / mid);
                float near = (x < 0f && x + w > 0f) ? 0f : Mathf.Min(Mathf.Abs(x), Mathf.Abs(x + w));
                float z0 = T.C.y + Mathf.Sqrt(rIn * rIn - near * near);
                if (z0 < NorthZ0 - .02f) Deck(b, "IP north yard (to the bank's edge)", x, x + w, z0, NorthZ0 + .1f, T.BankY, 1f, Stone).transform.SetParent(at, true);
                x += w;
            }
            // The west wall starts on the bank wall's back at x -8 (z 106.4), not out over the water.
            float westZ0 = T.C.y + Mathf.Sqrt((T.RBank + .2f) * (T.RBank + .2f) - (NorthWestX - .5f) * (NorthWestX - .5f));
            Block(b, "IP north yard west wall", NorthWestX - .5f, NorthWestX, T.BankY - 1f, RimY, westZ0, T.ExitZ + .5f).transform.SetParent(at, true);
            Block(b, "IP north yard east wall", NorthX, NorthX + .5f, T.BankY - 1f, RimY, NorthEastWallZ0, T.ExitZ + .5f).transform.SetParent(at, true);
            Block(b, "IP north yard far wall (west)", NorthWestX, -6f, T.BankY - 1f, RimY, T.ExitZ, T.ExitZ + .5f).transform.SetParent(at, true);
            Block(b, "IP north yard far wall (east)", 6f, NorthX, T.BankY - 1f, RimY, T.ExitZ, T.ExitZ + .5f).transform.SetParent(at, true);
        }

        // ------------------------------------------------------------------ ⑦ the slide tower and its lattice

        static void Tower(CourseBuilder b)
        {
            var at = b.Group("IP slide tower");
            Mass(b, "IP slide tower (planks, not held)", T.TowerX0, T.TowerX1, T.BankY - .5f, T.DeckY, T.TowerZ0, T.TowerZ1, Wood).transform.SetParent(at, true);
            YardKit.Span(at, "IP tower lattice (held)", V(T.LatticeX0, T.BankY, T.TowerZ0 - .3f), V(T.LatticeX1, T.DeckY, T.TowerZ0), Look.Climb, YardKit.Solid.Solid);
            Mass(b, "IP exit walkway", T.TowerX0, T.TowerX1, T.BankY - .5f, T.DeckY, T.TowerZ1, T.ExitZ, Wood).transform.SetParent(at, true);
            // Rails (1.2 m) round the deck and the walkway but where the lattice tops out and at the exit.
            float railTop = T.DeckY + 1.2f;
            Block(b, "IP tower rail (west)", T.TowerX0, T.TowerX0 + .2f, T.DeckY, railTop, T.TowerZ0, T.ExitZ).transform.SetParent(at, true);
            Block(b, "IP tower rail (east)", T.TowerX1 - .2f, T.TowerX1, T.DeckY, railTop, T.TowerZ0, T.ExitZ).transform.SetParent(at, true);
            Block(b, "IP tower rail (south-west)", T.TowerX0, T.LatticeX0, T.DeckY, railTop, T.TowerZ0, T.TowerZ0 + .2f).transform.SetParent(at, true);
            Block(b, "IP tower rail (south-east)", T.LatticeX1, T.TowerX1, T.DeckY, railTop, T.TowerZ0, T.TowerZ0 + .2f).transform.SetParent(at, true);
            // The posts and the roof at 15 m, the slide's start (pictures but the posts).
            foreach (float x in new[] { T.TowerX0, T.TowerX1 - .4f })
                foreach (float z in new[] { T.TowerZ0, T.TowerZ1 - .4f })
                    Block(b, "IP tower post", x, x + .4f, T.DeckY, T.TowerTop - .5f, z, z + .4f).transform.SetParent(at, true);
            PictureSpan(at, "IP tower roof beam", V(T.TowerX0, T.TowerTop - .5f, T.TowerZ0), V(T.TowerX1, T.TowerTop, T.TowerZ1), Wood);
            YardKit.Cone(at, "IP tower roof", V(0f, T.TowerTop, (T.TowerZ0 + T.TowerZ1) * .5f), 14f, 3.2f, YardKit.Roof);
            PictureSpan(at, "IP tower flag pole", V(-.08f, T.TowerTop + 3f, 115.9f), V(.08f, T.TowerTop + 6f, 116.1f), Iron);
            PictureSpan(at, "IP tower flag", V(.08f, T.TowerTop + 4.8f, 116f), V(2.2f, T.TowerTop + 5.9f, 116.05f), YardKit.Banner);
            Vector3 s0 = V(T.TowerX0, T.TowerTop - 2f, 116f), s1 = V(-30f, T.BankY + 2f, 126f);
            Picture(at, "IP the festival slide (picture)", (s0 + s1) * .5f, V(3f, .3f, Vector3.Distance(s0, s1)), Look.Down, Quaternion.LookRotation(s1 - s0, Vector3.up));

        }
    }
}
