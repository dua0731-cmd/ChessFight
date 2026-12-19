using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush
{
    // What makes the royal clock tower a section of the round (R1082): eighteen checkpoints (the design's, each right
    // before what fails often), the floors that end a run - the sand under the pendulum (2 s), the net under the noon
    // chime hammers (3.5 s: a wrong lever's cost), the clockmakers' floor (1.5 s: R1082, a dive off a drum reaches it and
    // nothing leads on from it) and a deep one under it all - the progress path, the beats, the signs and the arrows. A
    // fall of more than 8 m (down the weight shaft, off the bell frame, off the dial) is the character's own
    // FallDistanceRespawn - R1098 (12-18 Steam test): no character carried it until then (since R86); every pawn does
    // now, and it measures in the tower because the tower puts itself under it (RoyalClockTowerSection.FallRuleArea).
    public static partial class RoyalClockTowerBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            b.Trigger<KillVolume>("CT kill volume (deep)", V(-60f, -32f, -20f), V(60f, -30f, 100f));
            b.Trigger<KillVolume>("CT sand under the pendulum (2 s)", V(X0, SandY - .1f, PitZ0), V(X1, SandY + .9f, PitZ1)).SetRespawnDelay(T.SandDelay);
            b.Trigger<KillVolume>("CT net under the hammers (3.5 s)", V(-WellHalf, NetY - RopeNet.Deepest - .4f, WalkZ1), V(WellHalf, NetY + .8f, NorthWalkZ0)).SetRespawnDelay(T.NetDelay);
            // The clockmakers' floor (out of the way, nothing leads on from it): a clockmaker shows whoever lands there out.
            b.Trigger<KillVolume>("CT the clockmakers' floor (1.5 s)", V(ShaftX1 + .3f, MachineY, Z0), V(X1, MachineY + .8f, Z1)).SetRespawnDelay(T.Respawn);
            ProgressRoute(b);
            Signs(b);
        }

        // ------------------------------------------------------------------ checkpoints

        // A checkpoint at `at` facing `yaw`, its six respawn spots across `width`, its trigger the box x0 .. x1, z0 .. z1
        // (the section's frame) 3 m up from its floor. Yaws in steps of 90 degrees.
        static void Cp(CourseBuilder b, int n, Vector3 at, float yaw, float width, float x0, float x1, float z0, float z1)
        {
            var cp = b.Checkpoint(n, at, yaw, width);
            var back = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f));
            Vector3 centre = back * (V((x0 + x1) * .5f, at.y + 1.5f, (z0 + z1) * .5f) - (at + Vector3.up * 1.5f));
            CourseBuilder.CheckpointBox(cp, centre, YardKit.Abs(back * V(x1 - x0, 3f, z1 - z0)));
        }

        static void Checkpoints(CourseBuilder b)
        {
            float zs = FrameZ0 + BeamW;
            Cp(b, 0, V(0f, 0f, 1f), 0f, 10f, -YardHalf, YardHalf, Wall, 3f);                                           // the clock yard
            Cp(b, 1, V(CausewayX, 0f, 22f), 0f, 5f, WeightWallHalf, X1, Z0, PitZ0);                                    // the east causeway's head
            Cp(b, 2, V(-CausewayX, 0f, 50.5f), 180f, 4f, X0, 0f, PitZ1, P1Z0);                                         // the west causeway's head
            Cp(b, 3, V(-5f, DeckY, 19.1f), 0f, 3f, P0X0, P0X1, Z0, P0Z1);                                              // the drums' south platform
            for (int i = 0; i + 1 < T.Drums; i++)                                                                      // the bearing blocks
            {
                float z0 = T.BearingStart(i);
                Cp(b, 4 + i, V(T.DrumX, DeckY, z0 + T.Bearing * .5f), 0f, 1.2f, T.DrumX - BearingHalf, T.DrumX + BearingHalf, z0, z0 + T.Bearing);
            }
            Cp(b, 6, V(-6.5f, DeckY, 52.7f), 270f, 2.4f, P1X0, P1X1, P1Z0, Z1);                                        // the drums' north platform
            Cp(b, 7, V(-15.3f, BeamY, 38.3f), 180f, 1.2f, X0, FrameX0 + BeamW, LoftHeadZ0, FrameZ1);                   // the loft stair's head
            Cp(b, 8, V(-14f, BeamY, 22f), 90f, 1.2f, FrameX0, FrameX0 + BeamW, FrameZ0, zs);                           // the frame's south-west corner
            Cp(b, 9, V(-3f, BeamY, 22f), 90f, 1.2f, FrameX1 - BeamW, FrameX1, FrameZ0, zs);                            // the frame's south-east corner
            Cp(b, 10, V(6f, BeamY, 19.6f), 180f, 2.6f, BracketX0, BracketX1, LouvreZ1, BracketZ1);                     // the louvres' bracket
            Cp(b, 11, V(0f, TopY, 21.5f), 0f, 10f, X0, X1, TopGapZ1, WalkZ1);                                          // the top's south walk
            for (int k = 0; k + 1 < T.Rows; k++)                                                                       // the beams between the rows
            {
                float z0 = T.RowStart(k) + T.LeverL;
                Cp(b, 12 + k, V(0f, TopY, z0 + T.RowBeam * .5f), 0f, 4f, -WellHalf, WellHalf, z0, z0 + T.RowBeam);
            }
            Cp(b, 16, V(0f, TopY, 52.7f), 0f, 10f, X0, X1, NorthWalkZ0, Z1);                                           // the top's north walk (over XII)
            Vector2 iii = T.Numeral(3);
            Cp(b, 17, V(iii.x, iii.y, (DialZ0 + LedgeZ1) * .5f), 180f, 1.6f, iii.x - LedgeHalf, iii.x + LedgeHalf, DialZ0, LedgeZ1);   // III's ledge
        }

        // ------------------------------------------------------------------ the progress path

        // One route (royal_clock_tower_layout.py WAY, with R1082's three stair flights, the loft stair's 15 m and the sill).
        static void ProgressRoute(CourseBuilder b)
        {
            var route = new List<Vector3>();
            var legs = new List<string>();
            void P(string beat, float x, float y, float z)
            {
                route.Add(V(x, y, z));
                legs.Add(beat);
            }
            float z1 = (Z0 + Flight1Z1) * .5f, z2 = (Flight2Z0 + Flight2Z1) * .5f, z3 = (Z0 + P0Z1) * .5f, lx = (X0 + LoftStairX1) * .5f;
            float bz = FrameZ0 + BeamW * .5f, bx = FrameX0 + BeamW * .5f, lz = (DialZ0 + LedgeZ1) * .5f;
            P(BeatYard, 0f, 0f, 0f);
            P(BeatYard, 0f, 0f, 8f);
            P(BeatYard, 4f, 0f, 17f);
            P(BeatPit, 4f, 0f, 19f);
            P(BeatPit, CausewayX, 0f, 22f);
            P(BeatPit, CausewayX, 0f, PitZ0);
            P(BeatPit, CausewayX, 0f, PitZ1);
            P(BeatPit, CausewayX, 0f, 50f);
            P(BeatPit, -CausewayX, 0f, 50f);
            P(BeatPit, -CausewayX, 0f, PitZ1);
            P(BeatPit, -CausewayX, 0f, PitZ0);
            P(BeatStair, -5f, 0f, 23f);
            P(BeatStair, -15f, 0f, 22f);
            P(BeatStair, -15f, 0f, z1);
            P(BeatStair, FlightFootX, 0f, z1);
            P(BeatStair, LandingAX0, LandingAY, z1);
            P(BeatStair, -1.6f, LandingAY, 19.5f);
            P(BeatStair, -1.6f, LandingAY, z2);
            P(BeatStair, LandingAX0, LandingAY, z2);
            P(BeatStair, FlightFootX, MachineY, z2);
            P(BeatStair, -15f, MachineY, 20.6f);
            P(BeatStair, -15f, MachineY, z3);
            P(BeatStair, FlightFootX, MachineY, z3);
            P(BeatStair, P0X0, DeckY, z3);
            P(BeatDrums, T.DrumX, DeckY, 19.6f);
            P(BeatDrums, T.DrumX, DeckY, T.DrumZ0);
            P(BeatDrums, T.DrumX, DeckY, T.DrumStart(T.Drums - 1) + T.DrumL);
            P(BeatLadders, T.DrumX, DeckY, 52.7f);
            P(BeatLadders, -9.6f, DeckY, 52.7f);
            P(BeatLadders, -9.6f, LoftY, 52.7f);
            P(BeatLadders, -10.6f, LoftY, 52.7f);
            P(BeatLadders, lx, LoftY, LoftStairFootZ - .3f);
            P(BeatLadders, lx, BeamY, LoftStairHeadZ);
            P(BeatBell, lx, BeamY, 38.3f);
            P(BeatBell, bx, BeamY, 38.3f);
            P(BeatBell, bx, BeamY, bz);
            P(BeatBell, FrameX1 - BeamW * .5f, BeamY, bz);
            P(BeatLouvres, 6f, BeamY, bz);
            P(BeatLouvres, 6f, BeamY, 18.7f);
            P(BeatLouvres, 6f, TopY, 18.7f);
            P(BeatLouvres, 6f, TopY, 17.4f);
            P(BeatHammers, 6f, TopY, 19.6f);
            P(BeatHammers, 0f, TopY, 21.5f);
            P(BeatHammers, 0f, TopY, WalkZ1);
            P(BeatHammers, 0f, TopY, NorthWalkZ0);
            P(BeatDial, 0f, TopY, 53f);
            for (int k = 0; k < T.Ledges; k++)
            {
                Vector2 n = T.Numeral(k);
                P(BeatDial, n.x, n.y, lz);
            }
            P(BeatBridge, (PorchX0 + PorchX1) * .5f, BridgeY, 57.2f);
            P(BeatBridge, (PorchX0 + PorchX1) * .5f, BridgeY, 59.5f);
            P(BeatBridge, 0f, BridgeY, 62f);
            P(BeatBridge, 0f, ExitY, ExitZ);

            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            var points = route.ToArray();
            go.AddComponent<ProgressPath>().Configure(points, (Vector3[])points.Clone(), legs.ToArray());
        }

        // ------------------------------------------------------------------ beats

        const string BeatYard = "0 시계 마당", BeatPit = "1 진자 구덩이", BeatStair = "1→2 계단", BeatDrums = "2 감는 드럼", BeatLadders = "2→3 기름칠 사다리",
                     BeatBell = "3 큰 종 울림", BeatLouvres = "3→4 덧살 창", BeatHammers = "4 정오 종 망치", BeatDial = "5 쫓아오는 바늘", BeatBridge = "6 윗궁 다리";

        // Areas for the HUD, the CSV and the loading camera, in the section's frame; the first that holds a pawn wins (the
        // narrow ones first).
        public static SectionBeat[] Beats()
        {
            SectionBeat Beat(string name, float x0, float y0, float z0, float x1, float y1, float z1) => new SectionBeat(name, V(x0, y0, z0), V(x1, y1, z1));
            return new[]
            {
                Beat(BeatLouvres, 3f, 17f, 16.4f, 9f, 21.9f, 21.6f),
                Beat(BeatLadders, X0, 9.5f, StoreZ0, -3f, 19f, Z1),
                Beat(BeatBell, X0, 17f, 21f, 7.5f, 21f, 41f),
                Beat(BeatDrums, X0, 9f, Z0, ShaftX1, 13f, P1Z0),
                Beat(BeatStair, X0, -.5f, Z0, -WeightWallHalf, 10f, Flight2Z1),
                Beat(BeatDial, -9f, 7.5f, DialZ0, 2f, 21.5f, LedgeZ1),
                Beat(BeatBridge, -5f, 7f, LedgeZ1, 5f, 13f, ExitZ + 1f),
                Beat(BeatHammers, X0, 21.5f, 16.4f, X1, 26f, Z1 + Wall),
                Beat(BeatPit, X0, -2f, Z0, X1, 6f, Z1),
                Beat(BeatYard, -YardHalf, -1f, -1f, YardHalf, 5f, Z0),
            };
        }

        // ------------------------------------------------------------------ signs and arrows

        // "N. 장소: 할 일" signs over head height, no collider; each turned to whoever comes to it (yaw 0: read coming from
        // -z, 90: coming from -x, -90: coming from +x, 180: coming from +z).
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            Look.Sign(at, "왕실 시계탑", V((DoorX0 + DoorX1) * .5f, DoorH + 1.6f, Z0 - Wall - .1f), 2.2f);
            Look.Sign(at, "1. 진자 구덩이: 진자가 반대쪽으로 넘어간 '똑'에 둑길을 건넌다 · 맞으면 모래로", V(CausewayX + 3.5f, 3.4f, PitZ0 + .5f), .8f);
            Look.Sign(at, "서쪽 둑길로 돌아온다 · 이번에는 '딱'에", V(-CausewayX - 3f, 3.4f, PitZ1 - .5f), .8f, 180f);
            Look.Sign(at, "계단으로 기계실까지", V(-10f, 3.6f, Flight2Z1 + 1.2f), .9f, 180f);
            Look.Sign(at, "2. 감는 드럼: 시계공이 감는 동안 윗면이 동쪽으로 흐른다 · 거슬러 달리거나 쉴 때 건넌다", V(-9.6f, DeckY + 3.4f, T.DrumZ0 + .5f), .75f);
            Look.Sign(at, "기름칠 사다리: 견습생이 있는 사다리는 피할 것", V(StoreX1 + .3f, LoftY + 1.6f, 52.7f), .7f, -90f);
            Look.Sign(at, "3. 큰 종 울림: 망치가 두 칸 오르면 다음 '똑'에 댕 — 서 있으면 떨어진다 · 들보 옆에 매달려 버틸 것",
                      V(X0 + .3f, BeamY + 3.2f, 30f), .75f, 180f);
            Look.Sign(at, "덧살 창: 열렸을 때 오른다 · 빨개지면 곧 닫힌다", V(LouvreX0 - 3.4f, BeamY + 2.3f, Z0 + .1f), .6f, 180f);
            Look.Sign(at, "4. 정오 종 망치: 줄마다 하나는 걸쇠가 얕다 · 한가운데를 지나면 내려친다 · 엎어진 망치와 금빛 걸쇠를 볼 것",
                      V(0f, TopY + 3.6f, WalkZ1 + .4f), .8f);
            Look.Sign(at, "5. 쫓아오는 바늘: 바늘이 놓인 턱에 서지 말 것 · 바늘 뒤는 안전", V(0f, TopY + 3f, Z1 + .2f), .8f);
            Look.Sign(at, "윗궁 다리 → 출구", V((BridgeX0 + BridgeX1) * .5f, BridgeY + 4.3f, GateZ1 - .4f), 1f);
        }

        // Gold arrows along the way at its turns (the rampart's ">").
        static void TheWay(CourseBuilder b)
        {
            var at = b.Group("CT the way");
            void Lay(float y, params Vector2[] points)
            {
                for (int i = 1; i < points.Length; i++)
                {
                    Vector3 from = V(points[i - 1].x, y, points[i - 1].y), to = V(points[i].x, y, points[i].y), d = to - from;
                    float length = d.magnitude;
                    if (length < .05f) continue;
                    var turn = Quaternion.LookRotation(d / length, Vector3.up);
                    for (float s = 1.5f; s < length - .5f; s += 4f)
                        Chevron(at, from + d / length * s + V(0f, .03f, 0f), turn);
                }
            }
            Vector2 Q(float x, float z) => new Vector2(x, z);
            float bz = FrameZ0 + BeamW * .5f, bx = FrameX0 + BeamW * .5f;
            Lay(0f, Q(0f, 1.5f), Q(0f, 8f), Q(4f, 17f), Q(4f, 19.5f), Q(CausewayX, 22f), Q(CausewayX, PitZ0 + 3f));
            Lay(0f, Q(CausewayX, PitZ1), Q(CausewayX, 50.5f), Q(-CausewayX, 50.5f), Q(-CausewayX, PitZ1 - 3f));
            Lay(0f, Q(-CausewayX, PitZ0), Q(-5f, 23f), Q(-15f, 23f), Q(-15f, 19f), Q(-11.5f, 19f));
            Lay(LandingAY, Q(-2.7f, 19f), Q(-.9f, 19.3f), Q(-.9f, 21.2f), Q(-2.7f, 21.2f));
            Lay(MachineY, Q(-14.1f, 21.2f), Q(-15.6f, 20.8f), Q(-15.6f, 19.1f), Q(-14.1f, 19.1f));
            Lay(DeckY, Q(P0X0, 19.1f), Q(T.DrumX, 18.6f), Q(T.DrumX, P0Z1));
            Lay(DeckY, Q(T.DrumX, P1Z0), Q(T.DrumX, 52.7f), Q(StoreX1 + .3f, 52.7f));
            Lay(LoftY, Q(StoreX1 - .4f, 52.7f), Q(-13f, 53.3f), Q(-14.7f, 53.6f));
            Lay(BeamY, Q(-15.3f, 38.9f), Q(-15.3f, 38.1f), Q(bx, 38.1f), Q(bx, 35f));
            Lay(BeamY, Q(bx, 25.5f), Q(bx, bz), Q(-10f, bz));
            Lay(BeamY, Q(4f, bz), Q(6f, bz), Q(6f, 18.6f));
            Lay(TopY, Q(6f, 19.2f), Q(6f, 20.8f), Q(0f, 21.5f), Q(0f, WalkZ1));
            Lay(TopY, Q(0f, NorthWalkZ0), Q(0f, Z1 + Wall));
            Lay(BridgeY, Q(-3.4f, LedgeZ1), Q(-3.4f, 59f), Q(-.2f, 62f), Q(-.2f, ExitZ - 1f));
        }

        // An arrow ">" pointing along `turn`: two gold bars.
        static void Chevron(Transform parent, Vector3 at, Quaternion turn)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var arm = turn * Quaternion.Euler(0f, s * 40f, 0f);
                YardKit.Box(parent, "CT arrow", at - arm * V(0f, 0f, .45f), V(.2f, .02f, 1f), Arrow, YardKit.Solid.None, arm);
            }
        }
    }
}
