using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    /// <summary>R1142: what the matches since the lobby last told it did for the challenges (CourtInventory): which were reached, and
    /// which of those not yet reached came on. Several matches may end before the lobby is seen again (a rematch).</summary>
    public sealed class GoalNews
    {
        readonly int[] before = new int[CourtInventory.Goals], now = new int[CourtInventory.Goals];
        readonly List<int> reached = new List<int>();
        bool any;

        /// <summary>Reached and not told yet, in the challenges' own order.</summary>
        public IReadOnlyList<int> Reached => reached;

        public static int[] Read(CourtInventory closet)
        {
            var all = new int[CourtInventory.Goals];
            for (int i = 0; i < all.Length; i++) all[i] = closet.Progress(i);
            return all;
        }

        /// <summary>One match: how far each was before it (Read), and the collection after it.</summary>
        public void Note(int[] was, CourtInventory closet)
        {
            for (int i = 0; i < now.Length; i++)
            {
                if (!any) before[i] = was[i];
                now[i] = closet.Progress(i);
                if (was[i] < CourtInventory.Target(i) && now[i] >= CourtInventory.Target(i) && !reached.Contains(i)) reached.Add(i);
            }
            reached.Sort();
            any = true;
        }

        public void Told(int goal) => reached.Remove(goal);

        /// <summary>The unfinished challenge that came on, the one nearest its end if several; told once.</summary>
        public bool TakeStep(out int goal, out int from, out int to)
        {
            goal = -1;
            from = to = 0;
            if (!any) return false;
            any = false;
            float most = -1f;
            for (int i = 0; i < now.Length; i++)
            {
                float share = now[i] / (float)CourtInventory.Target(i);
                if (now[i] <= before[i] || share >= 1f || share <= most) continue;
                most = share;
                goal = i;
                from = before[i];
                to = now[i];
            }
            return goal >= 0;
        }

        public void Clear()
        {
            any = false;
            reached.Clear();
        }
    }
}
