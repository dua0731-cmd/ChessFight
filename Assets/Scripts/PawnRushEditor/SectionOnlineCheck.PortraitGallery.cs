using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush.Editor
{
    // 2-6 the royal portrait gallery: a pawn in the way of the carried frames, one that pushes the revolving portrait round against the
    // servant, one on the servants' stair and one on its ladder that the eye holes catch, one that crosses the restorer's plank and one
    // in her way on it, one in a gate's closing gap, one that hangs on the climbing rack as it goes in, one on each board the crews are
    // about to lift and one that walks the beam, one on the louvres' band, one through every portrait of the rooms, chutes first.
    public static partial class SectionOnlineCheck
    {
        static Plan PortraitGallery()
        {
            RevolvingDoor door = null; SeesawPlank plank = null; PortraitRooms rooms = null; EyeHoles eyes = null; BeamBoards beam = null; Louvers louvres = null;
            HangingRack[] racks = null;
            double Clock() => ObstacleClock.Now;

            // The three crossings: a way along each, the way's right, how far along it and across it someone is.
            Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;
            Vector3 west = Flat(B.BridgeW - B.BridgeE), east = Flat(B.BeamE - B.BeamW), sky = Flat(B.SkyW - B.SkyE);
            Vector3 Right(Vector3 way) => Vector3.Cross(Vector3.up, way);
            Vector3 On(Vector3 start, Vector3 way, float along, float across) => start + way * along + Right(way) * across;
            CharacterCommand Along(Runner r, Vector3 start, Vector3 way, float across, bool jump = false) =>
                Go((way + Right(way) * Mathf.Clamp((across - Vector3.Dot(r.Feet - start, Right(way))) * 2f, -1f, 1f)).normalized, false, jump);
            float Gone(Runner r, Vector3 start, Vector3 way) => Vector3.Dot(r.Feet - start, way);

            var inTheWay = PutAgain("in the carried frames' way", V(0f, .05f, 17.4f), Vector3.left, 8f, r => V(0f, .05f, 17.4f));

            // In the quarter behind a wing, holding it and pushing clockwise: the servant pushes the other way.
            Vector3 Round(float a) => V(Mathf.Cos(a), 0f, -Mathf.Sin(a));
            var pushes = PutAgain("pushing the portrait door", V(8.4f, .05f, 41.6f), Vector3.right, 6.5f, null);
            pushes.does = (r, t) =>
            {
                if (t - r.at < 6.5f) return;
                r.at = t; r.step = 1;
                float a = (door.Shown + 45f + 62f) * Mathf.Deg2Rad;
                Put(r, B.DoorC + V(Mathf.Sin(a) * 1.5f, .05f, Mathf.Cos(a) * 1.5f), Round(a));
            };
            pushes.command = (r, t) =>
            {
                if (r.step == 0) return default;
                Vector3 off = r.Feet - B.DoorC; off.y = 0f;
                var way = Round(Mathf.Atan2(off.x, off.z));
                return HoldOn(r, t, (way - off.normalized * Mathf.Clamp(off.magnitude - 1.5f, -.5f, .5f)).normalized, way);
            };

            var seen = new Runner
            {
                name = "seen by the eyes", from = V(12.5f, .05f, 47.5f), facing = Vector3.forward,
                command = (r, t) => Go(V(Mathf.Clamp((12.5f - r.Feet.x) * 2f, -1f, 1f), 0f, 1f)), does = (r, t) => { if (r.Feet.z > 66.5f) Put(r, r.from, r.facing); },
            };
            var ladder = new Runner
            {
                name = "seen on the ladder", from = V(12.5f, B.StairTop + .05f, 67.8f), facing = Vector3.forward,
                command = (r, t) => HoldOn(r, t, Vector3.forward, Vector3.forward), does = (r, t) => { if (r.Feet.z > 70f) { r.at = t; Put(r, r.from, r.facing); } },
            };

            var crosses = new Runner { name = "across the seesaw", from = On(B.BridgeE, west, -1.8f, -.5f) + Vector3.up * .05f, facing = west };   // (it falls off it, to the floor)
            crosses.command = (r, t) => Along(r, B.BridgeE, west, -.5f);
            crosses.does = (r, t) => { if (Gone(r, B.BridgeE, west) > T.BridgeL + 1.2f) Put(r, r.from, r.facing); };
            var bumped = PutAgain("in the restorer's way", V(-12.5f, B.BridgeY + .05f, 80.6f), west, 9f, r =>
            {
                double k = T.Mod(Clock(), T.SeeCycle), walk = T.SeeL / T.RestorerV;
                float ahead = k > T.RestorerPaint && k < T.RestorerPaint + walk * .6 ? 1.4f : k > 2f * T.RestorerPaint + walk && k < 2f * T.RestorerPaint + walk * 1.6 ? -1.4f : 0f;
                if (ahead == 0f) return null;
                float z = T.Restorer(Clock()) + ahead;
                return On(B.BridgeE, west, T.BridgeL * .5f + z, .55f) + Vector3.up * (.1f - z * Mathf.Sin(plank.Angle * Mathf.Deg2Rad));
            });

            var gap = PutAgain("in the closing gap", V(-12.5f, B.StoreFloor(84.9f) + .05f, 84.9f), Vector3.forward, 8f, r =>
                T.GateClosing(0, Clock()) && T.Gate(0, Clock()) < .3f ? V(-11.1f, B.StoreFloor(T.GateZ[0]) + .05f, T.GateZ[0]) : (Vector3?)null);
            var hangs = PutAgain("on the climbing rack", V(-12f, B.StoreFloor(93.4f) + .05f, 93.4f), Vector3.forward, 9f, r =>
                T.Mod(Clock(), T.ClimbCycle) is double u && u > 5.0 && u < 6.5 ? V(-12.2f, B.StoreY + 2.4f, T.ClimbZ - .1f - .34f) : (Vector3?)null);
            hangs.command = (r, t) => r.step > 0 && t - r.at < 8f ? HoldOn(r, t, Vector3.zero, Vector3.forward) : default;

            var lifted = PutAgain("on the lifted boards", V(-12.5f, B.BeamY + .05f, 100f), east, 5f, r =>
            {
                for (int c = 0; c < T.Crews; c++)
                {
                    T.Crew(c, Clock(), out int s, out float u);
                    if (u < 1.6f || s + 1 >= T.Slots || T.Board(T.Source(s + 1), Clock()) != 0) continue;
                    return (B.BeamW + B.BeamE) * .5f + east * BeamBoards.SlotZ(T.Source(s + 1)) + Vector3.up * .05f;
                }
                return null;
            });
            var walks = new Runner { name = "along the beam", from = On(B.BeamW, east, -1.9f, 0f) + Vector3.up * .05f, facing = east };
            walks.command = (r, t) =>
            {
                int next = Mathf.FloorToInt((Gone(r, B.BeamW, east) + 1f) / (T.BridgeL / T.Slots));
                return Along(r, B.BeamW, east, 0f, next >= 0 && next < T.Slots && T.Board(next, Clock()) == 2);
            };
            walks.does = (r, t) => { if (Gone(r, B.BeamW, east) > T.BridgeL + 1.5f) Put(r, r.from, r.facing); };

            const int Slat = 9;
            var band = PutAgain("on the louvres", V(12.5f, B.SkyY + .05f, 127.5f), sky, 5f, r =>
                T.Slat(Slat, Clock()) >= .999f && T.Slat(Slat, Clock() - .1) < .999f ? (B.SkyE + B.SkyW) * .5f + sky * Louvers.SlatZ(Slat) + Vector3.up * .05f : (Vector3?)null);

            int turn = -1;
            var through = PutAgain("through the portraits", V(0f, B.SkyY + .05f, 141f), Vector3.forward, 5.5f, r =>
            {
                turn++;
                int p = turn / 2 % T.PartitionZ.Length;
                return V(T.DoorX(p, turn % 2 == 0 ? 1 - rooms.Door(p) : rooms.Door(p)), B.SkyY + .05f, T.PartitionZ[p] - 1.4f);
            });
            through.command = (r, t) => r.step > 0 && r.Feet.y > B.SkyY - .5f && r.Feet.z < T.PartitionZ[turn / 2 % T.PartitionZ.Length] + 1.4f ? Go(Vector3.forward) : default;

            // (the golden arrows that show the way flow by each PC's own time: nothing to act on)
            var looks = new Looks(k => k.Contains("PG way chevron"));
            float lanterns = 0f;
            return new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Mid_2-6_PortraitGallery.prefab", seconds = 60f,
                runners = new List<Runner> { inTheWay, pushes, seen, ladder, crosses, bumped, gap, hangs, lifted, walks, band, through },
                watch = s =>
                {
                    door = s.GetComponentInChildren<RevolvingDoor>(); plank = s.GetComponentInChildren<SeesawPlank>(); rooms = s.GetComponentInChildren<PortraitRooms>();
                    eyes = s.GetComponentInChildren<EyeHoles>(); beam = s.GetComponentInChildren<BeamBoards>(); louvres = s.GetComponentInChildren<Louvers>();
                    racks = s.GetComponentsInChildren<HangingRack>();
                    string There(Collider[] all) => new string(all.Select(c => c.enabled ? '#' : '.').ToArray());
                    var boards = (Collider[])Kept(beam, "boards"); var slats = (Collider[])Kept(louvres, "slats"); var beams = (GameObject[])Kept(eyes, "beams");
                    var list = new List<Watch>
                    {
                        // a wing's end, the plank's west end: where they are all the time
                        new Watch { name = "the portrait door", state = () => "-", grip = () => V(Mathf.Sin((door.Shown + 45f) * Mathf.Deg2Rad), 0f, Mathf.Cos((door.Shown + 45f) * Mathf.Deg2Rad)) * 2.45f, holds = () => true },
                        new Watch { name = "the seesaw", state = () => "-", grip = () => V(0f, -T.SeeHalf * Mathf.Sin(plank.Angle * Mathf.Deg2Rad), 0f), holds = () => true },
                        new Watch { name = "the beam's boards", state = () => There(boards) },
                        new Watch { name = "the louvres' floor", state = () => There(slats) },
                        new Watch { name = "the eyes' beams", state = () => new string(beams.Select(g => g.activeSelf ? '#' : '.').ToArray()) },
                    };
                    for (int i = 0; i < T.PartitionZ.Length; i++)
                    {
                        int p = i;
                        list.Add(new Watch { name = "partition " + (p + 1), state = () => (rooms.Opened(p) ? "open" : "shut") + (rooms.Torn(p) ? " torn" : " whole") });
                    }
                    return list;
                },
                eachFrame = (s, t) =>
                {
                    looks.Look(s);
                    foreach (var a in s.GetComponentsInChildren<AudioSource>(true)) if (a.loop && a.isPlaying && a.name == "PgLantern") lanterns += a.volume / 60f;
                },
                // A lifted board lies down again behind the crew, switched off, in one step from 35 degrees to none: between two frames.
                turnMay = c => c is BeamBoard ? 10f : 4f,
                // The keepers' lamps hang from their hands and later from a sway of their own: another way down to the same lamp, by
                // when it was first seen. Their loudness is in the pictures.
                soundName = n => n.Contains("PG keeper's lamp") ? null : n,
                judged = s => new Dictionary<string, int>
                {
                    ["the eye holes"] = eyes.Caught, ["the racks' gap"] = racks.Sum(r => r.Pushed), ["the lifted boards"] = beam.Tipped, ["the chutes"] = rooms.Falls,
                },
                pictures = s => { looks.Report(); return new Dictionary<string, float> { ["the keepers' lamps (loudness x s)"] = lanterns }; },
                alike = (key, host, client) => Mathf.Abs(client[key] - host[key]) <= Mathf.Max(.3f, host[key] * .05f),
                takeovers = new[] { 4.6f, 9.1f, 20.3f, 37.7f },
                stuck = s =>
                {
                    var floors = (Collider[])Kept(rooms, "boxFloors");
                    for (int k = 0; k < floors.Length; k++)
                        if (floors[k].enabled != (rooms.Door(k / 2) == k % 2 || !rooms.Torn(k / 2))) return "portrait " + k + "'s box floor is not as its canvas";
                    return null;
                },
            };
        }
    }
}
