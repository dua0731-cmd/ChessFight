using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.KingsCabinetTimes;

namespace ChessFight.PawnRush
{
    // What makes the King's cabinet a section of the round: seven checkpoints (the design's), the floors that end a run - the
    // dark council chamber's (1.5 s: pushed over the gallery railing or dropped off a scroll) and the document well's (1.5 s:
    // a wrong basket, a slip off a plank) and a deep one under it all - the progress path, the beats, the signs and the
    // arrows. A fall of more than 8 m is the character's own FallDistanceRespawn as well. All in the cabinet's frame, which is
    // the section's.
    public static partial class KingsCabinetBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            b.Trigger<KillVolume>("KC kill volume (deep)", V(-70f, -14f, -30f), V(70f, -12f, 140f));
            b.Trigger<KillVolume>("KC council chamber floor (1.5 s)", V(CouncilX0, -.2f, HallZ1 + Wall), V(PartX0, 1.5f, RoomZ1)).SetRespawnDelay(1.5f);
            b.Trigger<KillVolume>("KC document well floor (1.5 s)", V(WellX0, -.2f, WellZ0), V(WellX1, 1.5f, WellZ1)).SetRespawnDelay(1.5f);
            // Crossed in the air, not on a floor (IntendedGap: the validator's 1.5 m rule does not apply).
            void Gap(string name, Vector3 min, Vector3 max, string why)
            {
                var go = new GameObject(name);
                go.transform.SetParent(b.parent, false);
                go.transform.localPosition = (min + max) * .5f;
                go.AddComponent<IntendedGap>().Configure(max - min, why);
            }
            Gap("KC the loft board's throw", V(19f, 0f, 54f), V(27f, 7f, 58f), "다락 판이 등록 다락(4.4 m)으로 튕겨 올림");
            Gap("KC the baskets' way over the well", V(LedgeX1 + 1f, BenchY - 1f, WellZ0), V(SillX0 + 1f, SillY + 3f, WellZ1), "바구니에 실려 우물을 건넘 (턱 → 창턱)");
            Gap("KC the baskets' way up to the King's room", V(SillX0, SillY - 1f, SillZ1 + 1f), V(SillX1, KingY + 2f, KingZ0 + 1f), "바구니에 실려 국왕의 방으로 (창턱 → 22 m)");
            ProgressRoute(b);
            Signs(b);
        }

        // ------------------------------------------------------------------ checkpoints

        // kings_cabinet_layout.py CHECKPOINTS; each trigger over the whole floor it stands on. The round makes them 0 .. 6.
        static void Checkpoints(CourseBuilder b)
        {
            CourseBuilder.CheckpointBox(b.Checkpoint(0, V(0f, YardY, 1f), 0f, 10f), Vector3.zero, V(12f, 3f, 2f));          // the yard's gate
            CourseBuilder.CoverFloor(b.Checkpoint(1, V(0f, YardY, 33f), 0f, 10f), HallX0, HallX1, CounterZ1, RowZ0[0]);      // inside the hatches
            CourseBuilder.CoverFloor(b.Checkpoint(2, V(28.5f, LoftY, 57f), 0f, 6f), LoftX0, LoftX1, RegistryZ1, LoftZ1);     // the registry loft
            CourseBuilder.CoverFloor(b.Checkpoint(3, V(6f, UpperY, 85.5f), 270f, 4f), LoftWallX0, LoftWallX1, LoftWallZ, ScriptZ1); // the scriptorium loft
            CourseBuilder.CoverFloor(b.Checkpoint(4, V(6f, BenchY, 97f), 90f, 6f), LedgeX0, LedgeX1, LedgeZ0, LedgeZ1);     // the ledge
            CourseBuilder.CoverFloor(b.Checkpoint(5, V(24f, SillY, 95.5f), 0f, 6f), SillX0, SillX1, SillZ0, SillZ1);         // the sill
            CourseBuilder.CoverFloor(b.Checkpoint(6, V(20f, KingY, 106.5f), 0f, 6f), KingX0, KingX1, KingZ0, RoomZ1);       // the King's room
        }

        // ------------------------------------------------------------------ the progress path

        // One route (kings_cabinet_layout.py WAY, through the middle of the queue): north through the yard, a hatch, the three
        // flip boards, round the scriptorium under the ink rail, up the loft wall, through the door, along the gallery, up
        // on a scroll, over the bench to the ledge, the baskets to the sill and the King's room, out.
        static void ProgressRoute(CourseBuilder b)
        {
            var route = new List<Vector3>();
            var legs = new List<string>();
            void P(string beat, float x, float y, float z)
            {
                route.Add(V(x, y, z));
                legs.Add(beat);
            }
            float hatch = T.HatchX(6);
            P(BeatQueue, 0f, YardY, 0f);
            P(BeatQueue, 0f, YardY, 3f);
            P(BeatQueue, hatch, YardY, 27f);
            P(BeatHatch, hatch, YardY, CounterZ0 - 1.5f);
            P(BeatHatch, hatch, YardY, CounterZ1 + 1.5f);
            for (int k = 0; k < T.BoardAt.Length; k++)
            {
                if (k == 2)
                {
                    // Round the south of the loft board's bin (x 16.3 .. 18.5, z 54.3 .. 57.7) onto the board.
                    P(BeatBoards, 16f, YardY, 53.2f);
                    P(BeatBoards, 19.3f, YardY, 53.7f);
                }
                P(BeatBoards, T.BoardAt[k].x, YardY, T.BoardAt[k].z);
                P(BeatBoards, T.LandAt[k].x, T.LandAt[k].y, T.LandAt[k].z);
            }
            for (int i = 0; i < T.InkRail.Length; i++)
                P(BeatInk, T.InkRail[i].x, LoftY, i == T.InkRail.Length - 1 ? LoftWallZ - .7f : T.InkRail[i].y);
            P(BeatInk, 9f, UpperY, LoftWallZ + .63f);
            P(BeatScrolls, 2f, UpperY, 85.5f);
            P(BeatScrolls, -2f, UpperY, 86f);
            P(BeatScrolls, -2f, UpperY, T.ReelZ - 1.2f);
            P(BeatScrolls, -2f, BenchY, T.BenchLandZ - 1.2f);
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
                Beat(BeatScrolls, BenchX0, UpperY - .5f, GalleryZ0 - .5f, PartX1, BenchY + 4f, BenchZ1),
                Beat(BeatScrolls, PartX0, UpperY - .5f, DoorZ0, PartX1, UpperY + DoorH, DoorZ1),
                Beat(BeatInk, ScriptX0, LoftY - .5f, ScriptZ0, ScriptX1, UpperY + 4f, ScriptZ1),
                Beat(BeatInk, LoftX0, LoftY - .5f, RegistryZ1, LoftX1, UpperY, LoftZ1),
                Beat(BeatHatch, HallX0, -.5f, 26f, HallX1, CounterH, RowZ0[0]),
                Beat(BeatBoards, HallX0, -.5f, RowZ0[0], HallX1, CounterH, HallZ1),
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
            Look.Sign(at, "3. 분류판: 초록 화살표일 때 판에 서 있으면 다음 부서로 날아간다 · 빨간 화살표면 재분류 통으로",
                      V(2f, 4.4f, CounterZ1 + 2.5f), .8f);
            Look.Sign(at, "4. 잉크 수레: 갓 흘린 잉크는 미끄럽다 · 벽에 잉크가 튄 칸은 못 잡는다 — 압지가 지나간 칸을 오를 것",
                      V(36.5f, LoftY + 3.2f, 61f), .8f);
            Look.Sign(at, "5. 공고 두루마리: 내려온 막대를 잡고(우클릭) 매달리면 대신석까지 감아 올린다",
                      V(-2f, UpperY + 3.2f, 87.5f), .8f);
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
            Lay(YardY, Q(T.HatchX(6), CounterZ1 + 1f), Q(T.BoardAt[0].x - 1.5f, T.BoardAt[0].z));
            Lay(YardY, Q(T.LandAt[0].x - 1f, T.LandAt[0].z), Q(T.BoardAt[1].x + 2f, T.BoardAt[1].z - .5f));
            Lay(YardY, Q(T.LandAt[1].x + 1f, T.LandAt[1].z), Q(16f, 53.2f), Q(19.3f, 53.7f));
            Lay(LoftY, Q(28f, 57.5f), Q(36.5f, 60f), Q(36.5f, 76f), Q(9f, 76f), Q(9f, 80.5f));
            Lay(UpperY, Q(9f, 85.5f), Q(1f, 85.5f));
            Lay(UpperY, Q(-2f, 87f), Q(-2f, 95.5f));
            Lay(BenchY, Q(-2f, 100.5f), Q(3f, 98.5f), Q(LedgeX1 - .5f, 97f));
            Lay(KingY, Q(25f, 105.5f), Q(15f, 109f), Q(ExitX, RoomZ1 - .8f));
            Rug(YardY, -1.5f, 1.5f, .2f, 3.5f);
            Rug(YardY, HallX0 + .5f, HallX1 - .5f, CounterZ1 + 1f, CounterZ1 + 2.6f);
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
