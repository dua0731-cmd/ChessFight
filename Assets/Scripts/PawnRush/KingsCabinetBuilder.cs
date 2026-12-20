using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.KingsCabinetTimes;

namespace ChessFight.PawnRush
{
    // The King's cabinet (국왕 집무실, R1111 design v0.1; R1126: structure B "the fan-shaped sorting hall and the half-moon
    // gallery", mirrored east-west so that the document well, the King's room and the exit stay where they were built; grey
    // box), late obstacle section 3-5: the King's office on the day of petitions. One big S under one roof, every part of
    // it open to the next (the user, 12-18: "길을 헤매게 되는건 근본적으로 맵의 구조가 너무 복잡하고 불친절"):
    //   - the petition yard with its belt queue (open sky, floor 0) and the barred counter wall, as built;
    //   - behind the hatches the reception (floor 0), and east of it the fan-shaped sorting hall: a ring round the sorting
    //     drum, climbed in three steps of 1.47 m on the flip boards while it turns north and then west;
    //   - the registry and scriptorium floor (4.4 m) straight west under the ink cart's rail, to the ink wall (the map's
    //     only climb by hand, 4.4 m);
    //   - from the wall's top the half-moon gallery (8.8 m) round the west of the dark council chamber, turning north and
    //     then east, and the ministers' gallery east to the notice-scroll reels;
    //   - a scroll winds up onto the partition's top (13.2 m) by the document well: the ledge, the sill (17.6) and the
    //     King's room (22 m) on the well's north side, the exit in its north wall, as built.
    // Heights from the yard's floor, which is the section's frame (the entry's threshold is the origin); x east, z north
    // (the way in). The numbers below are the ones that count (the devices' in KingsCabinetTimes); the layout script
    // (kings_cabinet_layout.py) is the R1111 structure's and is stale. Colours are meanings (RoyalClockTowerLook): orange
    // held, slate not held, purple moving, green rest, red a signal, grey floor. No pieces anywhere (the user, 12-16): the
    // machines are seen.
    public static partial class KingsCabinetBuilder
    {
        public const string FrameName = "Cabinet (the yard's floor at section y 0)";

        // ------------------------------------------------------------------ the place
        // The heights, the outer walls, the yard, the counter, the partition by the well, the well, the ledge, the sill, the
        // King's room and the exit are as R1111 built them. The numbers of the rooms structure B replaced (the hall's rows
        // and sacks, the loft, the scriptorium, the door, the old gallery and bench) are kept for the editor's checks and
        // the bots that read them (KingsCabinetValidation, SmartBot.Cabinet / .Baskets): nothing is built from them now,
        // except that the reels are built with the old gallery's and bench's numbers in a frame of their own (ReelFrameAt).
        public const float YardY = 0f, LoftY = 4.4f, UpperY = 8.8f, BenchY = 13.2f, SillY = 17.6f, KingY = 22f, Ceiling = 26f, Top = 30f;
        public const float RoomX0 = -40f, RoomX1 = 40f, RoomZ1 = 112f, Wall = .5f;
        public const float YardX0 = -24f, YardX1 = 24f, YardZ1 = 30f, EntryHalf = 6f, RailH = 1.4f, YardWallH = 4f;
        public const float CounterZ0 = 30f, CounterZ1 = 30.4f, CounterH = 9f, WingZ1 = 36f, WingH = 12f;
        public const float HallX0 = -24f, HallX1 = 24f, HallZ1 = 60f;
        public static readonly float[] RowZ0 = { 37f, 46f };
        public const float RowD = 2f, TableH = 1.1f, RackTop = 3f, RackD = .8f, SackH = 2.2f;
        public static readonly Vector4[] Sacks = { new Vector4(-24f, -21f, 39f, 46f), new Vector4(12f, 24f, 39f, 46f), new Vector4(-24f, -21f, 48f, 60f) };
        public const float LoftX0 = 24f, LoftX1 = 40f, LoftZ0 = 36f, LoftZ1 = 60f, RegistryZ1 = 50f;
        public const float ScriptX0 = 4f, ScriptX1 = 40f, ScriptZ0 = 60f, ScriptZ1 = 88f;
        public const float DeskX1 = 33f, DeskZ1 = 74f, DeskH = 2.5f, PressX0 = 16f, PressZ0 = 78f;
        public const float LoftWallX0 = 4f, LoftWallX1 = 16f, LoftWallZ = 82f;
        public const float PartX0 = 0f, PartX1 = 4f, PartZ0 = 60f, PartZ1 = 104f, PartTallZ1 = 92f, DoorZ0 = 84f, DoorZ1 = 87f, DoorH = 3f;
        public const float CouncilX0 = -28f, CouncilTop = 14f;
        public const float GalleryX0 = -4f, GalleryZ0 = 84f, GalleryRail = .6f;
        public const float BenchX0 = -12f, BenchX1 = 3f, BenchZ0 = 98f, BenchZ1 = 108f, BenchRail = 1.2f;
        public const float WellX0 = 4f, WellX1 = 30f, WellZ0 = 88f, WellZ1 = 104f, WellWall = .4f;
        public const float LedgeX0 = 3f, LedgeX1 = 10f, LedgeZ0 = 92f, LedgeZ1 = 102f;
        public const float SillX0 = 21f, SillX1 = 29f, SillZ0 = 92f, SillZ1 = 99f;
        public const float KingX0 = 6f, KingX1 = 32f, KingZ0 = 104f, KingRail = 1.2f, LandingX0 = 23.5f, LandingX1 = 26.5f;
        public const float ExitX = 12f, ExitHalf = 6f, ExitH = 5f;

