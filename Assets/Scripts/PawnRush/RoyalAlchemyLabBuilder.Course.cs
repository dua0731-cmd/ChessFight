using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;

namespace ChessFight.PawnRush
{
    // What makes the Royal Alchemy Lab a section of the round: twelve checkpoints (the design's), the floors that end a run -
    // the store's (1.5 s: everything that falls ends there), the cauldron's dome (1.5 s) and the open flask's gold (1 s, 12-29) - and a deep one under it all,
    // the crossings in the air (the two steam jumps' throws, the pressure fork's two rows), the progress path, the beats, the
    // signs and the arrows. A fall of
    // more than 8 m is the character's own FallDistanceRespawn as well. All in the lab's frame, which is the section's.
    public static partial class RoyalAlchemyLabBuilder
    {
        // alchemy_lab_layout.py WAY: the one route. Way[i] -> Way[i + 1] is a '펑' for i in HopAt (the steam jumps' throws
        // ③ ⑤ and the pressure fork's two rows ⑦) and the climb up the worm for i == ClimbAt. Grey box, 12-20: 22 - 23 and
        // 46 - 48 follow the steam jumps' landings (Hop3To, Hop5To). v0.4 (12-28): 54 - 61 go off the deck on to the fork's line
        // and straight along it.
        public static readonly Vector3[] Way =
        {
            V(0f, 0f, 0f), V(0f, 0f, 7f), V(0f, 4.4f, StemTop),
            V(-1.8f, 4.4f, 32.62f), V(-3.57f, 4.4f, 32.98f), V(-5.27f, 4.4f, 33.57f), V(-18.27f, 4.4f, 39f), V(-31.32f, 4.4f, 44.46f),
            V(-32.41f, 4.4f, 45.07f), V(-33.36f, 4.4f, 45.88f), V(-34.12f, 4.4f, 46.87f), V(-34.66f, 4.4f, 48f), V(-34.95f, 4.4f, 49.21f),
            V(-34.98f, 4.4f, 50.46f), V(-34.76f, 4.4f, 51.69f), V(-34.28f, 4.4f, 52.84f), V(-33.58f, 4.4f, 53.87f), V(-32.68f, 4.4f, 54.74f),
            V(-31.62f, 4.4f, 55.4f), V(-30.45f, 4.4f, 55.82f), V(-29.21f, 4.4f, 56f), V(-19.87f, 4.4f, 56.32f),
            V(1.15f, 8.8f, 56.94f), V(2.3f, 8.8f, 56.75f), V(3.34f, 8.8f, 56.48f), V(26.28f, 8.8f, 49.84f),
            V(26.28f, 13.2f, 49.84f), V(27.03f, 13.2f, 47.67f), V(28.27f, 13.2f, 47.96f), V(29.54f, 13.2f, 47.98f), V(30.79f, 13.2f, 47.73f),
            V(31.96f, 13.2f, 47.22f), V(33f, 13.2f, 46.48f), V(33.85f, 13.2f, 45.53f), V(34.49f, 13.2f, 44.43f), V(34.88f, 13.2f, 43.21f),
            V(35f, 13.2f, 41.95f), V(34.85f, 13.2f, 40.68f), V(34.44f, 13.2f, 39.48f), V(33.79f, 13.2f, 38.38f), V(32.92f, 13.2f, 37.45f),
            V(31.87f, 13.2f, 36.73f), V(30.69f, 13.2f, 36.24f), V(29.44f, 13.2f, 36.02f), V(28.16f, 13.2f, 36.06f), V(18.5f, 13.2f, 37.4f),
            V(-3.18f, 17.6f, 40.91f), V(-3.69f, 17.6f, 41.27f), V(-4.24f, 17.6f, 41.76f), V(-4.68f, 17.6f, 42.24f), V(-5.46f, 17.6f, 43.52f),
            V(-5.91f, 17.6f, 44.96f), V(-5.98f, 17.6f, 46.46f), V(-6.1f, 17.6f, 47.93f), V(-6.7f, 17.6f, 49.4f), V(-7.25f, 17.6f, 50.8f),
            OnAxis(0f, -14.7f, L4), OnAxis(0f, -13.9f, L4), OnAxis(0f, -ForkRow, L4), OnAxis(0f, TankIn, L4), OnAxis(0f, 1f, L4),
            V(0f, 17.6f, FlaskIn), V(0f, 17.6f, 80f),
        };
        public static readonly int[] HopAt = { 21, 45, 58, 60 };
        public const int ClimbAt = 25;
        // The first point of each beat (① .. ⑦) and the beat names.
        public static readonly int[] BeatStarts = { 0, 3, 8, 22, 27, 46, 57 };
        public const string Beat1 = "1 풀무 바람", Beat2 = "2 관 마디", Beat3 = "3 슈퍼 점프", Beat4 = "4 냉각관", Beat5 = "5 증류 단지",
                            Beat6 = "6 투구 뚜껑", Beat7 = "7 압력 갈래";
        public static readonly string[] BeatNames = { Beat1, Beat2, Beat3, Beat4, Beat5, Beat6, Beat7 };

