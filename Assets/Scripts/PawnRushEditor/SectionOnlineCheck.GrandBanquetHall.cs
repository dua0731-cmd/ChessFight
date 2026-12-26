using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;

namespace ChessFight.PawnRush.Editor
{
    // 2-4 the grand banquet hall: a pawn on a waiter's tray and one on his plate stack, one on the cloth as it is pulled and one on a
    // plate, one that rides a cloche lift up and down and one that walks out of the other at the dais, one on a queen's shoulders
    // (every other time by her collar), one thrown from drum to drum to the buffet, one up the chocolate and one that stands idle on
    // it, one on each rank's loose chandelier in turn and one on each rank's fast one.
    public static partial class SectionOnlineCheck
    {
        static Plan GrandBanquetHall()
        {
            BanquetWaiter[] waiters = null; ClocheLift[] lifts = null; WaltzCouple[] couples = null; LaunchPad[] drums = null;
            TableclothTrick trick = null; LooseChandeliers loose = null;
            Vector3 In(Vector3 world) => frame.InverseTransformPoint(world);

            // Waits where it began; once `every` seconds have gone and `where` says the device is there, it is put on it.
            Runner Aboard(string name, Vector3 wait, Vector3 facing, float every, Func<Runner, Vector3?> where) => new Runner
            {
                name = name, from = wait, facing = facing, at = -99f,
                does = (r, t) =>
                {
                    if (t - r.at < every || !(where(r) is Vector3 at)) return;
                    r.at = t;
                    r.step = 1;
                    Put(r, at, r.facing);
                },
            };
            CharacterCommand Hold(Runner r, float t, Vector3 way) => HoldOn(r, t, way, way.sqrMagnitude > 0f ? way : Vector3.forward);

            Vector3? Waiter(float x, float y) => waiters.Select(w => In(w.transform.position)).Where(p => p.z > 4.6f && p.z < 5.6f).Select(p => (Vector3?)V(x, y, p.z)).FirstOrDefault();
            var tray = Aboard("waiter's tray", V(25f, B.TrayY + .05f, 6f), Vector3.forward, 14f, r => Waiter(B.TrayX - 1.15f, B.TrayY + .06f));
            var stack = Aboard("waiter's stack", V(25f, B.TrayY + .05f, 9f), Vector3.forward, 14f, r => Waiter(B.TrayX, B.StackTop + .06f));
            var cloth = Aboard("cloth", V(23f, B.TableY + .06f, 31f), Vector3.back, 8f, r => trick.Phase(ObstacleClock.Now) < 2.5f ? V(23f, B.TableY + .06f, 31f) : (Vector3?)null);
            var plate = new Runner { name = "plate", from = V(B.RunnerX, B.TableY + .2f, B.PlateZ[2]), facing = Vector3.back };
            ClocheLift Platter(int i) => lifts.Where(l => l.Which == ClocheLift.Part.Platter).OrderBy(l => l.transform.position.x).ElementAt(i);
            bool Boards(int i) { var l = Platter(i); float u = l.CycleAt(ObstacleClock.Now); return u < l.BoardEnds - 1.5f; }
            var up = Aboard("cloche lift", V(B.ClocheX[0], B.TableY + .06f, 50.6f), Vector3.forward, 1000f, r => Boards(0) ? V(B.ClocheX[0], B.PlatterTop + .06f, B.ClocheZ) : (Vector3?)null);
            var walks = Aboard("cloche lift, out at the dais", V(B.ClocheX[1], B.TableY + .06f, 50.6f), Vector3.forward, 14f, r => Boards(1) ? V(B.ClocheX[1], B.PlatterTop + .06f, B.ClocheZ) : (Vector3?)null);
            walks.command = (r, t) => r.Feet.y > B.DaisY - .2f && r.Feet.z < 58.5f ? Go(Vector3.forward) : default;
            int rides = 0;
            // onto the shoulders of the queen that stands still in front of the dais; every other time a hand on her collar
            var queen = Aboard("queen's shoulders", V(BanquetWaltz.BoardX, B.DaisY + .05f, 58f), Vector3.back, 13f, r =>
            {
                foreach (var c in couples)
                {
                    var q = c.Queen(ObstacleClock.Now);
                    if (Vector2.Distance(q, BanquetWaltz.Queen(0, 0.0)) < .15f) { rides++; return V(q.x, BanquetWaltz.Shoulder + .06f, q.y + BanquetPropShapes.CollarR + .3f); }
                }
                return null;
            });
            queen.command = (r, t) => r.step > 0 && rides % 2 == 0 && t - r.at < 9f ? HoldOn(r, t, Vector3.zero, Vector3.back) : default;
            var drum = Aboard("kettledrums", V(-21.7f, B.RostrumY + .05f, B.DrumNZ + 4.5f), Vector3.back, 9f, r => drums[0].SecondsToFire > 1f ? V(B.DrumNX, B.DrumNY + .06f, B.DrumNZ) : (Vector3?)null);
            var climbs = Aboard("up the chocolate", V(B.Fountain.x, B.BowlTop + .05f, B.Fountain.y + B.TierR[0] + .5f), Vector3.back, 15f, r => r.from);
            climbs.command = (r, t) => Hold(r, t, Vector3.back);
            var idle = Aboard("idle on the chocolate", V(B.Fountain.x, B.TierTop[0] + .06f, B.Fountain.y - B.TierR[0] + .55f), Vector3.back, 6f, r => r.from);

            // A rope at the south end of its swing: taken from where one stands there (the loft, a candle beam, the great chandelier:
            // 0.55 m under the rope's end), over the middle in a quarter of its period.
            Vector3? OnRope(RopeLine rope, int k)
            {
                var top = rope == null ? default : In(rope.transform.position);
                if (rope == null || !rope.enabled || In(rope.Point(rope.Length, ObstacleClock.Now)).z > top.z - rope.Length * .62f) return null;
                return V(top.x, B.RopeLow[k] - .5f, top.z - B.RopeEnd(k) - .22f);   // (his hands right by its end: nearer than the end of the rope before it)
            }
            int next = 0, held = 0;
            var falls = Aboard("loose chandelier", V(B.LinesX[0], B.LoftY + .05f, 4.4f), Vector3.forward, 6.5f, r =>
            {
                if (next >= loose.Ranks || !(OnRope(loose.Loose(next), next) is Vector3 at)) return null;
                next++;
                return at;
            });
            falls.command = (r, t) =>
            {
                if (r.step == 1 && t - r.at > .4f) { r.step = 2; Log("      " + r.name + " at " + F(t) + " s: in his hands " + (r.pawn.GetType().GetProperty("HeldRope").GetValue(r.pawn) is RopeLine rope ? rope.name + " at " + F(In(rope.transform.position)) : "nothing")); }
                return t - r.at < 6f && r.step > 0 ? Hold(r, t, Vector3.zero) : default;
            };
            var holds = Aboard("fast chandelier", V(B.LinesX[1], B.LoftY + .05f, 4.4f), Vector3.forward, 6.5f, r =>
            {
                if (!(OnRope(loose.Fast(held % loose.Ranks), held % loose.Ranks) is Vector3 at)) return null;
                held++;
                return at;
            });
            holds.command = falls.command;

            // Each PC's own: a flame's waver and the way's arrows flowing over the carpets (Time.time: they show the way and tell no
            // moment), the gowns' voices (they go with this PC's ear) and where a voice that is still stood last (its sounds are compared).
            var looks = new Looks(k => k.Contains("flame") || k.Contains("Flame") || k.Contains("Waltz couple spot") || k.Contains("BH way arrow") || k.Contains("way chevron") || k.Contains("/Banquet sound "));
            return new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Mid_2-4_GrandBanquetHall.prefab", seconds = 60f,
                runners = new List<Runner> { tray, stack, cloth, plate, up, walks, queen, drum, climbs, idle, falls, holds },
                watch = s =>
                {
                    waiters = s.GetComponentsInChildren<BanquetWaiter>(); lifts = s.GetComponentsInChildren<ClocheLift>(); couples = s.GetComponentsInChildren<WaltzCouple>();
                    drums = s.GetComponentsInChildren<LaunchPad>().Where(d => d.name.StartsWith("BH timpano")).OrderByDescending(d => d.transform.position.z).ToArray();
                    trick = s.GetComponentInChildren<TableclothTrick>(); loose = s.GetComponentInChildren<LooseChandeliers>();
                    hallLast.Clear();
                    var list = new List<Watch>();
                    for (int i = 0; i < loose.Ranks; i++)
                    {
                        int k = i;
                        Vector3 End(RopeLine rope) => In(rope.Point(rope.Length, ObstacleClock.Now));
                        // (its place from a tenth of a second into the fall on: it swings through its middle at 7 m/s as the winch lets go, so
                        // a frame or two late - the word on its way, or lost once - is 12 to 26 cm until it hangs straight)
                        list.Add(new Watch { name = "chandeliers of rank " + k, state = () => (loose.Fallen(k) ? "fallen" : "up") + (loose.Proven(k) ? ", the other proven" : ""), grip = () => End(loose.Loose(k)), holds = () => loose.Fallen(k) && loose.Depth(k) > .05f });
                        foreach (var rope in new[] { loose.Loose(k), loose.Fast(k) })
                        {
                            var lights = rope.GetComponentInChildren<ChandelierRideLights>(true);
                            if (lights != null) list.Add(new Watch { name = rope.name + ", its lights", state = () => (lights.Out ? "out" : lights.Ridden ? "ridden" : "-") + (lights.Proven ? " proven" : "") });
                        }
                    }
                    var picture = ((Transform)Kept(trick, "cloth")).GetComponentsInChildren<Renderer>(true)[0];
                    list.Add(new Watch { name = "tablecloth", state = () => picture.enabled ? picture.sharedMaterial.name : "gone" });
                    foreach (var lamp in s.GetComponentsInChildren<ClockLamp>(true))
                    {
                        var r = lamp.GetComponentInChildren<Renderer>(true);
                        if (r != null) list.Add(new Watch { name = "lamp " + lamp.transform.parent.name, state = () => r.sharedMaterial.name });
                    }
                    return list;
                },
                eachFrame = (s, t) =>
                {
                    HallMore("shaken off a chandelier", loose, CountOf(Kept(loose, "shaken")));
                    looks.Look(s);
                },
                judged = s => new Dictionary<string, int> { ["shaken off a chandelier"] = hallCounts.TryGetValue("shaken off a chandelier", out int had) ? had : 0 },
                pictures = s => { looks.Report(); return new Dictionary<string, float>(); },
                takeovers = new[] { 3.9f, 11.3f, 21f, 34.6f },
                stuck = s =>
                {
                    for (int k = 0; k < loose.Ranks; k++) if (loose.Fallen(k) && Mathf.Abs(loose.Depth(k) - loose.Sink(k)) > .01f) return "the fallen chandelier of rank " + k + " hangs half way";
                    return null;
                },
            };
        }
    }
}