        // ------------------------------------------------------------------ structure B (R1126)
        // The fan-shaped sorting hall: a ring round the sorting drum (centre FanX, FanZ; the way's middle radius FanR, its
        // half width WayHalf), from 270 degrees (due south of the drum) round the east to 90 (due north). Step 1 is the box
        // west of the ring's start and the ring's first quarter, step 2 its second quarter.
        public const float Step1 = LoftY / 3f, Step2 = LoftY * 2f / 3f;
        public const float FanX = 21f, FanZ = 52f, FanR = 14f, WayHalf = 4.5f, FanIn = FanR - WayHalf, FanOut = FanR + WayHalf, FanWall = .4f;
        public const float ReceptionX1 = 13.5f, ReceptionZ1 = FanZ - FanIn, ReceptionCounterD = .6f, ReceptionCounterH = 1.4f;
        public const float StepBoxZ0 = FanZ - FanOut, EastWingZ1 = StepBoxZ0 - FanWall + .2f;
        public const float SortDrumH = 3f, SortDrumRail = 1f, SortCounterH = 1.1f, SortCounterD = .8f;
        // The registry and scriptorium floor (4.4 m): from the fan's end straight west to the ink wall.
        public const float ScribeX0 = -20f, ScribeX1 = FanX, ScribeZ0 = FanZ + FanIn, ScribeZ1 = FanZ + FanOut;
        public const float InkWallX = -18.5f, InkTankX = 15f, InkTankZ = 69.4f;
        public const float DeskRowX0 = -8f, DeskRowX1 = 14f, DeskRowZ0 = 68.2f, DeskRowH = 1.2f, ShelvesZ1 = 75f, ScribeRail = 1.2f;
        // The half-moon gallery (8.8 m): a ring round the west of the council chamber (centre MoonX, MoonZ), from 270
        // degrees (the ink wall's top) round the west to 90; then the ministers' gallery east to the partition.
        public const float MoonX = ScribeX0, MoonZ = 81f, MoonR = 15f, MoonIn = MoonR - WayHalf, MoonOut = MoonR + WayHalf;
        public const float NorthLegZ0 = MoonZ + MoonIn, NorthLegZ1 = MoonZ + MoonOut;
        // The reels' own frame (they are built with R1111's numbers in it): its +z is the cabinet's east, its +x the
        // cabinet's south; the bench's face (its z BenchZ0) is the partition's west face, its x 0 the cabinet's z ReelFrameZ.
        public const float ReelFrameZ = 94f;
        public static Vector3 ReelFrameAt => new Vector3(PartX0 - BenchZ0, 0f, ReelFrameZ);
        // Where a point of the reels' frame is in the cabinet's (the bots, the checks).
        public static Vector3 FromReelFrame(Vector3 p) => new Vector3(ReelFrameAt.x + p.z, p.y, ReelFrameAt.z - p.x);

