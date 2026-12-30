using System;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // Crystals that grew out of the floor by the melt (R1122, 2026-12-29; concept C): the niches' crystal cluster, bigger, white in the
    // west, gold in the east, green vitriol in the north. Pictures: nobody stands down there.
    public sealed partial class RoyalAlchemyLabDressing
    {
        // x, z round the hall's middle, yaw, size, material
        public static readonly (float x, float z, float yaw, float size, string of)[] Crystals =
        {
            (-35.6f, -2.6f, 20f, 1.8f, "AL_Quartz"), (-30.8f, -9.8f, 200f, 1.6f, "AL_Quartz"), (-22.6f, -16.8f, 110f, 1.2f, "AL_Quartz"), (-35.4f, 17.4f, 300f, 1.9f, "AL_Quartz"),
            (35.4f, -9.4f, 330f, 1.9f, "AL_Topaz"), (27.2f, -13.4f, 80f, 1.5f, "AL_Topaz"), (36.2f, 10.4f, 250f, 1.8f, "AL_Topaz"),
            (-13.4f, 33f, 40f, 1.9f, "AL_Vitriol"), (12.6f, 35f, 160f, 2.3f, "AL_Vitriol"), (22.4f, 29.6f, 280f, 1.6f, "AL_Vitriol"), (11.8f, 23.2f, 10f, 1.2f, "AL_Vitriol"), (-19.8f, 30.6f, 120f, 1.3f, "AL_Vitriol"),
        };

        static readonly Action<RoyalAlchemyLabDressing> FloorCrystals = d =>
        {
            Vector2 c = RoyalAlchemyLabBuilder.HallC;
            for (int i = 0; i < Crystals.Length; i++)
            {
                var q = Crystals[i];
                var host = new GameObject("AL at floor crystal " + (i + 1)).transform;
                host.SetParent(d.Frame, false);
                host.localPosition = new Vector3(c.x + q.x, RoyalAlchemyLabBuilder.Cellar - .06f, c.y + q.z);
                host.localRotation = Quaternion.Euler(0f, q.yaw, 0f);
                host.localScale = Vector3.one * q.size;
                d.HangOn(host, "Props", "AL_Cinnabar", "AL_Cinnabar>" + q.of);
            }
        };
    }
}