        public static bool IsHop(int i) => System.Array.IndexOf(HopAt, i) >= 0;

        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            b.Trigger<KillVolume>("AL kill volume (deep)", V(-70f, -16f, -30f), V(70f, -14f, 110f));
            b.Trigger<KillVolume>("AL store floor (1.5 s)", V(-HallR - 1f, Cellar - .5f, HallC.y - HallR - 1f), V(HallR + 1f, Cellar + 1.7f, HallC.y + HallR + 1f)).SetRespawnDelay(1.5f);
            // The cauldron's dome: not walked; whoever drops on it from the plate goes back (two boxes: over the whole dome north
            // of the plate, and its south rim under the plate).
            b.Trigger<KillVolume>("AL cauldron dome (1.5 s)", V(-CauldronR, -1f, 37.5f), V(CauldronR, 6f, StillC.y + CauldronR)).SetRespawnDelay(1.5f);
            b.Trigger<KillVolume>("AL cauldron dome rim (1.5 s)", V(-8f, -1f, StillC.y - CauldronR), V(8f, 3f, 37.5f)).SetRespawnDelay(1.5f);
            // Crossed in the air, not on a floor (IntendedGap: the validator's 1.5 m rule does not apply).
            void Gap(string name, Vector3 min, Vector3 max, string why)
            {
                var go = new GameObject(name);
                go.transform.SetParent(b.parent, false);
                go.transform.localPosition = (min + max) * .5f;
                go.AddComponent<IntendedGap>().Configure(max - min, why);
            }
            Gap("AL steam jump (west) to the neck ring", V(-21.7f, 3.4f, 52.7f), V(2.6f, 12.4f, 59.9f), "슈퍼 점프: 증기가 목 고리로 튕겨 올림 (4.4 → 8.8 m)");
            Gap("AL steam jump (east) to the top deck", V(-4.8f, 12.2f, 33.8f), V(20.3f, 21.2f, 42.2f), "슈퍼 점프: 증기가 꼭대기 판으로 튕겨 올림 (13.2 → 17.6 m)");
            Gap("AL pressure fork to the cooling tank", V(-9f, 16.6f, 53f), V(-2.5f, 19.6f, 65f), "압력 갈래: 센 원 하나만 냉각 통 뚜껑의 금 고리로 튕김 (17.6 → 17.6 m)");
            Gap("AL cooling tank to the receiving flask", V(-4.5f, 16.6f, 65f), V(1.5f, 19.6f, 79f), "압력 갈래: 지금 압력이 온 원만 받는 플라스크의 금 고리로 튕김");
            ProgressRoute(b);
            Signs(b);
        }

        // ------------------------------------------------------------------ checkpoints

