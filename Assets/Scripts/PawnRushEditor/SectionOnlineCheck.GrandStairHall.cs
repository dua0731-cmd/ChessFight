using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using H = ChessFight.PawnRush.GrandStairHallBuilder;

namespace ChessFight.PawnRush.Editor
{
    // 2-1 the grand stair hall: a pawn in two of the rolling lanes, one under the falling chandeliers, one in the hammers' swings in
    // turn, one hopping on a bobbing stone and landing on a still one, one on the jump pad, one in a fan's wind, one under a falling
    // knight, one that steps on the false glass row by row and one that hops on a true one, one in the guard knights' ways in turn,
    // one in the clock gate.
    public static partial class SectionOnlineCheck
    {
        static readonly Dictionary<string, int> hallCounts = new Dictionary<string, int>();
        static readonly Dictionary<Component, float> hallLast = new Dictionary<Component, float>();
        static float hallRolling;
        static bool hallListens;

        // What an imported obstacle keeps to itself: how many it struck this time round, or when it last struck someone.
        static object Kept(object of, string field) => of.GetType().GetField(field, Every).GetValue(of);
        static int CountOf(object kept) => (int)kept.GetType().GetProperty("Count").GetValue(kept);
        static float LastOf(object kept) { float last = 0f; foreach (var v in ((IDictionary)kept).Values) last = Mathf.Max(last, (float)v); return last; }
        static void HallAdd(string what, int n) { hallCounts.TryGetValue(what, out int had); hallCounts[what] = had + n; }
        static void HallMore(string what, Component of, int now) { hallLast.TryGetValue(of, out float was); if (now > was) HallAdd(what, now - (int)was); hallLast[of] = now; }
        static void HallNew(string what, Component of, float last) { hallLast.TryGetValue(of, out float was); if (last > was) HallAdd(what, 1); hallLast[of] = last; }

        // One of what a spawner has out just now (its `live`: by serial number), by its number's last digit: the next one with that
        // digit comes long after this one is gone.
        static object HallLive(Component spawner, int slot, int slots)
        {
            foreach (DictionaryEntry e in (IDictionary)Kept(spawner, "live")) if ((long)e.Key % slots == slot) return e.Value;
            return null;
        }

        // One pawn for several devices: every `every` seconds it goes on to the next of them (a snapshot carries 12 pawns,
        // RagdollWire.MaxPawns: a 13th would not be sent at all).
        static Runner Turns(string name, float every, params (Vector3 at, Vector3 facing)[] places)
        {
            int now = 0;
            return new Runner
            {
                name = name, from = places[0].at, facing = places[0].facing,
                does = (r, t) =>
                {
                    if (t - r.at < every) return;
                    now = (now + 1) % places.Length;
                    (r.from, r.facing) = places[now];
                    r.at = t; r.step = 0;
                    Put(r, r.from, r.facing);
                },
            };
        }

