using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // R958 (the user, 2026-11-30, with a drawing of the coin field from above: guards shaped like pawn characters on both side
    // walls of "the coin stacks and gems" who see intruders and shoot, the red circles the guards and the blue lines each one's
    // reach): the coin field's six guards (RoyalVaultRules.Guards) - three on each side wall, guard g watching its own lane's
    // half of rows 1-2, 3-4 or 5-6 from a ledge GuardLedgeY up the wall, a quarter of its far row's diameter past that row's
    // middle. The vault's second state-driven part (VaultGuards: they turn to and shoot at the pawns they see, which is no
    // function of the clock; the authority steps them and the host sends them, an ISectionNetPart of GuardNetBytes a guard),
    // built while Content is still inactive and configured there, as the great scales are (the Terrace partial).
    // Grey-box: a guard's figure is pictures in Greybox and its one solid is its ledge; the colour is on the cues only - the
    // lamp on the shako and the "!" over the head (GuardCues, called by Cues, last) and VaultGuards' own laser, muzzle flash
    // and tracer. Every number a machine, a validator or a bot also reads is the Rules'; the figure's shapes are this file's.
    //
    //   Content
    //     RV guards                         VaultGuards (its frame Content, the section frame the Rules' numbers are in), at the
    //                                       section's origin, unturned, so everything under it stands in the section frame
    //       RV guard ledge 1 .. 6           a guard's ledge: a NoClimb box from the wall's inner face GuardLedgeDeep out, its top
    //                                       at GuardLedgeY, GuardLedgeThick thick, GuardLedgeHalf either way of GuardZ - the
    //                                       guards' only solids; two stepped corbels under each (pictures)
    //       RV guard 1 .. 6                 a guard's figure, its root on its feet (GuardX, GuardLedgeY, GuardZ), unturned: a
    //                                       chess pawn's base, ring, body and collar, round about y (pictures)
    //         RV guard n aim                the turning part, at the Rules' shoulder (GuardPivotX/Y/Z), at rest looking straight
    //                                       across the hall; VaultGuards turns it so that +z points at its gun's point: the head,
    //                                       the shako and its peak, the musket along +z from behind the head to its muzzle
    //                                       GuardBarrel out (the Rules' muzzle, where VaultGuards' laser and tracer start) and its
    //                                       stock (pictures)
    //           Cue guard n lamp            the lamp on the shako's front (VaultCue: VaultGuards.Lamp)
    //         Cue guard n alert             the "!" over the head (VaultCue text: GuardSpotting of the guard's state), facing -z
    //                                       like the vault's signs, toward the pawns coming on
    //       Cue guard n laser, flash, shot  VaultGuards' own (built in Configure), hidden until they show
    // Guards 0..2 stand on the west wall and 3..5 on the east, each from the forecourt on; a name's n is g + 1.
    public static partial class RoyalVaultBuilder
    {
        // A guard's figure (m; its root on its feet, y up, round about y - a chess pawn): the base GuardBase across and
        // GuardBaseTall tall, a ring GuardRing across GuardRingTall tall on it, then the body narrowing in GuardTiers round tiers
        // from GuardBodyLow across to GuardBodyHigh at GuardBodyTop, and the collar GuardCollar across and GuardCollarTall tall
        // on it, under the head. Its aim (from the shoulder the Rules put GuardShoulderY over the feet; +z along the gun): the
        // head GuardHead across, its middle GuardHeadOver over the shoulder; the shako GuardHat across from GuardHatLow to
        // GuardHatHigh over the shoulder, its peak in front; the musket GuardMusket across from GuardMusketBack behind the
        // shoulder to the muzzle, GuardBarrel on; the stock behind the head. The corbels stand GuardCorbelIn in from the ledge's
        // ends.
        const float GuardBase = .8f, GuardBaseTall = .14f, GuardRing = .66f, GuardRingTall = .08f, GuardBodyLow = .56f, GuardBodyHigh = .32f,
                    GuardBodyTop = 1.05f, GuardCollar = .55f, GuardCollarTall = .1f, GuardHead = .5f, GuardHeadOver = .3f, GuardHat = .4f,
                    GuardHatLow = .47f, GuardHatHigh = .72f, GuardMusket = .08f, GuardMusketBack = .3f, GuardCorbelIn = .35f;
        const int GuardTiers = 4;

        // ------------------------------------------------------------------ the guards (R958)

        // The guards' VaultGuards root, and for each guard its ledge and its figure; the six aims, in guard order, handed to
        // VaultGuards.Configure with the section frame (Content) while Content is still inactive, so the guards wake configured
        // (PITFALLS #90). The order every PC writes and reads the vault's ISectionNetParts in is the hierarchy's, the same on
        // every PC (this one, then the scales).
        static void Guards(CourseBuilder b)
        {
            var root = b.Group(Names.Guards);
            var guards = root.gameObject.AddComponent<VaultGuards>();
            var aims = new Transform[R.GuardCount];
            for (int g = 0; g < R.GuardCount; g++)
            {
                GuardLedge(root, g);
                aims[g] = GuardFigure(root, g);
            }
            guards.Configure(b.parent, aims);
        }

        // Guard g's ledge (Names.GuardLedge): x from the wall's inner face (HallX1) GuardLedgeDeep out, y GuardLedgeY -
        // GuardLedgeThick..GuardLedgeY, z GuardZ -+ GuardLedgeHalf; solid and NoClimb, no floor (no way reaches it). Under it two
        // stepped corbels against the wall, pictures.
        static void GuardLedge(Transform root, int g)
        {
            int side = R.GuardSide(g);
            float wall = side * F(R.HallX1), edge = side * F(R.HallX1 - R.GuardLedgeDeep), top = F(R.GuardLedgeY), bottom = top - F(R.GuardLedgeThick);
            float z = F(R.GuardZ(g)), half = F(R.GuardLedgeHalf);
            string name = Names.GuardLedge(g);
            YardKit.Span(root, name, V(Mathf.Min(wall, edge), bottom, z - half), V(Mathf.Max(wall, edge), top, z + half), RoyalVaultLook.Greybox, Solid.NoClimb);
            for (int end = -1; end <= 1; end += 2)
            {
                float cz = z + end * (half - GuardCorbelIn);
                Corbel(root, name + " corbel", wall, side * F(R.HallX1 - .9), bottom - .35f, bottom, cz);
                Corbel(root, name + " corbel", wall, side * F(R.HallX1 - .5), bottom - .8f, bottom - .35f, cz);
            }
        }

        // A corbel's step: x from the wall to `edge`, y0..y1, .3 m along the wall round z (a picture).
        static void Corbel(Transform root, string name, float wall, float edge, float y0, float y1, float z) =>
            YardKit.Span(root, name, V(Mathf.Min(wall, edge), y0, z - .15f), V(Mathf.Max(wall, edge), y1, z + .15f), RoyalVaultLook.Greybox, Solid.None);

        // Guard g's figure (Names.Guard, its root on its feet) and its aim (Names.GuardAim, at the shoulder, at rest looking
        // straight across the hall: LookRotation(-side x)); pictures only. Returns the aim.
        static Transform GuardFigure(Transform root, int g)
        {
            int side = R.GuardSide(g);
            var grey = RoyalVaultLook.Greybox;
            string name = Names.Guard(g);
            var figure = new GameObject(name).transform;
            figure.SetParent(root, false);
            figure.localPosition = V(F(R.GuardX(g)), F(R.GuardLedgeY), F(R.GuardZ(g)));
            YardKit.Cylinder(figure, name + " base", V(0f, GuardBaseTall * .5f, 0f), Vector3.up, GuardBase, GuardBaseTall, grey, Solid.None);
            YardKit.Cylinder(figure, name + " ring", V(0f, GuardBaseTall + GuardRingTall * .5f, 0f), Vector3.up, GuardRing, GuardRingTall, grey, Solid.None);
            float foot = GuardBaseTall + GuardRingTall, tier = (GuardBodyTop - foot) / GuardTiers;
            for (int i = 0; i < GuardTiers; i++)
                YardKit.Cylinder(figure, name + " body", V(0f, foot + (i + .5f) * tier, 0f), Vector3.up, Mathf.Lerp(GuardBodyLow, GuardBodyHigh, i / (GuardTiers - 1f)), tier, grey,
                                 Solid.None);
            YardKit.Cylinder(figure, name + " collar", V(0f, GuardBodyTop + GuardCollarTall * .5f, 0f), Vector3.up, GuardCollar, GuardCollarTall, grey, Solid.None);

            var aim = new GameObject(Names.GuardAim(g)).transform;
            aim.SetParent(figure, false);
            aim.localPosition = V(F(R.GuardPivotX(g) - R.GuardX(g)), F(R.GuardPivotY - R.GuardLedgeY), F(R.GuardPivotZ(g) - R.GuardZ(g)));
            aim.localRotation = Quaternion.LookRotation(V(-side, 0f, 0f), Vector3.up);
            YardKit.Ball(aim, name + " head", V(0f, GuardHeadOver, 0f), GuardHead, grey, Solid.None);
            YardKit.Cylinder(aim, name + " hat", V(0f, (GuardHatLow + GuardHatHigh) * .5f, 0f), Vector3.up, GuardHat, GuardHatHigh - GuardHatLow, grey, Solid.None);
            Part(aim, name + " hat peak", V(0f, GuardHatLow + .02f, GuardHat * .5f), V(GuardHat * .75f, .03f, .16f), Solid.None);
            float barrel = F(R.GuardBarrel);
            YardKit.Cylinder(aim, Names.GuardMusket(g), V(0f, 0f, (barrel - GuardMusketBack) * .5f), Vector3.forward, GuardMusket, barrel + GuardMusketBack, grey, Solid.None);
            Part(aim, name + " stock", V(0f, -.04f, -GuardMusketBack - .1f), V(.09f, .15f, .24f), Solid.None);
            return aim;
        }

        // ------------------------------------------------------------------ the guards' cues

        // R958: each guard's lamp (a CueRed ball GuardLampDiameter round on its shako's front, riding its aim: VaultGuards.Lamp,
        // RoyalVaultRules.GuardCue of its state - Warn blinking while it turns to a pawn and aims, Stop while its laser is locked,
        // Off otherwise) and its "!" (a VaultCue text AlertOver over its feet, over its head: "!" while it turns to a pawn it has
        // just seen, GuardSpotting of its state, in red). The guards' state is the authority's (the host's online), not the
        // clock's, so these two read it through VaultGuards - the vault's only cues that do. The lambdas copy the index first.
        const float GuardLampDiameter = .12f, GuardLampOver = .6f, AlertOver = 2.35f, AlertSize = 1.6f;

        static void GuardCues(CourseBuilder b)
        {
            var root = Built(b, Names.Guards);
            var guards = root != null ? root.GetComponent<VaultGuards>() : null;
            if (guards == null) return;
            for (int g = 0; g < R.GuardCount; g++)
            {
                int gg = g;   // copied: the lambdas keep their own
                var aim = guards.Aim(gg);
                var figure = root.Find(Names.Guard(gg));
                if (aim == null || figure == null)
                {
                    Debug.LogError("[왕실 금고실] 경비원 " + (gg + 1) + "의 몸이나 조준부가 지어지지 않았습니다");
                    continue;
                }
                Watch(YardKit.Ball(aim, Names.GuardLamp(gg), V(0f, GuardLampOver, GuardHat * .5f - .01f), GuardLampDiameter, RoyalVaultLook.CueRed, Solid.None),
                      t => guards.Lamp(gg));
                var alert = RoyalVaultLook.Sign(figure, "", V(aim.localPosition.x, AlertOver, aim.localPosition.z), AlertSize);
                alert.gameObject.name = Names.GuardAlert(gg);
                alert.gameObject.AddComponent<VaultCue>().ConfigureText(t => R.GuardSpotting(guards.State(gg), t) ? "!" : "", t => R.Cue.Stop);
            }
        }
    }
}
