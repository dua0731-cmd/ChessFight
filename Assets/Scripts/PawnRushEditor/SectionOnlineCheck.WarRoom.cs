using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // The king's war room (R688): two pawns riding the conveyor under the turrets and the blowers (one still, one walking its deck
    // up and down), one in front of each blower, one beside a turret, two pushing the great door open, one up the north stairs'
    // speed lane out of the lower library. The listener goes round the turrets, the deck, the blowers, the door and the lower floor.
    public static partial class SectionOnlineCheck
    {
        static Plan WarRoom()
        {
            Transform deck = null;
            LibraryAirCannon[] cannons = null; LibraryRookTurret[] turrets = null; PushGate gate = null; LibraryShuttleDriver shuttle = null;
            float mostOpen = 0f; int pushing = 0;
            Vector3 Deck(float x, float z) { var p = frame.InverseTransformPoint(deck.TransformPoint(deck.GetComponent<BoxCollider>().center)); return V(p.x + x, p.y + .25f, p.z + z); }

            // on the deck wherever it is now, again if it was thrown off
            Runner Rider(string who, float x, float z, Func<Runner, float, CharacterCommand> command) => new Runner
            {
                name = who, command = command,
                does = (r, t) => { if (r.step != 0 && r.Feet.y > -2f) return; r.step = 1; r.at = t; r.from = Deck(x, z); Put(r, r.from, Vector3.forward); },
            };
            var still = Rider("rider", .3f, 2.6f, (r, t) => default);
            var walks = Rider("rider, walking", -.6f, -2.5f, (r, t) => { float z = r.Feet.z - Deck(0f, 0f).z; if (r.step == 1 && z > 3.5f) r.step = 2; else if (r.step == 2 && z < -3.5f) r.step = 1; return Go(r.step == 2 ? Vector3.back : Vector3.forward); });

            // in a blower's way, back there every 5 s (its round)
            Runner Blown(string who) => new Runner { name = who, does = (r, t) => { if (t - r.at >= 5f) { r.at = t; Put(r, r.from, r.facing); } } };
            var west = Blown("west blower"); var east = Blown("east blower");
            var beside = new Runner { name = "beside a turret", from = V(-6.9f, .1f, -14.4f), command = (r, t) => Go(Mathf.Repeat(t, 6f) < 3f ? Vector3.right : Vector3.left) };

            // a hand on the door's ring from the platform side, walking on as it gives
            Runner Pusher(string who, float x, float after) => new Runner
            {
                name = who, from = V(x, Course01v4Builder.WarRoomGoalFloor + .1f, Course01v4Builder.WarRoomExitGate - .9f),
                command = (r, t) => { var c = t < after || r.Feet.z > 28f ? default : Go(Vector3.forward); c.Grab = t >= after; return c; },
            };
            var push = Pusher("pushes the door", -.7f, 2f); var push2 = Pusher("pushes the door too", .7f, 7f);

            var way = new[] { V(-17.3f, -8f, 14.5f), V(-17.3f, 0f, 2.5f), V(-21.1f, 0f, -.8f), V(-21.1f, 0f, -16.8f), V(-15.9f, 0f, -16f), V(-8f, 0f, -17f) };
            var lane = new Runner { name = "speed lane", from = V(-16f, -7.9f, 16.2f), facing = Vector3.back };
            lane.command = (r, t) =>
            {
                while (r.step < way.Length && Vector3.ProjectOnPlane(way[r.step] - r.Feet, Vector3.up).magnitude < .9f) r.step++;
                if (r.step >= way.Length) { r.step = 0; Put(r, r.from, r.facing); return default; }
                return Go(Vector3.ProjectOnPlane(way[r.step] - r.Feet, Vector3.up).normalized, true);
            };

            return new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Final_WarRoom.prefab", seconds = 36f,
                runners = new List<Runner> { still, walks, west, east, beside, push, push2, lane },
                ready = s =>
                {
                    shuttle = s.GetComponentInChildren<LibraryShuttleDriver>();
                    still.from = Deck(.3f, 2.6f); walks.from = Deck(-.6f, -2.5f);
                    // what is before the door, from the star platform on: floor every 20 cm, and what a pawn's chest meets
                    Log("      floor before the door " + string.Join(" ", Enumerable.Range(0, 12).Select(k => F(Floor(V(-.7f, Course01v4Builder.WarRoomGoalFloor, 21.9f + .2f * k), 1.2f).y))) + "; ahead "
                        + string.Join(", ", Physics.RaycastAll(frame.TransformPoint(V(-.7f, 2f, 21.9f)), frame.forward, 3.5f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).Select(h => h.collider.name + " at z " + F(21.9f + h.distance))));
                    foreach (var r in new[] { push, push2 }) r.from = Floor(r.from, 1.2f);
                    foreach (var (r, side) in new[] { (west, -1f), (east, 1f) })
                    {
                        var c = cannons.First(k => Mathf.Sign(frame.InverseTransformPoint(k.transform.position).x) == side);
                        Vector3 at = frame.InverseTransformPoint(c.MuzzleAt), to = frame.InverseTransformDirection(c.MuzzleWay);
                        // the nearest floor in front of the muzzle, from half a metre on
                        for (float d = .6f; d < 8f; d += .3f)
                            if (Physics.Raycast(frame.TransformPoint(at + to * d + Vector3.up), Vector3.down, out var hit, 3.5f, ~0, QueryTriggerInteraction.Ignore) && hit.normal.y > .8f)
                            { r.from = frame.InverseTransformPoint(hit.point) + Vector3.up * .08f; break; }
                        r.facing = -to;
                        Log("      " + r.name + ": muzzle " + F(at) + " facing " + F(to) + ", its pawn at " + F(r.from));
                    }
                    Log("      deck " + F(Deck(0f, 0f)) + ", carriage at the clock's 0 s and 8 s " + string.Join(" and ", new[] { 0.0, 8.0 }.Select(at => shuttle.CarriageAt(at, out var p) ? F(frame.InverseTransformPoint(p)) : "?")));
                },
                watch = s =>
                {
                    pushing = 0;
                    deck = s.GetComponentsInChildren<Transform>(true).First(t => t.name == "Conveyor collision");
                    cannons = s.GetComponentsInChildren<LibraryAirCannon>(); gate = s.GetComponentInChildren<PushGate>();
                    turrets = s.GetComponentsInChildren<LibraryRookTurret>().Where(t => t.Volley).OrderBy(t => t.TurretIndex).ToArray();
                    var list = new List<Watch> { new Watch { name = "the great door", state = () => gate.Progress <= 0f ? "shut" : gate.IsOpen ? "open" : "moving" } };
                    foreach (var one in turrets)
                        list.Add(new Watch
                        {
                            name = "turret " + one.TurretIndex, state = () => one.FiresAt(ObstacleClock.Now, out _, out var to, out _, out _) ? "fires at " + F(Fifth(frame.InverseTransformPoint(to))) : "waits",
                            // which way it looks, all the time: a point a metre in front of it
                            grip = () => one.Looks, holds = () => true,
                        });
                    return list;
                },
                judged = s => new Dictionary<string, int>
                {
                    ["turrets hit"] = s.GetComponentsInChildren<LibraryRookTurret>().Sum(t => t.Hits),
                    ["blowers knocked down"] = s.GetComponentsInChildren<LibraryAirCannon>().Sum(c => c.Knocked),
                    ["pushing the door"] = pushing,
                },
                pictures = s => new Dictionary<string, float>
                {
                    ["bursts on pawns"] = s.GetComponentsInChildren<LibraryRookTurret>().Sum(t => t.Bursts),
                    ["bursts where a shot lands"] = s.GetComponentsInChildren<LibraryRookTurret>().Sum(t => t.Landings),
                    ["blasts of the blowers"] = s.GetComponentsInChildren<LibraryAirCannon>().Sum(c => c.Blasts),
                    ["the conveyor's jolts"] = s.GetComponentInChildren<LibraryShuttleDriver>().Jolts,
                },
                alike = (key, host, client) => Mathf.Abs(client[key] - host[key]) <= 1f,
                ear = at =>
                {
                    int k = (int)(at / EarStay) % 7;
                    return k == 0 ? V(-6.5f, 2.5f, -14f) : k == 1 ? V(0f, 1.8f, 0f) : k == 2 ? V(-6f, 2f, 3.5f) : k == 3 ? V(0f, 3f, 20f) : k == 4 ? V(6.5f, 2.5f, 1.6f) : k == 5 ? V(0f, -6f, 6f) : V(6.5f, 3f, 11f);
                },
                eachFrame = (s, t) => { if (t == 0f) mostOpen = 0f; if (gate != null) { mostOpen = Mathf.Max(mostOpen, gate.Progress); if (gate.Pushers > 0) pushing++; } },
                // before the door gives, a hand on it, a shot in the air, a jolt, all open
                takeovers = new[] { 1.5f, 5.2f, 9.65f, 14.3f, 27.1f },
                stuck = s => gate.Progress < mostOpen - .02f ? "the door went back from " + F(mostOpen) + " to " + F(gate.Progress) : null,
            };
        }

        // to 20 cm: two PCs' shots at the same place read the same
        static Vector3 Fifth(Vector3 v) => new Vector3(Mathf.Round(v.x * 5f) / 5f, Mathf.Round(v.y * 5f) / 5f, Mathf.Round(v.z * 5f) / 5f);
    }
}
