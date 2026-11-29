using System.Collections.Generic;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // R928 (spec v6 6), the mint: the mint landing (CP6) across the chasm from the terrace, where the great scales' north pans
    // let off; then the mint hall north of the hall's north wall (stone walls MintHallHalf either side from the wall's mouth
    // to the door wall, its roof at MintHallTop) and in it the coin chute ramp (V15) up from Terrace to Finale between
    // ridge-capped rails, its rolls coming down at the walker, the hall's floor beside it open pit. The ramp's top is the
    // balcony: that, the round door, the board and the runout are the Finale partial's; the landing's lips are the Cues
    // partial's (the rolls' hole glows are their spawner's own); CP6, the rolls' span and the signs are Course's; the hall's
    // north wall, the lintel over the mouth and the deep vault under the landing are the south half's (Shell, DeepVault).
    // Every number a machine, a validator or a bot also reads is RoyalVaultRules'.
    //
    //   Content
    //     RV mint landing, RV rail mint landing ...   the slab and its rails
    //     RV mint wall W, E, RV mint roof             the mint hall
    //     RV coin ramp, RV rail ramp W, E             the walking slope and its sloped rails
    //     RV ramp rolls                               RollingSpawner (seeded by the round): its rolls "RV ramp roll coin" and
    //                                                 "RV ramp roll bar", its hole glows "Cue ramp roll hole n"
    public static partial class RoyalVaultBuilder
    {
        public static partial class Names
        {
            // R928 (v6 6): the mint landing (CP6); the coin chute ramp's walking slope (its top is the balcony); the ramp's
            // RollingSpawner root and the prefix of every object it makes (its rolls "<prefix> coin" and "<prefix> bar"; its hole
            // glows "Cue ramp roll hole n", laid on the slope).
            public const string MintLanding = "RV mint landing", Ramp = "RV coin ramp", RampRolls = "RV ramp rolls", RampRoll = "RV ramp roll",
                                RampRollGlow = "Cue ramp roll hole";
        }

        static void Mint(CourseBuilder b, Transform section)
        {
            MintLanding(b);
            MintHall(b);
            Ramp(b);
        }

        // ------------------------------------------------------------------ the mint landing (v6 6, CP6)

        // R928 (v6 6): at Terrace, x MintLandingX0..X1, z MintLandingZ0..Z1. Rails just outside its west and east edges, over
        // the pit, and along its south edge, the chasm's, but for the two launch lips where the scales' north pans let off
        // (LipRails, as the terrace's north edge). Its north edge is the hall's north wall (NorthWallZ0) but for the mint hall's
        // mouth (|x| < MintHallHalf), railed there either side of the ramp's foot (RampX0..RampX1): beside the ramp the mint
        // hall's floor is pit. A king carpet up to the ramp's grate. CP6 covers it (Course).
        static void MintLanding(CourseBuilder b)
        {
            float x0 = F(R.MintLandingX0), x1 = F(R.MintLandingX1), z0 = F(R.MintLandingZ0), z1 = F(R.MintLandingZ1), y = F(R.Terrace), rail = F(R.RailThick);
            float mint = F(R.MintHallHalf), r0 = F(R.RampX0), r1 = F(R.RampX1);
            Slab(b, Names.MintLanding, x0, x1, z0, z1, y);
            Rail(b, "RV rail mint landing W", x0 - rail, x0, z0, z1, y);
            Rail(b, "RV rail mint landing E", x1, x1 + rail, z0, z1, y);
            LipRails(b, "RV rail mint landing S", x0 - rail, x1 + rail, z0 - rail, z0, y);
            Rail(b, "RV rail mint landing N-W", -mint, r0 - rail, z1, z1 + rail, y);
            Rail(b, "RV rail mint landing N-E", r1 + rail, mint, z1, z1 + rail, y);
            Carpet(b, "RV mint landing carpet", r0 + 1f, r1 - 1f, z0 + 1f, F(R.RampRollDrainZ) - 1.3f, y);
        }

        // ------------------------------------------------------------------ the mint hall

        // The mint hall's stone walls (MintHallHalf..+WallThick either side, from the pit's bottom to MintHallTop) from the hall's
        // north wall to the door wall's north face, and its shadowless roof over them (the scene's sun still lights every model;
        // the roof only hides the sky; the hall's lintel over its mouth is the Shell's). R928: under it, pictures - the deep
        // vault's floor on from the hall's (DeepVault lays the hall's, to NorthWallZ0) to the door wall's foot, and a pier under
        // the ramp. The board's and the runout's corridor walls are the Finale partial's.
        static void MintHall(CourseBuilder b)
        {
            float half = F(R.MintHallHalf), wall = F(R.WallThick), z0 = F(R.NorthWallZ0), z1 = F(R.DoorWallZ1), top = F(R.MintHallTop), pit = F(R.PitBottom);
            Block(b, "RV mint wall W", -half - wall, -half, pit, top, z0, z1);
            Block(b, "RV mint wall E", half, half + wall, pit, top, z0, z1);
            Shadowless(Picture(b, "RV mint roof", V(-half - wall, top, z0), V(half + wall, top + .5f, z1)));
            float floor = F(R.DeepFloorY);
            Picture(b, "RV deep floor", V(-half, floor - .5f, z0), V(half, floor, F(R.DoorWallZ0)));
            Piers(b, "ramp", R.RampX0, R.RampX1, R.RampZ0, R.RampZ1, R.Terrace, 1);
        }

        // ------------------------------------------------------------------ the coin chute ramp (v6 6, V15)

        // A painted walking slope (Names.Ramp: CourseFloor, sloped, NoClimb) from (RampZ0, Terrace) to (RampZ1, Finale),
        // RampDegrees, between sloped rails just outside its sides, each with its ridge cap along the slope. R928 (v6 6): its
        // top is the balcony's south edge (Finale partial), which is railed beside it, so the pits either side of the ramp are
        // closed all round - the mint landing's north rails, the ramp's rails, the balcony's south rails and the mint hall's
        // walls. Its rolls, the vault's one RollingSpawner now: on its own root in the section's frame, set up from
        // RoyalVaultRules' Ramp* values (RampRollLaneX, the ramp's three thirds, RollLaneWide wide; out of holes by its top at
        // RampRollHoleZ, down its own line (RampRollProfile*) at RollSpeed into a grate at its foot - a roll sinks into it over
        // its last metre, past RampRollDrainZ onto the landing, so the grate reaches a metre over the landing; a roll every
        // RampRollMinGap..RampRollMaxGap s from the round's seed and RampRollSalt (RoyalVaultRules.RampRollRules is the same
        // schedule), RollingSchedule always leaving a lane to step aside into). Big: a gold coin on edge (step aside), a
        // knockdown of RollBigKnockdown pushing RampRollBigPush back down the ramp and RampRollBigLift up; small: a gold bar log
        // (change lanes: uphill a hop does not clear it), a stagger of RollSmallPush back and RollSmallLift up. RollingSpawner
        // lays its hole glows flat at the hole's height; on the slope they are tilted onto it here (R927). The hole frames and
        // the grate are pictures on the slope: the grate reaches RampGrateOver past the drain line, its bars RampGrateBar wide
        // every RampGrateEvery; a hole's frame is RampHoleFrame wide and RampHoleFrameTall proud.
        const float RampGrateOver = .2f, RampGrateBar = .1f, RampGrateEvery = .5f, RampHoleFrame = .12f, RampHoleFrameTall = .04f;

        static void Ramp(CourseBuilder b)
        {
            float x0 = F(R.RampX0), x1 = F(R.RampX1), z0 = F(R.RampZ0), z1 = F(R.RampZ1), y0 = F(R.Terrace), y1 = F(R.Finale), rail = F(R.RailThick);
            b.Slope(Names.Ramp, x0, x1, z0, z1, y0, y1, SlabDeep, 0f, b.kit.floorChecker, true).AddComponent<CourseFloor>().sloped = true;
            RailAlongSlope(b, "RV rail ramp W", x0 - rail, x0, z0, y0, z1, y1);
            RailAlongSlope(b, "RV rail ramp E", x1, x1 + rail, z0, y0, z1, y1);
            RampRolls(b);
        }

        // The ramp's height at z (its own line; flat beyond its ends), whether z is on its slope, and the turn that lays a
        // picture on it there.
        static float RampY(float z) => F(R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, z));

        static bool OnSlope(float z) => z > F(R.RampZ0) && z < F(R.RampZ1);

        static Quaternion RampTilt(float z) => OnSlope(z) ? Quaternion.Euler(-F(R.RampDegrees), 0f, 0f) : Quaternion.identity;

        // A flat picture `tall` thick lying on the ramp (or a floor beyond its ends) over x0..x1, z0..z1: one piece each side of
        // an end it crosses, each laid on its own stretch.
        static void OnRamp(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float tall)
        {
            float foot = F(R.RampZ0), head = F(R.RampZ1), slope = Mathf.Cos(F(R.RampDegrees) * Mathf.Deg2Rad);
            var cuts = new List<float> { z0 };
            if (foot > z0 && foot < z1) cuts.Add(foot);
            if (head > z0 && head < z1) cuts.Add(head);
            cuts.Add(z1);
            for (int i = 1; i < cuts.Count; i++)
            {
                float a = cuts[i - 1], c = cuts[i], mid = (a + c) * .5f, run = OnSlope(mid) ? (c - a) / slope : c - a;
                YardKit.Box(b.parent, name, V((x0 + x1) * .5f, RampY(mid) + tall * .5f, mid), V(x1 - x0, tall, run), RoyalVaultLook.Greybox, Solid.None, RampTilt(mid));
            }
        }

        static void RampRolls(CourseBuilder b)
        {
            var lanes = new float[R.RampRollLaneX.Length];
            for (int i = 0; i < lanes.Length; i++) lanes[i] = F(R.RampRollLaneX[i]);
            var profile = new Vector2[R.RampRollProfileZ.Length];
            for (int i = 0; i < profile.Length; i++) profile[i] = new Vector2(F(R.RampRollProfileZ[i]), F(R.RampRollProfileY[i]));
            float wide = F(R.RollLaneWide), hole = F(R.RampRollHoleZ), drain = F(R.RampRollDrainZ);
            var spawner = b.Group(Names.RampRolls).gameObject.AddComponent<RollingSpawner>();
            spawner.Configure(new RollingSpawner.Setup
            {
                LaneX = lanes,
                LaneWidth = wide,
                HoleZ = hole,
                DrainZ = drain,
                Profile = profile,
                Speed = F(R.RollSpeed),
                Warning = F(R.RollWarning),
                MinGap = F(R.RampRollMinGap),
                MaxGap = F(R.RampRollMaxGap),
                Salt = R.RampRollSalt,
                BigDiameter = F(R.RollBigDiameter),
                BigLength = F(R.RollBigThick),
                BigPush = F(R.RampRollBigPush),
                BigLift = F(R.RampRollBigLift),
                BigKnockdown = F(R.RollBigKnockdown),
                SmallDiameter = F(R.RollSmallDiameter),
                SmallLength = F(R.RollSmallLength),
                SmallPush = F(R.RollSmallPush),
                SmallLift = F(R.RollSmallLift),
                SmallKnockdown = 0f,
                Picture = RoyalVaultLook.Greybox,
                Glow = RoyalVaultLook.CueRed,
                BlinkGlows = true,
                Name = Names.RampRoll,
                GlowName = Names.RampRollGlow,
            });
            // R927: the glows (built flat in Configure at the hole's height, their middle on the slope) laid on the slope.
            for (int i = 0; i < lanes.Length; i++)
            {
                var glow = spawner.transform.Find(Names.RampRollGlow + " " + (i + 1));
                if (glow != null) glow.localRotation = RampTilt(hole);
            }

            // A raised frame round each hole on the slope (the glow lies inside it) and the grate's bars across the foot.
            float half = wide * .5f, frame = RampHoleFrame;
            foreach (float x in lanes)
            {
                OnRamp(b, "RV ramp roll hole frame", x - half - frame, x + half + frame, hole - .5f - frame, hole - .5f, RampHoleFrameTall);
                OnRamp(b, "RV ramp roll hole frame", x - half - frame, x + half + frame, hole + .5f, hole + .5f + frame, RampHoleFrameTall);
                OnRamp(b, "RV ramp roll hole frame", x - half - frame, x - half, hole - .5f, hole + .5f, RampHoleFrameTall);
                OnRamp(b, "RV ramp roll hole frame", x + half, x + half + frame, hole - .5f, hole + .5f, RampHoleFrameTall);
            }
            float x0 = F(R.RampX0), x1 = F(R.RampX1);
            for (float x = x0 + RampGrateEvery * .5f; x < x1; x += RampGrateEvery)
                OnRamp(b, "RV ramp grate", x - RampGrateBar * .5f, x + RampGrateBar * .5f, drain - 1f, drain + RampGrateOver, .03f);
        }
    }
}
