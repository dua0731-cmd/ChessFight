using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;
using VaultCueState = ChessFight.Network.RoyalVaultRules.Cue;

namespace ChessFight.PawnRush
{
    // The Royal Chapel (왕실 예배당), late obstacle draft 3-6, grey-box (R1131), built from code to the user's level design
    // specification v1.0 (12-22) with its numbers fitted to Pawn Rush (Docs/PawnRush/PAWN_RUSH_ROYAL_CHAPEL_DESIGN_v1.0.md)
    // - one way north through a chapel:
    //   ⓪ the west loft (CP0) -> ① the confessional screen: three revolving drums (ChapelDrum) -> ② the wax chute down into
    //   the nave, drips from the candle beams and two hot wicks (ChapelWax, ChapelWaxFlow) -> the nave (CP1) -> ③ the organ's
    //   three bellows pedals, whose updraft carries pawns up to the organ loft (ChapelPedal) -> the deck (CP2) -> ④ the great
    //   book's two leaves flipping pawns over its gutter (ChapelLeaf) -> the north page (CP3) -> (v2, 12-22) ⑤ the screen the
    //   organ stands on, climbed in two stages while its pipes speak in turn and blow climbers off (ChapelPipes) -> the rood
    //   loft (CP4) -> the fold: the east walkway and back south along the east tribune -> ⑥ bridge 1 across the hall, shut by a
    //   glass screen its bell's wave breaks (ChapelBell) -> the west tribune (CP5) -> ⑦ bridge 2, three ropes of which the
    //   round's seed makes one the true bell's -> the altar's foot (CP6) -> ⑧ the altar steps, the crown arch, the gate.
    //   Whoever falls (into the gutter, off a tribune, a bridge or a ledge) drops more than FallRespawn and goes back to his
    //   checkpoint.
    // Section frame: x across (east +), y up, +z the way on, metres; entry (0, 0, 0) in the middle of the loft's threshold,
    // exit (RC.ExitX, ExitY, ExitZ), exit yaw 0. Every extent and timing a device, a validator or a bot also reads is
    // RoyalChapelRules' (Core) and is never retyped here; what only the builder knows - the pictures' shapes - is written
    // where it is used.
    //
    //   Late_3-6_RoyalChapel (RoyalChapelSection, PawnRushSection)
    //     Content (ChapelRound: the round's seed)   built inactive and switched on at the end (Build)
    //       RC ...                 every solid and picture; every solid is NoClimb but the screen's two stages (climbed)
    //       RC drum 0 .. 2         ChapelDrum: its rotor (a kinematic body: floor, grid wall, shell) and its static housing
    //       RC wax                 ChapelWax: the drips' drops and rings
    //       RC pedal 0 .. 2        ChapelPedal
    //       RC leaf 0 .. 1         ChapelLeaf: its hinge, the leaf (a kinematic body)
    //       RC pipes               ChapelPipes: the breaths (red bands) and the lamps of the pipes on the screen
    //       RC bridge 0 .. 1       each bridge's floor, rails, ledges and glass, built in its own frame
    //       RC bell 0 .. 3         ChapelBell: its pivot, the rope (a kinematic body) - one over bridge 1, three over bridge 2
    //       Cue ...                every gameplay cue (VaultCue lamps in the vault's cue red and green)
    //       Label ...              the signs
    //       CP0 .. CP6, RC kill volume ..., ProgressPath, RC meant gap ..., Start
    //
    // The partials: this file (Build, the names, the shell, the vocabulary), Loft (⓪ ①), Nave (② ③: the chute, the wax, the
    // nave, the organ and its pedals), Book (④), Pipes (⑤ and the tribunes), Belfry (⑥ ⑦), Altar (⑧) and Course
    // (checkpoints, kill volumes, the progress path, the beats, the signs).
    //
    // Grey-box: every model wears RoyalVaultLook.Greybox (the floors far below a darker grey); cues are separate
    // "Cue ..." objects. Every Configure runs while Content is inactive, so each device wakes with its final pose.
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
            Loft(b);
            Nave(b, round);
            Organ(b);
            Book(b);
            PipeScreen(b);
            Belfry(b);
            Altar(b);
            Course(b);

