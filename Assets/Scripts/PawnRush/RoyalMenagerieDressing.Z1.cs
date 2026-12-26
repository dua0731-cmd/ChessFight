using System;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // Zone 1, the tigers' meat lines (R1121 map production step 6, 2026-12-21: the user "확정, 유니티에 걸어" after the
    // meat lump; ArtSource/PawnRush/RoyalMenagerieModels/rm_z1_tigers.py, sheet RM_A03). Three models:
    //   RM_Z1_Lines   - the section's frame: every line's rope in its sandy groove and the candy-striped rope post by the
    //                   rail; covers the builder's half-metre rope and groove strips and the post box.
    //   RM_Z1_PitRail - the section's frame: cream rails and balusters along every "RM pit rail" run, a striped post with a
    //                   gold ball at every second bar; covers the "RM pit rail (bars)" groups (pictures only; the unseen
    //                   colliders stay).
    //   RM_Z1_Meat    - a lump's own frame (origin = the ball's middle, the bone along +x): on a stand inside every
    //                   "RM meat <k>" ball, which the clock moves and turns (12-25, MeatLineTiger.PosePicture; before, the
    //                   stand turned the bone up the line by the ball's motion).
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Hang[] TigerZone =
        {
            new Hang { zone = "Z1", model = "RM_Z1_Lines", on = null, under = "RM ① tigers on the meat lines",
                       covers = new[] { "RM meat line's rope", "RM meat line's groove", "RM meat line's post" } },
            new Hang { zone = "Z1", model = "RM_Z1_PitRail", on = null, under = null,
                       covers = new[] { "RM pit rail (bars)" } },
        };

        static readonly Action<RoyalMenagerieDressing> TigerZoneMeat = d =>
        {
            var lump = Load("Z1", "RM_Z1_Meat");
            if (lump == null) return;
            for (int k = 0; k < T.LineB.Length; k++)
            {
                var meats = d.FindAll("RM meat " + k);
                if (meats.Count == 0) continue;
                var meat = meats[0];
                var stand = d.Stand(meat, "RM meat stand " + k, Vector3.zero, Quaternion.identity);
                if (d.HangOn(stand, lump) != null) d.Models++;
                Cover(meat, "RM meat " + k, d.Covered);
            }
        };
    }
}
