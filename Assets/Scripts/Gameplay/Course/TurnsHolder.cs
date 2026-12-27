using UnityEngine;

namespace ChessFight.Gameplay
{
    // R1210 (user 12-27: "정문 쇠사슬 누각에서 막대를 돌리면 몸이 엄청 비틀어져"): on the Rigidbody of a machine that is turned by hand
    // (the capstan's bars). A character that holds it by a hand turns with it: the hand is fixed to the bar and goes round
    // with it, so a body that kept facing the way it took hold was wrung round its own waist.
    [DisallowMultipleComponent]
    public sealed class TurnsHolder : MonoBehaviour { }
}
