using System;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // The test piece (R1121, 2026-12-21, the user: "확정, 시험 한 점"): the tigers' meat winch of sheet RM_A03, on all six
    // meat lines (ArtSource/PawnRush/RoyalMenagerieModels/rm_t0_winch.py). Two models, both written in the frame of
    // "RM winch wheel <k>" (the builder's turning wheel; its local x runs down the line, z along the axle):
    //   RM_T0_WinchDrum  - drum, wound rope, side wheel, axle: rides the wheel, so it turns when the movers turn it;
    //   RM_T0_WinchFrame - the trestle: on a still stand at the wheel's resting pose. (The rope's drop in it, a straight rod
    //                      down from under the drum, is not drawn since 12-27: the rope itself comes off the drum, .Z1Rope.cs.)
    // The graybox wheel, its spoke and the winch post stop drawing (pictures only: no colliders either way).
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Hang[] TestPiece =
        {
            // covers only: the models hang in TestPieceHang (one on the turning wheel, one on a still stand)
            new Hang { zone = "T0", model = null, on = null, under = "RM ① tigers on the meat lines",
                       covers = new[] { "RM winch wheel", "RM winch wheel's spoke", "RM winch post" } },
        };

        static readonly Action<RoyalMenagerieDressing> TestPieceHang = d =>
        {
            var drum = Load("T0", "RM_T0_WinchDrum");
            var frame = Load("T0", "RM_T0_WinchFrame");
            if (drum == null || frame == null) return;
            for (int k = 0; k < T.LineB.Length; k++)
            {
                var wheels = d.FindAll("RM winch wheel " + k);
                if (wheels.Count == 0) continue;
                var wheel = wheels[0];
                if (d.HangOn(wheel, drum) != null) d.Models++;
                // the wheel's resting pose (RoyalMenagerieBuilder.Devices Tigers): the stand never turns
                var rest = Quaternion.Euler(0f, T.YawUp(T.LineB[k]) + T.LineTurn(k, T.WinchR), 0f);
                var stand = d.Stand(wheel.parent, "RM winch stand " + k, wheel.localPosition, rest);
                var trestle = d.HangOn(stand, frame);
                if (trestle == null) continue;
                d.Models++;
                foreach (var part in trestle.GetComponentsInChildren<Renderer>(true))
                    if (part.name == "RM winch rope run") part.enabled = false;
            }
        };
    }
}
