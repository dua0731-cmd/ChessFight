using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // pg-top's zones (2026-12-11, ArtSource/PawnRush/PortraitGalleryModels/PLAN.md): G6 the skylight's louvers, from
    // pg_g6_export.py; G7 the portrait rooms and the balcony's rail, from pg_g7_export.py (12-12). Every part was compared
    // with its PG_A11 / PG_A12 / PG_A13 sheet cell and confirmed by the user one by one.
    public sealed partial class PortraitGalleryDressing
    {
        // The louvers' hinges sit 5 cm under the walking face (the builder's); the dressed slat is 22 cm thick and turns
        // on iron pins at its middle, 6 cm lower. Each hinge comes down that far - a picture only: Louvers sets just its
        // rotation, and the slats' floors are their own colliders.
        const float LouverPinDrop = .06f;

        static readonly Hang[] TopG6 = BuildG6();

        static Hang[] BuildG6()
        {
            var list = new List<Hang>();
            for (int i = 1; i <= PortraitGalleryTimes.SlatCount; i++)
                list.Add(new Hang { zone = "G6", model = "pg_g6_louver_slat", on = "PG louver " + i, under = "PG louver " + i, covers = new[] { "PG louver slat" } });
            list.Add(new Hang { zone = "G6", model = "pg_g6_louver_rails", on = "PG skylight walk", under = "PG skylight walk", covers = new[] { "PG louver stringer" } });
            list.Add(new Hang { zone = "G6", model = "pg_g6_louver_crank", covers = new[] { "PG louver crank" } });
            list.Add(new Hang { zone = "G6", model = "pg_g6_doorstep_E", covers = new[] { "PG skylight doorstep E ledge" } });
            list.Add(new Hang { zone = "G6", model = "pg_g6_doorstep_W", covers = new[] { "PG skylight doorstep W ledge" } });
            list.Add(new Hang { zone = "G6", model = "pg_g6_landing_rail", covers = new[] { "PG west landing rail" } });
            list.Add(new Hang { zone = "G6", model = "pg_g6_crank_servant", on = "PG servant at the louvers' crank", under = "PG servant at the louvers' crank",
                                covers = new[] { "PG servant at the louvers' crank body", "PG servant at the louvers' crank head" } });
            return list.ToArray();
        }

        // G7: k = 2 p + d, partition p's west (d 0) or east (d 1) portrait. The canvas, the leaf and the torn canvas ride the
        // builder's own pictures, so PortraitRooms' SetActive shows and hides them with the state; the leaf's hinge is the
        // first "PG hidden door leaf" of each pair (index 2 k), the picture under it the second.
        static readonly Hang[] TopG7 = BuildG7();

        static Hang[] BuildG7()
        {
            int partitions = PortraitGalleryTimes.PartitionZ.Length;
            var list = new List<Hang>();
            for (int p = 1; p <= partitions; p++)
                list.Add(new Hang { zone = "G7", model = "pg_g7_partition_" + p, covers = new[] { "PG partition " + p } });
            list.Add(new Hang { zone = "G7", covers = new[] { "PG portrait frame" } });
            for (int k = 0; k < 2 * partitions; k++)
            {
                list.Add(new Hang { zone = "G7", model = "pg_g7_canvas_" + k, on = "PG portrait canvas", index = k, under = "PG portrait canvas", covers = new[] { "PG portrait canvas" } });
                list.Add(new Hang { zone = "G7", model = "pg_g7_leaf", on = "PG hidden door leaf", index = 2 * k, under = "PG hidden door leaf", covers = new[] { "PG hidden door leaf" } });
                list.Add(new Hang { zone = "G7", model = "pg_g7_leaf_canvas_" + k, on = "PG hidden door leaf", index = 2 * k });
                list.Add(new Hang { zone = "G7", model = "pg_g7_torn_" + k, on = "PG torn canvas", index = k, under = "PG torn canvas", covers = new[] { "PG torn canvas shred" } });
            }
            list.Add(new Hang { zone = "G7", model = "pg_g7_hatches" });
            list.Add(new Hang { zone = "G7", model = "pg_g7_balcony_rail", covers = new[] { "PG balcony rail" } });
            return list.ToArray();
        }

        static readonly Action<PortraitGalleryDressing> AfterG6 = d =>
        {
            for (int i = 1; i <= PortraitGalleryTimes.SlatCount; i++)
                foreach (var hinge in d.FindAll("PG louver " + i))
                    if (ModelOn(hinge, "pg_g6_louver_slat") != null)
                        hinge.localPosition += Vector3.down * LouverPinDrop;
        };
    }
}
