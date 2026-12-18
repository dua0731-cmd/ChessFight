using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.FlagDrillYardBuilder;
using T = ChessFight.PawnRush.FlagDrillYardTimes;
using Random = UnityEngine.Random;

namespace ChessFight.PawnRush
{
    public sealed partial class FlagDrillYardDressing
    {
        static readonly Action<FlagDrillYardDressing> RealCues = d => FlagDrillYardFx.Make(d);
    }

    // The flag drill yard's cues and effects close to life (R1080 12-18; the user: "깃발 연무뜰 연출 효과를 한다 바닥안내는
    // 대연회장 같이 5m 데칼로 나머지 연출은 실사에 가깝게 진행해"; the floor's way is FlagDrillYardWayDecals). As in the knight
    // stables, where the user had the red warnings turned into real ones ("예고를 다른 실사로 바꿀 것"), the grey box's colour
    // cues give way to what one would see on a real drill ground - the timing, the judgement and the packets stay the
    // clock's (FlagDrillYardTimes, the devices); everything here only reads the clock and draws.
    //  - ColourCues: the grey box's red heave rope and red flags (② Halyards, HalyardCrew), the crossbars' red edges and red
    //    lines (⑤ CantingBar), the honour arch's gold blades (⑥ SabreArches) and the inspection's red box cord. On while no
    //    dressed yard is up (the grey box alone keeps them) or when Real is off.
    //  - ② The halyard's heave: the crew's heave and the rope coming up off the stones were already there (FlagDrillYardHoist);
    //    now the rope snatched off the ground raises a line of dust and grit along it, running from the hands to the block,
    //    and when the crew lets go it slaps down with a lighter one.
    //  - ⑤ The crossbar's call: each bar has a real hemp line from under its deck's edge down to its hoister's fists (the
    //    tail to a coil at his feet), hanging slack until the call, hauled taut in the call (a twang as it takes the
    //    strain) and through the cant, let run as it comes back. The hoister heaves, leans back on it, lets go (zone 1's
    //    hoister clips). The low edge sheds a sifting of grit through the call, a burst of dust as it drops, a puff at the
    //    mast's collar as it settles.
    //  - ⑥ The honour arch: steel, not gold - a raised blade catches the sun at its point (a glint); the inspection's cord is
    //    a crimson cord hung between the arch's sides, sagging.
    //  - ① The instructor's red flag: crimson cloth, without the warning colour's glow (the flag going up is the signal).
    //  - The air: fine dust motes drifting with the wind round the camera, and now and then a breath of wind lifting a thin
    //    drift of sand along the parade ground (from the clock, the same everywhere).
    // Particles in Play only, near the camera, a few hundred at most; the lines and the crews also in the validation's
    // dressed pictures (IDrillYardPicture).
    public sealed class FlagDrillYardFx : MonoBehaviour, IDrillYardPicture
    {
        public static bool Real = true;   // off: the grey box's colour cues as before (a switch for before / after pictures)
        static FlagDrillYardFx live;
        public static bool ColourCues => !Real || live == null;

        const float Near = 50f;                       // m: no particles past this from the camera
        const float LineR = .02f, SlackSag = .85f;    // the crossbar lines: radius, the hanging belly at rest (m)
        const float CordR = .014f, CordSag = .13f;    // the inspection cord
        const float DriftEvery = 8.5f;                // s between the parade's sand drifts
        const string LitDust = "KnightStables/Materials/KS_HoofDust", PlainDust = "PortraitGallery/Fx/PG Dust";

        // the stones' and the parade sand's dust (lit: pale in the sun, grey in the shade), the grit, a raised blade's glint
        static readonly Color StoneDust = new Color(.82f, .76f, .66f, .55f), SandDust = new Color(.86f, .76f, .58f, .5f);
        static readonly Color GritTone = new Color(.34f, .3f, .25f, .9f), Glint = new Color(1f, .97f, .9f, 1f);
        static readonly Color Crimson = new Color(.56f, .05f, .07f);

        sealed class Line
        {
            public CantingBar bar;
            public int side;                       // +1 the north line, -1 the south
            public Transform man, handR, handL;
            public RopeTube rope;
            public CrossbarCrew crew;
        }

        sealed class Cord { public GameObject box; public RopeTube rope; }

