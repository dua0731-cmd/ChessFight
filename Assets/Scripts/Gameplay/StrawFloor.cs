using UnityEngine;

namespace ChessFight.Gameplay
{
    // R1072 12-19 (the user, the knight stables: "건초 바닥 소리가 없어 내가 이런 디테일 한 부분들 찾아서 넣으라고 했잖아"): a floor
    // of straw or hay. A pawn's footsteps on it are a soft rustling crunch of straw instead of its dry steps, and a pawn coming
    // down on it from a fall lands with a muffled straw thump (RagdollLab PawnRushStepSfx, which finds the floor under the
    // hips; StrawWalk* / StrawRun* / StrawLand*, ArtSource/PawnRush/Sfx/bake_straw.py). Put on the floor's collider, as
    // GlassFloor. `landing` off: the floor has its own sound for a fall into it (the stables' stall hay heaps: a whump), so
    // only the steps.
    public sealed class StrawFloor : MonoBehaviour
    {
        public bool landing = true;
        // 12-19 (the sound doc's decision 2, "짚과 건초를 둘로"): packed hay bales, not loose straw - a springy compressed-hay
        // thump, HayWalk* / HayRun* / HayLand* (ArtSource/PawnRush/Sfx/bake_hay.py); the straw's if those are missing.
        public bool hay;
    }
}
