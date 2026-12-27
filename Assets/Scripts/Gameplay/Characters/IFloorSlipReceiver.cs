namespace ChessFight.Gameplay
{
    // R1120 (the royal ice pond's ice, the user 12-20: "미끌 거리는 표시만 없애야지 실제로 미끌 거리는 건 유지를 해"): a floor
    // that is slippery underfoot without the skills' 미끌미끌 state - the feet take as long to speed up, stop and turn as
    // that state's, but nothing is shown or heard and no message goes out (like IWindReceiver's drift, it only changes how
    // the simulated character moves). Looked up next to the driver (GetComponentInParent<IFloorSlipReceiver>()); only the
    // machine that simulates the character calls it.
    public interface IFloorSlipReceiver
    {
        // Slippery underfoot for `seconds` from now (a floor calls it again while someone stays on it). `grip`: how much of
        // 미끌미끌's own grip is left (1 as slippery as that state, less = more slippery). False when it did not take.
        bool FloorSlip(float seconds, float grip = 1f);
    }
}
