using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;

namespace ChessFight.PawnRush
{
    // The Royal Alchemy Lab (왕실 연금술실, R1122: structure A "the hub", devices as picked, design v0.1, grey box), middle
    // obstacle section 2-7: a distillery hall on a day the still runs on its own. A round hall (radius 40 m, ceiling 34 m)
    // whose floor is the store of casks at -9 m - more than 8 m under every floor walked, so a fall anywhere is a fall back
    // to a checkpoint. In its middle the still (cauldron, neck, helmet, beak pipe), the two brick athanors either side, the
    // cooling tank and the gold receiving flask by the north wall. The way: up the stem pipe to the cauldron's front plate
    // (4.4 m), out along the west pipe bridge to the west athanor, round its top and '펑' - the steam under a circle throws
    // it up to the neck ring (8.8 m; a super jump, the user 12-20) - out along the east pipe bridge, up the cooling worm by
    // hand to the east athanor's top (13.2 m), round it and thrown again to the top deck (17.6 m), round the helmet to the
    // forked-pipe landing, then the pressure fork (grey box v0.3, 12-20; in one line since v0.4, 12-28: the landing, the
    // cooling tank and the exit behind each other): one circle of four throws on to the tank's lid and the one of three that
    // has the pressure just then to the flask, and out. Heights from the entry's floor, which is the section's frame (the entry's
    // threshold is the origin); x east, z north (the way in).
    // Every number is alchemy_lab_layout.py's (ArtSource/PawnRush/RoyalAlchemyLab) - the devices' in RoyalAlchemyLabTimes -
    // and from now on these are the ones that count. Colours are meanings (RoyalClockTowerLook): orange held, slate not
    // held, purple moving or carrying, red a signal, grey floor; copper and gold are pictures out of reach. No pieces
    // anywhere (the user, 12-16): the machines are seen.
    public static partial class RoyalAlchemyLabBuilder
    {
        public const string FrameName = "Alchemy lab (the entry's floor at section y 0)";

        // ------------------------------------------------------------------ the place (alchemy_lab_layout.py)
        public const float L0 = 0f, L1 = 4.4f, L2 = 8.8f, L3 = 13.2f, L4 = 17.6f, Ceiling = 34f, Cellar = -9f;
        // 12-29, the user: "지붕 없애주고 2번 째 사진 관 낮춰줘". The hall is open at the top: Ceiling is where its walls end. The chimneys stand
        // FlueH over their athanors' tops, and what hung from the ceiling hangs in an iron gantry (its top) or stands on struts.
        public const float FlueH = 9f, Gantry = 15f, GantryX = 8.9f;
        public static readonly float[] GantryZ = { 8.2f, 20.5f, 32.6f };
        public static readonly Vector2 HallC = new Vector2(0f, 40f);
        public const float HallR = 40f, HallWall = 1f, DoorHalf = 6.5f, DoorH = 6f;
        public const float EntryX0 = -6f, EntryX1 = 6f, EntryZ1 = 7f;
        // The stem walk rises to 4.4 m at the front plate's outer edge (z 30, radius 16 at 270 degrees; grey box: the layout
        // script's slope ran to z 32.5 under the plate and left a 0.43 m lip there) and is flat over the plate to 32.5.
        public const float StemX0 = -3f, StemX1 = 3f, StemZ0 = 7f, StemTop = 30f, StemZ1 = 32.5f, StemThick = .8f;
        public static readonly Vector2 StillC = new Vector2(0f, 46f);
        public const float CauldronR = 10f, NeckR = 4f, HeadR = 5f, NeckTop = 24f, HeadTop = 30f;
        public const float PlateR0 = 11f, PlateR1 = 16f, PlateFrom = 235f, PlateTo = 290f;   // the cauldron's front plate (4.4 m)
        public const float RingR0 = 8.5f, RingR1 = 13.5f, RingFrom = 63f, RingTo = 95f;      // the neck ring (8.8 m)
        public const float DeckR0 = 4f, DeckR1 = 8f, DeckLo = 112f, DeckHi = 262f;            // the top deck (17.6 m), walked 262 -> 112
        public const float SteamFrom = 155f;                                                // the lid's vents: 155 .. 262 (none where it goes over into the landing)
        // The vents shut (a brass shutter on the neck) round checkpoint 9 (212 degrees): whoever comes back there stands out of
        // the steam ring (12-20, the user: "이 구간 리스폰이 도면 장애물이 바로 있어서 죽어버려").
        public const float QuietFrom = 202f, QuietTo = 222f;
        public static readonly Vector2 WestT = new Vector2(-29f, 50f), EastT = new Vector2(29f, 42f);
        public const float TowerR = 7.5f, TowerWalk = 6f, FlueR = 2.2f;
        // ⑦ in one line (grey box v0.4, 12-28; the user: "플레이어가 냉각 통으로 가야 할 지 출구 쪽으로 가는 건지 명확하지 않아"): the tank stood
        // 23 m off to the right of the circles and the exit was nearer and straight ahead. Now whoever comes off the top deck
        // looks along one line over all of it: the circles, the tank's lid, the exit's door. That line (ForkYaw, 16 degrees
        // east of north) runs through the tank's middle to the flask's gold ring; the forked landing is a piece of a ring round
        // the tank (ForkR0 .. ForkR1, ForkHalf degrees either side of the line), with a neck back to the deck (to ForkR2, ForkNeck).
        // The gaps: 6.2 m from the landing to the lid, 6.3 m from the lid to the flask's landing (a running dive goes 5).
        // (Constants, not readonly fields: the other files' fields are worked out from them, in whichever order the files come.)
        public const float TankX = -3.5f, TankZ = 66f, ForkAxisX = .28f, ForkAxisZ = .96f;   // the line: (0, 78) - the tank's middle, 12.5 m
        public static readonly Vector2 TankC = new Vector2(TankX, TankZ);
        public const float TankR = 4.1f, ForkYaw = 16.26f, ForkBack = 253.74f;               // the line's yaw; the landing's bearing from the tank
        public const float ForkR0 = 10.3f, ForkR1 = 14.3f, ForkR2 = 17.2f, ForkHalf = 36f, ForkNeck = 14f, ForkRow = 12.35f;
        public const float TankIn = -2.3f;                                                  // the lid's gold ring, along the line from its middle
        public const float FlaskX0 = -6f, FlaskX1 = 6f, FlaskZ0 = 76.4f, FlaskIn = 78f, ExitZ = 80f;   // the receiving flask's landing (17.6 m), its gold ring
        public const float PipeLow = 21f;                                                   // the beak pipe overhead: 21 m and up

