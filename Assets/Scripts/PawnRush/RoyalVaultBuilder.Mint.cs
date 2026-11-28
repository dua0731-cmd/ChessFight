using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Act 3, "the Royal Mint" (R927, spec v5 4.1-4.6): fork 3 from the terrace's north edge (TerraceZ1) over the chasm (open
    // pit to ChasmZ1; a fall respawns at CP7) - three tipping chandeliers on the line ChandelierX from the gold launch lip
    // (near, hard) | two treasure carts shuttling between their docks (far, easy) - onto the mint landing (CP8, fork 3's
    // merge); then the mint hall (stone walls MintHallHalf either side from the hall's north wall to the door wall, its roof
    // at MintHallTop): the coin chute ramp up from Terrace to Mint between ridge-capped rails with its rolls coming down at
    // the walker, its top landing, and the minting line's three stamp dies between the line's walls. The scale room, the
    // balcony, the round door, the board and the runout are the Finale partial's; every cue of Act 3 (the decks' rims, the
    // dock lamps, the band lamps, the lips) is the Cues partial's; the checkpoints, the kill volumes, the spans and the signs
    // are Course's. Every number a machine, a validator or a bot also reads is RoyalVaultRules'.
    public static partial class RoyalVaultBuilder
    {
        static void Mint(CourseBuilder b, Transform section)
        {
            TerraceNorth(b);
            Chandeliers(b);
            Carts(b);
            MintLanding(b);
            MintHall(b);
            Ramp(b);
            MintingLine(b, section);
            ChasmDressing(b);
        }

        // ------------------------------------------------------------------ fork 3's start (v5 4.1)

        // The terrace's north edge (TerraceZ1) railed just outside it, over the chasm, from the west rail's outer face to the
        // east rail's (closing both corners), but for fork 3's ways on: the chandeliers' launch lip (ChandelierLipX0..X1) and
        // the two cart docks (CartX0..CartX1 of each track), whose edges meet the rails' ends flush.
        static void TerraceNorth(CourseBuilder b)
        {
            float y = F(R.Terrace), rail = F(R.RailThick), z = F(R.TerraceZ1);
            var gaps = new List<Vector2> { new Vector2(F(R.ChandelierLipX0), F(R.ChandelierLipX1)) };
            for (int k = 0; k < R.CartX0.Length; k++) gaps.Add(new Vector2(F(R.CartX0[k]), F(R.CartX1[k])));
            gaps.Sort((a, c) => a.x.CompareTo(c.x));
            float x = F(R.TerraceWestX0) - rail, end = F(R.TerraceX1) + rail;
            int n = 1;
            foreach (var gap in gaps)
            {
                if (gap.x > x) Rail(b, "RV rail terrace N-" + n++, x, gap.x, z, z + rail, y);
                x = Mathf.Max(x, gap.y);
            }
            if (end > x) Rail(b, "RV rail terrace N-" + n, x, end, z, z + rail, y);
        }

        // ------------------------------------------------------------------ V16 the chandeliers (risky fork 3)

        // Chandelier k: a VaultTipDeck root on its deck's top centre (ChandelierX, ChandelierTop, ChandelierZ[k]) tipping about
        // z by ChandelierAngle(k) (the west edge down), its deck ChandelierDiameter round and ChandelierThick deep (CourseFloor,
        // NoClimb, wet and pulling its riders downhill while steeper than ChandelierSlipAngle: off the west edge into the pit,
        // CP7; seen through while tipped). Its gaps along the line stay ChandelierGap at every tilt: the turning line is the
        // line itself. Riding it as pictures: the boss and six candle arms under the deck, their candles standing up outside the
        // rim, and a cage of four slender rods at the diagonals (clear of the way along the line) up to a crowned ring over head
        // height. Static pictures: each one's chain from the crown frame (ChandelierCrownY, hung from the hall's roof) down to a
        // hook over its cage, so it hangs whole while level and tips off its hook - nothing hung over a deck's middle can stay
        // on it, the turning line lying under everyone's feet. No hit: a tipping floor. The rims (ChandelierCue) are the Cues
        // partial's, the launch and landing lips too.
        const float CageTall = 2.2f, CageRing = .55f, CageCrown = .8f, HookOver = .85f, CandleOut = .15f;

        static void Chandeliers(CourseBuilder b)
        {
            float x = F(R.ChandelierX), top = F(R.ChandelierTop), d = F(R.ChandelierDiameter), thick = F(R.ChandelierThick);
            float crown = F(R.ChandelierCrownY), hook = top + CageTall + HookOver;
            for (int k = 0; k < R.ChandelierZ.Length; k++)
            {
                int kk = k;   // copied: the lambda keeps its own
                float z = F(R.ChandelierZ[kk]);
                string name = Names.Chandelier(kk);
                var root = Root(b, name, V(x, top, z));
                root.gameObject.AddComponent<VaultTipDeck>().Configure(t => R.ChandelierAngle(kk, t), R.ChandelierSlipAngle, d, thick,
                                                                       F(R.ChandelierSlideAssist), F(R.ChandelierSlideLimit),
                                                                       F(R.ChandelierThrowPush), F(R.ChandelierThrowLift), F(R.ChandelierThrowKnockdown),
                                                                       F(R.ChandelierThrowAngle));
                ChandelierLook(root, name, d * .5f, thick);
                YardKit.Ring(b.parent, name + " hook", V(x, hook, z), Vector3.forward, .18f, .06f, .06f, 12, RoyalVaultLook.Greybox, Solid.None);
                Picture(b, name + " chain", V(x - .06f, hook + .2f, z - .06f), V(x + .06f, crown, z + .06f));
            }
            // The crown frame over the three: a beam along the line, a crown on it over each chandelier, hung from the roof.
            float z0 = F(R.ChandelierZ[0] - R.ChandelierDiameter / 2), z1 = F(R.ChandelierZ[R.ChandelierZ.Length - 1] + R.ChandelierDiameter / 2);
            Picture(b, "RV chandelier frame", V(x - .3f, crown, z0), V(x + .3f, crown + .5f, z1));
            foreach (double at in R.ChandelierZ) Crown(b.parent, "RV chandelier frame crown", V(x, crown + .5f, F(at)), 1.2f, true);
            foreach (float z in new[] { z0 + .3f, z1 - .3f })
                Picture(b, "RV chandelier frame hanger", V(x - .12f, crown + .5f, z - .12f), V(x + .12f, F(R.ShellTop), z + .12f));
        }

        // A chandelier's pictures on its root: under the deck the boss and six arms out past the rim, each with a candle standing
        // up outside the rim (none on the line along z, where the jumps go); over it the cage's four rods at the diagonals, from
        // the rim's inner edge up to its ring, and the crown on the ring.
        static void ChandelierLook(Transform root, string name, float r, float thick)
        {
            var grey = RoyalVaultLook.Greybox;
            YardKit.Cylinder(root, name + " boss", V(0f, -thick - .35f, 0f), Vector3.up, 1.1f, .7f, grey, Solid.None);
            YardKit.Ball(root, name + " boss", V(0f, -thick - .75f, 0f), .6f, grey, Solid.None);
            for (int a = 0; a < 6; a++)
            {
                var turn = Quaternion.Euler(0f, 30f + a * 60f, 0f);
                float reach = r + CandleOut;
                YardKit.Box(root, name + " arm", turn * V(0f, -thick - .15f, (reach + .45f) * .5f), V(.1f, .1f, reach - .45f), grey, Solid.None, turn);
                YardKit.Cylinder(root, name + " candle", turn * V(0f, -thick + .2f, reach), Vector3.up, .16f, .7f, grey, Solid.None);
            }
            for (int a = 0; a < 4; a++)
            {
                var turn = Quaternion.Euler(0f, 45f + a * 90f, 0f);
                Vector3 foot = turn * V(0f, 0f, r - .15f), head = turn * V(0f, CageTall, CageRing), rod = head - foot;
                YardKit.Box(root, name + " cage", (foot + head) * .5f, V(.07f, .07f, rod.magnitude), grey, Solid.None, Quaternion.LookRotation(rod.normalized, Vector3.up));
            }
            YardKit.Ring(root, name + " cage ring", V(0f, CageTall, 0f), Vector3.up, CageRing, .08f, .08f, 16, grey, Solid.None);
            Crown(root, name + " crown", V(0f, CageTall + .04f, 0f), CageCrown, true);
        }

        // ------------------------------------------------------------------ V17 the treasure carts (safe fork 3)

        // Cart `track`: a VaultMover root on its deck's top centre at the south dock (CartX, CartTop, CartSouthZ0 + CartLong / 2)
        // sliding CartTravel along +z by CartAlong (docked south, rolled north, docked north, rolled back; track B half a cycle
        // on). The deck (CartX0..CartX1 by CartLong by CartThick, CourseFloor, NoClimb) carries its riders (IMovingSurface) and
        // docks flush with the terrace's edge and the mint landing's; its NoClimb side rims (CartRimThick by CartRimTall along its
        // x edges) each wear a ridge cap as a rail does (S-F2; its side CartRimThick / sqrt 2 x 1.02, so the turned bar just
        // covers the rim's top: no flat top to stand on); its ends are open for boarding. No hit: at 3.2 m/s at most it is a
        // moving floor, and it stops flush at each dock, so nothing is squeezed against a dock's edge; a pawn that steps off it
        // falls to the pit (CP7). Its wheels and buffers ride it as pictures; the two rails under each track and their posts down
        // to the deep vault are static pictures. The dock lips and lamps (CartCue) are the Cues partial's.
        const float WheelDiameter = .4f, WheelIn = .3f, TrackRail = .1f;

        static void Carts(CourseBuilder b)
        {
            float top = F(R.CartTop), thick = F(R.CartThick), longSide = F(R.CartLong), rimThick = F(R.CartRimThick), rimTall = F(R.CartRimTall);
            float cap = rimThick / Mathf.Sqrt(2f) * 1.02f, z0 = F(R.CartSouthZ0), wheelY = -thick - WheelDiameter * .5f;
            for (int track = 0; track < R.CartX0.Length; track++)
            {
                int tr = track;   // copied: the lambda keeps its own
                float x = F(R.CartX(tr)), wide = F(R.CartX1[tr] - R.CartX0[tr]);
                string name = Names.Cart(tr);
                var root = Root(b, name, V(x, top, z0 + longSide * .5f));
                root.gameObject.AddComponent<VaultMover>().Configure(V(0f, 0f, F(R.CartTravel)), t => R.CartAlong(tr, t));
                var deck = Part(root, Names.CartDeck, V(0f, -thick * .5f, 0f), V(wide, thick, longSide), Solid.NoClimb);
                deck.AddComponent<CourseFloor>();
                SeeThrough(deck);   // VaultMover: on while moving
                for (int s = -1; s <= 1; s += 2)
                {
                    string rim = Names.CartRim + (s < 0 ? " W" : " E");
                    float rx = s * (wide - rimThick) * .5f;
                    SeeThrough(Part(root, rim, V(rx, rimTall * .5f, 0f), V(rimThick, rimTall, longSide), Solid.NoClimb));
                    YardKit.Box(root, Names.Cap(rim), V(rx, rimTall, 0f), V(cap, cap, longSide), RoyalVaultLook.Greybox, Solid.NoClimb, Quaternion.Euler(0f, 0f, 45f));
                    for (int e = -1; e <= 1; e += 2)
                        YardKit.Cylinder(root, name + " wheel", V(s * (wide * .5f - WheelIn), wheelY, e * (longSide * .5f - .5f)), Vector3.right, WheelDiameter, .12f,
                                         RoyalVaultLook.Greybox, Solid.None);
                }
                for (int e = -1; e <= 1; e += 2)
                    Part(root, name + " buffer", V(0f, -thick - .12f, e * (longSide * .5f - .1f)), V(wide - .4f, .24f, .2f), Solid.None);
                TrackLook(b, name, x, wide, top - thick - WheelDiameter);
            }
        }

        // A track's two rails under its cart's wheels across the chasm and the posts carrying them up from the deep vault.
        static void TrackLook(CourseBuilder b, string name, float x, float wide, float railTop)
        {
            float z0 = F(R.ChasmZ0), z1 = F(R.ChasmZ1), deep = F(R.DeepFloorY);
            for (int s = -1; s <= 1; s += 2)
            {
                float rx = x + s * (wide * .5f - WheelIn);
                Picture(b, name + " rail", V(rx - TrackRail * .5f, railTop - .12f, z0), V(rx + TrackRail * .5f, railTop, z1));
            }
            Picture(b, name + " sleeper", V(x - wide * .5f, railTop - .3f, z0 + .3f), V(x + wide * .5f, railTop - .12f, z0 + .6f));
            Picture(b, name + " sleeper", V(x - wide * .5f, railTop - .3f, z1 - .6f), V(x + wide * .5f, railTop - .12f, z1 - .3f));
            foreach (float z in new[] { z0 + (z1 - z0) * .33f, z0 + (z1 - z0) * .67f })
            {
                Picture(b, name + " post", V(x - .2f, deep, z - .2f), V(x + .2f, railTop - .3f, z + .2f));
                Picture(b, name + " sleeper", V(x - wide * .5f, railTop - .3f, z - .15f), V(x + wide * .5f, railTop - .12f, z + .15f));
            }
        }

        // ------------------------------------------------------------------ the mint landing (v5 4.4, CP8)

        // At Terrace, x MintLandingX0..X1, z MintLandingZ0..Z1. Its south edge is the chasm's, open for the chandeliers' and the
        // carts' landings. Railed just outside its west edge and - R927, as the terrace's - in the 0.3 m slot to the hall's east
        // wall (the spec names the west and north edges only); its north edge is the hall's north wall (NorthWallZ0) but for the
        // mint hall's mouth (|x| < MintHallHalf), railed there either side of the ramp's mouth (RampX0..RampX1): beside the ramp
        // the mint hall's floor is pit. A king carpet up to the ramp's grate; piers below. CP8 covers it (Course).
        static void MintLanding(CourseBuilder b)
        {
            float x0 = F(R.MintLandingX0), x1 = F(R.MintLandingX1), z0 = F(R.MintLandingZ0), z1 = F(R.MintLandingZ1), y = F(R.Terrace), rail = F(R.RailThick);
            float mint = F(R.MintHallHalf), r0 = F(R.RampX0), r1 = F(R.RampX1);
            Slab(b, Names.MintLanding, x0, x1, z0, z1, y);
            Rail(b, "RV rail mint landing W", x0 - rail, x0, z0, z1, y);
            if (F(R.HallX1) > x1) Rail(b, "RV rail mint landing E", x1, F(R.HallX1), z0, z1, y);
            Rail(b, "RV rail mint landing N-W", -mint, r0 - rail, z1, z1 + rail, y);
            Rail(b, "RV rail mint landing N-E", r1 + rail, mint, z1, z1 + rail, y);
            Carpet(b, "RV mint landing carpet", r0 + 1f, r1 - 1f, z0 + 1f, F(R.RampRollDrainZ) - 1.3f, y);
            Piers(b, "mint landing", R.MintLandingX0, R.MintLandingX1, R.MintLandingZ0, R.MintLandingZ1, R.Terrace, 2);
        }

        // ------------------------------------------------------------------ the mint hall

        // The mint hall's stone walls (MintHallHalf..+WallThick either side, from the pit's bottom to MintHallTop) from the hall's
        // north wall to the door wall's north face, and its shadowless roof over them (the scene's sun still lights every model;
        // the roof only hides the sky; the hall's lintel over its mouth is the Shell's). The board's and the runout's corridor
        // walls are the Finale partial's.
        static void MintHall(CourseBuilder b)
        {
            float half = F(R.MintHallHalf), wall = F(R.WallThick), z0 = F(R.NorthWallZ0), z1 = F(R.DoorWallZ1), top = F(R.MintHallTop), pit = F(R.PitBottom);
            Block(b, "RV mint wall W", -half - wall, -half, pit, top, z0, z1);
            Block(b, "RV mint wall E", half, half + wall, pit, top, z0, z1);
            Shadowless(Picture(b, "RV mint roof", V(-half - wall, top, z0), V(half + wall, top + .5f, z1)));
        }

        // ------------------------------------------------------------------ the coin chute ramp (v5 4.5, V15)

        // A painted walking slope (Names.Ramp: CourseFloor, sloped, NoClimb) from (RampZ0, Terrace) to (RampZ1, Mint), RampDegrees,
        // between sloped rails just outside its sides, each with its ridge cap along the slope; then its top landing
        // (Names.RampTop, RampTopX0..X1 at Mint up to the minting line), railed just outside its south edge where it reaches past
        // the ramp's sides (its own sides are the minting line's walls, which start here). Its rolls: a RollingSpawner on its own
        // root in the section's frame set up from RoyalVaultRules' Ramp* values (RampRollLaneX, the ramp's three thirds,
        // RollLaneWide wide; out of holes by its top at RampRollHoleZ, down its own line (RampRollProfile*) at RollSpeed into a
        // grate at its foot - a roll sinks into it over its last metre, past RampRollDrainZ onto the landing, so the grate
        // reaches a metre over the landing; a roll every RampRollMinGap..RampRollMaxGap s from the round's seed and RampRollSalt,
        // RollingSchedule always leaving a lane to step aside into). Big: a gold coin on edge (step aside), a knockdown of
        // RollBigKnockdown pushing RampRollBigPush back down the ramp and RampRollBigLift up; small: a gold bar log (jump it), a
        // stagger of RollSmallPush back and RollSmallLift up. RollingSpawner lays its hole glows flat at the hole's height; on the
        // slope they are tilted onto it here (R927). The hole frames and the grate are pictures on the slope.
        const float RampGrateOver = .2f;

        static void Ramp(CourseBuilder b)
        {
            float x0 = F(R.RampX0), x1 = F(R.RampX1), z0 = F(R.RampZ0), z1 = F(R.RampZ1), y0 = F(R.Terrace), y1 = F(R.Mint), rail = F(R.RailThick);
            b.Slope(Names.Ramp, x0, x1, z0, z1, y0, y1, SlabDeep, 0f, b.kit.floorChecker, true).AddComponent<CourseFloor>().sloped = true;
            RailAlongSlope(b, "RV rail ramp W", x0 - rail, x0, z0, y0, z1, y1);
            RailAlongSlope(b, "RV rail ramp E", x1, x1 + rail, z0, y0, z1, y1);
            float t0 = F(R.RampTopX0), t1 = F(R.RampTopX1), line = F(R.MintLineZ0), wall = F(R.WallThick);
            Slab(b, Names.RampTop, t0, t1, z1, line, y1);
            if (x0 - rail > t0) Rail(b, "RV rail ramp top S-W", t0 - wall, x0 - rail, z1 - rail, z1, y1);
            if (t1 > x1 + rail) Rail(b, "RV rail ramp top S-E", x1 + rail, t1 + wall, z1 - rail, z1, y1);
            Piers(b, "ramp", R.RampX0, R.RampX1, R.RampZ0, R.RampZ1, R.Terrace, 1);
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
            float half = wide * .5f;
            foreach (float x in lanes)
            {
                OnRamp(b, "RV ramp roll hole frame", x - half - HoleFrame, x + half + HoleFrame, hole - .5f - HoleFrame, hole - .5f, HoleFrameTall);
                OnRamp(b, "RV ramp roll hole frame", x - half - HoleFrame, x + half + HoleFrame, hole + .5f, hole + .5f + HoleFrame, HoleFrameTall);
                OnRamp(b, "RV ramp roll hole frame", x - half - HoleFrame, x - half, hole - .5f, hole + .5f, HoleFrameTall);
                OnRamp(b, "RV ramp roll hole frame", x + half, x + half + HoleFrame, hole - .5f, hole + .5f, HoleFrameTall);
            }
            float x0 = F(R.RampX0), x1 = F(R.RampX1);
            for (float x = x0 + GrateEvery * .5f; x < x1; x += GrateEvery)
                OnRamp(b, "RV ramp grate", x - GrateBar * .5f, x + GrateBar * .5f, drain - 1f, drain + RampGrateOver, .03f);
        }

        // ------------------------------------------------------------------ the minting line (v5 4.6, V18)

        // At Mint, MintLineX0..X1 from the top landing to the scale room (Names.MintLine), between its walls (WallThick either
        // side, from the slab's underside to MintLineWallTop; R927: from RampZ1, so its top landing is walled too and its south
        // edge either side of the ramp railed - the spec gives the walls from the line's start), and its three stamp dies. The
        // pockets between the dies carry coin blanks (flat pictures); the frame over each die and the fly-wheels beside the line
        // are static pictures; the band lamps (StampCue) are the Cues partial's.
        static void MintingLine(CourseBuilder b, Transform section)
        {
            float x0 = F(R.MintLineX0), x1 = F(R.MintLineX1), z0 = F(R.MintLineZ0), z1 = F(R.MintLineZ1), y = F(R.Mint), wall = F(R.WallThick);
            float start = F(R.RampZ1), top = F(R.MintLineWallTop);
            Slab(b, Names.MintLine, x0, x1, z0, z1, y);
            Block(b, "RV minting line wall W", x0 - wall, x0, y - SlabDeep, top, start, z1);
            Block(b, "RV minting line wall E", x1, x1 + wall, y - SlabDeep, top, start, z1);
            for (int k = 0; k < R.StampZ.Length; k++) Stamp(b, section, k);
            for (int i = 0; i + 1 < R.StampZ.Length; i++)
            {
                float mid = F((R.StampPocketZ0(i) + R.StampPocketZ1(i)) / 2);
                for (float x = x0 + 1f; x < x1 - .5f; x += 1.25f)
                    YardKit.Cylinder(b.parent, "RV minting line blank", V(x, y + .01f, mid), Vector3.up, .5f, .02f, RoyalVaultLook.Greybox, Solid.None);
            }
            Piers(b, "minting line", R.MintLineX0, R.MintLineX1, R.RampZ1, R.MintLineZ1, R.Mint, 2);
        }

        // Stamp die k: a VaultMover root at the die's centre when up, lowered StampDrop by StampLowered(k) (its bottom from
        // StampDrop over the floor down onto it); the die box (StampAcross less 0.02 m - the line's whole width between its walls
        // - by StampTall by StampAlong, NoClimb, seen through while it moves); and the crown press's crush (Court's Press, PITFALLS
        // #95: one shell for the die) reaching StampCrushBeyond round the box and StampCrushBelow under it, its lane across the
        // line and alongShare 0, so the push StampCrushPush goes straight out of the die's z band toward the side the hips are
        // on (dead on its middle line, back along -z: centreSide 1), the press's lift, a knockdown of StampKnockdown from 3 m/s
        // (the die falls at 24 m/s), the floored pawn let through the box until it lifts. No wave: spec v5's crush only. Its
        // look rides it: a lid band, two straps and a ram up into the frame over it (pictures; the ram long enough to stay in
        // the frame with the die down).
        const float StampFrameDeep = .5f;

        static void Stamp(CourseBuilder b, Transform section, int k)
        {
            int kk = k;   // copied: the lambda keeps its own
            float across = F(R.StampAcross), along = F(R.StampAlong), tall = F(R.StampTall), y = F(R.Mint), z = F(R.StampZ[kk]);
            float x = F((R.MintLineX0 + R.MintLineX1) / 2), frame = F(R.MintLineWallTop) - StampFrameDeep, ram = frame - (y + tall) + .3f;
            var die = Root(b, Names.Stamp(kk), V(x, y + F(R.StampDrop) + tall * .5f, z));
            die.gameObject.AddComponent<VaultMover>().Configure(V(0f, -F(R.StampDrop), 0f), t => R.StampLowered(kk, t));
            var box = Part(die, Names.StampBox, Vector3.zero, V(across - .02f, tall, along), Solid.NoClimb);
            SeeThrough(box);   // VaultMover: on while moving
            Part(die, "RV stamp lid", V(0f, tall * .5f - .1f, 0f), V(across - .1f, .2f, along + .06f), Solid.None);
            foreach (float sx in new[] { -across * .3f, across * .3f })
                Part(die, "RV stamp strap", V(sx, 0f, 0f), V(.3f, tall + .04f, along + .08f), Solid.None);
            Part(die, "RV stamp ram", V(0f, tall * .5f + ram * .5f, 0f), V(.6f, ram, .6f), Solid.None);

            float beyond = F(R.StampCrushBeyond), below = F(R.StampCrushBelow);
            var crush = YardKit.Shell(die, Names.Hit(Names.Stamp(kk)), V(0f, -below * .5f, 0f),
                                      V(across + 2f * beyond, tall + below, along + 2f * beyond), F(R.StampCrushPush));
            crush.lane = Lane(crush, 90f);   // its forward the section's +x
            crush.alongShare = 0f;
            crush.centreSide = 1f;
            crush.solid = box.GetComponent<BoxCollider>();
            crush.onFloor = false;
            crush.judgePart = true;
            crush.fromCentre = true;
            crush.speedScale = 0f;
            crush.maxPush = F(R.StampCrushPush);
            crush.lift = 1.5f;   // the crown press's
            crush.replaceSpeed = true;
            crush.knockdownSpeed = 3f;
            crush.knockdownSeconds = F(R.StampKnockdown);
            crush.cooldown = .5f;   // longer than the fall: one hit a landing
            crush.ghostSeconds = F(R.StampSit) + .6f;   // through the die until it lifts
            crush.course = section;
            crush.forwardShare = .6f;

            // The frame over the die (a beam on the line's walls' tops, the ram's guide) and a fly-wheel beside the line each side,
            // between its wall and the mint hall's.
            float wall = F(R.WallThick), x0 = F(R.MintLineX0) - wall, x1 = F(R.MintLineX1) + wall, hall = F(R.MintHallHalf);
            Picture(b, "RV stamp frame " + (kk + 1), V(x0, frame, z - .45f), V(x1, frame + StampFrameDeep, z + .45f));
            foreach (float fx in new[] { (x0 - hall) * .5f, (x1 + hall) * .5f })
            {
                YardKit.Cylinder(b.parent, "RV stamp flywheel " + (kk + 1), V(fx, frame + 1.6f, z), Vector3.right, 2.4f, .3f, RoyalVaultLook.Greybox, Solid.None);
                YardKit.Cylinder(b.parent, "RV stamp flywheel " + (kk + 1) + " hub", V(fx, frame + 1.6f, z), Vector3.right, .5f, .5f, RoyalVaultLook.Greybox, Solid.None);
            }
        }

        // ------------------------------------------------------------------ the deep vault under the chasm (pictures)

        // Free pillars, treasure piles and a knight's head in the chasm's open pit, beside fork 3's two ways (not under a deck or a
        // track), all under DressingTop.
        static void ChasmDressing(CourseBuilder b)
        {
            float floor = F(R.DeepFloorY), top = F(R.DressingTop);
            foreach (var at in new[] { V(-16f, 0f, 129f), V(1.5f, 0f, 125f), V(1.5f, 0f, 133f), V(22f, 0f, 128f) })
            {
                b.Cylinder("RV deep pillar", V(at.x, floor, at.z), 2.2f, top - floor, RoyalVaultLook.Greybox, false);
                b.Cylinder("RV deep pillar capital", V(at.x, top - .6f, at.z), 3f, .6f, RoyalVaultLook.Greybox, false);
            }
            foreach (var at in new[] { V(-3f, 0f, 129f), V(21f, 0f, 134f), V(-18f, 0f, 135f) })
            {
                YardKit.Cone(b.parent, "RV deep treasure", V(at.x, floor, at.z), 4.5f, 2.6f, RoyalVaultLook.Greybox);
                YardKit.Cone(b.parent, "RV deep treasure", V(at.x + 1.8f, floor, at.z + 1.2f), 2.6f, 1.6f, RoyalVaultLook.Greybox);
            }
            KnightHead(b, V(5f, floor, 130f));
        }
    }
}
