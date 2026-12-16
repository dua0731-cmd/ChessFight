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
            // the holes' rails (user "두툼하게"): drawn 16 cm thick, the 6 cm more outward into the room - the colliders
            // stay the builder's 0.1 m, the hole's side face unchanged
            list.Add(new Hang { zone = "G7", model = "pg_g7_hatch_rails", covers = new[] { "PG hatch rail" } });
            // the box's floor behind each portrait (one model for all ten - door and chute alike); a torn chute's floor
            // lets go by its collider only, so AfterG7 hides the model with it
            list.Add(new Hang { zone = "G7", model = "pg_g7_box_floor", on = "PG portrait box floor", under = "PG portrait box floor",
                                covers = new[] { "PG portrait box floor" } });
            // the chute's back (only behind a chute: PortraitRooms shows the builder's back, the model rides it)
            list.Add(new Hang { zone = "G7", model = "pg_g7_chute_back", on = "PG chute's back", under = "PG chute's back",
                                covers = new[] { "PG chute's back" } });
            // the servants' way's ladders up through the hatches (the plates and rungs stay the climbing colliders)
            list.Add(new Hang { zone = "G7", model = "pg_g7_ladders", covers = new[] { "PG servants' way ladder*" } });
            // the apron, the rooms' floors and the exit floor: cream stone in 1 m slabs (decks exactly, colliders kept)
            list.Add(new Hang { zone = "G7", model = "pg_g7_floors", covers = new[] { "PG balcony apron", "PG portrait room 1 floor",
                                "PG portrait room 2 floor", "PG portrait room 3 floor", "PG portrait room 4 floor", "PG exit floor" } });
            // G7's last grey (12-13, the user "확정" v1, pg_g7_rest.py rest): the balcony's front and undersides from the hall,
            // the rooms' side walls (inside: plaster over the hall's wainscot, drawn 5 cm into the room; on the apron: the
            // hall's cloth), the servants' way in rough boards, the west landing's top, back and ceiling
            list.Add(new Hang { zone = "G7", model = "pg_g7_balcony", covers = new[] { "PG balcony mass", "PG balcony mass W", "PG balcony mass E" } });
            list.Add(new Hang { zone = "G7", model = "pg_g7_sidewalls", covers = new[] { "PG portrait rooms wall W", "PG portrait rooms wall E" } });
            list.Add(new Hang { zone = "G7", model = "pg_g7_way", covers = new[] { "PG servants' way floor", "PG servants' way wall S",
                                "PG servants' way wall", "PG balcony mass N" } });
            // R1083 12-15 (the user saw grey on the landing): the landing's own block too - its top at 18.5 drew level
            // with the model's slabs and won; its hall face under the landing is pg_g8_walls', so nothing opens. The model
            // also lines the niche's two ends (the neighbouring wall blocks' faces), which stay drawn behind it.
            list.Add(new Hang { zone = "G7", model = "pg_g7_landing", covers = new[] { "PG west landing", "PG west landing top",
                                "PG west landing ceiling", "PG west wall by the landing" } });
            return list.ToArray();
        }

        // G8's north end wall (12-13, pg_g8_north_wall.py; pg-top's since R1094's split): the long walls' cloth and wainscot
        // across the hall's face under the balcony, the exit room's face in the frames' doors' stone round the exit's hole.
        // The grey equestrian portrait and crest stay (the user: "넘어가") and come forward, pictures only, in front of it.
        static readonly Hang[] TopG8 =
        {
            new Hang { zone = "G8", model = "pg_g8_north_wall", covers = new[] { "PG gallery wall N" } },
        };

        // how far the grey portrait (behind the new cloth, 10 cm off the grey face) and the crest (behind the exit's frame
        // cap, 16 cm proud) come south
        const float EquestrianForward = .10f, CrestForward = .22f;

        static readonly Action<PortraitGalleryDressing> AfterG8 = d =>
        {
            if (d.FindAll("PG gallery wall N").Count == 0) return;
            bool dressed = false;
            foreach (var w in d.FindAll("PG gallery wall N"))
                if (w.TryGetComponent<Renderer>(out var r) && !r.enabled) dressed = true;
            if (!dressed) return;
            foreach (var name in new[] { "PG equestrian portrait", "PG equestrian portrait frame" })
                foreach (var t in d.FindAll(name)) t.localPosition += Vector3.back * EquestrianForward;
            foreach (var name in new[] { "PG equestrian crest", "PG equestrian crest frame" })
                foreach (var t in d.FindAll(name)) t.localPosition += Vector3.back * CrestForward;
        };

        static readonly Action<PortraitGalleryDressing> AfterG6 = d =>
        {
            for (int i = 1; i <= PortraitGalleryTimes.SlatCount; i++)
                foreach (var hinge in d.FindAll("PG louver " + i))
                    if (ModelOn(hinge, "pg_g6_louver_slat") != null)
                        hinge.localPosition += Vector3.down * LouverPinDrop;
        };

        static readonly Action<PortraitGalleryDressing> AfterG7 = d =>
        {
            foreach (var floor in d.FindAll("PG portrait box floor"))
            {
                var model = ModelOn(floor, "pg_g7_box_floor");
                if (model != null && floor.TryGetComponent<Collider>(out var c))
                    floor.gameObject.AddComponent<PortraitGalleryBoxFloorModel>().Set(c, model.gameObject);
            }
        };
    }

    // A portrait box's dressed floor shows while its floor holds: PortraitRooms turns a torn chute's floor collider off
    // (for good, and back on for a new round) and the grey box was left drawn - the model follows the collider.
    public sealed class PortraitGalleryBoxFloorModel : MonoBehaviour
    {
        Collider floor;
        GameObject model;

        public void Set(Collider c, GameObject m) { floor = c; model = m; }

        void LateUpdate()
        {
            if (floor == null || model == null) return;
            if (model.activeSelf != floor.enabled) model.SetActive(floor.enabled);
        }
    }
}
