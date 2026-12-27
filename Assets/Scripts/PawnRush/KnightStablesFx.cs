using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using T = ChessFight.PawnRush.KnightStablesTimes;
using Random = UnityEngine.Random;

namespace ChessFight.PawnRush
{
    // The knight stables' effects (R1072, 2026-12-17; the user: "이제 나머지 vfx 효과 해" - the rest of
    // Docs/PawnRush/ConceptArt/KnightStablesAssets/FxPlan/README.md, its recommended choices: the training knights' violet
    // as a ring on the floor (7.1 B), no camera shake (7.2), no exit show of the stables' own (7.3); the groom's pole moving
    // early (7.4, it changes the difficulty) and the saddle cloth's colour (7.5, the model's picture) left for the user).
    // Pictures only, read off the devices' clocks (ObstacleClock; the training knights' and the bucking knights' own
    // times, as their pictures read them) - no collider, no judging, no online byte; the particles are each PC's own.
    //   warnings (with KnightStablesDressing.Warn.cs: the warning red on the models themselves - the flags' cloths, the
    //   harness straps):
    //     ① a soft red band on the aisle floor where a stall horse will come out, from its snort through its lunge (off
    //        since 12-18, LungeBands: the user "예고 지워주고" - the snort warns);
    //     ② (12-18, the user: "예고를 다른 실사로 바꿀 것") no red: the lid knocks on its latch with chaff puffing out of
    //        its seams, and the hand draws the broom back before each stroke (RedHatchWarnings on: the lid's planks warm
    //        red while it creaks and a red patch lies on the 1.5 m the broom sweeps, as before);
    //     ③ a red disc under the landing shadow (where it will come down), quickening; a violet glow round a training
    //        knight's plinth while it can be ridden, pulsing with its flag before it leaves;
    //     ④ the catwalk before a chimney red while its vent glows (a real orange light in the vent now), then the sparks.
    //   what happens (bursts, from the same clocks): breath blown from a stall horse's nostrils as it snorts and lunges;
    //   chaff and straw shaken down through a hatch as it drops open; straw and chaff thrown ahead of the broom; sand
    //   dust off a training knight's pad as it leaps and where it lands; real sparks blown from the vent over the catwalk
    //   (the 14 red boxes no longer drawn) and embers while it glows; smoke from every chimney top, puffing with the
    //   bellows; dust off a harness as it is lifted away; straw kicked up by a bucking horse's hinds; straw and dust where
    //   any horse's hoof comes down (its bones, not a clock: in Play only). The horses' dust (12-18, RealHorseDust: the
    //   user "말 먼지가 뭉쳐 보여 ... 먼지처럼 보이게"): thin lit billows that swell, curl and thin out, and grit (Kicked).
    //   the air: a flame and a flickering light in each gate lantern (in code: FxPlan 1, no flame in the models); dust
    //   motes drifting in the aisle and the loft (in Play).
    // In Edit mode (the validation's pictures) PosePicture sets the warnings for the picture's time and replays the
    // bursts of the 2.6 s before it into the particle systems, so a picture shows what a player would see then;
    // PlayPicture (12-18) steps those 2.6 s as Play would, the hooves' strikes too (KnightStablesHorseMotion's dust pictures).
    [DefaultExecutionOrder(1100)]
    public sealed partial class KnightStablesFx : MonoBehaviour, IStablesPicture
    {
        // Off: the stables as before (a switch for before / after pictures).
        public static bool Enabled = true;
        // R1072 12-18: the hatches' red warnings (the lid warmed red, the red patch the broom sweeps). Off: the lid's knock,
        // its chaff and the broom's wind-up warn instead. On: as before (a switch for before / after pictures).
        public static bool RedHatchWarnings = false;
        // R1072 12-18 (the user, a photo of the glowing patch on the aisle before a stall: "예고 지워주고"): the stall horses'
        // aisle bands off - the snort warns (its breath blown out twice, its head thrown, KnightStablesTimes.Snort before
        // the lunge). On: the band from the snort through the lunge, as before.
        public static bool LungeBands = false;
        // R1072 12-18 (the user: "말 먼지가 뭉쳐 보여 먼지 그래픽을 실사로 해서 올려봐 먼지처럼 보이게"): the horses' dust as
        // thin billows that swell and thin out, with grit (Kicked). Off: the two or three flat chaff puffs as before (a switch
        // for before / after pictures).
        public static bool RealHorseDust = true;

        // Counted for the Play check: bursts fired, hoof strikes seen.
        public int Bursts { get; private set; }
        public int Strikes { get; private set; }
        // What was made (the validation's FX1).
        public int Bands => bands.Length;
        public int Sweeps => sweeps.Length;
        public int Rings => rings.Length;
        public int Lanes => lanes.Length;
        public int Lamps => lamps.Count;
        public int Systems => (dust != null ? 1 : 0) + (smoke != null ? 1 : 0) + (sparks != null ? 1 : 0) + (straw != null ? 1 : 0) + (motes != null ? 1 : 0)
                              + (hoofDust != null ? 1 : 0) + (grit != null ? 1 : 0);
        public int LidsOnModels { get { int n = 0; foreach (var l in lidViews) if (l != null && l.Count > 0) n++; return n; } }

        const float Window = 2.6f;      // s: an Edit-mode picture replays the bursts of this long before it
        const float Tick = 1f / 40f;    // s: a steady emitter's step (the sparks, the broom)
        const string DustMaterial = "PortraitGallery/Fx/PG Dust";   // the gallery's soft-particle puff material (Resources)
        // 12-18: the horses' dust lit by the sun and dim in the shade, as dust in the air is (URP Particles/Simple Lit, soft,
        // no shine, a faint glow of its own for the light it scatters; a material in Resources so the shader ships)
        const string LitDustMaterial = "KnightStables/Materials/KS_HoofDust";

        // 12-17 (the user, on the ring round a plinth: "약간의 파란 빛이 돌게 해주고"): violet leaning blue, and a low blue light
        static readonly Color Violet = new Color(.46f, .38f, 1f), RideLight = new Color(.42f, .55f, 1f);
        static readonly Color Breath = new Color(.9f, .9f, .88f, .26f), Chaff = new Color(.86f, .76f, .55f, .3f);
        static readonly Color Sand = new Color(.80f, .70f, .52f, .34f), Grime = new Color(.55f, .5f, .44f, .28f);
        static readonly Color SmokeGrey = new Color(.34f, .32f, .31f, .42f), SmokeDark = new Color(.24f, .23f, .22f, .5f);
        static readonly Color VentLight = new Color(1f, .45f, .16f), LampLight = new Color(1f, .63f, .32f);
        // 12-18: the horses' dust - the stable floor's earth and straw dust (lit: in the sun it shows pale, in the shade grey); its grit
        static readonly Color HoofDust = new Color(.84f, .75f, .6f, .7f), GritTone = new Color(.27f, .23f, .18f, .9f);

        enum Kind { Snort, Lunge, HatchCreak, HatchOpen, Broom, KnightOff, KnightLand, Spark, Ember, Smoke, SmokeGust, TackLift, Kick, Blast }

        // The time the bursts being fired belong to (the frame's clock in Play): a spark fired late (a long frame) starts
        // where it would be by now, not bunched at the vent.
        double firingAt = double.NaN, burstAt;

        struct Burst
        {
            public double at;
            public Kind kind;
            public int index;
            public Vector3 where;   // for the knights: the pad (section frame)
        }

        KnightStablesDressing dressing;
        Transform frame;

