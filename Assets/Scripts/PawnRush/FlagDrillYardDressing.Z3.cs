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
    //  - the C# sabre blades (FlagDrillYardArches) are held (R1080, 12-13): SabreHands pins each blade's pivot to the fist
    //    of the officer holding it, and turns that arm with the blade's own angle - the clips arm_R / arm_L sweep from level
    //    (the sabre crossed) to raised over one second, sampled at angle / 80 on a layer over the body's officer_idle. The
    //    blade's angle, gates and timing stay FlagDrillYardArches'; only where its picture starts moves (to the hand).
    //  - the balustrades (A06 bays about every 2 m, an A07 post at each joint, corner and end) over every rail run, kept
    //    behind the walk face and tilted with the ramps; the officers' seats get the same bays on the block's upper 1.2 m.
    //  - the exit gateway (A08), the king's flagpole foot (A09, the Blender one: the 3D one is thinner than the C# pole, NOTES 6),
    //    its timber shaft (R08, Blender, 1.2 across like the collider, three iron bands) and its crown (A10).
    //  - the floors (R02, R1080 12-13, the concept sheet FD_C3): the parade sand over the stand (FDY_Z3_Sand, made by
    //    Rules/Z3/z3_floor_textures.py), the cream flagstones over the terrace, the gallery, its landing, the platform and
    //    the ramps, and the planked deck over the officers' seats (the knight stables' world-tiled PR_KS_Floor_YardPaving
    //    and PR_KS_Floor_LoftPlanks). Only the drawn floor plates change material; every collider stays the builder's.
    //  - not done here: the king's standard as cloth (U1, flag code shared with zones 1 and 2).
    public sealed partial class FlagDrillYardDressing
    {
        const string Z3 = "Z3";
        const string Guard3 = "Z3_A01_royal_guard", Officer3 = "Z3_A02_sabre_officer", Seated3 = "Z3_A03_seated_officer",
                     Drummer3 = "Z3_A04_band_drummer", Trumpeter3 = "Z3_A05_trumpeter", Bay3 = "Z3_A06_balustrade_bay",
                     Post3 = "Z3_A07_balustrade_post", Gateway3 = "Z3_A08_exit_gateway", PoleFoot3 = "Z3_A09_kings_pole_foot",
                     Finial3 = "Z3_A10_kings_pole_finial", Shaft3 = "Z3_R08_kings_pole_shaft";
        // R08's shaft starts 5 cm inside A09's stub (2.8 m) and ends at the C# pole's top, where A10 sits.
        const float ShaftFoot = 2.75f;

        // The sizes the exported models have (unity_sizes.json): w across, h up, d front to back.
        const float BayW = 2f, BayH = 1.2f, BayD = .32f, PostW = .45f, PostH = 1.546f;
        // The rules' fit: a bay 0.24 deep (the 0.2 rail and 2 cm a side), a post 0.45 square and 1.55 high.
        const float BayDepth = .24f, PostFitW = .45f, PostFitH = 1.55f, BayPitch = 2f;

        // Each rigged person is exported at the height the rules fit it to (guard 2.3 = GuardH, the others 1.9 and the
        // seated 1.45), its foot at 0 and its middle over the origin, so it rides at the figure's feet unscaled.
        // Yaw (R1080 12-13, measured by the Z1 session in Unity and seen in the 12-12 dressed pictures, where every Z3 person
        // stood with its back to where it should look): a kit person comes in facing its own +z and Place adds a half
        // turn, so yaw 0 looks at the host's -z (south), 180 north, 90 west, -90 east.
        static readonly Hang[] Z3Riders =
        {
            // the guards between and beside the arches face the stand's way in (south)
            new Hang { zone = Z3, model = Guard3, on = "FDY stand guard", yaw = 0f, clip = "attention_idle", covers = new[] { "FDY stand guard" } },
            // the band along the gallery's outer side looks west over the walk, its drum built in
            new Hang { zone = Z3, model = Drummer3, on = "FDY bandsman", yaw = 90f, clip = "drum_march",
                       covers = new[] { "FDY bandsman", "FDY bandsman's drum" } },
            // the trumpeters by the exit face the terrace (south)
            new Hang { zone = Z3, model = Trumpeter3, on = "FDY trumpeter", yaw = 0f, clip = "trumpet_play", covers = new[] { "FDY trumpeter" } },
            // the stone: the exit's posts and arch, the king's pole foot (A09's stub is 2 % wider so it hides the shaft's
            // foot), the timber shaft over the C# cylinder (its collider stays), its crown on the shaft's top
            new Hang { zone = Z3, model = Gateway3, offset = new Vector3(0f, B.StandY, B.ExitZ - .3f), yaw = 180f,
                       covers = new[] { "FDY exit post", "FDY exit arch" } },
            new Hang { zone = Z3, model = PoleFoot3, offset = new Vector3(B.KingsPole.x, B.StandY, B.KingsPole.y), yaw = 180f,
                       scale = new Vector3(1.02f, 1f, 1.02f), covers = new[] { "FDY king's flagpole foot" } },
            new Hang { zone = Z3, model = Shaft3, offset = new Vector3(B.KingsPole.x, B.StandY + ShaftFoot, B.KingsPole.y), yaw = 180f,
                       covers = new[] { "FDY king's flagpole" } },
            new Hang { zone = Z3, model = Finial3, offset = new Vector3(B.KingsPole.x, B.StandY + B.KingsPoleH, B.KingsPole.y), yaw = 180f },
            // the C# rails each run of bays and posts dresses (the ramp parapets are slopes; "FDY stand rail E" is a
            // 0.5 m stub no run takes: the forecourt's south run and the ramp's west run each end in a post there, which
            // hide it but 5 cm, so it only stops drawing - its collider stays)
            new Hang
            {
                covers = new[]
                {
                    "FDY east gallery parapet S", "FDY east gallery parapet W", "FDY east gallery parapet E", "FDY stand ramp parapet",
                    "FDY stand platform parapet E", "FDY stand platform parapet N", "FDY stand rail S", "FDY stand rail W", "FDY stand rail E",
                    "FDY terrace rail W", "FDY terrace rail E", "FDY terrace rail N",
                },
            },
        };

        static readonly Action<FlagDrillYardDressing> Z3Place = d =>
        {
            // The arch officers look into their arch: one west of it (looking east, its front sabre in the right hand),
            // one east of it (looking west, the left hand). The body breathes and sways (officer_idle); each arm holds its
            // blade where the blade is (SabreHands).
            var officers = new List<GameObject>();
            foreach (var officer in d.FindAll("FDY officer"))
            {
                bool westOfArch = officer.localPosition.x < NearestArchX(officer.localPosition.x);
                var go = d.Place(Z3, Officer3, officer, Vector3.zero, westOfArch ? -90f : 90f, Vector3.one, "officer_idle");
                if (go != null) officers.Add(go);
            }
            SabreHands.Hold(d.GetComponentInChildren<SabreArches>(true), officers);
            d.CoverPieces("FDY officer");
            d.CoverPieces("FDY officer's hat");
            d.CoverPieces("FDY officer's sash");
            // The seated officers face the aisle.
            foreach (var seated in d.FindAll("FDY seated officer"))
                d.Place(Z3, Seated3, seated, Vector3.zero, seated.localPosition.x < 0f ? -90f : 90f, Vector3.one, "seated_idle");
            d.CoverPieces("FDY seated officer");
            Balustrades(d);
            Z3Floors(d);
        };

        // R02 (12-13): the drawn floor plates of zone 3 wear the concept's floors, laid in world space (ChessFight/WorldTiled,
        // a top reads x and z) so any plate takes them at their true scale. Material only: the plates are pictures (the
        // Mass tops) or the ramps' own slabs, and every collider, CourseFloor and size stays the builder's.
        public const string Z3SandMaterial = "FlagDrillYard/Z3/FDY_Z3_Sand", Z3PavingMaterial = "PR_KS_Floor_YardPaving",
                            Z3PlanksMaterial = "PR_KS_Floor_LoftPlanks";
        static readonly Color SeatPlanksTint = new Color(.8f, .64f, .52f, 1f);

        static void Z3Floors(FlagDrillYardDressing d)
        {
            var sand = Resources.Load<Material>(Z3SandMaterial);
            var paving = Resources.Load<Material>(Z3PavingMaterial);
            var planks = Resources.Load<Material>(Z3PlanksMaterial);
            // the sabre arches stand on parade sand from the front rail to the terrace, as on FD_C3
            Wear(d, sand, "FDY reviewing stand top");
            // flagstones: the terrace, the band's gallery and its landing, the platform beside the forecourt, the ramps
            Wear(d, paving, "FDY terrace top", "FDY east gallery top", "FDY east gallery bridge landing top", "FDY stand platform top",
                 "FDY bridge ramp E", "FDY east gallery ramp up to the stand");
            // the officers' seats: a planked deck where the grey box had a cloth, in FD_C3's warmer brown (a tinted copy:
            // the stables keep their own light loft planks)
            if (planks != null)
            {
                planks = new Material(planks) { name = "FDY_Z3_SeatPlanks" };
                planks.SetColor("_Tint", SeatPlanksTint);
            }
            Wear(d, planks, "FDY seats' cloth");
        }

        static void Wear(FlagDrillYardDressing d, Material material, params string[] names)
        {
            if (material == null) return;
            foreach (var name in names)
                foreach (var t in d.FindAll(name))
                    if (t.TryGetComponent<MeshRenderer>(out var r) && !IsInModel(t)) r.sharedMaterial = material;
        }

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

    // The arch officers' hands on the C# sabres (R1080, 12-13; the user: the blade must stay in the hand). One per officer:
    // for each hand that holds a blade, every frame after the animation (LateUpdate), the arm's sweep clip is set to the
    // blade's angle (0 level .. 80 raised -> 0 .. 1 s of arm_R / arm_L, on layer 1 over the arm, the body's officer_idle
    // under it) and the blade's pivot is put in the fist (the hand bone, 8 cm on along the forearm's line). The blade's
    // rotation is FlagDrillYardArches' own (its PosePicture, also a LateUpdate): the two write different things, so their
    // order does not matter; the arm follows the angle one frame late, the blade never leaves the fist.
    public sealed class SabreHands : MonoBehaviour
    {
        const float Grip = .08f, RaisedAngle = 80f;

        sealed class Hand
        {
            public Transform blade, hand, forearm;
            public AnimationState sweep;
        }

        readonly List<Hand> hands = new List<Hand>();
        Animation anim;

        // Gives every blade of `arches` to the officer whose fist is nearest it (the fists at rest stand 0.25 m to either
        // side, the blades' pivots 0.5 m: the nearest fist is the holding one).
        public static void Hold(SabreArches arches, List<GameObject> officers)
        {
            if (arches == null || officers.Count == 0) return;
            var made = new Dictionary<GameObject, SabreHands>();
            var blades = arches.Blades;
            for (int i = 0; i < blades.Count; i++)
            {
                var blade = blades[i];
                if (blade == null) continue;
                GameObject best = null;
                float bestD = float.MaxValue;
                foreach (var o in officers)
                {
                    var dv = o.transform.position - blade.position;
                    dv.y = 0f;
                    if (dv.sqrMagnitude < bestD) { bestD = dv.sqrMagnitude; best = o; }
                }
                if (best == null || bestD > 1.5f * 1.5f) continue;
                if (!made.TryGetValue(best, out var hands)) made[best] = hands = best.AddComponent<SabreHands>();
                hands.Take(blade);
            }
            foreach (var h in made.Values) h.Follow();
        }

        void Take(Transform blade)
        {
            if (anim == null) anim = GetComponentInChildren<Animation>(true);
            var handR = Bone("hand.R");
            var handL = Bone("hand.L");
            if (anim == null || handR == null || handL == null) return;
            bool right = (handR.position - blade.position).sqrMagnitude <= (handL.position - blade.position).sqrMagnitude;
            string side = right ? "R" : "L";
            var h = new Hand { blade = blade, hand = right ? handR : handL, forearm = Bone("forearm." + side) };
            h.sweep = State("arm_" + side);
            var shoulder = Bone("shoulder." + side);
            if (h.sweep != null && shoulder != null)
            {
                h.sweep.layer = 1;
                h.sweep.AddMixingTransform(shoulder, true);
                h.sweep.wrapMode = WrapMode.ClampForever;
                h.sweep.speed = 0f;
                h.sweep.weight = 1f;
                h.sweep.enabled = true;
            }
            hands.Add(h);
        }

        Transform Bone(string name)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == name || t.name.EndsWith(":" + name, System.StringComparison.Ordinal)) return t;
            return null;
        }

        AnimationState State(string clip)
        {
            foreach (AnimationState st in anim)
            {
                string n = st.name;
                int bar = n.LastIndexOf('|');
                if (n == clip || (bar >= 0 && n.Substring(bar + 1) == clip)) return st;
            }
            return null;
        }

        void LateUpdate() => Follow();

        // The arms to the blades' angles, then the blades to the fists. In Edit mode (the dressed pictures) the clip is
        // sampled at once so the fist is where the arm puts it now.
        public void Follow()
        {
            if (anim == null) return;
            foreach (var h in hands)
            {
                if (h.sweep == null) continue;
                var dir = h.blade.localRotation * Vector3.right;           // the blade's own line (it lies along its x)
                float a = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;   // its rise: 0 level, 80 raised
                h.sweep.normalizedTime = Mathf.Clamp01(a / RaisedAngle);
            }
            if (!Application.isPlaying) anim.Sample();
            foreach (var h in hands)
            {
                if (h.hand == null) continue;
                var along = h.forearm != null ? (h.hand.position - h.forearm.position).normalized : Vector3.zero;
                h.blade.position = h.hand.position + along * Grip;
            }
        }
    }
}
