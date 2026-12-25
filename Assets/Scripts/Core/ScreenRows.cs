using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    /// <summary>
    /// R1174: the rows of notices that share one edge of the screen, so that none is drawn over another. Every notice says
    /// each frame who it is, its order from the edge, how far from the edge it stands when alone and how tall it is; it gets
    /// back how far from the edge to stand now: past every notice of a lower order that is up. Pure, tested
    /// (NetworkCoreTests); the screen's own part is Game/HudRows.cs. One caller at a time (OnGUI, the main thread).
    /// </summary>
    public sealed class ScreenRows
    {
        sealed class Row
        {
            public string Id;
            public int Order, Frame;
            public float Alone, Tall, Gap;
        }

        readonly List<Row> rows = new List<Row>();   // by order, then by id: the same places whoever draws first

        public void Clear() => rows.Clear();

        /// <summary>The distance from the edge for this notice in this frame. A notice stays counted for the frame after its
        /// last call, as the ones drawn before it in a frame know it from the frame before.</summary>
        public float Place(string id, int order, float alone, float tall, float gap, int frame)
        {
            Row mine = null;
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                var row = rows[i];
                if (row.Id == id) mine = row;
                else if (!Up(row, frame)) rows.RemoveAt(i);
            }
            if (mine == null) rows.Add(mine = new Row { Id = id });
            mine.Order = order;
            mine.Alone = alone;
            mine.Tall = Math.Max(0f, tall);
            mine.Gap = Math.Max(0f, gap);
            mine.Frame = frame;
            rows.Sort(Compare);
            float free = float.NegativeInfinity;
            foreach (var row in rows)
            {
                float at = Math.Max(free, row.Alone);
                if (row == mine) return at;
                free = at + row.Tall + row.Gap;
            }
            return alone;
        }

        /// <summary>How far from the edge the notices that are up reach.</summary>
        public float Reach(int frame)
        {
            float free = float.NegativeInfinity, reach = 0f;
            foreach (var row in rows)
            {
                if (!Up(row, frame)) continue;
                float at = Math.Max(free, row.Alone);
                reach = at + row.Tall;
                free = reach + row.Gap;
            }
            return reach;
        }

        // (A frame number ahead of now is from before the counter began again: not up.)
        static bool Up(Row row, int frame) => row.Frame <= frame && row.Frame >= frame - 1;

        static int Compare(Row a, Row b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Id, b.Id);
    }
}
