using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush
{
    // The royal portrait gallery (왕실 초상화 회랑, R1057 structure A "the way behind the pictures", R1062 devices, R1066
    // design v0.1, R1068 grey box), middle obstacle section 2-6: the palace's long gallery on the morning a new king's
    // portrait is hung. One long room south to north (20 m wide, 152 m long, the ceiling at 24 m); its two long walls are 5 m
    // thick and hold the servants' ways (a stair, an upper floor) and the picture store. The floor's south 38 m is the
    // workshop; beyond it the big standing portraits close the floor, and three crossings span the air above it on the slant
    // - the restorer's scaffold (9.5 m), the frame beam the pictures are hung from (14 m), the louvered walk under the
    // skylight (18.5 m). At the north end, at 18.5 m, the end balcony with its five portrait rooms. Design and the numbers'
    // reasons: Docs/PawnRush/PAWN_RUSH_PORTRAIT_GALLERY_DESIGN_v0.1.md; ArtSource/PawnRush/PortraitGallery/portrait_gallery_layout.py.
    //
    //   the foyer (0) -> 1 through the workshop, diving through the carried frames -> 1-2 the revolving portrait door into the
    //   east wall -> 2 up the servants' stair past the keepers' eye holes, the ladder to 9.5 m -> 3 west over the restorer's
    //   seesaw scaffold -> 4 into the west wall's picture store, past the hanging racks, up the climbing rack to 14 m -> 5
    //   east along the frame beam over the boards the crews move -> the east upper floor (a ladder, a ramp to 18.5 m) -> 6
    //   west on the skylight's louvers -> the west landing, the balcony -> 7 the portrait rooms (the catch-up stretch: which
    //   portrait of each partition is a door is the section's seed) -> the exit under the equestrian portrait.
    //
    // Section frame: x east, y up, z north, metres; entry (0, 0, 0) in the foyer, exit (0, SkyY, ExitZ) through the north
    // wall. The clocked devices are pure functions of the obstacle clock (PortraitGalleryMovers); the door, the seesaw and
    // the rooms are state (PortraitGalleryState). Colour says what a face is for (RoyalClockTowerLook): orange = held and
    // climbed, slate = cannot be held, violet = moves and carries, green = a place to stand, blue = a way down, red = a
    // warning, grey = floor; people, canvases and props are pictures with no collider.
    //
    // R1068 grey-box changes to v0.1: the prefab is Mid_2-6 (2-2 is the clock tower's); the skylight walk's west end lands on
    // a 2 m ledge in the west wall that runs north to the balcony (the design's deck at x -10 .. -6 lay under the walk's own
    // west end); the climbing rack, slid back in, scrapes its climbers off at the bay wall (they drop 3.5 m) instead of
    // carrying them into the bay (12-19: no longer - the wall stops them and the racks slide on behind their hands,
    // HangingRack.WallStop); a caught pawn is put down at the stair's (the ladder's) foot at once and lies 2 s (the
    // servant who carries it is a picture); the revolving door's quarter that turns past the gallery and the passage at once
    // is open to both for a moment (four wings cannot seal two neighbouring openings).
    public static partial class PortraitGalleryBuilder
    {
        // ------------------------------------------------------------------ the levels
        public const float StairTop = 6f, BridgeY = 9.5f, StoreY = 10.5f, BeamY = 14f, LoftY = 17.5f, SkyY = 18.5f, CeilY = 24f, PocketY = 15f;

        // ------------------------------------------------------------------ the hall and its walls
        public const float HallX = 10f, WallX = 15f, Face = .5f, HallZ0 = 8f, ExitZ = 160f, NorthZ0 = 159.6f;
        public const float FoyerX = 6f, Ledge = .7f, SkyLedge = 1.2f;

        // ------------------------------------------------------------------ ① the workshop
        public static readonly float[] RowZ0 = { 12f, 19.8f, 27.6f, 35.4f }, RowZ1 = { 15f, 22.8f, 30.6f, 38.4f };
        public static readonly float[] GapX0 = { -7f, 3f, -7f, 3f }, GapX1 = { -3f, 7f, -3f, 7f };
        public const float CrateH = 2.6f, StandZ0 = 46f, StandZ1 = 49f, StandH = 7f, NicheD = 1.8f, NicheH = 2.3f;

        // ------------------------------------------------------------------ ①→② the revolving portrait door
        public static readonly Vector3 DoorC = new Vector3(12.4f, 0f, 43f);
        public const float DoorLid = 3.4f, DoorWall = 2.75f, DoorOpenZ0 = 41.2f, DoorBlockZ0 = 37f, DoorBlockZ1 = 40.4f, PassZ0 = 44.9f;

        // ------------------------------------------------------------------ ② the servants' stair
        public const float PassX0 = 10.5f, PassX1 = 14.5f, StairZ0 = 49f, StairZ1 = 67f, LadderZ = 69.6f, StepZ1 = 77f, PassCeil = 13f;
        public const float BridgeOpenZ0 = 72f, BridgeOpenZ1 = 76.5f, LadderX0 = 11.5f, LadderX1 = 13.5f;
        // R1127 (the user 12-20: "사다리에 콜라이더가 없어 뒤에 벽을 타게 되는데, 이 때 카메라가 사다리 때문에 플레이어 초근접 샷으로
        // 왔다갔다 하는 현상이 생김. 사다리의 콜라이더를 넣는게 좋을듯"). The stair ladder's model leans (pg_ladder: turned about
        // the doorstep's lip so that its foot stands LadderLean out on the landing - the user 12-12), while the orange plate
        // that is climbed stood upright behind it: a piece walked into the model's foot and climbed the plate inside the
        // model, the rungs between it and the camera. The climbing face leans with the model now - the plane of the rungs'
        // fronts (LadderFace, before the lean) turned by LadderTurn about LadderLip; LadderFootZ: where it meets the landing.
        public const float LadderLean = .6f, LadderFace = LadderZ - .26f, LadderFootZ = 68.73f;
        public static readonly Vector3 LadderLip = new Vector3((LadderX0 + LadderX1) * .5f, BridgeY, LadderZ - .1f);
        public static readonly Quaternion LadderTurn = Quaternion.Euler(Mathf.Asin(LadderLean / (BridgeY - StairTop)) * Mathf.Rad2Deg, 0f, 0f);
        // A point given where the ladder would stand upright, where it is on the leaning one.
        public static Vector3 OnLadder(Vector3 upright) => LadderLip + LadderTurn * (upright - LadderLip);

        // ------------------------------------------------------------------ ③ ⑤ ⑥ the three crossings
        public static readonly Vector3 BridgeE = new Vector3(10f, BridgeY, 74f), BridgeW = new Vector3(-10f, BridgeY, 80f);
        public static readonly Vector3 BeamW = new Vector3(-10f, BeamY, 104f), BeamE = new Vector3(10f, BeamY, 110f);
        public static readonly Vector3 SkyE = new Vector3(10f, SkyY, 128f), SkyW = new Vector3(-10f, SkyY, 134f);
        public const float BoardWide = 2f, FixedFrom = 5.24f;

        // ------------------------------------------------------------------ ④ the picture store
        public const float StoreX0 = -14.5f, StoreX1 = -10.5f, StoreZ0 = 78f, RampZ0 = 84f, RampZ1 = 94f, StepZ = 95f, StoreZ1 = 105.5f;
        public const float StoreOpenZ1 = 82.5f, BeamOpenZ0 = 102f, BayX0 = -20f, BayX1 = -15f, BayZ0 = 81f, BayZ1 = 103f;

        // ------------------------------------------------------------------ the east upper floor
        public const float UpZ0 = 108f, UpLadderZ = 114.6f, UpLadderZ1 = 116f, UpRampZ1 = 124f, UpZ1 = 131f, UpCeil = 22f;
        public const float UpBeamOpenZ1 = 112f, SkyOpenZ0 = 126f, SkyOpenZ1 = 130f;

        // ------------------------------------------------------------------ ⑥ → ⑦ the west landing and the end balcony
        public const float LandX0 = -12f, LandZ0 = 131.5f, LandZ1 = 143f, LandCeil = 22.5f;
        public const float ApronZ0 = 138f, ApronZ1 = 143f, PocketZ0 = 140.5f, RoomX = 6f, ExitHalf = 2.5f, ExitTall = 4f;

        // The store's floor (the ramp from the bridge's doorstep to the step): 9.5 at z 84, 10.5 at z 94.
        public static float StoreFloor(float z) => BridgeY + Mathf.Clamp01((z - RampZ0) / (RampZ1 - RampZ0)) * (StoreY - BridgeY);

        // The servants' stair: 0 at z 49, 6 at z 67 (18.4 degrees).
        public static float StairY(float z) => Mathf.Clamp01((z - StairZ0) / (StairZ1 - StairZ0)) * StairTop;

        // Room k of the balcony: the floor south of partition k (room 0 is the apron's north strip).
        public static float RoomZ0(int k) => k == 0 ? PocketZ0 : T.PartitionZ[k - 1] + T.PartT;
        public static float RoomZ1(int k) => T.PartitionZ[k];

        // ------------------------------------------------------------------ materials (pictures; the faces use Look's)
        static Material Wood => Arena.Lit("M_GalleryWood", Arena.Hex("#9B6B3E"), 0f, .8f);
        static Material Figure => Arena.Lit("M_GalleryFigure", Arena.Hex("#C9A77A"), 0f, .85f);
        static Material Gilt => Arena.Lit("M_GalleryGilt", Arena.Hex("#C9972E"), .3f, .4f);
        static Material Dark => Arena.Lit("M_GalleryDark", Arena.Hex("#15120F"), 0f, .9f);
        static Material Arrow => Arena.Lit("M_GalleryArrow", Arena.Hex("#FFD45A"), .7f, .5f);
        static Material Carpet => Arena.Lit("M_GalleryCarpet", Arena.Hex("#8E2430"), 0f, .9f);
        static Material Iron => YardKit.Iron;
        static readonly string[] CanvasHex = { "#6B4A3A", "#3F5468", "#7A6A3C", "#5A3E5C", "#4E5E3A" };
        static Material Canvas(int k) => Arena.Lit("M_GalleryCanvas" + (k % CanvasHex.Length), Arena.Hex(CanvasHex[k % CanvasHex.Length]), 0f, .7f);

        public static void Build(PortraitGallerySection gallery)
        {
            var root = gallery.transform;
            var old = root.Find(PortraitGallerySection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(PortraitGallerySection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var b = new CourseBuilder(Look.Kit, content.transform);

            Hall(b);
            Workshop(b);
            EastWall(b);
            WestWall(b);
            Balcony(b);
            CarriedFrames(b);
            PortraitDoor(b);
            EyeHoleKeepers(b);
            ScaffoldBridge(b);
            RackStore(b);
            FrameBeam(b);
            LouverWalk(b);
            RoomPortraits(b);
            WallPictures(b);
            TheWay(b);
            Course(b);
            Surfaces(content.transform);   // 12-19: the boards, ladders and wire racks marked for the course sounds
            if (Application.isPlaying) content.AddComponent<PortraitGalleryDressing>();   // G0 (12-11): the Blender models over the graybox
            if (Application.isPlaying) content.AddComponent<CameraShells>();   // 12-16: the models as walls for the follow camera only
            if (Application.isPlaying) content.AddComponent<PortraitGallerySound>();   // 12-19: the devices' sounds (beat ① and the door first)
            if (Application.isPlaying) content.AddComponent<PortraitGalleryAmbience>();   // 12-19: the room tones, the lanterns and the king's chains

            gallery.GetComponent<PawnRushSection>().Describe(PortraitGallerySection.Id, PortraitGallerySection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, PortraitGallerySection.Entry, PortraitGallerySection.Exit, 0f, Beats());
            content.SetActive(true);   // the movers wake here with their pose on the clock
        }

        // ------------------------------------------------------------------ helpers

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static Transform Root(CourseBuilder b, string name, Vector3 at, float yaw = 0f)
        {
            var t = b.Group(name);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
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

        // A mass whose top is walked on: slate sides, a grey top.
        static GameObject Mass(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1, Material top = null)
        {
            var go = Block(b, name, x0, x1, y0, y1, z0, z1);
            go.AddComponent<CourseFloor>();
            YardKit.Span(b.parent, name + " top", V(x0, y1 - .01f, z0), V(x1, y1 + .005f, z1), top != null ? top : Look.Floor, YardKit.Solid.None);
            return go;
        }

        // A plain ground floor (grey, its 1 m edge only under ground or a wall).
        static GameObject Ground(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top)
        {
            var go = YardKit.Span(b.parent, name, V(x0, top - 1f, z0), V(x1, top, z1), Look.Floor, YardKit.Solid.Solid);
            go.AddComponent<CourseFloor>();
            return go;
        }

        // A ladder: an orange plate on a face (x0..x1 across, z0..z1 its depth, y0..y1), with rungs.
        static void Ladder(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float y0, float y1, bool rungsSouth = true)
        {
            YardKit.Span(b.parent, name, V(x0, y0, z0), V(x1, y1, z1), Look.Climb, YardKit.Solid.Solid);
            float z = rungsSouth ? z0 - .04f : z1 + .04f;
            for (float y = y0 + .3f; y < y1 - .1f; y += .35f)
                Picture(b.parent, name + " rung", V((x0 + x1) * .5f, y, z), V(x1 - x0 - .2f, .06f, .06f), Wood);
        }

        // R1127: the servants' stair's ladder, which leans (LadderLean). The upright plate stays behind it (the doorstep's
        // lip is its top); the face that is climbed is a slab leaning as the model does, its front the rungs' fronts, from
        // under the landing's floor to the lip, the wedge behind it filled. Every part's name starts "PG stair ladder": the
        // dressing hides them all under pg_ladder.
        static void StairLadder(CourseBuilder b)
        {
            const string name = "PG stair ladder";
            YardKit.Span(b.parent, name, V(LadderX0, StairTop, LadderZ - .2f), V(LadderX1, BridgeY, LadderZ), Look.Climb, YardKit.Solid.Solid);
            float mx = (LadderX0 + LadderX1) * .5f, y0 = StairTop - .25f, y1 = BridgeY - .03f, deep = .86f;
            YardKit.Box(b.parent, name + " lean", OnLadder(V(mx, (y0 + y1) * .5f, LadderFace + deep * .5f)), V(LadderX1 - LadderX0, y1 - y0, deep),
                        Look.Climb, YardKit.Solid.Solid, LadderTurn);
            for (float y = StairTop + .3f; y < BridgeY - .1f; y += .35f)
                Picture(b.parent, name + " rung", OnLadder(V(mx, y, LadderFace - .04f)), V(LadderX1 - LadderX0 - .2f, .06f, .06f), Wood, LadderTurn);
        }

        static GameObject Picture(Transform parent, string name, Vector3 centre, Vector3 size, Material material, Quaternion? turn = null) =>
            YardKit.Box(parent, name, centre, size, material, YardKit.Solid.None, turn);

        // A standing figure (a worker, a keeper, a servant): a body and a head, pictures.
        static Transform Person(Transform parent, string name, Vector3 feet, Material material, float yaw = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = feet;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            YardKit.Cylinder(t, name + " body", V(0f, .55f, 0f), Vector3.up, .5f, 1.1f, material, YardKit.Solid.None);
            YardKit.Ball(t, name + " head", V(0f, 1.32f, 0f), .4f, material, YardKit.Solid.None);
            return t;
        }

        // A portrait on a wall: a canvas in a gilt frame, facing `normal` (one of ±x, ±z), its centre on the face.
        static void Portrait(Transform parent, string name, Vector3 centre, float wide, float tall, Vector3 normal, int canvas)
        {
            bool alongX = Mathf.Abs(normal.z) > .5f;
            Vector3 across = alongX ? Vector3.right : Vector3.forward;
            Vector3 Size(float a, float h, float d) => alongX ? V(a, h, d) : V(d, h, a);
            Picture(parent, name, centre + normal * .03f, Size(wide, tall, .04f), Canvas(canvas));
            Picture(parent, name + " frame", centre + normal * .05f + Vector3.up * (tall * .5f + .06f), Size(wide + .3f, .14f, .06f), Gilt);
            Picture(parent, name + " frame", centre + normal * .05f - Vector3.up * (tall * .5f + .06f), Size(wide + .3f, .14f, .06f), Gilt);
            Picture(parent, name + " frame", centre + normal * .05f + across * (wide * .5f + .08f), Size(.14f, tall + .26f, .06f), Gilt);
            Picture(parent, name + " frame", centre + normal * .05f - across * (wide * .5f + .08f), Size(.14f, tall + .26f, .06f), Gilt);
        }

        // A wall slab with rectangular holes, built as boxes. alongX: the slab runs along x between z t0 .. t1; else along z
        // between x t0 .. t1. A hole is (a0, a1, y0, y1): along the slab, and up.
        static void Cut(CourseBuilder b, string name, bool alongX, float t0, float t1, float a0, float a1, float y0, float y1, params Vector4[] holes)
        {
            var cuts = new List<float> { a0, a1 };
            foreach (var h in holes)
            {
                if (h.x > a0 && h.x < a1) cuts.Add(h.x);
                if (h.y > a0 && h.y < a1) cuts.Add(h.y);
            }
            cuts.Sort();
            for (int i = 1; i < cuts.Count; i++)
            {
                float s0 = cuts[i - 1], s1 = cuts[i];
                if (s1 - s0 < .001f) continue;
                float mid = (s0 + s1) * .5f;
                var spans = new List<Vector2>();
                foreach (var h in holes)
                    if (mid > h.x && mid < h.y) spans.Add(new Vector2(Mathf.Max(y0, h.z), Mathf.Min(y1, h.w)));
                spans.Sort((p, q) => p.x.CompareTo(q.x));
                float y = y0;
                foreach (var s in spans)
                {
                    if (s.x > y + .001f) Piece(y, s.x);
                    y = Mathf.Max(y, s.y);
                }
                if (y1 > y + .001f) Piece(y, y1);

                void Piece(float ya, float yb)
                {
                    if (alongX) Block(b, name, s0, s1, ya, yb, t0, t1);
                    else Block(b, name, t0, t1, ya, yb, s0, s1);
                }
            }
        }

        static Vector4 Hole(float a0, float a1, float y0, float y1) => new Vector4(a0, a1, y0, y1);

        // ------------------------------------------------------------------ the hall

        static void Hall(CourseBuilder b)
        {
            // The ground under everything (the gallery floor, the niches, the door's drum and the stair's foot).
            Ground(b, "PG gallery floor", -WallX, WallX + .6f, HallZ0 - .5f, ExitZ, 0f);
            Ground(b, "PG foyer floor", -FoyerX, FoyerX, -1.5f, HallZ0, 0f);
            YardKit.Span(b.parent, "PG foyer carpet", V(-2.5f, 0f, -1.5f), V(2.5f, .02f, HallZ0 + 2f), Carpet, YardKit.Solid.None);
            Block(b, "PG foyer wall W", -FoyerX - Face, -FoyerX, 0f, 6f, -1.5f, HallZ0 - .5f);
            Block(b, "PG foyer wall E", FoyerX, FoyerX + Face, 0f, 6f, -1.5f, HallZ0 - .5f);
            // The gallery's south wall over the foyer's arch.
            Cut(b, "PG gallery wall S", true, HallZ0 - .5f, HallZ0, -WallX, WallX, 0f, CeilY, Hole(-FoyerX, FoyerX, 0f, 6f));
            // The north wall: the exit under the equestrian portrait, on the balcony.
            Cut(b, "PG gallery wall N", true, NorthZ0, ExitZ, -WallX, WallX, 0f, CeilY, Hole(-ExitHalf, ExitHalf, SkyY, SkyY + ExitTall));
            // The ceiling and the skylight (pictures: nothing reaches them).
            Picture(b.parent, "PG ceiling", V(0f, CeilY + .15f, (HallZ0 + ExitZ) * .5f), V(2f * WallX, .3f, ExitZ - HallZ0 + 1f), Look.NoClimb);
            for (float z = 14f; z < ExitZ - 4f; z += 8f)
                Picture(b.parent, "PG skylight pane", V(0f, CeilY - .02f, z), V(8f, .04f, 6.5f), YardKit.Glass);
        }

        // ------------------------------------------------------------------ ① the workshop: the crates and the standing portraits

        static void Workshop(CourseBuilder b)
        {
            for (int r = 0; r < RowZ0.Length; r++)
            {
                Crates(b, r, -HallX, GapX0[r]);
                Crates(b, r, GapX1[r], HallX);
            }
            // The big standing portraits close the floor (7 m, cannot be held).
            Block(b, "PG standing portraits", -HallX, HallX, 0f, StandH, StandZ0, StandZ1);
            for (int i = 0; i < 3; i++)
                Portrait(b.parent, "PG standing portrait", V(-6.5f + 6.5f * i, 3.6f, StandZ0), 5.6f, 6.2f, Vector3.back, i + 2);
            // Props on the workshop floor by the walls: unpacked frames leaning on the crates' ends (pictures).
            Picture(b.parent, "PG leaning frame", V(-9.4f, .9f, 9.5f), V(.1f, 1.8f, 2.4f), Gilt);
            Picture(b.parent, "PG leaning frame", V(9.4f, .9f, 9.5f), V(.1f, 1.8f, 2.4f), Gilt);
        }

        // One row's crates between x0 and x1: plain boxes (planed - cannot be held) with straps.
        static void Crates(CourseBuilder b, int row, float x0, float x1)
        {
            float z0 = RowZ0[row], z1 = RowZ1[row];
            int n = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / 2.6f));
            float w = (x1 - x0) / n;
            for (int i = 0; i < n; i++)
            {
                float a = x0 + i * w, c = a + w;
                Block(b, "PG picture crate", a, c, 0f, CrateH, z0, z1);
                Picture(b.parent, "PG crate strap", V((a + c) * .5f, CrateH * .55f, (z0 + z1) * .5f), V(w - .15f, .14f, z1 - z0 + .04f), Wood);
                Picture(b.parent, "PG crate strap", V(c - .03f, CrateH * .5f, (z0 + z1) * .5f), V(.1f, CrateH - .1f, z1 - z0 + .04f), Wood);
            }
        }

        // A long wall's stretch with the frames' doors (west: the store's; east: the hanging places), z0..z1.
        static void NicheWall(CourseBuilder b, string name, float side, float z0, float z1)
        {
            float face = side * HallX, back = side * (HallX + NicheD), outer = side * WallX;
            var holes = new List<Vector4>();
            for (int l = 0; l < T.LaneZ0.Length; l++) holes.Add(Hole(T.LaneZ0[l], T.LaneZ1[l], 0f, NicheH));
            Cut(b, name + " face", false, Mathf.Min(face, back), Mathf.Max(face, back), z0, z1, 0f, CeilY, holes.ToArray());
            Block(b, name, Mathf.Min(back, outer), Mathf.Max(back, outer), 0f, CeilY, z0, z1);
        }

        // ------------------------------------------------------------------ the east wall: the door, the servants' stair, the upper floor

        static void EastWall(CourseBuilder b)
        {
            NicheWall(b, "PG east wall", 1f, HallZ0 - .5f, DoorBlockZ0);
            Block(b, "PG east wall S of the door", HallX, WallX + .6f, 0f, CeilY, DoorBlockZ0, DoorBlockZ1);

            // ①→② The door's drum: the wall's opening (z 41.2 .. 44.9), the lid at 3.4 m, the wall over it; the drum's closed
            // arcs (east and south: yaw 45 .. 230 degrees) outside the wings' sweep.
            Block(b, "PG door jamb S", HallX, PassX0, 0f, CeilY, DoorBlockZ1, DoorOpenZ0);
            Block(b, "PG door lid", HallX - .25f, WallX + .6f, DoorLid, DoorLid + .3f, DoorBlockZ1, PassZ0 + .85f);
            Block(b, "PG east wall over the door", HallX, WallX + .6f, DoorLid + .3f, CeilY, DoorBlockZ1, PassZ0);
            for (float yaw = 45f; yaw < 230f; yaw += 15f)
            {
                float mid = (yaw + 7.5f) * Mathf.Deg2Rad;
                var at = DoorC + V(Mathf.Sin(mid), 0f, Mathf.Cos(mid)) * DoorWall;
                YardKit.Box(b.parent, "PG door drum wall", V(at.x, DoorLid * .5f, at.z), V(.3f, DoorLid, .8f), Look.NoClimb, YardKit.Solid.NoClimb,
                            Quaternion.Euler(0f, yaw + 7.5f + 90f, 0f));
            }

            // ② The servants' way: its walls (the gallery side has the bridge's doorstep opening), its ceiling at 13 m.
            Cut(b, "PG east passage wall W", false, HallX, PassX0, PassZ0, StepZ1, 0f, CeilY, Hole(BridgeOpenZ0, BridgeOpenZ1, BridgeY, PassCeil));
            Block(b, "PG east passage wall E", PassX1, WallX, 0f, CeilY, PassZ0, StepZ1);
            Block(b, "PG east passage ceiling", PassX0, PassX1, PassCeil, CeilY, PassZ0, StepZ1);
            b.Ramp("PG servants' stair", PassX0, PassX1, StairZ0, StairZ1, 0f, StairTop, StairTop + .5f);
            for (float z = StairZ0 + .2f; z < StairZ1; z += .55f)
                Picture(b.parent, "PG stair nosing", V((PassX0 + PassX1) * .5f, StairY(z) + .03f, z), V(PassX1 - PassX0 - .1f, .04f, .08f), Wood);
            Mass(b, "PG stair landing", PassX0, PassX1, 0f, StairTop, StairZ1, LadderZ);
            Mass(b, "PG bridge doorstep E", PassX0, PassX1, 0f, BridgeY, LadderZ, StepZ1, Look.Rest);
            Deck(b, "PG bridge doorstep E ledge", HallX - Ledge, PassX0, BridgeOpenZ0, BridgeOpenZ1, BridgeY, 1f, Look.Rest);
            StairLadder(b);
            Block(b, "PG east wall N of the passage", HallX, WallX, 0f, CeilY, StepZ1, UpZ0);

            // The east upper floor: 14 m from the beam, a ladder to 17.5, a ramp to 18.5, the skylight walk's doorstep.
            Cut(b, "PG east upper wall W", false, HallX, PassX0, UpZ0, UpZ1, 0f, CeilY,
                Hole(UpZ0, UpBeamOpenZ1, BeamY, LoftY), Hole(SkyOpenZ0, SkyOpenZ1, SkyY, UpCeil));
            Block(b, "PG east upper wall E", PassX1, WallX, 0f, CeilY, UpZ0, UpZ1);
            Block(b, "PG east upper ceiling", PassX0, PassX1, UpCeil, CeilY, UpZ0, UpZ1);
            Mass(b, "PG east upper floor", PassX0, PassX1, 0f, BeamY, UpZ0, UpLadderZ, Look.Rest);
            Deck(b, "PG beam doorstep E ledge", HallX - Ledge, PassX0, UpZ0, UpBeamOpenZ1, BeamY, 1f, Look.Rest);
            Mass(b, "PG east upper ladder block", PassX0, PassX1, 0f, LoftY, UpLadderZ, UpLadderZ1);
            Ladder(b, "PG upper ladder", LadderX0, LadderX1, UpLadderZ - .2f, UpLadderZ, BeamY, LoftY);
            b.Ramp("PG east upper ramp", PassX0, PassX1, UpLadderZ1, UpRampZ1, LoftY, SkyY, 2f);
            Block(b, "PG east upper ramp fill", PassX0, PassX1, 0f, LoftY - 1f, UpLadderZ1, UpRampZ1);
            Mass(b, "PG skylight doorstep E", PassX0, PassX1, 0f, SkyY, UpRampZ1, UpZ1, Look.Rest);
            Deck(b, "PG skylight doorstep E ledge", HallX - SkyLedge, PassX0, SkyOpenZ0, SkyOpenZ1, SkyY, 1f, Look.Rest);
            // Windows onto the gallery (pictures on the inner face: the whole crowd below and the skylight above).
            Picture(b.parent, "PG upper window", V(PassX0 + .02f, 20f, 120f), V(.04f, 2f, 6f), YardKit.Glass);
            Block(b, "PG east wall N", HallX, WallX, 0f, CeilY, UpZ1, ExitZ);
        }

        // ------------------------------------------------------------------ the west wall: the picture store, the west landing

        static void WestWall(CourseBuilder b)
        {
            NicheWall(b, "PG west wall", -1f, HallZ0 - .5f, StoreZ0);

            // ④ The store's passage: the bridge's doorstep (9.5), the ramp to 10.5, the 3.5 m step to the 14 m landing; the
            // rack bay beyond the wall, through the slots the racks slide in.
            Cut(b, "PG store wall E", false, StoreX1, -HallX, StoreZ0, StoreZ1, 0f, CeilY,
                Hole(StoreZ0, StoreOpenZ1, BridgeY, PassCeil), Hole(BeamOpenZ0, StoreZ1, BeamY, LoftY));
            var slots = new List<Vector4>();
            for (int i = 0; i < T.GateZ.Length; i++)
            {
                float z = T.GateZ[i], floor = StoreFloor(z);
                slots.Add(Hole(z - .15f, z + .15f, floor, floor + T.PanelH + .05f));
                slots.Add(Hole(z - .75f, z + .75f, floor + T.PanelH, floor + T.PanelH + .3f));
            }
            slots.Add(Hole(T.ClimbZ - .15f, T.ClimbZ + .15f, StoreY, BeamY + .05f));
            Cut(b, "PG store bay wall", false, -WallX, StoreX0, StoreZ0, StoreZ1, 0f, CeilY, slots.ToArray());
            Block(b, "PG store ceiling", StoreX0, StoreX1, LoftY, CeilY, StoreZ0, StoreZ1);
            Mass(b, "PG bridge doorstep W", StoreX0, StoreX1, 0f, BridgeY, StoreZ0, RampZ0, Look.Rest);
            Deck(b, "PG bridge doorstep W ledge", StoreX1, -HallX + Ledge, StoreZ0, StoreOpenZ1, BridgeY, 1f, Look.Rest);
            b.Ramp("PG store ramp", StoreX0, StoreX1, RampZ0, RampZ1, BridgeY, StoreY, 1.5f);
            Block(b, "PG store ramp fill", StoreX0, StoreX1, 0f, BridgeY - 1f, RampZ0, RampZ1);
            Mass(b, "PG store step foot", StoreX0, StoreX1, 0f, StoreY, RampZ1, StepZ);
            Mass(b, "PG store landing (14 m)", StoreX0, StoreX1, 0f, BeamY, StepZ, StoreZ1, Look.Rest);
            Deck(b, "PG beam doorstep W ledge", StoreX1, -HallX + Ledge, BeamOpenZ0, StoreZ1, BeamY, 1f, Look.Rest);
            // The bay: a closed room of racks (only the slots open onto the passage).
            Block(b, "PG rack bay floor", BayX0 - .5f, -WallX, BridgeY - .5f, BridgeY, BayZ0 - .5f, BayZ1 + .5f);
            Block(b, "PG rack bay wall W", BayX0 - .5f, BayX0, BridgeY, LoftY + .5f, BayZ0 - .5f, BayZ1 + .5f);
            Block(b, "PG rack bay wall S", BayX0, -WallX, BridgeY, LoftY + .5f, BayZ0 - .5f, BayZ0);
            Block(b, "PG rack bay wall N", BayX0, -WallX, BridgeY, LoftY + .5f, BayZ1, BayZ1 + .5f);
            Block(b, "PG rack bay ceiling", BayX0 - .5f, -WallX, LoftY, LoftY + .5f, BayZ0 - .5f, BayZ1 + .5f);

            Block(b, "PG west wall N of the store", -WallX, -HallX, 0f, CeilY, StoreZ1, LandZ0);
            // ⑥ → ⑦ The west landing: a 2 m ledge in the wall at 18.5 from the skylight walk's end north to the balcony.
            Mass(b, "PG west landing", LandX0, -HallX, 0f, SkyY, LandZ0, LandZ1, Look.Rest);
            Deck(b, "PG skylight doorstep W ledge", -HallX, -HallX + SkyLedge, SkyW.z - 2f, SkyW.z + 2f, SkyY, 1f, Look.Rest);
            Block(b, "PG west landing ceiling", LandX0, -HallX, LandCeil, CeilY, LandZ0, LandZ1);
            Block(b, "PG west landing rail", -HallX, -HallX + .2f, SkyY, SkyY + 1.1f, SkyW.z + 2.2f, ApronZ0 - .1f);
            Block(b, "PG west wall by the landing", -WallX, LandX0, 0f, CeilY, LandZ0, LandZ1);
            Block(b, "PG west wall N", -WallX, -HallX, 0f, CeilY, LandZ1, ExitZ);
        }

        // ------------------------------------------------------------------ ⑦ the end balcony: the apron, the rooms, the servants' way under them

        static void Balcony(CourseBuilder b)
        {
            int n = T.PartitionZ.Length;
            float lastZ = T.PartitionZ[n - 1] + T.PartT;
            // Under the rooms: the servants' way (a pocket per room at 15 m) in the balcony's mass.
            Block(b, "PG balcony mass", -HallX, HallX, PocketY - 1.5f, PocketY - .5f, PocketZ0 - .3f, NorthZ0);
            Deck(b, "PG servants' way floor", -RoomX, RoomX, PocketZ0, lastZ, PocketY, .5f, Look.Down);
            Block(b, "PG balcony mass W", -HallX, -RoomX, PocketY - .5f, SkyY, PocketZ0 - .3f, NorthZ0);
            Block(b, "PG balcony mass E", RoomX, HallX, PocketY - .5f, SkyY, PocketZ0 - .3f, NorthZ0);
            Block(b, "PG servants' way wall S", -RoomX, RoomX, PocketY - .5f, SkyY - .5f, PocketZ0 - .3f, PocketZ0);
            for (int k = 0; k < n - 1; k++)
            {
                float z = T.PartitionZ[k] + T.PartT;
                Block(b, "PG servants' way wall", -RoomX, RoomX, PocketY, SkyY - .5f, z, z + .3f);
            }
            Block(b, "PG balcony mass N", -RoomX, RoomX, PocketY - .5f, SkyY - .5f, lastZ, NorthZ0);
            // The apron (with room 0's hatch) and its rail; the rooms' floors (each with its hatch), the floor to the exit.
            for (int k = 0; k < n; k++) RoomFloor(b, k);
            Block(b, "PG balcony rail", -HallX, HallX, SkyY, SkyY + 1.1f, ApronZ0, ApronZ0 + .2f);
            Deck(b, "PG exit floor", -RoomX, RoomX, lastZ, ExitZ, SkyY, .5f, Look.Rest);
            // The rooms' side walls and the partitions (to the ceiling, cannot be held), each with its two portraits' doorways.
            Block(b, "PG portrait rooms wall W", -HallX, -RoomX, SkyY, CeilY, ApronZ1, NorthZ0);
            Block(b, "PG portrait rooms wall E", RoomX, HallX, SkyY, CeilY, ApronZ1, NorthZ0);
            for (int k = 0; k < n; k++)
            {
                float z = T.PartitionZ[k];
                Cut(b, "PG partition " + (k + 1), true, z, z + T.PartT, -RoomX, RoomX, SkyY - .5f, CeilY,
                    Hole(T.DoorWest[k] - T.DoorW * .5f, T.DoorWest[k] + T.DoorW * .5f, SkyY - .5f, SkyY + T.DoorTall),
                    Hole(T.DoorEast[k] - T.DoorW * .5f, T.DoorEast[k] + T.DoorW * .5f, SkyY - .5f, SkyY + T.DoorTall));
            }
        }

        // Room k's floor round its hatch (room 0: the whole apron), the hatch's rails, the servants' way's ladder up to it.
        // The hatch is in the room's east corner by the side wall (the portraits' doorways are all within 4.2 m of the
        // middle): its ladder is the floor's face north of it, so a climber comes out on the strip between the hatch and
        // the partition and walks back into the room; rails on its other sides.
        static void RoomFloor(CourseBuilder b, int k)
        {
            float z0 = k == 0 ? ApronZ0 : RoomZ0(k), z1 = RoomZ1(k), x0 = k == 0 ? -HallX : -RoomX;
            float hx0 = RoomX - 1.2f, hx1 = RoomX, hz0 = RoomZ0(k) + .3f, hz1 = hz0 + 1f;
            string name = k == 0 ? "PG balcony apron" : "PG portrait room " + k + " floor";
            Deck(b, name, x0, hx0, z0, z1, SkyY, .5f);
            Deck(b, name, hx0, hx1, z0, hz0, SkyY, .5f);
            Deck(b, name, hx0, hx1, hz1, z1, SkyY, .5f);
            if (k == 0) Deck(b, name, hx1, HallX, z0, z1, SkyY, .5f);
            var ladder = YardKit.Span(b.parent, "PG servants' way ladder " + k, V(hx0, PocketY, hz1), V(hx1, SkyY, hz1 + .3f), Look.Climb, YardKit.Solid.Solid);
            ladder.AddComponent<CourseFloor>();
            for (float y = PocketY + .3f; y < SkyY - .1f; y += .35f)
                Picture(b.parent, "PG servants' way ladder rung", V(hx0 + .6f, y, hz1 - .04f), V(1f, .06f, .06f), Wood);
            Block(b, "PG hatch rail", hx0 - .1f, hx0, SkyY, SkyY + .9f, hz0 - .1f, hz1);
            Block(b, "PG hatch rail", hx0, hx1, SkyY, SkyY + .9f, hz0 - .1f, hz0);
            if (k == 0) Block(b, "PG hatch rail", hx1, hx1 + .1f, SkyY, SkyY + .9f, hz0 - .1f, hz1 + .3f);
        }
    }
}
