using System;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // R1217: the inside of the doorway the course is entered by. RlGalleryWalls' entrance wall is two sheets 2 m apart, each
    // with a hole 12 m wide from y -10 to 10 and nothing between them: from the hall the sky showed in the doorway's upper
    // corners, and under its threshold from below. Its jambs, its head and the wall under the threshold, in the gallery's
    // own cream stone. Pictures only.
    public sealed partial class RoyalLibraryDressing
    {
        static readonly Action<RoyalLibraryDressing> EntranceDoorway = d =>
        {
            // From the wall over the corridor's gate on (LibraryOverdoor, to z -151.15); the gate's own sides, |x| 6, stand before it.
            const float Half = 6.01f, Head = 10.01f, Low = -1.25f, Outer = -151.14f, Inner = -148.93f, Sill = -148.96f, Foot = -10.02f;
            WallPanes.Hang(d.transform, "Library entrance doorway", d.Library("RL | stone"),
                new Vector3(Half, Low, Inner), new Vector3(Half, Head, Inner), new Vector3(Half, Head, Outer), new Vector3(Half, Low, Outer),
                new Vector3(-Half, Low, Outer), new Vector3(-Half, Head, Outer), new Vector3(-Half, Head, Inner), new Vector3(-Half, Low, Inner),
                new Vector3(Half, Head, Outer), new Vector3(Half, Head, Inner), new Vector3(-Half, Head, Inner), new Vector3(-Half, Head, Outer),
                new Vector3(Half, Foot, Sill), new Vector3(Half, -1.19f, Sill), new Vector3(-Half, -1.19f, Sill), new Vector3(-Half, Foot, Sill));
        };
    }
}
