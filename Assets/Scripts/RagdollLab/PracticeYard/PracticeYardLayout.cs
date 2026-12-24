using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The practice yard's numbers (R870, Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md): the map is the tutorial's (the
    /// ragdoll lab's LabLayout plus the tutorial's dressing), so the perches stand on its floor, its 3 m wall and its 5 m
    /// platform; the eagles fly inside the castle's outer wall. Every number the eagles fly by is here too, to tune in one
    /// place (values from the design's §5-2, to be set by feel in Unity).
    /// </summary>
    public static class PracticeYardLayout
    {
        public struct Perch
        {
            public string name;
            public Vector3 top;      // the middle of the dais's top
            public float yaw;        // the way the eagle faces on it (degrees from +Z toward +X)
        }

        // Three perches, all in sight of the start (user 11-27: "독수리가 3개가 있는데"), each with its own way up:
        //   the yard perch on the main floor west of the start - walked to;
        //   the wall perch on the 3 m wall's top (east) - the tutorial's climb (the 4 m wall is past one stamina bar);
        //   the platform perch on the 5 m platform (west) - up the 15 degree slope.
        public static readonly Perch[] Perches =
        {
            // R898 (user 11-28: "독수리를 체스판에 가까운 거 1개를 지워 2개 배치"): the yard perch beside the chess board
            // (at (-9, -2)) is gone; two eagles.
            new Perch { name = "Wall perch", top = new Vector3(LabLayout.WallFrontX + LabLayout.WallDepth * 0.5f, LabLayout.WallHeights[1] + DaisHeight, LabLayout.WallZ[1]), yaw = 270f },
            new Perch { name = "Platform perch", top = new Vector3((LabLayout.PlatformEdgeX + LabLayout.PlatformBackX) * 0.5f, LabLayout.PlatformHeight + DaisHeight, -6f), yaw = 90f },
        };

        public const float DaisHeight = 0.3f, DaisSize = 3.2f;
        /// <summary>The eagle stands this far behind the dais's middle; the gold ring where the pawn gets on is this far in
        /// front (along the perch's facing).</summary>
        public const float EagleBack = 0.75f, RingAhead = 0.95f;
        public const float RingRadius = 0.75f;
        /// <summary>Standing in the ring this long (hips within RingRadius + MountSlack) gets the pawn on.</summary>
        public const float MountHold = 0.5f, MountSlack = 0.35f;
        /// <summary>R882: the use key in the ring gets the pawn on - a hop up onto the back this long and this high.</summary>
        public const float BoardTime = 0.55f, BoardHop = 0.55f;
        /// <summary>R882: a grab that took nothing with a pawn within this of the feet says "closer", else "find one".</summary>
        public const float TalonNear = 7f;
        /// <summary>R874: the crouch on the perch before it leaps (YardEagle.Anim).</summary>
        public const float CrouchTime = 0.18f;

        // ---- flight (m, m/s, degrees, seconds) ----
        // R872 (user 11-27: "조작감을 좀 더 무겁게"): a big bird with weight - it comes up to speed and stops slowly, its
        // heading swings round with its own inertia (TurnAccel) and never as fast as the view, its path carries on the
        // old way for a moment through a turn (Carry), climbing costs speed and diving gives it (ClimbCost).
        public const float GlideSpeed = 7f, FlapSpeed = 11f, DiveSpeed = 16f;        // no key / forward held / sprint held
        public const float Accel = 4f, Brake = 5f;                                     // m/s per second toward the speed wanted
        public const float TurnRate = 95f, DiveTurnRate = 60f, HoverTurnRate = 120f;   // the heading's fastest turn: flying / in a dive / hovering
        public const float TurnAccel = 240f, TurnGain = 2.4f;                          // degrees/s2 the turn builds and fades; turn rate wanted per degree off the view
        public const float Carry = 0.35f;                                              // s: how long the path takes to follow the nose
        public const float LevelPitch = 12f;                                           // the camera's pitch that flies level
        public const float ClimbGain = 1.1f, MaxClimb = 45f, ClimbDeadZone = 4f;       // degrees of climb per degree of camera pitch
        public const float ClimbRate = 55f;                                            // degrees/s the nose comes up or down
        public const float ClimbCost = 5f;                                             // m/s lost climbing straight up (gained diving)
        public const float HoverClimb = 3.5f;                                          // m/s up or down hovering (slow) by the camera
        public const float VerticalAccel = 8f;
        public const float BoostSpeed = 6.5f, BoostDecay = 6f, BoostCooldown = 1.2f;  // the jump key's flap up
        public const float StrafeSpeed = 3.5f, StrafeAccel = 6f;                       // left / right: sideways with a bank
        public const float BodyRadius = 0.55f;                                         // what hits walls and the floor
        public const float MinClearance = 1.1f;                                        // the body's middle above whatever is below
        public const float CeilingY = 18f;                                             // the highest it flies (the design's 18 m)
        public const float WaterTopY = -7f;                                            // the moat's surface (TutorialLayout.MoatCenter/Size)

        // ---- where it flies (R872, user 11-27: "독수리 비행 범위를 성벽 외곽까지") ----
        // The whole castle: out to the inner face of the outer wall (ArtSource/Tutorial/tu_map_v1.py: the courtyard rim's
        // inner edge RIM_IN = x -52..47, z -47..42, the rim RIM_W = 6 m wide, the wall 0.96 m deep on its outer edge).
        // The wall, its towers and the rim's paving are drawn only (the map's look has no colliders), so they are kept
        // clear of by these numbers: the box, the towers' circles, and the rim's top as a floor outside the moat.
        public const float CastleMinX = -58f, CastleMaxX = 53f, CastleMinZ = -53f, CastleMaxZ = 48f;   // the wall's outer edge
        public const float WallKeepOff = 2.2f;                                         // the wall's depth, half a wing and a little
        public static readonly Vector2 FlyMin = new Vector2(CastleMinX + WallKeepOff, CastleMinZ + WallKeepOff);
        public static readonly Vector2 FlyMax = new Vector2(CastleMaxX - WallKeepOff, CastleMaxZ - WallKeepOff);
        public const float FlyPushBand = 5f;                                           // pushed back in from this far inside the box
        public static readonly Vector2 MoatMin = new Vector2(-52f, -47f), MoatMax = new Vector2(47f, 42f);   // RIM_IN: below the rim's top it stays inside
        public const float RimTopY = 0f;                                               // the rim's paving, outside the moat
        const float TowerIn = 0.96f;                                                   // the towers stand this far in from the wall's edge
        public static readonly Vector2[] Towers =
        {
            new Vector2(CastleMinX + TowerIn, CastleMinZ + TowerIn), new Vector2(CastleMaxX - TowerIn, CastleMinZ + TowerIn),
            new Vector2(CastleMaxX - TowerIn, CastleMaxZ - TowerIn), new Vector2(CastleMinX + TowerIn, CastleMaxZ - TowerIn),
            new Vector2((CastleMinX + CastleMaxX) * 0.5f, CastleMinZ + TowerIn),
            new Vector2(CastleMinX + TowerIn, (CastleMinZ + CastleMaxZ) * 0.5f), new Vector2(CastleMaxX - TowerIn, (CastleMinZ + CastleMaxZ) * 0.5f),
        };
        public const float TowerRadius = 2.75f, TowerTopY = 10f;
        // R876, for the unseen walls that stop the camera (PracticeYardCourse.BuildUnseenWalls): the moat's floor
        // (tu_map_v1.py MOAT_Z), the outer wall's depth and height (the kit's CastleWall, 0.96 x 3.88 m).
        public const float MoatFloorY = -14f, CastleWallDepth = 0.96f, CastleWallHeight = 3.9f;

        // ---- its body for everything else (R872, user 11-27: "독수리에 충돌 판정") ----
        // A capsule along the body and a ball at the head, kinematic: pawns bump into it, stand on it and are knocked by
        // it in flight; its rider passes through it.
        public const float ShellRadius = 0.5f, ShellLength = 1.9f, ShellHeadRadius = 0.3f;
        public const float RiderClear = 2.2f;                                          // a rider who got off touches it again from this far

        // ---- the moat (R873, user 11-27: the inner walls were flown through; the feet skim the water) ----
        public const float MoatWallReach = 0.85f;                                      // the body and the moat walls' arches and buttresses
        public const float SkimFrom = 2.2f;                                            // lower than this over the water the legs come down
        public const float SkimDip = -0.20f, SkimTouch = 0.34f;                        // the ankles this deep at the lowest (above it: the talons hang lower); ankles this near the water have their talons in it
        public static readonly Vector3 SkimLegs = new Vector3(12f, -14f, 10f);         // thigh, shank, foot let down to the water (EagleRig's leg shapes)
        public const float SkimFootBend = 38f, SkimShankBend = 16f;                    // degrees the water bends the feet and shanks back at flapping speed
        public const float SprayPerMetre = 12f, WakePerMetre = 2.2f;                    // drops and rings per metre skimmed

        // ---- the talons and the bots (R877, the design's §5-3: a pawn below taken and carried) ----
        public const float TalonWindow = 0.4f, TalonRest = 1.2f;                         // s the talons stay open after the grab key; s they rest after taking nothing
        public const float TalonAbove = 0.4f, TalonDrop = 1.6f, TalonEarly = 0.3f;     // R878: a pawn from this far over the feet to this far under them is taken; a press this long before the talons are rested still counts
        public const float TalonReach = 0.95f;   // R884 (user 11-28: harder again): 1.2 -> 0.95, the drop 2.1 -> 1.6, the window 0.5 -> 0.4, the rest 1 -> 1.2;   // R883 (user 11-28: a little harder): 1.4 -> 1.2, the drop 2.6 -> 2.1, the window 0.55 -> 0.5
        /// <summary>R883: the camera stays this far over the moat's water in the yard (its waves rise over WaterZone's 0.3 m).</summary>
        public const float CameraOverWater = 1f;                                          // m from the feet to a pawn's hips or chest
        public const float CarryTime = 5f, SpareTime = 8f;                             // s a pawn is carried at most; s it cannot be taken again after
        public const float CarrySlow = 0.7f, CarryCeilingY = 10f, CarryLift = 1.1f;    // carrying: slower, lower, higher off the floor
        public const float ClawHang = 0.12f;                                           // m the chest hangs from the feet once drawn in
        /// <summary>Where the practice bots walk (x, z: the main floor's north half, clear of the tutorial's hurdles and bar).</summary>
        public static readonly Rect BotYard = new Rect(-11f, 2f, 24f, 8.5f);
        // R898 (user 11-28: "봇을 1명을 줄이고 … 맵 전체를 왔다갔다"): three, and they walk wherever the map's floors
        // take them (BotRoam: everything inside the moat's rim; PracticeYardBots finds the floor itself). BotYard is
        // only where they start.
        public static readonly Vector3[] BotHomes = { new Vector3(-8f, 0f, 4f), new Vector3(-2f, 0f, 8f), new Vector3(8f, 0f, 6f) };
        public static readonly Rect BotRoam = new Rect(-50f, -45f, 95f, 85f);
        /// <summary>R899 (the design's §4 "사람이 적을 때 … 4명까지 채운다"): bots fill the yard up to this many pawns - alone 3
        /// bots, two players 2, three 1, four or more none.</summary>
        public const int BotFill = 4;
        /// <summary>R911 (user 11-28: "비행이 높으면 아무 표시 하지 말고 낮게 비행 할 때 표시를"): the eagle's aim on the ground
        /// shows in full with its body up to this many metres over the floor, fading out by the second (the talons take
        /// from about 3.5 m; a swoop is seen coming from 6 m).</summary>
        public const float AimLowY = 6f, AimGoneY = 8f;
        /// <summary>R900 (user 11-28: "봇은 체스 미니게임이나 피아노 구역에는 오지 않게"): the practice bots keep this far
        /// off the chess board's frame and the keyboard's keys and pads (PracticeYardBots.Barred).</summary>
        public const float BotKeepOff = 1.5f, ChessFrameRim = 0.6f;

        // ---- the chess board (R887: a whole game against the computer; R886's darts and sandbag were taken out again -
        // user 11-28: "샌드백이랑 인간다트는 재미가 없어 지워주고") ----
        /// <summary>The big chess board: its middle on the main floor's south-west, a square's side, the level pads' radius.</summary>
        public static readonly Vector3 ChessCentre = new Vector3(-9f, 0f, -9.6f);
        public const float ChessSquare = 1.2f, ChessPadRadius = 0.6f;

        // ---- the big keyboard and the clone loop (R890, the design's §6-C) ----
        /// <summary>Where the keyboard lies: on the east floor behind the training walls (the main floor has no room: the
        /// tutorial's tunnel stands where it was first put), its front - where the player stands and its pads are -
        /// toward the yard (west). The numbers after these are in the keyboard's own frame, as if it lay with its lowest
        /// note to the east and its front to the north (YardPiano.ToWorld turns and places them).</summary>
        public static readonly Vector3 PianoPlace = new Vector3(32f, 0f, 0f);
        public const float PianoYaw = 270f;
        public const float PianoEastX = 13.5f, PianoKeyWidth = 0.8f, PianoFrontZ = -11.4f, PianoBackZ = -14.2f;
        public const float PianoBlackFrontZ = -12.6f, PianoBlackWidth = 0.46f;
        /// <summary>The loop: its length (eight bars at LoopBpm), how many clones, how far a recorded note is drawn toward
        /// the nearest sixteenth (0 as played .. 1 right on it), and its two pads in the keyboard's row of pads.</summary>
        public const float LoopSeconds = 16f, LoopBpm = 120f, LoopSnap = 0.7f;
        public const int MaxClones = 4;
        public static readonly Vector3 LoopRecordPad = new Vector3(1.9f, 0f, PianoFrontZ + 1.3f), LoopClearPad = new Vector3(0.4f, 0f, PianoFrontZ + 1.3f);

        // ---- the other pieces and the two sides (R1159, YardPieces) ----
        /// <summary>The row of pieces between the chess board and the snow: the first pad's middle, how far apart they stand
        /// (along +x), and how far behind its pad (north) each piece stands on its little base.</summary>
        public static readonly Vector3 PieceRow = new Vector3(-12.9f, 0f, -0.75f);
        public const float PieceApart = 1.45f, PieceBehind = 1.35f;
        /// <summary>What a figure takes up (m, from its middle), for the players and the snowballs.</summary>
        public const float PieceBodyRadius = 0.36f, PieceBodyHeight = 1.1f;

        // ---- the snow and the snowball fight (R1159, YardSnow; user 12-24: "지금 겨울 시즌이잖아") ----
        /// <summary>The winter's snow lies in the yard and can be thrown. false: the yard as it is out of season.</summary>
        public static readonly bool Winter = true;
        /// <summary>Where it lies (YardSnowField): drifts as (middle x, middle z, half width, half depth). The main floor's north
        /// half - where the bots start, clear of the hurdles and the climbing walls - and the west floor between the slopes.</summary>
        public static readonly Vector4[] SnowDrifts =
        {
            new Vector4(-6.6f, 7.5f, 7.6f, 4.6f), new Vector4(6.2f, 7.6f, 7.0f, 4.5f), new Vector4(0f, 5.9f, 4.6f, 2.9f),
            new Vector4(-22.4f, 8.6f, 6.9f, 5.0f),
        };
        /// <summary>The thickest it lies (m), and how much of it has to be under the feet to take some up (0..1).</summary>
        public const float SnowDeep = 0.11f, SnowEnough = 0.35f;
        public const float SnowballRadius = 0.105f;
        /// <summary>A throw: m/s, its own fall (m/s2, a little quicker than the world's so the arc shows), how far off the view is
        /// looked along for what a player aims at, how far ahead it aims when there is nothing (m), and how long a ball flies at
        /// most (s). About 27 m far.</summary>
        public const float SnowSpeed = 18f, SnowFall = 12f, SnowAimFar = 40f, SnowAimSky = 14f, SnowFlies = 4f;
        /// <summary>What a snowball does: m/s it shoves, s it sways. With a stone in it: m/s, s on the ground - and for so long
        /// after one another stone only counts as snow.</summary>
        public const float SnowPush = 1.6f, SnowSway = 0.25f, StonePush = 3.2f, StoneDown = 1f, StoneSpare = 4f;
        /// <summary>s the snow sticks to whoever it hit, and lies where it hit the map.</summary>
        public const float SnowSticks = 6f, SnowLies = 8f;

        public const float DismountHold

 = 0.6f;                                        // the skill key held this long gets off
        public const float HopOffHeight = 3.5f;                                        // lower than this above the floor: off right there
        public const float ReturnSpeed = 9f, ReturnCruiseY = 9f;                        // flying home on its own
        public const float CryCooldown = 3f;
    }
}