        // Grey-box pictures (no collider unless said).
        static Material Velvet => Arena.Lit("M_CabinetVelvet", Arena.Hex("#8E1F2C"), 0f, .9f);
        static Material Parchment => Arena.Lit("M_CabinetParchment", Arena.Hex("#EFE3C2"), 0f, .9f);
        static Material InkWet => Arena.Lit("M_CabinetInk", Look.InkColor, 0f, .08f);
        static Material Felt => Arena.Lit("M_CabinetFelt", Arena.Hex("#3D6B4F"), 0f, .95f);
        static Material Carpet => Arena.Lit("M_CabinetCarpet", Arena.Hex("#9E2B2B"), 0f, .9f);
        static Material Arrow => Arena.Lit("M_CabinetArrow", Arena.Hex("#FFD45A"), .7f, .5f);
        static Material Grass => Arena.Lit("M_CabinetGrass", Arena.Hex("#5E8A45"), 0f, .95f);
        static Material Dark => Arena.Lit("M_CabinetDark", Arena.Hex("#24232B"), 0f, .9f);
        static Material Sack => Arena.Lit("M_CabinetSack", Arena.Hex("#B89B6A"), 0f, .95f);
        static Material Paper => Arena.Lit("M_CabinetPaper", Arena.Hex("#F6F1E4"), 0f, .85f);
        static Material Wood => YardKit.WoodDark;
        static Material Brass => YardKit.Gold;
        static Material Iron => YardKit.Iron;

