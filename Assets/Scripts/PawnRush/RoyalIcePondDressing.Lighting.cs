using System;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1120 12-25: the pond's own light and its fairy lights (RoyalIcePondLighting). It waits for the other steps itself.
    public sealed partial class RoyalIcePondDressing
    {
        /// <summary>The builder's frame (the pond's ice at y 0), which the lights are placed in.</summary>
        public Transform PondFrame => Frame;

        static readonly Action<RoyalIcePondDressing> PondLight = d => RoyalIcePondLighting.AddTo(d);
    }
}
