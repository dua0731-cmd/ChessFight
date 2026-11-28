using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // What makes the royal vault a section of the round rather than a set of floors: the ten checkpoints, the kill volumes
    // under the pit and the board, the progress path for the HUD and the validator, the chasm's meant gap, each obstacle's
    // span across the way, the beats and the signs. Every place and size is RoyalVaultRules'. It runs after Act 3 has built its floors; CP8, CP9 and
    // the board's kill volume need nothing of them but the Rules' extents.
    public static partial class RoyalVaultBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            KillVolumes(b);
            ProgressRoute(b);
            MeantGaps(b);
            Spans(b);
            Signs(b);
        }

        // The one place with no floor under the way on purpose (IntendedGap: SectionValidator's 1.5 m rule does not apply
        // there): the chasm's spine (P22-P23, RouteChasmLeg), between the chandeliers west of it and the carts east of it. The
        // board's leg (P29-P30) needs none: it runs over file e's tiles, not their 2 cm seam at x 0 (RoyalVaultRules.RouteX).
        static void MeantGaps(CourseBuilder b)
        {
            float z0 = F(R.ChasmZ0), z1 = F(R.ChasmZ1);
            Root(b, "RV meant gap (the chasm)", V(0f, F(R.Terrace), (z0 + z1) * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(4f, 8f, z1 - z0 + 1f), "샹들리에나 보물 수레로 깊은 틈을 건넘");
        }

        // ------------------------------------------------------------------ checkpoints and kill volumes

        // CP0..CP9 (the round makes them 400..409) at RoyalVaultRules.Checkpoint's ground points, their respawn spots there, yaw
        // 0. Before fork 2 0..2, its risky branch 3..4, its safe branch 5..6, its merge (fork 3's start) 7, fork 3's merge 8,
        // the balcony 9 (D12). A box size of 0 in the Rules: the trigger covers the whole floor the point stands on
        // (CourseBuilder.CoverFloor) - CP0 the forecourt plus the entry reach box (a pawn turning to the low path before the
        // forecourt's middle), CP2 J1's main slab plus its wing, CP3 the landing, CP4 V2 (c4: a roof-drawer sweep respawns at
        // CP3 and climbs again), CP8 the mint landing, CP9 the balcony - else a CheckpointBoxTall box that size centred on the
        // point (CP1 inside the rest pair, CP5 and CP6 either side of the press band, CP7 on the terrace's clear floor). The six
        // spots spread across the floor's width less SpotMargin (or the box's width), so none stands at an edge; CP4's across
        // the part of V2 west of the crown chest (the drop opening's width).
        const float SpotMargin = 2f;

        static void Checkpoints(CourseBuilder b)
        {
            float ground = F(R.Ground), gallery = F(R.Gallery);
            var cp0 = Checkpoint(b, 0, F(R.ForecourtX1 - R.ForecourtX0) - SpotMargin);
            CourseBuilder.CoverFloor(cp0, F(R.ForecourtX0), F(R.ForecourtX1), F(R.ForecourtZ0), F(R.ForecourtZ1));
            float reach = F(R.EntryReachHalf);
            Reach(cp0, V(-reach, ground + F(R.EntryReachY0), F(R.ForecourtZ0)), V(reach, ground + F(R.EntryReachY1), F(R.EntryReachZ1)));
            BoxCheckpoint(b, 1);
            var cp2 = Checkpoint(b, 2, F(R.J1X1 - R.J1X0) - SpotMargin);
            CourseBuilder.CoverFloor(cp2, F(R.J1X0), F(R.J1X1), F(R.J1Z0), F(R.J1Z1));
            Reach(cp2, V(F(R.WingX0), gallery, F(R.WingZ0)), V(F(R.WingX1), gallery + F(R.CheckpointBoxTall), F(R.WingZ1)));
            var cp3 = Checkpoint(b, 3, F(R.WalkX1 - R.WalkX0) - SpotMargin);
            CourseBuilder.CoverFloor(cp3, F(R.WalkX0), F(R.WalkX1), F(R.LandingZ0), F(R.LandingZ1));
            var cp4 = Checkpoint(b, 4, F(R.DropX1 - R.DropX0) - SpotMargin);
            CourseBuilder.CoverFloor(cp4, F(R.V2X0), F(R.V2X1), F(R.V2Z0), F(R.V2Z1));
            for (int n = 5; n <= 7; n++) BoxCheckpoint(b, n);
            var cp8 = Checkpoint(b, 8, F(R.MintLandingX1 - R.MintLandingX0) - SpotMargin);
            CourseBuilder.CoverFloor(cp8, F(R.MintLandingX0), F(R.MintLandingX1), F(R.MintLandingZ0), F(R.MintLandingZ1));
            var cp9 = Checkpoint(b, 9, F(R.BalconyX1 - R.BalconyX0) - SpotMargin);
            CourseBuilder.CoverFloor(cp9, F(R.BalconyX0), F(R.BalconyX1), F(R.BalconyZ0), F(R.BalconyZ1));
            if (R.CheckpointX.Length != 10) Debug.LogError("[왕실 금고실] 체크포인트가 규칙에 " + R.CheckpointX.Length + "개, 빌더는 10개를 짓습니다");
        }

        // CP n at its ground point, its six spots spread over `width`.
        static CourseCheckpoint Checkpoint(CourseBuilder b, int n, float width) =>
            b.Checkpoint(n, V(F(R.CheckpointX[n]), F(R.CheckpointY[n]), F(R.CheckpointZ[n])), 0f, width);

        // CP n with its trigger a box CheckpointBoxX x CheckpointBoxTall x CheckpointBoxZ centred on its ground point, standing
        // on its floor.
        static void BoxCheckpoint(CourseBuilder b, int n)
        {
            float width = F(R.CheckpointBoxX[n]);
            CourseBuilder.CheckpointBox(Checkpoint(b, n, width), Vector3.zero, V(width, F(R.CheckpointBoxTall), F(R.CheckpointBoxZ[n])));
        }

        // More of a checkpoint's trigger, min..max in its parent's frame: passing there counts as passing the checkpoint, and the
        // respawn stays on the checkpoint's own floor (Checkpoint.RespawnPosition and the spots belong to its first box). The
        // carriage yard's pattern (RoyalCarriageYard.Sections).
        static void Reach(CourseCheckpoint checkpoint, Vector3 min, Vector3 max)
        {
            var t = checkpoint.transform;
            var box = checkpoint.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = t.InverseTransformPoint(t.parent.TransformPoint((min + max) * .5f));
            box.size = YardKit.Abs(max - min);
        }

        // A fall anywhere into the pit ends in the first (KillRespawnSeconds is its default respawn; it runs on under the mint
        // to the board, KillZ1); the board's own lies right under its tiles (spec v5 4.9: a quick respawn at CP9, no 8 m fall
        // to the pit first); the last catches anything that gets past them, far below.
        static void KillVolumes(CourseBuilder b)
        {
            b.Trigger<KillVolume>("RV kill volume (pit)", V(F(R.HallX0), F(R.KillY0), F(R.KillZ0)), V(F(R.HallX1), F(R.KillY1), F(R.KillZ1)));
            b.Trigger<KillVolume>("RV kill volume (board)", V(F(R.BoardX0), F(R.BoardKillY0), F(R.BoardZ0)), V(F(R.BoardX1), F(R.BoardKillY1), F(R.BoardZ1)));
            b.Trigger<KillVolume>("RV kill volume (far below)", V(F(R.HallX0) - 20f, F(R.CatchY0), -10f), V(F(R.HallX1) + 20f, F(R.PitBottom), F(R.ExitZ) + 10f));
        }

        // ------------------------------------------------------------------ the progress path

        // One route for both teams (white = black): RoyalVaultRules.Route's points P0..P31, the leg from Pi to Pi+1 in the beat
        // RouteLeg[i] (ProgressPath's "section of the leg that starts at each point": one name a leg, none for the last point),
        // named by the beat's HUD label. A child of Content.
        static void ProgressRoute(CourseBuilder b)
        {
            var route = new Vector3[R.RouteX.Length];
            for (int i = 0; i < route.Length; i++) route[i] = V(F(R.RouteX[i]), F(R.RouteY[i]), F(R.RouteZ[i]));
            var legs = new string[R.RouteLeg.Length];
            for (int i = 0; i < legs.Length; i++) legs[i] = R.BeatLabel[R.RouteLeg[i]];
            if (legs.Length != route.Length - 1) Debug.LogError("[왕실 금고실] 진행 경로 점 " + route.Length + "개, 구간 이름 " + legs.Length + "개");
            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            go.AddComponent<ProgressPath>().Configure(route, (Vector3[])route.Clone(), legs);
        }

        // ------------------------------------------------------------------ obstacle spans

        // What each obstacle sweeps across the way (SectionValidator measures the floor or the face there). A span sits on its
        // mover's root when the mover's Edit-mode pose stands on the measured line - the validator then skips the mover's own
        // colliders: the bars (low, across the line) and the hammers (hanging down). A static "RV span ..." marks a device that
        // rests off its line or is a wall there: the doors (leaves parked along the wall and rail), the press (die up), the
        // roof drawers (in the cabinet), the climb face, whose span probes the fixed low plate (ClimbProbeY) from the landing
        // (a Face probe: the climbable width there is the face's), and the east gallery's rolls (R927: none on the floor in
        // Edit mode; the two lanes' coins and bars reach across the gallery's whole width), midway between the holes and the
        // grate. Leaves, belts, the coin stacks' pistons and the key have none (a stack's top is no way across). R927 (v5 4):
        // the coin chute ramp's rolls the same way, probing the ramp's floor at that z; each stamp die (up, off its line, in Edit
        // mode: the press's span); the round door's on its disc (R725's convention: shut across the doorway in Edit mode, the
        // disc would read as a wall to a static span; on the disc the validator skips it and finds the sill under the opening -
        // a Play check freezes a shut-door time, since the span rides the disc east as it opens). The chandeliers, the carts,
        // the pans and the board's tiles are floors that move, as the leaves: none.
        static void Spans(CourseBuilder b)
        {
            float ground = F(R.Ground), gallery = F(R.Gallery), roof = F(R.Roof), terrace = F(R.Terrace);
            for (int k = 0; k < R.BarZ.Length; k++) SpanOn(Built(b, Names.Bar(k)), F(R.BarLength / 2), ground);
            for (int d = 0; d < R.BulkheadZ.Length; d++)
                SpanOn(Root(b, "RV span door " + (d + 1), V(F(R.LowPathX), ground, F(R.BulkheadZ[d]))), F(R.BulkheadHalfWidth), ground);
            for (int i = 0; i < R.HammerAxleZ.Length; i++) SpanOn(Built(b, Names.Hammer(i)), F(R.HammerAcross / 2), gallery);
            float face = F((R.FaceX1 - R.FaceX0) / 2), probe = F(R.ClimbProbeY);
            Root(b, "RV span climb face", V(F((R.FaceX0 + R.FaceX1) / 2), probe, F(R.ClimbStandZ))).gameObject.AddComponent<ObstacleSpan>()
                .Configure(Vector3.right, -face, face, ObstacleSpan.Probe.Face, probe, Vector3.forward);
            float shelf = F(R.ShelfX), half = F((R.ShelfX1 - R.ShelfX0) / 2);
            for (int k = 0; k < R.DrawerZ.Length; k++)
                SpanOn(Root(b, "RV span roof drawer " + (k + 1), V(shelf, roof, F(R.DrawerZ[k]))), half, roof);
            SpanOn(Root(b, "RV span press", V(F(R.PressX), gallery, F(R.PressZ))), F(R.PressDieAcross / 2), gallery);
            SpanOn(Root(b, "RV span gallery rolls", V(F((R.Stair2X0 + R.Stair2X1) / 2), terrace, F((R.GalleryRollHoleZ + R.GalleryRollDrainZ) / 2))),
                   F((R.Stair2X1 - R.Stair2X0) / 2), terrace);

            double rollZ = (R.RampRollHoleZ + R.RampRollDrainZ) / 2;
            float rollY = F(R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, rollZ)), mint = F(R.Mint), finale = F(R.Finale);
            SpanOn(Root(b, "RV span ramp rolls", V(F((R.RampX0 + R.RampX1) / 2), rollY, F(rollZ))), F((R.RampX1 - R.RampX0) / 2), rollY);
            for (int k = 0; k < R.StampZ.Length; k++)
                SpanOn(Root(b, "RV span stamp " + (k + 1), V(F((R.MintLineX0 + R.MintLineX1) / 2), mint, F(R.StampZ[k]))), F(R.StampAcross / 2), mint);
            SpanOn(Built(b, Names.VaultDoor), F(R.DoorOpeningRadius), finale);
        }

        static void SpanOn(Transform at, float reach, float floor)
        {
            if (at == null) return;
            at.gameObject.AddComponent<ObstacleSpan>().Configure(Vector3.right, -reach, reach, ObstacleSpan.Probe.Floor, floor, Vector3.zero);
        }

        // ------------------------------------------------------------------ beats and signs

        // The twenty beats of spec v5 5 for the HUD and the CSV, in the section frame, first match wins
        // (PawnRushSection.BeatAt walks them in order, as RoyalVaultRules.BeatAt does): named by RoyalVaultRules.BeatLabel, so
        // a beat's index is Array.IndexOf(BeatLabel, name) and its spec key BeatName[index].
        public static SectionBeat[] Beats()
        {
            var beats = new SectionBeat[R.BeatLabel.Length];
            for (int i = 0; i < beats.Length; i++)
                beats[i] = new SectionBeat(R.BeatLabel[i], V(F(R.BeatX0[i]), F(R.BeatY0[i]), F(R.BeatZ0[i])), V(F(R.BeatX1[i]), F(R.BeatY1[i]), F(R.BeatZ1[i])));
            return beats;
        }

        // The "N. 장소: 할 일" signs, in ink, yaw 0 (read coming from -z), in open air over head height or beside the way, with no
        // collider (a Label draws through walls, PITFALLS #96). The castling labels stand at the doors (Fork1), the arch's "7"
        // at the arch (Finale). R927 (v5 C-F2): the climb sign's second line tells rooks (2.98 s through the drawer band, longer
        // than most of the green) to latch as a drawer has just gone back in. R927 (v5 3.1-3.5): a line for the coins' lamps and
        // the key over the rest pair, and one for the gallery's rolls over stair 2's top. R927 (v5 4): fork 3's over the
        // terrace's north edge with a line over each branch's way on; the mint's and the ramp's at its mouth; the minting
        // line's over its top landing; the scales' at the room's mouth; the door's and the board's over the door, above its
        // lamps.
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            float ground = F(R.Ground), gallery = F(R.Gallery), terrace = F(R.Terrace), mint = F(R.Mint);
            RoyalVaultLook.Sign(at, "왕실 금고실", V(0f, ground + 5.5f, 6f), 2.2f);
            RoyalVaultLook.Sign(at, "1. 첫 갈림", V(0f, ground + 4.2f, 6f), 1f);
            RoyalVaultLook.Sign(at, "← 금고 회랑: 길고 안전", V(F(R.LowPathX1) + 7f, ground + 3f, F(R.ForecourtZ1) - 6f), .9f);
            RoyalVaultLook.Sign(at, "금화 더미: 짧고 위험", V(0f, ground + 2.8f, F(R.ForecourtZ1) - 1.2f), .8f);
            RoyalVaultLook.Sign(at, "금화 탑: 테두리가 초록일 때 · 황금 열쇠가 지나간 뒤",
                                V(0f, F(R.TowerTop(R.TowerRest)) + 2.6f, F(R.TowerZ(R.TowerRest) - R.TowerDiameter(R.TowerRest) / 2) + .8f), .7f);
            RoyalVaultLook.Sign(at, "2. 둘째 갈림: ↑ 망치 · 벽타기 짧음 / → 왕관 프레스 길고 안전",
                                V(F(R.J1CircleX), gallery + 3.6f, F(R.J1Z1) - 1.2f), 1f);
            RoyalVaultLook.Sign(at, "체스 시계: 망치가 지나가면 한 칸", V(F(R.HammerAxleX), gallery + 2.6f, F(R.WalkZ0) + 1.5f), .8f);
            RoyalVaultLook.Sign(at, "벽타기: 잡기를 누른 채 앞으로 · 램프가 초록일 때", V(F(R.HammerAxleX), F(R.FaceTop) + 1.4f, F(R.ClimbStandZ)), .8f);
            RoyalVaultLook.Sign(at, "룩은 서랍이 막 들어갔을 때", V(F(R.HammerAxleX), F(R.FaceTop) + .85f, F(R.ClimbStandZ)), .7f);
            RoyalVaultLook.Sign(at, "왕관 프레스: 상자가 떨어질 때 띠 밖에서", V(F(R.PressX), gallery + 2.4f, F(R.CourtZ0) + 1f), .8f);
            RoyalVaultLook.Sign(at, "파일 바꾸기: 판이 들리면 옆 판으로", V(F(R.PressX), gallery + 2.6f, F(R.StripZ0) - .5f), .8f);
            RoyalVaultLook.Sign(at, "굴러오는 보물: 큰 금화는 옆으로 · 금괴는 점프", V(F((R.Stair2X0 + R.Stair2X1) / 2), terrace + 2.8f, F(R.Stair2Z1) + .5f), .7f);

            float edge = F(R.TerraceZ1), lip = F(R.ChandelierX), carts = F((R.CartX(0) + R.CartX(1)) / 2);
            RoyalVaultLook.Sign(at, "3. 셋째 갈림: ← 샹들리에 짧고 위험 / → 보물 수레 길고 안전", V((lip + carts) * .5f, terrace + 3.8f, edge - 1.5f), 1f);
            RoyalVaultLook.Sign(at, "샹들리에: 테두리가 초록일 때 · 기울면 미끄러짐", V(lip, terrace + 2.6f, edge - .6f), .7f);
            RoyalVaultLook.Sign(at, "보물 수레: 램프가 초록일 때 타기 · 건너편에서 내리기", V(carts, terrace + 2.6f, edge - .6f), .7f);
            float mouth = F(R.MintLandingZ1) - .8f;
            RoyalVaultLook.Sign(at, "4. 조폐소", V(0f, terrace + 4.6f, mouth), 1f);
            // Uphill a hop cannot clear a gold bar (the ramp rises under it; the bots found no press that does): change lanes.
            RoyalVaultLook.Sign(at, "금화 비탈길: 큰 금화는 옆으로 · 금괴는 옆 줄로", V(0f, terrace + 3.5f, mouth), .7f);
            RoyalVaultLook.Sign(at, "주화 압인: 바닥이 초록일 때 건너기 · 틈에서 기다리기", V(0f, mint + 3.6f, F(R.MintLineZ0) - .6f), .7f);
            RoyalVaultLook.Sign(at, "황금 저울: 내려왔을 때 타기 · 올라가면 북쪽 틈으로", V(0f, mint + 3.4f, F(R.ScaleRoomZ0) + .4f), .7f);
            float door = F(R.Finale + R.DoorCentreAbove + R.DoorOpeningRadius) + 1.6f, face = F(R.DoorWallZ0) - .05f;
            RoyalVaultLook.Sign(at, "5. 원형 금고문: 3 · 2 · 1 다음 열림", V(0f, door, face), .8f);
            RoyalVaultLook.Sign(at, "체스 함정판: 빨갛게 깜빡이는 칸에서 비키기", V(0f, door + .8f, face), .7f);
        }
    }
}
