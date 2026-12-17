using System;

namespace ChessFight.PawnRush
{
    // R1098 (2026-12-17): once every model hangs, the tower's own light and screen finish (RoyalClockTowerLighting: the
    // inside / outside light hand-over, the daylight shafts, the lens glint). It starts a frame later, after the other
    // after-dress steps (the LODs, the z-fixes) have run. The portrait gallery's way (PortraitGalleryDressing.Lighting).
    public sealed partial class RoyalClockTowerDressing
    {
        static readonly Action<RoyalClockTowerDressing> R1098Lighting = d => RoyalClockTowerLighting.AddTo(d.gameObject);
    }
}