        // ①
        StallNeck[] necks = new StallNeck[0];
        PortraitGalleryWarnLook.WarnFloor[] bands = new PortraitGalleryWarnLook.WarnFloor[0];
        Transform[] heads = new Transform[0];
        Vector3[] noses = new Vector3[0];
        // ②
        HayHatches hatches;
        List<Renderer>[] lidViews = new List<Renderer>[0];
        bool[] lidWarm = new bool[0];
        PortraitGalleryWarnLook.WarnFloor[] sweeps = new PortraitGalleryWarnLook.WarnFloor[0];
        // ③
        TrainingKnight[] knights = new TrainingKnight[0];
        List<GameObject>[] shadows = new List<GameObject>[0];
        PortraitGalleryWarnLook.WarnFloor[] lands = new PortraitGalleryWarnLook.WarnFloor[0];
        PortraitGalleryWarnLook.FloorPool[] rings = new PortraitGalleryWarnLook.FloorPool[0];
        // ④
        ForgeChimneys chimneys;
        PortraitGalleryWarnLook.WarnFloor[] lanes = new PortraitGalleryWarnLook.WarnFloor[0];
        Light[] vents = new Light[0];
        Light[] padLights = new Light[0];
        float[] ventLevel = new float[0];
        // ⑤ ⑥
        TackWall tack;
        Vector3[] straps = new Vector3[0];
        BuckingKnights bucking;

        // the horses' hooves (strikes) and the lanterns
        sealed class Hoof { public Transform bone; public float ground, lastY = float.NaN, quiet; }
        readonly List<Hoof> hooves = new List<Hoof>();
        sealed class Lamp { public Light light; public Transform flame; public float seed, intensity; public Vector3 scale; }
        readonly List<Lamp> lamps = new List<Lamp>();

        ParticleSystem dust, smoke, sparks, straw, motes, hoofDust, grit;
        double lastC = double.NaN, lastK, lastB;
        float moteDebt;
        readonly List<Burst> list = new List<Burst>();

        public static void Make(KnightStablesDressing d)
        {
            if (!Enabled || d == null) return;
            d.gameObject.AddComponent<KnightStablesFx>().Set(d);
        }

        // ------------------------------------------------------------------ setting up (just after the dressing)

