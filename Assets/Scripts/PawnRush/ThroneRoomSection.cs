using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using Paint = ChessFight.PawnRush.ThroneRoomPaint;

namespace ChessFight.PawnRush
{
    // R1215 (dy, 12-30 18:05: "이런 단순한 모델링으로 바로 아른실 맵 6개 제작해가지고 게임에 넣어달라고 해줘. 방장 설정에서 조절할 수
    // 있게"; 18:08: "엔딩 구간의 분위기는 어느 정도 나야 되고 게임 플레이는 정상적으로 가능해야 돼. 그리고 너가 구상한 것 중에서
    // 1안이랑 2안도 한번 만들어 보지"): eight throne rooms to be played and compared, picked by the room's manager in the
    // room's settings (PawnRushSectionSet.RoomList). Hall E (ThroneHallSection) stays the ending of a room that picks nothing.
    //   1 Straight        one way 5 m wide over the drop, a stair on all four sides, 3 m high
    //   2 TwoWays         two ways 3 m wide and a crossing halfway, the same stair
    //   3 SteppingStones  four slabs, staggered, and three stones before the stair
    //   4 RingWalk        a walk round the hall, the stair in a moat, a bridge on each side of it
    //   5 HighStair       the stair 5.2 m high
    //   6 RestFloor       2's ways, a stair with a level floor halfway whose outer edge has a lip (open in the middle of each side)
    //   7 FourWay         the throne on a stair mountain on the hall's own floor: nobody falls out, everybody tumbles to its foot
    //   8 OpenStair       two flights and an island free over the drop: straight back to the landing, sideways down
    // 1 ~ 6 are Claude Duet's drafts (its sizes; the throne on a balcony at the end wall), 7 and 8 this work's own first two of
    // 12-26 (ThroneTrialSection, a graybox then). In all of them whoever falls comes back after a second: at the door, or
    // before the stair once it has been there (1 ~ 6). The rules of the finish are the game's own (CrownFinish), nothing more.
    //
    // Section frame: entry (0, 0, 0) in the middle of the door, +z toward the throne. They stand in hall E's walls, under its
    // vault and great window and its sunset (ThroneHallSection.Art, ThroneHallLighting); 5, 6 and 7 are 30 m wide: the same
    // walls drawn wider and longer. Floors, stairs and columns are plain shapes (ThroneRoomPaint) over plain bodies. Stairs are
    // pictures: pawns walk one slope through the middle of the treads (33 degrees, 5: 33, HallParts.FlightNorth's way).
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class ThroneRoomSection : MonoBehaviour
    {
        public enum Room { Straight = 1, TwoWays = 2, SteppingStones = 3, RingWalk = 4, HighStair = 5, RestFloor = 6, FourWay = 7, OpenStair = 8 }

        public const string ContentName = "Content";
        public const string IdPrefix = "Final_ThroneRoom";
        const float Drop = -8f, Caught = -5.5f, DoorHalf = 6f, DoorHeight = 7.2f, Back = 1f;
        const float CircleRadius = 2.3f, TopHalf = 2.9f, CarpetWide = 2.4f;
        const float WideAcross = 15f / ThroneHallSection.HalfWidth, WideAlong = 55f / (ThroneHallSection.ArtZ + ThroneHallSection.Length);
        // OpenStair (8): where the first flight starts, half the flight, the landing and the island, how long the last two are.
        const float OpenEdge = 20f, OpenFlight = 2.5f, OpenLanding = 3.5f, OpenLandingLong = 5f, OpenIsland = 4.5f, OpenIslandLong = 9f;
        // Hall E's own walls; its columns, statues, floor and stair stay out.
        static readonly string[] Walls = { "TH_Walls", "TH_EndWall", "TH_Vault" }, Seat = { "TH_Throne" };

        [SerializeField] CourseKit kit;
        [SerializeField] Room room = Room.Straight;

        public Room Which => room;

        CourseBuilder b;
        Paint paint;
        ThroneHallLighting.Place place;
        Vector3[] white, black;     // the way for each team
        float foot, step;           // where the last stair starts and where it is climbed

        bool Wide => room == Room.HighStair || room == Room.RestFloor || room == Room.FourWay;
        float Half => Wide ? 15f : ThroneHallSection.HalfWidth;
        float Across => Wide ? WideAcross : 1f;
        float Along => Wide ? WideAlong : 1f;
        float Far => (ThroneHallSection.ArtZ + ThroneHallSection.Length) * Along;

        void Awake()
        {
            if (transform.Find(ContentName) == null) Build();
        }

        void Build()
        {
            var root = new GameObject(ContentName);
            root.SetActive(false);
            root.transform.SetParent(transform, false);
            b = new CourseBuilder(kit, root.transform);
            paint = new Paint(Far);
            place = new ThroneHallLighting.Place { Across = Across, Along = Along, Low = Drop - 2f };
            b.In("Floors and stair", () =>
            {
                if (room == Room.FourWay) Mountain();
                else if (room == Room.OpenStair) Islands();
                else Crossing();
            });
            bool baked = false;
            b.In("Hall", () => baked = Hall());
            paint.Lay(root.transform, baked);
            if (baked) ThroneHallLighting.AddTo(root, place);
            else for (float z = 6f; z < Far; z += 12f) HallParts.Lamp(b, "Hall lamp " + z, new Vector3(0f, 12f, z), 26f, 9f);
            Describe(root.transform);
            root.SetActive(true);
            b = null;
            paint = null;
        }

        void Describe(Transform root)
        {
            float exit = Far + 1.5f * Along, x = Half + 1f, high = ThroneHallSection.Height;
            HallParts.Ends(b, root, Half, exit, 5f, white);
            var labels = new string[white.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = "1";
            root.GetComponentInChildren<ProgressPath>(true).Configure(white, black ?? (Vector3[])white.Clone(), labels);
            var section = GetComponent<PawnRushSection>();
            if (section == null) return;
            section.Describe(section.Id, section.DisplayName, PawnRushSection.SlotKind.Final, Vector3.zero, new Vector3(0f, 0f, exit), 0f, new[]
            {
                new SectionBeat("1 왕좌로 가는 길", new Vector3(-x, Drop, -1f), new Vector3(x, high, foot)),
                new SectionBeat("2 마지막 계단", new Vector3(-x, Drop, foot), new Vector3(x, high, step)),
                new SectionBeat("3 왕좌 앞", new Vector3(-x, Drop, step), new Vector3(x, high, exit + 1f)),
            });
        }

        // ------------------------------------------------------------------ parts

        // A body nobody sees (ThroneRoomPaint draws it). floor: its top is walked on; climb: hands find a hold on its sides.
        GameObject Solid(string name, float x0, float x1, float y0, float y1, float z0, float z1, bool floor, bool climb)
        {
            var go = new GameObject(name);
            go.transform.SetParent(b.parent, false);
            go.transform.localPosition = new Vector3(x0 + x1, y0 + y1, z0 + z1) * .5f;
            go.transform.localScale = new Vector3(x1 - x0, y1 - y0, z1 - z0);
            go.AddComponent<BoxCollider>();
            if (!climb) go.AddComponent<NoClimbSurface>();
            if (floor) go.AddComponent<CourseFloor>();
            return go;
        }

        // A floor over the drop; open: the edges one can go over (a hand still finds a hold on them).
        void Deck(string name, float x0, float x1, float z0, float z1, int open)
        {
            Solid(name, x0, x1, -1f, 0f, z0, z1, true, true);
            paint.Deck(x0, x1, z0, z1, 0f, open);
        }

        void Pier(float x, float z, float half, float deep, float top)
        {
            Solid("Pier", x - half, x + half, Drop, top, z - deep, z + deep, false, false);
            paint.Box(Paint.Kind.Stone, new Vector3(x - half, Drop, z - deep), new Vector3(x + half, top, z + deep), Paint.Block, Paint.Round, 1f, 1.6f);
        }

        // The drop from z0 to the end wall: its dark sides and floor, and what brings a fallen pawn back after a second.
        void Chasm(float z0)
        {
            float h = Half, far = Far;
            Solid("Drop floor", -h, h, Drop - 1f, Drop, z0, far, true, false);
            paint.Flat(Paint.Kind.Stone, -h, h, z0, far, Drop, Paint.Abyss, 4f);
            void Face(Vector3 a, Vector3 c) =>  // from the left foot to the right one, seen from inside
                paint.Quad(Paint.Kind.Stone, a, a + Vector3.up * -Drop, c + Vector3.up * -Drop, c, Paint.Abyss, 1.3f);
            Face(new Vector3(-h, Drop, z0), new Vector3(-h, Drop, far));
            Face(new Vector3(-h, Drop, far), new Vector3(h, Drop, far));
            Face(new Vector3(h, Drop, far), new Vector3(h, Drop, z0));
            Face(new Vector3(h, Drop, z0), new Vector3(-h, Drop, z0));
            b.Trigger<KillVolume>("Drop (back to the last checkpoint)", new Vector3(-h, Drop - .5f, z0), new Vector3(h, Caught, far)).SetRespawnDelay(Back);
        }

        // The floor inside the door, down to the bottom of the drop.
        void Entrance(float z1)
        {
            Solid("Entrance", -Half - 1f, Half + 1f, Drop - 1f, -1f, 0f, z1, false, false);
            Solid("Entrance floor", -Half - 1f, Half + 1f, -1f, 0f, 0f, z1, true, true);
            paint.Deck(-Half, Half, 0f, z1, 0f, Paint.N, 0f);
            Mark(2.6f, 1.4f);
        }

        // Where a fallen pawn comes back: a blue ring between two small flags.
        void Mark(float z, float radius)
        {
            paint.Disc(Paint.Kind.Blue, new Vector3(0f, .03f, z), radius - .2f, radius, Paint.Sky);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (radius + 1.2f);
                paint.Box(Paint.Kind.Gold, new Vector3(x - .04f, 0f, z - .04f), new Vector3(x + .04f, 2.1f, z + .04f), Paint.Brass, Paint.Round | Paint.Up);
                paint.Sheet(Paint.Kind.Blue, new Vector3(x + s * .04f, 1.45f, z), new Vector3(x + s * .04f, 2.05f, z), new Vector3(x + s * .9f, 1.95f, z), new Vector3(x + s * .9f, 1.55f, z), Paint.Sky);
            }
        }

        // The checkpoint before the stair, over the whole floor it stands on.
        void Before(float z, float half, float z0, float z1, float ring)
        {
            CourseBuilder.CoverFloor(b.Checkpoint(1, new Vector3(0f, 0f, z), 0f, 11f), -half, half, z0, z1);
            Mark(z, ring);
        }

        // A slope on all four sides from `low` (y0) to `high` (y1) round `middle`: one convex body, no seam at the corners.
        void Slopes(string name, float middle, float low, float high, float y0, float y1)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(-low, 0f, -low), new Vector3(-low, 0f, low), new Vector3(low, 0f, low), new Vector3(low, 0f, -low),
                new Vector3(-high, y1 - y0, -high), new Vector3(-high, y1 - y0, high), new Vector3(high, y1 - y0, high), new Vector3(high, y1 - y0, -high),
            };
            mesh.triangles = new[] { 4, 5, 6, 4, 6, 7, 0, 4, 7, 0, 7, 3, 3, 7, 6, 3, 6, 2, 2, 6, 5, 2, 5, 1, 1, 5, 4, 1, 4, 0, 0, 3, 2, 0, 2, 1 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(b.parent, false);
            go.transform.localPosition = new Vector3(0f, y0, middle);
            var body = go.AddComponent<MeshCollider>();
            body.sharedMesh = mesh;
            body.convex = true;
            go.AddComponent<NoClimbSurface>();
            go.AddComponent<CourseFloor>().sloped = true;
        }

