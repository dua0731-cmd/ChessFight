using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // What makes the jewel workshop a section of the round: twelve checkpoints (the design's, three nudged off the jewels'
    // plates so nobody is put back into a light; since 12-21 one more after the sieves, since 12-25 one after the claws and
    // one on the grinding corner), the floors that end a run - the polishing vats under the lofts (a scattered light, a
    // cart's push, a tipped frame), the two grindstone troughs, the dust pits' dead zones (Yard) and a deep one under it
    // all - the progress path, the beats, the signs and the arrows. All in the workshop's frame, which is the section's.
    // R1123 (the user, 12-25: "물에 떨어지면 뚫고 들어가고 물레방쪽은 아예 데드존이 없어"): the vats waited 1.5 s, the body sinking
    // through the water to its floor meanwhile, and the troughs were waded in, back to a ladder. Now every water takes one
    // T.WaterKill under its face, at once.
    public static partial class RoyalJewelWorkshopBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            b.Trigger<KillVolume>("JW kill volume (deep)", V(-70f, -14f, -30f), V(70f, -12f, 170f));
            b.Trigger<KillVolume>("JW polishing vats' dead zone", V(HallX0, VatFloor - .5f, YardZ1), V(HallX1, VatY - T.WaterKill, HallZ1)).SetRespawnDelay(0f);
            // The troughs, wall to wall: under the feet of whoever crosses between a stone and its step.
            const float w = TroughWall;
            float bed = GrindY - T.TroughD - .3f, face = TroughY - T.WaterKill;
            b.Trigger<KillVolume>("JW trough 1's dead zone", V(StripX0 + w, bed, Row1Z0 + w), V(HallX1, face, Row1Z1 - w)).SetRespawnDelay(0f);
            b.Trigger<KillVolume>("JW trough 2's dead zone", V(Row2X0 + w, bed, GrindWingZ0 + w), V(Row2X1 - w, face, GrindZ1 - w)).SetRespawnDelay(0f);
            // Ridden on a light, not walked (IntendedGap: the validator's 1.5 m rule does not apply). And the sieve line's gaps
            // (0.7 - 2.5 m as the sieves swing, jumped on the beat), counted as floor while the pit was 1.5 m deep (12-21).
            void Gap(string name, Vector3 min, Vector3 max, string why)
            {
                var go = new GameObject(name);
                go.transform.SetParent(b.parent, false);
                go.transform.localPosition = (min + max) * .5f;
                go.AddComponent<IntendedGap>().Configure(max - min, why);
            }
            Gap("JW light 1's ride", V(10f, -1f, 30.5f), V(29f, SawY + 3f, Land1.z + .5f), "받침대 보석의 빛을 타고 원석 다락(4.4 m)으로");
            Gap("JW light 2's ride", V(9f, SawY - 1f, SawZ1 - .5f), V(29f, GrindY + 3f, Land2.z + .5f), "거울에 꺾인 빛을 타고 숫돌 다락(8.8 m)으로");
            Gap("JW light 3's ride", V(0f, GrindY - 1f, Row2Z + .7f), V(29f, PolishY + 3f, Land3.z + .5f), "거울에 꺾인 빛을 타고 광내기 다락(13.2 m)으로");
            Gap("JW prism 1's branch", V(ShelfFrameX[0] - 1.5f, PolishY - 1f, Rings1Z - .5f), V(ShelfFrameX[2] + 1.5f, ShelfY + 3f, ShelfZ0 + .3f), "프리즘 1 갈래를 타고 북쪽 선반(17.6 m)으로");
            Gap("JW prism 2's branch", V(StandX1 - .5f, ShelfY - 1f, StandFrameZ[0] - 2f), V(Rings2X + .5f, StandY + 3f, StandFrameZ[2] + 2f), "프리즘 2 갈래를 타고 왕관 진열대(20 m)로");
            Gap("JW the sieve line's gaps", V(Pits[0].x, -1f, T.LineStart[0].y - T.SieveW * .5f), V(Pits[0].y, YardY + 3f, T.LineStart[0].y + T.SieveW * .5f),
                "흔들리는 체 사이 틈(0.7 ~ 2.5 m)을 박자 맞춰 뛰어 건넘 — 밑은 깊은 구덩이 데드존");
            ProgressRoute(b);
            Signs(b);
        }

        // ------------------------------------------------------------------ checkpoints

        // jewel_workshop_layout.py CHECKPOINTS (CP1, CP3, CP5 moved off the plates); each trigger over the floor it stands on
        // (Cover: a second box; the respawn stays on the checkpoint's point).
        static void Checkpoints(CourseBuilder b)
        {
            CourseBuilder.CheckpointBox(b.Checkpoint(0, V(0f, YardY, 1f), 0f, 10f), Vector3.zero, V(12f, 3f, 2f));                     // the entry
            // 12-21: past the sieves, facing the claws' causeway (pit 2 has no ramp back now).
            var corner = b.Checkpoint(1, V(-29.5f, YardY, 7f), 0f, 4f);
            Cover(corner, HallX0, Pits[0].x, 1f, Pits[1].z);                                                         // the south-west corner
            // R1123 (12-25): and the causeway's foot - one who jumped off the last sieve straight to it passed the corner by,
            // and the first claw then sent them back to the entry. Off pit 1's edge, so nobody falling in touches it.
            Also(corner, Pits[0].x, T.CauseX1, Pits[0].w + .6f, Pits[1].z);
            // R1123 (12-25, the user: "체크포인트 데드존 누락된 부분 확인 해"): past the claws there was none for 30 m - over the
            // parapet, or back into pit 2, meant all three claws again. A metre off pit 2 (one let go over it, arms out, does
            // not reach it), the heap's whole side from 2 m past the causeway (beyond the claws' reach).
            var past = b.Checkpoint(2, V(-20.5f, YardY, 31.8f), 90f, 4f);
            Cover(past, HallX0, T.CauseX1 + 2f, Pits[1].w + 1f, YardZ1 - .3f);                                       // past the claws
            Also(past, T.CauseX1 + 2f, -12f, Heaps[0].w, YardZ1 - .3f);
            Cover(b.Checkpoint(3, V(8.5f, YardY, 31.8f), 90f, 4f), 3f, Plate1.x - PlateR, Heaps[0].w, YardZ1 - .3f); // the north way
            Cover(b.Checkpoint(4, V(RowX, SawY, 45f), 0f, 6f), StripX0, HallX1, SawZ0, T.CartZ[0] - 2f);             // the cutting loft
            // R1123 (the user, 12-21: "빛 2에서 떨어지고 다시 리스폰 됐을 때 약간 뒤에서 태어나 약간만 앞에서 리스폰 되고 몇걸음만 가면 빛 2를
            // 다시 탈 수 있게 해줘 그러나 바로 타지면 안돼"): its spots 0.9 m nearer light 2 (x 15 -> 14.1), about 2.1 m from its mouth -
            // a few steps on, still over the check's RespawnKeep (2 m).
            Cover(b.Checkpoint(5, V(14.1f, SawY, 63f), 270f, 5f), Plate2.x + PlateR + .5f, HallX1, T.CartZ[2] + 2f, SawZ1); // the cutting wing
            Cover(b.Checkpoint(6, V(RowX, GrindY, 76.6f), 0f, 6f), StripX0, HallX1, GrindZ0, Row1Z0);              // the grinding apron
            // R1123 (12-25): the corner between the rows - trough 2 takes one now, and its row starts here. Half a metre past
            // trough 1's wall and its last step.
            Cover(b.Checkpoint(7, V(RowX, GrindY, 99.2f), 270f, 3f), StripX0, HallX1, Row1Z1 + .5f, GrindZ1);        // the grinding corner
            // R1123 (the user, 12-21: "빛 3 구간에서 망치로 떨어지고 리스폰 되면 리스폰 구역 때문에 바로 빛을 타고 가"): its spots stood
            // 1.3 m beside light 3's mouth, facing it - a fall off light 3 came back straight into the light. Now down the wing's
            // west end (z 97.1 - 100.6, 0.7 m apart), over 2.1 m from the mouth (the check's RespawnKeep 2 m), facing east to the plate.
            Cover(b.Checkpoint(8, V(GrindWingX0 + .8f, GrindY, 98.85f), 90f, 4.5f), GrindWingX0, Row2X0, GrindWingZ0, GrindZ1); // past the stones
            Cover(b.Checkpoint(9, V(RowX, PolishY, 108.5f), 0f, 6f), StripX0, HallX1, PolishZ0, Rings1Z - 1.2f);  // the polishing strip, facing prism 1
            Cover(b.Checkpoint(10, V(27f, ShelfY, 129f), 270f, 6f), Rings2X + 2f, HallX1, ShelfZ0 + CatchKeep, HallZ1);  // the north shelf, facing prism 2 (CatchKeep off prism 1's frames)
            Cover(b.Checkpoint(11, V(3f, StandY, 132f), 270f, 4f), StandX0, StandX1 - CatchKeep, StandZ0, HallZ1);  // the crown stand (CatchKeep off prism 2's frames)
        }

        // R1123 (the user, 12-21: "아직 5번 구역 빛 3에서 다시 태어나면 바로 빛이 타져"): CourseBuilder.CoverFloor grows the
        // checkpoint's own box over the floor, and the offline respawn (Checkpoint.RespawnPosition) is that box's floor centre -
        // the west end's fell on light 3's plate (moving its spots changed only online and bots), the wing's 9 m back from light 2.
        // Now the own box stays a 0.4 m marker at the checkpoint's point (the spots' middle, so offline and online respawn
        // alike) and a second trigger covers the floor (the vault's and the carriage yard's pattern): passing anywhere on it
        // still counts.
        static void Cover(CourseCheckpoint cp, float x0, float x1, float z0, float z1)
        {
            var own = cp.GetComponent<BoxCollider>();
            Also(cp, x0, x1, z0, z1);
            own.center = Vector3.zero;
            own.size = new Vector3(.4f, own.size.y, .4f);
        }

        // One more piece of floor that counts as that checkpoint.
        static void Also(CourseCheckpoint cp, float x0, float x1, float z0, float z1)
        {
            var t = cp.transform;
            float high = cp.GetComponent<BoxCollider>().size.y;
            var back = Quaternion.Inverse(t.localRotation);
            Vector3 a = back * (new Vector3(x0, t.localPosition.y, z0) - t.localPosition);
            Vector3 c = back * (new Vector3(x1, t.localPosition.y, z1) - t.localPosition);
            Vector3 min = Vector3.Min(a, c), max = Vector3.Max(a, c);
            var cover = cp.gameObject.AddComponent<BoxCollider>();
            cover.isTrigger = true;
            cover.center = new Vector3((min.x + max.x) * .5f, 0f, (min.z + max.z) * .5f);
            cover.size = new Vector3(max.x - min.x, high, max.z - min.z);
        }

        // ------------------------------------------------------------------ the progress path

        // One route (jewel_workshop_layout.py WAY; the west row since the 12-20 run): west over the sieve line, north along the
        // claws' causeway, east along the north way to the first jewel, its light to the cutting loft, north past the carts,
        // west to the second jewel, its light to
        // the grinding loft, over the grindstones (north, then west), the third jewel's light to the polishing loft, north round
        // prism 1 to its middle ring, its branch to the shelf, west round prism 2 to its middle ring, its branch to the crown
        // stand, out.
        static void ProgressRoute(CourseBuilder b)
        {
            var route = new List<Vector3>();
            var legs = new List<string>();
            void P(string beat, float x, float y, float z)
            {
                route.Add(V(x, y, z));
                legs.Add(beat);
            }
            Vector2 a = T.LineStart[0];
            P(BeatSieves, 0f, YardY, 0f);
            P(BeatSieves, 0f, YardY, 3f);
            P(BeatSieves, a.x, YardY, a.y);
            P(BeatSieves, a.x - T.LineLength(0), YardY, a.y);
            P(BeatSieves, a.x - T.LineLength(0) - 1f, YardY, a.y);
            P(BeatSieves, a.x - T.LineLength(0) - 1f, YardY, Pits[0].w + .8f);
            P(BeatClaws, T.ClawX, YardY, Pits[1].z - .5f);
            P(BeatClaws, T.ClawX, YardY, Pits[1].w);
            P(BeatPedestal, T.ClawX + 1.5f, YardY, 32f);
            P(BeatPedestal, 3f, YardY, 32f);
            P(BeatPedestal, Plate1.x - .5f, YardY, Plate1.z);
            P(BeatCarts, Land1.x, SawY, Land1.z);
            P(BeatCarts, RowX, SawY, Plate2.z);
            P(BeatMirror, StripX0 - 1f, SawY, Plate2.z);
            P(BeatMirror, Plate2.x + .5f, SawY, Plate2.z);
            P(BeatStones, Land2.x, GrindY, Land2.z);
            P(BeatStones, RowX, GrindY, Row1Z0);
            P(BeatStones, RowX, GrindY, Row1Z1);
            P(BeatStones, RowX, GrindY, Row2Z);
            P(BeatStones, Row2X1, GrindY, Row2Z);
            P(BeatStones, Row2X0, GrindY, Row2Z);
            P(BeatLoop, Plate3.x + .5f, GrindY, Plate3.z);
            P(BeatPrism1, Land3.x, PolishY, Land3.z);
            P(BeatPrism1, RowX + 2f, PolishY, Prism1.z - 1f);
            P(BeatPrism1, ShelfFrameX[1], PolishY, Rings1Z);
            P(BeatPrism2, ShelfFrameX[1], ShelfY, ShelfZ0 + CatchLand);
            P(BeatPrism2, Prism2.x - 1.5f, ShelfY, Prism2.z - 2f);
            P(BeatPrism2, Rings2X, ShelfY, StandFrameZ[1]);
            P(BeatCrown, StandX1 - CatchLand, StandY, StandFrameZ[1]);
            P(BeatCrown, ExitX, StandY, HallZ1);

            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            var points = route.ToArray();
            go.AddComponent<ProgressPath>().Configure(points, (Vector3[])points.Clone(), legs.ToArray());
        }

        // ------------------------------------------------------------------ beats

        public const string BeatSieves = "1 흔들 체", BeatClaws = "1 뽑기 집게", BeatPedestal = "2 빛 1", BeatCarts = "3 원석 톱 수레", BeatMirror = "4 빛 2",
                            BeatStones = "5 숫돌 줄", BeatLoop = "5 빛 3", BeatPrism1 = "6 프리즘 1", BeatPrism2 = "7 프리즘 2",
                            BeatCrown = "7 왕관 진열대";

        // Areas for the HUD, the CSV and the loading camera, in the section's frame; the first that holds a pawn wins.
        public static SectionBeat[] Beats()
        {
            SectionBeat Beat(string name, float x0, float y0, float z0, float x1, float y1, float z1) => new SectionBeat(name, V(x0, y0, z0), V(x1, y1, z1));
            return new[]
            {
                Beat(BeatCrown, StandX0 - 2.5f, StandY - .5f, StandZ0 - .5f, StandX1 + CatchOut + .5f, StandY + 6f, HallZ1 + .5f),
                Beat(BeatPrism2, ShelfX0, ShelfY - 2f, ShelfZ0 - CatchOut - .5f, HallX1, ShelfY + 5f, HallZ1),
                Beat(BeatPrism1, PolishWingX0, PolishY - .5f, PolishZ0, HallX1, PolishY + 4f, PolishZ1 + .5f),
                Beat(BeatLoop, GrindWingX0, GrindY - .5f, GrindWingZ0, Row2X0, GrindY + 4f, GrindZ1),
                Beat(BeatStones, Row2X0, GrindY - 2.5f, GrindZ0, HallX1, GrindY + 4f, GrindZ1),
                Beat(BeatMirror, SawWingX0, SawY - .5f, SawWingZ0, StripX0, SawY + 4f, SawZ1),
                Beat(BeatCarts, StripX0, SawY - .5f, SawZ0, HallX1, SawY + 4f, SawZ1),
                Beat(BeatPedestal, HallX0, -.5f, Pits[1].w, Heaps[2].x, 4f, YardZ1 + .5f),
                Beat(BeatClaws, HallX0, -2.5f, Pits[1].z, T.CauseX1, 6f, Pits[1].w),
                Beat(BeatSieves, HallX0, -2.5f, -1f, HallX1, 6f, YardZ1),
            };
        }

        // ------------------------------------------------------------------ signs and arrows

        // "N. 장소: 할 일" signs over head height, no collider; each turned to whoever comes to it (yaw 0: read coming from
        // -z, 90: coming from -x, -90: coming from +x, 180: coming from +z).
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            Look.Sign(at, "왕실 세공실 · 새 왕관의 원석을 자르는 날", V(0f, EntryLid + 1.4f, .6f), 1.3f);
            Look.Sign(at, "1. 흔들 체: 이웃한 체는 서로 반대로 흔들린다 · 틈이 좁아질 때 건너뛸 것 · 떨어지면 줄 처음부터",
                      V(1.5f, 3.4f, Heaps[0].z - .2f), .75f);
            Look.Sign(at, "1. 뽑기 집게: 머리 위로 따라오다 멈춰서 떨어진다\n멈추면 그림자 밖으로 — 뽑히면 구덩이에 버려진다",
                      V(T.ClawX, 3.6f, Pits[1].z - .8f), .6f);
            Look.Sign(at, "2. 빛 타기: 보석 앞 금빛 고리에 들어서면 빛을 타고 날아간다 · 탄 채로 A · D 옆으로 · Shift 질주 · 클릭 밀치기 · 빛 밖으로 밀리면 떨어진다",
                      V(Plate1.x - 4f, 3.6f, YardZ1 - .4f), .75f, 90f);
            Look.Sign(at, "3. 원석 톱 수레: 돌아오는 수레 앞에 서 있으면 난간 밖으로 밀린다 · 수레 뒤를 따라 건널 것",
                      V(RowX, SawY + 4f, Land1.z + 1.5f), .75f);
            Look.Sign(at, "4. 빛 2: 거울에서 꺾여 숫돌 다락으로 · 같은 빛을 탄 상대를 밀어낼 수 있다",
                      V(Plate2.x + 4.5f, SawY + 3.6f, Plate2.z), .75f, -90f);
            Look.Sign(at, "5. 숫돌 줄: 숫돌 윗면은 거꾸로 돈다 · 초록 띠 숫돌만 앞으로 · 물에 빠지면 그 줄 처음부터",
                      V(RowX, GrindY + 4.5f, Row1Z0 - .5f), .75f);
            Look.Sign(at, "5. 빛 3: 가장 긴 빛 — 광내기 다락으로",
                      V(Plate3.x + 2f, GrindY + 3.8f, GrindZ1 - .3f), .7f, -90f);
            // The prisms' signs: two short lines just over head height in front of the crystal, under the frames they lead
            // to as the game camera sees them (one long line higher up ran across the frames, R1123 12-20 shots).
            Look.Sign(at, "6. 프리즘: 금빛 고리 셋 중 하나에 서면 그 빛을 타고 선반의 틀로\n한 틀만 버틴다 — 틀리면 기울어 떨어진다 · 불 켜진 틀을 따를 것",
                      V(Prism1.x, PolishY + 2.2f, Prism1.z - 2.4f), .5f);
            Look.Sign(at, "7. 프리즘 2: 같은 규칙 — 고리에서 왕관 진열대로\n기울어 꺼진 틀은 피할 것",
                      V(Prism2.x + 2.4f, ShelfY + 2.2f, Prism2.z), .5f, -90f);
        }

        // Gold chevrons on the floor along the way (pictures), pointing on.
        static void TheWay(CourseBuilder b)
        {
            var at = b.Group("JW the way (pictures)");
            void Chevron(float x, float y, float z, float yaw)
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                foreach (float s in new[] { -1f, 1f })
                {
                    var arm = turn * Quaternion.Euler(0f, -s * 40f, 0f);
                    Picture(at, "JW chevron", V(x, y + .02f, z) + turn * V(s * .29f, 0f, 0f), V(.18f, .03f, .9f), Arrow, arm);
                }
            }
            Chevron(0f, YardY, 4f, -60f);
            Chevron(T.ClawX, YardY, Pits[1].z - 1f, 0f);
            Chevron(-20f, YardY, 32f, 90f);
            Chevron(0f, YardY, 32f, 90f);
            Chevron(RowX, SawY, 47.2f, 0f);
            Chevron(RowX + 2f, SawY, 63f, -90f);
            Chevron(RowX, GrindY, 77.4f, 0f);
            Chevron(RowX + 2f, GrindY, 99f, -90f);
            Chevron(RowX + 1f, PolishY, 109.5f, 0f);
            Chevron(24.5f, ShelfY, 127.8f, -90f);
            Chevron(4f, StandY, 132f, -50f);
        }
    }
}
