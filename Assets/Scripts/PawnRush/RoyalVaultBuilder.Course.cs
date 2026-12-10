using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // What makes the royal vault a section of the round rather than a set of floors, for the whole vault (both halves; R928,
    // spec v6's one way): the eight checkpoints, the kill volumes under the pit and the board, the progress path for the HUD
    // and the validator, the scales' meant gap, each obstacle's span across the way, the beats and the signs. Every place and
    // size is RoyalVaultRules'. It runs after every floor and machine is built: the spans stand on or beside them; the
    // checkpoints, the kill volumes and the path need nothing of them but the Rules' extents.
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

        // R928 (v6 1): the one place with no floor under the way on purpose (IntendedGap: SectionValidator's 1.5 m rule does not
        // apply there) - the scales' spine, the route's leg RouteChasmLeg from the terrace's edge to the mint landing's, between
        // the pans' two columns (the way itself hops from pan to pan either side of it; on the line stand the two ledges' middle
        // rails and the scales' post). A box round that leg: MeantGapWide across, MeantGapTall tall, the leg and MeantGapOver
        // long (half of that over each ledge, for margin). The board's leg needs none: it runs over file e's tiles, not their
        // 2 cm seam at x 0 (RoyalVaultRules.RouteX).
        const float MeantGapWide = 4f, MeantGapTall = 8f, MeantGapOver = 1f;

        static void MeantGaps(CourseBuilder b)
        {
            int leg = R.RouteChasmLeg;
            Vector3 from = V(F(R.RouteX[leg]), F(R.RouteY[leg]), F(R.RouteZ[leg])), to = V(F(R.RouteX[leg + 1]), F(R.RouteY[leg + 1]), F(R.RouteZ[leg + 1]));
            Vector3 along = to - from;
            Root(b, "RV meant gap (the chasm)", (from + to) * .5f, Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg).gameObject.AddComponent<IntendedGap>()
                .Configure(V(MeantGapWide, MeantGapTall, along.magnitude + MeantGapOver), "거대한 저울의 저울판을 딛고 깊은 틈을 건넘");
        }

        // ------------------------------------------------------------------ checkpoints and kill volumes

        // R928 (v6 1): CP0..CP7 (the round makes them 400..407) at RoyalVaultRules.Checkpoint's ground points, their respawn
        // spots there, yaw 0, all shared, their numbers rising along the one way: the forecourt, the coins' rest pair, J1, the
        // climb landing, the roof's apron, the terrace, the mint landing, the balcony. A box size of 0 in the Rules: the
        // trigger covers the whole floor the point stands on (CourseBuilder.CoverFloor over CheckpointFloorX0..X1 by
        // CheckpointFloorZ0..Z1; CP0's takes in the entry reach box too) - else a CheckpointBoxTall box that size centred on
        // the point, standing on its floor (CP1, inside the rest pair's tops, so a hop that falls short of the rest does not
        // pass it). The six spots spread across the floor's width less SpotMargin (or the box's width), so none stands at an
        // edge.
        const float SpotMargin = 2f;

        static void Checkpoints(CourseBuilder b)
        {
            for (int n = 0; n < R.CheckpointX.Length; n++)
            {
                if (R.CheckpointBoxX[n] > 0)
                {
                    float width = F(R.CheckpointBoxX[n]);
                    CourseBuilder.CheckpointBox(Checkpoint(b, n, width), Vector3.zero, V(width, F(R.CheckpointBoxTall), F(R.CheckpointBoxZ[n])));
                    continue;
                }
                float x0 = F(R.CheckpointFloorX0[n]), x1 = F(R.CheckpointFloorX1[n]);
                var cp = Checkpoint(b, n, x1 - x0 - SpotMargin);
                CourseBuilder.CoverFloor(cp, x0, x1, F(R.CheckpointFloorZ0[n]), F(R.CheckpointFloorZ1[n]));
                if (n > 0) continue;
                float ground = F(R.Ground), reach = F(R.EntryReachHalf);
                Reach(cp, V(-reach, ground + F(R.EntryReachY0), F(R.ForecourtZ0)), V(reach, ground + F(R.EntryReachY1), F(R.EntryReachZ1)));
            }
        }

        // CP n at its ground point, its six spots spread over `width`.
        static CourseCheckpoint Checkpoint(CourseBuilder b, int n, float width) =>
            b.Checkpoint(n, V(F(R.CheckpointX[n]), F(R.CheckpointY[n]), F(R.CheckpointZ[n])), 0f, width);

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
        // hall to the board, KillZ1); the board's own lies right under its tiles (a quick respawn at the balcony's checkpoint -
        // R928: CP7 - with no fall to the pit first); the last catches anything that gets past them, far below.
        static void KillVolumes(CourseBuilder b)
        {
            b.Trigger<KillVolume>("RV kill volume (pit)", V(F(R.HallX0), F(R.KillY0), F(R.KillZ0)), V(F(R.HallX1), F(R.KillY1), F(R.KillZ1)));
            b.Trigger<KillVolume>("RV kill volume (board)", V(F(R.BoardX0), F(R.BoardKillY0), F(R.BoardZ0)), V(F(R.BoardX1), F(R.BoardKillY1), F(R.BoardZ1)));
            b.Trigger<KillVolume>("RV kill volume (far below)", V(F(R.HallX0) - 20f, F(R.CatchY0), -10f), V(F(R.HallX1) + 20f, F(R.PitBottom), F(R.ExitZ) + 10f));
            FallFloors(b);
        }

        // What a fallen pawn lands on (R.FallFloorY): without it a body goes on through the coin floor's picture for the
        // 1.5 s until it respawns. Unseen and never climbed. Under the board the hoard stands on the shaft's floor
        // (section y -9): its coin bed, the stack of three safes in the middle and the ring of safes round it, to the
        // numbers of ArtSource/PawnRush/RoyalVaultModels/rv_board_hoard_model.py (x, z from the board's middle).
        const float HoardFloor = -9f, HoardBedTall = 1.2f;
        static readonly Vector3 HoardStack = new Vector3(.2f, -.1f, 5f);   // x, z, top over the shaft floor
        static readonly Vector3[] HoardRing =                              // x, z, the safe's size
        {
            new Vector3(-3.4f, -3.2f, 2f), new Vector3(3.3f, -3.3f, 1.9f), new Vector3(3.3f, 3.3f, 2f), new Vector3(-3.3f, 3.4f, 1.8f),
            new Vector3(0f, -3.8f, 1.6f), new Vector3(3.9f, .1f, 1.5f), new Vector3(-3.8f, -.2f, 1.6f), new Vector3(.3f, 3.9f, 1.6f),
        };

        static void FallFloors(CourseBuilder b)
        {
            float low = F(R.KillY0), mid = F((R.BoardZ0 + R.BoardZ1) / 2);
            FallSolid(b, "RV fall floor (pit)", V(F(R.HallX0), low, F(R.KillZ0)), V(F(R.HallX1), F(R.FallFloorY), F(R.KillZ1)));
            FallSolid(b, "RV fall floor (board)", V(F(R.BoardX0), low, F(R.BoardZ0)), V(F(R.BoardX1), HoardFloor + HoardBedTall, F(R.BoardZ1)));
            FallSolid(b, "RV fall floor (safe stack)", V(HoardStack.x - 1.15f, low, mid + HoardStack.y - .95f),
                      V(HoardStack.x + 1.15f, HoardFloor + HoardStack.z, mid + HoardStack.y + .95f));
            for (int i = 0; i < HoardRing.Length; i++)
            {
                var s = HoardRing[i];
                float half = s.z * .45f;
                FallSolid(b, "RV fall floor (safe " + (i + 1) + ")", V(s.x - half, low, mid + s.y - half),
                          V(s.x + half, HoardFloor + s.z * 1.1f, mid + s.y + half));
            }
        }

        static void FallSolid(CourseBuilder b, string name, Vector3 min, Vector3 max) =>
            b.Trigger<NoClimbSurface>(name, min, max).GetComponent<BoxCollider>().isTrigger = false;

        // ------------------------------------------------------------------ the progress path

        // One route for both teams (white = black): RoyalVaultRules.Route's points (R928: P0..P26, one polyline up the vault's
        // middle), the leg from Pi to Pi+1 in the beat RouteLeg[i] (ProgressPath's "section of the leg that starts at each
        // point": one name a leg, none for the last point), named by the beat's HUD label. A child of Content.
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

        // What each obstacle sweeps across the way (SectionValidator measures the floor or the face on the span's line, from the
        // span's own place both ways, and wants all of it inside the reach). A span on a mover's root makes the validator look
        // past that mover's colliders; a static "RV span ..." marks a device that rests off its line. R928 (v6), by kind:
        //   hammers       a static "RV span hammer n" on the coin before the hammer's seam, HammerSpanClear south of the hanging
        //                 head's footprint. The axle stands over the seam now, where there is no floor to measure (R725's and
        //                 v5's span rode the hammer's root, over the walkway), and off the seam's line the turning coins are
        //                 wider than the head; on this line the coin is still narrower than the head (HammerAcross), so
        //                 whoever takes off for the seam is inside its sweep (checked below).
        //   climb face    "RV span climb face": a Face probe of the bottom row's drawer fronts (ClimbProbeY, the row's middle)
        //                 from the landing's stand line - the climbable width there is the face's, all five files (R929: no
        //                 fixed plate; a front punched out stands ClimbDrawerTravel nearer, still climbable).
        //   roof drawers  a static "RV span roof drawer n" at each drawer's cell's middle across the walk (the drawer rests in
        //                 its cabinet, off the line).
        //   wind jets     a static "RV span wind jet n" at each jet's cell's middle across the walk: its box takes in the whole
        //                 width.
        //   ramp rolls    a static "RV span ramp rolls" midway between the holes and the grate, probing the ramp's floor there
        //                 (no roll lies on it in Edit mode; the three lanes reach across the ramp).
        //   round door    on its disc (R725's convention: shut across the doorway in Edit mode, the disc would read as a wall
        //                 to a static span; on the disc the validator looks past it and finds the sill under the opening - a
        //                 Play check freezes a shut-door time, since the span rides the disc east as it opens).
        //   none          floors that move - the coins' piston rows, the bridge's turning coins, the scales' pans, the board's
        //                 tiles (a span on one would hide the floor it is to measure) - and the gems, as v5's key: a stack's
        //                 top is no way across.
        const float HammerSpanClear = .2f;

        static void Spans(CourseBuilder b)
        {
            float gallery = F(R.Gallery), roof = F(R.Roof);
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
            {
                double z = R.HammerAxleZ[i] - R.HammerAlong / 2 - HammerSpanClear, off = z - R.BridgeCoinZ(i), radius = R.BridgeCoinDiameter / 2;
                double chord = System.Math.Sqrt(System.Math.Max(0, radius * radius - off * off));
                if (chord <= 0 || chord > R.HammerAcross / 2)
                    Debug.LogError("[왕실 금고실] 망치 " + (i + 1) + "의 덮음 검사 줄(z " + z + ")에서 금화 반폭 " + chord + " m가 망치 반폭 " + R.HammerAcross / 2 + " m 안에 들지 않습니다");
                SpanOn(Root(b, "RV span hammer " + (i + 1), V(F(R.HammerAxleX), gallery, F(z))), F(R.HammerAcross / 2), gallery);
            }
            float face = F((R.FaceX1 - R.FaceX0) / 2), probe = F(R.ClimbProbeY);
            Root(b, "RV span climb face", V(F((R.FaceX0 + R.FaceX1) / 2), probe, F(R.ClimbStandZ))).gameObject.AddComponent<ObstacleSpan>()
                .Configure(Vector3.right, -face, face, ObstacleSpan.Probe.Face, probe, Vector3.forward);
            float walk = F(R.RoofWalkX), half = F(R.RoofWalkHalf);
            for (int k = 0; k < R.DrawerZ.Length; k++)
                SpanOn(Root(b, "RV span roof drawer " + (k + 1), V(walk, roof, F(R.DrawerZ[k]))), half, roof);
            for (int i = 0; i < R.WindPhase.Length; i++)
                SpanOn(Root(b, "RV span wind jet " + (i + 1), V(walk, roof, F((R.WindZ0(i) + R.WindZ1(i)) / 2))), half, roof);

            double rollZ = (R.RampRollHoleZ + R.RampRollDrainZ) / 2;
            float rollY = F(R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, rollZ));
            SpanOn(Root(b, "RV span ramp rolls", V(F((R.RampX0 + R.RampX1) / 2), rollY, F(rollZ))), F((R.RampX1 - R.RampX0) / 2), rollY);
            SpanOn(Root(b, "RV span vault door", V(0f, F(R.Finale), F(R.DoorZ))), F(R.DoorOpeningRadius), F(R.Finale));   // R1003: the leaf's root is on its hinge
        }

        static void SpanOn(Transform at, float reach, float floor)
        {
            if (at == null) return;
            at.gameObject.AddComponent<ObstacleSpan>().Configure(Vector3.right, -reach, reach, ObstacleSpan.Probe.Floor, floor, Vector3.zero);
        }

        // ------------------------------------------------------------------ beats and signs

        // The beats (R928: the thirteen of spec v6 1) for the HUD and the CSV, in the section frame, first match wins
        // (PawnRushSection.BeatAt walks them in order, as RoyalVaultRules.BeatAt does): named by RoyalVaultRules.BeatLabel, so
        // a beat's index is Array.IndexOf(BeatLabel, name) and its spec key BeatName[index].
        public static SectionBeat[] Beats()
        {
            var beats = new SectionBeat[R.BeatLabel.Length];
            for (int i = 0; i < beats.Length; i++)
                beats[i] = new SectionBeat(R.BeatLabel[i], V(F(R.BeatX0[i]), F(R.BeatY0[i]), F(R.BeatZ0[i])), V(F(R.BeatX1[i]), F(R.BeatY1[i]), F(R.BeatZ1[i])));
            return beats;
        }

        // The signs, in ink, yaw 0 (read coming from -z), in open air over head height or on a wall's face, with no collider
        // (a Label draws through walls, PITFALLS #96). R928 (v6): the vault's name over the entry; one sign a beat with its
        // HUD label (RoyalVaultRules.BeatLabel: "Label <label>"), where the beat begins or, for the door's and the board's, on
        // the door wall over the door's lamps, where everybody waits; and a short hint where a device needs one - the gems'
        // and the piston rows' lamps, the turning coins' seams, the climb (R929: the file lamps, and the drawers' own lamps
        // blinking before they punch), the roof's drawers and wind jets, the scales, the ramp's rolls (uphill a hop cannot
        // clear a gold bar - the ramp rises under it - so: change lanes), the door's countdown and the board's tiles. The
        // arch's "7" stands on its lintel (Finale).
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            float ground = F(R.Ground), gallery = F(R.Gallery), roof = F(R.Roof), terrace = F(R.Terrace), finale = F(R.Finale);
            float coins = F(R.ForecourtZ1) - 1.2f, rest = F(R.TowerZ(R.TowerRest) - R.TowerDiameter(R.TowerRest) / 2) + .8f, bridge = F(R.J1Z1) - .8f;
            float stand = F(R.ClimbStandZ), face = F(R.FaceTop), walk = F(R.RoofWalkX), gauntlet = F(R.ApronZ1) + .6f;
            float scales = F(R.TerraceZ1) - .6f, mouth = F(R.MintLandingZ1) - .8f;
            float door = F(R.Finale + R.DoorCentreAbove + R.DoorOpeningRadius), wall = F(R.DoorWallZ0) - .05f;
            if (R.BeatLabel.Length != 13) Debug.LogError("[왕실 금고실] 비트가 규칙에 " + R.BeatLabel.Length + "개, 빌더는 13개의 표지판을 세웁니다");

            RoyalVaultLook.Sign(at, RoyalVaultSection.DisplayName, V(0f, ground + 5.5f, 6f), 2.2f);
            BeatSign(at, R.BeatForecourt, V(0f, ground + 4.2f, 6f), 1f);
            BeatSign(at, R.BeatCoins, V(0f, ground + 3.8f, coins), 1f);
            RoyalVaultLook.Sign(at, "보석 추: 발밑 램프가 초록일 때 뛰기", V(0f, ground + 2.9f, coins), .7f);
            RoyalVaultLook.Sign(at, "금화 탑: 테두리가 초록일 때 뛰기", V(0f, F(R.TowerTop(R.TowerRest)) + 2.6f, rest), .7f);
            BeatSign(at, R.BeatJ1, V(F(R.J1CircleX), gallery + 2.8f, F(R.J1CircleZ)), 1f);
            BeatSign(at, R.BeatBridge, V(F(R.BridgeCoinX), gallery + 4.6f, bridge), 1f);
            RoyalVaultLook.Sign(at, "도는 금화: 가운데 이음매로 건너기 · 망치가 지나간 뒤에", V(F(R.BridgeCoinX), gallery + 3.7f, bridge), .7f);
            BeatSign(at, R.BeatClimb, V(0f, face + 2.2f, stand), 1f);
            RoyalVaultLook.Sign(at, "벽타기: 잡기를 누른 채 앞으로 · 램프가 초록일 때", V(0f, face + 1.4f, stand), .8f);
            RoyalVaultLook.Sign(at, "깜빡이는 서랍은 곧 튀어나옴", V(0f, face + .85f, stand), .7f);
            BeatSign(at, R.BeatRoof, V(walk, roof + 4.3f, gauntlet), 1f);
            RoyalVaultLook.Sign(at, "서랍: 빨간 램프가 깜빡이면 기다리기", V(walk, roof + 3.5f, gauntlet), .7f);
            RoyalVaultLook.Sign(at, "바람: 램프가 초록일 때 건너기", V(walk, roof + 2.8f, gauntlet), .7f);

            // R928: over the scales' two signs, on their line (from the terrace's middle the near sign covered them).
            BeatSign(at, R.BeatTerrace, V(F(R.ScalePostX), terrace + 4.9f, scales), 1f);
            BeatSign(at, R.BeatScales, V(F(R.ScalePostX), terrace + 4f, scales), 1f);
            RoyalVaultLook.Sign(at, "저울: 무거운 쪽이 내려간다", V(F(R.ScalePostX), terrace + 3.1f, scales), .8f);
            BeatSign(at, R.BeatMintLanding, V(0f, terrace + 5.4f, mouth), 1f);
            BeatSign(at, R.BeatRamp, V(0f, terrace + 4.5f, mouth), 1f);
            RoyalVaultLook.Sign(at, "금화 비탈길: 큰 금화는 옆으로 · 금괴는 옆 줄로", V(0f, terrace + 3.6f, mouth), .7f);
            // R1003: the door's top 1.2 m higher - its four signs closer together under the wall's top.
            RoyalVaultLook.Sign(at, "원형 금고문: 3 · 2 · 1 다음 열림", V(0f, door + 1.5f, wall), .6f);
            BeatSign(at, R.BeatBalcony, V(0f, door + 1.95f, wall), .8f);
            RoyalVaultLook.Sign(at, "체스 함정판: 빨갛게 깜빡이는 칸에서 비키기", V(0f, door + 2.4f, wall), .6f);
            BeatSign(at, R.BeatBoard, V(0f, door + 2.85f, wall), .8f);
            BeatSign(at, R.BeatRunout, V(0f, finale + 4.4f, F(R.RunoutZ0) + 3f), 1f);
        }

        // R928: a beat's sign - its HUD label (RoyalVaultRules.BeatLabel), so the object is "Label <label>".
        static void BeatSign(Transform at, int beat, Vector3 where, float size) => RoyalVaultLook.Sign(at, R.BeatLabel[beat], where, size);
    }
}
