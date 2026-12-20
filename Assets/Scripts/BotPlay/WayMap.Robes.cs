using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;
using Names = ChessFight.PawnRush.RoyalWardrobeBuilder.Names;

namespace ChessFight.BotPlay
{
    // The royal wardrobe's robe rails (RoyalWardrobeRules.Robes.cs): eight robes ride a round rail that climbs a storey as it
    // turns, their hems a hand over the lower floor's tongue as they pass it and over the upper one's half a turn later. A
    // robe is climbed on any face and stood on at its top, and whoever is on it is carried. The only way up (s5 12-19: the
    // map's way stopped at each rail - way_partial "s1 plus_m=137.5" - and the route's rules fell off both, 22 and 12 falls
    // a bot). A way by the hands from the lower floor (RobeStand from the rail's middle) to the upper one as far out on the
    // other side: the pilot (WayPilot.Robes.cs) takes a robe whose way up past the maid's bottle misses her puffs,
    // climbs onto its top, rides it round and steps off outward over the upper tongue.
    public sealed partial class WayMap
    {
        public const byte HandRobe = 5;
        // From the rail's middle: where the way takes a robe and where it comes down off its top on the far side - on the
        // floors themselves, RailReach (7.4) out, not on the tongues (s8 12-19: at 7.1 and 7.0, a hand outside the robes'
        // corners, 6.55 out - near enough for the robes going by to mark them hit, it seems; no plan ever took the way, the
        // bots waited at the lower tongue, way_idle v=52 = RobeCost + the board's 32, till they were rescued). The
        // pilot goes in from where it waits (WayPilot.Robes.cs RobeWait) whatever this says.
        public const float RobeStand = 7.6f, RobeLand = 7.6f;
        // The search's flight (LAir) is short: the ride's seconds are in its price (RobeCost), not in its timing. With the
        // 14 s ride as the flight, the far end had to stay clear Late + 1.4 s at a moment 14 s on (WayMap.Search Arrive),
        // which the robes' upper tongue never is - so the search found no way where the field had one.
        const float RobeAir = .5f, RobeCost = 20f;

        public sealed class RobeRail
        {
            public int Rail, Sense;
            public Transform Frame;        // the section's frame (a rail's own frame root stands at its origin)
            public WardrobeRound Round;
            public int Seed => Round != null ? Round.Seed : 1;
            // A section point in the world.
            public Vector3 World(double x, double y, double z) => Frame.TransformPoint((float)x, (float)y, (float)z);
        }

        readonly Dictionary<Hand, RobeRail> robeRails = new Dictionary<Hand, RobeRail>();
        public RobeRail RobeRailOf(Hand x) => x != null && robeRails.TryGetValue(x, out var r) ? r : null;

        void RobeLinks()
        {
            int made = 0;
            foreach (var round in Object.FindObjectsByType<WardrobeRound>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var all = round.GetComponentsInChildren<Transform>(false);
                for (int rail = 0; rail < R.RailCount; rail++)
                {
                    Transform frame = null;
                    string want = Names.RailFrame(rail);
                    foreach (var t in all) if (t.name == want) { frame = t; break; }
                    if (frame == null) continue;
                    var rr = new RobeRail { Rail = rail, Sense = R.RailSense[rail], Frame = frame, Round = round };
                    double cz = R.RailZ(rail), low = R.RestY(rail), high = R.RestY(rail + 1);
                    var x = new Hand { Kind = HandRobe, Body = frame, Origin = rr.World(0, low, cz), Frame = frame.rotation, Sign = rr.Sense };
                    foreach (float off in new[] { -1.6f, 0f, 1.6f })
                    {
                        int a = NodeNear(rr.World(off, low, cz - RobeStand), .5f, .5f);
                        int b = NodeNear(rr.World(off * .5f, high, cz + RobeLand), .6f, .5f);
                        if (a < 0 || b < 0 || a == b || Shut[a] || Shut[b]) continue;
                        int l = AddLink(a, b, How.Push, RobeAir, 0f, RobeCost);
                        hands[l] = x;
                        x.Links.Add(l);
                        made++;
                    }
                    if (x.Links.Count == 0) continue;
                    handDevices.Add(x);
                    robeRails[x] = rr;
                }
            }
            if (made > 0) BuildText += $" robes={made}";
        }
    }
}
