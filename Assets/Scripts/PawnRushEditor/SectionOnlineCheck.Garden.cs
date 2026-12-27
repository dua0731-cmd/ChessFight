using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalWaterGardenBuilder;

namespace ChessFight.PawnRush.Editor
{
    // 1-1 the royal water garden: a pawn in a low spin bar's way and one in the tall one's, one on a canal geyser and one on the
    // ramp's, one at the edge of a floating drum (it slips off into the lake), two on another (one stands, one jumps), one that
    // holds its place under a sluice gate, one the lock's water carries, one under a robot arm's ball, one riding a boat into its
    // tunnel (the reservoir), one dropped into the moat.
    public static partial class SectionOnlineCheck
    {
        static int gardenHits, gardenSplashes;
        static float gardenSpeeds;
        static bool gardenListens;

        static Plan Garden()
        {
            // back to where it began `every` seconds
            Action<Runner, float> Again(float every) => (r, t) => { if (t - r.at >= every) { r.at = t; r.step = 0; Put(r, r.from, r.facing); } };
            Runner One(string name, Vector3 from, Vector3 facing, float every) => new Runner { name = name, from = from, facing = facing, does = Again(every) };
            CharacterCommand To(Runner r, Vector3 at, float near)
            {
                Vector3 way = at - r.Feet;
                way.y = 0f;
                return way.magnitude < near ? default : Go(way.normalized);
            }

            // It runs into the low bar (the thud is by how fast the pawn itself meets it: one that stands there makes none).
            var bar = One("spin bar", V(-3.6f, .05f, -48.6f), Vector3.forward, 3f);
            bar.command = (r, t) => r.Feet.z < -41f ? Go(Vector3.forward) : default;
            var tall = One("tall spin bar", V(3.3f, .05f, -35f), Vector3.left, 5f);
            var geyser = One("geyser", V(-8f, .05f, -14f), Vector3.left, 6f);
            var ramp = One("ramp geyser", V(-29f, 1.35f, -4.5f), Vector3.forward, 6f);
            Vector3 p2 = B.PlatformTop(1), p4 = B.PlatformTop(3);
            var edge = One("drum, at its edge", p2 + V(0f, .5f, 2.1f), Vector3.left, 9f);
            var stands = One("drum, standing", p4 + V(-.9f, .5f, -.5f), Vector3.right, 12f);
            var jumps = One("drum, jumping", p4 + V(1f, .5f, .9f), Vector3.left, 12f);
            jumps.command = (r, t) =>
            {
                int n = Mathf.FloorToInt(t / 2.2f);
                bool jump = n != r.step && Mathf.Repeat(t, 2.2f) > 1f;
                if (jump) r.step = n;
                var go = To(r, p4 + V(1f, 0f, .9f), .25f);
                go.Jump = jump;
                return go;
            };
            var gate = One("sluice gate", V(33f, B.Upper + .05f, 14.2f), Vector3.forward, 14f);
            gate.command = (r, t) => To(r, V(33f, B.Upper, 13.1f), .1f);
            var current = One("lock water", V(29f, B.Upper + .05f, 21f), Vector3.forward, 10f);
            var robot = One("robot", V(26f, B.Upper + .05f, 26.4f), Vector3.left, 9f);
            var moat = One("moat", V(-24f, 1.5f, -40f), Vector3.forward, 5f);
            // On whichever boat is nearest the middle; it rides it into the tunnel, falls in and is put on another.
            var rider = new Runner { name = "boat", from = V(0f, B.Upper + .1f, B.LaneZ[0]), facing = Vector3.right };
            void OnDeck()
            {
                var at = placed.GetComponentsInChildren<GardenBoat>().OrderBy(b => Mathf.Abs(b.X)).First();
                rider.from = frame.InverseTransformPoint(at.transform.position) + Vector3.up * .1f;
            }
            rider.does = (r, t) => { OnDeck(); if (t - r.at >= 15f) { r.at = t; Put(r, r.from, r.facing); } };


            if (!gardenListens)
            {
                gardenListens = true;
                GardenHits.Hit += (_, _) => gardenHits++;
            }
            var seen = new Dictionary<GardenSplashPool, int>();
            // by each of them in turn - the boats' by the reservoir's middle, not by whichever boat was near it when that side began
            var ears = new List<Runner> { bar, tall, geyser, ramp, edge, stands, jumps, gate, current, robot, rider, moat }.Select(r => (r == rider ? V(0f, B.Upper + .1f, B.LaneZ[0]) : r.from) + Vector3.up * 2f).ToArray();

            return Jointed(new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Early_1-1_RoyalWaterGarden.prefab", seconds = 60f,
                runners = new List<Runner> { bar, tall, geyser, ramp, edge, stands, jumps, gate, current, robot, rider, moat },
                ready = s => OnDeck(), ear = s => ears[(int)(Math.Max(0.0, s) / EarStay) % ears.Length],
                watch = s =>
                {
                    var list = new List<Watch>();
                    Vector3 In(Vector3 world) => frame.InverseTransformPoint(world);
                    // a drum's edge, 3 m from its middle: where its lean shows most
                    foreach (var d in s.GetComponentsInChildren<GardenDrumDip>())
                    {
                        var body = d.GetComponent<Rigidbody>();
                        string n = d.name.Replace("Bobbing platform ", "drum ");
                        list.Add(new Watch { name = n + ", its north edge", state = () => "", grip = () => In(body.position + body.rotation * V(0f, 0f, 3f)), holds = () => true });
                        list.Add(new Watch { name = n + ", its east edge", state = () => "", grip = () => In(body.position + body.rotation * V(3f, 0f, 0f)), holds = () => true });
                    }
                    foreach (var j in s.GetComponentsInChildren<GardenJet>())
                    {
                        var water = j.transform.Find("Jet water").GetComponent<MeshFilter>();
                        list.Add(new Watch { name = "jet of " + j.name, state = () => water.GetComponent<Renderer>().enabled ? "up" : "-" });
                    }
                    foreach (var b in s.GetComponentsInChildren<GardenLakeBoat>())
                        list.Add(new Watch { name = "lake " + b.name, state = () => "", grip = () => In(b.transform.TransformPoint(0f, 1f, 2f)), holds = () => true });
                    foreach (var b in s.GetComponentsInChildren<GardenBoatRock>().Take(2))
                    {
                        var dress = b.transform.Cast<Transform>().FirstOrDefault(c => c.name == b.name);
                        if (dress != null) list.Add(new Watch { name = b.name + ", rocking", state = () => "", grip = () => dress.localPosition + dress.localRotation * V(0f, 1f, 2f), holds = () => true });
                    }
                    Transform[] birds = null;
                    for (int k = 0; k < 4; k++)
                    {
                        int n = k;
                        list.Add(new Watch
                        {
                            name = "birds, flock " + (n + 1), state = () => "", holds = () => true,
                            grip = () =>
                            {
                                birds ??= s.GetComponentsInChildren<Transform>().Where(x => x.parent != null && x.parent.name == "Garden birds" && x.name.EndsWith("-1")).ToArray();
                                return n < birds.Length ? In(birds[n].TransformPoint(Vector3.forward * .3f)) : Vector3.zero;
                            },
                        });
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
                        gardenSplashes += p.Splashes - had;
                        gardenSpeeds += p.LastVelocity.magnitude;
                    }
                },
                judged = s => new Dictionary<string, int> { ["jets and robots threw"] = gardenHits },
                pictures = s => new Dictionary<string, float> { ["splashes"] = gardenSplashes, ["their speeds together (m/s)"] = gardenSpeeds },
                alike = (key, host, client) => Mathf.Abs(client[key] - host[key]) <= (key == "splashes" ? 0f : host[key] * .1f),
                takeovers = new[] { 7f, 21.3f, 38.6f },
            });
        }

