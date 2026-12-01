namespace ChessFight.Network
{
    // The Royal Wardrobe's one way and its checkpoints (R967). The route's points are the layout script's own path
    // (ArtSource/PawnRush/RoyalWardrobe/wardrobe_layout.py, thinned), so the HUD's progress line and the document's picture
    // are one line: on floors it runs on the floor, on the robe rails where a hanging pawn's middle is (the hem + 1.2), and up
    // the wardrobe terraces along their middle line, which is the same for every seed.
    public static partial class RoyalWardrobeRules
    {
        // 71 points, 70 legs, 283.0 m. The leg from point i to point i + 1 belongs to the beat RouteLeg[i]. Over the silk
        // way the route runs along each span's west runner, not along the span's axis (between the two runners there is
        // no floor), and at the blades' tips it stands on the east blade, off the seam between the two: the section
        // checks look for a floor straight under the route.
        public static readonly double[] RouteX = { 0, 0, -1.82, 1.19, 3.01, 5.57, 3.87, 8.23, 9.93, 13.66, 12.16, 19, 20.5, 23, 23, 23.75, 23, 23, 22.96, 22.06, 20.07, 17.23, 13.87, 13, 6.3, 5.5, 5.47, 5.37, 4.7, 3.03, 0.75, -1.75, -4.03, -5.7, -6.37, -6.5, -7.5, -8.02, -9.49, -11.65, -13.5, -15.94, -17.96, -18.98, -19.5, -20.8, -22.5, -22.5, -22.5, -24.72, -26.68, -28.13, -28.9, -28.9, -28.13, -26.68, -24.72, -22.5, -22.5, -20.5, -16, -15.65, -12.85, -10.05, -9, 0, 0, 0, 0, 0, 0 };
        public static readonly double[] RouteY = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -0.36, -1.78, -3.2, -4.62, -6.04, -6.4, -6.4, -4.7, -4.7, -4.66, -4.32, -3.87, -3.42, -2.97, -2.52, -2.06, -1.73, -1.5, -1.5, -1.07, -0.65, -0.22, 0.1, 0.53, 0.95, 1.27, 1.7, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -0.02, 0.18, 1.02, 1.5, 1.5, 6.3, 11.1, 13.5, 13.5, 13.5 };
        public static readonly double[] RouteZ = { 0, 11, 11.54, 21.68, 21.14, 27.63, 28.48, 37.22, 36.37, 42.26, 43.43, 52.17, 51, 55.5, 62, 78.5, 79, 97, 97.87, 101.23, 104.07, 106.06, 106.96, 107, 107, 107, 107.63, 108.25, 110, 111.85, 112.87, 112.87, 111.85, 110, 108.25, 107, 107, 104.56, 102.54, 101.29, 101, 101.52, 102.99, 104.56, 107, 107.6, 110, 114, 119.5, 119.89, 121.02, 122.75, 124.87, 127.13, 129.25, 130.98, 132.11, 132.5, 138, 140.5, 141.5, 142.25, 148.25, 154.25, 156.5, 156.5, 162.5, 168.5, 171.5, 175.5, 182 };
        public static readonly int[] RouteLeg = { BeatDoorway, BeatSilk, BeatSilk, BeatSilk, BeatSilk, BeatSilk, BeatSilk, BeatSilk, BeatSilk, BeatSilk, BeatSilk, BeatSilk, BeatTable, BeatTable, BeatShears, BeatShears, BeatBoard, BeatSlide, BeatSlide, BeatSlide, BeatSlide, BeatSlide, BeatSlide, BeatSlide, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatRails, BeatWest, BeatWest, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatMusic, BeatClasp, BeatClasp, BeatPearls, BeatPearls, BeatPearls, BeatPearls, BeatTerraces, BeatTerraces, BeatTerraces, BeatTerraces, BeatDoor, BeatDoor };

        // CP0..CP11 (the round makes them 400..411 in slot 4): the ground point, the way a respawn faces (degrees from +z
        // toward +x), the width its six spots spread over, and the floor its trigger covers (x0..x1, z0..z1; a round stand has
        // none: CheckpointBox is the side of a square trigger there instead).
        //   0 the doorway   1, 2 the bolt stands   3 the cutting table   4 the board's south rest   5 the lower landing
        //   6 the hat-box island   7 the west landing   8 the clasp landing   9 the lowest gallery   10 the fourth gallery
        //   (10 stands on the back of its gallery: the middle of a gallery's depth is where the roof doors open)
        //   11 the mirror dais (past the catch-up beat: nobody chooses again)
        public static readonly double[] CheckpointX = { 0, 4.0, 11.5, 23, 23, 9.5, -7, -24.5, -20.5, 0, 0, 0 };
        public static readonly double[] CheckpointY = { 0, 0, 0, 0, 0, LowY, MidY, 0, 0, TerraceY0, TerraceY0 + TerraceRise * 3, ExitY };
        public static readonly double[] CheckpointZ = { 3, 24.5, 39.5, 55.5, 80.2, 107, 105.5, 107.5, 140.5, 156.5, 166.55, 174.5 };
        public static readonly double[] CheckpointYaw = { 0, 27, 38, 0, 0, 270, 270, 0, 0, 0, 0, 0 };
        public static readonly double[] CheckpointWidth = { 10, 4, 4, 8, 10, 6, 5, 7, 8, 12, 12, 10 };
        public static readonly double[] CheckpointBox = { 0, 5, 5, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        public static readonly double[] CheckpointFloorX0 = { -BalconyHalf, 0, 0, TableX0, TableX - ShoulderHalf, LowX0, MidX0, WestX0, ClaspX0, -TerraceHalf, -TerraceHalf, -DaisHalf };
        public static readonly double[] CheckpointFloorX1 = { BalconyHalf, 0, 0, TableX1, TableX + ShoulderHalf, LowX1, MidX1, WestX1, ClaspX1, TerraceHalf, TerraceHalf, DaisHalf };
        public static readonly double[] CheckpointFloorZ0 = { 0, 0, 0, TableZ0, BoardZ0, LowZ0, MidZ0, WestZ0, ClaspZ0, TerraceZ0, TerraceZ0 + TerraceDeep * 3, TerraceZ0 + TerraceDeep * (Storeys + 1) };
        public static readonly double[] CheckpointFloorZ1 = { BalconyZ1, 0, 0, TableZ1, ShoulderZ1, LowZ1, MidZ1, WestZ1, ClaspZ1, TerraceZ0 + TerraceDeep, TerraceZ0 + TerraceDeep * 4, DaisZ1 };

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