        // ② the west pipe bridge (4.4 m): from the plate to the west athanor's top, six sliding joints
        public static readonly Vector3 BridgeA = new Vector3(-5.21f, L1, 33.55f), BridgeB = new Vector3(-31.32f, L1, 44.46f);
        // Grey box: the joints every 3.8 m from 4 m (the layout script's 4 .. 24 m put the sixth half over the athanor's top,
        // which then floored its gap) - all six over the air between the plate (to 3.0 m) and the athanor (from 23.9 m).
        public const float BridgeW = 2.6f, BridgeThick = .6f, JointGap = 1.4f;
        public static readonly float[] JointsAt = { 4f, 7.8f, 11.6f, 15.4f, 19.2f, 23f };

        // ① the stem's iron posts and their shield plates (on the walk's east half), the two bellows east of it
        public static readonly float[] PostsZ = { 8.5f, 12.5f, 16.5f, 20.5f, 24.5f, 28.5f, 32.5f };
        public const float PostX = 2.6f, ShieldX0 = 2.05f, ShieldX1 = 2.2f, ShieldHalf = .7f, ShieldH = 2.2f, LeeX0 = .4f;
        public static readonly float[] BellowsZ = { 14.5f, 26.5f };
        public static readonly Vector2[] Zones = { new Vector2(8.5f, 20.5f), new Vector2(20.5f, 32.5f) };   // z0, z1 each bellows blows over
        public const float BellowsX0 = 5.2f, BellowsX1 = 9f;

        // ③ ⑤ the piers and their steam jumps (two side by side, 1.8 m either side of the pier's end)
        public static readonly Vector3 WestPierA = new Vector3(-29.21f, L1, 56f), WestPierB = new Vector3(-19.87f, L1, 56.32f);
        public static readonly Vector3 EastPierA = new Vector3(28.16f, L3, 36.06f), EastPierB = new Vector3(18.5f, L3, 37.4f);
        public const float CircleSide = 1.8f, CircleD = 3.4f, Row2D = 2.2f;
        // ③ ⑤ the valve board's bottom over the pier head (on its gantry over the arrival).
        public const float BoardUp = 3.4f;