        void Set(KnightStablesDressing d)
        {
            dressing = d;
            frame = d.transform;
            dust = Puffs("KS dust (fx)", 380, -.01f, 1.4f);
            smoke = Puffs("KS smoke (fx)", 240, -.03f, .35f);
            sparks = Sparks();
            Collide(sparks);                        // they bounce off and touch bodies (KnightStablesFx.Hit.cs)
            straw = Straws();
            motes = Motes();
            hoofDust = Billows("KS hoof dust (fx)", 900);
            grit = Grit();
            SetHits();

            // ① the stall horses: the band on the aisle where each comes out, its nostrils
            necks = GetComponentsInChildren<StallNeck>(true);
            Array.Sort(necks, (a, b) => a.Index.CompareTo(b.Index));
            bands = new PortraitGalleryWarnLook.WarnFloor[necks.Length];
            heads = new Transform[necks.Length];
            noses = new Vector3[necks.Length];
            for (int n = 0; n < necks.Length; n++)
            {
                int i = necks[n].Index, side = T.NeckSide[i];
                float door = side > 0 ? B.AisleZ1 : B.AisleZ0;
                if (LungeBands)   // off since 12-18: `bands` stays empty (PortraitGalleryWarnLook.Set skips a missing one)
                    bands[n] = PortraitGalleryWarnLook.Floor(frame, P(T.NeckX[i], 0f, door - side * 1.35f), new Vector2(1.7f, 2.7f), frame.forward, false, "KS lunge warning " + (i + 1));
                var rig = necks[n].Rig;
                var head = rig != null ? Find(rig.transform, "Head") : null;
                heads[n] = head;
                if (head != null)
                {
                    // the nostrils at rest: in front of the poll, along the aisle, a little down (the head capsule's end)
                    Vector3 out_ = frame.TransformDirection(new Vector3(0f, 0f, -side));
                    noses[n] = head.InverseTransformPoint(head.position + out_ * .5f + Vector3.down * .28f);
                }
            }

            // ② the hatches: the lids' models (warmed while they creak), the broom's patch
            hatches = GetComponentInChildren<HayHatches>(true);
            int nh = hatches != null ? hatches.Count : 0;
            lidViews = new List<Renderer>[nh];
            lidWarm = new bool[nh];
            sweeps = new PortraitGalleryWarnLook.WarnFloor[nh];
            for (int i = 0; i < nh; i++)
            {
                var lid = hatches.Lid(i);
                var plank = lid != null ? lid.Find("KS hatch lid plank") : null;
                lidViews[i] = dressing.ModelsOn(plank != null ? plank.GetComponent<Renderer>() : null);
                if (lidViews[i].Count > 0 && hatches.Rim(i) != null)
                    foreach (var r in hatches.Rim(i).GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
                // R1072 12-18 (the user: "예고를 다른 실사로 바꿀 것"): no red on the lid, no red patch on the boards - the lid
                // knocks on its latch with chaff puffing up out of its seams (HayHatches, Kind.HatchCreak), and the hand
                // draws his broom back before each stroke (KnightStablesTimes.Broom). `sweeps` stays empty.
                if (!RedHatchWarnings) continue;
                float h0 = T.HatchZ[i] - T.HatchL * .5f;
                sweeps[i] = PortraitGalleryWarnLook.Floor(frame, P((B.WalkX0 + B.WalkX1) * .5f, B.LoftY, h0 - T.SweepL * .5f),
                                                         new Vector2(B.WalkX1 - B.WalkX0 - .2f, T.SweepL), frame.forward, false, "KS broom warning " + (i + 1));
            }

            // ③ the training knights: their landing shadows, a red disc under the one showing; the violet ring
            knights = GetComponentsInChildren<TrainingKnight>(true);
            shadows = new List<GameObject>[knights.Length];
            lands = new PortraitGalleryWarnLook.WarnFloor[knights.Length];
            rings = new PortraitGalleryWarnLook.FloorPool[knights.Length];
            padLights = new Light[knights.Length];
            for (int k = 0; k < knights.Length; k++)
            {
                shadows[k] = new List<GameObject>();
                string n = " " + (k + 1), tail = " knight " + (k + 1);
                foreach (Transform t in frame.GetComponentsInChildren<Transform>(true))
                {
                    string s = t.name;
                    if (!s.StartsWith("KS knight shadow ", StringComparison.Ordinal)) continue;
                    if (s == "KS knight shadow N" + n || s == "KS knight shadow S" + n || s.EndsWith(tail, StringComparison.Ordinal)) shadows[k].Add(t.gameObject);
                }
                var pad = T.PadNorth[k];
                lands[k] = PortraitGalleryWarnLook.Floor(frame, P(pad.x, 0f, pad.y), new Vector2(4.4f, 4.4f), frame.forward, true, "KS landing warning" + n);
                rings[k] = PortraitGalleryWarnLook.Pool(frame, P(pad.x, 0f, pad.y), new Vector2(5.2f, 5.2f), frame.forward, Violet, true, "KS ride ring" + n);
                // thin: the floor only, not the plinth's sides (the plan's C, "돌이 덜 돌 같아짐", is what it should not be)
                Thin(lands[k]?.projector);
                Thin(rings[k]?.projector);
                // the blue light over the ring: just above the plinth's step, so the step, the floor ring and the knight's
                // legs take a little of it (no shadows)
                var pl = new GameObject("KS ride light" + n).AddComponent<Light>();
                pl.transform.SetParent(frame, false);
                pl.transform.localPosition = new Vector3(pad.x, B.KnStep + 1.1f, pad.y);
                pl.type = LightType.Point;
                pl.color = RideLight;
                pl.range = 4.6f;
                pl.intensity = 0f;
                pl.shadows = LightShadows.None;
                pl.enabled = false;
                padLights[k] = pl;
            }

            // ④ the chimneys: the red patch on the catwalk, a light in each vent; the red spark boxes not drawn
            chimneys = GetComponentInChildren<ForgeChimneys>(true);
            int nc = chimneys != null ? T.ChimneyZ.Length : 0;
            lanes = new PortraitGalleryWarnLook.WarnFloor[nc];
            vents = new Light[nc];
            ventLevel = new float[nc];
            for (int i = 0; i < nc; i++)
            {
                float z = T.ChimneyZ[i];
                lanes[i] = PortraitGalleryWarnLook.Floor(frame, P((B.CatX0 + B.CatX1) * .5f, B.RoofY, z), new Vector2(T.GustL, B.CatX1 - B.CatX0 + .3f),
                                                         frame.right, false, "KS spark warning " + (i + 1));
                var l = new GameObject("KS vent light " + (i + 1)).AddComponent<Light>();
                l.transform.SetParent(frame, false);
                l.transform.localPosition = new Vector3(B.ChimX - B.ChimW * .5f - .35f, B.RoofY + 1.7f, z);
                l.type = LightType.Point;
                l.color = VentLight;
                l.range = 4.5f;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                l.enabled = false;
                vents[i] = l;
                var sheet = chimneys.transform.Find("KS forge sparks " + (i + 1));
                if (sheet != null) foreach (var r in sheet.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            }

            // ⑤ the straps' middles (dust as one is lifted away)
            tack = GetComponentInChildren<TackWall>(true);
            straps = new Vector3[T.TackCols * T.TackRows];
            if (tack != null)
                foreach (var r in tack.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.name.StartsWith("KS harness strap ", StringComparison.Ordinal)) continue;
                    var cr = r.name.Substring("KS harness strap ".Length).Split('-');
                    if (cr.Length == 2 && int.TryParse(cr[0], out int c) && int.TryParse(cr[1], out int row) && c >= 1 && row >= 1
                        && (c - 1) * T.TackRows + row - 1 < straps.Length)
                        straps[(c - 1) * T.TackRows + row - 1] = frame.InverseTransformPoint(r.bounds.center);
                }
            bucking = GetComponentInChildren<BuckingKnights>(true);

            // every horse's hooves (the pastern bones: the hoof under each), where they stand now
            foreach (var h in GetComponentsInChildren<KnightStablesHorse>(true))
                foreach (var name in new[] { "Pastern.L", "Pastern.R", "HindPastern.L", "HindPastern.R" })
                {
                    var bone = Find(h.transform, name);
                    if (bone != null) hooves.Add(new Hoof { bone = bone, ground = bone.position.y });
                }

            // the gate lanterns: a flame in each, a light
            foreach (Transform t in frame.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Z3_A10_wall_lantern", StringComparison.Ordinal) || !t.name.EndsWith("(model)", StringComparison.Ordinal)) continue;
                var rs = t.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                var box = rs[0].bounds;
                foreach (var r in rs) box.Encapsulate(r.bounds);
                Lantern(t, box);
            }
        }

        void Lantern(Transform model, Bounds box)
        {
            var at = box.center + Vector3.down * box.size.y * .12f;
            var flame = BanquetShowKit.NewFlame("KS lantern flame", model);
            flame.position = at;
            float s = Mathf.Clamp(box.size.y * .55f, .35f, 1f);
            flame.localScale = Vector3.one * s / Mathf.Max(.001f, model.lossyScale.y);
            var l = new GameObject("KS lantern light").AddComponent<Light>();
            l.transform.SetParent(model, false);
            l.transform.position = at;
            l.type = LightType.Point;
            l.color = LampLight;
            l.range = 6f;
            l.intensity = 1.8f;
            l.shadows = LightShadows.None;
            lamps.Add(new Lamp { light = l, flame = flame, seed = Random.value * 50f, intensity = l.intensity, scale = flame.localScale });
        }

        Vector3 P(float x, float y, float z) => frame.TransformPoint(new Vector3(x, y, z));

#if CF_URP
        static void Thin(Component c) { if (c is UnityEngine.Rendering.Universal.DecalProjector d && d != null) d.size = new Vector3(d.size.x, d.size.y, .4f); }
#else
        static void Thin(Component d) { }
#endif

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = Find(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        // ------------------------------------------------------------------ each frame (Play) and each picture (Edit)

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            double c = ObstacleClock.Now, k = Time.timeAsDouble, b = Time.time;
            Warnings(c, k, b);
            if (!double.IsNaN(lastC) && c - lastC < 1.0 && c >= lastC)
            {
                list.Clear();
                Collect(lastC, c, lastK, k, lastB, b, list);
                firingAt = c;
                foreach (var burst in list) { burstAt = burst.at; Fire(burst); }
                firingAt = double.NaN;
            }
            lastC = c; lastK = k; lastB = b;
            Strike(Time.deltaTime);
            StrikeChimneys(c);
            HitLights();
            FlickerLamps();
            Air();
        }

        public void PosePicture(double time)
        {
            if (Application.isPlaying || frame == null) return;
            Warnings(time, time, time);
            // the bursts of the last Window seconds, oldest first, the particles moved on between them
            var all = AllSystems();
            foreach (var ps in all) if (ps != null) ps.Clear(true);
            list.Clear();
            Collect(time - Window, time, time - Window, time, time - Window, time, list);
            list.Sort((a, b) => a.at.CompareTo(b.at));
            double cursor = time - Window;
            var state = Random.state;
            foreach (var burst in list)
            {
                Advance(all, burst.at - cursor);
                cursor = burst.at;
                Random.InitState(unchecked((int)(burst.at * 1000.0) * 31 + (int)burst.kind * 7919 + burst.index * 104729));
                Fire(burst);
            }
            Advance(all, time - cursor);
            Random.state = state;
        }

        ParticleSystem[] AllSystems() => new[] { dust, smoke, sparks, straw, flashes, hoofDust, grit };

        // Edit mode only (KnightStablesHorseMotion's dust pictures): the effects as Play would have them at `time`, the hooves'
        // strikes too - over the Window before it, every 1/60 s, `pose` puts the devices where they were then, that step's
        // bursts fire, the hooves coming down are seen as in Play (Strike), and the particles move on.
        public void PlayPicture(double time, Action<double> pose)
        {
            if (Application.isPlaying || frame == null || pose == null) return;
            var all = AllSystems();
            foreach (var ps in all) if (ps != null) ps.Clear(true);
            foreach (var h in hooves) { h.lastY = float.NaN; h.quiet = 0f; }
            var state = Random.state;
            Random.InitState(1072);
            const double Step = 1.0 / 60.0;
            double t = time - Window;
            pose(t);
            Strike((float)Step);   // where each hoof starts
            while (t < time - 1e-6)
            {
                double t1 = Math.Min(time, t + Step);
                list.Clear();
                Collect(t, t1, t, t1, t, t1, list);
                list.Sort((a, b) => a.at.CompareTo(b.at));
                pose(t1);
                foreach (var burst in list) { burstAt = burst.at; Fire(burst); }
                Strike((float)(t1 - t));
                Advance(all, t1 - t);
                t = t1;
            }
            Warnings(time, time, time);
            Random.state = state;
        }

        static void Advance(ParticleSystem[] all, double dt)
        {
            if (dt <= 1e-5) return;
            foreach (var ps in all) if (ps != null) ps.Simulate((float)dt, true, false, false);
        }

        // ------------------------------------------------------------------ the warnings (decals, the lids, the lights)

        void Warnings(double c, double kc, double bc)
        {
            // ① from the snort (the warning) through the lunge, fading as it stands out in the aisle
            for (int n = 0; n < necks.Length; n++)
            {
                int i = necks[n].Index;
                float u = (float)T.Mod(necks[n].Clock(c) - T.NeckAt[i], T.NeckCycle), strike = T.Snort + T.NeckOut;
                float k = 0f, urgency = 0f;
                if (u < T.Snort) { k = 1f; urgency = u / T.Snort; }
                else if (u < strike) { k = 1f; urgency = 1f; }
                else if (u < strike + .35f) { k = 1f - (u - strike) / .35f; urgency = 1f; }
                PortraitGalleryWarnLook.Set(bands[n], k, urgency);
            }

            // ② the lids while they creak; the broom's patch from 0.6 s before each stroke to its end (off since 12-18:
            // RedHatchWarnings)
            for (int i = 0; i < sweeps.Length; i++)
            {
                float u = (float)T.Mod(c - T.HatchAt[i], T.HatchCycle);
                bool creak = u < T.Creak && RedHatchWarnings;
                if (lidViews[i].Count > 0 && (creak || lidWarm[i]))
                {
                    PortraitGalleryWarnLook.Set(lidViews[i], creak ? 1f : 0f, creak ? u / T.Creak : 0f);
                    lidWarm[i] = creak;
                }
                float o = u - T.Creak, k = 0f, urgency = 0f;
                if (o >= 0f && o < T.LidOpen)
                    foreach (float s in T.Sweeps)
                        if (o >= s - .6f && o < s + T.Stroke) { k = 1f; urgency = Mathf.Clamp01((o - (s - .6f)) / .6f); }
                PortraitGalleryWarnLook.Set(sweeps[i], k, urgency);
            }

            // ③ the landing shadow showing: a red disc under it; the violet ring while it can be ridden
            for (int k = 0; k < knights.Length; k++)
            {
                var kn = knights[k];
                double u = kc - kn.RideAt;
                int p = T.Ride(k, u, kn.Spot, out _, out float left);
                GameObject shown = null;
                foreach (var s in shadows[k]) if (s != null && s.activeInHierarchy) { shown = s; break; }
                if (shown != null && lands[k]?.projector != null)
                {
                    var pr = lands[k].projector.transform;
                    pr.position = new Vector3(shown.transform.position.x, pr.position.y, shown.transform.position.z);
                    PortraitGalleryWarnLook.Set(lands[k], 1f, Mathf.Clamp01(1f - left / T.StompShadow));
                }
                else PortraitGalleryWarnLook.Set(lands[k], 0f, 0f);

                float level = 0f;
                Vector2 pad = T.PadNorth[k];
                if (p == 0) level = .62f;
                else if (p == 1) level = .35f + .65f * PortraitGalleryWarnLook.Pulse(rings[k], 1f - left / T.KnFlag);
                else if ((p == 3 || p == 4) && kn.Spot < 0)
                {
                    pad = T.PadSouth[k];
                    level = p == 3 ? .62f : .35f + .65f * PortraitGalleryWarnLook.Pulse(rings[k], 1f - left / T.KnFlag);
                }
                if (rings[k]?.projector != null)
                {
                    var pr = rings[k].projector.transform;
                    var at = P(pad.x, 0f, pad.y);
                    pr.position = new Vector3(at.x, pr.position.y, at.z);
                }
                PortraitGalleryWarnLook.Set(rings[k], level);
                if (k < padLights.Length && padLights[k] != null)
                {
                    var pl = padLights[k];
                    pl.transform.localPosition = new Vector3(pad.x, B.KnStep + 1.1f, pad.y);
                    pl.intensity = 2.4f * level;
                    pl.enabled = level > .01f;
                }
            }

            // ④ the catwalk red while the vent glows and the sparks blow; the vent's own light
            for (int i = 0; i < lanes.Length; i++)
            {
                float u = (float)T.Mod(c - T.ChimAt[i], T.ChimCycle[i]), end = T.Glow + T.Gust;
                float k = 0f, urgency = 0f, light = 0f;
                if (u < T.Glow) { k = 1f; urgency = u / T.Glow; light = 2.6f * urgency * urgency; }
                // R1072 (12-18 Steam test): the clock reduced in double before the flicker's float (online it is the Steam
                // clock, ~1.8e9 s: as a float it moved in 128 s steps and the vent's light stood at one level through the gust)
                else if (u < end) { k = 1f; urgency = 1f; light = 3.4f * (.82f + .18f * Mathf.PerlinNoise((float)T.Mod(c, 3600.0) * 9f, i * 3.1f)); }
                else if (u < end + .3f) { k = 1f - (u - end) / .3f; urgency = 1f; }
                if (u >= end) light = 3.4f * Mathf.Exp(-(u - end) * 5f);
                PortraitGalleryWarnLook.Set(lanes[i], k, urgency);
                ventLevel[i] = light;
                if (vents[i] != null)
                {
                    vents[i].enabled = light > .02f;
                    vents[i].intensity = light;
                }
            }
        }

        // ------------------------------------------------------------------ the bursts from the clocks

        double[] rode;   // [knight]: how far into its ride it was drawn last frame (a client's)

        // Every burst in (c0, c1] (the obstacle clock), (k0, k1] (the training knights'), (b0, b1] (the bucking knights').
        void Collect(double c0, double c1, double k0, double k1, double b0, double b1, List<Burst> into)
        {
            // ① a breath blown out as it snorts (twice) and as it lunges (each neck on its own clock: its phase)
            for (int n = 0; n < necks.Length; n++)
            {
                double at = T.NeckAt[necks[n].Index] - necks[n].Clock(0.0);
                Span(c0, c1, at + .18, 0f, 1f, T.NeckCycle, Kind.Snort, n, into);
                Span(c0, c1, at + .55, 0f, 1f, T.NeckCycle, Kind.Snort, n, into);
                Span(c0, c1, at + T.Snort + .05, 0f, 1f, T.NeckCycle, Kind.Lunge, n, into);
            }
            // ② the lid drops open; the broom's strokes
            for (int i = 0; i < sweeps.Length; i++)
            {
                // 12-18: chaff knocked up out of the seams each time the lid knocks on its latch (the warning)
                if (!RedHatchWarnings) Span(c0, c1, T.HatchAt[i] + .05, T.Creak - .1f, .09f, T.HatchCycle, Kind.HatchCreak, i, into);
                Span(c0, c1, T.HatchAt[i] + T.Creak, 0f, 1f, T.HatchCycle, Kind.HatchOpen, i, into);
                foreach (float s in T.Sweeps) Span(c0, c1, T.HatchAt[i] + T.Creak + s, T.Stroke, Tick, T.HatchCycle, Kind.Broom, i, into);
            }
            // ③ off a pad and onto one, on each knight's own ride
            for (int k = 0; k < knights.Length; k++)
            {
                var kn = knights[k];
                if (double.IsInfinity(kn.RideAt) || double.IsNaN(kn.RideAt)) continue;
                Vector2 n = T.PadNorth[k], s = kn.Spot >= 0 ? T.Stray[kn.Spot] : T.PadSouth[k];
                double left = kn.RideAt, since = k0;
                // R1194: a PC that only hears of the ride draws it by the course's clock, a little slower or faster than its own
                // now and then: from where the ride was last frame, so that no puff comes twice or is left out.
                if (Application.isPlaying && !ObstacleClock.Authority)
                {
                    if (rode == null || rode.Length != knights.Length) rode = new double[knights.Length];
                    double u = k1 - left;
                    if (u >= rode[k] && u - rode[k] < .5) since = left + rode[k];
                    rode[k] = u;
                }
                At(since, k1, left + T.KnFlag, Kind.KnightOff, k, new Vector3(n.x, 0f, n.y), into);
                At(since, k1, left + T.KnFlag + T.KnLeap, Kind.KnightLand, k, new Vector3(s.x, 0f, s.y), into);
                At(since, k1, left + T.KnFlag + T.KnLeap + T.KnStandS + T.KnFlag, Kind.KnightOff, k, new Vector3(s.x, 0f, s.y), into);
                At(since, k1, left + T.KnRide, Kind.KnightLand, k, new Vector3(n.x, 0f, n.y), into);
            }
            // ④ embers while the vent glows, sparks through the gust; the chimney tops' smoke, puffing with the bellows
            for (int i = 0; i < lanes.Length; i++)
            {
                Span(c0, c1, T.ChimAt[i], T.Glow, .1f, T.ChimCycle[i], Kind.Ember, i, into);
                Span(c0, c1, T.ChimAt[i] + T.Glow, T.Gust, Tick, T.ChimCycle[i], Kind.Spark, i, into);
                Span(c0, c1, T.ChimAt[i] + T.Glow, 0f, 1f, T.ChimCycle[i], Kind.SmokeGust, i, into);
                // the blast's front leaves 0.1 s before the gust: it is across the catwalk as the gust hits (Fx.Hit.cs)
                Span(c0, c1, T.ChimAt[i] + T.Glow - BlastLead, 0f, 1f, T.ChimCycle[i], Kind.Blast, i, into);
                Span(c0, c1, i * .11, 0f, 1f, .32, Kind.Smoke, i, into);
            }
            // ⑤ a harness lifted away
            for (int c = 0; c < T.TackCols; c++)
                for (int r = 0; r < T.TackRows; r++)
                    Span(c0, c1, T.TackTurn(c, r) * T.TackStep + T.TackHook, 0f, 1f, T.TackCycle, Kind.TackLift, c * T.TackRows + r, into);
            // ⑥ an upset knight's hinds kick out as it throws (once a throw: 12-19, the user "말은 플레이어가 올라가면 1번만 차면 돼 그 뒤로 플레이어가 올라가면 다시 차고 그런식으로 해")
            if (bucking != null)
                for (int row = 0; row < bucking.Rows; row++)
                {
                    if (!bucking.Upset(row)) continue;
                    double threw = bucking.ThrewAt(row);
                    if (double.IsInfinity(threw) || double.IsNaN(threw) || b1 < threw) continue;
                    At(b0, b1, threw + .1, Kind.Kick, row, default, into);
                }
        }

        static void At(double t0, double t1, double t, Kind kind, int index, Vector3 where, List<Burst> into)
        {
            if (t > t0 && t <= t1) into.Add(new Burst { at = t, kind = kind, index = index, where = where });
        }

        // The bursts of a repeating stretch in (t0, t1]: from offset + n * period, for `length` seconds every `step` (a
        // length of 0: one burst at its start).
        static void Span(double t0, double t1, double offset, float length, float step, double period, Kind kind, int index, List<Burst> into)
        {
            if (t1 <= t0) return;
            double n0 = Math.Floor((t0 - offset - length) / period), n1 = Math.Floor((t1 - offset) / period);
            for (double n = n0; n <= n1; n++)
            {
                double start = offset + n * period;
                for (float d = 0f; d <= length; d += step)
                {
                    double t = start + d;
                    if (t > t0 && t <= t1) into.Add(new Burst { at = t, kind = kind, index = index });
                    if (length <= 0f) break;
                }
            }
        }

        static float R(float a, float b) => Random.Range(a, b);

        void Fire(Burst b)
        {
            Bursts++;
            switch (b.kind)
            {
                case Kind.Snort:
                case Kind.Lunge:
                {
                    var head = heads[b.index];
                    if (head == null) return;
                    int side = T.NeckSide[necks[b.index].Index];
                    var nose = head.TransformPoint(noses[b.index]);
                    var out_ = frame.TransformDirection(new Vector3(0f, 0f, -side));
                    bool lunge = b.kind == Kind.Lunge;
                    // two jets from the nostrils, forward and down
                    foreach (float s in new[] { -.07f, .07f })
                        Puff(dust, nose + frame.right * s, (out_ * (lunge ? 2.2f : 1.6f) + Vector3.down * .9f), lunge ? 3 : 2, .18f, Breath, .7f, 1.1f);
                    // the floor's dust stirred where they reach it (12-18: thin billows, no flat blobs)
                    var floor = new Vector3(nose.x, frame.position.y + .02f, nose.z) + out_ * .5f;
                    if (RealHorseDust) Kicked(floor, .3f, out_ * (lunge ? .9f : .6f), .25f, lunge ? 9 : 6, .3f, 0);
                    else Ring(floor + Vector3.up * .03f, lunge ? .9f : .6f, lunge ? 5 : 3, .35f, Chaff);
                    return;
                }
                case Kind.HatchCreak:
                {
                    // round the lid's four edges (its seams in the boards), up into the air, more as it nears opening
                    float w = B.WalkX1 - B.WalkX0 - .1f, l = T.HatchL, near = (float)T.Mod(b.at - T.HatchAt[b.index], T.HatchCycle) / T.Creak;
                    int n = 2 + Mathf.RoundToInt(4f * near);
                    for (int i = 0; i < n; i++)
                    {
                        bool side = Random.value < .45f;
                        var on = side ? new Vector3((Random.value < .5f ? -.5f : .5f) * w, 0f, R(-.5f, .5f) * l)
                                      : new Vector3(R(-.5f, .5f) * w, 0f, (Random.value < .5f ? -.5f : .5f) * l);
                        var at = P((B.WalkX0 + B.WalkX1) * .5f, B.LoftY + .03f, T.HatchZ[b.index]) + frame.rotation * on;
                        Wisp(at, Vector3.up * R(.5f, 1.3f) + frame.rotation * new Vector3(R(-.25f, .25f), 0f, R(-.25f, .25f)), R(.35f, .6f));
                        if (Random.value < .5f) Puff(dust, at, Vector3.up * R(.25f, .6f), 1, .35f, Chaff, .7f, 1.1f);
                    }
                    return;
                }
                case Kind.HatchOpen:
                {
                    var hole = P((B.WalkX0 + B.WalkX1) * .5f, B.LoftY - .15f, T.HatchZ[b.index]);
                    for (int i = 0; i < 8; i++)
                        Puff(dust, hole + new Vector3(R(-1.4f, 1.4f), 0f, R(-.5f, .5f)), new Vector3(R(-.2f, .2f), R(-1.6f, -.8f), R(-.2f, .2f)), 1, .5f, Chaff, 1.2f, 1.8f);
                    for (int i = 0; i < 40; i++)
                        Wisp(hole + frame.rotation * new Vector3(R(-1.5f, 1.5f), R(-.1f, .15f), R(-.55f, .55f)), new Vector3(R(-.4f, .4f), R(-2.2f, -.3f), R(-.4f, .4f)), R(.7f, 1.2f));
                    return;
                }
                case Kind.Broom:
                {
                    var broom = hatches != null ? hatches.Broom(b.index) : null;
                    if (broom == null) return;
                    var ahead = frame.forward;
                    var head = broom.position + ahead * .2f + Vector3.down * .08f;
                    float across = B.WalkX1 - B.WalkX0 - .6f;
                    for (int i = 0; i < 2; i++)
                        Wisp(head + frame.right * R(-across * .5f, across * .5f), ahead * R(1.6f, 3.2f) + Vector3.up * R(.3f, 1.3f) + frame.right * R(-.4f, .4f), R(.6f, 1.05f));
                    if (Random.value < .35f) Puff(dust, head + frame.right * R(-across * .5f, across * .5f), ahead * R(1f, 1.8f) + Vector3.up * .15f, 1, .4f, Chaff, .8f, 1.2f);
                    return;
                }
                case Kind.KnightOff:
                case Kind.KnightLand:
                {
                    bool land = b.kind == Kind.KnightLand;
                    var at = P(b.where.x, .05f, b.where.z);
                    // 12-17 (the user: "뛸 때 원형으로 먼지가 파악 나게 해줘"): a round dust wave bursting from the plinth's
                    // foot - fast and flat, stopped within a second about 3 - 4 m out - and a slower billow behind it
                    DustWave(at, B.KnStepD * .5f, land ? 40 : 34, land ? 1.15f : 1f);
                    Ring(at, land ? 3.2f : 2.6f, land ? 16 : 12, land ? .9f : .8f, Sand);
                    for (int i = 0; i < (land ? 6 : 4); i++)
                    {
                        var dir = Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward;
                        Puff(dust, at + dir * B.KnStepD * .5f, dir * R(.8f, 1.8f) + Vector3.up * R(.6f, 1.4f), 1, .7f, Sand, 1.1f, 1.8f);
                    }
                    return;
                }
                case Kind.Blast:
                    Blast(b.index);
                    return;
                case Kind.Ember:
                {
                    var vent = Vent(b.index);
                    Spark(vent + new Vector3(0f, R(-.3f, .3f), R(-.3f, .3f)), frame.rotation * new Vector3(R(-3.2f, -1.2f), R(.3f, 1.4f), R(-.6f, .6f)), R(.05f, .08f), R(.8f, 1.4f));
                    return;
                }
                case Kind.Spark:
                {
                    var vent = Vent(b.index);
                    // 12-17 (the user: "파티클 강도를 세게 해서 더 멀리 날아가게 해"): 5 a tick, 8 - 15 m/s, up to 1.7 s -
                    // past the catwalk and out over the yard (the hit stays the 3 m the red patch shows)
                    for (int i = 0; i < 5; i++)
                        Spark(vent + frame.rotation * new Vector3(R(-.1f, .05f), R(-.35f, .35f), R(-.35f, .35f)),
                              frame.rotation * new Vector3(R(-15f, -8f), R(.3f, 3.2f), R(-2.6f, 2.6f)), R(.07f, .13f), R(.8f, 1.7f));
                    if (Random.value < .25f) Puff(smoke, vent, frame.rotation * new Vector3(R(-2.4f, -1.2f), R(.2f, .8f), R(-.5f, .5f)), 1, .5f, SmokeDark, 1.2f, 2f);
                    return;
                }
                case Kind.Smoke:
                case Kind.SmokeGust:
                {
                    var top = P(B.ChimX, B.ChimTop + .25f, T.ChimneyZ[b.index]);
                    bool gust = b.kind == Kind.SmokeGust;
                    int n = gust ? 6 : 1;
                    for (int i = 0; i < n; i++)
                        Puff(smoke, top + new Vector3(R(-.3f, .3f), 0f, R(-.3f, .3f)), frame.rotation * new Vector3(R(-.5f, -.15f), gust ? R(1.8f, 2.8f) : R(.7f, 1.1f), R(-.2f, .2f)),
                             1, gust ? 1f : .8f, gust ? SmokeDark : SmokeGrey, 3.2f, 4.8f);
                    return;
                }
                case Kind.TackLift:
                {
                    if (b.index >= straps.Length || straps[b.index] == Vector3.zero) return;
                    var at = frame.TransformPoint(straps[b.index]);
                    Puff(dust, at + frame.forward * -.2f, frame.forward * -.6f + Vector3.down * .3f, 4, .35f, Grime, .9f, 1.4f);
                    return;
                }
                case Kind.Kick:
                {
                    if (bucking == null) return;
                    int lane = 1 - bucking.CalmLane(b.index), k = b.index * 2 + lane;
                    var horse = bucking.Horse(k);
                    if (horse == null) return;
                    var fore = Find(horse.transform, "Pastern.L");
                    foreach (var name in new[] { "HindPastern.L", "HindPastern.R" })
                    {
                        var hind = Find(horse.transform, name);
                        if (hind == null) continue;
                        var back = fore != null ? Vector3.ProjectOnPlane(hind.position - fore.position, Vector3.up).normalized : -horse.transform.forward;
                        var at = new Vector3(hind.position.x, P(0f, B.TowerY + B.KnFloorH + .05f, 0f).y, hind.position.z);
                        for (int i = 0; i < 18; i++)
                            Wisp(at + Random.insideUnitSphere * .25f, back * R(1.2f, 3.4f) + Vector3.up * R(.8f, 2.6f) + Random.insideUnitSphere * .6f, R(.7f, 1.15f));
                        // 12-18: a cloud of dust thrown back with the straw, grit flung up and falling
                        if (RealHorseDust) Kicked(at, .25f, back * 1.7f, .8f, 16, .4f, 12);
                        else Puff(dust, at, back * 1.2f + Vector3.up * .4f, 3, .5f, Chaff, .9f, 1.4f);
                    }
                    return;
                }
            }
        }

        Vector3 Vent(int i) => P(B.ChimX - B.ChimW * .5f - .08f, B.RoofY + 1.7f, T.ChimneyZ[i]);

        // ------------------------------------------------------------------ the hooves (Play)

        // A hoof coming down onto the floor it stood on (its pastern within 6 cm of its standing height, falling faster than
        // 0.7 m/s): straw thrown up round it, a low cloud of dust and grit (12-18; before, two flat chaff puffs).
        void Strike(float dt)
        {
            if (dt <= 0f) return;
            var cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : frame.position;
            foreach (var h in hooves)
            {
                if (h.bone == null) continue;
                float y = h.bone.position.y;
                if (float.IsNaN(h.lastY)) { h.lastY = y; continue; }
                float v = (y - h.lastY) / dt;
                h.quiet -= dt;
                bool down = y - h.ground < .06f && h.lastY - h.ground >= .06f && v < -.7f;
                h.lastY = y;
                if (!down || h.quiet > 0f) continue;
                h.quiet = .25f;
                if ((h.bone.position - eye).sqrMagnitude > 35f * 35f) continue;
                Strikes++;
                var at = new Vector3(h.bone.position.x, h.ground - .1f, h.bone.position.z);
                int n = Mathf.Clamp((int)(-v * 3f), 3, 12);
                for (int i = 0; i < n; i++)
                {
                    var dir = Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward;
                    Wisp(at + dir * R(.05f, .2f), dir * R(.4f, 1.3f) + Vector3.up * R(.5f, 1.6f), R(.6f, 1f));
                }
                // 12-18 (the user: "말 먼지가 뭉쳐 보여 ... 먼지처럼 보이게"): not two flat blobs - a low cloud of thin billows
                // pushed out from under the hoof, harder the harder it comes down, and a little grit
                float hard = Mathf.Clamp01(-v / 3f);
                if (RealHorseDust) Kicked(at + Vector3.up * .1f, .15f, Vector3.zero, .25f + .35f * hard, 6 + (int)(6f * hard), .3f + .1f * hard, 3 + (int)(5f * hard));
                else Ring(at, .55f, 2, .3f, Chaff);
            }
        }

        // ------------------------------------------------------------------ the lanterns and the air (Play)

        void FlickerLamps()
        {
            float t = Time.time;
            foreach (var l in lamps)
            {
                if (l.light == null) continue;
                float f = .82f + .12f * Mathf.PerlinNoise(t * 7f, l.seed) + .06f * Mathf.Sin(t * 23f + l.seed);
                l.light.intensity = l.intensity * f;
                if (l.flame != null) l.flame.localScale = new Vector3(l.scale.x * (.95f + .05f * f), l.scale.y * f * 1.05f, l.scale.z);
            }
        }

        // Dust motes in the aisle and the loft, a few at a time, only near the camera.
        void Air()
        {
            var cam = Camera.main;
            if (cam == null || motes == null) return;
            var eye = frame.InverseTransformPoint(cam.transform.position);
            moteDebt += 14f * Time.deltaTime;
            while (moteDebt >= 1f)
            {
                moteDebt -= 1f;
                Vector3 local;
                if (Random.value < .5f) local = new Vector3(R(-34f, 3f), R(.3f, 3.6f), R(B.AisleZ0, B.AisleZ1));
                else local = new Vector3(R(B.WalkX0 - 2f, B.WalkX1 + 2f), R(B.LoftY + .3f, B.LoftY + 3.2f), R(B.StackZ0, B.LoftZ1));
                if ((local - eye).sqrMagnitude > 18f * 18f) continue;
                motes.Emit(new ParticleSystem.EmitParams
                {
                    position = frame.TransformPoint(local),
                    velocity = new Vector3(R(-.05f, .05f), R(-.02f, .04f), R(-.05f, .05f)),
                    startSize = R(.012f, .028f),
                    startLifetime = R(4f, 7f),
                }, 1);
            }
        }

        // ------------------------------------------------------------------ emitting

        void Puff(ParticleSystem ps, Vector3 at, Vector3 velocity, int amount, float size, Color colour, float life0, float life1)
        {
            if (ps == null) return;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < amount; i++)
            {
                float s = size * R(.75f, 1.25f);
                e.position = at + Random.insideUnitSphere * size * .2f;
                e.velocity = velocity * R(.7f, 1.15f) + Random.insideUnitSphere * velocity.magnitude * .25f;
                e.startSize3D = new Vector3(s, s, s);
                e.startLifetime = R(life0, life1);
                e.rotation = R(0f, 360f);
                e.startColor = new Color(colour.r * R(.94f, 1.04f), colour.g * R(.94f, 1.04f), colour.b * R(.94f, 1.04f), colour.a * R(.8f, 1.1f));
                ps.Emit(e, 1);
            }
        }