        // A pawn's limbs travel as turns alone (RagdollWire: the hips' place and each part's rotation), so a client draws every
        // limb in its joint. On the PC that runs the physics a limb caught in a machine can be pulled out of its joint for a
        // moment, and the check then finds it "off" on the client. This says how far a client's way of drawing the host's pawn
        // is from the host's own (no network in it), and where the pawn itself is jerked, as the host plays.
        static Plan Jointed(Plan plan)
        {
            const float Parted = .15f, Jerk = 9f;   // m; m/s from one frame to the next
            foreach (var one in plan.runners)
            {
                var was = one.does;
                int[] parent = null; Vector3[] offset = null; GameObject of = null;
                float since = -1f, most = 0f; string part = "";
                Vector3 hips = Vector3.zero, speed = Vector3.zero; int known = 0, told = 0;
                one.does = (r, t) =>
                {
                    if (of != r.go)
                    {
                        of = r.go; since = -1f; known = told = 0;
                        parent = (int[])pawnType.GetField("ParentOf", Every).GetValue(null); offset = (Vector3[])pawnType.GetField("jointOffset", Every).GetValue(r.pawn);
                    }
                    var v = (r.Hips - hips) * 60f;
                    if (r.snaps > 0) known = 0;
                    if (known > 1 && (v - speed).magnitude > Jerk && told++ < 8) Log("      " + r.name + ": from " + F(speed) + " to " + F(v) + " m/s in a frame, at " + F(t) + " s (the physics here)");
                    hips = r.Hips; speed = v; known++;
                    float gap = 0f; string which = "";
                    var at = new Vector3[r.parts.Length];
                    at[0] = r.parts[0].transform.position;
                    for (int i = 1; i < at.Length; i++)
                    {
                        at[i] = at[parent[i]] + r.parts[parent[i]].transform.rotation * offset[i];
                        float d = Vector3.Distance(at[i], r.parts[i].transform.position);
                        if (d > gap) { gap = d; which = r.parts[i].name; }
                    }
                    if (gap > Parted)
                    {
                        if (since < 0f) { since = t; most = 0f; }
                        if (gap > most) { most = gap; part = which; }
                    }
                    else if (since >= 0f)
                    {
                        Log("      " + r.name + ": its " + part + " up to " + F(most * 100f) + " cm out of its joint, " + F(t - since) + " s long, at " + F(since) + " s (the physics here; a client draws it in its joint)");
                        since = -1f;
                    }
                    was?.Invoke(r, t);
                };
            }
            return plan;
        }
    }
}
