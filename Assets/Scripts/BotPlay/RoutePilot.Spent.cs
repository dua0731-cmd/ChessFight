using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // -botRouteWhy: where a bot's seconds and metres go - what it was at, and on its feet along its way what kept it from
    // travelling by a dive (RoutePilot.Hops.cs) - told every ten seconds (route_time).
    public sealed partial class RoutePilot
    {
        const double SpentTold = 10.0;
        const float SpentCell = 10f;                  // m: by the squares of the course it was in
        readonly Dictionary<string, Vector2> spent = new Dictionary<string, Vector2>();
        string keptBy = "", keptNow;
        double keptTill, keptAt = -1, spentAt = -1, spentNext;
        Vector3 spentFrom;

        void Kept(string why, double T) { keptNow = why; keptAt = T; }

        void Spend(double T)
        {
            float secs = spentAt < 0 ? 0f : (float)(T - spentAt), far = spentAt < 0 ? 0f : Flat(hips - spentFrom).magnitude;
            spentAt = T;
            spentFrom = hips;
            if (far > 8f) return;
            string key = secs > .12f ? "limp" : bounding ? "hop" : leaping ? "leap" : keptAt == T ? "foot: " + keptNow : going || clip == null ? Intent : "to start: " + Intent;
            // (S: at a sprint, T: out of breath, 0: standing, P: a run with a third of its breath or more, p: with less)
            if (secs <= .12f && ground) key += me.Sprinting ? " S" : exhausted ? " T" : Flat(vel).magnitude < 1f ? " 0" : breath > .35f ? " P" : " p";
            var at = hips - course.Origin;
            key = Mathf.RoundToInt(at.x / SpentCell) + "," + Mathf.RoundToInt(at.z / SpentCell) + ":" + key;
            spent.TryGetValue(key, out var sum);
            spent[key] = sum + new Vector2(secs, far);
            if (T < spentNext) return;
            bool first = spentNext <= 0;
            spentNext = T + SpentTold;
            if (first) return;
            var text = new StringBuilder();
            foreach (var x in spent)
                text.Append(text.Length > 0 ? "|" : "").Append(x.Key).Append('=').Append(x.Value.x.ToString("0.00", CultureInfo.InvariantCulture)).Append('/').Append(x.Value.y.ToString("0.0", CultureInfo.InvariantCulture));
            world.Line("route_time")?.S("bot", name).S("spent", text.ToString()).End();
            spent.Clear();
        }
    }
}
