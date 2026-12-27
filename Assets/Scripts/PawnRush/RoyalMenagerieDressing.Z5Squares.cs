using System;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // Zone 5, the squares the orangutans lift people from (R1121, 2026-12-22, the user: "타겟 구역까지 가면 오랑우탄이 가까이 가면서
    // 올려주고"; ArtSource/PawnRush/RoyalMenagerieModels/rm_z5_squares.py). RM_Z5_Square - a lavender tile in a wooden frame with
    // the print of the hand that comes in under it - in each square's own frame, over its grey mat and edges: under the chess
    // table's marble and walnut the mat did not show. It is part of the square, so it goes in and out of sight with it.
    public sealed partial class RoyalMenagerieDressing
    {
        static readonly Action<RoyalMenagerieDressing> OrangutanSquares = d =>
        {
            var tile = Load("Z5", "RM_Z5_Square");
            if (tile == null) return;
            for (int o = 0; o < T.Orangs; o++)
                for (int h = 0; h < 2; h++)
                    foreach (var square in d.FindAll("RM orangutan " + o + "'s square " + h))
                    {
                        if (d.HangOn(square, tile) != null) d.Models++;
                        Cover(square, "RM square's mat", d.Covered);
                        Cover(square, "RM square's edge", d.Covered);
                    }
        };
    }
}