        // ④ the east pipe bridge (8.8 m, flat) from the neck ring to the worm on the east athanor's north-west (109 degrees)
        public static readonly Vector3 EastA = new Vector3(3.34f, L2, 56.48f), WormFoot = new Vector3(26.54f, L2, 49.09f);
        public static readonly Vector2 EastDir = new Vector2(.9528f, -.3037f);
        public const float WormDeg = 109.13f, WormW = 2.4f, WormDepth = .5f, WormLanding = 2.8f;
        // Grey box: the east athanor's top is one floor, so anticlockwise from the worm (153 degrees, no pots) would reach the
        // pier sooner than the way round past the pots (207 degrees). A brick fire wall, which cannot be held, runs from the
        // flue out past the rim just beyond the worm's top and shuts that side. 2.4 m: at rail height (1.2 m) a jump and a
        // dive went over it (12-29, the user: "점프 다이빙으로 넘어가 지니깐 높게"; the play check's P36 tries it with the real pawn).
        public const float FireWallDeg = 126f, FireWallH = 2.4f, FireWallThick = .5f, FireWallOut = 1.2f;

        // ⑤ the pot stills round the east athanor's flue (degrees about the athanor, 3.6 m out)
        public static readonly float[] PotsDeg = { 40f, -25f, -75f };
        public const float PotR = 3.6f, PotD = 2.6f, PotH = 1.8f;

        // Grey-box pictures (no collider unless said).
        static Material Copper => Arena.Lit("M_AlchemyCopper", Arena.Hex("#B8733F"), 0f, .35f);
        static Material Leather => Arena.Lit("M_AlchemyLeather", Arena.Hex("#6E4A2E"), 0f, .85f);
        static Material Soot => Arena.Lit("M_AlchemySoot", Arena.Hex("#2A2624"), 0f, .95f);
        static Material Steam => Arena.Lit("M_AlchemySteam", Arena.Hex("#F2F4F5"), 0f, .9f);
        static Material Smoke => Arena.Lit("M_AlchemySmoke", Arena.Hex("#9A9A9A"), 0f, .95f);
        static Material Foam => Arena.Lit("M_AlchemyFoam", Arena.Hex("#EFE6CF"), 0f, .9f);
        static Material Cask => Arena.Lit("M_AlchemyCask", Arena.Hex("#7A5432"), 0f, .85f);
        static Material Store => Arena.Lit("M_AlchemyStore", Arena.Hex("#3B3530"), 0f, .95f);
        static Material Dial => Look.Dial;
        static Material Carpet => Arena.Lit("M_AlchemyCarpet", Arena.Hex("#9E2B2B"), 0f, .9f);
        static Material Arrow => Arena.Lit("M_AlchemyArrow", Arena.Hex("#FFD45A"), .7f, .5f);
        static Material Brass => YardKit.Gold;
        static Material Iron => YardKit.Iron;
        static Material ScorchedRim => Arena.Lit("M_AlchemyScorched", Arena.Hex("#1E1B1A"), 0f, .95f);
        static Material GoldRim => Arena.Lit("M_AlchemyGoldDrop", Arena.Hex("#FFC93C"), .9f, .3f);
        // (v0.4: a gold rim means "this one carries" everywhere in the lab, so a circle nobody knows yet has a grey one; the
        // brass one it had looked the same as the gold)
        static Material PlainRim => Arena.Lit("M_AlchemyPlainRim", Arena.Hex("#7F878F"), .3f, .6f);

        // v0.4 (12-28): see-through - the column over a circle (a white wall of them hid the tank and the exit behind it) and the
        // light that stands on every ring a throw comes down on.
        static Material plume, beacon;
        static Material Plume
        {
            get
            {
                if (plume != null) return plume;
                plume = ChessFight.Game.LitMaterials.NewLit(new Color(.96f, .97f, .97f, .4f), .1f);
                plume.name = "M_AlchemyPlume";
                ChessFight.Game.LitMaterials.MakeTransparent(plume);
                return plume;
            }
        }
        static Material Beacon
        {
            get
            {
                if (beacon != null) return beacon;
                beacon = ChessFight.Game.LitMaterials.NewUnlit(new Color(1f, .8f, .28f, .26f));
                beacon.name = "M_AlchemyBeacon";
                ChessFight.Game.LitMaterials.MakeTransparent(beacon);
                return beacon;
            }
        }