        // alchemy_lab_layout.py CHECKPOINTS (8 is 0.5 degrees round from the design's, away from the pots' foam). Grey box,
        // 12-20: 5 and 9 moved 2 m on from the steam jumps' landings, out from under whoever comes down. The round makes them
        // 0 .. 11; each faces the way on. 12-20 (the user died at once on coming back to 9: "이 구간 리스폰이 도면 장애물이 바로
        // 있어서 죽어버려"): every respawn spot out of the devices - 9 behind the shut vents (QuietFrom .. QuietTo), 1 in the lee
        // of the shield at z 20.5 (it stood where both bellows blow), 2 on the plate past the second bellows' wind (z > 32.5).
        // v0.4 (12-28, the user: "사진에서 죽으면 증류 단지 때문에 리스폰 되자마자 바로 죽어"): 8 stood between pots 1 and 2, its spots 13 cm
        // out of the foam and the foam's push at whoever took one step; now on the pier past the last pot, 6.9 m from it. Who the
        // pots throw off starts again before the first one (7). 10 and 11 stand on the fork's line, facing along it.
        // 12-30: 6 is 1.2 m back along the bridge - the hot slug now strikes whoever stands against the worm's foot (CoolingWorm).
        public static readonly Vector3[] CheckpointAt =
        {
            V(0f, L0, 3.5f), V(1.2f, StemY(20.5f), 20.5f), V(-1.8f, L1, 33.9f), V(-18.13f, L1, 38.95f), V(-30.2f, L1, 45.4f), V(3.03f, L2, 56.57f),
            V(23.97f, L2, 49.92f), V(27.04f, L3, 47.67f), V(23.33f, L3, 36.73f), V(-5.09f, L4, 42.82f), OnAxis(0f, -15.3f, L4), OnAxis(0f, -.6f, L4),
        };
        public static readonly float[] CheckpointYaw = { 0f, 0f, 270f, 292.7f, 299f, 107.7f, 107.7f, 70.9f, 277.9f, 328f, ForkYaw, ForkYaw };

        // A checkpoint's trigger over the whole disc of radius `r` round `c` (3 m up from its floor); its respawn spots stay.
        static CourseCheckpoint CoverDisc(CourseCheckpoint cp, Vector2 c, float r)
        {
            var t = cp.transform;
            Vector3 centre = Quaternion.Inverse(t.localRotation) * (V(c.x, t.localPosition.y, c.y) - t.localPosition);
            return CourseBuilder.CheckpointBox(cp, V(centre.x, 0f, centre.z), V(2f * r, 3f, 2f * r));
        }

        static void Checkpoints(CourseBuilder b)
        {
            CourseBuilder.CoverFloor(b.Checkpoint(0, CheckpointAt[0], CheckpointYaw[0], 10f), EntryX0, EntryX1, 0f, EntryZ1);           // the entry plate
            CourseBuilder.CheckpointBox(b.Checkpoint(1, CheckpointAt[1], CheckpointYaw[1], 1.5f), V(-1.2f, 0f, 0f), V(6f, 3f, 2f));      // the stem, in a shield's lee
            CourseBuilder.CheckpointBox(b.Checkpoint(2, CheckpointAt[2], CheckpointYaw[2], 3f), V(-1.3f, 0f, 0f), V(6f, 3f, 3f));        // the cauldron's plate
            CourseBuilder.CheckpointBox(b.Checkpoint(3, CheckpointAt[3], CheckpointYaw[3], 2.4f), Vector3.zero, V(2.6f, 3f, 1.4f));      // the west bridge's middle
            // 4 (12-21, the user: "여기 리스폰 구간 오른쪽으로 나가면 리스폰 터치를 안하고 나갈거 같아"): an athanor's top is a ring round its
            // flue, walked either way on the west one - 4 covers the whole top.
            CoverDisc(b.Checkpoint(4, CheckpointAt[4], CheckpointYaw[4], 4f), WestT, TowerR + .3f);                                     // the west athanor's top
            CourseBuilder.CheckpointBox(b.Checkpoint(5, CheckpointAt[5], CheckpointYaw[5], 4f), Vector3.zero, V(5f, 3f, 3f));            // the neck ring
            CourseBuilder.CheckpointBox(b.Checkpoint(6, CheckpointAt[6], CheckpointYaw[6], 2.4f), Vector3.zero, V(2.6f, 3f, 2f));        // the worm's foot
            CourseBuilder.CheckpointBox(b.Checkpoint(7, CheckpointAt[7], CheckpointYaw[7], 3f), Vector3.zero, V(4f, 3f, 3f));            // over the worm
            // The east pier past pot 3, from the athanor's rim to its head's end and 4.5 m either side: whoever leaps from the rim
            // straight on to the head goes through it too.
            CourseBuilder.CheckpointBox(b.Checkpoint(8, CheckpointAt[8], CheckpointYaw[8], 2.4f), V(0f, 0f, 2f), V(9f, 3f, 10.4f));
            CourseBuilder.CheckpointBox(b.Checkpoint(9, CheckpointAt[9], CheckpointYaw[9], 3f), Vector3.zero, V(4f, 3f, 2f));            // the top deck
            CourseBuilder.CheckpointBox(b.Checkpoint(10, CheckpointAt[10], CheckpointYaw[10], 6f), V(0f, 0f, 3f), V(17.6f, 3f, 8f));     // the forked-pipe landing
            CourseBuilder.CheckpointBox(b.Checkpoint(11, CheckpointAt[11], CheckpointYaw[11], 4f), V(0f, 0f, .6f), V(2f * TankR, 3f, 2f * TankR));   // the cooling tank's lid
        }

