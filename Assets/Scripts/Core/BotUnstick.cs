namespace ChessFight.Network
{
    /// <summary>
    /// R1150: what a bot does when its body is pinned - it pushes and stays within a metre of one place, StuckWatch's own
    /// rule for people. One thing after another at the same spot: back off, go round one side, go round the other, take the
    /// other way of walking for a while, and only then ask to be put back, as a person holding R does and no sooner than a
    /// person could (StuckWatch: 5 s of pushing, 2 s of the key; the host's 30 s between two). No Unity, so it is tested.
    /// </summary>
    public sealed class BotUnstick
    {
        public enum Move { None, Back, Round, RoundOther, OtherWay }

        /// <summary>Seconds of pushing in one place before the first try, and between two tries when nothing gave.</summary>
        public const float PinnedAfter = 4f, NextTry = 2f;
        /// <summary>A pin this near the last one (m), this soon after it (s), is the same trouble: the next try, not the first.</summary>
        public const float SameSpot = 3f, Forget = 30f;
        /// <summary>Tries used up and still no way back: from the first try again after this much more pushing.</summary>
        public const float StartOver = 15f;

        readonly StuckWatch watch = new StuckWatch();
        float spotX, spotY, spotZ, triedAt = -1f;
        int tries;

        public float Pushed => watch.Pushed;
        /// <summary>Tries at this spot so far (4: all of them).</summary>
        public int Tries => tries;
        /// <summary>Every try made here and pushing as long as a person must before R has been held: put me back.</summary>
        public bool WantsBack => tries >= 4 && watch.Pushed >= StuckWatch.StuckAfter + StuckWatch.HoldSeconds;

        /// <summary>One frame. <paramref name="pushing"/>: its move keys are down; <paramref name="barred"/>: held, flying,
        /// queued, in a mini-game - not a pin. <paramref name="busy"/>: a try is still being carried out.</summary>
        public Move Step(float dt, float now, float x, float y, float z, bool pushing, bool barred, bool busy)
        {
            watch.Step(dt, x, y, z, pushing, barred);
            if (barred || busy || watch.Pushed < PinnedAfter) return Move.None;
            float dx = x - spotX, dy = y - spotY, dz = z - spotZ;
            bool same = triedAt >= 0f && now - triedAt <= Forget && dx * dx + dy * dy + dz * dz <= SameSpot * SameSpot;
            if (!same) tries = 0;
            else if (now - triedAt < NextTry) return Move.None;
            else if (tries >= 4)
            {
                if (watch.Pushed < StartOver) return Move.None;
                tries = 0;
                watch.Reset();
                return Move.None;
            }
            spotX = x; spotY = y; spotZ = z;
            triedAt = now;
            tries++;
            return (Move)tries;
        }

        /// <summary>Put back, or it fell: whatever pinned it is behind.</summary>
        public void Reset()
        {
            watch.Reset();
            tries = 0;
            triedAt = -1f;
        }
    }
}
