using System;

namespace ChessFight.PawnRush
{
    // R1121 12-21 · the menagerie's water (RoyalMenagerieWater): the crocodiles' pond, its waterfall and the pool it falls
    // into, solved on the GPU, in place of the builder's flat pictures of them. The pictures stay where the machine cannot
    // run it (no compute shaders, a shader missing) and when WaterOn is off (a switch for comparing). The builder's
    // triggers and colliders are untouched: the water is a picture.
    public sealed partial class RoyalMenagerieDressing
    {
        public static bool WaterOn = true;
        public RoyalMenagerieWater Water;
        public int WaterPicturesHidden { get; private set; }

        static readonly Action<RoyalMenagerieDressing> Waters = d => { if (WaterOn) d.MakeWater(); };

        void MakeWater()
        {
            var frame = transform.Find(RoyalMenagerieBuilder.FrameName);
            if (frame == null) return;
            Water = RoyalMenagerieWater.Make(frame);
            if (Water == null) return;
            foreach (var n in new[] { "RM waterfall pool's water", "RM waterfall", "RM pond's water" })
                WaterPicturesHidden += Cover(frame, n, Covered);
        }
    }
}
