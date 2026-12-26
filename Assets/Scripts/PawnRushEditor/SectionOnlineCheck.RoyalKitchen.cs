using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalKitchenBuilder;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush.Editor
{
    // 2-5 the royal kitchen: a pawn in the dry plates' way and one in the wet plates' place, one through the turning drums, one before a
    // brush and one leaning on a cradle roller, one on the pump's ring (thrown at the top), one wedged on a chopper and one grazed by
    // another, one tipped into the stock pot with its board, one in a tossing pan, one on the loose roasts (each turns twice in the run)
    // and one on the good roasts' ends, then into the ash pit, the burners and the smoke.
    public static partial class SectionOnlineCheck
    {
        static Plan RoyalKitchen()
        {
            PlateRacks racks = null; PumpHandle pump = null; LooseRoasts roasts = null;
            DrumBrush[] brushes = null; ChopperKnife[] knives = null; CarryBoard[] boards = null; FlipPan[] pans = null;
            double Clock() => ObstacleClock.Now;
            float In(double from, double cycle) => (float)T.Mod(Clock() - from, cycle);
            Vector3? If(bool now, Vector3 at) => now ? at : (Vector3?)null;

            float gapX = T.GapX[0], plate = T.Plate * .5f;
            var rolledOver = PutAgain("in the dry plates' way", V(-33f, B.TierY[1] + .05f, 13.4f), Vector3.back, 5.5f,
                r => If(In(0, T.RackCycle) is float u && u > 4.5f && u < 5.5f, V(gapX, B.TierY[1] + .05f, T.RackZ[0] + 1.1f)));
            var pushed = PutAgain("in the wet plates' place", V(-31f, B.TierY[0] + .05f, 9f), Vector3.forward, 5.5f,
                r => If(In(0, T.RackCycle) is float u && u > 1.4f && u < 2.4f, V(gapX, B.TierY[0] + .05f, T.RackZ[0] - plate)));

            // Jumping in at the first mouth and over every gap, held to the drums' middle.
            CharacterCommand Middle(Runner r, float north, bool jump = false) => Go(V(Mathf.Clamp((T.DrumX - r.Feet.x) * 1.5f, -1f, 1f), 0f, north), false, jump);
            var through = new Runner { name = "through the drums", from = V(T.DrumX, .05f, 22.4f), facing = Vector3.forward };
            through.command = (r, t) => { float z = r.Feet.z - T.DrumZ0 + 1.2f; return Middle(r, 1f, z > 0f && z % (T.DrumL + T.DrumGap) < .9f); };
            through.does = (r, t) => { if (r.Feet.z > 54.6f || t - r.at > 22f) { r.at = t; Put(r, r.from, r.facing); } };
            var brushed = PutAgain("before a brush", V(-33.2f, .05f, 55.9f), Vector3.forward, 9f,
                r => If(In(Array.IndexOf(T.BrushOrder, 1) * T.BrushSlot, T.BrushCycle) is float u && u > 8.2f && u < 9f, V(T.DrumX, T.DrumFloor + .05f, T.GapZ(1) - 1.2f)));
            brushed.command = (r, t) => r.step > 0 && t - r.at < 3f ? Middle(r, 0f) : default;
            var leans = new Runner { name = "leaning on a roller", from = V(-33.4f, .05f, T.DrumStart(2) + T.DrumL * .5f), facing = Vector3.right, command = (r, t) => Go(V(.6f, 0f, 0f)) };

            // Under the ring as it stands low, its hands put on it by their own Attach (a pawn that is set down there does not
            // reach it in time by itself): held by the joint a hand makes, let go or thrown as any other.
            void TakeRing(Runner r)
            {
                var ring = pump.GetComponentsInChildren<GrabOnlySurface>(true)[0].GetComponentInChildren<Collider>();
                object own = r.pawn.GetType().GetProperty("P").GetValue(r.pawn);
                foreach (string side in new[] { "handL", "handR" })
                {
                    object hand = Kept(r.pawn, side);
                    var palm = (Vector3)hand.GetType().GetProperty("Center").GetValue(hand);
                    hand.GetType().GetMethod("Attach", Every).Invoke(hand, new object[] { ring, ring.ClosestPoint(palm), own });
                }
            }
            var hangs = PutAgain("on the pump's ring", V(-29f, .05f, 56.4f), Vector3.forward, 4f, r =>
            {
                float u = In(0, T.PumpCycle), low = T.PumpLift + T.PumpTop + T.PumpDown;
                if (u < low || u > low + .5f) return null;
                return frame.InverseTransformPoint(pump.Ring.position) + V(0f, -1f, -.4f);
            });
            hangs.command = (r, t) =>
            {
                if (r.step == 1 && t - r.at > .1f) { r.step = 2; TakeRing(r); }
                return r.step > 0 && t - r.at < 3.4f ? HoldOn(r, t, Vector3.zero, Vector3.forward) : default;
            };

            // On the board lane under a knife that waits high: right under its next stroke, and half a metre west of it.
            Vector3? Under(int knife, float off) =>
                If(In(T.ChopAt[knife], T.ChopCycle) is float u && u > T.ChopBusy + .6f && u < T.ChopBusy + 1.1f, V(T.ChopX0[knife] + off, B.TableY + .05f, B.LaneZ));
            var wedged = PutAgain("wedged on a knife", V(-14f, B.TableY + .05f, 63.6f), Vector3.right, 7f, r => Under(1, 0f));
            var grazed = PutAgain("grazed by a knife", V(-1.5f, B.TableY + .05f, 63.6f), Vector3.right, 7f, r => Under(2, -.5f));

            var rides = PutAgain("on a carried board", V(19.5f, B.TableY + .05f, 63.1f), Vector3.right, 11f,
                r => If(T.Board(0, Clock(), out _, out _) == 0 && In(T.BoardAt[0], T.BoardCycle) < 1.2f, V(T.BoardX - .4f, B.TableY + T.BoardThick + .05f, T.BoardZ[0])));
            var tossed = PutAgain("in a pan", V(36f, B.HobY + .05f, 74.4f), Vector3.forward, 4.5f,
                r => If(T.PanUntilWarn(0, Clock()) is float u && u > .2f && u < .8f, V(T.PanX + .4f, B.HobY + .15f, T.PanZ[0])));

            int turn = -1;
            var onLoose = PutAgain("on the loose roasts", V(34f, B.MantleY + .05f, 102.6f), Vector3.left, 5f, r =>
            {
                int g = ++turn % 3;       // (three racks round and round: each roast turns again, its count's oddness back)
                return V(T.RoastX(g), T.RoastTop + .05f, T.RoastLaneZ[roasts.LooseLane(g)]);
            });
            int next = -1;
            var falls = PutAgain("on the good roasts, then into the pits", V(36f, B.MantleY + .05f, 101f), Vector3.left, 4.5f, r =>
            {
                switch (++next % 5)
                {
                    case 0: return V(T.RoastX(3) - T.RoastL * .5f + .75f, T.RoastTop + .05f, T.RoastLaneZ[1 - roasts.LooseLane(3)]);
                    case 1: return V(31f, B.PitY + 5f, 70f);                          // the ash pit
                    case 2: return V(45f, B.HobY + 2f, 84f);                          // the burners
                    case 3: return V(T.RoastGapX0[1] - 1f, T.SmokeTop + .6f, 102f);   // the smoke over the hearth's fire
                    default: return V(T.RoastX(4) - T.RoastL * .5f + .75f, T.RoastTop + .05f, T.RoastLaneZ[1 - roasts.LooseLane(4)]);
                }
            });

            var looks = new Looks(k => k.Contains("RK way chevron"));   // (the arrows that show the way flow by each PC's own time)
            // (the host leaves in the middle of a wedged ride too: the blade has just caught it, and as it is carried up)
            int caught = 0; bool goes = true; string rode = null, lost = null;
            string Pinned() => string.Join(", ", knives.Select((k, i) => (((System.Collections.ICollection)Kept(k, "pins")).Count, i)).Where(p => p.Count > 0).Select(p => "knife " + (p.i + 1) + " holds " + p.Count));
            Plan plan = null;
            return plan = new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Mid_2-5_RoyalKitchen.prefab", frameName = B.KitchenName, seconds = 60f,
                runners = new List<Runner> { rolledOver, pushed, through, brushed, leans, hangs, wedged, grazed, rides, tossed, onLoose, falls },
                watch = s =>
                {
                    racks = s.GetComponentInChildren<PlateRacks>(); pump = s.GetComponentInChildren<PumpHandle>(); roasts = s.GetComponentInChildren<LooseRoasts>();
                    brushes = s.GetComponentsInChildren<DrumBrush>(); knives = s.GetComponentsInChildren<ChopperKnife>();
                    boards = s.GetComponentsInChildren<CarryBoard>(); pans = s.GetComponentsInChildren<FlipPan>();
                    var handfuls = (Collider[])Kept(racks, "handfuls"); var meat = (Collider[])Kept(roasts, "meat");
                    var list = new List<Watch> { new Watch { name = "the plates in the racks", state = () => new string(handfuls.Select(c => c.enabled ? '#' : '.').ToArray()) } };
                    for (int g = 0; g < roasts.Gaps; g++)
                        for (int l = 0; l < 2; l++)
                        {
                            int gap = g, lane = l;
                            // (its turns by oddness: all that is sent, and all that is drawn - whole turns look alike)
                            list.Add(new Watch
                            {
                                name = "roast " + (g + 1) + (l == 0 ? " front" : " back"),
                                state = () => (roasts.Swung(gap, lane) ? "turned " + (roasts.Turns(gap, lane) & 1) : "still") + (roasts.Crossed(gap, lane) ? " crossed" : "") + (meat[gap * 2 + lane].enabled ? "" : " away"),
                            });
                        }
                    return list;
                },
                eachFrame = (s, t) =>
                {
                    looks.Look(s);
                    int n = knives.Sum(k => k.Wedged);
                    if (ObstacleClock.Authority && n > caught && plan.takeovers.Length < 7 && t > 5f) plan.takeovers = plan.takeovers.Append(t + (plan.takeovers.Length == 5 ? 1.2f : .3f)).ToArray();
                    caught = n;
                },
                stuck = s => lost,
                taken = s =>
                {
                    // (and the pawn nearest to a blade: how far across it, along it, and its hips over the blade's edge)
                    string p = Pinned(), near = "nobody by a blade", on = null; float best = 1.5f;
                    foreach (var k in knives)
                        foreach (var r in new[] { wedged, grazed })
                        {
                            var blade = k.Blade(Clock());
                            Vector3 l = r.Hips - V(blade.x, B.TableY + blade.y, B.LaneZ);
                            if (l.magnitude < best) { best = l.magnitude; near = r.name + " by knife " + (k.Index + 1) + " " + F(In(T.ChopAt[k.Index], T.ChopCycle)) + " s into its cycle: " + F(l.x) + " across, " + F(l.z) + " along, " + F(l.y) + " over the edge"; }
                            // (its hips at the blade while it carries, and off the board: it rides, and is to ride on with the new host)
                            if (Mathf.Abs(l.x) < T.ChopPin && Mathf.Abs(l.z) < T.ChopBlade * .5f && Mathf.Abs(l.y) < .6f && r.Hips.y > B.TableY + .45f && In(T.ChopAt[k.Index], T.ChopCycle) < T.ChopBusy + .15f * T.ChopPause) on = r.name + " on knife " + (k.Index + 1);
                        }
                    if (goes) { rode = on; lost = null; }
                    else if (rode != null && p == "") lost = rode + " as the host went, and not held any more";
                    goes = !goes;
                    return (p == "" ? "no pawn on a knife" : p) + "; " + near;
                },
                judged = s => new Dictionary<string, int>
                {
                    ["the dry plates"] = racks.Rolls, ["the wet plates"] = racks.Pushes, ["the brushes"] = brushes.Sum(b => b.Hits), ["the pump"] = pump.Thrown,
                    ["the knives' grazes"] = knives.Sum(k => k.Hits), ["the knives' catches"] = knives.Sum(k => k.Wedged), ["shaken off"] = knives.Sum(k => k.ShakenOff),
                    ["the boards"] = boards.Sum(b => b.Tipped), ["the pans"] = pans.Sum(p => p.Tossed), ["the roasts"] = roasts.Swings,
                },
                pictures = s => { looks.Report(); return new Dictionary<string, float>(); },
                takeovers = new[] { 4.6f, 12.2f, 19f, 21.3f },
            };
        }
    }
}
