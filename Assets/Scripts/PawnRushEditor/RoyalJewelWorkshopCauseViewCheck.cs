using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using R = ChessFight.Network.JewelClawRules;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush.Editor
{
    // R1123 12-27: the claws' causeway through the game's own camera, only with -jwCauseView: how far out it stands beside
    // bin 1 for views turned left and right, up and down, with the bins as walls (as it was) and as they are now; a run
    // along it with the real OrbitCamera both ways, with pictures; where the claws are on the screen, at the heights before
    // and now; that the crane's models hang together at their new height; and that no sign's text is left in the map.
    public static partial class RoyalJewelWorkshopFxCheck
    {
        static readonly RaycastHit[] eyeHits = new RaycastHit[16];
        static readonly Collider[] eyeFound = new Collider[8];
        static readonly System.Reflection.FieldInfo PitchField = typeof(OrbitCamera).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        // Where the game's camera comes to rest behind a pawn standing at `feet` (its numbers: `reach` back, 0.6 m up, 0.45 m aside).
        static float RestEye(Vector3 feet, float yaw, float pitch, float reach, out Vector3 eye, out Quaternion turn)
        {
            turn = frame.rotation * Quaternion.Euler(pitch, yaw, 0f);
            Vector3 body = frame.TransformPoint(feet + Vector3.up * CameraSight.FeetBelow), right = turn * Vector3.right, back = turn * Vector3.back;
            Transform own = pawn.transform;
            Vector3 pivot = OrbitCamera.Pivot(body, body + Vector3.up * .6f, right * .45f, .2f, own, eyeHits);
            float d = OrbitCamera.Rest(pivot, back, reach, .2f, own, eyeHits, eyeFound, body, right);
            eye = pivot + back * d;
            if (OrbitCamera.FloorAt != null) eye.y = Mathf.Max(eye.y, OrbitCamera.FloorAt(eye));
            return d;
        }

        static void BinsAreWalls(bool walls)
        {
            foreach (var see in placed.GetComponentsInChildren<CameraSeeThrough>(true)) if (see.name.StartsWith("JW raw-stone heap")) see.enabled = !walls;
            placed.GetComponentInChildren<RoyalJewelWorkshopBinView>(true).enabled = !walls;
        }

        static IEnumerator CauseView()
        {
            int texts = placed.GetComponentsInChildren<TextMesh>(true).Length;
            Check("no signs", texts == 0, texts + " texts in the map");
            var claws = placed.GetComponentsInChildren<RawStoneClaw>().OrderBy(c => c.Index).ToArray();

            // the crane: models at their new height, near and far halves alike
            {
                var names = new Dictionary<string, Bounds>();
                foreach (var r in placed.GetComponentsInChildren<Renderer>(true))
                    if (r.name.StartsWith("claw gantry ") || r.name.StartsWith("claw wall bracket ") || r.name == "JW claw runway" || r.name == "JW claw bridge (beam)" || r.name == "JW claw trolley")
                    {
                        var box = r.bounds;
                        Vector3 min = frame.InverseTransformPoint(box.min), max = frame.InverseTransformPoint(box.max);
                        string key = r.name + (r.transform.parent.name == r.name ? " (far)" : "");
                        if (names.ContainsKey(key)) continue;
                        names[key] = new Bounds((min + max) * .5f, max - min);
                    }
                foreach (var n in names.OrderBy(x => x.Key)) Log("      " + n.Key + ": y " + F(n.Value.min.y) + " .. " + F(n.Value.max.y) + ", x " + F(n.Value.min.x) + " .. " + F(n.Value.max.x) + ", z " + F(n.Value.center.z));
                bool ok = true;
                for (int k = 1; k <= 3; k++)
                    foreach (string far in new[] { "", " (far)" })
                    {
                        if (!names.TryGetValue("claw gantry " + k + far, out var beam) || !names.TryGetValue("claw gantry leg " + k + far, out var leg) || !names.TryGetValue("claw wall bracket " + k + far, out var hold)) { ok = false; continue; }
                        ok &= Mathf.Abs(beam.min.y - (T.ClawRailY + .05f)) < .12f && Mathf.Abs(leg.max.y - beam.min.y) < .25f && Mathf.Abs(leg.min.y) < .15f && Mathf.Abs(hold.max.y - beam.min.y) < .25f;
                    }
                Check("the crane hangs together", ok, "gantries, legs and wall brackets against a rail at " + F(T.ClawRailY));
            }

            // what stands in the west bin where the eye may be now
            foreach (var r in placed.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || r.name.StartsWith("claw ")) continue;
                var c = frame.InverseTransformPoint(r.bounds.center);
                if (c.x > -22.9f && c.x < -17.5f && c.z > 10f && c.z < 29.5f && r.bounds.size.x < 8f && r.bounds.size.z < 8f && frame.InverseTransformPoint(r.bounds.max).y > 1.7f)
                    Log("      in the west bin: " + r.name + " " + c.ToString("F1") + " up to " + F(frame.InverseTransformPoint(r.bounds.max).y));
            }

            Put(V(-29.5f, .1f, 7f));
            for (int i = 0; i < 20; i++) yield return null;
            Physics.SyncTransforms();
            // at rest: every 1.5 m along it, three places across, turned -75 .. 75, three pitches
            // at the round's own 6 m and at the 3.4 m the user has set (settings, camera distance)
            foreach (float reach in new[] { 6f, 3.4f })
            {
            var mean = new float[2];
            var close = new float[2];
            int sunk = 0, within = 0;
            for (int way = 0; way < 2; way++)
            {
                BinsAreWalls(way == 0);
                foreach (float pitch in new[] { 5f, 15f, 30f })
                {
                    string line = "";
                    foreach (float yaw in new[] { -75f, -60f, -45f, -30f, -20f, -10f, 0f, 10f, 20f, 30f, 45f, 60f, 75f })
                    {
                        float sum = 0f, least = 99f;
                        int n = 0;
                        for (float z = 11f; z < 29.6f; z += 1.5f)
                            foreach (float x in new[] { -24.6f, -24f, -23.45f })
                            {
                                float d = RestEye(V(x, 0f, z), yaw, pitch, reach, out Vector3 eye, out _);
                                Vector3 e = frame.InverseTransformPoint(eye);
                                if (way == 1 && e.x > -23f && e.x < -6f && e.z > 10.3f && e.z < 29.2f && e.y < RoyalJewelWorkshopBinView.DustAt(e.x, e.z) + .4f) sunk++;
                                if (way == 1 && CameraSolids.Touches(eye, .15f)) within++;
                                sum += d;
                                least = Mathf.Min(least, d);
                                if (d < reach * .5f) close[way]++;
                                n++;
                            }
                        mean[way] += sum / n / 39f;
                        line += "  " + F(yaw) + ": " + (sum / n).ToString("0.0") + " (" + least.ToString("0.0") + ")";
                    }
                    Log("      " + (way == 0 ? "before" : "now   ") + " " + F(reach) + " m back, pitch " + F(pitch) + ", yaw: mean (least) m" + line);
                }
                close[way] /= 13f * 3f * 3f * 13f;
            }
            Check("camera beside the bin, " + F(reach) + " m back", mean[1] > reach * .95f && close[1] < .02f && sunk == 0 && within == 0, "at rest " + F(mean[0]) + " -> " + F(mean[1]) + " m on average; nearer than half of it in "
                + F(close[0] * 100f) + " -> " + F(close[1] * 100f) + " % of the views; in the dust " + sunk + ", in the raw points " + within);
            }

            // a run along it with the camera itself, turned a little to the left, the claws switched off
            foreach (var c in claws) c.enabled = false;
            var orbit = cam.gameObject.AddComponent<OrbitCamera>();
            orbit.UseRoundNumbers();
            cam.nearClipPlane = .3f;
            float set = 0f;   // the distance it runs at: this PC's own setting
            foreach (float yaw in new[] { -20f, -45f })
                for (int way = 0; way < 2; way++)
                {
                    BinsAreWalls(way == 0);
                    Put(V(-23.7f, .05f, 11f));
                    PitchField.SetValue(orbit, 15f);
                    cam.fieldOfView = 60f;
                    orbit.Follow(driver.FollowTarget, pawn.transform, frame.rotation * Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
                    set = (float)typeof(OrbitCamera).GetField("distance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(orbit);
                    IEnumerator w = Wait(.8f); while (w.MoveNext()) yield return null;
                    float least = 99f, sum = 0f, jump = 0f, was = -1f, rise = 0f, wasY = 0f;
                    int n = 0, shots = 0;
                    double t0 = Time.timeAsDouble;
                    while (Hips.z < 28.6f && Time.timeAsDouble - t0 < 8.0)
                    {
                        Go(new Vector3(Mathf.Clamp(-23.7f - Hips.x, -.4f, .4f), 0f, 1f).normalized);
                        yield return null;
                        float d = Vector3.Distance(cam.transform.position, driver.FollowTarget.position), y = cam.transform.position.y;
                        least = Mathf.Min(least, d);
                        sum += d;
                        n++;
                        if (was >= 0f) { jump = Mathf.Max(jump, Mathf.Abs(d - was)); rise = Mathf.Max(rise, Mathf.Abs(y - wasY)); }
                        was = d;
                        wasY = y;
                        if (shots < 2 && Hips.z > (shots == 0 ? 14.5f : 22f)) { shots++; Shot("cause_" + (way == 0 ? "before" : "now") + "_left" + F(-yaw) + "_" + shots); cam.fieldOfView = 60f; }
                    }
                    driver.SetCommand(default);
                    string what = "a run, turned " + F(-yaw) + " to the left: " + F(sum / Mathf.Max(1, n)) + " m on average, least " + F(least) + ", most in a frame " + F(jump) + " m out or in, " + F(rise) + " m up or down";
                    if (way == 0) Log("      before, " + what);
                    else Check("camera on the run (" + F(-yaw) + ")", least > set * .95f && jump < .25f && rise < .2f, what + " (set to " + F(set) + " m)");
                }

            // turning the view across the wall while standing: nothing may jump
            {
                Put(V(-23.7f, .05f, 20f));
                var yawField = typeof(OrbitCamera).GetField("yaw", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                PitchField.SetValue(orbit, 5f);
                orbit.Follow(driver.FollowTarget, pawn.transform, frame.forward);
                IEnumerator w = Wait(1f); while (w.MoveNext()) yield return null;
                float turn0 = (float)yawField.GetValue(orbit), jump = 0f;
                Vector3 was = cam.transform.position;
                for (int i = 0; i < 120; i++)
                {
                    yawField.SetValue(orbit, turn0 + 80f * Mathf.Sin(i / 120f * Mathf.PI * 2f));
                    yield return null;
                    jump = Mathf.Max(jump, (cam.transform.position - was).magnitude);
                    was = cam.transform.position;
                    if (i == 100) { Shot("cause_now_low_left"); cam.fieldOfView = 60f; }
                }
                // (80 degrees a half second at 6 m: 0.42 m a frame is the turn itself)
                foreach (var (name, z, yaw, reach) in new[] { ("near", 23.8f, -88f, 3.4f), ("far", 23.8f, -88f, 6f), ("dust", 19f, -55f, 6f) })
                {
                    Put(V(-23.7f, .05f, z));
                    for (int i = 0; i < 10; i++) yield return null;
                    orbit.enabled = false;
                    float d = RestEye(V(-23.7f, 0f, z), yaw, 15f, reach, out Vector3 eye, out Quaternion look);
                    cam.transform.SetPositionAndRotation(eye, look);
                    Shot("cause_west_" + name);
                    cam.fieldOfView = 60f;
                    Log("      looking over the pit from z " + F(z) + ", " + F(reach) + " m back: stands " + F(d) + " m off at " + frame.InverseTransformPoint(eye).ToString("F2"));
                    orbit.enabled = true;
                }
                Check("the view turned across the bin", jump < .7f, "most in a frame " + F(jump) + " m");
            }

            // the claws on the screen: behind a pawn on the causeway, 15 degrees down, as the camera starts
            foreach (var c in claws) c.enabled = true;
            cam.fieldOfView = 60f;
            cam.aspect = 16f / 9f;
            foreach (float reach in new[] { 6f, 3.4f })
            {
            float[] seenAll = new float[2];
            for (int way = 0; way < 2; way++)
            {
                double high = way == 0 ? 6 : R.HighY, aim = way == 0 ? 4.6 : R.AimY;
                string line = "";
                foreach (var (name, y, ahead) in new[] { ("over it", aim, 0f), ("leading a runner", aim, 2.6f), ("watching 4 m on", high, 4f), ("watching 6 m on", high, 6f), ("watching 9 m on", high, 9f) })
                {
                    RestEye(V(-24f, 0f, 17f), 0f, 15f, reach, out Vector3 eye, out Quaternion turn);
                    int seen = 0;
                    const int parts = 21;   // from the jaws' tips to the trolley's foot
                    for (int i = 0; i < parts; i++)
                    {
                        Vector3 p = Quaternion.Inverse(turn) * (frame.TransformPoint(V(-24f, (float)y - 1.3f + 1.8f * i / (parts - 1), 17f + ahead)) - eye);
                        if (p.z > 0f && Mathf.Abs(p.y / p.z) < Mathf.Tan(30f * Mathf.Deg2Rad)) seen++;
                    }
                    line += "  " + name + " " + Mathf.RoundToInt(100f * seen / parts) + " %";
                    seenAll[way] += seen / (float)parts / 5f;
                }
                Log("      the claw on the screen, " + F(reach) + " m back, " + (way == 0 ? "before" : "now") + ":" + line);
            }
            Check("the claws are seen, " + F(reach) + " m back", seenAll[1] > seenAll[0] + .15f && seenAll[1] > .5f, F(seenAll[0] * 100f) + " -> " + F(seenAll[1] * 100f) + " % of a claw on the screen on average");
            }

            // the crane as a player sees it: running up the causeway
            {
                BinsAreWalls(false);
                Put(V(-24f, .05f, 10.6f));
                PitchField.SetValue(orbit, 15f);
                orbit.Follow(driver.FollowTarget, pawn.transform, frame.forward);
                for (int i = 0; i < 300 && claws.Any(x => x.State.Phase != JewelClawPhase.Watch); i++) yield return null;
                Shot("crane_0_start"); cam.fieldOfView = 60f;
                var took = new HashSet<JewelClawPhase>();
                double t0 = Time.timeAsDouble;
                while (Time.timeAsDouble - t0 < 6.0 && claws[0].State.Phase != JewelClawPhase.Lift)
                {
                    if (Hips.z < 14f) Go(Vector3.forward); else driver.SetCommand(default);
                    var s = claws[0].State;
                    double since = ObstacleClock.Now - s.Since;
                    if ((s.Phase == JewelClawPhase.Track && since > 1.0 || s.Phase == JewelClawPhase.Lock && since > .3) && took.Add(s.Phase)) { Shot("crane_" + took.Count + "_" + s.Phase); cam.fieldOfView = 60f; }
                    yield return null;
                }
                driver.SetCommand(default);
            }
            Object.DestroyImmediate(orbit);
            cam.nearClipPlane = .05f;
            Put(V(-29.5f, .1f, 7f));
            Aim(V(-15f, 6f, 6f), V(-26f, 4.6f, 20f), 60f);
            for (int i = 0; i < 30; i++) yield return null;
            Shot("crane_3_whole");
            Aim(V(-27f, 2.2f, 12f), V(-31.8f, 6.8f, 16f), 60f);
            yield return null;
            Shot("crane_4_wall");
        }
    }
}
