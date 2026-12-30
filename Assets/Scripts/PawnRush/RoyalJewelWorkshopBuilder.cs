using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // The royal jewel workshop (왕실 세공실, R1123: structure A "거울에 꺾이는 빛", design v0.1, grey box), mid obstacle section
    // 2-8: the workshop on the day the big stone for the new crown is cut. One hall (64 x 137 m, 38 m to its ceiling, a
    // skylight over its middle) over the polishing vats; the stone yard (floor 0) in its south end with a line of swinging
    // sieves over a dust pit and, since the user's first run (12-20), a causeway north beside the second pit under three
    // raw-stone claws; three L-shaped lofts along the east wall, each with a wing back west - the cutting
    // loft (4.4 m, the stone-saw carts), the grinding loft (8.8 m, the grindstone row), the polishing loft (13.2 m) - the
    // north shelf (17.6 m) and the crown stand (20 m) with the exit in the north wall. The way up is ridden on the jewels'
    // lights, carried along them (since the 12-20 run: no teleport): from a jewel's plate to a frame on the next loft (beams
    // 1 - 3), then two prisms' branches (one frame of three holds). Heights from the yard's floor, which is the section's
    // frame (the entry's threshold is the origin); x east,
    // z north (the way in). Every number is jewel_workshop_layout.py's (ArtSource/PawnRush/RoyalJewelWorkshop) - the
    // devices' in RoyalJewelWorkshopTimes - and from now on these are the ones that count. Colours are meanings
    // (RoyalClockTowerLook): orange held, slate not held, purple moving, green rest, red a signal, grey floor. No pieces or
    // people anywhere: the machines are seen. Light and glowing glass are drawn in code (the light shafts here are the grey
    // box's stand-ins for them).
    public static partial class RoyalJewelWorkshopBuilder
    {
        public const string FrameName = "Workshop (the stone yard's floor at section y 0)";
        public const string RoofName = "JW roof (pictures)";

        // ------------------------------------------------------------------ the place (jewel_workshop_layout.py)
        public const float YardY = 0f, SawY = 4.4f, GrindY = 8.8f, PolishY = 13.2f, ShelfY = 17.6f, StandY = 20f;
        public const float VatY = -1.5f, VatFloor = -3f, Ceiling = 38f, Wall = .5f, DeckT = .6f;
        public const float HallX0 = -32f, HallX1 = 32f, HallZ1 = 137f, YardZ1 = 34f, EntryHalf = 6f, EntryLid = 6f, ParapetH = 1.2f;
        public const float SkyX0 = -20f, SkyX1 = 14f, SkyZ0 = 37f, SkyZ1 = 123f;
        public const float HeapH = 2.5f, BigStoneTop = 5f;
        public static readonly Vector4[] Heaps = { new Vector4(-23f, 6f, 10f, 29.5f), new Vector4(6f, 32f, 0f, 29.5f), new Vector4(17.5f, 32f, 29.5f, 34f) };
        public static readonly Vector4 BigStone = new Vector4(-17f, -7f, 14f, 21f);
        // The sieve line's pit and the claws' pit west of their causeway (x0, x1, z0, z1) and the yard's floors round them;
        // the entry's apron. The yard's floors are YardDeep thick: their faces are the pits' walls down to the ground.
        public static readonly Vector4[] Pits = { new Vector4(-26.7f, -3f, 0f, 10f), new Vector4(-32f, T.CauseX0, 11.5f, 30.6f) };
        public const float ApronX0 = -6f, ApronZ1 = 2.25f, RailH = 1.4f, YardDeep = T.PitD + 2f;
        // The lofts: a strip along the east wall (x StripX0 .. HallX1) and a wing back west.
        public const float StripX0 = 23f, RowX = 27.5f;
        public const float SawZ0 = 42f, SawZ1 = 66f, SawWingX0 = 8f, SawWingZ0 = 60f;
        public const float GrindZ0 = 74f, GrindZ1 = 101f, GrindWingX0 = -3f, GrindWingZ0 = 95f;
        // The polishing loft's wing is a stub now (x PolishWingX0..StripX0): prism 1 stands on the strip's north end (R1123, 12-20).
        public const float PolishZ0 = 104f, PolishZ1 = 119f, PolishWingX0 = 19f, PolishWingZ0 = 113f;
        public const float ShelfX0 = 16f, ShelfZ0 = 125f;
        public const float StandX0 = -8f, StandX1 = 8f, StandZ0 = 123f, ColX0 = -3f, ColX1 = 3f, ColZ0 = 125f, ColZ1 = 133f;
        public const float ExitX = -4f, ExitHalf = 6f, ExitH = 5f, ExitLandZ0 = 131f;
        // The grindstone row: row 1 north along the strip, the corner, row 2 west along the wing.
        public const float Row1Z0 = 78f, Row1Z1 = Row1Z0 + T.RowSplit * T.StonePitch, Row2Z = 98f, Row2X1 = 23f;
        public const float Row2X0 = Row2X1 - (T.StoneN - T.RowSplit) * T.StonePitch;
        public const float TroughRail = 1f, TroughWall = .25f, TroughY = GrindY - .4f;   // TroughY: the water's face
        // The jewels' plates, the mirrors, the frames the lights end in and where a ride puts one.
        public const float PlateR = 2f, PlateT = .12f;
        public static readonly Vector3 Plate1 = new Vector3(13f, YardY, 32f), Plate2 = new Vector3(11f, SawY, 63f), Plate3 = new Vector3(1f, GrindY, 98f);
        public static readonly Vector3 Mirror1 = new Vector3(8f, 11f, 75f), Mirror2 = new Vector3(6f, 15.5f, 110f);
        public static readonly Vector3 Frame1 = new Vector3(RowX, SawY, 43.6f), Frame2 = new Vector3(RowX, GrindY, 75f), Frame3 = new Vector3(T.Beam3X, PolishY, T.LoopZ0);
        public static readonly Vector3 Land1 = new Vector3(RowX, SawY, 45.2f), Land2 = new Vector3(RowX, GrindY, 76.6f), Land3 = new Vector3(RowX, PolishY, 106.4f);
        // The prisms (R1123 after the user's 12-20 shot of prism 1: "어디를 타야 할 지 이건 뭐지"): each crystal stands just
        // behind its row of three gold rings and everything points the way on - prism 1 on the polishing strip's north end
        // facing north, its frames on the north shelf's south lip straight ahead (x ShelfFrameX, its rings at z Rings1Z);
        // prism 2 on the north shelf facing west, its frames on the crown stand's east lip straight ahead (z StandFrameZ,
        // its rings at x Rings2X). Ring k's branch goes straight to frame k, beside the others, never across them.
        public static readonly Vector3 Prism1 = new Vector3(26.5f, PolishY, 112.5f), Prism2 = new Vector3(23f, ShelfY, 131f);
        public const float Rings1Z = 116.5f, Rings2X = 18.5f;
        public static readonly float[] ShelfFrameX = { 22.5f, 26.5f, 30.5f }, StandFrameZ = { 127f, 131f, 135f };
        public const float CatchW = 2.5f, CatchOut = 1.2f, CatchWallH = 1.4f, CatchLand = 2f;
        // R1123 (the user's 12-21 run: "이 구간 막혀서 떨어지는 리스폰 지역에서 살아났어"): the checkpoint past a prism (7 on the
        // shelf, 8 on the crown stand) starts CatchKeep in from the lip its frames hang on. A body in a wrong frame reached
        // over the frame's wall into the trigger (it began 0.05 m behind the wall on the shelf and at the wall on the stand),
        // so the tipped frame's fall came back on the crown stand, past the prism. The wall is 0.2 m: a limb over it now
        // needs a metre; a right rider is set down CatchLand in, 0.8 m inside.
        public const float CatchKeep = 1.2f;
        public static readonly Vector3 Crown = new Vector3(0f, StandY + 2.5f, 128f);

        // Grey-box pictures (no collider unless said).
        static Material Dust => Arena.Lit("M_JewelDust", Arena.Hex("#CDBA94"), 0f, .95f);
        static Material Heap => Arena.Lit("M_JewelHeap", Arena.Hex("#9C8E78"), 0f, .9f);
        static Material Vat => Arena.Lit("M_JewelVat", Arena.Hex("#3F5B66"), 0f, .15f);
        static Material Shine => Arena.Emissive(Arena.Hex("#FFF4D8"), 1.6f);
        static Material LightEnd => Arena.Emissive(Arena.Hex("#FFFFFF"), 2.2f);
        static Material Gem => Arena.Lit("M_JewelGem", Arena.Hex("#7A4FBF"), 0f, .1f);
        static Material Crystal => Arena.Lit("M_JewelCrystal", Arena.Hex("#CFEAF4"), 0f, .05f);
        static Material MirrorGlass => Arena.Lit("M_JewelMirror", Arena.Hex("#DDE6EE"), 0f, .05f);
        static Material Plate => Arena.Lit("M_JewelPlate", Arena.Hex("#EFE2C4"), 0f, .6f);
        static Material Arrow => Arena.Lit("M_JewelArrow", Arena.Hex("#FFD45A"), 0f, .5f);
        static Material Velvet => Arena.Lit("M_JewelVelvet", Arena.Hex("#8E1F2C"), 0f, .9f);
        static Material DarkFrame => Arena.Lit("M_JewelDarkFrame", Arena.Hex("#3A332A"), 0f, .8f);
        static Material LampOn => Arena.Emissive(Arena.Hex("#FFE08A"), 2f);
        static Material LampOff => Arena.Lit("M_JewelLampOff", Arena.Hex("#5B5240"), 0f, .5f);
        static Material Wood => YardKit.WoodDark;
        static Material Brass => YardKit.Gold;
        static Material Iron => YardKit.Iron;

        public static void Build(RoyalJewelWorkshopSection workshop)
        {
            var root = workshop.transform;
            var old = root.Find(RoyalJewelWorkshopSection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(RoyalJewelWorkshopSection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var frame = new GameObject(FrameName).transform;
            frame.SetParent(content.transform, false);
            var b = new CourseBuilder(Look.Kit, frame);

            Hall(b);
            Yard(b);
            Lofts(b);
            ShelfAndStand(b);
            Roof(b);
            Sieves(b);
            Claws(b);
            Beams(b);
            Arms(b);
            Carts(b);
            Grindstones(b);
            Prisms(b);
            Props(b);
            TheWay(b);
            Course(b);

            workshop.GetComponent<PawnRushSection>().Describe(RoyalJewelWorkshopSection.Id, RoyalJewelWorkshopSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, RoyalJewelWorkshopSection.Entry, RoyalJewelWorkshopSection.Exit, 0f, Beats());
            if (Application.isPlaying) content.AddComponent<RoyalJewelWorkshopDressing>();   // R1123 (12-22): the Blender models over the grey box
            if (Application.isPlaying) content.AddComponent<RoyalJewelWorkshopSound>();      // R1123 (12-26): the sounds, sign by sign
            if (Application.isPlaying) content.AddComponent<RoyalJewelWorkshopRideView>();   // R1123 (12-27): a ride on its rider's screen
            if (Application.isPlaying) content.AddComponent<RoyalJewelWorkshopBinView>();    // R1123 (12-27): the camera over the stone bins
            content.SetActive(true);   // the movers wake here with their pose on the clock
        }

        // ------------------------------------------------------------------ the benches and cases along the walls

        // R1123 (12-22, the user: "그래" to "벽 쪽 소품을 기물이 부딪히도록 막을까요?"): what jw_map.py's dressing() stands along the
        // walls is solid - x0, x1, z0, z1, floor, height of each, out to the wall so nobody gets behind one. Not held (slate);
        // the models cover the boxes. Kept off the prisms' rings, the rides' landings, the respawn spots and the carts' lanes
        // (the validation's E10): move a model in dressing() and its box here together.
        public const string PropName = "JW wall prop: ";
        public static readonly (string name, float x0, float x1, float z0, float z1, float floor, float height)[] WallProps =
        {
            ("stool 1", 30.95f, HallX1, 43.45f, 44.15f, SawY, .62f),
            ("bench 1", 31.1f, HallX1, 44.4f, 46.8f, SawY, 1f),
            ("tumbling barrel 1", 30.7f, HallX1, 63.6f, 65.45f, SawY, 1.65f),
            ("tumbling barrel 2", 30.7f, HallX1, GrindZ0, 75.75f, GrindY, 1.65f),
            ("raw stone 1", 31.2f, HallX1, 104.65f, 105.75f, PolishY, 1.1f),
            ("stool 2", 30.9f, HallX1, 106.5f, 107.3f, PolishY, .62f),
            ("bench 2", 31.1f, HallX1, 108f, 110.4f, PolishY, 1f),
            ("jointed mirror", 30.95f, HallX1, 111.15f, 112.1f, PolishY, 1.85f),
            ("bench 3", 31.1f, HallX1, 113f, 115.4f, PolishY, 1f),
            ("raw stone 2", 31.15f, HallX1, 129.7f, 131.1f, ShelfY, 1.4f),
            ("display case 1", 30.95f, HallX1, 132.4f, 133.6f, ShelfY, 1.75f),
            ("raw stone 3", 31.15f, HallX1, 135.2f, 136.6f, ShelfY, 1.4f),
            ("display case 2", 3.4f, 4.6f, 136f, HallZ1, StandY, 1.75f),
        };

        static void Props(CourseBuilder b)
        {
            foreach (var p in WallProps) Block(b, PropName + p.name, p.x0, p.x1, p.floor, p.floor + p.height, p.z0, p.z1);
        }

        // ------------------------------------------------------------------ helpers

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // A face that cannot be held (slate), x0..x1, y0..y1, z0..z1.
        static GameObject Block(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1, Material material = null) =>
            YardKit.Span(b.parent, name, V(x0, y0, z0), V(x1, y1, z1), material != null ? material : Look.NoClimb, YardKit.Solid.NoClimb);

        // A floor walked on whose edges cannot be held: grey (or `material`), `thick` deep under `top`.
        static GameObject Deck(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top, float thick = DeckT, Material material = null)
        {
            var go = YardKit.Span(b.parent, name, V(x0, top - thick, z0), V(x1, top, z1), material != null ? material : Look.Floor, YardKit.Solid.NoClimb);
            go.AddComponent<CourseFloor>();
            return go;
        }

        static GameObject Picture(Transform parent, string name, Vector3 centre, Vector3 size, Material material, Quaternion? turn = null) =>
            YardKit.Box(parent, name, centre, size, material, YardKit.Solid.None, turn);

        static GameObject PictureSpan(Transform parent, string name, Vector3 min, Vector3 max, Material material) =>
            YardKit.Span(parent, name, min, max, material, YardKit.Solid.None);

        // Walnut posts under a loft's corners and along its lip, down to the vats (pictures: nothing climbs from the vat).
        static void Posts(CourseBuilder b, Transform at, float x0, float x1, float z0, float z1, float top)
        {
            for (float x = x0 + .3f; x <= x1 - .29f; x += Mathf.Max(1f, (x1 - x0 - .6f) / Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 8f))))
                foreach (float z in new[] { z0 + .3f, z1 - .3f })
                    Picture(at, "JW loft post", V(x, (VatFloor + top - DeckT) * .5f, z), V(.4f, top - DeckT - VatFloor, .4f), Wood);
        }

        // A pit's ground (12-21): a mesh of PitCell cells, dust drifts PitBump high over PitD deep, rising PitRise against the
        // walls (a bowl, no flat floor), never nearer the yard than a metre under the dead zone; a few spilt raw stones on it.
        // Solid (nothing falls through it), though the dead zone takes everyone first.
        static void PitGround(CourseBuilder b, int p)
        {
            Vector4 r = Pits[p];
            int nx = Mathf.Max(2, Mathf.CeilToInt((r.y - r.x) / T.PitCell)), nz = Mathf.Max(2, Mathf.CeilToInt((r.w - r.z) / T.PitCell));
            var points = new Vector3[(nx + 1) * (nz + 1)];
            var uv = new Vector2[points.Length];
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float x = Mathf.Lerp(r.x, r.y, i / (float)nx), z = Mathf.Lerp(r.z, r.w, j / (float)nz);
                    points[j * (nx + 1) + i] = V(x, PitGroundY(p, x, z), z);
                    uv[j * (nx + 1) + i] = new Vector2(x * .25f, z * .25f);
                }
            var tris = new int[nx * nz * 6];
            for (int j = 0, n = 0; j < nz; j++)
                for (int i = 0; i < nx; i++, n += 6)
                {
                    int a = j * (nx + 1) + i, c = a + nx + 1;
                    tris[n] = a; tris[n + 1] = c; tris[n + 2] = a + 1;
                    tris[n + 3] = a + 1; tris[n + 4] = c; tris[n + 5] = c + 1;
                }
            var mesh = new Mesh { name = "JW dust pit " + (p + 1) + " ground", vertices = points, uv = uv, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("JW dust pit " + (p + 1) + " (ground)");
            go.transform.SetParent(b.parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Dust;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            // Spilt raw stones (pictures), the same every build.
            var at = b.Group("JW dust pit " + (p + 1) + " stones (pictures)");
            int stones = Mathf.RoundToInt((r.y - r.x) * (r.w - r.z) / 18f);
            for (int k = 0; k < stones; k++)
            {
                float u = Hash(p * 101 + k * 7 + 1), w = Hash(p * 101 + k * 7 + 2), s = .35f + .7f * Hash(p * 101 + k * 7 + 3);
                float x = Mathf.Lerp(r.x + 1f, r.y - 1f, u), z = Mathf.Lerp(r.z + 1f, r.w - 1f, w);
                Picture(at, "JW spilt raw stone", V(x, PitGroundY(p, x, z) + s * .25f, z), V(s, s * .7f, s * .85f), Heap,
                        Quaternion.Euler(360f * Hash(p * 101 + k * 7 + 4), 360f * Hash(p * 101 + k * 7 + 5), 360f * Hash(p * 101 + k * 7 + 6)));
            }
        }

        // The pit's ground height at (x, z) (in the workshop's frame).
        public static float PitGroundY(int p, float x, float z)
        {
            Vector4 r = Pits[p];
            float edge = Mathf.Min(Mathf.Min(x - r.x, r.y - x), Mathf.Min(z - r.z, r.w - z));
            float bowl = T.PitRise * Mathf.Pow(1f - Mathf.Clamp01(edge / 3.5f), 2f);
            float drift = T.PitBump * (.5f * Mathf.Sin(x * .55f + z * .21f + p) + .3f * Mathf.Sin(z * .73f - x * .37f + 1.3f) + .2f * Mathf.Sin((x + z) * 1.31f + .7f));
            return Mathf.Min(-T.PitD + bowl + drift, -T.PitKill - 1f);
        }

        static float Hash(int n)
        {
            float s = Mathf.Sin(n * 12.9898f) * 43758.547f;
            return s - Mathf.Floor(s);
        }

        // ------------------------------------------------------------------ the hall: walls, the vats

        static void Hall(CourseBuilder b)
        {
            // The vats under everything north of the yard: a dark floor at 3 m down and the liquid at 1.5 m (Course: the kill).
            YardKit.Span(b.parent, "JW vat floor", V(HallX0, VatFloor - 1f, YardZ1), V(HallX1, VatFloor, HallZ1), Vat, YardKit.Solid.NoClimb).AddComponent<CourseFloor>();
            var at = b.Group("JW vats (pictures)");
            PictureSpan(at, "JW polishing liquid", V(HallX0, VatY - .02f, YardZ1), V(HallX1, VatY, HallZ1), YardKit.Water);
            for (float z = 40f; z < HallZ1 - 4f; z += 16f)
                PictureSpan(at, "JW vat rim", V(HallX0, VatY - .3f, z), V(HallX1, VatY + .15f, z + .4f), Iron);
            // The walls (38 m), the entry's opening in the south wall and the exit's in the north wall.
            // (down to the pits' ground under the yard since 12-21)
            Block(b, "JW west wall", HallX0 - Wall, HallX0, -YardDeep, Ceiling, -Wall, HallZ1 + Wall);
            Block(b, "JW east wall", HallX1, HallX1 + Wall, -YardDeep, Ceiling, -Wall, HallZ1 + Wall);
            Block(b, "JW south wall (west of the entry)", HallX0, -EntryHalf, -YardDeep, Ceiling, -Wall, 0f);
            Block(b, "JW south wall (east of the entry)", EntryHalf, HallX1, -YardDeep, Ceiling, -Wall, 0f);
            Block(b, "JW south wall (over the entry)", -EntryHalf, EntryHalf, EntryLid, Ceiling, -Wall, 0f);
            Block(b, "JW north wall (west of the exit)", HallX0, ExitX - ExitHalf, VatFloor, Ceiling, HallZ1, HallZ1 + Wall);
            Block(b, "JW north wall (east of the exit)", ExitX + ExitHalf, HallX1, VatFloor, Ceiling, HallZ1, HallZ1 + Wall);
            Block(b, "JW north wall (under the exit)", ExitX - ExitHalf, ExitX + ExitHalf, VatFloor, StandY, HallZ1, HallZ1 + Wall);
            Block(b, "JW north wall (over the exit)", ExitX - ExitHalf, ExitX + ExitHalf, StandY + ExitH, Ceiling, HallZ1, HallZ1 + Wall);
            PictureSpan(at, "JW entry arch", V(-EntryHalf, EntryLid - .4f, -Wall - .3f), V(EntryHalf, EntryLid + .6f, 0f), YardKit.WallStone);
            PictureSpan(at, "JW exit arch", V(ExitX - ExitHalf, StandY + ExitH - .4f, HallZ1 - .3f), V(ExitX + ExitHalf, StandY + ExitH + .6f, HallZ1), Brass);
        }

        // ------------------------------------------------------------------ the stone yard (floor 0)

        // The yard's floors round the two pits, YardDeep thick so their faces are the pits' walls (slate: nothing climbs out).
        static void Yard(CourseBuilder b)
        {
            Deck(b, "JW yard (the entry's pocket and the east)", Pits[0].y, HallX1, 0f, Pits[0].w, YardY, YardDeep);
            Deck(b, "JW yard (the heaps and the north way)", Pits[1].y, HallX1, Pits[0].w, YardZ1, YardY, YardDeep);
            Deck(b, "JW yard (the south-west corner)", HallX0, Pits[0].x, 0f, Pits[0].w, YardY, YardDeep);
            Deck(b, "JW yard (between the pits)", HallX0, Pits[1].y, Pits[0].w, Pits[1].z, YardY, YardDeep);
            Deck(b, "JW yard (line 2's far lip)", HallX0, Pits[1].y, Pits[1].w, YardZ1, YardY, YardDeep);
            // The pits (12-21): deep ground of dust drifts and spilt raw stone, and the dead zone over it (no ramps: a fall is
            // over before the ground).
            for (int p = 0; p < Pits.Length; p++)
            {
                PitGround(b, p);
                b.Trigger<KillVolume>("JW dust pit " + (p + 1) + " (dead zone)", V(Pits[p].x, -T.PitD - T.PitRise - 2f, Pits[p].z), V(Pits[p].y, -T.PitKill, Pits[p].w))
                 .SetRespawnDelay(T.Respawn);
            }
            // The entry's apron over the pit's south-east corner and the rail between it and the sieves (so nobody steps from
            // it onto the first sieve past the first gap).
            Deck(b, "JW entry apron", ApronX0, Pits[0].y, 0f, ApronZ1, YardY, YardDeep);
            Block(b, "JW apron rail", ApronX0, Pits[0].y, YardY, RailH, ApronZ1, ApronZ1 + .2f, Wood);
            // The raw-stone heaps (2.5 m, smooth) close the yard's middle and east; the big grindstone stands on the first.
            for (int h = 0; h < Heaps.Length; h++)
                Block(b, "JW raw-stone heap " + (h + 1), Heaps[h].x, Heaps[h].y, YardY, HeapH, Heaps[h].z, Heaps[h].w, Heap)
                    .AddComponent<ChessFight.Game.CameraSeeThrough>();   // a tray under glass to the eye: RoyalJewelWorkshopBinView
            YardKit.Cylinder(b.parent, "JW the yard's big grindstone", V((BigStone.x + BigStone.y) * .5f, BigStoneTop - (BigStone.w - BigStone.z) * .5f, (BigStone.z + BigStone.w) * .5f),
                             Vector3.right, BigStone.w - BigStone.z, BigStone.y - BigStone.x, Iron, YardKit.Solid.NoClimb);
            // The parapet along the yard's north edge, open only at the first jewel's plate.
            Block(b, "JW yard parapet", HallX0, Plate1.x - PlateR, YardY, ParapetH, YardZ1 - .25f, YardZ1, Wood);
            Block(b, "JW yard parapet (east of the plate)", Plate1.x + PlateR, Heaps[2].x, YardY, ParapetH, YardZ1 - .25f, YardZ1, Wood);
            var at = b.Group("JW yard (pictures)");
            for (int k = 0; k < 6; k++)
                Picture(at, "JW raw stone", V(10f + 3.7f * k, HeapH + .5f, 8f + (k % 3) * 6f), V(1.6f, 1.2f, 1.3f), Heap, Quaternion.Euler(0f, 23f * k, 8f));
        }

        // ------------------------------------------------------------------ the lofts

        static void Lofts(CourseBuilder b)
        {
            var at = b.Group("JW loft posts (pictures)");
            // The cutting loft (4.4 m).
            Deck(b, "JW cutting loft (strip)", StripX0, HallX1, SawZ0, SawZ1, SawY, DeckT, Wood);
            Deck(b, "JW cutting loft (wing)", SawWingX0, StripX0, SawWingZ0, SawZ1, SawY, DeckT, Wood);
            Posts(b, at, StripX0, HallX1, SawZ0, SawZ1, SawY);
            Posts(b, at, SawWingX0, StripX0, SawWingZ0, SawZ1, SawY);
            // The grinding loft (8.8 m): its floor only where there is no trough (Grindstones builds the troughs).
            Deck(b, "JW grinding loft (south apron)", StripX0, HallX1, GrindZ0, Row1Z0, GrindY, DeckT, Wood);
            Deck(b, "JW grinding loft (corner)", StripX0, HallX1, Row1Z1, GrindZ1, GrindY, DeckT, Wood);
            Deck(b, "JW grinding loft (wing's west end)", GrindWingX0, Row2X0, GrindWingZ0, GrindZ1, GrindY, DeckT, Wood);
            Posts(b, at, StripX0, HallX1, GrindZ0, GrindZ1, GrindY);
            Posts(b, at, GrindWingX0, StripX0, GrindWingZ0, GrindZ1, GrindY);
            // The polishing loft (13.2 m).
            Deck(b, "JW polishing loft (strip)", StripX0, HallX1, PolishZ0, PolishZ1, PolishY, DeckT, Wood);
            Deck(b, "JW polishing loft (wing)", PolishWingX0, StripX0, PolishWingZ0, PolishZ1, PolishY, DeckT, Wood);
            Posts(b, at, StripX0, HallX1, PolishZ0, PolishZ1, PolishY);
            Posts(b, at, PolishWingX0, StripX0, PolishWingZ0, PolishZ1, PolishY);
            // Workbenches against the east wall (pictures): a workshop, not an empty shelf.
            for (float z = SawZ0 + 3f; z < SawZ1 - 2f; z += 7f)
                if (z < T.CartZ[0] - 2.5f || z > T.CartZ[2] + 2.5f)
                    PictureSpan(at, "JW cutter's bench", V(HallX1 - .9f, SawY, z), V(HallX1, SawY + 1f, z + 2.4f), Wood);
            for (float z = PolishZ0 + 4f; z < PolishZ1 - 2f; z += 5f)
                PictureSpan(at, "JW polisher's bench", V(HallX1 - .9f, PolishY, z), V(HallX1, PolishY + 1f, z + 2.4f), Wood);
        }

        // ------------------------------------------------------------------ the north shelf (17.6 m) and the crown stand (20 m)

        static void ShelfAndStand(CourseBuilder b)
        {
            Deck(b, "JW north shelf", ShelfX0, HallX1, ShelfZ0, HallZ1, ShelfY, DeckT, Wood);
            Posts(b, b.Group("JW shelf posts (pictures)"), ShelfX0, HallX1, ShelfZ0, HallZ1, ShelfY);
            // The crown stand on its column (marble), the landing to the exit west of it.
            Deck(b, "JW crown stand", StandX0, StandX1, StandZ0, HallZ1, StandY, DeckT, Velvet);
            Deck(b, "JW crown stand (exit landing)", ExitX - ExitHalf, StandX0, ExitLandZ0, HallZ1, StandY, DeckT, Velvet);
            Block(b, "JW crown stand's column", ColX0, ColX1, VatFloor, StandY - DeckT, ColZ0, ColZ1, YardKit.Marble);
            Block(b, "JW crown's pedestal", Crown.x - 1.2f, Crown.x + 1.2f, StandY, StandY + 1.4f, Crown.z - 1.2f, Crown.z + 1.2f, YardKit.Marble);
            var at = b.Group("JW the crown (picture)");
            Picture(at, "JW crown cushion", V(Crown.x, StandY + 1.55f, Crown.z), V(1.6f, .3f, 1.6f), Velvet);
            Picture(at, "JW crown band", V(Crown.x, StandY + 1.95f, Crown.z), V(1.3f, .5f, 1.3f), Brass);
            for (int k = 0; k < 5; k++)
            {
                float a = k * 72f * Mathf.Deg2Rad;
                YardKit.Cone(at, "JW crown point", V(Crown.x + Mathf.Sin(a) * .5f, StandY + 2.2f, Crown.z + Mathf.Cos(a) * .5f), .32f, .7f, Brass);
            }
            YardKit.Ball(at, "JW crown jewel", V(Crown.x, StandY + 2.85f, Crown.z), .4f, Gem, YardKit.Solid.None);
        }

        // ------------------------------------------------------------------ the ceiling and its skylight (pictures)

        static void Roof(CourseBuilder b)
        {
            var at = b.Group(RoofName);
            PictureSpan(at, "JW ceiling (south)", V(HallX0, Ceiling, 0f), V(HallX1, Ceiling + 1f, SkyZ0), YardKit.Roof);
            PictureSpan(at, "JW ceiling (north)", V(HallX0, Ceiling, SkyZ1), V(HallX1, Ceiling + 1f, HallZ1), YardKit.Roof);
            PictureSpan(at, "JW ceiling (west of the skylight)", V(HallX0, Ceiling, SkyZ0), V(SkyX0, Ceiling + 1f, SkyZ1), YardKit.Roof);
            PictureSpan(at, "JW ceiling (east of the skylight)", V(SkyX1, Ceiling, SkyZ0), V(HallX1, Ceiling + 1f, SkyZ1), YardKit.Roof);
            for (float x = SkyX0; x <= SkyX1 + .01f; x += (SkyX1 - SkyX0) / 4f)
                PictureSpan(at, "JW skylight bar", V(x - .15f, Ceiling, SkyZ0), V(x + .15f, Ceiling + .4f, SkyZ1), Iron);
            for (float z = SkyZ0; z <= SkyZ1 + .01f; z += (SkyZ1 - SkyZ0) / 8f)
                PictureSpan(at, "JW skylight bar", V(SkyX0, Ceiling, z - .15f), V(SkyX1, Ceiling + .4f, z + .15f), Iron);
        }
    }
}
