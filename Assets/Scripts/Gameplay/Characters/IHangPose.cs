using UnityEngine;

namespace ChessFight.Gameplay
{
    // R1131 (the user 12-21: "독수리가 날아와 다리를 잡으면 독수리가 해당 장애물 구간 끝까지 ... 데려다주는 시스템"): a character
    // carried hanging from something above it - the course eagle's legs (CourseEagles) - holds its arms up to it. Asked
    // every physics step beside ICarriable.CarryTo with the point the hands hold (the world); a step nobody asks for lets
    // the arms down again by itself. Only the machine that simulates the character calls it; a network puppet ignores it
    // (its pose comes from the host). Look it up next to the driver (GetComponentInParent<IHangPose>()).
    public interface IHangPose
    {
        void HangFrom(Vector3 hands);
    }
}
