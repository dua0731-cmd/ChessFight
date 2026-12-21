namespace ChessFight.PawnRush
{
    public sealed partial class CourseFinish
    {
        void War()
        {
            // The eight stone vaults stop at z = +/-22.5. The exit wall is
            // almost two metres farther out, and the walls stop at y = 12.25.
            // Close the upper openings behind the ribs. The existing sun lid
            // only casts shadows, so it cannot hide the sky from the entrance.
            var wall = Mat("Library paint Stone DECFBD");
            var vault = Mat("Library paint Stone F2E6D4") ?? wall;
            if (wall != null)
            {
                // Back the side arches and both ends, clear of the windows
                // and the entry corridor. Join the wall tops with a 5 cm lap.
                for (int side = -1; side <= 1; side += 2)
                    Roof(wall, side * 15.23f, 15.30f, 1f, .46f, 6.20f, 47.8f);
                Roof(wall, 0f, 15.30f, -22.69f, 30.6f, 6.20f, .42f);
                Roof(wall, 0f, 15.30f, 24.60f, 30.6f, 6.20f, .54f);

                // The terminal rib peaks at 18.2. Continue the visible stone
                // soffit over the recess between that rib and the exit wall.
                Roof(vault, 0f, 18.38f, 23.65f, 30.9f, .24f, 2.5f);
            }
        }
    }
}
