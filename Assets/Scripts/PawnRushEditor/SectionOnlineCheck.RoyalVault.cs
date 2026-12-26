using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush.Editor
{
    // The royal vault (R725 .. R1003): two pawns the guards shoot at, one in a gem's swing, one riding a bridge coin, one under a
    // hammer, one before a drawer of the climb face, one in a roof drawer's way, one in the wind, one on the scales and one that
    // changes its pan, one in the rolls' way on the ramp, one in the door's and one on the board's tiles.
    public static partial class SectionOnlineCheck
    {
        static Counts vaultGiven;
        static void VaultHit(ICharacterDriver who, Component by, Vector3 push, float down)
        {
            if (vaultGiven == null || by == null || placed == null || !by.transform.IsChildOf(placed.transform)) return;
            string n = by.name;
            vaultGiven.Add(n.StartsWith("RV gem") ? "gems" : n.StartsWith("RV hammer") ? "hammers" : n.StartsWith("RV roof drawer") ? "roof drawers" : n.StartsWith("RV vault door") ? "the door" : n.StartsWith("RV board tile") ? "tiles" : "others");
        }

        static Plan RoyalVault()
        {
            var counts = new Counts(); vaultGiven = counts;
            VaultGuards guards = null; VaultScales scales = null; VaultWindJet[] winds = null; VaultDrawerPunch[] punches = null;
            int late = 0;
            // How far each gun of the client's is from the host's in the first .2 s after a guard's new mind, which the Watch below leaves
            // out: said once, not checked.
            var guns = new List<(double clock, Vector3[] at, double[] since)>(); float early = 0f; string earlySaid = ""; int earlyFrames = 0, earlyWide = 0; bool said = false;
            void Guns(float t)
            {
                double now = ObstacleClock.Now;
                var at = Enumerable.Range(0, R.GuardCount).Select(g => frame.InverseTransformPoint(guards.Aim(g).position + guards.Aim(g).forward)).ToArray();
                if (ObstacleClock.Authority)
                {
                    if (said) return;
                    if (guns.Count > 0 && now < guns[guns.Count - 1].clock) guns.Clear();
                    guns.Add((now, at, Enumerable.Range(0, R.GuardCount).Select(g => guards.State(g).Since).ToArray()));
                    return;
                }
                if (said || guns.Count < 2 || now < guns[0].clock + 1.5) return;
                int n = guns.FindIndex(one => one.clock >= now);
                if (n <= 0) return;
                var a = guns[n - 1]; var b = guns[n];
                float u = (float)((now - a.clock) / (b.clock - a.clock));
                for (int g = 0; g < R.GuardCount; g++)
                {
                    if (now - b.since[g] > .2 || now < b.since[g]) continue;
                    float off = Vector3.Distance(at[g], Vector3.Lerp(a.at[g], b.at[g], u));
                    earlyFrames++; if (off > .1f) earlyWide++;
                    if (off > early) { early = off; earlySaid = "guard " + (g + 1) + " at " + F(t) + " s"; }
                }
            }

            Vector3 Up(double x, double y, double z) => V((float)x, (float)y + .08f, (float)z);
            Runner At(string who, float every, Func<float, Vector3> where) => new Runner
            {
                name = who, from = where(0f),
                does = (r, t) => { if (r.step != 0 && t - r.at < every) return; r.step = 1; r.at = t; r.from = where(t); Put(r, r.from, r.facing); },
            };
            // (a guard looks away for 2 s from who has just come, then aims for 1.65 s)
            var shot = At("before the west guard", 7f, _ => Up(-R.TowerLaneX, R.TowerTop(1), R.TowerZ(1)));
            var shot2 = At("before the east guard", 8.3f, _ => Up(R.TowerLaneX, R.TowerTop(2), R.TowerZ(2)));
            // (one pawn for two: a snapshot carries no more than 12 pawns) On the coin; then over the gap between two stacks, as one that
            // hops it, just before the gem comes over the lane.
            var gem = At("in a gem's swing and on a bridge coin", 3.7f, _ => Up(1.2, R.Gallery, R.BridgeCoinZ(1)));
            gem.does = (r, t) =>
            {
                double now = ObstacleClock.Now, lane = -R.TowerLaneX;
                if (r.step == 0 || r.step == 2 && t - r.at > 2.5f) { r.step = 1; r.at = t; Put(r, r.from, r.facing); }
                else if (r.step == 1 && t - r.at > 3.7f && Math.Abs(R.GemX(0, now + .12) - lane) < .3 && Math.Abs(R.GemX(0, now) - lane) > .6)
                { r.step = 2; r.at = t; Put(r, Up(lane, R.TowerTop(R.GemRow[0] + 1), R.GemPivotZ(0)), r.facing); }
            };
            var hammer = At("under a hammer", 5.1f, _ => Up(.6, R.Gallery, R.HammerAxleZ[0] + .9));
            var peeled = At("before a face drawer", 60f, _ => Up(R.ClimbFileX(2), R.ClimbCellY0(2), R.ClimbFaceFrontZ - .3));
            // put there as its drawer is about to come out: whichever cell of the second and third rows is next
            peeled.does = (r, t) =>
            {
                if (r.step != 0 && t - r.at < 1.5f) return;
                double now = ObstacleClock.Now;
                for (int row = 1; row <= 3; row++)
                    for (int f = 0; f < R.ClimbFiles; f++)
                        if (R.ClimbCellPunchIn(f, row, now) < .06 && !R.ClimbCellPunching(f, row, now))
                        { r.step = 1; r.at = t; r.from = Up(R.ClimbFileX(f), R.ClimbCellY0(row), R.ClimbFaceFrontZ - .3); Put(r, r.from, r.facing); return; }
            };
            var swept = At("in a roof drawer's way", 4.3f, _ => Up(R.RoofWalkX, R.Roof, R.DrawerZ[1]));
            var blown = At("in the wind", 3.9f, _ => Up(R.RoofWalkX, R.Roof, (R.WindZ0(0) + R.WindZ1(0)) / 2));
            Vector3 Pan(int column, int row) => V(R.ScalePanCentreX(column), R.ScalePanTop(column, row, scales != null ? scales.Roll : 0f, scales != null ? scales.Pitch : 0f) + .08f, R.ScalePanCentreZ(row));
            var weighs = At("on the scales", 60f, _ => Pan(1, -1));
            var weighs2 = At("changes its pan", 5.5f, t => (int)(t / 5.5f) % 2 == 0 ? Pan(1, 1) : Pan(-1, 1));
            // (asked for once before the section stands there)
            var rolled = At("in the rolls' way", 4.7f, _ => placed == null ? Vector3.zero : Floor(V((float)R.RampRollLaneX[1], (float)R.Finale, (float)(R.RampZ0 + R.RampZ1) / 2f), 3f));
            var door = At("in the door's way", 5.3f, _ => Up(1.6, R.Finale, R.DoorWallZ0 - 1.2));
            var tile = At("on the board", 3.3f, t => { int k = (int)(t / 3.3f); return Up(R.BoardSquareX(2 + k * 2 % (R.BoardFiles - 2)), R.Finale, R.BoardSquareZ(3 + k % 3)); });

            // The rolls on the ramp are made as they are needed and used again, so which of them is "#2" is each side's own: they are
            // looked at by where the foremost is and by what they sound like, not by name.
            IEnumerable<Transform> Rolls(GameObject s) => s.GetComponentsInChildren<RollingSpawner>().SelectMany(w => w.GetComponentsInChildren<Rigidbody>()).Select(b => b.transform).OrderBy(p => p.position.z);
            Vector3 Front(GameObject s) { var p = Rolls(s).FirstOrDefault(); return p != null ? frame.InverseTransformPoint(p.position) : Vector3.zero; }
            bool RampSound(string n) => !n.StartsWith("[") && n.Contains(RoyalVaultBuilder.Names.RampRolls + "/");

            Plan plan = null;
            plan = new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Late_3-3_RoyalVault.prefab", seconds = 46f,
                // (a bridge coin's turn starts again from 0 in each slot, at rest and on a multiple of 45 degrees, where it looks the same:
                // R.BridgeCoinCut. How far it is turned within an eighth is a Watch of its own.)
                turnMay = m => m.name.StartsWith("RV bridge coin") ? 181f : 4f,
                soundName = n => RampSound(n) ? null : n,
                runners = new List<Runner> { shot, shot2, gem, hammer, peeled, swept, blown, weighs, weighs2, rolled, door, tile },
                ready = s =>
                {
                    rolled.from = Floor(V((float)R.RampRollLaneX[1], (float)R.Finale, (float)(R.RampZ0 + R.RampZ1) / 2f), 3f);
                    Log("      pawns " + string.Join(", ", runners.Select(r => r.name + " " + F(r.from))));
                },
                watch = s =>
                {
                    SameRound(s);
                    guards = s.GetComponentInChildren<VaultGuards>(); scales = s.GetComponentInChildren<VaultScales>();
                    winds = s.GetComponentsInChildren<VaultWindJet>(); punches = s.GetComponentsInChildren<VaultDrawerPunch>();
                    YardKit.HitGiven -= VaultHit; YardKit.HitGiven += VaultHit;
                    // a pawn hit after the shot has flown all its way
                    late = 0; var here = guards;
                    here.Struck += (g, who) => { if (ObstacleClock.Now - here.State(g).Since > R.GuardShotReach / R.GuardShotSpeed + .1) late++; };
                    var list = new List<Watch>();
                    for (int k = 0; k < R.GuardCount; k++)
                    {
                        int g = k; var aim = here.Aim(g);
                        // (the news of a guard's new mind is up to .067 s old, and its gun turns 300 degrees a second: 35 cm at the muzzle by
                        // then. Within .2 s the client's has caught up with it.)
                        list.Add(new Watch { name = "guard " + (g + 1), state = () => here.State(g).Phase.ToString(), grip = () => aim.position + aim.forward, holds = () => ObstacleClock.Now - here.State(g).Since > .2 });
                    }
                    foreach (var c in s.GetComponentsInChildren<VaultMover>().Where(m => m.name.StartsWith("RV bridge coin")))
                    {
                        // (eight times the angle: the same over a cut; 15 cm on this ring are 4 degrees of the coin)
                        var coin = c.transform;
                        list.Add(new Watch { name = "how far " + coin.name + " is turned", state = () => "", holds = () => true,
                            grip = () => { float a = coin.localEulerAngles.y * 8f * Mathf.Deg2Rad; return V(Mathf.Cos(a), 0f, Mathf.Sin(a)) * .28f; } });
                    }
                    list.Add(new Watch { name = "the rolls on the ramp", grip = () => Front(s), holds = () => { float z = Front(s).z; return z > R.RampRollDrainZ + 1.5 && z < R.RampRollHoleZ - .5; },
                        state = () => string.Join(" ", Rolls(s).Select(p => (p.name.Contains("coin") ? "coin" : "bar") + string.Concat(p.GetComponentsInChildren<AudioSource>().Where(a => a.loop && a.isPlaying).Select(a => ":" + a.clip.name)))) });
                    return list;
                },
                eachFrame = (s, t) =>
                {
                    Guns(t);
                    counts.Of(s);
                    // (the host leaves with a guard's aim locked too: its shot is let off by the new one)
                    if (ObstacleClock.Authority && t > 6f && plan.takeovers.Length == 5 && Enumerable.Range(0, R.GuardCount).Any(g => guards.State(g).Phase == R.GuardPhase.Lock && ObstacleClock.Now - guards.State(g).Since > .2))
                        plan.takeovers = plan.takeovers.Append(t).ToArray();
                    for (int g = 0; g < R.GuardCount; g++) if (counts.Turned("guard " + g, guards.State(g).Phase) && guards.State(g).Phase == R.GuardPhase.Reload) counts.Add("shots");
                },
                judged = s =>
                {
                    if (!said && earlyFrames > 0) { said = true; Log("      the guns in the first .2 s after a guard's new mind (" + F(earlyFrames / 60f) + " s in all): " + F(early * 100f) + " cm at most (" + earlySaid + "), over 10 cm for " + F(earlyWide / 60f) + " s"); }
                    counts.Of(s);
                    return new Dictionary<string, int>
                    {
                        ["guards hit"] = Enumerable.Range(0, R.GuardCount).Sum(g => guards.Hits(g)), ["gems"] = (int)counts["gems"], ["hammers"] = (int)counts["hammers"], ["face drawers"] = punches.Sum(p => p.Punched),
                        ["roof drawers"] = (int)counts["roof drawers"], ["the wind"] = winds.Sum(w => w.Carried), ["the door"] = (int)counts["the door"], ["tiles"] = (int)counts["tiles"],
                    };
                },
                pictures = s => { counts.Of(s); return new Dictionary<string, float> { ["shots of the guards"] = counts["shots"] }; },
                alike = (key, host, client) => Mathf.Abs(client[key] - host[key]) <= 1f,
                ear = at =>
                {
                    int k = (int)(at / EarStay) % 9;
                    return k == 0 ? V(0f, 3f, 26f) : k == 1 ? V(0f, 4f, 45f) : k == 2 ? V(3f, 6f, 80f) : k == 3 ? V(0f, 6.5f, 97f) : k == 4 ? V(0f, (float)R.Roof + 2f, 113f)
                         : k == 5 ? V(0f, (float)R.Terrace + 2f, (float)(R.ScaleSouthZ + R.ScaleNorthZ) / 2f) : k == 6 ? V(0f, (float)R.Finale + 1f, (float)R.RampZ0 + 4f) : k == 7 ? V(0f, (float)R.Finale + 2f, (float)R.DoorWallZ0 - 4f) : V(0f, (float)R.Finale + 2f, (float)R.BoardZ0 + 6f);
                },
                // a guard aiming, a shot in the air, just after a shot, the pans tilted, a guard loading
                takeovers = new[] { 3.3f, 4.1f, 4.6f, 13.2f, 24.7f },
                taken = s => string.Join(", ", Enumerable.Range(0, R.GuardCount).Select(g => guards.State(g).Phase + " " + guards.Shots(g))),
                stuck = s => late > 0 ? late + " hit by a shot long gone" : null,
            };
            return Jointed(plan);
        }
    }
}
