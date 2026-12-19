using System;

namespace ChessFight.BotPlay
{
    // A search cut at its time budget (WayMap.SearchCutMs, real time and -botWayBudgets) ends at "the safest place found so
    // far", which in a dense timed field is where the bot already stands: it stopped there. s7 royal carriage yard, the
    // timber crane field (world z 98 - 109): 63 of 311 plans "time_safest", one step; the full searches between them found a
    // way (a wait, then on), and the next cut one threw it away - the bot stood until the safety net (5 no_progress there;
    // whole matches mr1: way_idle "time_safest", one step, for 8 - 32 s at (0..6, 0, 100..102)). Now a cut search that
    // only rests keeps the plan it had - one a whole search made, not yet run out, whose next steps the map still finds
    // clear - and the next search may find better.
    public sealed partial class WayPilot
    {
        readonly WayPlan keptPlan = new WayPlan();
        public int PlansKept;

        // (before the search: the plan it has)
        void KeepPlanSave()
        {
            keptPlan.Ok = plan.Ok;
            if (!plan.Ok) return;
            keptPlan.Boards = plan.Boards;
            keptPlan.Rests = plan.Rests;
            keptPlan.T0 = plan.T0;
            keptPlan.Speed = plan.Speed;
            keptPlan.Cost = plan.Cost;
            keptPlan.Board = plan.Board;
            keptPlan.BoardAt = plan.BoardAt;
            keptPlan.Why = plan.Why;
            keptPlan.Path.Clear();
            keptPlan.Path.AddRange(plan.Path);
        }

        // (after it: a cut one that rests gives way to the kept plan, if that is still good)
        void KeepPlanOnCut(double T)
        {
            if (!plan.Ok || !plan.Rests || !plan.Why.StartsWith("time", StringComparison.Ordinal)) return;
            if (!keptPlan.Ok || keptPlan.Boards || keptPlan.Path.Count < 2 || keptPlan.Why.StartsWith("time", StringComparison.Ordinal)
                || keptPlan.Why.EndsWith("safest", StringComparison.Ordinal)) return;
            float tau = (float)(T - keptPlan.T0);
            if (tau < 0f || tau > 3.5f || keptPlan.Last.At < tau) return;
            // its steps from now on (the next 2 s) still clear on the map
            long k0 = (long)Math.Floor(T / WayMap.Dt);
            foreach (var s in keptPlan.Path)
            {
                if (s.At < tau - .3f || s.At > tau + 2f) continue;
                long k = (long)Math.Floor((keptPlan.T0 + s.At) / WayMap.Dt);
                if (k < k0) k = k0;
                if (map.Blocked(s.Node, k) || map.HighAt(s.Node, k)) return;
            }
            string cut = plan.Why;
            plan.Ok = true;
            plan.Boards = keptPlan.Boards;
            plan.Rests = keptPlan.Rests;
            plan.T0 = keptPlan.T0;
            plan.Speed = keptPlan.Speed;
            plan.Cost = keptPlan.Cost;
            plan.Board = keptPlan.Board;
            plan.BoardAt = keptPlan.BoardAt;
            plan.Why = keptPlan.Why;
            plan.Path.Clear();
            plan.Path.AddRange(keptPlan.Path);
            PlansKept++;
            if (PlansKept % 20 == 1)
                world.Line("way_plan_kept")?.S("bot", name).I("sec", section).S("cut", cut).F("age_s", tau, "0.##").I("steps", plan.Path.Count)
                     .I("kept", PlansKept).V("pos", feet).End();
        }
    }
}
