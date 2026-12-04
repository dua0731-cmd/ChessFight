using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // R928 (spec v6 6), the finale at Finale: the balcony (CP7), the coin chute ramp's top across the mint hall, railed on its
    // south edge beside the ramp; the door wall round the round vault door (V10', R725's time-lock door scaled; R1003: a bank
    // vault's round leaf on a hinge east of the opening, swinging out over the balcony and back, its shove turning with it),
    // whose opening the floor cuts (DoorCentreAbove under DoorOpeningRadius: a flat sill DoorSillHalf either side of the
    // middle, the leaf cut flat over the floor); the chess trap board (V20: ranks 1 and 8 fixed, 48 tiles turning down about their west edges)
    // in its walled shaft; the level runout, R690's open "7" arch, the 4 m level and the exit (ExitX, ExitY, ExitZ). The
    // lamps, countdowns and rims are the Cues partial's; CP7, the board's kill volume, the door's span and the signs Course's.
    // Every number a machine, a validator or a bot also reads is RoyalVaultRules'.
    //
    //   Content
    //     RV balcony, RV rail balcony S-W, S-E      the slab and its south rails
    //     RV door wall ..., RV door sill, RV doorway corner i      the door wall round the opening
    //     RV vault door                             VaultMover root on the hinge (DoorAngle: turns about y): "RV vault door disc"
    //                                               (the plate), "RV vault door plug", "RV vault door shove" with its shell
    //                                               "RV vault door shove (hit)", the wheel, hub and bolts (pictures)
    //     RV vault door hinge post, ... bracket     the hinge's still parts
    //     RV board rank 1, RV board rank 8          the board's fixed ranks
    //     RV board tile a2 .. h7                    VaultMover roots turning about z (BoardTileOpen): "RV board tile box" and
    //                                               the tile's let-through shell
    //     RV board wall ..., RV board shaft N       the board's shaft
    //     RV runout, RV runout wall ..., RV arch pier W, E, RV arch lintel      the runout and the "7" arch
    public static partial class RoyalVaultBuilder
    {
        public static partial class Names
        {
            // R928 (v6 6): the balcony (CP7: the ramp's top), the door wall's sill across the opening, the round door's leaf's
            // VaultMover root on its hinge (R1003; R928's rolled) with its plate ("disc") and plug, its hinge's post and
            // brackets, its shove under the root (its shell Hit(VaultDoorShove)); the
            // board's fixed ranks 1 and 8, the tile at (file 1..8, rank 2..7)'s VaultMover root ("RV board tile a2" .. "h7",
            // file a the west) and its box (its let-through shell Hit(BoardTile(file, rank))); the arch's lintel ("7" on it);
            // the runout.
            public const string Balcony = "RV balcony", DoorSill = "RV door sill", VaultDoor = "RV vault door", VaultDoorDisc = "RV vault door disc",
                                VaultDoorPlug = "RV vault door plug", VaultDoorHinge = "RV vault door hinge",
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
        // lowest sides come down onto the sill 2.80 m either side of the middle, so the sill is flat for DoorSillHalf (2.77 m,
        // R1003; the round's own chord) and a hair more, and at DoorPassHeight the opening is as wide as DoorPassWidth takes
        // it. The leaf (VaultDoor) stands in front of the wall's south face, its plug in the bore, cut flat over the floor: it
        // swings out over the balcony, never through the wall (R928's disc rolled through the east part, its pocket). Frame arcs round the opening on both faces are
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

        // V10' (R1003, 12-04): a bank vault's round door on a hinge (RoyalVaultRules V10'). The leaf hangs on Names.VaultDoor,
        // a VaultMover root on the hinge's axis at the floor (DoorHingeX, Finale, DoorHingeZ) turning DoorAngle about y; in its
        // frame (+z towards the wall, the opening's centre at x -DoorHingeX) the plate (Names.VaultDoorDisc: DoorRadius round,
        // DoorThick from DoorLeafZ0 to DoorLeafZ1, cut flat DoorFloorGap over the floor, NoClimb, seen through while it
        // swings) and the plug behind it in the bore (Names.VaultDoorPlug: DoorPlugRadius tapering to DoorPlugBackRadius,
        // DoorLeafZ1..DoorPlugZ1, NoClimb), both convex prisms; the handle wheel, hub and bolts on its face are pictures
        // (RvVaultDoor covers them and turns its own wheel and slides its own bolts, RoyalVaultShow.Devices). The hinge's post
        // and its two brackets back to the wall stand still (DoorHinge). The shove: a shell turning with the leaf (under
        // Names.VaultDoorShove, a child of the root; the shell Hit(VaultDoorShove)) DoorShellAhead bigger than the plate and
        // the plug round, over a body's height - it pushes whoever the swinging leaf sweeps along its sweep (alongShare 1;
        // only a face coming at someone: the plate's face as it opens, the plug's back as it shuts), the harder the faster the
        // leaf goes there (DoorShoveBase + DoorShoveScale x its speed, DoorShovePush at most), DoorShoveLift up, never a
        // knockdown, and lets them through the leaf for the stroke (shoveThrough, DoorSwing at most), so it never pins anyone
        // against the wall or the post. Whoever is still inside the leaf once it rests (shut on them in front of the doorway:
        // the push takes them with it, the doorway's floor slows them) is pushed out of its face (liftOut DoorShovePush along
        // the leaf's -z, again every half second until clear). The doorway's span (Course) is a still root on the doorway's
        // middle.
        const float DoorShellAhead = .15f, DoorShellBelow = .3f, DoorShellTall = 3f, DoorShoveBase = 1.5f, DoorShoveScale = .6f, DoorCooldown = .8f;
        const int DoorLeafSides = 48;

        // R1003 (12-04, the user: "금고실 문 카메라 못 들어가게 하고 충돌 판정 해"): the leaf model stands proud of the plate and
        // the plug (rv_vault_leaf_model.py, measured by radius from the opening's centre): its gold front rim DoorRimOut ahead
        // of the face, the handle wheel and hub DoorWheelOut ahead within DoorWheelRadius, the ten bolt keepers DoorKeeperOut
        // ahead (DoorKeeperR0..R1 out, DoorKeeperWide across, at DoorKeeperDegrees - the model's BOLT_DEG), the cam
        // DoorCamBack behind the plug's back within DoorCamRadius (the model's 0.12 m cut to 0.05: shut, it must stay short of
        // the doorway's span line at DoorZ, 0.1 m behind the plug's back). They collide too (convex, NoClimb, in the shove's
        // alsoSolid), and none of the leaf's colliders is see-through: the follow camera pulls in in front of the leaf even
        // while it swings, so it never ends up inside it.
        const float DoorRimOut = .25f, DoorWheelOut = .35f, DoorWheelRadius = 1.3f, DoorKeeperOut = .54f, DoorKeeperR0 = 3.18f, DoorKeeperR1 = 3.44f,
                    DoorKeeperWide = .32f, DoorCamBack = .05f, DoorCamRadius = 1.3f;
        static readonly float[] DoorKeeperDegrees = { 80f, 60f, 40f, 13f, -16f, 100f, 120f, 140f, 167f, 196f };
        public const string VaultDoorFace = "RV vault door face", VaultDoorWheelGuard = "RV vault door wheel guard", VaultDoorKeeper = "RV vault door keeper",
                            VaultDoorCam = "RV vault door cam";

        static void VaultDoor(CourseBuilder b, Transform section)
        {
            float floor = F(R.Finale), hinge = F(R.DoorHingeX), face = F(R.DoorLeafZ0), back = F(R.DoorLeafZ1), plugBack = F(R.DoorPlugZ1), cut = F(R.DoorFloorGap);
            var centre = new Vector2(-hinge, F(R.DoorCentreAbove));   // the opening's centre in the root's frame (x, y)
            var leaf = Root(b, Names.VaultDoor, V(hinge, floor, F(R.DoorHingeZ)));
            leaf.gameObject.AddComponent<VaultMover>().Configure(Vector3.zero, null, Vector3.up, t => R.DoorAngle(t));
            var plate = LeafPrism(leaf, Names.VaultDoorDisc, centre, F(R.DoorRadius), F(R.DoorRadius), cut, face, back);
            var plug = LeafPrism(leaf, Names.VaultDoorPlug, centre, F(R.DoorPlugRadius), F(R.DoorPlugBackRadius), cut, back, plugBack);
            var parts = new List<Collider> { plate.GetComponent<Collider>(), plug.GetComponent<Collider>() };
            parts.Add(LeafPrism(leaf, VaultDoorFace, centre, F(R.DoorRadius), F(R.DoorRadius), cut, face - DoorRimOut, face).GetComponent<Collider>());
            parts.Add(LeafPrism(leaf, VaultDoorWheelGuard, centre, DoorWheelRadius, DoorWheelRadius, cut, face - DoorWheelOut, face - DoorRimOut).GetComponent<Collider>());
            parts.Add(LeafPrism(leaf, VaultDoorCam, centre, DoorCamRadius, DoorCamRadius, cut, plugBack, plugBack + DoorCamBack).GetComponent<Collider>());
            foreach (float deg in DoorKeeperDegrees)
            {
                float a = deg * Mathf.Deg2Rad, r = (DoorKeeperR0 + DoorKeeperR1) * .5f;
                var keeper = YardKit.Box(leaf, VaultDoorKeeper, V(centre.x + Mathf.Cos(a) * r, centre.y + Mathf.Sin(a) * r, face - (DoorKeeperOut + DoorRimOut) * .5f),
                                         V(DoorKeeperR1 - DoorKeeperR0, DoorKeeperWide, DoorKeeperOut - DoorRimOut), RoyalVaultLook.Greybox, Solid.NoClimb, Quaternion.Euler(0f, 0f, deg));
                parts.Add(keeper.GetComponent<Collider>());
            }
            DoorLook(leaf, centre, F(R.DoorRadius), face);
            DoorHinge(b);

            var shove = new GameObject(Names.VaultDoorShove).transform;
            shove.SetParent(leaf, false);
            float x0 = centre.x - F(R.DoorRadius) - DoorShellAhead, x1 = -F(R.DoorHingeRadius), y0 = -DoorShellBelow, y1 = DoorShellTall;
            float z0 = face - DoorKeeperOut - DoorShellAhead, z1 = plugBack + DoorCamBack + DoorShellAhead;   // over every part of the leaf
            var size = V(x1 - x0, y1 - y0, z1 - z0);
            var mid = V((x0 + x1) * .5f, (y0 + y1) * .5f, (z0 + z1) * .5f);
            var impact = YardKit.Shell(shove, Names.Hit(Names.VaultDoorShove), mid, size, DoorShoveBase);
            var faces = impact.gameObject.AddComponent<BoxCollider>();   // the shell's box beside it: only judges, collides with nothing
            faces.isTrigger = true;
            faces.size = size;
            impact.body = YardImpact.Body.Box;
            impact.solid = faces;
            impact.alsoSolid = parts.ToArray();
            impact.shoveThrough = true;
            impact.ghostSeconds = F(R.DoorSwing);   // the longest a body can still be in the swinging leaf's way
            impact.knockdownSpeed = 99f;   // a shove only
            impact.alongShare = 1f;   // along the sweep
            impact.speedScale = DoorShoveScale;
            impact.maxPush = F(R.DoorShovePush);
            impact.lift = F(R.DoorShoveLift);
            impact.liftOut = F(R.DoorShovePush);   // shut on someone: out of the leaf's face
            impact.liftOutAlong = Vector3.back;
            impact.replaceSpeed = true;
            impact.cooldown = DoorCooldown;   // R725's
            impact.course = section;
            impact.forwardShare = .6f;
        }

        // A leaf part: the round of `radius` (at z0, tapering to `radiusBack` at z1) about `centre` (x, y in the root's frame)
        // cut flat `cut` over the root's floor, between z0 and z1 - a convex prism (DoorLeafSides round), grey-box drawn,
        // NoClimb.
        static GameObject LeafPrism(Transform parent, string name, Vector2 centre, float radius, float radiusBack, float cut, float z0, float z1)
        {
            var front = LeafOutline(centre, radius, cut);
            var rear = LeafOutline(centre, radiusBack, cut);
            int n = front.Count;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (var p in front) vertices.Add(V(p.x, p.y, z0));
            foreach (var p in rear) vertices.Add(V(p.x, p.y, z1));
            for (int i = 1; i < n - 1; i++)
            {
                triangles.AddRange(new[] { 0, i + 1, i });                 // the face, towards -z
                triangles.AddRange(new[] { n, n + i, n + i + 1 });         // the back, towards +z
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                triangles.AddRange(new[] { i, j, n + j, i, n + j, n + i });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = RoyalVaultLook.Greybox;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;
            go.AddComponent<NoClimbSurface>();
            return go;
        }

        // The round's outline over the cut, anticlockwise seen from -z (x, y): its points above the cut, then the cut's ends.
        static List<Vector2> LeafOutline(Vector2 centre, float radius, float cut)
        {
            float dy = cut - centre.y, below = Mathf.Asin(Mathf.Clamp(dy / radius, -1f, 1f));
            var outline = new List<Vector2>();
            for (int i = 0; i <= DoorLeafSides; i++)
            {
                float a = below + (Mathf.PI - 2f * below) * i / DoorLeafSides;   // from the cut's east end over the top to its west end
                outline.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
            return outline;
        }

        // The hinge (R1003): the post on the hinge's axis, DoorHingeRadius round, from the floor DoorHingeTall up, and two
        // brackets from it back to the wall (DoorBracketTall each, at its foot and its top, east of the leaf's reach), NoClimb.
        const float DoorBracketTall = .8f, DoorBracketWest = .1f, DoorBracketEast = .6f;

        static void DoorHinge(CourseBuilder b)
        {
            float x = F(R.DoorHingeX), z = F(R.DoorHingeZ), wall = F(R.DoorWallZ0), floor = F(R.Finale), tall = F(R.DoorHingeTall);
            YardKit.Cylinder(b.parent, Names.VaultDoorHinge + " post", V(x, floor + tall * .5f, z), Vector3.up, 2f * F(R.DoorHingeRadius), tall, RoyalVaultLook.Greybox, Solid.NoClimb);
            foreach (float y in new[] { floor, floor + tall - DoorBracketTall })
                Block(b, Names.VaultDoorHinge + " bracket", x - DoorBracketWest, x + DoorBracketEast, y, y + DoorBracketTall, z, wall);
        }

        // The vault door's look on its leaf (pictures, in the root's frame): the hub, the handle wheel with three spokes on the
        // plate's face, the ten bolts round it (RoyalVaultRules: the leaf's face at DoorLeafZ0, -z of it is out).
        static void DoorLook(Transform leaf, Vector2 centre, float radius, float face)
        {
            var grey = RoyalVaultLook.Greybox;
            var mid = V(centre.x, centre.y, face);
            YardKit.Cylinder(leaf, "RV vault door hub", mid - V(0f, 0f, .15f), Vector3.forward, 1.1f, .3f, grey, Solid.None);
            var wheel = mid - V(0f, 0f, .35f);
            YardKit.Ring(leaf, "RV vault door wheel", wheel, Vector3.forward, 1.6f, .14f, .14f, 24, grey, Solid.None);
            for (int s = 0; s < 3; s++)
                YardKit.Box(leaf, "RV vault door wheel spoke", wheel, V(3.2f, .12f, .12f), grey, Solid.None, Quaternion.Euler(0f, 0f, s * 60f));
            for (int i = 0; i < 10; i++)
            {
                // the bolts every 22.5 deg from 11.25 over the top, none in the leaf's cut-off foot
                float a = (i < 9 ? 11.25f + 22.5f * i : -11.25f) * Mathf.Deg2Rad;
                var dir = V(Mathf.Cos(a), Mathf.Sin(a), 0f);
                YardKit.Box(leaf, "RV vault door bolt", mid + dir * (radius - .45f) - V(0f, 0f, .1f), V(.5f, .26f, .2f), grey, Solid.None,
                            Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg));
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