        public static void Build(RoyalAlchemyLabSection lab)
        {
            var root = lab.transform;
            var old = root.Find(RoyalAlchemyLabSection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(RoyalAlchemyLabSection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var frame = new GameObject(FrameName).transform;
            frame.SetParent(content.transform, false);
            var b = new CourseBuilder(Look.Kit, frame);

            Hall(b);
            EntryAndStem(b);
            TheStill(b);
            Athanors(b);
            Bridges(b);
            Landings(b);
            Bellows(b);
            Joints(b);
            BeatCircles(b);
            Worm(b);
            Pots(b);
            Lid(b);
            Forks(b);
            TheWay(b);
            Course(b);

            lab.GetComponent<PawnRushSection>().Describe(RoyalAlchemyLabSection.Id, RoyalAlchemyLabSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, RoyalAlchemyLabSection.Entry, RoyalAlchemyLabSection.Exit, 0f, Beats());
            if (Application.isPlaying) content.AddComponent<RoyalAlchemyLabDressing>();   // 12-29: the Blender models over the grey
            content.SetActive(true);   // the devices wake here with their pose on the clock
        }

        // ------------------------------------------------------------------ helpers

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // A point `r` m from `c` at `deg` degrees anticlockwise from east (x) towards north (z), at height `y`.
        public static Vector3 Polar(Vector2 c, float r, float deg, float y)
        {
            float a = deg * Mathf.Deg2Rad;
            return new Vector3(c.x + r * Mathf.Cos(a), y, c.y + r * Mathf.Sin(a));
        }

        // ⑦ A point `side` m right of the fork's line and `forward` m on along it from the tank's middle, at height `y`; and back.
        public static Vector3 OnAxis(float side, float forward, float y) =>
            new Vector3(TankX + ForkAxisZ * side + ForkAxisX * forward, y, TankZ - ForkAxisX * side + ForkAxisZ * forward);

        public static Vector2 AxisOf(Vector3 p)
        {
            float x = p.x - TankX, z = p.z - TankZ;
            return new Vector2(ForkAxisZ * x - ForkAxisX * z, ForkAxisX * x + ForkAxisZ * z);
        }

        // ⑦ On the forked landing (level; `slack` m more all round): the ring's piece before the tank, or the neck back to the deck.
        public static bool OnForkLanding(Vector3 p, float slack)
        {
            Vector2 a = AxisOf(p);
            float r = a.magnitude, off = Mathf.Abs(Mathf.Atan2(a.x, -a.y)) * Mathf.Rad2Deg, more = slack / Mathf.Max(1f, r) * Mathf.Rad2Deg;
            return r > ForkR0 - slack && (r < ForkR1 + slack && off < ForkHalf + more || r < ForkR2 + slack && off < ForkNeck + more);
        }

        // The height of the stem pipe's walk at `z`.
        public static float StemY(float z) => z <= StemZ0 ? L0 : z >= StemTop ? L1 : Mathf.Lerp(L0, L1, (z - StemZ0) / (StemTop - StemZ0));

        // A turn whose local z points out from a centre at `deg` degrees (local x along the circle, clockwise).
        static Quaternion Out(float deg) => Quaternion.Euler(0f, 90f - deg, 0f);

        // A floor walked on whose edges cannot be held: grey (or `material`), `thick` deep under `top`.
        // The beak pipe's three pieces (a picture: the pressure fork's throws pass under it, the validation measures how near).
        public static (Vector3 from, Vector3 to, float diameter)[] BeakPipe => new[]
        {
            (V(StillC.x - .7f, 27f, StillC.y + 3.9f), V(TankC.x, PipeLow + 3.4f, TankC.y), 2f),
            (V(TankC.x, PipeLow + 3.4f, TankC.y), V(FlaskLanding.x, PipeLow + 1.6f, FlaskLanding.z), 1.6f),
            (V(FlaskLanding.x, PipeLow + 1.6f, FlaskLanding.z), V(FlaskLanding.x, PipeLow + .5f, FlaskLanding.z), 1.2f),
        };

        static GameObject Deck(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top, float thick, Material material = null)
        {
            var go = YardKit.Span(b.parent, name, V(x0, top - thick, z0), V(x1, top, z1), material != null ? material : Look.Floor, YardKit.Solid.NoClimb);
            go.AddComponent<CourseFloor>();
            return go;
        }

        // A straight floor whose top centre line runs from `a` to `b2`, `width` across.
        static GameObject Band(Transform parent, string name, Vector3 a, Vector3 b2, float width, float thick, Material material = null)
        {
            var go = YardKit.Slab(parent, name, a, b2, width, thick, material != null ? material : Look.Floor, YardKit.Solid.NoClimb);
            go.AddComponent<CourseFloor>();
            return go;
        }

        // A ring-sector floor round `c` (radii r0 .. r1, from a0 to a1 degrees), as boxes of at most 6 degrees each.
        static void Sector(Transform parent, string name, Vector2 c, float r0, float r1, float a0, float a1, float top, float thick,
                           Material material, YardKit.Solid solid = YardKit.Solid.NoClimb, bool floor = true)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 6f));
            float rm = (r0 + r1) * .5f;
            for (int i = 0; i < n; i++)
            {
                float d0 = a0 + (a1 - a0) * i / n, d1 = a0 + (a1 - a0) * (i + 1) / n, dm = (d0 + d1) * .5f;
                float chord = 2f * r1 * Mathf.Sin(Mathf.Abs(d1 - d0) * .5f * Mathf.Deg2Rad) + .06f;
                var go = YardKit.Box(parent, name, Polar(c, rm, dm, top - thick * .5f), V(chord, thick, r1 - r0), material, solid, Out(dm));
                if (floor) go.AddComponent<CourseFloor>();
            }
        }

