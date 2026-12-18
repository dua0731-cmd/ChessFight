using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.FlagDrillYardTimes;

namespace ChessFight.PawnRush
{
    // What makes the drill yard a section of the round: six checkpoints (the design's), the floor that ends a run (deep
    // under the yard), the progress path, the beats, the signs and the arrows. A fall off a canting crossbar lands on the
    // safety net 3.5 m down and is climbed back by its ladder (the design's way back); a fall of more than 8 m is the
    // character's own FallDistanceRespawn.
    public static partial class FlagDrillYardBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            b.Trigger<KillVolume>("FDY kill volume (deep)", V(-70f, -14f, -30f), V(70f, -12f, 150f));
            ProgressRoute(b);
            Signs(b);
        }

        // ------------------------------------------------------------------ checkpoints

        // flag_drill_yard_layout.py CHECKPOINTS; each trigger a box over the floor round its respawn spots. The round makes
        // them 0 .. 5 (slot 1's). R1070: CP2 sits at z 98 (the design's z 100 is the colour room's door), CP3 in the walk's
        // middle (x -22) facing south, CP4 at z 97 short of the stand ramp.
        static void Checkpoints(CourseBuilder b)
        {
            void Cp(int n, Vector3 at, float yaw, float width, Vector3 centre, Vector3 size) =>
                CourseBuilder.CheckpointBox(b.Checkpoint(n, at, yaw, width), centre, size);
            Cp(0, V(0f, 0f, 1.5f), 0f, 6f, Vector3.zero, V(11f, 3f, 5f));                    // the gate passage, in from the entry
            Cp(1, V(-10f, 0f, 98f), 270f, 6f, Vector3.zero, V(10f, 3f, 4f));                // the tower yard, facing the net tower
            Cp(2, V(-23f, NetY2, 98f), 180f, 4f, Vector3.zero, V(6f, 3f, 2.5f));            // the upper landing, before the ramp
            Cp(3, V(-22f, GalY(53.5f), 53.5f), 180f, 6f, Vector3.zero, V(7.4f, 3f, 3f));   // the gallery's south end, past the guards
            Cp(4, V(22f, EastY, 97f), 0f, 5f, Vector3.zero, V(7.4f, 3f, 3f));              // the band's gallery, short of the stand
            Cp(5, V(0f, StandY, 127f), 0f, 6f, Vector3.zero, V(2f * AisleX - .4f, 3f, 2f));             // behind the last arch row
        }

        // ------------------------------------------------------------------ the progress path

        // One route (flag_drill_yard_layout.py WAY): the gate, north across the parade, the forest's middle aisle, the tower
        // yard, up the two nets, the ramp, south down the gallery, east over the bridge, north up the band's gallery, onto
        // the stand, north through the west arches (the route has to take one of a row's two), the terrace to the exit.
        static void ProgressRoute(CourseBuilder b)
        {
            var route = new List<Vector3>();
            var legs = new List<string>();
            void P(string beat, float x, float y, float z)
            {
                route.Add(V(x, y, z));
                legs.Add(beat);
            }
            P(BeatGate, 0f, 0f, 0f);
            P(BeatDrill, 0f, 0f, 7f);
            P(BeatDrill, -3f, 0f, 29f);
            P(BeatHalyard, -3f, 0f, ForestZ0);
            P(BeatHalyard, -3f, 0f, 92f);
            P(BeatYard, -10f, 0f, 97f);
            P(BeatNets, TowerX1 + .4f, 0f, 99f);
            P(BeatNets, TowerX1, NetY1, 99f);
            P(BeatNets, TowerX1 - .6f, NetY1, 99f);
            P(BeatNets, TowerMidX + .4f, NetY1, 99f);
            P(BeatNets, TowerMidX, NetY2, 99f);
            P(BeatNets, TowerMidX - .6f, NetY2, 99f);
            P(BeatNets, -22f, NetY2, TowerRampZ);
            P(BeatColours, -22f, GalNY, T.GalleryIn);
            P(BeatColours, -22f, GalY(52f), 52f);
            P(BeatColours, GalRampX, GalSY, 49f);
            P(BeatBars, -BridgeX, BridgeY, 49f);
            P(BeatBars, BridgeX, BridgeY, 49f);
            P(BeatBand, EastRampX, EastY, 51f);
            P(BeatBand, EastRampX, EastY, EastRampZ0);
            P(BeatBand, EastRampX, StandY, EastRampZ1);
            P(BeatArches, 20f, StandY, 107.6f);
            P(BeatArches, -2f, StandY, 107.6f);
            P(BeatArches, -2f, StandY, 126.5f);
            P(BeatExit, 0f, StandY, 127.5f);
            P(BeatExit, 0f, StandY, ExitZ);

            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            var points = route.ToArray();
            go.AddComponent<ProgressPath>().Configure(points, (Vector3[])points.Clone(), legs.ToArray());
        }

        // ------------------------------------------------------------------ beats

        const string BeatGate = "0 병영 문", BeatDrill = "1 행진하는 대열", BeatHalyard = "2 게양 줄", BeatYard = "2→3 그물탑 마당",
                     BeatNets = "3 훈련병 그물", BeatColours = "4 군기 행진", BeatBars = "5 기우는 가로대", BeatBand = "5→6 동쪽 회랑",
                     BeatArches = "6 칼 아치", BeatExit = "7 사열대 뒤";

        // Areas for the HUD, the CSV and the loading camera, in the section frame; the first that holds a pawn wins.
        public static SectionBeat[] Beats() => new[]
        {
            new SectionBeat(BeatExit, V(-TerraceX - .5f, StandY - .5f, 125.6f), V(TerraceX + .5f, StandY + 6f, ExitZ + .5f)),
            new SectionBeat(BeatArches, V(-StandX - .5f, StandY - .5f, StandZ0 - .5f), V(EastX1 + .5f, StandY + 6f, 125.6f)),
            new SectionBeat(BeatBand, V(EastX0 - .1f, BridgeY - .5f, EastZ0), V(EastX1 + .5f, StandY + 3f, StandZ0)),
            new SectionBeat(BeatBars, V(-BridgeX - .5f, SafetyY - .5f, BridgeZ0 - NetOut - .5f), V(BridgeX, BridgeY + 3.5f, BridgeZ1 + NetOut + .5f)),
            new SectionBeat(BeatColours, V(WestX0 - .5f, GalNY - 1f, WestZ0), V(WestX1 + .5f, GalSY + 4f, TowerRampZ)),
            new SectionBeat(BeatNets, V(TowerX0 - .5f, -.5f, TowerZ0), V(TowerX1 + 1.5f, NetY2 + 5f, TowerZ1 + .5f)),
            new SectionBeat(BeatYard, V(YardX0 - .5f, -.5f, ForestZ1 - .5f), V(YardX1 + .5f, NetY2, YardZ1 + .5f)),
            new SectionBeat(BeatHalyard, V(-ForestX - .5f, -.5f, ForestZ0 - .5f), V(ForestX + .5f, SafetyY - .5f, ForestZ1)),
            new SectionBeat(BeatDrill, V(-RoomX - .5f, -.5f, GateZ1), V(RoomX + .5f, 6f, ForestZ0 - .5f)),
            new SectionBeat(BeatGate, V(-GateHalf - .5f, -1f, -2.5f), V(GateHalf + .5f, BarracksH, GateZ1)),
        };

        // ------------------------------------------------------------------ signs and arrows

        // "N. 장소: 할 일" signs over head height, no collider; each turned to whoever comes to it (yaw 0: read coming from
        // -z, 90: coming from -x, -90: coming from +x, 180: coming from +z).
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            // R1080 12-13: 0.3 m south of the arch's face (was GateZ1 - 1.3): the barracks gate's model (Z1_A01, face at
            // z 4.78) has a moulding along the lintel's top, and words that now hide behind stone (FlagDrillYardText) lost
            // their lower half behind it.
            Look.Sign(at, "깃발 연무뜰", V(0f, 7.8f, GateZ1 - 1.6f), 2.6f);
            Look.Sign(at, "1. 행진하는 대열: 붉은 깃발이 오르면 대열이 뒤로 돈다 · 띠를 따라 틈 쪽으로 비켜 건널 것",
                      V(0f, 4.6f, GateZ1 + 1f), .9f);
            Look.Sign(at, "2. 게양 줄: '영차!'에 줄이 팽팽해진다 · 도르래 쪽 낮은 3분의 1에서 뛰어넘을 것",
                      V(0f, 4.2f, ForestZ0 + 1f), .9f);
            Look.Sign(at, "3. 훈련병 그물: 그물을 타고 아래 착지대로, 다시 위 착지대로 오른다",
                      V(TowerX1 + .8f, 6.6f, 99f), .9f, -90f);
            Look.Sign(at, "4. 군기 행진: 근위병은 군기에만 비켜 선다 · 군기 바로 뒤에 붙어 지날 것",
                      V(T.ColourX, GalNY + 4.3f, 92f), .9f, 180f);
            Look.Sign(at, "5. 기우는 가로대: 외침이 들리면 그쪽이 낮아진다 · 높은 쪽에서 멈춰 버틸 것 · 떨어지면 안전 그물의 사다리로",
                      V(-BridgeX + 1f, BridgeY + 2.8f, BridgeMastZ), .9f, 90f);
            Look.Sign(at, "6. 칼 아치: 줄마다 하나는 받들어 칼, 하나는 검문 · 앞사람이 지난 아치를 볼 것",
                      V(0f, StandY + 3.4f, ForeZ1 + .2f), .9f);
            Look.Sign(at, "사열대 뒤 → 출구", V(0f, StandY + 3f, StandZ1 + .6f), 1.3f);
        }

        // Gold arrows along the way where it is fixed (not on the drill blocks' sand, the crossbars or the arch rows: those
        // are the beats' own choices), each point with its own height.
        static void TheWay(CourseBuilder b)
        {
            var at = b.Group("FDY the way");
            foreach (var points in WayLines())
                for (int i = 1; i < points.Length; i++)
                {
                    Vector3 from = points[i - 1], to = points[i], d = to - from;
                    float length = d.magnitude;
                    if (length < .05f) continue;
                    var turn = Quaternion.LookRotation(d / length, Vector3.up);
                    for (float s = 1.5f; s < length - .5f; s += 4f)
                        Chevron(at, from + d / length * s + turn * V(0f, .03f, 0f), turn);
                }
        }

        // The way's lines (section frame, on the floor one walks): the grey box's arrows above and the dressing's gold decal
        // chevrons (FlagDrillYardWayDecals, R1080 12-18) both follow these.
        public static Vector3[][] WayLines() => new[]
        {
            new[] { V(0f, 0f, 0f), V(0f, 0f, GateZ1) },
            new[] { V(-3f, 0f, ForestZ0 + 1f), V(-3f, 0f, 92f), V(-10f, 0f, 97f), V(TowerX1 + 1.2f, 0f, 99f) },
            new[] { V(TowerX1 - .4f, NetY1, 99f), V(TowerMidX + .6f, NetY1, 99f) },
            new[] { V(TowerMidX - .4f, NetY2, 99f), V(-22f, NetY2, TowerRampZ), V(-22f, GalNY, T.GalleryIn), V(-22f, GalY(90.5f), 90.5f) },
            new[] { V(-22f, GalY(57.5f), 57.5f), V(-22f, GalY(51f), 51f), V(GalRampX, GalSY, 49f), V(-BridgeX, BridgeY, 49f), V(T.BarX0[0] - .2f, BridgeY, 49f) },
            new[] { V(BridgeX - 3.8f, BridgeY, 49f), V(BridgeX, BridgeY, 49f), V(EastRampX, EastY, 51f), V(EastRampX, EastY, EastRampZ0),
                    V(EastRampX, StandY, EastRampZ1), V(20f, StandY, 107.6f), V(AisleX + .5f, StandY, 107.6f) },
            new[] { V(0f, StandY, 126.5f), V(0f, StandY, ExitZ - .5f) },
        };

        // An arrow ">" pointing along `turn`: two gold bars.
        static void Chevron(Transform parent, Vector3 at, Quaternion turn)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var arm = turn * Quaternion.Euler(0f, s * 40f, 0f);
                YardKit.Box(parent, "FDY arrow", at - arm * V(0f, 0f, .45f), V(.2f, .02f, 1f), Arrow, YardKit.Solid.None, arm);
            }
        }
    }
}
