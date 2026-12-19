using UnityEngine;

namespace ChessFight.Gameplay
{
    // R1072 12-19 (the user, the knight stables: "남은 사운드"; the stables' sound list C-1 `SaddleFloor`): a horse's back and
    // saddle. A pawn's footsteps on it are a dull padded thud on leather with a faint creak, walking or running, instead of its
    // dry steps (RagdollLab PawnRushStepSfx, which finds the floor under the hips; SaddleWalk*, ArtSource/PawnRush/Sfx/
    // bake_saddle.py). Put on the collider, as GlassFloor.
    public sealed class SaddleFloor : MonoBehaviour
    {
    }
}
