using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's hall as a room (R1061; the user, 12-13: "장애물들 뿐만 아니라, 맵 외곽 벽들도 왕실 옷방 컨셉에
    // 맞는 공간처럼 전부 디자인 ... 맵 배경 공간 전부를", from the concept pictures of 12-10 and 12-11 in
    // ArtSource/PawnRush/RoyalWardrobe): the shell's bare walls, roof and floor dressed as the dressing room of a palace.
    // Still the grey box - shapes only, in its two greys; the colours wait for the art pass.
    //
    //   the long walls  a lower order of wardrobes between piers, three tiers high: cupboard doors, a rail of robes (the
    //                   capes, gowns and uniforms of the robe rails), and by turns more robes or hat boxes and hats; a
    //                   cornice on consoles; on it, level with the gate (RoyalWardrobeRules.BalconyY), a balcony with its
    //                   balustrade; over that an upper order of pilasters and arches, by turns an alcove - curtains drawn
    //                   back, swags, a gown on a dress form - and a tall window with a bench; an entablature, and the cove.
    //                   Beside the terraces (pawns walk along the walls there) the lower order is flat panelling.
    //   the south wall  the doorway's surround with the game's crown over it, flat panelling, the balcony, two windows
    //                   and a rose window between them.
    //   the north wall  a wardrobe bay either side of the last platform, over each a tall glass with the king's robe and
    //                   crown before it; round the gate curtains drawn back, a hood on consoles over it and a crown on that.
    //   the ceiling     the cove with a bull's eye a bay and ribs at the piers, beams and coffers on the flat, a rose and a
    //                   chandelier a bay (none over the last rail and the last platform: the gate's crown is to be seen).
    //   the floor       (far below the ways) a runner, and what a tailor's room has lying about.
    //
    // Everything is a picture under "RW hall": no collider, so the course - what is walked on, climbed, fallen from and
    // judged - is what it was. Where the course comes near, the dressing keeps back (RoyalWardrobeRules.Hall.cs: beside the
    // chests' lids, beside the terraces; the balcony out of a leap's reach; the chandeliers over the last rail's hub), and
    // the checks measure it (RoyalWardrobeValidation E10). The walls' dressing casts shadows; what hangs overhead does not
    // (the ways' light stays as it was). Its meshes are made once and shared (HallKit).
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            // The hall's dressing: its root, and under it a group a wall, the ceiling's and the floor's.
            public const string Hall = "RW hall", HallCeiling = "RW hall ceiling", HallThings = "RW hall floor things", HallChamber = "RW hall chamber", HallMaids = "RW hall maids";
            public static string HallWall(string side) => "RW hall wall " + side;
        }

        enum Opening { Alcove, Window, Mirror, Rose }

        // Heights of the walls' orders (the balcony's own is RoyalWardrobeRules.BalconyY).
        const float PierWide = 1.5f, PlinthTop = 1.3f, DoorTop = 5.6f, RobeTop = 10.5f, ShelfTall = .3f, TierTop = 14.6f, CapitalFoot = 14.2f,
                    FriezeFoot = 15.2f, CorniceFoot = 15.6f, RailOver = 1.1f;
        const float PilasterWide = 1.3f, SkinThick = .3f, ArchHalfMost = 2.6f, ArchCrown = 24.2f, UpperCapital = 24f, UpperFrieze = 24.8f,
                    UpperCornice = 25.6f, CoveFoot = 26.4f, CoveOut = .9f, CoveRadius = 3.6f;
        // How far a dark back stands proud of the wall behind it (never in its plane).
        const float DarkProud = .04f;

        static void Hall(CourseBuilder b)
        {
            var hall = b.Group(Names.Hall);
            var ceiling = b.Group(Names.HallCeiling, hall);
            var chamber = b.Group(Names.HallChamber, hall);
            SideWall(b.Group(Names.HallWall("W"), hall), ceiling, R.SideWest);
            SideWall(b.Group(Names.HallWall("E"), hall), ceiling, R.SideEast);
            foreach (int side in Sides) ChamberWalls(chamber, ceiling, side);
            SouthWall(b.Group(Names.HallWall("S"), hall), ceiling);
            NorthWall(b.Group(Names.HallWall("N"), hall), ceiling);
            Ceiling(ceiling);
            FloorThings(b.Group(Names.HallThings, hall));
            Maids(b.Group(Names.HallMaids, hall));
        }

        // One part of the dressing: a shared mesh stood at a place, turned `yaw` (a wall's parts look in from it along their
        // own z), in the two greys.
        static GameObject Set(Transform parent, string name, Mesh mesh, Vector3 at, float yaw, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { Grey, Deep };
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------------ the walls

        // A long wall of the nave: piers on the bays' lines from the south corner to the robe chamber's corner, and a bay
        // between each two.
        static void SideWall(Transform wall, Transform ceiling, int side)
        {
            float x = side * F(R.HallHalf), yaw = -side * 90f, south = F(R.WallThick), north = F(R.WideZ0);
            for (int bay = -2; bay <= R.WideBay; bay++)
            {
                float z = F(R.BayZ(bay)), deep = F(R.DressUnderBalcony(bay));
                bool flat = bay < 0;
                Set(wall, "RW hall pier", flat ? HallParts.StripMesh() : HallParts.PierMesh(deep), V(x, 0f, z), yaw);
                Set(wall, "RW hall pilaster", HallParts.UpperPierMesh(), V(x, 0f, z), yaw);
                if (bay > -2 && bay < R.WideBay) Set(ceiling, "RW hall rib", HallParts.RibMesh(), V(x, 0f, z), yaw, false);
                if (bay == R.WideBay) break;
                float z1 = F(R.BayZ(bay + 1)), mid = (z + z1) * .5f, wide = z1 - z;
                int turn = bay + 2 + (side > 0 ? 1 : 0);
                Set(wall, "RW hall wardrobe bay", flat ? HallParts.FlatMesh(wide - PierWide) : HallParts.InfillMesh(wide - PierWide, deep, turn % 2), V(x, 0f, mid), yaw);
                Set(wall, "RW hall balcony", HallParts.BalconyMesh(wide, true), V(x, 0f, mid), yaw);
                Set(wall, "RW hall upper bay", HallParts.UpperMesh(wide, turn % 2 == 0 ? Opening.Alcove : Opening.Window), V(x, 0f, mid), yaw);
                Set(ceiling, "RW hall bull's eye", HallParts.EyeMesh(), V(x, 0f, mid), yaw, false);
            }
            // Between the south corner pier's line and the south wall: the cornice and the entablature carry on.
            float corner = F(R.BayZ(-2));
            Set(wall, "RW hall balcony", HallParts.BalconyMesh(corner - south, false), V(x, 0f, (south + corner) * .5f), yaw);
            Set(wall, "RW hall entablature", HallParts.EntablatureMesh(corner - south), V(x, 0f, (south + corner) * .5f), yaw);
            Set(ceiling, "RW hall cove", HallParts.CoveMesh(north - south), V(x, 0f, (south + north) * .5f), yaw, false);
        }

        // The robe chamber's walls on one side (R1062): the wall that steps out from the nave's corner - one bay, looking
        // north -, and the chamber's long wall from there to the north corner, set out on the nave's own bay lines.
        static void ChamberWalls(Transform wall, Transform ceiling, int side)
        {
            float half = F(R.HallHalf), wide = F(R.WideHalf), turn = F(R.WideZ0), north = F(R.HallZ1 - R.WallThick), pier = F(R.PierHalf), deep = F(R.DressOut);
            // The step: a pier at either end, the bay between them, and the cornice carried on to the nave's own balcony.
            float post = half + pier, corner = wide - pier, mid = side * (post + corner) * .5f, span = corner - post;
            foreach (float at in new[] { post, corner })
            {
                Set(wall, "RW hall pier", HallParts.PierMesh(deep), V(side * at, 0f, turn), 0f);
                Set(wall, "RW hall pilaster", HallParts.UpperPierMesh(), V(side * at, 0f, turn), 0f);
            }
            Set(wall, "RW hall wardrobe bay", HallParts.InfillMesh(span - PierWide, deep, side > 0 ? 0 : 1), V(mid, 0f, turn), 0f);
            Set(wall, "RW hall balcony", HallParts.BalconyMesh(span, true), V(mid, 0f, turn), 0f);
            Set(wall, "RW hall upper bay", HallParts.UpperMesh(span, Opening.Window), V(mid, 0f, turn), 0f);
            Set(ceiling, "RW hall bull's eye", HallParts.EyeMesh(), V(mid, 0f, turn), 0f, false);
            float inner = half - F(R.BalconyDeep);
            Set(wall, "RW hall balcony", HallParts.BalconyMesh(post - inner, false), V(side * (inner + post) * .5f, 0f, turn), 0f);
            Set(wall, "RW hall entablature", HallParts.EntablatureMesh(pier), V(side * (half + pier * .5f), 0f, turn), 0f);
            Set(ceiling, "RW hall cove", HallParts.CoveMesh(wide - half), V(side * (half + wide) * .5f, 0f, turn), 0f, false);

            // The long wall.
            float x = side * wide, yaw = -side * 90f;
            for (int bay = R.WideBay; bay <= R.BayCount; bay++)
            {
                float z = ChamberZ(bay);
                Set(wall, "RW hall pier", HallParts.PierMesh(deep), V(x, 0f, z), yaw);
                Set(wall, "RW hall pilaster", HallParts.UpperPierMesh(), V(x, 0f, z), yaw);
                if (bay > R.WideBay && bay < R.BayCount) Set(ceiling, "RW hall rib", HallParts.RibMesh(), V(x, 0f, z), yaw, false);
                if (bay == R.BayCount) break;
                float z1 = ChamberZ(bay + 1), middle = (z + z1) * .5f, across = z1 - z;
                int kind = bay + 2 + (side > 0 ? 1 : 0);
                Set(wall, "RW hall wardrobe bay", HallParts.InfillMesh(across - PierWide, deep, kind % 2), V(x, 0f, middle), yaw);
                Set(wall, "RW hall balcony", HallParts.BalconyMesh(across, true), V(x, 0f, middle), yaw);
                Set(wall, "RW hall upper bay", HallParts.UpperMesh(across, kind % 2 == 0 ? Opening.Alcove : Opening.Window), V(x, 0f, middle), yaw);
                Set(ceiling, "RW hall bull's eye", HallParts.EyeMesh(), V(x, 0f, middle), yaw, false);
            }
            foreach (var (a, c) in new[] { (turn, ChamberZ(R.WideBay)), (ChamberZ(R.BayCount), north) })
            {
                Set(wall, "RW hall balcony", HallParts.BalconyMesh(c - a, false), V(x, 0f, (a + c) * .5f), yaw);
                Set(wall, "RW hall entablature", HallParts.EntablatureMesh(c - a), V(x, 0f, (a + c) * .5f), yaw);
            }
            Set(ceiling, "RW hall cove", HallParts.CoveMesh(north - turn), V(x, 0f, (turn + north) * .5f), yaw, false);
        }

        // The chamber's long walls' piers: on the nave's bay lines, but the first one in the corner.
        static float ChamberZ(int bay) => bay == R.WideBay ? F(R.WideZ0 + R.PierHalf) : F(R.BayZ(bay));

        // The south wall, the doorway in its middle: flat under the balcony (pawns come in along it).
        static void SouthWall(Transform wall, Transform ceiling)
        {
            float z = F(R.WallThick), half = F(R.HallHalf), corner = half - F(R.PierHalf), post = F(R.EntryHalf + R.PierHalf);
            foreach (int side in Sides)
            {
                foreach (float at in new[] { post, corner })
                {
                    Set(wall, "RW hall pier", HallParts.StripMesh(), V(side * at, 0f, z), 0f);
                    Set(wall, "RW hall pilaster", HallParts.UpperPierMesh(), V(side * at, 0f, z), 0f);
                }
                float mid = side * (post + corner) * .5f, wide = corner - post;
                Set(wall, "RW hall wardrobe bay", HallParts.FlatMesh(wide - PierWide), V(mid, 0f, z), 0f);
                Set(wall, "RW hall balcony", HallParts.BalconyMesh(wide, true), V(mid, 0f, z), 0f);
                Set(wall, "RW hall upper bay", HallParts.UpperMesh(wide, Opening.Window), V(mid, 0f, z), 0f);
                Set(ceiling, "RW hall bull's eye", HallParts.EyeMesh(), V(mid, 0f, z), 0f, false);
            }
            Set(wall, "RW hall entry head", HallParts.EntryHeadMesh(F(R.EntryHalf), F(R.EntryLintelY)), V(0f, 0f, z), 0f);
            Set(wall, "RW hall balcony", HallParts.BalconyMesh(post * 2f, true), V(0f, 0f, z), 0f);
            Set(wall, "RW hall upper bay", HallParts.UpperMesh(post * 2f, Opening.Rose), V(0f, 0f, z), 0f);
            Set(ceiling, "RW hall cove", HallParts.CoveMesh(half * 2f), V(0f, 0f, z), 0f, false);
        }

        // The north wall, the gate in it over the last platform: either side of the platform a wardrobe bay with the king's
        // robe before a glass over it, and beyond that one more with a window, to the chamber's corner; and the gate's own
        // dressing.
        static void NorthWall(Transform wall, Transform ceiling)
        {
            float z = F(R.HallZ1 - R.WallThick), half = F(R.WideHalf), corner = half - F(R.PierHalf), post = F(R.RestHalf) + 1f, between = (post + corner) * .5f, deep = F(R.DressOut);
            foreach (int side in Sides)
            {
                foreach (float at in new[] { post, between, corner })
                {
                    Set(wall, "RW hall pier", HallParts.PierMesh(deep), V(side * at, 0f, z), 180f);
                    Set(wall, "RW hall pilaster", HallParts.UpperPierMesh(), V(side * at, 0f, z), 180f);
                }
                float wide = between - post;
                for (int i = 0; i < 2; i++)
                {
                    float mid = side * (post + wide * (i + .5f));
                    Set(wall, "RW hall wardrobe bay", HallParts.InfillMesh(wide - PierWide, deep, (i + (side > 0 ? 1 : 0)) % 2), V(mid, 0f, z), 180f);
                    Set(wall, "RW hall balcony", HallParts.BalconyMesh(wide, true), V(mid, 0f, z), 180f);
                    Set(wall, "RW hall upper bay", HallParts.UpperMesh(wide, i == 0 ? Opening.Mirror : Opening.Window), V(mid, 0f, z), 180f);
                    Set(ceiling, "RW hall bull's eye", HallParts.EyeMesh(), V(mid, 0f, z), 180f, false);
                }
                // The cornice's return over the pier beside the platform.
                Set(wall, "RW hall balcony", HallParts.BalconyMesh(1f, false), V(side * (post - .5f), 0f, z), 180f);
            }
            Set(wall, "RW hall portal", HallParts.PortalMesh(post, F(R.GateWide) * .5f, F(R.GateTall)), V(0f, 0f, z), 180f);
            Set(ceiling, "RW hall gate crown", HallParts.GateCrownMesh(F(R.GateWide) * .5f, F(R.GateTall)), V(0f, 0f, z), 180f, false);
            Set(ceiling, "RW hall cove", HallParts.CoveMesh(half * 2f), V(0f, 0f, z), 180f, false);
        }

        // The flat of the ceiling between the coves: a beam across at every pier line, and bay by bay the beams along the
        // hall, the coffers, a rose and its chandelier - over the robe chamber as wide as the chamber, with a chandelier
        // either side as well; where the nave opens into the chamber, an arch from wall to wall.
        static void Ceiling(Transform ceiling)
        {
            float top = F(R.ShellTop), turn = F(R.WideZ0), inset = CoveOut + CoveRadius;
            float south = F(R.WallThick) + inset, north = F(R.HallZ1 - R.WallThick) - inset;
            for (int bay = -2; bay < R.BayCount; bay++)
            {
                bool chamber = bay >= R.WideBay;
                float flat = F(chamber ? R.WideHalf : R.HallHalf) - inset;
                float z0 = Mathf.Max(F(R.BayZ(bay)), south), z1 = Mathf.Min(F(R.BayZ(bay + 1)), north), mid = (z0 + z1) * .5f;
                bool whole = bay > -2 && bay < R.BayCount - 1;
                Set(ceiling, "RW hall ceiling bay", HallParts.CeilingMesh(z1 - z0, flat, whole), V(0f, top, mid), 0f, false);
                if (bay > -2 && bay != R.WideBay) Set(ceiling, "RW hall beam", HallParts.BeamMesh(flat), V(0f, top, F(R.BayZ(bay))), 0f, false);
                // No chandelier over the last rail and the last platform: from the doorway on, the gate's crown is seen under them.
                if (whole && bay < R.BayCount - 2) Set(ceiling, "RW hall chandelier", HallParts.ChandelierMesh(F(R.ChandelierDrop)), V(0f, top, mid), 0f, false);
                if (!chamber || !whole || (bay - R.WideBay) % 2 == 0) continue;
                foreach (int side in Sides)
                    Set(ceiling, "RW hall chandelier", HallParts.ChandelierMesh(F(R.ChandelierDrop)), V(side * (flat + 3.6f) * .5f, top, mid), 0f, false);
            }
            Set(ceiling, "RW hall chamber arch", HallParts.ArchMesh(F(R.HallHalf)), V(0f, top, turn), 0f, false);
        }

        // What lies on the hall's floor, far under the ways - a tailor's room and a dressing room's things, as big as the
        // ways' own (the shears, the chests): runners down the middle; between the lanes hat boxes, a pouf, folded cloth, a
        // cushion; under the shears a round settee, spools, a pincushion, buttons, a tape measure, bolts of cloth, a
        // thimble; and along the walls north of the landing a dress form, a screen, a tower of hat boxes, a glass or
        // trunks a bay. All in the floor's own deep grey, so the ways still stand out against what is under them. Where
        // pawns fall (between the lanes, under the shears, under the rails) nothing stands higher than the volume that
        // catches them (RoyalWardrobeRules.CatchY1); the tall things stand by the walls.
        static void FloorThings(Transform things)
        {
            float lanes0 = F(R.TopZ1) + .8f, lanes1 = F(R.LandZ0) - .6f, shears0 = F(R.LandZ1) + .7f, shears1 = F(R.TableZ0) - .7f;
            Set(things, "RW hall runner", HallParts.RunnerMesh(lanes1 - lanes0), V(0f, 0f, (lanes0 + lanes1) * .5f), 0f, false);
            Set(things, "RW hall runner", HallParts.RunnerMesh(shears1 - shears0), V(0f, 0f, (shears0 + shears1) * .5f), 0f, false);
            // Between the lanes.
            var low = new[] { (Thing.HatBoxes, -1.2f, 23f, 0f), (Thing.Pouf, 1.6f, 31f, 0f), (Thing.Folded, -1.5f, 39.5f, 12f), (Thing.Cushion, 1.7f, 47f, 20f), (Thing.HatBoxes, 1.2f, 55f, 180f) };
            foreach (var (kind, x, z, yaw) in low) Set(things, "RW hall floor thing", HallParts.ThingMesh(kind), V(x, 0f, z), yaw, false);
            // Under the shears.
            float mid = (shears0 + shears1) * .5f;
            var tailor = new[]
            {
                (Thing.Settee, 0f, mid, 0f), (Thing.Spool, -10.9f, shears0 + 3.3f, 180f), (Thing.SpoolLying, 10.2f, shears0 + 7.3f, 30f), (Thing.Pincushion, 9.4f, shears1 - 8.1f, 0f),
                (Thing.Buttons, -6.3f, shears1 - 6f, 0f), (Thing.Buttons, 6f, shears0 + 4.4f, 140f), (Thing.Tape, -9.5f, mid - 2.9f, 0f), (Thing.Bolts, -9.8f, shears1 - 3.6f, 0f),
                (Thing.Thimble, 6.4f, shears1 - 3f, 0f)
            };
            foreach (var (kind, x, z, yaw) in tailor) Set(things, "RW hall floor thing", HallParts.ThingMesh(kind), V(x, 0f, z), yaw, false);
            // Along the walls north of the landing: one a bay, by turns - in the robe chamber along its own walls, but where
            // a maid's stool stands.
            var tall = new[] { Thing.DressForm, Thing.Screen, Thing.HatTower, Thing.Glass, Thing.Trunks };
            foreach (int side in Sides)
                for (int bay = 0; bay < R.BayCount; bay++)
                {
                    if (R.BesideLids(bay)) continue;
                    float z = F(R.BayZ(bay) + R.BayDeep * .5), wall = F(bay >= R.WideBay ? R.WideHalf : R.HallHalf);
                    bool stool = false;
                    for (int rail = 0; rail < R.RailCount; rail++) stool |= R.MaidStool(rail) > 0 && Mathf.Abs(z - F(R.RailZ(rail))) < StoolHalf + 2.5f;
                    if (stool) continue;
                    Set(things, "RW hall floor thing", HallParts.ThingMesh(tall[(bay + (side > 0 ? 2 : 0)) % tall.Length]), V(side * (wall - 2f), 0f, z), -side * 90f, false);
                }
        }

        // The giant maids (R1062; the user, 12-14: "거대한 메이드 '폰'들이 향수를 뿌리면서 옷을 관리해주는 모습"): beside
        // each robe rail, east and west, a pawn as tall as the robes hang high, in a maid's dress, apron and cap, facing the
        // rail and holding her scent bottle up to the robes (the bottle itself is the course's: Perfume.cs) - those of the
        // second rail on a stool, for its robes go by a storey higher.
        static void Maids(Transform maids)
        {
            for (int rail = 0; rail < R.RailCount; rail++)
                foreach (int side in Sides)
                {
                    float stool = F(R.MaidStool(rail)), x = side * F(R.MaidX), z = F(R.RailZ(rail)), yaw = -side * 90f;
                    Set(maids, "RW hall maid", HallParts.MaidMesh(), V(x, stool, z), yaw);
                    if (stool > 0f) Set(maids, "RW hall maid stool", HallParts.StoolMesh(stool), V(x, 0f, z), yaw);
                }
        }

        const float StoolHalf = 4.6f;

        enum Thing { HatBoxes, Pouf, Folded, Cushion, Settee, Spool, SpoolLying, Pincushion, Buttons, Tape, Bolts, Thimble, DressForm, Screen, HatTower, Glass, Trunks }

        // ------------------------------------------------------------------ the parts

        // The hall's parts as shapes: each in its own frame - x along its wall, y up from the hall's floor, z out from the
        // wall's face into the hall - but the ceiling's (y 0 the ceiling) and the floor's things (standing on y 0).
        static class HallParts
        {
            public static Mesh PierMesh(float deep) => HallMesh(Key("pier", deep), s => Pier(s, deep));
            public static Mesh StripMesh() => HallMesh("strip", Strip);
            public static Mesh InfillMesh(float span, float deep, int turn) => HallMesh(Key("wardrobe bay", span, deep, turn), s => Infill(s, span, deep, turn));
            public static Mesh FlatMesh(float span) => HallMesh(Key("panelled bay", span), s => FlatBay(s, span));
            public static Mesh BalconyMesh(float wide, bool railed) => HallMesh(Key("balcony", wide, railed ? 1f : 0f), s => Balcony(s, wide, railed));
            public static Mesh UpperPierMesh() => HallMesh("pilaster", UpperPier);
            public static Mesh UpperMesh(float wide, Opening kind) => HallMesh(Key("upper bay", wide, (int)kind), s => UpperBay(s, wide, kind));
            public static Mesh EntablatureMesh(float wide) => HallMesh(Key("entablature", wide), s => Entablature(s, wide));
            public static Mesh EntryHeadMesh(float entry, float lintel) => HallMesh(Key("entry head", entry, lintel), s => EntryHead(s, entry, lintel));
            public static Mesh PortalMesh(float post, float gate, float tall) => HallMesh(Key("portal", post, gate, tall), s => Portal(s, post, gate, tall));
            public static Mesh GateCrownMesh(float gate, float tall) => HallMesh(Key("gate crown", gate, tall), s => GateCrown(s, gate, tall));
            public static Mesh CoveMesh(float wide) => HallMesh(Key("cove", wide), s => Cove(s, wide));
            public static Mesh EyeMesh() => HallMesh("bull's eye", Eye);
            public static Mesh RibMesh() => HallMesh("rib", Rib);
            public static Mesh BeamMesh(float flat) => HallMesh(Key("beam", flat), s => s.Box(V(-flat, -.32f, -.45f), V(flat, .05f, .45f)));
            public static Mesh CeilingMesh(float deep, float flat, bool whole) => HallMesh(Key("ceiling bay", deep, flat, whole ? 1f : 0f), s => CeilingBay(s, deep, flat, whole));
            public static Mesh ChandelierMesh(float drop) => HallMesh(Key("chandelier", drop), s => Chandelier(s, drop));
            public static Mesh RunnerMesh(float deep) => HallMesh(Key("runner", deep), s => Runner(s, deep));
            public static Mesh ThingMesh(Thing kind) => HallMesh(Key("floor thing", (int)kind), s => FloorThing(s, kind));
            public static Mesh MaidMesh() => HallMesh("maid", Maid);
            public static Mesh StoolMesh(float tall) => HallMesh(Key("maid stool", tall), s => Stool(s, tall));
            public static Mesh ArchMesh(float half) => HallMesh(Key("chamber arch", half), s => ChamberArch(s, half));

            // A box between two distances from the middle, on one side of it.
            static void Span(Sculpt s, int side, float x0, float x1, float y0, float y1, float z0, float z1) => s.Box(V(side * x0, y0, z0), V(side * x1, y1, z1));

            // ---------------------------------------------------------- the lower order: the wardrobes

            // A pier, `deep` out from the wall: its plinth, its shaft with the tiers' bands, its capital and the console
            // that carries the cornice.
            static void Pier(Sculpt s, float deep)
            {
                float h = PierWide * .5f;
                s.Box(V(-h - .15f, 0f, 0f), V(h + .15f, PlinthTop, deep + .15f));
                s.Box(V(-h, PlinthTop, 0f), V(h, CapitalFoot, deep));
                s.Box(V(-h + .3f, PlinthTop + .6f, deep), V(h - .3f, CapitalFoot - .6f, deep + .05f));
                float step = deep < .5f ? .5f : 1f;   // beside the chests' lids its bands and capital keep back
                foreach (float y in new[] { DoorTop, RobeTop }) s.Box(V(-h - .05f, y, 0f), V(h + .05f, y + ShelfTall, deep + .06f * step));
                Capital(s, h, CapitalFoot, FriezeFoot, deep, step);
                Corbel(s, TierTop, CorniceFoot + .4f, deep < .5f ? .75f : .95f, .5f);
            }

            // Beside the terraces: the pier as a flat strip.
            static void Strip(Sculpt s)
            {
                float h = PierWide * .5f, deep = F(R.DressFlat) - .04f;
                s.Box(V(-h - .05f, 0f, 0f), V(h + .05f, PlinthTop, deep + .04f));
                s.Box(V(-h, PlinthTop, 0f), V(h, CapitalFoot, deep));
                Capital(s, h, CapitalFoot, FriezeFoot, deep);
                Corbel(s, TierTop, CorniceFoot + .4f, .95f, .5f);
            }

            // A capital: three blocks, each standing out past the one under it (`step`: how far, of the full measure).
            static void Capital(Sculpt s, float half, float y0, float y1, float deep, float step = 1f)
            {
                float t = y1 - y0;
                s.Box(V(-half - .05f, y0, 0f), V(half + .05f, y0 + t * .25f, deep + .06f * step));
                s.Box(V(-half - .15f, y0 + t * .25f, 0f), V(half + .15f, y0 + t * .6f, deep + .14f * step));
                s.Box(V(-half - .25f, y0 + t * .6f, 0f), V(half + .25f, y1, deep + .22f * step));
            }

            // A console under a cornice: a scrolled bracket `wide`, from the wall out to `reach` under y1.
            static void Corbel(Sculpt s, float y0, float y1, float reach, float wide)
            {
                float t = y1 - y0;
                var outline = new[] { P(0f, y0), P(reach * .45f, y0), P(reach * .62f, y0 + t * .22f), P(reach * .78f, y0 + t * .58f), P(reach, y0 + t * .82f), P(reach, y1), P(0f, y1) };
                s.PushSide();
                s.Prism(outline, -wide * .5f, wide * .5f);
                s.Pop();
            }

            // A wardrobe between two piers, `span` wide and `deep`: a plinth, a cupboard of four doors, a rail of robes, and
            // over it more robes or hat boxes (by `turn`); the architrave on top.
            static void Infill(Sculpt s, float span, float deep, int turn)
            {
                float h = span * .5f, foot = deep * .6f + .05f, back = deep * .35f, y0 = PlinthTop + .12f;
                s.Box(V(-h, 0f, 0f), V(h, PlinthTop, foot));
                s.Box(V(-h, PlinthTop, 0f), V(h, y0, foot + .05f));
                s.Box(V(-h, y0, 0f), V(h, DoorTop, back));
                const int leaves = 4;
                float leaf = span / leaves;
                for (int i = 0; i < leaves; i++)
                {
                    float x0 = -h + leaf * i, x1 = x0 + leaf;
                    s.Box(V(x0 + .2f, y0 + .3f, back), V(x1 - .2f, DoorTop - .3f, back + .07f));
                    s.Box(V(x0 + .5f, y0 + .6f, back + .07f), V(x1 - .5f, DoorTop - .6f, back + .11f));
                    s.Ball(V(i % 2 == 0 ? x1 - .1f : x0 + .1f, (y0 + DoorTop) * .5f, back + .12f), V(.1f, .1f, .1f), 10, 6);
                }
                Shelf(s, h, DoorTop, deep);
                Compartment(s, h, DoorTop + ShelfTall, RobeTop, deep, turn, true);
                Shelf(s, h, RobeTop, deep);
                Compartment(s, h, RobeTop + ShelfTall, TierTop, deep, turn + 1, turn % 2 == 0);
                s.Box(V(-h, TierTop, 0f), V(h, FriezeFoot, deep * .8f));
                s.Box(V(-h, TierTop, 0f), V(h, TierTop + .15f, deep * .8f + .05f));
            }

            // A tier's edge: a band whose top slopes back to the wall (nothing to stand on).
            static void Shelf(Sculpt s, float half, float y, float deep)
            {
                float reach = Mathf.Min(deep * .75f, .45f);
                s.Box(V(-half, y, 0f), V(half, y + ShelfTall, reach));
                s.PushSide();
                s.Prism(new[] { P(0f, y + ShelfTall), P(reach, y + ShelfTall), P(0f, y + ShelfTall + reach) }, -half, half);
                s.Pop();
            }

            // One tier of a wardrobe: its dark back, and robes on a rail under a valance, or hat boxes and hats on shelves.
            static void Compartment(Sculpt s, float half, float y0, float y1, float deep, int turn, bool robes)
            {
                s.Dark(true);
                s.Quad(V(-half, y0, DarkProud), V(half, y0, DarkProud), V(half, y1, DarkProud), V(-half, y1, DarkProud), Vector3.forward);
                s.Dark(false);
                if (!robes)
                {
                    HatShelves(s, half, y0, y1, deep);
                    return;
                }
                float span = half * 2f, rodZ = Mathf.Max(deep * .55f, .19f), thick = Mathf.Min(deep * .5f, .3f), rodY = y1 - .45f;
                s.Rod(V(-half, rodY, rodZ), V(half, rodY, rodZ), .05f, 8);
                int count = span > 6f ? 4 : 3;
                float tall = Mathf.Min(rodY - .3f - y0 - .25f, 3.5f);
                for (int i = 0; i < count; i++)
                    Garment(s, (i + turn) % 3, V(-half + span * (i + .5f) / count, rodY - .3f - tall, rodZ), tall, thick, rodY);
                Valance(s, half, y1, deep);
            }

            // A scalloped valance along the top of a tier.
            static void Valance(Sculpt s, float half, float top, float deep)
            {
                int scallops = Mathf.Max(3, Mathf.RoundToInt(half * 2f / 1.25f));
                float wide = half * 2f / scallops;
                for (int i = 0; i < scallops; i++)
                {
                    float x0 = -half + wide * i;
                    var outline = new List<Vector2> { P(x0, top), P(x0, top - .14f) };
                    for (int k = 1; k < 6; k++)
                    {
                        float a = Mathf.PI * k / 6f;
                        outline.Add(P(x0 + wide * .5f - wide * .5f * Mathf.Cos(a), top - .14f - .26f * Mathf.Sin(a)));
                    }
                    outline.Add(P(x0 + wide, top - .14f));
                    outline.Add(P(x0 + wide, top));
                    s.Prism(outline, deep - .07f, deep - .01f);
                }
            }

            // A garment on its hanger, flat to the wall: `hem` the middle of its hem, `tall` to its shoulders, `thick` through;
            // its hook goes up to the rail at rodY. The robe rails' three: a cape, a gown, a uniform.
            static void Garment(Sculpt s, int kind, Vector3 hem, float tall, float thick, float rodY)
            {
                float k = tall / 3.2f;
                s.Push(hem, Quaternion.identity, V(k, k, thick / .3f));
                if (kind == 0) CapeShape(s);
                else if (kind == 1) GownShape(s);
                else CoatShape(s);
                foreach (int side in Sides) s.Block(V(side * .36f, 3.16f, 0f), V(.8f, .1f, .12f), Quaternion.Euler(0f, 0f, -side * 18f));
                s.Pop();
                s.Box(V(hem.x - .03f, hem.y + tall * .98f, hem.z - .03f), V(hem.x + .03f, rodY + .05f, hem.z + .03f));
            }

            // The three, 3.2 tall from the hem (y 0) and .3 thick, as the robe rails' (RoyalWardrobeBuilder.Robes.cs).
            static void CapeShape(Sculpt s)
            {
                s.Prism(new[] { P(-.34f, 3.12f), P(.34f, 3.12f), P(.62f, 2.82f), P(.8f, 1.7f), P(.8f, 0f), P(-.8f, 0f), P(-.8f, 1.7f), P(-.62f, 2.82f) }, -.12f, .12f);
                foreach (int side in Sides)
                {
                    s.Box(V(side * .36f - .05f, .4f, .12f), V(side * .36f + .05f, 2.6f, .16f));
                    s.Box(V(side * .6f - .05f, .4f, .12f), V(side * .6f + .05f, 2.2f, .16f));
                    s.Box(V(side * .13f - .09f, .4f, .12f), V(side * .13f + .09f, 2.67f, .2f));
                }
                s.Push(V(0f, 2.94f, .04f), Quaternion.Euler(0f, 0f, 90f));
                s.Lathe(new[] { P(0f, -.62f), P(.2f, -.62f), P(.23f, 0f), P(.2f, .62f), P(0f, .62f) }, 10);
                s.Pop();
                s.Box(V(-.85f, 0f, -.14f), V(.85f, .36f, .19f));
                s.Ball(V(0f, 2.64f, .2f), V(.12f, .12f, .1f), 8, 5);
            }

            static void GownShape(Sculpt s)
            {
                s.Prism(new[] { P(-.3f, 1.82f), P(.3f, 1.82f), P(.58f, 1.35f), P(.74f, .8f), P(.8f, 0f), P(-.8f, 0f), P(-.74f, .8f), P(-.58f, 1.35f) }, -.14f, .14f);
                s.Prism(new[] { P(-.28f, 1.75f), P(.28f, 1.75f), P(.46f, 2.5f), P(.36f, 2.98f), P(-.36f, 2.98f), P(-.46f, 2.5f) }, -.12f, .12f);
                s.Box(V(-.33f, 1.72f, -.17f), V(.33f, 1.88f, .17f));
                for (int i = 0; i < 3; i++) s.Box(V(-.83f + .06f * i, .03f + .5f * i, -.17f), V(.83f - .06f * i, .17f + .5f * i, .2f));
                foreach (int side in Sides)
                {
                    s.Ball(V(side * .6f, 2.7f, 0f), V(.28f, .28f, .2f), 10, 6);
                    s.Block(V(side * .72f, 2.1f, 0f), V(.2f, .9f, .22f), Quaternion.Euler(0f, 0f, side * 8f));
                    for (int i = 0; i < 2; i++)
                        s.Block(V(side * (.18f + .26f * i), .95f, .15f), V(.07f, 1.4f, .06f), Quaternion.Euler(0f, 0f, side * (4f + 8f * i)));
                }
                s.Ball(V(0f, 1.86f, .2f), V(.1f, .1f, .08f), 8, 5);
            }

            static void CoatShape(Sculpt s)
            {
                s.Prism(new[] { P(-.44f, 1.3f), P(.44f, 1.3f), P(.52f, 2.6f), P(.42f, 3f), P(-.42f, 3f), P(-.52f, 2.6f) }, -.13f, .13f);
                foreach (int side in Sides)
                {
                    s.Prism(new[] { P(side * .05f, 1.4f), P(side * .46f, 1.4f), P(side * .72f, 0f), P(side * .16f, 0f) }, -.12f, .12f);
                    s.Block(V(side * .67f, 2.02f, 0f), V(.25f, 1.65f, .28f), Quaternion.Euler(0f, 0f, side * 5f));
                    s.Block(V(side * .74f, 1.26f, 0f), V(.32f, .26f, .32f), Quaternion.Euler(0f, 0f, side * 5f));
                    s.Box(V(side * .6f - .21f, 2.89f, -.2f), V(side * .6f + .21f, 3.01f, .2f));
                    for (int i = 0; i < 4; i++) s.Ball(V(side * .16f, 1.6f + .3f * i, .15f), V(.06f, .06f, .05f), 6, 4);
                }
                s.Box(V(-.47f, 1.3f, -.17f), V(.47f, 1.46f, .17f));
                s.Block(V(0f, 2.15f, .02f), V(.18f, 1.75f, .3f), Quaternion.Euler(0f, 0f, 28f));
            }

            // A tier of hat boxes: three on its floor, and on a shelf across it two hats on their stands and a pile of linen.
            static void HatShelves(Sculpt s, float half, float y0, float y1, float deep)
            {
                float room = Mathf.Min(deep * .8f, .7f), mid = (y0 + y1) * .5f, span = half * 2f, zc = room * .5f + .03f, rz = room * .5f - .04f;
                float fit = Mathf.Clamp(span / 7.5f, .55f, 1f), up = mid + .06f;
                s.Box(V(-half, mid - .06f, 0f), V(half, up, room));
                HatBox(s, V(-span * .31f, y0, zc), .8f * fit, rz, 1.1f);
                HatBox(s, V(-span * .02f, y0, zc), fit, rz, .9f);
                HatBox(s, V(-span * .02f, y0 + .9f, zc), .6f * fit, rz * .8f, .5f);
                HatBox(s, V(span * .31f, y0, zc), .75f * fit, rz, 1.3f);
                HatOnStand(s, V(-span * .3f, up, zc), .62f * fit, rz, true);
                HatOnStand(s, V(span * .32f, up, zc), .72f * fit, rz, false);
                for (int i = 0; i < 5; i++)
                    s.Box(V(-.7f * fit + .04f * (i % 2), up + .17f * i, .05f), V(.7f * fit - .05f * (i % 3), up + .17f * i + .14f, room - .06f - .02f * i));
            }

            // A round box, flattened to the wall: `foot` under its middle, rx along the wall and rz out from it.
            static void HatBox(Sculpt s, Vector3 foot, float rx, float rz, float tall)
            {
                float lid = tall - .16f;
                s.Push(foot, Quaternion.identity, V(rx, 1f, rz));
                s.Lathe(new[] { P(0f, 0f), P(1f, 0f), P(1f, 0f), P(1f, lid), P(1f, lid), P(1.06f, lid), P(1.06f, lid), P(1.06f, tall), P(1.06f, tall), P(0f, tall) }, 20);
                s.Pop();
                s.Box(V(foot.x - .05f, foot.y, foot.z + rz), V(foot.x + .05f, foot.y + lid, foot.z + rz + .02f));
            }

            static void HatOnStand(Sculpt s, Vector3 foot, float rx, float rz, bool high)
            {
                s.Push(foot, Quaternion.identity, V(rx, 1f, rz));
                s.Lathe(new[] { P(0f, 0f), P(.45f, 0f), P(.45f, .06f), P(.1f, .12f), P(.07f, .6f), P(.3f, .72f), P(.34f, .95f), P(.2f, 1.08f) }, 14);
                if (high) s.Lathe(new[] { P(.2f, 1f), P(.95f, 1f), P(1f, 1.03f), P(.95f, 1.07f), P(.42f, 1.1f), P(.4f, 1.62f), P(.4f, 1.62f), P(0f, 1.64f) }, 18);
                else s.Lathe(new[] { P(.2f, .98f), P(1f, .98f), P(1.02f, 1.02f), P(.9f, 1.1f), P(.5f, 1.14f), P(.46f, 1.34f), P(.3f, 1.46f), P(0f, 1.5f) }, 18);
                s.Pop();
            }

            // Beside the terraces and on the south wall: the wall panelled flat (nothing stands out more than
            // RoyalWardrobeRules.DressFlat under DressFlatTop), with a candle bracket high in its top panel.
            static void FlatBay(Sculpt s, float span)
            {
                float h = span * .5f;
                s.Box(V(-h, 0f, 0f), V(h, PlinthTop, .06f));
                s.Box(V(-h, PlinthTop, 0f), V(h, PlinthTop + .12f, .1f));
                foreach (float y in new[] { DoorTop, RobeTop }) s.Box(V(-h, y, 0f), V(h, y + ShelfTall, .08f));
                WallPanel(s, 0f, h - .5f, PlinthTop + .5f, DoorTop - .35f);
                WallPanel(s, 0f, h - .5f, DoorTop + ShelfTall + .35f, RobeTop - .35f);
                WallPanel(s, 0f, h - .5f, RobeTop + ShelfTall + .35f, TierTop - .3f);
                s.Box(V(-h, TierTop, 0f), V(h, FriezeFoot, .1f));
                Sconce(s, V(0f, 12.5f, 0f));
            }

            // A panel: a moulding round a raised field.
            static void WallPanel(Sculpt s, float x, float half, float y0, float y1)
            {
                const float m = .14f, proud = .05f;
                s.Box(V(x - half, y0, 0f), V(x + half, y0 + m, proud));
                s.Box(V(x - half, y1 - m, 0f), V(x + half, y1, proud));
                s.Box(V(x - half, y0 + m, 0f), V(x - half + m, y1 - m, proud));
                s.Box(V(x + half - m, y0 + m, 0f), V(x + half, y1 - m, proud));
                s.Box(V(x - half + .45f, y0 + .45f, 0f), V(x + half - .45f, y1 - .45f, .03f));
            }

            // A candle bracket on the wall: a plate, and two arms with a candle each.
            static void Sconce(Sculpt s, Vector3 at)
            {
                s.Push(at);
                s.Push(Vector3.zero, Quaternion.identity, V(1f, 1.5f, 1f));
                s.Arc(0f, 0f, 0f, .32f, 0f, 360f, 0f, .06f, 20);
                s.Pop();
                s.Ball(V(0f, -.1f, .1f), V(.12f, .12f, .1f), 8, 5);
                foreach (int side in Sides)
                {
                    Vector3 cup = V(side * .55f, .02f, .45f);
                    s.Tube(Curve(new[] { V(0f, -.1f, .12f), V(side * .2f, -.3f, .3f), V(side * .45f, -.3f, .42f), V(side * .55f, -.12f, .45f), cup }, 3), .035f, 6);
                    s.Push(cup);
                    s.Lathe(new[] { P(0f, -.04f), P(.12f, -.01f), P(.15f, .05f), P(.06f, .07f), P(.045f, .1f), P(.045f, .1f), P(.045f, .4f), P(0f, .44f) }, 8);
                    s.Pop();
                }
                s.Pop();
            }

            // The doorway's surround on the south wall's inside, flat, and over it a panel with the game's crown.
            static void EntryHead(Sculpt s, float entry, float lintel)
            {
                s.Box(V(-entry, lintel, 0f), V(entry, lintel + .6f, .12f));
                s.Prism(new[] { P(-.5f, lintel - .15f), P(.5f, lintel - .15f), P(.7f, lintel + .9f), P(-.7f, lintel + .9f) }, .12f, .3f);
                WallPanel(s, 0f, entry - 1f, lintel + 1.5f, TierTop - .3f);
                var crown = new Vector2[ChessFight.Game.LastSceneArt.CrownOutline.Length];
                for (int i = 0; i < crown.Length; i++) crown[i] = ChessFight.Game.LastSceneArt.CrownOutline[i] * 4.6f + P(0f, (lintel + 1.5f + TierTop - .3f) * .5f);
                s.Prism(crown, .03f, .16f);
                s.Box(V(-entry, TierTop, 0f), V(entry, FriezeFoot, .1f));
            }

            // ---------------------------------------------------------- the balcony

            // The frieze and the cornice stepping out to the balcony's floor, and (railed) the balustrade between the
            // posts that stand on the bays' lines.
            static void Balcony(Sculpt s, float wide, bool railed)
            {
                float h = wide * .5f, edge = F(R.BalconyDeep), top = F(R.BalconyY);
                s.Box(V(-h, FriezeFoot, 0f), V(h, CorniceFoot, .4f));
                s.Box(V(-h, CorniceFoot, 0f), V(h, CorniceFoot + .4f, .6f));
                s.Box(V(-h, CorniceFoot + .4f, 0f), V(h, CorniceFoot + .8f, .95f));
                s.Box(V(-h, CorniceFoot + .8f, 0f), V(h, top, edge));
                int dentils = Mathf.Max(1, Mathf.RoundToInt(wide / .5f));
                for (int i = 0; i < dentils; i++)
                {
                    float x = -h + wide * (i + .5f) / dentils;
                    s.Box(V(x - .12f, CorniceFoot + .16f, .6f), V(x + .12f, CorniceFoot + .4f, .8f));
                }
                if (!railed) return;
                float x0 = -h + .3f, x1 = h - .3f;
                s.Box(V(x0, top, edge - .3f), V(x1, top + .12f, edge - .02f));
                s.Box(V(x0, top + RailOver - .18f, edge - .34f), V(x1, top + RailOver, edge + .02f));
                int count = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / .55f));
                for (int i = 0; i < count; i++)
                {
                    s.Push(V(x0 + (x1 - x0) * (i + .5f) / count, top + .12f, edge - .16f));
                    s.Lathe(Baluster, 6);
                    s.Pop();
                }
            }

            static readonly Vector2[] Baluster =
            {
                new Vector2(.09f, 0f), new Vector2(.09f, .06f), new Vector2(.06f, .1f), new Vector2(.12f, .34f), new Vector2(.065f, .6f), new Vector2(.09f, .72f),
                new Vector2(.09f, .8f)
            };

            // ---------------------------------------------------------- the upper order

            // On a bay's line over the balcony: the balustrade's post with its urn, and the pilaster behind it.
            static void UpperPier(Sculpt s)
            {
                float edge = F(R.BalconyDeep), y = F(R.BalconyY), h = PilasterWide * .5f;
                s.Box(V(-.3f, y, edge - .36f), V(.3f, y + RailOver, edge + .04f));
                s.Box(V(-.36f, y + RailOver, edge - .42f), V(.36f, y + RailOver + .12f, edge + .1f));
                s.Push(V(0f, y + RailOver + .12f, edge - .16f));
                s.Lathe(new[] { P(0f, 0f), P(.16f, 0f), P(.16f, .05f), P(.08f, .1f), P(.2f, .3f), P(.24f, .45f), P(.2f, .6f), P(.07f, .7f), P(.1f, .76f), P(0f, .9f) }, 12);
                s.Pop();
                s.Box(V(-h - .1f, y, 0f), V(h + .1f, y + .5f, .5f));
                s.Box(V(-h, y + .5f, 0f), V(h, UpperCapital, .4f));
                s.Box(V(-h + .25f, y + .9f, .4f), V(h - .25f, UpperCapital - .4f, .44f));
                Capital(s, h, UpperCapital, UpperFrieze, .4f);
            }

            // The upper order's entablature: architrave, frieze, and a cornice on blocks, up to the cove's foot.
            static void Entablature(Sculpt s, float wide)
            {
                float h = wide * .5f;
                s.Box(V(-h, UpperFrieze, 0f), V(h, UpperFrieze + .4f, .45f));
                s.Box(V(-h, UpperFrieze + .4f, 0f), V(h, UpperCornice, .4f));
                s.Box(V(-h, UpperCornice, 0f), V(h, UpperCornice + .4f, .65f));
                s.Box(V(-h, UpperCornice + .4f, 0f), V(h, CoveFoot, .95f));
                int blocks = Mathf.Max(1, Mathf.RoundToInt(wide / .8f));
                for (int i = 0; i < blocks; i++)
                {
                    float x = -h + wide * (i + .5f) / blocks;
                    s.Box(V(x - .15f, UpperCornice + .12f, .65f), V(x + .15f, UpperCornice + .4f, .9f));
                }
            }

            // A bay of the upper order between two pilasters: the wall's skin with an arch in it and what the arch holds.
            static void UpperBay(Sculpt s, float wide, Opening kind)
            {
                float hs = (wide - PilasterWide) * .5f, y = F(R.BalconyY);
                Entablature(s, wide);
                if (kind == Opening.Rose)
                {
                    Rose(s, hs, y);
                    return;
                }
                float half = Mathf.Min(ArchHalfMost, hs - .8f), spring = ArchCrown - half, sill = kind == Opening.Window ? y + 1.5f : y;
                s.ArchWall(-hs, hs, y, UpperFrieze, 0f, half, sill, spring, 0f, SkinThick, 16);
                s.Dark(true);
                s.Quad(V(-half, sill, DarkProud), V(half, sill, DarkProud), V(half, ArchCrown, DarkProud), V(-half, ArchCrown, DarkProud), Vector3.forward);
                s.Dark(false);
                // The archivolt, its jambs and imposts, the keystone.
                s.Arc(0f, spring, half, half + .38f, 0f, 180f, SkinThick, SkinThick + .12f, 16);
                foreach (int side in Sides)
                {
                    Span(s, side, half, half + .38f, sill, spring, SkinThick, SkinThick + .12f);
                    Span(s, side, half - .1f, half + .5f, spring - .12f, spring + .12f, SkinThick, SkinThick + .2f);
                }
                s.Prism(new[] { P(-.28f, ArchCrown - .1f), P(.28f, ArchCrown - .1f), P(.4f, ArchCrown + .56f), P(-.4f, ArchCrown + .56f) }, SkinThick, SkinThick + .26f);
                if (kind == Opening.Alcove) Alcove(s, half, spring, y);
                else if (kind == Opening.Window) WindowBars(s, half, spring, sill, y);
                else Glass(s, half, spring, y);
            }

            // An alcove: its curtains drawn back to either side, pleats fanned out in the arch's head over the pole, swags
            // under it, and a gown on a dress form between the curtains.
            static void Alcove(Sculpt s, float half, float spring, float floor)
            {
                s.Rod(V(-half + .02f, spring - .06f, .2f), V(half - .02f, spring - .06f, .2f), .06f, 8);
                float inner = .28f, outer = half - .06f;
                s.Sheet(28, 3, (u, v) =>
                {
                    float a = Mathf.PI * u, r = Mathf.Lerp(inner, outer, v);
                    return V(r * Mathf.Cos(a), spring + r * Mathf.Sin(a), .08f + .05f * (1f + Mathf.Cos(Mathf.PI * 28f * u)) * (.35f + .65f * v));
                }, Vector3.forward);
                s.Ball(V(0f, spring + .06f, .2f), V(.3f, .3f, .14f), 12, 6);
                foreach (int side in Sides)
                {
                    Drape(s, side * (half - .04f), side * half * .12f, spring - .06f, floor + 2.3f, floor + .05f, .07f, .5f, .8f);
                    s.Ball(V(side * (half - .08f), floor + 2.36f, .3f), V(.1f, .1f, .1f), 8, 5);
                }
                for (int i = 0; i < 3; i++) Swag(s, -half + half * 2f * i / 3f, -half + half * 2f * (i + 1) / 3f, spring - .1f, .7f, .26f);
                for (int i = 0; i <= 3; i++)
                    s.Ball(V(Mathf.Clamp(-half + half * 2f * i / 3f, -half + .12f, half - .12f), spring - .08f, .42f), V(.16f, .16f, .1f), 10, 5);
                Mannequin(s, V(0f, floor, .56f), 1.25f, .42f, false);
            }

            // A curtain drawn aside: it hangs from `top` between its outer edge and xInner, is gathered `gathered` wide at its
            // tie and hangs `hung` wide under it, its folds out from z.
            static void Drape(Sculpt s, float xOuter, float xInner, float top, float tie, float bottom, float z, float gathered, float hung)
            {
                float toward = Mathf.Sign(xInner - xOuter), full = Mathf.Abs(xInner - xOuter), at = (top - tie) / (top - bottom);
                const int folds = 5;
                s.Sheet(folds * 2, 16, (u, v) =>
                {
                    float wide = v < at ? Mathf.Lerp(full, gathered, Mathf.Pow(v / at, 1.6f)) : Mathf.Lerp(gathered, hung, (v - at) / (1f - at));
                    float fold = .5f - .5f * Mathf.Cos(Mathf.PI * 2f * folds * u), pinch = Mathf.Exp(-Mathf.Pow((v - at) / .05f, 2f));
                    return V(xOuter + toward * wide * u, Mathf.Lerp(top, bottom, v), z + .14f * fold * (1f - .6f * pinch) + .05f * pinch);
                }, Vector3.forward);
                float mid = xOuter + toward * gathered * .5f;
                s.Box(V(mid - gathered * .5f - .03f, tie - .08f, z), V(mid + gathered * .5f + .03f, tie + .08f, z + .22f));
            }

            // A swag: cloth hung between two points, sagging in the middle.
            static void Swag(Sculpt s, float x0, float x1, float top, float drop, float z)
            {
                s.Sheet(10, 6, (u, v) =>
                {
                    float bow = 1f - (2f * u - 1f) * (2f * u - 1f);
                    return V(Mathf.Lerp(x0, x1, u), top - v * (.1f + drop * bow),
                             z + .04f + .16f * bow * Mathf.Sin(Mathf.PI * (.15f + .7f * v)) + .025f * Mathf.Cos(Mathf.PI * 6f * v));
                }, Vector3.forward);
            }

            // A dress form on its stand wearing a gown - or the king's robe and crown: `foot` on the floor, `depth` how far its
            // skirt reaches out from its middle (it is flattened to stand between a wall and a balustrade).
            static void Mannequin(Sculpt s, Vector3 foot, float scale, float depth, bool king)
            {
                float hem = king ? .95f : .7f, flat = Mathf.Min(1f, depth / (hem * scale));
                s.Push(foot, Quaternion.identity, V(scale, scale, scale * flat));
                s.Lathe(new[] { P(0f, 0f), P(.42f, 0f), P(.42f, .06f), P(.12f, .14f), P(.06f, .3f) }, 14);
                s.Skirt(48, 8, (u, v) =>
                {
                    float a = Mathf.PI * 2f * u, r = Mathf.Lerp(hem, .22f, Mathf.Pow(v, king ? .8f : 1.35f)) * (1f + .06f * Mathf.Cos(a * 12f) * (1f - v));
                    return V(r * Mathf.Cos(a), Mathf.Lerp(.2f, 2f, v), r * Mathf.Sin(a));
                });
                s.Lathe(new[] { P(hem + .01f, .2f), P(hem + .05f, .24f), P(hem + .05f, .4f), P(hem - .02f, .44f) }, 24);
                s.Lathe(new[] { P(.2f, 1.96f), P(.25f, 2.02f), P(.27f, 2.2f), P(.35f, 2.55f), P(.37f, 2.8f), P(.31f, 2.98f), P(.15f, 3.08f), P(.1f, 3.18f), P(.12f, 3.25f), P(0f, 3.3f) }, 16);
                if (king)
                {
                    s.Lathe(new[] { P(.3f, 2.84f), P(.5f, 2.86f), P(.56f, 3f), P(.46f, 3.12f), P(.26f, 3.1f) }, 18);
                    s.Push(V(0f, 3.34f, 0f), Quaternion.identity, V(.3f, .3f, .3f / flat));
                    CrownShape(s);
                    s.Pop();
                }
                else
                {
                    s.Ball(V(0f, 3.4f, 0f), V(.09f, .09f, .09f), 8, 5);
                    foreach (int side in Sides) s.Ball(V(side * .44f, 2.72f, 0f), V(.2f, .22f, .2f), 10, 6);
                    s.Ball(V(0f, 2.02f, .26f), V(.12f, .1f, .08f), 8, 5);
                }
                s.Pop();
            }

            // A crown standing on y 0, its band 1 in radius: the band, the cap in it, eight fleurons, four arches to the orb
            // and the cross.
            static void CrownShape(Sculpt s)
            {
                s.Lathe(new[] { P(.92f, 0f), P(1.04f, 0f), P(1.04f, 0f), P(1.04f, .12f), P(1f, .16f), P(1f, .4f), P(1.04f, .44f), P(1.04f, .52f), P(1.04f, .52f), P(.92f, .52f), P(.92f, .52f), P(.92f, 0f) }, 28);
                s.Lathe(new[] { P(.9f, .3f), P(.8f, .8f), P(.5f, 1.12f), P(0f, 1.22f) }, 20);
                for (int i = 0; i < 8; i++)
                {
                    float tall = i % 2 == 0 ? .62f : .38f;
                    s.Push(Vector3.zero, Quaternion.Euler(0f, 45f * i, 0f));
                    s.Prism(new[] { P(-.2f, .5f), P(.2f, .5f), P(.3f, .5f + tall * .55f), P(0f, .5f + tall), P(-.3f, .5f + tall * .55f) }, .95f, 1.05f);
                    s.Ball(V(0f, .5f + tall + .08f, 1f), V(.1f, .1f, .1f), 8, 5);
                    s.Pop();
                }
                for (int i = 0; i < 4; i++)
                {
                    var path = new List<Vector3>();
                    for (int k = 0; k <= 8; k++)
                    {
                        float a = Mathf.PI * .5f * k / 8f;
                        path.Add(Quaternion.Euler(0f, 90f * i, 0f) * V(0f, .9f + .75f * Mathf.Sin(a), Mathf.Cos(a)));
                    }
                    s.Tube(path, .07f, 6);
                }
                s.Ball(V(0f, 1.82f, 0f), V(.2f, .2f, .2f), 12, 8);
                s.Box(V(-.04f, 2f, -.04f), V(.04f, 2.34f, .04f));
                s.Box(V(-.14f, 2.16f, -.04f), V(.14f, 2.24f, .04f));
            }

            // A tall window: its sill and the panel under it, its bars, and a bench before it on the balcony.
            static void WindowBars(Sculpt s, float half, float spring, float sill, float floor)
            {
                s.Box(V(-half - .3f, sill - .22f, SkinThick), V(half + .3f, sill, SkinThick + .3f));
                s.Box(V(-half + .3f, floor + .35f, SkinThick), V(half - .3f, sill - .45f, SkinThick + .06f));
                float z0 = DarkProud + .02f, z1 = .18f, ring = half * .45f;
                foreach (int side in Sides) Span(s, side, half / 3f - .07f, half / 3f + .07f, sill, spring, z0, z1);
                for (int i = 1; i <= 3; i++)
                {
                    float y = Mathf.Lerp(sill, spring, i / 3f);
                    s.Box(V(-half, y - .07f, z0 + .01f), V(half, y + .07f, z1 + .01f));
                }
                s.Arc(0f, spring, ring - .06f, ring + .06f, 0f, 180f, z0, z1, 12);
                for (int i = 1; i < 4; i++)
                {
                    s.Push(V(0f, spring, 0f), Quaternion.Euler(0f, 0f, 45f * i));
                    s.Box(V(ring, -.06f, z0 - .01f), V(half, .06f, z1 - .01f));
                    s.Pop();
                }
                float edge = F(R.BalconyDeep);
                s.Box(V(-1.7f, floor, .42f), V(1.7f, floor + .42f, edge - .38f));
                s.Ball(V(0f, floor + .46f, (edge + .04f) * .5f), V(1.66f, .15f, (edge - .84f) * .5f), 14, 6);
                foreach (int side in Sides)
                {
                    s.Push(V(side * 1.5f, floor + .68f, .44f), Quaternion.Euler(90f, 0f, 0f));
                    s.Lathe(new[] { P(0f, 0f), P(.17f, 0f), P(.19f, .08f), P(.19f, edge - .92f), P(.17f, edge - .84f), P(0f, edge - .84f) }, 10);
                    s.Pop();
                }
            }

            // A tall glass in its frame, and the king's robe on a dress form before it.
            static void Glass(Sculpt s, float half, float spring, float floor)
            {
                float z0 = DarkProud + .02f;
                s.Arc(0f, spring, half - .2f, half, 0f, 180f, z0, .2f, 16);
                foreach (int side in Sides) Span(s, side, half - .2f, half, floor, spring, z0, .2f);
                s.Box(V(-half + .2f, floor, z0), V(half - .2f, floor + .2f, .2f));
                Mannequin(s, V(0f, floor, .56f), 1.3f, .42f, true);
            }

            // The south wall's middle: a rose window, a gown on a dress form either side of it.
            static void Rose(Sculpt s, float hs, float floor)
            {
                float cy = floor + 4.1f, r = 3.3f, z = SkinThick;
                s.Box(V(-hs, floor, 0f), V(hs, UpperFrieze, z));
                s.Dark(true);
                s.Arc(0f, cy, 0f, r, 0f, 360f, z, z + .03f, 36);
                s.Dark(false);
                s.Arc(0f, cy, r, r + .45f, 0f, 360f, z, z + .3f, 36);
                s.Arc(0f, cy, .75f, .95f, 0f, 360f, z + .03f, z + .2f, 20);
                s.Arc(0f, cy, r * .62f - .06f, r * .62f + .06f, 0f, 360f, z + .03f, z + .17f, 30);
                for (int i = 0; i < 12; i++)
                {
                    s.Push(V(0f, cy, 0f), Quaternion.Euler(0f, 0f, 30f * i));
                    s.Box(V(.95f, -.07f, z + .03f), V(r, .07f, z + .15f));
                    s.Pop();
                }
                foreach (int side in Sides) Mannequin(s, V(side * (r + 1.3f), floor, .62f), 1.25f, .36f, false);
            }

            // ---------------------------------------------------------- the gate

            // Round the gate (its opening is the shell's): the entablature over it; either side a jamb pilaster and an outer
            // one with a panel and an oval glass between them; a console under the hood; and a curtain drawn back. Under
            // the height a pawn reaches on the platform nothing but the curtains stands out more than a hand: they are
            // cloth, and are walked through as the wardrobes' hanging robes are.
            static void Portal(Sculpt s, float post, float gate, float tall)
            {
                float y = F(R.BalconyY), top = y + tall, x1 = post - PilasterWide * .5f;
                Entablature(s, post * 2f);
                foreach (int side in Sides)
                {
                    Span(s, side, gate + .1f, x1, y, UpperFrieze, 0f, .12f);
                    Span(s, side, gate + .1f, gate + 1f, y, top, .12f, .22f);
                    Span(s, side, gate, gate + 1.1f, y, y + .5f, .12f, .25f);
                    Span(s, side, x1 - 1f, x1 - .1f, y, UpperCapital, .12f, .22f);
                    float mid = (gate + 2.4f + x1 - 1f) * .5f;
                    Span(s, side, mid - .95f, mid + .95f, y + .4f, y + 2.2f, .12f, .17f);
                    s.Push(V(side * mid, y + 4.9f, 0f), Quaternion.identity, V(.92f, 1.45f, 1f));
                    s.Arc(0f, 0f, .85f, 1.05f, 0f, 360f, .12f, .3f, 28);
                    s.Dark(true);
                    s.Arc(0f, 0f, 0f, .85f, 0f, 360f, .12f, .15f, 28);
                    s.Dark(false);
                    s.Pop();
                    s.Ball(V(side * mid, y + 6.6f, .26f), V(.3f, .2f, .12f), 10, 5);
                    s.Push(V(side * (gate + .55f), 0f, 0f));
                    Corbel(s, top - 2.2f, top + .1f, 1.8f, .5f);
                    s.Pop();
                    Drape(s, side * (gate + 2.4f), side * (gate + .05f), top + .05f, y + 3.4f, y + .05f, .26f, .65f, 1.05f);
                    s.Ball(V(side * (gate + 2.42f), y + 3.46f, .52f), V(.12f, .12f, .12f), 8, 5);
                }
            }

            // Over the gate: a hood, and the crown on it.
            static void GateCrown(Sculpt s, float gate, float tall)
            {
                float foot = F(R.BalconyY) + tall + .1f;
                s.Push(V(0f, foot, 0f), Quaternion.identity, V(gate + 1.2f, 1f, 2.5f));
                s.Lathe(new[] { P(0f, 0f), P(1f, 0f), P(1f, 0f), P(1f, .3f), P(1f, .3f), P(1.05f, .3f), P(1.05f, .3f), P(1.05f, .6f), P(1.05f, .6f), P(0f, .6f) }, 24, 0f, 180f);
                s.Pop();
                s.Push(V(0f, foot + .6f, 1.4f), Quaternion.identity, V(1.15f, 1.15f, 1.15f));
                CrownShape(s);
                s.Pop();
            }

            // ---------------------------------------------------------- the ceiling

            // The cove along a wall: a quarter round from the entablature up to the ceiling's flat.
            static void Cove(Sculpt s, float wide)
            {
                float h = wide * .5f;
                s.Sheet(1, 10, (u, v) =>
                {
                    float a = Mathf.PI * .5f * v;
                    return V(Mathf.Lerp(-h, h, u), CoveFoot + CoveRadius * Mathf.Sin(a), CoveOut + CoveRadius * (1f - Mathf.Cos(a)));
                }, V(0f, -1f, 1f));
            }

            // A bull's eye in the cove, half way up it: a round frame, its dark glass and its bars.
            static void Eye(Sculpt s)
            {
                float a = Mathf.PI * .25f;
                s.Push(V(0f, CoveFoot + CoveRadius * Mathf.Sin(a), CoveOut + CoveRadius * (1f - Mathf.Cos(a))), Quaternion.FromToRotation(Vector3.up, V(0f, -Mathf.Sin(a), Mathf.Cos(a))));
                s.Lathe(new[] { P(1.25f, -.3f), P(1.25f, .34f), P(1.25f, .34f), P(1f, .34f), P(1f, .34f), P(1f, .16f) }, 24);
                s.Dark(true);
                s.Lathe(new[] { P(1f, .16f), P(0f, .16f) }, 24);
                s.Dark(false);
                s.Box(V(-1f, .17f, -.05f), V(1f, .25f, .05f));
                s.Box(V(-.05f, .17f, -1f), V(.05f, .26f, 1f));
                s.Pop();
            }

            // A rib over the cove on a bay's line.
            static void Rib(Sculpt s)
            {
                s.PushSide();
                s.Arc(CoveOut + CoveRadius, CoveFoot, CoveRadius - .28f, CoveRadius + .05f, 90f, 180f, -.45f, .45f, 10);
                s.Pop();
            }

            // The ceiling's flat over a bay (y 0 the ceiling, x across the hall, z along it): beams along the hall, and -
            // a whole bay - the coffers' frames and the rose.
            static void CeilingBay(Sculpt s, float deep, float flat, bool whole)
            {
                float h = deep * .5f;
                const float inner = 3.6f;
                foreach (int side in Sides)
                {
                    Span(s, side, flat - .3f, flat + .3f, -.3f, .05f, -h, h);
                    Span(s, side, inner - .2f, inner + .2f, -.22f, .05f, -h, h);
                    if (whole) Coffer(s, side * (inner + flat) * .5f, (flat - inner) * .5f - .75f, h - 1f);
                }
                if (!whole) return;
                Coffer(s, 0f, inner - .75f, h - 1f);
                s.Lathe(new[] { P(0f, -.5f), P(.22f, -.47f), P(.34f, -.32f), P(.85f, -.22f), P(1.05f, -.13f), P(1.55f, -.1f), P(1.7f, .02f) }, 28);
            }

            static void Coffer(Sculpt s, float x, float halfX, float halfZ)
            {
                const float m = .16f;
                s.Box(V(x - halfX, -.1f, -halfZ), V(x + halfX, .05f, -halfZ + m));
                s.Box(V(x - halfX, -.1f, halfZ - m), V(x + halfX, .05f, halfZ));
                s.Box(V(x - halfX, -.1f, -halfZ + m), V(x - halfX + m, .05f, halfZ - m));
                s.Box(V(x + halfX - m, -.1f, -halfZ + m), V(x + halfX, .05f, halfZ - m));
            }

            // A chandelier hanging `drop` from the ceiling (y 0): its rod and turned stem, two rings of arms with their
            // candles, and garlands from candle to candle.
            static void Chandelier(Sculpt s, float drop)
            {
                s.Push(Vector3.zero, Quaternion.identity, V(1f, drop / 5.2f, 1f));
                s.Lathe(new[]
                {
                    P(0f, -5.2f), P(.12f, -5.1f), P(.2f, -4.95f), P(.1f, -4.8f), P(.16f, -4.7f), P(.55f, -4.55f), P(.75f, -4.3f), P(.6f, -4.05f), P(.3f, -3.95f),
                    P(.2f, -3.7f), P(.26f, -3.4f), P(.5f, -3.25f), P(.56f, -3.1f), P(.3f, -2.95f), P(.16f, -2.7f), P(.2f, -2.4f), P(.38f, -2.25f), P(.42f, -2.1f),
                    P(.2f, -1.95f), P(.1f, -1.6f), P(.16f, -1.4f), P(.3f, -1.3f), P(.3f, -1.2f), P(.06f, -1.15f), P(.05f, -.7f), P(.1f, -.66f), P(.05f, -.62f),
                    P(.05f, -.1f), P(.16f, -.05f), P(.16f, .02f)
                }, 16);
                Arms(s, 8, 0f, new[] { V(.6f, -4.3f, 0f), V(1f, -4.55f, 0f), V(1.5f, -4.6f, 0f), V(1.9f, -4.4f, 0f), V(2.1f, -4.05f, 0f), V(2.1f, -3.9f, 0f) });
                Arms(s, 8, 22.5f, new[] { V(.5f, -3.1f, 0f), V(.8f, -3.3f, 0f), V(1.15f, -3.3f, 0f), V(1.4f, -3.1f, 0f), V(1.45f, -2.85f, 0f), V(1.45f, -2.75f, 0f) });
                for (int i = 0; i < 8; i++)
                {
                    Vector3 a = Quaternion.Euler(0f, 45f * i, 0f) * V(2.1f, -3.98f, 0f), c = Quaternion.Euler(0f, 45f * (i + 1), 0f) * V(2.1f, -3.98f, 0f);
                    var path = new List<Vector3>();
                    for (int k = 0; k <= 6; k++)
                    {
                        float u = k / 6f;
                        path.Add(Vector3.Lerp(a, c, u) + Vector3.down * (.42f * (1f - (2f * u - 1f) * (2f * u - 1f))));
                    }
                    s.Tube(path, .035f, 5);
                }
                s.Pop();
            }

            // A ring of `count` arms, each along `line` (in its own plane, out along x) with a candle in a cup at its end.
            static void Arms(Sculpt s, int count, float turn, Vector3[] line)
            {
                for (int i = 0; i < count; i++)
                {
                    s.Push(Vector3.zero, Quaternion.Euler(0f, turn + 360f * i / count, 0f));
                    s.Tube(Curve(line, 2), .06f, 5);
                    s.Push(line[line.Length - 1]);
                    s.Lathe(new[] { P(0f, -.06f), P(.2f, -.02f), P(.26f, .08f), P(.1f, .1f), P(.08f, .16f), P(.07f, .16f), P(.07f, .62f), P(0f, .68f) }, 8);
                    s.Pop();
                    s.Pop();
                }
            }

            // ---------------------------------------------------------- the robe chamber (R1062)

            // Where the nave opens into the robe chamber (y 0 the ceiling, x across): a beam from wall to wall as deep as the
            // nave's cove, a moulding along its foot, and a keystone.
            static void ChamberArch(Sculpt s, float half)
            {
                float foot = CoveFoot - F(R.ShellTop);
                s.Box(V(-half, foot, -.5f), V(half, .05f, .5f));
                s.Box(V(-half, foot - .3f, -.65f), V(half, foot, .65f));
                s.Box(V(-half, foot - .5f, -.55f), V(half, foot - .3f, .55f));
                s.Prism(new[] { P(-.7f, foot - .9f), P(.7f, foot - .9f), P(1f, foot + 1.4f), P(-1f, foot + 1.4f) }, -.8f, .8f);
            }

            // A giant maid: a pawn MaidTall tall standing on y 0 and looking along z - its bell of a body in a dark dress,
            // a white apron tied in a bow behind, a collar, cuffs and a frilled cap, its feet under its hem - with both arms
            // up before its face: its left hand under the scent bottle, its right on the bulb (the bottle hangs
            // RoyalWardrobeRules.NozzleX from the hall's middle, level with NozzleY: Perfume.cs).
            static void Maid(Sculpt s)
            {
                float tall = F(R.MaidTall);
                s.Push(Vector3.zero, Quaternion.identity, Vector3.one * tall);
                // The body's outline (radius, height) from its hem up to its neck, as a pawn's.
                var body = new[] { P(.252f, .075f), P(.252f, .11f), P(.226f, .15f), P(.19f, .22f), P(.16f, .3f), P(.138f, .38f), P(.124f, .45f), P(.118f, .5f) };
                float Out(float y)
                {
                    for (int i = 1; i < body.Length; i++)
                        if (y <= body[i].y) return Mathf.Lerp(body[i - 1].x, body[i].x, Mathf.InverseLerp(body[i - 1].y, body[i].y, y));
                    return body[body.Length - 1].x;
                }

                s.Dark(true);
                foreach (int side in Sides) s.Ball(V(side * .105f, .045f, .04f), V(.082f, .046f, .108f), 12, 6);
                // The dress, in soft folds toward its hem.
                s.Skirt(48, 10, (u, v) =>
                {
                    float a = Mathf.PI * 2f * u, y = Mathf.Lerp(.075f, .5f, v), r = Out(y) * (1f + .022f * Mathf.Cos(a * 12f) * (1f - v) * (1f - v));
                    return V(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
                });
                s.Lathe(new[] { P(0f, .062f), P(.24f, .062f), P(.256f, .075f) }, 32);
                s.Lathe(new[] { P(.118f, .5f), P(0f, .5f) }, 24);
                s.Dark(false);
                // The petticoat's frill under the hem.
                s.Lathe(new[] { P(.2f, .05f), P(.262f, .05f), P(.268f, .066f), P(.25f, .082f) }, 32);

                // The apron: down the front of the dress, a frill along its edge, its band round the waist, its bow behind.
                const float apron = 42f * Mathf.Deg2Rad, proud = .007f;
                s.Sheet(10, 8, (u, v) =>
                {
                    float a = Mathf.PI * .5f + Mathf.Lerp(-apron, apron, u), y = Mathf.Lerp(.47f, .135f, v), r = Out(y) * 1.012f + proud;
                    return V(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
                }, Vector3.forward);
                var edge = new List<Vector3>();
                for (int i = 0; i <= 14; i++)
                {
                    float u = i / 14f, a = Mathf.PI * .5f + Mathf.Lerp(-apron, apron, u), r = Out(.13f) * 1.012f + proud + .004f;
                    edge.Add(V(r * Mathf.Cos(a), .13f + .006f * Mathf.Cos(u * Mathf.PI * 14f), r * Mathf.Sin(a)));
                }
                s.Tube(edge, .012f, 6);
                foreach (int side in Sides)
                {
                    var hem = new List<Vector3>();
                    float a = Mathf.PI * .5f + side * apron;
                    for (int i = 0; i <= 6; i++)
                    {
                        float y = Mathf.Lerp(.47f, .13f, i / 6f), r = Out(y) * 1.012f + proud + .004f;
                        hem.Add(V(r * Mathf.Cos(a), y, r * Mathf.Sin(a)));
                    }
                    s.Tube(hem, .009f, 5);
                }
                s.Lathe(new[] { P(.122f, .452f), P(.134f, .456f), P(.132f, .484f), P(.12f, .49f) }, 28);
                foreach (int side in Sides)
                {
                    s.Push(V(side * .062f, .472f, -.142f), Quaternion.Euler(0f, 0f, side * 14f));
                    s.Ball(Vector3.zero, V(.058f, .04f, .022f), 10, 6);
                    s.Pop();
                    s.Block(V(side * .03f, .39f, -.16f), V(.04f, .14f, .012f), Quaternion.Euler(10f, 0f, side * 9f));
                }
                s.Ball(V(0f, .472f, -.15f), V(.024f, .024f, .022f), 8, 5);

                // The collar and the head.
                s.Lathe(new[] { P(.1f, .494f), P(.142f, .5f), P(.152f, .526f), P(.142f, .556f), P(.1f, .566f) }, 28);
                Vector3 head = V(0f, .78f, 0f);
                const float skull = .2f;
                s.Ball(head, Vector3.one * skull, 28, 16);
                s.Dark(true);
                foreach (int side in Sides)
                {
                    Vector3 way = Quaternion.Euler(4f, side * 20f, 0f) * Vector3.forward;
                    s.Push(head + way * (skull - .004f), Quaternion.LookRotation(way));
                    s.Ball(Vector3.zero, V(.022f, .034f, .012f), 10, 6);
                    s.Pop();
                }
                s.Dark(false);
                // The cap: a band over the head from ear to ear with a frill standing on it, and a bow at its back.
                var band = new List<Vector3>();
                for (int i = 0; i <= 16; i++)
                {
                    float a = Mathf.Lerp(-78f, 78f, i / 16f) * Mathf.Deg2Rad;
                    Vector3 on = V(Mathf.Sin(a), Mathf.Cos(a), 0f);
                    band.Add(head + Quaternion.Euler(14f, 0f, 0f) * on * (skull + .006f));
                    if (i == 16) break;
                    float b = Mathf.Lerp(-78f, 78f, (i + .5f) / 16f) * Mathf.Deg2Rad;
                    Vector3 up = Quaternion.Euler(14f, 0f, 0f) * V(Mathf.Sin(b), Mathf.Cos(b), 0f);
                    s.Push(head + up * (skull + .028f), Quaternion.LookRotation(Quaternion.Euler(14f, 0f, 0f) * Vector3.forward, up));
                    s.Ball(Vector3.zero, V(.021f, .03f, .012f), 8, 5);
                    s.Pop();
                }
                s.Tube(band, .014f, 6);
                foreach (int side in Sides)
                {
                    s.Push(head + V(side * .04f, .12f, -.168f), Quaternion.Euler(-34f, 0f, side * 18f));
                    s.Ball(Vector3.zero, V(.04f, .028f, .016f), 8, 5);
                    s.Pop();
                }

                // The arms: a puffed shoulder, a sleeve, a cuff and the hand. In the frame's own measure (the bottle's places
                // are metres).
                float back = F(R.MaidX - R.NozzleX), grip = F(R.NozzleY(0));
                Vector3 bottleFoot = V(0f, grip - 2.95f, back - 1.6f) / tall, bulb = (V(0f, grip, back) + BulbAt) / tall;
                Arm(s, V(-.128f, .478f, .03f), bottleFoot + V(-.012f, -.05f, 0f));
                Arm(s, V(.128f, .478f, .03f), bulb + V(.012f, -.03f, -.05f));
                s.Pop();
            }

            static void Arm(Sculpt s, Vector3 shoulder, Vector3 hand)
            {
                Vector3 way = (hand - shoulder).normalized, wrist = hand - way * .06f;
                s.Dark(true);
                s.Ball(shoulder, Vector3.one * .052f, 10, 6);
                s.Tube(new[] { shoulder, Vector3.Lerp(shoulder, wrist, .5f) + V(0f, -.012f, 0f), wrist }, .04f, 10);
                s.Dark(false);
                s.Tube(new[] { wrist - way * .028f, wrist + way * .006f }, .047f, 10);
                s.Ball(hand, Vector3.one * .068f, 14, 8);
            }

            // What the second rail's maids stand on, `tall` high: a footstool on four turned legs, a cushion on its top.
            static void Stool(Sculpt s, float tall)
            {
                float half = StoolHalf, seat = tall - .9f;
                s.Dark(true);
                s.Box(V(-half, seat, -half), V(half, tall - .45f, half));
                s.Box(V(-half + .5f, seat - .7f, -half + .5f), V(half - .5f, seat, half - .5f));
                foreach (int x in Sides)
                    foreach (int z in Sides)
                    {
                        s.Push(V(x * (half - .9f), 0f, z * (half - .9f)));
                        s.Lathe(new[] { P(0f, 0f), P(.5f, 0f), P(.62f, .25f), P(.4f, .55f), P(.34f, seat * .35f), P(.56f, seat * .5f), P(.34f, seat * .65f), P(.42f, seat - .9f), P(.6f, seat - .7f), P(0f, seat - .7f) }, 12);
                        s.Pop();
                    }
                foreach (int side in Sides)
                {
                    s.Box(V(-half + .9f, seat * .28f, side * (half - .9f) - .18f), V(half - .9f, seat * .28f + .36f, side * (half - .9f) + .18f));
                    s.Box(V(side * (half - .9f) - .18f, seat * .28f, -half + .9f), V(side * (half - .9f) + .18f, seat * .28f + .36f, half - .9f));
                }
                // The cushion, buttoned in its middle.
                s.Sheet(8, 8, (u, v) =>
                {
                    float x = Mathf.Lerp(-1f, 1f, u), z = Mathf.Lerp(-1f, 1f, v), lift = (1f - x * x * x * x) * (1f - z * z * z * z);
                    return V(x * (half - .15f), tall - .45f + .45f * lift, z * (half - .15f));
                }, Vector3.up);
                s.Dark(false);
            }

            // ---------------------------------------------------------- the floor's things (standing on y 0, in the deep grey)

            // A runner along the hall, `deep` long: its border, a medallion every few metres, a fringe at either end.
            static void Runner(Sculpt s, float deep)
            {
                const float half = 3.2f;
                float h = deep * .5f;
                s.Dark(true);
                s.Box(V(-half, 0f, -h), V(half, .04f, h));
                foreach (int side in Sides)
                {
                    Span(s, side, half - .65f, half - .4f, .04f, .07f, -h + .4f, h - .4f);
                    s.Box(V(-half + .65f, .04f, side * (h - .4f)), V(half - .65f, .07f, side * (h - .65f)));
                    for (float x = -half + .14f; x < half; x += .28f) s.Box(V(x - .05f, 0f, side * h), V(x + .05f, .03f, side * (h + .35f)));
                }
                int medallions = Mathf.Max(1, Mathf.RoundToInt(deep / 8f));
                for (int i = 0; i < medallions; i++)
                {
                    s.Push(V(0f, 0f, -h + deep * (i + .5f) / medallions), Quaternion.Euler(90f, 0f, 0f));
                    s.Arc(0f, 0f, 1.25f, 1.5f, 0f, 360f, -.07f, -.04f, 28);
                    s.Arc(0f, 0f, 0f, .45f, 0f, 360f, -.07f, -.04f, 16);
                    s.Pop();
                }
            }

            static void FloorThing(Sculpt s, Thing kind)
            {
                s.Dark(true);
                switch (kind)
                {
                    case Thing.HatBoxes:
                        HatBox(s, Vector3.zero, 1.3f, 1.3f, .9f);
                        HatBox(s, V(2.2f, 0f, .7f), 1f, 1f, .75f);
                        s.Push(V(-1.5f, .62f, -.3f), Quaternion.Euler(0f, 0f, 62f));
                        s.Lathe(new[] { P(0f, 0f), P(1.36f, 0f), P(1.36f, 0f), P(1.36f, .14f), P(1.36f, .14f), P(0f, .14f) }, 24);
                        s.Pop();
                        break;
                    case Thing.Pouf:
                        s.Lathe(new[] { P(0f, 0f), P(1.3f, 0f), P(1.4f, .12f), P(1.4f, .6f), P(1.25f, .82f), P(.6f, .9f), P(0f, .9f) }, 28);
                        s.Ball(V(0f, .9f, 0f), V(.14f, .07f, .14f), 10, 5);
                        break;
                    case Thing.Folded:
                        for (int i = 0; i < 5; i++) s.Block(V(.05f * (i % 2), .14f + .29f * i, 0f), V(3f - .1f * i, .27f, 2.2f - .08f * i), Quaternion.Euler(0f, i % 2 == 0 ? 3f : -4f, 0f));
                        s.Box(V(-1.45f, 1.45f, -.12f), V(1.45f, 1.5f, .12f));
                        s.Box(V(-.12f, 1.45f, -1.05f), V(.12f, 1.51f, 1.05f));
                        foreach (int side in Sides) s.Ball(V(side * .26f, 1.58f, 0f), V(.26f, .12f, .16f), 10, 5);
                        break;
                    case Thing.Cushion:
                        s.Ball(V(0f, .46f, 0f), V(1.6f, .46f, 1.6f), 20, 8);
                        foreach (int x in Sides)
                            foreach (int z in Sides)
                            {
                                s.Push(V(x * 1.2f, .3f, z * 1.2f));
                                s.Lathe(new[] { P(0f, -.28f), P(.1f, -.26f), P(.12f, -.05f), P(.05f, .02f), P(.1f, .1f), P(0f, .16f) }, 8);
                                s.Pop();
                            }
                        break;
                    case Thing.Settee:
                        s.Lathe(new[] { P(0f, 0f), P(2.9f, 0f), P(3f, .15f), P(3f, .75f), P(2.85f, 1f), P(2.2f, 1.15f), P(1.2f, 1.2f), P(.9f, 1.25f), P(.7f, 1.7f), P(.35f, 1.95f), P(0f, 2f) }, 40);
                        for (int i = 0; i < 12; i++) s.Ball(Quaternion.Euler(0f, 30f * i, 0f) * V(2.3f, 1.14f, 0f), V(.13f, .06f, .13f), 8, 4);
                        break;
                    case Thing.Spool:
                        Spool(s, true);
                        break;
                    case Thing.SpoolLying:
                        s.Push(V(0f, 1f, 0f), Quaternion.Euler(0f, 0f, 90f), V(.9f, .9f, .9f));
                        Spool(s, false);
                        s.Pop();
                        break;
                    case Thing.Pincushion:
                        s.Lathe(new[] { P(0f, 0f), P(1.7f, 0f), P(1.75f, .1f), P(1.75f, .3f), P(1.6f, .3f), P(1.75f, .6f), P(1.6f, 1f), P(1.1f, 1.3f), P(.5f, 1.42f), P(0f, 1.45f) }, 32);
                        for (int i = 0; i < 9; i++)
                        {
                            float rise = (i < 5 ? 58f : 32f) * Mathf.Deg2Rad, round = (i < 5 ? 72f * i : 36f + 90f * i) * Mathf.Deg2Rad;
                            var d = V(Mathf.Cos(rise) * Mathf.Cos(round), Mathf.Sin(rise), Mathf.Cos(rise) * Mathf.Sin(round));
                            Vector3 from = V(0f, .45f, 0f) + d * 1.05f, to = from + d * .6f;
                            s.Rod(from, to, .04f, 6);
                            s.Ball(to, V(.13f, .13f, .13f), 8, 5);
                        }
                        break;
                    case Thing.Buttons:
                        Button(s, Vector3.zero, .9f, Quaternion.identity);
                        Button(s, V(1.9f, 0f, .9f), .7f, Quaternion.identity);
                        Button(s, V(-1.25f, .3f, 1.1f), .8f, Quaternion.Euler(0f, 30f, 24f));
                        break;
                    case Thing.Tape:
                        s.Lathe(new[] { P(0f, 0f), P(.9f, 0f), P(.9f, 0f), P(.9f, .5f), P(.9f, .5f), P(.78f, .5f), P(.78f, .46f), P(.6f, .46f), P(.6f, .5f), P(.45f, .5f), P(.45f, .46f), P(.3f, .46f), P(.3f, .5f), P(0f, .5f) }, 28);
                        s.Sheet(48, 1, (u, v) =>
                        {
                            float along = u * 9f, bend = 1.3f * Mathf.Sin(along * .8f), slope = 1.3f * .8f * Mathf.Cos(along * .8f);
                            Vector3 across = V(-slope, 0f, 1f).normalized;
                            return V(.85f + along, .03f + .02f * Mathf.Sin(along * 2.1f), bend) + across * ((v - .5f) * .5f);
                        }, Vector3.up);
                        break;
                    case Thing.Bolts:
                        foreach (var (x, y) in new[] { (-.6f, .54f), (.6f, .54f), (0f, 1.41f) })
                        {
                            s.Push(V(x, y, 0f), Quaternion.Euler(90f, 0f, 0f));
                            s.Lathe(new[] { P(0f, -3.4f), P(.12f, -3.4f), P(.12f, -3.25f), P(.53f, -3.25f), P(.53f, -3.25f), P(.53f, 3.25f), P(.53f, 3.25f), P(.12f, 3.25f), P(.12f, 3.4f), P(0f, 3.4f) }, 20);
                            s.Pop();
                        }
                        s.Sheet(10, 14, (u, v) => V(1.1f + 5f * v, .04f + .1f * Mathf.Sin(v * 9f) * (1f - v) + .03f * Mathf.Sin(u * 7f + v * 3f) * v, Mathf.Lerp(-3.1f, 3.1f, u) + .25f * v * Mathf.Sin(u * 5f)), Vector3.up);
                        break;
                    case Thing.Thimble:
                        s.Lathe(new[] { P(.85f, 0f), P(.92f, .05f), P(.9f, .14f), P(.84f, .16f), P(.8f, .7f), P(.72f, 1.15f), P(.55f, 1.38f), P(.25f, 1.48f), P(0f, 1.5f) }, 24);
                        break;
                    case Thing.DressForm:
                        Mannequin(s, Vector3.zero, 1.4f, 9f, false);
                        break;
                    case Thing.Screen:
                        for (int i = 0; i < 3; i++)
                        {
                            var outline = new List<Vector2> { P(-.72f, 0f), P(.72f, 0f), P(.72f, 3.5f) };
                            for (int k = 1; k < 8; k++)
                            {
                                float a = Mathf.PI * k / 8f;
                                outline.Add(P(.72f * Mathf.Cos(a), 3.5f + .72f * Mathf.Sin(a)));
                            }
                            outline.Add(P(-.72f, 3.5f));
                            s.Push(V((i - 1) * 1.32f, 0f, i == 1 ? .3f : 0f), Quaternion.Euler(0f, i == 0 ? 24f : i == 2 ? -24f : 0f, 0f));
                            s.Prism(outline, -.04f, .04f);
                            s.Box(V(-.5f, .3f, .04f), V(.5f, 1.5f, .07f));
                            s.Box(V(-.5f, 1.8f, .04f), V(.5f, 3.4f, .07f));
                            s.Pop();
                        }
                        break;
                    case Thing.HatTower:
                        float foot = 0f;
                        for (int i = 0; i < 5; i++)
                        {
                            float tall = .95f - .08f * i, r = 1.15f - .14f * i;
                            HatBox(s, V(.06f * (i % 2 == 0 ? 1 : -1), foot, 0f), r, r, tall);
                            foot += tall;
                        }
                        s.Push(V(0f, foot - 1f, 0f), Quaternion.identity, V(.7f, 1f, .7f));
                        s.Lathe(new[] { P(.2f, .98f), P(1f, .98f), P(1.02f, 1.02f), P(.9f, 1.1f), P(.5f, 1.14f), P(.46f, 1.34f), P(.3f, 1.46f), P(0f, 1.5f) }, 18);
                        s.Pop();
                        break;
                    case Thing.Glass:
                        s.Push(V(0f, 2.6f, 0f), Quaternion.Euler(-8f, 0f, 0f), V(1f, 1.55f, 1f));
                        s.Arc(0f, 0f, 1f, 1.18f, 0f, 360f, -.07f, .07f, 32);
                        s.Arc(0f, 0f, 0f, 1f, 0f, 360f, -.02f, .02f, 32);
                        s.Pop();
                        foreach (int side in Sides)
                        {
                            s.Rod(V(side * 1.32f, 0f, 0f), V(side * 1.32f, 3.1f, 0f), .07f, 8);
                            s.Ball(V(side * 1.32f, 3.2f, 0f), V(.14f, .14f, .14f), 8, 5);
                            s.Ball(V(side * 1.2f, 2.6f, 0f), V(.12f, .12f, .12f), 8, 5);
                            s.Box(V(side * 1.32f - .08f, 0f, -.75f), V(side * 1.32f + .08f, .14f, .75f));
                        }
                        s.Box(V(-1.32f, .3f, -.05f), V(1.32f, .42f, .05f));
                        break;
                    case Thing.Trunks:
                        Trunk(s);
                        s.Push(V(.2f, 1.75f, 0f), Quaternion.Euler(0f, 18f, 0f), V(.72f, .72f, .72f));
                        Trunk(s);
                        s.Pop();
                        break;
                }
            }

            // A spool of thread standing on a flange (and, standing, a needle stuck in it).
            static void Spool(Sculpt s, bool needle)
            {
                s.Lathe(new[]
                {
                    P(0f, 0f), P(1.1f, 0f), P(1.1f, 0f), P(1.1f, .14f), P(1.1f, .14f), P(.85f, .14f), P(.85f, .14f), P(.92f, .5f), P(.95f, .95f), P(.92f, 1.4f), P(.85f, 1.76f),
                    P(.85f, 1.76f), P(1.1f, 1.76f), P(1.1f, 1.76f), P(1.1f, 1.9f), P(1.1f, 1.9f), P(.25f, 1.9f), P(.25f, 1.9f), P(.25f, 1.6f), P(.25f, 1.6f), P(0f, 1.6f)
                }, 28);
                if (!needle) return;
                Vector3 from = V(.55f, 1.5f, .2f), to = V(1.5f, 3.5f, .5f);
                s.Tube(new[] { from, Vector3.Lerp(from, to, .5f), to }, .05f, 6, u => .35f + .65f * u);
            }

            // A button lying on the floor: a rim, a sunk middle, and the stitches across it.
            static void Button(Sculpt s, Vector3 at, float r, Quaternion turn)
            {
                s.Push(at, turn);
                s.Lathe(new[] { P(0f, 0f), P(r, 0f), P(r, 0f), P(r, .16f), P(r, .16f), P(r - .14f, .16f), P(r - .2f, .1f), P(0f, .1f) }, 24);
                s.Box(V(-.28f, .1f, -.03f), V(.28f, .13f, .03f));
                s.Box(V(-.03f, .1f, -.28f), V(.03f, .135f, .28f));
                s.Pop();
            }

            // A trunk with a round lid, long along x: its body and lid, two straps and the lock.
            static void Trunk(Sculpt s)
            {
                var side = new[] { P(-.95f, 0f), P(.95f, 0f), P(.95f, 1.1f), P(.8f, 1.45f), P(.4f, 1.68f), P(0f, 1.75f), P(-.4f, 1.68f), P(-.8f, 1.45f), P(-.95f, 1.1f) };
                var strap = new Vector2[side.Length];
                for (int i = 0; i < side.Length; i++) strap[i] = new Vector2(side[i].x * 1.04f, side[i].y * 1.03f);
                s.PushSide();
                s.Prism(side, -1.6f, 1.6f);
                foreach (int at in Sides) s.Prism(strap, at * .9f - .12f, at * .9f + .12f);
                s.Pop();
                s.Box(V(-.2f, .8f, .95f), V(.2f, 1.2f, 1.02f));
            }
        }
    }
}
