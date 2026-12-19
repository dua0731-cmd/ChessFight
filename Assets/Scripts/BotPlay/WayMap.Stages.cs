using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // -botWayPartial with more than one break (왕실 옷방, 국왕 집무실, s2 12-19: the map's way began only on the last platform -
    // route_way "0m- 180m+", "0m- 252m+" - so FindPartial's one break, just before it, left the whole section to the route's
    // rules, and the terraces' ladders, which the map does have, were never climbed: 12 bots of 12 walked into the pier
    // between two wardrobes until rescued). A stage is FindPartial again from the way found so far: the route's first stretch
    // with a way, the floor with no way just before it its goals at the greatest seconds so far and 60 more, the field
    // relaxed and the decks solved again - till the route's start has a way, or no floor before the stretch is left. Each
    // stage's seconds are above every way behind it, so a node's seconds tell which break its way ends at (StageOf), and the
    // route's rules take a bot over that break alone (PawnRushBotRunner.RouteOnlyFor through WayWorld.PartialValue).
    public sealed partial class WayMap
    {
        public struct Stage
        {
            public float At, From;     // the break's seconds; the route's metre where the way goes on past it
            public List<int> Goals;
        }

        // Stage 0 is FindPartial's own (PartialAt, PartialFrom, PartGoals); the rest are added by NextStage.
        public readonly List<Stage> Stages = new List<Stage>();
        const int StagesMost = 10;
        const float StageReach = 120f;

        // One more break before the way found so far; false: the start has a way now, or there is none to add.
        bool NextStage()
        {
            if (PartialAt < 0f || route == null || route.Count < 2) return false;
            if (Stages.Count == 0) Stages.Add(new Stage { At = PartialAt, From = PartialFrom, Goals = new List<int>(PartGoals) });
            if (Stages.Count >= StagesMost) return false;
            int s0 = NodeNear(At(0f), 2f, 2f);
            if (s0 >= 0 && V[s0] < Reached) { PartialNote += " stages=" + Stages.Count + " start_ok"; return false; }
            float length = RouteLength(), plus = -1f;
            for (float m = 1f; m <= length; m += .5f)
            {
                int n = NodeNear(At(m), 2.5f, 1.6f);
                if (n >= 0 && V[n] < Reached) { plus = m; break; }
            }
            // (no new stretch: the last stage's goals are as far back as the route's way goes)
            if (plus < 0f || plus >= Stages[Stages.Count - 1].From - .25f) { PartialNote += " stages=" + Stages.Count + " stuck_m=" + plus.ToString("0.#"); return false; }
            float top = 0f;
            for (int i = 0; i < N; i++) if (V[i] < Reached && V[i] > top) top = V[i];
            float at = top + 60f, found = -1f;
            // (20 m back as FindPartial looks; then further: the wardrobe's route crosses the 65 m drop between the two lanes
            // of chests down its middle, where no floor lies within the band's 2.5 m - the top gallery is the floor before it)
            for (float m = plus - .5f; m >= Mathf.Max(0f, plus - 20f) && found < 0f; m -= .5f)
                if (Band(m, -1f)) found = m;
            for (float m = plus - 20.5f; m >= Mathf.Max(0f, plus - StageReach) && found < 0f; m -= .5f)
                if (Band(m, -1f)) found = m;
            if (found < 0f) { PartialNote += " stages=" + Stages.Count + " no_goals_m=" + plus.ToString("0.#"); return false; }
            // (Band adds to PartGoals: this stage's are those it adds now)
            int first = PartGoals.Count;
            for (float m = Mathf.Max(0f, found - 2.5f); m <= found + 1e-3f; m += .5f) Band(m, at);
            var goals = PartGoals.GetRange(first, PartGoals.Count - first);
            PartGoals.RemoveRange(first, PartGoals.Count - first);
            if (goals.Count == 0) { PartialNote += " stages=" + Stages.Count + " empty_m=" + plus.ToString("0.#"); return false; }
            Stages.Add(new Stage { At = at, From = plus, Goals = goals });
            Relax(goals);
            var g = P[goals[0]];
            PartialNote += " | s" + (Stages.Count - 1) + " plus_m=" + plus.ToString("0.#") + " band_m=" + Mathf.Max(0f, found - 2.5f).ToString("0.#") + "-"
                           + found.ToString("0.#") + " at_s=" + at.ToString("0") + " goals=" + goals.Count + " goal0=(" + g.x.ToString("0.#") + ","
                           + g.y.ToString("0.#") + "," + g.z.ToString("0.#") + ")";
            world.Line("way_stage")?.I("sec", Section).I("stage", Stages.Count - 1).F("plus_m", plus, "0.#").F("band_m", found, "0.#").F("at_s", at, "0")
                 .I("goals", goals.Count).S("goal0", g.x.ToString("0.#") + "," + g.y.ToString("0.#") + "," + g.z.ToString("0.#")).End();
            return true;
        }

        // The stages past the first after a refield (RePartial does the first).
        void ReStages()
        {
            for (int s = 1; s < Stages.Count; s++)
            {
                var from = new List<int>();
                foreach (int g in Stages[s].Goals) if (V[g] >= Reached) { V[g] = Stages[s].At; from.Add(g); }
                if (from.Count > 0) Relax(from);
            }
        }

        // The break a way with `v` seconds ends at: the stage with the greatest seconds not over v (and a little); none (v is a
        // way past every break, or there are no stages past the first): `at` and `from` stay as they are.
        public void StageOf(float v, ref float at, ref float from)
        {
            if (Stages.Count < 2 || v >= Reached) return;
            int best = -1;
            for (int s = 0; s < Stages.Count; s++)
                if (Stages[s].At <= v + .01f && (best < 0 || Stages[s].At > Stages[best].At)) best = s;
            if (best < 0) return;
            at = Stages[best].At;
            from = Stages[best].From;
        }
    }
}