        // The top of a stair: chequers, the gold circle (the finish).
        void Summit(float middle, float half, float y, float circle)
        {
            paint.Deck(-half, half, middle - half, middle + half, y, Paint.Round, 0f);
            HallParts.Platform(b, new Vector3(0f, y, circle), CircleRadius);
        }

        // Hall E's throne, `scale` times its size, its foot's middle at `at`.
        void Throne(Vector3 at, float scale)
        {
            var group = new GameObject("Throne").transform;
            group.SetParent(b.parent, false);
            group.localScale = Vector3.one * scale;
            group.localPosition = at - new Vector3(0f, ThroneHallSection.Top, ThroneHallSection.ArtZ + ThroneHallSection.ThroneZ) * scale;
            if (!ThroneHallSection.Art(group, Seat, false, false, out _)) HallParts.Throne(b, at + Vector3.back * (1.2f * scale), 2f * scale);
            var body = new GameObject("Throne (solid)");
            body.transform.SetParent(b.parent, false);
            body.transform.localPosition = at + Vector3.up * (2f * scale);
            body.transform.localScale = new Vector3(4.6f, 4f, 3.2f) * scale;
            body.AddComponent<BoxCollider>();
            place.Throne = at;
        }

        // ------------------------------------------------------------------ the hall round them

