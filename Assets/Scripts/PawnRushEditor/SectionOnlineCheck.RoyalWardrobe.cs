using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush.Editor
{
    // The royal wardrobe (R967 .. R1154): one pawn up a true closet's ladder and out of its roof door, one that leaves a true closet
    // and comes back as it shuts, one under a false one's hat boxes, one in a garment rack's way, one before a ring and a tiara in turn,
    // one on the queen's staff's tray and one on its wall, one on a scepter and a blade in turn, one under the crown and by the earrings
    // in turn, one in the trunk's doorway as it slams (then shoved about and put elsewhere), one in an iron's way, and one that hangs
    // on a robe until a puff finds it. (A snapshot carries no more than 12 pawns.)
    public static partial class SectionOnlineCheck
    {
        static Counts wardrobeGiven;
        static readonly string[] WardrobeParts = { "RW garment rack", "RW ring", "RW staff", "RW crown", "RW tiara", "RW earring", "RW iron", "RW perfume" };

        static void WardrobeHit(ICharacterDriver who, Component by, Vector3 push, float down)
        {
            if (wardrobeGiven == null || by == null || placed == null || !by.transform.IsChildOf(placed.transform)) return;
            if (by is WardrobeDoors) { wardrobeGiven.Add("hat boxes"); return; }
            var part = WardrobeParts.FirstOrDefault(p => by.name.StartsWith(p, StringComparison.Ordinal));
            wardrobeGiven.Add(part != null ? part.Substring(3) : "another part (" + by.name + ")");
        }

        static Plan RoyalWardrobe()
        {
            const int seed = 4711;
            var counts = new Counts(); wardrobeGiven = counts;
            WardrobeDoors doors = null; WardrobeTrunk trunk = null; WardrobeSpray[] sprays = null;

            Vector3 Up(double x, double y, double z) => V((float)x, (float)y + .06f, (float)z);
            CharacterCommand Hold(Vector3 way) { var c = Go(way); c.Grab = true; return c; }
            Runner At(string who, float every, Func<float, Vector3> where) => new Runner
            {
                name = who, from = where(0f),
                does = (r, t) => { if (r.step != 0 && t - r.at < every) return; r.step = 1; r.at = t; r.from = where(t); Put(r, r.from, r.facing); },
            };

            // ---- the closets of the lowest storey. (JudgeAt's band is 15 cm high: a head is put into it.)
            int[] trues = Enumerable.Range(0, R.WardrobeCount[0]).Where(s => R.TrueWardrobe(0, s, seed)).ToArray();
            int[] falses = Enumerable.Range(0, R.WardrobeCount[0]).Except(trues).ToArray();
            Vector3 In1(int slot, double up) => Up(R.WardrobeX[0][slot], R.GalleryY(0) + up, R.StoreyFrontZ(0) + R.WardrobeIn - .5);
            const double Judged = 1.1;
            var climbs = At("up a true closet", 9f, _ => In1(trues[0], 0));
            climbs.command = (r, t) => Hold(Vector3.forward);
            int back = trues[1], backs = 0; float restAt = -1f;
            var returns = new Runner { name = "comes back to a true closet", from = In1(back, Judged) };
            returns.does = (r, t) =>
            {
                if (r.step == 0) { r.step = 1; r.at = t; Put(r, r.from, r.facing); return; }
                if (r.step == 1 && t - r.at > 1.2f) { r.step = 2; r.at = t; restAt = -1f; Put(r, Up(R.WardrobeX[0][back], R.GalleryY(0), R.StoreyFrontZ(0) - 1.0), r.facing); return; }
                if (r.step != 2) return;
                int phase = doors.Phase(R.WardrobeIndex(0, back));
                // as it shuts, half way (put there in its first frame the door shuts and opens again between two states: 3 degrees nobody else hears of)
                if (backs % 2 == 0 && phase == R.DoorClosing && doors.Since(R.WardrobeIndex(0, back)) > .12f) { backs++; r.step = 1; r.at = t; Put(r, In1(back, 0), r.facing); return; }
                if (phase != R.DoorRest) { restAt = -1f; return; }
                if (restAt < 0f) restAt = t;
                if (t - restAt > .6f) { backs++; r.step = 1; r.at = t; Put(r, In1(back, Judged), r.facing); }                               // shut: up its ladder again
            };
            var spilled = At("in a false closet", 8.5f, _ => In1(falses[0], Judged));

            // ---- the galleries and the two lanes
            var racked = At("in a rack's way", 6.5f, _ => Up(0, R.GalleryY(0), R.GalleryZ0(0) + R.RackStrip / 2));
            var turned = At("before a ring and a tiara", 3.3f, t => (int)(t / 3.3f) % 2 == 0
                ? Up(R.RingX(0), R.ChestY, R.RingZ[0] - .55) : Up(R.LaneMid(R.LaneEast) + R.TiaraWide / 2 + .6, R.ChestY, R.TiaraZ[0]));
            var tray = At("on the staff's tray", 9f, _ => Up(R.LaneMid(R.LaneWest), R.ChestY - R.TraySink, R.TrayZ1 - .45));
            var wall = At("on the staff's wall", 8f, _ => Up(R.LaneMid(R.LaneWest) - R.ChestIn + .3, R.ChestY - 1.6, R.StaffZ));
            wall.facing = Vector3.left; wall.command = (r, t) => t - r.at < 1f ? Hold(Vector3.left) : new CharacterCommand { Aim = frame.TransformDirection(Vector3.left), Grab = true };
            Vector3 Blade()
            {
                double open = R.ShearAngle(0, ObstacleClock.Now); int side = R.ArmOn(0, 1);
                return Up(R.ArmX(0, side, .65, 5.2, open), R.ShearY, R.ArmZ(0, .65, 5.2, open));
            }
            var rides = At("on a blade and a scepter", 8f, t => (int)(t / 8f) % 2 == 0
                ? Blade() : Up(R.ScepterX(R.LaneWest, R.ScepterLong(R.LaneWest) / 2), R.ScepterY + R.ScepterRadius, R.ScepterZ(R.LaneWest, R.ScepterLong(R.LaneWest) / 2)));
            var crowned = At("under the crown and by the earrings", 7f, t => (int)(t / 7f) % 2 == 0
                ? Up(R.LaneMid(R.LaneWest) + R.CrownOuter - R.CrownBand / 2, R.ChestY, R.CrownZ) : Up(R.LaneMid(R.LaneEast) + R.EarringFar, R.ChestY, R.EarringZ));

            // ---- the trunk: in its south doorway as the lid comes down, a little to the inside
            long slams = -1;
            var shut = new Runner { name = "in the trunk", from = Up(R.TrunkSpotX(5), R.ChestY, R.TrunkSpotZ(5)) };
            shut.does = (r, t) =>
            {
                double now = ObstacleClock.Now, tau = R.Wrap(now, R.TrunkCycle);
                if (tau < R.TrunkOpen + R.TrunkSlam - .2 || tau >= R.TrunkOpen + R.TrunkSlam || R.TrunkTurn(now) == slams) return;
                slams = R.TrunkTurn(now);
                Put(r, Up(R.LaneMid(R.LaneEast), R.ChestY, R.TrunkZ0 + R.TrunkWall / 2 + .12), r.facing);
            };

            var ironed = At("in an iron's way", 4.3f, _ => Up(0, R.BoardY, R.IronShuttleZ[0] - .5));

            // ---- on a robe of the first rail, standing on its top: carried round, a puff finds it at the rail's side
            var hangs = new Runner { name = "on a robe", from = Up(0, R.RestY(0), R.TableZ1 - 1) };
            hangs.does = (r, t) =>
            {
                if (r.step != 0 && t - r.at < 15f) return;
                for (int k = 0; k < R.RobeCount; k++)
                {
                    double a = R.RobeAngle(0, k, ObstacleClock.Now);
                    if (R.RobeEmpty(0, k, seed) || a < 48 || a > 56) continue;
                    r.step = 1; r.at = t;
                    Put(r, Up(R.RailPointX(0, a), R.Hem(0, a) + R.RobeTall, R.RailPointZ(0, a)), r.facing);
                    return;
                }
            };

            string Closet(int i) => (doors.True(i) ? "true " : "false ") + (doors.Phase(i) == R.DoorRest ? "at rest" : doors.Phase(i) == R.DoorOpen ? "open" : "closing");
            var ears = new[]
            {
                V(0f, 1.6f, 6.5f), V(-7.5f, 8.6f, 25f), V(-7.5f, 8.4f, 50.5f), V(-7.5f, 8.8f, 70f), V(7.5f, 8.6f, 26f), V(7.5f, 8.6f, 49f), V(7.5f, 9.6f, 70f),
                V(0f, 9f, 98f), V(0f, 11f, 127f), V(0f, 13.6f, 146f), V(0f, 13.6f, 158f), V(0f, 16f, 173f), V(0f, 4.6f, 12.5f),
            };

            return Jointed(new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Late_3-4_RoyalWardrobe.prefab", seconds = 66f,
                runners = new List<Runner> { climbs, returns, spilled, racked, turned, tray, wall, rides, crowned, shut, ironed, hangs },
                ready = s => Log("      pawns " + string.Join(", ", runners.Select(r => r.name + " " + F(r.from)))),
                watch = s =>
                {
                    SameRound(s, seed);
                    doors = s.GetComponentInChildren<WardrobeDoors>(); trunk = s.GetComponentInChildren<WardrobeTrunk>(); sprays = s.GetComponentsInChildren<WardrobeSpray>();
                    var here = doors; var box = trunk; var solid = Hidden<BoxCollider[]>(trunk, "doors");
                    YardKit.HitGiven -= WardrobeHit; YardKit.HitGiven += WardrobeHit;
                    slams = -1; backs = 0;
                    var list = new List<Watch>();
                    for (int k = 0; k < here.Count; k++) { int i = k; list.Add(new Watch { name = "closet " + (R.WardrobeStorey(i) + 1) + "-" + (R.WardrobeSlot(i) + 1), state = () => Closet(i) }); }
                    // Once the news of it is there (.1 s after it began to open or to shut), a closet's roof door is where the host's is: a point of
                    // the board 1 m from its hinge. (Not by Since: a door that opens again half shut begins with the time it is open by. Which
                    // closets are true is known from the first physics step on, not here yet.)
                    var lids = Hidden<Rigidbody[]>(here, "lids"); var phases = new int[here.Count]; var turnedAt = new double[here.Count];
                    bool Told(int i)
                    {
                        if (here.Phase(i) != phases[i]) { phases[i] = here.Phase(i); turnedAt[i] = ObstacleClock.Now; }
                        return here.True(i) && phases[i] != R.DoorRest && ObstacleClock.Now - turnedAt[i] > .1;
                    }
                    for (int k = 0; k < here.Count; k++)
                    {
                        int i = k; if (i >= lids.Length || lids[i] == null) continue;
                        list.Add(new Watch { name = "the roof door of closet " + (R.WardrobeStorey(i) + 1) + "-" + (R.WardrobeSlot(i) + 1), state = () => "", grip = () => lids[i].position + lids[i].rotation * Vector3.right, holds = () => Told(i) });
                    }
                    list.Add(new Watch { name = "the trunk", state = () => box.Shut ? "shut" : "open" });
                    foreach (var one in sprays)
                    {
                        var mist = Hidden<Transform>(one, "mist");
                        list.Add(new Watch { name = "puff " + (one.Rail + 1) + (one.Side < 0 ? " west" : " east"), state = () => mist.gameObject.activeSelf ? "puffs" : "waits" });
                    }
                    return list;
                },
                eachFrame = (s, t) =>
                {
                    counts.Of(s);
                    for (int i = 0; i < doors.Count; i++)
                        if (counts.Turned("closet " + i, doors.Phase(i)) && doors.Phase(i) != R.DoorRest) counts.Add(!doors.True(i) ? "spills" : doors.Phase(i) == R.DoorOpen ? "opens" : "shuts");
                },
                judged = s =>
                {
                    counts.Of(s);
                    var n = new Dictionary<string, int> { ["hat boxes"] = (int)counts["hat boxes"], ["trunk shoved"] = trunk.Shoves, ["trunk put elsewhere"] = trunk.Moved };
                    foreach (var part in WardrobeParts) n[part.Substring(3)] = (int)counts[part.Substring(3)];
                    return n;
                },
                pictures = s => { counts.Of(s); return new Dictionary<string, float> { ["closets opened"] = counts["opens"], ["closets shut"] = counts["shuts"], ["hat boxes came down"] = counts["spills"] }; },
                alike = (key, host, client) => Mathf.Abs(client[key] - host[key]) <= 1f,
                ear = at => ears[(int)(at / EarStay) % ears.Length],
                // The host judges a closet and says so 30 times a second: another PC's roof door starts when the news comes, up to four frames
                // later (one state in eight is lost here), 333 degrees a second for that long, and is where the host's is from then on (the lines
                // of the roof doors above). The most, 21.2, is a door that opens again half shut: here it goes on shutting till the news comes, so
                // the two part twice as fast. (The hat boxes wait .15 s before they come: the news is there by then.)
                turnMay = m => m.name.StartsWith("RW roof door", StringComparison.Ordinal) ? 23f : 4f,
                // a closet open and one spilled, the crown coming down on a pawn, the trunk shut with one inside, a pawn on a robe, later
                takeovers = new[] { .75f, 2.3f, 4.6f, 12.3f, 27.5f },
                stuck = s =>
                {
                    for (int i = 0; i < doors.Count; i++)
                    {
                        if (!doors.True(i) && doors.Since(i) > R.SpillCycle + .5) return "closet " + i + " never took its hat boxes back";
                        if (doors.True(i) && doors.Phase(i) == R.DoorClosing && doors.Since(i) > R.LidSeconds + .5) return "closet " + i + " never shut";
                    }
                    return trunk.Shut != R.TrunkShutAt(ObstacleClock.Now) ? "the trunk is " + (trunk.Shut ? "shut" : "open") : null;
                },
            });
        }
    }
}
