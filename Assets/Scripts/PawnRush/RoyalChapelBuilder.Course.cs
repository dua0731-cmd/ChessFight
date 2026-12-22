using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // What makes the Royal Chapel a section of the round rather than a set of floors (R1131): the six checkpoints, the kill
    // volumes, the progress path for the HUD and the validator, the gaps the way crosses on purpose, the beats and the
    // signs. Every place and size is RoyalChapelRules'. It runs after every floor and device is built.
    public static partial class RoyalChapelBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            KillVolumes(b);
            ProgressRoute(b);
            MeantGaps(b);
            Signs(b);
        }

        // CP0..CP5 at RoyalChapelRules.Checkpoint's ground points, facing CheckpointYaw; each trigger covers the floor the
        // Rules give it.
        static void Checkpoints(CourseBuilder b)
        {
            for (int n = 0; n < RC.CheckpointX.Length; n++)
            {
                var cp = b.Checkpoint(n, V(F(RC.CheckpointX[n]), F(RC.CheckpointY[n]), F(RC.CheckpointZ[n])), F(RC.CheckpointYaw[n]), F(RC.CheckpointWidth[n]));
                CourseBuilder.CoverFloor(cp, F(RC.CheckpointFloorX0[n]), F(RC.CheckpointFloorX1[n]), F(RC.CheckpointFloorZ0[n]), F(RC.CheckpointFloorZ1[n]));
            }
        }

        // Over the choir's floor, far under the book and the belfry (FallDistanceRespawn takes a faller back long before),
        // and one far below for whatever gets through a floor.
        static void KillVolumes(CourseBuilder b)
        {
            float half = F(RC.HallHalf);
            b.Trigger<KillVolume>("RC kill volume (choir)", V(-half, F(RC.DeepY) - 4f, F(RC.OrganZ) + .7f), V(half, F(RC.KillTop), F(RC.ExitZ)));
            b.Trigger<KillVolume>("RC kill volume (far below)", V(-half - 20f, -40f, -20f), V(half + 20f, -30f, F(RC.ExitZ) + 20f));
        }

        // One route for both teams: RoyalChapelRules.Route's points, the leg from Pi to Pi+1 named by its beat's HUD label.
        static void ProgressRoute(CourseBuilder b)
        {
            var route = new Vector3[RC.RouteX.Length];
            for (int i = 0; i < route.Length; i++) route[i] = V(F(RC.RouteX[i]), F(RC.RouteY[i]), F(RC.RouteZ[i]));
            var legs = new string[RC.RouteLeg.Length];
            for (int i = 0; i < legs.Length; i++) legs[i] = RC.BeatLabel[RC.RouteLeg[i]];
            if (legs.Length != route.Length - 1) Debug.LogError("[왕실 예배당] 진행 경로 점 " + route.Length + "개, 구간 이름 " + legs.Length + "개");
            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            go.AddComponent<ProgressPath>().Configure(route, (Vector3[])route.Clone(), legs);
        }

        // Where the route has no floor on purpose (IntendedGap: SectionValidator's 1.5 m rule does not apply there): up the
        // organ's face in a pedal's updraft, over the book's gutter, thrown by a leaf or up a leaf lying over it, and up the
        // pipes' screen, climbed.
        static void MeantGaps(CourseBuilder b)
        {
            float nave = F(RC.NaveY), deck = F(RC.DeckY), half = F(RC.DeckHalf);
            float z0 = F(RC.PedalZ0[0]) - .5f, z1 = F(RC.OrganZ) + 4.5f, y0 = nave, y1 = F(RC.UpdraftTopHips) + 1.5f;
            Root(b, "RC meant gap (organ updraft)", V(0f, (y0 + y1) * .5f, (z0 + z1) * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(half * 2f, y1 - y0, z1 - z0), "풀무 페달의 상승 기류가 오르간 다락까지 실어 올린다 — 페달에 서서 채운다");
            z0 = F(RC.GutterZ0) - .5f;
            z1 = F(RC.GutterZ1) + .5f;
            Root(b, "RC meant gap (book gutter)", V(0f, deck + 2f, (z0 + z1) * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(F(RC.BookHalf) * 2f, 5f, z1 - z0), "성경책 책장이 넘어가며 홈 너머로 던지거나, 넘어간 책장이 잠깐 다리가 된다 — 떨어지면 오르간 다락에서 다시");
            z0 = F(RC.PipeWallZ) - 1.5f;
            z1 = F(RC.PipeWallZ2) + 1f;
            y0 = F(RC.NorthPageY);
            y1 = F(RC.RoodY) + 1.5f;
            Root(b, "RC meant gap (pipe screen)", V(0f, (y0 + y1) * .5f, (z0 + z1) * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(F(RC.PipeHalf) * 2f, y1 - y0, z1 - z0), "오르간 파이프 벽을 두 단으로 기어오른다 — 우는 파이프의 바람에 떨어지면 아래 단에서 다시");
        }

        // The beats for the HUD and the CSV, in the section frame, first match wins (RoyalChapelRules.BeatAt).
        public static SectionBeat[] Beats()
        {
            var beats = new SectionBeat[RC.BeatLabel.Length];
            for (int i = 0; i < beats.Length; i++)
                beats[i] = new SectionBeat(RC.BeatLabel[i], V(F(RC.BeatX0[i]), F(RC.BeatY0[i]), F(RC.BeatZ0[i])), V(F(RC.BeatX1[i]), F(RC.BeatY1[i]), F(RC.BeatZ1[i])));
            return beats;
        }

        // The signs, in ink, yaw 0 (read coming from -z), over head height, no collider: the chapel's name inside the
        // entry, and a short hint where each device begins.
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            float ground = F(RC.Ground), nave = F(RC.NaveY), deck = F(RC.DeckY), screen = F(RC.ScreenZ) - .4f;
            RoyalVaultLook.Sign(at, RoyalChapelSection.DisplayName, V(0f, ground + 6.3f, 2.2f), 2.2f);
            RoyalVaultLook.Sign(at, RC.BeatLabel[RC.BeatDrums], V(0f, ground + 6.6f, screen), 1f);
            RoyalVaultLook.Sign(at, "드럼 안 방석에 서면 반 바퀴 돈다 · 같이 탄 폰은 모두 건너편으로", V(0f, ground + 5.8f, screen), .7f);
            RoyalVaultLook.Sign(at, RC.BeatLabel[RC.BeatChute], V(0f, ground + 4.6f, F(RC.ChuteZ0) - .4f), 1f);
            RoyalVaultLook.Sign(at, "흐르는 촛농을 타고 내려간다 · 붉은 고리에 촛농이 떨어진다 · 불 켜진 심지는 앞으로 튕긴다", V(0f, ground + 3.8f, F(RC.ChuteZ0) - .4f), .6f);
            RoyalVaultLook.Sign(at, RC.BeatLabel[RC.BeatPedals], V(0f, nave + 6.2f, F(RC.OrganZ) - .3f), 1f);
            RoyalVaultLook.Sign(at, "페달 위에 서 있으면 바람이 찬다 · 다 차면 위에 선 폰을 모두 오르간 다락으로 · 가운데는 느리지만 더 멀리", V(0f, nave + 5.4f, F(RC.OrganZ) - .3f), .55f);
            RoyalVaultLook.Sign(at, RC.BeatLabel[RC.BeatBook], V(0f, deck + 5.2f, F(RC.LeafZ0) - 1f), 1f);
            RoyalVaultLook.Sign(at, "책장 끝 걸쇠를 밟으면 책장이 넘어가며 위에 선 폰을 건너편으로 던진다 · 넘어간 책장은 3초 동안 다리", V(0f, deck + 4.4f, F(RC.LeafZ0) - 1f), .55f);
            RoyalVaultLook.Sign(at, RC.BeatLabel[RC.BeatPipes], V(0f, F(RC.RoodY) + 3.4f, F(RC.PipeWallZ2) - .3f), 1f);
            RoyalVaultLook.Sign(at, "두 단을 기어오른다 · 오르간이 곡을 연주하면 우는 파이프의 바람이 매달린 폰을 떨어뜨린다 · 양 끝 돌 줄은 울지 않지만 한 명 폭", V(0f, F(RC.RoodY) + 2.6f, F(RC.PipeWallZ2) - .3f), .5f);
            for (int k = 0; k < RC.BridgeCount; k++)
            {
                // Over the bridge a little before its ropes, read coming along it.
                RC.BridgePoint(k, RC.RopeAlong - 5, 0, out double x, out double y, out double z);
                var sign = Root(b, "RC sign " + Names.Bridge(k), V(F(x), F(y), F(z)), F(RC.BridgeYaw(k)));
                RoyalVaultLook.Sign(sign, RC.BeatLabel[k == 0 ? RC.BeatBridge1 : RC.BeatBridge2], V(0f, 4.6f, 0f), .9f);
                RoyalVaultLook.Sign(sign, k == 0 ? "두 줄 다 진짜 — 매달리면 종이 울린다 · 울림이 유리를 깨고 바닥의 폰을 밀어낸다(점프·다이빙으로 피한다) · 유리는 2초 뒤 닫힌다"
                                                 : "세 줄 가운데 진짜 종은 하나 · 금 간 종은 매달린 폰을 뒤로 던진다 · 한 번 당긴 줄은 초록(진짜)·빨강(가짜)으로 남는다", V(0f, 3.9f, 0f), .5f);
            }
        }
    }
}