        // Hall E's walls, end wall with the great window and vault, and plain columns with banners; false without its baked light.
        bool Hall()
        {
            float h = Half, wall = Half + 1.2f, far = Far, end = far + 1.5f * Along, high = ThroneHallSection.Height;
            var art = new GameObject("Hall walls").transform;
            art.SetParent(b.parent, false);
            art.localScale = new Vector3(Across, 1f, Along);
            if (!ThroneHallSection.Art(art, Walls, true, false, out bool baked)) HallParts.Walls(b, h, far, high, DoorHalf, DoorHeight);

            float inner = ThroneHallSection.ArtZ * Along;
            Solid("Wall W", -wall, -h, Drop - 1f, high + 1f, 0f, end, false, false);
            Solid("Wall E", h, wall, Drop - 1f, high + 1f, 0f, end, false, false);
            Solid("End wall", -wall, wall, Drop - 1f, high + 1f, far, end, false, false);
            Solid("Door wall W", -wall, -DoorHalf, 0f, high + 1f, 0f, inner, false, false);
            Solid("Door wall E", DoorHalf, wall, 0f, high + 1f, 0f, inner, false, false);
            if (!ChessFight.Network.PawnRushPlus.On) Solid("Door lintel", -DoorHalf, DoorHalf, DoorHeight, high + 1f, 0f, inner, false, false);
            Solid("Lid", -wall, wall, high, high + 1f, 0f, end, false, false);
            // The door's arch closed down to the corridor's width and height.
            float arch = ThroneHallSection.DoorHalf * Across + .25f, z0 = .35f, z1 = inner - .55f;
            // R1259 (폰 러쉬 추가판): a giant pawn breaks through the arch's cloth and through the columns.
            breaks = ChessFight.Network.PawnRushPlus.On;
            light = baked;
            var over = breaks ? new Paint(Far) : paint;
            over.Box(Paint.Kind.Cloth, new Vector3(-arch, DoorHeight, z0), new Vector3(arch, 14.4f, z1), Paint.Red, Paint.N | Paint.S | Paint.Down);
            over.Box(Paint.Kind.Gold, new Vector3(-arch, DoorHeight - .04f, z1), new Vector3(arch, DoorHeight + .36f, z1 + .06f), Paint.Brass, Paint.N | Paint.Down | Paint.Up);
            if (breaks) ArchBreaks(over, arch, z0, z1, inner, high);
            if (Across > 1f)
                foreach (float s in new[] { -1f, 1f })
                    paint.Box(Paint.Kind.Stone, new Vector3(Mathf.Min(s * DoorHalf, s * arch), 0f, .02f), new Vector3(Mathf.Max(s * DoorHalf, s * arch), DoorHeight, z1), Paint.Block, Paint.N | Paint.S | Paint.W | Paint.E, .6f);

            // The end wall's own last columns stand in its art: their bodies, and piers under them where there is a drop.
            float cx = 7.6f * Across, cz = (ThroneHallSection.ArtZ + 42.7f) * Along, px = 1.2f * Across, pz = 1.2f * Along;
            foreach (float s in new[] { -1f, 1f })
            {
                Solid("End column foot", s * cx - px, s * cx + px, 0f, 2.45f, cz - pz, cz + pz, false, false);
                Solid("End column", s * cx - .8f * Across, s * cx + .8f * Across, 2.45f, high, cz - .8f, cz + .8f, false, false);
                if (room != Room.FourWay) Pier(s * cx, cz + .1f, px + .1f, pz + .2f, 0f);
            }
            for (int i = 0; i < Columns; i++)
                foreach (float s in new[] { -1f, 1f }) Column(s, (8.2f + 7.2f * i) * Along);
            return baked;
        }

