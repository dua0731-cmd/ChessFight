using System;

namespace ChessFight.PawnRush
{
    // V10 (seoungtest, Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_FX.md): once every model hangs, the vault's light and screen
    // finish (RoyalVaultLighting) and its device effects and sounds (RoyalVaultShow). Both start a frame later, after the
    // other after-dress steps (the cut floor, the guards' looks, the LODs) have run. 12-02: the pit's sea of gold
    // (RoyalVaultGoldFloor) in place of the chessboard, the same way.
    public sealed partial class RoyalVaultDressing
    {
        static readonly Action<RoyalVaultDressing> V10LightAndShow = d =>
        {
            RoyalVaultLighting.AddTo(d.gameObject);
            RoyalVaultShow.AddTo(d.gameObject);
            RoyalVaultGoldFloor.AddTo(d.gameObject);
        };
    }
}
