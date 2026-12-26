using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // The menagerie's course (왕실 동물원, R1121, grey box): checkpoints, what ends a run, water, the gaps crossed in the
    // air, the progress path, the beats and the way's signs, carpets and arrows.
    public static partial class RoyalMenagerieBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            b.Trigger<KillVolume>("RM kill volume (deep)", V(-70f, -14f, -30f), V(70f, -12f, 140f));
            // The dry ditch's floor and the giraffes' pen floor (3.2 up) end a run (1.5 s): back to the last checkpoint. The
            // ditch's starts 0.3 m in from the tier's edge, clear of the waterfall pool's water by its mouth.
            SectorTrigger<KillVolume>(b, "RM ha-ha floor (1.5 s)", T.HahaB0, T.HahaB1, T.TierR0 + .3f, T.TierR1 + .1f, -.2f, 1.5f, k => k.SetRespawnDelay(1.5f));
            SectorTrigger<KillVolume>(b, "RM giraffe pen floor (1.5 s)", T.PenB0, T.PenB1, T.TierR0 - .1f, T.TierR1 + .1f, T.PenFloor - .2f, T.PenFloor + 1.5f, k => k.SetRespawnDelay(1.5f));
            // The crocodiles' pond and the waterfall pool north of the paddock: the royal water garden's way (a kill volume
            // 0.1 m under the surface, a WaterZone that floats the piece, a splash slab); 5 s in the water.
            Water(b, "RM pond", T.PoolB0, T.PoolB1, T.TierR0, T.TierR1, T.PoolFloor, T.PoolWater);
            WaterBox(b, "RM waterfall pool", NorthPoolX0, NorthPoolX1, NorthPoolZ0, NorthPoolZ1, NorthPoolFloor, WaterfallY);   // 12-21: sunk a step
            // Crossed in the air, not on a floor (IntendedGap: the validator's 1.5 m rule does not apply).
            Gap(b, "RM the kangaroos' hop over the ha-ha", V(26f, 3f, 68f), V(50f, 13f, 90f), "캥거루 주머니에 실려 하하를 넘음 (동쪽 단 → 북동 단)");
            Gap(b, "RM the giraffes' necks over the pen", V(16f, 7f, 80f), V(36f, 11.5f, 100f), "기린 등을 지나 숙인 목을 건넘 (두 기린 사이는 비어 있음)");
            ProgressRoute(b);
        }

        static void Gap(CourseBuilder b, string name, Vector3 min, Vector3 max, string why)
        {
            var go = new GameObject(name);
            go.transform.SetParent(b.parent, false);
            go.transform.localPosition = (min + max) * .5f;
            go.AddComponent<IntendedGap>().Configure(max - min, why);
        }

        // A trigger over an annular sector, in turned slices of at most 4 degrees.
        static void SectorTrigger<TC>(CourseBuilder b, string name, float b0, float b1, float r0, float r1, float y0, float y1, Action<TC> setup = null) where TC : Component
        {
            Slices(b0, b1, r0, r1, 4f, (c, along, across, turn, bm) =>
            {
                var part = b.Trigger<TC>(name, V(-along * .5f, y0, -across * .5f), V(along * .5f, y1, across * .5f));
                part.transform.localPosition = c + Vector3.up * ((y0 + y1) * .5f);
                part.transform.localRotation = turn;
                setup?.Invoke(part);
            });
        }

        static void Water(CourseBuilder b, string name, float b0, float b1, float r0, float r1, float bed, float surface)
        {
            const float under = .6f, over = .05f;
            SectorTrigger<KillVolume>(b, name + " kill volume (5 s)", b0, b1, r0, r1, bed - .5f, surface - .1f, k => k.SetRespawnDelay(5f));
            SectorTrigger<WaterZone>(b, name + " water", b0, b1, r0, r1, bed, surface, w => w.Report = false);
            SectorTrigger<GardenSplashPool>(b, name + " splash", b0, b1, r0, r1, surface - under, surface + over, s => { s.Configure((under - over) * .5f); s.gameObject.AddComponent<IcePondSpeeds>(); });
        }

        // The same over a box x0..x1, z0..z1.
        static void WaterBox(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float bed, float surface)
        {
            const float under = .6f, over = .05f;
            b.Trigger<KillVolume>(name + " kill volume (5 s)", V(x0, bed - .5f, z0), V(x1, surface - .1f, z1)).SetRespawnDelay(5f);
            b.Trigger<WaterZone>(name + " water", V(x0, bed, z0), V(x1, surface, z1)).Report = false;
            var splash = b.Trigger<GardenSplashPool>(name + " splash", V(x0, surface - under, z0), V(x1, surface + over, z1));
            splash.Configure((under - over) * .5f);
            splash.gameObject.AddComponent<IcePondSpeeds>();      // (on a client: how fast a remote pawn falls in)
        }

        // ------------------------------------------------------------------ checkpoints

        // menagerie_layout.py CHECKPOINTS (2, 4 and 5 moved: grey box); each trigger a box in its own frame (x across the way,
        // z along it). The round makes them 0 .. 6 (slot 1's).
        static void Checkpoints(CourseBuilder b)
        {
            void Cp(int n, Vector3 at, float yaw, float width, Vector3 size) =>
                CourseBuilder.CheckpointBox(b.Checkpoint(n, at, yaw, width), Vector3.zero, size);
            Cp(0, V(0f, 0f, 1f), 0f, 10f, V(12f, 3f, 2f));                                    // in through the cage's gate
            Cp(1, V(-21f, 0f, 54f), 90f, 6f, V(8f, 3f, 5f));                                  // the west yard, before the paddock's gate
            Cp(2, T.P(83f, 39.5f, T.L1), T.YawDown(83f), 4f, V(12f, 3f, 6f));                 // the east tier, over the net
            Cp(3, V(32.64f, T.L2, 80.43f), T.YawDown(51f), 10f, V(16f, 3f, 4f));             // the north-east tier, where the kangaroos land
            Cp(4, T.P(26.6f, 42f, T.L2), T.YawDown(26.6f), 10f, V(17f, 3f, 2f));             // the beach, past the giraffes
            Cp(5, T.P(-6f, 42f, T.L2), T.YawDown(-6f), 10f, V(17f, 3f, 3f));                 // the orangutans' plate, at the bridge's end
            Cp(6, V(-24.6f, T.L3, 92.48f), 0f, 6f, V(9f, 3f, 6f));                            // the observatory
        }

        // ------------------------------------------------------------------ the progress path

        public const string BeatTigers = "1 호랑이 길", BeatBoard = "2 체스판 코끼리 · 그물", BeatRoos = "3 캥거루 주머니",
                            BeatNecks = "4 기린", BeatPool = "5 게 · 악어 다리", BeatHands = "6 어느 손?", BeatObservatory = "7 전망대";

        // The way, as one list of points, each with the beat of the leg that starts at it (menagerie_layout.py WAY until the
        // user's first look, 12-20: the lane, the paddock, the giraffes' backs and the C bridge since then from the clock's
        // numbers).
        public static List<(string beat, Vector3 at)> Way()
        {
            var w = new List<(string, Vector3)>();
            void P(string beat, float x, float y, float z) => w.Add((beat, V(x, y, z)));
            void At(string beat, Vector3 p) => w.Add((beat, p));
            P(BeatTigers, 0f, 0f, 0f);
            P(BeatTigers, 0f, 0f, 9f);
            At(BeatTigers, T.P(200f, T.LaneR));
            for (float lb = T.LaneB0; lb <= T.LaneB1 + .01f; lb += 8f)
                At(BeatTigers, T.P(lb, T.LaneR));
            At(BeatTigers, T.P(T.GateB, T.RailR));
            P(BeatBoard, -20.5f, 0f, T.CZ);
            P(BeatBoard, T.BoardX0, 0f, T.CZ);
            // R1121 12-22: the four elephants' slalom (RoyalMenagerieTimes ②) - between their homes, north and south by turns
            P(BeatBoard, -8.4f, 0f, T.CZ - .8f);
            P(BeatBoard, 0f, 0f, T.CZ + .8f);
            P(BeatBoard, 8.4f, 0f, T.CZ + .4f);
            P(BeatBoard, T.BoardX1 + .7f, 0f, T.CZ);
            P(BeatBoard, 28f, 0f, 58.6f);
            P(BeatBoard, 31.2f, 0f, 58.62f);
            P(BeatBoard, 31.2f, T.L1, 58.62f);
            P(BeatBoard, 33.7f, T.L1, 58.62f);
            P(BeatRoos, 38.13f, T.L1, 59.36f);
            P(BeatRoos, 41.36f, T.L1, 61.29f);
            P(BeatRoos, 39.94f, T.L1, 66.98f);
            P(BeatRoos, 37.75f, T.L1, 72.41f);
            At(BeatNecks, T.P(51f, 42f, T.L2));
            At(BeatNecks, T.P(41.6f, 42f, T.L2));
            At(BeatPool, T.P(27.4f, 42f, T.L2));
            At(BeatPool, T.P(22.4f, 45f, T.L2));
            for (int k = 0; k <= 8; k++)
                At(BeatPool, T.BridgeAt(.3f + k * (T.BridgeLen - .6f) / 8f));
            At(BeatHands, T.P(-8f, 42f, T.L2));
            P(BeatHands, -10.34f, T.StepY[1], 94.71f);
            P(BeatHands, -13.5f, T.StepY[2], 93.77f);
            P(BeatHands, -16.58f, T.StepY[3], 92.59f);
            P(BeatObservatory, -19.07f, T.L3, 91.42f);
            P(BeatObservatory, -24.6f, T.L3, 94.98f);
            P(BeatObservatory, T.Exit.x, T.Exit.y, T.Exit.z);
            return w;
        }

        static void ProgressRoute(CourseBuilder b)
        {
            var way = Way();
            var points = new Vector3[way.Count];
            var legs = new string[way.Count];
            for (int i = 0; i < way.Count; i++)
            {
                points[i] = way[i].at;
                legs[i] = way[i].beat;
            }
            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            go.AddComponent<ProgressPath>().Configure(points, (Vector3[])points.Clone(), legs);
        }

        // Areas for the HUD, the CSV and the loading camera, in the section's frame; the first that holds a pawn wins (the
        // place is round, the boxes are not: their edges are rough).
        public static SectionBeat[] Beats()
        {
            SectionBeat Beat(string name, float x0, float y0, float z0, float x1, float y1, float z1) => new SectionBeat(name, V(x0, y0, z0), V(x1, y1, z1));
            return new[]
            {
                Beat(BeatObservatory, -31.2f, T.L3 - .5f, 83.9f, -18f, T.ObsTop + 3f, 103f),
                Beat(BeatHands, -23.3f, T.L2 - .5f, 86.4f, -2.4f, T.L3 + 4f, 108.2f),
                Beat(BeatNecks, 19f, 0f, 78f, 36f, T.L2 + 3.5f, 92.5f),
                Beat(BeatPool, -3.8f, 5f, 85f, 27.5f, T.L2 + 3.5f, 108.2f),
                Beat(BeatBoard, -24.5f, -.5f, 37f, 36f, T.L1 + 1.2f, 80f),
                Beat(BeatRoos, 28f, T.L1 - .5f, 45f, 54.5f, T.L2 + 3.5f, 88f),
                Beat(BeatTigers, -36f, -.5f, -1f, 30f, 8f, 56f),
            };
        }

        // ------------------------------------------------------------------ signs, arrows and carpets

        // "N. 장소: 할 일" signs over head height, no collider; each turned to whoever comes to it (its yaw is the way's
        // heading there). A red carpet on the floors the way walks, gold arrows where it turns.
        static void TheWay(CourseBuilder b)
        {
            var at = b.Group("RM the way (signs, carpets, arrows)");
            Look.Sign(at, "왕실 동물원 · 먹이 시간", V(0f, 7.4f, .4f), 1.4f);
            Look.Sign(at, "1. 호랑이 길: 호랑이가 엉덩이를 흔들면 고기를 쫓아 길을 가로질러 달려온다", V(-10f, 3f, 17f), .7f, -45f);
            Look.Sign(at, "2. 체스판: 코끼리가 코로 사냥한다 · 발밑 고리가 빨개지면 비켜라 · 잡히면 서쪽으로 던져진다", T.P(T.GateB, T.RailR - .3f, 3.6f), .7f, 90f);
            Look.Sign(at, "동쪽 코끼리의 안장 그물을 타고 동쪽 단으로", V(26f, 3.2f, 60f), .6f, 100f);
            Look.Sign(at, "3. 캥거루: 벌린 주머니에 다이빙 · 한 마리에 한 명 · 꼬리를 두 번 치면 뛴다", T.P(70f, 44f, T.L1 + 3.2f), .7f, T.YawDown(70f));
            Look.Sign(at, "4. 기린: 기린 등을 지나 숙인 목을 건넌다 · 귀를 털면 곧 든다", T.P(44.5f, 47f, T.L2 + 3f), .7f, T.YawDown(44.5f));
            Look.Sign(at, "5. 게 · 악어 다리: 게 줄의 틈으로 · 다리의 악어 앞 고리가 빨개지면 뛰어넘거나 비켜라", T.P(29f, 47.5f, T.L2 + 3f), .7f, T.YawDown(29f));
            Look.Sign(at, "6. 어느 손?: 네모에 서면 오랑우탄이 와서 떠 올린다 · 맞는 칸은 한 단 위로, 틀린 칸은 한 단 아래로 · 한 번 내려놓으면 맞는 칸만 남는다",
                      T.P(-3f, 46f, T.L2 + 3.4f), .65f, T.YawDown(-3f));   // over the bridge's end: orangutan 1 dances beyond it
            Look.Sign(at, "전망대 → 출구", V(T.Exit.x, T.L3 + 3.6f, 97f), .9f);

            // Carpets on the floors walked: the forecourt and the lane, the saddle and the east tier, the north-east tier, the
            // beach and the observatory (not on the board, over the pen, on the bridge or up the chess table's steps).
            var way = Way();
            for (int i = 0; i + 1 < way.Count; i++)
            {
                Vector3 a = way[i].at, c = way[i + 1].at;
                if (Mathf.Abs(a.y - c.y) > .01f) continue;
                string beat = way[i].beat;
                bool first = i == 0 || way[i - 1].beat != beat;
                bool walked = beat == BeatTigers || beat == BeatRoos || beat == BeatObservatory
                              || beat == BeatBoard && a.y > 1f || (beat == BeatNecks || beat == BeatPool) && first;
                if (walked) Strip(at, "RM carpet", a + Vector3.up * .015f, c + Vector3.up * .015f, 1.3f, Carpet);
            }
            // Arrows where the way turns: into the lane, at the pit gate, into the paddock, at the net, up to the kangaroos,
            // onto the giraffes, onto the bridge and along it, the plate.
            Chevron(at, V(-5f, 0f, 17.5f), -30.8f);
            Chevron(at, T.P(258f, T.LaneR), T.YawUp(258f));
            Chevron(at, V(-20.5f, 0f, T.CZ), 90f);
            Chevron(at, V(24f, 0f, 56.2f), 71f);
            Chevron(at, T.P(76f, 42f, T.L1), T.YawDown(76f));
            Chevron(at, T.P(45f, 42f, T.L2), T.YawDown(45f));
            Vector3 onto = T.P(22.4f, 45f, T.L2);
            Chevron(at, onto, T.YawOf(T.BridgeAt(.8f) - onto));
            Chevron(at, T.BridgeAt(T.BridgeLen * .5f), T.YawOf(T.BridgeHeading(T.BridgeLen * .5f)));
            Chevron(at, T.P(-8f, 42f, T.L2), T.YawDown(-8f));
        }

        // A gold chevron on the floor at `point` pointing along `yaw`.
        static void Chevron(Transform parent, Vector3 point, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 tip = point + turn * V(0f, .03f, .8f), tail = point + turn * V(side * .9f, .03f, -.4f);
                Strip(parent, "RM arrow", tail, tip, .32f, Arrow);
            }
        }
    }
}
