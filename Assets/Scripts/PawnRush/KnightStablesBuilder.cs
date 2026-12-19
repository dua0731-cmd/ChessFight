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
        // The stall rows' lean-to roofs, as in the concept sheet's stable (the user, 12-10: "사진 구간 마구간 같이 지붕을 /
        // 형식으로 다듬어"): each from its outer wall (StallRoofBack high) down over its half-doors to StallRoofEave, StallRoofOver
        // out over the aisle, on a timber frame - posts at the partitions, an eave beam, braces and rafters; the aisle between
        // the two eaves open to the sky.
        public const float StallRoofBack = 6f, StallRoofEave = 3.2f, StallRoofOver = .3f, StallRoofT = .25f;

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
        // The wing as the concept sheet's hay barn (the user, 12-10: "여기도 시트 처럼 손질 해"): a slate gable over it, its
        // eaves WingEave high on the walls' line, the ridge WingRidge over its middle, WingOver past the walls (not held: the
        // camera stays under it); a timber frame - wall plates on posts over the walls, a truss at each of WingTrussZ (tie
        // beam, king post, struts, rafters), posts on the hay stacks' faces under them - the stacks' faces drawn as courses of
        // bales, and the yard face as the sheet's open front: posts, the gallery beam at the loft's floor, braces, the bales
        // behind (pictures). The trusses stand clear of the hands, their brooms' handles, the hatches and the ladder holes
        // (between hole i and the next hand: z 37.5 - 39.6, 44.5 - 46.6, 51.5 - 53.6, from 58.5).
        public const float WingEave = 12f, WingRidge = 14.6f, WingOver = .6f, WingRoofT = .3f;
        public static readonly float[] WingTrussZ = { WingZ0 + .15f, 22f, 29.5f, 38.5f, 45.5f, 52.5f, 59.5f, 65.2f, 72f, 79f, WingZ1 - .15f };

        // ------------------------------------------------------------------ the yard and the ring (③)
        public const float RingX = 0f, RingZ = 50f, RingR = 20f, FenceH = 1.6f, GateN = 110f, GateSE = -45f;
        public const float DitchX0 = -30f, DitchX1 = 30f, DitchZ0 = 47f, DitchZ1 = 53.5f;
        // The ditch water's face (Z2_R15_ditch_water, z2_r1095_models.py WATER_Y): a dead zone just under it.
        public const float DitchWaterY = -.5f;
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
        public const float BridgeX0 = 8f, BridgeX1 = 38f, BridgeZ0 = 94f, BridgeZ1 = 104f, BoardH = 2.6f, KnHalfX = 1.3f, KnTopHalfX = .85f;
        // ⑥ (the user, 12-10: "말 위에 타서 말이 엉덩이를 들고 일어나게", "말 안장이랑 말 사이즈 처럼", "가운데 조망 폭을
        // 줄여주고 말 사이즈를 키워", then after the concept art "컨셉 시트에 말 방향 각도를 맞춰주고 공간을 더 확보 해",
        // "시트처럼 계단을 타고 말을 탈 때 작은 계단을 둬서", "가운데도 시트 처럼 쇠 창살로 바꿔주고 이 구간 폭을 약간만
        // 넓히고", and "시트는 지푸라기 위에 말이 있는데 지금은 지푸라기 뒤에 말이 있잖아 다시 시트 보고 말 사이즈랑 그 주변
        // 여유 공간 체크 한다음 시트 처럼 똑같이 하라고"). Measured on the sheet: the stalls' straw floor is raised two stone
        // steps over the deck and the knights stand on it; a knight is about 1.3 times as long as its back is high, and with
        // its head it fills about 80 % of its stall's width; its rump almost at the iron bars in the middle; before its chest
        // about a third of the stall is open straw under its head; the small wooden block of two steps stands on the straw
        // before its saddle, its top at the knight's belly; tall stone walls at both sides. So: the straw (KnFloorH over the
        // deck, from KnStrawX0 to KnStrawX1, a stone step at each end) under all five rows; a knight 2.6 m long (KnLength),
        // 1.0 m wide, its belly 1.0 m and its back (the saddle) 1.9 m over the straw; along the bridge its back runs from
        // x + KnBackX0 (west) to x + KnBackX1 (east), across it LanesZ ± KnBackHalfZ; the block (0.5, 1.0 m) at its east flank
        // to x + KnBlockX; KnRumpGap from its rump to the bars; KnNook of straw before its chest to the wall's plank lining,
        // closed at its west side by a stall divider (KnDividerH, not held) so the nook is a dead end; the parapets KnWallH
        // high along the stalls. So the only way past a row is over a back. Bucking, it lifts its rump about its front feet.
        public const float KnBackX0 = -.5f, KnBackX1 = .5f, KnBlockX = 1.2f, KnBackH = 1.9f, KnBellyY = 1f, KnBackHalfZ = 1.3f;
        public const float KnLength = 2.6f, KnHalfW = .5f, KnWire = .6f, KnRumpGap = .25f, KnNook = 1.5f, KnLining = .15f, KnDividerH = 2.6f;
        public const float KnFloorH = .8f, KnStoneH = .4f, KnStoneD = .9f, KnStrawX0 = 8.9f, KnStrawX1 = 30.35f, KnWallH = 4f;
        public const float KnWoodX = 1.2f, KnWoodMidX = .85f, KnWoodHalfZ = .72f, KnWoodH = .5f, KnWoodTop = 1f;
        public const float GateX0 = -8f, GateX1 = 8f, GateZ0 = 90f, GateZ1 = 106f, ExitHalf = 2f;
        // As in the concept sheet (the user, 12-10: "여기 구조를 시트처럼 더 크고 두껍게 해주고 시트랑 계속 보고 레벨 디자인 건축 다듬어"): the bridge's walls BridgeWallT thick,
        // merlons on them; the gatehouse's walls GateWallT thick and GateWallH high (over a jump); two round towers GateTowerR
        // round at (GateTowerX, GateTowerZS / GateTowerZN), GateTowerTop over its top, under slate cones, flanking the bridge's
        // end with a timber gate frame GateFrameH high between them, its posts' inner faces at GatePostZ0 / GatePostZ1; the
        // exit under a thick stone arch beside the north one. No towers in the west half (the user, 12-10: "빼서 마당
        // 넓혀주고"): the court is open from the gate frame to the west wall.
        public const float BridgeWallT = 1f, GateWallT = .8f, GateWallH = 1.6f, GateTowerR = 3f, GateTowerX = 5.5f, GateTowerZS = 93f, GateTowerZN = 104f;
        public const float GateTowerTop = 7.5f, GateFrameH = 4.6f, GatePostZ0 = 96.2f, GatePostZ1 = 100.8f, KnPostGap = 1.15f;

        // ------------------------------------------------------------------ materials (pictures; the faces use Look's)
        static Material Wood => Arena.Lit("M_StablesWood", Arena.Hex("#9B6B3E"), 0f, .8f);
        static Material KnightWood => Arena.Lit("M_StablesKnight", Arena.Hex("#7A4E2E"), 0f, .6f);
        static Material Mane => Arena.Lit("M_StablesMane", Arena.Hex("#3B2A1E"), 0f, .7f);
        static Material Figure => Arena.Lit("M_StablesFigure", Arena.Hex("#C9A77A"), 0f, .85f);
        static Material Straw => Arena.Lit("M_StablesStraw", Arena.Hex("#D9B65A"), 0f, .95f);
        static Material PadStone => Arena.Lit("M_StablesPad", Arena.Hex("#CFC6B4"), 0f, .8f);
        static Material Shadow => Arena.Lit("M_StablesShadow", Arena.Hex("#2A2622"), 0f, .9f);
        static Material Cloth => Arena.Lit("M_StablesCloth", Arena.Hex("#F2EDE0"), 0f, .85f);
        static Material Line => Arena.Lit("M_StablesSandLine", Arena.Hex("#D6A470"), 0f, .95f);   // R1072 (12-13, the user: "흐리게 해"): a shade under the ring's sand, not a dark line
        static Material Soot => Arena.Lit("M_StablesSoot", Arena.Hex("#3A3330"), 0f, .7f);
        static Material Gold => Arena.Lit("M_StablesGold", Arena.Hex("#C9972E"), .1f, .45f);
        static Material Arrow => Arena.Lit("M_StablesArrow", Arena.Hex("#FFD45A"), .7f, .5f);
        static Material Iron => YardKit.Iron;
        static Material Roof => Arena.Lit("M_StablesTowerRoof", Arena.Hex("#4A5573"), 0f, .7f);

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
            WingBarn(b);
            Necks(b);
            HayStair(b);
            Hatches(b);
            TrainingKnights(b);
            Chimneys(b);
            Tack(b);
            BuckingRows(b);
            SheetDressing(b);
            TheWay(b);
            Course(b);

            stables.GetComponent<PawnRushSection>().Describe(KnightStablesSection.Id, KnightStablesSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, KnightStablesSection.Entry, KnightStablesSection.Exit, 0f, Beats());
            // 12-12: the zones' models over the grey box, laid while every device is still at its reference pose (Play only)
            if (Application.isPlaying) content.AddComponent<KnightStablesDressing>().DressNow();
            if (Application.isPlaying) content.AddComponent<CameraShells>();   // 12-16: the models as walls for the follow camera only
            if (Application.isPlaying) content.AddComponent<KnightStablesSound>();   // 12-19: the devices' sounds (beat ① first)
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

        // R1087: the stone walls wear the concept's cream ashlar (R01 of the zone notes), a picture laid in world space
        // (Resources/PR_CreamAshlar, shader ChessFight/WorldTiled). Still a face that cannot be held: same collider, same
        // NoClimb; only the slate colour gives way to the stone. Missing (a build without it): slate as before.
        static Material ashlar;
        static Material Ashlar
        {
            get
            {
                if (ashlar == null) ashlar = Resources.Load<Material>("PR_CreamAshlar");
                return ashlar != null ? ashlar : Look.NoClimb;
            }
        }

        // R1095 Z1 (12-13, the user "바닥 적용해"): zone 1's walked floors wear the concept's floors, pictures laid in world
        // space like the ashlar (Resources/PR_KS_Floor_<name>: AisleSand, LoftPlanks, YardPaving; shader ChessFight/WorldTiled).
        // Only the look: same boxes, same colliders, same CourseFloor; the dressing keeps them uncovered like the grey floor.
        // Missing (a build without them): the grey floor as before.
        static readonly System.Collections.Generic.Dictionary<string, Material> floorPics = new System.Collections.Generic.Dictionary<string, Material>();
        static Material FloorPic(string name)
        {
            if (!floorPics.TryGetValue(name, out var m) || m == null)
                floorPics[name] = m = Resources.Load<Material>("PR_KS_Floor_" + name);
            return m != null ? m : Look.Floor;
        }

        // A stone wall that cannot be held, x0..x1, y0..y1, z0..z1 (Block in the ashlar).
        static GameObject Stone(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
            YardKit.Span(b.parent, name, V(x0, y0, z0), V(x1, y1, z1), Ashlar, YardKit.Solid.NoClimb);

        // A floor walked on whose edges cannot be held (a fall is a fall): grey, `thick` deep under `top`.
        static GameObject Deck(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top, float thick, Material material = null)
        {
            var go = YardKit.Span(b.parent, name, V(x0, top - thick, z0), V(x1, top, z1), material != null ? material : Look.Floor, YardKit.Solid.NoClimb);
            go.AddComponent<CourseFloor>();
            return go;
        }

        // A building's mass whose top is walked on: slate sides, a grey top.
        // (R1087: its sides in the ashlar - every mass here is a stone building: the east wing, the tower, the gatehouse.)
        // R1095 Z3: `top`, the top's picture (FloorPic) where the zone has one; grey without.
        static GameObject Mass(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1, Material top = null)
        {
            var go = Stone(b, name, x0, x1, y0, y1, z0, z1);
            go.AddComponent<CourseFloor>();
            YardKit.Span(b.parent, name + " top", V(x0, y1 - .01f, z0), V(x1, y1 + .005f, z1), top != null ? top : Look.Floor, YardKit.Solid.None);
            return go;
        }

        // A plain ground floor (grey, its 1 m edge only under ground or against a wall).
        static GameObject Ground(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top, Material material = null)
        {
            var go = YardKit.Span(b.parent, name, V(x0, top - 1f, z0), V(x1, top, z1), material != null ? material : Look.Floor, YardKit.Solid.Solid);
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
            Ground(b, "KS forecourt", -CourtX, CourtX, CourtZ0, BarZ0 + Wall, 0f, FloorPic("YardPaving"));
            Stone(b, "KS forecourt wall W", -CourtX - Wall, -CourtX, 0f, 4f, CourtZ0, BarZ0);
            Stone(b, "KS forecourt wall E", CourtX, CourtX + Wall, 0f, 4f, CourtZ0, BarZ0);
            // A water trough and a mounting block by the walls (props).
            Picture(b.parent, "KS forecourt trough", V(-9f, .45f, 1f), V(1f, .9f, 3f), Wood);
            Picture(b.parent, "KS forecourt mounting block", V(9f, .4f, 2f), V(1.2f, .8f, 1.2f), Look.NoClimb);
        }

        // ------------------------------------------------------------------ ① the south bar: the stall aisle

        static void SouthBar(CourseBuilder b)
        {
            Ground(b, "KS stall aisle floor", BarX0 + Wall, BarX1 - Wall, BarZ0 + Wall, BarZ1 - Wall, 0f, FloorPic("AisleStraw"));   // R1072 Z1: straw, the user "극 사실적인 건초"
            Stone(b, "KS south bar wall S W", BarX0, -DoorX, 0f, BarEave, BarZ0, BarZ0 + Wall);
            Stone(b, "KS south bar wall S E", DoorX, BarX1, 0f, BarEave, BarZ0, BarZ0 + Wall);
            Stone(b, "KS south bar door lintel", -DoorX, DoorX, 4.5f, BarEave, BarZ0, BarZ0 + Wall);
            Stone(b, "KS south bar wall W", BarX0, BarX0 + Wall, 0f, BarEave, BarZ0, BarZ1);
            Stone(b, "KS south bar wall E", BarX1 - Wall, BarX1, 0f, BarEave, BarZ0, BarZ1);
            Stone(b, "KS south bar wall N", WestX1, BarX1, 0f, BarEave, BarZ1 - Wall, BarZ1);
            // The aisle ends at the door: the feed room's wall (the way turns west at once).
            // R1072 12-17 (the user, a picture over the stall roofs: "나이트 마구간 여기 블록 아웃으로 된 부분 교체 해"): no model
            // covers this mass - only the merlons on the outer walls - so its aisle-end face and its 36 x 13 m top showed as
            // grey-box slate. Now a stone mass like the others (the clock tower's stones over its faces,
            // KnightStablesDressing.Walls) under a merlon-ringed roof walk in the tower walk's flags (a picture, no collider).
            // The same box, collider and NoClimb as before: only the look changes, nothing walks it.
            Stone(b, "KS feed room and the east stalls", AisleEndX, BarX1 - Wall, 0f, BarEave, BarZ0 + Wall, BarZ1 - Wall);
            YardKit.Span(b.parent, "KS feed room roof walk", V(AisleEndX, BarEave - .01f, BarZ0 + Wall), V(BarX1 - Wall, BarEave + .005f, BarZ1 - Wall),
                         FloorPic("Z3TowerWalk"), YardKit.Solid.None);
            // The door's passage through the south stalls, and the wall between the hay stair and the north stalls.
            Block(b, "KS door passage wall W", -DoorX - .2f, -DoorX, 0f, 3f, BarZ0 + Wall, AisleZ0);
            Block(b, "KS door passage wall E", DoorX, DoorX + .2f, 0f, 3f, BarZ0 + Wall, AisleZ0);
            Stone(b, "KS hay stair wall E", InX1, WestX1, 0f, WingTop, AisleZ1, WingZ0);
            // Half-doors (1 m: not jumped, not held) and the stalls behind them, partitions every 5 m.
            // Each stretching knight's half-door has a notch its low neck comes out through (the user's sketch, 12-10).
            HalfDoors(b, "KS half-doors S", -1, InX0, -DoorX - .2f, AisleZ0 - .2f, AisleZ0);
            HalfDoors(b, "KS half-doors N", 1, InX1, AisleEndX, AisleZ1, AisleZ1 + .2f);
            foreach (float x in new[] { -33.5f, -28.5f, -23.5f, -18.5f, -13.5f, -8.5f })
                Block(b, "KS stall partition S", x - .1f, x + .1f, 0f, 2.6f, BarZ0 + Wall, AisleZ0 - .2f);
            foreach (float x in new[] { -28.5f, -23.5f, -18.5f, -13.5f, -8.5f, -3.5f })
                Block(b, "KS stall partition N", x - .1f, x + .1f, 0f, 2.6f, AisleZ1 + .2f, BarZ1 - Wall);
            StallRoof(b, -1, InX0, AisleEndX, new[] { -DoorX, DoorX, -8.5f, -13.5f, -18.5f, -23.5f, -28.5f, -33.5f, InX0 + .15f, AisleEndX - .15f });
            StallRoof(b, 1, InX1, AisleEndX, new[] { -3.5f, -8.5f, -13.5f, -18.5f, -23.5f, -28.5f, InX1 + .15f, AisleEndX - .15f });
            // Calm knights in the stalls with no stretching knight (pictures, their heads inside).
            foreach (float x in new[] { -36.5f, -26f, -16f, -6f })
                StallKnight(b.parent, "KS calm knight S", V(x, 0f, 6.9f), 1f, true);
            foreach (float x in new[] { -21f, -11f, -1f })
                StallKnight(b.parent, "KS calm knight N", V(x, 0f, 15.1f), -1f, true);
            // The hay racks on the aisle's far side that the stretching knights reach for.
            for (int i = 0; i < T.NeckX.Length; i++)
            {
                if (!NeckRackHung(i)) continue;
                float far = T.NeckSide[i] > 0 ? AisleZ0 - .1f : AisleZ1 + .1f;
                Picture(b.parent, "KS hay rack", V(T.NeckX[i], 1.25f, far), V(1f, .5f, .35f), Straw);
            }
        }

        // R1072 (12-16, the user: "계단 옆에 삐져나온 모델이 있음"): the rack across from the last knight (x -31) fell on the hay
        // stair's mouth (x -31.5 .. -30.5, west of the stone between the stair and the north stalls): it stuck out past the
        // stone's corner, its end in the roof post. No rack there (the knight's neck still reaches across; it is a picture only).
        public static bool NeckRackHung(int i) => T.NeckSide[i] > 0 || T.NeckX[i] - .5f >= InX1;

        // A stall row's lean-to roof (`side` -1 the south row, +1 the north row) from x0 to x1: the slope from the outer wall
        // down to the eave over the aisle (not held), and its timber frame at `posts` (pictures).
        static void StallRoof(CourseBuilder b, int side, float x0, float x1, float[] posts)
        {
            float back = side < 0 ? BarZ0 + Wall : BarZ1 - Wall, door = side < 0 ? AisleZ0 : AisleZ1, eave = door - side * StallRoofOver;
            float rise = (StallRoofBack - StallRoofEave) / Mathf.Abs(eave - back);
            float RoofAt(float z) => StallRoofEave + rise * Mathf.Abs(eave - z);
            string row = side < 0 ? " S" : " N";
            b.Slope("KS stall roof" + row, x0, x1, back, eave, StallRoofBack, StallRoofEave, StallRoofT, 0f, Roof, true);
            float beamZ = door + side * .05f, beamTop = RoofAt(beamZ) - StallRoofT * 1.15f;
            Picture(b.parent, "KS stall roof eave beam" + row, V((x0 + x1) * .5f, beamTop - .15f, beamZ), V(x1 - x0, .3f, .3f), Wood);
            foreach (float x in posts)
            {
                Picture(b.parent, "KS stall roof post" + row, V(x, (beamTop - .3f) * .5f, beamZ), V(.25f, beamTop - .3f, .25f), Wood);
                foreach (float s in new[] { -1f, 1f })
                    if (x + s * .5f > x0 && x + s * .5f < x1)
                        Picture(b.parent, "KS stall roof brace" + row, V(x + s * .32f, beamTop - .62f, beamZ), V(.12f, .75f, .12f), Wood, Quaternion.Euler(0f, 0f, -s * 45f));
                Vector3 hi = V(x, StallRoofBack - StallRoofT * 1.15f - .1f, back), lo = V(x, RoofAt(eave) - StallRoofT * 1.15f - .1f, eave);
                YardKit.Slab(b.parent, "KS stall roof rafter" + row, hi, lo, .18f, .2f, Wood, YardKit.Solid.None);
            }
        }

        // ------------------------------------------------------------------ ①→②, ② the west wing

        static void WestWing(CourseBuilder b)
        {
            Stone(b, "KS west wing wall W", WestX0, WestX0 + Wall, 0f, WingTop, WingZ0, WingZ1);
            Stone(b, "KS west wing wall E", InX1, WestX1, 0f, WingTop, WingZ0, DoorZ0);
            Stone(b, "KS west wing wall E", InX1, WestX1, 0f, WingTop, DoorZ1, WingZ1);
            Stone(b, "KS west wing wall E under the hay door", InX1, WestX1, 0f, LoftY - LoftFloor, DoorZ0, DoorZ1);
            Stone(b, "KS west wing wall E over the hay door", InX1, WestX1, LoftY + 3.2f, WingTop, DoorZ0, DoorZ1);
            Stone(b, "KS west wing wall N", WestX0, WestX1, 0f, WingTop, WingZ1 - Wall, WingZ1);
            Stone(b, "KS west wing wall W (the stair)", WestX0, WestX0 + Wall, BarEave, WingTop, AisleZ1, WingZ0);

            // The hay stair: the lower pile's two fixed columns, the landing (its top green: a place to stand), the upper pile's
            // four fixed columns. The three lowest columns of each pile are HayPiles' (KnightStablesBuilder.Devices).
            for (int c = T.HayLoose; c < Pile1N; c++) Column(b, "KS hay pile 1 column " + (c + 1), Pile1Z, 0f, c);
            var landing = YardKit.Span(b.parent, "KS hay landing", V(InX0, 0f, LandingZ0), V(InX1, LandingY, LoftZ0), Look.Climb, YardKit.Solid.Solid);
            landing.AddComponent<CourseFloor>();
            Picture(b.parent, "KS hay landing top", V((InX0 + InX1) * .5f, LandingY + .004f, (LandingZ0 + Pile2Z) * .5f), V(InX1 - InX0, .01f, Pile2Z - LandingZ0), Look.Rest);
            for (int c = T.HayLoose; c < Pile2N; c++) Column(b, "KS hay pile 2 column " + (c + 1), Pile2Z, LandingY, c);

            // The loft: its first strip over the stair's top, the hay stacked either side of the walkway (not held, to the
            // rafters), the walkway's floor between the hatches and their ladder holes, the passage to the hay door.
            Deck(b, "KS loft landing", InX0, InX1, LoftZ0, StackZ0, LoftY, LoftFloor, FloorPic("LoftPlanks"));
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
                Deck(b, "KS loft walkway", WalkX0, WalkX1, z, h0, LoftY, LoftFloor, FloorPic("LoftPlanks"));
                Deck(b, "KS loft walkway by a ladder hole", LadderX, WalkX1, h1, hole1, LoftY, LoftFloor, FloorPic("LoftPlanks"));
                Block(b, "KS ladder hole rail", WalkX0, LadderX, LoftY, LoftY + 1f, hole1, hole1 + .1f);
                StallPit(b, i);
                z = hole1;
            }
            Deck(b, "KS loft walkway", WalkX0, WalkX1, z, DoorZ1, LoftY, LoftFloor, FloorPic("LoftPlanks"));
            Deck(b, "KS loft passage to the hay door", WalkX1, InX1, DoorZ0, DoorZ1, LoftY, LoftFloor, FloorPic("LoftPlanks"));
            // Hay bales stacked along the stacks' faces (the look of a loft; pictures on the slate).
            for (float zz = StackZ0 + .6f; zz < DoorZ0 - .5f; zz += 2.4f)
            {
                Picture(b.parent, "KS loft bale", V(WalkX0 - .2f, LoftY + .3f, zz), V(.5f, .55f, 1.1f), Straw);
                Picture(b.parent, "KS loft bale", V(WalkX1 + .2f, LoftY + .3f, zz + 1.2f), V(.5f, .55f, 1.1f), Straw);
            }
        }

        // The wing's barn roof and timber frame (WingEave, WingTrussZ).
        static void WingBarn(CourseBuilder b)
        {
            float mid = (WestX0 + WestX1) * .5f, half = (WestX1 - WestX0) * .5f, k = (WingRidge - WingEave) / half;
            float RoofAt(float x) => WingRidge - k * Mathf.Abs(x - mid);
            float z0 = WingZ0 - WingOver, z1 = WingZ1 + WingOver, length = WingZ1 - WingZ0, zm = (WingZ0 + WingZ1) * .5f;
            float plate = RoofAt(WestX0 + Wall * .5f) - WingRoofT * 1.15f - .15f;   // the wall plates' and tie beams' middle
            Picture(b.parent, "KS west wing ridge beam", V(mid, WingRidge - WingRoofT * 1.1f - .18f, zm), V(.3f, .3f, length), Wood);
            foreach (float s in new[] { -1f, 1f })
            {
                float edge = mid + s * (half + WingOver), wx = mid + s * (half - Wall * .5f);
                b.SlopeX("KS west wing roof" + (s < 0f ? " W" : " E"), z0, z1, edge, mid, RoofAt(edge), WingRidge, WingRoofT, 0f, Roof, true);
                Picture(b.parent, "KS west wing wall plate", V(wx, plate, zm), V(.32f, .3f, length), Wood);
                foreach (float z in WingTrussZ)
                {
                    Picture(b.parent, "KS west wing wall post", V(wx, (WingTop + plate - .15f) * .5f, z), V(.3f, plate - .15f - WingTop, .3f), Wood);
                    YardKit.Slab(b.parent, "KS west wing rafter", V(wx, plate + .15f, z), V(mid, WingRidge - WingRoofT * 1.1f - .3f, z), .2f, .22f, Wood, YardKit.Solid.None);
                    YardKit.Slab(b.parent, "KS west wing strut", V(mid + s * .12f, plate + .2f, z), V(mid + s * 2.4f, RoofAt(mid + s * 2.4f) - WingRoofT * 1.1f - .25f, z), .16f, .16f, Wood, YardKit.Solid.None);
                }
            }
            foreach (float z in WingTrussZ)
            {
                Picture(b.parent, "KS west wing tie beam", V(mid, plate, z), V(2f * half, .3f, .26f), Wood);
                Picture(b.parent, "KS west wing king post", V(mid, (plate + WingRidge - WingRoofT * 1.1f - .3f) * .5f, z), V(.26f, WingRidge - WingRoofT * 1.1f - .3f - plate, .26f), Wood);
                // Posts on the hay stacks' faces up to the tie beam, where the stacks are.
                if (z > StackZ0 && z < WingZ1 - Wall)
                    Picture(b.parent, "KS loft post", V(WalkX0 - .05f, (LoftY + plate) * .5f, z), V(.28f, plate - LoftY, .28f), Wood);
                if (z > StackZ0 && z < WingZ1 - Wall && (z < DoorZ0 || z > DoorZ1))
                    Picture(b.parent, "KS loft post", V(WalkX1 + .05f, (LoftY + plate) * .5f, z), V(.28f, plate - LoftY, .28f), Wood);
                // The yard front: a post from the ground to the wall's top, braces up to the gallery beam.
                if (z < DoorZ0 || z > DoorZ1)
                {
                    Picture(b.parent, "KS west wing front post", V(WestX1 + .12f, WingTop * .5f, z), V(.32f, WingTop, .32f), Wood);
                    foreach (float sz in new[] { -1f, 1f })
                        if (z + sz * .9f > WingZ0 && z + sz * .9f < WingZ1)
                            Picture(b.parent, "KS west wing front brace", V(WestX1 + .12f, LoftY - .75f, z + sz * .45f), V(.16f, 1.2f, .16f), Wood, Quaternion.Euler(sz * 40f, 0f, 0f));
                }
            }
            // The gallery beam along the yard front at the loft's floor, either side of the hay door.
            Picture(b.parent, "KS west wing gallery beam", V(WestX1 + .14f, LoftY - .2f, (WingZ0 + DoorZ0) * .5f), V(.36f, .4f, DoorZ0 - WingZ0), Wood);
            Picture(b.parent, "KS west wing gallery beam", V(WestX1 + .14f, LoftY - .2f, (DoorZ1 + WingZ1) * .5f), V(.36f, .4f, WingZ1 - DoorZ1), Wood);
            // Courses of bales: the stacks' faces either side of the walkway, the north stack's face, and the hay seen through
            // the yard front over the gallery beam.
            BaleCourses(b.parent, WalkX0, -1f, StackZ0, WingZ1 - Wall, LoftY, StackCutY);
            BaleCourses(b.parent, WalkX1, 1f, StackZ0, DoorZ0, LoftY, WingTop);
            BaleCourses(b.parent, WalkX1, 1f, DoorZ1, WingZ1 - Wall, LoftY, WingTop);
            BaleCourses(b.parent, WestX1, -1f, WingZ0, DoorZ0, LoftY, WingTop);
            BaleCourses(b.parent, WestX1, -1f, DoorZ1, WingZ1, LoftY, WingTop);
            for (float y = LoftY; y + T.BaleH <= WingTop + .01f; y += T.BaleH)
                Picture(b.parent, "KS loft bale course", V((WalkX0 + WalkX1) * .5f, y + T.BaleH * .5f, DoorZ1 + .15f - (((int)((y - LoftY) / T.BaleH + .5f)) % 2 == 0 ? .04f : .1f)), V(WalkX1 - WalkX0, T.BaleH - .06f, .3f), Straw);
        }

        // Courses of bales on a hay face at x (the stack on the `into` side), from z0 to z1 and y0 to y1: a straw course each
        // bale high, every other one standing a little further out, a seam of shadow between them (pictures).
        static void BaleCourses(Transform parent, float x, float into, float z0, float z1, float y0, float y1)
        {
            int n = 0;
            for (float y = y0; y + T.BaleH <= y1 + .01f; y += T.BaleH, n++)
            {
                float out1 = n % 2 == 0 ? .04f : .1f;
                Picture(parent, "KS bale course", V(x - into * (out1 - .15f), y + T.BaleH * .5f, (z0 + z1) * .5f), V(.3f, T.BaleH - .06f, z1 - z0), Straw);
                Picture(parent, "KS bale seam", V(x - into * (out1 - .17f), y + T.BaleH - .03f, (z0 + z1) * .5f), V(.3f, .06f, z1 - z0), Shadow);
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
            // The ditch's planked sides (not held), 5 cm proud of the banks.
            Block(b, "KS ditch side N", DitchX0, DitchX1, DitchY, 0f, DitchZ1 - .05f, DitchZ1 + .5f);
            Block(b, "KS ditch side S", DitchX0, DitchX1, DitchY, 0f, DitchZ0 - .5f, DitchZ0 + .05f);
            // R1072 12-18 (the user, a photo down the ditch at the water's end: "L자로 뛰는 나이트 물쪽에 벽이 안채워져 있음"):
            // the wings' walls stand from the yard's floor (0) up, so the ditch's two ends under it were open to the sky.
            // Stone end walls fill them from below its floor to the yard's (the dressing skins them as the castle stone).
            Stone(b, "KS ditch end W", DitchX0 - Wall, DitchX0, DitchY - 1f, 0f, DitchZ0 - .5f, DitchZ1 + .5f);
            Stone(b, "KS ditch end E", DitchX1, DitchX1 + Wall, DitchY - 1f, 0f, DitchZ0 - .5f, DitchZ1 + .5f);
            // R1072 12-17 (the user, a picture of the ramp in the water: "나이트 마구간 계단 제거 해주고 물에 빠지면 deadzone
            // 세팅해"): the ramp up the north side is gone, and the ditch's water ends a run (Course's ditch kill volume).
            for (float x = DitchX0 + 1f; x < DitchX1; x += 2.4f)
            {
                Picture(b.parent, "KS ditch plank N", V(x, DitchY + 1.25f, DitchZ1 - .07f), V(.12f, 2.5f, .04f), Wood);
                Picture(b.parent, "KS ditch plank S", V(x, DitchY + 1.25f, DitchZ0 + .07f), V(.12f, 2.5f, .04f), Wood);
            }
            // The yard's far walls (where only a fall from the bridge lands).
            Stone(b, "KS yard wall W", WestX0 - Wall, WestX0, 0f, 5f, WingZ1, YardZ1);
            Stone(b, "KS yard wall E", EastX1, EastX1 + Wall, 0f, 5f, TowerZ1, YardZ1);
            Stone(b, "KS yard wall N", WestX0 - Wall, EastX1 + Wall, 0f, 5f, YardZ1, YardZ1 + Wall);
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
            Mass(b, "KS wing-end tower", TowerX0, TowerX1, 0f, TowerY, TowerZ0, TowerZ1, FloorPic("Z3TowerWalk"));
            Stone(b, "KS tower parapet W", TowerX0, TowerX0 + .3f, TowerY, TowerY + Parapet, TowerZ0, TowerZ1);
            Stone(b, "KS tower parapet E", TowerX1 - .3f, TowerX1, TowerY, TowerY + Parapet, TowerZ0, TowerZ1);
            Stone(b, "KS tower parapet S", TowerX0, TackX0, TowerY, TowerY + Parapet, TowerZ0, TowerZ0 + .3f);
            Stone(b, "KS tower parapet S", TackX1, TowerX1, TowerY, TowerY + Parapet, TowerZ0, TowerZ0 + .3f);
            Stone(b, "KS tower parapet N", BridgeX1, TowerX1, TowerY, TowerY + Parapet, TowerZ1 - .3f, TowerZ1);
            // The harness rack where the groom hangs what he lifts (a picture).
            Picture(b.parent, "KS harness rack", V(38.6f, TowerY + 1f, 88f), V(.3f, 2f, 3f), Wood);
            for (int k = 0; k < 4; k++) Picture(b.parent, "KS harness on the rack", V(38.4f, TowerY + 1.2f, 86.9f + .75f * k), V(.1f, .9f, .35f), Look.Climb);
        }

        // ------------------------------------------------------------------ ⑥ the gatehouse bridge

        static void Bridge(CourseBuilder b)
        {
            Deck(b, "KS gatehouse bridge", BridgeX0, BridgeX1, BridgeZ0, BridgeZ1, TowerY, .5f, FloorPic("Z3TowerWalk"));
            // Thick, tall stone walls along the stalls, merlons on them and banners on both faces, as in the concept sheet;
            // their inner faces where the stalls end, BridgeWallT thick outward.
            float zs = BridgeZ0 + .2f, zn = BridgeZ1 - .2f, top = TowerY + KnWallH;
            Stone(b, "KS bridge parapet S", BridgeX0, TowerX0, TowerY - .5f, top, zs - BridgeWallT, zs);
            Stone(b, "KS bridge parapet N", BridgeX0, BridgeX1, TowerY - .5f, top, zn, zn + BridgeWallT);
            Merlons(b.parent, "KS bridge merlon", BridgeX0 + 1.5f, TowerX0 - .5f, zs - BridgeWallT * .5f, top, BridgeWallT, true);
            Merlons(b.parent, "KS bridge merlon", BridgeX0 + 1.5f, BridgeX1 - .5f, zn + BridgeWallT * .5f, top, BridgeWallT, true);
            for (int r = 0; r < T.RowsX.Length; r++)
            {
                float x = T.RowsX[r] - 1.75f;
                Banner(b.parent, V(x, TowerY + 3f, zs + KnLining + .03f), Vector3.forward, 1f, 1.6f);
                Banner(b.parent, V(x, TowerY + 3f, zn - KnLining - .03f), Vector3.back, 1f, 1.6f);
                Banner(b.parent, V(x, TowerY + 2.6f, zs - BridgeWallT - .03f), Vector3.back, 1.1f, 1.8f);
                Banner(b.parent, V(x, TowerY + 2.6f, zn + BridgeWallT + .03f), Vector3.forward, 1.1f, 1.8f);
            }
            Stone(b, "KS bridge parapet E", BridgeX1 - .2f, BridgeX1, TowerY, TowerY + Parapet, BridgeZ0, BridgeZ1);
            foreach (float x in new[] { 12f, 20f, 28f })
                Stone(b, "KS bridge pier", x - .6f, x + .6f, 0f, TowerY - .5f, BridgeZ0 + 1f, BridgeZ1 - 1f);
        }

        // Merlons on a wall's top from a to b, along x (`alongX`) or z, at `across`, `thick` deep (pictures).
        static void Merlons(Transform parent, string name, float a, float b, float across, float top, float thick, bool alongX)
        {
            for (float t = a; t <= b + .01f; t += 2f)
                Picture(parent, name, alongX ? V(t, top + .35f, across) : V(across, top + .35f, t), alongX ? V(1f, .7f, thick) : V(thick, .7f, 1f), Look.NoClimb);
        }

        // A banner on a wall's face, facing `normal`: cream cloth with a pointed foot, a gold crown, its gold pole (pictures).
        static void Banner(Transform parent, Vector3 centre, Vector3 normal, float width, float height)
        {
            var turn = Quaternion.LookRotation(normal);
            Picture(parent, "KS banner", centre, V(width, height, .04f), Cloth, turn);
            Picture(parent, "KS banner foot", centre - Vector3.up * height * .5f, V(width * .7f, width * .7f, .04f), Cloth, turn * Quaternion.Euler(0f, 0f, 45f));
            Picture(parent, "KS banner crown", centre + normal * .03f + Vector3.up * height * .1f, V(width * .45f, height * .2f, .03f), Gold, turn);
            Picture(parent, "KS banner pole", centre + Vector3.up * (height * .5f + .05f), V(width + .3f, .08f, .08f), Gold, turn);
        }

        // ------------------------------------------------------------------ the gatehouse and the exit

        static void Gatehouse(CourseBuilder b)
        {
            Mass(b, "KS gatehouse", GateX0, GateX1, 0f, TowerY, GateZ0, GateZ1, FloorPic("Z3GateFlags"));
            // Thick walls round its top, higher than a jump, merlons on them.
            float t = GateWallT, top = TowerY + GateWallH;
            Stone(b, "KS gatehouse parapet W", GateX0, GateX0 + t, TowerY, top, GateZ0, GateZ1);
            Stone(b, "KS gatehouse parapet S", GateX0, GateX1, TowerY, top, GateZ0, GateZ0 + t);
            Stone(b, "KS gatehouse parapet E", GateX1 - t, GateX1, TowerY, top, GateZ0, BridgeZ0);
            Stone(b, "KS gatehouse parapet E", GateX1 - t, GateX1, TowerY, top, BridgeZ1, GateZ1);
            Stone(b, "KS gatehouse parapet N", GateX0, -ExitHalf, TowerY, top, GateZ1 - t, GateZ1);
            Stone(b, "KS gatehouse parapet N", ExitHalf, GateX1, TowerY, top, GateZ1 - t, GateZ1);
            Merlons(b.parent, "KS gatehouse merlon", GateX0 + 1f, GateX1 - 1f, GateZ0 + t * .5f, top, t, true);
            Merlons(b.parent, "KS gatehouse merlon", GateZ0 + 1f, GateZ1 - 1f, GateX0 + t * .5f, top, t, false);
            // Two big round towers, crenellated, under slate cones with gold pennants, flanking the bridge's end (the sheet).
            foreach (float z in new[] { GateTowerZS, GateTowerZN })
                GateTower(b, GateTowerX, z);
            // The timber gate frame between the east towers where the bridge comes in (the sheet's gate): two posts (not
            // held), a lintel, a beam over it on studs, knee braces and two lanterns (pictures).
            float gx = GateTowerX, mid = (GatePostZ0 + GatePostZ1) * .5f, span = GatePostZ1 - GatePostZ0;
            foreach (float z in new[] { GatePostZ0 - .225f, GatePostZ1 + .225f })
            {
                YardKit.Box(b.parent, "KS gate frame post", V(gx, TowerY + GateFrameH * .5f, z), V(.5f, GateFrameH, .45f), Wood, YardKit.Solid.NoClimb);
                Picture(b.parent, "KS gate frame lantern bracket", V(gx + .5f, TowerY + 3.5f, z), V(.55f, .06f, .06f), Iron);
                Picture(b.parent, "KS gate frame lantern", V(gx + .72f, TowerY + 3.2f, z), V(.3f, .45f, .3f), Gold);
                Picture(b.parent, "KS gate frame lantern cap", V(gx + .72f, TowerY + 3.47f, z), V(.36f, .1f, .36f), Shadow);
            }
            Picture(b.parent, "KS gate frame lintel", V(gx, TowerY + GateFrameH + .25f, mid), V(.6f, .5f, span + 1.4f), Wood);
            Picture(b.parent, "KS gate frame top beam", V(gx, TowerY + GateFrameH + 1.05f, mid), V(.5f, .35f, span + 2.2f), Wood);
            for (int k = 0; k < 4; k++)
                Picture(b.parent, "KS gate frame stud", V(gx, TowerY + GateFrameH + .68f, GatePostZ0 + span * (k + .5f) / 4f), V(.3f, .4f, .2f), Wood);
            Picture(b.parent, "KS gate frame brace", V(gx, TowerY + GateFrameH - .45f, GatePostZ0 + .32f), V(.22f, 1f, .22f), Wood, Quaternion.Euler(45f, 0f, 0f));
            Picture(b.parent, "KS gate frame brace", V(gx, TowerY + GateFrameH - .45f, GatePostZ1 - .32f), V(.22f, 1f, .22f), Wood, Quaternion.Euler(-45f, 0f, 0f));
            // The exit under a thick stone arch beside the north tower (its posts not held), merlons on it, a timber beam
            // and braces inside it, lanterns at its posts (pictures); the shut gates on the south face, a banner on the north.
            foreach (float s in new[] { -1f, 1f })
            {
                Stone(b, "KS exit arch post", s < 0f ? -ExitHalf - .9f : ExitHalf, s < 0f ? -ExitHalf : ExitHalf + .9f, TowerY, TowerY + 4.8f, GateZ1 - 1.4f, GateZ1);
                Picture(b.parent, "KS exit arch brace", V(s * (ExitHalf - .35f), TowerY + 4.15f, GateZ1 - .9f), V(.2f, .9f, .2f), Wood, Quaternion.Euler(0f, 0f, s * 45f));
                Picture(b.parent, "KS exit lantern bracket", V(s * (ExitHalf + .45f), TowerY + 3.3f, GateZ1 - 1.65f), V(.06f, .06f, .5f), Iron);
                Picture(b.parent, "KS exit lantern", V(s * (ExitHalf + .45f), TowerY + 3f, GateZ1 - 1.85f), V(.3f, .45f, .3f), Gold);
            }
            Picture(b.parent, "KS exit arch", V(0f, TowerY + 5.35f, GateZ1 - .7f), V(2f * ExitHalf + 1.8f, 1.1f, 1.4f), Look.NoClimb);
            Merlons(b.parent, "KS exit arch merlon", -2f, 2f, GateZ1 - .7f, TowerY + 5.9f, 1.4f, true);
            Picture(b.parent, "KS exit arch beam", V(0f, TowerY + 4.6f, GateZ1 - .9f), V(2f * ExitHalf, .4f, .45f), Wood);
            Picture(b.parent, "KS gatehouse gates", V(0f, 3f, GateZ0 - .03f), V(6f, 6f, .06f), Wood);
            Banner(b.parent, V(-4.5f, TowerY - 3f, GateZ1 + .03f), Vector3.forward, 1.6f, 4f);
        }

        // A gatehouse tower at (x, z): a stone drum from the ground GateTowerTop over the gatehouse's top (not held), a rim
        // with merlons, a slate cone and a gold pennant on it, arrow slits and a banner (pictures).
        static void GateTower(CourseBuilder b, float x, float z)
        {
            float r = GateTowerR, top = TowerY + GateTowerTop, outX = Mathf.Sign(x), outZ = z > (GateZ0 + GateZ1) * .5f ? 1f : -1f;
            YardKit.Cylinder(b.parent, "KS gatehouse tower", V(x, top * .5f, z), Vector3.up, 2f * r, top, Ashlar, YardKit.Solid.NoClimb);
            YardKit.Cylinder(b.parent, "KS gatehouse tower rim", V(x, top + .1f, z), Vector3.up, 2f * r + .6f, 1f, Ashlar, YardKit.Solid.None);
            for (int k = 0; k < 10; k++)
            {
                float a = k * 36f * Mathf.Deg2Rad;
                Picture(b.parent, "KS gatehouse tower merlon", V(x + Mathf.Cos(a) * (r + .05f), top + 1.05f, z + Mathf.Sin(a) * (r + .05f)), V(.9f, .9f, .5f),
                        Look.NoClimb, Quaternion.Euler(0f, -k * 36f - 90f, 0f));
            }
            YardKit.Cone(b.parent, "KS gatehouse tower roof", V(x, top + .6f, z), 2f * r + .4f, 5.5f, Roof);
            Picture(b.parent, "KS gatehouse tower flagpole", V(x, top + 6.9f, z), V(.1f, 2.4f, .1f), Gold);
            Picture(b.parent, "KS gatehouse tower pennant", V(x + .55f, top + 7.6f, z), V(1f, .5f, .04f), Gold);
            foreach (float y in new[] { TowerY + 2.5f, TowerY + 5.5f })
                Picture(b.parent, "KS gatehouse tower slit", V(x, y, z + outZ * (r + .01f)), V(.3f, 1.1f, .05f), Shadow);
            Banner(b.parent, V(x + outX * (r + .03f), TowerY + 5.2f, z), V(outX, 0f, 0f), 1.3f, 2.2f);
        }
    }
}
