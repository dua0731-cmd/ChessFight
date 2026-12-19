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
            if (any) beams[0].gameObject.AddComponent<PortraitGalleryBoardModels>().Set(models);
        };
    }

    // The dressed beam boards follow the clock as the grey ones do (BeamBoards): hidden while their board is lifted, shown
    // otherwise. While a crew grips one (the warning, T.BoardWarn 0.6 s - when and how long unchanged) it jolts: it hops up
    // T.JoltHigh twice and drops back, then the crew lifts it (12-19, the user: "예고를 다른 걸로 교체" - the board's
    // red-orange glow and the glowing patch on the hall floor 14 m under it are gone; the patch showed where a fall would
    // land, and a fall is caught on the way down now, PortraitGalleryBuilder.DeadZones). The board's own materials
    // throughout. (At first a picture only, the collider staying put.) Then (the user: "툭툭 두드리는 사운드랑 예고를 살짝만 넣어줘")
    // the gallery's warning look comes back faint (Faint of it: a light warming, a dim edge, the same pulse) while the
    // board jolts, and each hop lands with a knock (PortraitGallerySound, PgBoardKnock at T.HopAt + T.HopLong). Still no patch
    // on the hall floor. Then ("예고 된 후 레그돌 기물 발이랑 판자랑 타이밍을 못맞추는 거 같아") the jolts are the slot's own: its
    // body hops (BeamBoard, T.BoardHop) and the model, riding it, with it - the feet on it too.
    public sealed class PortraitGalleryBoardModels : MonoBehaviour
    {
        const float Faint = .3f, RampIn = .08f;                       // the warning look's share, and how fast it comes on

        Renderer[][] boards = new Renderer[0][];
        int[] shown = new int[0];

        public void Set(Renderer[][] models)
        {
            boards = models;
            shown = new int[models.Length];
            for (int j = 0; j < models.Length; j++) shown[j] = -1;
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
            for (int j = 0; j < boards.Length; j++)
            {
                int s = T.Board(j, now);
                bool look = PortraitGalleryWarnLook.Enabled;
                if (s != shown[j])
                {
                    shown[j] = s;
                    for (int i = 0; i < boards[j].Length; i++)
                    {
                        var b = boards[j][i];
                        if (b == null) continue;
                        if (s == 2 && look) PortraitGalleryWarnLook.Set(new[] { b }, 0f, 0f);   // its own materials back before hiding
                        b.enabled = s != 2;
                    }
                }
                float r = s == 1 ? Gripped(j, now) : -1f;
                if (look && s != 2)
                    PortraitGalleryWarnLook.Set(boards[j], r >= 0f ? Faint * Mathf.Clamp01(r / RampIn) : 0f, r >= 0f ? r / T.BoardWarn : 0f);
            }
        }
    }
}
