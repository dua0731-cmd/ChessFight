using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;
using VaultCueState = ChessFight.Network.RoyalVaultRules.Cue;

namespace ChessFight.PawnRush
{
    // The royal wardrobe (왕실 옷방), late obstacle section 3-4, grey-box (R967; laid out anew in R1027, R1028, R1055 and,
    // from R1057 on, to the user's plan of 12-11, design v0.2 28: Docs/PawnRush/PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md) built
    // from code, the way the vault is - one straight hall north:
    //   the doorway (CP0) -> 1 into the wardrobe: three storeys of wardrobes up the terraces (WardrobeDoors) to the top
    //   gallery, the fork (CP1) -> 2 two lanes of three open jewelry chests over a drop, the players' choice: west the rings,
    //   the staff and the crown, east the tiaras, the earrings and the big trunk; between two chests the lanes meet, on the
    //   tray (CP2) and on the cushion (CP3; Meets) -> the landing (CP4) -> 3 the shears, the cutting table (CP5), a rail of
    //   turning robes, the ironing board (CP6, CP7), another rail and the last platform (CP8) -> the gate.
    //   Whoever falls comes back to the last checkpoint.
    // Section frame: x across (east +), y up, +z the way on, metres; entry (RoyalWardrobeRules.EntryX, 0, 0) in the middle
    // of the 12 m threshold, exit (ExitX, ExitY, ExitZ), exit yaw 0. Every extent and timing a machine, a validator or a bot
    // also reads is RoyalWardrobeRules' (Core) and is never retyped here; what only the builder knows - the pictures' shapes,
    // the hits' literals - is written where it is used.
    //
    //   Late_3-4_RoyalWardrobe (RoyalWardrobeSection, PawnRushSection)
    //     Content (WardrobeRound: the round's seed)   built inactive and switched on at the end (Build)
    //       RW ...                 every solid and picture; every solid is NoClimb but the parts named "Climb ..."
    //       RW hall                the hall's dressing (walls, ceiling, floor things): pictures only, no collider under it
    //       RW wardrobe doors      WardrobeDoors: every wardrobe's roof door and hat-box pile (kinematic bodies)
    //       RW garment rack 0 .. 2 WardrobeMover roots with their shells
    //       RW ring 1 .. 4         WardrobeMover roots turning over, each with a WardrobeTouch (no solids)
    //       RW tray, RW cushion    where the lanes meet, with RW hat box 1 .. 9 between them and the chests
    //       RW scent               WardrobeScent: the tray's two scent bottles, which a dive onto their bulbs sets off
    //       RW scepter W / E       WardrobeMover roots rolling: the shaft and its round end
    //       RW crown               WardrobeMover root going up and down, with a WardrobeTouch
    //       RW tiara 1 .. 4        WardrobeMover roots sliding, each with a WardrobeTouch
    //       RW earring 1 .. 4      WardrobeMover roots going round, each with its shell; their chains are movers too
    //       RW trunk               WardrobeTrunk: the big trunk's doors, and the people in it; its walls and its lid that are
    //                              seen are WardrobeMovers (pictures)
    //       RW hanger k-1 .., RW robe k-1 ..   the robe rails' hangers and robes (WardrobeMovers)
    //       RW perfume k-W / k-E   WardrobeSpray: a maid's scent bottle beside rail k - its scent (a trigger), bottle, bulb, puff
    //       RW ridge r-c, RW iron 1 .. 3   the ironing board's wrinkles and irons (WardrobeMovers; an iron with its shell)
    //       Cue ...                every gameplay cue (VaultCue lamps in the vault's cue red and green)
    //       Label ...              the signs
    //       CP0 .. CP8, RW kill volume ..., ProgressPath, RW meant gap ..., Start
    //
    // The partials: this file (Build, the names, the shell, the vocabulary), Hall and HallKit (the hall as a room: what is
    // drawn on its walls, ceiling and floor - pictures only, R1061), North (the doorway and course 1, the wardrobe
    // terraces), Chests (course 2, the two lanes), Meets (where the lanes meet), Shears (the landing and course 3, the two pairs of shears), Robes (the
    // cutting table, the two robe rails, the last platform and the gate), Perfume (the maids' scent bottles beside the
    // rails), Irons (the ironing board between the rails) and Course
    // (checkpoints, kill volumes, the progress path, the beats, the signs).
    //
    // Grey-box: every model wears RoyalVaultLook.Greybox (the one neutral material the vault uses; the hall's floor far below
    // a darker grey); cues are separate "Cue ..." objects. Every motion is a pure function of ObstacleClock and the round's
    // seed (WardrobeMover reads RoyalWardrobeRules) but the one that someone's climbing sets off (WardrobeDoors: the host
    // judges and sends it); every Configure runs while Content is inactive, so each Obstacle wakes with its final pose. No
    // Obstacle is nested in another, and each moving part carries one YardImpact shell at most.
    public static partial class RoyalWardrobeBuilder
    {
        public static void Build(RoyalWardrobeSection wardrobe)
        {
            var root = wardrobe.transform;
            var old = root.Find(RoyalWardrobeSection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(RoyalWardrobeSection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var round = content.AddComponent<WardrobeRound>();
            var b = new CourseBuilder(RoyalVaultLook.Kit, content.transform);

            Shell(b);
            Hall(b);
            North(b);
            Chests(b, round);
            Landing(b);
            Shears(b);
            Rails(b, round);
            Course(b);

            wardrobe.GetComponent<PawnRushSection>().Describe(RoyalWardrobeSection.Id, RoyalWardrobeSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, RoyalWardrobeSection.Entry, RoyalWardrobeSection.Exit, 0f, Beats());
            content.SetActive(true);   // the Obstacles wake here with their final world pose
            if (Application.isPlaying)
            {
                content.AddComponent<RoyalWardrobeDressing>();   // R1154: the models over the graybox
                RoyalWardrobeLighting.Build(content);            // and the room's own light
                content.AddComponent<RoyalWardrobeSound>();      // and its sounds
                content.AddComponent<CameraShells>();            // the models as walls for the follow camera only, as on the other maps
            }
        }

        // ------------------------------------------------------------------ the names validators and bots look parts up by

        // Every one is under Content, most of them directly; a moving part's solids are named under its root.
        public static partial class Names
        {
            public const string Doorway = "RW doorway", HallFloor = "RW hall floor", ChamberFloor = "RW hall floor chamber";
            public static string Gallery(int k) => "RW gallery " + k;
            // The top gallery, where the two lanes part.
            public static string Fork => Gallery(R.Storeys);
            // A moving part's YardImpact shell: a child of its root named after it.
            public static string Hit(string root) => root + " (hit)";

            public static string Side(int side) => side < 0 ? "W" : "E";
        }

        // ------------------------------------------------------------------ the shell

        // The hall: HallHalf either side of the middle line from the 12 m entry, under its lintel; from the robe chamber's
        // line (RoyalWardrobeRules.WideZ0, R1062) WideHalf either side, to the north wall with the gate in it; its floor, far
        // under the ways from the terraces on; a shadowless roof. What makes a room of it - the walls' wardrobes and balcony,
        // the ceiling, the things on the floor, the giant maids - is Hall (Hall.cs), pictures all. Where the map test drops
        // the pawn: "Start".
        static void Shell(CourseBuilder b)
        {
            float half = F(R.HallHalf), wide = F(R.WideHalf), turn = F(R.WideZ0), wall = F(R.WallThick), top = F(R.ShellTop), ground = F(R.Ground), foot = ground - SlabDeep, entry = F(R.EntryHalf);
            float south = F(R.TopZ1), z1 = F(R.HallZ1), gx = F(R.GateX), gate = F(R.GateWide) * .5f, sill = F(R.ExitY), gateTop = sill + F(R.GateTall);
            Block(b, "RW wall S-W", -half - wall, -entry, foot, top, 0f, wall);
            Block(b, "RW wall S-E", entry, half + wall, foot, top, 0f, wall);
            Block(b, "RW entrance lintel", -entry, entry, F(R.EntryLintelY), top, 0f, wall);
            Block(b, "RW wall W", -half - wall, -half, foot, top, 0f, turn);
            Block(b, "RW wall E", half, half + wall, foot, top, 0f, turn);
            // The robe chamber: the walls that step out to it, and its own.
            Block(b, "RW wall W step", -wide - wall, -half, foot, top, turn - wall, turn);
            Block(b, "RW wall E step", half, wide + wall, foot, top, turn - wall, turn);
            Block(b, "RW wall W chamber", -wide - wall, -wide, foot, top, turn, z1);
            Block(b, "RW wall E chamber", wide, wide + wall, foot, top, turn, z1);
            Block(b, "RW wall N-W", -wide, gx - gate, foot, top, z1 - wall, z1);
            Block(b, "RW wall N-E", gx + gate, wide, foot, top, z1 - wall, z1);
            Block(b, "RW gate lintel", gx - gate, gx + gate, gateTop, top, z1 - wall, z1);
            Slab(b, Names.HallFloor, -half, half, south, turn, ground).GetComponent<MeshRenderer>().sharedMaterial = Deep;
            Slab(b, Names.ChamberFloor, -wide, wide, turn, z1, ground).GetComponent<MeshRenderer>().sharedMaterial = Deep;
            Shadowless(Picture(b, "RW roof", V(-half - wall, top, 0f), V(half + wall, top + .5f, turn)));
            Shadowless(Picture(b, "RW roof chamber", V(-wide - wall, top, turn - wall), V(wide + wall, top + .5f, z1)));

            var start = new GameObject("Start").transform;
            start.SetParent(b.parent, false);
            start.localPosition = V(F(R.StartX), F(R.Ground), F(R.StartZ));
            start.localRotation = Quaternion.identity;
        }

        // ------------------------------------------------------------------ the vocabulary

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static float F(double v) => (float)v;

        static float SlabDeep => F(R.SlabDeep);

        static Material Grey => RoyalVaultLook.Greybox;

        // The grey box's one other grey, for what lies far below the ways (the hall's floor): still no colour and no texture.
        static Material Deep => Arena.Lit("M_WardrobeDeep", Arena.Hex("#6F6C67"), 0f, .9f);

        // A walkable top (CourseFloor) that is never climbed (NoClimbSurface on the same object), x0..x1, y0..y1, z0..z1.
        static GameObject FloorNC(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var go = b.Box(name, V(x0, y0, z0), V(x1, y1, z1), b.kit.floorChecker);
            Walkable(go);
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

        // A SlabDeep slab whose top is `top`: the wardrobe's floors.
        static GameObject Slab(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top) =>
            FloorNC(b, name, x0, x1, top - SlabDeep, top, z0, z1);

        // A round slab `deep` thick whose top is `top`.
        static GameObject Round(CourseBuilder b, string name, float x, float z, float radius, float top, float deep)
        {
            var go = b.Cylinder(name, V(x, top - deep, z), radius * 2f, deep, b.kit.floorChecker, true, true);
            Walkable(go);
            return go;
        }

        // A solid that is never climbed: a wall, a block, a rail.
        static GameObject Block(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
            b.Box(name, V(x0, y0, z0), V(x1, y1, z1), b.kit.wallNoClimb, true);

        // A rail RailTall over its floor, reaching a slab's depth under it. What stops a pawn is the same block as ever, but
        // nobody sees it (R1126): what is drawn in its place is the floor's edge under it and a balustrade one sees the way
        // on through, all within the block (pictures; the user got lost on the new maps, and a solid rail 1.2 m tall hid the
        // next stretch from a pawn 1.02 m tall).
        static GameObject Rail(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float floor)
        {
            var rail = Unseen(Block(b, name, x0, x1, floor - SlabDeep, floor + F(R.RailTall), z0, z1));
            b.Box(name + " foot", V(x0, floor - SlabDeep, z0), V(x1, floor, z1), b.kit.wallNoClimb, false, false);
            Balustrade(b, name, x0, x1, floor, floor + F(R.RailTall), z0, z1);
            return rail;
        }

        // A balustrade's picture: a plinth and a cap this tall, balusters this wide, one every BalusterPitch or so.
        const float BalusterPlinth = .16f, BalusterCap = .12f, BalusterWide = .1f, BalusterPitch = .6f;

        // A balustrade (pictures, in the marble of what cannot be climbed) filling the box x0..x1, y0..y1, z0..z1 along the
        // longer of x and z: a plinth, a cap, and balusters between them - what a solid block is drawn as where the way on
        // lies behind it (R1126). The block that stops a pawn is the caller's.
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
                // The end balusters stand whole within the block's ends.
                float at = Mathf.Clamp(from + run * i / bays, from + BalusterWide * .5f, from + run - BalusterWide * .5f);
                Vector3 mid = alongX ? V(at, (plinth + cap) * .5f, across) : V(across, (plinth + cap) * .5f, at);
                YardKit.Box(b.parent, name + " baluster", mid, V(BalusterWide, cap - plinth, BalusterWide), b.kit.wallNoClimb, Solid.None);
            }
        }

        // A strap lattice (pictures) filling a box on a moving root, across x: a strap along its top and its foot and one half
        // way up, and uprights LatticePitch or so apart - a luggage net, and one sees through it (R1126).
        static void Lattice(Transform parent, string name, Vector3 center, Vector3 size)
        {
            float deep = Mathf.Min(size.z, LatticeDeep);
            foreach (float h in new[] { -.5f, 0f, .5f })
                Part(parent, name, center + V(0f, h * (size.y - LatticeStrap), 0f), V(size.x, LatticeStrap, deep), Solid.None);
            int bays = Mathf.Max(1, Mathf.RoundToInt(size.x / LatticePitch));
            for (int i = 0; i <= bays; i++)
                Part(parent, name, center + V(-size.x * .5f + LatticeStrap * .5f + (size.x - LatticeStrap) * i / bays, 0f, 0f), V(LatticeStrap, size.y, deep), Solid.None);
        }

        const float LatticeStrap = .1f, LatticePitch = .55f, LatticeDeep = .12f;

        // A picture: no collider.
        static GameObject Picture(CourseBuilder b, string name, Vector3 a, Vector3 c) => b.Box(name, a, c, Grey, false, false);

        // A box on a moving root, in the root's frame, in the grey-box material.
        static GameObject Part(Transform parent, string name, Vector3 center, Vector3 size, Solid solid) =>
            YardKit.Box(parent, name, center, size, Grey, solid);

        // An empty root at a section point: a mover's, a marker's.
        static Transform Root(CourseBuilder b, string name, Vector3 at, float yaw = 0f)
        {
            var t = b.Group(name);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        static void Shadowless(GameObject picture)
        {
            var renderer = picture.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // A moving solid the follow camera looks through while it moves (WardrobeMover switches it on and off).
        static void SeeThrough(GameObject part) => part.AddComponent<ChessFight.Game.CameraSeeThrough>().enabled = false;

        // A convex prism: `outline` are the (x, z) corners of a convex polygon in `parent`'s frame, standing from y0 to y1 -
        // a filled-in corner of a floor, a piece of a robe's cloth (Cloth). Every face is flat (its own corners); the collider
        // is the same convex mesh.
        static GameObject Prism(Transform parent, string name, Vector2[] outline, float y0, float y1, Material material, Solid solid)
        {
            int n = outline.Length;
            var points = new List<Vector3>();
            var triangles = new List<int>();
            Vector3 inside = Vector3.zero;
            foreach (var p in outline) inside += Corner(p, (y0 + y1) * .5f);
            inside /= n;
            for (int i = 1; i < n - 1; i++)
            {
                Face(points, triangles, inside, Corner(outline[0], y1), Corner(outline[i], y1), Corner(outline[i + 1], y1));
                Face(points, triangles, inside, Corner(outline[0], y0), Corner(outline[i], y0), Corner(outline[i + 1], y0));
            }
            for (int i = 0; i < n; i++)
            {
                Vector2 a = outline[i], c = outline[(i + 1) % n];
                Face(points, triangles, inside, Corner(a, y0), Corner(c, y0), Corner(c, y1));
                Face(points, triangles, inside, Corner(a, y0), Corner(c, y1), Corner(a, y1));
            }
            return Hull(parent, name, points, triangles, material, solid);
        }

        // The object of a convex mesh made of `points` and `triangles`: its picture and, when solid, the same mesh as its
        // convex collider.
        static GameObject Hull(Transform parent, string name, List<Vector3> points, List<int> triangles, Material material, Solid solid)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (solid == Solid.None) return go;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;
            if (solid == Solid.NoClimb) go.AddComponent<NoClimbSurface>();
            else if (solid == Solid.GrabOnly) go.AddComponent<GrabOnlySurface>();
            return go;
        }

        static Vector3 Corner(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        // One triangle, wound so that it faces away from `inside`.
        static void Face(List<Vector3> points, List<int> triangles, Vector3 inside, Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - inside) < 0f)
            {
                var swap = b;
                b = c;
                c = swap;
            }
            int at = points.Count;
            points.Add(a);
            points.Add(b);
            points.Add(c);
            triangles.Add(at);
            triangles.Add(at + 1);
            triangles.Add(at + 2);
        }

        // Who works a machine, so it can be seen who does it: a pawn-shaped picture standing on `at` (no collider), as tall
        // as the pawns that run here (RoyalWardrobeRules.PawnTall), so it also tells the size of what it works.
        static void Figure(Transform parent, string name, Vector3 at)
        {
            float tall = F(R.PawnTall), head = .39f, body = tall - head * .8f;
            YardKit.Cylinder(parent, name, at + V(0f, body * .5f, 0f), Vector3.up, .36f, body, Grey, Solid.None);
            YardKit.Ball(parent, name + " head", at + V(0f, tall - head * .5f, 0f), head, Grey, Solid.None);
        }

        // A cue lamp (a ball in the vault's cue red, painted by VaultCue) that shows `state` of the Rules' clock.
        static GameObject Lamp(Transform parent, string name, Vector3 at, float diameter, System.Func<double, R.Cue> state)
        {
            var lamp = YardKit.Ball(parent, name, at, diameter, RoyalVaultLook.CueRed, Solid.None);
            Watch(lamp, state);
            return lamp;
        }

        // The wardrobe's cues speak the vault's cue vocabulary (Off, Go, Warn, Stop: the same four, in the same order).
        static void Watch(GameObject cue, System.Func<double, R.Cue> state) =>
            cue.AddComponent<VaultCue>().Configure(t => (VaultCueState)(int)state(t));
    }
}
