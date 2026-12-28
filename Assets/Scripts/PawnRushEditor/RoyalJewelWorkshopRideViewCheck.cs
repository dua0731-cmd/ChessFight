using System.Collections;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush.Editor
{
    // R1123 12-27: a ride on its rider's own screen (RoyalJewelWorkshopRideView), only with -jwRideView: up within half a second
    // of being caught and to the end on each light, fuller in a sprint, gone soon after landing and at once when out over the
    // side, never up for another's ride or for who runs under a light; pictures of it and of the same moment without, and
    // what a frame costs with and without. The camera hangs where the game's does while riding (7 m, 68 degrees).
    public static partial class RoyalJewelWorkshopFxCheck
    {
        static void RideEye(JewelBeam beam, Vector3 hips)
        {
            beam.Way.Point(beam.Way.Nearest(hips, out _), out Vector3 dir);
            dir.y = 0f;
            dir = dir.sqrMagnitude > .01f ? dir.normalized : Vector3.forward;
            Aim(hips - dir * 6.6f + Vector3.up * 2.4f, hips + Vector3.up * .6f + dir, 68f);
        }

        static IEnumerator RideView()
        {
            var view = placed.GetComponentInChildren<RoyalJewelWorkshopRideView>();
            var rides = placed.GetComponentInChildren<LightRides>();
            var beams = placed.GetComponentsInChildren<JewelBeam>().OrderBy(b => b.Index).ToArray();
            Check("ride view: made", view != null && view.enabled, view != null ? "runs" : "none");
            if (view == null) yield break;
            RoyalJewelWorkshopRideView.Follow = driver.FollowTarget;
            var drawn = view.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "JW ride view");
            IEnumerator w;
            foreach (var (name, k, sprint) in new[] { ("light 1", 0, false), ("light 1 sprinting", 0, true), ("light 2", 1, false), ("light 3", 2, false) })
            {
                Put(V(0f, .1f, 3.5f));
                RideEye(beams[k], beams[k].Way.Point(0f, out _));
                w = Wait(ClearIn(beams[k], .8f)); while (w.MoveNext()) yield return null;
                float before = view.On;
                int landed = rides.Landed, shots = 0;
                Put(Mouth(beams[k]));
                double t0 = Time.timeAsDouble, began = -1, up = -1, ended = -1, down = -1;
                float least = 9f, with = 0f, without = 0f;
                while (Time.timeAsDouble - t0 < 7.0 && down < 0)
                {
                    double now = Time.timeAsDouble;
                    if (began < 0 && rides.Riding > 0) began = now;
                    if (began > 0 && up < 0 && view.On >= 1f) up = now;
                    if (began > 0 && ended < 0 && rides.Riding == 0) ended = now;
                    if (ended > 0 && view.On <= 0f) down = now;
                    float s = beams[k].Way.Nearest(Hips, out _);
                    if (up > 0 && ended < 0 && s < beams[k].Way.LastLeg - 1f) least = Mathf.Min(least, view.On);
                    beams[k].Way.Point(s, out Vector3 ahead);
                    if (sprint) driver.SetCommand(new CharacterCommand { Sprint = true, Move = frame.TransformDirection(new Vector3(ahead.x, 0f, ahead.z).normalized) });
                    RideEye(beams[k], Hips);
                    float[] at = { .12f, .6f, 1.1f, 1.6f };
                    if (began > 0 && ended < 0 && shots < at.Length && now - began >= at[shots])
                    {
                        yield return null;   // the view put where the camera is now
                        string to = "ride_" + (k + 1) + (sprint ? "s" : "") + "_" + ++shots;
                        Shot(to);
                        if (shots == 2)
                        {
                            with = DrawMs();
                            drawn.enabled = false;
                            Shot(to + "_without");
                            without = DrawMs();
                            drawn.enabled = true;
                        }
                    }
                    yield return null;
                }
                driver.SetCommand(default);
                Check("ride view: " + name, before == 0f && rides.Landed == landed + 1 && up > 0 && up - began < .5 && least >= .99f && down > 0 && down - ended < .8,
                      "up " + F((float)(up - began)) + " s after it is caught, never under " + F(least) + ", gone " + F((float)(down - ended)) + " s after landing; a frame " + F(with) + " ms with, " + F(without) + " without");
            }

            // out over the side
            Put(V(0f, .1f, 3.5f));
            w = Wait(.6f); while (w.MoveNext()) yield return null;
            {
                int fell = rides.FellOut;
                Put(Mouth(beams[0]));
                double t0 = Time.timeAsDouble, off = -1, down = -1;
                while (Time.timeAsDouble - t0 < 5.0 && down < 0)
                {
                    beams[0].Way.Point(5f, out Vector3 dir);
                    driver.SetCommand(rides.Riding > 0 ? new CharacterCommand { Move = frame.TransformDirection(Vector3.Cross(Vector3.up, dir).normalized) } : default);
                    if (off < 0 && rides.FellOut > fell) off = Time.timeAsDouble;
                    if (off > 0 && view.On <= 0f) down = Time.timeAsDouble;
                    RideEye(beams[0], Hips);
                    yield return null;
                }
                driver.SetCommand(default);
                Check("ride view: over the side", down > 0 && down - off < .5, "gone " + F((float)(down - off)) + " s after");
            }

            // another's ride: this screen follows somebody else
            {
                var still = new GameObject("somebody else").transform;
                RoyalJewelWorkshopRideView.Follow = still;
                Put(V(0f, .1f, 3.5f));
                w = Wait(.6f); while (w.MoveNext()) yield return null;
                Put(Mouth(beams[0]));
                double t0 = Time.timeAsDouble;
                float most = 0f;
                bool rode = false;
                while (Time.timeAsDouble - t0 < 2.0) { most = Mathf.Max(most, view.On); rode |= rides.Riding > 0; yield return null; }
                Check("ride view: not for another's ride", rode && most == 0f, "ridden " + rode + ", up to " + F(most));
                Object.Destroy(still.gameObject);
            }
            RoyalJewelWorkshopRideView.Follow = null;
            Put(V(0f, .1f, 3.5f));
            w = Wait(.5f); while (w.MoveNext()) yield return null;
        }
    }
}
