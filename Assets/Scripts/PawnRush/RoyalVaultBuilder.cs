using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The royal vault (왕실 금고실), late obstacle section 3-3, grey-box. R927 rebuilds R725's draft after the concept art
    // (Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v3.md; Docs/PawnRush/ConceptArt/RoyalVaultRework/vault_concept.webp), then
    // makes it the 2:30 vault of spec v5 (PAWN_RUSH_ROYAL_VAULT_SPEC_v5.md: the c4 layout, the v4 devices, Act 3 "the Royal
    // Mint"):
    //   forecourt (CP0) -> fork 1: the coin stacks, their last three rows on pistons and a gold key swinging across them (near,
    //   hard; CP1 on the rest pair) | the low path's backward belt under the lifting gold bars, the vault-door leaves and
    //   stair 1 (far, easy) -> J1 (CP2) -> fork 2: the dial walkway's knock-off hammers, the landing (CP3), the
    //   chest-of-drawers climb up vault block V1, its roof beside the cabinet's sweeping drawers, the hop onto V2 (CP4) and the
    //   drop (near, hard) | the backward bridge belt, the crown press court (CP5, CP6), the leaf strip, landing 2, stair 2 and
    //   the east gallery's rolls (far, easy) -> the terrace (CP7) -> fork 3 over the chasm: three tipping chandeliers (near,
    //   hard) | two treasure carts (far, easy) -> Act 3, the Royal Mint: the mint landing (CP8), the coin chute ramp and its
    //   rolls, the minting line's stamp dies, the scale pans up to the balcony (CP9), the round vault door, the chess trap
    //   board, the level runout and the open "7" arch -> exit.
    // Section frame: x across (east +), y up, +z the way on, metres; entry (0, 0, 0) in the middle of the 12 m threshold,
    // exit (RoyalVaultRules.ExitX, ExitY, ExitZ), exit yaw 0. Every extent, timing and hit number a machine, a validator or a
    // bot also reads is RoyalVaultRules' (Core) and is never retyped here; what only the builder knows - the pictures' shapes,
    // the shells' margins, R725's hit literals - is written where it is used.
    //
    //   Late_3-3_RoyalVault (RoyalVaultSection, PawnRushSection)
    //     Content                               built inactive and switched on at the end (Build)
    //       RV ...                              every solid and picture: shell, floors, rails (each with its ridge cap), stacks,
    //                                           stairs, blocks, dressing
    //       Climb face low, Climb face high     the one climbable face's fixed plates (no NoClimbSurface on them or above them)
    //       RV coin piston W5 .. E7             VaultMover roots (TowerTop of their row and lane): each carries its row's top
    //       RV gold key                         a VaultMover root turning about z at the key's pivot (KeyAngle): the bit and its shell
    //       RV bar k                            VaultMover roots (BarCentre), each with its ObstacleSpan
    //       RV door b leaf W/E, RV door b shove W/E    VaultMover roots turning about y (BulkheadLeafAngle)
    //       RV hammer i                         Spinner roots (HammerAngle), each with its ObstacleSpan
    //       RV face drawer k                    VaultMover roots (ClimbDrawerOut): front "Climb drawer k", "RV face drawer body k"
    //       RV roof drawer i, RV press die      VaultMover roots (DrawerOut, PressLowered)
    //       RV leaf W1 .. E2                    VaultPlate roots (each builds its deck in Configure)
    //       RV press wave                       VaultPressWave
    //       RV gallery rolls, RV ramp rolls     RollingSpawners (the east gallery's and the coin chute ramp's coins and bars;
    //                                           seeded by the round)
    //       RV chandelier 1 .. 3                VaultTipDeck roots (ChandelierAngle): each builds its deck in Configure
    //       RV cart A, RV cart B                VaultMover roots (CartAlong): deck, rims and their caps
    //       RV stamp 1 .. 3                     VaultMover roots (StampLowered): the die box and its crush shell
    //       RV scale pan A, RV scale pan B      VaultMover roots (PanTop): deck and column
    //       RV scales beam                      a VaultMover of pictures only (the slope between the pans' tops)
    //       RV vault door, RV vault door shove  VaultMover roots (DoorOpen): the rolling disc, its sliding shove shell
    //       RV board tile a2 .. h7              VaultMover roots turning about z on their bottom west edges (BoardTileOpen)
    //       Cue ...                             every gameplay cue (the Cues partial); lines, handles, rings, faces and rims ride
    //                                           movers
    //       Label ...                           the signs (TextMesh, ink)
    //       CP0 .. CP9, RV kill volume ..., ProgressPath, RV span ..., Start
    // Names holds every name a validator or a bot looks a part up by.
    //
    // The partials: this file (Build, the shell, the deep vault's dressing, the helpers, the names), Fork1 (forecourt, coin
    // stacks and their pistons, the gold key, low path with its belt, bars and doors, stair 1, J1), Walkway (the dial
    // walkway, its hammers, the climb landing), Climb (V1 with the climb face and its drawers, the roof, the cabinet and its
    // drawers, the hop, V2, the crown chest), Court (bridge belt, court, crown press), Strip (leaves, strip belt, landing 2,
    // stair 2, the east gallery and its rolls), Terrace (the terrace, its balcony picture, the hop slot's wall), Mint (fork 3:
    // the terrace's north rails, the chandeliers, the carts; the mint landing, the mint hall's walls and roof, the coin chute
    // ramp and its rolls, the minting line and its stamps), Finale (the scale room and its pans, the balance beam, the
    // balcony, the door wall and the round door, the trap board and its shaft, the runout, the arch and the exit floor),
    // Course (checkpoints, kill volumes, the progress path, the spans, the beats, the signs), Cues.
    //
    // Grey-box (spec v3 scope): every model wears RoyalVaultLook.Greybox; cues are separate "Cue ..." objects in CueRed /
    // CueGreen / CueGold / Ink only; every solid is NoClimb and named "RV ..." but the climb face's "Climb ..." parts (D2).
    // Every motion is a pure function of ObstacleClock (Spinner, VaultMover, VaultPlate, VaultTipDeck read RoyalVaultRules; the
    // rolls are RollingSchedule's, drawn from the round's seed), every Configure and SetPhase runs while Content is inactive, so each
    // Obstacle wakes with its final pose, and parts are built in Configure, never Awake (PITFALLS #90). No Obstacle is nested
    // in another, no static floor lies under a moving deck (a scale pan's column fills its hole in the floor), only pictures
    // without colliders ride on a mover besides its own solids (a cart's deck and rims, a pan's deck and column), and each
    // moving part carries one YardImpact shell at most (PITFALLS #95; the moving floors - pistons, leaves, chandeliers,
    // carts, pans - none). R927 (v5 S-F2): every rail wears a NoClimb ridge cap (Rail, RailAlongZ, RailAlongSlope, RailCap;
    // the carts' rims too), so no rail top is a flat path.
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

            Shell(b);
            DeepVault(b);
            Fork1(b, root);
            Walkway(b, root);
            Climb(b);
            Court(b, root);
            Strip(b);
            Terrace(b);
            // Act 3 (spec v5 4): everything north of the terrace's north edge (RoyalVaultRules.TerraceZ1) but the shell's north
            // wall at NorthWallZ0 and the deep vault's floor under the mint (this file's); before Course, which lays the
            // checkpoints (CP8 and CP9 too), the kill volumes (the board's too) and the progress path over it.
            Mint(b, root);
            Finale(b, root);
            Course(b);
            Cues(b);   // last: the stacks, bars, drawers, leaves, decks, carts, pans and tiles it hangs cues on exist by now

            vault.GetComponent<PawnRushSection>().Describe(RoyalVaultSection.Id, RoyalVaultSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, RoyalVaultSection.Entry, RoyalVaultSection.Exit, 0f, Beats());
            content.SetActive(true);   // the Obstacles wake here with their final world pose
        }

        // ------------------------------------------------------------------ the names validators and bots look parts up by

        // Every one under Content, most of them directly (a moving part's solids are named under its root: a piston row's top
        // under its "RV coin piston", the key's bit under "RV gold key", a cart's deck under "RV cart A"). Indices are
        // RoyalVaultRules' own (0-based arrays; a coin row is TowerZ's 1-based k, a board square its 1-based file and rank); the
        // names of R725's kinds of device keep its 1-based numbers, the climb face's spec v3's 0-based ones, Act 3's 1-based
        // numbers or letters.
        public static partial class Names
        {
            public const string Forecourt = "RV forecourt", LowPath = "RV low path", LowBelt = "RV low path belt", J1 = "RV J1",
                                J1Wing = "RV J1 wing", Walkway = "RV walkway", Landing = "RV climb landing", V1 = "RV vault block V1",
                                V2 = "RV vault block V2", Cabinet = "RV roof cabinet", Chest = "RV crown chest",
                                BridgeBelt = "RV bridge belt", Court = "RV court", StripBelt = "RV strip belt", Landing2 = "RV landing 2",
                                Gallery = "RV east gallery", Terrace = "RV terrace", TerraceWest = "RV terrace west", Runout = "RV runout",
                                Stair1 = "RV stair 1", Stair2 = "RV stair 2", SlotWall = "RV hop slot wall";
            public const string ClimbFaceLow = "Climb face low", ClimbFaceHigh = "Climb face high";
            public const string PressDie = "RV press die", PressDieBox = "RV press die box", PressWave = "RV press wave";
            public const string HammerHead = "RV hammer head", RoofDrawerBox = "RV roof drawer box", DoorLeafBox = "RV door leaf", BarLog = "RV bar";
            // V14: the key's VaultMover root (at the pivot) and its bit, the one solid on it.
            public const string Key = "RV gold key", KeyBit = "RV key bit";
            // V15: the east gallery's RollingSpawner root, and the prefix of every object it makes (its rolls "<prefix> coin"
            // and "<prefix> bar"; its hole glows "Cue gallery roll hole n").
            public const string GalleryRolls = "RV gallery rolls", GalleryRoll = "RV gallery roll", GalleryRollGlow = "Cue gallery roll hole";

            // Coin row k's walkable top (1..TowerCount), side -1 the west lane, +1 the east one: the static stack for rows
            // 1..TowerPistonFirst - 1, the top riding its piston (CoinPiston) for the piston rows.
            public static string Coin(int k, int side) => "RV coin stack " + Side(side) + k;
            // A piston row's VaultMover root (rows TowerPistonFirst..TowerCount).
            public static string CoinPiston(int k, int side) => "RV coin piston " + Side(side) + k;
            public static string Bar(int k) => "RV bar " + (k + 1);
            // Door b's leaf on side -1 (west, hinged at the wall) or +1 (east, at the rail), and its reopening shove.
            public static string DoorLeaf(int b, int side) => "RV door " + (b + 1) + " leaf " + Side(side);
            public static string DoorShove(int b, int side) => "RV door " + (b + 1) + " shove " + Side(side);
            public static string Hammer(int i) => "RV hammer " + (i + 1);
            public static string ClimbDrawer(int k) => "RV face drawer " + k;
            public static string ClimbDrawerFront(int k) => "Climb drawer " + k;
            public static string ClimbDrawerBody(int k) => "RV face drawer body " + k;
            public static string RoofDrawer(int i) => "RV roof drawer " + (i + 1);
            // Leaf i (0..PlateCount-1 along z) of row 0 (west) or 1 (east).
            public static string Leaf(int row, int i) => "RV leaf " + (row == 0 ? "W" : "E") + (i + 1);
            // v5 4.2-4.3, fork 3: chandelier k's VaultTipDeck root (0-based k, named 1..3) and its deck (VaultTipDeck.DeckName); cart
            // `track`'s VaultMover root (0 track A, 1 track B), its deck and its side rims (CartRim + " W" / " E", each with its
            // Cap).
            public const string ChandelierDeck = VaultTipDeck.DeckName, CartDeck = "RV cart deck", CartRim = "RV cart rim";
            public static string Chandelier(int k) => "RV chandelier " + (k + 1);
            public static string Cart(int track) => "RV cart " + (track == 0 ? "A" : "B");
            // v5 4.4-4.6, the mint: the mint landing (CP8), the coin chute ramp's walking slope and its top landing, the ramp's
            // RollingSpawner root and the prefix of every object it makes (its rolls "<prefix> coin" and "<prefix> bar"; its hole
            // glows "Cue ramp roll hole n", laid on the slope), the minting line's floor, stamp k's VaultMover root (0-based k,
            // named 1..3) and its die box (its crush shell Hit(Stamp(k))).
            public const string MintLanding = "RV mint landing", Ramp = "RV coin ramp", RampTop = "RV ramp top", RampRolls = "RV ramp rolls",
                                RampRoll = "RV ramp roll", RampRollGlow = "Cue ramp roll hole", MintLine = "RV minting line", StampBox = "RV stamp box";
            public static string Stamp(int k) => "RV stamp " + (k + 1);
            // v5 4.7: every piece of the scale room's floor round the pans' holes; pan p's VaultMover root (0 pan A west, 1 pan B
            // east), its deck and its column; the balance beam's VaultMover (pictures only).
            public const string ScaleRoom = "RV scale room", PanDeck = "RV scale pan deck", PanColumn = "RV scale pan column", ScalesBeam = "RV scales beam";
            public static string Pan(int p) => "RV scale pan " + (p == 0 ? "A" : "B");
            // v5 4.8-4.10: the balcony (CP9), the door wall's sill under the opening, the round door's rolling VaultMover root and its
            // disc, its shove's translate-only VaultMover root (its shell Hit(VaultDoorShove)); the board's fixed ranks 1 and 8,
            // the tile at (file 1..8, rank 2..7)'s VaultMover root ("RV board tile a2" .. "h7", file a the west) and its box (its
            // let-through shell Hit(BoardTile(file, rank))); the arch's lintel ("7" on it). The runout is Runout.
            public const string Balcony = "RV balcony", DoorSill = "RV door sill", VaultDoor = "RV vault door", VaultDoorDisc = "RV vault door disc",
                                VaultDoorShove = "RV vault door shove", BoardTileBox = "RV board tile box", ArchLintel = "RV arch lintel";
            public static string BoardRank(int rank) => "RV board rank " + rank;
            public static string BoardTile(int file, int rank) => "RV board tile " + (char)('a' + file - 1) + rank;
            // A moving part's YardImpact shell: a child of its root named after it.
            public static string Hit(string root) => root + " (hit)";
            // A rail's ridge cap (S-F2): a sibling of the rail named after it.
            public static string Cap(string rail) => rail + " cap";

            static string Side(int side) => side < 0 ? "W" : "E";
        }

        // ------------------------------------------------------------------ the shell

        // The hall's walls from the pit's bottom to ShellTop round x HallX0..HallX1, z 0..NorthWallZ0: the south wall beside
        // the 12 m entry under the lintel over it (the Mid corridor's lid), the side walls on to the north wall at NorthWallZ0,
        // which stands beside the mint hall's mouth (|x| > MintHallHalf) under a lintel over it from MintHallTop (the mint
        // hall's own walls and roof, Act 3's, stand to there), and a shadowless roof over the hall (the scene's sun still lights
        // every model; the roof only hides the sky). There is no pit floor: the deep vault below is pictures (DeepVault).
        // R927 (v5 4): the hall no longer ends at the terrace; the old north wall, the runout's lintel and its roof went with
        // the runout (Act 3 builds the new one at Finale past the board).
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

        // The art's deep vault under the pit (spec v3 1): colliderless grey pictures only - the deep floor at DeepFloorY (the
        // hall's, and the mint hall's to the board), a pier under every platform, free pillars, treasure piles, knight heads and
        // banners. All of them stay under DressingTop and, under a path, ClearBelow under it (Ceiling), so nothing flat shows
        // within reach of a fall; E7's rays and the physics never see them. Positions in open pit are the builder's own (c4:
        // between the coins and the low path, west of the risky column, between it and the safe one); the piers stand under
        // their platforms' middles. Act 3's platforms bring their own.
        static void DeepVault(CourseBuilder b)
        {
            float floor = F(R.DeepFloorY), x0 = F(R.HallX0), x1 = F(R.HallX1), north = F(R.NorthWallZ0), mint = F(R.MintHallHalf);
            Picture(b, "RV deep floor", V(x0, floor - .5f, F(R.KillZ0)), V(x1, floor, north));
            Picture(b, "RV deep floor", V(-mint, floor - .5f, north), V(mint, floor, F(R.KillZ1)));

            Piers(b, "forecourt", R.ForecourtX0, R.ForecourtX1, R.ForecourtZ0, R.ForecourtZ1, R.Ground, 2);
            Piers(b, "low path", R.LowPathX0, R.LowPathX1, R.LowPathZ0, R.LowPathZ1, R.Ground, 2);
            Piers(b, "J1", R.J1X0, R.J1X1, R.J1Z0, R.J1Z1, R.Gallery, 2);
            Piers(b, "walkway", R.WalkX0, R.WalkX1, R.WalkZ0, R.WalkZ1, R.Gallery, 2);
            Piers(b, "landing", R.WalkX0, R.WalkX1, R.LandingZ0, R.LandingZ1, R.Gallery, 1);
            Piers(b, "V1", R.V1X0, R.V1X1, R.V1Z0, R.V1Z1, R.Roof, 2);
            Piers(b, "V2", R.V2X0, R.V2X1, R.V2Z0, R.V2Z1, R.RoofHigh, 1);
            Piers(b, "bridge", R.BridgeX0, R.BridgeX1, R.BridgeZ0, R.BridgeZ1, R.Gallery, 1);
            Piers(b, "court", R.CourtX0, R.CourtX1, R.CourtZ0, R.CourtZ1, R.Gallery, 2);
            Piers(b, "strip", R.StripBeltX0, R.StripBeltX1, R.StripZ0, R.StripZ1, R.Gallery, 2);
            Piers(b, "landing 2", R.Landing2X0, R.Landing2X1, R.Landing2Z0, R.Landing2Z1, R.Gallery, 1);
            Piers(b, "gallery", R.Stair2X0, R.Stair2X1, R.Stair2Z1, R.GalleryZ1, R.Terrace, 1);
            Piers(b, "terrace", R.TerraceX0, R.TerraceX1, R.TerraceZ0, R.TerraceZ1, R.Terrace, 2);
            Piers(b, "terrace west", R.TerraceWestX0, R.TerraceX0, R.TerraceWestZ0, R.TerraceZ1, R.Terrace, 1);

            // Free pillars, treasure piles and knight heads in open pit, between and beside the branches.
            float pillarTop = F(R.DressingTop);
            foreach (var at in new[] { V(-10f, 0f, 28f), V(-10f, 0f, 44f), V(-12f, 0f, 70f), V(-12f, 0f, 90f), V(10f, 0f, 66f), V(10f, 0f, 84f), V(11f, 0f, 102f) })
            {
                b.Cylinder("RV deep pillar", V(at.x, floor, at.z), 2.2f, pillarTop - floor, RoyalVaultLook.Greybox, false);
                b.Cylinder("RV deep pillar capital", V(at.x, pillarTop - .6f, at.z), 3f, .6f, RoyalVaultLook.Greybox, false);
            }
            foreach (var at in new[] { V(-12f, 0f, 36f), V(-14f, 0f, 80f), V(8f, 0f, 74f), V(12f, 0f, 94f), V(20f, 0f, 30f), V(-10f, 0f, 104f) })
            {
                YardKit.Cone(b.parent, "RV deep treasure", V(at.x, floor, at.z), 4.5f, 2.6f, RoyalVaultLook.Greybox);
                YardKit.Cone(b.parent, "RV deep treasure", V(at.x + 1.8f, floor, at.z + 1.2f), 2.6f, 1.6f, RoyalVaultLook.Greybox);
            }
            foreach (var at in new[] { V(-7f, 0f, 22f), V(14f, 0f, 34f), V(-12f, 0f, 98f), V(9f, 0f, 108f) }) KnightHead(b, V(at.x, floor, at.z));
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
        // is a flat 0.3 m path: before it a lifting leaf put pawns on the strip's rails, and a chain of rail tops skipped coin
        // rows 2..7.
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
        // under it, and its ridge cap along the slope (the flights' rails and, R927, the coin chute ramp's).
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

        // A stair from (zA, yA) to (zB, yB) along +z in StairRiser risers on StairTread treads, x0..x1 wide, railed RailThick
        // outside on the sides asked for (a wall stands on the other). The lower floor stops at zA and the first riser stands
        // half a tread on, so that first half tread is drawn at the lower floor's height (a picture: the walking slope carries
        // the pawns there). The steps stand on the lower floor's underside.
        static void Stair(CourseBuilder b, string name, float x0, float x1, float zA, float yA, float zB, float yB, bool railWest, bool railEast)
        {
            float tread = F(R.StairTread), rise = F(R.StairRiser), rail = F(R.RailThick), bottom = yA - SlabDeep, foot = zA + tread * .5f;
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
