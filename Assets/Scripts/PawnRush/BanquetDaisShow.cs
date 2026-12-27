using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal dais on the dressed hall (대연회장 연출 R845): the head tables' candelabra burn (R843's flame on every wick
    // of bh_head_tables' "BH3 head candelabra", a soft halo behind each, a warm light over each table). The confetti, the
    // flash and the fanfare for whoever reached the balcony are gone (R1176, the user 12-24: "마지막에 통과하면 나오는
    // 빵파레는 없애줘").
    [DefaultExecutionOrder(205)]
    public sealed class BanquetDaisShow : MonoBehaviour
    {
        const float Glow = 2f;

        BanquetShowKit.Flames flames;
        Light[] tableLights = new Light[0];
        Transform frame;

        public int Candles => flames != null ? flames.Count : 0;

        public void Configure(GrandBanquetHallDressing dressing)
        {
            frame = dressing.transform;
            var holder = new GameObject("BH dais show").transform;
            holder.SetParent(frame, false);
            var tables = GrandBanquetHallDressing.ModelOn(frame, "bh_head_tables");
            var wicks = BanquetShowKit.Wicks(tables, frame, n => n.Contains("candelabra"));
            flames = new BanquetShowKit.Flames(holder, wicks, null, null, 1.5f);
            // a light over each table's candles (west and east of the balcony)
            var sides = new List<Light>();
            foreach (float s in new[] { -1f, 1f })
            {
                var mid = Vector3.zero;
                int n = 0;
                foreach (var w in wicks) if (Mathf.Sign(w.x) == s) { mid += w; n++; }
                if (n == 0) continue;
                var l = BanquetShowKit.Point("BH head table light", holder, BanquetShowKit.CandleLight, 9f, Glow);
                l.transform.localPosition = mid / n + new Vector3(0f, .5f, 0f);
                sides.Add(l);
            }
            tableLights = sides.ToArray();
            Debug.Log("[대연회장 단 · 발코니 연출] 왕의 식탁 촛불 " + Candles + " · 조명 " + tableLights.Length);
        }

        void LateUpdate()
        {
            if (!BanquetShowKit.Watched(frame)) return;   // R983: seen only from in or near the hall
            var viewer = BanquetShowKit.Viewer();
            flames?.Update(1f, viewer != null ? viewer.transform : null);
            for (int i = 0; i < tableLights.Length; i++)
                tableLights[i].intensity = Glow * (.86f + .28f * Mathf.PerlinNoise(Time.time * 1.5f + i * 4f, .7f));
        }
    }
}