        readonly List<Line> lines = new List<Line>();
        readonly List<Cord> cords = new List<Cord>();
        readonly List<Transform> blades = new List<Transform>();
        CantingBar[] bars = new CantingBar[0];
        float[] bladeWas = new float[0];
        int[] ropeWas = new int[0], barWas = new int[0];
        float[] barU = new float[0];
        Material lineMaterial, cordMaterial;
        bool wired;

        ParticleSystem billows, grit, glints, motes;
        readonly List<Material> made = new List<Material>();
        readonly List<(double at, Vector3 where, float strength, Color colour)> pending = new List<(double, Vector3, float, Color)>();
        long drift = long.MinValue;
        double lastNow = double.NaN;

        public int Lines => lines.Count;
        public int Cords => cords.Count;

        // Called by the dressing (Edit mode too), once.
        public static void Make(FlagDrillYardDressing d)
        {
            if (d == null || !Real) return;
            // TryGetComponent, not ?? : the Editor hands back a "fake null" for a missing component, which ?? keeps
            if (!d.TryGetComponent<FlagDrillYardFx>(out var fx)) fx = d.gameObject.AddComponent<FlagDrillYardFx>();
            live = fx;
            fx.Dress();
        }

        // What the builder made can be changed now (the models come in other dressing steps: Wire waits for the first pose).
        void Dress()
        {
            Renderer white = null;
            var red = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "FDY white flag" && white == null) white = r;
                else if (r.name == "FDY red flag") red.Add(r);
                else if (r.name == "FDY inspection cord") r.forceRenderingOff = true;
            }
            // ① the red flag: crimson cloth from the white flag's (its weave and light), no glow
            if (white != null && white.sharedMaterial != null && red.Count > 0)
            {
                var m = Keep(new Material(white.sharedMaterial) { name = "FDY red flag cloth" });
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Crimson);
                m.DisableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                foreach (var r in red) r.sharedMaterial = m;
            }
        }

        Material Keep(Material m)
        {
            if (m != null) made.Add(m);
            return m;
        }

        // ------------------------------------------------------------------ the lines, the crews, the cords

        void Wire()
        {
            if (wired) return;
            wired = true;
            lineMaterial = Keep(FlagDrillYardRope.Make(false));
            if (lineMaterial != null) lineMaterial.name = "FDY crossbar line";
            cordMaterial = Keep(FlagDrillYardRope.Plain("FDY inspection cord (crimson)", new Color(1f, .26f, .24f), 0f, .32f));
            if (cordMaterial != null) cordMaterial.SetTexture("_BaseMap", FlagDrillYardRope.Picture());

            // ⑤ every bar's two hoisters: at the mast's foot either side, the zone 1 hoister model on the builder's pivot
            bars = GetComponentsInChildren<CantingBar>(true);
            var hosts = new List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "FDY crossbar hoister") hosts.Add(t);
            foreach (var bar in bars)
                foreach (int side in new[] { 1, -1 })
                {
                    Transform host = null;
                    float best = 2f;
                    Vector3 barAt = transform.InverseTransformPoint(bar.transform.position);
                    foreach (var h in hosts)
                    {
                        Vector3 p = transform.InverseTransformPoint(h.position);
                        if (Mathf.Sign(p.z - B.BridgeMastZ) != side) continue;
                        float dx = Mathf.Abs(p.x - barAt.x);
                        if (dx < best) { best = dx; host = h; }
                    }
                    if (host == null) continue;
                    Transform model = null;
                    for (int i = 0; i < host.childCount; i++)
                        if (host.GetChild(i).name.EndsWith(" (model)", StringComparison.Ordinal)) { model = host.GetChild(i); break; }
                    var line = new Line { bar = bar, side = side, man = model != null ? model : host };
                    line.handR = Bone(line.man, "hand.R");
                    line.handL = Bone(line.man, "hand.L");
                    line.rope = new RopeTube(transform, "FDY crossbar line (model)", LineR, lineMaterial);
                    if (model != null && model.GetComponentInChildren<Animation>(true) != null)
                    {
                        if (!model.gameObject.TryGetComponent(out line.crew)) line.crew = model.gameObject.AddComponent<CrossbarCrew>();
                        line.crew.Configure(bar, side, lines.Count);
                    }
                    lines.Add(line);
                }

            // ⑥ the inspection cords (their boxes still come and go with the arch's state: the cord follows them)
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "FDY inspection cord")
                    cords.Add(new Cord { box = t.gameObject, rope = new RopeTube(transform, "FDY inspection cord (model)", CordR, cordMaterial) });

            var arches = GetComponentInChildren<SabreArches>(true);
            if (arches != null)
                foreach (var b in arches.Blades)
                    if (b != null) blades.Add(b);
            bladeWas = new float[blades.Count];
            for (int i = 0; i < bladeWas.Length; i++) bladeWas[i] = float.NaN;
            ropeWas = new int[B.MastZ.Length * 3];
            for (int i = 0; i < ropeWas.Length; i++) ropeWas[i] = -1;
            barWas = new int[bars.Length];
            barU = new float[bars.Length];
            for (int i = 0; i < barWas.Length; i++) barWas[i] = -1;
            Debug.Log("[깃발 연무뜰 연출] 가로대 줄 " + lines.Count + "개(게양병 " + CountCrews() + "명) · 검문 끈 " + cords.Count + "개 · 칼날 " + blades.Count
                      + "개 — 붉은 · 금빛 회색 상자 예고 끔");
        }

        int CountCrews()
        {
            int n = 0;
            foreach (var l in lines) if (l.crew != null) n++;
            return n;
        }

        static Transform Bone(Transform man, string name)
        {
            foreach (var t in man.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        // Play: the crews take their clips in their own Update (PersonClock); the lines go to the fists after the animation.
        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            double now = ObstacleClock.Now;
            Wire();
            Ropes(now);
            Effects(now);
        }

        // The validation's dressed pictures (Edit mode): the crews at that time, then the lines to their fists.
        public void PosePicture(double time)
        {
            Wire();
            foreach (var l in lines) if (l.crew != null) l.crew.PosePicture(time);
            Ropes(time);
        }

        void Ropes(double time)
        {
            foreach (var l in lines) PoseLine(l, time);
            foreach (var c in cords) PoseCord(c);
        }

        readonly List<Vector3> pts = new List<Vector3>(40);
        readonly List<float> ms = new List<float>(40);

        // How hard the line is hauled (0 slack .. 1 taut) and its twang, for a bar's line on `side`.
        public static float Tension(int bar, int side, double t, out float twang)
        {
            twang = 0f;
            T.Bar(bar, t, out int now, out _, out _);
            float u = (float)T.Mod(t - T.BarAt[bar], T.CantCycle);
            if (now != side) return 0f;
            float back = T.Call + T.Tilt + T.HoldT;
            if (u >= back + T.BackT + .3f) return 0f;
            if (u >= back) return 1f - T.Ease((u - back) / (T.BackT + .3f));
            // the call: the slack is taken in, then it snaps taut and rings a little
            float k = T.Ease(Mathf.Clamp01((u - .1f) / .4f));
            if (u > .45f) twang = Mathf.Exp(-(u - .45f) * 7f) * Mathf.Sin(2f * Mathf.PI * 11f * (u - .45f));
            return k;
        }

        void PoseLine(Line l, double time)
        {
            if (l.bar == null || l.man == null) return;
            double t = l.bar.Clock(time);
            float hw = (B.BridgeZ1 - B.BridgeZ0) * .5f;
            float k = Tension(l.bar.Index, l.side, t, out float twang);
            Vector3 top = l.bar.transform.TransformPoint(new Vector3(0f, -.42f, l.side * (hw - .06f)));
            float sc = l.man.lossyScale.y;
            Vector3 fists = l.handR != null && l.handL != null ? (l.handR.position + l.handL.position) * .5f
                          : l.handR != null ? l.handR.position : l.man.position + Vector3.up * (1.1f * sc);
            Vector3 chord = fists - top;
            float length = chord.magnitude;
            if (length < .2f) { l.rope.Renderer.enabled = false; return; }
            Vector3 dir = chord / length;
            Vector3 belly = Vector3.ProjectOnPlane(Vector3.down, dir);
            belly = belly.sqrMagnitude > 1e-4f ? belly.normalized : Vector3.Cross(dir, Vector3.right).normalized;
            Vector3 across = Vector3.Cross(dir, belly);
            float sag = SlackSag * (1f - k) * (1f - k) + .015f;
            pts.Clear();
            ms.Clear();
            const int N = 22;
            for (int i = 0; i <= N; i++)
            {
                float u = (float)i / N, hump = 4f * u * (1f - u);
                pts.Add(top + chord * u + belly * (sag * hump) + across * (.05f * twang * hump));
            }
            // past the fists the tail drops behind the man to a coil at his heels
            Vector3 back = Vector3.ProjectOnPlane(-dir, Vector3.up);
            back = back.sqrMagnitude > 1e-4f ? back.normalized : -l.man.forward;
            Vector3 side = Vector3.Cross(Vector3.up, back);
            float floor = l.man.position.y + .03f;
            pts.Add(fists + back * (.12f * sc) - Vector3.up * (.28f * sc));
            pts.Add(new Vector3(fists.x, floor + .25f, fists.z) + back * (.3f * sc));
            pts.Add(new Vector3(l.man.position.x, floor, l.man.position.z) + back * (.45f * sc) + side * .05f);
            Vector3 coil = new Vector3(l.man.position.x, floor, l.man.position.z) + back * (.8f * sc) + side * .12f;
            for (int i = 0; i <= 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f * 1.15f;
                pts.Add(coil + (back * Mathf.Cos(a) + side * Mathf.Sin(a)) * .17f + Vector3.up * (.02f + .012f * i / 10f));
            }
            float m = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0) m += (pts[i] - pts[i - 1]).magnitude;
                ms.Add(m - k * 1.2f);   // the hauled rope's twist moves toward the fists as the slack comes in
            }
            l.rope.Set(pts, ms, lineMaterial);
        }

        void PoseCord(Cord c)
        {
            bool up = c.box != null && c.box.activeInHierarchy;
            c.rope.Renderer.enabled = up;
            if (!up) return;
            var tr = c.box.transform;
            float half = tr.lossyScale.x * .5f;
            Vector3 a = tr.position - tr.right * half, b = tr.position + tr.right * half;
            pts.Clear();
            ms.Clear();
            const int N = 14;
            for (int i = 0; i <= N; i++)
            {
                float u = (float)i / N;
                pts.Add(Vector3.Lerp(a, b, u) + Vector3.down * (CordSag * 4f * u * (1f - u)));
                ms.Add(u * (b - a).magnitude);
            }
            c.rope.Set(pts, ms, cordMaterial);
        }

        // ------------------------------------------------------------------ the particles (Play only)

        void Effects(double now)
        {
            if (billows == null) Systems();
            var cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : transform.position;
            bool jumped = double.IsNaN(lastNow) || now < lastNow || now - lastNow > .5;
            lastNow = now;

            // ② the halyards: snatched up off the stones, slapped down
            for (int r = 0; r < B.MastZ.Length; r++)
                for (int a = 0; a < 3; a++)
                {
                    int k = r * 3 + a, s = T.Rope(r, a, now, out _), was = ropeWas[k];
                    ropeWas[k] = s;
                    if (jumped || was < 0 || was == s) continue;
                    float x0 = T.RopeLowX(r, a), x1 = T.RopeHighX(r, a), dir = Mathf.Sign(x1 - x0);
                    Vector3 mid = P((x0 + x1) * .5f, 0f, B.MastZ[r]);
                    if ((mid - eye).sqrMagnitude > Near * Near) continue;
                    if (was == 0 && s == 1) RopeDust(x0 + dir * (B.MastR + .3f), x1 - dir * 1.7f, B.MastZ[r], now, 1f, 14f);
                    else if (was == 2 && s == 0) RopeDust(x0 + dir * (B.MastR + .3f), x1 - dir * 1.7f, B.MastZ[r], now + FlagDrillYardHoist.LetGo + .3, .45f, 30f);
                }

            // ⑤ the crossbars: grit through the call, the low edge's dust as it drops, a puff at the collar as it settles
            for (int i = 0; i < bars.Length && i < barWas.Length; i++)
            {
                var bar = bars[i];
                double t = bar.Clock(now);
                int s = T.Bar(bar.Index, t, out int side, out _, out _);
                float u = (float)T.Mod(t - T.BarAt[bar.Index], T.CantCycle);
                int was = barWas[i];
                barWas[i] = s;
                float uWas = barU[i];
                barU[i] = u;
                if (jumped || was < 0) continue;
                if ((bar.transform.position - eye).sqrMagnitude > Near * Near) continue;
                float hl = (T.BarX1[bar.Index] - T.BarX0[bar.Index]) * .5f, hw = (B.BridgeZ1 - B.BridgeZ0) * .5f;
                if (s == 1 && u > .25f)
                {
                    // the strained deck sheds its grit along the low edge
                    int n = Mathf.RoundToInt(Mathf.Clamp(u - uWas, 0f, .1f) * 55f + Random.value);
                    for (int j = 0; j < n; j++)
                        Grit(bar.transform.TransformPoint(new Vector3(Random.Range(-hl, hl), -.45f, side * (hw - .05f))),
                             new Vector3(0f, -.2f, 0f) + bar.transform.forward * (side * Random.Range(.05f, .25f)), 1.6f);
                    if (Random.value < (u - uWas) * 6f)
                        Billow(bar.transform.TransformPoint(new Vector3(Random.Range(-hl, hl), -.5f, side * hw)), Vector3.down * .15f, .25f, .3f, StoneDust, 1.2f);
                }
                if (was == 1 && s == 2)
                {
                    for (int j = 0; j < 9; j++)
                        Billow(bar.transform.TransformPoint(new Vector3(Random.Range(-hl, hl), -.3f, side * hw)),
                               bar.transform.forward * (side * Random.Range(.2f, .6f)) + Vector3.down * Random.Range(.1f, .5f), .35f, .35f, StoneDust, 1f);
                    for (int j = 0; j < 22; j++)
                        Grit(bar.transform.TransformPoint(new Vector3(Random.Range(-hl, hl), -.4f, side * hw)),
                             bar.transform.forward * (side * Random.Range(.2f, 1f)) + Vector3.up * Random.Range(-.2f, .8f), 1f);
                }
                if (was == 4 && s == 0)
                    for (int j = 0; j < 5; j++)
                        Billow(bar.transform.position + Vector3.down * Random.Range(.3f, .6f) + Random.insideUnitSphere * .3f,
                               Random.insideUnitSphere * .3f, .25f, .3f, StoneDust, .8f);
            }

            // ⑥ a blade raised to the sun catches it at its point
            for (int i = 0; i < blades.Count; i++)
            {
                var b = blades[i];
                if (b == null) continue;
                float ang = Mathf.DeltaAngle(0f, b.localEulerAngles.z), was = bladeWas[i];
                bladeWas[i] = ang;
                if (jumped || float.IsNaN(was) || !(was < 55f && ang >= 55f)) continue;
                Vector3 tip = b.TransformPoint(new Vector3(.93f, 0f, 0f));
                if ((tip - eye).sqrMagnitude > Near * Near) continue;
                Flash(tip);
            }

            // the bursts that come a little later (the rope's dust running along it, its slap)
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var p = pending[i];
                if (p.at > now) continue;
                pending.RemoveAt(i);
                Billow(p.where, new Vector3(Random.Range(-.25f, .25f), Random.Range(.1f, .35f), Random.Range(-.3f, .3f)) * p.strength,
                       .3f * p.strength + .1f, .32f, p.colour, 1f);
                int g = Mathf.RoundToInt(3f * p.strength + Random.value);
                for (int j = 0; j < g; j++)
                    Grit(p.where + Vector3.up * .03f, new Vector3(Random.Range(-.4f, .4f), Random.Range(.8f, 2f) * p.strength, Random.Range(-.4f, .4f)), 1f);
            }

            Air(now, eye);
        }

        Vector3 P(float x, float y, float z) => transform.TransformPoint(new Vector3(x, y, z));

        // A line of dust along a halyard's run on the stones (from the block to the hands), starting from the hands' end at
        // `speed` m/s.
        void RopeDust(float xBlock, float xHands, float z, double at, float strength, float speed)
        {
            float length = Mathf.Abs(xHands - xBlock);
            int n = Mathf.Max(2, Mathf.RoundToInt(length / .55f));
            for (int i = 0; i <= n; i++)
            {
                float x = Mathf.Lerp(xHands, xBlock, (float)i / n);
                pending.Add((at + Mathf.Abs(x - xHands) / speed + Random.Range(0f, .05f),
                             P(x + Random.Range(-.15f, .15f), .04f, z + Random.Range(-.12f, .25f)), strength, StoneDust));
            }
        }

        // The air: motes drifting round the camera in the yard; a thin drift of sand over the parade ground now and then.
        void Air(double now, Vector3 eye)
        {
            Vector3 local = transform.InverseTransformPoint(eye);
            bool inYard = FlagDrillYardLighting.Area.Contains(local);
            var emission = motes.emission;
            emission.enabled = inYard;
            if (inYard) motes.transform.position = eye + Vector3.down * 1f;
            var wind = FlagDrillYardWind.Direction;
            wind.y = 0f;
            wind = wind.sqrMagnitude > 1e-4f ? wind.normalized : Vector3.right;
            var vel = motes.velocityOverLifetime;
            vel.x = new ParticleSystem.MinMaxCurve(wind.x * .25f);
            vel.y = new ParticleSystem.MinMaxCurve(.02f);
            vel.z = new ParticleSystem.MinMaxCurve(wind.z * .25f);

            long gust = (long)Math.Floor(now / DriftEvery);
            if (gust == drift) return;
            bool first = drift == long.MinValue;
            drift = gust;
            if (first) return;
            // where on the parade: from the gust's number, so every PC draws it in the same place.
            // R1080 (12-18 Steam test): its low 16 bits (the same number for the first 6 days of a clock; online the gust
            // count is ~2e8, whose float stays put for 16 gusts, so the drift came back to one spot for over two minutes)
            long cell = gust & 0xFFFF;
            float hx = Frac(Mathf.Sin(cell * 12.9898f) * 43758.55f), hz = Frac(Mathf.Sin(cell * 78.233f) * 12345.68f);
            Vector3 at = P(Mathf.Lerp(-30f, 30f, hx), .05f, Mathf.Lerp(B.ParadeZ0 + 2f, B.ParadeZ1 - 2f, hz));
            if ((at - eye).sqrMagnitude > Near * Near) return;
            Vector3 cross = Vector3.Cross(Vector3.up, wind);
            for (int i = 0; i < 12; i++)
                Billow(at + cross * Random.Range(-3f, 3f) + wind * Random.Range(-1f, 1f), wind * Random.Range(1.2f, 2.2f) + Vector3.up * Random.Range(0f, .12f),
                       Random.Range(.45f, .8f), .22f, new Color(SandDust.r, SandDust.g, SandDust.b, .32f), Random.Range(1.4f, 1.9f));
            for (int i = 0; i < 18; i++)
                Grit(at + cross * Random.Range(-3f, 3f), wind * Random.Range(1.5f, 2.6f) + Vector3.up * Random.Range(.3f, .9f), .7f);
        }

        static float Frac(float v) => v - Mathf.Floor(v);

        void Billow(Vector3 at, Vector3 velocity, float size, float alpha, Color colour, float life)
        {
            if (billows == null) return;
            float shade = Random.Range(.88f, 1.05f);
            billows.Emit(new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = size * Random.Range(.8f, 1.2f),
                startLifetime = Random.Range(1.8f, 3f) * life,
                rotation = Random.Range(0f, 360f),
                startColor = new Color(colour.r * shade, colour.g * shade, colour.b * shade, colour.a * alpha / .32f * Random.Range(.7f, 1.1f)),
            }, 1);
        }

        void Grit(Vector3 at, Vector3 velocity, float life)
        {
            if (grit == null) return;
            float tone = Random.Range(.8f, 1.2f);
            grit.Emit(new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = Random.Range(.012f, .026f),
                startLifetime = Random.Range(.5f, .9f) * life,
                startColor = new Color(GritTone.r * tone, GritTone.g * tone, GritTone.b * tone, GritTone.a),
            }, 1);
        }

        void Flash(Vector3 at)
        {
            if (glints == null) return;
            glints.Emit(new ParticleSystem.EmitParams { position = at, startSize = .55f, startLifetime = .32f, rotation = Random.Range(-8f, 8f), startColor = Glint }, 1);
            glints.Emit(new ParticleSystem.EmitParams { position = at, startSize = .9f, startLifetime = .22f, rotation = 45f, startColor = new Color(1f, .95f, .85f, .45f) }, 1);
        }

        // ------------------------------------------------------------------ the systems

        void Systems()
        {
            // the dust: billows over a ragged noise atlas, lit (the knight stables' lit dust material), swelling and thinning
            billows = System("FDY dust (fx)", 700, out var br);
            var main = billows.main;
            main.gravityModifier = -.004f;
            var sheet = billows.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 4;
            sheet.numTilesY = 2;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, .999f);   // a picture each, kept
            sheet.cycleCount = 1;
            var grow = billows.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .7f, 3f, 3f), new Keyframe(.2f, 1.25f, 1.4f, 1.4f),
                                                                                  new Keyframe(1f, 2.4f, 1f, 1f)));
            var col = billows.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(.94f, .94f, .94f), 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .08f), new GradientAlphaKey(.6f, .4f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            var turn = billows.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-.35f, .35f);
            var slow = billows.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 6f;
            slow.drag = 2.6f;
            slow.multiplyDragByParticleSize = false;
            slow.multiplyDragByParticleVelocity = false;
            var noise = billows.noise;
            noise.enabled = true;
            noise.strength = .2f;
            noise.frequency = .7f;
            noise.scrollSpeed = .2f;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            var source = Resources.Load<Material>(LitDust);
            if (source == null) source = Resources.Load<Material>(PlainDust);
            if (source != null)
            {
                var m = Keep(new Material(source) { name = "FDY dust material" });
                m.mainTexture = DustAtlas();
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", m.mainTexture);
                br.sharedMaterial = m;
            }
            else Debug.LogWarning("[깃발 연무뜰 연출] 먼지 재질이 없습니다: Resources/" + LitDust);
            br.renderMode = ParticleSystemRenderMode.Billboard;
            br.sortMode = ParticleSystemSortMode.Distance;
            br.maxParticleSize = 2f;
            br.normalDirection = .25f;

            // the grit: dark specks flung up and falling back
            grit = System("FDY grit (fx)", 700, out var gr);
            var gm = grit.main;
            gm.gravityModifier = 1f;
            var gslow = grit.limitVelocityOverLifetime;
            gslow.enabled = true;
            gslow.drag = .8f;
            gslow.multiplyDragByParticleSize = false;
            gslow.multiplyDragByParticleVelocity = false;
            var gcol = grit.colorOverLifetime;
            gcol.enabled = true;
            var gfade = new Gradient();
            gfade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .75f), new GradientAlphaKey(0f, 1f) });
            gcol.color = gfade;
            gr.sharedMaterial = Sprite("FDY grit material", Dot());
            gr.renderMode = ParticleSystemRenderMode.Billboard;

            // the glint: a soft four-pointed star, swelling and gone in a third of a second
            glints = System("FDY sabre glint (fx)", 40, out var lr);
            var lsize = glints.sizeOverLifetime;
            lsize.enabled = true;
            lsize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .3f), new Keyframe(.25f, 1f), new Keyframe(1f, .1f)));
            var lcol = glints.colorOverLifetime;
            lcol.enabled = true;
            var lfade = new Gradient();
            lfade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(0f, 1f) });
            lcol.color = lfade;
            lr.sharedMaterial = Sprite("FDY sabre glint material", Star());
            lr.renderMode = ParticleSystemRenderMode.Billboard;
            lr.sortingFudge = -20f;

            // the motes: fine dust hanging in the air round the camera, drifting with the wind
            motes = System("FDY motes (fx)", 220, out var mr);
            var mm = motes.main;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
            mm.startSize = new ParticleSystem.MinMaxCurve(.012f, .03f);
            mm.startSpeed = 0f;
            mm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .95f, .82f, .35f), new Color(.95f, .9f, .78f, .6f));
            var me = motes.emission;
            me.enabled = true;
            me.rateOverTime = 20f;
            var shape = motes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 7f, 22f);
            shape.position = new Vector3(0f, 3f, 0f);
            var mv = motes.velocityOverLifetime;
            mv.enabled = true;
            mv.space = ParticleSystemSimulationSpace.World;
            var mnoise = motes.noise;
            mnoise.enabled = true;
            mnoise.strength = .12f;
            mnoise.frequency = .35f;
            mnoise.scrollSpeed = .1f;
            mnoise.quality = ParticleSystemNoiseQuality.Low;
            var mcol = motes.colorOverLifetime;
            mcol.enabled = true;
            var mfade = new Gradient();
            mfade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(1f, .8f), new GradientAlphaKey(0f, 1f) });
            mcol.color = mfade;
            mr.sharedMaterial = Sprite("FDY motes material", Dot());
            mr.renderMode = ParticleSystemRenderMode.Billboard;
        }

        ParticleSystem System(string name, int max, out ParticleSystemRenderer r)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        Material Sprite(string name, Texture2D texture)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            return Keep(new Material(shader) { name = name, mainTexture = texture });
        }

        void OnDestroy()
        {
            foreach (var m in made)
                if (m != null)
                {
                    if (Application.isPlaying) Destroy(m);
                    else DestroyImmediate(m);
                }
            if (live == this) live = null;
        }

        // ------------------------------------------------------------------ pictures made here

        static Texture2D dot, star, dustAtlas;

        static Texture2D Dot()
        {
            if (dot != null) return dot;
            const int N = 32;
            dot = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "FDY dot", wrapMode = TextureWrapMode.Clamp };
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

        // A glint: a bright core, four thin rays and a faint halo.
        static Texture2D Star()
        {
            if (star != null) return star;
            const int N = 64;
            star = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "FDY glint", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + .5f) / N * 2f - 1f, dy = (y + .5f) / N * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Exp(-r * r * 60f);
                    float rays = Mathf.Exp(-Mathf.Abs(dx) * 40f) * Mathf.Clamp01(1f - Mathf.Abs(dy)) + Mathf.Exp(-Mathf.Abs(dy) * 40f) * Mathf.Clamp01(1f - Mathf.Abs(dx));
                    float halo = .25f * Mathf.Exp(-r * r * 8f);
                    float a = Mathf.Clamp01(core + .8f * rays * rays + halo);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            star.SetPixels32(px);
            star.Apply(true, true);
            return star;
        }

        // Eight billows of dust (4 x 2, 128 px): a warped fractal noise under a soft gaussian fall-off, no solid middle, no
        // round rim (the knight stables' DustAtlas, made the same way here).
        static Texture2D DustAtlas()
        {
            if (dustAtlas != null) return dustAtlas;
            const int Tile = 128, W = 4 * Tile, H = 2 * Tile;
            dustAtlas = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "FDY dust atlas", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            for (int f = 0; f < 8; f++)
            {
                int ox = (f % 4) * Tile, oy = (f / 4) * Tile;
                float sx = 4.3f + f * 11.9f, sy = 2.7f + f * 6.1f;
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

        static float Fbm(float x, float y, int octaves)
        {
            float s = 0f, amp = .5f, sum = 0f, fr = 1f;
            for (int o = 0; o < octaves; o++) { s += amp * Mathf.PerlinNoise(x * fr, y * fr); sum += amp; amp *= .5f; fr *= 2.03f; }
            return s / sum;
        }
    }

    // ⑤ A crossbar's hoister (zone 1's hoister model, on its "(model)" pivot): stands easy, heaves on the call, leans back
    //    on the line while the bar is canted, lets it run as it comes back (R1080 12-18). Pictures only.
    public sealed class CrossbarCrew : PersonClock
    {
        CantingBar bar;
        int side, seat;

        public void Configure(CantingBar canting, int lineSide, int index)
        {
            bar = canting;
            side = lineSide;
            seat = index;
        }

        public override void PosePicture(double time)
        {
            if (bar == null) return;
            double t = bar.Clock(time);
            T.Bar(bar.Index, t, out int now, out _, out _);
            float u = (float)T.Mod(t - T.BarAt[bar.Index], T.CantCycle), back = T.Call + T.Tilt + T.HoldT;
            if (now == side && u < back + T.BackT + .6f)
            {
                if (u < T.Call) { Show(transform, "heave_R", u * .75f); return; }
                if (u < back) { Show(transform, "haul_R", .31f + .015f * Mathf.Sin((u - T.Call) * 2.1f)); return; }
                if (Show(transform, "release_R", u - back)) return;
            }
            Show(transform, "slack_idle", (float)T.Mod(time + 1.3 * seat, 4.0));
        }
    }
}
