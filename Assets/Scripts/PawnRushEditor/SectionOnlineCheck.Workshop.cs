using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush.Editor
{
    // 2-8 the royal jewel workshop (R1123): a pawn under a claw, two on the sieves (one jumps and turns, one lands from a height),
    // one before a stone-saw cart, one in each jewel's light, one on the grindstones, one in a wrong ring of the first prism, one
    // into the claws' pit, one into the vat.
    public static partial class SectionOnlineCheck
    {
        static Plan Workshop()
        {
            // back to where it began `every` seconds (a device had it, or not)
            Action<Runner, float> Again(float every) => (r, t) => { if (t - r.at >= every) { r.at = t; r.step = 0; Put(r, r.from, r.facing); } };
            Runner One(string name, Vector3 from, Vector3 facing, float every) => new Runner { name = name, from = from, facing = facing, does = Again(every) };

            Vector2 s0 = T.SieveAt(0, 0), s2 = T.SieveAt(0, 2);
            var claw = One("claw", V(T.ClawX, .05f, 16f), Vector3.forward, 11f);
            var clawRun = One("claw, walking", V(T.ClawX, .05f, 20.5f), Vector3.forward, 13f);
            clawRun.command = (r, t) => Go(Mathf.Repeat(t, 3f) < 1.5f ? Vector3.forward : Vector3.back);
            // (put back from a metre up: 0.3 m from where it stood is 34 m/s in one step on the host and 32 on the client, either side of
            // the 30 from which SieveGive takes a move for a teleport, and then only one of them shoves the sieve; 12-27)
            var sieve = One("sieve, running and jumping", V(s0.x, 1.1f, s0.y), Vector3.forward, 9f);
            sieve.command = (r, t) =>
            {
                float u = Mathf.Repeat(t, 4f);
                bool jump = u >= 2f && r.step != Mathf.FloorToInt(t / 4f) + 1;
                if (jump) r.step = Mathf.FloorToInt(t / 4f) + 1;
                return Go(u < .7f ? Vector3.forward : u < 1.4f ? Vector3.back : Vector3.zero, false, jump);
            };
            var lands = One("sieve, landing", V(s2.x - .6f, 2.4f, s2.y + 1.2f), Vector3.left, 5f);
            var cart = One("cart", V(26f, B.SawY + .1f, T.CartZ[0] + T.CartDepth * .5f - .15f), Vector3.back, 9f);
            var light1 = One("light 1", B.Plate1 + Vector3.up * .1f, Vector3.forward, 8f);
            // (no key held once the light has it: they steer it out of the light)
            Func<Runner, float, CharacterCommand> In(Vector3 way) => (r, t) => t - r.at < 1.2f && placed.GetComponentsInChildren<LightRides>().All(l => !l.IsRiding(r.driver)) && Vector3.Distance(r.Feet, r.from) < 3.5f ? Go(way) : default;
            light1.command = In(Vector3.forward);
            light1.loose = .2f;
            var light2 = One("light 2", B.Plate2 + Vector3.up * .1f, Vector3.forward, 7f);
            light2.command = In(Vector3.forward);
            light2.loose = .2f;
            var stones = One("grindstones", V(B.RowX, B.GrindY + .4f, B.Row1Z0 + .3f), Vector3.forward, 8f);
            stones.command = (r, t) => Go(Vector3.forward, true);
            var ring = One("wrong ring", Vector3.zero, Vector3.forward, 12f);
            var right = One("right ring", Vector3.zero, Vector3.forward, 12f);
            right.loose = ring.loose = .2f;
            // (put back at the start of its way: as if it started over, or the light it has ridden would leave it; 12-27)
            foreach (var one in new[] { light1, light2, right })
                one.does += (r, t) => { if (t - r.at < .1f) foreach (var l in placed.GetComponentsInChildren<LightRides>()) l.Forget(r.driver); };
            var vat = One("vat", V(21.5f, B.SawY + .6f, 53f), Vector3.back, 7f);
            var pit = One("pit", V(-15f, .6f, 8.6f), Vector3.right, 9f);

            return new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Mid_2-8_RoyalJewelWorkshop.prefab", frameName = B.FrameName, seconds = 40f,
                runners = new List<Runner> { claw, clawRun, sieve, lands, cart, light1, light2, stones, ring, right, vat, pit },
                water = on => RoyalJewelWorkshopWater.RunUnseen = on,
                // 12-27: a drop now and then off a loft or a pad falls where each PC's own dice say
                soundName = n => n.Contains("JwLoftDrip") || n.Contains("JW loft drip") ? null : n,
                // a claw's brakes and its chain's creaks, and the stones a foot kicks, are read off what each PC draws itself
                soundOwn = n => n == "JwClawBrake" || n == "JwClawSway" || n == "JwGemKick",
                ready = s =>
                {
                    var prisms = s.GetComponentInChildren<PrismFrames>();
                    int wrong = (prisms.RightOf(0) + 1) % PrismFrames.PerPrism;
                    prisms.Mouth(wrong, out var mouth, out _, out _);
                    ring.from = V(mouth.x, B.PolishY + .1f, mouth.z);
                    prisms.Mouth(prisms.RightOf(0), out mouth, out _, out _);
                    right.from = V(mouth.x, B.PolishY + .1f, mouth.z);
                },
                watch = s =>
                {
                    var list = new List<Watch>();
                    foreach (var c in s.GetComponentsInChildren<RawStoneClaw>().OrderBy(c => c.Index))
                        list.Add(new Watch { name = "claw " + c.Index, state = () => c.State.Phase + (c.State.Held ? " held" : ""), grip = () => frame.InverseTransformPoint(c.Hub.position), holds = () => c.State.Held });
                    var prisms = s.GetComponentInChildren<PrismFrames>();
                    list.Add(new Watch { name = "prisms", state = () => string.Concat(Enumerable.Range(0, PrismFrames.Frames).Select(k => prisms.Tipped(k) ? "x" : "-")) + (prisms.Lit(0) ? " lit" : "") + (prisms.Lit(1) ? " lit" : "") });
                    foreach (var v in s.GetComponentsInChildren<SwingingSieve>().OrderBy(v => v.Index))
                        list.Add(new Watch { name = "sieve " + v.Index, state = () => v.Give.Riders.ToString() });
                    return list;
                },
                judged = s => new Dictionary<string, int>
                {
                    ["carts pushed"] = s.GetComponentsInChildren<SawCart>().Sum(c => c.Pushed),
                    ["claws dropped"] = s.GetComponentsInChildren<RawStoneClaw>().Sum(c => c.Dropped),
                    ["lights carried"] = s.GetComponentsInChildren<JewelBeam>().Sum(c => c.Carried),
                    ["fell out of a light"] = s.GetComponentsInChildren<LightRides>().Sum(c => c.FellOut),
                    ["arms knocked"] = s.GetComponentsInChildren<LightRides>().Sum(c => c.ArmKnocks),
                    ["wrong rings"] = s.GetComponentInChildren<PrismFrames>().WrongRides,
                    ["tipped out"] = s.GetComponentInChildren<PrismFrames>().TipPushes,
                },
                pictures = s =>
                {
                    var water = s.GetComponentInChildren<RoyalJewelWorkshopWater>();
                    return new Dictionary<string, float> { ["pawns into the water"] = water == null ? 0f : water.Basins.Sum(b => b.FellIn), ["their speeds together (m/s)"] = water == null ? 0f : water.Basins.Sum(b => b.FellSpeeds) };
                },
                alike = (key, host, client) => Mathf.Abs(client[key] - host[key]) <= Mathf.Max(2f, host[key] * .15f),
                takeovers = new[] { 5f, 11.7f, 14.3f, 23f, 33.4f },
                stuck = s =>
                {
                    var prisms = s.GetComponentInChildren<PrismFrames>();
                    for (int k = 0; k < PrismFrames.PerPrism; k++)
                    {
                        if (k == prisms.RightOf(0) || prisms.Tipped(k)) continue;
                        foreach (var r in runners)
                        {
                            Vector3 off = r.Hips - prisms.FrameFloor(k);
                            if (off.y > 0f && off.y < 2.5f && off.x * off.x + off.z * off.z < 1.4f) return r.name + " stands in the wrong frame " + k + " for ever";
                        }
                    }
                    foreach (var c in s.GetComponentsInChildren<RawStoneClaw>())
                        if (c.State.Held && ObstacleClock.Now - c.State.Since > 12.0) return "claw " + c.Index + " never lets go";
                    return null;
                },
            };
        }
    }
}
