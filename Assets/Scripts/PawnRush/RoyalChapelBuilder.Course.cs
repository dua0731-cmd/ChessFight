using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // What makes the Royal Chapel a section of the round rather than a set of floors (R1131): the eight checkpoints, the kill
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

        // CP0..CP7 at RoyalChapelRules.Checkpoint's ground points, facing CheckpointYaw; each trigger covers the floor the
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

        // Under the bridge of light, over the chute (whoever falls through a pane goes back at once); in the pit
        // under the organ's trumpets, over its floor; over the crossing's floor, far under the censers (FallDistanceRespawn
        // takes a faller back long before); and one far below for whatever gets through a floor. The fifth is the font's water (Font), whose falls ChapelFont counts.
        static void KillVolumes(CourseBuilder b)
        {
            var light = new CourseBuilder(b.kit, Root(b, "RC kill frame (light)", V(F(RC.LightX0), F(RC.GalleryY), F(RC.LightZ0)), F(RC.LightYaw)));
            light.Trigger<KillVolume>("RC kill volume (light)", V(F(RC.LightKillLeft), F(RC.LightKillY0 - RC.GalleryY), 0f), V(F(RC.LightKillRight), F(RC.LightKillY1 - RC.GalleryY), F(RC.LightLong)));
            b.Trigger<KillVolume>("RC kill volume (organ)", V(F(RC.NaveX0), F(RC.NaveY) - .5f, F(RC.GalleryZ1)), V(F(RC.PitX1) - .15f, F(RC.PitTop), F(RC.LedgeSouth)));
            b.Trigger<KillVolume>("RC kill volume (crossing)", V(F(RC.BelfryX0), F(RC.DeepY) - 4f, F(RC.NaveZ1 + RC.WallThick)), V(F(RC.BelfryX1), F(RC.KillTop), F(RC.ExitZ)));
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
        // font from dish to dish, up the organ's pipes and along its trumpets, over the bridge of light, whose panes hold only in
        // the light, and over the crossing from censer to censer.
        static void MeantGaps(CourseBuilder b)
        {
            Root(b, "RC meant gap (font)", V(F(RC.FontX), F(RC.DishTop) + 1f, F(RC.FontZ))).gameObject.AddComponent<IntendedGap>()
                .Configure(V(2f * F(RC.WaterR), 4f, 2f * F(RC.WaterR) + 1f), "안팎으로 자리를 바꾸며 도는 촛불 접시를 옮겨 탄다 - 물에 빠지면 출발점에서 다시");
            float y0 = F(RC.NaveY), y1 = F(RC.LedgeY) + 1.5f, deep = F(RC.LedgeOn);
            var organ = Framed(b, "RC meant gap frame (organ)", RC.OrganFrame);
            Root(organ, "RC meant gap (pipes)", V(0f, (y0 + y1) * .5f, deep * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(F(RC.PipesHalf) * 2f, y1 - y0, deep + 1f), "오르내리는 파이프를 갈아타며 오른다 - 꼭대기에서 머뭇거리면 숨에 날려 앞으로 떨어진다");
            float t0 = F(RC.TrumpetX0), t1 = F(RC.TrumpetX1), south = F(RC.GalleryZ1), north = F(RC.LedgeSouth), low = F(RC.LedgeY) - 1f, high = F(RC.GalleryY) + 1.5f;
            Root(b, "RC meant gap (trumpets)", V((t0 + t1) * .5f, (low + high) * .5f, (south + north) * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(t1 - t0, high - low, north - south + .6f), "벽에서 튀어나온 나팔관을 건너뛴다 - 울리는 나팔은 위의 폰을 옆으로 불어 낸다, 떨어지면 오르간 위에서 다시");
            RC.BridgeFrame.To(0, RC.BridgeRun / 2, out double mx, out double mz);
            Root(b, "RC meant gap (censers)", V(F(mx), F(RC.GalleryY) + 1f, F(mz)), F(RC.BridgeYaw)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(F(RC.BridgeHalf) * 2f, 5f, F(RC.BridgeRun) + 1f), "흔들리는 향로를 갈아탄다 - 두 향로가 끝에서 만날 때 건너뛴다, 떨어지면 동쪽 회랑에서 다시");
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

        // The signs: gold and cream letters on banners of royal blue hung from the vaults (or fixed to what is behind them), over head
        // height, no collider, each turned to read coming along the way: the chapel's name inside the entry, and a short hint, a
        // line to each thing it says, where each device begins. The way crosses over itself and turns back in one hall, so the
        // letters are drawn as the flag drill yard's: from their front only, hidden by whatever stands before them
        // (FlagDrillYardText), or each would show through the walls into the others.
        static void Signs(CourseBuilder b, ChapelRound round)
        {
            float loft = F(RC.LoftY), nave = F(RC.NaveY), gallery = F(RC.GalleryY);
            var gold = new Color(1f, .85f, .45f);
            var cream = new Color(.99f, .97f, .9f);
            // How wide a line is drawn, in letters: a Korean one takes a whole one, the others about half.
            float Wide(string line)
            {
                float w = 0f;
                foreach (char c in line) w += c == ' ' ? .3f : c > 0x2E80 ? .95f : .6f;
                return w * 1.1f;
            }
            const float Em = .384f;      // a letter of size 1 (YardKit.Label), metres
            // A banner for letters `wide` across from y0 up to y1 in the sign's frame: cloth, a gilded frame, a rod with two balls, a
            // tasselled foot, and the cords it hangs by, `cords` long (0: it is fixed to what is behind it).
            void Banner(Transform sign, float wide, float y0, float y1, float cords)
            {
                var m = new ChapelMason(sign, sign.name + " banner");
                float half = wide * .5f + .3f;
                y0 -= .2f;
                y1 += .16f;
                m.Box(ChapelLook.Banner, V(-half, y0, .05f), V(half, y1, .1f));
                foreach (int s in new[] { -1, 1 })
                {
                    m.Box(ChapelLook.Gold, V(s * half - .04f, y0, .03f), V(s * half + .04f, y1, .12f));
                    if (cords > 0f) m.Rod(ChapelLook.Gold, V(s * half * .82f, y1 + .06f, .075f), V(s * half * .82f, y1 + cords, .075f), .022f, 6);
                    m.Ball(ChapelLook.Gold, V(s * (half + .2f), y1 + .06f, .075f), .1f);
                }
                m.Box(ChapelLook.Gold, V(-half, y0 - .04f, .03f), V(half, y0 + .04f, .12f));
                m.Rod(ChapelLook.Gold, V(-half - .2f, y1 + .06f, .075f), V(half + .2f, y1 + .06f, .075f), .05f);
                // From behind: a gilded star between two small ones.
                float mid = (y0 + y1) * .5f, star = Mathf.Min(.55f, (y1 - y0) * .3f);
                Star(m, V(0f, mid, .1f), RightOf(North), North, star);
                foreach (int s in new[] { -1, 1 }) Star(m, V(s * half * .55f, mid, .1f), RightOf(North), North, star * .5f);
                m.Raise();
            }
            void Say(int beat, string hint, Vector3 at, float yaw, float size, float cords)
            {
                var sign = Root(b, "RC sign " + RC.BeatLabel[beat], at, yaw);
                var title = RoyalVaultLook.Sign(sign, RC.BeatLabel[beat], V(0f, .85f, 0f), 1f);
                string[] said = hint.Split(new[] { " · " }, System.StringSplitOptions.None);
                var lines = RoyalVaultLook.Sign(sign, string.Join("\n", said), V(0f, .5f, 0f), size);
                lines.anchor = TextAnchor.UpperCenter;
                title.color = gold;
                lines.color = cream;
                float wide = Wide(RC.BeatLabel[beat]) * Em;
                foreach (string line in said) wide = Mathf.Max(wide, Wide(line) * Em * size);
                Banner(sign, wide, .5f - said.Length * Em * size * 1.25f, .85f + Em * .65f, cords);
            }
            var name = Root(b, "RC sign name", V(0f, 6.4f, 1.6f));
            RoyalVaultLook.Sign(name, RoyalChapelSection.DisplayName, Vector3.zero, 2f).color = gold;
            Banner(name, Wide(RoyalChapelSection.DisplayName) * Em * 2f, -Em * 1.2f, Em * 1.2f, 11f);
            // West of the way, turned to the entry: straight ahead it would hang before the drums' grid.
            Say(RC.BeatFont, "촛불 접시를 옮겨 타고 동쪽 층계로 · 촛불이 타오르는 접시는 곧 안팎 자리를 바꾼다 · 둘 이상 서면 접시가 기운다 · 물에 빠지면 출발점에서 다시 · 다섯이 빠지면 천사 분수가 받침의 폰을 위 발코니로 올린다",
                V(-4.8f, 5.8f, 10f), -27f, .6f, 14f);
            Say(RC.BeatDrums, "드럼 안 방석에 서면 반 바퀴 돈다 · 같이 탄 폰은 모두 건너편으로", V(0f, loft + 4.9f, F(RC.ScreenZ) - .55f), 0f, .7f, 0f);
            RC.ChuteFrame.To(0, -.4, out double x, out double z);
            Say(RC.BeatChute, "흐르는 촛농을 타고 내려간다 · 붉은 고리에 촛농이 떨어진다 · 불 켜진 심지는 앞으로 튕긴다", V(F(x), loft + 4.4f, F(z)), F(RC.ChuteYaw), .6f, 11f);
            // Over the pipes' front, read coming at them from the chute; the trumpets' over the case they come out of.
            RC.OrganFrame.To(0, RC.LedgeOn + .7, out x, out z);
            Say(RC.BeatPipes, "내려온 파이프에 올라타면 위로 실어 준다 · 꼭대기에서 뒤 파이프로 옮겨 탄다 · 테가 붉게 깜빡이면 곧 숨을 뿜어 앞으로 날린다", V(F(x), F(RC.LedgeY) + 3.5f, F(z)), F(RC.OrganFrame.Yaw), .7f, 0f);
            Say(RC.BeatTrumpets, "나팔관을 건너뛰어 서쪽 회랑으로 · 떨리는 나팔은 곧 울려 위의 폰을 날린다 · 떨어지면 여기서 다시", V(F(RC.TrumpetMid), F(RC.LedgeY) + 4.6f, F(RC.LedgeSouth) - 1.2f), 180f, .6f, 12f);
            // At the gallery's south end, read coming down it from the organ: over the bridge's start it would hang before the
            // window, which is what one has to read there.
            Say(RC.BeatLight, "장미창을 올려다보고 빛을 따라 달린다 · 빛이 닿는 칸만 바닥이 된다 · 붉게 깜빡이면 곧 꺼진다 · 가운데 섬은 늘 밝다", V(F(RC.GalleryX1) - 1.4f, gallery + 3.6f, F(RC.NaveZ0) + 1.6f), 180f, .6f, 0f);
            // Beside the edge one leaps from, read looking along the way over.
            RC.BridgeFrame.To(-3.2, 1.5, out x, out z);
            Say(RC.BeatCensers, "흔들리는 향로를 갈아탄다 · 두 향로가 끝에서 만날 때 건너뛴다 · 옆줄은 반 박자 늦다", V(F(x), gallery + 4.2f, F(z)), F(RC.BridgeYaw), .55f, 9f);
            FlagDrillYardText.OneSided(b.parent);
        }
    }
}
