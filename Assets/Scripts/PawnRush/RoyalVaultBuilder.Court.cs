using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Fork 2's safe way, beat court (spec v3 2.8; c4: the bridge leaves J1's south-east corner sideways, the court and the
    // strip run north along x CourtX0..CourtX1 beside the hall's east part): the bridge from J1's east mouth, a backward emerald
    // belt (belt BeltBridge, carrying riders back toward J1 along -x), then the crown press court (CP5 south of the press
    // band, CP6 north of it), as wide as the press's die. The belt's slats and emeralds, its mouth strip and the press band's
    // lamp are the Cues partial's. Every rail wears its ridge cap (S-F2, Rail).
    public static partial class RoyalVaultBuilder
    {
        static void Court(CourseBuilder b, Transform section)
        {
            Bridge(b);
            CourtFloor(b);
            Press(b, section);
        }

        // V06' belt 0: a static NoClimb slab whose VaultBeltSurface hands riders BeltSpeed(BeltBridge) along the section's +x
        // (a negative speed: back toward J1); railed both sides, its ends J1's and the court's edges.
        static void Bridge(CourseBuilder b)
        {
            float x0 = F(R.BridgeX0), x1 = F(R.BridgeX1), z0 = F(R.BridgeZ0), z1 = F(R.BridgeZ1), y = F(R.Gallery), rail = F(R.RailThick);
            Slab(b, Names.BridgeBelt, x0, x1, z0, z1, y).AddComponent<VaultBeltSurface>().Configure(R.BeltBridge, Vector3.right);
            Rail(b, "RV rail bridge S", x0, x1, z0 - rail, z0, y);
            Rail(b, "RV rail bridge N", x0, x1, z1, z1 + rail, y);
        }

        // The court: rails just outside its west edge (open for the bridge), east edge and south edge; its north edge carries on
        // into the strip. Nothing else is floor at the court's z beyond x CourtX0..CourtX1. Where the bridge's mouth starts at
        // the court's south-west corner (c4) the west rail south of it has no length and is not built.
        static void CourtFloor(CourseBuilder b)
        {
            float x0 = F(R.CourtX0), x1 = F(R.CourtX1), z0 = F(R.CourtZ0), z1 = F(R.CourtZ1), y = F(R.Gallery), rail = F(R.RailThick);
            Slab(b, Names.Court, x0, x1, z0, z1, y);
            if (F(R.BridgeZ0) > z0) Rail(b, "RV rail court W-S", x0 - rail, x0, z0 - rail, F(R.BridgeZ0), y);
            Rail(b, "RV rail court W-N", x0 - rail, x0, F(R.BridgeZ1), z1, y);
            Rail(b, "RV rail court E", x1, x1 + rail, z0 - rail, z1, y);
            Rail(b, "RV rail court S", x0 - rail, x1 + rail, z0 - rail, z0, y);
        }

        // ------------------------------------------------------------------ the crown press (V05)

        // R725's band die (D5), drawn as the art's crown chest on four chains: a VaultMover from PressLowered over the court's
        // full width (PressDieAcross = the court's width), its crush shell and VaultPressWave as R725. One crush shell for the
        // whole die (PITFALLS #95): a landing hits a character once. It reaches PressCrushBeyond past the die's faces and ends
        // and PressCrushBelow under it (PressSafeToCross keeps a body out of that). Its lane runs across the court and alongShare
        // is 0, so the push goes straight out from the die's middle line along the way, to the side the hips are on; dead on that
        // line (within 1 cm), back along -z (centreSide 1: up x across is -z). The wave (VaultPressWave, unchanged) shoves the
        // rest of the band at each landing and leaves whoever the crush hit alone.
        // The look: chains ride the die from its top corners up into the gantry (posts outside the rails at the band's corners,
        // beams GantryBeamY0..Y1; pictures), long enough to reach the beams with the die down; the round medallion under the die
        // is a floor picture.
        const float ChainIn = .5f, GantryOut = .5f;

        static void Press(CourseBuilder b, Transform section)
        {
            float x = F(R.PressX), z = F(R.PressZ), y = F(R.Gallery), tall = F(R.PressDieTall), top = tall * .5f;
            float across = F(R.PressDieAcross), along = F(R.PressDieAlong);
            var die = Root(b, Names.PressDie, V(x, y + F(R.PressDrop) + top, z));   // the die's centre when up
            die.gameObject.AddComponent<VaultMover>().Configure(V(0f, -F(R.PressDrop), 0f), t => R.PressLowered(t));
            var box = Part(die, Names.PressDieBox, Vector3.zero, V(across - .02f, tall, along), Solid.NoClimb);
            SeeThrough(box);   // VaultMover: on while moving
            DieLook(die, across, tall, along);

            float beyond = F(R.PressCrushBeyond), below = F(R.PressCrushBelow);
            var crush = YardKit.Shell(die, VaultPressWave.CrushName, V(0f, -below * .5f, 0f),
                                      V(across + 2f * beyond, tall + below, along + 2f * beyond), F(R.PressCrushPush));
            crush.lane = Lane(crush, 90f);   // its forward the section's +x
            crush.alongShare = 0f;
            crush.centreSide = 1f;
            crush.solid = box.GetComponent<BoxCollider>();
            crush.onFloor = false;
            crush.judgePart = true;
            crush.fromCentre = true;
            crush.speedScale = 0f;
            crush.maxPush = F(R.PressCrushPush);
            crush.lift = 1.5f;
            crush.replaceSpeed = true;
            crush.knockdownSpeed = 3f;
            crush.knockdownSeconds = F(R.PressKnockdown);
            crush.cooldown = .5f;   // longer than the fall: one hit a landing
            crush.ghostSeconds = F(R.PressSit) + .6f;   // through the die until it lifts
            crush.course = section;
            crush.forwardShare = .6f;

            Gantry(b);
            Medallion(b);
            Root(b, Names.PressWave, V(x, y, z)).gameObject.AddComponent<VaultPressWave>().Configure(section, y, crush);
        }

        // The crown chest on the die's root: a lid band, straps over it, a crown on top and the four chains.
        static void DieLook(Transform die, float across, float tall, float along)
        {
            float top = tall * .5f, chain = F(R.GantryBeamY0 - R.Gallery - R.PressDieTall);
            Part(die, "RV press lid", V(0f, top - .1f, 0f), V(across + .04f, .25f, along + .06f), Solid.None);
            foreach (float x in new[] { -across * .3f, across * .3f })
                Part(die, "RV press strap", V(x, 0f, 0f), V(.3f, tall + .04f, along + .08f), Solid.None);
            Crown(die, "RV press crown", V(0f, top + .02f, 0f), 2.4f, true);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Part(die, "RV press chain", V(sx * (across * .5f - ChainIn), top + chain * .5f, sz * (along * .5f - ChainIn)), V(.14f, chain, .14f), Solid.None);
        }

        // The gantry the chains run up into: four posts outside the court's rails at the press band's corners, from the deep
        // vault's floor; a cross beam over each end of the band and a beam along each pair of chains. Pictures.
        static void Gantry(CourseBuilder b)
        {
            float rail = F(R.RailThick), x0 = F(R.CourtX0) - rail - GantryOut, x1 = F(R.CourtX1) + rail + GantryOut;
            float z0 = F(R.PressBandZ0), z1 = F(R.PressBandZ1), y0 = F(R.GantryBeamY0), y1 = F(R.GantryBeamY1), deep = F(R.DeepFloorY);
            foreach (float px in new[] { x0, x1 })
                foreach (float pz in new[] { z0, z1 })
                    Picture(b, "RV press gantry post", V(px - .3f, deep, pz - .3f), V(px + .3f, y1, pz + .3f));
            foreach (float pz in new[] { z0, z1 })
                Picture(b, "RV press gantry beam", V(x0 - .3f, y0, pz - .35f), V(x1 + .3f, y1, pz + .35f));
            float chainX = F(R.PressDieAcross) * .5f - ChainIn, middle = F(R.PressX);
            foreach (float cx in new[] { middle - chainX, middle + chainX })
                Picture(b, "RV press gantry beam", V(cx - .3f, y0, z0), V(cx + .3f, y1, z1));
        }

        // The art's round medallion under the die, MedallionDiameter across: two rings and a crown on the court's floor (over
        // the press band's lamp, so the lamp shows round them; under the die's bottom when it lands).
        static void Medallion(CourseBuilder b)
        {
            var at = V(F(R.PressX), F(R.Gallery) + .04f, F(R.PressZ));
            float r = F(R.MedallionDiameter) * .5f;
            YardKit.Ring(b.parent, "RV press medallion", at, Vector3.up, r - .2f, .35f, .03f, 48, RoyalVaultLook.Greybox, Solid.None);
            YardKit.Ring(b.parent, "RV press medallion", at, Vector3.up, r * .55f, .2f, .03f, 32, RoyalVaultLook.Greybox, Solid.None);
            Crown(b.parent, "RV press medallion crown", at, r * .7f, false);
        }
    }
}
