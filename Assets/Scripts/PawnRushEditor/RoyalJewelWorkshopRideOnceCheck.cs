using System;
using System.Collections;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;

namespace ChessFight.PawnRush.Editor
{
    // R1123 12-27: a light ridden to its end does not take the same pawn again (LightRides.Used), only with -jwRideOnce: each
    // jewel's light and both prisms' right rings carry it once; back in the mouth it stays, and walking on off the plate's front it
    // falls; one let fall on the way is taken again; so is one that starts over, one the checkpoint beyond never counted for, and
    // anybody else; and a PC that takes the judging over goes on refusing whoever is beyond.
    public static partial class RoyalJewelWorkshopFxCheck
    {
        sealed class Stander : MonoBehaviour, ICharacterDriver
        {
            public Transform FollowTarget => transform;
            public void SetCommand(in CharacterCommand command) { }
            public void Teleport(Vector3 position, Quaternion rotation) { }
        }

        // (as it would walk there: nothing forgotten)
        static void Back(Vector3 feet)
        {
            driver.SetCommand(default);
            driver.Teleport(frame.TransformPoint(feet), frame.rotation);
        }

        static IEnumerator RideOnce()
        {
            var rides = placed.GetComponentInChildren<LightRides>();
            var beams = placed.GetComponentsInChildren<JewelBeam>().OrderBy(b => b.Index).ToArray();
            var prisms = placed.GetComponentInChildren<PrismFrames>();
            var yard = V(0f, .1f, 3.5f);
            Vector3 Ring(int k) { prisms.Mouth(k, out Vector3 m, out _, out Quaternion _); return V(m.x, (k < PrismFrames.PerPrism ? B.PolishY : B.ShelfY) + .1f, m.z); }
            int r1 = prisms.RightOf(0), r2 = PrismFrames.PerPrism + prisms.RightOf(1);
            var lights = new (string name, int light, Func<Vector3> mouth, JewelBeam beam)[]
            {
                ("light 1", 0, () => Mouth(beams[0]), beams[0]), ("light 2", 1, () => Mouth(beams[1]), beams[1]), ("light 3", 2, () => Mouth(beams[2]), beams[2]),
                ("prism 1's right ring", LightRides.JewelLights + r1, () => Ring(r1), null), ("prism 2's right ring", LightRides.JewelLights + r2, () => Ring(r2), null),
            };
            IEnumerator w;
            Put(yard);
            w = Wait(1.4f); while (w.MoveNext()) yield return null;
            foreach (var (name, light, mouth, beam) in lights)
            {
                if (beam != null) { w = Wait(ClearIn(beam, .1f)); while (w.MoveNext()) yield return null; }
                int landed = rides.Landed;
                bool before = rides.Used(driver, light);
                Back(mouth());
                w = Till(() => rides.Landed > landed, 7f); while (w.MoveNext()) yield return null;
                bool carried = rides.Landed == landed + 1;
                w = Wait(1.4f); while (w.MoveNext()) yield return null;    // (it stands on the landing; no light's hold is on it)
                bool used = rides.Used(driver, light);
                Back(mouth());
                bool again = false;
                for (double until = Time.timeAsDouble + 2.0; Time.timeAsDouble < until;) { again |= rides.IsRiding(driver); yield return null; }
                float still = Hips.y;
                Check("ride once: " + name, !before && carried && used && !again && rides.Landed == landed + 1 && still > mouth().y,
                      "carried " + carried + ", then used " + used + "; back in its mouth 2 s: taken again " + again);
            }

            // back at light 3 and on off the plate's front: down into the vat, not onto the light
            {
                int landed = rides.Landed, fell = 0;
                Action<ICharacterDriver, KillVolume> count = (d, v) => { if (d == driver) fell++; };
                KillVolume.Entered += count;
                Back(Mouth(beams[2]));
                Vector3 way = beams[2].MouthWay(0.0);
                bool again = false;
                for (double until = Time.timeAsDouble + 6.0; Time.timeAsDouble < until && fell == 0;) { Go(way); again |= rides.IsRiding(driver); yield return null; }
                driver.SetCommand(default);
                KillVolume.Entered -= count;
                Check("ride once: on off the plate's front", fell > 0 && !again && rides.Landed == landed, "into the vat " + (fell > 0) + ", taken " + again);
            }

            // a PC that takes the judging over
            {
                Put(B.Land1 + Vector3.up * .1f);       // beyond light 1, and nobody here knows how
                w = Wait(1.4f); while (w.MoveNext()) yield return null;
                bool unknown = !rides.Used(driver, 0);
                ObstacleClock.Authority = false;
                w = Wait(.3f); while (w.MoveNext()) yield return null;
                ObstacleClock.Authority = true;
                w = Wait(.1f); while (w.MoveNext()) yield return null;
                bool known = rides.Used(driver, 0) && !rides.Used(driver, 1);
                Back(Mouth(beams[0]));
                bool again = false;
                for (double until = Time.timeAsDouble + 1.5; Time.timeAsDouble < until;) { again |= rides.IsRiding(driver); yield return null; }
                Check("ride once: the judging taken over", unknown && known && !again, "known only after it " + (unknown && known) + ", taken again " + again);
            }

            // starting over: the light takes it; let fall, it takes it again
            {
                Put(yard);
                w = Wait(1.4f); while (w.MoveNext()) yield return null;
                int fell = rides.FellOut, landed = rides.Landed;
                Back(Mouth(beams[0]));
                beams[0].Way.Point(5f, out Vector3 dir);
                Vector3 aside = Vector3.Cross(Vector3.up, dir).normalized;
                for (double until = Time.timeAsDouble + 4.0; Time.timeAsDouble < until && rides.FellOut == fell;)
                {
                    if (rides.IsRiding(driver)) Go(aside);
                    yield return null;
                }
                bool over = rides.FellOut == fell + 1;
                Back(yard);
                w = Wait(1.4f); while (w.MoveNext()) yield return null;
                Back(Mouth(beams[0]));
                w = Till(() => rides.Landed > landed, 7f); while (w.MoveNext()) yield return null;
                Check("ride once: started over, then let fall", over && rides.Landed == landed + 1, "fell out " + over + ", carried after it " + (rides.Landed == landed + 1));
            }

            // the checkpoint beyond not reached (knocked off the landing at once): the light is still the way over
            {
                Put(yard);
                rides.Arrived(driver, 0);
                Check("ride once: not before the checkpoint beyond", !rides.Used(driver, 0), "used " + rides.Used(driver, 0));
                var other = new GameObject("somebody else");
                Check("ride once: nobody else's", !rides.Used(other.AddComponent<Stander>(), 0), "");
                UnityEngine.Object.Destroy(other);
            }
            Put(yard);
            w = Wait(.5f); while (w.MoveNext()) yield return null;
        }
    }
}
