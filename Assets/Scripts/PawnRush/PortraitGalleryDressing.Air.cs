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
            // R1083 12-16 (the user: "붓이 너무 커서 이질감이 느껴지고"): the hand-sized long-handled brush in the 3.2 m one's
            // stead (pg_g3_hand_brush.py); MotionAir moves it onto the restorer and into her hands
            new Hang { zone = "G3", model = "pg_g3_hand_brush", on = "PG restorer's brush", under = "PG restorer's brush",
                       covers = new[] { "PG long brush" } },
        };

        // G4: the three racks ride their roots (HangingRack slides them); the store in the section's frame. Kept grey on
        // purpose (as G2 keeps its passage's): the store's two wall blocks - their slots and doorways are the holes, their
        // gallery face the G8 shell's; the wall models' plaster stands 2 cm in front.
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
            // the two hall-side doorstep ledges (pg_g4_ledges.py, A09 cell 5's boards, C4's iron corner plates): the 0.7 m in
            // the hall; their colliders stay
            new Hang { zone = "G4", model = "pg_g4_ledges",
                       covers = new[] { "PG bridge doorstep W ledge", "PG beam doorstep W ledge" } },
            // R1083 12-15: the two doorways' other jambs (pg_g4_jambs.py, pg_g4_store's casing boards): the bridge doorway's
            // south (z 78) and the beam doorway's north (z 105.5) reveals were the end walls' grey faces. Pictures only.
            new Hang { zone = "G4", model = "pg_g4_jambs" },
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
                // G8 ceiling (pg_g8_ceiling.py, as PG_C0, the user 12-13): the honey wood and glass vault over the whole hall,
                // springing at 25.2 m; the flat grey ceiling and its panes are pictures only (no colliders)
                new Hang { zone = "G8", model = "pg_g8_vault", covers = new[] { "PG ceiling", "PG skylight pane" } },
                // the frieze on all four walls between pg-shell's cornice (top 24.0) and the vault's curb (25.1), A02d's
                // swags and gold strip; nothing grey under it
                new Hang { zone = "G8", model = "pg_g8_frieze" },
                // A02c's tie beams across the hall under every third rib (24.55 .. 25.0 m), short posts and knee braces on
                // the frieze, grey steel straps (PG_Steel); pictures only, nothing grey under them
                new Hang { zone = "G8", model = "pg_g8_beams" },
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

    // The dressed beam boards follow the clock as the grey ones do (BeamBoards): hidden while their board is lifted, their
    // own materials otherwise. While a crew grips one (the warning, T.BoardWarn 0.6 s - when and how long unchanged) it
    // takes the gallery's warning look (PortraitGalleryWarnLook, PLAN 2 '예고 그래픽', the user 12-13 with a picture of
    // the board painted flat pink): its grain warmed red-orange, its edges glowing, a pulse quickening to the lift; and
    // where whoever stands on it falls - the hall floor under the beam on the side away from the crews - a soft glowing
    // patch for the same 0.6 s. With the warning look switched off, the old flat paint. A picture only.
    public sealed class PortraitGalleryBoardModels : MonoBehaviour
    {
        const float RampIn = .08f;                     // s: the look comes on over this much of the 0.6 s
        const float FallOut = 2.5f, FallDown = 1.5f;   // m: the patch's centre off the beam (away from the crews), the ray's start under it

        Renderer[][] boards = new Renderer[0][];
        Material[][][] own = new Material[0][][];
        Material warning;
        int[] shown = new int[0];
        PortraitGalleryWarnLook.WarnFloor[] falls = new PortraitGalleryWarnLook.WarnFloor[0];
        bool[] fallTried = new bool[0];

        public void Set(Renderer[][] models, Material grip)
        {
            boards = models;
            warning = grip;
            own = new Material[models.Length][][];
            shown = new int[models.Length];
            falls = new PortraitGalleryWarnLook.WarnFloor[models.Length];
            fallTried = new bool[models.Length];
            for (int j = 0; j < models.Length; j++)
            {
                own[j] = new Material[models[j].Length][];
                for (int i = 0; i < models[j].Length; i++) own[j][i] = models[j][i].sharedMaterials;
                shown[j] = -1;
            }
        }

        // How far into its grip slot j is (0 .. BoardWarn), or -1 if no crew grips it now.
        static float Gripped(int j, double now)
        {
            for (int c = 0; c < T.Crews; c++)
            {
                T.Crew(c, now, out int s, out float r);
                if (T.Source(s) == j && r < T.BoardWarn) return r;
            }
            return -1f;
        }

        void LateUpdate()
        {
            double now = ObstacleClock.Now;
            bool look = PortraitGalleryWarnLook.Enabled;
            for (int j = 0; j < boards.Length; j++)
            {
                int s = T.Board(j, now);
                if (look)
                {
                    float r = s == 1 ? Gripped(j, now) : -1f;
                    float k = r >= 0f ? Mathf.Clamp01(r / RampIn) : 0f, urgency = r >= 0f ? r / T.BoardWarn : 0f;
                    if (s != shown[j])
                    {
                        shown[j] = s;
                        for (int i = 0; i < boards[j].Length; i++)
                        {
                            var b = boards[j][i];
                            if (b == null) continue;
                            if (s == 2) PortraitGalleryWarnLook.Set(new[] { b }, 0f, 0f);   // its own materials back before hiding
                            b.enabled = s != 2;
                        }
                    }
                    if (s != 2) PortraitGalleryWarnLook.Set(boards[j], k, urgency);
                    var f = Fall(j, k > 0f);
                    if (f != null) PortraitGalleryWarnLook.Set(f, k, urgency);
                    continue;
                }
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

        // The patch where slot j's runner lands (made the first time it is wanted: the floor is found by a ray down).
        PortraitGalleryWarnLook.WarnFloor Fall(int j, bool wanted)
        {
            if (falls[j] != null || !wanted || fallTried[j]) return falls[j];
            fallTried[j] = true;
            float l = T.BridgeL / T.Slots;
            Vector3 from = transform.TransformPoint(new Vector3(-FallOut, -FallDown, BeamBoards.SlotZ(j)));
            if (!Physics.Raycast(from, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore)) return null;
            falls[j] = PortraitGalleryWarnLook.Floor(transform, hit.point + Vector3.up * .02f, new Vector2(3.2f, l + .6f),
                                                     transform.forward, false, "PG beam board " + (j + 1) + " fall (warning)");
            return falls[j];
        }
    }
}
