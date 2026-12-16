using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.KingsCabinetTimes;

namespace ChessFight.PawnRush
{
    // The King's cabinet (국왕 집무실, R1111: structure A "the document well", design v0.1, grey box), late obstacle section
    // 3-3: the King's office on the day of petitions. The petition yard with its belt queue (open sky, floor 0) in front of
    // the barred counter wall; behind its hatches the reception and sorting hall (floor 0) with two sorting rows; the
    // registry loft (4.4 m) along its east side; the scriptorium (4.4 m) north of it round the scribes' desks, with its loft
    // (8.8 m) up a boarded wall; through the partition the ministers' gallery (8.8 m) over the dark council chamber (floor
    // 0), up to the ministers' bench (13.2 m); east of it the document well (void to the floor) with the ledge (13.2), the
    // sill (17.6) and the King's room (22 m) on its north side, the exit in its north wall. Heights from the yard's floor,
    // which is the section's frame (the entry's threshold is the origin); x east, z north (the way in).
    // Every number is kings_cabinet_layout.py's (ArtSource/PawnRush/KingsCabinet) - the devices' in KingsCabinetTimes -
    // and from now on these are the ones that count. Colours are meanings (RoyalClockTowerLook): orange held, slate not
    // held, purple moving, green rest, red a signal, grey floor. No pieces anywhere (the user, 12-16): the machines are seen.
    public static partial class KingsCabinetBuilder
    {
        public const string FrameName = "Cabinet (the yard's floor at section y 0)";

        // ------------------------------------------------------------------ the place (kings_cabinet_layout.py)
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
            Hall(b);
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
            Block(b, "KC west counter wing", RoomX0, YardX0, 0f, WingH, CounterZ0, WingZ1);
            Block(b, "KC east counter wing", YardX1, RoomX1, 0f, WingH, CounterZ0, WingZ1);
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

        // ------------------------------------------------------------------ the reception and sorting hall (floor 0)

        static void Hall(CourseBuilder b)
        {
            Ground(b, "KC sorting hall floor", HallX0, HallX1, CounterZ1, HallZ1, 0f);
            Block(b, "KC sorting hall's west wall", HallX0 - Wall, HallX0, 0f, WingH, WingZ1, HallZ1);
            Block(b, "KC archive (shut)", RoomX0, HallX0 - Wall, 0f, WingH, WingZ1, HallZ1);
            Block(b, "KC council's south wall", CouncilX0, PartX0, 0f, Ceiling, HallZ1, HallZ1 + Wall);
            var at = b.Group("KC sorting rows (pictures)");
            for (int r = 0; r < RowZ0.Length; r++)
            {
                // A sorting table (1.1 m) with its pigeonhole rack (3 m) on the table's middle: slate, not held.
                float z0 = RowZ0[r], z1 = z0 + RowD, mid = (z0 + z1) * .5f;
                Block(b, "KC sorting table " + (r + 1), HallX0, HallX1, 0f, TableH, z0, z1);
                Block(b, "KC pigeonhole rack " + (r + 1), HallX0, HallX1, TableH, RackTop, mid - RackD * .5f, mid + RackD * .5f);
                for (float x = HallX0 + 1f; x < HallX1; x += 2f)
                    for (int side = -1; side <= 1; side += 2)
                        Picture(at, "KC pigeonhole letters", V(x, TableH + 1.2f, mid + side * (RackD * .5f + .01f)), V(1.6f, 1.4f, .02f), Paper);
            }
            for (int s = 0; s < Sacks.Length; s++)
            {
                var k = Sacks[s];
                Block(b, "KC mail sacks " + (s + 1), k.x, k.y, 0f, SackH, k.z, k.w).GetComponent<Renderer>().sharedMaterial = Sack;
            }
            // The registry loft (4.4 m) along the hall's east side; its south part is the registry's shelves (shut).
            Mass(b, "KC registry loft", LoftX0, LoftX1, 0f, LoftY, RegistryZ1, LoftZ1);
            Block(b, "KC registry shelves (shut)", LoftX0, LoftX1, 0f, UpperY, LoftZ0, RegistryZ1);
        }

        // ------------------------------------------------------------------ the scriptorium (4.4 m) and its loft (8.8 m)