        // ------------------------------------------------------------------ the progress path

        static void ProgressRoute(CourseBuilder b)
        {
            var legs = new string[Way.Length];
            for (int i = 0; i < Way.Length; i++)
            {
                int beat = 0;
                for (int k = 0; k < BeatStarts.Length; k++) if (i >= BeatStarts[k]) beat = k;
                legs[i] = BeatNames[beat];
            }
            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            var points = (Vector3[])Way.Clone();
            go.AddComponent<ProgressPath>().Configure(points, (Vector3[])points.Clone(), legs);
        }

        // ------------------------------------------------------------------ beats

        // Areas for the HUD, the CSV and the loading camera, in the section's frame; the first that holds a pawn wins.
        public static SectionBeat[] Beats()
        {
            SectionBeat Beat(string name, float x0, float y0, float z0, float x1, float y1, float z1) => new SectionBeat(name, V(x0, y0, z0), V(x1, y1, z1));
            return new[]
            {
                Beat(Beat7, -15.5f, L4 - .5f, 51.4f, 2f, L4 + 5f, 60.5f),
                Beat(Beat7, TankC.x - TankR, L4 - .5f, TankC.y - TankR, TankC.x + TankR, L4 + 5f, TankC.y + TankR),
                Beat(Beat7, FlaskX0, L4 - .5f, FlaskZ0, FlaskX1, L4 + 5f, ExitZ + .5f),
                Beat(Beat6, -8.5f, L4 - .5f, 37.5f, .5f, L4 + 5f, 54.5f),
                Beat(Beat5, 16f, L3 - .5f, 33f, 37f, L3 + 4f, 50f),
                Beat(Beat4, 2f, L2 - .5f, 47f, 28f, L3, 58f),
                Beat(Beat4, -2f, L2 - .5f, 53f, 7f, L2 + 4f, 60f),
                Beat(Beat3, -37f, L1 - .5f, 41f, -17f, L1 + 4f, 60.5f),
                Beat(Beat2, -32f, L1 - .5f, 32f, -4f, L1 + 4f, 46f),
                Beat(Beat2, -11f, L1 - .5f, 32.5f, 6f, L1 + 4f, 38f),
                Beat(Beat1, -7f, -.5f, -1f, 10f, L1 + 4f, 33f),
            };
        }

        // ------------------------------------------------------------------ signs, arrows and carpets

