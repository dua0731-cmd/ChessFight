using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // The royal ice pond (왕실 얼음 연못, R1120: structure B "round the pond", design v0.1, grey box), early obstacle section 1-6:
    // the palace's winter festival on the frozen pond. A round bowl (r 54) round the pavilion at (0, 64): the bank at 4.4 m
    // (a 26° snow slope except the stone floors the way uses), its wall at r 43 into the outer moat (water at -0.3), the ice
    // band the saws have left (r 20 - 35 on the west half, 0 m), the cut lane across it, the jetty to the pavilion's moat and
    // its floes, the pavilion (eave 3 m, roof 4.1), the arch bridge to the east bank's stone strip (r 43 - 50), the ice house
    // across that strip and the slide tower on the north bank (deck 8.8, roof 15). Heights are the design's - the ice is 0 -
    // in a frame 4.4 m under the section's, so the entry yard's floor is the section's origin; x east, z north (the way in).
    // Every number is royal_ice_pond_layout.py's (ArtSource/PawnRush/RoyalIcePond) - the devices' in RoyalIcePondTimes -
    // and from now on these are the ones that count. Colours are meanings (RoyalClockTowerLook): orange held, slate not
    // held, purple moving, green rest, red a signal, grey floor; the ice is pale blue. No pieces anywhere: machines only.
    public static partial class RoyalIcePondBuilder
    {
        public const string FrameName = "Ice pond (the ice at section y -4.4)";

        // ------------------------------------------------------------------ the place (royal_ice_pond_layout.py)
        public const float SlopeDeg = 26f, DriftDeg = 35f, SlopeRun = 12.3f, WedgeFoot = 50.35f, WedgeTip = 53.9f, WedgeHigh = 1.15f, RimY = T.BankY + 6f;
        public const float YardX = 18f, YardZ1 = 21f, HillX = 4.5f, HillZ0 = 12f, HillZ1 = 18f, RampZ0 = 5f, RampHalf = 1.5f;
        public const float WalkSide = .9f, WalkPier = 1.1f;   // the walk's stone sides and the piers at its foot (outward)
        public const float ChuteHalf = 1.5f, ChuteRail = 1.2f, ChuteRailZ1 = 29f;
        public const float NorthX = 24f, NorthZ0 = 107.2f;   // the yard's straight edge: the bank wall's back (C.y + RBank + .2) at x 0
        public const float StairRun = 5f, StairIn = 43.6f, StairSteps = 9f;

        // The ice band's cuts (the lane and the saws' strips): (angle, half width).
        static readonly Vector2[] Cuts = { new Vector2(180f, (T.LaneZ1 - T.LaneZ0) * .5f), new Vector2(T.Rails[0], T.Strip * .5f), new Vector2(T.Rails[1], T.Strip * .5f) };

        // The ice band slips whoever stands on it - underfoot only (IFloorSlipReceiver), with no 미끌미끌 look or sound
        // (the user 12-20: "얼음 빙판 미끌미끌 사운드랑 표시 넣지마", then "미끌 거리는 표시만 없애야지 실제로 미끌 거리는 건
        // 유지를 해"). This switch takes the slip off.
        public static readonly bool IceSlips = true;

        // Grey-box pictures (no collider unless said).
        static Material Ice => Arena.Lit("M_PondIce", Arena.Hex("#CFE8F3"), 0f, .92f);
        static Material Snow => Arena.Lit("M_PondSnow", Arena.Hex("#F3F6F8"), 0f, .3f);
        static Material Stone => Arena.Lit("M_PondStone", Arena.Hex("#9C968C"), 0f, .85f);
        static Material Glaze => Arena.Lit("M_PondGlaze", Arena.Hex("#8FD3F2"), .1f, .05f);
        static Material Sand => Arena.Lit("M_PondSand", Arena.Hex("#C8A86A"), 0f, .95f);
        static Material Carpet => Arena.Lit("M_PondCarpet", Arena.Hex("#9E2B2B"), 0f, .9f);
        static Material Arrow => Arena.Lit("M_PondArrow", Arena.Hex("#FFD45A"), .7f, .5f);
        static Material Wood => YardKit.WoodDark;
        static Material Brass => YardKit.Gold;
        static Material Iron => YardKit.Iron;

        static Material mist;
        // The pavilion's falling snow (a see-through white sheet; the grains of RoyalIcePondSnow stand for it in Play).
        static Material Mist
        {
            get
            {
                if (mist == null)
                {
                    mist = LitMaterials.NewLit(new Color(.93f, .97f, 1f, .42f), .2f);
                    mist.name = "M_PondMist";
                    LitMaterials.MakeTransparent(mist);
                }
                return mist;
            }
        }

        static PhysicsMaterial slippery;
        // The bank's snow slopes and the ice house's drift: nothing to stand on (and NoClimbSurface: nothing to hold).
        static PhysicsMaterial Slippery => slippery != null ? slippery : (slippery = new PhysicsMaterial("Pond snow slope")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounciness = 0f,
            bounceCombine = PhysicsMaterialCombine.Minimum
        });

        public static void Build(RoyalIcePondSection pond)
        {
            var root = pond.transform;
            var old = root.Find(RoyalIcePondSection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(RoyalIcePondSection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var frame = new GameObject(FrameName).transform;
            frame.SetParent(content.transform, false);
            frame.localPosition = new Vector3(0f, -T.BankY, 0f);
            var b = new CourseBuilder(Look.Kit, frame);

            Bowl(b);
            EntryYard(b);
            Band(b);
            Saws(b);
            Carousel(b);
            Pavilion(b);
            Floes(b);
            Bridge(b);
            EastBank(b);
            IceHouse(b);
            NorthBank(b);
            Tower(b);
            TheWay(b);
            Course(b);

            pond.GetComponent<PawnRushSection>().Describe(RoyalIcePondSection.Id, RoyalIcePondSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, RoyalIcePondSection.Entry, RoyalIcePondSection.Exit, 0f, Beats());
            if (Application.isPlaying) content.AddComponent<RoyalIcePondDressing>();   // R1120 step 5 (12-21): the Blender models over the grey box
            if (Application.isPlaying) content.AddComponent<RoyalIcePondSound>();      // R1120 12-27: the pond's sounds, sign by sign
            content.SetActive(true);   // the movers wake here with their pose on the clock
        }

        // ------------------------------------------------------------------ helpers

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Turned so local x points out from the pond's middle at `deg` and local z along the ring (towards larger angles).
        static Quaternion Ring(float deg) => Quaternion.Euler(0f, -deg, 0f);

        // Turned so local z points out from the middle along the radius at `deg` (local x across it).
        static Quaternion Radial(float deg) => Quaternion.Euler(0f, 90f - deg, 0f);

        // A point `along` metres out on the radius at `deg`, `across` to its clockwise side.
        static Vector3 OnRadius(float deg, float along, float across, float y) =>
            T.P(along, deg, y) + new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad), 0f, -Mathf.Cos(deg * Mathf.Deg2Rad)) * across;

        // The yaw (Unity) that faces the way (dx, dz).
        static float Yaw(float dx, float dz) => Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;

        // A face that cannot be held (slate), x0..x1, y0..y1, z0..z1.
        static GameObject Block(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
            YardKit.Span(b.parent, name, V(x0, y0, z0), V(x1, y1, z1), Look.NoClimb, YardKit.Solid.NoClimb);

        // A floor walked on whose edges cannot be held: grey (or `material`), `thick` deep under `top`.
        static GameObject Deck(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top, float thick, Material material = null)
        {
            var go = YardKit.Span(b.parent, name, V(x0, top - thick, z0), V(x1, top, z1), material != null ? material : Look.Floor, YardKit.Solid.NoClimb);
            go.AddComponent<CourseFloor>();
            return go;
        }

        // A mass whose top is walked on: slate sides, a grey (or `top`) top.
        static GameObject Mass(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1, Material top = null)
        {
            var go = Block(b, name, x0, x1, y0, y1, z0, z1);
            go.AddComponent<CourseFloor>();
            YardKit.Span(b.parent, name + " top", V(x0, y1 - .01f, z0), V(x1, y1 + .005f, z1), top != null ? top : Look.Floor, YardKit.Solid.None);
            return go;
        }

        static GameObject Picture(Transform parent, string name, Vector3 centre, Vector3 size, Material material, Quaternion? turn = null) =>
            YardKit.Box(parent, name, centre, size, material, YardKit.Solid.None, turn);

        static GameObject PictureSpan(Transform parent, string name, Vector3 min, Vector3 max, Material material) =>
            YardKit.Span(parent, name, min, max, material, YardKit.Solid.None);

        // A ring piece r0..r1, a0..a1 (degrees), y0..y1, in boxes of `step` degrees or less. Each box is as long as the arc at
        // its outer radius (they overlap a little inside, never leave a gap outside).
        static List<GameObject> Sector(Transform parent, string name, float r0, float r1, float a0, float a1, float y0, float y1,
                                       Material material, YardKit.Solid solid, float step = 2.5f)
        {
            var made = new List<GameObject>();
            if (a1 <= a0) return made;
            int n = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / step));
            float d = (a1 - a0) / n;
            for (int i = 0; i < n; i++)
            {
                float a = a0 + d * (i + .5f);
                made.Add(YardKit.Box(parent, name, T.P((r0 + r1) * .5f, a, (y0 + y1) * .5f),
                                     V(r1 - r0, y1 - y0, d * Mathf.Deg2Rad * r1 + .04f), material, solid, Ring(a)));
            }
            return made;
        }

        // A floor ring piece: grey (or `material`) with edges not held, walked on.
        static List<GameObject> FloorSector(Transform parent, string name, float r0, float r1, float a0, float a1, float top, float thick, Material material = null)
        {
            var made = Sector(parent, name, r0, r1, a0, a1, top - thick, top, material != null ? material : Look.Floor, YardKit.Solid.NoClimb);
            foreach (var go in made) go.AddComponent<CourseFloor>();
            return made;
        }

        // A snow slope ring: from r0 at height y0 up at `deg` for `run` metres, a0..a1 in boxes of 4°. Frictionless and not
        // held: whoever lands on it slides off its foot (into the moat, or back onto the floor it rises from).
        static void SnowSlope(Transform parent, string name, float r0, float y0, float a0, float a1, float deg, float run)
        {
            if (a1 <= a0) return;
            int n = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / 4f));
            float d = (a1 - a0) / n, rise = run * Mathf.Tan(deg * Mathf.Deg2Rad);
            for (int i = 0; i < n; i++)
            {
                float a = a0 + d * (i + .5f);
                var go = YardKit.Slab(parent, name, T.P(r0, a, y0), T.P(r0 + run, a, y0 + rise), d * Mathf.Deg2Rad * (r0 + run) + .3f, 1.5f,
                                      Snow, YardKit.Solid.NoClimb);
                go.GetComponent<Collider>().sharedMaterial = Slippery;
            }
        }

        // ------------------------------------------------------------------ the bowl: water, the bank wall, the snow slopes

        static void Bowl(CourseBuilder b)
        {
            var at = b.Group("IP bowl");
            // The water (a picture; the course's kill volume, the pools and the splash are in Course).
            YardKit.Cylinder(at, "IP pond water", V(T.C.x, T.WaterY - .025f, T.C.y), Vector3.up, 2f * T.RBank + .4f, .05f, YardKit.Water, YardKit.Solid.None);
            // The bank wall round the pond (r 43): slate, not held, its top just under the bank's floors.
            Sector(at, "IP bank wall", T.RBank - .3f, T.RBank + .2f, 0f, 360f, -1.2f, T.BankY - .1f, Look.NoClimb, YardKit.Solid.NoClimb, 3f);
            // The 26° snow slopes everywhere the way does not go: from the bank's edge up to the festival ground (10.4 m).
            float yardA0 = 245f, yardA1 = 295f, northA0 = 61.5f, northA1 = 101f;   // the north yard: x -8 .. 24 at the bank's edge
            SnowSlope(at, "IP snow slope", T.RBank - .3f, T.BankY - .05f, northA1, yardA0, SlopeDeg, SlopeRun);
            SnowSlope(at, "IP snow slope", T.RBank - .3f, T.BankY - .05f, yardA1, 368f, SlopeDeg, SlopeRun);
            // Behind the east bank's stone strip (r 50 on), and the ice house's drift at 35° from its roof.
            SnowSlope(at, "IP snow slope (east bank)", T.StripR1, T.BankY - .05f, 8f, T.VaultA0, SlopeDeg, SlopeRun - 7f);
            SnowSlope(at, "IP snow slope (east bank)", T.StripR1, T.BankY - .05f, T.VaultA1, northA0, SlopeDeg, SlopeRun - 7f);
            SnowSlope(at, "IP ice house drift", T.StripR1, T.VaultY - .05f, T.VaultA0, T.VaultA1, DriftDeg, 5f);
        }

        // ------------------------------------------------------------------ ① the entry yard, the sled hill and the chute

        public const float YardWallY = 7.1f;                 // the top of the walls beside the sled hill (12-26)

        static void EntryYard(CourseBuilder b)
        {
            var at = b.Group("IP entry yard");
            Deck(b, "IP entry yard", -YardX, YardX, 0f, YardZ1, T.BankY, 1f, Stone).transform.SetParent(at, true);
            // Out to the bank wall (r 42.7 .. 43.2) north of the yard in strips that never reach out over the water (12-21:
            // the old 2 m strips ran to the circle at their farther side and stood up to 0.5 m out over the pond, as the north
            // yard's did): each ends on the wall's inner face at its nearer side, its farther corner leaving a wedge of at
            // most .4 m under the wall's top.
            const float rIn = 42.75f;
            for (float x = -YardX; x < YardX - .01f; )
            {
                float mid = Mathf.Abs(x) + 2f;
                float w = Mathf.Min(2f, YardX - x, .4f * Mathf.Sqrt(rIn * rIn - mid * mid) / mid);
                float near = (x < 0f && x + w > 0f) ? 0f : Mathf.Min(Mathf.Abs(x), Mathf.Abs(x + w));
                float z1 = T.C.y - Mathf.Sqrt(rIn * rIn - near * near);
                if (z1 > YardZ1 + .02f) Deck(b, "IP entry yard (to the bank's edge)", x, x + w, YardZ1 - .1f, z1, T.BankY, 1f, Stone).transform.SetParent(at, true);
                x += w;
            }
            // The cut's walls (the festival ground is 6 m higher) and the gate's walls either side of the entry.
            Block(b, "IP entry yard west wall", -YardX - .5f, -YardX, T.BankY - 1f, RimY, -.5f, 26f).transform.SetParent(at, true);
            Block(b, "IP entry yard east wall", YardX, YardX + .5f, T.BankY - 1f, RimY, -.5f, 26f).transform.SetParent(at, true);
            Block(b, "IP gate wall (west)", -YardX, -6f, T.BankY - 1f, T.BankY + 4f, -.5f, 0f).transform.SetParent(at, true);
            Block(b, "IP gate wall (east)", 6f, YardX, T.BankY - 1f, T.BankY + 4f, -.5f, 0f).transform.SetParent(at, true);
            PictureSpan(at, "IP gate arch", V(-6f, T.BankY + 4f, -.5f), V(6f, T.BankY + 5f, 0f), YardKit.WallStone);

            // The sled hill: the walk up (3 m wide, 17.4°) and its deck (6.6 m).
            b.Ramp("IP sled hill walk", -RampHalf, RampHalf, RampZ0, HillZ0, T.BankY, T.HillY, T.HillY - T.BankY).transform.SetParent(at, true);
            // Its stone sides 0.9 m thick and a pier at the foot of each (R1120 step 6, 12-21, the user "두껍게 해": the exact
            // concept IPX_01's walls; they were 0.3 m) - outward only, the walk keeps its 3 m.
            foreach (float s in new[] { -1f, 1f })
            {
                string wall = s < 0f ? "west" : "east";
                Block(b, "IP sled hill walk's " + wall + " side", Mathf.Min(s * RampHalf, s * (RampHalf + WalkSide)), Mathf.Max(s * RampHalf, s * (RampHalf + WalkSide)),
                      T.BankY, T.HillY + .9f, RampZ0, HillZ0).transform.SetParent(at, true);
                Block(b, "IP sled hill walk's " + wall + " pier", Mathf.Min(s * RampHalf, s * (RampHalf + WalkPier)), Mathf.Max(s * RampHalf, s * (RampHalf + WalkPier)),
                      T.BankY, T.HillY + 1.35f, RampZ0 - .25f, RampZ0 + .95f).transform.SetParent(at, true);
            }
            Mass(b, "IP sled hill", -HillX, HillX, T.BankY - .5f, T.HillY, HillZ0, HillZ1, Wood).transform.SetParent(at, true);
            // Rails round the hill's deck but at the walk and the gate (1.2 m).
            Block(b, "IP sled hill rail (west)", -HillX, -HillX + .2f, T.HillY, T.HillY + 1.2f, HillZ0, HillZ1).transform.SetParent(at, true);
            Block(b, "IP sled hill rail (east)", HillX - .2f, HillX, T.HillY, T.HillY + 1.2f, HillZ0, HillZ1).transform.SetParent(at, true);
            Block(b, "IP sled hill rail (south-west)", -HillX, -RampHalf, T.HillY, T.HillY + 1.2f, HillZ0, HillZ0 + .2f).transform.SetParent(at, true);
            Block(b, "IP sled hill rail (south-east)", RampHalf, HillX, T.HillY, T.HillY + 1.2f, HillZ0, HillZ0 + .2f).transform.SetParent(at, true);
            Block(b, "IP sled hill rail (north-west)", -HillX, -ChuteHalf - .3f, T.HillY, T.HillY + 1.2f, HillZ1 - .2f, HillZ1).transform.SetParent(at, true);
            Block(b, "IP sled hill rail (north-east)", ChuteHalf + .3f, HillX, T.HillY, T.HillY + 1.2f, HillZ1 - .2f, HillZ1).transform.SetParent(at, true);
            // From the hill's north corners to the cut's walls (12-26, the user's pink lines: "분홍색으로 칠해진 부분 벽으로 막아주고"): behind the
            // hill there is only the bare edge of the bank. 2.7 m: over a jump (0.87 m) and not held, low enough to see the pond over.
            foreach (float s in new[] { -1f, 1f })
            {
                string which = s < 0f ? "west" : "east";
                Block(b, "IP yard wall (" + which + ")", Mathf.Min(s * HillX, s * YardX), Mathf.Max(s * HillX, s * YardX),
                      T.BankY - .5f, YardWallY, HillZ1 - .5f, HillZ1).transform.SetParent(at, true);
                Block(b, "IP yard wall pier (" + which + ")", Mathf.Min(s * 10.85f, s * 11.65f), Mathf.Max(s * 10.85f, s * 11.65f),
                      T.BankY - .5f, YardWallY + .75f, HillZ1 - .65f, HillZ1 + .15f).transform.SetParent(at, true);
            }

            // The chute (26°, 3 m) from the gate over the bank wall and the moat onto the ice, with 1.2 m rails as far as the
            // band (none gets on or off it but at its ends) and a trestle under it over the yard.
            Vector3 gate = T.Gate, foot = T.ChuteFoot, d = foot - gate;
            Vector3 side = new Vector3(d.z, 0f, -d.x).normalized;   // to the east of the way down
            var chute = b.SlopeBetween("IP chute", gate, foot, 2f * ChuteHalf, .4f, 0f, Look.Down, true);
            chute.AddComponent<CourseFloor>().sloped = true;
            chute.transform.SetParent(at, true);
            float yardEdge = (YardZ1 + .5f - gate.z) / d.z;
            b.SlopeBetween("IP chute trestle (over the yard)", gate, gate + d * yardEdge, 2f * ChuteHalf, 3f, 0f, Look.NoClimb, true).transform.SetParent(at, true);
            float railEnd = (ChuteRailZ1 - gate.z) / d.z;
            foreach (float s in new[] { -1f, 1f })
                b.SlopeBetween("IP chute rail", gate + side * s * (ChuteHalf + .1f), gate + d * railEnd + side * s * (ChuteHalf + .1f), .2f, .4f, ChuteRail,
                               Look.NoClimb, true).transform.SetParent(at, true);
            for (int k = 1; k <= 3; k++)
            {
                Vector3 p = gate + d * ((YardZ1 + 2.5f * k - gate.z) / d.z);
                PictureSpan(at, "IP chute trestle", V(p.x - ChuteHalf, T.WaterY - .5f, p.z - .15f), V(p.x + ChuteHalf, p.y - .45f, p.z + .15f), Wood);
            }
        }

        // ------------------------------------------------------------------ ② the ice band and its cuts

        // The band (r 20 - 35, 90° - 272°, ice 0.6 m thick on the water) in three rings of boxes, leaving the lane and the
        // saws' strips open; beside each cut a box along it fills the wedge the rings' radial edges leave.
        static void Band(CourseBuilder b)
        {
            var at = b.Group("IP ice band");
            float[] rings = { T.RIceIn, 25f, 30f, T.RIceOut };
            for (int k = 0; k < 3; k++)
            {
                float ri = rings[k], ro = rings[k + 1];
                var open = new List<Vector2>();   // excluded angle ranges
                var cutHalf = new float[Cuts.Length];
                for (int c = 0; c < Cuts.Length; c++)
                {
                    // the cut's edge at the ring's inner radius, plus what a 2.5° box overhangs its angle there
                    float half = Mathf.Asin(Cuts[c].y / ri) * Mathf.Rad2Deg + 1.25f * (ro - ri) / ri + .05f;
                    cutHalf[c] = half;
                    open.Add(new Vector2(Cuts[c].x - half, Cuts[c].x + half));
                }
                open.Sort((p, q) => p.x.CompareTo(q.x));
                float a = T.BandA0;
                foreach (var o in open)
                {
                    MarkIce(FloorSector(at, "IP ice band", ri, ro, a, o.x, 0f, T.IceThick, Ice));
                    a = o.y;
                }
                MarkIce(FloorSector(at, "IP ice band", ri, ro, a, T.BandA1, 0f, T.IceThick, Ice));
                // The fillers beside each cut.
                for (int c = 0; c < Cuts.Length; c++)
                {
                    float hw = Cuts[c].y, far = ro * Mathf.Sin(cutHalf[c] * Mathf.Deg2Rad) + .08f;
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var go = YardKit.Box(at, "IP ice band (beside a cut)", OnRadius(Cuts[c].x, (ri + ro) * .5f, s * (hw + far) * .5f, -T.IceThick * .5f),
                                             V(far - hw, T.IceThick, ro - ri + .04f), Ice, YardKit.Solid.NoClimb, Radial(Cuts[c].x));
                        go.AddComponent<CourseFloor>();
                        go.AddComponent<PondIce>();
                    }
                }
            }
        }

        static void MarkIce(List<GameObject> made)
        {
            foreach (var go in made) go.AddComponent<PondIce>();
        }

        // ② Two saw carts on their rails and the strips they cut (15 one-metre pieces a rail).
        static void Saws(CourseBuilder b)
        {
            var at = b.Group("IP ice saws");
            for (int i = 0; i < T.Rails.Length; i++)
            {
                float a = T.Rails[i];
                for (int k = 0; k < T.StripSegments; k++)
                {
                    float s = (k + .5f) * T.RailLen / T.StripSegments;
                    var strip = new GameObject("IP saw strip " + (i + 1) + "." + (k + 1));
                    strip.transform.SetParent(at, false);
                    strip.transform.localPosition = T.RailPoint(i, s);
                    strip.transform.localRotation = Radial(a);
                    var slab = YardKit.Box(strip.transform, "IP saw strip ice", V(0f, -T.IceThick * .5f, 0f), V(T.Strip - .04f, T.IceThick, T.RailLen / T.StripSegments + .02f),
                                           Ice, YardKit.Solid.NoClimb);
                    slab.AddComponent<CourseFloor>();
                    slab.AddComponent<PondIce>();
                    strip.AddComponent<IceSawStrip>().Configure(i, s);
                }
                // The rails either side of the strip (pictures) and the cart.
                foreach (float side in new[] { -1f, 1f })
                    Picture(at, "IP saw rail", OnRadius(a, (T.RIceIn + T.RIceOut) * .5f, side * (T.Strip * .5f + .3f), .04f), V(.12f, .08f, T.RailLen + 1f), Iron, Radial(a));
                var cart = new GameObject("IP saw cart " + (i + 1));
                cart.transform.SetParent(at, false);
                YardKit.Box(cart.transform, "IP saw cart body", V(0f, .75f, 0f), V(T.Strip + 1f, 1.4f, 1.2f), Look.Mover, YardKit.Solid.NoClimb);
                YardKit.Cylinder(cart.transform, "IP saw blade", V(0f, .45f, .75f), Vector3.right, 1.1f, .05f, Iron, YardKit.Solid.None);
                cart.AddComponent<IceSawCart>().Configure(i);
            }
        }

        // ------------------------------------------------------------------ ③ the skating carousel over the cut lane

        static void Carousel(CourseBuilder b)
        {
            var at = b.Group("IP carousel");
            var frame = new GameObject("IP carousel (turns)");
            frame.transform.SetParent(at, false);
            frame.transform.localPosition = V(T.K.x, 0f, T.K.y);
            var f = frame.transform;
            // The hub: a turning post nobody stands on (slate, a cone over it), from under the water to the arms.
            YardKit.Cylinder(f, "IP carousel hub", V(0f, 1.1f, 0f), Vector3.up, 2f * T.HubR, 4.6f, Look.NoClimb, YardKit.Solid.NoClimb);
            YardKit.Cone(f, "IP carousel hub's cap", V(0f, 3.4f, 0f), 2.4f, 1.4f, Brass);
            // Arms built at 60° j (the clock turns the frame: arm j's angle is 60 j - CarouselYaw).
            for (int j = 0; j < T.Arms; j++)
            {
                float a = 60f * j;
                Vector3 dir = T.Dir(a), across = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, -Mathf.Cos(a * Mathf.Deg2Rad));
                Picture(f, "IP carousel arm", dir * ((T.HubR + T.RArm) * .5f) + V(0f, T.ArmY, 0f), V(.22f, .22f, T.RArm - T.HubR + .3f), Wood, Radial(a));
                Picture(f, "IP carousel hanger", dir * T.RArm + V(0f, (T.ArmY + T.HandleY) * .5f, 0f), V(.06f, T.ArmY - T.HandleY, .06f), Iron);
                // (the user, 12-25: "회전 손잡이 탈 때 카메라가 불필요 하게 당겨지는 거 고쳐줘": the bar is right by the head of whoever hangs
                // on it, and the camera took it for a wall. It looks through the bars now; the hub still stops it.)
                YardKit.Cylinder(f, "IP carousel handle (held)", dir * T.RArm + V(0f, T.HandleY, 0f), across, T.HandleD, T.HandleL, Look.Climb, YardKit.Solid.GrabOnly)
                       .AddComponent<ChessFight.Game.CameraSeeThrough>();
            }
            // The windmill on the west bank that turns it (pictures; its shaft under the water).
            float baseY = T.BankY + (T.Radius(T.Windmill) - (T.RBank - .3f)) * Mathf.Tan(SlopeDeg * Mathf.Deg2Rad);
            Vector3 mill = new Vector3(T.Windmill.x, baseY, T.Windmill.z);
            PictureSpan(at, "IP windmill", mill + V(-1.5f, -.5f, -1.5f), mill + V(1.5f, 6f, 1.5f), Wood);
            YardKit.Cone(at, "IP windmill roof", mill + V(0f, 6f, 0f), 4f, 2f, YardKit.Roof);
            var pivot = new GameObject("IP windmill hub").transform;
            pivot.SetParent(at, false);
            pivot.localPosition = mill + V(1.8f, 5f, 0f);
            pivot.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var sails = new GameObject("IP windmill sails").transform;
            sails.SetParent(pivot, false);
            for (int k = 0; k < 4; k++)
                Picture(sails, "IP windmill sail", Quaternion.Euler(0f, 0f, 90f * k) * V(0f, 2.5f, 0f), V(.8f, 4.6f, .08f), Snow, Quaternion.Euler(0f, 0f, 90f * k));
            PictureSpan(at, "IP carousel shaft", V(mill.x + 1f, T.WaterY - .35f, T.K.y - .1f), V(T.K.x - T.HubR, T.WaterY - .15f, T.K.y + .1f), Iron);
            frame.AddComponent<SkateCarousel>().Configure(sails);
        }
    }
}
