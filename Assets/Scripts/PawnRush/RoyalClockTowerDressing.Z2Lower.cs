using System;
using System.Collections.Generic;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;

namespace ChessFight.PawnRush
{
    // Z2 (ct-lower, R1098, 12-14): the pendulum pit, the stair, the machine room and the oil store over the graybox
    // (ArtSource/PawnRush/RoyalClockTowerModels/ct_z2_export.py, PLAN.md 6). The people's spots (the clockmakers, the
    // oiler) are left as the builder made them: the user brings the people from Tripo.
    // The hangs are found by AllHangs (RoyalClockTowerDressing.cs) through the static Hang[] field Z2 below.
    public sealed partial class RoyalClockTowerDressing
    {
        static readonly Hang[] Z2 =
        {
            // ---- in the section's frame
            new Hang { zone = "z2", model = "z2_ground_floor",
                       covers = new[] { "CT ground floor (south)*", "CT ground floor (north)*", "CT sand pit" } },
            new Hang { zone = "z2", model = "z2_causeways", covers = new[] { "CT causeway (*" } },
            new Hang { zone = "z2", model = "z2_weight_wall", covers = new[] { "CT weight wall (*", "CT weight channel" } },
            new Hang { zone = "z2", model = "z2_pendulum_suspension", covers = new[] { "CT pendulum's suspension beam" } },
            new Hang { zone = "z2", model = "z2_stair",
                       covers = new[] { "CT stair flight *", "CT flight 2's rail", "CT flight 3's rail", "CT stair landing A",
                                        "CT landing A's*", "CT machine room landing*", "CT drums' south platform",
                                        "CT south platform's*" } },
            new Hang { zone = "z2", model = "z2_machine_room",
                       covers = new[] { "CT bearing block*", "CT drums' north platform*", "CT drums' arbor",
                                        "CT clockmakers' floor*", "CT clockmakers' rail", "CT escapement frame*",
                                        "CT escape wheel", "CT centre wheel", "CT striking wheel", "CT clock shaft *" } },
            new Hang { zone = "z2", model = "z2_oil_store",
                       covers = new[] { "CT oil store*", "CT oiler's ladder *", "CT ladder rung", "CT oil cask",
                                        "CT loft stair*" } },
            new Hang { zone = "z2", model = "z2_props" },

            // ---- riding their devices (each FBX written in its builder object's frame)
            new Hang { zone = "z2", model = "z2_pendulum", on = "CT pendulum pivot", under = "CT pendulum pivot",
                       covers = new[] { "CT pendulum rod", "CT pendulum lens", "CT pendulum lens boss" } },
            new Hang { zone = "z2", model = "z2_drum_staves", on = "CT winding drum 1 staves", under = "CT winding drum 1 staves",
                       covers = new[] { "CT drum stave", "CT drum hoop" } },
            new Hang { zone = "z2", model = "z2_drum_staves", on = "CT winding drum 2 staves", under = "CT winding drum 2 staves",
                       covers = new[] { "CT drum stave", "CT drum hoop" } },
            new Hang { zone = "z2", model = "z2_drum_staves", on = "CT winding drum 3 staves", under = "CT winding drum 3 staves",
                       covers = new[] { "CT drum stave", "CT drum hoop" } },
            new Hang { zone = "z2", model = "z2_drum_core", on = "CT winding drum 1", covers = new[] { "CT winding drum 1 body" } },
            new Hang { zone = "z2", model = "z2_drum_core", on = "CT winding drum 2", covers = new[] { "CT winding drum 2 body" } },
            new Hang { zone = "z2", model = "z2_drum_core", on = "CT winding drum 3", covers = new[] { "CT winding drum 3 body" } },
            new Hang { zone = "z2", model = "z2_weight", on = "CT weight 1", under = "CT weight 1", covers = new[] { "CT weight 1 *" } },
            new Hang { zone = "z2", model = "z2_weight", on = "CT weight 2", under = "CT weight 2", covers = new[] { "CT weight 2 *" } },
            new Hang { zone = "z2", model = "z2_weight", on = "CT weight 3", under = "CT weight 3", covers = new[] { "CT weight 3 *" } },
            // (12-16) the weights' running blocks - the drum's fall, the clock's fall (WindingDrum stretches both and slides
            // their rope), the sheave, the clock barrel (it turns them) - and the cranks with their pinions (WindingDrum turns
            // them; each handle rides its crank)
            new Hang { zone = "z2", model = "z2_weight_rope", on = "CT weight 1 rope", under = "CT weight 1 rope", covers = new[] { "CT weight 1 line" } },
            new Hang { zone = "z2", model = "z2_weight_rope", on = "CT weight 2 rope", under = "CT weight 2 rope", covers = new[] { "CT weight 2 line" } },
            new Hang { zone = "z2", model = "z2_weight_rope", on = "CT weight 3 rope", under = "CT weight 3 rope", covers = new[] { "CT weight 3 line" } },
            new Hang { zone = "z2", model = "z2_weight_clock_rope", on = "CT weight 1 clock rope", under = "CT weight 1 clock rope", covers = new[] { "CT weight 1 clock line" } },
            new Hang { zone = "z2", model = "z2_weight_clock_rope", on = "CT weight 2 clock rope", under = "CT weight 2 clock rope", covers = new[] { "CT weight 2 clock line" } },
            new Hang { zone = "z2", model = "z2_weight_clock_rope", on = "CT weight 3 clock rope", under = "CT weight 3 clock rope", covers = new[] { "CT weight 3 clock line" } },
            new Hang { zone = "z2", model = "z2_weight_sheave", on = "CT weight 1 sheave" },
            new Hang { zone = "z2", model = "z2_weight_sheave", on = "CT weight 2 sheave" },
            new Hang { zone = "z2", model = "z2_weight_sheave", on = "CT weight 3 sheave" },
            new Hang { zone = "z2", model = "z2_clock_barrel", on = "CT clock barrel 1", covers = new[] { "CT clock barrel 1 drum" } },
            new Hang { zone = "z2", model = "z2_clock_barrel", on = "CT clock barrel 2", covers = new[] { "CT clock barrel 2 drum" } },
            new Hang { zone = "z2", model = "z2_clock_barrel", on = "CT clock barrel 3", covers = new[] { "CT clock barrel 3 drum" } },
            new Hang { zone = "z2", model = "z2_crank", on = "CT crank 1", under = "CT crank 1",
                       covers = new[] { "CT crank shaft 1", "CT crank wheel 1" } },
            new Hang { zone = "z2", model = "z2_crank", on = "CT crank 2", under = "CT crank 2",
                       covers = new[] { "CT crank shaft 2", "CT crank wheel 2" } },
            new Hang { zone = "z2", model = "z2_crank", on = "CT crank 3", under = "CT crank 3",
                       covers = new[] { "CT crank shaft 3", "CT crank wheel 3" } },
            // The crank handles: WindingDrum paints the grey handle three ways (winding, resting, warning); Hang.warn would
            // call every change from the first a warning, so Z2CrankWarnings (below) follows the warning colour only.
            new Hang { zone = "z2", model = "z2_crank_handle", on = "CT crank handle 1", covers = new[] { "CT crank handle 1" } },
            new Hang { zone = "z2", model = "z2_crank_handle", on = "CT crank handle 2", covers = new[] { "CT crank handle 2" } },
            new Hang { zone = "z2", model = "z2_crank_handle", on = "CT crank handle 3", covers = new[] { "CT crank handle 3" } },
        };