        // A cylinder from `from` to `to` (a pipe, a rod), a picture.
        static GameObject Pipe(Transform parent, string name, Vector3 from, Vector3 to, float diameter, Material material)
        {
            var d = to - from;
            return YardKit.Cylinder(parent, name, (from + to) * .5f, d, diameter, d.magnitude, material, YardKit.Solid.None);
        }

        static GameObject Picture(Transform parent, string name, Vector3 centre, Vector3 size, Material material, Quaternion? turn = null) =>
            YardKit.Box(parent, name, centre, size, material, YardKit.Solid.None, turn);

        // ------------------------------------------------------------------ the hall and the store (-9 m)

        static void Hall(CourseBuilder b)
        {
            var at = b.Group("AL hall");
            const int n = 60;
            float step = 360f / n, rm = HallR + HallWall * .5f;
            float chord = 2f * (HallR + HallWall) * Mathf.Sin(step * .5f * Mathf.Deg2Rad) + .05f;
            for (int i = 0; i < n; i++)
            {
                float d = step * (i + .5f);
                var turn = Out(d);
                void Part(float y0, float y1)
                {
                    if (y1 > y0) YardKit.Box(at, "AL hall wall", Polar(HallC, rm, d, (y0 + y1) * .5f), V(chord, y1 - y0, HallWall), Look.NoClimb, YardKit.Solid.NoClimb, turn);
                }
                float x = Mathf.Abs(HallR * Mathf.Cos(d * Mathf.Deg2Rad));
                bool door = x < DoorHalf + chord * .5f, south = Mathf.Sin(d * Mathf.Deg2Rad) < 0f;
                if (door && south) { Part(Cellar, L0 - 1f); Part(L0 + DoorH, Ceiling); }
                else if (door) { Part(Cellar, L4 - 1f); Part(L4 + DoorH, Ceiling); }
                else Part(Cellar, Ceiling);
            }
            // The store's floor and its casks (where a fall ends: the kill volume over it sends the pawn back).
            YardKit.Span(at, "AL store floor", V(-HallR - 1f, Cellar - 1f, HallC.y - HallR - 1f), V(HallR + 1f, Cellar, HallC.y + HallR + 1f), Store, YardKit.Solid.Solid);
            var casks = new[] { V(-22f, 0f, 20f), V(-30f, 0f, 30f), V(22f, 0f, 22f), V(31f, 0f, 58f), V(-14f, 0f, 70f), V(-34f, 0f, 62f), V(10f, 0f, 24f), V(-10f, 0f, 24f) };
            for (int i = 0; i < casks.Length; i++)
            {
                var c = casks[i];
                for (int k = 0; k < 3; k++)
                    Pipe(at, "AL cask", V(c.x - 1.6f, Cellar + 1.1f, c.z + k * 2.3f), V(c.x + 1.6f, Cellar + 1.1f, c.z + k * 2.3f), 2.2f, Cask);
                Pipe(at, "AL cask", V(c.x - 1.6f, Cellar + 3f, c.z + 1.15f), V(c.x + 1.6f, Cellar + 3f, c.z + 1.15f), 2.2f, Cask);
            }
        }

        // ------------------------------------------------------------------ ① the entry plate and the stem pipe (0 -> 4.4 m)