        // A round dust wave: from a circle of `from` m round `at`, flat and fast outward (the dust's drag stops it), a
        // thick even ring that reads as one "파악".
        void DustWave(Vector3 at, float from, int amount, float size)
        {
            if (dust == null) return;
            var e = new ParticleSystem.EmitParams();
            float turn = Random.value;
            for (int i = 0; i < amount; i++)
            {
                float a = (i + turn + R(-.25f, .25f)) / amount * Mathf.PI * 2f;
                var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float s = size * R(.85f, 1.2f);
                e.position = at + out_ * (from + R(0f, .15f)) + Vector3.up * s * .2f;
                e.velocity = out_ * R(6.2f, 7.8f) + Vector3.up * R(.15f, .5f);
                e.startSize3D = new Vector3(s * 1.9f, s * .65f, s);
                e.startLifetime = R(.85f, 1.25f);
                e.rotation = R(-10f, 10f);
                e.startColor = new Color(Sand.r * R(.96f, 1.04f), Sand.g * R(.96f, 1.04f), Sand.b * R(.96f, 1.04f), R(.5f, .62f));
                dust.Emit(e, 1);
            }
        }

        // Low dust spreading out over the floor from `at` to about `radius`.
        void Ring(Vector3 at, float radius, int amount, float size, Color colour)
        {
            if (dust == null) return;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < amount; i++)
            {
                float a = (i + Random.value * .8f) / amount * Mathf.PI * 2f;
                var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float s = size * R(.8f, 1.2f);
                e.position = at + out_ * radius * .2f + Vector3.up * s * .25f;
                e.velocity = out_ * radius * R(1f, 1.7f) + Vector3.up * R(.05f, .25f);
                e.startSize3D = new Vector3(s * 1.6f, s * .7f, s);
                e.startLifetime = R(.9f, 1.5f);
                e.rotation = R(-12f, 12f);
                e.startColor = new Color(colour.r, colour.g, colour.b, colour.a * R(.8f, 1.1f));
                dust.Emit(e, 1);
            }
        }