        int Columns => room == Room.RingWalk || room == Room.FourWay ? 2 : room == Room.OpenStair ? 5 : 3;

        // A round column on a square foot against the side wall, a banner on the side the nave sees.
        void Column(float side, float z)
        {
            // Far enough from the wall that its brackets (hall E's balcony on them) end inside the shaft.
            const float thick = .92f;
            float x = side * (Half - (Wide ? 2.05f : 1.5f)), low = room == Room.FourWay ? 0f : Drop, inward = x - side * (thick + .18f);
            Solid("Column foot", x - 1.2f, x + 1.2f, low, 2.4f, z - 1.2f, z + 1.2f, false, false);
            var shaft = Solid("Column", x - .85f, x + .85f, 2.4f, ThroneHallSection.Height, z - .85f, z + .85f, false, false);
            var paintShaft = breaks ? new Paint(Far) : paint;
            paint.Box(Paint.Kind.Stone, new Vector3(x - 1.2f, low, z - 1.2f), new Vector3(x + 1.2f, 2.1f, z + 1.2f), Paint.Block, Paint.Round, 1f, 1.6f);
            paint.Box(Paint.Kind.Stone, new Vector3(x - 1.3f, 2.1f, z - 1.3f), new Vector3(x + 1.3f, 2.4f, z + 1.3f), Paint.Cream);
            var at = new Vector3(x, 2.4f, z);
            paintShaft.Cylinder(Paint.Kind.Stone, at, thick + .2f, .4f, Paint.Cream, true, .7f);
            paintShaft.Cylinder(Paint.Kind.Gold, at + Vector3.up * .4f, thick + .1f, .14f, Paint.Brass, true);
            paintShaft.Cylinder(Paint.Kind.Stone, at + Vector3.up * .54f, thick, 19.6f, Paint.Block, false, .8f);
            paintShaft.Cylinder(Paint.Kind.Gold, at + Vector3.up * 20.1f, thick + .1f, .18f, Paint.Brass, true);
            paintShaft.Box(Paint.Kind.Stone, new Vector3(x - 1.1f, 22.6f, z - 1.1f), new Vector3(x + 1.1f, 23.4f, z + 1.1f), Paint.Cream);
            // Hung a hand's breadth before the shaft, facing the nave; brass at its head and foot.
            float y0 = 9f, y1 = 16.5f, w = .75f;
            Vector3 P(float y, float dz) => new Vector3(inward, y, z + dz * -side);
            paintShaft.Sheet(Paint.Kind.Cloth, P(y0, -w), P(y1, -w), P(y1, w), P(y0, w), Paint.Red);
            foreach (float y in new[] { y0, y1 })
                paintShaft.Box(Paint.Kind.Gold, new Vector3(inward - .06f, y - .09f, z - w - .1f), new Vector3(inward + .06f, y + .09f, z + w + .1f), Paint.Brass);
            if (breaks) ColumnBreaks(paintShaft, shaft.GetComponent<Collider>(), at, thick, inward, side);
        }

        // ------------------------------------------------------------------ what a giant pawn breaks (R1259, 폰 러쉬 추가판)

        bool breaks, light;

        HallBreakable Breaks(string name, Paint whole, Collider body, Vector3 foot, float thick, float low, float high)
        {
            var go = new GameObject(name);
            go.transform.SetParent(b.parent, false);
            whole.Lay(go.transform, light);
            var part = go.AddComponent<HallBreakable>();
            part.Body = body;
            part.FootLocal = foot;
            part.Thickness = thick;
            part.LowLocal = low;
            part.HighLocal = high;
            return part;
        }

