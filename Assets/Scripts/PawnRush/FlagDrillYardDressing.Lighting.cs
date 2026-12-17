using System;

namespace ChessFight.PawnRush
{
    // R1080 (12-17): the yard's own light (FlagDrillYardLighting: its zone light, grade and shader) goes on with the models,
    // the gallery's way (PortraitGalleryDressing.Lighting.cs). Play only; it waits for the other dressing steps itself.
    public sealed partial class FlagDrillYardDressing
    {
        static readonly Action<FlagDrillYardDressing> YardLight = d => FlagDrillYardLighting.AddTo(d.gameObject);
    }
}
