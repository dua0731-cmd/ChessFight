using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush
{
    // The royal clock tower (왕실 시계탑, R1074 structure A, R1078 design v0.2, R1082 grey box), middle obstacle section 2-2:
    // the palace clock tower on the day the noon chime is tested. The pawn's own world, only the clock is big; the whole
    // tower ticks with one pendulum (RoyalClockTowerTimes). The way goes OVER the tower: in at the south door, up through it
    // in the order the clock's power runs, across the open bell-cote at the top and down the numerals of the great north
    // dial onto the bridge to the upper palace. (It replaces R775 - R781's tower of climbs and rides: "지금 너무 올라타기 만
    // 있어".) Design and the numbers' reasons: Docs/PawnRush/PAWN_RUSH_ROYAL_CLOCK_TOWER_DESIGN_v0.2.md;
    // ArtSource/PawnRush/RoyalClockTower/royal_clock_tower_layout.py. Where the grey box differs from v0.2 (the stairs as
    // 1 : 3 walking slopes, 1.2 m beams, the louvres climbed facing south onto a sill, the walls 0.5 m outside the floors,
    // the gate tower), the design doc's top section "회색 상자 (R1082)" says why; these constants are the reference.
    //
    //   the clock yard (0) -> the tower door -> 1 the pendulum pit: north along the east causeway, round the weight wall's
    //   end, south along the west one -> the stair in three flights (0 -> 3.75 -> 7.5 -> 10) -> 2 north along the three
    //   winding drums' backs over the weight shaft -> 2-3 up one of the oiler's two ladders onto the oil store's roof (13.5)
    //   -> the west wall stair (18.5) -> 3 the bell frame's beams, south then east, hanging from a beam's side through each
    //   ring -> 3-4 up the louvres onto the window's sill and a hop onto the top (22) -> 4 north over the noon chime
    //   hammers (the catch-up stretch) -> 5 out over the north wall and down the dial's numerals XII .. V ahead of the
    //   minute hand -> 6 the bridge's porch, the gate tower, the bridge (8) -> the exit.
    //
    // Section frame: x east, y up, z north (the way in), metres; the entry (0, 0, 0), the exit (0, 8, 74).
    // The clocked devices are pure functions of the obstacle clock (RoyalClockTowerMovers); the noon chime hammers are state
    // (RoyalClockTowerHammers). Colour says what a face is for (RoyalClockTowerLook): orange = held and climbed, slate =
    // cannot be held, violet = moves or carries, green = a place to stand, red = a warning, grey = floor; people, bells'
    // fittings and props are pictures with no collider (the bells themselves are brass and solid, and not held).
    public static partial class RoyalClockTowerBuilder
    {
        // ------------------------------------------------------------------ the levels
        public const float SandY = -1.5f, MachineY = 7.5f, DeckY = 10f, LoftY = 13.5f, BeamY = 18.5f, NetY = 19f, TopY = 22f, BridgeY = 8f;
        public const float ExitY = BridgeY, ExitZ = 74f, Rail = 1.2f, Wall = .5f, WallTop = 23.2f, Deep = -2.5f;

        // ------------------------------------------------------------------ the yard and the tower
        public const float X0 = -16f, X1 = 16f, Z0 = 18f, Z1 = 54f;
        public const float YardHalf = 14f, YardZ1 = 17.5f, GateHalf = 6f, YardWall = 4f, DoorX0 = 2f, DoorX1 = 6f, DoorH = 4f;

        // ------------------------------------------------------------------ the ground floor
        public const float PitZ0 = 24f, PitZ1 = 48f, CausewayX = 3f, CausewayHalf = .8f;
        public const float WeightWallHalf = .4f, WeightWallTop = 7f, SlotZ0 = 35.5f, SlotZ1 = 36.5f;

        // ------------------------------------------------------------------ the stair (three flights, 1 : 3)
        public const float FlightFootX = -14f, LandingAX0 = -2.75f, LandingAX1 = -WeightWallHalf, LandingAY = 3.75f;
        public const float Flight1Z1 = 20f, Flight2Z0 = 20.2f, Flight2Z1 = 22.2f;
        public const float P0X0 = -6.5f, P0X1 = -3.5f, P0Z1 = 20.2f;

        // ------------------------------------------------------------------ the machine room
        public const float ShaftX1 = -2f, P1X0 = -10f, P1X1 = -3f, P1Z0 = 51.4f, BearingHalf = .6f;
        public const float FloorSlotX = 1.2f, FloorSlotZ0 = 35.4f, FloorSlotZ1 = 36.6f;
        public const float StoreX1 = -10f, StoreZ0 = 44f, Ladder = .15f;
        public const float LoftStairX1 = -14.6f, LoftStairFootZ = 54f, LoftStairHeadZ = 39f, LoftHeadZ0 = 37.5f;

        // ------------------------------------------------------------------ the bell loft
        public const float BeamW = 1.2f, BeamDeep = 1f, FrameX0 = -14.6f, FrameX1 = -2.4f, FrameZ0 = 21.4f, FrameZ1 = 40.6f, TieX1 = 7.4f;
        public const float BellX = -8.5f, BellZ = 31f, BellD = 5f, BellMouth = 15.6f, BellHead = 20.6f;
        // (12-16) the great bell hammer's pivot stands this far west of the east beam's housing, on a bracket
        public const float HammerOut = .35f;
        public const float BracketX0 = 4.6f, BracketX1 = 7.4f, BracketZ1 = 21.6f;
        public const float LouvreX0 = 4f, LouvreX1 = 8f, SillZ0 = 16.5f, LouvreZ1 = 18.2f, TopGapZ1 = 19f;
        // The walked beams (x0, x1, z0, z1), the way's order: the west beam's three pieces going south, the south beam's two
        // going east, the tie beam's two. 1.2 m gaps between them (the scarfs).
        public static readonly Vector4[] Beams =
        {
            new Vector4(FrameX0, FrameX0 + BeamW, 34.2f, FrameZ1),
            new Vector4(FrameX0, FrameX0 + BeamW, 28.2f, 33f),
            new Vector4(FrameX0, FrameX0 + BeamW, FrameZ0, 27f),
            new Vector4(FrameX0 + BeamW, -9.1f, FrameZ0, FrameZ0 + BeamW),
            new Vector4(-7.9f, FrameX1, FrameZ0, FrameZ0 + BeamW),
            new Vector4(FrameX1, 1.4f, FrameZ0, FrameZ0 + BeamW),
            new Vector4(2.6f, TieX1, FrameZ0, FrameZ0 + BeamW),
        };

        // ------------------------------------------------------------------ the top
        public const float WalkZ1 = 23.5f, NorthWalkZ0 = 51.5f, WellHalf = 2f, RoofTop = 31f;

        // ------------------------------------------------------------------ the dial and the bridge
        public const float DialZ0 = Z1 + Wall, DialFace = .3f, LedgeZ1 = DialZ0 + 2f, LedgeHalf = 1f, LedgeThick = .6f, NoonHalf = 1f;
        public const float PorchX0 = -4.4f, PorchX1 = -2.4f, PorchZ1 = 58f, PorchEave = 10f, PorchRidge = 11.8f;
        public const float GateZ1 = 61f, GateTop = 16.5f, GateRidge = 21f, BridgeX0 = -4.4f, BridgeX1 = 4f;
        public const float PersonH = 1.8f;

        // ------------------------------------------------------------------ materials (pictures; the faces use Look's)
        static Material Wood => Arena.Lit("M_TowerWood", Arena.Hex("#9B6B3E"), 0f, .8f);
        static Material DarkWood => Arena.Lit("M_TowerDarkWood", Arena.Hex("#5E4026"), 0f, .8f);
        static Material Brass => Arena.Lit("M_TowerBrass", Arena.Hex("#C9A24A"), .6f, .35f);
        static Material Gold => Arena.Lit("M_TowerGold", Arena.Hex("#FFD45A"), .7f, .5f);
        static Material Sand => Arena.Lit("M_TowerSand", Arena.Hex("#CDB88A"), 0f, .95f);
        static Material Figure => Arena.Lit("M_TowerFigure", Arena.Hex("#D8C3A0"), 0f, .85f);
        static Material Apron => Arena.Lit("M_TowerApron", Arena.Hex("#4C5E7A"), 0f, .85f);
        static Material Net => Arena.Lit("M_TowerNet", Arena.Hex("#3E3A36"), 0f, .95f);
        static Material Rope => Arena.Lit("M_TowerRope", Arena.Hex("#B89A6A"), 0f, .9f);
        static Material Ink => Arena.Lit("M_TowerInk", Look.InkColor, 0f, .6f);
        static Material Carpet => Arena.Lit("M_TowerCarpet", Arena.Hex("#9E2B2B"), 0f, .9f);
        static Material Arrow => Gold;
        static Material Iron => YardKit.Iron;

        public static void Build(RoyalClockTowerSection tower)
        {
            var root = tower.transform;
            var old = root.Find(RoyalClockTowerSection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(RoyalClockTowerSection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var b = new CourseBuilder(Look.Kit, content.transform);

            Yard(b);
            Walls(b);
            GroundFloor(b);
            Stair(b);
            MachineRoom(b);
            OilStore(b);
            BellLoft(b);
            Top(b);
            Dial(b);
            Bridge(b);
            Pendulum(b);
            Drums(b);
            // (12-20, the user: "기물 연출은 안할거야 있는 거 다 빼" -> "장애물째 빼기") no oiler: his two ladders stay, free to climb
            Bell(b);
            Louvres(b);
            Hammers(b);
            Hand(b);
            TheWay(b);
            Course(b);

            tower.GetComponent<PawnRushSection>().Describe(RoyalClockTowerSection.Id, RoyalClockTowerSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, RoyalClockTowerSection.Entry, RoyalClockTowerSection.Exit, 0f, Beats());
            if (Application.isPlaying) content.AddComponent<RoyalClockTowerDressing>();   // R1098 (12-14): the Blender models over the graybox
            if (Application.isPlaying) content.AddComponent<CameraShells>();   // 12-16: the models as walls for the follow camera only
            if (Application.isPlaying) content.AddComponent<RoyalClockTowerSound>();   // 12-19: the devices' sounds (beat ① first)
            if (Application.isPlaying) content.AddComponent<RoyalClockTowerAmbience>();   // 12-19: the room tones and the going train (D)
            content.SetActive(true);   // the movers wake here with their pose on the clock
        }

        // ------------------------------------------------------------------ helpers

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // A face that cannot be held (slate), x0..x1, y0..y1, z0..z1.
        static GameObject Block(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
            YardKit.Span(b.parent, name, V(x0, y0, z0), V(x1, y1, z1), Look.NoClimb, YardKit.Solid.NoClimb);

        // The gate tower's top as the dressing draws it (z3_gate_tower, ct_z3_bridge.py: the slotted parapet standing 0.32 out
        // of the walls to 18.4 under a cap 0.45 out to 18.8, a gold finial on each corner, the slated pyramid from 18.25 to
        // its apex at 23.4 under a gold collar and the tall finial). Until 12-20 only two gable slabs (16.5 to the ridge at
        // 21) stood in it and the user went through the parapet ("시계탑 앞에 구조물이 통과돼 판정 넣어"): now every part
        // of it is solid, none held. The cap is still over a jump from II (17.4 + 0.87), the pyramid steeper than the slabs.
        public const float GateParapetTop = 18.4f, GateCapTop = 18.8f, GateRoofFoot = 18.25f, GateApex = 23.4f;
        static void GateTowerTop(CourseBuilder b)
        {
            const float x0 = -4.95f, x1 = 4.55f, z0 = PorchZ1, z1 = GateZ1;   // the dressed tower's outer faces
            const float ix0 = BridgeX0, ix1 = BridgeX1, iz0 = PorchZ1 + .3f, iz1 = GateZ1 - .3f;   // the walls' inner faces
            foreach (var (o, y0, y1, tag) in new[] { (.32f, GateTop, GateParapetTop, "parapet"), (.45f, GateParapetTop, GateCapTop, "cap") })
            {
                Block(b, "CT gate tower " + tag + " (west)", x0 - o, ix0, y0, y1, z0 - o, z1 + o);
                Block(b, "CT gate tower " + tag + " (east)", ix1, x1 + o, y0, y1, z0 - o, z1 + o);
                Block(b, "CT gate tower " + tag + " (south)", ix0, ix1, y0, y1, z0 - o, iz0);
                Block(b, "CT gate tower " + tag + " (north)", ix0, ix1, y0, y1, iz1, z1 + o);
            }
            // the corner finials (scale 0.75: a 0.93 m plinth, the bulb 0.72 wide, 1.32 m tall)
            foreach (float x in new[] { x0 + .2f, x1 - .2f })
                foreach (float z in new[] { z0 + .2f, z1 - .2f })
                {
                    Block(b, "CT gate tower finial", x - .46f, x + .46f, GateCapTop, GateCapTop + .23f, z - .46f, z + .46f);
                    Block(b, "CT gate tower finial", x - .36f, x + .36f, GateCapTop + .23f, GateCapTop + 1.32f, z - .36f, z + .36f);
                }
            // the pyramid over the walls (0.3 in from the outer faces) and its collar and finial at the apex
            float cx = (x0 + x1) * .5f, cz = (z0 + z1) * .5f;
            Pyramid(b.parent, "CT gate tower roof", x0 + .3f, x1 - .3f, z0 + .3f, z1 - .3f, GateRoofFoot, GateApex);
            Block(b, "CT gate tower roof's collar", cx - .62f, cx + .62f, GateApex - .9f, GateApex + .08f, cz - .62f, cz + .62f);
            Block(b, "CT gate tower roof's finial", cx - .6f, cx + .6f, GateApex + .08f, GateApex + 2f, cz - .6f, cz + .6f);
        }

        // A four-sided pyramid on a level rectangle, solid and not held (a convex mesh collider).
        static GameObject Pyramid(Transform parent, string name, float x0, float x1, float z0, float z1, float foot, float apex)
        {
            Vector3 a = V((x0 + x1) * .5f, apex, (z0 + z1) * .5f);
            Vector3[] c = { V(x0, foot, z0), V(x1, foot, z0), V(x1, foot, z1), V(x0, foot, z1) };
            var verts = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < 4; i++) { verts.Add(c[i]); verts.Add(a); verts.Add(c[(i + 1) % 4]); }
            verts.AddRange(new[] { c[0], c[1], c[2], c[0], c[2], c[3] });
            var tris = new int[verts.Count];
            for (int i = 0; i < tris.Length; i++) tris[i] = i;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Look.NoClimb;
            var hull = go.AddComponent<MeshCollider>();
            hull.sharedMesh = mesh;
            hull.convex = true;
            go.AddComponent<NoClimbSurface>();
            return go;
        }

        // A floor walked on whose edges cannot be held (a fall is a fall): grey, `thick` deep under `top`.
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

        // A beam walked along and hung from: its sides are held (orange), its top a grey picture (returned: the bell's ring
        // turns it red).
        static Renderer Beam(CourseBuilder b, string name, Vector4 r, float top, float deep)
        {
            var go = YardKit.Span(b.parent, name, V(r.x, top - deep, r.z), V(r.y, top, r.w), Look.Climb, YardKit.Solid.Solid);
            go.AddComponent<CourseFloor>();
            return YardKit.Span(b.parent, name + " top", V(r.x + .04f, top - .01f, r.z + .04f), V(r.y - .04f, top + .006f, r.w - .04f), Look.Floor, YardKit.Solid.None)
                          .GetComponent<Renderer>();
        }

        // A stair flight as the game walks them: a slope of 1 : 3 (18.4 degrees - real risers trip the ragdoll's feet), its
        // sides not held, a grey top with the treads drawn on it. `from` and `to` the middle of its foot and head.
        static GameObject Flight(CourseBuilder b, string name, Vector3 from, Vector3 to, float width, float below = .4f)
        {
            var go = b.SlopeBetween(name, from, to, width, below, 0f, Look.NoClimb, true);
            go.AddComponent<CourseFloor>().sloped = true;
            Vector3 d = to - from;
            var turn = Quaternion.LookRotation(d.normalized, Vector3.up);
            Vector3 up = turn * Vector3.up;
            Picture(b.parent, name + " top", (from + to) * .5f + up * .004f, V(width - .02f, .012f, d.magnitude), Look.Floor, turn);
            for (float s = .5f; s < d.magnitude; s += .8f)
                Picture(b.parent, name + " tread", from + d.normalized * s + up * .012f, V(width - .1f, .012f, .1f), DarkWood, turn);
            return go;
        }

        // A sloped rail along a flight's edge (from and to on the flight's top, at the edge).
        static void FlightRail(CourseBuilder b, string name, Vector3 from, Vector3 to) =>
            b.SlopeBetween(name, from, to, .15f, 0f, Rail, Look.NoClimb, true);

        // One of the tower's people: a pawn-sized chess piece (a picture). `facing` the yaw it looks along.
        static Transform Person(Transform parent, string name, Vector3 feet, float facing, Material cloth = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = feet;
            t.localRotation = Quaternion.Euler(0f, facing, 0f);
            float s = PersonH / 9f;
            YardKit.Cylinder(t, name + " base", V(0f, .3f * s, 0f), Vector3.up, 3.6f * s, .6f * s, Figure, YardKit.Solid.None);
            YardKit.Cylinder(t, name + " body", V(0f, 3.3f * s, 0f), Vector3.up, 2.6f * s, 5.4f * s, Figure, YardKit.Solid.None);
            Picture(t, name + " apron", V(0f, 3f * s, 1.25f * s), V(2f * s, 4.2f * s, .1f * s), cloth != null ? cloth : Apron);
            YardKit.Ball(t, name + " collar", V(0f, 6.2f * s, 0f), 2.8f * s, Figure, YardKit.Solid.None);
            YardKit.Ball(t, name + " head", V(0f, 7.3f * s, 0f), 2.1f * s, Figure, YardKit.Solid.None);
            YardKit.Cylinder(t, name + " cap", V(0f, 8.4f * s, 0f), Vector3.up, 2.3f * s, .6f * s, cloth != null ? cloth : Apron, YardKit.Solid.None);
            return t;
        }

        // ------------------------------------------------------------------ the clock yard

        static void Yard(CourseBuilder b)
        {
            var floor = YardKit.Span(b.parent, "CT clock yard", V(-YardHalf, -1f, 0f), V(YardHalf, 0f, YardZ1), Look.Floor, YardKit.Solid.Solid);
            floor.AddComponent<CourseFloor>();
            var sill = YardKit.Span(b.parent, "CT tower door's sill", V(DoorX0, -1f, YardZ1), V(DoorX1, 0f, Z0), Look.Floor, YardKit.Solid.Solid);
            sill.AddComponent<CourseFloor>();
            Block(b, "CT yard wall (west)", -YardHalf - Wall, -YardHalf, 0f, YardWall, 0f, YardZ1);
            Block(b, "CT yard wall (east)", YardHalf, YardHalf + Wall, 0f, YardWall, 0f, YardZ1);
            Block(b, "CT yard gate wall (west)", -YardHalf, -GateHalf, 0f, YardWall, 0f, Wall);
            Block(b, "CT yard gate wall (east)", GateHalf, YardHalf, 0f, YardWall, 0f, Wall);
            // The way to the door (a picture).
            Picture(b.parent, "CT yard carpet", V(2f, .01f, 8.8f), V(3f, .02f, 17.6f), Carpet, Quaternion.Euler(0f, 13f, 0f));
        }

        // ------------------------------------------------------------------ the tower's walls (0.5 m outside its floors)

        static void Walls(CourseBuilder b)
        {
            float s0 = Z0 - Wall, n1 = Z1 + Wall;
            Block(b, "CT tower west wall", X0 - Wall, X0, Deep, WallTop, s0, n1);
            Block(b, "CT tower east wall", X1, X1 + Wall, Deep, WallTop, s0, n1);
            // South: the door (x 2 .. 6, 4 m), the louvred window over it (x 4 .. 8, 18.5 .. 22, open above its sill).
            Block(b, "CT tower south wall (west)", X0, DoorX0, Deep, WallTop, s0, Z0);
            Block(b, "CT tower south wall (over the door, west)", DoorX0, LouvreX0, DoorH, WallTop, s0, Z0);
            Block(b, "CT tower south wall (over the door, under the window)", LouvreX0, DoorX1, DoorH, BeamY, s0, Z0);
            Block(b, "CT tower south wall (under the window)", DoorX1, LouvreX1, Deep, BeamY, s0, Z0);
            Block(b, "CT tower south wall (east)", LouvreX1, X1, Deep, WallTop, s0, Z0);
            // The window: a bay 1 m out of the wall; its top is the sill the louvres are climbed onto, open to the top's floor
            // (a 1 m hop north), a low kerb on the outside.
            Mass(b, "CT louvre window's sill", LouvreX0, LouvreX1, BeamY, TopY, SillZ0, Z0, Look.Rest);
            Block(b, "CT sill's outer kerb", LouvreX0, LouvreX1, TopY, TopY + 1f, SillZ0, SillZ0 + .3f);
            Block(b, "CT sill's west cheek", LouvreX0 - .3f, LouvreX0, TopY, TopY + 1f, SillZ0, s0);
            Block(b, "CT sill's east cheek", LouvreX1, LouvreX1 + .3f, TopY, TopY + 1f, SillZ0, s0);
            Picture(b.parent, "CT window bay's corbel", V((LouvreX0 + LouvreX1) * .5f, BeamY - .4f, (SillZ0 + s0) * .5f), V(LouvreX1 - LouvreX0, .8f, s0 - SillZ0), Look.NoClimb);
            // North: lower over XII (x -1 .. 1, its top level with the top's floor - the way out onto the dial).
            Block(b, "CT tower north wall (west)", X0, -NoonHalf, Deep, WallTop, Z1, n1);
            Mass(b, "CT tower north wall (the way out over XII)", -NoonHalf, NoonHalf, Deep, TopY, Z1, n1);
            Block(b, "CT tower north wall (east)", NoonHalf, X1, Deep, WallTop, Z1, n1);
        }

        // ------------------------------------------------------------------ ① the ground floor: the pendulum pit

        static void GroundFloor(CourseBuilder b)
        {
            Mass(b, "CT ground floor (south)", X0, X1, Deep, 0f, Z0, PitZ0);
            Mass(b, "CT ground floor (north)", X0, X1, Deep, 0f, PitZ1, Z1);
            YardKit.Span(b.parent, "CT sand pit", V(X0, Deep, PitZ0), V(X1, SandY, PitZ1), Sand, YardKit.Solid.NoClimb);
            foreach (float x in new[] { CausewayX, -CausewayX })
                Mass(b, "CT causeway (" + (x > 0f ? "east" : "west") + ")", x - CausewayHalf, x + CausewayHalf, SandY, 0f, PitZ0, PitZ1);
            // The weight wall: splits the floor from the south wall to z 48, the pendulum's slot through it.
            Block(b, "CT weight wall (south of the slot)", -WeightWallHalf, WeightWallHalf, SandY, WeightWallTop, Z0, SlotZ0);
            Block(b, "CT weight wall (north of the slot)", -WeightWallHalf, WeightWallHalf, SandY, WeightWallTop, SlotZ1, PitZ1);
            // The weights' channels down the wall's west face (pictures).
            for (int i = 0; i < T.Drums; i++)
                Picture(b.parent, "CT weight channel", V(-WeightWallHalf - .06f, 3.5f, T.DrumMid(i) > 35f && T.DrumMid(i) < 37f ? 33.5f : T.DrumMid(i)), V(.1f, 7f, 1.2f), DarkWood);
        }

        // ------------------------------------------------------------------ the stair: three flights up the south wall

        static void Stair(CourseBuilder b)
        {
            float z1 = (Z0 + Flight1Z1) * .5f, z2 = (Flight2Z0 + Flight2Z1) * .5f, z3 = (Z0 + P0Z1) * .5f;
            // Flight 1: east, from the floor at the west end to landing A under the clockmakers' floor.
            Flight(b, "CT stair flight 1", V(FlightFootX, 0f, z1), V(LandingAX0, LandingAY, z1), Flight1Z1 - Z0);
            Deck(b, "CT stair landing A", LandingAX0, LandingAX1, Z0, Flight2Z1, LandingAY, .4f);
            Block(b, "CT landing A's rail", LandingAX0, LandingAX1, LandingAY, LandingAY + Rail, Flight2Z1 - .15f, Flight2Z1);
            foreach (float z in new[] { Z0 + .3f, Flight2Z1 - .3f })
                Picture(b.parent, "CT landing A's post", V(LandingAX0 + .3f, LandingAY * .5f - .2f, z), V(.3f, LandingAY - .4f, .3f), DarkWood);
            // Flight 2: back west over the floor's walk, up to the machine room's landing in the south-west corner.
            Flight(b, "CT stair flight 2", V(LandingAX0, LandingAY, z2), V(FlightFootX, MachineY, z2), Flight2Z1 - Flight2Z0);
            FlightRail(b, "CT flight 2's rail", V(LandingAX0, LandingAY, Flight2Z1 - .075f), V(FlightFootX, MachineY, Flight2Z1 - .075f));
            Deck(b, "CT machine room landing", X0, FlightFootX, Z0, Flight2Z1, MachineY, .4f);
            Block(b, "CT machine room landing's rail", X0, FlightFootX, MachineY, MachineY + Rail, Flight2Z1 - .15f, Flight2Z1);
            // Flight 3: east again over flight 1, up to the drums' south platform.
            Flight(b, "CT stair flight 3", V(FlightFootX, MachineY, z3), V(P0X0, DeckY, z3), P0Z1 - Z0);
            FlightRail(b, "CT flight 3's rail", V(FlightFootX, MachineY, P0Z1 - .075f), V(P0X0, DeckY, P0Z1 - .075f));
            Deck(b, "CT drums' south platform", P0X0, P0X1, Z0, P0Z1, DeckY, .5f, Look.Rest);
            Block(b, "CT south platform's east rail", P0X1 - .15f, P0X1, DeckY, DeckY + Rail, Z0, P0Z1);
            Block(b, "CT south platform's north rail (east of the drum)", T.DrumX + T.DrumD * .5f, P0X1, DeckY, DeckY + Rail, P0Z1 - .15f, P0Z1);
            foreach (float x in new[] { P0X0 + .3f, P0X1 - .3f })
                Picture(b.parent, "CT south platform's hanger", V(x, (DeckY + BeamY) * .5f, Z0 + .2f), V(.2f, BeamY - DeckY, .2f), Iron);
        }

        // ------------------------------------------------------------------ ② the machine room

        static void MachineRoom(CourseBuilder b)
        {
            // The drums' rests: two iron bearing blocks between them, the north platform (a mass up from the floor).
            for (int i = 0; i + 1 < T.Drums; i++)
            {
                float z0 = T.BearingStart(i);
                // (12-19, the user: "여기 메시 넣어서 잡기 판정 가능 하게 해") the stone pedestal is held (orange) down to its foot on
                // the cross beam (T.DrumY - .5, as ct_z2_machine.bearing): a pawn dropping into the drums' gap can catch it and
                // climb back; its top stays the teal rest.
                var block = YardKit.Span(b.parent, "CT bearing block " + (i + 1), V(T.DrumX - BearingHalf, T.DrumY - .5f, z0),
                                         V(T.DrumX + BearingHalf, DeckY, z0 + T.Bearing), Look.Climb, YardKit.Solid.Solid);
                block.AddComponent<CourseFloor>();
                YardKit.Span(b.parent, "CT bearing block " + (i + 1) + " top", V(T.DrumX - BearingHalf, DeckY - .01f, z0),
                             V(T.DrumX + BearingHalf, DeckY + .005f, z0 + T.Bearing), Look.Rest, YardKit.Solid.None);
                Picture(b.parent, "CT bearing block's cross beam", V((X0 + ShaftX1) * .5f, DeckY - 1.75f, z0 + T.Bearing * .5f), V(ShaftX1 - X0, .5f, .5f), Iron);
            }
            Mass(b, "CT drums' north platform", P1X0, P1X1, 0f, DeckY, P1Z0, Z1, Look.Rest);
            YardKit.Cylinder(b.parent, "CT drums' arbor", V(T.DrumX, T.DrumY, (T.DrumZ0 + P1Z0) * .5f), Vector3.forward, .35f, P1Z0 - T.DrumZ0 + 1.6f, Iron, YardKit.Solid.None);
            // The clockmakers' floor east of the shaft (7.5), railed along the shaft; a slot for the pendulum's rod.
            Deck(b, "CT clockmakers' floor (south)", ShaftX1, X1, Z0, FloorSlotZ0, MachineY, .5f);
            Deck(b, "CT clockmakers' floor (north)", ShaftX1, X1, FloorSlotZ1, Z1, MachineY, .5f);
            Deck(b, "CT clockmakers' floor (west of the slot)", ShaftX1, -FloorSlotX, FloorSlotZ0, FloorSlotZ1, MachineY, .5f);
            Deck(b, "CT clockmakers' floor (east of the slot)", FloorSlotX, X1, FloorSlotZ0, FloorSlotZ1, MachineY, .5f);
            Block(b, "CT clockmakers' rail", ShaftX1, ShaftX1 + .3f, MachineY, MachineY + Rail, Z0, Z1);
            Picture(b.parent, "CT pendulum's suspension beam", V(0f, T.PivotY + .25f, T.PivotZ), V(3.4f, .3f, .5f), Iron);
            // The escapement's frame (posts not held; the wheels are pictures): the going train the pendulum lets through.
            foreach (float x in new[] { 1.5f, 9.6f })
                foreach (float z in new[] { 28f, 43.6f })
                    Block(b, "CT escapement frame post", x, x + .4f, MachineY, MachineY + 4f, z, z + .4f);
            Picture(b.parent, "CT escapement frame's top", V(5.75f, MachineY + 4.1f, 36f), V(8.9f, .25f, 16.4f), Iron);
            YardKit.Ring(b.parent, "CT escape wheel", V(4f, MachineY + 2.2f, 36f), Vector3.right, 1.5f, .25f, .2f, 20, Brass, YardKit.Solid.None);
            YardKit.Ring(b.parent, "CT centre wheel", V(6.4f, MachineY + 2.1f, 33f), Vector3.right, 1.8f, .25f, .2f, 24, Brass, YardKit.Solid.None);
            YardKit.Ring(b.parent, "CT striking wheel", V(6.4f, MachineY + 2.1f, 40f), Vector3.right, 1.8f, .25f, .2f, 24, Brass, YardKit.Solid.None);
        }

        // ------------------------------------------------------------------ ②→③ the oil store, its ladders, the loft stair

        static void OilStore(CourseBuilder b)
        {
            Mass(b, "CT oil store", X0, StoreX1, SandY, LoftY, StoreZ0, Z1);
            for (int k = 0; k < T.LadderZ.Length; k++)
            {
                float z = T.LadderZ[k];
                YardKit.Span(b.parent, "CT oiler's ladder " + (k + 1) + " (held)", V(StoreX1, DeckY, z - T.LadderHalf), V(StoreX1 + Ladder, LoftY, z + T.LadderHalf),
                             Look.Climb, YardKit.Solid.Solid);
                for (float y = DeckY + .3f; y < LoftY; y += .4f)
                    Picture(b.parent, "CT ladder rung", V(StoreX1 + Ladder + .03f, y, z), V(.06f, .06f, 2f * T.LadderHalf), DarkWood);
            }
            foreach (float z in new[] { 46f, 48.5f })
                YardKit.Cylinder(b.parent, "CT oil cask", V(-11.2f, LoftY + .6f, z), Vector3.up, 1f, 1.2f, DarkWood, YardKit.Solid.None);
            // The loft stair along the west wall: from the store's roof (its foot at the north wall) south up to the bell
            // frame's north-west corner.
            float x = (X0 + LoftStairX1) * .5f;
            Flight(b, "CT loft stair", V(x, LoftY, LoftStairFootZ), V(x, BeamY, LoftStairHeadZ), LoftStairX1 - X0);
            FlightRail(b, "CT loft stair's rail", V(LoftStairX1 - .075f, LoftY + .5f, LoftStairFootZ - 1.5f), V(LoftStairX1 - .075f, BeamY - (FrameZ1 - LoftStairHeadZ) / 3f, FrameZ1));
            Deck(b, "CT loft stair's head", X0, LoftStairX1, LoftHeadZ0, LoftStairHeadZ, BeamY, .4f);
            Block(b, "CT loft stair head's rail", X0, LoftStairX1, BeamY, BeamY + Rail, LoftHeadZ0, LoftHeadZ0 + .15f);
        }

        // ------------------------------------------------------------------ ③ the bell loft (the walked beams: Bell, in Devices)

        static void BellLoft(CourseBuilder b)
        {
            // The north beam (the bell's bearings) and the east beam (the hammer and its train): under iron housings, not walked.
            float nz0 = FrameZ1 - BeamW, ex0 = FrameX1 - BeamW, cap = BeamW / Mathf.Sqrt(2f);
            Block(b, "CT bell frame north beam", FrameX0 + BeamW, FrameX1, BeamY - BeamDeep, BeamY, nz0, FrameZ1);
            Block(b, "CT north beam's iron housing", FrameX0 + BeamW, FrameX1, BeamY, BeamY + 1.8f, nz0, FrameZ1);
            Picture(b.parent, "CT north housing's cap", V((FrameX0 + BeamW + FrameX1) * .5f, BeamY + 1.8f, (nz0 + FrameZ1) * .5f), V(FrameX1 - FrameX0 - BeamW, cap, cap), Iron, Quaternion.Euler(45f, 0f, 0f));
            Block(b, "CT bell frame east beam", ex0, FrameX1, BeamY - BeamDeep, BeamY, FrameZ0 + BeamW, nz0);
            Block(b, "CT east beam's iron housing", ex0, FrameX1, BeamY, BeamY + 1.8f, FrameZ0 + BeamW, nz0);
            Picture(b.parent, "CT east housing's cap", V((ex0 + FrameX1) * .5f, BeamY + 1.8f, (FrameZ0 + BeamW + nz0) * .5f), V(cap, cap, nz0 - FrameZ0 - BeamW), Iron, Quaternion.Euler(0f, 0f, 45f));
            // The frame's struts to the walls (pictures).
            foreach (float z in new[] { 24f, 31f, 37f })
                Picture(b.parent, "CT frame strut (west)", V((X0 + FrameX0) * .5f, BeamY - .5f, z), V(FrameX0 - X0, .4f, .4f), DarkWood);
            foreach (float x in new[] { -12f, -6f, 0f })
                Picture(b.parent, "CT frame strut (south)", V(x, BeamY - .5f, (Z0 + FrameZ0) * .5f), V(.4f, .4f, FrameZ0 - Z0), DarkWood);
            // The great bell: brass, solid, not held; its mouth at 15.6, its head at 20.6.
            YardKit.Cylinder(b.parent, "CT great bell (skirt)", V(BellX, BellMouth + 1f, BellZ), Vector3.up, BellD, 2f, Brass, YardKit.Solid.NoClimb);
            YardKit.Cylinder(b.parent, "CT great bell (waist)", V(BellX, BellMouth + 2.8f, BellZ), Vector3.up, BellD - .8f, 1.6f, Brass, YardKit.Solid.NoClimb);
            YardKit.Cylinder(b.parent, "CT great bell (shoulder)", V(BellX, BellMouth + 4.1f, BellZ), Vector3.up, BellD - 1.8f, 1f, Brass, YardKit.Solid.NoClimb);
            YardKit.Ball(b.parent, "CT great bell (crown)", V(BellX, BellHead - .1f, BellZ), 1.4f, Brass, YardKit.Solid.None);
            Picture(b.parent, "CT great bell's headstock", V(BellX, BellHead + .5f, BellZ), V(.9f, .9f, FrameZ1 - FrameZ0 - 2f * BeamW), DarkWood);
            // The louvres' bracket at the tie beam's end (the place to wait for them to open).
            Deck(b, "CT louvres' bracket", BracketX0, BracketX1, Z0, BracketZ1, BeamY, .5f, Look.Rest);
            foreach (float x in new[] { BracketX0 + .2f, BracketX1 - .2f })
                Picture(b.parent, "CT bracket's corbel", V(x, BeamY - 1.2f, Z0 + .9f), V(.3f, 1.8f, .3f), DarkWood, Quaternion.Euler(-35f, 0f, 0f));
        }

        // ------------------------------------------------------------------ ④ the top: the open bell-cote

        static void Top(CourseBuilder b)
        {
            // The south walk (a gap over the louvres: the climbers come up through it) and the north walk.
            Deck(b, "CT top south walk (west)", X0, LouvreX0, Z0, WalkZ1, TopY, .5f);
            Deck(b, "CT top south walk (by the louvres)", LouvreX0, LouvreX1, TopGapZ1, WalkZ1, TopY, .5f);
            Deck(b, "CT top south walk (east)", LouvreX1, X1, Z0, WalkZ1, TopY, .5f);
            Deck(b, "CT top north walk", X0, X1, NorthWalkZ0, Z1, TopY, .5f);
            // The beams between the hammers' rows (places to stand and choose).
            for (int k = 0; k + 1 < T.Rows; k++)
            {
                float z0 = T.RowStart(k) + T.LeverL;
                Deck(b, "CT row beam " + (k + 1), -WellHalf, WellHalf, z0, z0 + T.RowBeam, TopY, .6f, Look.Rest);
            }
            // The well's kerbs and the walks' rails by the roofs: the levers are the only way across.
            foreach (float s in new[] { -1f, 1f })
            {
                float xa = s < 0f ? -WellHalf - .3f : WellHalf, far0 = s < 0f ? X0 : WellHalf, far1 = s < 0f ? -WellHalf : X1;
                Block(b, "CT bell well's kerb", xa, xa + .3f, TopY - .6f, WallTop, WalkZ1, NorthWalkZ0);
                Block(b, "CT south walk's rail by the roof", far0, far1, TopY, WallTop, WalkZ1 - .15f, WalkZ1);
                Block(b, "CT north walk's rail by the roof", far0, far1, TopY, WallTop, NorthWalkZ0, NorthWalkZ0 + .15f);
                // The bell roof: one pitch up from the kerb to the outer wall (29 degrees, not held): whoever gets onto it
                // slides back into the well.
                YardKit.Slab(b.parent, "CT bell roof (" + (s < 0f ? "west" : "east") + ")", V(s * (WellHalf + .15f), WallTop, (WalkZ1 + NorthWalkZ0) * .5f),
                             V(s * X1, RoofTop, (WalkZ1 + NorthWalkZ0) * .5f), NorthWalkZ0 - WalkZ1, .3f, Look.NoClimb, YardKit.Solid.NoClimb);
                float wx = s < 0f ? X0 - Wall : X1;
                Block(b, "CT bell roof's outer wall (" + (s < 0f ? "west" : "east") + ")", wx, wx + Wall, WallTop, RoofTop + .2f, WalkZ1, NorthWalkZ0);
            }
            // The net over the bell loft: what a struck hammer drops its rider into (a KillVolume over it: Course).
            YardKit.Span(b.parent, "CT net under the hammers", V(-WellHalf, NetY - .2f, WalkZ1), V(WellHalf, NetY, NorthWalkZ0), Net, YardKit.Solid.NoClimb);
            for (float z = WalkZ1 + 1f; z < NorthWalkZ0; z += 2f)
                Picture(b.parent, "CT net rope", V(0f, NetY + .02f, z), V(2f * WellHalf, .05f, .08f), Rope);
            foreach (float x in new[] { -1f, 0f, 1f })
                Picture(b.parent, "CT net rope", V(x, NetY + .02f, (WalkZ1 + NorthWalkZ0) * .5f), V(.08f, .05f, NorthWalkZ0 - WalkZ1), Rope);
            // (12-19) In Play the net is worked out as ropes (RopeNet): it sags under whoever falls in, the flat net above is
            // switched off and its pictures hidden; they stay for the editor's graybox.
            var ropes = new GameObject("CT rope net (worked out)").transform;
            ropes.SetParent(b.parent, false);
            ropes.gameObject.AddComponent<RopeNet>();
            // (12-20, the user: "기물 연출은 안할거야 있는 거 다 빼") no figure stands here any more (the bell ringer, the clockmaker setting the hands, and the one at the escapement)
        }

        // ------------------------------------------------------------------ ⑤ the north dial (its minute hand: Hand, in Devices)

        static void Dial(CourseBuilder b)
        {
            YardKit.Cylinder(b.parent, "CT north dial", V(0f, T.DialY, DialZ0 + DialFace * .5f), Vector3.forward, 2f * T.DialR, DialFace, Look.Dial, YardKit.Solid.NoClimb);
            YardKit.Ring(b.parent, "CT dial's rim", V(0f, T.DialY, DialZ0 + DialFace), Vector3.forward, T.DialR, .35f, .2f, 48, Brass, YardKit.Solid.None);
            string[] names = { "XII", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI" };
            for (int k = 0; k < 12; k++)
            {
                Vector2 n = T.Numeral(k);
                if (k < T.Ledges)
                    Mass(b, "CT numeral ledge " + names[k], n.x - LedgeHalf, n.x + LedgeHalf, n.y - LedgeThick, n.y, DialZ0, LedgeZ1, Look.Rest);
                // The numerals on the face, read from the bridge: over a ledge, or in its place where there is none.
                Look.Sign(b.parent, names[k], V(n.x, k < T.Ledges ? n.y + 1.5f : n.y, DialZ0 + DialFace + .06f), 1.3f, 180f);
            }
            // The hour hand stands at XII (a picture), as the boss in the middle.
            Picture(b.parent, "CT hour hand", V(0f, T.DialY + 2.2f, DialZ0 + DialFace + .1f), V(.7f, 4.4f, .1f), Ink);
            YardKit.Cylinder(b.parent, "CT dial's boss", V(0f, T.DialY, DialZ0 + DialFace + .15f), Vector3.forward, 1.1f, .4f, Brass, YardKit.Solid.None);
        }

        // ------------------------------------------------------------------ ⑥ the porch, the gate tower and the bridge

        static void Bridge(CourseBuilder b)
        {
            float mid = (PorchX0 + PorchX1) * .5f, pz = (LedgeZ1 + PorchZ1) * .5f;
            // The bridge's head under its eave: V's ledge leads into it; its walls and steep roof keep III and IV out.
            Deck(b, "CT bridge porch", PorchX0, PorchX1, LedgeZ1, PorchZ1, BridgeY, .5f);
            Block(b, "CT porch west wall", PorchX0 - .2f, PorchX0, BridgeY - .5f, PorchEave, LedgeZ1, PorchZ1);
            Block(b, "CT porch east wall", PorchX1, PorchX1 + .2f, BridgeY - .5f, PorchEave, LedgeZ1, PorchZ1);
            YardKit.Slab(b.parent, "CT porch eave (west)", V(PorchX0 - .2f, PorchEave, pz), V(mid, PorchRidge, pz), PorchZ1 - LedgeZ1, .15f, Look.NoClimb, YardKit.Solid.NoClimb);
            YardKit.Slab(b.parent, "CT porch eave (east)", V(PorchX1 + .2f, PorchEave, pz), V(mid, PorchRidge, pz), PorchZ1 - LedgeZ1, .15f, Look.NoClimb, YardKit.Solid.NoClimb);
            // The gate tower over the bridge's first 3 m: taller than a jump from III (14) or II (17.4), its roof too steep to
            // stand on - the dial is left by V and the porch only.
            Block(b, "CT gate tower west wall", BridgeX0 - .2f, BridgeX0, BridgeY - 1f, GateTop, PorchZ1, GateZ1);
            Block(b, "CT gate tower east wall", BridgeX1, BridgeX1 + .2f, BridgeY - 1f, GateTop, PorchZ1, GateZ1);
            Block(b, "CT gate tower south wall", PorchX1, BridgeX1, BridgeY, GateTop, PorchZ1, PorchZ1 + .3f);
            Block(b, "CT gate tower south wall (over the porch)", BridgeX0, PorchX1, PorchEave, GateTop, PorchZ1, PorchZ1 + .3f);
            Block(b, "CT gate tower north wall (over the arch)", BridgeX0, BridgeX1, BridgeY + 3.5f, GateTop, GateZ1 - .3f, GateZ1);
            float ridge = (BridgeX0 + BridgeX1) * .5f;
            GateTowerTop(b);
            // The bridge to the upper palace.
            Deck(b, "CT upper palace bridge", BridgeX0, BridgeX1, PorchZ1, ExitZ, BridgeY, 1f);
            Block(b, "CT bridge rail (west)", BridgeX0 - .2f, BridgeX0, BridgeY, BridgeY + Rail, GateZ1, ExitZ);
            Block(b, "CT bridge rail (east)", BridgeX1, BridgeX1 + .2f, BridgeY, BridgeY + Rail, GateZ1, ExitZ);
            Picture(b.parent, "CT bridge carpet", V(ridge, BridgeY + .01f, (GateZ1 + ExitZ) * .5f), V(3f, .02f, ExitZ - GateZ1), Carpet);
            foreach (float z in new[] { 64f, 70f })
                Picture(b.parent, "CT bridge pier", V(ridge, BridgeY - 9f, z), V(BridgeX1 - BridgeX0 - 1f, 16f, 1.6f), Look.NoClimb);
            foreach (float x in new[] { BridgeX0 + .4f, BridgeX1 - .4f })
                Picture(b.parent, "CT exit gate post", V(x, BridgeY + 2f, ExitZ - .3f), V(.6f, 4f, .6f), Look.NoClimb);
            Picture(b.parent, "CT exit gate lintel", V(ridge, BridgeY + 4.2f, ExitZ - .3f), V(BridgeX1 - BridgeX0, .5f, .7f), Look.NoClimb);
        }
    }
}
