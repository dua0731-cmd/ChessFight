using UnityEngine;

namespace ChessFight.Gameplay
{
    // A climbable face that is ropes: a hand that has hold of it is enough to hang on it. On a wall the climb starts only
    // when the pawn pushes into it off the floor, or in the air; standing at a rope with the grab button down, the hand
    // took hold of it and nothing else happened, and a pawn that did not face it squarely never got onto it at all
    // (R1121, 2026-12-28, the user: "줄을 잡으면 올라가야 하는데 판정이 매끄럽지 않아"). On a component beside the collider.
    public interface IHangOnGrip
    {
        /// <summary>The same spot of the face moved along it onto the nearest rope: where a hand meant for it takes hold (world).</summary>
        Vector3 OntoRope(Vector3 world);
    }
}
