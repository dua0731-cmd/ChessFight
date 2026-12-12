using System;
using System.Collections.Generic;
using UnityEngine;
using B = ChessFight.PawnRush.FlagDrillYardBuilder;

namespace ChessFight.PawnRush
{
    // Zone 3 (the east band gallery, the reviewing stand with the sabre arches, the terrace, the king's flagpole, the exit)
    // over the grey box, as ArtSource/PawnRush/FlagDrillYard/Rules/Z3/z3_rules.py lays it out (12-12). The models are in
    // Resources/FlagDrillYard/Models/Z3/<name>/, written by Rules/Z3/z3_unity_export.py with each model's json fixes
    // already applied (cuts, foot at 0, middle over the origin); its unity_sizes.json holds the sizes fitted with here.
    //  - the people ride the builder's own figures (the guards, the arch officers, the seated officers, the bandsmen, the
    //    trumpeters), rigged, each on a looped clip; every figure's picture is covered.
    //  - the C# sabre blades (FlagDrillYardArches) stay as they are: the officers hold the resting pose, front pair raised
    //    and back pair crossed (hold_W / hold_E); their arms do not follow an honour or an inspection yet.
    //  - the balustrades (A06 bays about every 2 m, an A07 post at each joint, corner and end) over every rail run, kept
    //    behind the walk face and tilted with the ramps; the officers' seats get the same bays on the block's upper 1.2 m.
    //  - the exit gateway (A08), the king's flagpole foot (A09, the Blender one: the 3D one is thinner than the C# pole, NOTES 6) and its crown (A10).
    //  - not done here (waits on the user): the sheet's wall texture on the grey-box walls, the flagstone floors (R02),
    //    the king's standard as cloth (U1).
    public sealed partial class FlagDrillYardDressing
    {
        const string Z3 = "Z3";
        const string Guard3 = "Z3_A01_royal_guard", Officer3 = "Z3_A02_sabre_officer", Seated3 = "Z3_A03_seated_officer",
                     Drummer3 = "Z3_A04_band_drummer", Trumpeter3 = "Z3_A05_trumpeter", Bay3 = "Z3_A06_balustrade_bay",
                     Post3 = "Z3_A07_balustrade_post", Gateway3 = "Z3_A08_exit_gateway", PoleFoot3 = "Z3_A09_kings_pole_foot",
                     Finial3 = "Z3_A10_kings_pole_finial";

        // The sizes the exported models have (unity_sizes.json): w across, h up, d front to back.
        const float BayW = 2f, BayH = 1.2f, BayD = .32f, PostW = .45f, PostH = 1.546f;
        // The rules' fit: a bay 0.24 deep (the 0.2 rail and 2 cm a side), a post 0.45 square and 1.55 high.
        const float BayDepth = .24f, PostFitW = .45f, PostFitH = 1.55f, BayPitch = 2f;

        // Each rigged person is exported at the height the rules fit it to (guard 2.3 = GuardH, the others 1.9 and the
        // seated 1.45), its foot at 0 and its middle over the origin, so it rides at the figure's feet unscaled.
        // Yaw: the model's front onto the host's +z is 0; 180 looks south, 90 east, -90 west.
        static readonly Hang[] Z3Riders =
        {
            // the guards between and beside the arches face the stand's way in (south)
            new Hang { zone = Z3, model = Guard3, on = "FDY stand guard", yaw = 180f, clip = "attention_idle", covers = new[] { "FDY stand guard" } },
            // the band along the gallery's outer side looks west over the walk, its drum built in
            new Hang { zone = Z3, model = Drummer3, on = "FDY bandsman", yaw = -90f, clip = "drum_march",
                       covers = new[] { "FDY bandsman", "FDY bandsman's drum" } },
            // the trumpeters by the exit face the terrace (south)
            new Hang { zone = Z3, model = Trumpeter3, on = "FDY trumpeter", yaw = 180f, clip = "trumpet_play", covers = new[] { "FDY trumpeter" } },
            // the stone: the exit's posts and arch, the king's pole foot (the C# shaft stays: A09's stub is 2 % wider so
            // it hides the shaft's foot), its crown on the shaft's top
            new Hang { zone = Z3, model = Gateway3, offset = new Vector3(0f, B.StandY, B.ExitZ - .3f), yaw = 180f,
                       covers = new[] { "FDY exit post", "FDY exit arch" } },
            new Hang { zone = Z3, model = PoleFoot3, offset = new Vector3(B.KingsPole.x, B.StandY, B.KingsPole.y), yaw = 180f,
                       scale = new Vector3(1.02f, 1f, 1.02f), covers = new[] { "FDY king's flagpole foot" } },
            new Hang { zone = Z3, model = Finial3, offset = new Vector3(B.KingsPole.x, B.StandY + B.KingsPoleH, B.KingsPole.y), yaw = 180f },
            // the C# rails each run of bays and posts dresses (the ramp parapets are slopes; "FDY stand rail E" is a
            // 0.5 m stub the rules leave)
            new Hang
            {
                covers = new[]
                {
                    "FDY east gallery parapet S", "FDY east gallery parapet W", "FDY east gallery parapet E", "FDY stand ramp parapet",
                    "FDY stand platform parapet E", "FDY stand platform parapet N", "FDY stand rail S", "FDY stand rail W",
                    "FDY terrace rail W", "FDY terrace rail E", "FDY terrace rail N",
                },
            },
        };

