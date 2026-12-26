using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // What makes the royal ice pond a section of the round: nine checkpoints (the design's), the water that ends a run (the
    // moats, the lane and the saws' open strips: a kill volume 0.1 m under the surface, 1.5 s, with the gardens' pools - the
    // piece floats and splashes - as every water map has it; the design's 5 s was WaterZone's own delay, not used here) and a
    // deep one under it all, the ice's slip, the progress path, the beats, the signs and the arrows. A fall of more than 8 m
    // is the character's own FallDistanceRespawn as well. All in the pond's frame (the ice at 0).
    public static partial class RoyalIcePondBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            b.Trigger<KillVolume>("IP kill volume (deep)", V(-80f, -16f, -20f), V(80f, -14f, 150f));
            b.Trigger<KillVolume>("IP kill volume (the pond's water, 1.5 s)", V(-T.RBank, T.WaterY - 3f, T.C.y - T.RBank), V(T.RBank, T.WaterY - .1f, T.C.y + T.RBank))
                .SetRespawnDelay(1.5f);
            b.Trigger<WaterZone>("IP water (the pond)", V(-T.RBank, T.WaterY - 2.2f, T.C.y - T.RBank), V(T.RBank, T.WaterY, T.C.y + T.RBank)).Report = false;
            // The ice house's tank has none of its own any more (12-25): the roof is whole since the avalanche, nobody can fall in,
            // and its box - square round a curved vault - stood 2.9 m over the pond up to 8.6 m out from the bank: whoever the
            // avalanche threw off splashed in the air and then again in the pond.
            const float under = .6f, over = .05f;
            var splash = b.Trigger<GardenSplashPool>("IP splash (the pond)", V(-T.RBank, T.WaterY - under, T.C.y - T.RBank), V(T.RBank, T.WaterY + over, T.C.y + T.RBank));
            splash.Configure((under - over) * .5f);
            splash.gameObject.AddComponent<IcePondSpeeds>();
            if (IceSlips)
            {
                var ice = new GameObject("IP the ice slips (IceFloor)");
                ice.transform.SetParent(b.parent, false);
                ice.AddComponent<IceFloor>().Configure(V(-T.RIceOut - 1f, -1.5f, T.C.y - T.RIceOut - 1f), V(T.RMoat + 2f, 2f, T.C.y + T.RIceOut + 1f), .3f);
            }
            // Crossed in the air or on what moves, not on a floor (IntendedGap: the validator's 1.5 m rule does not apply).
            void Gap(string name, Vector3 min, Vector3 max, string why)
            {
                var go = new GameObject(name);
                go.transform.SetParent(b.parent, false);
                go.transform.localPosition = (min + max) * .5f;
                go.AddComponent<IntendedGap>().Configure(max - min, why);
            }
            Gap("IP the carousel's way over the lane", V(-T.RIceOut - 1f, -1f, T.LaneZ0 - 2f), V(-T.RIceIn + 1f, 3f, T.LaneZ1 + 2f), "회전 틀 손잡이에 매달려 물길을 건넘");
            Gap("IP the floes' way to the pavilion", V(-4f, -1f, T.C.y + T.RPav - .5f), V(3f, T.EaveY + 1f, T.C.y + T.RMoat + .5f), "얼음 조각을 갈아타고 정자 벽을 오름");
            ProgressRoute(b);
            Signs(b);
        }

        // ------------------------------------------------------------------ checkpoints

        // royal_ice_pond_layout.py CP (5 moved 1.5 m out onto the band: its spots stand on the ice). The round makes them 0 .. 8.
        // R1120 (the user, 12-25: "체크포인트가 좁게 있어서 체크포인트 구간으로 안가면 갱신이 안돼"): a strip 8 m wide and 2 m deep on
        // a band 15 m wide could be run round. Each now has a second trigger over the whole way it stands on (Cover); the
        // spots, the numbers and where a fall comes back to are as they were.
        static void Checkpoints(CourseBuilder b)
        {
            const float rIn = T.RIceIn, rOut = T.RIceOut;
            float Along(float a) => Yaw(Mathf.Sin(a * Mathf.Deg2Rad), -Mathf.Cos(a * Mathf.Deg2Rad));   // clockwise round the pond
            float Round(float a) => Yaw(-Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad));    // anticlockwise
            CourseBuilder.CheckpointBox(b.Checkpoint(0, V(0f, T.BankY, 1f), 0f, 10f), Vector3.zero, V(12f, 3f, 2f));      // the entry yard's gate
            // On the band x runs inward (x = the checkpoint's r - r) and z along the way.
            Cover(b.Checkpoint(1, T.Land, Along(258f), 8f), T.RRun - rOut, T.RRun - rIn + .6f, -6f, 3.4f);                  // the landing yard, from the chute's foot to before saw 1
            Cover(b.Checkpoint(2, T.P(T.RRun, 227f), Along(227f), 8f), T.RRun - rOut - .6f, T.RRun - rIn + .6f, -2.9f, 2.9f); // between the two saws' strips, a little past both edges
            Cover(b.Checkpoint(3, V(-26f, 0f, 56f), 0f, 8f), -9f, 8.4f, -2f, 2.2f);                                         // the lane's south edge, by the carousel's grab spot
            Cover(b.Checkpoint(4, T.P(26f, 160f), Along(160f), 8f), 26f - rOut, 26f - rIn + 1f, -.3f, 6f);                  // the skating yard, out of the handles' reach (holding on over the ice does not count)
            Cover(b.Checkpoint(5, T.P(rIn + 2f, T.JettyA + 5f), Yaw(-Mathf.Cos(T.JettyA * Mathf.Deg2Rad), -Mathf.Sin(T.JettyA * Mathf.Deg2Rad)), 6f), -5.5f, 4f, rIn - rOut + 1.8f, 2.5f); // round the jetty's root, on the band
            // The pavilion's roof (its middle is at (1.18, -1.62) here): three boxes for the round of it, inside the eave so that
            // hanging on the wall does not count yet, and one on over the bridge's foot.
            var roof = b.Checkpoint(6, T.P(2f, 50f, T.PavRoofY(2f) + .04f), Yaw(Mathf.Cos(T.BridgeA * Mathf.Deg2Rad), Mathf.Sin(T.BridgeA * Mathf.Deg2Rad)), 4f);
            float mx = 2f * Mathf.Sin((50f - T.BridgeA) * Mathf.Deg2Rad), mz = -2f * Mathf.Cos((50f - T.BridgeA) * Mathf.Deg2Rad);
            Cover(roof, mx - 4.4f, mx + 4.4f, mz - 2.4f, mz + 2.4f, -2.1f);
            Cover(roof, mx - 3.5f, mx + 3.5f, mz - 3.5f, mz + 3.5f, -2.1f);
            Cover(roof, mx - 2.4f, mx + 2.4f, mz - 4.4f, mz + 7.5f, -2.1f);
            Cover(b.Checkpoint(7, T.P(T.BankRun, T.VaultA0 - 6f, T.BankY), Round(T.VaultA0 - 6f), 6f), -4.3f, 5.4f, -7f, 1.2f); // the east bank, from the bridge's end to the ice house's stair (x outward)
            CourseBuilder.CoverFloor(b.Checkpoint(8, V(0f, T.DeckY, 116f), 0f, 8f), T.TowerX0, T.TowerX1, T.TowerZ0, T.TowerZ1); // the tower's deck
        }

        // A second trigger on a checkpoint, in its own frame (x across, z along the way, from `y0` 4.5 m up; -1.5 = its floor).
        // Its first box stays as it is: the offline respawn is that box's floor (Checkpoint.RespawnPosition).
        static void Cover(CourseCheckpoint cp, float x0, float x1, float z0, float z1, float y0 = -1.5f)
        {
            const float tall = 4.5f;
            var box = cp.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = V((x0 + x1) * .5f, y0 + tall * .5f, (z0 + z1) * .5f);
            box.size = V(x1 - x0, tall, z1 - z0);
        }

        // ------------------------------------------------------------------ the progress path

        // One route (royal_ice_pond_layout.py build_way): up the sled hill, down the chute to the landing yard, west along the
        // band over the saw rails, over the lane on a carousel handle, round the skating yard to the jetty, over the floes,
        // up the pavilion's wall, over its roof, up the bridge, along the east bank, over the ice house, to the tower's
        // lattice, up it and out over the walkway.
        public static List<Vector3> RouteFrame()
        {
            var route = new List<Vector3>();
            Route(route, null);
            return route;
        }

        // The way's points (the pond's frame) and the beat each point is in (null: the points only).
        public static void Route(List<Vector3> route, List<string> legs)
        {
            void Add(string beat, Vector3 p)
            {
                route.Add(p);
                legs?.Add(beat);
            }
            void Arc(string beat, float r, float a0, float a1, float y, float step = 5f)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(a1 - a0) / step));
                for (int i = 1; i <= n; i++) Add(beat, T.P(r, a0 + (a1 - a0) * i / n, y));
            }
            Add(Beat1, V(0f, T.BankY, 0f));
            Add(Beat1, V(0f, T.BankY, RampZ0));
            Add(Beat1, V(0f, T.HillY, HillZ0));
            Add(Beat1, T.Gate);
            Add(Beat1, T.ChuteFoot);
            Add(Beat1, T.Land);
            float sawEnd = 180f + Mathf.Asin((T.C.y - T.LaneZ0) / T.RRun) * Mathf.Rad2Deg;
            Arc(Beat2, T.RRun, 258f, sawEnd, 0f);
            Add(Beat3, T.Grab);
            for (float a = T.GrabAt - 15f; a > 110f + .01f; a -= 15f)
                Add(Beat3, V(T.K.x + T.RArm * Mathf.Cos(a * Mathf.Deg2Rad), T.HandleY, T.K.y + T.RArm * Mathf.Sin(a * Mathf.Deg2Rad)));
            const float letGo = 110f, slide = 2.4f;
            Vector3 release = V(T.K.x + T.RArm * Mathf.Cos(letGo * Mathf.Deg2Rad), T.HandleY, T.K.y + T.RArm * Mathf.Sin(letGo * Mathf.Deg2Rad));
            Add(Beat3, release);
            Add(Beat3, V(release.x + slide * Mathf.Sin(letGo * Mathf.Deg2Rad), 0f, release.z - slide * Mathf.Cos(letGo * Mathf.Deg2Rad)));
            Add(BeatRest, T.P(T.RRun, 150f));
            Arc(BeatRest, T.RRun, 150f, T.JettyA, 0f);
            Add(Beat4, T.P(T.RMoat, T.JettyA));
            Add(Beat4, T.P(T.RingR[0], T.JettyA));
            Add(Beat4, T.P(T.RingR[1], T.JettyA));
            Add(Beat4, T.P(T.RPav, T.JettyA));
            Add(Beat4, T.P(T.RPav, T.JettyA, T.EaveY));
            Add(Beat4, T.P(2.5f, 55f, T.PavRoofY(2.5f) + .05f));   // over the roof: the pavilion's (beat 5 starts at the bridge's foot)
            foreach (var p in T.Bridge) Add(Beat5, T.P(p.x, T.BridgeA, p.y));
            Add(Beat5, T.P(T.BankRun, T.BridgeA, T.BankY));
            Arc(Beat6, T.BankRun, T.BridgeA, T.VaultA0 - T.StairDeg, T.BankY);
            Add(Beat6, T.P(StairIn - .4f, T.VaultA0 - T.StairDeg * .6f, T.BankY));   // the side stair, along its nosings
            Add(Beat6, T.P(StairIn + StairRun - .3f, T.VaultA0 - T.StairDeg * .6f, T.VaultY));
            Add(Beat6, T.P(T.BankRun, T.VaultA0 + .6f, T.VaultY));
            Add(Beat6, T.P(T.BankRun, T.VaultA1, T.VaultY));
            Add(Beat6, T.P(T.BankRun, T.VaultA1 + T.StairDeg, T.BankY));
            Arc(Beat7, T.BankRun, T.VaultA1 + T.StairDeg, 66f, T.BankY);
            Vector3 foot = V((T.LatticeX0 + T.LatticeX1) * .5f, T.BankY, T.TowerZ0 - .6f);
            Add(Beat7, foot);
            Add(Beat7, V(foot.x, T.DeckY - .3f, T.TowerZ0 - .6f));   // up the lattice's face, then over its top
            Add(Beat7, V(foot.x, T.DeckY, T.TowerZ0 + .63f));
            Add(Beat7, V(0f, T.DeckY, 116f));
            Add(Beat7, V(0f, T.DeckY, T.ExitZ));
        }

        static void ProgressRoute(CourseBuilder b)
        {
            var route = new List<Vector3>();
            var legs = new List<string>();
            Route(route, legs);
            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            var points = route.ToArray();
            go.AddComponent<ProgressPath>().Configure(points, (Vector3[])points.Clone(), legs.ToArray());
        }

        // ------------------------------------------------------------------ beats

        public const float MastR = 36.5f, MastA = 179.2f, MastH = 9f;

        public const string Beat1 = "1 썰매 언덕", Beat2 = "2 얼음 톱", Beat3 = "3 스케이트 회전 틀", BeatRest = "쉼 스케이트 마당",
                            Beat4 = "4 얼음 조각 · 처마", Beat5 = "5 빙판 다리", Beat6 = "6 빙고 눈사태", Beat7 = "7 탑 격자";

        // Areas for the HUD, the CSV and the loading camera, in the section's frame (4.4 m over the pond's); the first that
        // holds a pawn wins.
        public static SectionBeat[] Beats()
        {
            SectionBeat Beat(string name, float x0, float y0, float z0, float x1, float y1, float z1) =>
                new SectionBeat(name, V(x0, y0 - T.BankY, z0), V(x1, y1 - T.BankY, z1));
            return new[]
            {
                Beat(Beat7, NorthWestX, 3f, 100f, NorthX, 16f, T.ExitZ + .5f),
                Beat(Beat6, 20f, 2f, 83f, 46f, 9f, 109f),
                Beat(Beat5, 3f, 1f, 60f, 47f, 8f, 83f),
                Beat(Beat4, -12f, -2f, 52f, 12f, 6f, 85f),
                Beat(BeatRest, -36f, -2f, T.LaneZ1, 1f, 4f, 100f),
                Beat(Beat3, -36f, -2f, T.LaneZ0 - 3f, -18f, 5f, T.LaneZ1),
                Beat(Beat1, -10f, -2f, 28f, 2f, 4f, 45f),
                Beat(Beat2, -37f, -2f, 28f, 2f, 4f, T.LaneZ0 - 3f),
                Beat(Beat1, -YardX - 1f, 2f, -1f, YardX + 1f, 10f, 31f),
            };
        }

        // ------------------------------------------------------------------ signs, arrows and carpets

        // "N. 장소: 할 일" signs over head height, no collider; each turned to whoever comes to it.
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            Look.Sign(at, "왕실 얼음 연못 · 겨울 축제", V(0f, T.BankY + 6f, -.6f), 1.4f);
            Look.Sign(at, "1. 썰매 언덕: 미끄럼판을 따라 얼음까지 내려간다", V(0f, T.BankY + 3.2f, 3.5f), .8f);
            Look.Sign(at, "2. 얼음 톱: 톱이 지나간 띠는 4초 동안 갈라진다 — 다시 붙으면 건넌다", T.P(T.RRun - 3f, 252f, 3.2f), .8f, -72f);
            Look.Sign(at, "3. 회전 틀: 손잡이를 잡고(우클릭) 매달려 건너편 얼음 위에서 놓는다", V(T.Grab.x, 3.6f, T.Grab.z - 1.5f), .8f);
            Look.Sign(at, "4. 얼음 조각: 조각을 갈아타 정자 벽을 오른다 · 눈이 쏟아진 직후에", T.P(T.RIceIn + 3f, T.JettyA, 3.2f), .8f, 175f);
            Look.Sign(at, "5. 빙판 다리: 물마루는 뛰어넘고, 얼음이 깨져 모래가 깔리면 오른다", T.P(T.GlazeR0 - 1.5f, T.BridgeA, T.GlazeY0 + 3f), .8f, 90f - T.BridgeA);
            Look.Sign(at, "6. 빙고 눈사태: 비탈에 금이 가면 곧 쏟아진다 — 가운데에서 기다렸다 뛴다", T.P(T.BankRun, T.VaultA0 - 5f, T.BankY + 3.2f), .8f, -(T.VaultA0 - 5f));
            Look.Sign(at, "7. 탑 격자: 격자를 잡고(우클릭) 갑판까지 오른다", V((T.LatticeX0 + T.LatticeX1) * .5f, T.BankY + 3.4f, T.TowerZ0 - 2.5f), .8f);
            Look.Sign(at, "출구", V(0f, T.DeckY + 3f, T.ExitZ - .3f), 1f);
        }

        // Gold arrows along the way on its floors (">"), and red carpets where it starts.
        static void TheWay(CourseBuilder b)
        {
            var at = b.Group("IP the way");
            void Lay(params Vector3[] points)
            {
                for (int i = 1; i < points.Length; i++)
                {
                    Vector3 from = points[i - 1], to = points[i], d = to - from;
                    float length = d.magnitude;
                    if (length < .05f) continue;
                    var turn = Quaternion.LookRotation(d / length, Vector3.up);
                    for (float s = 1.5f; s < length - .5f; s += 4f)
                        Chevron(at, from + d / length * s + V(0f, .03f, 0f), turn);
                }
            }
            Vector3[] Arc(float r, float a0, float a1, float y, float step = 6f)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(a1 - a0) / step));
                var pts = new Vector3[n + 1];
                for (int i = 0; i <= n; i++) pts[i] = T.P(r, a0 + (a1 - a0) * i / n, y);
                return pts;
            }
            Lay(V(0f, T.BankY, .5f), V(0f, T.BankY, RampZ0 - .5f));
            Lay(Arc(T.RRun, 255f, 200f, 0f));
            Lay(Arc(T.RRun, 148f, 100f, 0f));
            Lay(Arc(T.BankRun, T.BridgeA + 3f, T.VaultA0 - T.StairDeg * 1.4f, T.BankY));
            Lay(Arc(T.BankRun, T.VaultA1 + T.StairDeg + 1f, 66f, T.BankY));
            Lay(T.P(T.BankRun, 66f, T.BankY), V((T.LatticeX0 + T.LatticeX1) * .5f, T.BankY, T.TowerZ0 - 1.2f));
            PictureSpan(at, "IP red carpet", V(-1.5f, T.BankY + .005f, .2f), V(1.5f, T.BankY + .02f, RampZ0 - .2f), Carpet);
            // The skating yard's mast in the water at the lane's west mouth, 9 m from the hub (clear of the riders): seen from the
            // grab spot left of the hub, the let-go spot to its right (R1119: the next beat's landmark in frame at each beat's
            // start; at the lane's north-west corner it stood behind the hub). A picture.
            Vector3 mast = T.P(MastR, MastA);
            PictureSpan(at, "IP skating yard mast", mast + V(-.15f, 0f, -.15f), mast + V(.15f, MastH, .15f), Wood);
            PictureSpan(at, "IP skating yard mast's pennant", mast + V(.15f, MastH - 1.6f, -.04f), mast + V(2.6f, MastH - .2f, .04f), YardKit.Banner);
            Picture(at, "IP skating yard mast's lantern ring", mast + V(0f, MastH * .6f, 0f), V(1.2f, .25f, 1.2f), Brass);
        }

        // An arrow ">" pointing along `turn`: two gold bars.
        static void Chevron(Transform parent, Vector3 at, Quaternion turn)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var arm = turn * Quaternion.Euler(0f, s * 40f, 0f);
                YardKit.Box(parent, "IP arrow", at - arm * V(0f, 0f, .45f), V(.2f, .02f, 1f), Arrow, YardKit.Solid.None, arm);
            }
        }
    }
}
