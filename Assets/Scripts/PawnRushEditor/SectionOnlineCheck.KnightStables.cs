using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using KS = ChessFight.PawnRush.KnightStablesBuilder;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush.Editor
{
    // 1-4 the knight stables (R1072): a pawn in the way of a stall horse, one where the bales of the hay stair are thrown back, one
    // the hands' broom sweeps down a hatch into the hay, one on each training knight (one of them strays and shakes its rider off),
    // one where a training knight lands, one before a forge chimney (swept down the roof), one climbing the tack wall, one on each
    // knight of a bucking row (the calm one and the other), one dropped into the ditch's water.
    public static partial class SectionOnlineCheck
    {
        static int stableHits;

        static bool strawTold;

        static void OnStraw(Vector3 at, float speed) =>
            Log("      straw on " + (ObstacleClock.Authority ? "the host" : "the client") + " at " + F(ObstacleClock.Now - Began) + " s, " + F(frame.InverseTransformPoint(at)) + ", " + F(speed) + " m/s");

        static Plan KnightStables()
        {
            if (!strawTold) { strawTold = true; KnightStablesHayHeap.Fell += OnStraw; }
            Action<Runner, float> Again(float every, float first = 0f) => (r, t) =>
            {
                if (t - r.at < every + (r.step == 0 ? first : 0f)) return;
                r.at = t; r.step = 1;
                Put(r, r.from, r.facing);
            };
            Runner One(string name, Vector3 from, Vector3 facing, float every) => new Runner { name = name, from = from, facing = facing, does = Again(every) };

            var horse = One("stall horse", V(T.NeckX[0], .05f, 11.2f), Vector3.forward, 7f);
            var bale = One("thrown bale", V(-35f, T.BaleH + .05f, KS.Pile1Z + T.BaleD * .5f), Vector3.forward, 15f);
            var broom = One("broom", V(-35f, KS.LoftY + .05f, T.HatchZ[0] - T.HatchL * .5f - .8f), Vector3.back, 9f);
            var riders = new List<Runner>();
            for (int k = 0; k < 3; k++)
            {
                // (on its top behind its neck; put back only while the knight is at home: else it stands where the knight comes down)
                var r = One("training knight " + (k + 1), V(T.PadNorth[k].x, KS.KnTop + .05f, T.PadNorth[k].y + .85f), Vector3.back, 13f + k);
                r.at = k * .7f;
                riders.Add(r);
            }
            var under = One("under a landing", V(T.PadSouth[1].x + .4f, .05f, T.PadSouth[1].y + .9f), Vector3.back, 8f);
            var sparks = One("chimney", V(35f, KS.RoofY + .05f, T.ChimneyZ[1]), Vector3.left, 8f);
            var tack = One("tack wall", V((KS.CatX0 + KS.CatX1) * .5f, KS.RoofY + .05f, KS.TowerZ0 - .75f), Vector3.forward, 9f);   // (on the catwalk: beside it is the roof's slope)
            // (up to the second strap, and it hangs there: a climber who goes straight up is over the top before one is lifted)
            tack.command = (r, t) => { var c = r.Feet.y < KS.RoofY + 1.1f ? Go(Vector3.forward) : new CharacterCommand { Aim = frame.TransformDirection(Vector3.forward) }; c.Grab = true; return c; };

            Runner Saddle(string name, int lane) => One(name, V(T.RowsX[1], KS.TowerY + KS.KnFloorH + KS.KnBackH + .1f, T.LanesZ[lane]), Vector3.left, 10f);
            var south = Saddle("saddle, south", 0);
            var north = Saddle("saddle, north", 1);
            var ditch = One("ditch", V(-20f, 1.6f, 50f), Vector3.right, 7f);


            return Jointed(new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Early_1-4_KnightStables.prefab", seconds = 60f,
                runners = new List<Runner> { horse, bale, broom, riders[0], riders[1], riders[2], under, sparks, tack, south, north, ditch },
                watch = s =>
                {
                    var list = new List<Watch>();
                    Vector3 In(Vector3 world) => frame.InverseTransformPoint(world);
                    var round = s.GetComponent<PawnRushSection>();
                    round.Configure(round.Slot, round.Seed, round.TeamSize, Began);   // the round's start, the same on both (the horn counts from it)
                    foreach (var n in s.GetComponentsInChildren<StallNeck>(true))
                    {
                        n.Struck += _ => stableHits++;
                        list.Add(new Watch
                        {
                            name = "stall horse " + (n.Index + 1), holds = () => true,
                            state = () => { float o = T.Neck(n.Index, n.Clock(ObstacleClock.Now)); return o < 0f ? "snorts" : o > .001f ? "out" : "in"; },
                            grip = () => n.Rig != null ? In(n.Rig.transform.position) : In(n.transform.position),
                        });
                    }
                    var piles = s.GetComponentInChildren<HayPiles>(true);
                    piles.Struck += _ => stableHits++;
                    list.Add(new Watch { name = "hay stair", state = () => string.Join("", Enumerable.Range(0, piles.Columns).Select(k => piles.State(k / T.HayLoose, k % T.HayLoose, ObstacleClock.Now))) });
                    var hay = piles.GetComponentsInChildren<Collider>(true).Where(c => c.name.Contains(" column ")).ToArray();
                    list.Add(new Watch { name = "hay stair, what holds", state = () => string.Concat(hay.Select(c => c.enabled ? "1" : "0")) });
                    var hatches = s.GetComponentInChildren<HayHatches>(true);
                    hatches.Pushed += _ => stableHits++;
                    var lids = hatches.GetComponentsInChildren<Collider>(true).Where(c => c.name.StartsWith("KS hatch lid floor")).ToArray();
                    list.Add(new Watch { name = "hatches", state = () => string.Concat(lids.Select(c => c.enabled ? "1" : "0")), holds = () => true, grip = () => In(hatches.Broom(0).position) });
                    foreach (var k in s.GetComponentsInChildren<TrainingKnight>(true))
                    {
                        k.Stomped += _ => stableHits++;
                        list.Add(new Watch
                        {
                            name = "training knight " + (k.Index + 1) + ", its ride", holds = () => true,
                            state = () => k.Phase(0.0) + (k.Phase(0.0) == 0 ? "" : " to " + k.Spot), grip = () => In(k.transform.position + Vector3.up * KS.KnTop),
                        });
                        list.Add(new Watch { name = "training knight " + (k.Index + 1) + ", its flag", state = () => "", holds = () => true, grip = () => In(k.FlagPole(true).position) });
                    }
                    var chimneys = s.GetComponentInChildren<ForgeChimneys>(true);
                    list.Add(new Watch { name = "chimneys", state = () => string.Concat(Enumerable.Range(0, chimneys.Count).Select(i => chimneys.State(i, ObstacleClock.Now))) });
                    var wall = s.GetComponentInChildren<TackWall>(true);
                    var straps = wall.GetComponentsInChildren<Collider>(true).Where(c => c.name.StartsWith("KS harness")).ToArray();
                    list.Add(new Watch { name = "tack wall, what holds", state = () => string.Concat(straps.Select(c => c.enabled ? "1" : "0")) });
                    var rows = s.GetComponentInChildren<BuckingKnights>(true);
                    for (int row = 0; row < rows.Rows; row++)
                    {
                        int at = row;
                        list.Add(new Watch { name = "bucking row " + (at + 1), state = () => rows.CalmLane(at) + (rows.Upset(at) ? " upset" : "") + (rows.Proven(at) ? " crossed" : "") });
                        if (row != 1) continue;
                        for (int lane = 0; lane < 2; lane++)
                        {
                            var fig = rows.Figure(at * 2 + lane);
                            list.Add(new Watch { name = "bucking row 2 " + (lane == 0 ? "south" : "north") + ", its rump", state = () => "", holds = () => true, grip = () => In(fig.TransformPoint(-KS.KnLength, KS.KnBackH, 0f)) });
                        }
                    }
                    return list;
                },
                judged = s =>
                {
                    var knights = s.GetComponentsInChildren<TrainingKnight>(true);
                    return new Dictionary<string, int>
                    {
                        ["knocked, pushed or stomped"] = stableHits, ["rides"] = knights.Sum(k => k.Rides), ["strays"] = knights.Sum(k => k.StrayRides), ["shaken off"] = knights.Sum(k => k.Shakes),
                        ["thrown by a bucking knight"] = s.GetComponentInChildren<BuckingKnights>(true).Throws, ["let go by the tack wall"] = s.GetComponentInChildren<TackWall>(true).Drops,
                    };
                },
                pictures = s =>
                {
                    var heap = s.GetComponentInChildren<KnightStablesHayHeap>(true); var fx = s.GetComponentInChildren<KnightStablesFx>(true); var pool = s.GetComponentInChildren<GardenSplashPool>(true);
                    return new Dictionary<string, float>
                    {
                        ["straw thrown up in a heap"] = heap != null ? heap.Throws : 0, ["struck by a gust of sparks"] = fx != null ? fx.Struck : 0, ["splashes in the ditch"] = pool != null ? pool.Splashes : 0,
                        ["how fast the last fell in (m/s)"] = pool != null ? -pool.LastVelocity.y : 0f,
                    };
                },
                alike = (key, host, client) => Mathf.Abs(client[key] - host[key]) <= (key.StartsWith("how fast") ? host[key] * .1f : 0f),
                takeovers = new[] { 6.5f, 24f, 41f },
            });
        }
    }
}