        static void Scriptorium(CourseBuilder b)
        {
            Mass(b, "KC scriptorium floor", ScriptX0, ScriptX1, 0f, LoftY, ScriptZ0, ScriptZ1);
            Block(b, "KC scribes' desks", ScriptX0, DeskX1, LoftY, LoftY + DeskH, ScriptZ0, DeskZ1);
            Block(b, "KC press and shelves", PressX0, ScriptX1, LoftY, BenchY, PressZ0, ScriptZ1);
            Mass(b, "KC scriptorium loft", LoftWallX0, LoftWallX1, LoftY, UpperY, LoftWallZ, ScriptZ1);
            var at = b.Group("KC scriptorium (pictures)");
            for (float x = ScriptX0 + 2f; x < DeskX1 - 1f; x += 4f)
                for (float z = ScriptZ0 + 2f; z < DeskZ1 - 1f; z += 4f)
                {
                    Picture(at, "KC scribe's desk paper", V(x, LoftY + DeskH + .02f, z), V(1.6f, .04f, 1.1f), Paper);
                    Picture(at, "KC inkwell", V(x + .6f, LoftY + DeskH + .12f, z + .35f), V(.18f, .2f, .18f), InkWet);
                }
        }

        // ------------------------------------------------------------------ the partition (13.2 m; to the ceiling by the rooms)

        static void Partition(CourseBuilder b)
        {
            Block(b, "KC partition (south)", PartX0, PartX1, 0f, Ceiling, PartZ0, DoorZ0);
            Block(b, "KC partition (under the door)", PartX0, PartX1, 0f, UpperY, DoorZ0, DoorZ1).AddComponent<CourseFloor>();
            Block(b, "KC partition (over the door)", PartX0, PartX1, UpperY + DoorH, Ceiling, DoorZ0, DoorZ1);
            Block(b, "KC partition (north of the door)", PartX0, PartX1, 0f, Ceiling, DoorZ1, PartTallZ1);
            Mass(b, "KC partition (beside the well)", PartX0, PartX1, 0f, BenchY, PartTallZ1, PartZ1);
        }

        // ------------------------------------------------------------------ the council chamber, the gallery and the bench

        static void Council(CourseBuilder b)
        {
            Ground(b, "KC council chamber floor (dark)", CouncilX0, PartX0, HallZ1, RoomZ1, 0f, Dark);
            Block(b, "KC ministers' rooms (shut)", RoomX0, CouncilX0, 0f, CouncilTop, HallZ1, RoomZ1);
            var at = b.Group("KC council chamber (pictures)");
            PictureSpan(at, "KC council table", V(-22f, 0f, 70f), V(-8f, 1f, 96f), Wood);
            for (float z = 72f; z < 95f; z += 3f)
                for (int side = -1; side <= 1; side += 2)
                    Picture(at, "KC empty council chair", V(-15f + side * 8.2f, .9f, z), V(1f, 1.8f, 1f), Wood);
            // The ministers' gallery (8.8 m) along the partition, a low railing over the dark.
            Deck(b, "KC ministers' gallery", GalleryX0, PartX0, GalleryZ0, BenchZ0, UpperY, .4f, Carpet);
            Block(b, "KC gallery railing", GalleryX0 - .12f, GalleryX0, UpperY, UpperY + GalleryRail, GalleryZ0, BenchZ0);
            Block(b, "KC gallery's shut south end", GalleryX0, PartX0, UpperY, UpperY + 4f, GalleryZ0 - .4f, GalleryZ0);
            // The ministers' bench (13.2 m), railed except where the scrolls come up.
            Mass(b, "KC ministers' bench", BenchX0, PartX0, 0f, BenchY, BenchZ0, BenchZ1, Carpet);   // east of x 0: the partition's top
            Mass(b, "KC ministers' bench (east end)", PartX0, BenchX1, 0f, BenchY, PartZ1, BenchZ1, Carpet);
            Block(b, "KC bench railing (west)", BenchX0, BenchX0 + .15f, BenchY, BenchY + BenchRail, BenchZ0, BenchZ1);
            Block(b, "KC bench railing (north)", BenchX0, BenchX1, BenchY, BenchY + BenchRail, BenchZ1 - .15f, BenchZ1);
            Block(b, "KC bench railing (south, over the dark)", BenchX0, GalleryX0, BenchY, BenchY + BenchRail, BenchZ0, BenchZ0 + .15f);
            for (float x = BenchX0 + 1.5f; x < GalleryX0 - .5f; x += 2f)
                Picture(at, "KC minister's empty seat", V(x, BenchY + .5f, BenchZ1 - 1.2f), V(1.2f, 1f, 1f), Velvet);
        }

        // ------------------------------------------------------------------ the document well, the ledge and the sill

        static void Well(CourseBuilder b)
        {
            Ground(b, "KC document well floor", WellX0, WellX1, WellZ0, WellZ1, 0f, Dark);
            Block(b, "KC well's south wall", WellX0, WellX1, 0f, KingY, WellZ0, WellZ0 + WellWall);
            Block(b, "KC secretary's office (shut)", WellX1, RoomX1, 0f, Top, WellZ0, WellZ1);
            Block(b, "KC secretary's office, north (shut)", KingX1, RoomX1, 0f, Top, WellZ1, RoomZ1);
            Block(b, "KC pier west of the King's room", BenchX1, KingX0, 0f, Top, WellZ1, RoomZ1);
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
