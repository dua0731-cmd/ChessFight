using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.FlagDrillYardTimes;

namespace ChessFight.PawnRush
{
    // The flag drill yard (깃발 연무뜰, R1058 structure C, R1061 devices, R1065 design v0.1, R1070 grey box), early obstacle
    // section 1-3: the guards' drill yard high on the walls on the day the colours are reviewed. From the barracks gate the
    // sand parade ground, then a forest of 24 flagpoles (four columns, six rows), the recruits' net tower at its north-west
    // corner, the colour bearers' gallery along the forest's west side, a bridge over the forest made of the second row's
    // crossbars, the band's gallery along the east side and the reviewing stand at the north end with the king's flagpole.
    // Design and the numbers' reasons: Docs/PawnRush/PAWN_RUSH_FLAG_DRILL_YARD_DESIGN_v0.1.md;
    // ArtSource/PawnRush/FlagDrillYard/flag_drill_yard_layout.py.
    //
    //   the barracks gate (0) -> 1 north across the parade ground between the marching drill blocks -> 2 north on the ground
    //   through the mast forest over the halyards -> the tower yard -> 3 up the net tower's two nets (4.2, 8.4) beside the
    //   recruits' squads -> 4 south along the west gallery behind the colours (9 -> 10) -> 5 east over the forest on the
    //   crossbar bridge (10.5) -> north along the band's gallery (11) -> 6 up onto the reviewing stand (12) and through the
    //   officers' sabre arches (the catch-up stretch) -> the terrace to the exit.
    //
    // Section frame: x east, y up, z north, metres; entry (0, 0, 0) at the barracks gate, exit (0, StandY, ExitZ) at the
    // terrace's north edge. The clocked devices are pure functions of the obstacle clock (FlagDrillYardMovers); the sabre
    // arches are state (FlagDrillYardArches). Colour says what a face is for (RoyalClockTowerLook): orange = held and
    // climbed, slate = cannot be held, violet = moves and carries, green = a place to stand, blue = a way down, red = a
    // warning, grey = floor; people, flags and props are pictures with no collider.
    //
    // R1070 grey-box choices on v0.1: the barracks wings at the parade's ends run 10 m deep (x 40 .. 50) so the drill columns
    // march out of sight into them; the gallery's walk meets the net tower's upper landing by a ramp on the tower's west half
    // only (x -25.8 .. -21.4), a rail along the rest of its north edge; the band's gallery climbs to the stand by a ramp
    // z 100 -> 106.5 (8.7 degrees) onto a platform beside the stand's forecourt.
    public static partial class FlagDrillYardBuilder
    {
        // ------------------------------------------------------------------ the levels
        public const float NetY1 = 4.2f, NetY2 = 8.4f, GalNY = 9f, GalSY = 10f, BridgeY = 10.5f, SafetyY = 7f, EastY = 11f, StandY = 12f;
        public const float ExitZ = 136f, Wall = .5f, Parapet = 1.2f, Rail = .2f;

        // ------------------------------------------------------------------ the gate and the parade ground (①)
        public const float RoomX = 40f, WingX = 50f, GateHalf = 6f, GateZ1 = 6f, BarracksH = 8f, ArcadeX = 36f, ArcadeRoof = 4.5f;
        public const float ParadeZ0 = 6f, ParadeZ1 = 30f, FillZ0 = 30f, TargetsX1 = -18f, TargetsZ1 = 44f, BandX0 = 18f, BandZ1 = 46f, FillTop = 2.5f;
        public static readonly Vector2 Instructor = new Vector2(-35.2f, 18f);   // on the barracks balcony over the middle lane
        public const float BalconyY = 4.5f;

        // ------------------------------------------------------------------ the mast forest (②)
        public const float ForestX = 18f, ForestZ0 = 34f, ForestZ1 = 94f, LockerX = 12f, LockerH = 2.2f;
        public static readonly float[] MastX = { -12f, -6f, 6f, 12f };
        public static readonly float[] MastZ = { 40f, 50f, 60f, 70f, 80f, 90f };
        public const float MastR = .35f, MastH = 16f;

        // ------------------------------------------------------------------ the net tower and its yard (③)
        public const float TowerX0 = -27f, TowerX1 = -15f, TowerMidX = -19f, TowerZ0 = 94f, TowerZ1 = 104f, NetZ0 = 95f, NetZ1 = 103f;
        public const float TowerRampZ = 96.5f, TowerRampX1 = -21.4f, YardX0 = -27f, YardX1 = 18f, YardZ1 = 106f;

        // ------------------------------------------------------------------ the west gallery (④)
        public const float WestX0 = -26f, WestX1 = -18f, WestZ0 = 44f, StoreZ1 = 48f, WalkX0 = WestX0 + Rail, WalkX1 = WestX1 - Rail;

