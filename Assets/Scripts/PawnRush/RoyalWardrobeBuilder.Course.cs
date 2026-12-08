using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush
{
    // What makes the royal wardrobe a section of the round rather than a set of floors (R967; R1027: ten checkpoints): the
    // checkpoints, the kill volumes under the hall, the progress path for the HUD and the validator, the gaps the way
    // crosses on purpose, the beats and the signs. Every place and size is RoyalWardrobeRules'. It runs after every floor
    // and machine is built.
    public static partial class RoyalWardrobeBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            KillVolumes(b);
            ProgressRoute(b);
            MeantGaps(b);
            Signs(b);
        }

        // ------------------------------------------------------------------ checkpoints and kill volumes

        // CP0..CP9 at RoyalWardrobeRules.Checkpoint's ground points, their respawn spots there, facing CheckpointYaw, all
        // shared. Each trigger covers the whole of the floor the Rules give it (CourseBuilder.CoverFloor: the yaws are
        // multiples of 90).
        static void Checkpoints(CourseBuilder b)
        {
            for (int n = 0; n < R.CheckpointX.Length; n++)
            {
                var cp = b.Checkpoint(n, V(F(R.CheckpointX[n]), F(R.CheckpointY[n]), F(R.CheckpointZ[n])), F(R.CheckpointYaw[n]), F(R.CheckpointWidth[n]));
                CourseBuilder.CoverFloor(cp, F(R.CheckpointFloorX0[n]), F(R.CheckpointFloorX1[n]), F(R.CheckpointFloorZ0[n]), F(R.CheckpointFloorZ1[n]));
            }
        }

        // A fall from the ground tier is ended by the 8 m rule before it gets here; one from the lower landing or the hat-box
        // island by the first volume, under the whole hall; the last catches anything that gets past it, far below.
        static void KillVolumes(CourseBuilder b)
        {
            float x0 = F(R.HallX0), x1 = F(R.HallX1), z1 = F(R.HallZ1);
            b.Trigger<KillVolume>("RW kill volume (well)", V(x0, F(R.KillY0), 0f), V(x1, F(R.KillY1), z1));
            b.Trigger<KillVolume>("RW kill volume (far below)", V(x0 - 20f, F(R.CatchY0), -10f), V(x1 + 20f, F(R.WellFloor) - 2f, z1 + 10f));
        }

        // ------------------------------------------------------------------ the progress path

        // One route for both teams: RoyalWardrobeRules.Route's points, the leg from Pi to Pi+1 named by its beat's HUD label.
        static void ProgressRoute(CourseBuilder b)
        {
            var route = new Vector3[R.RouteX.Length];
            for (int i = 0; i < route.Length; i++) route[i] = V(F(R.RouteX[i]), F(R.RouteY[i]), F(R.RouteZ[i]));
            var legs = new string[R.RouteLeg.Length];
            for (int i = 0; i < legs.Length; i++) legs[i] = R.BeatLabel[R.RouteLeg[i]];
            if (legs.Length != route.Length - 1) Debug.LogError("[왕실 옷방] 진행 경로 점 " + route.Length + "개, 구간 이름 " + legs.Length + "개");
            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            go.AddComponent<ProgressPath>().Configure(route, (Vector3[])route.Clone(), legs);
        }

        // Where the way has no floor on purpose (IntendedGap: SectionValidator's 1.5 m rule does not apply there).
        const float GapTall = 6f;

        static void MeantGaps(CourseBuilder b)
        {
            float ground = F(R.Ground);
            // Between the balcony and the cutting table: nothing but the shears, and at both ends not even those while
            // they stand open.
            float sz0 = F(R.BalconyZ1) - .5f, sz1 = F(R.TableZ0) + .5f, sweep = F(R.BladeLength) + 1.5f;
            Root(b, "RW meant gap (the shears)", V(F(R.PivotX), ground + GapTall * .5f - 1.5f, (sz0 + sz1) * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(sweep * 2f, GapTall, sz1 - sz0), "오므려진 재단 가위의 손잡이와 날을 밟고 건넘 — 벌어진 동안에는 양 끝이 바닥에 닿지 않음");
            // Between the cutting table and the ironing board: a lane has no floor while its silk is wound back.
            float lz0 = F(R.TableZ1) - .5f, lz1 = F(R.BoardZ0) + .5f, lanes = F(R.RunnerOffset + R.RunnerWide / 2) + 1f;
            Root(b, "RW meant gap (the silk way)", V(F(R.TableX), ground + GapTall * .5f - 1.5f, (lz0 + lz1) * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(lanes * 2f, GapTall, lz1 - lz0), "깔린 비단을 밟고 건넘 — 감긴 동안에는 그 줄에 바닥이 없음");
            // Over the robe well, from the lower landing's open west side to the west landing, where pawns hang on the robes.
            float x0 = F(R.Rail2X - R.RailRadius) - 1f, x1 = F(R.LowX0) + 2.6f, z = F(R.RailZ), reach = F(R.RailRadius) + 1.5f;
            float y0 = F(R.LowY) - 1f, y1 = F(R.HemHigh + R.RobeTall) + 1f;
            Root(b, "RW meant gap (the robe well)", V((x0 + x1) * .5f, (y0 + y1) * .5f, z)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(x1 - x0, y1 - y0, reach * 2f), "도는 옷걸이의 옷자락에 매달려 예복 우물을 건넘");
            // And from the clasp landing to the terraces: the pearls flow in clusters with bare string between them, and
            // the cushions stand a bounce apart.
            float aside = F(R.NeckOffset + R.NeckBow + R.NeckSway + R.PearlDiameter), nx = F(R.NeckFromX), nz0 = F(R.ClaspZ1) - 1.5f, nz1 = F(R.TerraceZ0) + .5f;
            float ny0 = ground - 1.5f, ny1 = F(R.ClaspRestTop + R.CushionApex + R.PawnTall) + 1f;
            Root(b, "RW meant gap (the pearls)", V(nx, (ny0 + ny1) * .5f, (nz0 + nz1) * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(aside * 2f, ny1 - ny0, nz1 - nz0), "흐르는 진주 묶음을 밟고 건넘(묶음 사이의 맨 줄은 점프) — 또는 가운데 방석에서 방석으로 튀어 건넘");
        }

        // ------------------------------------------------------------------ beats and signs

        // The beats for the HUD and the CSV, in the section frame, first match wins (RoyalWardrobeRules.BeatAt).
        public static SectionBeat[] Beats()
        {
            var beats = new SectionBeat[R.BeatLabel.Length];
            for (int i = 0; i < beats.Length; i++)
                beats[i] = new SectionBeat(R.BeatLabel[i], V(F(R.BeatX0[i]), F(R.BeatY0[i]), F(R.BeatZ0[i])), V(F(R.BeatX1[i]), F(R.BeatY1[i]), F(R.BeatZ1[i])));
            return beats;
        }

        // The signs, in ink, yaw 0 (read coming from -z), in open air over head height, with no collider: the wardrobe's
        // name over the entry, and a short hint where a device needs one.
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            float ground = F(R.Ground), front = F(R.BalconyZ1), ex = F(R.EntryX), tx = F(R.TableX);
            RoyalVaultLook.Sign(at, RoyalWardrobeSection.DisplayName, V(ex, ground + 5.6f, 6f), 2.2f);
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatShears], V(ex, ground + 4.3f, front - 1f), 1f);
            RoyalVaultLook.Sign(at, "가위가 오므려졌을 때만 손잡이에 오를 수 있다 · 가운데 나사 판에서 기다렸다가 날 끝으로", V(ex, ground + 3.5f, front - 1f), .7f);
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatSilk], V(tx, ground + 4.3f, F(R.TableZ1) - 1f), 1f);
            RoyalVaultLook.Sign(at, "깔린 비단만 밟기 · 두 줄은 번갈아 깔린다 · 크랭크 등이 깜빡이면 곧 감긴다", V(tx, ground + 3.5f, F(R.TableZ1) - 1f), .7f);
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatBoard], V(tx, ground + 4.3f, F(R.ShoulderZ1)), 1f);
            RoyalVaultLook.Sign(at, "다리미 피하기 · 높은 봉은 다이빙으로 밑으로, 낮은 봉은 점프", V(tx, ground + 3.5f, F(R.ShoulderZ1)), .7f);
            // Act 2.
            float low = F(R.LowY), lx = F((R.LowX0 + R.LowX1) / 2), mx = F(R.MusicX), gate = F(R.MusicZ - R.MusicRadius), nx = F(R.NeckFromX);
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatRails], V(lx, low + 5.1f, F(R.LowZ1)), 1f);
            RoyalVaultLook.Sign(at, "지나가는 옷을 뛰어 잡고 솔 위로 오르기 · 섬 위에서 놓고 옆 레일의 옷으로", V(lx, low + 4.3f, F(R.LowZ1)), .7f);
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatMusic], V(mx, ground + 4.3f, gate), 1f);
            RoyalVaultLook.Sign(at, "빗살이 튀기 직전에 점프 · 인형이 오면 안쪽으로", V(mx, ground + 3.5f, gate), .7f);
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatPearls], V(nx, ground + 4.3f, F(R.ClaspZ1)), 1f);
            RoyalVaultLook.Sign(at, "두 진주 줄 위로 추가 흔들린다 · 가운데 방석은 밟으면 튄다 — 앞으로 누르고 있으면 다음 방석으로, 떼면 제자리", V(nx, ground + 3.5f, F(R.ClaspZ1)), .7f);
            // Act 3.
            float g0 = F(R.GalleryY(0)), gz = F(R.GalleryZ0(0));
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatTerraces], V(0f, g0 + 4.7f, gz), 1f);
            RoyalVaultLook.Sign(at, "층마다 두 옷장 가운데 하나만 지붕 문이 열린다 · 등 켜진 옷장이 진짜, 상자로 막힌 옷장은 가짜", V(0f, g0 + 3.9f, gz), .7f);
        }
    }
}
