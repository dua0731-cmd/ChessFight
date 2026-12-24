using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The Royal Chapel (왕실 예배당), late obstacle draft 3-6 (R1131), built from code. v3 (12-23): the structure the user chose
    // of three proposed round their own two courses ("가안으로", Docs/PawnRush/PAWN_RUSH_ROYAL_CHAPEL_PROPOSAL.md 3;
    // PAWN_RUSH_ROYAL_CHAPEL_DESIGN_v1.0.md); v4 (12-23): the organ in two acts and the censers ("그렇게 지어보고"), and the whole
    // chapel dressed, no longer grey; v5 (12-24): the votive candles' pinball table, the organ's keyboards and the censers' cradle
    // ("권장안으로 지어"); v6 (12-24): waves of hot wax down the stair after the font, and shells to stand behind ("촛농 물결로") -
    // one way through three rooms, the nave crossed twice, as an X:
    //   ① the baptistery: the entry balcony (CP0), the font's two rings of candle dishes and the angel's jet (ChapelDish,
    //   ChapelFont), the east landing (CP1), the stair the great candle's wax runs down, from shell to shell (ChapelWave), the north
    //   balcony (CP2) -> ② the confessional screen: three revolving drums (ChapelDrum) -> the porch (CP3) -> ③ the slope of votive
    //   candles down across the nave to the north-west (ChapelVotives, ChapelWaxFlow) -> the nave's floor (CP4) -> ④ the organ on
    //   the west wall: up its three keyboards on the keys that sound (ChapelKey, ChapelKeyboards) to the ledge and its walk (CP5),
    //   then south from trumpet to trumpet while they play (ChapelTrumpets) -> the west gallery (CP6) -> ⑤ the bridge of light back
    //   over the nave to the north-east, its panes solid only where the rose window's light falls (ChapelRose), an island half way
    //   (CP7) -> the east gallery (CP8) -> ⑥ seven great censers in a row over the crossing's depth, Newton's cradle (ChapelCenser,
    //   ChapelCradle) -> the altar's foot (CP9) -> ⑦ the altar steps, the crown arch, the gate.
    //   Whoever falls into the font's water, or anywhere more than FallRespawn, goes back to his checkpoint.
    // Section frame: x across (east +), y up, +z north, metres; entry (0, 0, 0) in the middle of the threshold, exit
    // (RC.ExitX, ExitY, ExitZ), exit yaw 0. Every extent and timing a device, a validator or a bot also reads is
    // RoyalChapelRules' (Core) and is never retyped here; what only the builder knows - the pictures' shapes - is written
    // where it is used. What stands across the plan (the chute, the organ, the light, the censers) is built in a root of
    // its own turned as the Rules' frame is.
    //
    //   Late_3-6_RoyalChapel (RoyalChapelSection, PawnRushSection)
    //     Content (ChapelRound: the round's seed)   built inactive and switched on at the end (Build)
    //       RC ...                 every solid and picture; every solid is NoClimb: nothing in the chapel is climbed
    //       RC font                ChapelFont; under it RC dish 0 .. 14 (ChapelDish, kinematic bodies)
    //       RC baptistery stair    its wedges, never drawn: the steps are the mason's (RC dress stair); RC stair rail, unseen, its balustrade too
    //       RC scallop 0 .. 4      the shells on the stair, each a small thing of its own with its solid and its picture
    //       RC great candle        over the stair's head; its flame and its brim (Cue great flame, Cue great brim) are ChapelWave's to move
    //       RC wax wave            ChapelWave: the wave on the steps and the wax falling to them, meshes it draws
    //       RC drum 0 .. 2         ChapelDrum: its rotor (a kinematic body: floor, grid wall, shell) and its static housing
    //       RC chute frame         the chute's side walls and the mass under it
    //       RC votives             ChapelVotives: the pierced slope, RC votive 0 .. 14, the open sockets
    //       RC organ frame         ChapelKeyboards: the organ's first act; under it RC organ key 0 .. 23 (ChapelKey, kinematic bodies), RC organ strip 0, 1
    //       RC trumpets            ChapelTrumpets: the trembling horns; what is stood on is RC trumpet 0 .. 5, still
    //       RC light bridge        ChapelRose: the lattice, its panes, the light's patches and rays
    //       RC rose window         the window's pictures and its wheel of shutters
    //       RC censer frame        ChapelCradle: the way over the crossing; under it RC censer 0 .. 6 (ChapelCenser, kinematic bodies)
    //       RC dress ...           what the chapel looks like: meshes the mason built, no colliders
    //       Cue ...                every gameplay cue (ChapelCue lamps, red and green that glow by themselves; the light, the water)
    //       Label ...              the signs
    //       CP0 .. CP9, RC kill volume ..., ProgressPath, RC meant gap ..., Start
    //
    // The partials: this file (Build, the names, the vocabulary), Font (①), Stair (the stair after it, its candle, its shells),
    // Loft (②, the porch), Nave (③, the nave), Organ (④), Light (⑤ and the galleries), Crossing (⑥), Altar (⑦), Course
    // (checkpoints, kill volumes, the progress path, the beats, the signs) and Dress (the look: which material each part wears, and
    // the architecture zone by zone).
    //
    // The solids are built in the vault's grey as before; Dress then gives every one its material by its name (one table) and
    // hangs the architecture round them (ChapelMason: pictures, no colliders; the stair's own pictures are drawn with it). Every
    // material reads no light (ChapelLook).
    // Cues are separate "Cue ..." objects. Every Configure runs while Content is inactive, so each device wakes with its
    // final pose.
    public static partial class RoyalChapelBuilder
    {
        public static void Build(RoyalChapelSection chapel)
        {
            var root = chapel.transform;
            var old = root.Find(RoyalChapelSection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(RoyalChapelSection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var round = content.AddComponent<ChapelRound>();
            var b = new CourseBuilder(RoyalVaultLook.Kit, content.transform);

            Shell(b);
            Baptistery(b, round);
            Loft(b);
            Nave(b, round);
            Organ(b, round);
            WestGallery(b);
            LightBridge(b, round);
            EastGallery(b);
            Crossing(b, round);
            Altar(b);
            Course(b, round);
            Dress(b, round);

            // 12-22, the user: the hall's own shadows left parts of the map too dark to see ("예배당 맵 프리팹만"). Nothing
            // the chapel builds casts a shadow or takes one: its materials read no light at all (12-23), so what the
            // pawns lose with the light is drawn for them, a round shadow straight under each (ChapelPawnShade).
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
            content.AddComponent<ChapelPawnShade>();
            if (Application.isPlaying) content.AddComponent<RoyalChapelSound>();   // v5: the organ, the glasses, the cradle's clack

            chapel.GetComponent<PawnRushSection>().Describe(RoyalChapelSection.Id, RoyalChapelSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, RoyalChapelSection.Entry, RoyalChapelSection.Exit, 0f, Beats());
            content.SetActive(true);   // the devices wake here with their final world pose
        }

        // ------------------------------------------------------------------ the names validators and bots look parts up by

        public static class Names
        {
            public const string Balcony = "RC entry balcony", Pool = "RC pool floor", Rim = "RC font rim", Landing = "RC east landing", Stair = "RC baptistery stair", StairRail = "RC stair rail", Candle = "RC great candle", Wave = "RC wax wave",
                                NorthBalcony = "RC north balcony", Font = "RC font", Water = "RC kill volume (font)", Basin = "RC angel basin", Loft = "RC loft", Porch = "RC porch",
                                NaveFloor = "RC nave floor", ChuteFrame = "RC chute frame", Chute = "RC wax chute", Votives = "RC votives", OrganFrame = "RC organ frame",
                                OrganLedge = "RC organ ledge", OrganStrip = "RC organ strip", Trumpets = "RC trumpets", WestGallery = "RC west gallery", Light = "RC light bridge", Rose = "RC rose window", EastGallery = "RC east gallery",
                                Bridge = "RC censer frame", AltarFoot = "RC altar foot", Steps = "RC altar steps", Platform = "RC exit platform";
            public static string Dish(int k) => "RC dish " + k;
            public static string Scallop(int k) => "RC scallop " + k;
            public static string Votive(int i) => "RC votive " + i;
            public static string Key(int i) => "RC organ key " + i;
            public static string Trumpet(int k) => "RC trumpet " + k;
            public static string Pane(int k) => "RC light pane " + k;
            public static string Drum(int k) => "RC drum " + k;
            public static string Censer(int i) => "RC censer " + i;
        }

        // ------------------------------------------------------------------ the shell

        // The rooms behind the baptistery (its own walls: Font): the nave, the crossing and the altar's room - their outer walls,
        // the wall with the arch between the nave and the crossing, their floors (the crossing's far below the censers), a
        // shadowless roof over everything. Where the map test drops the pawn: "Start".
        static void Shell(CourseBuilder b)
        {
            float wall = F(RC.WallThick), top = F(RC.ShellTop), deep = F(RC.DeepY), nave = F(RC.NaveY), under = deep - SlabDeep;
            float nx0 = F(RC.NaveX0), nx1 = F(RC.NaveX1), nz0 = F(RC.NaveZ0), nz1 = F(RC.NaveZ1), loft = F(RC.LoftHalf);
            float bx0 = F(RC.BelfryX0), bx1 = F(RC.BelfryX1), bz1 = F(RC.BelfryZ1), ax0 = F(RC.AltarX - RC.AltarRoomHalf), ax1 = F(RC.AltarX + RC.AltarRoomHalf), az1 = F(RC.ExitZ);
            // The nave (the porch's own wall closes its south-east corner: Loft).
            Slab(b, Names.NaveFloor, nx0, loft, nz0 - wall, nz1, nave).GetComponent<MeshRenderer>().sharedMaterial = Deep;
            Block(b, "RC nave wall S", nx0 - wall, -loft, nave - SlabDeep, top, nz0 - wall, nz0);
            Block(b, "RC nave wall W", nx0 - wall, nx0, nave - SlabDeep, top, nz0, nz1);
            Block(b, "RC nave wall E", nx1, nx1 + wall, nave - SlabDeep, top, PorchWallZ - .5f, nz1);
            // Between the nave and the crossing: the arch the first censer swings through.
            float a0 = F(RC.ArchX0), a1 = F(RC.ArchX1), sill = F(RC.ArchSill), arch = F(RC.ArchTop);
            Block(b, "RC nave wall N-W", nx0 - wall, a0, under, top, nz1, nz1 + wall);
            Block(b, "RC nave wall N-E", a1, nx1 + wall, under, top, nz1, nz1 + wall);
            Block(b, "RC nave wall N-under", a0, a1, under, sill, nz1, nz1 + wall);
            Block(b, "RC nave wall N-lintel", a0, a1, arch, top, nz1, nz1 + wall);
            // The crossing and the altar's room behind it.
            Slab(b, "RC belfry floor", bx0, bx1, nz1 + wall, az1, deep).GetComponent<MeshRenderer>().sharedMaterial = Deep;
            Block(b, "RC belfry wall W", bx0 - wall, bx0, under, top, nz1 + wall, bz1);
            Block(b, "RC belfry wall E", bx1, bx1 + wall, under, top, nz1 + wall, bz1);
            Block(b, "RC belfry wall N-W", bx0 - wall, ax0, under, top, bz1, bz1 + wall);
            Block(b, "RC belfry wall N-E", ax1, bx1 + wall, under, top, bz1, bz1 + wall);
            Block(b, "RC altar wall W", ax0 - wall, ax0, under, top, bz1 + wall, az1);
            Block(b, "RC altar wall E", ax1, ax1 + wall, under, top, bz1 + wall, az1);
            float g0 = F(RC.AltarX - RC.GateHalf), g1 = F(RC.AltarX + RC.GateHalf), exit = F(RC.ExitY);
            Block(b, "RC wall N-W", ax0 - wall, g0, under, top, az1, az1 + wall);
            Block(b, "RC wall N-E", g1, ax1 + wall, under, top, az1, az1 + wall);
            Block(b, "RC gate lintel", g0, g1, exit + F(RC.GateTall), top, az1, az1 + wall);
            Block(b, "RC gate foot", g0, g1, under, exit - SlabDeep, az1, az1 + wall);
            float room = F(RC.RoomIn) + wall;
            Shadowless(Picture(b, "RC roof S", V(-room, top, -wall), V(room, top + .5f, nz0 - wall)));
            Shadowless(Picture(b, "RC roof N", V(nx0 - wall, top, nz0 - wall), V(loft + wall, top + .5f, az1 + wall)));

            var start = new GameObject("Start").transform;
            start.SetParent(b.parent, false);
            start.localPosition = V(F(RC.StartX), F(RC.Ground), F(RC.StartZ));
            start.localRotation = Quaternion.identity;
        }

        // ------------------------------------------------------------------ the vocabulary

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static float F(double v) => (float)v;

        static float SlabDeep => F(RC.SlabDeep);

        static Material Grey => RoyalVaultLook.Greybox;

        // The grey box's one other grey, for what lies far below the ways: still no colour and no texture.
        static Material Deep => Arena.Lit("M_ChapelDeep", Arena.Hex("#6F6C67"), 0f, .9f);

        // A walkable top (CourseFloor) that is never climbed (NoClimbSurface on the same object), x0..x1, y0..y1, z0..z1.
        static GameObject FloorNC(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1, bool sloped = false)
        {
            var go = b.Box(name, V(x0, y0, z0), V(x1, y1, z1), b.kit.floorChecker);
            Walkable(go, sloped);
            return go;
        }

        // Marks a solid as a floor nobody climbs.
        static GameObject Walkable(GameObject go, bool sloped = false)
        {
            if (!go.TryGetComponent<CourseFloor>(out var floor)) floor = go.AddComponent<CourseFloor>();
            floor.sloped = sloped;
            if (!go.TryGetComponent<NoClimbSurface>(out _)) go.AddComponent<NoClimbSurface>();
            return go;
        }

        // A SlabDeep slab whose top is `top`.
        static GameObject Slab(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top) =>
            FloorNC(b, name, x0, x1, top - SlabDeep, top, z0, z1);

        // A solid that is never climbed: a wall, a block.
        static GameObject Block(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
            b.Box(name, V(x0, y0, z0), V(x1, y1, z1), b.kit.wallNoClimb, true);

        // A rail RailTall over its floor: what stops a pawn is a block nobody sees (and the camera neither); what is drawn is
        // a balustrade one sees the way on through (R1126: a solid rail 1.2 m tall hid the next stretch from a pawn).
        static GameObject Rail(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float floor)
        {
            var rail = Unseen(Block(b, name, x0, x1, floor - SlabDeep, floor + F(RC.RailTall), z0, z1));
            b.Box(name + " foot", V(x0, floor - SlabDeep, z0), V(x1, floor, z1), b.kit.wallNoClimb, false, false);
            Balustrade(b, name, x0, x1, floor, floor + F(RC.RailTall), z0, z1);
            return rail;
        }

        const float BalusterPlinth = .16f, BalusterCap = .12f, BalusterWide = .1f, BalusterPitch = .6f;

        // A balustrade's picture filling the box along the longer of x and z: a plinth, a cap, balusters between them.
        static void Balustrade(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            float plinth = y0 + BalusterPlinth, cap = y1 - BalusterCap;
            b.Box(name + " plinth", V(x0, y0, z0), V(x1, plinth, z1), b.kit.wallNoClimb, false, false);
            b.Box(name + " cap", V(x0, cap, z0), V(x1, y1, z1), b.kit.wallNoClimb, false, false);
            bool alongX = x1 - x0 >= z1 - z0;
            float from = alongX ? x0 : z0, run = alongX ? x1 - x0 : z1 - z0, across = alongX ? (z0 + z1) * .5f : (x0 + x1) * .5f;
            int bays = Mathf.Max(1, Mathf.RoundToInt(run / BalusterPitch));
            for (int i = 0; i <= bays; i++)
            {
                float at = Mathf.Clamp(from + run * i / bays, from + BalusterWide * .5f, from + run - BalusterWide * .5f);
                Vector3 mid = alongX ? V(at, (plinth + cap) * .5f, across) : V(across, (plinth + cap) * .5f, at);
                YardKit.Box(b.parent, name + " baluster", mid, V(BalusterWide, cap - plinth, BalusterWide), b.kit.wallNoClimb, Solid.None);
            }
        }

        // A lattice (pictures) filling a box across x: straps along its top, its foot and half way up, and uprights
        // LatticePitch or so apart - a confessional's grille, leaded glass; one sees through it.
        static List<Renderer> Lattice(Transform parent, string name, Vector3 center, Vector3 size, Material material = null)
        {
            var looks = new List<Renderer>();
            float deep = Mathf.Min(size.z, LatticeDeep);
            var m = material != null ? material : Grey;
            foreach (float h in new[] { -.5f, -.17f, .17f, .5f })
                looks.Add(YardKit.Box(parent, name, center + V(0f, h * (size.y - LatticeStrap), 0f), V(size.x, LatticeStrap, deep), m, Solid.None).GetComponent<Renderer>());
            int bays = Mathf.Max(1, Mathf.RoundToInt(size.x / LatticePitch));
            for (int i = 0; i <= bays; i++)
                looks.Add(YardKit.Box(parent, name, center + V(-size.x * .5f + LatticeStrap * .5f + (size.x - LatticeStrap) * i / bays, 0f, 0f),
                                      V(LatticeStrap, size.y, deep), m, Solid.None).GetComponent<Renderer>());
            return looks;
        }

        const float LatticeStrap = .08f, LatticePitch = .5f, LatticeDeep = .1f;

        // A solid nobody sees, and the camera neither.
        static GameObject Unseen(GameObject part)
        {
            var renderer = part.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.enabled = false;
            part.AddComponent<ChessFight.Game.CameraSeeThrough>();
            return part;
        }

        // A picture: no collider.
        static GameObject Picture(CourseBuilder b, string name, Vector3 a, Vector3 c) => b.Box(name, a, c, Grey, false, false);

        // A box on a root, in the root's frame, in the grey-box material.
        static GameObject Part(Transform parent, string name, Vector3 center, Vector3 size, Solid solid, Quaternion? turn = null) =>
            YardKit.Box(parent, name, center, size, Grey, solid, turn);

        // A part with a mesh of its own (ChapelMesh), in `parent`'s frame.
        static GameObject Shape(Transform parent, string name, Mesh mesh, Vector3 at, Solid solid, Material material = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material != null ? material : Grey;
            if (solid == Solid.None) return go;
            var collider = go.AddComponent<MeshCollider>();
            collider.convex = true;
            collider.sharedMesh = mesh;
            if (solid == Solid.NoClimb) go.AddComponent<NoClimbSurface>();
            return go;
        }

        // A builder in a frame of the Rules' (section heights kept): a root at its origin, turned as it is.
        static CourseBuilder Framed(CourseBuilder b, string name, RC.Turned frame) =>
            new CourseBuilder(b.kit, Root(b, name, V(F(frame.X), 0f, F(frame.Z)), F(frame.Yaw)));

        // A rail along a line of the plan, its thickness to the right of the way from p to q (side 1) or to the left (-1).
        static void RailLine(CourseBuilder b, string name, Vector2 p, Vector2 q, float floor, int side)
        {
            var way = q - p;
            var along = new CourseBuilder(b.kit, Root(b, name, V(p.x, 0f, p.y), Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg));
            float t = F(RC.RailThick);
            Rail(along, name, side > 0 ? 0f : -t, side > 0 ? t : 0f, 0f, way.magnitude, floor);
        }

        // An empty root at a section point.
        static Transform Root(CourseBuilder b, string name, Vector3 at, float yaw = 0f)
        {
            var t = b.Group(name);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        // A kinematic body under `parent` at its origin: a device's moving part.
        static Rigidbody Body(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            return body;
        }

        static void Shadowless(GameObject picture)
        {
            var renderer = picture.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // A cue lamp (a ball, painted by ChapelCue) showing `state`.
        static GameObject Lamp(Transform parent, string name, Vector3 at, float diameter, System.Func<RC.Cue> state)
        {
            var lamp = YardKit.Ball(parent, name, at, diameter, ChapelLook.CueRed, Solid.None);
            lamp.AddComponent<ChapelCue>().Configure(t => state());
            return lamp;
        }

        // A lamp on the clock (the trumpets').
        static GameObject ClockLamp(Transform parent, string name, Vector3 at, float diameter, System.Func<double, RC.Cue> state)
        {
            var lamp = YardKit.Ball(parent, name, at, diameter, ChapelLook.CueRed, Solid.None);
            lamp.AddComponent<ChapelCue>().Configure(state);
            return lamp;
        }

        // Box segments along an arc (a drum's shell, its housing): radius r (its middle), from degree a0 to a1 measured from
        // +z towards +x, `tall` from y0, `thick` deep; NoClimb when solid.
        static List<GameObject> Arc(Transform parent, string name, float r, float a0, float a1, float y0, float tall, float thick, Solid solid)
        {
            var parts = new List<GameObject>();
            int n = Mathf.Max(2, Mathf.CeilToInt((a1 - a0) * Mathf.Deg2Rad * r / .45f));
            float step = (a1 - a0) / n, chord = 2f * r * Mathf.Sin(step * .5f * Mathf.Deg2Rad) + .04f;
            for (int i = 0; i < n; i++)
            {
                float a = a0 + step * (i + .5f), rad = a * Mathf.Deg2Rad;
                var at = V(r * Mathf.Sin(rad), y0 + tall * .5f, r * Mathf.Cos(rad));
                parts.Add(Part(parent, name, at, V(chord, tall, thick), solid, Quaternion.Euler(0f, a, 0f)));
            }
            return parts;
        }
    }
}
