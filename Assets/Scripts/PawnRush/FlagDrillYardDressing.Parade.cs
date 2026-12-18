using System;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1080 (12-18, the user: "바닥을 입자로 만들어서 행진하게 만들어 바닥 재질 입혀주고"): the parade ground's sand - fine
    // grains, pebbles and the drill's boot prints (FDY_Z1_ParadeSand, Rules/Z1/z1_parade_sand.py, a 6 m tile laid in world
    // space) on the builder's sand plate, and the sand the blocks' boots kick up as they march (FlagDrillYardDust).
    public sealed partial class FlagDrillYardDressing
    {
        static readonly Action<FlagDrillYardDressing> ParadeSand = d =>
        {
            Wear(d, Resources.Load<Material>("FlagDrillYard/Z1/FDY_Z1_ParadeSand"), "FDY parade sand");
            if (Application.isPlaying && d.GetComponent<FlagDrillYardDust>() == null) d.gameObject.AddComponent<FlagDrillYardDust>();
        };
    }
}
