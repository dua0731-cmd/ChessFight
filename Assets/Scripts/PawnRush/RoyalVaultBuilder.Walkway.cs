using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Fork 2's risky way, beats walkway and climb's floor (spec v3 2.5-2.6; c4: straight on north of J1's middle, over the
    // coin lanes' line): the dial walkway (y Gallery, WalkX0..WalkX1, no rails, finial-post pictures beside it) under its two
    // hammers, then the climb landing (CP3) at the foot of V1's climb face. Each hammer turns about +x over the walkway
    // (Spinner: HammerAngle; both in the same phase, D4, so nobody chains the pair and everyone stops once in the rest cell
    // between their sweeps) with a chess-clock dial riding its root beside the west edge, so the clock visibly runs. R927 (v5
    // 3.4): a hammer's hit throws the pawn sideways off the rail-less walkway into the pit (CP2). The strike patches over the
    // zones are the Cues partial's.
    public static partial class RoyalVaultBuilder
    {
        static void Walkway(CourseBuilder b, Transform section)
        {
            float x0 = F(R.WalkX0), x1 = F(R.WalkX1), y = F(R.Gallery);
            Slab(b, Names.Walkway, x0, x1, F(R.WalkZ0), F(R.WalkZ1), y);
            Finials(b);
            for (int i = 0; i < R.HammerAxleZ.Length; i++) Hammer(b, section, i);
            float z0 = F(R.LandingZ0), z1 = F(R.LandingZ1);
            Slab(b, Names.Landing, x0, x1, z0, z1, y);
            CrownCircle(b, "RV landing crown circle", V((x0 + x1) * .5f, y, (z0 + z1) * .5f), x1 - x0 - 1.5f);
        }

        // The finial posts (pictures; the walkway has no rail): every FinialEvery metres on both sides, hanging from the slab's
        // side just past the hammer heads' ends and under their cranks' lowest sweep (HammerAxleAbove - HammerInner over the
        // floor), none within FinialClear of an axle's line, where the frames stand.
        const float FinialEvery = 3f, FinialClear = .8f, FinialTall = 1f;

        static void Finials(CourseBuilder b)
        {
            float y = F(R.Gallery), mid = F(R.HammerAxleX), reach = F(R.HammerAcross / 2) + .175f;
            for (float z = F(R.WalkZ0) + FinialEvery * .5f; z < F(R.WalkZ1); z += FinialEvery)
            {
                bool frame = false;
                foreach (double axle in R.HammerAxleZ) if (Mathf.Abs(z - F(axle)) < FinialClear) frame = true;
                if (frame) continue;
                for (int s = -1; s <= 1; s += 2)
                {
                    var at = V(mid + s * reach, y, z);
                    Picture(b, "RV walkway finial", at + V(-.125f, -SlabDeep, -.125f), at + V(.125f, FinialTall, .125f));
                    YardKit.Ball(b.parent, "RV walkway finial ball", at + V(0f, FinialTall + .15f, 0f), .3f, RoyalVaultLook.Greybox, Solid.None);
                }
            }
        }

        // V04 (R725's mechanics): the axle HammerAxleAbove over the walkway at HammerAxleX; the head reaches radially
        // HammerInner..HammerOuter, so it passes 0.1 m over the floor, HammerAlong along the way and HammerAcross across it;
        // angle 0 hangs down and a positive turn sweeps -z at the bottom (back the way the pawns come). The head's collider is
        // R725's box (NoClimb, always seen through by the follow camera: it sweeps through its view), between two cranks from
        // the axle. R927 (v5 B-G5): the head is drawn as the box it is - spec v3's drum, an ellipse inscribed in the box, left
        // its corners 0.38 m outside the picture, so the hammer hit where nothing was drawn - with two bands round it standing
        // 0.06 m proud, inside the shell's 0.15 m. The dial (pictures) rides the root; the frame's uprights and trunnions stand
        // still beside it.
        // The hit (R927, v5 3.4, the v4 "hammer knock-off"): one shell a hammer, every hit a knockdown of HammerKnockdown, the
        // push HammerSidePush (its cap too) mostly sideways - HammerAlongShare along the sweep (-z at the bottom), the rest
        // straight out from the head's middle line (x HammerAxleX) to the side the hips are on - and HammerLift up, so a hit
        // throws the pawn off the rail-less walkway into the pit (CP2); one hit a pass. R725's -z push (alongShare 1, at most
        // 3.8 m/s) kept a knocked pawn on the walkway; the rest cell between the zones is still out of every head's reach.
        static void Hammer(CourseBuilder b, Transform section, int i)
        {
            float z = F(R.HammerAxleZ[i]), axle = F(R.Gallery + R.HammerAxleAbove), mid = F(R.HammerAxleX);
            var root = Root(b, Names.Hammer(i), V(mid, axle, z));
            var spinner = root.gameObject.AddComponent<Spinner>();
            spinner.Configure(Vector3.right, F(R.HammerDegreesPerSecond));
            spinner.SetPhase(F(R.HammerPhase(i)));   // its angle is then HammerDegreesPerSecond x (Now + phase): HammerAngle

            float headY = -F((R.HammerInner + R.HammerOuter) / 2), headTall = F(R.HammerOuter - R.HammerInner);
            float across = F(R.HammerAcross), along = F(R.HammerAlong), inner = F(R.HammerInner), crankX = across * .5f + .15f;
            var head = Part(root, Names.HammerHead, V(0f, headY, 0f), V(across, headTall, along), Solid.NoClimb);
            SeeThrough(head, true);
            for (int s = -1; s <= 1; s += 2)
            {
                Part(root, "RV hammer head band", V(s * (across * .5f - .25f), headY, 0f), V(.2f, headTall + .12f, along + .12f), Solid.None);
                Part(root, "RV hammer crank", V(s * crankX, -inner * .5f, 0f), V(.2f, inner, .5f), Solid.None);
            }

            // The dial at DialX, the frame's uprights west of it and east of the walkway, the axle between them.
            float dial = F(R.DialX) - mid, west = dial - F(R.DialThick) * .5f - .45f, east = F(R.WalkX1) + 1f - mid;
            Dial(root, dial);
            YardKit.Cylinder(root, "RV hammer axle", V((west + east) * .5f, 0f, 0f), Vector3.right, .5f, east - west, RoyalVaultLook.Greybox, Solid.None);
            float deep = F(R.DeepFloorY);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = mid + (s < 0 ? west : east);
                Picture(b, "RV hammer frame " + (i + 1), V(x - .2f, deep, z - .3f), V(x + .2f, axle + .45f, z + .3f));
                YardKit.Cylinder(b.parent, "RV hammer trunnion " + (i + 1), V(x, axle, z), Vector3.right, .9f, .55f, RoyalVaultLook.Greybox, Solid.None);
            }

            var impact = YardKit.Shell(root, Names.Hit(Names.Hammer(i)), V(0f, headY, 0f), V(across + .3f, headTall + .3f, along + .3f), F(R.HammerSidePush));
            impact.solid = head.GetComponent<BoxCollider>();
            impact.knockdownSpeed = impact.minSpeed;   // every hit knocks down (the head moves ~4.1 m/s at hip radius)
            impact.knockdownSeconds = F(R.HammerKnockdown);
            impact.speedScale = 0f;
            impact.maxPush = F(R.HammerSidePush);
            impact.lift = F(R.HammerLift);
            impact.alongShare = F(R.HammerAlongShare);   // the rest of the push straight out from the head's middle line
            impact.replaceSpeed = true;
            impact.cooldown = 3f;   // a turn is 6 s
            // R725 bot probe: a knocked-down pawn is let through the head for as long as the head can be at body height in
            // one pass (2 x HammerBodyHalfAngle at HammerDegreesPerSecond, 1.94 s), not 1 s: the floored pawn slides back the
            // way the head sweeps, so the head stays over it for up to 1.5 s, and when the 1 s ran out inside the head the box
            // took it back and threw it out at 12-17 m/s. YardImpact still takes it back as soon as it is clear.
            impact.ghostSeconds = F(2 * R.HammerBodyHalfAngle / R.HammerDegreesPerSecond) + .1f;
            impact.course = section;
            impact.forwardShare = .6f;
        }

        // The chess-clock dial riding a hammer's root, `x` from the axle: a disc DialDiameter x DialThick on the axle, and on
        // its face toward the walkway a bezel, twelve ticks (the quarters longer) and a crown hub.
        static void Dial(Transform root, float x)
        {
            float d = F(R.DialDiameter), face = x + F(R.DialThick) * .5f;
            YardKit.Cylinder(root, "RV dial", V(x, 0f, 0f), Vector3.right, d, F(R.DialThick), RoyalVaultLook.Greybox, Solid.None);
            YardKit.Ring(root, "RV dial bezel", V(face + .04f, 0f, 0f), Vector3.right, d * .5f - .2f, .3f, .08f, 32, RoyalVaultLook.Greybox, Solid.None);
            for (int t = 0; t < 12; t++)
            {
                var turn = Quaternion.AngleAxis(t * 30f, Vector3.right);
                float tick = t % 3 == 0 ? .6f : .35f;
                YardKit.Box(root, "RV dial tick", V(face + .04f, 0f, 0f) + turn * V(0f, d * .5f - .55f - tick * .5f, 0f), V(.08f, tick, .14f),
                            RoyalVaultLook.Greybox, Solid.None, turn);
            }
            YardKit.Cylinder(root, "RV dial hub", V(face + .1f, 0f, 0f), Vector3.right, 1.2f, .2f, RoyalVaultLook.Greybox, Solid.None);
            for (int p = 0; p < 5; p++)
            {
                var turn = Quaternion.AngleAxis(p * 72f, Vector3.right);
                YardKit.Box(root, "RV dial crown point", V(face + .22f, 0f, 0f) + turn * V(0f, .45f, 0f), V(.08f, .3f, .14f), RoyalVaultLook.Greybox, Solid.None, turn);
            }
        }
    }
}