        static readonly Action<FlagDrillYardDressing> Z3Place = d =>
        {
            // The arch officers look into their arch: one west of it (looking east, its front sabre in the right hand),
            // one east of it (looking west, the left hand). They stand still; the blades move.
            foreach (var officer in d.FindAll("FDY officer"))
            {
                bool westOfArch = officer.localPosition.x < NearestArchX(officer.localPosition.x);
                d.Place(Z3, Officer3, officer, Vector3.zero, westOfArch ? 90f : -90f, Vector3.one, westOfArch ? "hold_W" : "hold_E");
            }
            d.CoverPieces("FDY officer");
            d.CoverPieces("FDY officer's hat");
            d.CoverPieces("FDY officer's sash");
            // The seated officers face the aisle.
            foreach (var seated in d.FindAll("FDY seated officer"))
                d.Place(Z3, Seated3, seated, Vector3.zero, seated.localPosition.x < 0f ? 90f : -90f, Vector3.one, "seated_idle");
            d.CoverPieces("FDY seated officer");
            Balustrades(d);
        };

        static float NearestArchX(float x)
        {
            float best = FlagDrillYardTimes.ArchX[0];
            foreach (float a in FlagDrillYardTimes.ArchX)
                if (Mathf.Abs(a - x) < Mathf.Abs(best - x)) best = a;
            return best;
        }

