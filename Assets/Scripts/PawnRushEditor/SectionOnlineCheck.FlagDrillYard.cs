using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using FDY = ChessFight.PawnRush.FlagDrillYardBuilder;
using DT = ChessFight.PawnRush.FlagDrillYardTimes;

namespace ChessFight.PawnRush.Editor
{
    // 1-3 the flag drill yard (R1080): two pawns in the drill blocks' way, two on a halyard's line as it snaps taut, one in the
    // colour guards' gap as it closes, one standing on a canting crossbar and one walking on another, one put into each arch of the
    // stand's first row (the honour arch pushes on whoever loiters, the inspection holds and sends back) and one walking the rows
    // by their honour arches. The map has no sound of its own.
    public static partial class SectionOnlineCheck
    {
        static Plan FlagDrillYard()
        {
            Action<Runner, float> Again(float every) => (r, t) =>
            {
                if (t - r.at < every) return;
                r.at = t;
                Put(r, r.from, r.facing);
            };
            Runner One(string name, Vector3 from, Vector3 facing, float every) => new Runner { name = name, from = from, facing = facing, does = Again(every) };

            var south = One("drill block, south lane", V(5f, .05f, DT.LanesZ[0]), Vector3.forward, 9f);
            var middle = One("drill block, middle lane", V(-8f, .05f, DT.LanesZ[1]), Vector3.forward, 9.5f);

            var rope = One("halyard, middle aisle", V(0f, .05f, FDY.MastZ[0]), Vector3.forward, 6f);
            var rope2 = One("halyard, west aisle", V(-9f, .05f, FDY.MastZ[2]), Vector3.forward, 6.5f);
            // In the third row's gap once the guards stand aside: pushed north as they close it.
            var gap = new Runner { name = "guards' gap", from = V(DT.ColourX, FDY.GalY(DT.GuardRowsZ[2] + 2.2f) + .05f, DT.GuardRowsZ[2] + 2.2f), facing = Vector3.back };
            gap.does = (r, t) =>
            {
                float open = DT.GuardOpen(2, ObstacleClock.Now, out long round);
                if (open < 1f || r.step == (int)(round & 0xffff)) return;
                r.step = (int)(round & 0xffff);
                Put(r, V(DT.ColourX, FDY.GalY(DT.GuardRowsZ[2]) + .05f, DT.GuardRowsZ[2]), Vector3.back);
            };
            var stands = One("crossbar, standing", V((DT.BarX0[0] + DT.BarX1[0]) * .5f - .9f, FDY.BridgeY + .05f, FDY.BridgeMastZ + 1.2f), Vector3.right, 8f);
            var walks = One("crossbar, walking", V((DT.BarX0[2] + DT.BarX1[2]) * .5f - 1.4f, FDY.BridgeY + .05f, FDY.BridgeMastZ - 1.1f), Vector3.right, 7f);
            walks.command = (r, t) => Go(((int)(t / .7f) & 1) == 0 ? Vector3.right : Vector3.left);
            float row = DT.ArchRowsZ[0];
            var west = One("arch, west", V(DT.ArchX[0], FDY.StandY + .05f, row), Vector3.forward, 9f);
            var east = One("arch, east", V(DT.ArchX[1], FDY.StandY + .05f, row), Vector3.forward, 9f);

            SabreArches arches = null;
            // From the strip before the third row, by its honour arch, then the fourth's ... ; back to the start every 14 s.
            var honour = One("by the honour arches", V(0f, FDY.StandY + .05f, DT.ArchRowsZ[2] - 1.5f), Vector3.forward, 14f);
            honour.command = (r, t) =>
            {
                if (arches == null) return Go(Vector3.zero);
                var at = r.Hips;
                int next = Array.FindIndex(DT.ArchRowsZ, z => z + DT.RowD * .5f + .2f > at.z);
                if (next < 0) return Go(Vector3.zero);
                float x = DT.ArchX[arches.HonourLane(next)], z0 = DT.ArchRowsZ[next] - DT.RowD * .5f - .7f;
                if (Mathf.Abs(at.x - x) > .25f && at.z < z0 + .6f) return Go(V(x - at.x, 0f, Mathf.Clamp(z0 - at.z, -1f, 1f)));
                return Go(V((x - at.x) * .5f, 0f, 1f));
            };

            return Jointed(new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Early_1-3_FlagDrillYard.prefab", seconds = 60f,
                runners = new List<Runner> { south, middle, rope, rope2, gap, stands, walks, west, east, honour },
                watch = s =>
                {
                    var list = new List<Watch>();
                    Vector3 In(Vector3 world) => frame.InverseTransformPoint(world);
                    arches = s.GetComponentInChildren<SabreArches>(true);
                    var all = s.GetComponentsInChildren<Collider>(true);
                    string Shut(Collider[] of) => string.Concat(of.Select(c => c.enabled ? "1" : "0"));
                    var fences = all.Where(c => c.name.StartsWith("FDY halyard fence")).ToArray();
                    list.Add(new Watch { name = "halyards, which are taut", state = () => Shut(fences) });
                    var flags = s.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("FDY flag 1.") || t.name.StartsWith("FDY flag 3.")).ToArray();
                    foreach (var f in flags) list.Add(new Watch { name = "a halyard's flag", state = () => "", holds = () => true, grip = () => In(f.position) });
                    var instructor = s.GetComponentInChildren<DrillInstructor>(true);
                    var signal = instructor.GetComponentsInChildren<Transform>(true).First(t => t.name == "FDY instructor's red flag");
                    list.Add(new Watch { name = "the instructor's flags", state = () => signal.localPosition.y > 1.4f ? "red" : "white" });
                    // Each colour party by its own number: the pictures are handed on from one to the next every 8 s.
                    var parties = s.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("FDY colour party")).ToArray();
                    double door = FDY.TowerRampZ - DT.ColourStartZ;
                    for (long j = DT.LatestColour(Began) - 2; j <= DT.LatestColour(Began) + 8; j++)
                    {
                        long party = j;
                        Transform Of() { long i = DT.LatestColour(ObstacleClock.Now + door / DT.ColourPace) - party; return i >= 0 && i < parties.Length && parties[i].gameObject.activeSelf ? parties[i] : null; }
                        list.Add(new Watch { name = "colour party " + (list.Count + 1), state = () => Of() != null ? "out" : "in", holds = () => Of() != null, grip = () => Of() != null ? In(Of().position) : Vector3.zero });
                    }
                    for (int r = 0; r < DT.ArchRowsZ.Length; r++)
                        for (int lane = 0; lane < 2; lane++)
                        {
                            string name = " " + (r + 1) + "." + (lane + 1);
                            var front = all.First(c => c.name == "FDY arch front gate" + name); var back = all.First(c => c.name == "FDY arch back gate" + name);
                            var blades = Enumerable.Range((r * 2 + lane) * 4, 4).Select(i => arches.Blades[i]).ToArray();
                            list.Add(new Watch
                            {
                                name = "sabre arch" + name,
                                state = () => (front.enabled ? "front crossed" : "front open") + ", " + (back.enabled ? "back crossed" : "back open"),
                            });
                            list.Add(new Watch { name = "sabre arch" + name + ", its blades", state = () => string.Concat(blades.Select(b => Mathf.Abs(Mathf.DeltaAngle(0f, b.localEulerAngles.z)) > 40f ? "/" : "-")) });
                        }
                    return list;
                },
                judged = s => new Dictionary<string, int>
                {
                    ["knocked by a drill block"] = s.GetComponentsInChildren<DrillBlock>(true).Sum(b => b.Knocks), ["tripped by a halyard"] = s.GetComponentInChildren<Halyards>(true).Trips,
                    ["pushed by the guards"] = s.GetComponentsInChildren<RowGuard>(true).Sum(g => g.Pushes), ["thrown by a crossbar"] = s.GetComponentsInChildren<CantingBar>(true).Sum(b => b.Throws),
                    ["sliding on a crossbar"] = s.GetComponentsInChildren<CantingBar>(true).Sum(b => b.Slides), ["held by an inspection"] = arches.Held, ["sent back by one"] = arches.LetOuts, ["pushed on by an honour arch"] = arches.Ushers,
                },
                takeovers = new[] { 7f, 22f, 39.5f },
            });
        }
    }
}
