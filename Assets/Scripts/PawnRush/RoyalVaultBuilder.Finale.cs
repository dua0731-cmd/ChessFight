using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Act 3's finale (R927, spec v5 4.7-4.10): the scale room at Mint at the minting line's end, its floor round two round
    // holes through which the scale pans (V19) rise from a 0.3 m step to Finale, each on a NoClimb column filling its footprint
    // below it, under the great balance beam tilting with them; the balcony (CP9) at Finale, railed on its south edge but for
    // the pans' landings; the door wall round the round vault door (V10', R725's time-lock door scaled: a disc rolling into its
    // pocket in the wall and back, its translate-only shove clearing the doorway along -+z); the chess trap board (V20: ranks
    // 1 and 8 fixed, 48 tiles turning down about their west edges) in its walled shaft; the level runout, R690's open "7"
    // arch, the 4 m level and the exit (ExitX, ExitY, ExitZ). The rims, lamps, lips and countdowns are the Cues partial's; the
    // checkpoints, the board's kill volume, the spans and the signs Course's. Every number a machine, a validator or a bot also
    // reads is RoyalVaultRules'.
    public static partial class RoyalVaultBuilder
    {
        static void Finale(CourseBuilder b, Transform section)
        {
            ScaleRoom(b);
            Pans(b);
            Balcony(b);
            DoorWall(b);
            VaultDoor(b, section);
            Board(b);
            Runout(b);
        }

        // ------------------------------------------------------------------ the scale room (v5 4.7)

        // Its floor (ScaleRoomX0..X1, ScaleRoomZ0..Z1 at Mint, a slab deep), every piece named Names.ScaleRoom (CourseFloor,
        // NoClimb): strips round the two pans' holes' squares and, round each hole, PanHoleSides boxes turned about y whose
        // inner faces make a regular polygon PanHoleClear outside the pan's round - the column's 20-sided collider lies inside
        // it at every height and the gap at the polygon's corners is under 7 cm - so the hole is always filled and never opens.
        // Rails just outside its south edge beside the minting line's walls (the pit between them and the mint hall's walls).
        // A pier below, between the holes.
        const float PanHoleClear = .02f;
        const int PanHoleSides = 24;

        static void ScaleRoom(CourseBuilder b)
        {
            float x0 = F(R.ScaleRoomX0), x1 = F(R.ScaleRoomX1), z0 = F(R.ScaleRoomZ0), z1 = F(R.ScaleRoomZ1), y = F(R.Mint), rail = F(R.RailThick);
            float hole = F(R.PanDiameter) * .5f + PanHoleClear, pz = F(R.PanZ), under = y - SlabDeep;
            if (pz - hole > z0) FloorNC(b, Names.ScaleRoom, x0, x1, under, y, z0, pz - hole);
            if (z1 > pz + hole) FloorNC(b, Names.ScaleRoom, x0, x1, under, y, pz + hole, z1);
            float x = x0;
            for (int p = 0; p < R.PanX.Length; p++)   // west to east
            {
                float px = F(R.PanX[p]);
                if (px - hole > x) FloorNC(b, Names.ScaleRoom, x, px - hole, under, y, pz - hole, pz + hole);
                HoleCollar(b, px, pz, hole, y);
                x = px + hole;
            }
            if (x1 > x) FloorNC(b, Names.ScaleRoom, x, x1, under, y, pz - hole, pz + hole);
            float wall = F(R.WallThick), l0 = F(R.MintLineX0) - wall, l1 = F(R.MintLineX1) + wall;
            if (l0 > x0) Rail(b, "RV rail scale room S-W", x0, l0, z0 - rail, z0, y);
            if (x1 > l1) Rail(b, "RV rail scale room S-E", l1, x1, z0 - rail, z0, y);
            Piers(b, "scale room", R.ScaleRoomX0, R.ScaleRoomX1, R.ScaleRoomZ0, R.ScaleRoomZ1, R.Mint, 1);
        }

        // The floor round a hole centred (cx, cz) whose polygon's inner radius is `inner`: PanHoleSides boxes, each with its inner
        // face on one side of the polygon, long enough along it and deep enough outward to fill the hole's square to its
        // corners (they overlap one another and the strips; whatever reaches past the room lies inside the balcony's block).
        static void HoleCollar(CourseBuilder b, float cx, float cz, float inner, float top)
        {
            float corner = inner * Mathf.Sqrt(2f), along = 2f * corner * Mathf.Sin(Mathf.PI / PanHoleSides) + .02f, deep = corner - inner + .04f;
            for (int i = 0; i < PanHoleSides; i++)
            {
                float a = i * 2f * Mathf.PI / PanHoleSides;
                var n = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                YardKit.Box(b.parent, Names.ScaleRoom, V(cx, top - SlabDeep * .5f, cz) + n * (inner + deep * .5f), V(along, SlabDeep, deep), RoyalVaultLook.Greybox,
                            Solid.NoClimb, Quaternion.LookRotation(n, Vector3.up)).AddComponent<CourseFloor>();
            }
        }

        // ------------------------------------------------------------------ V19 the scale pans

        // Pan p: a VaultMover root on its deck's top centre (PanX[p], PanDownTop, PanZ) rising PanUpTop - PanDownTop by PanTop(p)
        // (pan B half a cycle after pan A): its deck (PanDiameter round, PanThick deep, CourseFloor, NoClimb) and under it its
        // column (NoClimb, the deck's round, down to PanColumnLong under the deck's top - through the floor's hole at every height,
        // its foot a metre under the floor with the pan up), both seen through while it moves. Nothing stands under a raised pan,
        // no hole opens round it, and riders ride it (IMovingSurface); no hit: a lift. The way: board it down from the room's
        // floor (a 0.3 m step), ride it up, step off north onto the balcony through its landing. Pictures riding it: four chains
        // straight up from its rim at the diagonals (clear of the boarding from the south and the landing to the north) to a ring
        // over head height, four short ones on to a hook, and a rod on up through the balance beam.
        const float PanChain = 4f, PanHook = 1f, PanRod = 3f;

        static void Pans(CourseBuilder b)
        {
            float d = F(R.PanDiameter), thick = F(R.PanThick), column = F(R.PanColumnLong), rise = F(R.PanUpTop - R.PanDownTop), z = F(R.PanZ);
            for (int p = 0; p < R.PanX.Length; p++)
            {
                int pp = p;   // copied: the lambda keeps its own
                string name = Names.Pan(pp);
                var root = Root(b, name, V(F(R.PanX[pp]), F(R.PanDownTop), z));
                root.gameObject.AddComponent<VaultMover>().Configure(V(0f, rise, 0f), t => (R.PanTop(pp, t) - R.PanDownTop) / (R.PanUpTop - R.PanDownTop));
                var deck = YardKit.Cylinder(root, Names.PanDeck, V(0f, -thick * .5f, 0f), Vector3.up, d, thick, RoyalVaultLook.Greybox, Solid.NoClimb);
                deck.AddComponent<CourseFloor>();
                SeeThrough(deck);   // VaultMover: on while moving
                SeeThrough(YardKit.Cylinder(root, Names.PanColumn, V(0f, -thick - (column - thick) * .5f, 0f), Vector3.up, d, column - thick,
                                            RoyalVaultLook.Greybox, Solid.NoClimb));
                PanLook(root, name, d * .5f - .12f);
            }
            Beam(b);
        }

        static void PanLook(Transform root, string name, float r)
        {
            var grey = RoyalVaultLook.Greybox;
            Vector3 hook = V(0f, PanChain + PanHook, 0f);
            for (int a = 0; a < 4; a++)
            {
                var turn = Quaternion.Euler(0f, 45f + a * 90f, 0f);
                Vector3 foot = turn * V(0f, 0f, r), ring = foot + V(0f, PanChain, 0f), rise = hook - ring;
                YardKit.Box(root, name + " chain", (foot + ring) * .5f, V(.07f, PanChain, .07f), grey, Solid.None, turn);
                YardKit.Box(root, name + " chain", (ring + hook) * .5f, V(.07f, .07f, rise.magnitude), grey, Solid.None, Quaternion.LookRotation(rise.normalized, Vector3.up));
            }
            YardKit.Ring(root, name + " ring", V(0f, PanChain, 0f), Vector3.up, r, .08f, .08f, 24, grey, Solid.None);
            YardKit.Ring(root, name + " hook", hook, Vector3.forward, .15f, .05f, .05f, 12, grey, Solid.None);
            YardKit.Cylinder(root, name + " rod", hook + V(0f, PanRod * .5f, 0f), Vector3.up, .14f, PanRod, grey, Solid.None);
        }

        // The great balance beam (the art's scales): a VaultMover of pictures only (Names.ScalesBeam) at BeamOver over Finale on
        // the pans' middle line, turning about z by the slope between the pans' tops (positive: pan B the higher, its east end
        // up), long enough that each pan's rod crosses it at every tilt (the rods ride the pans: the beam's crossing on a rod is
        // BeamOver + Finale less the pans' mean height over its deck, 6.0..6.9 m - inside the rod's 5..8 m). It hangs from the
        // mint roof by a static hanger.
        const float BeamOver = 4.2f, BeamHalf = 3.9f;

        static void Beam(CourseBuilder b)
        {
            var at = V(F((R.PanX[0] + R.PanX[1]) / 2), F(R.Finale) + BeamOver, F(R.PanZ));
            var root = Root(b, Names.ScalesBeam, at);
            root.gameObject.AddComponent<VaultMover>().Configure(Vector3.zero, null, Vector3.forward,
                t => System.Math.Atan2(R.PanTop(1, t) - R.PanTop(0, t), R.PanX[1] - R.PanX[0]) * 180.0 / System.Math.PI);
            var grey = RoyalVaultLook.Greybox;
            YardKit.Box(root, "RV scales beam bar", Vector3.zero, V(2f * BeamHalf, .35f, .35f), grey, Solid.None);
            for (int s = -1; s <= 1; s += 2)
                YardKit.Box(root, "RV scales beam end", V(s * (BeamHalf - .45f), 0f, 0f), V(.9f, .5f, .5f), grey, Solid.None);
            YardKit.Cylinder(root, "RV scales beam hub", Vector3.zero, Vector3.forward, .8f, .6f, grey, Solid.None);
            YardKit.Box(root, "RV scales beam needle", V(0f, .7f, 0f), V(.12f, 1.2f, .12f), grey, Solid.None);
            Crown(root, "RV scales beam crown", V(0f, 1.3f, 0f), .7f, true);
            Picture(b, "RV scales hanger", V(at.x - .15f, at.y + .3f, at.z - .15f), V(at.x + .15f, F(R.MintHallTop), at.z + .15f));
        }

        // ------------------------------------------------------------------ the balcony (v5 4.8, CP9)

        // At Finale, a NoClimb block from the scale room's slab's underside up (BalconyX0..X1, BalconyZ0..Z1: its south face a wall
        // over the scale room, nothing under it), railed along its south edge but for the pans' landings (|x -+ PanX| <=
        // PanLandingHalf), where a raised pan's edge is 0.2..0.48 m off. The rails stand ON the balcony (z BalconyZ0..+RailThick,
        // from its floor up), not outside its edge: hung outside it over the scale room (z 182.2..182.5, 1 m below the floor), a
        // rail was over the body of a pawn standing at a rising pan's north edge beside its landing (up to 0.2 m of it, |x - PanX|
        // 0.8..1.44), which the pan then pressed up into the rail's underside from a deck height of about 10 m. On the balcony the
        // nearest body on a pan is about 0.15 m clear of a rail's face. Its sides are the mint hall's walls, its north edge the
        // door wall. A crown circle on it; CP9 covers it.
        static void Balcony(CourseBuilder b)
        {
            float x0 = F(R.BalconyX0), x1 = F(R.BalconyX1), z0 = F(R.BalconyZ0), z1 = F(R.BalconyZ1), y = F(R.Finale), rail = F(R.RailThick);
            float landing = F(R.PanLandingHalf);
            FloorNC(b, Names.Balcony, x0, x1, F(R.Mint) - SlabDeep, y, z0, z1);
            float x = x0;
            int n = 1;
            for (int p = 0; p < R.PanX.Length; p++)   // west to east
            {
                float a = F(R.PanX[p]) - landing;
                if (a > x) Rail(b, "RV rail balcony S-" + n++, x, a, z0, z0 + rail, y, 0f);
                x = F(R.PanX[p]) + landing;
            }
            if (x1 > x) Rail(b, "RV rail balcony S-" + n, x, x1, z0, z0 + rail, y, 0f);
            CrownCircle(b, "RV balcony crown circle", V(0f, y, (z0 + z1) * .5f), 3.2f);
            Piers(b, "balcony", R.BalconyX0, R.BalconyX1, R.BalconyZ0, R.BalconyZ1, R.Finale, 1);
        }

        // ------------------------------------------------------------------ the door wall and the round vault door (v5 4.8, V10')

        // The door wall (BalconyX0..X1, DoorWallZ0..Z1, NoClimb, to MintHallTop): its foot from the pit's bottom to the sill's
        // underside (the board's shaft closed on the south), the sill under the opening (Names.DoorSill: DoorOpeningRadius either
        // side, CourseFloor), the west and east parts and the top round the opening's square, and DoorwaySides - 4 boxes turned
        // about z whose inner faces close the square's corners to a regular polygon round the opening (inradius
        // DoorOpeningRadius, centre DoorCentreAbove over the floor: its bottom side is the floor, the sides next to it a
        // 22.5-degree threshold either side of the middle). The disc rolls through the east part's solid (kinematic against
        // static: nothing touches), so that part is its pocket and the disc shows only through the opening. Frame rings round
        // the opening on both faces are pictures.
        const int DoorwaySides = 16;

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
                if (i % (DoorwaySides / 4) == 0) continue;   // the square's own sides: the east and west parts, the top, the floor
                float a = i * 360f / DoorwaySides, rad = a * Mathf.Deg2Rad;
                var n = V(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
                YardKit.Box(b.parent, "RV doorway corner " + i, V(0f, c, mid) + n * (r + deep * .5f), V(along, deep, z1 - z0), RoyalVaultLook.Greybox,
                            Solid.NoClimb, Quaternion.Euler(0f, 0f, a - 90f));
            }
            foreach (float z in new[] { z0 - .03f, z1 + .03f })
                YardKit.Ring(b.parent, "RV vault door frame", V(0f, c, z), Vector3.forward, r + .2f, .3f, .06f, 32, RoyalVaultLook.Greybox, Solid.None);
        }

        // V10': the disc (Names.VaultDoor, a VaultMover root on its centre when shut) slides DoorTravel east by DoorOpen and turns
        // about z by -DoorTravel / DoorRadius radians over it, so it rolls without slipping into its pocket (x DoorPocketX0..X1)
        // and back: the disc (Names.VaultDoorDisc: DoorRadius, DoorThick, NoClimb, seen through while it moves) with its spokes,
        // hub, wheel and bolts as pictures, all within the wall's thickness. Its shove rides a translate-only sibling
        // (Names.VaultDoorShove: a shell turning with the disc would miss part of the roll): one shell over the doorway's depth
        // (DoorShellDeep) and body height (DoorShellBelow under the floor, DoorShellTall), its leading face DoorShellAhead ahead
        // of the rim at every height - it pushes anyone in the doorway out along -+z (alongShare 0: to the side of the wall's
        // middle plane the hips are on; dead on it, +z), DoorShovePush flat and DoorShoveLift up, never a knockdown, and lets them
        // through the disc for the stroke (shoveThrough, DoorRoll at most: a faces box the shell's size judges, the disc is what
        // it lets them through - YardImpact's `solid` and `alsoSolid`, as the bars' log), so the closing disc never pins. Only the
        // closing stroke comes at anyone: the opening one rolls away from the doorway.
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

        // ------------------------------------------------------------------ V20 the chess trap board (v5 4.9)

        // At Finale: rank 1 (Names.BoardRank(1), BoardZ0..+BoardSquare) and rank 8 fixed slabs; each square of ranks 2..7 a tile
        // (TrapTile). The board's walls (CorridorHalf..+WallThick either side, from the pit's bottom to BoardWallTop, from the door
        // wall's north face on - the door wall itself closes z DoorWallZ0..Z1 there, so the two never share a face: a shaft round
        // the board), the shaft's north end under the runout's slab, the board's shadowless lid, and a deep
        // floor picture at the shaft's bottom; the board's own kill volume (y BoardKillY0..Y1, a quick respawn at CP9) is Course's.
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

        // ------------------------------------------------------------------ the runout, the arch, the exit (v5 4.10, R690)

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
