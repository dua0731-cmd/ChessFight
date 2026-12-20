using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush
{
    // The royal kitchen (왕궁 주방, R1059 structure A, R1067 design v0.1, R1069 grey box), middle obstacle section 2-5: the
    // giants' kitchen half under the ground on a banquet day. The servants' gallery along the south wall (the way in), the
    // plate dresser stepping down to the scullery along the west wall, the long worktable across the room, the range along
    // the east wall with the ash pit in front of it, the great hearth along the north wall with its mantel, the serving
    // gallery high in the north-west corner (the way out); the middle of the floor is the cooks'. Design and the numbers'
    // reasons: Docs/PawnRush/PAWN_RUSH_ROYAL_KITCHEN_DESIGN_v0.1.md; ArtSource/PawnRush/RoyalKitchen/royal_kitchen_layout.py.
    //
    //   the gallery (10) west -> 1 down the dresser's three tiers through the plate racks' gaps -> 2 north through the turning
    //   pot drums -> 2-3 up on the pump handle, thrown onto the worktable (4.4) -> 3 east past the choppers -> 3-4 on a
    //   chopping board over the ash pit to the range's front strip (7.4) -> 4 north across the tossing pans -> up the firewood
    //   stack onto the mantel (11.8) -> 5 west over the loose roasts (the catch-up stretch) -> 6 up the pot stair to the
    //   serving gallery (16.2) -> north to the exit.
    //
    // Frames: everything is built in the kitchen's frame (x east, y up from the kitchen floor, z north, metres - the layout
    // script's), under a child of Content at y -10: the section's frame has its entry, the gallery's door, at the origin.
    // The clocked devices are pure functions of the obstacle clock (RoyalKitchenMovers); the loose roasts are state
    // (RoyalKitchenRoasts). Colour says what a face is for (RoyalClockTowerLook): orange = held and climbed, slate = cannot be
    // held, violet = moves and carries, green = a place to stand, red = a warning, grey = floor; cooks, plates, leeks and
    // props are pictures with no collider.
    //
    // R1069 grey-box changes to v0.1: the pump stands on the sink and its handle stays short of the worktable (it throws its
    // riders onto it at the top - RoyalKitchenTimes); the spice shelf starts east of the scullery's screen (x -27: the pump's
    // riders land on the table's open west end); the pans 1 m further south; the boards turn to their pots' z as they rise;
    // the hob behind the front strip is a KillVolume (a fall onto the burners), as the pots are.
    public static partial class RoyalKitchenBuilder
    {
        public const string KitchenName = "Kitchen (floor at section y -10)";

        // ------------------------------------------------------------------ the levels (kitchen frame)
        public const float GalleryY = 10f, TableY = 4.4f, HobY = 7.4f, MantleY = 11.8f, ServeY = 16.2f, PitY = -4f;
        public static readonly float[] TierY = { 10f, 6.7f, 3.4f, 0f };
        public const float ExitX = -30f, ExitZ = 112f, Rail = 1.2f, Wall = .5f, WallTop = 24f;

        // ------------------------------------------------------------------ the room
        public const float RoomX0 = -38f, RoomX1 = 52f, RoomZ1 = 112f;
        public const float GalleryX1 = 8f, GalleryZ1 = 8f, DoorHalf = 6f;
        public const float LaneX0 = -34f, LaneX1 = -28f, ScreenX1 = -27f, DresserZ0 = 8f, LaneZ0 = 20f, LaneZ1 = 61f;
        public const float TableX0 = -34f, TableX1 = 28f, TableZ0 = 61f, TableZ1 = 69f;
        public const float ShelfX0 = -27f, ShelfX1 = 20f, ShelfZ1 = 61.8f, ShelfH = 3f, BowlZ0 = 64.4f, BowlX1 = 19f, BowlH = 1.5f;
        public const float LaneZ = (ShelfZ1 + BowlZ0) * .5f;   // the board lane's middle, 63.1
        public const float PipeX0 = -33.8f, PipeX1 = -32.8f, PipeZ0 = 60.6f;
        public const float PitX0 = 28f, PitX1 = 34f, HobZ0 = 56f, HobZ1 = 96f, HobX1 = 50f, StripX1 = 38f, Guard = 1f, RailX1 = 34.3f;
        public const float StepH = .55f, StepD = 1.2f, WoodZ0 = 90f, PotStepD = 1.25f;
        public const int WoodSteps = 8, PotSteps = 8;
        public const float MantleZ0 = 100f, MantleZ1 = 104f, LandingX0 = 30f, LandingX1 = 38f, LandingZ0 = WoodZ0 + WoodSteps * StepD;
        public const float WestX0 = -12f, WestX1 = -8f, BreastX0 = -22f, BreastX1 = 38f;
        public const float ServeX0 = -38f, ServeX1 = -22f, ServeZ0 = 96f, ExitHalf = 6f;
        public const float CookH = 9f;

        // ------------------------------------------------------------------ materials (pictures; the faces use Look's)
        static Material Wood => Arena.Lit("M_KitchenWood", Arena.Hex("#9B6B3E"), 0f, .8f);
        static Material Figure => Arena.Lit("M_KitchenCook", Arena.Hex("#D8C3A0"), 0f, .85f);
        static Material Apron => Arena.Lit("M_KitchenApron", Arena.Hex("#F4F0E6"), 0f, .85f);
        static Material PlateWhite => Arena.Lit("M_KitchenPlate", Arena.Hex("#E9E4D8"), 0f, .3f);
        static Material Copper => Arena.Lit("M_KitchenCopper", Arena.Hex("#B8683A"), 0f, .35f);
        static Material Leek => Arena.Lit("M_KitchenLeek", Arena.Hex("#7FB04A"), 0f, .7f);
        static Material Soup => Arena.Lit("M_KitchenSoup", Arena.Hex("#C99A3E"), 0f, .4f);
        static Material Roast => Arena.Lit("M_KitchenRoast", Arena.Hex("#7A3F1E"), 0f, .7f);
        static Material RoastBasted => Arena.Lit("M_KitchenRoastBasted", Arena.Hex("#A8562A"), 0f, .15f);
        static Material Pale => Arena.Lit("M_KitchenRoastPale", Arena.Hex("#EAD7B4"), 0f, .8f);
        static Material Soot => Arena.Lit("M_KitchenSoot", Arena.Hex("#3A3330"), 0f, .9f);
        static Material Smoke => Arena.Lit("M_KitchenSmoke", Arena.Hex("#5E5A57"), 0f, .95f);
        static Material Fire => Arena.Emissive(Arena.Hex("#FF8A2A"), 1.6f);
        static Material Water => Arena.Lit("M_KitchenWater", Arena.Hex("#6F9BB8"), 0f, .15f);
        static Material Arrow => Arena.Lit("M_KitchenArrow", Arena.Hex("#FFD45A"), .7f, .5f);
        static Material Carpet => Arena.Lit("M_KitchenCarpet", Arena.Hex("#9E2B2B"), 0f, .9f);
        static Material Iron => YardKit.Iron;

        public static void Build(RoyalKitchenSection kitchen)
        {
            var root = kitchen.transform;
            var old = root.Find(RoyalKitchenSection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(RoyalKitchenSection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var frame = new GameObject(KitchenName).transform;
            frame.SetParent(content.transform, false);
            frame.localPosition = new Vector3(0f, -GalleryY, 0f);
            var b = new CourseBuilder(Look.Kit, frame);

            Room(b);
            Gallery(b);
            Dresser(b);
            Scullery(b);
            Worktable(b);
            Range(b);
            Hearth(b);
            Serving(b);
            Cooks(b);
            Racks(b);
            DrumTunnel(b);
            Pump(b);
            Choppers(b);
            Boards(b);
            Pans(b);
            Roasts(b);
            TheWay(b);
            Course(b);

            kitchen.GetComponent<PawnRushSection>().Describe(RoyalKitchenSection.Id, RoyalKitchenSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, RoyalKitchenSection.Entry, RoyalKitchenSection.Exit, 0f, Beats());
            if (Application.isPlaying) content.AddComponent<RoyalKitchenDressing>();   // R1097 (12-14): the Blender models over the graybox
            if (Application.isPlaying) content.AddComponent<CameraShells>();   // 12-16: the models as walls for the follow camera only
            if (Application.isPlaying) content.AddComponent<RoyalKitchenSound>();   // 12-19: the devices' sounds (beat ① first)
            if (Application.isPlaying) content.AddComponent<RoyalKitchenAmbience>();   // 12-20: the room tones, the fires, the cooks (D)
            content.SetActive(true);   // the movers wake here with their pose on the clock
        }

        // ------------------------------------------------------------------ helpers

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // A face that cannot be held (slate), x0..x1, y0..y1, z0..z1.
        static GameObject Block(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
            YardKit.Span(b.parent, name, V(x0, y0, z0), V(x1, y1, z1), Look.NoClimb, YardKit.Solid.NoClimb);

        // A floor walked on whose edges cannot be held (a fall is a fall): grey, `thick` deep under `top`.
        static GameObject Deck(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top, float thick, Material material = null)
        {
            var go = YardKit.Span(b.parent, name, V(x0, top - thick, z0), V(x1, top, z1), material != null ? material : Look.Floor, YardKit.Solid.NoClimb);
            go.AddComponent<CourseFloor>();
            return go;
        }

        // A mass whose top is walked on: slate sides, a grey top.
        static GameObject Mass(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1, Material top = null)
        {
            var go = Block(b, name, x0, x1, y0, y1, z0, z1);
            go.AddComponent<CourseFloor>();
            YardKit.Span(b.parent, name + " top", V(x0, y1 - .01f, z0), V(x1, y1 + .005f, z1), top != null ? top : Look.Floor, YardKit.Solid.None);
            return go;
        }

        // A plain ground floor (grey, 1 m thick).
        static GameObject Ground(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top)
        {
            var go = YardKit.Span(b.parent, name, V(x0, top - 1f, z0), V(x1, top, z1), Look.Floor, YardKit.Solid.Solid);
            go.AddComponent<CourseFloor>();
            return go;
        }

        static GameObject Picture(Transform parent, string name, Vector3 centre, Vector3 size, Material material, Quaternion? turn = null) =>
            YardKit.Box(parent, name, centre, size, material, YardKit.Solid.None, turn);

        // A cook: a 9 m chess piece in an apron and a cook's hat (a picture). `facing` the yaw it looks along.
        static Transform Cook(Transform parent, string name, Vector3 feet, float facing)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = feet;
            t.localRotation = Quaternion.Euler(0f, facing, 0f);
            float s = CookH / 9f;
            YardKit.Cylinder(t, name + " base", V(0f, .3f * s, 0f), Vector3.up, 3.6f * s, .6f * s, Figure, YardKit.Solid.None);
            YardKit.Cylinder(t, name + " body", V(0f, 3.3f * s, 0f), Vector3.up, 2.6f * s, 5.4f * s, Figure, YardKit.Solid.None);
            Picture(t, name + " apron", V(0f, 3f * s, 1.25f * s), V(2f * s, 4.2f * s, .1f * s), Apron);
            YardKit.Ball(t, name + " collar", V(0f, 6.2f * s, 0f), 2.8f * s, Figure, YardKit.Solid.None);
            YardKit.Ball(t, name + " head", V(0f, 7.3f * s, 0f), 2.1f * s, Figure, YardKit.Solid.None);
            YardKit.Cylinder(t, name + " hat", V(0f, 8.6f * s, 0f), Vector3.up, 1.9f * s, 1.4f * s, Apron, YardKit.Solid.None);
            return t;
        }

        // ------------------------------------------------------------------ the room

        static void Room(CourseBuilder b)
        {
            Ground(b, "RK kitchen floor (south)", RoomX0, RoomX1, 0f, HobZ0, 0f);
            Ground(b, "RK kitchen floor (west)", RoomX0, PitX0, HobZ0, RoomZ1, 0f);
            Ground(b, "RK kitchen floor (by the hearth)", PitX0, RoomX1, HobZ1, RoomZ1, 0f);
            Ground(b, "RK kitchen floor (behind the range)", HobX1, RoomX1, HobZ0, HobZ1, 0f);
            Block(b, "RK west wall", RoomX0 - Wall, RoomX0, 0f, WallTop, -Wall, RoomZ1 + Wall);
            Block(b, "RK east wall", RoomX1, RoomX1 + Wall, 0f, WallTop, -Wall, RoomZ1 + Wall);
            Block(b, "RK south wall (west of the door)", RoomX0, -DoorHalf, GalleryY, WallTop, -Wall, 0f);
            Block(b, "RK south wall (east of the door)", DoorHalf, RoomX1, 0f, WallTop, -Wall, 0f);
            Block(b, "RK south wall (over the door)", -DoorHalf, DoorHalf, GalleryY + 5f, WallTop, -Wall, 0f);
            Block(b, "RK north wall", BreastX0, RoomX1, 0f, WallTop, RoomZ1, RoomZ1 + Wall);
            Block(b, "RK north wall (west of the exit)", RoomX0, ExitX - ExitHalf, ServeY, WallTop, RoomZ1, RoomZ1 + Wall);
            Block(b, "RK north wall (east of the exit)", ExitX + ExitHalf, BreastX0, ServeY, WallTop, RoomZ1, RoomZ1 + Wall);
            Block(b, "RK north wall (over the exit)", ExitX - ExitHalf, ExitX + ExitHalf, ServeY + 5f, WallTop, RoomZ1, RoomZ1 + Wall);
        }

        // ------------------------------------------------------------------ the servants' gallery

        static void Gallery(CourseBuilder b)
        {
            Mass(b, "RK servants' gallery", RoomX0, GalleryX1, 0f, GalleryY, 0f, GalleryZ1, Carpet);
            Block(b, "RK gallery rail", LaneX1, GalleryX1, GalleryY, GalleryY + Rail, GalleryZ1 - .3f, GalleryZ1);
            Block(b, "RK gallery's shut east end", GalleryX1, GalleryX1 + Wall, GalleryY, GalleryY + 4f, 0f, GalleryZ1);
        }

        // ------------------------------------------------------------------ ① the plate dresser

        static void Dresser(CourseBuilder b)
        {
            float z = DresserZ0;
            for (int r = 0; r < 3; r++)
            {
                float z1 = T.RackZ[r], top = TierY[r];
                Mass(b, "RK dresser tier " + (r + 1), LaneX0, LaneX1, 0f, top, z, z1);
                // The side boards: 4 m over the tier (planed, not held); the west one is the wall's.
                Block(b, "RK dresser east board " + (r + 1), LaneX1, LaneX1 + Wall, 0f, top + 4f, z, z1);
                z = z1;
            }
            Block(b, "RK dresser west board", RoomX0, LaneX0, 0f, GalleryY + 4f, DresserZ0, LaneZ0);
            // The cooks' side of the dresser (a picture: shelves of bowls behind the east board).
            Picture(b.parent, "RK dresser's back shelves", V(-26f, 5f, 14f), V(2f, 10f, 12f), Wood);
        }

        // ------------------------------------------------------------------ ② the scullery

        static void Scullery(CourseBuilder b)
        {
            Block(b, "RK stone sinks (wet, not held)", RoomX0, LaneX0, 0f, TableY, LaneZ0, LaneZ1);
            Picture(b.parent, "RK sink water", V((RoomX0 + LaneX0) * .5f, TableY - .2f, 40f), V(3.4f, .1f, 38f), Water);
            Block(b, "RK tiled screen", LaneX1, ScreenX1, 0f, TableY, LaneZ0, LaneZ1);
            Block(b, "RK sink's end by the worktable", RoomX0, TableX0, 0f, 8f, LaneZ1, TableZ1);
            // The drums' roller cradle: two rollers under every drum, turning against it (R1097 12-17: solid, and their faces
            // carry whoever leans on them from the wedge beside the drum; v0.1's two long rollers were pictures only).
            var g = b.Group("RK cradle rollers");
            for (int n = 0; n < 2 * T.Drums; n++)
            {
                var root = new GameObject("RK cradle roller " + (n + 1)).transform;
                root.SetParent(g, false);
                root.localPosition = T.CradleRoller(n);
                YardKit.Cylinder(root, "RK cradle roller", Vector3.zero, Vector3.forward, 2f * T.RollerBody, T.CradleLength, Wood, YardKit.Solid.NoClimb);
                var turning = new GameObject("RK cradle roller " + (n + 1) + " turning").transform;
                turning.SetParent(root, false);
                // a mark on the grey box so its turn shows (the model's pieces hang here too)
                Picture(turning, "RK cradle roller's mark", V(0f, T.RollerBody, 0f), V(.12f, .04f, T.CradleLength - .1f), Iron);
                root.gameObject.AddComponent<CradleRoller>().Configure(n, turning);
            }
        }

        // ------------------------------------------------------------------ ③ the worktable

        static void Worktable(CourseBuilder b)
        {
            Mass(b, "RK worktable (its front not held)", TableX0, TableX1, 0f, TableY, TableZ0, TableZ1);
            // The chopping boards laid end to end: the way along the table (a picture on its top).
            Picture(b.parent, "RK board lane", V((TableX0 + BowlX1) * .5f, TableY + .015f, LaneZ), V(BowlX1 - TableX0, .03f, BowlZ0 - ShelfZ1), Wood);
            Block(b, "RK spice shelf", ShelfX0, ShelfX1, TableY, TableY + ShelfH, TableZ0, ShelfZ1);
            for (float x = ShelfX0 + 1.5f; x < ShelfX1 - 1f; x += 4f)
                YardKit.Cylinder(b.parent, "RK spice jar", V(x, TableY + ShelfH + .6f, (TableZ0 + ShelfZ1) * .5f), Vector3.up, .7f, 1.2f, PlateWhite, YardKit.Solid.None);
            Block(b, "RK worktable south rail (by the boards)", ShelfX1, TableX1, TableY, TableY + Rail, TableZ0, TableZ0 + .3f);
            Block(b, "RK worktable north rail (by the boards)", BowlX1, TableX1, TableY, TableY + Rail, TableZ1 - .3f, TableZ1);
            Block(b, "RK leek bowls' rims", TableX0, BowlX1, TableY, TableY + BowlH, BowlZ0, TableZ1);
            for (float x = TableX0 + 3f; x < BowlX1 - 2f; x += 6f)
                YardKit.Cylinder(b.parent, "RK sliced leeks", V(x, TableY + BowlH + .2f, (BowlZ0 + TableZ1) * .5f), Vector3.up, 3.6f, .4f, Leek, YardKit.Solid.None);
            // The pump's riser pipe: up the table's front at its west end (climbed by whoever misses the handle), then on up the
            // wall (a picture).
            YardKit.Span(b.parent, "RK riser pipe (held)", V(PipeX0, 0f, PipeZ0), V(PipeX1, TableY, TableZ0), Look.Climb, YardKit.Solid.Solid);
            Picture(b.parent, "RK riser pipe up the wall", V(-34.3f, TableY + 4f, 61.3f), V(.5f, 8f, .5f), Iron);
        }

        // ------------------------------------------------------------------ ④ the range, the ash pit and the pots

        static void Range(CourseBuilder b)
        {
            YardKit.Span(b.parent, "RK ash pit floor", V(PitX0, PitY - 1f, HobZ0), V(PitX1, PitY, HobZ1), Soot, YardKit.Solid.NoClimb);
            Block(b, "RK ash pit south wall", PitX0, PitX1, PitY, 0f, HobZ0 - Wall, HobZ0);
            Block(b, "RK ash pit north wall", PitX0, PitX1, PitY, 0f, HobZ1, HobZ1 + Wall);
            Block(b, "RK ash pit west wall", PitX0 - Wall, PitX0, PitY, 0f, HobZ0, HobZ1);
            for (float z = HobZ0 + 3f; z < HobZ1; z += 6f)
                Picture(b.parent, "RK embers", V((PitX0 + PitX1) * .5f, PitY + .2f, z), V(4f, .3f, 2.5f), Fire);
            Mass(b, "RK range (its front hot, not held)", PitX1, HobX1, PitY, HobY, HobZ0, HobZ1, Soot);
            // The front strip: the way, a rail on the pit side, a low guard before the burners, shut at its south end.
            Picture(b.parent, "RK front strip's plate", V((RailX1 + StripX1) * .5f, HobY + .01f, (HobZ0 + WoodZ0) * .5f), V(StripX1 - RailX1, .02f, WoodZ0 - HobZ0), Look.Floor);
            Block(b, "RK front strip rail", PitX1, RailX1, HobY, HobY + Guard, HobZ0, WoodZ0);
            Block(b, "RK burners' guard", StripX1, StripX1 + .3f, HobY, HobY + Guard, HobZ0, WoodZ0);
            Block(b, "RK front strip's south end", PitX1, StripX1 + .3f, HobY, HobY + 2f, HobZ0 - Wall, HobZ0);
            for (float z = HobZ0 + 4f; z < WoodZ0; z += 8f)
                YardKit.Cylinder(b.parent, "RK burner", V(45f, HobY + .02f, z), Vector3.up, 3f, .04f, Fire, YardKit.Solid.None);
            for (int p = 0; p < T.Pots.Length; p++)
            {
                Vector2 pot = T.Pots[p];
                float h = T.PotRim - HobY;
                YardKit.Ring(b.parent, "RK stock pot " + (p + 1), V(pot.x, HobY + h * .5f, pot.y), Vector3.up, T.PotR - .1f, .2f, h, 28, Copper, YardKit.Solid.NoClimb);
                YardKit.Cylinder(b.parent, "RK stock pot " + (p + 1) + " soup", V(pot.x, T.PotRim - .7f, pot.y), Vector3.up, 2f * T.PotR - .3f, .1f, Soup, YardKit.Solid.None);
            }
        }

        // ------------------------------------------------------------------ ⑤ the hearth and the mantel

        static void Hearth(CourseBuilder b)
        {
            // The firewood stack: eight steps up the strip's north end onto the mantel's east end.
            for (int k = 0; k < WoodSteps; k++)
            {
                float z0 = WoodZ0 + k * StepD;
                Mass(b, "RK firewood step " + (k + 1), PitX1, StripX1, 0f, HobY + (k + 1) * StepH, z0, z0 + StepD, Wood);
            }
            Block(b, "RK firewood stack's east side", StripX1, StripX1 + Wall, HobY, MantleY + 1.2f, WoodZ0, HobZ1);
            Block(b, "RK hearth's east cheek", StripX1, RoomX1, 0f, MantleY + 2.2f, HobZ1, RoomZ1);
            Block(b, "RK chimney breast (sooty, not held)", BreastX0, BreastX1, 0f, WallTop, MantleZ1, RoomZ1);
            // The mantel: the landing over the stack, four pieces between the spit racks, the west end.
            Deck(b, "RK mantel landing", LandingX0, LandingX1, LandingZ0, MantleZ1, MantleY, 1f);
            for (int g = 0; g + 1 < T.RoastGapX0.Length; g++)
                Deck(b, "RK mantel piece " + (g + 1), T.RoastGapX0[g] - T.Piece, T.RoastGapX0[g], MantleZ0, MantleZ1, MantleY, 1f);
            Deck(b, "RK mantel west end", WestX0, WestX1, MantleZ0, MantleZ1, MantleY, 1f);
            // The fire under it all, and the smoke over the fire (pictures; the smoke is a KillVolume - Course).
            Picture(b.parent, "RK hearth fire", V((WestX0 + LandingX0) * .5f, .5f, (MantleZ0 + MantleZ1) * .5f), V(LandingX0 - WestX0, 1f, MantleZ1 - MantleZ0), Fire);
            Picture(b.parent, "RK smoke over the fire", V((WestX0 + LandingX0) * .5f, T.SmokeTop - .1f, (MantleZ0 + MantleZ1) * .5f), V(LandingX0 - WestX0, .2f, MantleZ1 - MantleZ0 + 1f), Smoke);
            // The spit racks' notches in the pieces (pictures).
            foreach (float x0 in T.RoastGapX0)
                foreach (float x in new[] { x0 - .1f, x0 + T.RoastGap + .1f })
                    foreach (float z in T.RoastLaneZ)
                        Picture(b.parent, "RK spit notch", V(x, T.SpitY + .1f, z), V(.25f, .5f, .3f), Iron);
        }

        // ------------------------------------------------------------------ ⑥ the pot stair and the serving gallery

        static void Serving(CourseBuilder b)
        {
            for (int k = 0; k < PotSteps; k++)
            {
                float x1 = WestX0 - k * PotStepD;
                Mass(b, "RK pot stair step " + (k + 1), x1 - PotStepD, x1, 0f, MantleY + (k + 1) * StepH, MantleZ0, MantleZ1, Copper);
            }
            Mass(b, "RK serving gallery", ServeX0, ServeX1, 0f, ServeY, ServeZ0, RoomZ1, Carpet);
            Block(b, "RK serving gallery rail (south)", ServeX0, ServeX1, ServeY, ServeY + Rail, ServeZ0, ServeZ0 + .3f);
            Block(b, "RK serving gallery rail (east, south part)", ServeX1 - .3f, ServeX1, ServeY, ServeY + Rail, ServeZ0, MantleZ0);
            Block(b, "RK serving gallery rail (east, north part)", ServeX1 - .3f, ServeX1, ServeY, ServeY + Rail, MantleZ1, RoomZ1);
            Picture(b.parent, "RK serving lift", V(-35.5f, ServeY + 3f, 109f), V(5f, 6f, 6f), Wood);
        }

        // ------------------------------------------------------------------ the cooks (pictures)

        static void Cooks(CourseBuilder b)
        {
            var g = b.Group("RK cooks");
            Cook(g, "RK plate washer", V(-23f, 0f, 15f), 270f);
            Cook(g, "RK pot scrubber", V(-22f, 0f, 40f), 270f);
            Cook(g, "RK pump hand", V(-23.5f, 0f, 55.5f), 270f);
            for (int i = 0; i < T.ChopX0.Length; i++) Cook(g, "RK chopper " + (i + 1), V(T.ChopX0[i] - .9f, 0f, TableZ1 + 4f), 180f);
            Cook(g, "RK board chopper 1", V(21.5f, 0f, TableZ1 + 4f), 180f);
            Cook(g, "RK board chopper 2", V(26.5f, 0f, TableZ1 + 5.5f), 180f);
            Cook(g, "RK saucier", V(24f, 0f, 84f), 90f);
            Cook(g, "RK hearth keeper", V(20f, 0f, 95f), 0f);
        }
    }
}
