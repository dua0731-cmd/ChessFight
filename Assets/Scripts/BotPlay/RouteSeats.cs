namespace ChessFight.BotPlay
{
    // Who has which place on the things of a course that take several at once (the stables' knights, the cabinet's cabins:
    // RoutePilot.Devices.cs). A place not asked for again for a while is free.
    public sealed class RouteSeats
    {
        const double Claim = .7;
        readonly RoutePilot[,] who;
        readonly double[,] till;
        public readonly int Things, Each;

        public RouteSeats(int things, int each)
        {
            Things = things;
            Each = each;
            who = new RoutePilot[things, each];
            till = new double[things, each];
        }

        public bool Open(int thing, int seat, RoutePilot p, double now) => who[thing, seat] == null || who[thing, seat] == p || till[thing, seat] <= now || till[thing, seat] > now + Claim;

        // Its own place there (-1: it has none).
        public int Of(int thing, RoutePilot p, double now)
        {
            for (int i = 0; i < Each; i++) if (who[thing, i] == p && till[thing, i] > now && till[thing, i] <= now + Claim) return i;
            return -1;
        }

        // Whose that place is (null: nobody's).
        public RoutePilot Who(int thing, int seat, double now) => who[thing, seat] != null && till[thing, seat] > now && till[thing, seat] <= now + Claim ? who[thing, seat] : null;

        public void Take(int thing, int seat, RoutePilot p, double now)
        {
            who[thing, seat] = p;
            till[thing, seat] = now + Claim;
        }

        // How many places somebody could still have there.
        public int Free(int thing, RoutePilot p, double now)
        {
            int n = 0;
            for (int i = 0; i < Each; i++) if (Open(thing, i, p, now)) n++;
            return n;
        }

        public void Leave(RoutePilot p)
        {
            for (int k = 0; k < Things; k++) for (int i = 0; i < Each; i++) if (who[k, i] == p) who[k, i] = null;
        }
    }
}
