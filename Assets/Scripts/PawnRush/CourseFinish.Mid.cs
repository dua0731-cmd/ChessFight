namespace ChessFight.PawnRush
{
    public sealed partial class CourseFinish
    {
        void Stairs()
        {
            // The nave and the lattice dome admit direct sun (GrandStairHall, Lid = false).
            // The balcony's base, from the carpet at -4 to its soffit at 8, and the round wall's two joints at window height
            // are closed by the hall's own stonework (R1191, StairHallRegalia.Openings: an arcade with three doors behind it,
            // a recess with a column in each joint).
            var stone = Mat("PR_PalaceStone");
            if (stone != null)
                for (int side = -1; side <= 1; side += 2)
                    // Return from the balcony side to the rear of the last round-wall pier. Its face lies 5 mm behind the
                    // balcony's and its outer end inside the round wall: 4 cm before the one and short of the other, its two
                    // sides, in the shade, drew black lines up the wall beside the bridge's end.
                    Box(stone, side * 10.63f, 16.95f, 122.065f, 1.7f, 18.02f, 2.12f, shadow: true);
        }

        void Banquet()
        {
            // bh_hall_ceiling already covers the hall in 8 x 9 coffers. Its rig has a lid.
            // Back the 2.4 m joints behind the pilasters. Overlap the solid jambs by 12 cm
            // on either side, keeping the windows, the entrance and the exit open.
            var stone = Mat("BH_Stone");
            if (stone != null)
            {
                // R1176: the wall round and under the raised doorway: its arch is 22.4 m wide and its floor 4.8 m up (the
                // corridor's floor lies in the opening).
                Box(stone, 18.3f, 1.9f, -.45f, 25f, 3.8f, .98f);
                Box(stone, 8.35f, 4.32f, -.45f, 5.1f, 1.08f, .98f);
                Box(stone, 26.95f, 4.32f, -.45f, 7.7f, 1.08f, .98f);
                Box(stone, 28.75f, 18.4f, -.45f, 1.7f, 27.2f, .98f);
                for (int side = -1; side <= 1; side += 2)
                {
                    // R1176: the south doorway is at x 17, and its bays and pilasters changed places with it
                    // (GrandBanquetHallDressing.Entrance): the joints that were at 12.4 and 21.6 are at -3.2 and 6.
                    Box(stone, side < 0 ? -12.4f : -3.2f, 16f, -.45f, 2.64f, 32.16f, .98f);
                    Box(stone, side < 0 ? -21.6f : 6f, 16f, -.45f, 2.64f, 32.16f, .98f);
                    // R1178: only .44 deep, the hall's side as it was: the mini-game's court behind this wall
                    // (C24_Banquet, whose own entry wall begins .43 m behind the exit) has its piers and banners there.
                    Box(stone, side * 10.5f, 16f, 72.18f, 2.64f, 32.16f, .44f);
                    Box(stone, side * 20.65f, 16f, 72.18f, 2.64f, 32.16f, .44f);
                    for (int i = 0; i <= 7; ++i)
                    {
                        float z = 1.2f + i * (69.6f / 7f);
                        Box(stone, side * 32.45f, 16f, z, .98f, 32.16f, 2.64f);
                    }
                    // At the corners, turn the backing into the side wall.
                    Box(stone, side * 30.92f, 16f, -.46f, 2.88f, 32.16f, .98f);
                    Box(stone, side * 30.92f, 16f, 72.46f, 2.88f, 32.16f, .98f);
                }
            }
        }
    }
}