        // A loose piece: drawn where it stood (so it keeps the light it had there), turning about its middle.
        static KeyValuePair<Transform, float> Loose(Transform root, Vector3 middle, float size, bool light, Paint drawn)
        {
            var pivot = new GameObject("Piece").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = middle;
            var art = new GameObject("Art").transform;
            art.SetParent(pivot, false);
            art.localPosition = -middle;
            drawn.Lay(art, light);
            return new KeyValuePair<Transform, float>(pivot, size);
        }

        // The shaft in drums, the banner and its rods with the ones it hangs on; the square foot stays.
        void ColumnBreaks(Paint whole, Collider body, Vector3 at, float thick, float inward, float side)
        {
            float far = Far;
            bool baked = light;
            var part = Breaks("Breakable column", whole, body, at, thick, at.y, at.y + 20.5f);
            part.FallsUp = .035f;
            part.Shatter = root =>
            {
                var made = new List<KeyValuePair<Transform, float>>();
                const int drums = 8;
                float y = at.y + .54f, h = 19.6f / drums;
                for (int i = 0; i < drums; i++, y += h)
                {
                    var p = new Paint(far);
                    var foot = new Vector3(at.x, y, at.z);
                    p.Cylinder(Paint.Kind.Stone, foot, thick, h * .985f, Paint.Block, true, .85f);
                    Under(p, foot, thick);
                    made.Add(Loose(root, foot + Vector3.up * (h * .5f), thick, baked, p));
                }
                for (int i = 0; i < 14; i++)
                {
                    // Splinters of stone.
                    float a = i * 2.4f, r = thick * .9f, s = .16f + .2f * Mathf.Repeat(i * .37f, 1f), up = at.y + .8f + Mathf.Repeat(i * .61f, 1f) * 8f;
                    var c = new Vector3(at.x + Mathf.Sin(a) * r, up, at.z + Mathf.Cos(a) * r);
                    var p = new Paint(far);
                    p.Box(Paint.Kind.Stone, c - new Vector3(s, s * .7f, s * .8f), c + new Vector3(s, s * .7f, s * .8f), Paint.Cream);
                    made.Add(Loose(root, c, s, baked, p));
                }
                return made;
            };
        }

