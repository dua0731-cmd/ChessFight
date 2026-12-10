using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using R = ChessFight.Network.RoyalWardrobeRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;
using VaultCueState = ChessFight.Network.RoyalVaultRules.Cue;

namespace ChessFight.PawnRush
{
    // The royal wardrobe (왕실 옷방), late obstacle section 3-4, grey-box (R967; laid out anew in R1027 and R1028; R1055: the
    // user's plan of 12-10, design v0.2 27): level design draft v0.2 (Docs/PawnRush/PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md)
    // built from code, the way the vault is -
    //   the doorway (CP0) -> 1 into the wardrobe: three storeys of wardrobes up the terraces (WardrobeDoors) to the top
    //   gallery (CP1) -> 2 the pearl necklace way: two ways of fixed pearls that shake when someone lands (WardrobePearls),
    //   pendulums over each way, and between them the tailor's shears floating in the air, whose open arms carry a pawn
    //   across to the other way -> the clasp platform (CP2) -> the slide, turning west and down -> the merge floor (CP4) ->
    //   4 the robe rails and the hat-box island (CP5) -> the west landing (CP6) -> the gate.
    //   A fall from the pearls (or the shears) lands on 3 the ironing floor: a giant dress, its wrinkles ridges that four
    //   irons press flat for a while (CP3); its one way off, guarded by an iron, comes out on the merge floor.
    // Section frame: x across (east +), y up, +z the way on, metres; entry (RoyalWardrobeRules.EntryX, 0, 0) in the middle
    // of the 12 m threshold, exit (ExitX, ExitY, ExitZ), exit yaw 0. Every extent and timing a machine, a validator or a bot
    // also reads is RoyalWardrobeRules' (Core) and is never retyped here; what only the builder knows - the pictures' shapes,
    // the hits' literals - is written where it is used.
    //
    //   Late_3-4_RoyalWardrobe (RoyalWardrobeSection, PawnRushSection)
    //     Content (WardrobeRound: the round's seed)   built inactive and switched on at the end (Build)
    //       RW ...                 every solid and picture; every solid is NoClimb but the parts named "Climb ..."
    //       RW wardrobe doors      WardrobeDoors: every wardrobe's roof door and hat-box pile (kinematic bodies)
    //       RW pearl ways          WardrobePearls: every pearl (kinematic bodies "RW pearl W0-1" ..)
    //       RW shear blade W, E    WardrobeMover roots turning about the screw: an arm's blade, cross piece, shank and ring
    //       RW pendulum W1 .. E3   WardrobeMover roots swinging about their pivots, each with its shell
    //       RW iron 1 .. 4         WardrobeMover roots, each with its shell (the two shuttles with a WardrobeSteam)
    //       RW ridge r-c           WardrobeMover roots: a cell of a wrinkle in the dress, pressed down and rising again
    //       RW garment rack 0 .. 2 WardrobeMover roots with their shells
    //       RW rail k robe ..      the robe rails' hangers and robes (WardrobeMovers)
    //       Cue ...                every gameplay cue (VaultCue lamps in the vault's cue red and green)
    //       Label ...              the signs
    //       CP0 .. CP6, RW kill volume ..., ProgressPath, RW meant gap ..., Start
    //
    // The partials: this file (Build, the names, the shell, the vocabulary), North (the doorway and course 1, the wardrobe
    // terraces), Pearls (course 2: the pearl ways and their pendulums), Tailor (the floating shears, the clasp platform and
    // the slide), Dress (course 3, the ironing floor: the dress, its ridges and the irons), Well (the merge floor, course 4,
    // the robe rails, the west landing and the gate) and Course (checkpoints, kill volume, the progress path, the beats, the
    // signs).
    //
    // Grey-box: every model wears RoyalVaultLook.Greybox (the one neutral material the vault uses); cues are separate
    // "Cue ..." objects. Every motion is a pure function of ObstacleClock and the round's seed (WardrobeMover reads
    // RoyalWardrobeRules) but the two that someone's climbing or landing sets off (WardrobeDoors, WardrobePearls: the host
    // judges and sends them); every Configure runs while Content is inactive, so each Obstacle wakes with its final pose. No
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
            North(b);
            Pearls(b);
            Shears(b);
            Clasp(b);
            Slide(b);
            Dress(b);
            Well(b, round);
            Course(b);

