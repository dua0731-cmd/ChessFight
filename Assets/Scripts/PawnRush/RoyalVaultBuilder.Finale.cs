using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // R928 (spec v6 6), the finale at Finale: the balcony (CP7), the coin chute ramp's top across the mint hall, railed on its
    // south edge beside the ramp; the door wall round the round vault door (V10', R725's time-lock door scaled: a disc rolling
    // into its pocket in the wall and back, its translate-only shove clearing the doorway along -+z), whose opening the floor
    // now cuts (DoorCentreAbove under DoorOpeningRadius: a flat sill DoorSillHalf either side of the middle, the disc's bottom
    // running under the floor); the chess trap board (V20: ranks 1 and 8 fixed, 48 tiles turning down about their west edges)
    // in its walled shaft; the level runout, R690's open "7" arch, the 4 m level and the exit (ExitX, ExitY, ExitZ). The
    // lamps, countdowns and rims are the Cues partial's; CP7, the board's kill volume, the door's span and the signs Course's.
    // Every number a machine, a validator or a bot also reads is RoyalVaultRules'.
    //
    //   Content
    //     RV balcony, RV rail balcony S-W, S-E      the slab and its south rails
    //     RV door wall ..., RV door sill, RV doorway corner i      the door wall round the opening
    //     RV vault door                             VaultMover root (DoorOpen: slides and turns): "RV vault door disc"
    //     RV vault door shove                       VaultMover root (DoorOpen: slides only): its shell "RV vault door shove (hit)"
    //     RV board rank 1, RV board rank 8          the board's fixed ranks
    //     RV board tile a2 .. h7                    VaultMover roots turning about z (BoardTileOpen): "RV board tile box" and
    //                                               the tile's let-through shell
    //     RV board wall ..., RV board shaft N       the board's shaft
    //     RV runout, RV runout wall ..., RV arch pier W, E, RV arch lintel      the runout and the "7" arch
    public static partial class RoyalVaultBuilder
    {
        public static partial class Names
        {
            // R928 (v6 6): the balcony (CP7: the ramp's top), the door wall's sill across the opening, the round door's rolling
            // VaultMover root and its disc, its shove's translate-only VaultMover root (its shell Hit(VaultDoorShove)); the
            // board's fixed ranks 1 and 8, the tile at (file 1..8, rank 2..7)'s VaultMover root ("RV board tile a2" .. "h7",
            // file a the west) and its box (its let-through shell Hit(BoardTile(file, rank))); the arch's lintel ("7" on it);
            // the runout.
            public const string Balcony = "RV balcony", DoorSill = "RV door sill", VaultDoor = "RV vault door", VaultDoorDisc = "RV vault door disc",
                                VaultDoorShove = "RV vault door shove", BoardTileBox = "RV board tile box", ArchLintel = "RV arch lintel",
                                Runout = "RV runout";
            public static string BoardRank(int rank) => "RV board rank " + rank;
            public static string BoardTile(int file, int rank) => "RV board tile " + (char)('a' + file - 1) + rank;
        }

        static void Finale(CourseBuilder b, Transform section)
        {
            Balcony(b);
            DoorWall(b);
            VaultDoor(b, section);
            Board(b);
            Runout(b);
        }

        // ------------------------------------------------------------------ the balcony (v6 6, CP7)

        // R928 (v6 6): at Finale, the ramp's top - a slab across the mint hall (BalconyX0..X1, its sides the hall's walls) from
        // the ramp's head (BalconyZ0 = RampZ1) to the door wall (BalconyZ1 = DoorWallZ0). Rails just outside its south edge,
        // over the pits beside the ramp, from each wall to the ramp's rail (RampX0, RampX1 less and more RailThick). A crown
        // circle on it, a pier below; CP7 covers it (Course).
        static void Balcony(CourseBuilder b)
        {
            float x0 = F(R.BalconyX0), x1 = F(R.BalconyX1), z0 = F(R.BalconyZ0), z1 = F(R.BalconyZ1), y = F(R.Finale), rail = F(R.RailThick);
            Slab(b, Names.Balcony, x0, x1, z0, z1, y);
            Rail(b, "RV rail balcony S-W", x0, F(R.RampX0) - rail, z0 - rail, z0, y);
            Rail(b, "RV rail balcony S-E", F(R.RampX1) + rail, x1, z0 - rail, z0, y);
            CrownCircle(b, "RV balcony crown circle", V((x0 + x1) * .5f, y, (z0 + z1) * .5f), 3.2f);
            Piers(b, "balcony", R.BalconyX0, R.BalconyX1, R.BalconyZ0, R.BalconyZ1, R.Finale, 1);
        }

        // ------------------------------------------------------------------ the door wall and the round vault door (v6 6, V10')

        // The door wall (BalconyX0..X1, DoorWallZ0..Z1, NoClimb, to MintHallTop) round a round opening of DoorOpeningRadius.
        // R928 (v6 6): the opening's centre stands DoorCentreAbove over the floor, less than its radius, so the floor cuts it.
        // The wall's foot from the pit's bottom to the sill's underside (the board's shaft closed on the south), the sill across
        // the opening (Names.DoorSill: DoorOpeningRadius either side, CourseFloor), the west and east parts and the top round
        // the opening's square, and boxes turned about z whose inner faces close the square's corners to a regular polygon of
        // DoorwaySides sides round the opening (inradius DoorOpeningRadius; the sides at the opening's east, west and top are
        // the parts' own faces, and the sides wholly under the floor are left out: the sill and the foot fill there). The two
        // lowest sides come down onto the sill 2.10 m either side of the middle, so the sill is flat for DoorSillHalf (2.08 m,
        // the round's own chord) and a hair more, and at DoorPassHeight (the centre's height) the opening is DoorOpeningRadius
        // wide either side, as DoorPassWidth takes it. The disc is kinematic and the wall static, so nothing of them touches:
        // it rolls through the east part's solid (its pocket) and its bottom, DoorRadius - DoorCentreAbove under the floor,
        // runs inside the sill, the parts and the foot (R725's door ran so too; the sill stays one whole floor, with no slot
        // cut in it to step over), so it shows only through the opening. Frame arcs round the opening on both faces are
        // pictures (the ring's segments over the floor).
        const int DoorwaySides = 16, DoorFrameSegments = 32;

        static void DoorWall(CourseBuilder b)
        {
            float x0 = F(R.BalconyX0), x1 = F(R.BalconyX1), z0 = F(R.DoorWallZ0), z1 = F(R.DoorWallZ1), floor = F(R.Finale), top = F(R.MintHallTop);
            float r = F(R.DoorOpeningRadius), c = floor + F(R.DoorCentreAbove), sill = floor - SlabDeep;
            Block(b, "RV door wall foot", x0, x1, F(R.PitBottom), sill, z0, z1);
            FloorNC(b, Names.DoorSill, -r, r, sill, floor, z0, z1);
            Block(b, "RV door wall W", x0, -r, sill, top, z0, z1);
            Block(b, "RV door wall E", r, x1, sill, top, z0, z1);
            Block(b, "RV door wall top", -r, r, c + r, top, z0, z1);
            float corner = r * Mathf.Sqrt(2f), along = 2f * corner * Mathf.Sin(Mathf.PI / DoorwaySides) + .04f, deep = corner - r + .06f, mid = (z0 + z1) * .5f;
            for (int i = 0; i < DoorwaySides; i++)
            {
                if (i % (DoorwaySides / 4) == 0) continue;   // the square's own sides: the east and west parts, the top, the sill
                float a = i * 360f / DoorwaySides, rad = a * Mathf.Deg2Rad;
                var n = V(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
                var at = V(0f, c, mid) + n * (r + deep * .5f);
                // The turned box's half height (its long side lies across n): wholly under the floor it is left out.
                if (at.y + (Mathf.Abs(n.x) * along + Mathf.Abs(n.y) * deep) * .5f <= floor) continue;
                YardKit.Box(b.parent, "RV doorway corner " + i, at, V(along, deep, z1 - z0), RoyalVaultLook.Greybox, Solid.NoClimb, Quaternion.Euler(0f, 0f, a - 90f));
            }
            const float frame = .2f, band = .3f;
            float step = 360f / DoorFrameSegments, chord = 2f * (r + frame) * Mathf.Tan(step * .5f * Mathf.Deg2Rad) + band * .1f;
            foreach (float z in new[] { z0 - .03f, z1 + .03f })
                for (int i = 0; i < DoorFrameSegments; i++)
                {
                    var turn = Quaternion.AngleAxis(i * step, Vector3.forward);
                    var at = V(0f, c, z) + turn * (Vector3.up * (r + frame));
                    if (at.y < floor) continue;   // under the floor: the balcony's slab and the board's rank 1 stand there
                    YardKit.Box(b.parent, "RV vault door frame", at, V(chord, band, .06f), RoyalVaultLook.Greybox, Solid.None, turn);
                }
        }

        // V10': the disc (Names.VaultDoor, a VaultMover root on its centre when shut) slides DoorTravel east by DoorOpen and turns
        // about z by -DoorTravel / DoorRadius radians over it, so it rolls without slipping into its pocket (x DoorPocketX0..X1)
        // and back: the disc (Names.VaultDoorDisc: DoorRadius, DoorThick, NoClimb, seen through while it moves) with its spokes,
        // hub, wheel and bolts as pictures, all within the wall's thickness. Its shove rides a translate-only sibling
        // (Names.VaultDoorShove: a shell turning with the disc would miss part of the roll): one shell over the doorway's depth
        // (DoorShellDeep) and body height (DoorShellBelow under the floor, DoorShellTall), its leading face DoorShellAhead ahead
        // of the rim where the rim reaches furthest (R928: the centre's height, at a body's waist now) and further ahead at
        // every other height - it pushes anyone in the doorway out along -+z (alongShare 0: to the side of the wall's middle
        // plane the hips are on; dead on it, +z), DoorShovePush flat and DoorShoveLift up, never a knockdown, and lets them
        // through the disc for the stroke (shoveThrough, DoorRoll at most: a faces box the shell's size judges, the disc is
        // what it lets them through - YardImpact's `solid` and `alsoSolid`), so the closing disc never pins. Only the closing
        // stroke comes at anyone: the opening one rolls away from the doorway.
        const float DoorShellAhead = .05f, DoorShellBelow = .3f, DoorShellTall = 3.5f, DoorShellDeep = 1.6f, DoorCooldown = .8f;

        static void VaultDoor(CourseBuilder b, Transform section)
        {
            var at = V(0f, F(R.Finale + R.DoorCentreAbove), F(R.DoorZ));
            float travel = F(R.DoorTravel), radius = F(R.DoorRadius), thick = F(R.DoorThick);
            var disc = Root(b, Names.VaultDoor, at);
            disc.gameObject.AddComponent<VaultMover>().Configure(V(travel, 0f, 0f), t => R.DoorOpen(t), Vector3.forward,
                t => -R.DoorOpen(t) * R.DoorTravel / R.DoorRadius * 180.0 / System.Math.PI);
            var body = YardKit.Cylinder(disc, Names.VaultDoorDisc, Vector3.zero, Vector3.forward, 2f * radius, thick, RoyalVaultLook.Greybox, Solid.NoClimb);
            SeeThrough(body);   // VaultMover: on while moving
            DoorLook(disc, radius, thick);

            var shove = Root(b, Names.VaultDoorShove, at);
            shove.gameObject.AddComponent<VaultMover>().Configure(V(travel, 0f, 0f), t => R.DoorOpen(t));
            var size = V(2f * (radius + DoorShellAhead), DoorShellTall, DoorShellDeep);
            float bottom = F(R.Finale) - DoorShellBelow - at.y;
            var impact = YardKit.Shell(shove, Names.Hit(Names.VaultDoorShove), V(0f, bottom + DoorShellTall * .5f, 0f), size, F(R.DoorShovePush));
            var faces = impact.gameObject.AddComponent<BoxCollider>();   // the shell's box beside it: only judges, collides with nothing
            faces.isTrigger = true;
            faces.size = size;
            impact.body = YardImpact.Body.Box;
            impact.solid = faces;
            impact.alsoSolid = new Collider[] { body.GetComponent<Collider>() };
            impact.shoveThrough = true;
            impact.ghostSeconds = F(R.DoorRoll);   // the longest a body can still be in the closing disc's way
            impact.knockdownSpeed = 99f;   // a shove only
            impact.alongShare = 0f;
            impact.centreSide = 1f;   // dead on the wall's middle plane: +z (the closing disc runs -x)
            impact.speedScale = 0f;
            impact.maxPush = F(R.DoorShovePush);
            impact.lift = F(R.DoorShoveLift);
            impact.replaceSpeed = true;
            impact.cooldown = DoorCooldown;   // R725's
            impact.course = section;
            impact.forwardShare = .6f;
        }

        // The vault door's look on its disc: two crossed spokes, the hub, a handle wheel on the south face, a ring of bolts on both.
        static void DoorLook(Transform disc, float radius, float thick)
        {
            var grey = RoyalVaultLook.Greybox;
            Part(disc, "RV vault door spoke", Vector3.zero, V(2f * radius - .5f, .4f, thick + .06f), Solid.None);
            Part(disc, "RV vault door spoke", Vector3.zero, V(.4f, 2f * radius - .5f, thick + .06f), Solid.None);
            YardKit.Cylinder(disc, "RV vault door hub", Vector3.zero, Vector3.forward, .9f, thick + .2f, grey, Solid.None);
            float face = -thick * .5f - .1f;
            YardKit.Ring(disc, "RV vault door wheel", V(0f, 0f, face), Vector3.forward, .6f, .08f, .08f, 16, grey, Solid.None);
            for (int s = 0; s < 3; s++)
            {
                var turn = Quaternion.Euler(0f, 0f, s * 60f);
                YardKit.Box(disc, "RV vault door wheel spoke", V(0f, 0f, face), V(1.2f, .06f, .06f), grey, Solid.None, turn);
            }
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                YardKit.Cylinder(disc, "RV vault door bolt", V(Mathf.Cos(a), Mathf.Sin(a), 0f) * (radius - .3f), Vector3.forward, .2f, thick + .08f, grey, Solid.None);
            }
        }

        // ------------------------------------------------------------------ V20 the chess trap board (v6 6)

        // At Finale: rank 1 (Names.BoardRank(1), BoardZ0..+BoardSquare) and rank 8 fixed slabs; each square of ranks 2..7 a tile
        // (TrapTile). The board's walls (CorridorHalf..+WallThick either side, from the pit's bottom to BoardWallTop, from the door
        // wall's north face on - the door wall itself closes z DoorWallZ0..Z1 there, so the two never share a face: a shaft round
        // the board), the shaft's north end under the runout's slab, the board's shadowless lid, and a deep
        // floor picture at the shaft's bottom; the board's own kill volume (y BoardKillY0..Y1, a quick respawn at the balcony's
        // checkpoint - R928: CP7) is Course's.
        static void Board(CourseBuilder b)
        {
            float x0 = F(R.BoardX0), x1 = F(R.BoardX1), z0 = F(R.BoardZ0), z1 = F(R.BoardZ1), y = F(R.Finale), square = F(R.BoardSquare);
            float half = F(R.CorridorHalf), wall = F(R.WallThick), pit = F(R.PitBottom), top = F(R.BoardWallTop), from = F(R.DoorWallZ1);
            Slab(b, Names.BoardRank(1), x0, x1, z0, z0 + square, y);
            Slab(b, Names.BoardRank(R.BoardRanks), x0, x1, z1 - square, z1, y);
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 1; rank <= R.BoardRanks; rank++)
                    if (R.BoardTileRank(rank)) TrapTile(b, file, rank);
            Block(b, "RV board wall W", -half - wall, -half, pit, top, from, z1);
            Block(b, "RV board wall E", half, half + wall, pit, top, from, z1);
            Block(b, "RV board shaft N", -half, half, pit, y - SlabDeep, z1, z1 + wall);
            Shadowless(Picture(b, "RV board roof", V(-half - wall, top, F(R.DoorWallZ1)), V(half + wall, top + .5f, z1)));
            Picture(b, "RV deep floor", V(x0, F(R.DeepFloorY) - .5f, z0), V(x1, F(R.DeepFloorY), z1));
        }

        // A tile (Names.BoardTile, "RV board tile a2" .. "h7"): a VaultMover root on its tile's bottom west edge - the hinge:
        // turning down about it the tile never reaches into its west neighbour's square, and hanging open it fills the west
        // BoardTileThick of its own square under the floor - turning by -BoardTileDegrees x BoardTileOpen (the east edge down),
        // its box (Names.BoardTileBox: BoardTile square, BoardTileThick, CourseFloor, NoClimb, seen through while it moves) in
        // its square's middle. The closing stroke sweeps its free edge up at 13.9 m/s through whoever is still falling in the
        // hole: one let-through shell a tile, reaching TileLead ahead of its top face (two physics steps at that speed, so it
        // meets a body before the box does) over the square's middle - BodyHalf + 0.05 m in from every edge, so nobody standing
        // beside the square is in it - with no push across (the body's own speed across taken off: replaceSpeed), TileDown
        // down, never a knockdown, the body let through the box (shoveThrough), so the tile passes it on into the kill volume
        // under the board instead of batting it out of the hole. A tile still or opening comes at nobody.
        const float TileLead = .3f, TileDown = 2f, TileCooldown = 1f;

        static void TrapTile(CourseBuilder b, int file, int rank)
        {
            int ff = file, rr = rank;   // copied: the lambda keeps its own
            float tile = F(R.BoardTile), thick = F(R.BoardTileThick), gap = F((R.BoardSquare - R.BoardTile) / 2), inset = F(R.BodyHalf) + .05f;
            string name = Names.BoardTile(ff, rr);
            var root = Root(b, name, V(F(R.BoardSquareX(ff) - R.BoardSquare / 2) + gap, F(R.Finale) - thick, F(R.BoardSquareZ(rr))));
            root.gameObject.AddComponent<VaultMover>().Configure(Vector3.zero, null, Vector3.forward, t => -R.BoardTileDegrees * R.BoardTileOpen(ff, rr, t));
            var box = Part(root, Names.BoardTileBox, V(tile * .5f, thick * .5f, 0f), V(tile, thick, tile), Solid.NoClimb);
            box.AddComponent<CourseFloor>();
            SeeThrough(box);   // VaultMover: on while moving

            var shell = YardKit.Shell(root, Names.Hit(name), V(tile * .5f, (thick + TileLead) * .5f, 0f), V(tile - 2f * inset, thick + TileLead, tile - 2f * inset), 0f);
            shell.body = YardImpact.Body.Box;
            shell.solid = box.GetComponent<BoxCollider>();
            shell.knockdownSpeed = 99f;   // never a knockdown: whoever it meets is falling already
            shell.speedScale = 0f;
            shell.maxPush = 0f;
            shell.lift = -TileDown;
            shell.replaceSpeed = true;
            shell.shoveThrough = true;
            shell.cooldown = TileCooldown;
            shell.ghostSeconds = F(R.BoardCloseStroke + R.BoardRest);
        }

        // ------------------------------------------------------------------ the runout, the arch, the exit (v6 6, R690)

        // The level runout (Names.Runout: RunoutHalf either side, RunoutZ0..ExitZ at Finale) between its walls (from the pit's
        // bottom to RunoutWallTop: the exit floor and the Late corridor's 7.5 m lid), a header over the board's lower lid where
        // they meet, its shadowless roof; R690's open arch (piers RunoutHalf..ArchPierX1 either side, Names.ArchLintel
        // ArchLintelY0..Y1 with "7" on it - rank 7: the audience hall beyond is promotion - and tied-back curtains against the
        // walls), then the 4 m level to the exit. Nothing else stands in it; a carpet runs up it to the arch.
        static void Runout(CourseBuilder b)
        {
            float half = F(R.RunoutHalf), wall = F(R.WallThick), z0 = F(R.RunoutZ0), z1 = F(R.ExitZ), y = F(R.Finale), top = F(R.RunoutWallTop), pit = F(R.PitBottom);
            Slab(b, Names.Runout, -half, half, z0, z1, y);
            Block(b, "RV runout wall W", -half - wall, -half, pit, top, z0, z1);
            Block(b, "RV runout wall E", half, half + wall, pit, top, z0, z1);
            if (top > F(R.BoardWallTop)) Block(b, "RV runout header", -half - wall, half + wall, F(R.BoardWallTop), top, z0, z0 + wall);
            Shadowless(Picture(b, "RV runout roof", V(-half - wall, top, z0), V(half + wall, top + .5f, z1)));

            float a0 = F(R.ArchZ0), a1 = F(R.ArchZ1), pier = F(R.ArchPierX1), l0 = F(R.ArchLintelY0), l1 = F(R.ArchLintelY1);
            Block(b, "RV arch pier W", -pier, -half, y, l1, a0, a1);
            Block(b, "RV arch pier E", half, pier, y, l1, a0, a1);
            Block(b, Names.ArchLintel, -pier, pier, l0, l1, a0, a1);
            RoyalVaultLook.Sign(b.parent, "7", V(0f, (l0 + l1) * .5f, a0 - .05f), 2.5f);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (half - .12f);
                Picture(b, "RV arch curtain", V(x - .12f, y + .3f, a0 - .5f), V(x + .12f, l0 - .1f, a0 - .02f));
                Picture(b, "RV arch curtain tie", V(x - .16f, y + 1.6f, a0 - .55f), V(x + .16f, y + 1.8f, a0 - .02f));
            }
            Carpet(b, "RV runout carpet", -2f, 2f, z0 + 1f, a0 - .8f, y);
        }
    }
}
