using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Beat climb of the royal vault (spec v6 4, E) and the body the roof stands on: the vault block - solid from
    // VaultBlockBottom up under the roof's apron and walk, NoClimb but for its one climbable face - and that face over the
    // climb landing (CP3): a chest of drawers whose ClimbFiles drawers punch out in turn between fixed plates (V13), with a
    // NoClimb cheek on each end. R928 (v6 4): the face is x FaceX0..FaceX1 with five files (was three) and the landing a metre
    // wider than it each side, hence the cheeks. The floors on the block (the apron, the walk) and the gauntlet on it are the
    // Roof partial's; the face's gold handholds and file lamps are ClimbCues', at the end of this file.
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
        // VaultBlockBottom to Roof: its south face behind the climb face's plates, its sides over the pit and under the
        // gauntlet's devices (which stand on plinths of their own), and its north face over the terrace - a plain wall Roof -
        // Terrace tall under the walk's open end, between the terrace's south rails.
        static void VaultBlockBody(CourseBuilder b)
        {
            float bottom = F(R.VaultBlockBottom), top = F(R.Roof) - SlabDeep;
            Block(b, Names.VaultBlock, F(R.ApronX0), F(R.ApronX1), bottom, top, F(R.ApronZ0), F(R.ApronZ1));
            Block(b, Names.VaultBlock, F(R.RoofWalkX0), F(R.RoofWalkX1), bottom, top, F(R.ApronZ1), F(R.RoofZ1));
        }

        // ------------------------------------------------------------------ the climb face (V13)

        // The only climbable surface (D2): "Climb ..." parts with no NoClimbSurface on them or above them (Content has none),
        // in front of the vault block's NoClimb south face - a low plate (FaceFoot..ClimbBandLow) and a high plate
        // (ClimbBandHigh..FaceTop), ClimbPlate thick, front at ClimbFaceFrontZ, across FaceX0..FaceX1 - and, in the band between
        // them, the chest of drawers: ClimbFiles drawers, one a file (ClimbDrawer). Nothing NoClimb stands in front of any of
        // them, so the climber's rays meet them first; the top-out lands on the apron.
        static void ClimbFace(CourseBuilder b)
        {
            float x0 = F(R.FaceX0), x1 = F(R.FaceX1), front = F(R.ClimbFaceFrontZ), back = F(R.FaceZ);
            b.Box(Names.ClimbFaceLow, V(x0, F(R.FaceFoot), front), V(x1, F(R.ClimbBandLow), back), RoyalVaultLook.Greybox);
            b.Box(Names.ClimbFaceHigh, V(x0, F(R.ClimbBandHigh), front), V(x1, F(R.FaceTop), back), RoyalVaultLook.Greybox);
            for (int k = 0; k < R.ClimbFiles; k++) ClimbDrawer(b, k);
        }

        // File k's drawer: a VaultMover root on the front's middle (in, flush with the plates) sliding ClimbDrawerTravel toward
        // -z by ClimbDrawerOut. It carries the climbable front ("Climb drawer k", ClimbFileWide wide, filling the band, the
        // fronts side by side with no gap), the NoClimb body behind it ("RV face drawer body k", ClimbDrawerBodyDeep deep, no
        // CourseFloor; out, only ClimbDrawerTravel of its top shows, too shallow to top out on), its gold handhold (ClimbCues)
        // and its punch: a box from the front's back to ClimbPunchReach in front of it, over the front's width and the band's
        // height, judged by VaultDrawerPunch - while ClimbPunching (the out stroke only), whoever has a part in it lets go and is
        // pushed ClimbPunchPush toward -z plus ClimbPunchLift up, no knockdown, once a punch, so a climber falls at most
        // ClimbBandHigh - FaceFoot onto the landing, on its feet. Any part counts, as the Rules' band exposure (ClimbBandEnters
        // / Leaves) counts the whole body. R927: not the YardImpact spec v3 names - a YardImpact never reaches a climber
        // (VaultDrawerPunch says why); the punch is the drawer's one hit.
        static void ClimbDrawer(CourseBuilder b, int k)
        {
            int kk = k;   // copied: the lambda keeps its own
            float wide = F(R.ClimbFileWide), tall = F(R.ClimbBandHigh - R.ClimbBandLow), plate = F(R.ClimbPlate), deep = F(R.ClimbDrawerBodyDeep);
            float reach = F(R.ClimbPunchReach);
            var root = Root(b, Names.ClimbDrawer(kk), V(F(R.ClimbFileX(kk)), F((R.ClimbBandLow + R.ClimbBandHigh) / 2), F(R.ClimbFaceFrontZ) + plate * .5f));
            root.gameObject.AddComponent<VaultMover>().Configure(V(0f, 0f, -F(R.ClimbDrawerTravel)), t => R.ClimbDrawerOut(kk, t));
            var front = YardKit.Box(root, Names.ClimbDrawerFront(kk), Vector3.zero, V(wide, tall, plate), RoyalVaultLook.Greybox, Solid.Solid);
            SeeThrough(front);   // VaultMover: on while moving
            var body = Part(root, Names.ClimbDrawerBody(kk), V(0f, 0f, (plate + deep) * .5f), V(wide, tall, deep), Solid.NoClimb);
            SeeThrough(body);

            var punch = new GameObject(Names.Hit(Names.ClimbDrawer(kk)));
            punch.transform.SetParent(root, false);
            var box = punch.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = V(0f, 0f, -reach * .5f);
            box.size = V(wide, tall, plate + reach);
            punch.AddComponent<VaultDrawerPunch>().Configure(kk, Vector3.back);
        }

        // R928 (v6 4): a NoClimb cheek on each end of the face, RailThick thick, x outside FaceX0 and FaceX1, over the plates'
        // depth (ClimbFaceFrontZ..FaceZ), from FaceFoot up to the apron's underside, where the apron's west and east rails stand
        // on it (Roof). The landing reaches a metre past the face on either side, so without them the plates' ends - a
        // ClimbPlate-wide strip of climbable face - could be climbed from beside the face, outside every file's punch.
        static void FaceCheeks(CourseBuilder b)
        {
            float rail = F(R.RailThick), front = F(R.ClimbFaceFrontZ), back = F(R.FaceZ), foot = F(R.FaceFoot), top = F(R.Roof) - SlabDeep;
            Block(b, "RV climb face cheek W", F(R.FaceX0) - rail, F(R.FaceX0), foot, top, front, back);
            Block(b, "RV climb face cheek E", F(R.FaceX1), F(R.FaceX1) + rail, foot, top, front, back);
        }

        // ------------------------------------------------------------------ the cues of this beat

        // The climb face: three gold handholds a file - on the low plate, riding the drawer's front, on the high plate - and a
        // lamp a file at the face's top (ClimbLampY), facing -z (ClimbFileCue: Stop while its drawer is out or moving, Warn in
        // the rest's last ClimbWarnSeconds, Go while the next punch is ClimbGoSeconds and more away, Off between).
        static void ClimbCues(CourseBuilder b)
        {
            var gold = RoyalVaultLook.CueGold;
            float front = F(R.ClimbFaceFrontZ), foot = F(R.FaceFoot), low = F(R.ClimbBandLow), high = F(R.ClimbBandHigh), top = F(R.FaceTop);
            float plate = F(R.ClimbPlate), wide = F(R.ClimbFileWide), handle = wide * .4f;
            for (int k = 0; k < R.ClimbFiles; k++)
            {
                int kk = k;
                float x = F(R.ClimbFileX(kk));
                CuePicture(b, "Cue handle " + kk + " low", V(x - handle * .5f, (foot + low) * .5f - .06f, front - .06f), V(x + handle * .5f, (foot + low) * .5f + .06f, front), gold);
                CuePicture(b, "Cue handle " + kk + " high", V(x - handle * .5f, (high + top) * .5f - .06f, front - .06f), V(x + handle * .5f, (high + top) * .5f + .06f, front), gold);
                var drawer = Built(b, Names.ClimbDrawer(kk));
                if (drawer != null) YardKit.Box(drawer, "Cue handle " + kk + " drawer", V(0f, 0f, -plate * .5f - .03f), V(handle, .12f, .06f), gold, Solid.None);
                Watch(CuePicture(b, "Cue file lamp " + kk, V(x - wide * .5f + .25f, F(R.ClimbLampY) - .1f, front - .08f), V(x + wide * .5f - .25f, F(R.ClimbLampY) + .1f, front - .02f),
                                 RoyalVaultLook.CueRed), t => R.ClimbFileCue(kk, t));
            }
        }
    }
}
