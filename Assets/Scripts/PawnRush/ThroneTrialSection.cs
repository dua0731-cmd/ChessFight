using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1215 (dy, 12-26 to 12-28: the first three to arrive should still be able to lose the throne in the fight on the last
    // stair, so that whoever comes later can win it; the structure first, the looks later; several to run and choose from):
    // four grayboxes of the audience hall's last stair, to be compared by playing. Hall E (ThroneHallSection) stays the
    // game's ending; these are drafts a room's manager may pick (PawnRushSectionSet.RoomList). They differ in what being
    // thrown off the throne costs, and who pays:
    //   FourWay   the throne on a stair mountain, steep steps on all four sides: thrown off any way, one tumbles to its
    //             foot and climbs again. The way up is open all round; nobody leaves the hall.
    //   OpenStair the stair and the throne's island stand free over a chasm, nothing at their edges: straight back is a
    //             tumble to the landing, sideways is a fall, and the fall starts again at the hall's door.
    //   Tilting   the dais itself tips forward every Cycle seconds (TiltingDais) and tumbles whoever holds it down the
    //             stair: those who are there first pay, those still on their way do not.
    //   CrownHill (12-28 05:14, after dy said what the stair is for: whoever is behind should still get there, and those who
    //             are there should tumble and climb again and again) a round stair hill in a round pit. Its top is hardly
    //             wider than the finish circle and open all round, so whoever is pushed goes down to the pit's floor; a
    //             bridge brings newcomers from the door straight to the hill's waist, ahead of those who tumbled; and the
    //             crown (DescendingCrown) has to come down on the top before anybody can win, which it does in 30 s from the
    //             moment a team's majority is in the hall.
    // Section frame: entry (0, 0, 0) in the middle of the door, +z toward the throne. Stairs are 33 degrees, hall E's: the
    // steps are pictures, pawns walk one slope through the middle of the treads (HallParts.FlightNorth's way).
    // Plan: Docs/PawnRush/PAWN_RUSH_THRONE_STAIR_TRIALS_v0.1.md.
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class ThroneTrialSection : MonoBehaviour
    {
        public enum Plan { FourWay = 1, OpenStair = 2, Tilting = 3, CrownHill = 4 }

        public const string ContentName = "Content";
        const float DoorHalf = 6f, DoorHeight = 7f, WallHeight = 16f;
        const float Tread = .47f;
        const float CircleRadius = 2.5f;

        // FourWay
        const float FFoot = 24f, FTopHalf = 4.2f, FRise = .306f, FHalfWidth = 17f, FLength = 53f;
        const int FRisers = 17;
        // OpenStair
        const float OEdge = 20f, ORise = .3f, OStairHalf = 2.5f, OLandingHalf = 3.5f, OLandingDeep = 5f, OTopHalf = 4.5f, OTopDeep = 9f, OHalfWidth = 14f, OLength = 50f, ODeath = -12f;
        const int ORisers = 10;
        // Tilting
        const float TFoot = 24f, TRise = .306f, THalf = 6f, TDeep = 9f, THalfWidth = 13f, TLength = 46f;
        const int TRisers = 17;
        // CrownHill: the hall's floor is at 0, the top HTop over it, the pit's floor HTop under it.
        const float HEdge = 7f, HTop = 3f, HRise = .3f, HTread = .46f, HTopRadius = 2.9f, HCircle = 2.3f, HRing = 3.7f, HBridgeHalf = 2f, HMargin = 2.4f, HThrone = 7f, HInside = 3.5f;
        const int HRisers = 20, HSides = 32;

        [SerializeField] CourseKit kit;
        [SerializeField] Plan plan = Plan.FourWay;

        public Plan Which => plan;

        void Awake()
        {
            if (transform.Find(ContentName) == null) Build();
        }

        void Build()
        {
            var root = new GameObject(ContentName);
            root.SetActive(false);
            root.transform.SetParent(transform, false);
            var b = new CourseBuilder(kit, root.transform);
            if (plan == Plan.FourWay) FourWay(b, root.transform);
            else if (plan == Plan.OpenStair) OpenStair(b, root.transform);
            else if (plan == Plan.CrownHill) CrownHill(b, root.transform);
            else Tilting(b, root.transform);
            root.SetActive(true);
        }

        void Describe(float halfWidth, float length, float foot, float top)
        {
            var section = GetComponent<PawnRushSection>();
            if (section == null) return;
            float x = halfWidth + 1f;
            section.Describe(section.Id, section.DisplayName, PawnRushSection.SlotKind.Final, Vector3.zero, new Vector3(0f, 0f, length), 0f, new[]
            {
                new SectionBeat("1 알현실 앞", new Vector3(-x, -2f, -1f), new Vector3(x, WallHeight, foot)),
                new SectionBeat("2 마지막 계단", new Vector3(-x, ODeath, foot), new Vector3(x, WallHeight, top)),
                new SectionBeat("3 왕좌", new Vector3(-x, ODeath, top), new Vector3(x, WallHeight, length + 1f)),
            });
        }

        void Dress(CourseBuilder b, float halfWidth, float carpetTo, Vector3 circle)
        {
            b.Box("Carpet", Vector3.left * 1.5f, new Vector3(1.5f, .015f, carpetTo), YardKit.CarriageRed, false, false);
            HallParts.Banner(b, Teams.White, halfWidth, circle.z - 3f, circle.z + 3f, 4f, 13f);
            HallParts.Banner(b, Teams.Black, halfWidth, circle.z - 3f, circle.z + 3f, 4f, 13f);
            HallParts.Crown(b, circle + Vector3.up * 4.6f, 1.2f);
            HallParts.Shaft(b, "Light on the throne", circle, 12f, 50f, 45f);
            for (float z = 6f; z < circle.z; z += 12f) HallParts.Lamp(b, "Hall lamp " + z, new Vector3(0f, 12f, z), 24f, 8f);
        }

        // ------------------------------------------------------------------ 1: the stair mountain

        void FourWay(CourseBuilder b, Transform root)
        {
            float top = FRisers * FRise, baseHalf = FTopHalf + (FRisers - 1) * Tread, middle = FFoot + baseHalf;
            b.In("Hall", () =>
            {
                b.Floor("Floor", -FHalfWidth, FHalfWidth, 0f, FLength, 0f);
                HallParts.Walls(b, FHalfWidth, FLength, WallHeight, DoorHalf, DoorHeight);
            });
            b.In("Stair", () =>
            {
                for (int k = 1; k <= FRisers; k++)
                {
                    float half = baseHalf - (k - 1) * Tread;
                    b.Box("Step " + k, new Vector3(-half, HallParts.Deep, middle - half), new Vector3(half, k * FRise, middle + half),
                          k % 2 == 0 ? kit.wallNoClimb : kit.boardLight, false, false);
                }
                // One convex body through the middle of the treads, flush with the top: four slopes without a seam at the corners.
                Frustum(b.parent, "Stair mountain (walking slopes)", middle, baseHalf + Tread * .5f, FTopHalf - Tread * .5f, top);
            });
            var circle = new Vector3(0f, top, middle - .9f);
            b.In("Throne", () =>
            {
                HallParts.Platform(b, circle, CircleRadius);
                HallParts.Throne(b, new Vector3(0f, top, middle + 2.2f), 1f);
            });
            Dress(b, FHalfWidth, FFoot, circle);
            HallParts.Ends(b, root, FHalfWidth, FLength, 10f, new[] { Vector3.zero, new Vector3(0f, 0f, FFoot - Tread), new Vector3(0f, top, middle - FTopHalf), circle, circle + Vector3.forward });
            Describe(FHalfWidth, FLength, FFoot, middle - FTopHalf);
        }

        static void Frustum(Transform parent, string name, float z, float low, float high, float top)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(-low, 0f, -low), new Vector3(-low, 0f, low), new Vector3(low, 0f, low), new Vector3(low, 0f, -low),
                new Vector3(-high, top, -high), new Vector3(-high, top, high), new Vector3(high, top, high), new Vector3(high, top, -high),
            };
            mesh.triangles = new[] { 4, 5, 6, 4, 6, 7, 0, 4, 7, 0, 7, 3, 3, 7, 6, 3, 6, 2, 2, 6, 5, 2, 5, 1, 1, 5, 4, 1, 4, 0, 0, 3, 2, 0, 2, 1 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            var body = go.AddComponent<MeshCollider>();
            body.sharedMesh = mesh;
            body.convex = true;
            go.AddComponent<NoClimbSurface>();
            go.AddComponent<CourseFloor>().sloped = true;
        }

        // ------------------------------------------------------------------ 2: the free-standing stair

        void OpenStair(CourseBuilder b, Transform root)
        {
            float run = (ORisers - 1) * Tread, half = ORisers * ORise, top = 2f * half;
            float landing = OEdge + run, second = landing + OLandingDeep, island = second + run, end = island + OTopDeep;
            b.In("Hall", () =>
            {
                b.Floor("Floor", -OHalfWidth, OHalfWidth, 0f, OEdge, 0f);
                HallParts.Walls(b, OHalfWidth, OLength, WallHeight, DoorHalf, DoorHeight);
                // The chasm: its sides go on down, its bottom is only seen.
                b.Wall("Chasm S", -OHalfWidth, OHalfWidth, ODeath - 8f, -1f, OEdge - 1f, OEdge, false);
                b.Wall("Chasm N", -OHalfWidth, OHalfWidth, ODeath - 8f, -1f, OLength, OLength + .6f, false);
                b.Wall("Chasm W", -OHalfWidth - .6f, -OHalfWidth, ODeath - 8f, -1f, OEdge - 1f, OLength + .6f, false);
                b.Wall("Chasm E", OHalfWidth, OHalfWidth + .6f, ODeath - 8f, -1f, OEdge - 1f, OLength + .6f, false);
                b.Box("Chasm bottom", new Vector3(-OHalfWidth, ODeath - 8.2f, OEdge), new Vector3(OHalfWidth, ODeath - 8f, OLength), kit.trimBlack, false, false);
            });
            b.In("Stair", () =>
            {
                Flight(b, "Lower flight", OEdge, 0f);
                b.Wall("Landing", -OLandingHalf, OLandingHalf, half - 1f, half, landing, second, true, true);
                Flight(b, "Upper flight", second, half);
                b.Wall("Island", -OTopHalf, OTopHalf, top - 1f, top, island, end, true, true);
                b.Box("Landing pier", new Vector3(-1.2f, ODeath - 8f, landing + 1.3f), new Vector3(1.2f, half - 1f, second - 1.3f), kit.wallNoClimb, true);
                b.Box("Island pier", new Vector3(-2f, ODeath - 8f, island + 2.5f), new Vector3(2f, top - 1f, end - 2.5f), kit.wallNoClimb, true);
            });
            var circle = new Vector3(0f, top, island + 3.9f);
            b.In("Throne", () =>
            {
                HallParts.Platform(b, circle, CircleRadius);
                HallParts.Throne(b, new Vector3(0f, top, end - 2.2f), 1f);
            });
            Dress(b, OHalfWidth, OEdge, circle);
            HallParts.Ends(b, root, OHalfWidth, OLength, 10f, new[]
                { Vector3.zero, new Vector3(0f, 0f, OEdge - Tread), new Vector3(0f, half, landing), new Vector3(0f, half, second), new Vector3(0f, top, island), circle, circle + Vector3.forward });
            // Back at the door (the hall's one checkpoint), not at the course before.
            b.Trigger<KillVolume>("Chasm (back to the door)", new Vector3(-OHalfWidth, ODeath - 6f, OEdge), new Vector3(OHalfWidth, ODeath, OLength)).SetRespawnDelay(1f);
            Describe(OHalfWidth, OLength, OEdge, island);
        }

        // Steps with nothing under them but their own slab, OStairHalf to each side.
        void Flight(CourseBuilder b, string name, float foot, float y)
        {
            for (int k = 1; k < ORisers; k++)
                HallParts.Picture(b, name + " step " + k, new Vector3(-OStairHalf, y + (k - 2) * ORise - .3f, foot + (k - 1) * Tread),
                                  new Vector3(OStairHalf, y + k * ORise, foot + k * Tread));
            HallParts.Walk(b.Slope(name + " (steep walking slope)", -OStairHalf, OStairHalf, foot - Tread * .5f, foot + (ORisers - .5f) * Tread,
                                   y, y + ORisers * ORise, HallParts.Under, 0f, kit.floorChecker, true));
        }

        // ------------------------------------------------------------------ 3: the tipping dais

        void Tilting(CourseBuilder b, Transform root)
        {
            float top = TRisers * TRise, hinge = TFoot + (TRisers - .5f) * Tread, back = hinge + TDeep;
            b.In("Hall", () =>
            {
                b.Floor("Floor", -THalfWidth, THalfWidth, 0f, TLength, 0f);
                HallParts.Walls(b, THalfWidth, TLength, WallHeight, DoorHalf, DoorHeight);
            });
            b.In("Stair", () =>
            {
                for (int k = 1; k < TRisers; k++)
                    HallParts.Picture(b, "Step " + k, new Vector3(-THalf, HallParts.Deep, TFoot + (k - 1) * Tread), new Vector3(THalf, k * TRise, TFoot + k * Tread));
                HallParts.Walk(b.Slope("Stair (steep walking slope)", -THalf, THalf, TFoot - Tread * .5f, hinge, 0f, top, HallParts.Under, 0f, kit.floorChecker, true));
                foreach (float s in new[] { -1f, 1f })
                    HallParts.Panel(b, "Balustrade " + (s < 0f ? "W" : "E"), new Vector3(s * (THalf + .25f), top * .5f + .3f, (TFoot + hinge) * .5f),
                                    Quaternion.Euler(-Mathf.Atan2(top, hinge - TFoot) * Mathf.Rad2Deg, 0f, 0f), new Vector3(.5f, 1.8f, 9.8f), kit.wallNoClimb, true);
                b.Wall("Dais base", -THalf, THalf, HallParts.Deep, top - .6f, hinge, back, false);
            });
            var circle = new Vector3(0f, top, hinge + 3.9f);
            // The dais hangs on its front edge: its origin is the hinge, everything on it is its child.
            var dais = new GameObject("Tipping dais");
            dais.SetActive(false);
            dais.transform.SetParent(root, false);
            dais.transform.localPosition = new Vector3(0f, top, hinge);
            var d = new CourseBuilder(kit, dais.transform);
            var tilt = dais.AddComponent<TiltingDais>();
            d.Wall("Dais top", -THalf, THalf, -.5f, 0f, 0f, TDeep, false, true);
            YardKit.Cylinder(dais.transform, "Finish circle", new Vector3(0f, .02f, circle.z - hinge), Vector3.up, CircleRadius * 2f, .03f, YardKit.Gold, YardKit.Solid.None);
            HallParts.Throne(d, new Vector3(0f, 0f, TDeep - 2.2f), 1f);
            var calm = d.Box("Edge (level)", new Vector3(-THalf, 0f, .02f), new Vector3(THalf, .03f, .5f), kit.rankGold, false, false);
            var warn = d.Box("Edge (about to tip)", new Vector3(-THalf, 0f, .02f), new Vector3(THalf, .04f, 1.2f), YardKit.CarriageRed, false, false);
            var warnBack = d.Box("Back (about to tip)", new Vector3(-THalf, 0f, TDeep - .8f), new Vector3(THalf, .04f, TDeep), YardKit.CarriageRed, false, false);
            tilt.Configure(new Vector3(THalf, 2.5f, TDeep), new[] { calm.GetComponent<Renderer>() }, new[] { warn.GetComponent<Renderer>(), warnBack.GetComponent<Renderer>() });
            dais.SetActive(true);
            // What judges the finish stays level.
            b.Trigger<FinishZone>("Finish (goal)", circle + new Vector3(-CircleRadius, 0f, -CircleRadius), circle + new Vector3(CircleRadius, 3.4f, CircleRadius)).Configure(true);
            Dress(b, THalfWidth, TFoot, circle);
            HallParts.Ends(b, root, THalfWidth, TLength, 10f, new[] { Vector3.zero, new Vector3(0f, 0f, TFoot - Tread), new Vector3(0f, top, hinge), circle, circle + Vector3.forward });
            Describe(THalfWidth, TLength, TFoot, hinge);
        }

        // ------------------------------------------------------------------ 4: the hill the crown comes down on

        void CrownHill(CourseBuilder b, Transform root)
        {
            float step = HTopRadius + (HRisers - 1) * HTread;                                      // the lowest step's radius
            float low = step + HTread * .5f, high = HTopRadius - HTread * .5f, pit = low + HRing;   // the walked cone, the pit
            float middle = HEdge + pit, halfWidth = pit + HMargin, length = middle + pit + HThrone;
            float waist = (low + high) * .5f, bridgeEnd = middle - Mathf.Sqrt(waist * waist - HBridgeHalf * HBridgeHalf) + .2f;
            var at = new Vector3(0f, 0f, middle);
            b.In("Hall", () =>
            {
                b.Floor("Pit floor", -pit - 1f, pit + 1f, middle - pit - 1f, middle + pit + 1f, -HTop);
                RoundPit(b, at, pit, -halfWidth, halfWidth, 0f, length, -HTop - .5f);
                HallParts.Walls(b, halfWidth, length, WallHeight, DoorHalf, DoorHeight);
            });
            b.In("Hill", () =>
            {
                for (int k = 0; k < HRisers; k++)
                    b.Cylinder("Step " + (k + 1), at + Vector3.up * (k * HRise - HTop - .05f), 2f * (HTopRadius + (HRisers - 1 - k) * HTread), HRise + .05f,
                               k % 2 == 0 ? kit.boardLight : kit.wallNoClimb, false);
                Prism(b.parent, "Hill (walking slope)", at, Ring(low), -HTop, Ring(high), HTop, true);
            });
            b.In("Bridge", () =>
            {
                b.Wall("Deck", -HBridgeHalf, HBridgeHalf, -.35f, 0f, HEdge - .5f, bridgeEnd, false, true);
                // Solid over the slope, so nobody climbs into the wedge under the deck; open over the pit's own floor.
                b.Wall("Pier", -HBridgeHalf, HBridgeHalf, -HTop - .5f, -.3f, middle - low - .3f, bridgeEnd, false);
            });
            var circle = at + Vector3.up * HTop;
            b.In("Throne", () =>
            {
                HallParts.Platform(b, circle, HCircle);
                b.Wall("Throne dais", -5f, 5f, 0f, 1f, middle + pit + 1f, length, false, true);
                HallParts.Throne(b, new Vector3(0f, 1f, middle + pit + 2.4f), 2.3f);
            });
            b.In("Crown", () =>
            {
                var shut = YardKit.Cylinder(b.parent, "Finish circle, not open yet", circle + Vector3.up * .03f, Vector3.up, HCircle * 2f, .03f, kit.wallNoClimb, YardKit.Solid.None);
                var crown = new GameObject("Crown");
                crown.transform.SetParent(b.parent, false);
                crown.transform.localPosition = circle;
                var gold = new CourseBuilder(kit, crown.transform);
                for (int i = 0; i < 16; i++)
                {
                    float a = i * 22.5f;
                    var turn = Quaternion.Euler(0f, a, 0f);
                    HallParts.Panel(gold, "Band " + i, turn * new Vector3(0f, .35f, HCircle + .12f), turn, new Vector3(1f, .7f, .16f), kit.rankGold, false);
                    if (i % 2 == 0) HallParts.Panel(gold, "Point " + i, turn * new Vector3(0f, 1.05f, HCircle + .12f), turn * Quaternion.Euler(0f, 0f, 45f), new Vector3(.62f, .62f, .16f), kit.rankGold, false);
                }
                crown.AddComponent<DescendingCrown>().Configure(new Vector3(-halfWidth - 1f, -HTop - 2f, HInside), new Vector3(halfWidth + 1f, WallHeight + 4f, length + 1f), new[] { shut.GetComponent<Renderer>() });
            });
            b.Box("Carpet", Vector3.left * 1.5f, new Vector3(1.5f, .015f, bridgeEnd - .3f), YardKit.CarriageRed, false, false);
            HallParts.Banner(b, Teams.White, halfWidth, middle - 3f, middle + 3f, 4f, 13f);
            HallParts.Banner(b, Teams.Black, halfWidth, middle - 3f, middle + 3f, 4f, 13f);
            HallParts.Shaft(b, "Light on the hill", circle, 12f, 60f, 45f);
            for (float z = 6f; z < length; z += 12f) HallParts.Lamp(b, "Hall lamp " + z, new Vector3(0f, 12f, z), 26f, 8f);
            HallParts.Ends(b, root, halfWidth, length, HEdge, new[] { Vector3.zero, new Vector3(0f, 0f, HEdge), new Vector3(0f, 0f, bridgeEnd - .2f), circle + Vector3.back * high, circle, circle + Vector3.forward });
            Describe(halfWidth, length, HEdge, middle - waist);
        }

        // A ring of HSides corners round the origin, clockwise seen from above, its sides' middles `radius` away.
        static Vector2[] Ring(float radius)
        {
            var ring = new Vector2[HSides];
            float corner = radius / Mathf.Cos(Mathf.PI / HSides);
            for (int i = 0; i < HSides; i++)
            {
                float a = (i + .5f) * 2f * Mathf.PI / HSides;
                ring[i] = new Vector2(Mathf.Sin(a) * corner, Mathf.Cos(a) * corner);
            }
            return ring;
        }

        // A convex body between two rings (the same number of corners, clockwise from above): seen only with a material.
        static GameObject Prism(Transform parent, string name, Vector3 at, Vector2[] low, float y0, Vector2[] high, float y1, bool sloped, Material material = null)
        {
            int n = low.Length;
            var points = new System.Collections.Generic.List<Vector3>();
            void Face(Vector3 p, Vector3 q, Vector3 r) { points.Add(p); points.Add(q); points.Add(r); }
            Vector3 L(int i) => new Vector3(low[i % n].x, y0, low[i % n].y);
            Vector3 H(int i) => new Vector3(high[i % n].x, y1, high[i % n].y);
            for (int i = 0; i < n; i++)
            {
                if (i > 0 && i < n - 1) { Face(H(0), H(i), H(i + 1)); Face(L(0), L(i + 1), L(i)); }
                Face(L(i + 1), H(i + 1), H(i));
                Face(L(i + 1), H(i), L(i));
            }
            var order = new int[points.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            var mesh = new Mesh { name = name, vertices = points.ToArray(), triangles = order };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var body = go.AddComponent<MeshCollider>();
            body.sharedMesh = mesh;
            body.convex = true;
            go.AddComponent<NoClimbSurface>();
            go.AddComponent<CourseFloor>().sloped = sloped;
            if (material != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            return go;
        }

        // The hall's floor round a round pit: solid wedges from the pit's edge out to the walls, down to `bottom`.
        void RoundPit(CourseBuilder b, Vector3 at, float radius, float x0, float x1, float z0, float z1, float bottom)
        {
            var angles = new System.Collections.Generic.List<float>();
            for (int i = 0; i < HSides; i++) angles.Add((i + .5f) * 2f * Mathf.PI / HSides);
            foreach (float x in new[] { x0, x1 }) foreach (float z in new[] { z0, z1 }) angles.Add(Mathf.Repeat(Mathf.Atan2(x - at.x, z - at.z), 2f * Mathf.PI));
            angles.Sort();
            Vector2 In(float a)
            {
                // On the pit's edge, a ring as Ring() makes it: its sides' middles are at whole steps, its corners between them.
                float half = Mathf.PI / HSides, fromMiddle = Mathf.Abs(Mathf.Repeat(a + half, 2f * half) - half);
                return new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (radius / Mathf.Cos(fromMiddle));
            }
            Vector2 Out(float a)
            {
                float s = Mathf.Sin(a), c = Mathf.Cos(a);
                float tx = Mathf.Abs(s) < 1e-5f ? float.MaxValue : ((s > 0f ? x1 : x0) - at.x) / s, tz = Mathf.Abs(c) < 1e-5f ? float.MaxValue : ((c > 0f ? z1 : z0) - at.z) / c;
                return new Vector2(s, c) * Mathf.Min(tx, tz);
            }
            for (int i = 0; i < angles.Count; i++)
            {
                float a = angles[i], c = angles[(i + 1) % angles.Count];
                if (Mathf.Repeat(c - a, 2f * Mathf.PI) < 1e-3f) continue;
                var ring = new[] { In(a), Out(a), Out(c), In(c) };   // clockwise from above
                Prism(b.parent, "Floor " + i, at, ring, bottom, ring, 0f, false, kit.floorChecker);
            }
        }
    }
}
