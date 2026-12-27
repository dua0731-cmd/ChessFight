namespace ChessFight.Network
{
    /// <summary>
    /// R1199 (user 12-26: on the new maps the bots fell at one device for the whole match - 883 falls of four bots at the ice
    /// pond's carousel, 743 of six at the menagerie's kangaroos and giraffes): a bot that is put back again and again and gets
    /// no further comes back on the next checkpoint instead of its own. Only a respawn it has anyway goes further on: nobody
    /// sees a bot vanish in the middle of the course. Never a person. No Unity, so it is tested.
    /// <list type="bullet">
    /// <item>Further is Further metres past its best place so far. Waiting at a device is no getting on: the clock runs on.</item>
    /// <item>Backs put-backs (a fall 1, its own R 2 - it takes that far longer) and Seconds without getting further; or
    /// MostHere put-backs from one checkpoint, whatever it gained in between.</item>
    /// </list>
    /// </summary>
    public sealed class BotFallNet
    {
        public const int Backs = 5, MostHere = 12, FallCounts = 1, AskedCounts = 2;
        public const float Seconds = 45f;
        public const double Further = 3.0;

        double best = double.NegativeInfinity;
        float bestAt = -1f;
        int since, here;

        /// <summary>Put-backs counted since it last got further.</summary>
        public int Since => since;
        /// <summary>Put-backs counted since its checkpoint last changed.</summary>
        public int Here => here;

        /// <summary>Every frame: how far along the course it is (one number that grows from section to section).</summary>
        public void At(double progress, float now)
        {
            if (double.IsNaN(progress)) return;
            if (bestAt >= 0f && progress <= best + Further) return;
            best = progress;
            bestAt = now;
            since = 0;
        }

        /// <summary>It has been put back on its checkpoint. True: its next way back is the checkpoint after it.</summary>
        public bool Back(float now, bool asked)
        {
            int n = asked ? AskedCounts : FallCounts;
            since += n;
            here += n;
            return Due(now);
        }

        public bool Due(float now) => here >= MostHere || since >= Backs && bestAt >= 0f && now - bestAt >= Seconds;

        /// <summary>It stands on another checkpoint (reached, or put there): the count of that place starts again.</summary>
        public void NewCheckpoint() => here = 0;

        /// <summary>It was moved on: everything from the start.</summary>
        public void Moved()
        {
            best = double.NegativeInfinity;
            bestAt = -1f;
            since = here = 0;
        }
    }
}
