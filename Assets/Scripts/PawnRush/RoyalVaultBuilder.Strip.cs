using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Fork 2's safe way, beats strip and stair (spec v3 2.9; c4 and spec v5 3.5): the leaf strip north of the press court - a
    // backward emerald belt (belt BeltStrip, carrying riders back along -z) between two rows of tipping leaves (D6) - then
    // landing 2, stair 2 against the hall's east wall and the east gallery up to the terrace, its rolls coming down at the
    // walker. The leaves' rims, the belt's slats, emeralds and mouth strip are the Cues partial's; the rolls' hole glows are
    // the spawner's own "Cue ..." pictures. Every rail wears its ridge cap (S-F2, Rail and RailAlongZ).
    public static partial class RoyalVaultBuilder
    {
        static void Strip(CourseBuilder b)
        {
            float x0 = F(R.StripX0), x1 = F(R.StripX1), z0 = F(R.StripZ0), z1 = F(R.StripZ1), y = F(R.Gallery), rail = F(R.RailThick);
            // V06' belt 1: a static NoClimb slab whose VaultBeltSurface hands riders BeltSpeed(BeltStrip) along +z (back).
            Slab(b, Names.StripBelt, F(R.StripBeltX0), F(R.StripBeltX1), z0, z1, y).AddComponent<VaultBeltSurface>().Configure(R.BeltStrip, Vector3.forward);
            Rail(b, "RV rail strip W", x0 - rail, x0, z0, z1, y);
            Rail(b, "RV rail strip E", x1, x1 + rail, z0, z1, y);
            Leaves(b);
            LandingTwo(b);
            Gallery(b);
        }

        // V09' (D6): PlateCount leaves a row, the west row (0) between the west rail and the belt, the east row (1) between the
        // belt and the east rail, each a VaultPlate (PlateAngle of its row, half a cycle apart: one row always lies flat).
        // VaultPlate turns its deck about its root's local +z and lifts the deck's local +x edge, so each root sits on the
        // leaf's hinge - the belt's edge (PlateHingeX) - turned to put local +x toward the rail: the west row turned round (yaw
        // 180, the deck running back along -z from the leaf's north end), the east row not. A lifted leaf tips its riders over
        // the hinge onto the belt and opens a hole by the rail (a fall there respawns at CP6). Seams: PlatePitch - PlateLong
        // along z, the rest of the row's width by the rail. VaultPlate builds its deck in Configure, so the decks stand in Edit
        // mode too; no static floor lies under them. Four hinge knuckles a leaf, on its hinge line, ride its root.
        static void Leaves(CourseBuilder b)
        {
            float seam = F((R.PlatePitch - R.PlateLong) / 2), pitch = F(R.PlatePitch), z0 = F(R.PlateZ0), y = F(R.Gallery);
            float wide = F(R.PlateWide), longSide = F(R.PlateLong);
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < R.PlateCount; i++)
                {
                    float start = z0 + pitch * i, hinge = F(R.PlateHingeX[row]);
                    var at = row == 0 ? V(hinge, y, start + pitch - seam) : V(hinge, y, start + seam);
                    var root = Root(b, Names.Leaf(row, i), at, row == 0 ? 180f : 0f);
                    root.gameObject.AddComponent<VaultPlate>().Configure(row, wide, longSide);
                    for (int n = 0; n < 4; n++)
                        YardKit.Cylinder(root, "RV leaf hinge", V(0f, -.15f, longSide * (n + .5f) / 4f), Vector3.forward, .3f, 1f,
                                         RoyalVaultLook.Greybox, Solid.None);
                }
        }

        // Landing 2 with its king carpet, then stair 2 (c4: x Stair2X0..Stair2X1 against the hall's east wall, railed both
        // sides) up to the east gallery. Rails just outside the landing's west and east edges (the east one against the hall
        // wall), its south edge where it reaches past the strip's mouth (R927; c4: only east of the strip, the strip starting
        // at the landing's west edge), and its north edge where it reaches past stair 2's foot (c4: west of it, over the pit).
        // A part with no length (where an edge has no stretch beyond the strip or the stair) is not built. Braziers stand in
        // the landing's corners clear of the walking lines from the strip's rows to the stair (the art's candle stands).
        static void LandingTwo(CourseBuilder b)
        {
            float x0 = F(R.Landing2X0), x1 = F(R.Landing2X1), z0 = F(R.Landing2Z0), z1 = F(R.Landing2Z1), y = F(R.Gallery), rail = F(R.RailThick);
            float s0 = F(R.StripX0), s1 = F(R.StripX1), st0 = F(R.Stair2X0), st1 = F(R.Stair2X1);
            Slab(b, Names.Landing2, x0, x1, z0, z1, y);
            Rail(b, "RV rail landing 2 W", x0 - rail, x0, z0 - rail, z1, y);
            Rail(b, "RV rail landing 2 E", x1, x1 + rail, z0 - rail, z1, y);
            if (s0 - rail > x0) Rail(b, "RV rail landing 2 S-W", x0, s0 - rail, z0 - rail, z0, y);
            if (x1 > s1 + rail) Rail(b, "RV rail landing 2 S-E", s1 + rail, x1, z0 - rail, z0, y);
            if (st0 > x0) Rail(b, "RV rail landing 2 N-W", x0 - rail, st0, z1, z1 + rail, y);
            if (x1 > st1) Rail(b, "RV rail landing 2 N-E", st1, x1 + rail, z1, z1 + rail, y);
            Carpet(b, "RV landing 2 carpet", s0, s1, z0 + .5f, z1 - .5f, y);
            Stair(b, Names.Stair2, st0, st1, F(R.Stair2Z0), y, F(R.Stair2Z1), F(R.Terrace), true, true);
            Brazier(b, V(x0 + .5f, y, z1 - .6f));
            Brazier(b, V(x1 - .6f, y, z0 + .6f));
        }

        // A brazier on a stand whose top is `at`'s floor height (the art's candle stands by the stairs): a picture.
        static void Brazier(CourseBuilder b, Vector3 at)
        {
            Picture(b, "RV brazier", at + V(-.2f, -SlabDeep, -.2f), at + V(.2f, 1f, .2f));
            YardKit.Cylinder(b.parent, "RV brazier bowl", at + V(0f, 1.12f, 0f), Vector3.up, .8f, .25f, RoyalVaultLook.Greybox, Solid.None);
            YardKit.Cone(b.parent, "RV brazier flame", at + V(0f, 1.25f, 0f), .5f, .5f, RoyalVaultLook.Greybox);
        }

        // ------------------------------------------------------------------ the east gallery and its rolls (V15)

        // c4: stair 2's top carried on north along the hall's east wall at Terrace (x Stair2X0..Stair2X1, z Stair2Z1..GalleryZ1),
        // opening onto the terrace's east part at GalleryZ1; railed on its west side (the pit beside the risky column) and
        // against the wall, so nobody falls from it.
        // R927 (v5 3.5): a RollingSpawner - the grand stair's rolls - on its own root in the section's frame, set up from
        // RoyalVaultRules (RollingSpawner.Setup): GalleryRollLaneX lanes RollLaneWide wide; rolls out of holes at
        // GalleryRollHoleZ at RollSpeed down the way (-z) into a grate at GalleryRollDrainZ in front of stair 2's top (a roll
        // has sunk into it by the stair's top edge: nothing rolls down the stair), on the gallery's flat floor
        // (GalleryRollProfile*); a roll every GalleryRollMinGap..GalleryRollMaxGap s, drawn from the round's seed and
        // GalleryRollSalt (RollingSchedule, which always leaves a lane free to step aside into). Big: a gold coin on edge
        // (RollBigDiameter round, RollBigThick across the lane: step aside), a knockdown of RollBigKnockdown pushing
        // GalleryRollBigPush back down the gallery and GalleryRollBigLift up; small: a gold bar log (RollSmallDiameter round,
        // RollSmallLength across the lane: jump it), a stagger pushing RollSmallPush back and RollSmallLift up. The holes'
        // glows (the spawner's "Cue gallery roll hole n", CueRed) blink through the RollWarning before a roll comes out.
        // Every object the spawner makes is named after Names.GalleryRoll in the one grey material. The hole frames and the
        // grate are pictures.
        const float GrateBar = .1f, GrateEvery = .5f, HoleFrame = .12f, HoleFrameTall = .04f;

        static void Gallery(CourseBuilder b)
        {
            float x0 = F(R.Stair2X0), x1 = F(R.Stair2X1), z0 = F(R.Stair2Z1), z1 = F(R.GalleryZ1), y = F(R.Terrace), rail = F(R.RailThick);
            Slab(b, Names.Gallery, x0, x1, z0, z1, y);
            Rail(b, "RV rail gallery W", x0 - rail, x0, z0, z1, y);
            Rail(b, "RV rail gallery E", x1, x1 + rail, z0, z1, y);

            var lanes = new float[R.GalleryRollLaneX.Length];
            for (int i = 0; i < lanes.Length; i++) lanes[i] = F(R.GalleryRollLaneX[i]);
            var profile = new Vector2[R.GalleryRollProfileZ.Length];
            for (int i = 0; i < profile.Length; i++) profile[i] = new Vector2(F(R.GalleryRollProfileZ[i]), F(R.GalleryRollProfileY[i]));
            float wide = F(R.RollLaneWide), hole = F(R.GalleryRollHoleZ), drain = F(R.GalleryRollDrainZ);
            b.Group(Names.GalleryRolls).gameObject.AddComponent<RollingSpawner>().Configure(new RollingSpawner.Setup
            {
                LaneX = lanes,
                LaneWidth = wide,
                HoleZ = hole,
                DrainZ = drain,
                Profile = profile,
                Speed = F(R.RollSpeed),
                Warning = F(R.RollWarning),
                MinGap = F(R.GalleryRollMinGap),
                MaxGap = F(R.GalleryRollMaxGap),
                Salt = R.GalleryRollSalt,
                BigDiameter = F(R.RollBigDiameter),
                BigLength = F(R.RollBigThick),
                BigPush = F(R.GalleryRollBigPush),
                BigLift = F(R.GalleryRollBigLift),
                BigKnockdown = F(R.RollBigKnockdown),
                SmallDiameter = F(R.RollSmallDiameter),
                SmallLength = F(R.RollSmallLength),
                SmallPush = F(R.RollSmallPush),
                SmallLift = F(R.RollSmallLift),
                SmallKnockdown = 0f,
                Picture = RoyalVaultLook.Greybox,
                Glow = RoyalVaultLook.CueRed,
                BlinkGlows = true,
                Name = Names.GalleryRoll,
                GlowName = Names.GalleryRollGlow,
            });

            // A raised frame round each hole (the glow lies inside it) and the grate's bars across the gallery.
            float half = wide * .5f, top = y + HoleFrameTall;
            foreach (float x in lanes)
            {
                Picture(b, "RV gallery roll hole frame", V(x - half - HoleFrame, y, hole - .5f - HoleFrame), V(x + half + HoleFrame, top, hole - .5f));
                Picture(b, "RV gallery roll hole frame", V(x - half - HoleFrame, y, hole + .5f), V(x + half + HoleFrame, top, hole + .5f + HoleFrame));
                Picture(b, "RV gallery roll hole frame", V(x - half - HoleFrame, y, hole - .5f), V(x - half, top, hole + .5f));
                Picture(b, "RV gallery roll hole frame", V(x + half, y, hole - .5f), V(x + half + HoleFrame, top, hole + .5f));
            }
            for (float x = x0 + GrateEvery * .5f; x < x1; x += GrateEvery)
                Picture(b, "RV gallery grate", V(x - GrateBar * .5f, y, drain - 1f), V(x + GrateBar * .5f, y + .03f, drain + .2f));
        }
    }
}