        // ------------------------------------------------------------------ the crossbar bridge and its safety nets (⑤)
        public const float BridgeX = 18f, BridgeZ0 = 48f, BridgeZ1 = 52f, BridgeMastZ = 50f, NetOut = 4f, DeckT = .5f, Hole = .4f;
        public static readonly float[] FixedX0 = { -18f, -10f, -4f, 8f, 14f }, FixedX1 = { -14f, -8f, 4f, 10f, 18f };
        public static readonly float[] LadderX = { -16f, -9f, 3f, 9f };    // each bar's ladder: on the fixed deck just west of it
        public static readonly float[] NetSplitX = { -10f, -4f, 8f };       // the safety nets' walls between the bars' stretches
        public const float GalRampX = -21f, EastRampX = 22f;

        // ------------------------------------------------------------------ the band's gallery
        public const float EastX0 = 18f, EastX1 = 26f, EastZ0 = 46f, EastWalkZ0 = 54f, EastRampZ0 = 100f, EastRampZ1 = 106.5f, EastLandZ1 = 110f;

        // ------------------------------------------------------------------ the reviewing stand (⑥) and the terrace
        public const float StandX = 18f, StandZ0 = 106f, ForeZ1 = 109f, StandZ1 = 128f, AisleX = 7f, Balustrade = 2.4f;   // R1081: aisle 10 -> 14 m (concept sheet FD_C3 v2)
        public const float TerraceX = 12f, ExitHalf = 6f, GuardH = 2.3f;
        public static readonly Vector2 KingsPole = new Vector2(-10f, 132f);
        public const float KingsPoleR = 1.2f, KingsPoleH = 24f;

        // ------------------------------------------------------------------ materials (pictures; the faces use Look's)
        static Material Sand => Arena.Lit("M_DrillSand", Arena.Hex("#D9C08E"), 0f, .95f);
        static Material Stone => Arena.Lit("M_DrillStone", Arena.Hex("#CFC4AE"), 0f, .8f);
        static Material Wood => Arena.Lit("M_DrillWood", Arena.Hex("#9B6B3E"), 0f, .8f);
        static Material Figure => Arena.Lit("M_DrillFigure", Arena.Hex("#C9A77A"), 0f, .85f);
        static Material Coat => Arena.Lit("M_DrillCoat", Arena.Hex("#2B3A67"), 0f, .7f);
        static Material Bearskin => Arena.Lit("M_DrillBearskin", Arena.Hex("#1E1B1A"), 0f, .95f);
        static Material Cloth => Arena.Lit("M_DrillCloth", Arena.Hex("#F2EDE0"), 0f, .85f);
        static Material Colours => Arena.Lit("M_DrillColours", Arena.Hex("#24408F"), 0f, .8f);
        static Material Rope => Arena.Lit("M_DrillRope", Arena.Hex("#B8925A"), 0f, .9f);
        static Material Mesh => Arena.Lit("M_DrillNetMesh", Arena.Hex("#5A4632"), 0f, .9f);
        static Material Shadow => Arena.Lit("M_DrillShadow", Arena.Hex("#24201D"), 0f, .9f);
        static Material Gold => Arena.Lit("M_DrillGold", Arena.Hex("#C9972E"), .1f, .45f);
        static Material Steel => Arena.Lit("M_DrillSteel", Arena.Hex("#C8CCD2"), .6f, .6f);
        static Material Arrow => Arena.Lit("M_DrillArrow", Arena.Hex("#FFD45A"), .7f, .5f);
        static Material Iron => YardKit.Iron;