        // (12-16) A weight's two falls are stretched with their hosts (WindingDrum scales them as the weight moves): HangOn
        // undoes a host's scale at hanging time, so the model's pivot is put back to 1 - the rope follows the host whenever
        // it hangs.
        static readonly Action<RoyalClockTowerDressing> Z2Ropes = d =>
        {
            for (int i = 1; i <= 3; i++)
            {
                foreach (var host in d.FindAll("CT weight " + i + " rope"))
                    if (ModelOn(host, "z2_weight_rope") is Transform model) model.localScale = Vector3.one;
                foreach (var host in d.FindAll("CT weight " + i + " clock rope"))
                    if (ModelOn(host, "z2_weight_clock_rope") is Transform model) model.localScale = Vector3.one;
            }
        };

        static readonly Action<RoyalClockTowerDressing> Z2Cranks = d =>
        {
            var watch = d.gameObject.AddComponent<Z2CrankWarnings>();
            for (int i = 1; i <= 3; i++)
                foreach (var host in d.FindAll("CT crank handle " + i))
                {
                    var model = ModelOn(host, "z2_crank_handle");
                    if (model != null && host.TryGetComponent<Renderer>(out var grey)) watch.Add(grey, model);
                }
        };
    }

    // The crank handles' models show the warning look only while the grey handle wears Look.Comb.
    [DefaultExecutionOrder(1001)]
    sealed class Z2CrankWarnings : MonoBehaviour
    {
        readonly List<Renderer> greys = new List<Renderer>();
        readonly List<List<Renderer>> views = new List<List<Renderer>>();
        readonly List<bool> warned = new List<bool>();

        public void Add(Renderer grey, Transform model)
        {
            greys.Add(grey);
            views.Add(null);
            warned.Add(false);
            models.Add(model);
        }

        readonly List<Transform> models = new List<Transform>();

        void LateUpdate()
        {
            var comb = Look.Comb;
            for (int i = 0; i < greys.Count; i++)
            {
                bool now = greys[i] != null && greys[i].sharedMaterial == comb;
                if (now == warned[i] && !now) continue;
                if (views[i] == null)
                {
                    views[i] = new List<Renderer>();
                    if (models[i] != null) views[i].AddRange(models[i].GetComponentsInChildren<Renderer>(true));
                }
                PortraitGalleryWarnLook.Set(views[i], now ? 1f : 0f, now ? .5f : 0f);
                warned[i] = now;
            }
        }
    }
}
