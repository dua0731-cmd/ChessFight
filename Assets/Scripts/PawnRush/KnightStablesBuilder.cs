using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // The knight stables (나이트 마구간, R1055 structure C, R1060 design v0.1, R1064 grey box), early obstacle section 1-4: the
    // royal stables on the day the king's knights ride out. A horseshoe of stable buildings round a yard - the south bar (two
    // rows of stalls along an aisle), the west wing (stalls below, the hay loft above), the east wing (the forge below, its
    // chimneys on the roof), a tower at the east wing's end and the gatehouse the knights ride out through; in the yard the
    // round training ring with a cross-country ditch dug across it. Design and the numbers' reasons:
    // Docs/PawnRush/PAWN_RUSH_KNIGHT_STABLES_DESIGN_v0.1.md; ArtSource/PawnRush/KnightStables/knight_stables_layout.py.
    //
    //   the forecourt (0) -> 1 west along the stall aisle past the stretching knights -> 1-2 up the hay bale stair (2.75, 6.6)
    //   -> 2 north through the loft over the hay hatches -> out of the hay door, down the ramp into the yard -> 3 a training
    //   knight's L-leap over the ditch -> up the forge stair onto the east wing's roof (7) -> 4 north along its ridge past the
    //   forge chimneys -> 5 up the tack wall onto the wing-end tower (11.5) -> 6 west over the gatehouse bridge between the
    //   bucking knights (the catch-up stretch) -> through the gatehouse to the exit.
    //
    // Section frame: x east, y up, z north, metres; entry (0, 0, 0) in the forecourt, exit (0, TowerY, ExitZ) at the
    // gatehouse's north arch. The clocked devices are pure functions of the obstacle clock (KnightStablesMovers); the bucking
    // knights are state (KnightStablesBucking). Colour says what a face is for (RoyalClockTowerLook): orange = held and
    // climbed, slate = cannot be held, violet = moves and carries, green = a place to stand, blue = a way down, red = a
    // warning, grey = floor; people, knights' bodies and props are pictures with no collider.
    //
    // R1064 grey-box changes to v0.1: the training knights' leap 3 s and 2.5 m high (riders stay on, KnightStablesTimes);
    // the stall aisle ends at the door (x 3.5, a feed-room wall: the way turns west at once); the east wing's west roof at 60
    // degrees (slid down, never held) with the sweep's ladders lying on it, the gutter cut into three by low walls so each
    // stretch's ladder is its own (no way along the gutter past the chimneys); the ridge catwalk runs on to the tower's face.
    public static partial class KnightStablesBuilder
    {
        // ------------------------------------------------------------------ the levels
        public const float LandingY = 2.75f, LoftY = 6.6f, RoofY = 7f, EaveY = 4.1f, TowerY = 11.5f, DitchY = -2.5f, ExitZ = 106f;
        public const float Wall = .5f, Parapet = 1.2f;

        // ------------------------------------------------------------------ the forecourt and the south bar (①)
        public const float CourtX = 12f, CourtZ0 = -2f;
        public const float BarX0 = -40f, BarX1 = 40f, BarZ0 = 4f, BarZ1 = 18f, BarEave = 7f;
        public const float AisleZ0 = 9f, AisleZ1 = 13f, DoorX = 3f, AisleEndX = 3.5f, HalfDoor = 1f;

        // ------------------------------------------------------------------ the west wing (①→②, ②)
        public const float WestX0 = -40f, WestX1 = -30f, EastX0 = 30f, EastX1 = 40f, WingZ0 = 18f, WingZ1 = 82f, WingTop = 10f;
        public const float InX0 = WestX0 + Wall, InX1 = WestX1 - Wall;        // the west wing inside: -39.5 .. -30.5
        public const float Pile1Z = 14.5f, Pile2Z = 23f;
        public const int Pile1N = 5, Pile2N = 7;
        public const float LandingZ0 = Pile1Z + Pile1N * T.BaleD, LoftZ0 = Pile2Z + Pile2N * T.BaleD;   // 19, 29.3
        public const float StackCutX = -38.2f, StackCutY = 8.8f;   // the west stack's cut edge (the brooms' handles)
        public const float WalkX0 = -37f, WalkX1 = -33f, StackZ0 = 31f, LoftZ1 = 67.5f, DoorZ0 = 66f, DoorZ1 = 69f, LoftFloor = .3f;
        public const float StallHay = 2.4f, LadderHole = .8f, PitHalf = 1.6f, PitX0 = -38f, PitX1 = -32f, LadderX = -36.2f;
        public const float RampTopX = -30.5f, RampFootX = -11.5f;

        // ------------------------------------------------------------------ the yard and the ring (③)
        public const float RingX = 0f, RingZ = 50f, RingR = 20f, FenceH = 1.6f, GateN = 110f, GateSE = -45f;
        public const float DitchX0 = -30f, DitchX1 = 30f, DitchZ0 = 47f, DitchZ1 = 53.5f, DitchRampX0 = -14f, DitchRampX1 = -6f, DitchRampW = 2.5f;
        public const float Pad = 5f, KnStep = .5f, KnTop = 1f, KnStepD = 3.6f, KnTopD = 2.6f, KnNeckD = .7f;
        public static readonly Vector2 Trainer = new Vector2(-12f, 58f);
        public const float YardZ1 = 112f;

        // ------------------------------------------------------------------ the east wing's roof (④)
        public const float StairX0 = 26.5f, StairX1 = 30f, StairZ0 = 24f, StairZ1 = 44f;
        public const float CatX0 = 34f, CatX1 = 36f, CatZ0 = 44f, CatZ1 = 82f, LandX0 = 26.5f, LandZ0 = 44f, LandZ1 = 47f;
        public static readonly float GutterX1 = CatX0 - (RoofY - EaveY) / Mathf.Tan(60f * Mathf.Deg2Rad);   // 32.33: the west roof at 60°
        public const float ChimX = 36.8f, ChimW = 1.4f, ChimTop = 9.5f, Lip = 1f;
        public static readonly float[] GutterWalls = { 44f, 56.5f, 65.5f };

        // ------------------------------------------------------------------ the tower and the tack wall (⑤)
        public const float TowerX0 = 30f, TowerX1 = 40f, TowerZ0 = 82f, TowerZ1 = 94f, TackX0 = 33f, TackX1 = 37f, Strap = .15f;
        public const float RowH = (TowerY - RoofY) / T.TackRows;   // 0.9

        // ------------------------------------------------------------------ the bridge and the gatehouse (⑥)
        public const float BridgeX0 = 8f, BridgeX1 = 38f, BridgeZ0 = 94f, BridgeZ1 = 100f, BoardH = 2.6f, KnHalfX = 1.3f, KnTopHalfX = .85f;
        // ⑥ (the user, 12-10: "말 위에 타서 말이 엉덩이를 들고 일어나게", "말 안장이랑 말 사이즈 처럼", then "실제 모델링 할
        // 때는 말 사이즈를 더 키우고 ... 경로 사이즈를 더 키워야 해"): a big horse for a 1.75 m pawn, room for the model -
        // its back (the saddle) 2.0 m up, 3.0 m from rump (x + KnBackX0, west) to chest (x + KnBackX1, east), 1.6 m wide
        // (then "가운데 조망 폭을 줄여주고 말 사이즈를 키워": the wire in the middle 0.4 m, the horses wider); a three-step
        // mounting block (0.5, 1.0, 1.5 m, 0.35 m treads) before its chest to x + KnBlockX. Thin stall walls and the wire
        // close each lane to 2.0 m about its horse, so there is no floor beside it. Bucking, it lifts its rump about its
        // front feet.
        public const float KnBackX0 = -1.7f, KnBackX1 = 1.3f, KnBlockX = 2.35f, KnBackH = 2f, KnBellyY = 1f, KnBackHalfZ = .8f, KnLaneHalfZ = 1f;
        public const int KnBlockSteps = 3;
        public const float GateX0 = -8f, GateX1 = 8f, GateZ0 = 90f, GateZ1 = 106f, ExitHalf = 2f;

        // ------------------------------------------------------------------ materials (pictures; the faces use Look's)
        static Material Wood => Arena.Lit("M_StablesWood", Arena.Hex("#9B6B3E"), 0f, .8f);
        static Material KnightWood => Arena.Lit("M_StablesKnight", Arena.Hex("#7A4E2E"), 0f, .6f);
        static Material Mane => Arena.Lit("M_StablesMane", Arena.Hex("#3B2A1E"), 0f, .7f);
        static Material Figure => Arena.Lit("M_StablesFigure", Arena.Hex("#C9A77A"), 0f, .85f);
        static Material Straw => Arena.Lit("M_StablesStraw", Arena.Hex("#D9B65A"), 0f, .95f);
        static Material PadStone => Arena.Lit("M_StablesPad", Arena.Hex("#CFC6B4"), 0f, .8f);
        static Material Shadow => Arena.Lit("M_StablesShadow", Arena.Hex("#2A2622"), 0f, .9f);
        static Material Cloth => Arena.Lit("M_StablesCloth", Arena.Hex("#F2EDE0"), 0f, .85f);
        static Material Line => Arena.Lit("M_StablesSandLine", Arena.Hex("#A8916A"), 0f, .95f);
        static Material Soot => Arena.Lit("M_StablesSoot", Arena.Hex("#3A3330"), 0f, .7f);
        static Material Gold => Arena.Lit("M_StablesGold", Arena.Hex("#C9972E"), .1f, .45f);
        static Material Arrow => Arena.Lit("M_StablesArrow", Arena.Hex("#FFD45A"), .7f, .5f);
        static Material Iron => YardKit.Iron;

        public static void Build(KnightStablesSection stables)
        {
            var root = stables.transform;
            var old = root.Find(KnightStablesSection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(KnightStablesSection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var b = new CourseBuilder(Look.Kit, content.transform);

            Forecourt(b);
            SouthBar(b);
            WestWing(b);
            LoftRamp(b);
            Yard(b);
            Ring(b);
            EastWing(b);
            Tower(b);
            Bridge(b);
            Gatehouse(b);
            Necks(b);
            HayStair(b);
            Hatches(b);
            TrainingKnights(b);
            Chimneys(b);
            Tack(b);
            BuckingRows(b);
            TheWay(b);
            Course(b);

            stables.GetComponent<PawnRushSection>().Describe(KnightStablesSection.Id, KnightStablesSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, KnightStablesSection.Entry, KnightStablesSection.Exit, 0f, Beats());
            content.SetActive(true);   // the movers wake here with their pose on the clock
        }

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

        // A standing figure (a groom, a hand, the trainer): a body and a head, pictures.
        static Transform Person(Transform parent, string name, Vector3 feet, Material material)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = feet;
            YardKit.Cylinder(t, name + " body", V(0f, .45f, 0f), Vector3.up, .5f, .9f, material, YardKit.Solid.None);
            YardKit.Ball(t, name + " head", V(0f, 1.08f, 0f), .38f, material, YardKit.Solid.None);
            return t;
        }

        // A knight as a picture (a stall's calm knight, a stretching knight's body): a horse's body along `facing` (+1 north,
        // -1 south), legs, a neck and head reaching that way. No collider.
        static void StallKnight(Transform parent, string name, Vector3 feet, float facing, bool head)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = feet;
            t.localRotation = Quaternion.Euler(0f, facing > 0f ? 0f : 180f, 0f);
            Picture(t, name + " body", V(0f, 1.35f, -.4f), V(.9f, .9f, 2.2f), KnightWood);
            foreach (float x in new[] { -.3f, .3f })
                foreach (float z in new[] { -1.3f, .5f })
                    Picture(t, name + " leg", V(x, .45f, z), V(.18f, .9f, .18f), KnightWood);
            if (!head) return;
            Picture(t, name + " neck", V(0f, 1.95f, .75f), V(.5f, 1f, .5f), KnightWood, Quaternion.Euler(-30f, 0f, 0f));
            Picture(t, name + " head", V(0f, 2.35f, 1.15f), V(.42f, .45f, .8f), KnightWood);
            Picture(t, name + " mane", V(0f, 2.2f, .55f), V(.12f, .5f, .7f), Mane, Quaternion.Euler(-30f, 0f, 0f));
        }

        // A row of half-doors from x0 to x1, cut where a stretching knight on that side (+1 north, -1 south) puts its neck out.
        static void HalfDoors(CourseBuilder b, string name, int side, float x0, float x1, float z0, float z1)
        {
            float half = T.NeckWide * .5f + .15f, from = x0;
            var cuts = new System.Collections.Generic.List<float>();
            for (int i = 0; i < T.NeckX.Length; i++)
                if (T.NeckSide[i] == side) cuts.Add(T.NeckX[i]);
            cuts.Sort();
            foreach (float x in cuts)
            {
                if (x - half > from) Block(b, name, from, x - half, 0f, HalfDoor, z0, z1);
                from = x + half;
            }
            if (x1 > from) Block(b, name, from, x1, 0f, HalfDoor, z0, z1);
        }

        // ------------------------------------------------------------------ the forecourt

        static void Forecourt(CourseBuilder b)
        {
            Ground(b, "KS forecourt", -CourtX, CourtX, CourtZ0, BarZ0 + Wall, 0f);
            Block(b, "KS forecourt wall W", -CourtX - Wall, -CourtX, 0f, 4f, CourtZ0, BarZ0);
            Block(b, "KS forecourt wall E", CourtX, CourtX + Wall, 0f, 4f, CourtZ0, BarZ0);
            // A water trough and a mounting block by the walls (props).
            Picture(b.parent, "KS forecourt trough", V(-9f, .45f, 1f), V(1f, .9f, 3f), Wood);
            Picture(b.parent, "KS forecourt mounting block", V(9f, .4f, 2f), V(1.2f, .8f, 1.2f), Look.NoClimb);
        }

        // ------------------------------------------------------------------ ① the south bar: the stall aisle

        static void SouthBar(CourseBuilder b)
        {
            Ground(b, "KS stall aisle floor", BarX0 + Wall, BarX1 - Wall, BarZ0 + Wall, BarZ1 - Wall, 0f);
            Block(b, "KS south bar wall S W", BarX0, -DoorX, 0f, BarEave, BarZ0, BarZ0 + Wall);
            Block(b, "KS south bar wall S E", DoorX, BarX1, 0f, BarEave, BarZ0, BarZ0 + Wall);
            Block(b, "KS south bar door lintel", -DoorX, DoorX, 4.5f, BarEave, BarZ0, BarZ0 + Wall);
            Block(b, "KS south bar wall W", BarX0, BarX0 + Wall, 0f, BarEave, BarZ0, BarZ1);
            Block(b, "KS south bar wall E", BarX1 - Wall, BarX1, 0f, BarEave, BarZ0, BarZ1);
            Block(b, "KS south bar wall N", WestX1, BarX1, 0f, BarEave, BarZ1 - Wall, BarZ1);
            // The aisle ends at the door: the feed room's wall (the way turns west at once).
            Block(b, "KS feed room and the east stalls", AisleEndX, BarX1 - Wall, 0f, BarEave, BarZ0 + Wall, BarZ1 - Wall);
            // The door's passage through the south stalls, and the wall between the hay stair and the north stalls.
            Block(b, "KS door passage wall W", -DoorX - .2f, -DoorX, 0f, 3f, BarZ0 + Wall, AisleZ0);
            Block(b, "KS door passage wall E", DoorX, DoorX + .2f, 0f, 3f, BarZ0 + Wall, AisleZ0);
            Block(b, "KS hay stair wall E", InX1, WestX1, 0f, WingTop, AisleZ1, WingZ0);
            // Half-doors (1 m: not jumped, not held) and the stalls behind them, partitions every 5 m.
            // Each stretching knight's half-door has a notch its low neck comes out through (the user's sketch, 12-10).
            HalfDoors(b, "KS half-doors S", -1, InX0, -DoorX - .2f, AisleZ0 - .2f, AisleZ0);
            HalfDoors(b, "KS half-doors N", 1, InX1, AisleEndX, AisleZ1, AisleZ1 + .2f);
            foreach (float x in new[] { -33.5f, -28.5f, -23.5f, -18.5f, -13.5f, -8.5f })
                Block(b, "KS stall partition S", x - .1f, x + .1f, 0f, 2.6f, BarZ0 + Wall, AisleZ0 - .2f);
            foreach (float x in new[] { -28.5f, -23.5f, -18.5f, -13.5f, -8.5f, -3.5f })
                Block(b, "KS stall partition N", x - .1f, x + .1f, 0f, 2.6f, AisleZ1 + .2f, BarZ1 - Wall);
            // Calm knights in the stalls with no stretching knight (pictures, their heads inside).
            foreach (float x in new[] { -36.5f, -26f, -16f, -6f })
                StallKnight(b.parent, "KS calm knight S", V(x, 0f, 6.9f), 1f, true);
            foreach (float x in new[] { -21f, -11f, -1f })
                StallKnight(b.parent, "KS calm knight N", V(x, 0f, 15.1f), -1f, true);
            // The hay racks on the aisle's far side that the stretching knights reach for.
            for (int i = 0; i < T.NeckX.Length; i++)
            {
                float far = T.NeckSide[i] > 0 ? AisleZ0 - .1f : AisleZ1 + .1f;
                Picture(b.parent, "KS hay rack", V(T.NeckX[i], 1.25f, far), V(1f, .5f, .35f), Straw);
            }
        }

        // ------------------------------------------------------------------ ①→②, ② the west wing

        static void WestWing(CourseBuilder b)
        {
            Block(b, "KS west wing wall W", WestX0, WestX0 + Wall, 0f, WingTop, WingZ0, WingZ1);
            Block(b, "KS west wing wall E", InX1, WestX1, 0f, WingTop, WingZ0, DoorZ0);
            Block(b, "KS west wing wall E", InX1, WestX1, 0f, WingTop, DoorZ1, WingZ1);
            Block(b, "KS west wing wall E under the hay door", InX1, WestX1, 0f, LoftY - LoftFloor, DoorZ0, DoorZ1);
            Block(b, "KS west wing wall E over the hay door", InX1, WestX1, LoftY + 3.2f, WingTop, DoorZ0, DoorZ1);
            Block(b, "KS west wing wall N", WestX0, WestX1, 0f, WingTop, WingZ1 - Wall, WingZ1);
            Block(b, "KS west wing wall W (the stair)", WestX0, WestX0 + Wall, BarEave, WingTop, AisleZ1, WingZ0);

            // The hay stair: the lower pile's two fixed columns, the landing (its top green: a place to stand), the upper pile's
            // four fixed columns. The three lowest columns of each pile are HayPiles' (KnightStablesBuilder.Devices).
            for (int c = T.HayLoose; c < Pile1N; c++) Column(b, "KS hay pile 1 column " + (c + 1), Pile1Z, 0f, c);
            var landing = YardKit.Span(b.parent, "KS hay landing", V(InX0, 0f, LandingZ0), V(InX1, LandingY, LoftZ0), Look.Climb, YardKit.Solid.Solid);
            landing.AddComponent<CourseFloor>();
            Picture(b.parent, "KS hay landing top", V((InX0 + InX1) * .5f, LandingY + .004f, (LandingZ0 + Pile2Z) * .5f), V(InX1 - InX0, .01f, Pile2Z - LandingZ0), Look.Rest);
            for (int c = T.HayLoose; c < Pile2N; c++) Column(b, "KS hay pile 2 column " + (c + 1), Pile2Z, LandingY, c);

            // The loft: its first strip over the stair's top, the hay stacked either side of the walkway (not held, to the
            // rafters), the walkway's floor between the hatches and their ladder holes, the passage to the hay door.
            Deck(b, "KS loft landing", InX0, InX1, LoftZ0, StackZ0, LoftY, LoftFloor);
            // Its walkway-side top edge cut back at 45 degrees ("/", the user 12-10: "줄이 벽에 통과 되니까 벽을 /식으로
            // 깎아서 벽과 줄이 통과가 안되게 해"): the hands' broom handles run from the walkway up over it to the hands on
            // its top, clear of it - from WalkX0 at StackCutY to StackCutX at the top.
            Block(b, "KS loft hay stack W", InX0, WalkX0, LoftY - LoftFloor, StackCutY, StackZ0, WingZ1 - Wall);
            Block(b, "KS loft hay stack W top", InX0, StackCutX, StackCutY, WingTop, StackZ0, WingZ1 - Wall);
            {
                float run = WalkX0 - StackCutX, rise = WingTop - StackCutY, slope = Mathf.Sqrt(run * run + rise * rise), deep = .6f;
                Vector2 down = new Vector2(-rise, -run) / slope;   // into the stack, square to the cut
                var mid = new Vector2((WalkX0 + StackCutX) * .5f, (StackCutY + WingTop) * .5f) + down * deep * .5f;
                YardKit.Box(b.parent, "KS loft hay stack W cut", V(mid.x, mid.y, (StackZ0 + WingZ1 - Wall) * .5f), V(slope, deep, WingZ1 - Wall - StackZ0),
                            Look.NoClimb, YardKit.Solid.NoClimb, Quaternion.Euler(0f, 0f, 180f - Mathf.Atan2(rise, run) * Mathf.Rad2Deg));
            }
            Block(b, "KS loft hay stack E", WalkX1, InX1, LoftY - LoftFloor, WingTop, StackZ0, DoorZ0);
            Block(b, "KS loft hay stack E", WalkX1, InX1, LoftY - LoftFloor, WingTop, DoorZ1, WingZ1 - Wall);
            Block(b, "KS loft hay stack N", WalkX0, WalkX1, LoftY - LoftFloor, WingTop, DoorZ1, WingZ1 - Wall);
            float z = StackZ0;
            for (int i = 0; i < T.HatchZ.Length; i++)
            {
                float h0 = T.HatchZ[i] - T.HatchL * .5f, h1 = T.HatchZ[i] + T.HatchL * .5f, hole1 = h1 + LadderHole;
                Deck(b, "KS loft walkway", WalkX0, WalkX1, z, h0, LoftY, LoftFloor);
                Deck(b, "KS loft walkway by a ladder hole", LadderX, WalkX1, h1, hole1, LoftY, LoftFloor);
                Block(b, "KS ladder hole rail", WalkX0, LadderX, LoftY, LoftY + 1f, hole1, hole1 + .1f);
                StallPit(b, i);
                z = hole1;
            }
            Deck(b, "KS loft walkway", WalkX0, WalkX1, z, DoorZ1, LoftY, LoftFloor);
            Deck(b, "KS loft passage to the hay door", WalkX1, InX1, DoorZ0, DoorZ1, LoftY, LoftFloor);
            // Hay bales stacked along the stacks' faces (the look of a loft; pictures on the slate).
            for (float zz = StackZ0 + .6f; zz < DoorZ0 - .5f; zz += 2.4f)
            {
                Picture(b.parent, "KS loft bale", V(WalkX0 - .2f, LoftY + .3f, zz), V(.5f, .55f, 1.1f), Straw);
                Picture(b.parent, "KS loft bale", V(WalkX1 + .2f, LoftY + .3f, zz + 1.2f), V(.5f, .55f, 1.1f), Straw);
            }
        }

        // A column of hay bales (0.55 m a bale, 0.9 m deep) across the wing's inside: climbed (orange).
        static GameObject Column(CourseBuilder b, string name, float z0, float baseY, int c)
        {
            float z = z0 + c * T.BaleD, top = baseY + (c + 1) * T.BaleH;
            var go = YardKit.Span(b.parent, name, V(InX0, baseY, z), V(InX1, top, z + T.BaleD), Look.Climb, YardKit.Solid.Solid);
            go.AddComponent<CourseFloor>();
            return go;
        }

        // The stall under hatch i: a heap of hay 2.4 m high to land on (4.2 m down from the walkway: a knockdown), walls that
        // cannot be held, and the stall's ladder up through the hole north of the hatch (its west face climbed, the top-out
        // onto the walkway east of the hole).
        static void StallPit(CourseBuilder b, int i)
        {
            float h = T.HatchZ[i], z0 = h - PitHalf, z1 = h + PitHalf, roof = LoftY - LoftFloor;
            var heap = YardKit.Span(b.parent, "KS stall hay heap " + (i + 1), V(PitX0, 0f, z0), V(PitX1, StallHay, z1), Straw, YardKit.Solid.NoClimb);
            heap.AddComponent<CourseFloor>();
            Block(b, "KS stall wall W", PitX0 - .2f, PitX0, 0f, roof, z0 - .2f, z1 + .2f);
            Block(b, "KS stall wall E", PitX1, PitX1 + .2f, 0f, roof, z0 - .2f, z1 + .2f);
            Block(b, "KS stall wall S", PitX0, PitX1, 0f, roof, z0 - .2f, z0);
            Block(b, "KS stall wall N", PitX0, PitX1, 0f, roof, z1, z1 + .2f);
            float h1 = h + T.HatchL * .5f;
            // 5 cm proud of the walkway's edge, so the climb holds the ladder to the top.
            YardKit.Span(b.parent, "KS stall ladder " + (i + 1), V(LadderX - .05f, StallHay, h1), V(LadderX + .2f, LoftY, h1 + LadderHole), Look.Climb, YardKit.Solid.Solid);
        }

        // ------------------------------------------------------------------ the ramp down from the hay door (blue: a way down)

        static void LoftRamp(CourseBuilder b)
        {
            var ramp = b.SlopeX("KS loft ramp", DoorZ0, DoorZ1, RampTopX, RampFootX, LoftY, 0f, 1f, 0f, Look.Down);
            ramp.AddComponent<CourseFloor>().sloped = true;
            foreach (float z in new[] { DoorZ0 - .1f, DoorZ1 + .1f })
                b.SlopeBetween("KS loft ramp rail", V(RampTopX, LoftY, z), V(RampFootX, 0f, z), .2f, 0f, 1f, Look.NoClimb, true);
            foreach (float x in new[] { -26f, -20f, -15f })
            {
                float top = LoftY * (x - RampFootX) / (RampTopX - RampFootX);
                Picture(b.parent, "KS loft ramp post", V(x, (top - 1f) * .5f, (DoorZ0 + DoorZ1) * .5f), V(.4f, Mathf.Max(.1f, top - 1f), 2.4f), Wood);
            }
        }

        // ------------------------------------------------------------------ the yard and the ditch

        static void Yard(CourseBuilder b)
        {
            Ground(b, "KS yard south", DitchX0, DitchX1, WingZ0, DitchZ0, 0f);
            Ground(b, "KS ditch floor", DitchX0, DitchX1, DitchZ0, DitchZ1, DitchY);
            Ground(b, "KS yard north", DitchX0, DitchX1, DitchZ1, WingZ1, 0f);
            Ground(b, "KS yard north end", WestX0, EastX1, WingZ1, YardZ1, 0f);
            // The ditch's planked sides (not held: its one way out is the ramp up the north side), 5 cm proud of the banks.
            Block(b, "KS ditch side N", DitchX0, DitchX1, DitchY, 0f, DitchZ1 - .05f, DitchZ1 + .5f);
            Block(b, "KS ditch side S", DitchX0, DitchX1, DitchY, 0f, DitchZ0 - .5f, DitchZ0 + .05f);
            // Its one way out: a ramp up along the north side (from the east, 17 degrees).
            b.RampX("KS ditch ramp", DitchZ1 - .05f - DitchRampW, DitchZ1 - .05f, DitchRampX1, DitchRampX0, DitchY, 0f, 1f);
            for (float x = DitchX0 + 1f; x < DitchX1; x += 2.4f)
            {
                Picture(b.parent, "KS ditch plank N", V(x, DitchY + 1.25f, DitchZ1 - .07f), V(.12f, 2.5f, .04f), Wood);
                Picture(b.parent, "KS ditch plank S", V(x, DitchY + 1.25f, DitchZ0 + .07f), V(.12f, 2.5f, .04f), Wood);
            }
            // The yard's far walls (where only a fall from the bridge lands).
            Block(b, "KS yard wall W", WestX0 - Wall, WestX0, 0f, 5f, WingZ1, YardZ1);
            Block(b, "KS yard wall E", EastX1, EastX1 + Wall, 0f, 5f, TowerZ1, YardZ1);
            Block(b, "KS yard wall N", WestX0 - Wall, EastX1 + Wall, 0f, 5f, YardZ1, YardZ1 + Wall);
            // A wash place and hay by the yard's walls (props, off the way).
            Picture(b.parent, "KS yard trough", V(-24f, .45f, 30f), V(3f, .9f, 1f), Wood);
            Picture(b.parent, "KS yard hay", V(22f, .6f, 76f), V(2.4f, 1.2f, 1.2f), Straw);
            Picture(b.parent, "KS yard hay", V(-24f, .6f, 78f), V(1.2f, 1.2f, 2.4f), Straw);
        }

        // ------------------------------------------------------------------ ③ the training ring

        static Vector3 OnRing(float degrees, float y) =>
            V(RingX + RingR * Mathf.Cos(degrees * Mathf.Deg2Rad), y, RingZ + RingR * Mathf.Sin(degrees * Mathf.Deg2Rad));

        static void Ring(CourseBuilder b)
        {
            // The rail fence (not held), open at the north gate (wide: the ramp's foot opens onto it) and the south-east gate,
            // and over the ditch.
            void Arc(float from, float to)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt((to - from) / 8f));
                for (int k = 0; k < n; k++)
                {
                    float a0 = from + (to - from) * k / n, a1 = from + (to - from) * (k + 1) / n;
                    Vector3 p = OnRing(a0, 0f), q = OnRing(a1, 0f), mid = (p + q) * .5f;
                    if (mid.z > DitchZ0 - .6f && mid.z < DitchZ1 + .6f) continue;
                    var turn = Quaternion.LookRotation(q - p, Vector3.up);
                    YardKit.Box(b.parent, "KS ring fence", V(mid.x, FenceH * .5f, mid.z), V(.12f, FenceH, Vector3.Distance(p, q) + .05f), Look.NoClimb, YardKit.Solid.NoClimb, turn);
                    YardKit.Cylinder(b.parent, "KS ring fence post", V(p.x, FenceH * .5f + .05f, p.z), Vector3.up, .2f, FenceH + .1f, Wood, YardKit.Solid.None);
                }
            }
            Arc(GateN + 20f, 360f + GateSE - 5f);
            Arc(GateSE + 5f, GateN - 5f);
            // The sand ruled in 6 m squares round the pads (lines, pictures), on both banks.
            foreach (float x in new[] { -9f, -3f, 3f, 9f, 15f })
            {
                float s = Mathf.Sqrt(RingR * RingR - (x - RingX) * (x - RingX));
                float lo = RingZ - s, hi = RingZ + s;
                Picture(b.parent, "KS ring line", V(x, .006f, (lo + DitchZ0) * .5f), V(.08f, .01f, DitchZ0 - lo), Line);
                Picture(b.parent, "KS ring line", V(x, .006f, (DitchZ1 + hi) * .5f), V(.08f, .01f, hi - DitchZ1), Line);
            }
            foreach (float z in new[] { 41.5f, 59.5f })
            {
                float s = Mathf.Sqrt(RingR * RingR - (z - RingZ) * (z - RingZ));
                Picture(b.parent, "KS ring line", V(RingX, .006f, z), V(2f * s, .01f, .08f), Line);
            }
            // The trainer on his stand, west of the north pads.
            Block(b, "KS trainer's stand", Trainer.x - .8f, Trainer.x + .8f, 0f, 1.2f, Trainer.y - .8f, Trainer.y + .8f);
            Person(b.parent, "KS trainer", V(Trainer.x, 1.2f, Trainer.y), Figure);
        }

        // ------------------------------------------------------------------ ④ the east wing: the forge stair and the roof

        static void EastWing(CourseBuilder b)
        {
            // The forge below (its walls not held); its top at the eaves is the west gutter's floor.
            Mass(b, "KS east wing", EastX0, EastX1, 0f, EaveY, WingZ0, WingZ1);
            Block(b, "KS gutter lip", EastX0, EastX0 + .2f, EaveY, EaveY + Lip, LandZ0, WingZ1);
            foreach (float z in GutterWalls)
                Block(b, "KS gutter wall", EastX0 + .2f, GutterX1 + .1f, EaveY, EaveY + 1.5f, z - .15f, z + .15f);
            // The roof: the west slope at 60 degrees (slid down, not held), the ridge catwalk (its edges not held), the ridge
            // cap south of the roof's landing, the east slope, the catwalk's east rail.
            var west = b.SlopeX("KS east wing roof W", WingZ0, WingZ1, GutterX1, CatX0, EaveY, RoofY, .6f, 0f, Look.NoClimb, true);
            west.name = "KS east wing roof W (60 degrees)";
            b.SlopeX("KS east wing roof E", WingZ0, WingZ1, CatX1, EastX1, RoofY, EaveY, .6f, 0f, Look.NoClimb, true);
            Deck(b, "KS ridge catwalk", CatX0, CatX1, CatZ0, CatZ1, RoofY, .4f);
            Block(b, "KS ridge cap", CatX0, CatX1, RoofY - 1f, RoofY + .8f, WingZ0, CatZ0);
            Block(b, "KS catwalk rail E", CatX1 - .15f, CatX1, RoofY, RoofY + Parapet, LandZ1, CatZ1);
            // The forge stair up the wing's yard wall (19.3 degrees), its rail, the roof's landing (green) and its rails.
            b.Ramp("KS forge stair", StairX0, StairX1, StairZ0, StairZ1, 0f, RoofY, 3.5f);
            b.SlopeBetween("KS forge stair rail", V(StairX0 - .1f, 0f, StairZ0), V(StairX0 - .1f, RoofY, StairZ1), .2f, 0f, 1.1f, Look.NoClimb, true);
            Deck(b, "KS roof landing", LandX0, CatX1, LandZ0, LandZ1, RoofY, .4f, Look.Rest);
            Block(b, "KS roof landing rail W", LandX0, LandX0 + .2f, RoofY, RoofY + Parapet, LandZ0, LandZ1);
            Block(b, "KS roof landing rail N", LandX0, EastX0, RoofY, RoofY + Parapet, LandZ1 - .2f, LandZ1);
            Block(b, "KS roof landing rail S", EastX0, CatX0, RoofY, RoofY + Parapet, LandZ0, LandZ0 + .2f);
            // The forge's glow at its yard door and its anvil (pictures).
            Picture(b.parent, "KS forge door", V(EastX0 - .02f, 1.4f, 62f), V(.04f, 2.8f, 2.4f), Soot);
            Picture(b.parent, "KS forge anvil", V(28.6f, .45f, 64f), V(.6f, .9f, 1.1f), Iron);
        }

        // ------------------------------------------------------------------ ⑤ the wing-end tower

        static void Tower(CourseBuilder b)
        {
            Mass(b, "KS wing-end tower", TowerX0, TowerX1, 0f, TowerY, TowerZ0, TowerZ1);
            Block(b, "KS tower parapet W", TowerX0, TowerX0 + .3f, TowerY, TowerY + Parapet, TowerZ0, TowerZ1);
            Block(b, "KS tower parapet E", TowerX1 - .3f, TowerX1, TowerY, TowerY + Parapet, TowerZ0, TowerZ1);
            Block(b, "KS tower parapet S", TowerX0, TackX0, TowerY, TowerY + Parapet, TowerZ0, TowerZ0 + .3f);
            Block(b, "KS tower parapet S", TackX1, TowerX1, TowerY, TowerY + Parapet, TowerZ0, TowerZ0 + .3f);
            Block(b, "KS tower parapet N", BridgeX1, TowerX1, TowerY, TowerY + Parapet, TowerZ1 - .3f, TowerZ1);
            // The harness rack where the groom hangs what he lifts (a picture).
            Picture(b.parent, "KS harness rack", V(38.6f, TowerY + 1f, 88f), V(.3f, 2f, 3f), Wood);
            for (int k = 0; k < 4; k++) Picture(b.parent, "KS harness on the rack", V(38.4f, TowerY + 1.2f, 86.9f + .75f * k), V(.1f, .9f, .35f), Look.Climb);
        }

        // ------------------------------------------------------------------ ⑥ the gatehouse bridge

        static void Bridge(CourseBuilder b)
        {
            Deck(b, "KS gatehouse bridge", BridgeX0, BridgeX1, BridgeZ0, BridgeZ1, TowerY, .5f);
            Block(b, "KS bridge parapet S", BridgeX0, TowerX0, TowerY, TowerY + Parapet, BridgeZ0, BridgeZ0 + .2f);
            Block(b, "KS bridge parapet N", BridgeX0, BridgeX1, TowerY, TowerY + Parapet, BridgeZ1 - .2f, BridgeZ1);
            Block(b, "KS bridge parapet E", BridgeX1 - .2f, BridgeX1, TowerY, TowerY + Parapet, BridgeZ0, BridgeZ1);
            foreach (float x in new[] { 12f, 20f, 28f })
                Block(b, "KS bridge pier", x - .6f, x + .6f, 0f, TowerY - .5f, BridgeZ0 + 1f, BridgeZ1 - 1f);
        }

        // ------------------------------------------------------------------ the gatehouse and the exit

        static void Gatehouse(CourseBuilder b)
        {
            Mass(b, "KS gatehouse", GateX0, GateX1, 0f, TowerY, GateZ0, GateZ1);
            Block(b, "KS gatehouse parapet W", GateX0, GateX0 + .2f, TowerY, TowerY + Parapet, GateZ0, GateZ1);
            Block(b, "KS gatehouse parapet S", GateX0, GateX1, TowerY, TowerY + Parapet, GateZ0, GateZ0 + .2f);
            Block(b, "KS gatehouse parapet E", GateX1 - .2f, GateX1, TowerY, TowerY + Parapet, GateZ0, BridgeZ0);
            Block(b, "KS gatehouse parapet E", GateX1 - .2f, GateX1, TowerY, TowerY + Parapet, BridgeZ1, GateZ1);
            Block(b, "KS gatehouse parapet N", GateX0, -ExitHalf, TowerY, TowerY + Parapet, GateZ1 - .2f, GateZ1);
            Block(b, "KS gatehouse parapet N", ExitHalf, GateX1, TowerY, TowerY + Parapet, GateZ1 - .2f, GateZ1);
            foreach (float x in new[] { GateX0, GateX1 })
                foreach (float z in new[] { GateZ0, GateZ1 })
                    YardKit.Cylinder(b.parent, "KS gatehouse turret", V(x, 7f, z), Vector3.up, 3f, 14f, Look.NoClimb, YardKit.Solid.NoClimb);
            // The north arch the knights ride out under (its posts not held), the shut gates on the south face (pictures).
            foreach (float s in new[] { -1f, 1f })
                Block(b, "KS exit arch post", s * ExitHalf + (s < 0f ? -.4f : 0f), s * ExitHalf + (s < 0f ? 0f : .4f), TowerY, TowerY + 4f, GateZ1 - .4f, GateZ1);
            Picture(b.parent, "KS exit arch", V(0f, TowerY + 4.3f, GateZ1 - .2f), V(2f * ExitHalf + .8f, .6f, .4f), Look.NoClimb);
            Picture(b.parent, "KS gatehouse gates", V(0f, 3f, GateZ0 - .03f), V(6f, 6f, .06f), Wood);
            Picture(b.parent, "KS gatehouse banner", V(-4.5f, TowerY - 3f, GateZ1 + .03f), V(1.6f, 4f, .04f), Look.Comb);
        }
    }
}