        // 12-18 (the user: "말 먼지가 뭉쳐 보여 먼지 그래픽을 실사로 해서 올려봐 먼지처럼 보이게"): a horse's dust - `amount`
        // thin billows from within `spread` m of `at`, small to start (`size` m), pushed out from the middle and along `push`
        // (m/s) and up by about `lift`; the drag stops them within a breath, then they swell, curl and thin out where they
        // hang (Billows). `grains` specks of grit flung up with them fall back (Grit).
        void Kicked(Vector3 at, float spread, Vector3 push, float lift, int amount, float size, int grains)
        {
            if (hoofDust != null)
            {
                var e = new ParticleSystem.EmitParams();
                for (int i = 0; i < amount; i++)
                {
                    var off = Random.insideUnitCircle * spread;
                    var out_ = off.sqrMagnitude > 1e-6f ? new Vector3(off.x, 0f, off.y).normalized : Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward;
                    float s = size * R(.7f, 1.3f), shade = R(.86f, 1.06f);
                    e.position = at + new Vector3(off.x, s * .3f + R(0f, .06f), off.y);
                    e.velocity = push * R(.45f, 1.1f) + out_ * R(.35f, 1.1f) + Vector3.up * lift * R(.35f, 1.15f);
                    e.startSize = s;
                    e.startLifetime = R(1.9f, 3.3f);
                    e.rotation = R(0f, 360f);
                    e.startColor = new Color(HoofDust.r * shade, HoofDust.g * shade, HoofDust.b * shade, HoofDust.a * R(.65f, 1.15f));
                    hoofDust.Emit(e, 1);
                }
            }
            if (grit == null) return;
            var g = new ParticleSystem.EmitParams();
            for (int i = 0; i < grains; i++)
            {
                var dir = Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward;
                g.position = at + dir * R(0f, spread) + Vector3.up * R(.02f, .1f);
                g.velocity = push * R(.3f, 1f) + dir * R(.3f, 1.2f) + Vector3.up * R(.9f, 2.4f);
                g.startSize = R(.012f, .028f);
                g.startLifetime = R(.55f, 1f);
                g.startColor = new Color(GritTone.r * R(.8f, 1.2f), GritTone.g * R(.8f, 1.2f), GritTone.b * R(.8f, 1.2f), GritTone.a);
                grit.Emit(g, 1);
            }
        }

