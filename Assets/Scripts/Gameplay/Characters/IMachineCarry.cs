using UnityEngine;

namespace ChessFight.Gameplay
{
    // R1123 (the royal jewel workshop, the user 12-20: "순간이동은 하지 말고 어떤 장치 없이 빛은 고정 되어 있고 빛을 타면 그대로 우주선
    // 타듯이 슈욱~가는 느낌으로"): a machine carries the character through the air - a jewel's light it rides, a claw that picked
    // it up. Every physics step the machine asks, the hips are held at `hips` moving at `velocity`, gravity off, the body
    // turned to `facing` and leant `lean` degrees forward (the Sword Fight skills' outer flight); when the asks stop, or Drop
    // is called, it falls with the speed it has. The machine may read what the player asks for meanwhile: the move (world,
    // horizontal, length 0..1), the sprint (which spends stamina for `dt` and is false once there is none) and the left
    // click. Looked up next to the driver (GetComponentInParent<IMachineCarry>()); only the machine that simulates the
    // character calls it (a network puppet says false).
    public interface IMachineCarry
    {
        bool Carry(Vector3 hips, Vector3 velocity, Vector3 facing, float lean);
        void Drop(Vector3 velocity);
        Vector3 CarryMove { get; }
        bool CarrySprint(float dt);
        bool CarryShove { get; }
    }
}