            wardrobe.GetComponent<PawnRushSection>().Describe(RoyalWardrobeSection.Id, RoyalWardrobeSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, RoyalWardrobeSection.Entry, RoyalWardrobeSection.Exit, 0f, Beats());
            content.SetActive(true);   // the Obstacles wake here with their final world pose
        }

        // ------------------------------------------------------------------ the names validators and bots look parts up by

        // Every one is under Content, most of them directly; a moving part's solids are named under its root.
        public static partial class Names
        {
            public const string Doorway = "RW doorway", TopGallery = "RW gallery 3", Clasp = "RW clasp platform", Dress = "RW dress floor",
                                MergeFloor = "RW merge floor", Island = "RW hat-box island", WestLanding = "RW west landing",
                                WestTongue = "RW west landing tongue", Gate = "RW gate";
            // The solids of a shears' arm, under its root: the blade, the cross piece through the screw, the shank, and each
            // part of the finger ring.
            public const string BladeBody = "RW shear blade body", CrossBody = "RW shear cross body", ShankBody = "RW shear shank body",
                                RingBody = "RW shear ring body", IronBody = "RW iron body", SlidePart = "RW silk slide";

            // An arm of the shears, named by the side its blade lies on: its WardrobeMover root.
            public static string Blade(int side) => "RW shear blade " + Side(side);
            public static string Iron(int i) => "RW iron " + (i + 1);
            public static string Gallery(int k) => "RW gallery " + k;
            // A moving part's YardImpact shell: a child of its root named after it.
            public static string Hit(string root) => root + " (hit)";

            public static string Side(int side) => side < 0 ? "W" : "E";
        }

        // ------------------------------------------------------------------ the shell

        // The hall: the south part (the doorway, the terraces and the dress under the pearl ways) HallHalf either side of the
        // middle line, walled east and west, its south wall beside the 12 m entry under its lintel; the north part (the merge
        // floor, the robe rails, the west landing) from HallWestX to NorthX1, its north wall with the gate in it; a shadowless
        // roof. The floors are the parts' own. Where the map test drops the pawn: "Start".
        static void Shell(CourseBuilder b)
        {
            float half = F(R.HallHalf), wall = F(R.WallThick), top = F(R.ShellTop), foot = F(R.Ground) - SlabDeep, entry = F(R.EntryHalf);
            float north = F(R.NorthZ0), z1 = F(R.HallZ1), west = F(R.HallWestX), east = F(R.NorthX1);
            float gx = F(R.GateX), gate = F(R.GateWide) * .5f, sill = F(R.ExitY), gateTop = sill + F(R.GateTall);
            // The south part.
            Block(b, "RW wall S-W", -half - wall, -entry, foot, top, 0f, wall);
            Block(b, "RW wall S-E", entry, half + wall, foot, top, 0f, wall);
            Block(b, "RW entrance lintel", -entry, entry, F(R.EntryLintelY), top, 0f, wall);
            Block(b, "RW wall W", -half - wall, -half, foot, top, 0f, north);
            Block(b, "RW wall E", half, half + wall, foot, top, 0f, north);
            // Where the south part meets the north part: walled east of the north part, and west of the dress.
            Block(b, "RW wall N-E", east, half + wall, foot, top, north, north + wall);
            Block(b, "RW wall S of the robes", west - wall, -half, foot, top, north - wall, north);
            // The north part.
            Block(b, "RW wall far W", west - wall, west, foot, top, north - wall, z1 + wall);
            Block(b, "RW wall far E", east, east + wall, foot, top, north, z1);
            Block(b, "RW wall N", west - wall, gx - gate, foot, top, z1 - wall, z1);
            Block(b, "RW wall N beside the gate", gx + gate, east + wall, foot, top, z1 - wall, z1);
            Block(b, "RW gate lintel", gx - gate, gx + gate, gateTop, top, z1 - wall, z1);
            Block(b, "RW wall under the gate", gx - gate, gx + gate, foot, sill - SlabDeep, z1 - wall, z1);
            Shadowless(Picture(b, "RW roof S", V(-half - wall, top, 0f), V(half + wall, top + .5f, north)));
            Shadowless(Picture(b, "RW roof N", V(west - wall, top, north), V(east + wall, top + .5f, z1)));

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

        // The grey box's one other grey, for what lies far below the ways (the well's floor): still no colour and no texture.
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

        // A rail RailTall over its floor, reaching a slab's depth under it.
        static GameObject Rail(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float floor) =>
            Block(b, name, x0, x1, floor - SlabDeep, floor + F(R.RailTall), z0, z1);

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
        // a shear blade, a part of its finger ring, a tooth of the music box's comb. Every face is flat (its own
        // corners); the collider is the same convex mesh.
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

        // A wedge: its top is the quad a-b-c-d (its corners in order round it, each at its own height - a sloped, banked or
        // twisted top), and it hangs `deep` straight down from there. A part of the silk slide: neighbours that share two
        // corners share that whole edge, so a curved, banked way has neither a step nor a slot between its parts, which
        // boxes cannot do. A twisted top is folded along the diagonal that makes a ridge and the bottom along the other,
        // which is the convex shape the collider takes anyway: what is seen is what is touched.
        static GameObject Wedge(Transform parent, string name, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float deep, Material material, Solid solid)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            Vector3 down = Vector3.down * deep, inside = (a + b + c + d) * .25f + down * .5f;
            Vector3 normal = Vector3.Cross(b - a, d - a);
            if (normal.y < 0f) normal = -normal;
            // c over the plane of a, b and d: the fold b-d would be a valley, so the ridge is a-c.
            bool ridgeAC = Vector3.Dot(c - a, normal) > 0f;
            if (ridgeAC)
            {
                Face(points, triangles, inside, a, b, c);
                Face(points, triangles, inside, a, c, d);
                Face(points, triangles, inside, a + down, b + down, d + down);
                Face(points, triangles, inside, b + down, c + down, d + down);
            }
            else
            {
                Face(points, triangles, inside, a, b, d);
                Face(points, triangles, inside, b, c, d);
                Face(points, triangles, inside, a + down, b + down, c + down);
                Face(points, triangles, inside, a + down, c + down, d + down);
            }
            var top = new[] { a, b, c, d };
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = top[i], q = top[(i + 1) % 4];
                Face(points, triangles, inside, p, q, q + down);
                Face(points, triangles, inside, p, q + down, p + down);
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
            return Hull(parent, name, mesh, material, solid);
        }

        // The same of a mesh already made (shared by every part that has its shape: the pearls).
        static GameObject Hull(Transform parent, string name, Mesh mesh, Material material, Solid solid)
        {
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
