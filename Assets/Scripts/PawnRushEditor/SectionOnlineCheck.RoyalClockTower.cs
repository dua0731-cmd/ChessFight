using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush.Editor
{
    // 2-2 the royal clock tower: a pawn in the way of the pendulum and one that walks past it, one the winding drum carries off and one
    // that walks along all three, one shaken off the bell frame and one that hangs from it through the strike, one the shutting
    // louvres let go and one that climbs over the sill, one on each row's loose hammer in turn (past its bell, into the net) and one
    // over the good ones, one that drops into the net, one swept off the numerals.
    public static partial class SectionOnlineCheck
    {
        // Waits at `wait`; once `every` seconds have gone and `where` gives a place, it is put there. (The gallery and the kitchen too.)
        static Runner PutAgain(string name, Vector3 wait, Vector3 facing, float every, Func<Runner, Vector3?> where) => new Runner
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

        // A pawn just set down takes hold of nothing until its button has been up once, and of a wall not for half a second more
        // (RagdollPawn.ClearActions): up for its first three frames. In the air it falls 1.2 m in that half second.
        static bool Fresh(Runner r, float t) => t - r.at < .045f;

        static CharacterCommand HoldOn(Runner r, float t, Vector3 way, Vector3 face) =>
            new CharacterCommand { Move = frame.TransformDirection(way), Aim = frame.TransformDirection(face), Grab = !Fresh(r, t) };

        static Plan RoyalClockTower()
        {
            TowerPendulum lens = null; BellRing bell = null; LouvreWindow louvres = null; ChimeHammers hammers = null; MinuteHand hand = null; RopeNet net = null;
            double Clock() => ObstacleClock.Now;

            var hit = new Runner { name = "in the pendulum's way", from = V(B.CausewayX, .05f, T.PivotZ), facing = Vector3.forward };
            var past = new Runner
            {
                name = "past the pendulum", from = V(-B.CausewayX, .05f, 45f), facing = Vector3.back,
                command = (r, t) => Go(Vector3.back), does = (r, t) => { if (r.Feet.z < 27f) Put(r, r.from, r.facing); },
            };

            // Set down as its rest begins: jolted west on the ticks, then carried off east by the wind.
            float drumTop = T.DrumY + T.DrumD * .5f;
            var carried = PutAgain("carried off by a drum", V(-5f, B.DeckY + .05f, 19f), Vector3.forward, 7f,
                r => T.Mod(Clock() - T.WindAt[0], T.Wind + T.Rest) is double u && u > T.Wind && u < T.Wind + .5 ? V(T.DrumX, drumTop + .06f, T.DrumMid(0)) : (Vector3?)null);   // (it falls to the clockmakers' floor, 2.5 m under)
            var along = new Runner
            {
                name = "along the drums", from = V(T.DrumX, B.DeckY + .05f, 19.4f), facing = Vector3.forward,
                command = (r, t) => Go(V(Mathf.Clamp((T.DrumX - r.Feet.x) * 3f, -1f, 1f), 0f, .6f)),
                does = (r, t) => { if (r.Feet.z > 52f || r.Feet.y < B.DeckY - 1f && t - r.at > 5f) { r.at = t; Put(r, r.from, r.facing); } },
            };

            double SinceStrike() => T.Mod(Clock() - T.StrikeTime(0), T.Tick * T.StrikeEvery);
            int shaken = 0;
            var shakes = PutAgain("shaken off the bell frame", V(-15.3f, B.BeamY + .05f, 38.3f), Vector3.forward, 6f, r =>
                SinceStrike() is double u && u > 4.5 && u < 6.5 ? (shaken++ % 2 == 0 ? V(-14f, B.BeamY + .05f, 30.5f) : V(-5f, B.BeamY + .05f, 22f)) : (Vector3?)null);
            // On the west beam's east side, over the bell well: held through a strike, let go before the next one.
            var hangs = PutAgain("hanging from the bell frame", V(-14f, B.BeamY + .05f, 39f), Vector3.left, 14f, r =>
                SinceStrike() is double u && u > 4.0 && u < 6.0 ? V(B.FrameX0 + B.BeamW + .34f, B.BeamY + .2f, 29.5f) : (Vector3?)null);   // (it falls down the bell well after)
            hangs.command = (r, t) => r.step > 0 && t - r.at < 9f ? HoldOn(r, t, Vector3.zero, Vector3.left) : default;

            double Louvre() => T.Mod(Clock(), T.LouvreOpen + T.LouvreShut);
            // (in front of them just before they shut: a pawn set down takes no wall for half a second and is past the middle by then)
            var letGo = PutAgain("let go by the louvres", V(6.8f, B.BeamY + .05f, 20.6f), Vector3.back, 7f, r =>
                Louvre() is double u && u > T.LouvreOpen - .35 && u < T.LouvreOpen - .1 ? V(6.8f, B.BeamY + 2.2f, B.LouvreZ1 + .34f) : (Vector3?)null);
            letGo.command = (r, t) => r.step > 0 && t - r.at < 6f ? HoldOn(r, t, Vector3.zero, Vector3.back) : default;
            var over = PutAgain("over the louvres' sill", V(5.1f, B.BeamY + .05f, 20.6f), Vector3.back, 15f, r => Louvre() is double u && u > .4 && u < 1.0 ? r.from : (Vector3?)null);
            over.command = (r, t) => r.step > 0 && r.Feet.z > 17.6f ? HoldOn(r, t, Vector3.back, Vector3.back) : default;

            // Row after row: on past the loose lever's middle; with all five down, through the hole it left.
            int row = -1, good = -1;
            var loose = PutAgain("on the loose hammers", V(-1.4f, B.TopY + .05f, 22.4f), Vector3.forward, 8.5f, r =>
            {
                row++;
                int k = row % T.Rows;
                return row < T.Rows ? V(T.LeverX[hammers.LooseSide(k)], B.TopY + .05f, T.RowStart(k) + .8f) : V(T.LeverX[hammers.LooseSide(k)], B.TopY + .1f, T.RowStart(k) + 3.1f);
            });
            loose.command = (r, t) => r.step > 0 && row < T.Rows && t - r.at < 4f && r.Feet.z < T.RowStart(row % T.Rows) + 3.1f ? Go(Vector3.forward) : default;
            var crosses = PutAgain("over the good hammers", V(1.4f, B.TopY + .05f, 22.4f), Vector3.forward, 6.5f, r =>
            {
                good++;
                return V(T.LeverX[1 - hammers.LooseSide(good % T.Rows)], B.TopY + .05f, T.RowStart(good % T.Rows) + .3f);
            });
            crosses.command = (r, t) => r.step > 0 && r.Feet.z < T.RowStart(good % T.Rows) + T.LeverL + .8f ? Go(Vector3.forward) : default;
            var drops = PutAgain("into the net", V(0f, B.TopY + .05f, B.NorthWalkZ0 + 1.2f), Vector3.forward, 8f, r => V(0f, B.TopY + .4f, T.RowStart(4) + 1.6f));

            // On a numeral two ticks ahead of the hand.
            var swept = PutAgain("swept off the numerals", V(0f, B.TopY + .05f, 53.4f), Vector3.forward, 6f, r =>
            {
                int k = (T.HandAt(Clock()) + 2) % 12;
                if (k >= T.Ledges) return null;
                var at = T.Numeral(k);
                return V(at.x, at.y + .05f, (B.DialZ0 + B.LedgeZ1) * .5f);
            });

            var looks = new Looks(k => k.Contains("chime bell"));   // a touched bell's little swing starts from this PC's picture of the pawns
            return new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Mid_2-2_RoyalClockTower.prefab", seconds = 60f,
                runners = new List<Runner> { hit, past, carried, along, shakes, hangs, letGo, over, loose, crosses, drops, swept },
                watch = s =>
                {
                    lens = s.GetComponentInChildren<TowerPendulum>(); bell = s.GetComponentInChildren<BellRing>(); louvres = s.GetComponentInChildren<LouvreWindow>();
                    hammers = s.GetComponentInChildren<ChimeHammers>(); hand = s.GetComponentInChildren<MinuteHand>(); net = s.GetComponentInChildren<RopeNet>();
                    var list = new List<Watch>();
                    for (int i = 0; i < T.Rows; i++)
                    {
                        int k = i;
                        string Said(int side) => hammers.Struck(k, side) ? "down" : hammers.Crossed(k, side) ? "gold" : "-";
                        list.Add(new Watch { name = "chime hammers " + (k + 1), state = () => Said(0) + " " + Said(1) });
                    }
                    // (.03: someone lies in it; a net left alone comes to rest under .001)
                    list.Add(new Watch { name = "the net", state = () => net.DeepestNow > .03f ? "pressed" : "at rest", grip = () => V(0f, net.DeepestNow, 0f), holds = () => net.DeepestNow > .03f });
                    list.Add(new Watch { name = "louvres", state = () => louvres.Shut ? "shut" : "open" });
                    string Looked(object of, string field) => ((Renderer)Kept(of, field)).sharedMaterial.name;
                    var tops = (Renderer[])Kept(bell, "tops");
                    list.Add(new Watch { name = "bell frame", state = () => tops[0].sharedMaterial.name + " " + Looked(bell, "hammerHead") });
                    list.Add(new Watch { name = "minute hand's spade", state = () => Looked(hand, "spade") });
                    foreach (var drum in s.GetComponentsInChildren<WindingDrum>())
                    {
                        var d = drum;
                        list.Add(new Watch { name = "crank " + (d.Index + 1), state = () => Looked(d, "crank") });
                    }
                    return list;
                },
                eachFrame = (s, t) => looks.Look(s),
                judged = s => new Dictionary<string, int>
                {
                    ["the pendulum"] = lens.Hits, ["the bell frame"] = bell.Shaken, ["the louvres"] = louvres.Dropped, ["the chime hammers"] = hammers.Strikes, ["the minute hand"] = hand.Swept,
                },
                pictures = s => { looks.Report(); return new Dictionary<string, float>(); },
                takeovers = new[] { 3.4f, 9.2f, 18.6f, 33.1f },
                stuck = s =>
                {
                    var levers = (Collider[])Kept(hammers, "levers");
                    for (int k = 0; k < levers.Length; k++) if (levers[k].enabled == hammers.Struck(k / 2, k % 2)) return "chime lever " + k + "'s collider is not as it stands";
                    return null;
                },
            };
        }
    }
}