        static void Under(Paint p, Vector3 foot, float radius)
        {
            const int sides = 14;
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides, c = (i + 1) * 2f * Mathf.PI / sides;
                Vector3 u = foot + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius, v = foot + new Vector3(Mathf.Sin(c), 0f, Mathf.Cos(c)) * radius;
                p.Quad(Paint.Kind.Stone, v, u, foot, foot, Paint.Block);
            }
        }

        // The cloth and the gilded edge that close the arch over the door.
        void ArchBreaks(Paint whole, float arch, float z0, float z1, float inner, float high)
        {
            var body = Solid("Door arch (breaks)", -DoorHalf, DoorHalf, DoorHeight, 14.4f, 0f, inner, false, false);
            Solid("Door lintel", -DoorHalf, DoorHalf, 14.4f, high + 1f, 0f, inner, false, false);
            float far = Far;
            bool baked = light;
            var part = Breaks("Breakable arch", whole, body.GetComponent<Collider>(), new Vector3(0f, DoorHeight, (z0 + z1) * .5f), 2f, DoorHeight, 14.4f);
            part.Shatter = root =>
            {
                var made = new List<KeyValuePair<Transform, float>>();
                const int across = 6, up = 4;
                float w = 2f * arch / across, h = (14.4f - DoorHeight) / up, m = (z0 + z1) * .5f, d = (z1 - z0) * .5f;
                for (int i = 0; i < across; i++)
                    for (int j = 0; j < up; j++)
                    {
                        var c = new Vector3(-arch + (i + .5f) * w, DoorHeight + (j + .5f) * h, m);
                        var half = new Vector3(w * .48f, h * .48f, d);
                        var p = new Paint(far);
                        p.Box(j == 0 ? Paint.Kind.Gold : (i + j) % 3 == 0 ? Paint.Kind.Stone : Paint.Kind.Cloth, c - half, c + half, j == 0 ? Paint.Brass : (i + j) % 3 == 0 ? Paint.Block : Paint.Red);
                        made.Add(Loose(root, c, Mathf.Min(half.x, half.y), baked, p));
                    }
                return made;
            };
        }

        // The throne's balcony on the end wall, `y` up: too high to be reached from the stair's top.
        void Balcony(float y)
        {
            float far = Far, z0 = far - 4f;
            Solid("Balcony", -3.7f, 3.7f, y - .7f, y, z0, far, true, false);
            paint.Box(Paint.Kind.Stone, new Vector3(-3.7f, y - .5f, z0), new Vector3(3.7f, y, far), Paint.Cream);
            paint.Box(Paint.Kind.Gold, new Vector3(-3.76f, y - .3f, z0 - .06f), new Vector3(3.76f, y - .14f, far), Paint.Brass, Paint.Round | Paint.Up | Paint.Down);
            paint.Box(Paint.Kind.Stone, new Vector3(-3f, y - 1.2f, z0 + 1.1f), new Vector3(3f, y - .5f, far), Paint.Block);
            paint.Box(Paint.Kind.Stone, new Vector3(-2.2f, y - 2f, z0 + 2.3f), new Vector3(2.2f, y - 1.2f, far), Paint.Block);
            paint.Carpet(-1.1f, 1.1f, z0, far, y);
            paint.Sheet(Paint.Kind.Cloth, new Vector3(-1.1f, y - 1.9f, z0 - .08f), new Vector3(-1.1f, y + .02f, z0 - .08f), new Vector3(1.1f, y + .02f, z0 - .08f), new Vector3(1.1f, y - 1.9f, z0 - .08f), Paint.Red);
            Throne(new Vector3(0f, y, far - 2f), 1f);
            place.Backlit = true;
        }

        // ------------------------------------------------------------------ 1 ~ 6: over the drop to a stair on all four sides

        void Crossing()
        {
            int steps = room == Room.RingWalk ? 8 : room == Room.HighStair ? 17 : room == Room.RestFloor ? 14 : 10;
            float rise = room == Room.HighStair ? 5.2f / 17f : .3f, run = room == Room.HighStair ? .47f : .46f;
            float rest = room == Room.RestFloor ? 2.2f : 0f, edge = room == Room.RingWalk ? 0f : 1f;
            float reach = TopHalf + steps * run + rest, top = steps * rise;
            float middle = Wide ? Far - 2.5f - reach - 1f : 37.5f, front = middle - reach, landing = front - 7f;
            foot = front;
            step = middle - TopHalf - run;
            var at = new Vector3(0f, 0f, middle);
            Chasm(5f);
            Entrance(5f);

            switch (room)
            {
                case Room.Straight:
                case Room.HighStair:
                    Deck("Way", -2.5f, 2.5f, 5f, landing, Paint.W | Paint.E);
                    Piers(0f, 1.3f, 5f, landing);
                    paint.Carpet(-CarpetWide * .5f, CarpetWide * .5f, 0f, front, 0f);
                    white = new[] { Vector3.zero, new Vector3(0f, 0f, landing) };
                    break;
                case Room.TwoWays:
                case Room.RestFloor:
                    float cross = (5f + landing) * .5f;
                    Deck("Way W", -6f, -3f, 5f, landing, Paint.W | Paint.E);
                    Deck("Way E", 3f, 6f, 5f, landing, Paint.W | Paint.E);
                    Deck("Crossing", -3f, 3f, cross - 1.5f, cross + 1.5f, Paint.S | Paint.N);
                    foreach (float s in new[] { -4.5f, 4.5f })
                    {
                        Piers(s, .9f, 5f, landing);
                        paint.Carpet(s - .7f, s + .7f, 3.6f, landing + 1.6f, 0f);
                    }
                    // from the door to both ways, and from both to the stair
                    paint.Carpet(-CarpetWide * .5f, CarpetWide * .5f, 0f, 3.6f, 0f);
                    paint.Carpet(-5.2f, 5.2f, 3.6f, 4.8f, 0f);
                    paint.Carpet(-5.2f, 5.2f, landing + .4f, landing + 1.6f, 0f);
                    paint.Carpet(-CarpetWide * .5f, CarpetWide * .5f, landing + 1.6f, front, 0f);
                    white = new[] { Vector3.zero, new Vector3(-4.5f, 0f, 5f), new Vector3(-4.5f, 0f, landing), new Vector3(0f, 0f, landing + 3f) };
                    black = new[] { Vector3.zero, new Vector3(4.5f, 0f, 5f), new Vector3(4.5f, 0f, landing), new Vector3(0f, 0f, landing + 3f) };
                    break;
                case Room.SteppingStones:
                    float z = 6.2f;
                    white = new Vector3[6];
                    float[] shift = { -1.3f, 1.5f, -1.5f, 1.3f };
                    for (int i = 0; i < 4; i++, z += 4.2f)
                    {
                        Deck("Slab " + (i + 1), shift[i] - 2.1f, shift[i] + 2.1f, z, z + 3f, Paint.Round);
                        Pier(shift[i], z + 1.5f, 1f, .8f, -1f);
                        paint.Carpet(shift[i] - .7f, shift[i] + .7f, z + .3f, z + 2.7f, 0f);
                        white[i + 1] = new Vector3(shift[i], 0f, z + 1.5f);
                    }
                    landing = z;
                    white[5] = new Vector3(0f, 0f, landing + 1.5f);
                    paint.Carpet(-CarpetWide * .5f, CarpetWide * .5f, 0f, 4.7f, 0f);
                    paint.Carpet(-CarpetWide * .5f, CarpetWide * .5f, landing + .3f, 25.7f, 0f);
                    foreach (float x in new[] { -3.6f, 0f, 3.6f })
                    {
                        Deck("Stone", x - 1f, x + 1f, 26.95f, 28.05f, Paint.Round);
                        Pier(x, 27.5f, .55f, .35f, -1f);
                    }
                    break;
                case Room.RingWalk:
                    const float g = 8.8f;
                    float ring = middle - Half;
                    Deck("Way", -2.5f, 2.5f, 5f, ring, Paint.W | Paint.E);
                    Piers(0f, 1.3f, 5f, ring);
                    Deck("Walk S", -Half, Half, ring, middle - g, Paint.S | Paint.N);
                    Deck("Walk N", -Half, Half, middle + g, Far, Paint.S);
                    Deck("Walk W", -Half, -g, middle - g, middle + g, Paint.E);
                    Deck("Walk E", g, Half, middle - g, middle + g, Paint.W);
                    Deck("Bridge S", -1.2f, 1.2f, middle - g, front, Paint.W | Paint.E);
                    Deck("Bridge N", -1.2f, 1.2f, middle + reach, middle + g, Paint.W | Paint.E);
                    Deck("Bridge W", -g, -reach, middle - 1.2f, middle + 1.2f, Paint.S | Paint.N);
                    Deck("Bridge E", reach, g, middle - 1.2f, middle + 1.2f, Paint.S | Paint.N);
                    paint.Carpet(-.8f, .8f, 0f, front, 0f);
                    white = new[] { Vector3.zero, new Vector3(0f, 0f, ring) };
                    break;
            }

            // The floor before the stair, its checkpoint and the block the stair stands on.
            if (room == Room.RingWalk) Before(middle - Half + 1.1f, Half, middle - Half, middle - 8.8f, .95f);
            else
            {
                float before = room == Room.SteppingStones ? 26f : front - edge;
                Deck("Floor before the stair", -6f, 6f, landing, before, Paint.W | Paint.E | Paint.S | (room == Room.SteppingStones ? Paint.N : 0));
                Pier(-3.6f, (landing + before) * .5f, 1f, 1f, -1f);
                Pier(3.6f, (landing + before) * .5f, 1f, 1f, -1f);
                Before(room == Room.SteppingStones ? 24.2f : front - 4.8f, 6f, landing, before, 1.4f);
            }
            float block = reach + edge;
            Solid("Stair block", -block, block, Drop, 0f, middle - block, middle + block, true, false);
            paint.Faces(Paint.Kind.Stone, at, block, Drop, 0f, Paint.Block, 1f, 1.6f);
            if (edge > 0f) paint.Band(Paint.Kind.Light, at, block, reach, 0f, Paint.Cream, .7f);

            var half = new float[steps];
            for (int i = 0; i < steps; i++) half[i] = TopHalf + run * (steps - i) + (i < steps / 2 ? rest : 0f);
            paint.Steps(at, half, rise, 0f, room == Room.RingWalk ? 1.6f : CarpetWide);
            float tread = run * .5f, high = half[steps - 1] - tread;
            if (rest <= 0f) Slopes("Stair (walking slopes)", middle, reach + tread, high, 0f, top);
            else
            {
                int turn = steps / 2;
                Slopes("Stair, lower half (walking slopes)", middle, reach + tread, half[turn - 1] - tread, 0f, turn * rise);
                Slopes("Stair, upper half (walking slopes)", middle, half[turn] + tread, high, turn * rise, top);
                Lip(middle, half[turn - 1] - .46f, turn * rise);
            }
            Summit(middle, half[steps - 1], top, middle);
            paint.Carpet((room == Room.RingWalk ? -.8f : -CarpetWide * .5f), (room == Room.RingWalk ? .8f : CarpetWide * .5f), middle - half[steps - 1] - .016f, middle - CircleRadius + .2f, top);
            Balcony(top + 2.2f);

            var rests = new[] { new Vector3(0f, 0f, front - run), new Vector3(0f, top, middle - high), new Vector3(0f, top, middle), new Vector3(0f, top, middle + 1f) };
            white = Joined(white, rests);
            if (black != null) black = Joined(black, rests);
        }

        static Vector3[] Joined(Vector3[] way, Vector3[] rest)
        {
            var all = new Vector3[way.Length + rest.Length];
            way.CopyTo(all, 0);
            rest.CopyTo(all, way.Length);
            return all;
        }

        // Piers under a way, some seven metres apart.
        void Piers(float x, float half, float z0, float z1)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / 7f));
            for (int i = 0; i < n; i++) Pier(x, Mathf.Lerp(z0, z1, (i + .5f) / n), half, .7f, -1f);
        }

        // Half a metre of stone round the level floor's outer edge: it keeps who tumbles from the upper half, but for the
        // middle 3.2 m of each side.
        void Lip(float middle, float from, float y)
        {
            const float gap = 1.6f, thick = .35f, tall = .5f;
            float to = from + thick;
            void Piece(float x0, float x1, float z0, float z1)
            {
                Solid("Lip", x0, x1, y - .3f, y + tall, z0, z1, false, false);
                paint.Box(Paint.Kind.Stone, new Vector3(x0, y, z0), new Vector3(x1, y + tall - .08f, z1), Paint.Cream, Paint.Round, .7f);
                paint.Box(Paint.Kind.Gold, new Vector3(x0 - .03f, y + tall - .08f, z0 - .03f), new Vector3(x1 + .03f, y + tall, z1 + .03f), Paint.Brass, Paint.Round | Paint.Up);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                float a = s < 0f ? -to : from, c = s < 0f ? -from : to;
                Piece(-to, -gap, middle + a, middle + c);
                Piece(gap, to, middle + a, middle + c);
                Piece(a, c, middle - from, middle - gap);
                Piece(a, c, middle + gap, middle + from);
            }
        }

        // ------------------------------------------------------------------ 7: the stair mountain

        void Mountain()
        {
            const int steps = 17;
            const float rise = .306f, run = .47f, start = 24f, high = 4.2f;
            float reach = high + (steps - 1) * run, middle = start + reach, top = steps * rise;
            foot = start;
            step = middle - high;
            var at = new Vector3(0f, 0f, middle);
            Solid("Floor", -Half - 1f, Half + 1f, -1f, 0f, 0f, Far + 1f, true, false);
            paint.Deck(-Half, Half, 0f, Far, 0f, 0, 0f, 1.25f);
            paint.Carpet(-CarpetWide * .5f, CarpetWide * .5f, 0f, start, 0f);
            var half = new float[steps];
            for (int i = 0; i < steps; i++) half[i] = reach - i * run;
            paint.Steps(at, half, rise, 0f, CarpetWide);
            Slopes("Stair mountain (walking slopes)", middle, reach + run * .5f, high - run * .5f, 0f, top);
            Summit(middle, high, top, middle - .9f);
            Throne(new Vector3(0f, top, middle + 2.9f), .62f);
            white = new[] { Vector3.zero, new Vector3(0f, 0f, start - run), new Vector3(0f, top, middle - high), new Vector3(0f, top, middle - .9f), new Vector3(0f, top, middle) };
        }

        // ------------------------------------------------------------------ 8: the stair in the air

        void Islands()
        {
            const int steps = 10;
            const float rise = .3f, run = .47f;
            float length = (steps - 1) * run, half = steps * rise, top = 2f * half;
            float landing = OpenEdge + length, second = landing + OpenLandingLong, island = second + length, end = island + OpenIslandLong;
            foot = OpenEdge;
            step = island;
            Chasm(OpenEdge);
            Entrance(OpenEdge);
            paint.Carpet(-CarpetWide * .5f, CarpetWide * .5f, 0f, OpenEdge, 0f);
            Flight("Lower flight", OpenEdge, 0f, steps, rise, run);
            Island("Landing", OpenLanding, landing, second, half);
            Pier(0f, (landing + second) * .5f, 1.3f, 1.3f, half - 1f);
            paint.Carpet(-CarpetWide * .5f, CarpetWide * .5f, landing, second, half);
            Flight("Upper flight", second, half, steps, rise, run);
            Island("Island", OpenIsland, island, end, top);
            Pier(0f, (island + end) * .5f, 2f, 2f, top - 1f);
            float circle = island + 3.9f;
            HallParts.Platform(b, new Vector3(0f, top, circle), CircleRadius);
            paint.Carpet(-CarpetWide * .5f, CarpetWide * .5f, island, circle - CircleRadius + .2f, top);
            Throne(new Vector3(0f, top, end - 1.3f), .62f);
            white = new[] { Vector3.zero, new Vector3(0f, 0f, OpenEdge - run), new Vector3(0f, half, landing), new Vector3(0f, half, second), new Vector3(0f, top, island), new Vector3(0f, top, circle), new Vector3(0f, top, circle + 1f) };
        }

        void Island(string name, float half, float z0, float z1, float y)
        {
            Solid(name, -half, half, y - 1f, y, z0, z1, true, true);
            paint.Deck(-half, half, z0, z1, y, Paint.Round);
        }

        // Steps with nothing under them but their own slab.
        void Flight(string name, float z, float y, int steps, float rise, float run)
        {
            for (int k = 1; k < steps; k++)
            {
                float a = z + (k - 1) * run, c = z + k * run, up = y + k * rise;
                paint.Box(Paint.Kind.Stone, new Vector3(-OpenFlight, up - 2f * rise - .2f, a), new Vector3(OpenFlight, up, c), Paint.Step, Paint.All, .55f, 1.2f);
                paint.Flat(Paint.Kind.Gold, -CarpetWide * .5f - .1f, CarpetWide * .5f + .1f, a - .008f, c, up + .008f, Paint.Brass);
                paint.Flat(Paint.Kind.Cloth, -CarpetWide * .5f, CarpetWide * .5f, a - .016f, c, up + .016f, Paint.Red);
                paint.Quad(Paint.Kind.Cloth, new Vector3(-CarpetWide * .5f, up - rise, a - .016f), new Vector3(-CarpetWide * .5f, up + .016f, a - .016f), new Vector3(CarpetWide * .5f, up + .016f, a - .016f), new Vector3(CarpetWide * .5f, up - rise, a - .016f), Paint.Red);
            }
            HallParts.Walk(b.Slope(name + " (walking slope)", -OpenFlight, OpenFlight, z - run * .5f, z + (steps - .5f) * run, y, y + steps * rise, HallParts.Under, 0f, kit.floorChecker, true));
        }
    }
}
