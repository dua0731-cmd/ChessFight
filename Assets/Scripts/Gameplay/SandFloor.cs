using UnityEngine;

namespace ChessFight.Gameplay
{
    // R1072 12-19 (the user, a picture of the knight stables' training ring: "광장 쪽 이 재질을 걸을 때 나는 사운드추가 해"):
    // a sand floor. A pawn's footsteps on it are a soft sand scuff instead of its dry steps (RagdollLab PawnRushStepSfx,
    // which finds the floor under the hips; SandWalk* / SandRun*, ArtSource/PawnRush/Sfx/bake_sand.py). Put on the floor's
    // collider, as GlassFloor. Where one collider is only partly sand (the stables' yard: paving round the ring's sand), a
    // circle in circleFrame's x / z says where: only points within circleRadius of circleCentre are sand (0: all of it).
    // Stone squares laid on the sand (holes, centres in the same x / z, holeSize metres a side) stay the dry floor's
    // (12-19, the user on the training knights' stone pads: "여기 바닥에서는 원래 바닥 소리가 나야지").
    public sealed class SandFloor : MonoBehaviour
    {
        public Transform circleFrame;
        public Vector3 circleCentre;
        public float circleRadius;
        public Vector2[] holes;
        public float holeSize;

        /// <summary>Whether the floor at this world point is sand.</summary>
        public bool Covers(Vector3 point)
        {
            if (circleRadius <= 0f) return true;
            Vector3 p = circleFrame != null ? circleFrame.InverseTransformPoint(point) : point;
            float dx = p.x - circleCentre.x, dz = p.z - circleCentre.z;
            if (dx * dx + dz * dz > circleRadius * circleRadius) return false;
            if (holes != null)
            {
                float half = holeSize * .5f;
                foreach (var h in holes)
                    if (Mathf.Abs(p.x - h.x) <= half && Mathf.Abs(p.z - h.y) <= half) return false;
            }
            return true;
        }
    }
}
