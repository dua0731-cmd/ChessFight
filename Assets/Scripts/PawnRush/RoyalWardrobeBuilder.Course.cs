using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush
{
    // What makes the royal wardrobe a section of the round rather than a set of floors (R967; R1060, R1062: seven checkpoints): the
    // checkpoints, the kill volumes, the progress path for the HUD and the validator, the gaps the way crosses on purpose,
    // the beats and the signs. Every place and size is RoyalWardrobeRules'. It runs after every floor and machine is built.
    public static partial class RoyalWardrobeBuilder
    {
        // How far under a rail's lower floor its pit sends whoever fell back.
        const float PitCatch = 3.2f;

        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            KillVolumes(b);
            ProgressRoute(b);
            MeantGaps(b);
            Signs(b);
        }

        // ------------------------------------------------------------------ checkpoints and kill volumes

        // CP0..CP8 at RoyalWardrobeRules.Checkpoint's ground points, their respawn spots there, facing CheckpointYaw, all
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

        // Over the hall's floor, under the chests and the platforms; higher up in each rail's pit, so nobody falls two storeys
        // off the last one, and as high under the ironing board's open sides; and one far below for whatever gets through a
        // floor. (The ring chest's slots have their own.)
        static void KillVolumes(CourseBuilder b)
        {
            float half = F(R.WideHalf), z1 = F(R.HallZ1) - F(R.WallThick), low = F(R.CatchY0);
            b.Trigger<KillVolume>("RW kill volume (hall floor)", V(-half, low, F(R.TopZ1) + .2f), V(half, F(R.CatchY1), z1));
            for (int rail = 0; rail < R.RailCount; rail++)
                b.Trigger<KillVolume>("RW kill volume (rail " + (rail + 1) + ")", V(-half, low, F(R.RestZ1(rail)) + .1f),
                                      V(half, F(R.RestY(rail)) - PitCatch, F(R.RestZ0(rail + 1)) - .1f));
            b.Trigger<KillVolume>("RW kill volume (ironing board)", V(-half, low, F(R.BoardZ0) - .1f), V(half, F(R.BoardY) - PitCatch, F(R.BoardZ1) + .1f));
            b.Trigger<KillVolume>("RW kill volume (far below)", V(-half - 20f, -30f, -20f), V(half + 20f, -20f, F(R.HallZ1) + 20f));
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

        // Where the route has no floor on purpose (IntendedGap: SectionValidator's 1.5 m rule does not apply there): down the
        // middle between the two lanes, where nobody walks but on the tray and the cushion, over the two pairs of shears, which are the floor only while
        // they are shut, and over the robe rails, where pawns hang on the robes.
        static void MeantGaps(CourseBuilder b)
        {
            float z0 = F(R.TopZ1) - .6f, z1 = F(R.LandZ0) + .1f, y = F(R.ChestY);
            Root(b, "RW meant gap (between the lanes)", V(0f, y, (z0 + z1) * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(2f, 4f, z1 - z0), "진행 경로는 두 길의 한가운데를 잰다 — 실제로는 왼쪽이나 오른쪽 상자로 가다가 가운데 쟁반과 방석에서 만난다");
            z0 = F(R.LandZ1) - .1f;
            z1 = F(R.TableZ0) + .1f;
            Root(b, "RW meant gap (shears)", V(0f, y, (z0 + z1) * .5f)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(F(R.TableHalf) * 2f, 4f, z1 - z0), "가위 두 자루가 길이다 — 오므려질 때 타고, 날 끝에서 다음 가위의 날로 넘어간다; 떨어지면 승강장에서 다시");
            for (int rail = 0; rail < R.RailCount; rail++)
            {
                z0 = F(R.RestZ1(rail)) - .1f;
                z1 = F(R.RestZ0(rail + 1)) + .1f;
                float y0 = F(R.RestY(rail)) - 1f, y1 = F(R.RestY(rail + 1) + R.RobeTall) + 2f, wide = F(R.RailRadius) * 2f + 3f;
                Root(b, "RW meant gap (rail " + (rail + 1) + ")", V(0f, (y0 + y1) * .5f, (z0 + z1) * .5f)).gameObject.AddComponent<IntendedGap>()
                    .Configure(V(wide, y1 - y0, z1 - z0), "도는 옷걸이의 예복에 매달려 다음 바닥까지 오름 — 떨어지면 앞 바닥에서 다시");
            }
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

        // The signs, in ink, yaw 0 (read coming from -z), in open air over head height, with no collider: the wardrobe's name
        // inside the entry, a short hint where a course starts, and at the fork what either lane is.
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            float ground = F(R.Ground), front = F(R.TerraceZ0) - .4f, top = F(R.TopY), fork = F(R.ForkZ1);
            RoyalVaultLook.Sign(at, RoyalWardrobeSection.DisplayName, V(F(R.EntryX), ground + 6.3f, 2.2f), 2.2f);
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatTerraces], V(0f, ground + 4.6f, front), 1f);
            RoyalVaultLook.Sign(at, "옷장 안 사다리를 오른다 · 진짜 옷장은 지붕 문이 열리고, 가짜 옷장은 모자 상자가 쏟아진다", V(0f, ground + 3.8f, front), .7f);
            for (int lane = 0; lane < R.Lanes; lane++)
            {
                float x = F(R.LaneMid(lane));
                RoyalVaultLook.Sign(at, R.LaneLabel[lane], V(x, top + 4.6f, fork), 1.2f);
                RoyalVaultLook.Sign(at, R.LaneHint[lane], V(x, top + 3.8f, fork), .7f);
            }
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatShears], V(0f, top + 4.3f, F(R.LandZ1) - .6f), .7f);
            RoyalVaultLook.Sign(at, "가위가 오므려질 때 고리에 올라탄다 · 날 끝에서 다음 가위의 날로 · 떨어지면 승강장에서 다시", V(0f, top + 3.75f, F(R.LandZ1) - .6f), .45f);
            for (int rail = 0; rail < R.RailCount; rail++)
            {
                float y = F(R.RestY(rail)), z = F(R.RestZ1(rail)) - .6f;
                // Small and short: from the floor's edge the sign is a few steps off, and a long line ran out of sight either side.
                RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatRail0 + 2 * rail], V(0f, y + 4.3f, z), .7f);
                if (rail == 0) RoyalVaultLook.Sign(at, "지나가는 예복을 잡고 건너편까지 · 향수가 뿜어질 때는 예복 뒤로(A · D) · 맞으면 떨어진다", V(0f, y + 3.75f, z), .45f);
            }
            float board = F(R.BoardY), boardZ = F(R.FieldZ0) - .4f;
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatBoard], V(0f, board + 4.3f, boardZ), .7f);
            RoyalVaultLook.Sign(at, "다리미를 피해 건넌다 · 주름은 뛰어넘고, 다리미가 지나간 자리는 잠깐 평평하다 · 밀려 떨어지면 다림판 앞에서 다시", V(0f, board + 3.75f, boardZ), .45f);
        }
    }
}