        public static void Build(KingsCabinetSection cabinet)
        {
            var root = cabinet.transform;
            var old = root.Find(KingsCabinetSection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(KingsCabinetSection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var frame = new GameObject(FrameName).transform;
            frame.SetParent(content.transform, false);
            var b = new CourseBuilder(Look.Kit, frame);

            Yard(b);
            Counter(b);
            Reception(b);
            Fan(b);
            Scriptorium(b);
            Partition(b);
            Council(b);
            Well(b);
            KingsRoom(b);
            Roof(b);   // the ceiling at 26 m, the front wall, the ranges, the pavilions and the crown tower (Roof.cs)
            Lines(b);
            Hatches(b);
            Boards(b);
            Ink(b);
            Reels(b);
            Baskets(b);
            TheWay(b);
            Course(b);
            KingsCabinetLighting.Build(frame, root);   // the chandeliers and the place's light (R1126: the closed building was dark)

            cabinet.GetComponent<PawnRushSection>().Describe(KingsCabinetSection.Id, KingsCabinetSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, KingsCabinetSection.Entry, KingsCabinetSection.Exit, 0f, Beats());
            content.SetActive(true);   // the movers wake here with their pose on the clock
        }

        // ------------------------------------------------------------------ helpers

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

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

        // A plain ground floor, 1 m thick.
        static GameObject Ground(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top, Material material = null)
        {
            var go = YardKit.Span(b.parent, name, V(x0, top - 1f, z0), V(x1, top, z1), material != null ? material : Look.Floor, YardKit.Solid.Solid);
            go.AddComponent<CourseFloor>();
            return go;
        }

        static GameObject Picture(Transform parent, string name, Vector3 centre, Vector3 size, Material material, Quaternion? turn = null) =>
            YardKit.Box(parent, name, centre, size, material, YardKit.Solid.None, turn);

        static GameObject PictureSpan(Transform parent, string name, Vector3 min, Vector3 max, Material material) =>
            YardKit.Span(parent, name, min, max, material, YardKit.Solid.None);

        // ------------------------------------------------------------------ the petition yard (open sky, floor 0)

        static void Yard(CourseBuilder b)
        {
            Ground(b, "KC petition yard", YardX0, YardX1, 0f, YardZ1, YardY);
            Ground(b, "KC west garden", RoomX0, YardX0, 0f, YardZ1, YardY, Grass);
            Ground(b, "KC east garden", YardX1, RoomX1, 0f, YardZ1, YardY, Grass);
            // Iron railings between the yard and the gardens (not held, over a jump).
            Block(b, "KC west garden railing", YardX0 - .12f, YardX0, 0f, RailH, 0f, YardZ1);
            Block(b, "KC east garden railing", YardX1, YardX1 + .12f, 0f, RailH, 0f, YardZ1);
            Block(b, "KC palace wall (west of the gate)", RoomX0, -EntryHalf, 0f, YardWallH, -Wall, 0f);
            Block(b, "KC palace wall (east of the gate)", EntryHalf, RoomX1, 0f, YardWallH, -Wall, 0f);
            Block(b, "KC west yard wall", RoomX0 - Wall, RoomX0, 0f, YardWallH, -Wall, CounterZ0);
            Block(b, "KC east yard wall", RoomX1, RoomX1 + Wall, 0f, YardWallH, -Wall, CounterZ0);
            var at = b.Group("KC gardens (pictures)");
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 4; k++)
                {
                    float x = side * 32f, z = 4f + 7f * k;
                    Picture(at, "KC hedge", V(x, .8f, z), V(10f, 1.6f, 2.2f), YardKit.Hedge);
                }
            PictureSpan(at, "KC gate arch", V(-EntryHalf, YardWallH, -Wall), V(EntryHalf, YardWallH + 1.2f, 0f), YardKit.WallStone);
        }

        // ------------------------------------------------------------------ the counter wall (9 m) and its wings

        static void Counter(CourseBuilder b)
        {
            float sill = T.HatchSill, top = sill + T.HatchH;
            Block(b, "KC counter wall (under the hatches)", YardX0, YardX1, 0f, sill, CounterZ0, CounterZ1).AddComponent<CourseFloor>();
            Block(b, "KC counter wall (over the hatches)", YardX0, YardX1, top, CounterH, CounterZ0, CounterZ1);
            float x = YardX0;
            for (int i = 0; i < T.Hatches; i++)
            {
                float hx = T.HatchX(i);
                Block(b, "KC counter pier " + i, x, hx - T.HatchW * .5f, sill, top, CounterZ0, CounterZ1);
                x = hx + T.HatchW * .5f;
            }
            Block(b, "KC counter pier " + T.Hatches, x, YardX1, sill, top, CounterZ0, CounterZ1);
            // West of the reception the counter house (shut), up to the scriptorium floor's line; east of it the wing, as
            // far as the sorting hall's round wall.
            Block(b, "KC counter house (shut)", RoomX0, YardX0, 0f, WingH, CounterZ0, ScribeZ0);
            Block(b, "KC east counter wing", YardX1, RoomX1, 0f, WingH, CounterZ0, EastWingZ1);
            var at = b.Group("KC counter (pictures)");
            PictureSpan(at, "KC counter eave", V(YardX0 - 1f, CounterH, CounterZ0 - 1.8f), V(YardX1 + 1f, CounterH + .3f, CounterZ1), YardKit.Roof);
            for (int i = 0; i < T.Hatches; i++)
            {
                // A barred window over each hatch (the clerks' side is dark: no one behind it - the counter is a machine).
                float hx = T.HatchX(i);
                Picture(at, "KC counter window", V(hx, 3.6f, CounterZ0 - .02f), V(2f, 2.4f, .04f), YardKit.Glass);
                for (int k = -2; k <= 2; k++)
                    Picture(at, "KC counter bar", V(hx + k * .38f, 3.6f, CounterZ0 - .06f), V(.06f, 2.4f, .06f), Iron);
            }
        }

        // ------------------------------------------------------------------ the reception (floor 0)

        // Inside the hatches: the reception floor, 12 m deep, with the first flip board on it (KingsCabinetTimes.BoardAt).
        // North of it the reception room is shut by its counter (1.4 m: not jumped, not held) and seen over - its floor ends
        // a run (Course). West, mail sacks fill what the way does not use.
        static void Reception(CourseBuilder b)
        {
            Ground(b, "KC reception and sorting hall floor", HallX0, RoomX1, CounterZ1, ScribeZ0, 0f);
            Block(b, "KC reception counter", HallX0, ReceptionX1, 0f, ReceptionCounterH, ReceptionZ1, ReceptionZ1 + ReceptionCounterD);
            Block(b, "KC mail sacks", HallX0, -10f, 0f, SackH, 35.5f, ReceptionZ1).GetComponent<Renderer>().sharedMaterial = Sack;
            // The sorting counter before step 1 (1.1 m, under the eye): the first board throws over it.
            Block(b, "KC sorting counter 1", ReceptionX1 - SortCounterD, ReceptionX1, 0f, SortCounterH, StepBoxZ0 + .5f, ReceptionZ1 - .5f);
            var at = b.Group("KC reception (pictures)");
            for (float z = StepBoxZ0 + 1.2f; z < ReceptionZ1 - 1f; z += 1.6f)
                Picture(at, "KC sorted letters", V(ReceptionX1 - SortCounterD * .5f, SortCounterH + .06f, z), V(.5f, .12f, 1f), Paper);
            // The shut reception room's desks (pictures: whoever is thrown in there is taken back to a checkpoint).
            for (float z = 47f; z < ScribeZ0 - 3f; z += 5f)
            {
                PictureSpan(at, "KC reception desk", V(HallX0 + 3f, 0f, z), V(8f, 1f, z + 1.4f), Wood);
                for (float x = HallX0 + 5f; x < 7f; x += 4f)
                    Picture(at, "KC reception desk paper", V(x, 1.03f, z + .7f), V(1.4f, .04f, 1f), Paper);
            }
            PictureSpan(at, "KC reception counter top", V(HallX0, ReceptionCounterH, ReceptionZ1 - .1f), V(ReceptionX1, ReceptionCounterH + .06f, ReceptionZ1 + ReceptionCounterD + .1f), Wood);
        }

        // ------------------------------------------------------------------ the fan-shaped sorting hall (0 -> 4.4 m in three steps)

        // A ring round the sorting drum, 9 m wide, from due south of the drum round the east to due north: step 1 (1.47 m)
        // is the box at the ring's start and its first quarter, step 2 (2.93 m) its second quarter, and the scriptorium
        // floor (4.4 m) stands at its end. Each riser is 1.47 m of slate (not jumped, not held): the flip boards are the only
        // way up. The drum (3 m) is seen over from step 2 on; the hall's round wall is its outer side.
        static void Fan(CourseBuilder b)
        {
            Mass(b, "KC sorting step 1 (west end)", ReceptionX1, FanX, 0f, Step1, StepBoxZ0, ReceptionZ1);
            RingFloor(b, "KC sorting step 1", FanX, FanZ, FanIn, FanOut, 270f, 360f, 0f, Step1);
            RingFloor(b, "KC sorting step 2", FanX, FanZ, FanIn, FanOut, 0f, 90f, 0f, Step2);
            // The drum: its collider has 20 flat sides, so its diameter is the one whose flats touch the ring's inner edge.
            float drumD = 2f * FanIn / Mathf.Cos(9f * Mathf.Deg2Rad);
            YardKit.Cylinder(b.parent, "KC sorting drum", V(FanX, SortDrumH * .5f, FanZ), Vector3.up, drumD, SortDrumH, Look.NoClimb, YardKit.Solid.NoClimb);
            ArcWall(b, "KC sorting drum's railing (step 2)", FanX, FanZ, FanIn - .15f, .15f, 0f, 90f, Step2, Step2 + SortDrumRail);
            ArcWall(b, "KC sorting hall's round wall", FanX, FanZ, FanOut, FanWall, 270f, 450f, 0f, WingH);
            // A sorting counter (1.1 m) at the foot of each riser, and one as step 1's railing over the shut reception room.
            Block(b, "KC sorting counter 2", FanX + FanIn, FanX + FanOut, Step1, Step1 + SortCounterH, FanZ - SortCounterD, FanZ);
            Block(b, "KC sorting counter 3", FanX, FanX + SortCounterD, Step2, Step2 + SortCounterH, ScribeZ0, ScribeZ1);
            Block(b, "KC sorting step 1's counter (north edge)", ReceptionX1, FanX, Step1, Step1 + SortCounterH, ReceptionZ1 - .6f, ReceptionZ1);
            // What is left of the building's corners outside the round wall.
            Block(b, "KC registry stacks (shut, south-east)", 34.8f, RoomX1, 0f, WingH, EastWingZ1, 38.2f);
            Block(b, "KC registry stacks (shut, north-east)", 34.8f, RoomX1, 0f, WingH, 65.8f, ScribeZ1 + FanWall + .2f);
            var at = b.Group("KC sorting hall (pictures)");
            for (float x = FanX + FanIn + 1f; x < FanX + FanOut - .5f; x += 1.6f)
                Picture(at, "KC sorted letters", V(x, Step1 + SortCounterH + .06f, FanZ - SortCounterD * .5f), V(1f, .12f, .5f), Paper);
            for (float z = ScribeZ0 + 1f; z < ScribeZ1 - .5f; z += 1.6f)
                Picture(at, "KC sorted letters", V(FanX + SortCounterD * .5f, Step2 + SortCounterH + .06f, z), V(.5f, .12f, 1f), Paper);
            // Pigeonholes round the drum (pictures on its face, seen from the steps).
            for (float a = 200f; a < 520f; a += 12f)
            {
                Vector2 p = Polar(FanX, FanZ, FanIn + .12f, a);
                Picture(at, "KC pigeonhole letters", V(p.x, SortDrumH - .7f, p.y), V(1.4f, .9f, .03f), Paper, Quaternion.Euler(0f, 90f - a, 0f));
            }
        }

        // ------------------------------------------------------------------ the registry and scriptorium floor (4.4 m) and the ink wall

        // Straight west from the fan's end, 9 m wide, the ink cart's rail over its middle (Devices). The scribes' desks stand
        // along its north side (not jumped, not held) and the shelves behind them; where the desks end the council chamber
        // is seen over a railing. At its west end the ink wall (Devices) up to 8.8 m: the wall's back is the half-moon
        // gallery's first floor.
        static void Scriptorium(CourseBuilder b)
        {
            Mass(b, "KC registry and scriptorium floor", ScribeX0, ScribeX1, 0f, LoftY, ScribeZ0, ScribeZ1);
            Mass(b, "KC ink wall's back", ScribeX0, InkWallX, LoftY, UpperY, ScribeZ0, ScribeZ1, Carpet);
            Block(b, "KC scribes' desks", DeskRowX0, DeskRowX1, LoftY, LoftY + DeskRowH, DeskRowZ0, ScribeZ1).GetComponent<Renderer>().sharedMaterial = Wood;
            Block(b, "KC scribes' shelves (shut)", DeskRowX0, ScribeX1, 0f, WingH, ScribeZ1, ShelvesZ1);
            Block(b, "KC archive (shut)", PartX1, RoomX1, 0f, WingH, ShelvesZ1, WellZ0);
            Block(b, "KC archive, east (shut)", ScribeX1, RoomX1, 0f, WingH, ScribeZ1 + FanWall + .2f, ShelvesZ1);
            // Railings one sees through: over the shut reception room (south) and over the council chamber (north).
            OpenRail(b, "KC scriptorium railing (south)", InkWallX + .15f, ScribeX1, LoftY, LoftY + ScribeRail, ScribeZ0, ScribeZ0 + .15f);
            OpenRail(b, "KC scriptorium railing (north)", InkWallX + .15f, DeskRowX0, LoftY, LoftY + ScribeRail, ScribeZ1 - .15f, ScribeZ1);
            Block(b, "KC ink wall top railing (south)", ScribeX0, InkWallX, UpperY, UpperY + GalleryRail, ScribeZ0, ScribeZ0 + .12f);
            Block(b, "KC ink wall top railing (north)", ScribeX0, InkWallX, UpperY, UpperY + GalleryRail, ScribeZ1 - .12f, ScribeZ1);
            var at = b.Group("KC scriptorium (pictures)");
            for (float x = DeskRowX0 + 1.5f; x < DeskRowX1 - 1f; x += 3f)
            {
                Picture(at, "KC scribe's desk paper", V(x, LoftY + DeskRowH + .02f, (DeskRowZ0 + ScribeZ1) * .5f), V(1.6f, .04f, 1.1f), Paper);
                Picture(at, "KC inkwell", V(x + .9f, LoftY + DeskRowH + .1f, (DeskRowZ0 + ScribeZ1) * .5f + .4f), V(.18f, .2f, .18f), InkWet);
            }
        }

        // ------------------------------------------------------------------ the partition (to the ceiling; 13.2 m by the well)

        static void Partition(CourseBuilder b)
        {
            Block(b, "KC partition", PartX0, PartX1, 0f, Ceiling, ShelvesZ1, PartTallZ1);
            // Its top beside the well is where the scrolls set their riders down (13.2 m), and the way to the ledge.
            Mass(b, "KC partition (beside the well)", PartX0, PartX1, 0f, BenchY, PartTallZ1, PartZ1, Carpet);
        }

        // ------------------------------------------------------------------ the council chamber, the half-moon gallery and the ministers' gallery

        // The council chamber is one dark hall (floor 0, it ends a run): seen from the scriptorium floor, from all of the
        // gallery round it and from the ministers' gallery north of it. The half-moon gallery (8.8 m) is a ring 9 m wide
        // round its west, from the ink wall's top (270 degrees) to the ministers' gallery (90), a low railing on its inner
        // side and the building's wall on its outer; the ministers' gallery runs east to the partition, where the reels are.
        static void Council(CourseBuilder b)
        {
            Ground(b, "KC council chamber floor (dark)", RoomX0, PartX0, ScribeZ1, NorthLegZ1, 0f, Dark);
            Ground(b, "KC council chamber floor (dark, under the gallery's start)", RoomX0, MoonX, ScribeZ0, ScribeZ1, 0f, Dark);
            Block(b, "KC ministers' rooms (shut)", RoomX0, PartX0, 0f, Ceiling, NorthLegZ1, RoomZ1);
            Block(b, "KC council chamber's south-west corner (shut)", RoomX0, -34.6f, 0f, Ceiling, ScribeZ0, 66.4f);
            Block(b, "KC council chamber's north-west corner (shut)", RoomX0, -34.6f, 0f, Ceiling, 95.6f, NorthLegZ1);
            var at = b.Group("KC council chamber (pictures)");
            PictureSpan(at, "KC council table", V(-22f, 0f, MoonZ - 2f), V(-4f, 1f, MoonZ + 2f), Wood);
            for (float x = -20.5f; x < -5f; x += 3f)
                for (int side = -1; side <= 1; side += 2)
                    Picture(at, "KC empty council chair", V(x, .9f, MoonZ + side * 3f), V(1f, 1.8f, 1f), Wood);
            RingFloor(b, "KC half-moon gallery", MoonX, MoonZ, MoonIn, MoonOut, 90f, 270f, UpperY - .4f, UpperY, Carpet);
            ArcWall(b, "KC half-moon gallery's wall", MoonX, MoonZ, MoonOut, FanWall, 90f, 270f, 0f, Ceiling);
            ArcWall(b, "KC half-moon gallery's railing", MoonX, MoonZ, MoonIn, .12f, 90f, 270f, UpperY, UpperY + GalleryRail);
            Deck(b, "KC ministers' gallery", MoonX, PartX0, NorthLegZ0, NorthLegZ1, UpperY, .4f, Carpet);
            Block(b, "KC ministers' gallery railing", MoonX, PartX0, UpperY, UpperY + GalleryRail, NorthLegZ0, NorthLegZ0 + .12f);
        }

        // ------------------------------------------------------------------ the document well, the ledge and the sill

        static void Well(CourseBuilder b)
        {
            Ground(b, "KC document well floor", WellX0, WellX1, WellZ0, WellZ1, 0f, Dark);
            Block(b, "KC well's south wall", WellX0, WellX1, 0f, KingY, WellZ0, WellZ0 + WellWall);
            Block(b, "KC secretary's office (shut)", WellX1, RoomX1, 0f, Top, WellZ0, WellZ1);
            Block(b, "KC secretary's office, north (shut)", KingX1, RoomX1, 0f, Top, WellZ1, RoomZ1);
            Block(b, "KC pier west of the King's room", PartX0, KingX0, 0f, Top, WellZ1, RoomZ1);
            Mass(b, "KC ledge", PartX1, LedgeX1, 0f, BenchY, LedgeZ0, LedgeZ1);   // (x 3 .. 4 is the partition's top)
            Mass(b, "KC sill", SillX0, SillX1, 0f, SillY, SillZ0, SillZ1);
            // The building's outer walls.
            Block(b, "KC building's west wall", RoomX0 - Wall, RoomX0, 0f, Top, CounterZ0, RoomZ1 + Wall);
            Block(b, "KC building's east wall", RoomX1, RoomX1 + Wall, 0f, Top, CounterZ0, RoomZ1 + Wall);
            Block(b, "KC north wall (west of the exit)", RoomX0, ExitX - ExitHalf, 0f, Top, RoomZ1, RoomZ1 + Wall);
            Block(b, "KC north wall (east of the exit)", ExitX + ExitHalf, RoomX1, 0f, Top, RoomZ1, RoomZ1 + Wall);
            Block(b, "KC north wall (under the exit)", ExitX - ExitHalf, ExitX + ExitHalf, 0f, KingY, RoomZ1, RoomZ1 + Wall);
            Block(b, "KC north wall (over the exit)", ExitX - ExitHalf, ExitX + ExitHalf, KingY + ExitH, Top, RoomZ1, RoomZ1 + Wall);
        }

        // ------------------------------------------------------------------ the King's room (22 m)

        static void KingsRoom(CourseBuilder b)
        {
            Mass(b, "KC King's room", KingX0, KingX1, 0f, KingY, KingZ0, RoomZ1, Carpet);
            Block(b, "KC King's room railing (west of the hatch)", KingX0, LandingX0, KingY, KingY + KingRail, KingZ0, KingZ0 + .15f);
            Block(b, "KC King's room railing (east of the hatch)", LandingX1, KingX1, KingY, KingY + KingRail, KingZ0, KingZ0 + .15f);
            var at = b.Group("KC King's room (pictures)");
            Block(b, "KC King's desk", 26f, 31f, KingY, KingY + 1.1f, 108.5f, 111f).GetComponent<Renderer>().sharedMaterial = Wood;
            Picture(at, "KC the King's seal and papers", V(28.5f, KingY + 1.2f, 109.7f), V(2f, .1f, 1.2f), Paper);
            Picture(at, "KC the King's empty chair", V(28.5f, KingY + 1.4f, 111.6f), V(1.4f, 2.8f, .6f), Velvet);
        }
    }
}
