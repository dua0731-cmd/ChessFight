using System;

namespace ChessFight.PawnRush
{
    // G9 (pg-floor, 2026-12-13): once every model hangs, the gallery's light and screen finish (PortraitGalleryLighting).
    // It starts a frame later, after the other after-dress steps have run.
    public sealed partial class PortraitGalleryDressing
    {
        static readonly Action<PortraitGalleryDressing> G9Lighting = d => PortraitGalleryLighting.AddTo(d.gameObject);
    }
}
