using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// R1131: the royal eagle's skeleton for the course eagles (CourseEagles - the user 12-21: "독수리는 연습장에 있는 그 독수리
    /// 모델을 그대로 사용해줘"). Everything of it is EagleBody's, which the practice yard's eagle and the tutorial's opening use
    /// too (R1151); it was a copy of the yard's class before, since the Pawn Rush assembly does not reference the ragdoll
    /// lab (HANDOFF section 4 rule 13) - EagleBody is in the assembly both reference.
    /// </summary>
    public sealed class CourseEagleRig : EagleBody
    {
        public CourseEagleRig(Transform model) : base(model) { }
    }
}
