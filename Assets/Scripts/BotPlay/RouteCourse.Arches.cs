using ChessFight.PawnRush;

namespace ChessFight.BotPlay
{
    // The drill yard's sabre arches on the prepared ways (R1152; SabreArches): six rows of guards across the stand's aisle, two
    // arches in each. One lets through for the rest of the match, the other holds whoever stands in it 3.5 s and puts him out
    // again; which is which is drawn anew every match and shows only once somebody has stood in either. A person's pieces know
    // the answers of their own match: with others twelve bots stood before the first row till the bell rang (12-24). By what
    // everybody can see one goes in and the others see (RoutePilot.Arches.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Sabres
        {
            readonly SabreArches of;
            public readonly RouteSeats Tries;              // who stands in an arch of a row to see what it is

            public Sabres(SabreArches arches)
            {
                of = arches;
                Tries = new RouteSeats(arches.Rows, 1);
            }

            // The arch of a row that lets through, as far as it has shown (-1: nobody has stood in either yet).
            public int Open(int row) => of.HonourShown(row) || of.TrapShown(row) ? of.HonourLane(row) : -1;
        }

        public Sabres Arches { get; private set; }     // (null: this course has none)

        void FindArches(PawnRushSection section)
        {
            var arches = section.GetComponentInChildren<SabreArches>(true);
            if (arches != null && arches.Rows == FlagDrillYardTimes.ArchRowsZ.Length) Arches = new Sabres(arches);
        }
    }
}
