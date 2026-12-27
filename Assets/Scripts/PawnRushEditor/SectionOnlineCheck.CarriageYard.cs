using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using SY = ChessFight.Network.SortingYardRules;

namespace ChessFight.PawnRush.Editor
{
    // 1-2 the royal carriage yard: a pawn put before a charging team, one jumping the giant wheel's gap, one dropped into the
    // canal, one on the conveyor, one in a storage row's green gap, one riding a crane's raft and one under the other's, one on a
    // hoist's pallet and one under the other's, one under a heavy chest and one at the edge of another's wave, one that catches
    // the lifting wheel, one that pushes the final gate a little at a time.
    public static partial class SectionOnlineCheck
    {
        static readonly Dictionary<string, int> yardHits = new Dictionary<string, int>();
        static int yardSplashes;
        static float yardSpeeds;
        static bool yardListens;

        // How loud (0 - 1, a gallop's hoof 1) the loudest hoofbeat is that only one of the two PCs heard: a horse that stops
        // fades its steps out, and whether its very last one is still heard hangs on a frame.
        const string LoneHoof = "the loudest hoofbeat that only one PC heard (0 - 1)";
        static readonly List<(double clock, Vector3 at, float volume)> hostHooves = new List<(double, Vector3, float)>(), clientHooves = new List<(double, Vector3, float)>();
        static bool hoovesTold;

        static void OnHoof(string clip, Vector3 at, float volume)
        {
            if (clip.StartsWith("Hoof")) (ObstacleClock.Authority ? hostHooves : clientHooves).Add((ObstacleClock.Now, at, volume));
        }

        static float LoudestLoneHoof()
        {
            if (hostHooves.Count == 0 || clientHooves.Count == 0) return 0f;
            float loudest = 0f;
            void Lone(List<(double clock, Vector3 at, float volume)> of, List<(double clock, Vector3 at, float volume)> among)
            {
                var used = new bool[among.Count];
                foreach (var h in of)
                {
                    int best = -1; double near = .15;
                    for (int i = 0; i < among.Count; i++)
                    {
                        double d = Math.Abs(among[i].clock - h.clock);
                        if (used[i] || d >= near || (among[i].at - h.at).sqrMagnitude > 1f) continue;
                        best = i; near = d;
                    }
                    if (best >= 0) used[best] = true;
                    else if (h.volume > loudest) loudest = h.volume;
                }
            }
            Lone(hostHooves, clientHooves);
            Lone(clientHooves, hostHooves);
            return loudest;
        }

