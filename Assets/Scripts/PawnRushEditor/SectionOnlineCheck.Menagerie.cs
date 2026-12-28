using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush.Editor
{
    // 1-7 the royal menagerie (R1121): a pawn before the crabs, one standing on the crocodiles' bridge and one running to and fro
    // on it, one standing by an elephant and one running about before another, one dropped into the kangaroos' pouches as they
    // open, one in the right and one in the wrong palm of the orangutans, one on a tigers' line, one on a giraffe's back, one into
    // the pool and one into the pond.
    public static partial class SectionOnlineCheck
    {
        static readonly string[] ownSounds =
        {
            "RmZooFar", "RmCageTick", "RmTelescope", "RmReeds", "RmHillWind", "RmRooSniff", "RmGiraffeTail", "RmGiraffeChew", "RmHayPull", "RmWallElephant",
            "RmElephantRumble", "RmTrunkSnuffle", "RmElephantStep", "RmCrabBubble", "RmCrabLeg", "RmPlankCreak", "RmPlankDrip", "RmSaddleJingle", "RmNetCreak",
            "RmNeckSlide", "RmDitchThud", "KsHayHeapFall", "IpWaterFloat",
        };

        static Plan Menagerie()
        {
            // back to where it began once it has been away from there `after` seconds
            Action<Runner, float> Home(float after, float far = 2.5f) => (r, t) =>
            {
                if (Vector3.Distance(r.Feet, r.from) < far) { r.at = t; return; }
                if (t - r.at >= after) { r.at = t; Put(r, r.from, r.facing); }
            };
            Runner One(string name, Vector3 from, Vector3 facing, float after, float far = 2.5f) => new Runner { name = name, from = from, facing = facing, does = Home(after, far) };

            var file = Quaternion.Euler(0f, T.CrabB, 0f);
            var crab = One("crabs", T.P(T.CrabB, 46f, T.L2) + file * V(1.2f, .05f, 0f), file * Vector3.left, 9f);
            T.CrocReach(3, out float lo, out float hi);
            float side = T.CrocSide(3), mid = Mathf.Lerp(lo, hi, .5f);
            var stands = One("bridge, standing", T.BridgeAt(mid, side * (T.BridgeW * .5f - .65f)) + Vector3.up * .05f, T.BridgeHeading(mid), 7f);
            T.CrocReach(0, out float lo1, out float hi1);
            float a0 = Mathf.Lerp(lo1, hi1, .15f), a1 = Mathf.Lerp(lo1, hi1, .85f);
            var runs = One("bridge, running", T.BridgeAt(a0) + Vector3.up * .05f, T.BridgeHeading(a0), 7f, 40f);
            runs.command = (r, t) =>
            {
                Vector3 to = T.BridgeAt(r.step == 0 ? a1 : a0, T.CrocSide(0) * .4f) - r.Feet;
                to.y = 0f;
                if (to.magnitude < .7f) r.step = 1 - r.step;
                return Go(to.normalized, Mathf.Repeat(t, 8f) < 3f);
            };
            runs.does = (r, t) => { if (r.Feet.y > r.from.y - 1f) r.at = t; else if (t - r.at > 6f) { r.at = t; Put(r, r.from, r.facing); } };
            var byElephant = One("elephant, standing", T.ElephantSpot(3) + V(-5f, .05f, 1.5f), Vector3.right, 12f, 3f);
            Vector3 spot = T.ElephantSpot(1) + V(-5.5f, .05f, 1f);
            var aboutElephant = One("elephant, running", spot, Vector3.right, 12f, 9f);
            aboutElephant.command = (r, t) =>
            {
                float a = r.step * 1.257f;
                Vector3 to = spot + V(Mathf.Cos(a) * 2.6f, 0f, Mathf.Sin(a) * 3f) - r.Feet;
                to.y = 0f;
                if (to.magnitude < .6f) r.step++;
                return Go(to.normalized, false, false);
            };
            // Dropped in over whichever pouch has just opened, once it is out of the last one.
            var roo = new Runner { name = "kangaroos", from = T.RooHome(1) + V(0f, 3f, 0f), facing = Vector3.forward };
            roo.does = (r, t) =>
            {
                if (t - r.at < 7.5f && r.at > 0f) return;
                foreach (var k in placed.GetComponentsInChildren<PouchKangaroo>())
                {
                    float u = T.RooPhase(k.Index, ObstacleClock.Now);
                    if (u < T.RooOpen + .15f || u > T.RooOpen + .5f) continue;
                    k.PouchAt(k.Clock, out var at, out var turn);
                    r.at = t;
                    r.driver.Teleport(k.transform.parent.TransformPoint(at) + Vector3.up * .35f, k.transform.parent.rotation * turn);
                    return;
                }
            };
            var orangRight = One("orangutan, right palm", Vector3.zero, Vector3.forward, 6f);
            var orangWrong = One("orangutan, wrong palm", Vector3.zero, Vector3.forward, 6f);
            var tiger = One("tigers", T.P(T.LineB[0], 31f, .05f), Vector3.forward, 5f, 1.5f);
            var giraffe = One("giraffe", T.GirTopAt(0, .3f) + Vector3.up * .1f, T.GirTurn(0) * Vector3.forward, 4f);
            var pool = One("pool", V(1f, T.L2 + 3f, 81f), Vector3.forward, 5f, 1.5f);
            var pond = One("pond", V(7.3f, T.L2 + 3f, 98f), Vector3.forward, 5f, 1.5f);

            // (thrown and dropped at 10 m/s: a lost snapshot there is this much)
            roo.loose = pool.loose = pond.loose = .12f;

            return new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Early_1-7_RoyalMenagerie.prefab", frameName = RoyalMenagerieBuilder.FrameName, seconds = 45f,
                runners = new List<Runner> { crab, stands, runs, byElephant, aboutElephant, roo, orangRight, orangWrong, tiger, giraffe, pool, pond },
                water = on => RoyalMenagerieWater.RunUnseen = on,
                // 12-28 (RoyalMenagerieSound): what each PC times by itself - the air, an animal's idle breath and chewing, a drawn foot, a pawn's own weight
                soundOwn = n => ownSounds.Any(n.Contains),
                // (the ring a crocodile locks on moves 2 m in the lock's first moments, the sound with it; a paw at the hill's very foot is grass to one PC, stone to the other)
                soundApart = 2.5f, soundName = n => n.StartsWith("RmTigerPaw") ? "RmTigerPaw" : n,
                // a crocodile in the water and as it starts up (its jaws close .64 s after); a hand's square at rest, or as the hand is out from under it, has nothing to see or touch
                only = m => m is BridgeCrocodile c && (c.Doing != BridgeCrocodile.Does.Idle || c.Clock - c.MergedAt < c.MergeFor + .3) && c.PathTime(c.Clock) < T.CrocLockH + .3f ? .25f : m is OrangutanHand h && (!h.Moving(ObstacleClock.Now) || h.Into(ObstacleClock.Now) >= T.HandOut(h.Way)) ? float.NaN : 0f,
                // (a crocodile sets off at 130 degrees a second: 6 are .05 s)
                turnMay = m => m is BridgeCrocodile ? 6f : 4f,
                ready = s =>
                {
                    var hands = s.GetComponentInChildren<OrangutanHands>();
                    orangRight.from = T.PalmHome(0, hands.RightOf(0)) + Vector3.up * .1f;
                    orangWrong.from = T.PalmHome(1, 1 - hands.RightOf(1)) + Vector3.up * .1f;
                    orangRight.facing = T.OrangTurn(0) * Vector3.back;
                    orangWrong.facing = T.OrangTurn(1) * Vector3.back;
                },
                watch = s =>
                {
                    var list = new List<Watch>();
                    foreach (var c in s.GetComponentsInChildren<BeachCrab>().OrderBy(c => c.Index))
                        list.Add(new Watch { name = "crab " + c.Index, state = () => c.Does + (c.Held != null ? " held" : ""), grip = () => c.GripAt(c.Clock), holds = () => c.Held != null });
                    foreach (var c in s.GetComponentsInChildren<BridgeCrocodile>().OrderBy(c => c.Index))
                        list.Add(new Watch { name = "crocodile " + c.Index, state = () => c.Doing + (c.Judged && c.Caught ? " caught" : ""), grip = () => c.GripAt(c.Clock), holds = () => c.Held != null });
                    foreach (var e in s.GetComponentsInChildren<HuntingElephant>().OrderBy(e => e.Index))
                        list.Add(new Watch { name = "elephant " + e.Index, state = () => e.Doing + (e.Doing == HuntingElephant.Does.Hold && e.Missed ? " (nobody)" : ""), grip = () => e.ClosedAt, holds = () => e.Caught != null });
                    foreach (var k in s.GetComponentsInChildren<PouchKangaroo>().OrderBy(k => k.Index))
                        list.Add(new Watch { name = "kangaroo " + k.Index, state = () => k.Rider == null ? "-" : "somebody in" });
                    var hands = s.GetComponentInChildren<OrangutanHands>();
                    for (int o = 0; hands.Body(o) != null; o++)
                    {
                        int n = o;
                        list.Add(new Watch { name = "orangutan " + n, state = () => hands.Body(n).Doing + " " + hands.Body(n).Serving + (hands.Shown(n) ? " shown" : "") });
                        if (n + 1 >= hands.Count / 2) break;
                    }
                    return list;
                },
                judged = s => new Dictionary<string, int>
                {
                    ["crabs carried (steps)"] = s.GetComponentsInChildren<BeachCrab>().Sum(c => c.Carried),
                    ["crocodiles threw"] = s.GetComponentsInChildren<BridgeCrocodile>().Sum(c => c.Thrown),
                    ["elephants carried"] = s.GetComponentsInChildren<HuntingElephant>().Sum(c => c.Carried),
                    ["tigers knocked"] = s.GetComponentsInChildren<MeatLineTiger>().Sum(c => c.Knocked),
                    ["orangutans delivered"] = s.GetComponentsInChildren<OrangutanHand>().Sum(c => c.Delivered),
                },
                pictures = s => new Dictionary<string, float>
                {
                    ["splashes"] = s.GetComponentsInChildren<GardenSplashPool>().Sum(p => p.Splashes),
                    ["pawns into the water"] = s.GetComponentsInChildren<RoyalMenagerieWater>().Sum(w => w.Bursts),
                    ["their splashes together (strength)"] = s.GetComponentsInChildren<RoyalMenagerieWater>().Sum(w => w.BurstStrength),
                    ["kangaroos took someone"] = s.GetComponentsInChildren<PouchKangaroo>().Sum(k => k.Carried),
                    ["crocodiles' misses"] = s.GetComponentsInChildren<BridgeCrocodile>().Sum(c => c.Misses),
                    ["elephants' catches"] = s.GetComponentsInChildren<HuntingElephant>().Sum(c => c.Catches),
                    ["elephants' misses"] = s.GetComponentsInChildren<HuntingElephant>().Sum(c => c.Misses),
                    ["crabs' catches"] = s.GetComponentsInChildren<BeachCrab>().Sum(c => c.Catches),
                },
                alike = (key, host, client) => Mathf.Abs(client[key] - host[key]) <= (key.StartsWith("their") ? Mathf.Max(2f, host[key] * .15f) : key.StartsWith("pawns") ? Mathf.Max(2f, host[key] * .15f) : key.StartsWith("splashes") ? 1f : 0f),
                takeovers = new[] { 6f, 13.3f, 21.8f, 30.6f, 39.1f },
                stuck = s =>
                {
                    foreach (var c in s.GetComponentsInChildren<BeachCrab>()) if (c.Held != null && c.Clock - c.DoesAt > 15.0) return "crab " + c.Index + " never lets go";
                    foreach (var c in s.GetComponentsInChildren<BridgeCrocodile>()) if (c.Held != null && c.Clock - c.Since > 12.0) return "crocodile " + c.Index + " never lets go";
                    foreach (var c in s.GetComponentsInChildren<HuntingElephant>()) if (c.Caught != null && c.Clock - c.Since > 12.0) return "elephant " + c.Index + " never lets go";
                    return null;
                },
            };
        }
    }
}
