using System;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1217: RvHall's front wall ends at |x| 12.69 and its side walls begin at 12.90: from the hall the sky showed between
    // them as a bright line from the floor to the ceiling in both front corners. A strip of the wall behind each gap.
    public sealed partial class RoyalVaultDressing
    {
        static readonly Action<RoyalVaultDressing> FrontCorners = d =>
        {
            const float In = 12.66f, Out = 13f, Low = -9.1f, High = 30f, Z = .66f;     // the front wall's face is at z .70
            WallPanes.Hang(d.transform, "RV front corners", d.Library("RV | wall_navy"),
                new Vector3(Out, Low, Z), new Vector3(Out, High, Z), new Vector3(In, High, Z), new Vector3(In, Low, Z),
                new Vector3(-In, Low, Z), new Vector3(-In, High, Z), new Vector3(-Out, High, Z), new Vector3(-Out, Low, Z));
        };
    }
}
