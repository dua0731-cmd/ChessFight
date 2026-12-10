using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush
{
    // What makes the portrait gallery a section of the round: eight checkpoints (the design's), the floor that ends a run
    // (deep under the hall), the progress path, the beats, the signs and the arrows. A fall of more than 8 m (off one of the
    // three crossings into the gallery) is the character's own FallDistanceRespawn; a chute in the portrait rooms (3.5 m)
    // and a rack (3.6 m) are climbed back out of (the design's way back).
    public static partial class PortraitGalleryBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            b.Trigger<KillVolume>("PG kill volume (deep)", V(-40f, -14f, -20f), V(40f, -12f, 180f));
            ProgressRoute(b);
            Signs(b);
        }

        // ------------------------------------------------------------------ checkpoints

        // portrait_gallery_layout.py CHECKPOINTS; each trigger over the whole floor it stands on. The round makes them 0 .. 7
        // (slot 3's).
        static void Checkpoints(CourseBuilder b)
        {
            CourseBuilder.CoverFloor(b.Checkpoint(0, V(0f, 0f, 1.5f), 0f, 10f), -FoyerX, FoyerX, -1.5f, 5f);                      // the foyer
            CourseBuilder.CoverFloor(b.Checkpoint(1, V(12.5f, 0f, 47.5f), 0f, 4f), PassX0, PassX1, 45.5f, StairZ0);               // the stair's foot
            CourseBuilder.CoverFloor(b.Checkpoint(2, V(12.5f, BridgeY, 72.5f), 270f, 4f), PassX0, PassX1, LadderZ, StepZ1);        // the bridge's east doorstep
            CourseBuilder.CoverFloor(b.Checkpoint(3, V(-12.5f, BridgeY, 82.5f), 0f, 4f), StoreX0, StoreX1, StoreZ0, RampZ0);      // the store's doorstep
            CourseBuilder.CoverFloor(b.Checkpoint(4, V(-12.5f, BeamY, 100f), 0f, 4f), StoreX0, StoreX1, StepZ + .5f, StoreZ1);    // the 14 m landing
            CourseBuilder.CoverFloor(b.Checkpoint(5, V(12.5f, BeamY, 112f), 0f, 4f), PassX0, PassX1, UpZ0, UpLadderZ);            // the east upper floor
            CourseBuilder.CoverFloor(b.Checkpoint(6, V(12.5f, SkyY, 125.5f), 270f, 4f), PassX0, PassX1, UpRampZ1, UpZ1);          // the skylight's doorstep
            CourseBuilder.CoverFloor(b.Checkpoint(7, V(0f, SkyY, 140.5f), 0f, 10f), -HallX, HallX, ApronZ0 + .2f, ApronZ1);       // the balcony's apron
        }

        // ------------------------------------------------------------------ the progress path

        // One route (portrait_gallery_layout.py WAY): through the crate rows' gaps and the frames' lanes, the door, the stair
        // and its ladder, west over the scaffold, the store, up the climbing rack, east along the beam, the upper floor's
        // ladder and ramp, west on the louvers, the landing, through the first portrait of each partition to the exit.
        static void ProgressRoute(CourseBuilder b)
        {
            var route = new List<Vector3>();
            var legs = new List<string>();
            void P(string beat, float x, float y, float z)
            {
                route.Add(V(x, y, z));
                legs.Add(beat);
            }
            P(BeatFoyer, 0f, 0f, 0f);
            P(BeatFoyer, 0f, 0f, 6f);
            float[] laneMid = { 17.4f, 25.2f, 33f };
            for (int r = 0; r < RowZ0.Length; r++)
            {
                float gx = (GapX0[r] + GapX1[r]) * .5f;
                P(BeatFrames, gx, 0f, RowZ0[r] - 1f);
                P(BeatFrames, gx, 0f, RowZ1[r] + .5f);
                if (r < laneMid.Length) P(BeatFrames, gx, 0f, laneMid[r]);
            }
            P(BeatDoor, 8f, 0f, 41f);
            P(BeatDoor, 11.2f, 0f, 43f);
            P(BeatDoor, 12.5f, 0f, 45.5f);
            P(BeatEyes, 12.5f, 0f, StairZ0);
            P(BeatEyes, 12.5f, StairTop, StairZ1);
            P(BeatEyes, 12.5f, StairTop, LadderZ - .4f);
            P(BeatEyes, 12.5f, BridgeY, LadderZ - .4f);
            P(BeatSeesaw, 12.5f, BridgeY, 74f);
            P(BeatSeesaw, BridgeE.x, BridgeY, BridgeE.z);
            P(BeatSeesaw, BridgeW.x, BridgeY, BridgeW.z);
            P(BeatRacks, -12.5f, BridgeY, 80f);
            P(BeatRacks, -12.5f, BridgeY, RampZ0);
            P(BeatRacks, -12.5f, StoreY, RampZ1);
            P(BeatRacks, -12.5f, StoreY, T.ClimbZ - .4f);
            P(BeatRacks, -12.5f, BeamY, T.ClimbZ - .4f);
            P(BeatBoards, -12.5f, BeamY, StepZ + 1f);
            P(BeatBoards, -12.5f, BeamY, BeamW.z);
            P(BeatBoards, BeamW.x, BeamY, BeamW.z);
            P(BeatBoards, BeamE.x, BeamY, BeamE.z);
            P(BeatUpper, 12.5f, BeamY, BeamE.z);
            P(BeatUpper, 12.5f, BeamY, UpLadderZ - .4f);
            P(BeatUpper, 12.5f, LoftY, UpLadderZ - .4f);
            P(BeatUpper, 12.5f, LoftY, UpLadderZ1);
            P(BeatUpper, 12.5f, SkyY, UpRampZ1);
            P(BeatUpper, 12.5f, SkyY, SkyE.z);
            P(BeatLouvers, SkyE.x, SkyY, SkyE.z);
            P(BeatLouvers, SkyW.x, SkyY, SkyW.z);
            P(BeatRooms, -11f, SkyY, SkyW.z);
            P(BeatRooms, -11f, SkyY, 140.5f);
            for (int k = 0; k < T.PartitionZ.Length; k++)
            {
                float x = T.DoorWest[k], z = T.PartitionZ[k];
                P(BeatRooms, x, SkyY, z - .9f);
                P(BeatRooms, x, SkyY, z + T.PartT + .6f);
            }
            P(BeatRooms, 0f, SkyY, ExitZ - .8f);
            P(BeatRooms, 0f, SkyY, ExitZ);

            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            var points = route.ToArray();
            go.AddComponent<ProgressPath>().Configure(points, (Vector3[])points.Clone(), legs.ToArray());
        }

        // ------------------------------------------------------------------ beats

        const string BeatFoyer = "0 현관", BeatFrames = "1 빈 액자 나르기", BeatDoor = "1→2 빙글 도는 초상화 문", BeatEyes = "2 눈구멍의 회랑지기",
                     BeatSeesaw = "3 물감통 시소 비계", BeatRacks = "4 그림 걸이 철망", BeatBoards = "5 옮겨 까는 발판", BeatUpper = "동쪽 위층",
                     BeatLouvers = "6 빛 가림 덧살", BeatRooms = "7 그림 뒤의 문";

        // Areas for the HUD, the CSV and the loading camera, in the section frame; the first that holds a pawn wins.
        public static SectionBeat[] Beats() => new[]
        {
            new SectionBeat(BeatLouvers, V(-HallX, SkyY - 4f, SkyE.z - 3f), V(HallX, CeilY, SkyW.z + 3f)),
            new SectionBeat(BeatRooms, V(LandX0, PocketY - 1f, LandZ0), V(HallX, CeilY, ExitZ)),
            new SectionBeat(BeatUpper, V(HallX - SkyLedge, BeamY - .5f, UpZ0), V(WallX, CeilY, UpZ1)),
            new SectionBeat(BeatBoards, V(StoreX0, BeamY - .5f, StepZ), V(HallX, LoftY + 1f, UpZ0 + 4f)),
            new SectionBeat(BeatRacks, V(BayX0, BridgeY - 1f, StoreZ0), V(-HallX + Ledge, LoftY, StoreZ1)),
            new SectionBeat(BeatSeesaw, V(-HallX, BridgeY - 4f, BridgeE.z - 3f), V(HallX, PassCeil, BridgeW.z + 3f)),
            new SectionBeat(BeatSeesaw, V(HallX - Ledge, BridgeY - .5f, LadderZ), V(PassX1, PassCeil, StepZ1)),
            new SectionBeat(BeatEyes, V(PassX0, -.5f, PassZ0 + .6f), V(PassX1, PassCeil, LadderZ)),
            new SectionBeat(BeatDoor, V(-HallX, -.5f, RowZ1[3]), V(WallX + .6f, DoorLid + 1f, PassZ0 + .6f)),
            new SectionBeat(BeatFrames, V(-HallX - NicheD, -.5f, HallZ0 - .5f), V(HallX + NicheD, 6f, RowZ1[3])),
            new SectionBeat(BeatFoyer, V(-FoyerX - .5f, -1f, -2f), V(FoyerX + .5f, 8f, HallZ0)),
        };

        // ------------------------------------------------------------------ signs and arrows

        // "N. 장소: 할 일" signs over head height, no collider; each turned to whoever comes to it (yaw 0: read coming from
        // -z, 90: coming from -x, -90: coming from +x, 180: coming from +z).
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            Look.Sign(at, "왕실 초상화 회랑", V(0f, 6.8f, HallZ0 - .55f), 2.6f);
            Look.Sign(at, "1. 빈 액자 나르기: 일꾼들이 빈 액자를 나른다 · 액자 구멍으로 다이빙해 뚫고 지나갈 것 · 궤짝 줄마다 틈은 하나",
                      V(0f, 4.4f, 10.5f), 1f);
            Look.Sign(at, "빙글 도는 초상화 문: 날개를 우클릭으로 잡고 밀 것 · 무거운 쪽으로 돈다 · 종이 울리면 하인이 거꾸로 민다",
                      V(7f, 5.2f, StandZ0 - .05f), .85f);
            Look.Sign(at, "2. 눈구멍의 회랑지기: 초상화의 눈이 노래지면 곧 빛이 든다 · 빛 안에서 움직이면 들켜 계단 밑으로 · 멈춰 서면 안전",
                      V(12.5f, 4.3f, 47f), .75f);
            Look.Sign(at, "3. 물감통 시소: 판 끝이 고정 판과 0.6 m 안으로 맞을 때 오르내릴 것 · 무게가 무거운 쪽으로 기운다",
                      V(12.5f, 11.9f, StepZ1 - .05f), .8f);
            Look.Sign(at, "4. 그림 걸이 철망: 철망이 통로를 막았다 연다 · 단에는 나와 있는 오르는 철망으로만 오른다",
                      V(-12.5f, 12.4f, RampZ0 + .4f), .8f);
            Look.Sign(at, "5. 옮겨 까는 발판: 일꾼이 잡은 판(빨강)은 곧 들린다 · 틈은 한 판일 때 뛰어넘을 것",
                      V(-12.5f, 16.3f, StoreZ1 - .05f), .8f);
            Look.Sign(at, "6. 빛 가림 덧살: 누운 살만 밟힌다 · 띠와 함께 걸을 것", V(12.5f, 20.6f, UpZ1 - .05f), .8f);
            Look.Sign(at, "7. 그림 뒤의 문: 칸막이마다 그림 하나는 하인의 문, 하나는 미끄럼판 · 몸이 그림을 지나야 알 수 있다 · 찢긴 그림과 열린 문을 볼 것",
                      V(0f, 22.6f, T.PartitionZ[0] - .05f), .8f);
            Look.Sign(at, "출구", V(0f, SkyY + ExitTall + .15f, NorthZ0 - .1f), 1.1f);
        }

        // Gold arrows along the way at its turns (the rampart's ">").
        static void TheWay(CourseBuilder b)
        {
            var at = b.Group("PG the way");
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
            Lay(0f, Q(0f, 1f), Q(0f, 8f), Q(-5f, 11f), Q(-5f, 17.4f), Q(5f, 17.4f), Q(5f, 25.2f), Q(-5f, 25.2f), Q(-5f, 33f), Q(5f, 33f), Q(5f, 40f), Q(9.5f, 43f));
            Lay(0f, Q(12.5f, 45.2f), Q(12.5f, StairZ0));
            Lay(StairTop, Q(12.5f, StairZ1 + .2f), Q(12.5f, LadderZ - .3f));
            Lay(BridgeY, Q(12.5f, LadderZ + .5f), Q(12.5f, 74f), Q(BridgeE.x + .2f, 74f));
            Lay(BridgeY, Q(BridgeW.x - .2f, 80f), Q(-12.5f, 80f), Q(-12.5f, RampZ0));
            Lay(BeamY, Q(-12.5f, StepZ + .5f), Q(-12.5f, BeamW.z), Q(BeamW.x + .2f, BeamW.z));
            Lay(BeamY, Q(BeamE.x - .2f, BeamE.z), Q(12.5f, BeamE.z), Q(12.5f, UpLadderZ - .4f));
            Lay(SkyY, Q(12.5f, UpRampZ1 + .2f), Q(12.5f, SkyE.z), Q(SkyE.x + .2f, SkyE.z));
            Lay(SkyY, Q(-11f, SkyW.z), Q(-11f, 140.5f), Q(-4f, 140.5f));
        }

        // An arrow ">" pointing along `turn`: two gold bars.
        static void Chevron(Transform parent, Vector3 at, Quaternion turn)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var arm = turn * Quaternion.Euler(0f, s * 40f, 0f);
                YardKit.Box(parent, "PG arrow", at - arm * V(0f, 0f, .45f), V(.2f, .02f, 1f), Arrow, YardKit.Solid.None, arm);
            }
        }
    }
}