        // "N. 장소: 할 일" signs over head height, no collider; each turned to whoever comes to it (yaw 0: read coming from
        // -z, 90: coming from -x, -90: coming from +x, 180: coming from +z).
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            Look.Sign(at, "왕실 연금술실 · 증류하는 날", V(0f, 5.6f, .8f), 1.4f);
            Look.Sign(at, "1. 풀무 바람: 풀무 가죽이 부풀면 곧 바람 — 쇠 기둥의 바람막이 판 뒤에 숨었다가 다음 기둥까지 달린다",
                      V(0f, 3.4f, 5.6f), .8f);
            Look.Sign(at, "2. 관 마디: 이음 테가 밀리면 곧 열린다 · 탑 쪽부터 물결처럼 — 닫힌 마디를 건너거나 열린 틈을 뛰어넘는다",
                      V(-6.6f, L1 + 3.4f, 34.6f), .8f, -67f);
            Look.Sign(at, "3. 슈퍼 점프: 압력계 바늘이 빨간 칸에 닿으면 '펑' — 원 위에 선 모두를 증기가 목 고리로 튕겨 올린다",
                      V(-18f, L1 + 4.6f, 56.3f), .8f, 90f);
            Look.Sign(at, "4. 냉각관: 들보가 내려가면 뜨거운 덩어리가 관을 오른다 — 덩어리가 지나간 바로 뒤에 주황 관을 오른다",
                      V(6.5f, L2 + 3.2f, 55.4f), .8f, 107.7f);
            Look.Sign(at, "5. 증류 단지: 뚜껑이 덜컹이면 곧 끓어 넘친다 · 거품이 탑 밖으로 민다 — 부두 끝 원의 증기가 꼭대기 판으로 튕겨 올린다",
                      V(29.9f, L3 + 3.2f, 48.65f), .8f, 71f);
            Look.Sign(at, "6. 투구 뚜껑: 판에 그을음 고리가 보이면 김이 퍼진다 — 다이빙으로 김 밑을 지난다",
                      Polar(StillC, 6f, 226f, L4 + 3.3f), .8f, -46f);
            // (⑦ has none since v0.4: the line, the lights and the running balls say it. The user, 12-27: no way signs' texts.)
        }

        // Gold arrows along the way (">", every 4 m on each walked leg) and red carpets where it starts and ends.
        static void TheWay(CourseBuilder b)
        {
            var at = b.Group("AL the way");
            for (int i = 1; i < Way.Length; i++)
            {
                if (IsHop(i - 1) || i - 1 == ClimbAt) continue;
                Vector3 from = Way[i - 1], to = Way[i], d = to - from;
                float length = d.magnitude;
                if (length < .05f) continue;
                var turn = Quaternion.LookRotation(d / length, Vector3.up);
                for (float s = 1.5f; s < length - .5f; s += 4f)
                    Chevron(at, from + d / length * s + V(0f, .03f, 0f), turn);
            }
            void Rug(float y, float x0, float x1, float z0, float z1) => YardKit.Span(at, "AL red carpet", V(x0, y + .005f, z0), V(x1, y + .02f, z1), Carpet, YardKit.Solid.None);
            Rug(L0, -1.5f, 1.5f, .2f, 6.5f);
            Rug(L4, -1.5f, 1.5f, FlaskZ0 + .4f, ExitZ - .2f);
            // ⑦ Along its line from the deck to the circles (they point between the middle two), and on the lid to the exit.
            var line = Quaternion.Euler(0f, ForkYaw, 0f);
            foreach (float forward in new[] { -16.4f, -14.75f, -13.1f, .1f }) Chevron(at, OnAxis(0f, forward, L4 + .03f), line);
        }

        // An arrow ">" pointing along `turn`: two gold bars.
        static void Chevron(Transform parent, Vector3 at, Quaternion turn)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var arm = turn * Quaternion.Euler(0f, s * 40f, 0f);
                YardKit.Box(parent, "AL arrow", at - arm * V(0f, 0f, .45f), V(.2f, .02f, 1f), Arrow, YardKit.Solid.None, arm);
            }
        }
    }
}