        static void EntryAndStem(CourseBuilder b)
        {
            Deck(b, "AL entry plate", EntryX0, EntryX1, 0f, EntryZ1, L0, 1f);
            var at = b.Group("AL stem pipe");
            Band(at, "AL stem pipe walk", V(0f, L0, StemZ0), V(0f, L1, StemTop), StemX1 - StemX0, StemThick);
            Band(at, "AL stem pipe walk", V(0f, L1, StemTop - .1f), V(0f, L1, StemZ1), StemX1 - StemX0, StemThick);
            // The copper pipe under the walk (a picture).
            var along = V(0f, L1 - L0, StemTop - StemZ0);
            var down = Vector3.Cross(along.normalized, Vector3.right).normalized;   // under the walk, square to it
            if (down.y > 0f) down = -down;
            Pipe(at, "AL stem copper pipe", V(0f, L0, StemZ0) + down * 3.2f, V(0f, L1, StemTop) + down * 3.2f, 5f, Copper);
            // The iron gantry's posts along the walk, each with its shield plate on the walk's east half, and its columns from the store's
            // floor beyond the bellows.
            foreach (float z in GantryZ)
            {
                YardKit.Cylinder(at, "AL gantry column", V(GantryX, (Cellar + Gantry) * .5f, z), Vector3.up, .56f, Gantry - Cellar, Iron, YardKit.Solid.NoClimb);
                Pipe(at, "AL gantry beam", V(PostX, Gantry - .4f, z), V(GantryX, Gantry - .4f, z), .5f, Iron);
            }
            foreach (float x in new[] { PostX, GantryX }) Pipe(at, "AL gantry beam", V(x, Gantry - .4f, StemZ0 + .4f), V(x, Gantry - .4f, StemZ1 + 1.2f), .5f, Iron);
            foreach (float z in PostsZ)
            {
                float y = StemY(z);
                YardKit.Cylinder(at, "AL stem post", V(PostX, (y + Gantry) * .5f, z), Vector3.up, .4f, Gantry - y, Iron, YardKit.Solid.NoClimb);
                YardKit.Span(at, "AL wind shield", V(ShieldX0, y - .3f, z - ShieldHalf), V(ShieldX1, y + ShieldH, z + ShieldHalf), Look.NoClimb, YardKit.Solid.NoClimb);
            }
        }

        // ------------------------------------------------------------------ the still: cauldron, front plate, neck, neck ring, helmet

        // R1200: the dome's collider, a ball 1 m across in 160 faces. Unity's own sphere has 768: over PhysX's 256 for a convex
        // mesh, so it kept only a part of the dome and said so in every PC's log ("Couldn't create a Convex Mesh ... Sphere").
        static Mesh domeHull;

