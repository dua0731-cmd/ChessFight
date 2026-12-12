using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1056 (the user's pick of R1055, 2026-12-12 "이대로 짓기"; R1055 was their words of that day: "대계단의 계단처럼
    // 장애물만 없으면 쉽게 건널 수 있는 구간은 굳이 추가적으로 다리를 놓거나 하지 않아도 돼. 배 다리처럼 장애물이 멈춘다고
    // 해서 쉽게 건너지 못하는 곳들을 위주로 기획하면 돼"; R1050 theirs of 12-09: "전체적인 컨셉이 흐트러지지 않으면서도 큰
    // 어려움 없이 유저가 코스를 클리어 할 수 있게. 그리고 코스를 돌던 유저도 해당 코스에서부터 자연스럽게 쉽게 넘어갈 수
    // 있게"): the royal water garden's easy way where stopping its obstacle is not enough, in place of R783's two decks
    // laid over the beats (the drum causeway, the reservoir bridge). The garden's own people open it and the beats keep
    // their look (Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS_V3_PROPOSAL.md, cards 3 and 6):
    //
    //   beat 3, the floating drums   the pond-keeper calms the water. The eight drums settle at their own heights (the
    //   -> the lotus stepping path   bottom of their bob, 2.0 + 0.25 m a drum, over DrumSettle: ObstacleMotion.RestAt) and
    //                                tip no more (GardenDrumDip.Calm). In the nine stretches of water between the west
    //                                landing, the drums and the east landing a lotus leaf rises on its stalk and opens half
    //                                way between the heights either side (GardenLotusLeaf), so the way climbs from 1.8 to
    //                                3.8 m in steps of 0.13 m or less: walked from the landing (CP2) to the landing (CP3).
    //   beat 6, the boat crossing    the boatmen row each lane's two boats together into a pontoon (BoatLanes.Moor,
    //   -> the pontoon               RoyalWaterGardenRules.MoorPath): one on the line x 0, the other alongside it; once the
    //                                boats either side lie still a gold plank swings down over each of the five 1.2 m
    //                                stretches of water, quay - four lanes - gate yard (GardenPontoonPlank). Within 9 s.
    //
    // Whoever was on a drum rides it down to its height; whoever was on a boat rides it to the pontoon (the boat alongside
    // touches the line's boat, a step across); whoever falls in starts again from the landing or the quay (CP2, CP6) and
    // walks it. The rest of the garden (the spin bars, the geysers, the lock, the robot arms) is walked once its obstacle
    // has gone and keeps R703's relief (SectionRelief). Every PC does this from its own moment the way opened.
    public static class GardenRelief
    {
        public const string RootName = "Relief way (garden)";
        const float DrumSettle = 2.5f;                          // s for a drum to come to rest at its height
        // The landings either side of the drums (RoyalWaterGardenBuilder.Platforms, EastLock: x -35..-25.2, 25.2..35).
        const float WestLandingEdge = -25.2f, EastLandingEdge = 25.2f;
        const float DrumClear = 3.12f;                          // m from a drum's middle its drawn coping ends (r 3.1)
        // The boat crossing (RoyalWaterGardenBuilder.BoatCrossing): the quay's north face, the gate yard's south one, a
        // boat's half width.
        const float QuayEdge = 33f, YardEdge = 48.6f, HalfBeam = 1.2f;

        // Opens it in the garden `section`. Returns how many ways it opened (the lotus path, the pontoon).
        public static int Open(PawnRushSection section)
        {
            if (section == null) return 0;
            double now = ObstacleClock.Now;
            var root = new GameObject(RootName).transform;
            root.SetParent(section.transform, false);
            int ways = 0;

            // beat 3: the drums settle, the leaves rise between them
            int drums = 0;
            foreach (var motion in section.GetComponentsInChildren<ObstacleMotion>(true))
            {
                if (!motion.name.StartsWith("Bobbing platform P")) continue;
                motion.RestAt(now, -1f, DrumSettle);
                var dip = motion.GetComponent<GardenDrumDip>();
                if (dip != null) dip.Calm();
                drums++;
            }
            if (drums > 0)
            {
                LotusPath(root, now);
                ways++;
            }

            // beat 6: the boats row together, the planks swing down between them
            foreach (var lanes in section.GetComponentsInChildren<BoatLanes>(true))
            {
                if (!lanes.gameObject.activeInHierarchy) continue;
                Pontoon(root, lanes.Moor());
                ways++;
            }
            return ways;
        }

        // ------------------------------------------------------------------ beat 3: the lotus stepping path

        // A drum's middle (x, z) and its top at rest at the bottom of its bob.
        static Vector2 DrumAt(int i)
        {
            var top = RoyalWaterGardenBuilder.PlatformTop(i);
            return new Vector2(top.x, top.z);
        }

        static float DrumRest(int i) => RoyalWaterGardenBuilder.PlatformTop(i).y - RoyalWaterGardenBuilder.PlatformBob;

        static void LotusPath(Transform root, double from)
        {
            var path = new GameObject("Lotus stepping path").transform;
            path.SetParent(root, false);
            int n = RoyalWaterGardenBuilder.PlatformCount;
            for (int g = 0; g <= n; g++)
            {
                Vector2 at, along;
                float top;
                System.Func<Vector2, Vector2> clear;
                if (g == 0)
                {
                    // the west landing (1.8) to the first drum
                    var hi = DrumAt(0);
                    at = new Vector2((WestLandingEdge + hi.x - 3f) * .5f, hi.y);
                    top = (RoyalWaterGardenBuilder.WestLandingY + DrumRest(0)) * .5f;
                    clear = OutOfDrum(hi);
                    along = Vector2.right;
                }
                else if (g == n)
                {
                    // the last drum to the east landing (3.8)
                    var lo = DrumAt(n - 1);
                    at = new Vector2((lo.x + 3f + EastLandingEdge) * .5f, lo.y);
                    top = (DrumRest(n - 1) + RoyalWaterGardenBuilder.Upper) * .5f;
                    clear = p => new Vector2(Mathf.Min(p.x, EastLandingEdge - .03f), p.y);
                    along = Vector2.right;
                }
                else
                {
                    Vector2 lo = DrumAt(g - 1), hi = DrumAt(g);
                    at = (lo + hi) * .5f;
                    top = (DrumRest(g - 1) + DrumRest(g)) * .5f;
                    clear = OutOfDrum(hi);
                    along = (hi - lo).normalized;
                }
                // its flower in the water beside it, the sides taking turns
                var aside = new Vector2(-along.y, along.x) * (g % 2 == 0 ? 2f : -2f);
                GardenLotusLeaf.Make(path, "Lotus leaf " + (g + 1), at, top, RoyalWaterGardenBuilder.MiddleWaterY, clear,
                    at + aside, .3f + .1f * (g % 3), from, g + 1);
            }
        }

        static System.Func<Vector2, Vector2> OutOfDrum(Vector2 drum) => p =>
        {
            var off = p - drum;
            float d = off.magnitude;
            return d >= DrumClear || d < 1e-4f ? p : drum + off * (DrumClear / d);
        };

        // ------------------------------------------------------------------ beat 6: the pontoon

        // `line`: each lane's boat on the pontoon's line, south lane first.
        static void Pontoon(Transform root, GardenBoat[] line)
        {
            var at = (float)RoyalWaterGardenRules.PontoonX;
            for (int k = 0; k <= line.Length; k++)
            {
                GardenBoat south = k > 0 ? line[k - 1] : null, north = k < line.Length ? line[k] : null;
                float edge = k == 0 ? QuayEdge : RoyalWaterGardenBuilder.LaneZ[k - 1] + HalfBeam;
                float far = k == line.Length ? YardEdge : RoyalWaterGardenBuilder.LaneZ[k] - HalfBeam;
                float length = far - edge + 2f * GardenPontoonPlank.Overlap;
                string name = "Pontoon plank " + (k + 1);
                if (south != null)
                {
                    // stowed on the south boat's north gunwale, riding it in: its frame is the boat's, the boat's middle
                    // on the line at rest
                    GardenPontoonPlank.Make(south.transform, name, new Vector3(0f, .005f, HalfBeam - GardenPontoonPlank.Overlap),
                        length, south, north, south.transform);
                }
                else
                {
                    var pivot = new Vector3(at, RoyalWaterGardenBuilder.Upper + .005f, edge - GardenPontoonPlank.Overlap);
                    GardenPontoonPlank.Make(root, name, pivot, length, null, north, null);
                }
            }
        }

        // ------------------------------------------------------------------ materials

        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => materials.Clear();

        // The garden's own material of that name (PawnRushGardenConcept), or a plain one of its colour.
        public static Material Mat(string name, Color fallback)
        {
            if (materials.TryGetValue(name, out var found) && found != null) return found;
            var material = Resources.Load<Material>("PawnRushGardenConcept/Materials/" + name);
            if (material == null) material = Arena.Lit("M_Relief_" + name, fallback, 0f, .6f);
            materials[name] = material;
            return material;
        }
    }
}
