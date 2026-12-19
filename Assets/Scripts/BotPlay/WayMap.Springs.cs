using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Springs (LaunchPad with a period: the banquet's kettledrums): it fires when the clock crosses its beat and throws
    // whatever is on its head that moment onto its landing spot - with SameThrow, as far from it as it stood from the head's
    // middle - on a plain-gravity arc that cannot be steered. So from every place on the head a way to where that lands,
    // gone at the beat only. (A pad that fires every step is the same, gone at once.)
    public sealed partial class WayMap
    {
        void SpringLinks()
        {
            double now = ObstacleClock.Now;
            float g = Mathf.Max(.1f, -Physics.gravity.y);
            int pads = 0, made = 0;
            foreach (var pad in Object.FindObjectsByType<LaunchPad>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var box = pad.GetComponent<BoxCollider>();
                if (box == null || !box.enabled) continue;
                var b = box.bounds;
                float y = pad.Surface.y;
                var beat = pad.Period > 0f ? new Beat { Take = now + pad.SecondsToFire, Cycle = pad.Period, Window = .05f } : null;
                int x0 = Mathf.Max(0, Ix(b.min.x)), x1 = Mathf.Min(w - 1, Ix(b.max.x)), z0 = Mathf.Max(0, Iz(b.min.z)), z1 = Mathf.Min(h - 1, Iz(b.max.z));
                int before = made;
                for (int iz = z0; iz <= z1; iz++)
                    for (int ix = x0; ix <= x1; ix++)
                        for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                        {
                            if (Shut[n] || P[n].y < y - .25f || P[n].y > y + .45f) continue;
                            var land = pad.LandingFor(P[n]);
                            int to = NodeNear(land, .5f, .6f);
                            if (to < 0 || to == n || Shut[to]) continue;
                            float air = LaunchPad.ArcSeconds(land.y - P[n].y, pad.Clearance, g);
                            int l = AddLink(n, to, How.Throw, air, 0f, air + .4f + (Edge[to] < .5f ? 1f : 0f));
                            if (beat != null) beats[l] = beat;
                            made++;
                        }
                if (made > before) pads++;
            }
            if (made > 0) BuildText += $" springs={pads}/{made}";
        }
    }
}