        static Mesh DomeHull()
        {
            if (domeHull != null) return domeHull;
            const int sides = 20, rings = 8;
            var points = new List<Vector3> { V(0f, .5f, 0f) };
            for (int r = 1; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    float down = Mathf.PI * r / rings, round = 2f * Mathf.PI * s / sides, across = .5f * Mathf.Sin(down);
                    points.Add(V(across * Mathf.Cos(round), .5f * Mathf.Cos(down), across * Mathf.Sin(round)));
                }
            int foot = points.Count;
            points.Add(V(0f, -.5f, 0f));
            var faces = new List<int>();
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides, last = 1 + (rings - 2) * sides;
                faces.AddRange(new[] { 0, 1 + next, 1 + s });
                faces.AddRange(new[] { foot, last + s, last + next });
                for (int r = 0; r < rings - 2; r++)
                {
                    int up = 1 + r * sides, low = up + sides;
                    faces.AddRange(new[] { up + s, up + next, low + s });
                    faces.AddRange(new[] { up + next, low + next, low + s });
                }
            }
            domeHull = new Mesh { name = "AL dome hull", vertices = points.ToArray(), triangles = faces.ToArray() };
            domeHull.RecalculateBounds();
            return domeHull;
        }

        static void TheStill(CourseBuilder b)
        {
            var at = b.Group("AL still");
            // The cauldron (from the store to 1.6 m) and its domed top (to the neck): not walked - the kill volumes over the
            // dome send whoever drops on it back (Course).
            YardKit.Cylinder(at, "AL still cauldron", V(StillC.x, (Cellar + 1.6f) * .5f, StillC.y), Vector3.up, 2f * CauldronR, 1.6f - Cellar, Look.NoClimb, YardKit.Solid.NoClimb);
            var dome = YardKit.Ball(at, "AL still cauldron dome", V(StillC.x, 1.6f, StillC.y), 1f, Look.NoClimb, YardKit.Solid.None);
            dome.transform.localScale = V(2f * CauldronR, 6f, 2f * CauldronR);
            var round = dome.AddComponent<MeshCollider>();
            round.sharedMesh = DomeHull();
            round.convex = true;
            dome.AddComponent<NoClimbSurface>();
            // The front plate (4.4 m): the stem lands on it at 270 degrees, the west bridge leaves it at 247.
            Sector(at, "AL cauldron plate", StillC, PlateR0, PlateR1, PlateFrom, PlateTo, L1, .8f, Look.Floor);
            // The neck (smooth, not held) and the helmet with its lid (a picture that rattles: HelmetLid).
            YardKit.Cylinder(at, "AL still neck", V(StillC.x, (L1 + NeckTop) * .5f, StillC.y), Vector3.up, 2f * NeckR, NeckTop - L1, Look.NoClimb, YardKit.Solid.NoClimb);
            YardKit.Cylinder(at, "AL still head", V(StillC.x, (NeckTop + HeadTop) * .5f, StillC.y), Vector3.up, 2f * HeadR, HeadTop - NeckTop, Copper, YardKit.Solid.NoClimb);
            // The neck ring (8.8 m), hung from the neck on rods.
            Sector(at, "AL neck ring", StillC, RingR0, RingR1, RingFrom, RingTo, L2, .6f, Look.Floor);
            foreach (float d in new[] { 66f, 79f, 92f })
                Pipe(at, "AL neck ring rod", Polar(StillC, RingR1 - .3f, d, L2), Polar(StillC, NeckR, d, L2 + 6f), .15f, Iron);
            // The top deck (17.6 m): half a ring round the neck, south -> west -> north-west.
            Sector(at, "AL top deck", StillC, DeckR0, DeckR1, DeckLo, DeckHi, L4, .6f, Look.Floor);
            // The steam vents on the neck over the deck (from SteamFrom to 262 degrees; none by the landing), and the brass shutter
            // over them round checkpoint 9.
            for (float d = SteamFrom + 6f; d < DeckHi; d += 12f)
                if (d < QuietFrom - 2f || d > QuietTo + 2f)
                    Picture(at, "AL steam vent", Polar(StillC, NeckR + .05f, d, L4 + 1.25f), V(.5f, .35f, .2f), Soot, Out(d));
            float shut = (QuietFrom + QuietTo) * .5f;
            Picture(at, "AL vent shutter", Polar(StillC, NeckR + .08f, shut, L4 + 1.25f), V(2f * NeckR * Mathf.Sin((QuietTo - QuietFrom) * .5f * Mathf.Deg2Rad), .7f, .16f), Brass, Out(shut));
            // The beak pipe overhead: helmet -> over the cooling tank -> down to the receiving flask's neck (21 m and up).
            foreach (var (from, to, diameter) in BeakPipe) Pipe(at, "AL beak pipe", from, to, diameter, Copper);
        }

        // ------------------------------------------------------------------ the athanors (west top 4.4 m, east top 13.2 m)

        static void Athanors(CourseBuilder b)
        {
            void Athanor(string name, Vector2 c, float top)
            {
                var at = b.Group("AL " + name);
                var body = YardKit.Cylinder(at, "AL " + name, V(c.x, (Cellar + top) * .5f, c.y), Vector3.up, 2f * TowerR, top - Cellar, Look.NoClimb, YardKit.Solid.NoClimb);
                body.AddComponent<CourseFloor>();
                YardKit.Cylinder(at, "AL " + name + " flue", V(c.x, top + FlueH * .5f, c.y), Vector3.up, 2f * FlueR, FlueH, Soot, YardKit.Solid.NoClimb);
                // The sand bed round the flue and the fire door low on the athanor (pictures; the fire itself is code, later).
                YardKit.Cylinder(at, "AL " + name + " sand bed", V(c.x, top + .03f, c.y), Vector3.up, 2f * (FlueR + 2.6f), .06f, Foam, YardKit.Solid.None);
            }
            Athanor("west athanor", WestT, L1);
            Athanor("east athanor", EastT, L3);
            float r0 = FlueR - .1f, r1 = TowerR + FireWallOut;
            YardKit.Box(b.Group("AL east athanor"), "AL east athanor fire wall", Polar(EastT, (r0 + r1) * .5f, FireWallDeg, L3 + FireWallH * .5f),
                        V(FireWallThick, FireWallH, r1 - r0), Look.NoClimb, YardKit.Solid.NoClimb, Out(FireWallDeg));
        }

        // ------------------------------------------------------------------ the pipe bridges and the piers

        static void Bridges(CourseBuilder b)
        {
            // ② The west bridge: walked segments between the six joints (Joints adds those).
            var west = b.Group("AL west bridge");
            var dir = (BridgeB - BridgeA).normalized;
            float length = (BridgeB - BridgeA).magnitude, s0 = 0f;
            foreach (float s in JointsAt)
            {
                Band(west, "AL west bridge", BridgeA + dir * s0, BridgeA + dir * (s - JointGap * .5f), BridgeW, BridgeThick);
                s0 = s + JointGap * .5f;
            }
            Band(west, "AL west bridge", BridgeA + dir * s0, BridgeB, BridgeW, BridgeThick);
            Pipe(west, "AL west bridge copper pipe", BridgeA + Vector3.down * 1.6f, BridgeB + Vector3.down * 1.6f, 2f, Copper);

            // ③ The west pier off the athanor's top and its head with the two steam jumps.
            var wp = b.Group("AL west pier");
            Band(wp, "AL west pier", WestPierA, WestPierB, BridgeW, .6f);
            Deck(b, "AL west pier head", WestPierB.x - 1.95f, WestPierB.x + 1.95f, WestPierB.z - CircleSide - 1.95f, WestPierB.z + CircleSide + 1.85f, L1, .6f).transform.SetParent(wp, true);

            // ④ The east bridge (flat, 8.8 m) from the neck ring to the worm, and the landing at the worm's foot.
            var east = b.Group("AL east bridge");
            Band(east, "AL east bridge", EastA, WormFoot, BridgeW, .6f);
            Pipe(east, "AL east bridge copper pipe", EastA + Vector3.down * 1.6f, WormFoot + Vector3.down * 1.6f, 2f, Copper);
            var landing = YardKit.Box(east, "AL worm landing", Polar(EastT, TowerR + WormLanding * .5f, WormDeg, L2 - .3f), V(WormLanding, .6f, WormLanding),
                                      Look.Floor, YardKit.Solid.NoClimb, Out(WormDeg));
            landing.AddComponent<CourseFloor>();

            // ⑤ The east pier off the athanor's top and its head.
            var ep = b.Group("AL east pier");
            Band(ep, "AL east pier", EastPierA, EastPierB, BridgeW, .6f);
            Deck(b, "AL east pier head", EastPierB.x - 1.9f, EastPierB.x + 1.9f, EastPierB.z - CircleSide - 2f, EastPierB.z + CircleSide + 2f, L3, .6f).transform.SetParent(ep, true);
        }

        // ------------------------------------------------------------------ the forked-pipe landing, the cooling tank, the flask

        static void Landings(CourseBuilder b)
        {
            var at = b.Group("AL landings");
            // The forked-pipe landing (17.6 m): a piece of a ring before the tank and its neck back to the top deck, on three
            // struts off the tank's side (pictures), under every throw's end and out of the view along the fork's line.
            Sector(at, "AL forked-pipe landing", TankC, ForkR0, ForkR1, ForkBack - ForkHalf, ForkBack + ForkHalf, L4, .6f, Look.Floor);
            Sector(at, "AL forked-pipe landing neck", TankC, ForkR1 - .1f, ForkR2, ForkBack - ForkNeck, ForkBack + ForkNeck, L4, .6f, Look.Floor);
            foreach (float s in new[] { -24f, 0f, 24f })
                Pipe(at, "AL landing strut", Polar(TankC, TankR, ForkBack + s, L4 - 4.6f), Polar(TankC, ForkR0 + 1.1f, ForkBack + s, L4 - .78f), .32f, Iron);
            // The cooling tank: an iron-hooped wooden tub standing on the store's floor, its lid at 17.6 m.
            var tank = YardKit.Cylinder(at, "AL cooling tank", V(TankC.x, (Cellar + L4) * .5f, TankC.y), Vector3.up, 2f * TankR, L4 - Cellar, Look.NoClimb, YardKit.Solid.NoClimb);
            tank.AddComponent<CourseFloor>();
            YardKit.Cylinder(at, "AL cooling tank lid", V(TankC.x, L4 + .02f, TankC.y), Vector3.up, 2f * TankR - .1f, .04f, Look.Floor, YardKit.Solid.None);
            for (float y = Cellar + 3f; y < L4; y += 5f)
                YardKit.Cylinder(at, "AL cooling tank hoop", V(TankC.x, y, TankC.y), Vector3.up, 2f * TankR + .15f, .3f, Iron, YardKit.Solid.None);
            // The receiving flask: its landing (the exit is its north edge) over the gold flask's mouth.
            Deck(b, "AL receiving flask landing", FlaskX0, FlaskX1, FlaskZ0, ExitZ, L4, 1f).transform.SetParent(at, true);
            ReceivingFlask(b, at);   // RoyalAlchemyLabFlask.cs: open since 12-29, one can fall into it
            Picture(at, "AL receiving flask rim", V(0f, L4 + .03f, FlaskZ0 + .15f), V(FlaskX1 - FlaskX0, .06f, .3f), Brass);
        }
    }
}
