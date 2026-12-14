using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The royal vault (왕실 금고실), late obstacle section 3-3, grey-box. R928 rebuilds R927's vault (spec v5: the concept
    // art's layout with three forks) as spec v6's one way through (Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v6.md): a narrower
    // hall, bigger paths and no forks -
    //   forecourt (CP0) -> two lanes of coin stacks, their last three rows on pistons, under three gem pendulums (CP1 on the
    //   rest pair) -> J1, the regroup slab (CP2) -> the bridge of three turning coins with a dial hammer over each seam -> the
    //   climb landing (CP3) and the chest-of-drawers face up the vault block -> the roof: the apron (CP4), then the walk past
    //   drawers and wind jets from both sides -> a drop onto the terrace (CP5) -> the great scales' four pans over the
    //   chasm, moved by their riders' weight -> the mint landing (CP6) -> the coin chute ramp and its rolls -> the balcony
    //   (CP7) and the round vault door -> the chess trap board -> the level runout and the open "7" arch -> exit.
    // Section frame: x across (east +), y up, +z the way on, metres; entry (0, 0, 0) in the middle of the 12 m threshold,
    // exit (RoyalVaultRules.ExitX, ExitY, ExitZ), exit yaw 0. Every extent, timing and hit number a machine, a validator or a
    // bot also reads is RoyalVaultRules' (Core) and is never retyped here; what only the builder knows - the pictures' shapes,
    // the shells' margins, R725's hit literals - is written where it is used.
    //
    //   Late_3-3_RoyalVault (RoyalVaultSection, PawnRushSection)
    //     Content                               built inactive and switched on at the end (Build)
    //       RV ...                              every solid and picture: shell, floors, rails (each with its ridge cap), stacks,
    //                                           blocks, posts, cabinets, walls, dressing
    //       RV coin piston W5 .. E7             VaultMover roots (TowerTop of their row and lane): each carries its row's top
    //       RV gem ruby, emerald, diamond       VaultMover roots turning about z at their pivots (GemAngle): the stone and its shell
    //       RV guards                           R958: VaultGuards (an ISectionNetPart), at the section's origin: the six guards'
    //                                           ledges ("RV guard ledge 1" .. "6", the only solids), figures ("RV guard 1" .. "6",
    //                                           pictures) and aims ("RV guard n aim", turned by VaultGuards), the lamps and "!"s on
    //                                           them, and VaultGuards' own laser, flash and tracer cues (the Guards partial)
    //       RV bridge coin 1 .. 3               VaultMover roots turning about y (BridgeCoinAngle): each carries its deck
    //       RV hammer 1, 2                      Spinner roots (HammerAngle): the head and its shell
    //       RV face drawer 0-0 .. 4-6           R929: the climb face's 35 cells (file-row), VaultMover roots (ClimbCellOut): the
    //                                           one climbable face, front "Climb drawer f-r" (no NoClimbSurface on it or above
    //                                           it), "RV face drawer body f-r", the handle, the punch (VaultDrawerPunch)
    //       RV roof drawer 1 .. 3               VaultMover roots (DrawerOut): the drawer's box and its shell
    //       RV wind jet 1, 2                    VaultWindJet boxes (WindBlowing): a trigger each, no solid
    //       the north half's roots              the great scales and their pans, the ramp's rolls, the round door and its shove,
    //                                           the board's tiles (the Terrace, Mint and Finale partials list them)
    //       Cue ...                             every gameplay cue; rings, lamps, faces and rims ride movers
    //       Label ...                           the signs (TextMesh, ink)
    //       CP0 .. CP7, RV kill volume ..., ProgressPath, RV meant gap ..., RV span ..., Start
    // Names holds every name a validator or a bot looks a part up by: the south half's here, the north half's in its partials.
    //
    // The partials. South half (entry to the roof walk's north end): this file (Build, the south half's names, the shell,
    // the deep vault's dressing under the whole hall, the helpers), Coins (forecourt, coin stacks and their pistons, the gem
    // pendulums, J1), Guards (R958: the coin field's guards on its side walls), Bridge (the turning coins, the hammers, the
    // climb landing), Climb (the vault block, the climb face and its drawers), Roof (the apron, the walk, the cabinets and
    // their drawers, the wind jets). North half: Terrace (the
    // terrace and the great scales), Mint (the mint landing, the mint hall, the coin chute ramp and its rolls), Finale (the
    // balcony, the door wall and the round door, the trap board, the runout, the arch), Course (checkpoints, kill volumes,
    // the progress path, the spans, the beats, the signs) and Cues (the cue helpers, the order and the north half's cues).
    // Each south beat's cues stand beside its machines (CoinCues, GemCues, GuardCues, BridgeCues, ClimbCues, RoofCues) and are
    // called by Cues, last.
    //
    // Grey-box (spec v3 scope, unchanged): every model wears RoyalVaultLook.Greybox; cues are separate "Cue ..." objects in
    // CueRed / CueGreen / CueGold / Ink only; every solid is NoClimb and named "RV ..." but the climb face's "Climb ..." parts
    // (D2). Every motion but the great scales' (moved by weight: a StateDrivenMover, the Terrace partial) and, R958, the
    // guards' (they turn to and shoot at the pawns they see: a StateDrivenMover, the Guards partial) is a pure function
    // of ObstacleClock (Spinner, VaultMover and VaultWindJet read RoyalVaultRules; the rolls are RollingSchedule's, drawn from
    // the round's seed), every Configure and SetPhase runs while Content is inactive, so each Obstacle wakes with its final
    // pose, and parts are built in Configure, never Awake (PITFALLS #90). No Obstacle is nested in another, no static floor
    // lies under a moving deck (what stands under a piston's top or a turning coin is a picture), only pictures without
    // colliders ride on a mover besides its own solids, and each moving part carries one YardImpact shell at most (PITFALLS
    // #95; the moving floors - pistons, bridge coins - none). R927 (v5 S-F2): every rail wears a NoClimb ridge cap (Rail,
    // RailAlongZ, RailAlongSlope, RailCap), so no rail top is a flat path.
    public static partial class RoyalVaultBuilder
    {
        public static void Build(RoyalVaultSection vault)
        {
            var root = vault.transform;
            var old = root.Find(RoyalVaultSection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(RoyalVaultSection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var b = new CourseBuilder(RoyalVaultLook.Kit, content.transform);

            // R928 (v6): the one way, south to north. The south half (this file, Coins, Bridge, Climb, Roof) ends at the roof
            // walk's open north edge; the north half (Terrace, Mint, Finale) carries on from the terrace under it. Course lays
            // the checkpoints, the kill volumes, the progress path and the spans over all of it.
            Shell(b);
            DeepVault(b);
            Coins(b, root);
            Bridge(b, root);
            Climb(b, root);
            Roof(b, root);
            Terrace(b, root);
            Mint(b, root);
            Finale(b, root);
            Course(b);
            Cues(b);   // last: the stacks, pistons, coins, posts, drawers, walls, pans and tiles it hangs cues on exist by now
            if (Application.isPlaying) content.AddComponent<RoyalVaultDressing>();   // V0 (seoungtest R963): the Blender models over the grey-box

            vault.GetComponent<PawnRushSection>().Describe(RoyalVaultSection.Id, RoyalVaultSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, RoyalVaultSection.Entry, RoyalVaultSection.Exit, 0f, Beats());
            content.SetActive(true);   // the Obstacles wake here with their final world pose
        }

        // ------------------------------------------------------------------ the names validators and bots look parts up by

        // R928: the south half's (the north half declares its own in the Terrace, Mint and Finale partials). Every one is
        // under Content, most of them directly; a moving part's solids are named under its root: a piston row's top under its
        // "RV coin piston", a gem's stone under "RV gem ruby", a bridge coin's deck under "RV bridge coin 1". Indices are
        // RoyalVaultRules' own (0-based arrays; a coin row is TowerZ's 1-based k); the names of R725's kinds of device keep its
        // 1-based numbers, the climb face's spec v3's 0-based ones, a gem its cut's name (GemName).
        public static partial class Names
        {
            // The floors: the forecourt, J1, the climb landing, the roof's apron and walk (slabs on the vault block). The
            // vault block: both pieces of its body under those slabs (under the apron, under the walk).
            public const string Forecourt = "RV forecourt", J1 = "RV J1", Landing = "RV climb landing", VaultBlock = "RV vault block",
                                Apron = "RV roof apron", RoofWalk = "RV roof walk";
            public const string HammerHead = "RV hammer head", RoofDrawerBox = "RV roof drawer box";
            // V14': the one solid under a gem's VaultMover root (Gem).
            public const string GemStone = "RV gem stone";
            // The one solid under a bridge coin's VaultMover root (BridgeCoin): its walkable deck.
            public const string BridgeCoinDeck = "RV bridge coin deck";

            // Coin row k's walkable top (1..TowerCount), side -1 the west lane, +1 the east one: the static stack for rows
            // 1..TowerPistonFirst - 1, the top riding its piston (CoinPiston) for the piston rows.
            public static string Coin(int k, int side) => "RV coin stack " + Side(side) + k;
            // A piston row's VaultMover root (rows TowerPistonFirst..TowerCount).
            public static string CoinPiston(int k, int side) => "RV coin piston " + Side(side) + k;
            // Gem i's VaultMover root, at its pivot ("RV gem ruby", "RV gem emerald", "RV gem diamond").
            public static string Gem(int i) => "RV gem " + R.GemName[i];
            // R958: the coin field's guards (the Guards partial), guard g 0..GuardCount - 1 - 0..2 on the west wall, 3..5 on the
            // east, each from the forecourt on; the names say g + 1. Their VaultGuards root straight under Content; under it each
            // guard's ledge (its one solid) and its figure (pictures, the root on its feet); on the figure its aim (VaultGuards.Aim:
            // the turning head, shako and musket at the Rules' shoulder) with the musket and the lamp riding it, and its "!"; and
            // VaultGuards' own laser, muzzle flash and tracer straight under the root.
            public const string Guards = "RV guards";
            public static string GuardLedge(int g) => "RV guard ledge " + (g + 1);
            public static string Guard(int g) => "RV guard " + (g + 1);
            public static string GuardAim(int g) => Guard(g) + " aim";
            public static string GuardMusket(int g) => Guard(g) + " musket";
            public static string GuardLamp(int g) => GuardCue(g) + " lamp";
            public static string GuardAlert(int g) => GuardCue(g) + " alert";
            public static string GuardLaser(int g) => GuardCue(g) + " laser";
            public static string GuardFlash(int g) => GuardCue(g) + " flash";
            public static string GuardShot(int g) => GuardCue(g) + " shot";
            // Bridge coin i's VaultMover root, on its top's middle.
            public static string BridgeCoin(int i) => "RV bridge coin " + (i + 1);
            public static string Hammer(int i) => "RV hammer " + (i + 1);
            // R929: the climb face's cell (file f 0..ClimbFiles - 1 from the west, row r 0..ClimbRows - 1 from the foot) - its
            // drawer's VaultMover root ("RV face drawer 2-0"), the climbable front and the NoClimb body under it, the handle
            // picture on the front (one name for all), the cell's lamp riding the root; and file f's lamp over the face.
            public static string ClimbDrawer(int f, int r) => "RV face drawer " + Cell(f, r);
            public static string ClimbDrawerFront(int f, int r) => "Climb drawer " + Cell(f, r);
            public static string ClimbDrawerBody(int f, int r) => "RV face drawer body " + Cell(f, r);
            public const string ClimbDrawerHandle = "RV face drawer handle";
            public static string ClimbCellLamp(int f, int r) => "Cue face drawer " + Cell(f, r);
            public static string ClimbFileLamp(int f) => "Cue file lamp " + f;
            public static string Cell(int f, int r) => f + "-" + r;
            // Roof drawer i's VaultMover root, and the cabinet it sweeps out of.
            public static string RoofDrawer(int i) => "RV roof drawer " + (i + 1);
            public static string Cabinet(int i) => "RV roof cabinet " + (i + 1);
            // Wind jet i: the object with its VaultWindJet and the wind's box, and its wall on the walk's edge.
            public static string WindJet(int i) => "RV wind jet " + (i + 1);
            public static string WindWall(int i) => "RV wind wall " + (i + 1);
            // A moving part's YardImpact shell: a child of its root named after it.
            public static string Hit(string root) => root + " (hit)";
            // A rail's ridge cap (S-F2): a sibling of the rail named after it.
            public static string Cap(string rail) => rail + " cap";

            static string Side(int side) => side < 0 ? "W" : "E";
            static string GuardCue(int g) => "Cue guard " + (g + 1);
        }

        // ------------------------------------------------------------------ the shell

        // The hall's walls from the pit's bottom to ShellTop round x HallX0..HallX1, z 0..NorthWallZ0: the south wall beside
        // the 12 m entry under the lintel over it (the Mid corridor's lid), the side walls on to the north wall at NorthWallZ0,
        // which stands beside the mint hall's mouth (|x| > MintHallHalf) under a lintel over it from MintHallTop (the mint
        // hall's own walls and roof, the Mint partial's, stand to there), and a shadowless roof over the hall (the scene's sun
        // still lights every model; the roof only hides the sky). There is no pit floor: the deep vault below is pictures
        // (DeepVault). R928 (v6 1): the hall is x -13..13 (was -22..26) and reaches to z 153.5, all from the Rules.
        static void Shell(CourseBuilder b)
        {
            float pit = F(R.PitBottom), top = F(R.ShellTop), wall = F(R.WallThick), x0 = F(R.HallX0), x1 = F(R.HallX1);
            float south = F(R.SouthWallZ1), north = F(R.NorthWallZ0), entry = F(R.EntryHalf), mint = F(R.MintHallHalf);
            Block(b, "RV wall S-W", x0 - wall, -entry, pit, top, 0f, south);
            Block(b, "RV wall S-E", entry, x1 + wall, pit, top, 0f, south);
            Block(b, "RV entrance lintel", -entry, entry, F(R.EntryLintelY), top, 0f, south);
            Block(b, "RV wall W", x0 - wall, x0, pit, top, 0f, north + wall);
            Block(b, "RV wall E", x1, x1 + wall, pit, top, 0f, north + wall);
            Block(b, "RV wall N-W", x0 - wall, -mint, pit, top, north, north + wall);
            Block(b, "RV wall N-E", mint, x1 + wall, pit, top, north, north + wall);
            // Over the mint hall's mouth, so the hall stays closed above the mint hall's own walls and roof.
            Block(b, "RV mint lintel", -mint, mint, F(R.MintHallTop), top, north, north + wall);
            Shadowless(Picture(b, "RV roof", V(x0 - wall, top, 0f), V(x1 + wall, top + .5f, north + wall)));

            // Where the map test drops the pawn (PawnRushMapTest: a child named "Start"); nothing else reads it.
            var start = new GameObject("Start").transform;
            start.SetParent(b.parent, false);
            start.localPosition = V(F(R.StartX), F(R.Ground), F(R.StartZ));
            start.localRotation = Quaternion.identity;
        }

        // ------------------------------------------------------------------ the deep vault (pictures)

        // The art's deep vault under the pit (spec v3 1): colliderless grey pictures only - the deep floor at DeepFloorY under
        // the whole hall (the mint hall's and the board's are their partials'), a pier under every platform, free pillars,
        // treasure piles, knight heads and banners. All of them stay under DressingTop and, under a path, ClearBelow under it
        // (Ceiling), so nothing flat shows within reach of a fall; E7's rays and the physics never see them.
        // R928 (v6): laid out again under the one way. The piers stand under their platforms' middles - the south half's
        // floors, each roof cabinet and wind jet, and the north half's terrace, mint landing and the scales' post (the Terrace
        // and Mint partials build those; their deep vault is this function's). The coin stacks, their pistons and the bridge's
        // coins bring their own columns. The free pieces stand in open pit beside the way (x and z are the builder's own).
        static void DeepVault(CourseBuilder b)
        {
            float floor = F(R.DeepFloorY), x0 = F(R.HallX0), x1 = F(R.HallX1), north = F(R.NorthWallZ0);
            Picture(b, "RV deep floor", V(x0, floor - .5f, F(R.KillZ0)), V(x1, floor, north));

            Piers(b, "forecourt", R.ForecourtX0, R.ForecourtX1, R.ForecourtZ0, R.ForecourtZ1, R.Ground, 3);
            Piers(b, "J1", R.J1X0, R.J1X1, R.J1Z0, R.J1Z1, R.Gallery, 2);
            Piers(b, "landing", R.LandingX0, R.LandingX1, R.LandingZ0, R.LandingZ1, R.Gallery, 2);
            Piers(b, "vault block", R.RoofWalkX0, R.RoofWalkX1, R.ApronZ0, R.RoofZ1, R.Roof, 3);
            for (int i = 0; i < R.DrawerZ.Length; i++)
            {
                double edge = R.RoofWalkX + R.DrawerSide[i] * R.RoofWalkHalf, back = edge + R.DrawerSide[i] * R.CabinetDeep;
                Piers(b, "cabinet " + (i + 1), System.Math.Min(edge, back), System.Math.Max(edge, back), R.RoofCellZ0(R.DrawerCell[i]),
                      R.RoofCellZ1(R.DrawerCell[i]), R.Roof, 1);
            }
            for (int i = 0; i < R.WindPhase.Length; i++)
            {
                double edge = R.RoofWalkX + R.WindSide[i] * R.RoofWalkHalf, back = edge + R.WindSide[i] * (R.WindWallThick + WindHousingDeep);
                Piers(b, "wind jet " + (i + 1), System.Math.Min(edge, back), System.Math.Max(edge, back), R.WindZ0(i), R.WindZ1(i), R.Roof, 1);
            }
            Piers(b, "terrace", R.TerraceX0, R.TerraceX1, R.TerraceZ0, R.TerraceZ1, R.Terrace, 2);
            Piers(b, "scales", R.ScalePostX - 1, R.ScalePostX + 1, R.ScalePostZ - 1, R.ScalePostZ + 1, R.Terrace, 1);
            Piers(b, "mint landing", R.MintLandingX0, R.MintLandingX1, R.MintLandingZ0, R.MintLandingZ1, R.Terrace, 2);

            // Free pillars, treasure piles and knight heads in open pit: beside the coin lanes, the bridge, the vault block and
            // its cabinets, and in the chasm beside the scales' pans.
            float pillarTop = F(R.DressingTop);
            foreach (var at in new[] { V(-10.5f, 0f, 26f), V(10.5f, 0f, 34f), V(-10.5f, 0f, 46f), V(10.5f, 0f, 54f), V(11f, 0f, 70f), V(-11f, 0f, 80f),
                                       V(11f, 0f, 90f), V(-11.3f, 0f, 110f), V(11.3f, 0f, 118f), V(-11f, 0f, 137f), V(11f, 0f, 143f) })
            {
                b.Cylinder("RV deep pillar", V(at.x, floor, at.z), 2.2f, pillarTop - floor, RoyalVaultLook.Greybox, false);
                b.Cylinder("RV deep pillar capital", V(at.x, pillarTop - .6f, at.z), 3f, .6f, RoyalVaultLook.Greybox, false);
            }
            foreach (var at in new[] { V(10f, 0f, 24f), V(-10f, 0f, 38f), V(9f, 0f, 62f), V(-9.5f, 0f, 72f), V(8f, 0f, 82f), V(-8.5f, 0f, 94f),
                                       V(9.5f, 0f, 106f), V(-9f, 0f, 116f), V(1.5f, 0f, 134f), V(-9f, 0f, 146f) })
            {
                YardKit.Cone(b.parent, "RV deep treasure", V(at.x, floor, at.z), 4.5f, 2.6f, RoyalVaultLook.Greybox);
                YardKit.Cone(b.parent, "RV deep treasure", V(at.x + 1.8f, floor, at.z + 1.2f), 2.6f, 1.6f, RoyalVaultLook.Greybox);
            }
            foreach (var at in new[] { V(-9f, 0f, 21f), V(9.5f, 0f, 47f), V(-9.5f, 0f, 87f), V(9.5f, 0f, 100f), V(9.5f, 0f, 129f), V(-10f, 0f, 150f) })
                KnightHead(b, V(at.x, floor, at.z));
            // Banners down the hall's side walls, well under every path, as far as the side walls go.
            float banner = Ceiling(R.Ground) - 2f;
            for (float z = 12f; z < north - 6f; z += 24f)
            {
                Picture(b, "RV deep banner", V(x0, banner - 10f, z - 1.25f), V(x0 + .06f, banner, z + 1.25f));
                if (z + 13.25f < north) Picture(b, "RV deep banner", V(x1 - .06f, banner - 10f, z + 10.75f), V(x1, banner, z + 13.25f));
            }
        }

        // The highest a dressing picture may reach under a path at pathY.
        static float Ceiling(double pathY) => F(System.Math.Min(R.DressingTop, pathY - R.ClearBelow));

        // `count` 2 x 2 m piers from the deep floor up to Ceiling under a platform's middle line along its longer side.
        static void Piers(CourseBuilder b, string where, double x0, double x1, double z0, double z1, double pathY, int count)
        {
            float floor = F(R.DeepFloorY), top = Ceiling(pathY);
            bool alongZ = z1 - z0 >= x1 - x0;
            for (int i = 0; i < count; i++)
            {
                float u = (i + .5f) / count;
                float x = alongZ ? F((x0 + x1) / 2) : Mathf.Lerp(F(x0), F(x1), u), z = alongZ ? Mathf.Lerp(F(z0), F(z1), u) : F((z0 + z1) / 2);
                Picture(b, "RV pier " + where, V(x - 1f, floor, z - 1f), V(x + 1f, top, z + 1f));
            }
        }

        // A knight's head on a pedestal (the art's chess dressing), standing on `at`.
        static void KnightHead(CourseBuilder b, Vector3 at)
        {
            Picture(b, "RV deep knight", at + V(-1.2f, 0f, -1.2f), at + V(1.2f, 2f, 1.2f));
            Picture(b, "RV deep knight", at + V(-.7f, 2f, -1f), at + V(.7f, 4.2f, .6f));
            Picture(b, "RV deep knight", at + V(-.6f, 3.4f, -2f), at + V(.6f, 4.3f, -1f));
            Picture(b, "RV deep knight", at + V(-.25f, 4.2f, .1f), at + V(.25f, 4.9f, .6f));
        }

        // ------------------------------------------------------------------ the vocabulary

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static float F(double v) => (float)v;

        // Every floor is a slab this deep under its top.
        const float SlabDeep = 1f;

        // A walkable top (CourseFloor) that is never climbed (NoClimbSurface on the same object), x0..x1, y0..y1, z0..z1.
        static GameObject FloorNC(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var go = b.Box(name, V(x0, y0, z0), V(x1, y1, z1), b.kit.floorChecker);
            if (!go.TryGetComponent<CourseFloor>(out _)) go.AddComponent<CourseFloor>();
            if (!go.TryGetComponent<NoClimbSurface>(out _)) go.AddComponent<NoClimbSurface>();
            return go;
        }

        // A SlabDeep slab whose top is `top`: the vault's floors.
        static GameObject Slab(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top) =>
            FloorNC(b, name, x0, x1, top - SlabDeep, top, z0, z1);

        // A solid that is never climbed: a wall, a block, a rail.
        static GameObject Block(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
            b.Box(name, V(x0, y0, z0), V(x1, y1, z1), b.kit.wallNoClimb, true);

        // A rail RailTall over its floor, reaching `below` under it (over the pit, a slab's depth), with its ridge cap.
        static GameObject Rail(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float floor, float below = SlabDeep)
        {
            var rail = Block(b, name, x0, x1, floor - below, floor + F(R.RailTall), z0, z1);
            RailCap(b, name, x0, x1, floor + F(R.RailTall), z0, z1);
            return rail;
        }

        // R927 (v5 S-F2): a rail's ridge cap - a NoClimb square bar RailCapSide a side, turned 45 degrees about the rail's long
        // axis and centred on the middle line of its top (at `top`), as long as the rail. Its upper faces slope at 45 degrees
        // from the top's corners (its half diagonal is the rail's half thickness, so it overhangs neither face), so no rail top
        // is a flat 0.3 m path.
        // A rail no longer one way than the other is capped along z.
        static GameObject RailCap(CourseBuilder b, string rail, float x0, float x1, float top, float z0, float z1)
        {
            float side = F(R.RailCapSide), dx = Mathf.Abs(x1 - x0), dz = Mathf.Abs(z1 - z0);
            bool alongZ = dz >= dx;
            var size = alongZ ? V(side, side, dz) : V(dx, side, side);
            var turn = alongZ ? Quaternion.Euler(0f, 0f, 45f) : Quaternion.Euler(45f, 0f, 0f);
            return YardKit.Box(b.parent, Names.Cap(rail), V((x0 + x1) * .5f, top, (z0 + z1) * .5f), size, RoyalVaultLook.Greybox, Solid.NoClimb, turn);
        }

        // A picture: no collider (GrandStairHallBuilder's).
        static GameObject Picture(CourseBuilder b, string name, Vector3 a, Vector3 c, Material material) =>
            b.Box(name, a, c, material, false, false);

        static GameObject Picture(CourseBuilder b, string name, Vector3 a, Vector3 c) => Picture(b, name, a, c, RoyalVaultLook.Greybox);

        // The walking surface of a flight: the slope stays, its picture goes (GrandStairHallBuilder's).
        static GameObject Walk(GameObject slope)
        {
            Unpainted(slope);
            slope.AddComponent<CourseFloor>().sloped = true;
            return slope;
        }

        // A collider with no picture of its own (a picture beside it draws it).
        static void Unpainted(GameObject go)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null) Object.DestroyImmediate(renderer);
            var filter = go.GetComponent<MeshFilter>();
            if (filter != null) Object.DestroyImmediate(filter);
        }

        // A flight rising along +z from zFoot: `steps` steps of `rise` x `depth`, x0..x1 wide. The steps are pictures standing
        // on `bottom`; the walking slope runs along their middle line, from half a step before the first riser (yFoot) to half
        // a step before the last one (the top) - the last step overlaps the upper floor in the same material, so no seam shows.
        static void FlightZ(CourseBuilder b, string name, float x0, float x1, float zFoot, int steps, float depth, float yFoot, float bottom, float rise)
        {
            for (int k = 1; k <= steps; k++)
                Picture(b, name + " step " + k, V(x0, bottom, zFoot + (k - 1) * depth), V(x1, yFoot + k * rise, zFoot + k * depth), b.kit.floorChecker);
            Walk(b.Slope(name + " (walking slope)", x0, x1, zFoot - depth * .5f, zFoot + (steps - .5f) * depth,
                         yFoot, yFoot + steps * rise, .6f, 0f, b.kit.floorChecker, true));
        }

        // A rail along a flight: the walking line + RailTall on top, a slab's depth under it, and its ridge cap along the slope
        // (S-F2: the cap's middle on the rail top's middle line, turned 45 degrees about the slope's direction).
        static void RailAlongZ(CourseBuilder b, string name, float x0, float x1, float zFoot, int steps, float depth, float yFoot, float rise) =>
            RailAlongSlope(b, name, x0, x1, zFoot - depth * .5f, yFoot, zFoot + (steps - .5f) * depth, yFoot + steps * rise);

        // A rail along a walking slope from (z0, y0) to (z1, y1), x0..x1 across: RailTall over the walking line, a slab's depth
        // under it, and its ridge cap along the slope (the coin chute ramp's).
        static void RailAlongSlope(CourseBuilder b, string name, float x0, float x1, float z0, float y0, float z1, float y1)
        {
            float tall = F(R.RailTall), x = (x0 + x1) * .5f;
            b.Slope(name, x0, x1, z0, z1, y0, y1, SlabDeep, tall, b.kit.wallNoClimb, true);
            Vector3 from = V(x, y0, z0), to = V(x, y1, z1), d = to - from;
            var slope = Quaternion.LookRotation(d.normalized, Vector3.up);
            float side = F(R.RailCapSide);
            YardKit.Box(b.parent, Names.Cap(name), (from + to) * .5f + slope * Vector3.up * tall, V(side, side, d.magnitude), RoyalVaultLook.Greybox,
                        Solid.NoClimb, slope * Quaternion.Euler(0f, 0f, 45f));
        }

        // R928: spec v6 has no stair and RoyalVaultRules holds no stair numbers any more; the flight helpers stay for whoever
        // needs one, with R927's step (a 0.25 m riser on a 0.75 m tread: 18.4 degrees, under the 19.5 degree rule).
        const float StairRiser = .25f, StairTread = .75f;

        // A stair from (zA, yA) to (zB, yB) along +z in StairRiser risers on StairTread treads, x0..x1 wide, railed RailThick
        // outside on the sides asked for (a wall stands on the other). The lower floor stops at zA and the first riser stands
        // half a tread on, so that first half tread is drawn at the lower floor's height (a picture: the walking slope carries
        // the pawns there). The steps stand on the lower floor's underside.
        static void Stair(CourseBuilder b, string name, float x0, float x1, float zA, float yA, float zB, float yB, bool railWest, bool railEast)
        {
            float tread = StairTread, rise = StairRiser, rail = F(R.RailThick), bottom = yA - SlabDeep, foot = zA + tread * .5f;
            int steps = Mathf.RoundToInt((yB - yA) / rise);
            if (Mathf.Abs(steps * tread - (zB - zA)) > .01f) Debug.LogError("[왕실 금고실] " + name + ": 계단 " + steps + "칸이 길이 " + (zB - zA) + " m와 맞지 않습니다");
            FlightZ(b, name, x0, x1, foot, steps, tread, yA, bottom, rise);
            Picture(b, name + " step 0", V(x0, bottom, zA), V(x1, yA, foot), b.kit.floorChecker);
            string rails = name.Replace("RV ", "RV rail ");
            if (railWest) RailAlongZ(b, rails + " W", x0 - rail, x0, foot, steps, tread, yA, rise);
            if (railEast) RailAlongZ(b, rails + " E", x1, x1 + rail, foot, steps, tread, yA, rise);
        }

        // A box on a moving root, in the root's frame (YardKit's), in the grey-box material.
        static GameObject Part(Transform parent, string name, Vector3 center, Vector3 size, Solid solid) =>
            YardKit.Box(parent, name, center, size, RoyalVaultLook.Greybox, solid);

        // An empty root at a section point: a mover's, a span's, a marker's.
        static Transform Root(CourseBuilder b, string name, Vector3 at, float yaw = 0f)
        {
            var t = b.Group(name);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        // A piece built by an earlier partial, by name, straight under Content.
        static Transform Built(CourseBuilder b, string name)
        {
            var t = b.parent.Find(name);
            if (t == null) Debug.LogError("[왕실 금고실] '" + name + "'이(가) 지어지지 않았습니다");
            return t;
        }

        // A moving solid the follow camera looks through while it moves (VaultMover switches it on and off) or always.
        static void SeeThrough(GameObject part, bool always = false) => part.AddComponent<CameraSeeThrough>().enabled = always;

        // A YardImpact's push lane: a child of its shell turned `yaw` about y, whose forward is the push's way (alongShare 1).
        static Transform Lane(YardImpact impact, float yaw)
        {
            var lane = new GameObject("lane").transform;
            lane.SetParent(impact.transform, false);
            lane.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return lane;
        }

        static void Shadowless(GameObject picture)
        {
            var renderer = picture.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // R928: a round solid's collider made the picture's round (MapLook's 96 sides, where the kit has it), as
        // CourseBuilder.Cylinder does for the static stacks: YardKit.Cylinder keeps the primitive's 20 flat sides, which stand
        // up to 5.5 cm inside a 9 m coin's drawn rim (2.8 cm inside a piston top's), while the Rules measure every gap between
        // round rims on true circles.
        static GameObject TrueRound(GameObject cylinder)
        {
            if (cylinder.TryGetComponent<MeshCollider>(out var round) && cylinder.TryGetComponent<MeshFilter>(out var picture) && picture.sharedMesh != null)
                round.sharedMesh = picture.sharedMesh;
            return cylinder;
        }

        // ------------------------------------------------------------------ the art's emblems (pictures)

        // A crown, `size` across: lying on a floor at `at` (its points toward +z), or standing on a top.
        static void Crown(Transform parent, string name, Vector3 at, float size, bool standing)
        {
            float band = size * .3f, point = size * .12f;
            if (standing)
            {
                Part(parent, name, at + V(0f, band * .5f, 0f), V(size, band, size * .3f), Solid.None);
                for (int p = -2; p <= 2; p++)
                {
                    float tall = p == 0 ? size * .45f : size * .32f;
                    Part(parent, name + " point", at + V(p * size * .21f, band + tall * .5f, 0f), V(point, tall, point), Solid.None);
                }
                return;
            }
            Part(parent, name, at + V(0f, .01f, -size * .2f), V(size, .02f, band), Solid.None);
            for (int p = -2; p <= 2; p++)
            {
                float tall = p == 0 ? size * .45f : size * .32f;
                Part(parent, name + " point", at + V(p * size * .21f, .01f, -size * .2f + band * .5f + tall * .5f), V(point, .02f, tall), Solid.None);
            }
        }

        // The art's crown circle on a floor: a disc, a bezel and a crown, `diameter` across.
        static void CrownCircle(CourseBuilder b, string name, Vector3 at, float diameter)
        {
            YardKit.Cylinder(b.parent, name, at + V(0f, .01f, 0f), Vector3.up, diameter, .02f, RoyalVaultLook.Greybox, Solid.None);
            YardKit.Ring(b.parent, name + " bezel", at + V(0f, .03f, 0f), Vector3.up, diameter * .5f - .15f, .25f, .03f, 32, RoyalVaultLook.Greybox, Solid.None);
            Crown(b.parent, name + " crown", at + V(0f, .02f, 0f), diameter * .4f, false);
        }

        // A king carpet on a floor (purple in the art, grey here): the carpet, a border and a crown.
        static void Carpet(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float floor)
        {
            Picture(b, name, V(x0, floor, z0), V(x1, floor + .02f, z1));
            const float edge = .25f;
            Picture(b, name + " border", V(x0, floor + .02f, z0), V(x1, floor + .03f, z0 + edge));
            Picture(b, name + " border", V(x0, floor + .02f, z1 - edge), V(x1, floor + .03f, z1));
            Picture(b, name + " border", V(x0, floor + .02f, z0 + edge), V(x0 + edge, floor + .03f, z1 - edge));
            Picture(b, name + " border", V(x1 - edge, floor + .02f, z0 + edge), V(x1, floor + .03f, z1 - edge));
            Crown(b.parent, name + " crown", V((x0 + x1) * .5f, floor + .02f, (z0 + z1) * .5f), Mathf.Min(x1 - x0, z1 - z0) * .45f, false);
        }
    }
}
