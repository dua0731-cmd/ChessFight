using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Beat climb of the royal vault (spec v6 4, E) and the body the roof stands on: the vault block - solid from
    // VaultBlockBottom up under the roof's apron and walk, NoClimb but for its one climbable face - and that face over the
    // climb landing (CP3): a chest of drawers, ClimbRows rows by ClimbFiles files of cells, every cell a drawer that punches
    // out at its own random times (V13), with a NoClimb cheek on each end. R929 (the user: "모든 칸이 랜덤하게 튀어나오도록 ...
    // 세로로 총 7열"): the face is the Rules' grid of 35 drawers from FaceFoot to FaceTop (the roof), no fixed plates. The
    // floors on the block (the apron, the walk) and the gauntlet on it are the Roof partial's; the face's cell and file lamps
    // are ClimbCues', at the end of this file.
    public static partial class RoyalVaultBuilder
    {
        static void Climb(CourseBuilder b, Transform section)
        {
            VaultBlockBody(b);
            ClimbFace(b);
            FaceCheeks(b);
        }

        // ------------------------------------------------------------------ the vault block

        // R928 (v6 4): the block under the roof's floors, NoClimb, from VaultBlockBottom (the deep vault's piers below it are
        // pictures) up to the floors' undersides: one piece x ApronX0..ApronX1 under the apron (z ApronZ0..ApronZ1), one x
        // RoofWalkX0..RoofWalkX1 under the walk (on to RoofZ1), both named Names.VaultBlock. The floors themselves are the Roof
        // partial's SlabDeep slabs on it (Names.Apron, Names.RoofWalk), NoClimb too, so every side of the block is NoClimb from
        // VaultBlockBottom to Roof: its south face behind the climb face's drawers (their NoClimb bodies reach into it), its
        // sides over the pit and under the gauntlet's devices (which stand on plinths of their own), and its north face over
        // the terrace - a plain wall Roof - Terrace tall under the walk's open end, between the terrace's south rails.
        static void VaultBlockBody(CourseBuilder b)
        {
            float bottom = F(R.VaultBlockBottom), top = F(R.Roof) - SlabDeep;
            Block(b, Names.VaultBlock, F(R.ApronX0), F(R.ApronX1), bottom, top, F(R.ApronZ0), F(R.ApronZ1));
            Block(b, Names.VaultBlock, F(R.RoofWalkX0), F(R.RoofWalkX1), bottom, top, F(R.ApronZ1), F(R.RoofZ1));
        }

        // ------------------------------------------------------------------ the climb face (V13)

        // R929: the only climbable surface (D2) is the drawers' fronts - "Climb ..." parts with no NoClimbSurface on them or
        // above them (Content has none) - in front of the vault block's NoClimb south face: cell (f, r) for file f (0 the west,
        // x ClimbFileX(f) and ClimbFileWide wide) and row r (0 at FaceFoot, ClimbCellY0(r)..ClimbCellY1(r)), the fronts side by
        // side and one over another with no gap, across FaceX0..FaceX1 and from FaceFoot to FaceTop. Nothing NoClimb stands in
        // front of any of them, so the climber's rays meet them first; the top-out lands on the apron.
        static void ClimbFace(CourseBuilder b)
        {
            for (int f = 0; f < R.ClimbFiles; f++)
                for (int r = 0; r < R.ClimbRows; r++) ClimbDrawer(b, f, r);
        }

        // R929: cell (f, r)'s drawer - a VaultMover root (Names.ClimbDrawer) on its front's middle (in, the front's face at
        // ClimbFaceFrontZ) sliding ClimbDrawerTravel toward -z by ClimbCellOut. It carries the climbable front
        // (Names.ClimbDrawerFront, ClimbFileWide by the cell's height by ClimbPlate), the NoClimb body behind it
        // (Names.ClimbDrawerBody, ClimbDrawerBodyDeep deep, reaching into the vault block; no CourseFloor: out, only
        // ClimbDrawerTravel of its top shows, too shallow to top out on), its handle (a picture, Names.ClimbDrawerHandle), its
        // lamp (ClimbCues) and its punch: a box from the front's back to ClimbPunchReach in front of it over the front's width and
        // the cell's height, judged by VaultDrawerPunch - while ClimbCellPunching (the out stroke only), whoever has a part in it
        // lets go and is pushed ClimbPunchPush toward -z plus ClimbPunchLift up, no knockdown, once a punch; off the top rows the
        // fall onto the landing may knock the climber down. Any part counts, as the Rules' row exposure (ClimbRowEnters /
        // Leaves) counts the whole body. R927: not the YardImpact spec v3 names - a YardImpact never reaches a climber
        // (VaultDrawerPunch says why); the punch is the drawer's one hit.
        const float DrawerHandleWide = .8f, DrawerHandleTall = .1f, DrawerHandleProud = .05f;

        static void ClimbDrawer(CourseBuilder b, int f, int r)
        {
            int ff = f, rr = r;   // copied: the lambda keeps its own
            float wide = F(R.ClimbFileWide), tall = F(R.ClimbCellY1(rr) - R.ClimbCellY0(rr)), plate = F(R.ClimbPlate), deep = F(R.ClimbDrawerBodyDeep);
            float reach = F(R.ClimbPunchReach);
            string name = Names.ClimbDrawer(ff, rr);
            var root = Root(b, name, V(F(R.ClimbFileX(ff)), F((R.ClimbCellY0(rr) + R.ClimbCellY1(rr)) / 2), F(R.ClimbFaceFrontZ) + plate * .5f));
            root.gameObject.AddComponent<VaultMover>().Configure(V(0f, 0f, -F(R.ClimbDrawerTravel)), t => R.ClimbCellOut(ff, rr, t));
            var front = YardKit.Box(root, Names.ClimbDrawerFront(ff, rr), Vector3.zero, V(wide, tall, plate), RoyalVaultLook.Greybox, Solid.Solid);
            SeeThrough(front);   // VaultMover: on while moving
            var body = Part(root, Names.ClimbDrawerBody(ff, rr), V(0f, 0f, (plate + deep) * .5f), V(wide, tall, deep), Solid.NoClimb);
            SeeThrough(body);
            Part(root, Names.ClimbDrawerHandle, V(0f, 0f, -(plate + DrawerHandleProud) * .5f), V(DrawerHandleWide, DrawerHandleTall, DrawerHandleProud), Solid.None);

            var punch = new GameObject(Names.Hit(name));
            punch.transform.SetParent(root, false);
            var box = punch.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = V(0f, 0f, -reach * .5f);
            box.size = V(wide, tall, plate + reach);
            punch.AddComponent<VaultDrawerPunch>().Configure(ff, rr, Vector3.back);
        }

        // R928 (v6 4): a NoClimb cheek on each end of the face, RailThick thick, x outside FaceX0 and FaceX1, over the fronts'
        // depth (ClimbFaceFrontZ..FaceZ), from FaceFoot up to the apron's underside, where the apron's west and east rails stand
        // on it (Roof). The landing reaches a metre past the face on either side, so without them the end fronts' sides could be
        // climbed from beside the face.
        static void FaceCheeks(CourseBuilder b)
        {
            float rail = F(R.RailThick), front = F(R.ClimbFaceFrontZ), back = F(R.FaceZ), foot = F(R.FaceFoot), top = F(R.Roof) - SlabDeep;
            Block(b, "RV climb face cheek W", F(R.FaceX0) - rail, F(R.FaceX0), foot, top, front, back);
            Block(b, "RV climb face cheek E", F(R.FaceX1), F(R.FaceX1) + rail, foot, top, front, back);
        }

        // ------------------------------------------------------------------ the cues of this beat

        // R929: the climb face's lamps. Riding each drawer, its cell lamp (Names.ClimbCellLamp): a strip along the front's lower
        // edge, CellLampInset in from either side, LipThick proud of the front - the edge nearest a climber below it, under the
        // follow camera's eye (ClimbCellCue: Warn in the ClimbWarnSeconds before its punch, Stop while it is out or moving, Off
        // at rest). Over the face, a lamp a file at ClimbLampY just in front of the fronts, facing -z (Names.ClimbFileLamp,
        // ClimbFileCue: Go while a pawn latching at the file's foot now would climb clear of every punch, Warn when that ends
        // within ClimbFileWarnSeconds, Stop while it would be punched).
        const float CellLampTall = .1f, CellLampFrom = .04f, CellLampInset = .2f;

        static void ClimbCues(CourseBuilder b)
        {
            float front = F(R.ClimbFaceFrontZ), wide = F(R.ClimbFileWide), plate = F(R.ClimbPlate), lamp = F(R.ClimbLampY);
            for (int f = 0; f < R.ClimbFiles; f++)
            {
                int ff = f;   // copied: the lambdas keep their own
                float x = F(R.ClimbFileX(ff));
                for (int r = 0; r < R.ClimbRows; r++)
                {
                    int rr = r;
                    var drawer = Built(b, Names.ClimbDrawer(ff, rr));
                    if (drawer == null) continue;
                    float tall = F(R.ClimbCellY1(rr) - R.ClimbCellY0(rr));
                    var strip = YardKit.Box(drawer, Names.ClimbCellLamp(ff, rr), V(0f, -tall * .5f + CellLampFrom + CellLampTall * .5f, -(plate + LipThick) * .5f),
                                            V(wide - 2f * CellLampInset, CellLampTall, LipThick), RoyalVaultLook.CueRed, Solid.None);
                    Watch(strip, t => R.ClimbCellCue(ff, rr, t));
                }
                Watch(CuePicture(b, Names.ClimbFileLamp(ff), V(x - wide * .5f + .25f, lamp - .1f, front - .08f), V(x + wide * .5f - .25f, lamp + .1f, front - .02f),
                                 RoyalVaultLook.CueRed), t => R.ClimbFileCue(ff, t));
            }
        }
    }
}
