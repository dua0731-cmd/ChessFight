using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush
{
    // What makes the royal kitchen a section of the round: ten checkpoints (the design's), the floors that end a run - the
    // ash pit (1.5 s), the stock pots and the burners behind the front strip (1.5 s), the cooks' floor in the room's middle
    // (1.5 s: R1069, v0.1 left a pawn knocked off a board there with no way back), the smoke over the hearth's fire (2 s since 12-20, user "3초로 줄여" then "2초로 바꿔"; 5 s from R1097 12-17, was 3 s: a
    // wrong roast's cost) and a deep one under the room - the progress path, the beats, the signs and the arrows. A fall
    // of more than 8 m (off the mantel's front, off the pot stair) is the character's own FallDistanceRespawn. All in the
    // kitchen's frame (built under the child at y -10) except Beats, which are the section's.
    public static partial class RoyalKitchenBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            b.Trigger<KillVolume>("RK kill volume (deep)", V(-60f, -16f, -30f), V(80f, -14f, 140f));
            b.Trigger<KillVolume>("RK ash pit (1.5 s)", V(PitX0, PitY - .2f, HobZ0), V(PitX1, -1f, HobZ1)).SetRespawnDelay(T.Respawn);
            for (int p = 0; p < T.Pots.Length; p++)
            {
                Vector2 pot = T.Pots[p];
                b.Trigger<KillVolume>("RK stock pot " + (p + 1) + " (1.5 s)", V(pot.x - 3.4f, HobY + .1f, pot.y - 3.4f), V(pot.x + 3.4f, T.PotRim - .6f, pot.y + 3.4f))
                 .SetRespawnDelay(T.Respawn);
            }
            b.Trigger<KillVolume>("RK burners behind the strip (1.5 s)", V(StripX1 + .3f, HobY - .2f, HobZ0), V(HobX1, HobY + .8f, WoodZ0)).SetRespawnDelay(T.Respawn);
            // The cooks' floor (the room's middle, out of the way): whoever lands there is picked up by a cook and set back.
            b.Trigger<KillVolume>("RK the cooks' floor, south (1.5 s)", V(ScreenX1, -.2f, 0f), V(RoomX1, 1.5f, HobZ0)).SetRespawnDelay(T.Respawn);
            b.Trigger<KillVolume>("RK the cooks' floor, north (1.5 s)", V(RoomX0, -.2f, TableZ1), V(PitX0, 1.5f, MantleZ0 - .5f)).SetRespawnDelay(T.Respawn);
            b.Trigger<KillVolume>("RK smoke over the hearth's fire (2 s)", V(WestX0, 4f, MantleZ0 - .5f), V(LandingX0, T.SmokeTop, MantleZ1 + .5f))
             .SetRespawnDelay(T.SmokeDelay);
            // R1097 12-17: in front of each spit rack (not the mantel pieces: a shove off one is still the 8 m rule's), whoever
            // a loose roast throws off to the left is caught on the way down to the cooks' floor - before the 8 m rule - and
            // comes back after the smoke's delay, lying on the floor till then.
            for (int g = 0; g < T.RoastGapX0.Length; g++)
                b.Trigger<KillVolume>("RK in front of spit rack " + (g + 1) + " (2 s)", V(T.RoastGapX0[g], 4f, T.RoastCatchZ0), V(T.RoastGapX0[g] + T.RoastGap, MantleY - 1.5f, MantleZ0 - .5f))
                 .SetRespawnDelay(T.SmokeDelay);
            // The ash pit is crossed on a chopping board, not a floor (IntendedGap: the validator's 1.5 m rule does not apply).
            var ride = new GameObject("RK the board's way over the ash pit");
            ride.transform.SetParent(b.parent, false);
            ride.transform.localPosition = V((PitX0 + PitX1) * .5f, 3f, (T.BoardZ[0] + T.BoardZ[1]) * .5f);
            ride.AddComponent<IntendedGap>().Configure(V(PitX1 - PitX0 + 2f, 14f, T.BoardZ[1] - T.BoardZ[0] + T.BoardDepth + 2f),
                "도마째 실려 아궁이 도랑을 건넘 (5.6초마다 한 장)");
            ProgressRoute(b);
            Signs(b);
        }

        // ------------------------------------------------------------------ checkpoints

        // royal_kitchen_layout.py CHECKPOINTS; each trigger a box over the floor round its respawn spots (x across the way, z
        // along it, in the checkpoint's own frame). The round makes them 0 .. 9.
        static void Checkpoints(CourseBuilder b)
        {
            void Cp(int n, Vector3 at, float yaw, float width, Vector3 centre, Vector3 size) =>
                CourseBuilder.CheckpointBox(b.Checkpoint(n, at, yaw, width), centre, size);
            Cp(0, V(0f, GalleryY, 4f), 270f, 6f, Vector3.zero, V(7f, 3f, 10f));                           // the gallery, in from the door
            Cp(1, V(-30.5f, TableY, (TableZ0 + BowlZ0) * .5f), 90f, 3f, Vector3.zero, V(3.4f, 3f, 7f));    // the worktable's west end, over the pump
            Cp(2, V(19f, TableY, LaneZ), 90f, 2.6f, Vector3.zero, V(2.6f, 3f, 4f));                         // the worktable's east end, by the boards
            Cp(3, V(36f, HobY, 66f), 0f, 3.6f, V(.15f, 0f, 0f), V(3.7f, 3f, 16f));                         // the front strip, where the boards come
            Cp(4, V(34f, MantleY, (LandingZ0 + MantleZ1) * .5f), 270f, 4.4f, Vector3.zero, V(4.4f, 3f, 8f)); // the mantel's landing
            for (int g = 0; g + 1 < T.RoastGapX0.Length; g++)                                               // the four mantel pieces
                Cp(5 + g, V(T.RoastGapX0[g] - T.Piece * .5f, MantleY, (MantleZ0 + MantleZ1) * .5f), 270f, 4f, Vector3.zero, V(4f, 3f, T.Piece));
            Cp(9, V(-10f, MantleY, (MantleZ0 + MantleZ1) * .5f), 270f, 4f, Vector3.zero, V(4f, 3f, 4f));    // the mantel's west end
        }

        // ------------------------------------------------------------------ the progress path

        // One route (royal_kitchen_layout.py WAY, with R1069's pump): west along the gallery, down the dresser, north through
        // the drums, up on the pump handle, east along the worktable, over on a board, north along the strip past the pans,
        // up the firewood, west along the mantel, up the pot stair, north to the exit.
        static void ProgressRoute(CourseBuilder b)
        {
            var route = new List<Vector3>();
            var legs = new List<string>();
            void P(string beat, float x, float y, float z)
            {
                route.Add(V(x, y, z));
                legs.Add(beat);
            }
            Vector3 low = T.HandleEnd(T.PumpCycle - .1), high = T.HandleEnd(T.PumpLift + .1);
            P(BeatGallery, 0f, GalleryY, 0f);
            P(BeatGallery, 0f, GalleryY, 4f);
            P(BeatGallery, -27f, GalleryY, 4f);
            P(BeatRacks, T.DrumX, TierY[0], 9f);
            P(BeatRacks, T.DrumX, TierY[1], T.RackZ[0] + 1f);
            P(BeatRacks, T.DrumX, TierY[2], T.RackZ[1] + 1f);
            P(BeatRacks, T.DrumX, 0f, T.RackZ[2] + 1f);
            P(BeatDrums, T.DrumX, T.DrumFloor, T.DrumZ0);
            P(BeatDrums, T.DrumX, T.DrumFloor, T.DrumStart(T.Drums - 1) + T.DrumL);
            P(BeatPump, T.DrumX, 0f, low.z);
            P(BeatPump, T.DrumX, high.y, high.z);
            P(BeatChop, T.DrumX, TableY, LaneZ);
            P(BeatChop, 19.5f, TableY, LaneZ);
            P(BeatBoards, T.BoardX, TableY, T.BoardZ[0]);
            P(BeatBoards, T.OverHob.x, T.OverHob.y, T.BoardZ[0]);
            P(BeatBoards, 36f, HobY, 64.5f);
            P(BeatPans, 36f, HobY, T.PanZ[0] - T.PanD * .5f - .3f);
            P(BeatPans, 36f, HobY, T.PanZ[2] + T.PanD * .5f + .3f);
            P(BeatPans, 36f, HobY, WoodZ0);
            P(BeatRoasts, 36f, MantleY, LandingZ0);
            P(BeatRoasts, LandingX0 + 1f, MantleY, 102f);
            P(BeatRoasts, WestX0 + 2f, MantleY, 102f);
            P(BeatExit, ServeX1, ServeY, 102f);
            P(BeatExit, ExitX, ServeY, 106f);
            P(BeatExit, ExitX, ServeY, ExitZ);

            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            var points = route.ToArray();
            go.AddComponent<ProgressPath>().Configure(points, (Vector3[])points.Clone(), legs.ToArray());
        }

        // ------------------------------------------------------------------ beats

        const string BeatGallery = "0 시종 회랑", BeatRacks = "1 접시 꽂이", BeatDrums = "2 눕힌 솥 굴", BeatPump = "2→3 펌프 손잡이",
                     BeatChop = "3 송송 써는 칼", BeatBoards = "3→4 도마째 솥으로", BeatPans = "4 팬 뒤집기", BeatRoasts = "5 헐거운 통구이",
                     BeatExit = "6 냄비 계단";

        // Areas for the HUD, the CSV and the loading camera, in the SECTION's frame (the kitchen's heights less 10); the
        // first that holds a pawn wins.
        public static SectionBeat[] Beats()
        {
            SectionBeat Beat(string name, float x0, float y0, float z0, float x1, float y1, float z1) =>
                new SectionBeat(name, V(x0, y0 - GalleryY, z0), V(x1, y1 - GalleryY, z1));
            return new[]
            {
                Beat(BeatExit, ServeX0, MantleY - .5f, ServeZ0, WestX0, ServeY + 6f, RoomZ1 + .5f),
                Beat(BeatRoasts, WestX0, 3f, LandingZ0 - .5f, LandingX1, MantleY + 4f, MantleZ1 + .5f),
                Beat(BeatPans, PitX1, HobY - .5f, 74f, StripX1 + .5f, MantleY + 4f, LandingZ0),
                Beat(BeatBoards, BowlX1, PitY - .5f, HobZ0, HobX1, 14f, 74f),
                Beat(BeatChop, TableX0, TableY - .5f, TableZ0, BowlX1, TableY + 5f, TableZ1),
                Beat(BeatPump, LaneX0, -.5f, T.DrumStart(T.Drums - 1) + T.DrumL, LaneX1, 9f, TableZ0),
                Beat(BeatDrums, LaneX0, -.5f, LaneZ0, LaneX1, 6f, T.DrumStart(T.Drums - 1) + T.DrumL),
                Beat(BeatRacks, LaneX0, -.5f, DresserZ0, LaneX1, GalleryY + 5f, LaneZ0),
                Beat(BeatGallery, RoomX0, GalleryY - .5f, -1f, GalleryX1 + .5f, GalleryY + 5f, GalleryZ1),
            };
        }

        // ------------------------------------------------------------------ signs and arrows

        // "N. 장소: 할 일" signs over head height, no collider; each turned to whoever comes to it (yaw 0: read coming from
        // -z, 90: coming from -x, -90: coming from +x, 180: coming from +z).
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            Look.Sign(at, "왕궁 주방", V(0f, GalleryY + 4f, 7.6f), 2.6f, 180f);
            Look.Sign(at, "1. 접시 꽂이: 설거지 담당이 접시를 빼 간 틈으로만 내려간다 · 빨간(젖은) 접시가 들리면 그 틈은 곧 닫힌다",
                      V(-31f, GalleryY + 3.2f, 8.4f), .9f);
            Look.Sign(at, "2. 눕힌 솥 굴: 바닥이 옆으로 돈다 · 크랭크가 빨개지면 곧 반대로 · 솔 머리는 뛰어넘을 것",
                      V(-31f, 6.2f, 21f), .9f);
            Look.Sign(at, "펌프 손잡이: 내려온 고리를 잡고(우클릭) 매달리면 작업대 위로 던져 준다 · 놓치면 물관을 탄다",
                      V(-31f, 8.6f, 54.2f), .85f);
            Look.Sign(at, "3. 송송 써는 칼: 칼잡이가 멈춘 사이에 지나거나 들린 칼 밑으로 다이빙",
                      V(-24f, TableY + 3.4f, LaneZ), .9f, 90f);
            Look.Sign(at, "도마째 솥으로: 도마에 올라타 화구 위에서 뛰어내릴 것 · 늦으면 솥으로",
                      V(18.5f, TableY + 3.4f, LaneZ), .9f, 90f);
            Look.Sign(at, "4. 팬 뒤집기: 테두리가 빨간 팬은 곧 뒤집힌다 · 막 뒤집힌 팬을 건널 것",
                      V(36f, HobY + 3f, 72f), .9f);
            Look.Sign(at, "5. 헐거운 통구이: 칸마다 하나는 끈이 타 버렸다 · 한가운데에 서면 돈다 · 거꾸로 매달린 고기와 윤이 나는 고기를 볼 것",
                      V(31f, MantleY + 3.4f, 102f), .9f, -90f);
            Look.Sign(at, "냄비 계단 → 배식대 → 출구", V(-11f, MantleY + 3.4f, 102f), 1f, -90f);
        }

        // Gold arrows along the way at its turns (the rampart's ">").
        static void TheWay(CourseBuilder b)
        {
            var at = b.Group("RK the way");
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
            Lay(GalleryY, Q(0f, 1.5f), Q(0f, 4f), Q(-31f, 4f), Q(-31f, 9.5f));
            Lay(0f, Q(-31f, 20.5f), Q(-31f, 23.5f));
            Lay(0f, Q(-31f, 55.3f), Q(-31f, 57f));
            Lay(TableY, Q(-31f, 62.6f), Q(-25f, LaneZ), Q(-21.5f, LaneZ));
            Lay(TableY, Q(17f, LaneZ), Q(T.BoardX - 2.5f, LaneZ));
            Lay(HobY, Q(36f, 64.5f), Q(36f, T.PanZ[0] - T.PanD * .5f - .3f));
            Lay(MantleY, Q(36f, LandingZ0 + .5f), Q(34f, 102f), Q(LandingX0 + .5f, 102f));
            Lay(ServeY, Q(ServeX1 - .5f, 102f), Q(ExitX, 104f), Q(ExitX, ExitZ - 1f));
        }

        // An arrow ">" pointing along `turn`: two gold bars.
        static void Chevron(Transform parent, Vector3 at, Quaternion turn)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var arm = turn * Quaternion.Euler(0f, s * 40f, 0f);
                YardKit.Box(parent, "RK arrow", at - arm * V(0f, 0f, .45f), V(.2f, .02f, 1f), Arrow, YardKit.Solid.None, arm);
            }
        }
    }
}
