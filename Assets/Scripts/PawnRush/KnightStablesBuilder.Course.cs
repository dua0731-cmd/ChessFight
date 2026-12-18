using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // What makes the knight stables a section of the round: six checkpoints (the design's), the floor that ends a run (deep
    // under the room: a fall off the east wing's outer roof or out of the forecourt), the progress path, the beats, the
    // signs and the arrows. A fall of more than 8 m (off the bridge into the yard) is the character's own
    // FallDistanceRespawn; a fall into a hay stall or the gutter is climbed back out of (the design's way back). A fall into
    // the ditch's water ends the run (R1072 12-17: its ramp out is gone).
    public static partial class KnightStablesBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            b.Trigger<KillVolume>("KS kill volume (deep)", V(-70f, -14f, -30f), V(70f, -12f, 140f));
            DitchWater(b);
            ProgressRoute(b);
            Signs(b);
        }

        // ------------------------------------------------------------------ the ditch's water

        // R1072 12-17 (the user: "정원 처럼 물에 떨어지면 물 데드 존 판정을 넣어"): the ditch's water as the royal water
        // garden's pools (RoyalWaterGardenBuilder.Water / Pool), between the plank walls: a kill volume 0.1 m under the
        // surface ends the try (1.5 s, back on the last checkpoint); a WaterZone that reports nothing holds the piece
        // floating at the surface instead of sinking 2 m to the bed, and keeps the camera over the water; a splash slab
        // round the surface splashes it where it goes in (GardenSplashPool -> GardenSplashFx). A pawn on a bank (y 0) is
        // 0.5 m over the surface and touches none of them.
        static void DitchWater(CourseBuilder b)
        {
            float x0 = DitchX0, x1 = DitchX1, z0 = DitchZ0 + .05f, z1 = DitchZ1 - .05f, surface = DitchWaterY;
            b.Trigger<KillVolume>("KS kill volume (ditch water)", V(x0, DitchY - .5f, z0), V(x1, surface - .1f, z1));
            b.Trigger<WaterZone>("KS water (ditch)", V(x0, DitchY, z0), V(x1, surface, z1)).Report = false;
            const float under = .6f, over = .05f;
            b.Trigger<GardenSplashPool>("KS splash (ditch)", V(x0, surface - under, z0), V(x1, surface + over, z1))
                .Configure((under - over) * .5f);
        }

        // ------------------------------------------------------------------ checkpoints

        // knight_stables_layout.py CHECKPOINTS; each trigger a box over the floor round its respawn spots. The round makes
        // them 0 .. 5 (slot 1's).
        static void Checkpoints(CourseBuilder b)
        {
            void Cp(int n, Vector3 at, float yaw, float width, Vector3 centre, Vector3 size) =>
                CourseBuilder.CheckpointBox(b.Checkpoint(n, at, yaw, width), centre, size);
            Cp(0, V(0f, 0f, 1.5f), 0f, 6f, Vector3.zero, V(20f, 3f, 5f));                    // the forecourt, in from the entry
            Cp(1, V(-35f, LoftY, 30.5f), 0f, 6f, V(0f, 0f, -.35f), V(9f, 3f, 1.7f));        // the loft's first strip, over the hay stair
            Cp(2, V(-10f, 0f, 70f), 90f, 6f, Vector3.zero, V(8f, 3f, 3f));                   // the yard by the ring's north gate
            Cp(3, V(33f, RoofY, 45.5f), 0f, 6f, Vector3.zero, V(9f, 3f, 3f));                // the roof's landing at the forge stair's top
            Cp(4, V(35f, TowerY, 90f), 0f, 6f, V(0f, 0f, -2.5f), V(10f, 3f, 11f));            // the wing-end tower's top
            Cp(5, V(6f, TowerY, 98.5f), 270f, 5f, Vector3.zero, V(6f, 3f, 3f));             // the bridge's end at the gatehouse
        }

        // ------------------------------------------------------------------ the progress path

        // One route (knight_stables_layout.py WAY): the door, west along the aisle, up the hay stair, north through the loft,
        // down the ramp, onto a training knight and over the ditch, the forge stair, the ridge catwalk, up the tack wall, the
        // tower, west over the bridge, the gatehouse to the exit.
        static void ProgressRoute(CourseBuilder b)
        {
            var route = new List<Vector3>();
            var legs = new List<string>();
            void P(string beat, float x, float y, float z)
            {
                route.Add(V(x, y, z));
                legs.Add(beat);
            }
            Vector3 gateN = OnRing(GateN, 0f), gateSE = OnRing(GateSE, 0f);
            P(BeatCourt, 0f, 0f, 0f);
            P(BeatCourt, 0f, 0f, 6f);
            P(BeatNecks, -2f, 0f, 11f);
            P(BeatNecks, -34f, 0f, 11f);
            P(BeatHay, -35f, 0f, Pile1Z);
            P(BeatHay, -35f, LandingY, LandingZ0);
            P(BeatHay, -35f, LandingY, Pile2Z);
            P(BeatHay, -35f, LoftY, LoftZ0);
            P(BeatLoft, -35f, LoftY, LoftZ1);
            P(BeatLoft, RampTopX, LoftY, LoftZ1);
            P(BeatLoft, RampFootX, 0f, LoftZ1);
            P(BeatLeap, gateN.x, 0f, gateN.z);
            P(BeatLeap, -6f, 0f, 59.5f);
            P(BeatLeap, T.PadNorth[0].x, KnTop, T.PadNorth[0].y);
            P(BeatLeap, T.PadSouth[0].x, KnTop, T.PadSouth[0].y);
            P(BeatLeap, 0f, 0f, 41.5f);
            P(BeatLeap, gateSE.x, 0f, gateSE.z);
            P(BeatLeap, 28f, 0f, StairZ0);
            P(BeatForge, 28f, RoofY, StairZ1);
            P(BeatForge, 35f, RoofY, 46f);
            P(BeatForge, 35f, RoofY, 81f);
            P(BeatTack, 35f, TowerY, TowerZ0 + .6f);
            P(BeatTack, 35f, TowerY, 88f);
            P(BeatBuck, 35f, TowerY, 97f);
            P(BeatBuck, BridgeX0, TowerY, 98.5f);
            P(BeatExit, 0f, TowerY, 98.5f);
            P(BeatExit, 0f, TowerY, ExitZ);

            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            var points = route.ToArray();
            go.AddComponent<ProgressPath>().Configure(points, (Vector3[])points.Clone(), legs.ToArray());
        }

        // ------------------------------------------------------------------ beats

        const string BeatCourt = "0 앞마당", BeatNecks = "1 목 빼는 나이트", BeatHay = "1→2 건초 더미 계단", BeatLoft = "2 다락 건초 구멍",
                     BeatLeap = "3 L자로 뛰는 나이트", BeatForge = "4 대장간 굴뚝 불티", BeatTack = "5 마구를 걷는 벽",
                     BeatBuck = "6 날뛰는 출정 나이트", BeatExit = "7 출정 문루";

        // Areas for the HUD, the CSV and the loading camera, in the section frame; the first that holds a pawn wins.
        public static SectionBeat[] Beats() => new[]
        {
            new SectionBeat(BeatExit, V(GateX0 - .5f, TowerY - .5f, GateZ0), V(GateX1 + .5f, TowerY + 6f, GateZ1 + .5f)),
            new SectionBeat(BeatBuck, V(BridgeX0, TowerY - 1f, BridgeZ0), V(BridgeX1 + .5f, TowerY + 4.5f, BridgeZ1 + .5f)),
            new SectionBeat(BeatTack, V(TowerX0 - .5f, RoofY - .5f, 79f), V(TowerX1 + .5f, TowerY + 4f, TowerZ1)),
            new SectionBeat(BeatForge, V(LandX0 - .5f, 3.5f, LandZ0 - .5f), V(EastX1 + .5f, ChimTop + 2f, 79f)),
            new SectionBeat(BeatLeap, V(DitchX0 - .5f, DitchY - 1f, WingZ0), V(DitchX1 + .5f, 9f, WingZ1)),
            new SectionBeat(BeatLoft, V(WestX0, -.5f, StackZ0), V(WestX1 + .5f, WingTop + 2f, WingZ1)),
            new SectionBeat(BeatHay, V(WestX0, -.5f, AisleZ1), V(WestX1, WingTop + 2f, StackZ0)),
            new SectionBeat(BeatNecks, V(BarX0, -.5f, BarZ0 + Wall), V(AisleEndX + .5f, BarEave, BarZ1)),
            new SectionBeat(BeatCourt, V(-CourtX - .5f, -1f, CourtZ0 - 1f), V(CourtX + .5f, 8f, BarZ0 + Wall)),
        };

        // ------------------------------------------------------------------ signs and arrows

        // "N. 장소: 할 일" signs over head height, no collider; each turned to whoever comes to it (yaw 0: read coming from
        // -z, 90: coming from -x, -90: coming from +x, 180: coming from +z).
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            Look.Sign(at, "나이트 마구간", V(0f, 5.8f, BarZ0 - .05f), 2.6f);
            Look.Sign(at, "1. 목 빼는 나이트: 머리가 빨개지면(콧김) 몸 높이의 목이 통로를 가로지른다 · 건너편 가장자리로 비켜 가거나 들어갈 때를 기다린다",
                      V(-4f, 3.3f, 11f), .9f, -90f);
            Look.Sign(at, "건초 더미 계단: 일꾼이 아래 세 줄을 빼 간다 · 건초를 던질 자리에 그림자가 진다 · 그림자 위에서 비킬 것",
                      V(-35f, 4.6f, 12.4f), .9f, -90f);
            Look.Sign(at, "2. 다락 건초 구멍: 덜컹거리며 먼지가 이는 뚜껑은 곧 열린다 · 일꾼이 빗자루를 뒤로 당기면 구멍 쪽으로 쓸어 낸다 · 떨어지면 마구간 사다리로",
                      V(-35f, LoftY + 2.6f, 32.2f), .85f);
            Look.Sign(at, "3. L자로 뛰는 나이트: 북쪽 받침에서 나이트 등에 올라타면 뛰어 해자를 건넌다 · 세 마리 중 한 마리는 엉뚱한 곳에 내려 흔들어 떨어뜨린다 · 그림자가 드리운 곳에 서 있지 말 것",
                      V(-6f, 4.4f, 63.5f), 1f, 180f);
            Look.Sign(at, "4. 대장간 굴뚝: 바람구멍이 빨갛게 달아오르면 불티가 서쪽으로 쓸어 낸다 · 떨어지면 굴뚝 앞 사다리로",
                      V(35f, RoofY + 2.8f, 47f), .9f);
            Look.Sign(at, "5. 마구 벽: 마구만 잡힌다 · 장대가 건 마구(빨강)는 곧 걷힌다", V(35f, TowerY + 2f, TowerZ0 - .3f), .9f);
            Look.Sign(at, "6. 날뛰는 출정 나이트: 줄마다 한 마리만 얌전하다 · 등에 올라타면 날뛰는 쪽은 엉덩이를 들어 뒤로 던진다 · 앞사람이 건넌 쪽을 볼 것",
                      V(33.5f, TowerY + 3.4f, 97f), .9f, -90f);
            Look.Sign(at, "출정 문루 → 출구", V(0f, TowerY + 7.2f, GateZ1 - .7f), 1.3f);
        }

        // Gold arrows along the way at its turns (the rampart's ">").
        static void TheWay(CourseBuilder b)
        {
            var at = b.Group("KS the way");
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
            Vector3 gateN = OnRing(GateN, 0f), gateSE = OnRing(GateSE, 0f);
            Lay(0f, Q(0f, 1.5f), Q(0f, 11f), Q(-36f, 11f));
            Lay(LoftY, Q(-35f, StackZ0), Q(-35f, 34f));
            Lay(LoftY, Q(-35f, 64.5f), Q(-35f, LoftZ1), Q(RampTopX - .5f, LoftZ1));
            Lay(0f, Q(RampFootX + 1f, LoftZ1), Q(gateN.x, gateN.z), Q(-6f, 60.5f));
            Lay(0f, Q(0f, 41.5f), Q(gateSE.x, gateSE.z), Q(28f, StairZ0 - 2f));
            Lay(RoofY, Q(28.5f, LandZ0 + 1f), Q(35f, LandZ1 - .5f), Q(35f, 50f));
            Lay(TowerY, Q(35f, 84f), Q(35f, 96f), Q(34f, 97f));
            Lay(TowerY, Q(7f, 98.5f), Q(0f, 98.5f), Q(0f, ExitZ - 1f));
        }

        // An arrow ">" pointing along `turn`: two gold bars.
        static void Chevron(Transform parent, Vector3 at, Quaternion turn)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var arm = turn * Quaternion.Euler(0f, s * 40f, 0f);
                YardKit.Box(parent, "KS arrow", at - arm * V(0f, 0f, .45f), V(.2f, .02f, 1f), Arrow, YardKit.Solid.None, arm);
            }
        }
    }
}