        public static void Build(FlagDrillYardSection yard)
        {
            var root = yard.transform;
            var old = root.Find(FlagDrillYardSection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(FlagDrillYardSection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var b = new CourseBuilder(Look.Kit, content.transform);

            Barracks(b);
            Parade(b);
            Forest(b);
            TowerYard(b);
            NetTower(b);
            WestGallery(b);
            Bridge(b);
            EastGallery(b);
            Stand(b);
            DrillBlocks(b);
            HalyardRows(b);
            ColourMarch(b);
            Crossbars(b);
            SabreRows(b);
            TheWay(b);
            Course(b);

            yard.GetComponent<PawnRushSection>().Describe(FlagDrillYardSection.Id, FlagDrillYardSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, FlagDrillYardSection.Entry, FlagDrillYardSection.Exit, 0f, Beats());
            content.SetActive(true);   // the movers wake here with their pose on the clock
            if (Application.isPlaying) content.AddComponent<FlagDrillYardDressing>();   // 12-12: the models over the grey box
            if (Application.isPlaying) content.AddComponent<CameraShells>();   // 12-16: the models as walls for the follow camera only
        }

        // The west gallery's walk: 9 m at its north end (z 94), 10 m from z 50 on south.
        public static float GalY(float z) => z <= 50f ? GalSY : GalNY + (T.GalleryIn - z) / (T.GalleryIn - 50f) * (GalSY - GalNY);

        // ------------------------------------------------------------------ helpers

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static Transform Root(CourseBuilder b, string name, Vector3 at)
        {
            var t = b.Group(name);
            t.localPosition = at;
            return t;
        }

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

        // A building's mass whose top is walked on: slate sides, a grey top.
        static GameObject Mass(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var go = Block(b, name, x0, x1, y0, y1, z0, z1);
            go.AddComponent<CourseFloor>();
            YardKit.Span(b.parent, name + " top", V(x0, y1 - .01f, z0), V(x1, y1 + .005f, z1), Look.Floor, YardKit.Solid.None);
            return go;
        }

        // A plain ground floor (grey, its 1 m edge only under ground or against a wall).
        static GameObject Ground(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top)
        {
            var go = YardKit.Span(b.parent, name, V(x0, top - 1f, z0), V(x1, top, z1), Look.Floor, YardKit.Solid.Solid);
            go.AddComponent<CourseFloor>();
            return go;
        }

        static GameObject Picture(Transform parent, string name, Vector3 centre, Vector3 size, Material material, Quaternion? turn = null) =>
            YardKit.Box(parent, name, centre, size, material, YardKit.Solid.None, turn);

        // A standing figure (a recruit, a hoister, an officer): a body and a head, pictures.
        static Transform Person(Transform parent, string name, Vector3 feet, Material body, Material head = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = feet;
            YardKit.Cylinder(t, name + " body", V(0f, .65f, 0f), Vector3.up, .5f, 1.3f, body, YardKit.Solid.None);
            YardKit.Ball(t, name + " head", V(0f, 1.5f, 0f), .38f, head != null ? head : Figure, YardKit.Solid.None);
            return t;
        }

        // A guard: a navy coat and a bearskin (pictures).
        static Transform Guard(Transform parent, string name, Vector3 feet)
        {
            var t = Person(parent, name, feet, Coat);
            YardKit.Cylinder(t, name + " bearskin", V(0f, 1.95f, 0f), Vector3.up, .46f, .7f, Bearskin, YardKit.Solid.None);
            return t;
        }

        // A flagpole's flag: a cloth on a pivot (raised or lowered by the devices).
        static Renderer FlagCloth(Transform pivot, string name, float width, float height, Material material, float side = 1f) =>
            YardKit.Box(pivot, name, V(side * (width * .5f + .05f), 0f, 0f), V(width, height, .04f), material, YardKit.Solid.None).GetComponent<Renderer>();

        // ------------------------------------------------------------------ the barracks and the gate

        static void Barracks(CourseBuilder b)
        {
            Ground(b, "FDY gate passage", -GateHalf, GateHalf, -2f, GateZ1, 0f);
            // The barracks' south range either side of the gate passage, the gate's arch over it.
            Block(b, "FDY barracks W", -RoomX, -GateHalf, 0f, BarracksH, 0f, GateZ1);
            Block(b, "FDY barracks E", GateHalf, RoomX, 0f, BarracksH, 0f, GateZ1);
            Picture(b.parent, "FDY gate arch", V(0f, 6.6f, GateZ1 - .6f), V(2f * GateHalf + 1f, 1.2f, 1.2f), Stone);
            foreach (float s in new[] { -1f, 1f })
                Picture(b.parent, "FDY gate post", V(s * (GateHalf + .3f), 3.3f, GateZ1 - .6f), V(.6f, 6.6f, 1.2f), Stone);
            Picture(b.parent, "FDY gate banner", V(-3.6f, 4f, GateZ1 + .03f), V(1.4f, 3f, .04f), Colours);
            Picture(b.parent, "FDY gate banner", V(3.6f, 4f, GateZ1 + .03f), V(1.4f, 3f, .04f), Colours);

            // The wings at the parade's ends (the drill columns march into their arcades and out of sight): the arcade's
            // pillars between the lanes, its roof, the upper storey, the wing behind.
            foreach (float s in new[] { -1f, 1f })
            {
                string side = s < 0f ? " W" : " E";
                float face = s * ArcadeX, back = s * RoomX, far = s * WingX;
                Block(b, "FDY barracks wing" + side, Mathf.Min(back, far), Mathf.Max(back, far), 0f, BarracksH, ParadeZ0, ParadeZ1);
                Block(b, "FDY arcade upper storey" + side, Mathf.Min(face, back), Mathf.Max(face, back), ArcadeRoof, BarracksH, ParadeZ0, ParadeZ1);
                foreach (float z in new[] { 9f, 15f, 21f, 27f })
                    Block(b, "FDY arcade pillar" + side, face - .3f, face + .3f, 0f, ArcadeRoof, z - .3f, z + .3f);
                Block(b, "FDY arcade end" + side, Mathf.Min(face, back), Mathf.Max(face, back), 0f, ArcadeRoof, ParadeZ0, ParadeZ0 + .5f);
                Block(b, "FDY arcade end" + side, Mathf.Min(face, back), Mathf.Max(face, back), 0f, ArcadeRoof, ParadeZ1 - .5f, ParadeZ1);
                foreach (float z in T.LanesZ)
                    Picture(b.parent, "FDY arcade doorway" + side, V(back - s * .02f, 1.4f, z), V(.04f, 2.8f, 4.4f), Shadow);
            }
            // The instructor's balcony over the middle lane on the west wing (no collider: it is out of reach).
            Picture(b.parent, "FDY instructor's balcony", V(Instructor.x - .4f, BalconyY - .15f, Instructor.y), V(1.8f, .3f, 2.6f), Stone);
            Picture(b.parent, "FDY balcony rail", V(Instructor.x + .45f, BalconyY + .5f, Instructor.y), V(.1f, 1f, 2.6f), Stone);
        }

        // ------------------------------------------------------------------ ① the parade ground

        static void Parade(CourseBuilder b)
        {
            Ground(b, "FDY parade ground", -ArcadeX, ArcadeX, GateZ1, ForestZ0, 0f);
            Ground(b, "FDY arcade floor W", -RoomX, -ArcadeX, ParadeZ0, ParadeZ1, 0f);
            Ground(b, "FDY arcade floor E", ArcadeX, RoomX, ParadeZ0, ParadeZ1, 0f);
            Picture(b.parent, "FDY parade sand", V(0f, .005f, (ParadeZ0 + ParadeZ1) * .5f), V(2f * ArcadeX, .01f, ParadeZ1 - ParadeZ0), Sand);
            // The lanes' white lines (the columns' tracks) on the sand.
            foreach (float z in T.LanesZ)
                foreach (float s in new[] { -1f, 1f })
                    Picture(b.parent, "FDY lane line", V(0f, .012f, z + s * (T.Block * .5f + .15f)), V(2f * ArcadeX, .01f, .08f), Cloth);
            // The fillers either side of the forest's mouth: the butts and weapon racks (west), the band's drum and trumpet
            // platform (east); 2.5 m, not held.
            Mass(b, "FDY butts and racks", -RoomX, TargetsX1, 0f, FillTop, FillZ0, TargetsZ1);
            Mass(b, "FDY band platform", BandX0, RoomX, 0f, FillTop, FillZ0, BandZ1);
            foreach (float x in new[] { -36f, -31f, -26f })
            {
                YardKit.Cylinder(b.parent, "FDY butt", V(x, FillTop + 1f, 42.5f), Vector3.forward, 1.8f, .3f, Cloth, YardKit.Solid.None);
                YardKit.Cylinder(b.parent, "FDY butt ring", V(x, FillTop + 1f, 42.3f), Vector3.forward, .7f, .1f, Look.Comb, YardKit.Solid.None);
            }
            Picture(b.parent, "FDY weapon rack", V(-22f, FillTop + .7f, 33f), V(5f, 1.4f, .3f), Wood);
            foreach (float x in new[] { 24f, 28f, 32f, 36f })
            {
                YardKit.Cylinder(b.parent, "FDY drum", V(x, FillTop + .4f, 38f), Vector3.up, 1.1f, .8f, Look.Comb, YardKit.Solid.None);
                Person(b.parent, "FDY drummer", V(x, FillTop, 39.4f), Coat);
            }
        }

        // ------------------------------------------------------------------ ② the mast forest

        static void Forest(CourseBuilder b)
        {
            Ground(b, "FDY forest floor", -ForestX, ForestX, ForestZ0, ForestZ1, 0f);
            Picture(b.parent, "FDY forest gravel", V(0f, .004f, (ForestZ0 + ForestZ1) * .5f), V(2f * LockerX, .01f, ForestZ1 - ForestZ0), Stone);
            // The 24 masts: planed poles, not held (no climbing a pole to the bridge); a gilt finial each.
            foreach (float z in MastZ)
                foreach (float x in MastX)
                {
                    YardKit.Cylinder(b.parent, "FDY mast", V(x, MastH * .5f, z), Vector3.up, 2f * MastR, MastH, Look.NoClimb, YardKit.Solid.NoClimb);
                    YardKit.Ball(b.parent, "FDY mast finial", V(x, MastH + .25f, z), .5f, Gold, YardKit.Solid.None);
                }
            // The flag lockers' rail along each side (2.2 m, not held): the hoist crews' lanes behind it are out of the way.
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * LockerX;
                Block(b, "FDY flag locker rail", x - .15f, x + .15f, 0f, LockerH, ForestZ0, ForestZ1);
                Block(b, "FDY crew lane end", Mathf.Min(x, s * ForestX), Mathf.Max(x, s * ForestX), 0f, LockerH, ForestZ0, ForestZ0 + .3f);
                Block(b, "FDY crew lane end", Mathf.Min(x, s * ForestX), Mathf.Max(x, s * ForestX), 0f, LockerH, ForestZ1 - .3f, ForestZ1);
                for (float z = ForestZ0 + 3f; z < ForestZ1 - 2f; z += 5f)
                    Picture(b.parent, "FDY flag locker", V(x + s * .9f, .6f, z), V(1.4f, 1.2f, 2.2f), Wood);
            }
        }

        // ------------------------------------------------------------------ the tower yard

        static void TowerYard(CourseBuilder b)
        {
            Ground(b, "FDY tower yard", YardX0, YardX1, ForestZ1, YardZ1, 0f);
            // Its open west end past the tower's back (a low wall: nobody walks off the high yard).
            Block(b, "FDY tower yard wall W", YardX0 - .5f, YardX0, 0f, Parapet, TowerZ1, YardZ1);
            Picture(b.parent, "FDY recruits waiting", V(-8f, .45f, 104.5f), V(4f, .9f, 1f), Wood);
            Person(b.parent, "FDY drill sergeant", V(-12f, 0f, 104f), Coat);
        }

        // ------------------------------------------------------------------ ③ the net tower

        static void NetTower(CourseBuilder b)
        {
            // The two landings (planked sides, not held): the lower one (4.2) east, the upper one (8.4) west.
            Mass(b, "FDY net tower lower landing", TowerMidX, TowerX1, 0f, NetY1, TowerZ0, TowerZ1);
            Mass(b, "FDY net tower upper landing", TowerX0, TowerMidX, 0f, NetY2, TowerZ0, TowerZ1);
            // The nets on their east faces (climbed, 5 cm proud of the planks so the climb holds them to the top), three
            // columns each, thick ropes between the columns, a mesh drawn on them.
            NetFace(b, "FDY net 1", TowerX1, 0f, NetY1);
            NetFace(b, "FDY net 2", TowerMidX, NetY1, NetY2);
            // The lower landing's rails: south and north, and the east edge beside the net.
            Block(b, "FDY lower landing rail S", TowerMidX, TowerX1, NetY1, NetY1 + Parapet, TowerZ0, TowerZ0 + Rail);
            Block(b, "FDY lower landing rail N", TowerMidX, TowerX1, NetY1, NetY1 + Parapet, TowerZ1 - Rail, TowerZ1);
            Block(b, "FDY lower landing rail E", TowerX1 - Rail, TowerX1, NetY1, NetY1 + Parapet, TowerZ0, NetZ0);
            Block(b, "FDY lower landing rail E", TowerX1 - Rail, TowerX1, NetY1, NetY1 + Parapet, NetZ1, TowerZ1);
            // The upper landing's rails: west, north, the east edge beside the net, the south edge west of the gallery.
            Block(b, "FDY upper landing rail W", TowerX0, TowerX0 + Rail, NetY2, NetY2 + Parapet, TowerZ0, TowerZ1);
            Block(b, "FDY upper landing rail N", TowerX0, TowerMidX, NetY2, NetY2 + Parapet, TowerZ1 - Rail, TowerZ1);
            Block(b, "FDY upper landing rail E", TowerMidX - Rail, TowerMidX, NetY2, NetY2 + Parapet, TowerZ0, NetZ0);
            Block(b, "FDY upper landing rail E", TowerMidX - Rail, TowerMidX, NetY2, NetY2 + Parapet, NetZ1, TowerZ1);
            Block(b, "FDY upper landing rail S", TowerX0, WestX0, NetY2, NetY2 + Parapet, TowerZ0, TowerZ0 + Rail);
            // The colour room at the upper landing's back (the colours come out of its door), and the ramp up to the gallery's
            // walk on the landing's west half.
            Block(b, "FDY colour room", TowerX0 + Rail, -23.5f, NetY2, NetY2 + 3.2f, 99.5f, TowerZ1 - Rail);
            Picture(b.parent, "FDY colour room door", V(-25.2f, NetY2 + 1.2f, 99.47f), V(1.6f, 2.4f, .04f), Shadow);
            Picture(b.parent, "FDY colour room crest", V(-25.2f, NetY2 + 2.75f, 99.46f), V(1f, .7f, .04f), Gold);
            var ramp = b.Slope("FDY ramp up to the west gallery", WalkX0, TowerRampX1, TowerRampZ, TowerZ0, NetY2, GalNY, 1f, 0f, Look.Floor, true);
            ramp.AddComponent<CourseFloor>().sloped = true;
            b.SlopeBetween("FDY ramp rail E", V(TowerRampX1 + .1f, NetY2, TowerRampZ), V(TowerRampX1 + .1f, GalNY, TowerZ0), .2f, 0f, Parapet, Look.NoClimb, true);
            // The drill sergeant's whistle stand at the tower's foot (a picture).
            Person(b.parent, "FDY net instructor", V(-13.2f, 0f, 104.4f), Coat);
        }

        // A net on the east face (x) of a landing, foot0..top: the climbed face, its mesh and the column ropes.
        static void NetFace(CourseBuilder b, string name, float x, float foot, float top)
        {
            YardKit.Span(b.parent, name, V(x - .2f, foot, NetZ0), V(x + .05f, top, NetZ1), Look.Climb, YardKit.Solid.Solid);
            float w = (NetZ1 - NetZ0) / T.NetCols;
            for (int c = 1; c < T.NetCols; c++)
                YardKit.Cylinder(b.parent, name + " column rope", V(x + .1f, (foot + top) * .5f, NetZ0 + c * w), Vector3.up, .14f, top - foot, Rope, YardKit.Solid.None);
            for (float y = foot + .5f; y < top; y += .6f)
                Picture(b.parent, name + " mesh", V(x + .065f, y, (NetZ0 + NetZ1) * .5f), V(.02f, .04f, NetZ1 - NetZ0), Mesh);
            for (float z = NetZ0 + .3f; z < NetZ1; z += .6f)
                Picture(b.parent, name + " mesh", V(x + .065f, (foot + top) * .5f, z), V(.02f, top - foot, .04f), Mesh);
            Picture(b.parent, name + " top beam", V(x - .1f, top + .1f, (NetZ0 + NetZ1) * .5f), V(.3f, .2f, NetZ1 - NetZ0 + .4f), Wood);
        }

        // ------------------------------------------------------------------ ④ the west gallery

        static void WestGallery(CourseBuilder b)
        {
            // The stone gallery (its walls not held) and its walk: 9 m at the tower, rising to 10 m at z 50, flat on south.
            Block(b, "FDY west gallery", WestX0, WestX1, 0f, GalNY, StoreZ1, T.GalleryIn);
            var walk = b.Slope("FDY west gallery walk", WalkX0, WalkX1, T.GalleryIn, 50f, GalNY, GalSY, 1f, 0f, Look.Floor, true);
            walk.AddComponent<CourseFloor>().sloped = true;
            Deck(b, "FDY west gallery walk south end", WalkX0, WalkX1, StoreZ1, 50f, GalSY, 1f);
            // The parapets (1.2 m over the walk, not held); the east one open at the bridge's mouth (z 48 .. 52).
            Parapets(b, "FDY west gallery parapet W", WestX0 + Rail * .5f, StoreZ1, T.GalleryIn);
            Parapets(b, "FDY west gallery parapet E", WestX1 - Rail * .5f, BridgeZ1, T.GalleryIn);
            Block(b, "FDY west gallery rail N", TowerRampX1 + .2f, WestX1, GalNY, GalNY + Parapet, T.GalleryIn - Rail, T.GalleryIn);
            // The colour store's house at the south end: the colours go in at its door and down to the store.
            Block(b, "FDY colour store", WestX0, WestX1, 0f, GalSY + 3f, WestZ0, StoreZ1);
            Picture(b.parent, "FDY colour store door", V(T.ColourX, GalSY + 1.3f, StoreZ1 + .03f), V(2.6f, 2.6f, .04f), Shadow);
            Picture(b.parent, "FDY colour store crest", V(T.ColourX, GalSY + 2.9f, StoreZ1 + .04f), V(1.2f, .8f, .04f), Gold);
            // Banners on the gallery's outer wall (pictures).
            for (float z = 56f; z < 92f; z += 9f)
                Picture(b.parent, "FDY gallery banner", V(WestX1 + .03f, GalY(z) - 3f, z), V(.04f, 4f, 1.6f), Colours);
        }

        // A parapet along x on the gallery's walk, z0..z1, following its slope.
        static void Parapets(CourseBuilder b, string name, float x, float z0, float z1)
        {
            float a = Mathf.Max(z0, 50f);
            if (z0 < 50f) Block(b, name, x - Rail * .5f, x + Rail * .5f, GalSY - .2f, GalSY + Parapet, z0, 50f);
            b.SlopeBetween(name, V(x, GalY(a), a), V(x, GalY(z1), z1), Rail, .4f, Parapet, Look.NoClimb, true);
        }

        // ------------------------------------------------------------------ ⑤ the crossbar bridge and the safety nets

        static void Bridge(CourseBuilder b)
        {
            // The fixed deck between the crossbars (CantingBar, FlagDrillYardBuilder.Devices), railed but where each bar's
            // ladder tops out.
            for (int i = 0; i < FixedX0.Length; i++)
            {
                float x0 = FixedX0[i], x1 = FixedX1[i];
                Deck(b, "FDY bridge fixed deck", x0, x1, BridgeZ0, BridgeZ1, BridgeY, DeckT);
                foreach (float z in new[] { BridgeZ0, BridgeZ1 - Rail })
                {
                    float from = x0;
                    foreach (float lx in LadderX)
                        if (lx > x0 && lx < x1)
                        {
                            if (lx - .5f > from) Block(b, "FDY bridge rail", from, lx - .5f, BridgeY, BridgeY + Parapet, z, z + Rail);
                            from = lx + .5f;
                        }
                    if (x1 > from) Block(b, "FDY bridge rail", from, x1, BridgeY, BridgeY + Parapet, z, z + Rail);
                }
            }
            // The ramps at its ends: up from the gallery's walk (10 -> 10.5) and up onto the band's gallery (10.5 -> 11).
            b.RampX("FDY bridge ramp W", BridgeZ0, BridgeZ1, GalRampX, -BridgeX, GalSY, BridgeY, 1f);

            // The safety nets 3.5 m under the deck, 4 m out either side: walled round (1.2 m, not held), split by walls
            // between the bars' stretches so each stretch's ladder is its own.
            foreach (float s in new[] { -1f, 1f })
            {
                float z0 = s < 0f ? BridgeZ0 - NetOut : BridgeZ1, z1 = s < 0f ? BridgeZ0 : BridgeZ1 + NetOut, outer = s < 0f ? z0 : z1 - Rail;
                string side = s < 0f ? " S" : " N";
                Deck(b, "FDY safety net" + side, -BridgeX, BridgeX, z0, z1, SafetyY, .3f);
                for (float z = z0 + .4f; z < z1; z += .6f)
                    Picture(b.parent, "FDY safety net mesh", V(0f, SafetyY + .01f, z), V(2f * BridgeX, .01f, .04f), Mesh);
                for (float x = -BridgeX + .4f; x < BridgeX; x += .6f)
                    Picture(b.parent, "FDY safety net mesh", V(x, SafetyY + .012f, (z0 + z1) * .5f), V(.04f, .01f, z1 - z0), Mesh);
                Block(b, "FDY safety net rim" + side, -BridgeX - Rail, BridgeX + Rail, SafetyY, SafetyY + Parapet, outer, outer + Rail);
                Block(b, "FDY safety net rim W" + side, -BridgeX - Rail, -BridgeX, SafetyY, SafetyY + Parapet, z0, z1);
                Block(b, "FDY safety net rim E" + side, BridgeX, BridgeX + Rail, SafetyY, SafetyY + Parapet, z0, z1);
                foreach (float x in NetSplitX)
                    Block(b, "FDY safety net wall" + side, x - .1f, x + .1f, SafetyY, SafetyY + Parapet, z0, z1);
                // Each bar's ladder from the net up the fixed deck's side (held; 5 cm proud of the deck).
                foreach (float lx in LadderX)
                {
                    float f0 = s < 0f ? BridgeZ0 - .05f : BridgeZ1 - .2f, f1 = s < 0f ? BridgeZ0 + .2f : BridgeZ1 + .05f;
                    YardKit.Span(b.parent, "FDY bridge ladder" + side, V(lx - .5f, SafetyY, f0), V(lx + .5f, BridgeY, f1), Look.Climb, YardKit.Solid.Solid);
                }
            }
        }

        // ------------------------------------------------------------------ the band's gallery

        static void EastGallery(CourseBuilder b)
        {
            // Where the bridge lands: the ramp up onto the walk (6.4 degrees), the walk's floor beside it.
            Block(b, "FDY east gallery under the bridge ramp", EastX0, EastRampX, 0f, BridgeY - 1f, EastZ0, EastWalkZ0);
            b.RampX("FDY bridge ramp E", EastZ0 + Rail, EastWalkZ0, BridgeX, EastRampX, BridgeY, EastY, 1f);
            Mass(b, "FDY east gallery bridge landing", EastRampX, EastX1, 0f, EastY, EastZ0, EastWalkZ0);
            // The gallery (its walls not held) and its walk, the ramp up to the stand's level and the platform beside the
            // stand's forecourt.
            Mass(b, "FDY east gallery", EastX0, EastX1, 0f, EastY, EastWalkZ0, EastRampZ0);
            Block(b, "FDY east gallery under the stand ramp", EastX0, EastX1, 0f, EastY - 1f, EastRampZ0, EastRampZ1);
            b.Ramp("FDY east gallery ramp up to the stand", EastX0 + Rail, EastX1 - Rail, EastRampZ0, EastRampZ1, EastY, StandY, 1f);
            Mass(b, "FDY stand platform", EastX0, EastX1, 0f, StandY, EastRampZ1, EastLandZ1);
            // Parapets (1.2 m, not held): the south end, the west side but the bridge's mouth, the east side, the ramp's sides.
            Block(b, "FDY east gallery parapet S", EastX0, EastX1, BridgeY, EastY + Parapet, EastZ0, EastZ0 + Rail);
            Block(b, "FDY east gallery parapet W", EastX0, EastX0 + Rail, BridgeY, BridgeY + Parapet, EastZ0, BridgeZ0);
            Block(b, "FDY east gallery parapet W", EastX0, EastX0 + Rail, BridgeY, EastY + Parapet, BridgeZ1, EastRampZ0);
            Block(b, "FDY east gallery parapet E", EastX1 - Rail, EastX1, EastY, EastY + Parapet, EastZ0, EastRampZ0);
            foreach (float x in new[] { EastX0 + Rail * .5f, EastX1 - Rail * .5f })
                b.SlopeBetween("FDY stand ramp parapet", V(x, EastY, EastRampZ0), V(x, StandY, EastRampZ1), Rail, .4f, Parapet, Look.NoClimb, true);
            Block(b, "FDY stand platform parapet E", EastX1 - Rail, EastX1, StandY, StandY + Parapet, EastRampZ1, EastLandZ1);
            Block(b, "FDY stand platform parapet N", EastX0, EastX1, StandY, StandY + Parapet, EastLandZ1 - Rail, EastLandZ1);
            // The band along the gallery's outer side (pictures): drums and trumpets.
            for (float z = 60f; z < 98f; z += 6f)
            {
                Person(b.parent, "FDY bandsman", V(25f, EastY, z), Coat);
                Picture(b.parent, "FDY bandsman's drum", V(24.55f, EastY + .9f, z), V(.35f, .5f, .5f), Look.Comb);
            }
        }

        // ------------------------------------------------------------------ ⑥ the reviewing stand and the terrace

        static void Stand(CourseBuilder b)
        {
            Mass(b, "FDY reviewing stand", -StandX, StandX, 0f, StandY, StandZ0, StandZ1);
            Mass(b, "FDY terrace", -TerraceX, TerraceX, 0f, StandY, StandZ1, ExitZ);
            // The forecourt's rails: south, west, and east south of the platform.
            Block(b, "FDY stand rail S", -StandX, StandX, StandY, StandY + Parapet, StandZ0, StandZ0 + Rail);
            Block(b, "FDY stand rail W", -StandX, -StandX + Rail, StandY, StandY + Parapet, StandZ0, ForeZ1);
            Block(b, "FDY stand rail E", StandX - Rail, StandX, StandY, StandY + Parapet, StandZ0, EastRampZ1);
            // The officers' seats either side of the aisle: behind a 2.4 m balustrade (not held), seats and officers on top.
            foreach (float s in new[] { -1f, 1f })
            {
                float x0 = s < 0f ? -StandX : AisleX, x1 = s < 0f ? -AisleX : StandX;
                Block(b, "FDY officers' seats" + (s < 0f ? " W" : " E"), x0, x1, StandY, StandY + Balustrade, ForeZ1, StandZ1);
                Picture(b.parent, "FDY seats' cloth", V((x0 + x1) * .5f, StandY + Balustrade + .01f, (ForeZ1 + StandZ1) * .5f), V(x1 - x0, .02f, StandZ1 - ForeZ1), Colours);
                for (float z = ForeZ1 + 2f; z < StandZ1 - 1f; z += 3.5f)
                    Person(b.parent, "FDY seated officer", V(s * (AisleX + 2.2f), StandY + Balustrade, z), Coat);
            }
            // The terrace's rails and the exit's arch; the king's flagpole beside the way out.
            Block(b, "FDY terrace rail W", -TerraceX, -TerraceX + Rail, StandY, StandY + Parapet, StandZ1, ExitZ);
            Block(b, "FDY terrace rail E", TerraceX - Rail, TerraceX, StandY, StandY + Parapet, StandZ1, ExitZ);
            Block(b, "FDY terrace rail N", -TerraceX, -ExitHalf, StandY, StandY + Parapet, ExitZ - Rail, ExitZ);
            Block(b, "FDY terrace rail N", ExitHalf, TerraceX, StandY, StandY + Parapet, ExitZ - Rail, ExitZ);
            foreach (float s in new[] { -1f, 1f })
                Block(b, "FDY exit post", s * ExitHalf - .3f, s * ExitHalf + .3f, StandY, StandY + 4.5f, ExitZ - .6f, ExitZ);
            Picture(b.parent, "FDY exit arch", V(0f, StandY + 4.8f, ExitZ - .3f), V(2f * ExitHalf + .6f, .6f, .6f), Stone);
            YardKit.Cylinder(b.parent, "FDY king's flagpole", V(KingsPole.x, StandY + KingsPoleH * .5f, KingsPole.y), Vector3.up, 2f * KingsPoleR * .5f,
                             KingsPoleH, Look.NoClimb, YardKit.Solid.NoClimb);
            Block(b, "FDY king's flagpole foot", KingsPole.x - KingsPoleR, KingsPole.x + KingsPoleR, StandY, StandY + .8f, KingsPole.y - KingsPoleR, KingsPole.y + KingsPoleR);
            Picture(b.parent, "FDY king's standard", V(KingsPole.x + 3.2f, StandY + KingsPoleH - 2.4f, KingsPole.y), V(6f, 3.6f, .06f), Colours);
            Picture(b.parent, "FDY king's standard crest", V(KingsPole.x + 3.2f, StandY + KingsPoleH - 2.4f, KingsPole.y - .05f), V(1.6f, 1.6f, .04f), Gold);
            // The trumpeters by the exit (pictures).
            Person(b.parent, "FDY trumpeter", V(-4.5f, StandY, 134.5f), Coat);
            Person(b.parent, "FDY trumpeter", V(4.5f, StandY, 134.5f), Coat);
        }
    }
}