        void Wisp(Vector3 at, Vector3 velocity, float size)
        {
            if (straw == null) return;
            straw.Emit(new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = size,
                startLifetime = R(1.2f, 2.2f),
                rotation3D = new Vector3(R(0f, 360f), R(0f, 360f), R(0f, 360f)),
            }, 1);
        }

        void Spark(Vector3 at, Vector3 velocity, float size, float life)
        {
            if (sparks == null) return;
            float late = double.IsNaN(firingAt) ? 0f : Mathf.Clamp((float)(firingAt - burstAt), 0f, .25f);
            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = at + velocity * late,
                velocity = velocity,
                startSize = size,
                startLifetime = life,
                startColor = Color.white,
            }, 1);
        }

        // ------------------------------------------------------------------ the systems

        static ParticleSystem System(string name, Transform parent, int max, out ParticleSystemRenderer r)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;                       // kept playing with no emission of its own: Emit adds to it
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startSpeed = 0f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();                              // as the hay stair's: emitted into in Edit pictures too
            return ps;
        }

        // Soft puffs (dust, breath, smoke): the gallery's soft-particle material over an atlas of eight ragged puffs.
        ParticleSystem Puffs(string name, int max, float gravity, float drag)
        {
            var ps = System(name, frame, max, out var r);
            var main = ps.main;
            main.startSize3D = true;
            main.gravityModifier = gravity;
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 4;
            sheet.numTilesY = 2;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, .999f);
            sheet.cycleCount = 1;
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .5f, 3f, 3f), new Keyframe(.35f, 1.3f, 1.2f, 1.2f), new Keyframe(1f, 2.2f, .6f, .6f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .1f), new GradientAlphaKey(.55f, .55f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            var turn = ps.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-.25f, .25f);
            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 8f;
            slow.drag = drag;
            slow.multiplyDragByParticleSize = false;
            slow.multiplyDragByParticleVelocity = false;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .15f;
            noise.frequency = .5f;
            noise.scrollSpeed = .25f;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var source = Resources.Load<Material>(DustMaterial);
            if (source != null)
            {
                var m = new Material(source) { name = name + " material" };
                m.mainTexture = PuffAtlas();
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", m.mainTexture);
                r.sharedMaterial = m;
            }
            else Debug.LogWarning("[나이트 마구간 효과] 먼지 재질이 없습니다: Resources/" + DustMaterial);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.maxParticleSize = 2f;
            return ps;
        }

        // 12-18: the horses' dust - billows over DustAtlas (a picture each, held), lit (LitDustMaterial; the gallery's unlit
        // dust if it is missing), soft where they meet the floor. Small and quick at first, the drag stops them; they swell to about twice,
        // curl in the noise, hang (no fall) and thin out over two or three seconds.
        ParticleSystem Billows(string name, int max)
        {
            var ps = System(name, frame, max, out var r);
            var main = ps.main;
            main.gravityModifier = -.004f;
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 4;
            sheet.numTilesY = 2;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, .999f);   // two constants: one picture each, kept
            sheet.cycleCount = 1;
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .7f, 3f, 3f), new Keyframe(.2f, 1.25f, 1.4f, 1.4f),
                                                                              new Keyframe(1f, 2.5f, 1f, 1f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(.93f, .93f, .93f), 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .07f), new GradientAlphaKey(.62f, .4f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            var turn = ps.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-.35f, .35f);
            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 6f;
            slow.drag = 3.2f;
            slow.multiplyDragByParticleSize = false;
            slow.multiplyDragByParticleVelocity = false;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .22f;
            noise.frequency = .7f;
            noise.scrollSpeed = .2f;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            var source = Resources.Load<Material>(LitDustMaterial);
            if (source == null) source = Resources.Load<Material>(DustMaterial);
            if (source != null)
            {
                var m = new Material(source) { name = name + " material" };
                m.mainTexture = DustAtlas();
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", m.mainTexture);
                r.sharedMaterial = m;
            }
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.maxParticleSize = 2f;
            r.normalDirection = .25f;  // rounded: its top lit by the sky, the side towards the sun by the sun (a flat card in the
                                       // shade went dark); the material's small glow keeps the shaded side dust, not soot
            return ps;
        }

        // 12-18: grit - dark specks of earth and chaff flung up with the dust, falling back (laid over, not glowing).
        ParticleSystem Grit()
        {
            var ps = System("KS grit (fx)", frame, 500, out var r);
            var main = ps.main;
            main.gravityModifier = 1f;
            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.drag = .8f;
            slow.multiplyDragByParticleSize = false;
            slow.multiplyDragByParticleVelocity = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .75f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            var source = Resources.Load<Material>(DustMaterial);
            if (source != null)
            {
                var m = new Material(source) { name = "KS grit material" };
                m.mainTexture = Dot();
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", m.mainTexture);
                r.sharedMaterial = m;
            }
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        // Sparks: small hot points stretched along their flight, white-yellow cooling to orange and red, falling a little.
        ParticleSystem Sparks()
        {
            var ps = System("KS sparks (fx)", frame, 900, out var r);
            var main = ps.main;
            main.gravityModifier = .4f;
            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 20f;
            slow.drag = .3f;
            slow.multiplyDragByParticleSize = false;
            slow.multiplyDragByParticleVelocity = false;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .6f;
            noise.frequency = 1.4f;
            noise.scrollSpeed = .8f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var heat = new Gradient();
            heat.SetKeys(new[] { new GradientColorKey(new Color(1f, .62f, .22f), 0f), new GradientColorKey(new Color(1f, .4f, .08f), .25f),
                                 new GradientColorKey(new Color(.95f, .3f, .06f), .75f), new GradientColorKey(new Color(.5f, .1f, .03f), 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .6f), new GradientAlphaKey(0f, 1f) });
            col.color = heat;
            var shrink = ps.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, .35f)));
            r.sharedMaterial = Additive("KS spark", 3.2f);
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = .045f;
            r.lengthScale = 1.4f;
            return ps;
        }

        // Dust motes: tiny warm points drifting.
        ParticleSystem Motes()
        {
            var ps = System("KS motes (fx)", frame, 220, out var r);
            var main = ps.main;
            main.gravityModifier = 0f;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .06f;
            noise.frequency = .3f;
            noise.scrollSpeed = .1f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(new Color(1f, .93f, .78f), 0f), new GradientColorKey(new Color(1f, .93f, .78f), 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.35f, .25f), new GradientAlphaKey(.35f, .7f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            r.sharedMaterial = Additive("KS mote", .8f);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        // The Blender straw wisps as mesh particles (as the hay stair's: KnightStablesDressing.Hay.cs).
        ParticleSystem Straws()
        {
            var ps = System("KS straw (fx)", frame, 900, out var r);
            var main = ps.main;
            main.gravityModifier = .34f;
            main.startRotation3D = true;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-5f, 5f);
            spin.y = new ParticleSystem.MinMaxCurve(-3f, 3f);
            spin.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.drag = 2.2f;
            var flutter = ps.noise;
            flutter.enabled = true;
            flutter.strength = .35f;
            flutter.frequency = .8f;
            flutter.scrollSpeed = .4f;
            var shrink = ps.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(.8f, 1f), new Keyframe(1f, 0f)));
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.SetMeshes(KnightStablesDressing.WispMeshes());
            r.sharedMaterial = KnightStablesDressing.WispLook();
            return ps;
        }

        static Material Additive(string name, float brightness)
        {
            var shader = Shader.Find(LitMaterials.ParticlesUnlitName);
            if (shader == null) return null;
            var m = new Material(shader) { name = name, mainTexture = Dot() };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", m.mainTexture);
            LitMaterials.MakeTransparent(m, true, (int)UnityEngine.Rendering.RenderQueue.Transparent + 6);
            var c = new Color(brightness, brightness, brightness, 1f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
        }

        static Texture2D dot, atlas, dustAtlas;

        // A soft round point.
        static Texture2D Dot()
        {
            if (dot != null) return dot;
            const int N = 32;
            dot = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "KS spark dot", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + .5f) / N * 2f - 1f, dy = (y + .5f) / N * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * a * a * 255f));
                }
            dot.SetPixels32(px);
            dot.Apply(false, true);
            return dot;
        }

        // Eight ragged puffs (4 x 2, 64 px): fractal noise under a soft round edge, a little lighter on top.
        static Texture2D PuffAtlas()
        {
            if (atlas != null) return atlas;
            const int Tile = 64, W = 4 * Tile, H = 2 * Tile;
            atlas = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "KS puff atlas", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            for (int f = 0; f < 8; f++)
            {
                int ox = (f % 4) * Tile, oy = (f / 4) * Tile;
                float sx = f * 17.3f, sy = f * 9.1f;
                for (int y = 0; y < Tile; y++)
                    for (int x = 0; x < Tile; x++)
                    {
                        float u = (x + .5f) / Tile * 2f - 1f, v = (y + .5f) / Tile * 2f - 1f;
                        float n = 0f, amp = .5f, fr = 2.2f;
                        for (int o = 0; o < 4; o++) { n += amp * Mathf.PerlinNoise(sx + u * fr, sy + v * fr); amp *= .5f; fr *= 2.1f; }
                        float warp = .28f * (n - .45f);
                        float d = Mathf.Sqrt(u * u + v * v) + warp;
                        float edge = Mathf.Clamp01((1f - d) / .55f);
                        float a = edge * edge * (3f - 2f * edge) * Mathf.Clamp01(.55f + n);
                        float light = Mathf.Clamp01(.82f + .18f * v + .2f * (n - .5f));
                        byte g = (byte)(light * 255f);
                        px[(oy + y) * W + ox + x] = new Color32(g, g, g, (byte)(Mathf.Clamp01(a) * 255f));
                    }
            }
            atlas.SetPixels32(px);
            atlas.Apply(true, true);
            return atlas;
        }

        // 12-18 (the user: "먼지 그래픽을 실사로 해서 올려봐 먼지처럼 보이게"): eight billows of dust (4 x 2, 128 px). A warped
        // fractal noise - uneven lumps with thin wisps and holes between - under a soft gaussian fall-off it breaks up,
        // so no billow has a solid middle or a round rim (PuffAtlas' puffs read as cotton balls); lit a little from above, its
        // thicker parts in their own shade.
        static Texture2D DustAtlas()
        {
            if (dustAtlas != null) return dustAtlas;
            const int Tile = 128, W = 4 * Tile, H = 2 * Tile;
            dustAtlas = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "KS dust atlas", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            for (int f = 0; f < 8; f++)
            {
                int ox = (f % 4) * Tile, oy = (f / 4) * Tile;
                float sx = 3.1f + f * 13.7f, sy = 7.9f + f * 5.3f;
                for (int y = 0; y < Tile; y++)
                    for (int x = 0; x < Tile; x++)
                    {
                        float u = (x + .5f) / Tile * 2f - 1f, v = (y + .5f) / Tile * 2f - 1f;
                        float wx = Fbm(sx + u * 1.5f, sy + v * 1.5f, 3) - .5f, wy = Fbm(sx + 5.2f + u * 1.5f, sy + 1.3f + v * 1.5f, 3) - .5f;
                        float n = Fbm(sx + 9.4f + u * 2.2f + wx, sy + 3.7f + v * 2.2f + wy, 5);
                        float r2 = u * u + v * v + .5f * (n - .5f);
                        float edge = Mathf.Clamp01((Mathf.Exp(-r2 * 3.2f) - .04f) / .96f);
                        float k = Mathf.Clamp01((n + .15f * edge - .38f) / .36f);
                        float a = edge * k * k * (3f - 2f * k);
                        float light = Mathf.Clamp01(.8f + .2f * v + .25f * (n - .5f) - .18f * a);
                        byte g = (byte)(light * 255f);
                        px[(oy + y) * W + ox + x] = new Color32(g, g, g, (byte)(Mathf.Clamp01(a) * 255f));
                    }
            }
            dustAtlas.SetPixels32(px);
            dustAtlas.Apply(true, true);
            return dustAtlas;
        }

        // Fractal noise, about 0 .. 1: `octaves` of Perlin noise, each twice as fine and half as strong.
        static float Fbm(float x, float y, int octaves)
        {
            float s = 0f, amp = .5f, sum = 0f, fr = 1f;
            for (int o = 0; o < octaves; o++) { s += amp * Mathf.PerlinNoise(x * fr, y * fr); sum += amp; amp *= .5f; fr *= 2.03f; }
            return s / sum;
        }
    }
}
