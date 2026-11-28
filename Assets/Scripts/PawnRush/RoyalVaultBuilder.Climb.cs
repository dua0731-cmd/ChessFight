using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Fork 2's risky way, beats climb and roof (spec v3 2.6-2.7, c4): vault block V1 over the landing, its south face the
    // vault's one climbable face (D2, D3: a chest of drawers whose three drawers punch out in turn between fixed plates), then
    // the roof: the apron, the ledge west of the roof cabinet whose three drawers sweep it into the pit (a sweep respawns at
    // CP3 and climbs again), the hop over a real pit slot onto V2 (RoofHigh, CP4) with the crown chest on its east part, and
    // the drop off V2's north edge onto the terrace's west part. The face's gold handholds and file lamps, the drawers'
    // faces and the hop and drop lips are the Cues partial's.
    public static partial class RoyalVaultBuilder
    {
        static void Climb(CourseBuilder b)
        {
            Blocks(b);
            ClimbFace(b);
            RoofDrawers(b);
        }

        // ------------------------------------------------------------------ the blocks

        // V1 and V2 are solid from VaultBlockBottom (the deep vault's piers below them are pictures), NoClimb, their tops the
        // roof's floors. The apron's east edge is railed (the pit between the risky and the safe column lies east of it); V1's
        // and the ledge's west edges are open over the pit (the drawers sweep pawns off there), and so is the apron's south
        // edge, where the climb tops out. V2's north edge east of the drop opening and its east edge are railed with parapets
        // from the terrace's height (the north one stands on the terrace's west part; c4 has pit east of V2, so the east one
        // only faces V2's own face there); its west edge is open. The cabinet and the crown chest are NoClimb blocks with
        // pictures on them. Every rail wears its ridge cap (S-F2).
        static void Blocks(CourseBuilder b)
        {
            float roof = F(R.Roof), high = F(R.RoofHigh), bottom = F(R.VaultBlockBottom), rail = F(R.RailThick), terrace = F(R.Terrace);
            float tall = F(R.RailTall), v2z0 = F(R.V2Z0), v2z1 = F(R.V2Z1), v2x1 = F(R.V2X1), drop = F(R.DropX1);
            FloorNC(b, Names.V1, F(R.V1X0), F(R.V1X1), bottom, roof, F(R.V1Z0), F(R.V1Z1));
            Rail(b, "RV rail apron E", F(R.V1X1), F(R.V1X1) + rail, F(R.V1Z0), F(R.ApronZ1), roof);
            Block(b, Names.Cabinet, F(R.CabinetX0), F(R.CabinetX1), roof, F(R.CabinetTop), F(R.CabinetZ0), F(R.CabinetZ1));
            CabinetLook(b);
            FloorNC(b, Names.V2, F(R.V2X0), v2x1, bottom, high, v2z0, v2z1);
            Block(b, Names.Chest, F(R.ChestX0), F(R.ChestX1), high, F(R.ChestTop), F(R.ChestZ0), F(R.ChestZ1));
            ChestLook(b);
            Block(b, "RV rail V2 N", drop, v2x1 + rail, terrace, high + tall, v2z1, v2z1 + rail);
            RailCap(b, "RV rail V2 N", drop, v2x1 + rail, high + tall, v2z1, v2z1 + rail);
            Block(b, "RV rail V2 E", v2x1, v2x1 + rail, terrace, high + tall, v2z0, v2z1);
            RailCap(b, "RV rail V2 E", v2x1, v2x1 + rail, high + tall, v2z0, v2z1);
        }

        // The art's green chest of drawers on the roof: a frame round each drawer's opening on the west face, a false drawer
        // with its knob over each, a cornice. Pictures.
        static void CabinetLook(CourseBuilder b)
        {
            float x = F(R.CabinetX0), roof = F(R.Roof), top = F(R.CabinetTop), half = F(R.DrawerLong) * .5f;
            float opening = roof + RoofDrawerLift + RoofDrawerTall;
            foreach (double at in R.DrawerZ)
            {
                float z = F(at);
                Picture(b, "RV roof cabinet frame", V(x - .06f, opening, z - half - .1f), V(x, opening + .1f, z + half + .1f));
                Picture(b, "RV roof cabinet frame", V(x - .06f, roof, z - half - .1f), V(x, opening, z - half));
                Picture(b, "RV roof cabinet frame", V(x - .06f, roof, z + half), V(x, opening, z + half + .1f));
                Picture(b, "RV roof cabinet drawer", V(x - .04f, opening + .3f, z - half), V(x, top - .35f, z + half));
                float knob = (opening + .3f + top - .35f) * .5f;
                Picture(b, "RV roof cabinet knob", V(x - .14f, knob - .08f, z - .3f), V(x - .04f, knob + .08f, z + .3f));
            }
            Picture(b, "RV roof cabinet cornice", V(x - .2f, top, F(R.CabinetZ0) - .2f), V(F(R.CabinetX1) + .2f, top + .25f, F(R.CabinetZ1) + .2f));
        }

        // The crown chest: a lid's rim, two straps, a lock plate toward the drop and crowns on its top. Pictures.
        static void ChestLook(CourseBuilder b)
        {
            float x0 = F(R.ChestX0), x1 = F(R.ChestX1), z0 = F(R.ChestZ0), z1 = F(R.ChestZ1), top = F(R.ChestTop), high = F(R.RoofHigh);
            Picture(b, "RV crown chest lid", V(x0 - .08f, top - .35f, z0 - .08f), V(x1 + .08f, top + .05f, z1 + .08f));
            foreach (float z in new[] { z0 + (z1 - z0) * .25f, z0 + (z1 - z0) * .75f })
                Picture(b, "RV crown chest strap", V(x0 - .05f, high, z - .15f), V(x1 + .05f, top + .08f, z + .15f));
            Picture(b, "RV crown chest lock", V(x0 - .1f, top - .9f, (z0 + z1) * .5f - .3f), V(x0 - .04f, top - .3f, (z0 + z1) * .5f + .3f));
            float x = (x0 + x1) * .5f;
            Crown(b.parent, "RV crown chest crown", V(x, top + .05f, (z0 + z1) * .5f), 1.6f, true);
            Crown(b.parent, "RV crown chest crown", V(x, top + .05f, z0 + .7f), .9f, true);
            Crown(b.parent, "RV crown chest crown", V(x, top + .05f, z1 - .7f), .9f, true);
        }

        // ------------------------------------------------------------------ the climb face (V13)

        // The only climbable surface (D2): "Climb ..." parts with no NoClimbSurface on them or above them (Content has none),
        // in front of V1's NoClimb south face - a low plate (FaceFoot..ClimbBandLow) and a high plate (ClimbBandHigh..FaceTop),
        // ClimbPlate thick, front at ClimbFaceFrontZ, across FaceX0..FaceX1 - and, in the band between them, the chest of
        // drawers: ClimbFiles drawers, one a file (ClimbDrawer). Nothing NoClimb stands in front of any of them, so the
        // climber's rays meet them first; the top-out lands on V1's top (the apron).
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
        // CourseFloor; out, only ClimbDrawerTravel of its top shows, too shallow to top out on), its gold handhold (Cues) and its
        // punch: a box from the front's back to ClimbPunchReach in front of it, over the front's width and the band's height,
        // judged by VaultDrawerPunch - while ClimbPunching (the out stroke only), whoever has a part in it lets go and is pushed
        // ClimbPunchPush toward -z plus ClimbPunchLift up, no knockdown, once a punch, so a climber falls at most ClimbBandHigh
        // - FaceFoot onto the landing, on its feet. Any part counts, as the Rules' band exposure (ClimbBandEnters / Leaves)
        // counts the whole body. R927: not the YardImpact spec v3 names - a YardImpact never reaches a climber (VaultDrawerPunch
        // says why); the punch is the drawer's one hit.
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

        // ------------------------------------------------------------------ the roof drawers (V08)

        // R725's vault drawers moved into the roof cabinet: each (VaultMover from DrawerOut) sweeps the ledge's full width out of
        // the cabinet's west face (ShelfX1 in, ShelfX0 out) RoofDrawerLift over the roof, and its hit knocks down whoever its
        // face comes at at 3 m/s or more (the face cruises at 4 / 0.75 = 5.33 m/s; the ramps' slow ends do not hit) and pushes
        // west, low, off the ledge's open edge into the pit (c4: respawn CP3, at the climb's foot, so the pawn climbs again).
        // R725 fun pass: the knockdown (DrawerKnockdown) makes a sweep cost what it was modelled to cost. No `solid`: YardImpact
        // lets a body it knocks down through `solid` only, and a box sliding through a body reads as passing through (R684); the
        // face carries the floored pawn off the open edge itself, where its stroke ends, with nothing to pinch it against.
        // Facing then judges by the shell's own box, reaching DrawerShellBeyond west of the face (0.1 m larger across): a body
        // on the ledge in the drawer's way is first met by that box's west face, coming at it at the drawer's speed, standing
        // or lying. A face slower than the knockdown does not hit at all (minSpeed), so every drawer hit knocks down.
        const float RoofDrawerTall = 1.8f, RoofDrawerLift = .05f;

        static void RoofDrawers(CourseBuilder b)
        {
            float x1 = F(R.ShelfX1), travel = F(R.DrawerTravel), length = F(R.DrawerLong), reach = F(R.DrawerShellBeyond), y = F(R.Roof);
            for (int k = 0; k < R.DrawerZ.Length; k++)
            {
                int d = k;   // copied: the lambda keeps its own
                var root = Root(b, Names.RoofDrawer(d), V(x1 + travel * .5f, y + RoofDrawerLift + RoofDrawerTall * .5f, F(R.DrawerZ[d])));
                root.gameObject.AddComponent<VaultMover>().Configure(V(-travel, 0f, 0f), t => R.DrawerOut(d, t));
                var box = Part(root, Names.RoofDrawerBox, Vector3.zero, V(travel, RoofDrawerTall, length), Solid.NoClimb);
                SeeThrough(box);   // VaultMover: on while moving
                Part(root, "RV roof drawer handle", V(-travel * .5f - .09f, .45f, 0f), V(.08f, .14f, .9f), Solid.None);
                var impact = YardKit.Shell(root, Names.Hit(Names.RoofDrawer(d)), V(-reach * .5f, 0f, 0f), V(travel + reach, RoofDrawerTall + .1f, length + .1f), 3f);
                impact.knockdownSpeed = 3f;
                // R725 review: a pawn hugging the cabinet was met while the face was still slow, only staggered, then shoved by
                // the box for about 0.4 s before the knockdown came; with no hit below the knockdown speed the box alone moves
                // it at most 0.21 m in the stroke's first 0.14 s, then the face, at 3 m/s, knocks it down.
                impact.minSpeed = impact.knockdownSpeed;
                impact.knockdownSeconds = F(R.DrawerKnockdown);
                impact.speedScale = .4f;
                impact.maxPush = 5f;
                impact.lift = .3f;
                impact.alongShare = 1f;   // west, off the open edge
                impact.replaceSpeed = true;
                impact.cooldown = .6f;
            }
        }
    }
}
