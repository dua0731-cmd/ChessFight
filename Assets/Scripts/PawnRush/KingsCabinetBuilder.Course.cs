using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.KingsCabinetTimes;

namespace ChessFight.PawnRush
{
    // What makes the King's cabinet a section of the round (structure B, R1126): eight checkpoints, the floors that end a
    // run - the shut reception room's (1.5 s: off step 1's north side, off the scriptorium floor's south railing), the dark
    // council chamber's (1.5 s: pushed over a gallery railing or dropped off a scroll) and the document well's (1.5 s: a
    // wrong basket, a slip off a plank) and a deep one under it all - the progress path, the beats, the signs and the
    // arrows. A fall of more than 8 m is the character's own FallDistanceRespawn as well. All in the cabinet's frame, which
    // is the section's.
    public static partial class KingsCabinetBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            b.Trigger<KillVolume>("KC kill volume (deep)", V(-70f, -14f, -30f), V(70f, -12f, 140f));
            // The shut reception room: north of its counter, and between step 1's north side and the scriptorium floor
            // (the drum stands in it; the fan's steps are solid to the floor).
            b.Trigger<KillVolume>("KC reception room floor (1.5 s)", V(HallX0, -.2f, ReceptionZ1 + ReceptionCounterD + .1f), V(ReceptionX1, 1.2f, ScribeZ0)).SetRespawnDelay(1.5f);
            b.Trigger<KillVolume>("KC reception room floor, by the drum (1.5 s)", V(ReceptionX1, -.2f, ReceptionZ1 + .4f), V(FanX, 1.2f, ScribeZ0)).SetRespawnDelay(1.5f);
            b.Trigger<KillVolume>("KC council chamber floor (1.5 s)", V(RoomX0, -.2f, ScribeZ1 + .1f), V(PartX0, 1.5f, NorthLegZ1)).SetRespawnDelay(1.5f);
            b.Trigger<KillVolume>("KC council chamber floor, under the gallery's start (1.5 s)", V(RoomX0, -.2f, ScribeZ0 + .1f), V(MoonX - .1f, 1.5f, ScribeZ1 + .1f)).SetRespawnDelay(1.5f);
            b.Trigger<KillVolume>("KC document well floor (1.5 s)", V(WellX0, -.2f, WellZ0), V(WellX1, 1.5f, WellZ1)).SetRespawnDelay(1.5f);
            // Crossed in the air, not on a floor (IntendedGap: the validator's 1.5 m rule does not apply).
            void Gap(string name, Vector3 min, Vector3 max, string why)
            {
                var go = new GameObject(name);
                go.transform.SetParent(b.parent, false);
                go.transform.localPosition = (min + max) * .5f;
                go.AddComponent<IntendedGap>().Configure(max - min, why);
            }
            Gap("KC the first board's throw", V(10.5f, 0f, 36f), V(17.5f, 5f, 40f), "첫 판이 분류청 첫 단(1.5 m)으로 튕겨 올림");
            Gap("KC the second board's throw", V(32.5f, Step1, 48.5f), V(36.5f, Step1 + 5f, 55.5f), "둘째 판이 분류청 둘째 단(2.9 m)으로 튕겨 올림");
            Gap("KC the third board's throw", V(18f, Step2, 64f), V(24f, Step2 + 5f, 68f), "셋째 판이 등록 · 필경청(4.4 m)으로 튕겨 올림");
            Gap("KC the scrolls' way up", V(-3f, UpperY, NorthLegZ0), V(PartX1, BenchY + 3f, NorthLegZ1), "두루마리에 감겨 칸막이 위(13.2 m)로");
            Gap("KC the baskets' way over the well", V(LedgeX1 + 1f, BenchY - 1f, WellZ0), V(SillX0 + 1f, SillY + 3f, WellZ1), "바구니에 실려 우물을 건넘 (턱 → 창턱)");
            Gap("KC the baskets' way up to the King's room", V(SillX0, SillY - 1f, SillZ1 + 1f), V(SillX1, KingY + 2f, KingZ0 + 1f), "바구니에 실려 국왕의 방으로 (창턱 → 22 m)");
            ProgressRoute(b);
            Signs(b);
        }

        // ------------------------------------------------------------------ checkpoints

        // Each trigger over the whole floor it stands on. The round makes them 0 .. 7.
        static void Checkpoints(CourseBuilder b)
        {
            CourseBuilder.CheckpointBox(b.Checkpoint(0, V(0f, YardY, 1f), 0f, 10f), Vector3.zero, V(12f, 3f, 2f));                    // the yard's gate
            CourseBuilder.CoverFloor(b.Checkpoint(1, V(0f, YardY, 32f), 0f, 10f), HallX0, YardX1, CounterZ1, EastWingZ1 - .2f);        // inside the hatches
            CourseBuilder.CoverFloor(b.Checkpoint(2, V(17.5f, LoftY, 66f), 270f, 6f), DeskRowX1, ScribeX1, ScribeZ0, ScribeZ1);        // the scriptorium floor's east end
            CourseBuilder.CoverFloor(b.Checkpoint(3, V(-21.5f, UpperY, 66f), 270f, 6f), -23f, InkWallX, ScribeZ0, ScribeZ1);           // the ink wall's top
            CourseBuilder.CoverFloor(b.Checkpoint(4, V(-18f, UpperY, 96f), 90f, 6f), MoonX, -14f, NorthLegZ0, NorthLegZ1);             // the ministers' gallery's start
            CourseBuilder.CoverFloor(b.Checkpoint(5, V(6f, BenchY, 97f), 90f, 6f), LedgeX0, LedgeX1, LedgeZ0, LedgeZ1);               // the ledge
            CourseBuilder.CoverFloor(b.Checkpoint(6, V(24f, SillY, 95.5f), 0f, 6f), SillX0, SillX1, SillZ0, SillZ1);                   // the sill
            CourseBuilder.CoverFloor(b.Checkpoint(7, V(20f, KingY, 106.5f), 0f, 6f), KingX0, KingX1, KingZ0, RoomZ1);                 // the King's room
        }

        // ------------------------------------------------------------------ the progress path

        // The way's points (x, z) on the fan's steps and round the half-moon gallery, also laid as arrows (TheWay): round
        // the inner side of each board's bin (the boards are stepped onto from the drum's side).
        static readonly float[] Step1Way = { 285f, 305f, 325f };       // degrees round the drum, at Step1WayR
        const float Step1WayR = 11f, Step2WayR = 11f, MoonFrom = 262f, MoonTo = 98f, MoonEvery = 16.4f;

        static List<Vector2> Step1Points()
        {
            var points = new List<Vector2> { new Vector2(T.LandAt[0].x + 1f, T.LandAt[0].z) };
            foreach (float a in Step1Way) points.Add(Polar(FanX, FanZ, Step1WayR, a));
            points.Add(BoardSide(1));
            return points;
        }

        static List<Vector2> Step2Points()
        {
            var points = new List<Vector2> { new Vector2(T.LandAt[1].x, T.LandAt[1].z + 1f) };
            foreach (float a in new[] { 30f, 48f, 62f }) points.Add(Polar(FanX, FanZ, Step2WayR, a));
            points.Add(BoardSide(2));
            return points;
        }

        // Beside board k on the drum's side (its local -x: where a bot waits for green, SmartBot.Cabinet).
        static Vector2 BoardSide(int k)
        {
            Vector3 p = T.BoardAt[k] + Quaternion.Euler(0f, T.BoardYaw[k], 0f) * V(-(T.BoardW * .5f + .7f), 0f, 0f);
            return new Vector2(p.x, p.z);
        }

        static List<Vector2> MoonPoints()
        {
            var points = new List<Vector2>();
            for (float a = MoonFrom; a >= MoonTo - .01f; a -= MoonEvery) points.Add(Polar(MoonX, MoonZ, MoonR, a));
            return points;
        }

        // One route (through the middle of the queue): north through the yard, a hatch, the first flip board onto step 1,
        // round the drum to the second board and onto step 2, round to the third and onto the scriptorium floor, west under
        // the ink rail, up the ink wall, round the half-moon gallery, east along the ministers' gallery, up on a scroll
        // onto the partition's top, the ledge, the baskets to the sill and the King's room, out.
        static void ProgressRoute(CourseBuilder b)
        {
            var route = new List<Vector3>();
            var legs = new List<string>();
            void P(string beat, float x, float y, float z)
            {
                route.Add(V(x, y, z));
                legs.Add(beat);
            }
            float hatch = T.HatchX(8);
            P(BeatQueue, 0f, YardY, 0f);
            P(BeatQueue, 0f, YardY, 3f);
            P(BeatQueue, hatch, YardY, 27f);
            P(BeatHatch, hatch, YardY, CounterZ0 - 1.5f);
            P(BeatHatch, hatch, YardY, CounterZ1 + 1.5f);
            P(BeatBoards, T.BoardAt[0].x, YardY, T.BoardAt[0].z);
            P(BeatBoards, T.LandAt[0].x, T.LandAt[0].y, T.LandAt[0].z);
            foreach (var p in Step1Points()) P(BeatBoards, p.x, Step1, p.y);
            P(BeatBoards, T.BoardAt[1].x, Step1, T.BoardAt[1].z);
            P(BeatBoards, T.LandAt[1].x, T.LandAt[1].y, T.LandAt[1].z);
            foreach (var p in Step2Points()) P(BeatBoards, p.x, Step2, p.y);
            P(BeatBoards, T.BoardAt[2].x, Step2, T.BoardAt[2].z);
            P(BeatBoards, T.LandAt[2].x, T.LandAt[2].y, T.LandAt[2].z);
            P(BeatInk, T.InkRail[0].x, LoftY, T.InkRail[0].y);
            P(BeatInk, InkWallX + .85f, LoftY, T.InkRail[1].y);
            P(BeatInk, InkWallX - .7f, UpperY, T.InkRail[1].y);
            foreach (var p in MoonPoints()) P(BeatScrolls, p.x, UpperY, p.y);
            Vector3 under = FromReelFrame(V(T.ReelX[1], UpperY, T.ReelZ - .45f)), set = FromReelFrame(V(T.ReelX[1], BenchY, T.BenchLandZ));
            P(BeatScrolls, MoonX + 2f, UpperY, under.z);
            P(BeatScrolls, under.x, UpperY, under.z);
            P(BeatScrolls, set.x, BenchY, set.z);
            P(BeatBaskets, 6f, BenchY, 97.5f);
            P(BeatBaskets, 11f, BenchY, 96f);
            P(BeatBaskets, 21.5f, SillY, 95.5f);
            P(BeatBaskets, 25f, SillY, 100f);
            P(BeatKing, 25f, KingY, 104.6f);
            P(BeatKing, 14f, KingY, 109f);
            P(BeatKing, ExitX, KingY, RoomZ1);

            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            var points = route.ToArray();
            go.AddComponent<ProgressPath>().Configure(points, (Vector3[])points.Clone(), legs.ToArray());
        }

        // ------------------------------------------------------------------ beats

        public const string BeatQueue = "1 순번 띠", BeatHatch = "2 창구 쪽문", BeatBoards = "3 분류판", BeatInk = "4 잉크 수레",
                            BeatScrolls = "5 공고 두루마리", BeatBaskets = "6 부서 바구니", BeatKing = "7 국왕의 방";

        // Areas for the HUD, the CSV and the loading camera, in the section's frame; the first that holds a pawn wins.
        public static SectionBeat[] Beats()
        {
            SectionBeat Beat(string name, float x0, float y0, float z0, float x1, float y1, float z1) => new SectionBeat(name, V(x0, y0, z0), V(x1, y1, z1));
            return new[]
            {
                Beat(BeatKing, KingX0, KingY - .5f, KingZ0, KingX1, KingY + 6f, RoomZ1 + .5f),
                Beat(BeatBaskets, LedgeX0, BenchY - .5f, WellZ0, WellX1, Ceiling, WellZ1),
                Beat(BeatScrolls, RoomX0, UpperY - .5f, ScribeZ0, MoonX, BenchY, NorthLegZ1),                       // the half-moon gallery
                Beat(BeatScrolls, MoonX, UpperY - .5f, NorthLegZ0, PartX1, BenchY + 4f, PartZ1),                    // the ministers' gallery, the partition's top
                Beat(BeatInk, ScribeX0, LoftY - .5f, ScribeZ0, ScribeX1, UpperY + 4f, ScribeZ1),
                Beat(BeatBoards, ReceptionX1, Step1 - .4f, StepBoxZ0, RoomX1, CounterH, ScribeZ1 + 1f),             // the fan's steps
                Beat(BeatBoards, 4f, -.5f, 35f, ReceptionX1, CounterH, ReceptionZ1),                                // the first board
                Beat(BeatHatch, HallX0, -.5f, 26f, YardX1, CounterH, ReceptionZ1),
                Beat(BeatQueue, RoomX0, -.5f, -1f, RoomX1, 6f, 26f),
            };
        }

        // ------------------------------------------------------------------ signs, arrows and carpets

        // "N. 장소: 할 일" signs over head height, no collider; each turned to whoever comes to it (yaw 0: read coming from
        // -z, 90: coming from -x, -90: coming from +x, 180: coming from +z).
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            Look.Sign(at, "국왕 집무실 · 청원의 날", V(0f, YardWallH + 2f, -.6f), 1.4f);
            Look.Sign(at, "1. 순번 띠: 초록 깃발 = 곧 열림 · 빨간 깃발 = 곧 닫힘 · 띠가 닫힐 때 문 안에 있으면 튕겨 나간다",
                      V(0f, 2.6f, 2.4f), .8f);
            Look.Sign(at, "2. 창구 쪽문: 쪽문이 올라간 사이에 배를 깔고 다이빙 · 내려오는 쪽문에 걸리면 마당으로",
                      V(0f, 6.2f, CounterZ0 - 2f), .85f);
            Look.Sign(at, "3. 분류판: 초록 화살표일 때 판에 서 있으면 다음 단으로 날아간다 · 빨간 화살표면 재분류 통으로",
                      V(T.BoardAt[0].x, 4.6f, CounterZ1 + 2.5f), .8f);
            Look.Sign(at, "4. 잉크 수레: 갓 흘린 잉크는 미끄럽다 · 벽에 잉크가 튄 칸은 못 잡는다 — 압지가 지나간 칸을 오를 것",
                      V(T.InkRail[0].x - 1f, LoftY + 3.4f, T.InkRail[0].y), .8f, -90f);
            Look.Sign(at, "5. 공고 두루마리: 내려온 막대를 잡고(우클릭) 매달리면 칸막이 위까지 감아 올린다",
                      V(-8f, UpperY + 3.2f, (NorthLegZ0 + NorthLegZ1) * .5f), .8f, 90f);
            Look.Sign(at, "6. 부서 바구니: 바구니에 타면 어느 부서로 실려 간다 · 빨간 '반려' 깃발 = 틀린 곳 · 금빛 줄 = 결재",
                      V(6f, BenchY + 3.4f, 99.6f), .8f, 90f);
            Look.Sign(at, "국왕의 방 → 출구", V(ExitX, KingY + 3.4f, RoomZ1 - .3f), 1f);
        }

        // Gold arrows along the way at its turns (">"), and red carpets where it crosses a floor.
        static void TheWay(CourseBuilder b)
        {
            var at = b.Group("KC the way");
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
            void Rug(float y, float x0, float x1, float z0, float z1) => PictureSpan(at, "KC red carpet", V(x0, y + .005f, z0), V(x1, y + .02f, z1), Carpet);
            Vector2 Q(float x, float z) => new Vector2(x, z);
            Lay(YardY, Q(0f, .5f), Q(0f, 4f));
            Lay(YardY, Q(T.HatchX(8), CounterZ1 + 1f), Q(T.BoardAt[0].x, T.BoardAt[0].z - 1.6f));
            Lay(Step1, Step1Points().ToArray());
            Lay(Step2, Step2Points().ToArray());
            Lay(LoftY, Q(T.LandAt[2].x - 1f, T.LandAt[2].z), Q(InkWallX + 1.2f, T.InkRail[1].y));
            var moon = MoonPoints();
            moon.Insert(0, Q(InkWallX - .4f, T.InkRail[1].y));
            Vector3 under = FromReelFrame(V(T.ReelX[1], UpperY, T.ReelZ - .45f));
            moon.Add(Q(MoonX + 2f, under.z));
            moon.Add(Q(under.x - 1f, under.z));
            Lay(UpperY, moon.ToArray());
            Lay(BenchY, Q(PartX0 + 1.5f, under.z), Q(LedgeX1 - .5f, 97f));
            Lay(KingY, Q(25f, 105.5f), Q(15f, 109f), Q(ExitX, RoomZ1 - .8f));
            Rug(YardY, -1.5f, 1.5f, .2f, 3.5f);
            Rug(YardY, HallX0 + .5f, YardX1 - .5f, CounterZ1 + 1f, CounterZ1 + 2.6f);
        }

        // An arrow ">" pointing along `turn`: two gold bars.
        static void Chevron(Transform parent, Vector3 at, Quaternion turn)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var arm = turn * Quaternion.Euler(0f, s * 40f, 0f);
                YardKit.Box(parent, "KC arrow", at - arm * V(0f, 0f, .45f), V(.2f, .02f, 1f), Arrow, YardKit.Solid.None, arm);
            }
        }
    }
}