        // Every balustrade run of the rules (z3_layout.rail_runs): a and b on the judgment block's face toward the walk at
        // the bays' foot, walk pointing from that face to where the player is.
        static IEnumerable<(Vector3 a, Vector3 b, Vector2 walk)> Z3RailRuns()
        {
            float e0 = B.EastX0 + B.Rail, e1 = B.EastX1 - B.Rail, s1 = B.StandY + B.Parapet;
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            // the east gallery: south end over the bridge ramp and the landing, west, east, the ramp up, the platform
            yield return (P(B.EastX0, B.BridgeY, B.EastZ0 + B.Rail), P(B.EastRampX, B.EastY, B.EastZ0 + B.Rail), new Vector2(0f, 1f));
            yield return (P(B.EastRampX, B.EastY, B.EastZ0 + B.Rail), P(B.EastX1, B.EastY, B.EastZ0 + B.Rail), new Vector2(0f, 1f));
            yield return (P(e0, B.BridgeY, B.EastZ0), P(e0, B.BridgeY, B.BridgeZ0), new Vector2(1f, 0f));
            yield return (P(e0, B.EastY, B.BridgeZ1), P(e0, B.EastY, B.EastRampZ0), new Vector2(1f, 0f));
            yield return (P(e1, B.EastY, B.EastZ0), P(e1, B.EastY, B.EastRampZ0), new Vector2(-1f, 0f));
            yield return (P(e0, B.EastY, B.EastRampZ0), P(e0, B.StandY, B.EastRampZ1), new Vector2(1f, 0f));
            yield return (P(e1, B.EastY, B.EastRampZ0), P(e1, B.StandY, B.EastRampZ1), new Vector2(-1f, 0f));
            yield return (P(e1, B.StandY, B.EastRampZ1), P(e1, B.StandY, B.EastLandZ1), new Vector2(-1f, 0f));
            yield return (P(B.EastX0, B.StandY, B.EastLandZ1 - B.Rail), P(B.EastX1, B.StandY, B.EastLandZ1 - B.Rail), new Vector2(0f, -1f));
            // the stand's forecourt
            yield return (P(-B.StandX, B.StandY, B.StandZ0 + B.Rail), P(B.StandX, B.StandY, B.StandZ0 + B.Rail), new Vector2(0f, 1f));
            yield return (P(-B.StandX + B.Rail, B.StandY, B.StandZ0), P(-B.StandX + B.Rail, B.StandY, B.ForeZ1), new Vector2(1f, 0f));
            // the officers' seats (R04): the 2.4 m block's faces, the walk outside the block
            yield return (P(-B.AisleX, s1, B.ForeZ1), P(-B.AisleX, s1, B.StandZ1), new Vector2(1f, 0f));
            yield return (P(B.AisleX, s1, B.ForeZ1), P(B.AisleX, s1, B.StandZ1), new Vector2(-1f, 0f));
            yield return (P(-B.StandX, s1, B.ForeZ1), P(-B.AisleX, s1, B.ForeZ1), new Vector2(0f, -1f));
            yield return (P(B.AisleX, s1, B.ForeZ1), P(B.StandX, s1, B.ForeZ1), new Vector2(0f, -1f));
            yield return (P(-B.StandX, s1, B.StandZ1), P(-B.AisleX, s1, B.StandZ1), new Vector2(0f, 1f));
            yield return (P(B.AisleX, s1, B.StandZ1), P(B.StandX, s1, B.StandZ1), new Vector2(0f, 1f));
            yield return (P(-B.StandX, s1, B.ForeZ1), P(-B.StandX, s1, B.StandZ1), new Vector2(-1f, 0f));
            yield return (P(B.StandX, s1, B.ForeZ1), P(B.StandX, s1, B.StandZ1), new Vector2(1f, 0f));
            // the terrace: west, east, the north side but the exit's 12 m
            yield return (P(-B.TerraceX + B.Rail, B.StandY, B.StandZ1), P(-B.TerraceX + B.Rail, B.StandY, B.ExitZ), new Vector2(1f, 0f));
            yield return (P(B.TerraceX - B.Rail, B.StandY, B.StandZ1), P(B.TerraceX - B.Rail, B.StandY, B.ExitZ), new Vector2(-1f, 0f));
            yield return (P(-B.TerraceX, B.StandY, B.ExitZ - B.Rail), P(-B.ExitHalf - .3f, B.StandY, B.ExitZ - B.Rail), new Vector2(0f, -1f));
            yield return (P(B.ExitHalf + .3f, B.StandY, B.ExitZ - B.Rail), P(B.TerraceX, B.StandY, B.ExitZ - B.Rail), new Vector2(0f, -1f));
        }

        // R03 as z3_rules.rule_balustrades: bays fitted to their share of the run, the rail's 1.2 m and 0.24 deep, kept
        // behind the walk face (2 cm proud at most), tilted with a ramp; posts upright at every joint (a corner's two are one).
        static void Balustrades(FlagDrillYardDressing d)
        {
            var posts = new List<Vector3>();
            foreach (var (a, b, walk) in Z3RailRuns())
            {
                var w = new Vector3(walk.x, 0f, walk.y);
                var flat = new Vector3(b.x - a.x, 0f, b.z - a.z);
                float run = flat.magnitude;
                var u = flat / run;
                int n = Mathf.Max(1, Mathf.RoundToInt(run / BayPitch));
                float slope = Mathf.Atan2(b.y - a.y, run);
                float yaw = Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg;          // the bay's front looks at the walk
                for (int k = 0; k <= n; k++)
                {
                    var p = Vector3.Lerp(a, b, (float)k / n) - w * (PostFitW * .5f - .02f);
                    bool seen = false;
                    foreach (var q in posts)
                        if ((p - q).magnitude <= .4f) { seen = true; break; }
                    if (!seen) posts.Add(p);
                }
                float length = run / n - PostFitW + .04f;
                var scale = new Vector3(length / Mathf.Cos(slope) / BayW, B.Parapet / BayH, BayDepth / BayD);
                var tilt = Quaternion.FromToRotation(u, (b - a).normalized);   // about the walk axis, the ramp's slope
                for (int k = 0; k < n; k++)
                {
                    var c = Vector3.Lerp(a, b, (k + .5f) / n) - w * (BayDepth * .5f - .02f);
                    var bay = d.Place(Z3, Bay3, null, c, yaw, scale);
                    if (bay != null && Mathf.Abs(slope) > 1e-4f)
                        bay.transform.parent.localRotation = tilt * bay.transform.parent.localRotation;
                }
            }
            var postScale = new Vector3(PostFitW / PostW, PostFitH / PostH, PostFitW / PostW);
            foreach (var p in posts) d.Place(Z3, Post3, null, p, 180f, postScale);
        }
    }
}
