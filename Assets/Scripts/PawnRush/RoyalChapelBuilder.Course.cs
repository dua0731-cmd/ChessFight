using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // What makes the Royal Chapel a section of the round rather than a set of floors (R1131): the seven checkpoints, the kill
    // volumes, the progress path for the HUD and the validator, the gaps the way crosses on purpose, the beats and the
    // signs. Every place and size is RoyalChapelRules'. It runs after every floor and device is built.
    public static partial class RoyalChapelBuilder
    {
        static void Course(CourseBuilder b, ChapelRound round)
        {
            Checkpoints(b);
            KillVolumes(b);
            ProgressRoute(b);
            MeantGaps(b);
            Signs(b, round);
        }

        // CP0..CP6 at RoyalChapelRules.Checkpoint's ground points, facing CheckpointYaw; each trigger covers the floor the
        // Rules give it, in the checkpoint's own frame.
        static void Checkpoints(CourseBuilder b)
        {
            for (int n = 0; n < RC.CheckpointX.Length; n++)
            {
                var cp = b.Checkpoint(n, V(F(RC.CheckpointX[n]), F(RC.CheckpointY[n]), F(RC.CheckpointZ[n])), F(RC.CheckpointYaw[n]), F(RC.CheckpointWidth[n]));
                float r0 = F(RC.CheckpointRight0[n]), r1 = F(RC.CheckpointRight1[n]), o0 = F(RC.CheckpointOn0[n]), o1 = F(RC.CheckpointOn1[n]);
                CourseBuilder.CheckpointBox(cp, V((r0 + r1) * .5f, 0f, (o0 + o1) * .5f), V(r1 - r0, 3f, o1 - o0));
            }
        }

        // Under the bridge of light, over the chute (whoever falls through a pane goes back at once); over the belfry's floor,
        // far under the bell bridge (FallDistanceRespawn takes a faller back long before); and one far below for whatever
        // gets through a floor. The fourth is the font's water (Font), whose falls ChapelFont counts.
        static void KillVolumes(CourseBuilder b)
        {
            var light = new CourseBuilder(b.kit, Root(b, "RC kill frame (light)", V(F(RC.LightX0), F(RC.GalleryY), F(RC.LightZ0)), F(RC.LightYaw)));
            light.Trigger<KillVolume>("RC kill volume (light)", V(F(RC.LightKillLeft), F(RC.LightKillY0 - RC.GalleryY), 0f), V(F(RC.LightKillRight), F(RC.LightKillY1 - RC.GalleryY), F(RC.LightLong)));
            b.Trigger<KillVolume>("RC kill volume (belfry)", V(F(RC.BelfryX0), F(RC.DeepY) - 4f, F(RC.NaveZ1 + RC.WallThick)), V(F(RC.BelfryX1), F(RC.KillTop), F(RC.ExitZ)));
            b.Trigger<KillVolume>("RC kill volume (far below)", V(F(RC.NaveX0) - 20f, -40f, -20f), V(F(RC.RoomIn) + 20f, -30f, F(RC.ExitZ) + 20f));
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

        // Where the route has no floor on purpose (IntendedGap: SectionValidator's 1.5 m rule does not apply there): over the
        // font from dish to dish, up the organ, climbed, and over the bridge of light, whose panes hold only in the light.
        static void MeantGaps(CourseBuilder b)
        {
            Root(b, "RC meant gap (font)", V(F(RC.FontX), F(RC.DishTop) + 1f, F(RC.FontZ))).gameObject.AddComponent<IntendedGap>()
                .Configure(V(2f * F(RC.WaterR), 4f, 2f * F(RC.WaterR) + 1f), "안팎으로 자리를 바꾸며 도는 촛불 접시를 옮겨 탄다 - 물에 빠지면 출발점에서 다시");
            float y0 = F(RC.NaveY), y1 = F(RC.GalleryY) + 1.5f, deep = F(RC.PipeLedgeDeep);
            var organ = Framed(b, "RC meant gap frame (organ)", RC.OrganFrame);
            Root(organ, "RC meant gap (organ)", V(0f, (y0 + y1) * .5f, deep * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(F(RC.PipeHalf) * 2f, y1 - y0, deep + 3f), "오르간 파이프 벽을 두 단으로 기어오른다 - 우는 파이프의 바람에 떨어지면 아래 단에서 다시");
            Root(b, "RC meant gap (light)", V(F(RC.LightX0 + RC.LightFrame.Fx * RC.LightLong / 2), F(RC.GalleryY) + .5f, F(RC.LightZ0 + RC.LightFrame.Fz * RC.LightLong / 2)), F(RC.LightYaw))
                .gameObject.AddComponent<IntendedGap>().Configure(V(F(RC.LightHalf) * 2f, 4f, F(RC.LightLong) + 3f), "장미창의 햇빛이 닿는 칸만 유리 바닥이 된다 - 그림자 칸으로 빠지면 다리 앞이나 가운데 섬에서 다시");
        }

        // The beats for the HUD and the CSV, in the section frame, first match wins (RoyalChapelRules.BeatAt).
        public static SectionBeat[] Beats()
        {
            var beats = new SectionBeat[RC.BoxBeat.Length];
            for (int i = 0; i < beats.Length; i++)
                beats[i] = new SectionBeat(RC.BeatLabel[RC.BoxBeat[i]], V(F(RC.BoxX0[i]), F(RC.BoxY0[i]), F(RC.BoxZ0[i])), V(F(RC.BoxX1[i]), F(RC.BoxY1[i]), F(RC.BoxZ1[i])));
            return beats;
        }

        // The signs, in ink, over head height, no collider, each turned to read coming along the way: the chapel's name inside
        // the entry, and a short hint, a line to each thing it says, where each device begins. The way crosses over itself and
        // turns back in one hall, so the signs are drawn as the flag drill yard's: from their front only, hidden by whatever
        // stands before them (FlagDrillYardText), or each would show through the walls into the others.
        static void Signs(CourseBuilder b, ChapelRound round)
        {
            float loft = F(RC.LoftY), nave = F(RC.NaveY), gallery = F(RC.GalleryY);
            void Say(int beat, string hint, Vector3 at, float yaw, float size = .55f, bool onDark = false)
            {
                var sign = Root(b, "RC sign " + RC.BeatLabel[beat], at, yaw);
                var title = RoyalVaultLook.Sign(sign, RC.BeatLabel[beat], V(0f, .85f, 0f), 1f);
                var lines = RoyalVaultLook.Sign(sign, hint.Replace(" · ", "\n"), V(0f, .4f, 0f), size);
                lines.anchor = TextAnchor.UpperCenter;
                // Before a wall the sun does not reach, light letters.
                if (onDark) title.color = lines.color = new Color(.95f, .92f, .84f);
            }
            RoyalVaultLook.Sign(b.parent, RoyalChapelSection.DisplayName, V(0f, 6.2f, 1.2f), 2f);
            // West of the way, turned to the entry: straight ahead it would hang before the drums' grid.
            Say(RC.BeatFont, "촛불 접시를 옮겨 타고 동쪽 층계로 · 촛불이 타오르는 접시는 곧 안팎 자리를 바꾼다 · 둘 이상 서면 접시가 기운다 · 물에 빠지면 출발점에서 다시 · 다섯이 빠지면 천사 분수가 받침의 폰을 위 발코니로 올린다",
                V(-4.8f, 5.8f, 10f), -27f, .6f);
            Say(RC.BeatDrums, "드럼 안 방석에 서면 반 바퀴 돈다 · 같이 탄 폰은 모두 건너편으로", V(0f, loft + 5.8f, F(RC.ScreenZ) - .4f), 0f, .7f);
            RC.ChuteFrame.To(0, -.4, out double x, out double z);
            Say(RC.BeatChute, "흐르는 촛농을 타고 내려간다 · 붉은 고리에 촛농이 떨어진다 · 불 켜진 심지는 앞으로 튕긴다", V(F(x), loft + 4.4f, F(z)), F(RC.ChuteYaw), .6f);
            RC.OrganFrame.To(0, RC.PipeLedgeDeep - .3, out x, out z);
            Say(RC.BeatPipes, "두 단을 기어오른다 · 우는 파이프의 바람이 매달린 폰을 떨어뜨린다 · 양 끝 돌 줄은 울지 않지만 한 명 폭", V(F(x), gallery + 2.2f, F(z)), F(RC.OrganFrame.Yaw), .7f, true);
            // At the gallery's south end, read coming down it from the organ: over the bridge's start it would hang before the
            // window, which is what one has to read there.
            Say(RC.BeatLight, "장미창을 올려다보고 빛을 따라 달린다 · 빛이 닿는 칸만 바닥이 된다 · 붉게 깜빡이면 곧 꺼진다 · 가운데 섬은 늘 밝다", V(F(RC.GalleryX1) - 1.4f, gallery + 3.6f, F(RC.NaveZ0) + 2.4f), 180f, .6f, true);
            for (int g = 0; g < RC.GateCount; g++)
            {
                // Over the bridge a little before its ropes, read coming along it.
                RC.BridgePoint(RC.GateRope[g] - 3.5, 0, out x, out double y, out z);
                Say(RC.BeatBells, "세 줄 가운데 진짜 종은 하나 · 진짜 종이 유리를 깨면 끝까지 열려 있다 · 금 간 종은 매달린 폰을 뒤로 던진다 · 바닥의 울림은 점프로 피한다",
                    V(F(x), F(y) + 4.4f, F(z)), F(RC.BridgeYaw), .5f);
            }
            FlagDrillYardText.OneSided(b.parent);
        }
    }
}
