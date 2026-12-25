using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // What makes the Royal Chapel a section of the round rather than a set of floors (R1131): the eleven checkpoints, the kill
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

        // CP0..CP10 at RoyalChapelRules.Checkpoint's ground points, facing CheckpointYaw; each trigger covers the floor the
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

        // Down in the chute's sockets, well under the wax: only who has dropped into an open one is there (v5); under the bridge of
        // light, over the chute (whoever falls through a pane goes back at once); in the pit under the organ's trumpets, over its
        // floor; under the whole way over the censers, well over the heads in the nave (12-24: near the gallery one brushes the wall on
        // the way down, comes down on the nave's floor and had the whole way round to go again); over the crossing's floor;
        // and one far below for whatever gets through a floor. The seventh is the font's water (Font), whose falls ChapelFont counts.
        static void KillVolumes(CourseBuilder b)
        {
            float half = F(RC.ChuteHalf), hole = F(RC.SocketRadius);
            Sloped(b, "RC kill frame (sockets)").Trigger<KillVolume>("RC kill volume (sockets)", V(-half, -F(RC.SocketDeep), F(RC.VotiveW[0]) - hole), V(half, -F(RC.SocketKill), F(RC.VotiveW[RC.VotiveCount - 1]) + hole));
            var light = new CourseBuilder(b.kit, Root(b, "RC kill frame (light)", V(F(RC.LightX0), F(RC.GalleryY), F(RC.LightZ0)), F(RC.LightYaw)));
            light.Trigger<KillVolume>("RC kill volume (light)", V(F(RC.LightKillLeft), F(RC.LightKillY0 - RC.GalleryY), 0f), V(F(RC.LightKillRight), F(RC.LightKillY1 - RC.GalleryY), F(RC.LightLong)));
            b.Trigger<KillVolume>("RC kill volume (organ)", V(F(RC.NaveX0), F(RC.NaveY) - .5f, F(RC.GalleryZ1)), V(F(RC.PitX1) - .15f, F(RC.PitTop), F(RC.LedgeSouth)));
            var over = Framed(b, "RC kill frame (censers)", RC.BridgeFrame);
            over.Trigger<KillVolume>("RC kill volume (censers)", V(-F(RC.CenserKillHalf), F(RC.CenserKillY0), .3f), V(F(RC.CenserKillHalf), F(RC.CenserKillY1), F(RC.BridgeRun) - .3f));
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
        // font from dish to dish and up to the terrace (the route runs up the court's middle, the stairs either side of it), over the open sockets among the votive candles, up the organ's keyboards and along its trumpets,
        // over the bridge of light, whose panes hold only in the light, and over the crossing from censer to censer.
        static void MeantGaps(CourseBuilder b)
        {
            Root(b, "RC meant gap (font)", V(F(RC.FontX), F(RC.DishTop) + 3f, F(RC.FontZ))).gameObject.AddComponent<IntendedGap>()
                .Configure(V(2f * F(RC.StairMid), 8f, 2f * F(RC.WaterR) + 1.6f), "도는 접시를 옮겨 타고 물벽의 안쪽 끝을 돌아 왼쪽이나 오른쪽 층계로 - 물벽에 맞거나 물에 빠지면 출발점에서 다시");
            var slope = Sloped(b, "RC meant gap frame (votives)");
            Root(slope, "RC meant gap (votives)", V(0f, 0f, F(RC.ChuteLong) * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(F(RC.ChuteHalf) * 2f, 4f, F(RC.ChuteLong)), "봉헌초에 튕기며 미끄러져 내려간다 - 초가 빠진 자리에 빠지면 비탈 맨 위에서 다시");
            float y0 = F(RC.NaveY), y1 = F(RC.LedgeY) + 1.5f, deep = F(RC.LedgeOn);
            var organ = Framed(b, "RC meant gap frame (organ)", RC.OrganFrame);
            Root(organ, "RC meant gap (keyboards)", V(0f, (y0 + y1) * .5f, deep * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(F(RC.OrganHalf) * 2f, y1 - y0, deep + 1f), "소리 나는 건반이 아래 단까지 내려오면 올라타고 위 단으로 오른다 - 밀려나도 한 단 아래로 떨어질 뿐이다");
            float t0 = F(RC.TrumpetX0), t1 = F(RC.TrumpetX1), south = F(RC.GalleryZ1), north = F(RC.LedgeSouth), low = F(RC.LedgeY) - 1f, high = F(RC.GalleryY) + 1.5f;
            Root(b, "RC meant gap (trumpets)", V((t0 + t1) * .5f, (low + high) * .5f, (south + north) * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(t1 - t0, high - low, north - south + .6f), "벽에서 튀어나온 나팔관을 건너뛴다 - 울리는 나팔은 위의 폰을 옆으로 불어 낸다, 떨어지면 오르간 위에서 다시");
            RC.BridgeFrame.To(0, RC.BridgeRun / 2, out double mx, out double mz);
            Root(b, "RC meant gap (censers)", V(F(mx), F(RC.GalleryY) + 1f, F(mz)), F(RC.BridgeYaw)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(F(RC.BridgeHalf) * 2f, 5f, F(RC.BridgeRun) + 1f), "좌우로 흔들리는 향로 일곱을 나란해지는 순간마다 건너뛴다 - 흔들림의 끝에서는 바닥이 기울어 미끄러진다, 떨어지면 동쪽 회랑에서 다시");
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
            void Say(int beat, string hint, Vector3 at, float yaw, float size, float cords, string which = "")
            {
                var sign = Root(b, "RC sign " + RC.BeatLabel[beat] + (which == "" ? "" : " " + which), at, yaw);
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
            Banner(name, Wide(RoyalChapelSection.DisplayName) * Em * 2f, -Em * 1.2f, Em * 1.2f, 0f);
            // Under the open sky nothing hangs from a vault: the font's stands on the rim beside the balcony, clear of the middle, where one
            // sees the angel and the doors; each stair's at its outer wall, clear of the way up and of the jar over its head, which one
            // watches; the doors' on the chapel's front.
            Say(RC.BeatFont, "접시를 옮겨 타고 양쪽 층계로 · 물벽은 뚫지 못한다 - 안쪽 고리로 돌아간다 · 물무늬가 떨리면 곧 거꾸로 돈다 · 촛불 켜진 접시는 곧 자리를 바꾼다 · 둘 이상 서면 기운다 · 빠지면 출발점에서 다시 · 다섯이 빠지면 천사 분수가 받침의 폰을 올린다",
                V(-F(RC.EntryHalf) - .6f, 5.2f, F(RC.BalconyZ1) + 1.2f), -30f, .45f, 0f);
            for (int side = 0; side < RC.StairCount; side++)
                Say(RC.BeatStair, "물결이 오면 조개 속으로 · 지나가면 다음 조개로", V(F(RC.FontX) + (side == 0 ? 1f : -1f) * (F(RC.RoomIn) - 2.05f), 4.5f, F(RC.FontZ) + 5.6f), side == 0 ? 8f : -8f, .7f, 0f, Hand(side));
            Say(RC.BeatDrums, "초록 등이 켜진 문이 돈다 · 주황은 다음에 돌 문 · 머뭇거리면 도로 실려 나온다", V(0f, loft + 9.2f, F(RC.FacadeZ) - .32f), 0f, .7f, 0f);
            RC.ChuteFrame.To(0, -.4, out double x, out double z);
            Say(RC.BeatChute, "미끄러져 내려간다 · 초에 맞으면 맞은 쪽 옆으로 튕긴다 · 초가 빠진 자리에 빠지면 여기서 다시", V(F(x), loft + 4.4f, F(z)), F(RC.ChuteYaw), .6f, 11f);
            // Over the keyboards on the front of the organ's case, read coming at them from the chute; the trumpets' over the case they
            // come out of.
            Say(RC.BeatKeys, "소리 나는 건반이 아래로 내려온다 · 초록 건반에 올라타면 위 단으로 올려 준다 · 주황은 다음에 내려올 건반 · 보랏빛 융단 턱은 움직이지 않는다", V(F(RC.NaveX0) + CaseDeep + .35f, F(RC.LedgeY) + 3.5f, F(RC.OrganZ)), F(RC.OrganFrame.Yaw), .7f, 0f);
            Say(RC.BeatTrumpets, "나팔관을 건너뛰어 서쪽 회랑으로 · 떨리는 나팔은 곧 울려 위의 폰을 날린다 · 떨어지면 여기서 다시", V(F(RC.TrumpetMid) + .7f, F(RC.LedgeY) + 4.6f, F(RC.LedgeSouth) - 1.2f), 180f, .6f, 12f);
            // At the gallery's south end, read coming down it from the organ: over the bridge's start it would hang before the
            // window, which is what one has to read there.
            Say(RC.BeatLight, "장미창을 올려다보고 빛을 따라 달린다 · 빛이 닿는 칸만 바닥이 된다 · 붉게 깜빡이면 곧 꺼진다 · 가운데 섬은 늘 밝다", V(F(RC.GalleryX1) - 1.4f, gallery + 3.6f, F(RC.NaveZ0) + 1.6f), 180f, .6f, 0f);
            // Beside the edge one leaps from, read looking along the way over.
            RC.BridgeFrame.To(-3.2, 1.5, out x, out z);
            Say(RC.BeatCensers, "두 향로가 나란해지는 순간 건너뛴다 · 놓치면 다음에 만날 때까지 기다린다 · 흔들림의 끝에서는 미끄러진다", V(F(x), gallery + 4.2f, F(z)), F(RC.BridgeYaw), .55f, 9f);
            FlagDrillYardText.OneSided(b.parent);
        }
    }
}
