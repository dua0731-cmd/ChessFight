using UnityEngine;

namespace ChessFight.Game
{
    // R1180: background loads at full speed while a screen covers the game (the scene transition's board, the match's
    // loading screen). Counted, so that when one begins before the other has ended the game's usual priority is still what
    // comes back.
    public static class LoadPriority
    {
        static int held;
        static ThreadPriority usual;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => held = 0;

        public static void Raise()
        {
            if (held++ > 0) return;
            usual = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = ThreadPriority.High;
        }

        public static void Lower()
        {
            if (held == 0 || --held > 0) return;
            Application.backgroundLoadingPriority = usual;
        }
    }
}