        static Plan GrandStairHall()
        {
            Action<Runner, float> Again(float every) => (r, t) => { if (t - r.at >= every) { r.at = t; r.step = 0; Put(r, r.from, r.facing); } };
            Runner One(string name, Vector3 from, Vector3 facing, float every) => new Runner { name = name, from = from, facing = facing, does = Again(every) };
            Vector3 On(float phi, float y, float outwards = 0f) => H.HallPolar(phi, H.SpiralRadius(phi) + outwards, y);
            Func<Runner, float, CharacterCommand> Hop(float every) => (r, t) =>
            {
                int n = Mathf.FloorToInt(t / every);
                bool jump = n != r.step;
                r.step = n;
                return Go(Vector3.zero, false, jump);
            };
            Vector3 Stone(int n) => On(372f + (n - .5f) * 8.5f, 10f + 1.5f * (n - .5f) / 8f);
            Vector3 Glass(int row, bool left) => V(left ? -1.5f : 1.5f, 16.3f, 101.95f + 2.85f * row);

            var roll1 = One("lane 3, on the flat", V(2f, 4.05f, 33f), Vector3.forward, 7f);
            var roll2 = One("lane 1, on the stair", V(-6f, 6.4f, 44f), Vector3.forward, 7f);
            roll2.command = (r, t) => Go(Vector3.forward);
            var under = One("under the chandeliers", V(-7.7f, 8.05f, 57f), Vector3.forward, 6f);
            var hammers = Turns("the hammers", 6f, (H.HallPolar(322f, 26f, 8.75f), H.SpiralHeading(322f)), (H.HallPolar(350f, 26f, 9.5f), H.SpiralHeading(350f)));
            var floating = Turns("the floating stones", 7f, (Stone(2) + Vector3.up * .8f, H.SpiralHeading(384.75f)), (Stone(5) + Vector3.up * 1.6f, H.SpiralHeading(410.25f)));
            floating.command = Hop(2.5f);
            var pad = One("jump pad", On(476f, 13f), H.SpiralHeading(476f), 6f);
            var wind = One("wind", On(594f, 14.3f, -.4f), H.SpiralHeading(594f), 7f);
            // Up the last stair past both of them, again and again, running: its shock looks for cover along a line that ends 1 m over
            // the feet, and the top of an upright pawn's head is there (1.017 m), so one that stands is never pushed (the shock's log).
            var piece = One("falling knights", On(648f, 15.02f), H.SpiralHeading(648f), 1000f);
            float Phi(Runner r) => 360f + Mathf.Repeat(Mathf.Atan2(r.Feet.x - H.Hub.x, r.Feet.z - H.Hub.y) * Mathf.Rad2Deg, 360f);
            piece.command = (r, t) =>
            {
                var way = On(Phi(r) + 5f, r.Feet.y) - r.Feet;
                return Go(way.normalized, true);
            };
            piece.does = (r, t) => { if (Phi(r) > 706f || r.Feet.y < 13.5f || t - r.at > 9f) { r.at = t; Put(r, r.from, r.facing); } };
            int row = 0;
            GuessBridge stones() => placed.GetComponentInChildren<GuessBridge>();
            var wrong = new Runner { name = "false glass", facing = Vector3.forward };
            wrong.does = (r, t) =>
            {
                if (t - r.at < 4.5f) return;
                r.at = t;
                row = (row + 1) % 7;
                r.from = Glass(row, !stones().LeftHolds(row));
                Put(r, r.from, r.facing);
            };
            var true1 = One("true glass", Vector3.zero, Vector3.forward, 13f);
            true1.command = Hop(3f);
            var guards = Turns("the guard knights", 6f, (V(-3.3f, 16.05f, 124f), Vector3.back), (V(.5f, 16.05f, 126.3f), Vector3.back));
            var gate = One("clock gate", V(-1f, 16.05f, 128.3f), Vector3.forward, 9f);

            if (!hallListens)
            {
                hallListens = true;
                RollingSpawner.Hit += (_, what) => HallAdd("rolls", 1);
                ChandelierRain.Hit += (_, what) => HallAdd("chandeliers", 1);
            }

            ObstacleImpact[] impacts = null; ObstacleSurface[] pads = null; FallingChessPiece[] pieces = null; KnightCavalryCharge[] knights = null; AirVent[] vents = null;
            RollingSpawner lanes = null; ChandelierRain rain = null;
            // What the spawner makes over and over is in the watches, by serial number; a fan's rotor turns on its own PC's time (its
            // vent's gusts and the speed it turns at are the clock's): a blade's place in the round means nothing.
            var looks = new Looks(k => k.Contains("Rolling lanes") || k.Contains("RoyalFan_Rotor"));
            // The default listener goes by the runners' places, and Turns changes them: the client's would listen elsewhere.
            var ears = new[] { roll1, roll2, under, hammers, floating, pad, wind, piece, guards, gate }.Select(r => r.from).Append(Glass(1, true)).Append(Glass(5, false)).Select(at => at + Vector3.up * 2f).ToArray();
            return new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Mid_2-1_GrandStairHall.prefab", seconds = 60f,
                runners = new List<Runner> { roll1, roll2, under, hammers, floating, pad, wind, piece, wrong, true1, guards, gate },
                ready = s =>
                {
                    wrong.from = Glass(0, !stones().LeftHolds(0));
                    true1.from = Glass(2, stones().LeftHolds(2));
                },
                ear = t => ears[(int)(Math.Max(0.0, t) / EarStay) % ears.Length],
                watch = s =>
                {
                    // the round's start, the same on both as in a match: the rolls and the chandeliers count from it
                    var round = s.GetComponent<PawnRushSection>();
                    round.Configure(round.Slot, round.Seed, round.TeamSize, Began);
                    impacts = s.GetComponentsInChildren<ObstacleImpact>(true); pads = s.GetComponentsInChildren<ObstacleSurface>(true);
                    pieces = s.GetComponentsInChildren<FallingChessPiece>(true); knights = s.GetComponentsInChildren<KnightCavalryCharge>(true); vents = s.GetComponentsInChildren<AirVent>(true);
                    lanes = s.GetComponentInChildren<RollingSpawner>(true); rain = s.GetComponentInChildren<ChandelierRain>(true);
                    hallLast.Clear();
                    var list = new List<Watch>();
                    Vector3 In(Vector3 world) => frame.InverseTransformPoint(world);
                    // the rolls: 7.8 s each, 1.2 s apart at least; the drops: 2.9 s each, 0.5 s apart at least
                    for (int k = 0; k < 8; k++)
                    {
                        int slot = k;
                        Transform Rolls() => HallLive(lanes, slot, 8) is object item ? ((Rigidbody)Kept(item, "body")).transform : null;
                        list.Add(new Watch { name = "rolls, every 8th from " + slot, state = () => Rolls() is Transform b ? b.name + Mathf.RoundToInt(In(b.position).x) : "-", grip = () => Rolls() is Transform b ? In(b.position) : Vector3.zero, holds = () => Rolls() != null });
                        list.Add(new Watch { name = "rolls' pictures, every 8th from " + slot, state = () => "", grip = () => HallLive(lanes, slot, 8) is object item ? In(((Transform)Kept(item, "picture")).position) : Vector3.zero, holds = () => Rolls() != null });
                        GameObject Drop() => HallLive(rain, slot, 8) is object view ? (GameObject)Kept(view, "chandelier") : null;
                        list.Add(new Watch { name = "chandeliers, every 8th from " + slot, state = () => Drop() is GameObject c ? F(In(c.transform.parent.position)) : "-", grip = () => Drop() is GameObject c ? In(c.transform.position) : Vector3.zero, holds = () => Drop() is GameObject c && c.activeInHierarchy });
                        list.Add(new Watch { name = "a shard of them, every 8th from " + slot, state = () => "", grip = () => HallLive(rain, slot, 8) is object view ? In(((Transform[])Kept(view, "pieces"))[1].position) : Vector3.zero, holds = () => HallLive(rain, slot, 8) is object view && (bool)Kept(view, "scattered") });
                    }
                    foreach (var p in pieces)
                        list.Add(new Watch { name = p.transform.name, state = () => p.CycleTime < p.warningSeconds ? "warns" : p.CycleTime < p.warningSeconds + p.fallSeconds ? "falls" : p.piece.gameObject.activeSelf ? "lies" : "-", grip = () => In(p.piece.position), holds = () => p.piece.gameObject.activeInHierarchy });
                    foreach (var v in vents) list.Add(new Watch { name = v.transform.parent.name + "/" + v.name, state = () => v.State.ToString() });
                    foreach (var n in knights) list.Add(new Watch { name = n.name, state = () => n.State + (n.Visual.gameObject.activeSelf ? "" : " unseen") });
                    var glass = s.GetComponentInChildren<GuessBridge>();
                    list.Add(new Watch { name = "glass stones", state = () => string.Concat(Enumerable.Range(0, glass.Rows).Select(i => (glass.LeftAt(i).GetComponent<Collider>().enabled ? "o" : "x") + (glass.RightAt(i).GetComponent<Collider>().enabled ? "o" : "x"))) });
                    foreach (var f in s.GetComponentsInChildren<FloatingPadFx>())
                    {
                        var model = f.transform.Find("Pad model");
                        float rest = model.localPosition.y;
                        list.Add(new Watch { name = f.name + ", its dip", state = () => f.transform.TransformVector(Vector3.up * (model.localPosition.y - rest)).y < -.03f ? "down" : "-" });
                    }
                    foreach (var j in s.GetComponentsInChildren<JumpPadFx>())
                    {
                        Renderer Of(string field) => (Renderer)Kept(j, field);
                        list.Add(new Watch { name = "jump pad, its burst", state = () => Of("shockRenderer") is Renderer r && r.enabled ? "burst" : "-" });
                        list.Add(new Watch { name = "jump pad, the landing", late = .5, state = () => Of("footprintRenderer") is Renderer r && r.enabled ? "lands" : "-", grip = () => In(((Transform)Kept(j, "landing")).position), holds = () => Of("footprintRenderer") is Renderer r && r.enabled });
                    }
                    return list;
                },
                eachFrame = (s, t) =>
                {
                    foreach (var i in impacts) if (i.pendulum != null) HallNew("hammers", i, LastOf(Kept(i, "hitTimes")));
                    foreach (var p in pads) HallNew("jump pad", p, LastOf(Kept(p, "lastLaunch")));
                    foreach (var p in pieces)
                    {
                        HallMore("falling knights", p, CountOf(Kept(p, "struck")));
                        // what stands between it and who is near, once at each shock
                        float into = p.CycleTime - p.warningSeconds - p.fallSeconds;
                        if (!ObstacleClock.Authority || into < .5f || into > .5f + 1.5f / 60f || t > 60f) continue;
                        foreach (var r in runners)
                        {
                            Vector3 from = p.transform.position + Vector3.up, to = r.one.LaunchFrom + Vector3.up;
                            if (Vector3.Distance(from, to) > p.shockRadius) continue;
                            bool cover = Physics.Linecast(from, to, out var what, 1, QueryTriggerInteraction.Ignore);
                            Log("      a knight's shock at " + F(t) + " s: " + r.name + " " + F(Vector3.Distance(from, to)) + " m away, " + (cover ? "behind " + what.collider.name + (what.collider.transform.IsChildOf(r.go.transform) ? " (its own)" : "") : "open") + "; struck so far " + CountOf(Kept(p, "struck")));
                        }
                    }
                    foreach (var n in knights) HallMore("guard knights", n, n.HitsThisCycle);
                    foreach (var v in vents) if (CountOf(Kept(v, "visited")) > 0) HallAdd("steps in the wind", 1);
                    foreach (DictionaryEntry e in (IDictionary)Kept(lanes, "live"))
                        if (Kept(e.Value, "rollLoop") is AudioSource a && a != null && a.isPlaying) hallRolling += a.volume / 60f;
                    looks.Look(s);
                },
                judged = s => new[] { "rolls", "chandeliers", "hammers", "jump pad", "falling knights", "guard knights", "steps in the wind" }.ToDictionary(n => n, n => hallCounts.TryGetValue(n, out int had) ? had : 0),
                pictures = s => { looks.Report(); return new Dictionary<string, float> { ["the rolls' rumble (loudness x s)"] = hallRolling }; },
                alike = (key, host, client) => Mathf.Abs(client[key] - host[key]) <= Mathf.Max(.5f, host[key] * .05f),
                // At the edge of the stair's runner (z 14) the last step sounds on the carpet or on the stone by where that PC's frame finds
                // the roll, 6 cm this way or that: two clips for one step, at the same moment and place. One name for both.
                // What a spawner makes over and over is numbered as each PC made it: known by its kind alone. The rolls' rumbles, one voice
                // to a roll, are in the pictures.
                soundName = n => !n.StartsWith("[") && n.Contains("Rolling lanes/") ? null : n == "HallRollCarpetStepRunner" ? "HallRollCarpetStep" : Regex.Replace(n, " #[0-9]+", ""),
                takeovers = new[] { 6.9f, 12.9f, 24.2f, 41f },
                stuck = s =>
                {
                    var open = (float[])Kept(s.GetComponentInChildren<GuessBridge>(), "brokenAt");
                    for (int i = 0; i < open.Length; i++) if (!float.IsNegativeInfinity(open[i]) && Time.time - open[i] > 15.5f) return "glass square " + i + " never closes";
                    return null;
                },
            };
        }
    }
}
