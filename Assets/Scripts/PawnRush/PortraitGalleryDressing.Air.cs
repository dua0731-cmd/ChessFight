using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush
{
    // pg-air's zones (2026-12-12, ArtSource/PawnRush/PortraitGalleryModels/PLAN.md): G3 the restorer's seesaw scaffold
    // (pg_g3_export.py), G4 the picture store (pg_g4_export.py), G5 the frame beam and the east upper floor
    // (pg_g5_export.py). Every part was compared with its PG_A03 / PG_A07 / PG_A08 / PG_A09 / PG_A10 / PG_A13 sheet cell and
    // confirmed by the user one by one.
    public sealed partial class PortraitGalleryDressing
    {
        // G3: the moving parts hang on their moving objects (SeesawPlank turns the plank, walks the restorer along it and
        // shows the brush while he paints); the paint drips on the plank stay the grey box's.
        static readonly Hang[] AirG3 =
        {
            // the tower (its foot on the hall's floor), both fixed boards and their trestles, the portrait being restored
            // (scaled into its room between the tower and the west trestle), the stool and palette at the east board's end
            new Hang { zone = "G3", model = "pg_g3_scaffold", on = "PG scaffold bridge", under = "PG scaffold bridge",
                       covers = new[] { "PG scaffold boards", "PG scaffold pole", "PG trestle pole", "PG trestle axle",
                                        "PG portrait being restored", "PG portrait being restored frame" } },
            new Hang { zone = "G3", model = "pg_g3_seesaw_plank", on = "PG seesaw plank", under = "PG seesaw plank",
                       covers = new[] { "PG seesaw plank board" } },
            new Hang { zone = "G3", model = "pg_g3_restorer", on = "PG restorer", under = "PG restorer",
                       covers = new[] { "PG restorer body", "PG restorer head", "PG paint bucket" } },
            new Hang { zone = "G3", model = "pg_g3_long_brush", on = "PG restorer's brush", under = "PG restorer's brush",
                       covers = new[] { "PG long brush" } },
        };

        // G4: the three racks ride their roots (HangingRack slides them); the store in the section's frame. Kept grey on
        // purpose (as G2 keeps its passage's): the store's two wall blocks - their slots and doorways are the holes, their
        // gallery face the G8 shell's; the wall models' plaster stands 2 cm in front - and the hall-side doorstep ledges.
        static readonly Hang[] AirG4 =
        {
            new Hang { zone = "G4", model = "pg_g4_rack_gate1", on = "PG hanging rack (gate 1)", under = "PG hanging rack (gate 1)",
                       covers = new[] { "PG rack mesh", "PG rack carriage top", "PG picture on the rack", "PG picture on the rack frame" } },
            new Hang { zone = "G4", model = "pg_g4_rack_gate2", on = "PG hanging rack (gate 2)", under = "PG hanging rack (gate 2)",
                       covers = new[] { "PG rack mesh", "PG rack carriage top", "PG picture on the rack", "PG picture on the rack frame" } },
            new Hang { zone = "G4", model = "pg_g4_climbing_rack", on = "PG hanging rack (the climb)", under = "PG hanging rack (the climb)",
                       covers = new[] { "PG climbing rack mesh", "PG climbing rack bar" } },
            // walls' timber and plaster, slots' iron, end walls, ceiling, floor boards, the step's face, the three rails,
            // the rack bay, the stored racks with their rods, the store keeper with his hook pole
            new Hang { zone = "G4", model = "pg_g4_store",
                       covers = new[] { "PG store ceiling", "PG bridge doorstep W", "PG store ramp", "PG store ramp fill",
                                        "PG store step foot", "PG store landing (14 m)", "PG rack rail", "PG stored rack",
                                        "PG store keeper", "PG rack bay floor", "PG rack bay wall W", "PG rack bay wall S",
                                        "PG rack bay wall N", "PG rack bay ceiling",
                                        // the builder's thin top strips are siblings of their blocks, not children
                                        "PG bridge doorstep W top", "PG store step foot top", "PG store landing (14 m) top" } },
        };

        // Paint that is not the library's one colour (the G3 buckets, the palette's dabs, the brush's bristles): the
        // export names each such piece "... #RRGGBB" and it takes that colour here.
        static readonly Action<PortraitGalleryDressing> AfterPaintTags = d =>
        {
            var block = new MaterialPropertyBlock();
            foreach (var r in d.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                int at = n.LastIndexOf('#');
                if (at < 0 || n.Length - at != 7) continue;
                if (!ColorUtility.TryParseHtmlString(n.Substring(at), out var c)) continue;
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", c);
                block.SetColor("_Color", c);
                r.SetPropertyBlock(block);
            }
        };

        static readonly Hang[] AirG5 = BuildG5();

        static Hang[] BuildG5()
        {
            var list = new List<Hang>
            {
                // the iron girder, the crews' rail, the two chains and the new king's two-faced portrait, in the beam's frame
                new Hang { zone = "G5", model = "pg_g5_frame_beam", on = "PG frame beam", under = "PG frame beam",
                           covers = new[] { "PG frame beam iron", "PG crews' rail", "PG the new king's portrait",
                                            "PG the new king's portrait frame", "PG portrait chain" } },
                // the passage: walls (the west one open at its doorways and windows, with the gallery's face of it), floor,
                // ramp, ceiling, ladder, window frames - in the section's frame
                new Hang { zone = "G5", model = "pg_g5_east_upper",
                           covers = new[] { "PG east upper*", "PG upper ladder*", "PG upper window", "PG beam doorstep E ledge",
                                            "PG skylight doorstep E", "PG skylight doorstep E top" } },
                new Hang { zone = "G5", model = "pg_g5_spare_boards", covers = new[] { "PG spare boards (west)", "PG spare boards (east)" } },
            };
            // each slot's board: the grey board's mesh is taken away (BeamBoards switches its renderer and paints it red as
            // the warning); BoardModels below shows and paints the model the same way
            for (int j = 1; j <= T.Slots; j++)
                list.Add(new Hang { zone = "G5", model = "pg_g5_beam_board", on = "PG beam board " + j, under = "PG beam board " + j,
                                    blank = new[] { "PG beam board " + j } });
            for (int c = 1; c <= T.Crews; c++)
            {
                // the board a crew carries (BeamBoards shows and hides the object itself)
                list.Add(new Hang { zone = "G5", model = "pg_g5_beam_board", on = "PG lifted board " + c, under = "PG lifted board " + c,
                                    covers = new[] { "PG lifted board " + c } });
                // the crew: its cradle on the rail and its two workers (the crew slides along the beam with its gap)
                list.Add(new Hang { zone = "G5", model = "pg_g5_crew", on = "PG hanging crew " + c, under = "PG hanging crew " + c,
                                    covers = new[] { "PG hanging worker" } });
            }
            return list.ToArray();
        }

        static readonly Action<PortraitGalleryDressing> AfterG5 = d =>
        {
            var beams = d.FindAll("PG frame beam");
            if (beams.Count == 0) return;
            var models = new Renderer[T.Slots][];
            bool any = false;
            for (int j = 0; j < T.Slots; j++)
            {
                var hosts = d.FindAll("PG beam board " + (j + 1));
                var m = hosts.Count > 0 ? ModelOn(hosts[0], "pg_g5_beam_board") : null;
                models[j] = m != null ? m.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
                any |= m != null;
            }
            if (any) beams[0].gameObject.AddComponent<PortraitGalleryBoardModels>().Set(models, Look.Comb);
        };
    }

    // The dressed beam boards follow the clock as the grey ones do (BeamBoards): hidden while their board is lifted, all
    // painted the grip's red while a crew grips it (the warning), their own materials otherwise. A picture only.
    public sealed class PortraitGalleryBoardModels : MonoBehaviour
    {
        Renderer[][] boards = new Renderer[0][];
        Material[][][] own = new Material[0][][];
        Material warning;
        int[] shown = new int[0];

        public void Set(Renderer[][] models, Material grip)
        {
            boards = models;
            warning = grip;
            own = new Material[models.Length][][];
            shown = new int[models.Length];
            for (int j = 0; j < models.Length; j++)
            {
                own[j] = new Material[models[j].Length][];
                for (int i = 0; i < models[j].Length; i++) own[j][i] = models[j][i].sharedMaterials;
                shown[j] = -1;
            }
        }

        void LateUpdate()
        {
            double now = ObstacleClock.Now;
            for (int j = 0; j < boards.Length; j++)
            {
                int s = T.Board(j, now);
                if (s == shown[j]) continue;
                shown[j] = s;
                for (int i = 0; i < boards[j].Length; i++)
                {
                    var r = boards[j][i];
                    if (r == null) continue;
                    r.enabled = s != 2;
                    if (s == 1 && warning != null)
                    {
                        var red = new Material[own[j][i].Length];
                        for (int k = 0; k < red.Length; k++) red[k] = warning;
                        r.sharedMaterials = red;
                    }
                    else r.sharedMaterials = own[j][i];
                }
            }
        }
    }
}
