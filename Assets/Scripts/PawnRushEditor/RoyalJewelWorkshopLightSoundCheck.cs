using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1123 12-26: sign 2's sounds, a part of the sound check (RoyalJewelWorkshopSoundCheck.cs): the brass, a ride to the end, a
    // sprint, over the side, a mirror, two who bump and shove, the prisms' branches alike, and all of it again on a PC that
    // does not judge, from places 20 times a second (as a network's).
    public static partial class RoyalJewelWorkshopFxCheck
    {
        static readonly List<(string name, double at)> rideHeard = new List<(string, double)>();

        static int RideCount(string n) => rideHeard.Count(h => h.name == n);
        static double RideAt(string n) => rideHeard.Where(h => h.name == n).Select(h => h.at).DefaultIfEmpty(-99).First();
        static string RideLine(double t0) => string.Join(" ", rideHeard.Select(h => h.name.Substring(2) + "@" + F((float)(h.at - t0))));

        static IEnumerator LightSounds(RoyalJewelWorkshopSound sound)
        {
            var beams = placed.GetComponentsInChildren<JewelBeam>().OrderBy(b => b.Index).ToArray();
            var rides = placed.GetComponentInChildren<LightRides>();
            var prisms = placed.GetComponentInChildren<PrismFrames>();
            Action<string, Vector3, float> hear = (n, at, g) =>
            {
                if (n.StartsWith("JwLight") || n.StartsWith("JwMirror") || n.StartsWith("JwRider")) rideHeard.Add((n, Time.timeAsDouble));
            };
            sound.Heard += hear;
            IEnumerator w;

            // the brass and the floor beside it
            int brass = 0, beside = 0;
            var spots = beams.Select(b => (at: b.Plate, r: B.PlateR)).ToList();
            for (int k = 0; k < prisms.Count; k++) { prisms.Mouth(k, out Vector3 c, out _, out _); spots.Add((c - Vector3.up * ((T.MouthLow + T.MouthHigh) * .5f), T.RingD * .5f)); }
            foreach (var (at, r) in spots)
            {
                var on = CourseSurfaceSound.Under(frame.TransformPoint(at + V(0f, 0f, -r * .8f)), 1.2f, null);
                var off = CourseSurfaceSound.Under(frame.TransformPoint(at + V(0f, 0f, -r - .25f)), 1.2f, null);
                if (on != null && on.step == "RoyalClockTowerSfx/CtBrassStep" && on.land == "RoyalClockTowerSfx/CtBrassLand") brass++;
                if (off == null || off.step == null || !off.step.Contains("CtBrass")) beside++;
            }
            Check("light sounds: brass where one steps in", brass == 9 && beside == 9, brass + " of 9 brass, " + beside + " of 9 not brass just outside");

            // each light, ridden to the end by itself; the first also sprinting
            var track = new List<(object a, object b)>();   // both pawns' poses, 20 a second
            foreach (var (name, k, sprint) in new[] { ("light 1", 0, false), ("light 1, sprinting", 0, true), ("light 2", 1, false), ("light 3", 2, false) })
            {
                int landed;
                double t0 = 0, began = -1, ended = -1;
                float gain = 0f, pitch = 0f, faint = 9f, faintWind = 9f, faintAt = 0f;
                landed = rides.Landed;
                Put(V(0f, .1f, 3.5f));
                FollowEye(beams[k], 0f);
                w = Wait(ClearIn(beams[k], .8f)); while (w.MoveNext()) yield return null;
                rideHeard.Clear();
                Put(Mouth(beams[k]));
                t0 = Time.timeAsDouble;
                while (Time.timeAsDouble - t0 < 7.0 && ended < 0)
                {
                    if (began < 0 && rides.Riding > 0) began = Time.timeAsDouble;
                    if (began > 0 && rides.Riding == 0) ended = Time.timeAsDouble;
                    beams[k].Way.Point(beams[k].Way.Nearest(Hips, out _), out Vector3 ahead);
                    if (sprint) driver.SetCommand(new CharacterCommand { Sprint = true, Move = frame.TransformDirection(new Vector3(ahead.x, 0f, ahead.z).normalized) });
                    FollowEye(beams[k], Hips);
                    var now = sound.Gliding;
                    if (now.gain > gain) { gain = now.gain; pitch = now.pitch; }
                    // the user 12-27: "처음만 슝 나고 안나 탈 때 계속 나야 하는데": at the ear, the gate and the distance in it
                    if (began > 0 && ended < 0 && Time.timeAsDouble - began > .5 && RideCount("JwLightOut") == 0)   // (from the end ring on it hands over to the sound of getting off)
                    {
                        var (ride, wind) = sound.GlideAtEar;
                        if (ride < faint) { faint = ride; faintAt = beams[k].Way.Nearest(Hips, out _); }
                        faintWind = Mathf.Min(faintWind, wind);
                    }
                    yield return null;
                }
                driver.SetCommand(default);
                w = Wait(.3f); while (w.MoveNext()) yield return null;
                Check("light sounds: " + name, rides.Landed == landed + 1 && RideCount("JwLightIn") == 1 && RideCount("JwLightOut") == 1 && RideCount("JwLightFall") == 0
                      && RideCount("JwMirrorBend") == (k > 0 ? 1 : 0) && RideAt("JwLightIn") - began < .15 && Math.Abs(RideAt("JwLightOut") - ended) < .5 && gain > .55f && sound.Gliding.riders == 0,
                      "carried from " + F((float)(began - t0)) + " to " + F((float)(ended - t0)) + " s; " + RideLine(t0) + "; glide up to " + F(gain) + " at pitch " + F(pitch));
                Check("light sounds: heard all the way, " + name, faint > .5f && faint < 2f && faintWind > .4f, "at the ear never under " + F(faint) + " of its own (" + F(faintAt) + " m along), its air " + F(faintWind));
                if (sprint) Check("light sounds: a sprint is higher", pitch > 1.1f, "pitch " + F(pitch));
            }

            // over the side
            {
                Put(V(0f, .1f, 3.5f));
                FollowEye(beams[0], 0f);
                w = Wait(.8f); while (w.MoveNext()) yield return null;
                rideHeard.Clear();
                int fell = rides.FellOut;
                Put(Mouth(beams[0]));
                double t0 = Time.timeAsDouble, off = -1;
                while (Time.timeAsDouble - t0 < 4.0)
                {
                    beams[0].Way.Point(5f, out Vector3 dir);
                    driver.SetCommand(rides.Riding > 0 ? new CharacterCommand { Move = frame.TransformDirection(Vector3.Cross(Vector3.up, dir).normalized) } : default);
                    if (off < 0 && rides.FellOut > fell) off = Time.timeAsDouble;
                    FollowEye(beams[0], Hips);
                    yield return null;
                }
                driver.SetCommand(default);
                Check("light sounds: over its side", off > 0 && RideCount("JwLightFall") == 1 && RideCount("JwLightOut") == 0 && RideAt("JwLightFall") - off < .25,
                      RideLine(t0) + "; it left at " + F((float)(off - t0)));
            }

            // two on one light: they bump, then one shoves the other; recorded for the next
            var second = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(V(2f, 1f, 3.5f)), Quaternion.identity);
            var other = second.GetComponentInChildren<ICharacterDriver>();
            if (other is ITeamAssignable member) member.AssignTeam(1);
            int hostBumps, hostShoves;
            {
                FollowEye(beams[0], 0f);
                Put(V(0f, .1f, 3.5f));
                w = Wait(1f); while (w.MoveNext()) yield return null;
                rideHeard.Clear();
                int bumps = rides.Bumps, shoves = rides.Shoves;
                Vector3 mouth = Mouth(beams[0]);
                beams[0].Way.Point(1f, out Vector3 dir);
                dir.y = 0f;
                Vector3 right = Vector3.Cross(Vector3.up, dir.normalized);
                other.Teleport(frame.TransformPoint(mouth + right * .3f), frame.rotation);
                Put(mouth - right * .55f);
                double t0 = Time.timeAsDouble;
                bool pushed = false;
                while (Time.timeAsDouble - t0 < 3.0)
                {
                    double t = Time.timeAsDouble - t0;
                    var command = new CharacterCommand();
                    // drifts into the other on the way, gently (so nobody falls yet), then shoves
                    if (t > .25 && rides.Bumps == bumps) command.Move = frame.TransformDirection(right) * .35f;
                    if (!pushed && t > .85) { command.Shove = command.ShoveHeld = true; if (t > .95) pushed = true; }
                    driver.SetCommand(command);
                    if (t >= track.Count * .05) track.Add((Pose(pawn), Pose(second)));
                    FollowEye(beams[0], Hips);
                    yield return null;
                }
                driver.SetCommand(default);
                hostBumps = rides.Bumps - bumps;
                hostShoves = rides.Shoves - shoves;
                Check("light sounds: two on one light", hostBumps > 0 && hostShoves > 0 && RideCount("JwRiderBump") == hostBumps && RideCount("JwRiderShove") == hostShoves && RideCount("JwLightIn") == 2,
                      hostBumps + " bumps, " + hostShoves + " shoves judged; " + RideLine(t0));
            }

            // the same two, as a PC that does not judge sees them
            {
                Put(V(0f, .1f, 3.5f));
                w = Wait(.8f); while (w.MoveNext()) yield return null;
                ObstacleClock.Authority = false;
                AsPuppet(pawn, true);
                AsPuppet(second, true);
                rideHeard.Clear();
                double t0 = Time.timeAsDouble;
                while ((Time.timeAsDouble - t0) * 20.0 < track.Count - 1)
                {
                    double at = (Time.timeAsDouble - t0) * 20.0;
                    int n = (int)at;
                    Show(pawn, track[n].a, track[n + 1].a, (float)(at - n));
                    Show(second, track[n].b, track[n + 1].b, (float)(at - n));
                    FollowEye(beams[0], Hips);
                    yield return null;
                }
                ObstacleClock.Authority = true;
                AsPuppet(pawn, false);
                Object.Destroy(second);
                int bumps = RideCount("JwRiderBump"), shoves = RideCount("JwRiderShove");
                Check("light sounds: as another PC sees them", RideCount("JwLightIn") == 2 && RideCount("JwLightOut") + RideCount("JwLightFall") == 2 && bumps >= 1 && Mathf.Abs(bumps - hostBumps) <= 1 && shoves == hostShoves,
                      RideLine(t0));
            }

            // somebody running and jumping past the light, just beside where it takes one up, hears none of it (12-26: an earlier
            // path crossed that box, so it was carried - and still was when the prisms' turn came)
            {
                w = Wait(.8f); while (w.MoveNext()) yield return null;
                beams[0].Mouth(ObstacleClock.Now, out Vector3 mouth, out Vector3 half, out _);
                Vector3 way = beams[0].MouthWay(ObstacleClock.Now), aside = Vector3.Cross(Vector3.up, way);
                Vector3 lane = new Vector3(mouth.x, beams[0].Plate.y + .1f, mouth.z) - aside * (half.x + .6f) - way * (half.z + 1.2f);
                Put(lane);
                FollowEye(beams[0], 0f);
                w = Wait(.4f); while (w.MoveNext()) yield return null;
                rideHeard.Clear();
                Vector3 stood = Hips;
                float ran = 0f;
                int carried = 0;
                double t0 = Time.timeAsDouble;
                while (Time.timeAsDouble - t0 < 1.0 && ran < half.z + 1.4f)   // to beside the box's middle: the vat lies ahead
                {
                    driver.SetCommand(new CharacterCommand { Move = frame.TransformDirection(way), Sprint = true, Jump = T.Mod(Time.timeAsDouble - t0, .7) < .02 });
                    ran = Mathf.Max(ran, Vector3.Dot(Hips - stood, way));
                    carried = Mathf.Max(carried, rides.Riding);
                    yield return null;
                }
                driver.SetCommand(default);
                Check("light sounds: none for a runner beside it", ran > 2f && carried == 0 && rideHeard.Count == 0, "ran " + F(ran) + " m, " + carried + " carried, " + rideHeard.Count + " heard " + RideLine(t0) + ", from " + V3(lane) + " to " + V3(Hips));
                t0 = Time.timeAsDouble;
                while (rides.Riding > 0 && Time.timeAsDouble - t0 < 5.0) yield return null;
            }

            // the prisms: a wrong and the right branch alike up to their frames
            prisms.Clear();
            var lines = new List<string>();
            int right0 = prisms.RightOf(0);
            var outs = new List<float>();
            foreach (int k in new[] { (right0 + 1) % PrismFrames.PerPrism, right0 })
            {
                prisms.Mouth(k, out Vector3 centre, out _, out _);
                Put(V(0f, .1f, 3.5f));
                Aim(centre + V(-3.6f, 2.6f, -4f), centre + V(0f, .6f, 3f), 66f);
                w = Wait(1f); while (w.MoveNext()) yield return null;
                rideHeard.Clear();
                Put(V(centre.x, B.PolishY + .1f, centre.z));
                double t0 = Time.timeAsDouble;
                w = Wait(3f); while (w.MoveNext()) yield return null;
                Log("      branch " + k + ": " + RideLine(t0) + ", out " + prisms.Tipped(k) + ", the pawn at " + V3(Hips));
                lines.Add(string.Join(" ", rideHeard.Where(h => h.name != "JwLightDie").Select(h => h.name.Substring(2))));
                outs.Add((float)(RideAt("JwLightOut") - RideAt("JwLightIn")));
            }
            Check("light sounds: the prisms' branches alike", lines[0] == lines[1] && lines[0] == "LightIn LightOut" && Mathf.Abs(outs[0] - outs[1]) < .06f,
                  "wrong: " + lines[0] + " (" + F(outs[0]) + " s), right: " + lines[1] + " (" + F(outs[1]) + " s)");
            {
                int gone = (right0 + 1) % PrismFrames.PerPrism;
                prisms.Mouth(gone, out Vector3 centre, out _, out _);
                Put(V(centre.x, B.PolishY + .1f, centre.z - 2.2f));
                Aim(centre + V(-3.6f, 2.6f, -4f), centre + V(0f, .6f, 3f), 66f);
                w = Wait(.8f); while (w.MoveNext()) yield return null;
                rideHeard.Clear();
                double t0 = Time.timeAsDouble;
                float reached = -99f;
                while (Time.timeAsDouble - t0 < 1.2 && reached < centre.z + .3f)
                {
                    driver.SetCommand(new CharacterCommand { Move = frame.TransformDirection(Vector3.forward), Sprint = true });
                    reached = Hips.z;
                    yield return null;
                }
                driver.SetCommand(default);
                Check("light sounds: none through a ring whose light is out", prisms.Tipped(gone) && reached > centre.z && rideHeard.Count == 0, "out " + prisms.Tipped(gone) + ", ran " + F(reached - centre.z + 2.2f) + " m, " + rideHeard.Count + " heard " + RideLine(t0));
            }
            prisms.Clear();
            sound.Heard -= hear;
            Put(V(0f, .1f, 3.5f));
        }

        static string V3(Vector3 v) => v.ToString("F1");

        static Vector3 Mouth(JewelBeam beam)
        {
            beam.Mouth(ObstacleClock.Now, out Vector3 centre, out _, out _);
            return new Vector3(centre.x, beam.Plate.y + .1f, centre.z);
        }

        // Seconds from now (at least `from`) to step into a light so that no polishing arm's pad is over it as one passes.
        static float ClearIn(JewelBeam beam, float from)
        {
            var arms = placed.GetComponentsInChildren<PolishArm>().Where(a => a.Beam == beam).ToArray();
            for (float wait = from; wait < from + 2f * T.ArmT; wait += .05f)
                if (arms.All(a => Enumerable.Range(-3, 7).All(i => Mathf.Abs(T.ArmSide(a.Index, ObstacleClock.Now + wait + T.RideReach(0f, a.S) + i * .05)) > T.ArmHit + .1f)))
                    return wait;
            return from;
        }

        // The lab's pawn as a client has it (its assembly is not known here).
        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

        static Component Body(GameObject who) => who.GetComponentsInChildren<MonoBehaviour>(true).First(m => m != null && m.GetType().Name == "RagdollPawn");

        static object Pose(GameObject who)
        {
            var body = Body(who);
            object pose = Activator.CreateInstance(body.GetType().Assembly.GetType("ChessFight.RagdollLab.RagdollPose"), true);
            body.GetType().GetMethod("CaptureNetworkPose", Any).Invoke(body, new[] { pose });
            return pose;
        }

        static void AsPuppet(GameObject who, bool on) => Body(who).GetType().GetMethod("SetNetworkPuppet", Any).Invoke(Body(who), new object[] { on });

        // Pose `a`, its hips `u` of the way to b's.
        static void Show(GameObject who, object a, object b, float u)
        {
            var hips = a.GetType().GetField("hips", Any);
            Vector3 from = (Vector3)hips.GetValue(a), to = (Vector3)hips.GetValue(b);
            hips.SetValue(a, (to - from).magnitude > 3f ? from : Vector3.Lerp(from, to, u));
            Body(who).GetType().GetMethod("ApplyNetworkPose", Any).Invoke(Body(who), new[] { a });
            hips.SetValue(a, from);
        }

        // The check's camera (its ear) as the game's: over and behind who rides.
        static void FollowEye(JewelBeam beam, float s) => FollowEye(beam, beam.Way.Point(s, out _));

        static void FollowEye(JewelBeam beam, Vector3 hips)
        {
            float s = beam.Way.Nearest(hips, out _);
            beam.Way.Point(s, out Vector3 dir);
            dir.y = 0f;
            dir = dir.sqrMagnitude > .01f ? dir.normalized : Vector3.forward;
            Aim(hips - dir * 5f + Vector3.up * 2f, hips + dir, 60f);
        }
    }
}