            // 12-22, the user: the hall's own shadows left parts of the map too dark to see ("예배당 맵 프리팹만"). Nothing
            // the chapel builds casts a shadow; it still receives the pawns' shadows.
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            chapel.GetComponent<PawnRushSection>().Describe(RoyalChapelSection.Id, RoyalChapelSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, RoyalChapelSection.Entry, RoyalChapelSection.Exit, 0f, Beats());
            content.SetActive(true);   // the devices wake here with their final world pose
        }

        // ------------------------------------------------------------------ the names validators and bots look parts up by

        public static class Names
        {
            public const string Loft = "RC loft", NaveFloor = "RC nave floor", Chute = "RC wax chute", Deck = "RC organ deck", NorthPage = "RC north page",
                                AltarFoot = "RC altar foot", Steps = "RC altar steps", Platform = "RC exit platform", Wax = "RC wax", Pipes = "RC pipes",
                                EastWalkway = "RC east walkway", EastTribune = "RC east tribune", WestTribune = "RC west tribune";
            public static string Screen(int stage) => "RC pipe screen " + stage;
            public static string Drum(int k) => "RC drum " + k;
            public static string Pedal(int k) => "RC pedal " + k;
            public static string Leaf(int k) => "RC leaf " + k;
            public static string Bridge(int k) => "RC bridge " + k;
            public static string Bell(int k) => "RC bell " + k;
            public static string Glass(int k) => "RC glass " + k;
        }

        // ------------------------------------------------------------------ the shell

        // The hall: HallHalf either side of the middle line from the loft's 12 m threshold, under its lintel, to the north
        // wall with the gate over the altar's platform; the nave's floor from the threshold to the organ; the choir's
        // floor far below the book and the belfry; a shadowless roof. Where the map test drops the pawn: "Start".
        static void Shell(CourseBuilder b)
        {
            float half = F(RC.HallHalf), wall = F(RC.WallThick), top = F(RC.ShellTop), deep = F(RC.DeepY), entry = F(RC.EntryHalf), z1 = F(RC.ExitZ);
            float gate = F(RC.GateHalf), sill = F(RC.ExitY), organ = F(RC.OrganZ);
            Block(b, "RC wall S-W", -half - wall, -entry, deep, top, -wall, 0f);
            Block(b, "RC wall S-E", entry, half + wall, deep, top, -wall, 0f);
            Block(b, "RC entrance lintel", -entry, entry, F(RC.EntryLintelY), top, -wall, 0f);
            Block(b, "RC entrance foot", -entry, entry, deep, F(RC.Ground) - SlabDeep, -wall, 0f);
            Block(b, "RC wall W", -half - wall, -half, deep, top, 0f, z1);
            Block(b, "RC wall E", half, half + wall, deep, top, 0f, z1);
            Block(b, "RC wall N-W", -half, -gate, deep, top, z1, z1 + wall);
            Block(b, "RC wall N-E", gate, half, deep, top, z1, z1 + wall);
            Block(b, "RC gate lintel", -gate, gate, sill + F(RC.GateTall), top, z1, z1 + wall);
            Block(b, "RC gate foot", -gate, gate, deep, sill - SlabDeep, z1, z1 + wall);
            Slab(b, Names.NaveFloor, -half, half, 0f, organ, F(RC.NaveY)).GetComponent<MeshRenderer>().sharedMaterial = Deep;
            Slab(b, "RC choir floor", -half, half, organ, z1, deep).GetComponent<MeshRenderer>().sharedMaterial = Deep;
            Shadowless(Picture(b, "RC roof", V(-half - wall, top, -wall), V(half + wall, top + .5f, z1 + wall)));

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

        // A cue lamp (a ball in the vault's cue red, painted by VaultCue) showing `state`.
        static GameObject Lamp(Transform parent, string name, Vector3 at, float diameter, System.Func<RC.Cue> state)
        {
            var lamp = YardKit.Ball(parent, name, at, diameter, RoyalVaultLook.CueRed, Solid.None);
            lamp.AddComponent<VaultCue>().Configure(t => (VaultCueState)(int)state());
            return lamp;
        }

        // A lamp on the clock (the wax's).
        static GameObject ClockLamp(Transform parent, string name, Vector3 at, float diameter, System.Func<double, RC.Cue> state)
        {
            var lamp = YardKit.Ball(parent, name, at, diameter, RoyalVaultLook.CueRed, Solid.None);
            lamp.AddComponent<VaultCue>().Configure(t => (VaultCueState)(int)state(t));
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
