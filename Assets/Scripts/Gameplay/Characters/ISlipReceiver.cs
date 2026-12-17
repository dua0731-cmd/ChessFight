namespace ChessFight.Gameplay
{
    // R1111 (the King's cabinet's ink floor, 국왕 집무실 ④): a course floor that makes the feet slippery - the same state the
    // Pawn Rush skills' puddle gives (미끌미끌: starting, stopping and turning come slowly), so a course device can give it
    // without knowing the pawn. Looked up next to the driver like IHitReceiver (GetComponentInParent<ISlipReceiver>()); only
    // the machine that simulates the character calls it, and a network puppet ignores it.
    public interface ISlipReceiver
    {
        // Slippery for `seconds` from now. It does not come over another hindrance (a skill's) and, while the floor's own
        // slip has more than a moment left, it is not given again (no new message each step). False when it did not take.
        bool Slip(float seconds);
    }
}
