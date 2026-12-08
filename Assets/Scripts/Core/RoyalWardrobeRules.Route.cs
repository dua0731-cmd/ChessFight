namespace ChessFight.Network
{
    // The Royal Wardrobe's one way and its checkpoints (R967, laid out anew in R1027 and R1028). The route runs over real
    // floors so the HUD's progress line and the section checks agree: on floors it runs on the floor, over the pearl
    // necklaces along the cushions between the two strings, on the robe rails where a hanging pawn's middle is (the
    // hem + 1.2), up the stair into the lowest gallery's pocket and up the wardrobe terraces along their middle line,
    // which is the same for every seed.
    public static partial class RoyalWardrobeRules
    {
        // 68 points, 67 legs, 247.6 m. The leg from point i to point i + 1 belongs to the beat RouteLeg[i]. Over the shears
        // the route runs as a pawn does when they lie shut: onto the west ring's south bow (a hand's width off its middle,
        // which is the line where two of the ring's parts meet - a ray straight down that line has no one part under
        // it), round the finger hole, up the shank, over the screw's boss and along the east blade (off the seam between
        // the two blades); over the pearl necklaces it runs from cushion to cushion, a point on each one's middle and the
        // last on the board's rest where the last throw comes down. The section checks look for a floor straight under
        // the route's points.
        public static readonly double[] RouteX = { 23, 21.3, 21.3, 22.4, 22.4, 23, 23, 23.6, 23.6, 23, 23, 23, 23, 23, 23, 23, 22.96, 22.06, 20.07, 17.23, 13.87, 13, 6.3, 5.5, 5.47, 5.37, 4.7, 3.03, 0.75, -1.75, -4.03, -5.7, -6.37, -6.5, -7.5, -8.02, -9.49, -11.65, -13.5, -15.94, -17.96, -18.98, -19.5, -20.8, -22.5, -22.5, -22.5, -24.72, -26.68, -28.13, -28.9, -28.9, -28.13, -26.68, -24.72, -22.5, -22.5, -15.5, -13.5, -13.5, -10.5, -7.5, 0, 0, 0, 0, 0, 0 };
        public static readonly double[] RouteY = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0.25, 0.25, 0.25, 0, 0, -0.36, -1.78, -3.2, -4.62, -6.04, -6.4, -6.4, -4.7, -4.7, -4.66, -4.32, -3.87, -3.42, -2.97, -2.52, -2.06, -1.73, -1.5, -1.5, -1.07, -0.65, -0.22, 0.1, 0.53, 0.95, 1.27, 1.7, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0.5, 1, 1.5, 1.5, 6.3, 11.1, 13.5, 13.5, 13.5 };
        public static readonly double[] RouteZ = { 0, 10.7, 11.7, 12.7, 17.5, 19, 25, 26.6, 34.2, 35, 43.9, 47.5, 54.7, 61.9, 69.1, 86, 86.87, 90.23, 93.07, 95.06, 95.96, 96, 96, 96, 96.63, 97.25, 99, 100.85, 101.87, 101.87, 100.85, 99, 97.25, 96, 96, 93.56, 91.54, 90.29, 90, 90.52, 91.99, 93.56, 96, 96.6, 99, 103, 108.5, 108.89, 110.02, 111.75, 113.87, 116.13, 118.25, 119.98, 121.11, 121.5, 127, 129.5, 131.6, 133.5, 133.5, 133.5, 133.5, 139.5, 145.5, 148.5, 152.5, 159 };
        public static readonly int[] RouteLeg = { BeatDoorway, BeatShears, BeatShears, BeatShears, BeatShears, BeatShears, BeatShears, BeatShears, BeatShears, BeatTable, BeatPearls, BeatPearls, BeatPearls, BeatPearls, BeatBoard, BeatSlide, BeatSlide, BeatSlide, BeatSlide, BeatSlide, BeatSlide, BeatSlide, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatWest, BeatWest, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatNorth, BeatNorth, BeatTerraces, BeatTerraces, BeatTerraces, BeatTerraces, BeatTerraces, BeatTerraces, BeatTerraces, BeatDoor, BeatDoor };

        // CP0..CP9 (the round makes them 400..409 in slot 4): the ground point, the way a respawn faces (degrees from +z
        // toward +x), the width its six spots spread over, and the floor its trigger covers (x0..x1, z0..z1).
        //   0 the doorway   1 the cutting table (past the shears)   2 the board's south rest (past the pearl necklaces)
        //   3 the lower landing   4 the hat-box island   5 the west landing   6 the north landing   7 the lowest gallery
        //   8 the fourth gallery (it stands on the back of its gallery: the middle of a gallery's depth is where the roof
        //   doors open)   9 the mirror dais (past the catch-up beat: nobody chooses again)
        public static readonly double[] CheckpointX = { EntryX, TableX, TableX, 9.5, -7, -24.5, -15.5, 0, 0, 0 };
        public static readonly double[] CheckpointY = { 0, 0, 0, LowY, MidY, 0, 0, TerraceY0, TerraceY0 + TerraceRise * 3, ExitY };
        public static readonly double[] CheckpointZ = { 3, 39.5, 69.2, 96, 94.5, 96.5, 129.5, TerraceZ0 + 1.5, TerraceZ0 + 11.55, TerraceZ0 + 19.5 };
        public static readonly double[] CheckpointYaw = { 0, 0, 0, 270, 270, 0, 0, 0, 0, 0 };
        public static readonly double[] CheckpointWidth = { 10, 8, 10, 6, 5, 7, 12, 12, 12, 10 };
        public static readonly double[] CheckpointFloorX0 = { EntryX - BalconyHalf, TableX0, TableX - ShoulderHalf, LowX0, MidX0, WestX0, NorthX0, -TerraceHalf, -TerraceHalf, -DaisHalf };
        public static readonly double[] CheckpointFloorX1 = { EntryX + BalconyHalf, TableX1, TableX + ShoulderHalf, LowX1, MidX1, WestX1, NorthX1, TerraceHalf, TerraceHalf, DaisHalf };
        public static readonly double[] CheckpointFloorZ0 = { 0, TableZ0, BoardZ0, LowZ0, MidZ0, WestZ0, NorthZ0, TerraceZ0, TerraceZ0 + TerraceDeep * 3, TerraceZ0 + TerraceDeep * (Storeys + 1) };
        public static readonly double[] CheckpointFloorZ1 = { BalconyZ1, TableZ1, ShoulderZ1, LowZ1, MidZ1, WestZ1, NorthZ1, TerraceZ0 + TerraceDeep, TerraceZ0 + TerraceDeep * 4, DaisZ1 };

        public static double RouteLength
        {
            get
            {
                double sum = 0;
                for (int i = 1; i < RouteX.Length; i++)
                {
                    double dx = RouteX[i] - RouteX[i - 1], dy = RouteY[i] - RouteY[i - 1], dz = RouteZ[i] - RouteZ[i - 1];
                    sum += System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
                }
                return sum;
            }
        }

        // The beat a section-frame point is in (the first box that holds it), or -1: PawnRushSection.BeatAt in double.
        public static int BeatAt(double x, double y, double z)
        {
            for (int i = 0; i < BeatLabel.Length; i++)
                if (x >= BeatX0[i] && x <= BeatX1[i] && y >= BeatY0[i] && y <= BeatY1[i] && z >= BeatZ0[i] && z <= BeatZ1[i]) return i;
            return -1;
        }
    }
}
