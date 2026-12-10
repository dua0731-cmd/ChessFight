using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush
{
    // What makes the royal wardrobe a section of the round rather than a set of floors (R967; R1055: seven checkpoints): the
    // checkpoints, the kill volume under the hall, the progress path for the HUD and the validator, the gaps the way crosses
    // on purpose, the beats and the signs. Every place and size is RoyalWardrobeRules'. It runs after every floor and machine
    // is built.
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

        // CP0..CP6 at RoyalWardrobeRules.Checkpoint's ground points, their respawn spots there, facing CheckpointYaw, all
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

        // Nothing here falls far: the dress lies under the pearl ways and the shears, the merge floor under the slide and the
        // robes. A fall from the pearls knocks down on landing (RoyalVaultRules' landing impact) and goes on along the dress;
        // the 8 m rule ends anything longer. One volume far below catches whatever gets through a floor.
        static void KillVolumes(CourseBuilder b)
        {
            float x0 = F(R.HallWestX) - 20f, x1 = F(R.HallHalf) + 20f, z1 = F(R.HallZ1) + 20f;
            b.Trigger<KillVolume>("RW kill volume (far below)", V(x0, F(R.CatchY0), -20f), V(x1, F(R.CatchY1), z1));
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

        // Where the way has no floor on purpose (IntendedGap: SectionValidator's 1.5 m rule does not apply there): over the
        // robe rails, where pawns hang on the robes.
        static void MeantGaps(CourseBuilder b)
        {
            float x0 = F(R.Rail2X - R.RailRadius) - 1f, x1 = F(R.Rail1X + R.RailRadius) + 1f, z = F(R.RailZ), reach = F(R.RailRadius) + 1.5f;
            float y0 = F(R.Ground) - 1f, y1 = F(R.HemHigh + R.RobeTall) + 1f;
            Root(b, "RW meant gap (the robe rails)", V((x0 + x1) * .5f, (y0 + y1) * .5f, z)).gameObject.AddComponent<IntendedGap>()
                .Configure(V(x1 - x0, y1 - y0, reach * 2f), "도는 옷걸이의 옷자락에 매달려 서쪽 승강장까지 오름 — 떨어지면 아래 합류 바닥");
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
        // inside the entry, and a short hint where a course starts.
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            float ground = F(R.Ground), front = F(R.TerraceZ0) - .4f, top = F(R.TopY), merge = F(R.MergeX0) + 3f;
            RoyalVaultLook.Sign(at, RoyalWardrobeSection.DisplayName, V(F(R.EntryX), ground + 6.3f, 2.2f), 2.2f);
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatTerraces], V(0f, ground + 4.6f, front), 1f);
            RoyalVaultLook.Sign(at, "옷장 안 사다리를 오른다 · 진짜 옷장은 지붕 문이 열리고, 가짜 옷장은 모자 상자가 쏟아진다", V(0f, ground + 3.8f, front), .7f);
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatPearls], V(0f, top + 3.6f, F(R.NeckZ0) + .6f), 1f);
            RoyalVaultLook.Sign(at, "진주에 내려앉으면 그 진주와 앞뒤 진주가 흔들린다 · 흔들리는 진주 위에서는 휘청 · 벌어진 가위를 타고 건너편 길로",
                                V(0f, top + 2.8f, F(R.NeckZ0) + .6f), .7f);
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatDress], V(0f, ground + 4.4f, F(R.RidgeZ(1))), 1f);
            RoyalVaultLook.Sign(at, "다리미가 지나간 주름은 한동안 펴진다 · 나가는 길은 북서쪽, 다리미가 지킨다", V(0f, ground + 3.6f, F(R.RidgeZ(1))), .7f);
            RoyalVaultLook.Sign(at, R.BeatLabel[R.BeatRails], V(merge, ground + 4.6f, F(R.NorthZ0) + 1.5f), 1f);
            RoyalVaultLook.Sign(at, "지나가는 옷을 뛰어 잡고 올라 탄다 · 섬 위에서 옆 레일의 옷으로 · 떨어지면 첫 레일부터 다시", V(merge, ground + 3.8f, F(R.NorthZ0) + 1.5f), .7f);
        }
    }
}