        static Plan CarriageYard()
        {
            hostHooves.Clear(); clientHooves.Clear();
            if (!hoovesTold) { hoovesTold = true; SoundTap.Heard += OnHoof; }
            const float Later = -24f;   // the sorting yard's own frame in the map's (RoyalCarriageYard.LaterShift)
            Runner One(string name, Vector3 from, Vector3 facing, Action<Runner, float> does) => new Runner { name = name, from = from, facing = facing, does = does };
            Action<Runner, float> Again(float every) => (r, t) => { if (t - r.at >= every) { r.at = t; r.step = 0; Put(r, r.from, r.facing); } };
            Vector3 In(Vector3 world) => frame.InverseTransformPoint(world);
            Vector3 OnFloor(Vector3 world) { var p = In(world); p.y = .05f; return p; }

            CarriageFleet fleet = null; CargoConveyor belt = null; StackRow row = null; SlewCrane west = null, east = null;
            PalletHoist hoistW = null, hoistE = null; SlamChest under = null; VerticalWaterwheel wheel = null; PushGate gate = null;

            // Where a charge ends, while the team is still a way off and no other one is near.
            var way = One("a team's way", V(0f, .05f, 26f), Vector3.back, (r, t) =>
            {
                if (t - r.at < 5f) return;
                double now = ObstacleClock.Now;
                var all = Enumerable.Range(0, fleet.Count).Select(i => fleet.Fleet.At(i, now)).ToArray();
                for (int i = 0; i < all.Length; i++)
                {
                    var p = all[i];
                    var to = V((float)p.ToX, .05f, (float)p.ToZ);
                    if (p.Stage != RoamingFleet.Stage.Charging || Vector3.Distance(to, V((float)p.X, .05f, (float)p.Z)) < 7f) continue;
                    if (all.Where((o, k) => k != i).Any(o => Vector3.Distance(to, V((float)o.X, .05f, (float)o.Z)) < 5f)) continue;
                    r.at = t;
                    Put(r, OnFloor(fleet.transform.TransformPoint(to)), Vector3.back);
                    return;
                }
            });
            var spokes = One("the giant wheel's gap", V(4.6f, .05f, 61.6f), Vector3.forward, Again(4.4f));
            spokes.command = (r, t) =>
            {
                float z = r.Feet.z;
                bool jump = r.step == 0 && z > 63.75f;
                if (jump) r.step = 1;
                return z > 69f ? default : Go(Vector3.forward, false, jump);
            };
            var canal = One("the canal", V(8f, 1.5f, 61.5f), Vector3.forward, Again(6f));
            var load = One("the conveyor", V(3f, .5f, 112f + Later), Vector3.forward, (r, t) =>
            {
                if (t - r.at < 5f || !belt.ClearAt(3f, -.1f, .5f, .8f)) return;
                r.at = t;
                Put(r, r.from, r.facing);
            });
            // In the green gap as it opens; the next stack is set down on it.
            var gap = One("a storage row's gap", V(-1.1f, .05f, 117.5f + Later - 3f), Vector3.forward, (r, t) =>
            {
                if (t - r.at < 6f) return;
                var at = row.GapWorld(0, 0f, out float open);
                if (open > row.OpenSeconds || open < row.OpenSeconds - .3f) return;
                r.at = t;
                Put(r, OnFloor(at), Vector3.forward);
            });
            var rider = One("a crane's raft, riding", V(-13f, .05f, 100f), Vector3.forward, (r, t) =>
            {
                double now = ObstacleClock.Now;
                if (t - r.at < 11f || west.DockedFor(now) < 1.2f) return;
                r.at = t;
                Put(r, In(west.On(west.DockHeading(now), 5.6f)) + Vector3.up * .05f, Vector3.forward);
            });
            // Under a raft as it is set down, then under a pallet as it comes down, in turn (one pawn: a round's snapshot holds
            // twelve pawns, a thirteenth is never sent).
            var beneath = One("under a crane's raft and a hoist's pallet", V(13f, .05f, 100f), Vector3.back, (r, t) =>
            {
                double now = ObstacleClock.Now;
                if (t - r.at < 5f) return;
                if (r.step == 0)
                {
                    if (east.DocksIn(now) < .8f || east.DocksIn(now) > 1.3f) return;
                    r.at = t; r.step = 1;
                    Put(r, OnFloor(east.On(east.DockHeading(now), (float)SY.CraneOuter - .5f)), Vector3.back);
                    return;
                }
                float comes = hoistE.ComesDownIn(1, 0f);
                if (hoistE.BoardingFor(1, 0f) > 0f || comes < .7f || comes > 1.3f) return;
                r.at = t; r.step = 0;
                Put(r, OnFloor(hoistE.Well(1).center), Vector3.forward);
            });
            var lifted = One("a hoist's pallet, riding", V(-2.1f, .05f, 109.5f), Vector3.forward, (r, t) =>
            {
                if (t - r.at < 10f || hoistW.BoardingFor(0, 0f) < 1.2f) return;
                r.at = t;
                Put(r, OnFloor(hoistW.Well(0).center) + Vector3.up * (float)SY.HoistLow, Vector3.forward);
            });

            float berth = (float)SY.BerthZ + Later;
            var chest = One("under a heavy chest", V((float)SY.BerthX(2), .05f, berth - 4f), Vector3.forward, (r, t) =>
            {
                if (t - r.at < 5f || !under.NextLanding(out _, out float lands) || lands < .8f || lands > 1.3f) return;
                r.at = t;
                Put(r, V((float)SY.BerthX(2), .05f, berth), Vector3.forward);
            });
            var wave = One("a heavy chest's wave", V((float)SY.BerthX(1) + .3f, .05f, berth - 2.1f), Vector3.forward, Again(5.5f));
            // At the pool's edge: it jumps for a paddle, tries again until it has one, and is carried over the top.
            bool leapt = false;
            var catches = One("the lifting wheel", V(.4f, .05f, 156.4f + Later), Vector3.forward, (r, t) =>
            {
                if (YardKit.GripOn(r.driver, wheel.GetComponent<Rigidbody>()) != null) { r.at = t; r.step = 1; return; }
                if (t - r.at < (r.step == 1 ? 3f : 2.7f)) return;
                r.at = t; r.step = 0; leapt = false;
                Put(r, r.from, r.facing);
            });
            catches.command = (r, t) =>
            {
                float u = t - r.at;
                if (r.step == 1) return u > .1f ? default : new CharacterCommand { Aim = frame.forward, Grab = true };
                if (u < .7f) return default;
                var go = Go(Vector3.forward, false, !leapt);
                go.Move *= .3f;
                go.Grab = true;
                leapt = true;
                return go;
            };
            // 1.6 s of pushing, 4.4 s of rest: it stands half open as the host leaves.
            var pushes = One("the final gate", V(1.4f, 8.05f, 180f + Later - 1.1f), Vector3.forward, (r, t) => { if (t - r.at >= 6f && gate.Progress < .97f) { r.at = t; Put(r, r.from, r.facing); } });
            pushes.command = (r, t) =>
            {
                float u = t - r.at;
                if (u < .6f || u > 2.6f) return default;
                var go = Go(Vector3.forward);
                go.Grab = true;
                return go;
            };

            if (!yardListens)
            {
                yardListens = true;
                YardKit.HitGiven += (_, from, _, _) =>
                {
                    string by = from == null ? "?" : from.GetComponentInParent<RoamingCarriage>() != null ? "a team" : from.GetComponentInParent<HorizontalWaterwheel>() != null ? "the giant wheel"
                              : from.GetComponentInParent<ConveyorCrate>() != null ? "a conveyor load" : from.GetComponentInParent<StackCrate>() != null ? "a stack" : from.GetComponentInParent<CraneRaft>() != null ? "a raft"
                              : from.GetComponentInParent<HoistPallet>() != null ? "a pallet" : from.GetComponentInParent<SlamChest>() != null ? "a heavy chest" : from.name;
                    yardHits.TryGetValue(by, out int had);
                    yardHits[by] = had + 1;
                };
            }
            var seen = new Dictionary<GardenSplashPool, int>();

            return Jointed(new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Early_1-2_RoyalCarriageYard.prefab", seconds = 60f,
                runners = new List<Runner> { way, spokes, canal, load, gap, rider, beneath, lifted, chest, wave, catches, pushes },
                watch = s =>
                {
                    // The round's own start and seed: the teams' plan and the start gate count from them.
                    s.GetComponent<PawnRushSection>().Configure(0, 20261226, 6, Began);
                    T[] Of<T>() where T : Component => s.GetComponentsInChildren<T>(true);
                    T By<T>(string name) where T : Component => Of<T>().First(x => x.name == name);
                    fleet = Of<CarriageFleet>()[0]; belt = Of<CargoConveyor>()[0]; row = By<StackRow>("Storage row 1");
                    west = By<SlewCrane>("Timber crane W"); east = By<SlewCrane>("Timber crane E"); hoistW = By<PalletHoist>("Loft hoist W"); hoistE = By<PalletHoist>("Loft hoist E");
                    under = By<CargoSlam>("Heavy berth gantry").Chest; wheel = Of<VerticalWaterwheel>()[0]; gate = Of<PushGate>()[0];
                    var list = new List<Watch>();
                    foreach (var c in Of<RoamingCarriage>())
                    {
                        int n = list.Count + 1;
                        list.Add(new Watch { name = "team " + n + ", what it does (its lamps)", state = () => c.Stage.ToString() });
                    }
                    foreach (var leaf in gate.GetComponentsInChildren<Rigidbody>())
                    {
                        float tip = leaf.name.StartsWith("Left") ? 3.9f : -3.9f;
                        list.Add(new Watch { name = "the final gate, " + leaf.name.ToLowerInvariant() + "'s tip", state = () => "", holds = () => true, grip = () => In(leaf.position + leaf.rotation * V(tip, 1f, 0f)) });
                    }
                    foreach (var slam in Of<CargoSlam>())
                    {
                        var ring = slam.GetComponentsInChildren<Renderer>(true).First(x => x.name == "Slam circle"); var blast = slam.GetComponentsInChildren<Renderer>(true).First(x => x.name == "Slam wave");
                        list.Add(new Watch { name = slam.name + ", its circle and wave", state = () => (ring.enabled ? "circle" : "-") + (blast.enabled ? ", wave" : "") });
                    }
                    foreach (var crane in Of<SlewCrane>())
                    {
                        var shade = crane.GetComponentsInChildren<Renderer>(true).First(x => x.name == "Raft shadow");
                        list.Add(new Watch { name = crane.name + ", its raft's shadow", state = () => shade.enabled ? "coming" : "-" });
                    }
                    return list;
                },
                eachFrame = (s, t) =>
                {
                    foreach (var p in s.GetComponentsInChildren<GardenSplashPool>())
                    {
                        seen.TryGetValue(p, out int had);
                        if (p.Splashes == had) continue;
                        seen[p] = p.Splashes;
                        yardSplashes += p.Splashes - had;
                        yardSpeeds += p.LastVelocity.magnitude;
                    }
                },
                judged = s =>
                {
                    var all = new[] { "a team", "the giant wheel", "a conveyor load", "a stack", "a raft", "a pallet", "a heavy chest" }.ToDictionary(k => "hit by " + k, k => yardHits.TryGetValue(k, out int n) ? n : 0);
                    all["let off by the lifting wheel"] = wheel.Released;
                    all["knocked by a chest's wave"] = s.GetComponentsInChildren<SlamChest>(true).Sum(c => c.Knocked);
                    return all;
                },
                pictures = s => new Dictionary<string, float> { ["splashes"] = yardSplashes, ["their speeds together (m/s)"] = yardSpeeds, ["the final gate (%)"] = gate.Progress * 100f, [LoneHoof] = LoudestLoneHoof() },
                // (the lone hoofbeat's loudness is told, not judged: the hooves' own line fails for it already)
                alike = (key, host, client) => key == LoneHoof || Mathf.Abs(client[key] - host[key]) <= (key.StartsWith("their") ? host[key] * .1f : key.StartsWith("the final") ? .1f : 0f),
                // a clip picked by chance out of its set (hooves, hits) is the same sound
                // (a hoof: the light sound at a trot, the heavy one at a gallop; as a team runs into its gallop one step may be either)
                soundName = n => Regex.Replace(Regex.Replace(n, "^Hoof(Light|Heavy)[0-9]+$", "Hoof"), "^(HitBump|HitPaddle|CarriageHit)[0-9]+$", "$1"),
                takeovers = new[] { 6.5f, 25f, 43f },
            });
        }
    }
}
