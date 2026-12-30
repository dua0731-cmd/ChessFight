using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ChessFight.Gameplay;
using B = ChessFight.PawnRush.RoyalAlchemyLabBuilder;
using T = ChessFight.PawnRush.RoyalAlchemyLabTimes;

namespace ChessFight.PawnRush
{
    // What the lab's devices do, seen (R1122, 2026-12-29, the user: "이제 다른 장애물 연출 작업 모두 시작 해"), in place of the grey box's bars, cylinders and
    // balls: the bellows' blast with its ash and the calm behind the shields (1), steam and sparks at the pipe's joints (2), the
    // circles' columns, leaks and drops, the threads and the sign of gold where a throw comes down and the drops that show its way (3 5 7),
    // the white-hot slug in the cooling worm (4), the pots' froth (5), the ring of steam to dive under (6). Only pictures: every time and
    // every size is the device's own (RoyalAlchemyLabTimes, SteamJump), so what is seen is what throws. Six meshes, a draw each; the shaders
    // place everything from the few numbers written here each frame.
    public sealed partial class RoyalAlchemyLabDressing
    {
        static readonly Action<RoyalAlchemyLabDressing> Devices = d =>
        {
            foreach (var grey in new[] { "AL wind streak", "AL steam column", "AL fork leak", "AL steam jumps (west) landing*", "AL steam jumps (east) landing*", "AL fork (lid) landing*",
                                         "AL fork (flask) landing*", "AL throw ball", "AL cooling worm slug", "AL pot foam*", "AL steam puff", "AL soot ring" }) d.Cover(d.transform, grey, false);
            d.gameObject.AddComponent<AlchemyDevices>().Set(d);
        };
    }

    public sealed class AlchemyDevices : MonoBehaviour, IAlchemyPicture
    {
        // Which of _AlchemyJets is whose.
        public const int Circles = 11, Winds = 28;
        const int Leaks = 11, Joints = 18, Lids = 24, Vents = 27, Jets = 48;
        // ... and of _AlchemyEvents.
        const int Bursts = 0, Gusts = 11, Breaths = 13, Boils = 15, Slugs = 18, Opens = 19, Rings = 25, Lid = 26, Events = 32;
        const float Linger = .55f;                                       // s a column takes to be gone after the grey one's time
        static readonly int JetsId = Shader.PropertyToID("_AlchemyJets"), EventsId = Shader.PropertyToID("_AlchemyEvents"), SlugId = Shader.PropertyToID("_AlchemySlug"),
                            PotsId = Shader.PropertyToID("_AlchemyPots"), RingId = Shader.PropertyToID("_AlchemyRing");
        static readonly Color Silver = new Color(.72f, .84f, 1f), Gold = new Color(1f, .56f, .12f), Green = new Color(.10f, .85f, .42f), Ember = new Color(1f, .36f, .06f), Ash = new Color(.30f, .28f, .27f);

        public readonly List<Renderer> Drawn = new List<Renderer>();
        readonly List<Mesh> made = new List<Mesh>();
        readonly Vector4[] jets = new Vector4[Jets], events = new Vector4[Events], pots = new Vector4[3];
        readonly SteamJump[] jumps = new SteamJump[Circles];
        ForkPipes forks;
        Transform host;
        Vector4 slug, ring;

        public Vector4 Jet(int k) => jets[k];
        public Vector4 Pot(int k) => pots[k];
        public Vector4 Slug => slug;
        public Vector4 Ring => ring;
        public SteamJump Jump(int k) => jumps[k];

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static Vector3 CircleAt(int k) => k < 2 ? B.Hop3From[k] : k < 4 ? B.Hop5From[k - 2] : B.ForkCircle(k - 4);
        static float CircleR(int k) => (k < 8 ? B.CircleD : B.Row2D) * .5f;
        static Color Tint(int k) => k < 2 ? Silver : k < 4 ? Gold : Green;

        public void Set(RoyalAlchemyLabDressing d)
        {
            host = new GameObject("AL devices").transform;
            host.SetParent(d.Frame, false);
            forks = d.GetComponentInChildren<ForkPipes>(true);
            foreach (var j in d.GetComponentsInChildren<SteamJump>(true))
                for (int k = 0; k < Circles; k++) if ((j.FloorAt - CircleAt(k)).sqrMagnitude < .01f) jumps[k] = j;
            // (the landing's grey light turns itself on again by its own distance)
            foreach (var l in d.GetComponentsInChildren<LandingLight>(true)) if (l.TryGetComponent<Renderer>(out var r)) r.forceRenderingOff = true;
            var chance = new System.Random(29);
            bool weak = QualitySettings.names[QualitySettings.GetQualityLevel()].Contains("Mobile") || ChessFight.Game.GameSettings.Preset == 0;
            Draw("AL device jets", d.Named("AL_Jet"), JetMesh(chance, weak));
            Draw("AL device specks", d.Named("AL_Speck"), SpeckMesh(chance, weak ? .5f : 1f));
            Draw("AL device metal", d.Named("AL_Molten"), MetalMesh(chance));
            Draw("AL device froth", d.Named("AL_Boil"), FrothMesh(chance));
            Draw("AL device ring", d.Named("AL_SteamRing"), RingMesh());
            Draw("AL device signs", d.Named("AL_Mark"), SignMesh());
            var gold = d.Named("AL_Molten");
            if (gold != null) foreach (var s in d.GetComponentsInChildren<FlaskSplash>(true)) s.Dress(gold);
            PosePicture(ObstacleClock.Now);
        }

        void OnDestroy() { foreach (var m in made) if (m != null) Destroy(m); }

        void Update() => PosePicture(ObstacleClock.Now);

        // ------------------------------------------------------------------ the clock

        public void PosePicture(double time)
        {
            for (int k = 0; k < Circles; k++) Column(k, time);
            for (int k = 0; k < 7; k++) jets[Leaks + k] = forks != null && forks.Burst(k) ? new Vector4(.85f + .15f * Wave(time, 1.5, k * .3f), 1f, .8f, 0f) : Vector4.zero;
            for (int k = 0; k < 6; k++)
            {
                double p = T.JointPhase(k, time);
                float tell = Mathf.Clamp01((float)((p - (T.JointCycle - T.JointTell)) / T.JointTell)), shut = (float)(p - T.JointOpen);
                float hiss = T.JointTelling(k, time) ? .35f + .55f * tell : p < T.JointOpen ? Mathf.Lerp(1f, .22f, Mathf.Clamp01((float)p / .35f)) : .6f * Mathf.Clamp01(1f - shut / .3f);
                jets[Joints + k] = new Vector4(.45f + .75f * hiss, .8f + .4f * hiss, hiss, 0f);
                events[Opens + k] = new Vector4((float)p, 1f, 0f, 0f);
            }
            for (int k = 0; k < 3; k++)
            {
                double p = T.PotPhase(k, time);
                float t = (float)p, tell = T.PotTelling(k, time) ? Mathf.Clamp01((float)((p - (T.PotCycle - T.PotTell)) / T.PotTell)) : 0f;
                float rattle = tell > 0f ? Mathf.Abs(Mathf.Sin(t * 40f)) : 0f;
                jets[Lids + k] = tell > 0f ? new Vector4(.35f + .75f * tell, 1f, (.35f + .60f * tell) * (.55f + .45f * rattle), 0f) : new Vector4(1.1f, 1.2f, Mathf.Clamp01(1f - t / .4f), Mathf.Clamp01(t / .4f));
                bool on = t < T.Foam;
                float gone = Mathf.Clamp01((t - (float)T.Foam) / .40f);
                pots[k] = on ? new Vector4(T.FoamReach * Mathf.Clamp01(t / .3f), Mathf.Clamp01(t / .12f) * (1f + .12f * Mathf.Sin(t * 9f)), 1f, t)
                    : gone < 1f ? new Vector4(T.FoamReach * (1f - .35f * gone), Mathf.Lerp(1f, .05f, Mathf.Clamp01(gone * 2.4f)), 1f - gone, t) : Vector4.zero;       // sunk to a film within .17 s, drawn back, dry
                events[Boils + k] = new Vector4(t, 1f, 0f, 0f);
            }
            for (int k = 0; k < 2; k++)
            {
                double p = T.GustPhase(k, time);
                float t = (float)p, on = Mathf.Clamp01(t / .10f) * Mathf.Clamp01(1f - (t - (float)T.Gust) / .25f);
                jets[Winds + k] = new Vector4(Mathf.Clamp01(t / .16f), 1f, .62f * on, Mathf.Clamp01((t - .8f) / .45f));
                events[Gusts + k] = new Vector4(t, 1f, 0f, 0f);
                events[Breaths + k] = new Vector4((float)(p - (T.GustCycle - T.GustTell)), 1f, 0f, 0f);
            }
            {
                double p = T.Mod(time, T.PumpCycle);
                bool on = !float.IsNaN(T.Slug(time));                    // (past the top only its heat is left in the coil)
                slug = new Vector4((float)(p * T.SlugV - T.SlugLen * .5), on ? 1f : 0f, (float)p, 0f);
                events[Slugs] = new Vector4((float)p, 1f, 0f, 0f);
            }
            {
                double p = T.Mod(time, T.LidCycle);
                float t = (float)p, r = T.Ring(time), tell = T.LidTelling(time) ? Mathf.Clamp01((float)((p - (T.LidCycle - T.LidTell)) / T.LidTell)) : 0f;
                ring = new Vector4(float.IsNaN(r) ? 0f : r, t, tell, T.RingBand);
                jets[Vents] = tell > 0f ? new Vector4(.25f + .45f * tell, .8f, .30f + .55f * tell, 0f) : new Vector4(1f + 1.1f * Mathf.Clamp01(t / .15f), 1.25f, Mathf.Clamp01(1f - (t - .15f) / .4f), Mathf.Clamp01((t - .1f) / .4f));
                events[Rings] = new Vector4(t, 1f, 0f, 0f);
            }
            Shader.SetGlobalVectorArray(JetsId, jets);
            Shader.SetGlobalVectorArray(EventsId, events);
            Shader.SetGlobalVectorArray(PotsId, pots);
            Shader.SetGlobalVector(SlugId, slug);
            Shader.SetGlobalVector(RingId, ring);
        }

        static float Wave(double time, double period, float late) => Mathf.Sin((float)(T.Mod(time, period) / period + late) * 2f * Mathf.PI);

        // SteamJump.PosePicture's heights and widths, and what is left hanging of a column after it.
        void Column(int k, double time)
        {
            var j = jumps[k];
            jets[k] = events[Bursts + k] = Vector4.zero;
            if (j == null) return;
            double s = T.SinceFire(j.Period, j.Phase, time), before = j.Period - s;
            float t = (float)s;
            bool low = j.Spent || j.WeakAt != null && j.WeakOn(j.NextFire(time) - 1);
            if (t < SteamJump.Burst + Linger)
            {
                float high = Mathf.Lerp(7f, 5.2f, t / SteamJump.Burst) * (low ? SteamJump.WeakBurst : 1f);
                jets[k] = new Vector4(high * (1f - Mathf.Exp(-t * 16f)), 1f + .25f * t, Mathf.Clamp01(1f - (t - SteamJump.Burst * .7f) / (Linger + .15f)), Mathf.Clamp01((t - .28f) / .85f));
            }
            events[Bursts + k] = new Vector4(t, low ? .55f : 1f, 0f, 0f);
            if (j.Telling(time) && !j.WeakOn(j.NextFire(time)))
            {
                float q = 1f - (float)(before / j.Tell);
                jets[k] = new Vector4(1.8f + 1.2f * q, .6f + .2f * q, .85f + .15f * q, 0f);
            }
            else if (before <= T.Smoke && t >= SteamJump.Burst + Linger)
            {
                float q = 1f - (float)(before / T.Smoke);
                jets[k] = j.Tell > 0f ? new Vector4(.55f + .15f * q, .5f, .5f, 0f) : new Vector4(.7f + 1.1f * q, .55f + .15f * q, .35f + .35f * q, 0f);
            }
        }

        // ------------------------------------------------------------------ the meshes

        void Draw(string name, Material material, Mesh mesh)
        {
            made.Add(mesh);
            if (material == null) return;
            mesh.name = name;
            var go = new GameObject(name);
            go.transform.SetParent(host, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Drawn.Add(r);
        }

        sealed class Points
        {
            public readonly List<Vector3> At = new List<Vector3>(), Normal = new List<Vector3>();
            public readonly List<Color> Colour = new List<Color>();
            public readonly List<Vector4>[] Uv = { new List<Vector4>(), new List<Vector4>(), new List<Vector4>(), new List<Vector4>() };
            public readonly List<int> F = new List<int>();

            public void Add(Vector3 at, Vector3 normal, Color colour, Vector4 a, Vector4 b = default, Vector4 c = default, Vector4 d = default)
            {
                At.Add(at); Normal.Add(normal); Colour.Add(colour); Uv[0].Add(a); Uv[1].Add(b); Uv[2].Add(c); Uv[3].Add(d);
            }

            // rows of `wide` + 1 points each, from `first` on
            public void Weave(int first, int rows, int wide)
            {
                for (int r = 0; r + 1 < rows; r++)
                    for (int i = 0; i < wide; i++)
                    {
                        int a = first + r * (wide + 1) + i, b = a + wide + 1;
                        F.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    }
            }

            public Mesh Make(Bounds bounds, int uvs)
            {
                var m = new Mesh { indexFormat = At.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(At); m.SetNormals(Normal); m.SetColors(Colour);
                for (int i = 0; i < uvs; i++) m.SetUVs(i, Uv[i]);
                m.SetTriangles(F, 0);
                m.bounds = bounds;
                return m;
            }
        }

        static readonly Bounds Hall = new Bounds(new Vector3(0f, 12f, 40f), new Vector3(84f, 44f, 84f));

        // One jet: from `root` along `axis`, `wide` its two half widths' ratio across (x) and up (y).
        static void Jet(Points m, System.Random chance, int which, Vector3 root, Vector3 axis, float r0, float r1, float length, Color tint, float dense, int sides, int rows, float speed, float turns, bool core,
                        float flat = 1f)
        {
            axis.Normalize();
            Vector3 u = Vector3.Cross(Mathf.Abs(axis.y) > .9f ? Vector3.forward : Vector3.up, axis).normalized, w = Vector3.Cross(axis, u);
            float seed = (float)chance.NextDouble(), scale = turns / (2f * Mathf.PI * Mathf.Max(r1, .12f)) * .24f, run = Mathf.Round(scale * speed * 240f) / 240f;
            tint.a = dense;
            int first = m.At.Count;
            for (int r = 0; r <= rows; r++)
                for (int i = 0; i <= sides; i++)
                {
                    float a = 2f * Mathf.PI * i / sides;
                    Vector3 side = u * (Mathf.Cos(a) * flat) + w * Mathf.Sin(a);
                    m.Add(root, axis, tint, new Vector4(i / (float)sides, r / (float)rows, which, r0), new Vector4(r1, length, seed, core ? 1f : 0f), side, new Vector4(turns, scale, run, 0f));
                }
            m.Weave(first, rows + 1, sides);
        }

        static Mesh JetMesh(System.Random chance, bool weak)
        {
            var m = new Points();
            float R() => (float)chance.NextDouble();
            void Both(int which, Vector3 root, Vector3 axis, float r0, float r1, float length, Color tint, float dense, int sides, int rows, float speed, float turns)
            {
                Jet(m, chance, which, root, axis, r0 * .55f, r1 * .42f, length * .82f, Color.Lerp(tint, Color.white, .35f), dense, sides, rows, speed * 1.25f, Mathf.Max(1f, turns - 1f), true);
                if (!weak) Jet(m, chance, which, root, axis, r0, r1, length, tint, dense * .62f, sides, rows, speed, turns, false);
            }
            // the circles' columns (a state's length is in metres)
            for (int k = 0; k < Circles; k++) Both(k, CircleAt(k) + Vector3.up * .03f, Vector3.up, CircleR(k) * .62f, CircleR(k) * .80f, 1f, Tint(k), .95f, 18, 14, 11f, 5f);
            // out of the cracks of a circle whose pipe has burst
            for (int k = 0; k < 7; k++)
                for (int i = 0; i < 3; i++)
                {
                    float a = (i / 3f + .12f * R()) * 2f * Mathf.PI, r = CircleR(k + 4);
                    var out_ = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Jet(m, chance, Leaks + k, B.ForkCircle(k) + out_ * (r * .62f) + Vector3.up * .05f, out_ * .55f + Vector3.up, .05f, .34f, 1.5f, Green, .75f, 8, 7, 5f, 1f, true);
                }
            // the joints' two seams: out at both sides and up through the crack
            Vector3 along = (B.BridgeB - B.BridgeA).normalized, aside = Vector3.Cross(Vector3.up, along);
            for (int k = 0; k < B.JointsAt.Length; k++)
                foreach (float end in new[] { -1f, 1f })
                {
                    Vector3 c = B.BridgeA + along * (B.JointsAt[k] + end * B.JointGap * .5f);
                    foreach (float s in new[] { -1f, 1f })
                        Jet(m, chance, Joints + k, c + aside * (s * B.BridgeW * .47f) + Vector3.down * .22f, aside * s + Vector3.up * .5f + along * (end * .25f), .05f, .30f, 1.7f, Silver, .95f, 8, 8, 7f, 1f, true);
                    for (int i = -1; i <= 1; i++)
                        Jet(m, chance, Joints + k, c + aside * (i * .82f + .2f * (R() - .5f)) + Vector3.down * .05f, Vector3.up + along * (end * .35f) + aside * (.3f * (R() - .5f)), .03f, .15f, .85f, Silver, .7f, 6, 6, 6f, 1f, true);
                }
            // under the pots' lids
            for (int k = 0; k < 3; k++)
            {
                Vector3 c = B.Polar(B.EastT, B.PotR, B.PotsDeg[k], B.L3 + B.PotH + .06f);
                var warm = new Color(1f, .82f, .55f);
                for (int i = 0; i < 9; i++)
                {
                    float a = (i + .5f * R()) / 9f * 2f * Mathf.PI;
                    var out_ = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Jet(m, chance, Lids + k, c + out_ * 1.12f, out_ + Vector3.up * (.15f + .5f * R()), .05f, .26f, 1.0f + .4f * R(), warm, .95f, 8, 7, 6f, 1f, true);
                }
            }
            // out of the helmet's vents, over the deck
            foreach (float d in new[] { 161f, 173f, 185f, 197f, 233f, 245f, 257f })
            {
                var out_ = V(Mathf.Cos(d * Mathf.Deg2Rad), 0f, Mathf.Sin(d * Mathf.Deg2Rad));
                Jet(m, chance, Vents, B.Polar(B.StillC, B.NeckR + .08f, d, B.L4 + 1.25f), out_, .16f, .42f, 1.05f, new Color(1f, .82f, .55f), .95f, 10, 8, 8f, 1f, true, 1.7f);
            }
            // the bellows' blast across the walk, wide and low
            for (int k = 0; k < 2; k++)
            {
                float z = B.BellowsZ[k], y = B.StemY(z) + 1.25f;
                Jet(m, chance, Winds + k, V(B.StemX1 + .55f, y, z), V(-1f, 0f, 0f), .45f, 1.35f, 8.2f, Ash * 2.2f, .42f, 20, 14, 17f, 3f, false, 2.6f);
                if (!weak) Jet(m, chance, Winds + k, V(B.StemX1 + .55f, y, z), V(-1f, 0f, 0f), .38f, .75f, 5.6f, Ash * 2.4f, .60f, 16, 12, 21f, 2f, true, 1.6f);
            }
            return m.Make(Hall, 4);
        }

        static Mesh SpeckMesh(System.Random chance, float share)
        {
            var m = new Points();
            float R(float a = 0f, float b = 1f) => a + (b - a) * (float)chance.NextDouble();
            int Of(int n) => Mathf.Max(1, Mathf.RoundToInt(n * share));
            void One(int which, Vector3 at, Vector3 go, Color c, float late, float life, float size, float tail, float weight, bool drawn = false, float drag = 0f)
            {
                int n = m.At.Count;
                var own = new Vector4(drawn ? 1f : 0f, drag, R(), 0f);
                for (int i = 0; i < 4; i++) m.Add(at, go, c, new Vector4(i == 0 || i == 3 ? -1f : 1f, i < 2 ? -1f : 1f, which, late), new Vector4(life, size, tail, weight), own);
                m.F.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            }
            Color Light(Color c) { c.a = 0f; return c; }
            Color Dust(Color c, float a) { c.a = a; return c; }
            // drops out of a circle with its burst
            for (int k = 0; k < Circles; k++)
                for (int i = 0; i < Of(46); i++)
                {
                    float a = R() * 2f * Mathf.PI, r = CircleR(k) * .55f * Mathf.Sqrt(R());
                    var out_ = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    One(Bursts + k, CircleAt(k) + out_ * r + Vector3.up * .1f, out_ * R(.6f, 2.8f) + Vector3.up * R(5f, 11.5f), Light(i % 4 == 0 ? Color.white : Tint(k)), R(0f, .16f), R(.7f, 1.3f), R(.018f, .045f), .05f, 1f);
                }
            // the wind: its lines, the ash and the embers in it, none behind a shield
            for (int k = 0; k < 2; k++)
            {
                var zone = B.Zones[k];
                float mid = B.BellowsZ[k];
                for (int i = 0; i < Of(230); i++)
                {
                    float z = R(zone.x + .15f, zone.y - .15f), up = R(.12f, 2.9f), x0 = R(-1.6f, 3.2f), late = R(0f, .72f);
                    bool shielded = false;
                    foreach (float p in B.PostsZ) shielded |= Mathf.Abs(z - p) < B.ShieldHalf + .06f && up < B.ShieldH + .1f;
                    int what = i % 5;
                    float speed = R(10f, 15f), life = R(.28f, .52f);
                    if (shielded)
                    {
                        if (x0 > B.ShieldX0) life = Mathf.Min(life, (x0 - B.ShieldX1) / speed);              // ends at the plate
                        else if (x0 > B.LeeX0) x0 = R(-1.6f, B.LeeX0);
                        if (life < .04f) continue;
                    }
                    Vector3 at = V(x0, B.StemY(z) + up, z), go = V(-speed, R(-.5f, .5f), Mathf.Sign(z - mid) * R(0f, 1.3f));
                    if (what < 2) One(Gusts + k, at, go, Light(new Color(.20f, .20f, .19f)), late, life, R(.010f, .020f), R(.10f, .19f), 0f);
                    else if (what < 4) One(Gusts + k, at, go * .85f, Dust(Ash, .85f), late, life * 1.2f, R(.018f, .045f), .022f, .25f);
                    else One(Gusts + k, at, go * .9f, Light(Ember), late, life * 1.2f, R(.012f, .024f), .035f, .15f);
                }
                // drawn in to the nozzle while the leather swells
                for (int i = 0; i < Of(150); i++)
                {
                    float a = R() * 2f * Mathf.PI, life = R(.45f, .75f);
                    var from = V(-R(1.2f, 3.6f), Mathf.Sin(a) * R(.3f, 1.5f), Mathf.Cos(a) * R(.4f, 2.8f));
                    One(Breaths + k, V(B.StemX1 + .45f, B.StemY(mid) + 1.25f, mid), from / life, i % 3 == 0 ? Light(Ember) : i % 3 == 1 ? Light(new Color(.30f, .29f, .27f)) : Dust(Ash * 2f, .8f), R(0f, (float)T.GustTell - life), life, R(.012f, .026f), .10f, 0f, true);
                }
            }
            // gobs of the froth, thrown up and out
            for (int k = 0; k < 3; k++)
            {
                Vector3 c = B.Polar(B.EastT, B.PotR, B.PotsDeg[k], B.L3 + B.PotH);
                for (int i = 0; i < Of(64); i++)
                {
                    float a = R() * 2f * Mathf.PI;
                    var out_ = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    One(Boils + k, c + out_ * R(.2f, .9f), out_ * R(.5f, 2.6f) + Vector3.up * R(1.8f, 5f), i % 3 == 0 ? Light(Gold) : Dust(new Color(1f, .62f, .16f), .95f), i % 2 == 0 ? R(0f, .2f) : R(.2f, 1.5f), R(.5f, .9f), R(.022f, .06f), .035f, 1f);
                }
            }
            // off the slug, all the way up the worm
            {
                var turn = Quaternion.LookRotation(V(Mathf.Cos(B.WormDeg * Mathf.Deg2Rad), 0f, Mathf.Sin(B.WormDeg * Mathf.Deg2Rad)), Vector3.up);
                Vector3 foot = B.Polar(B.EastT, B.TowerR + B.WormDepth, B.WormDeg, B.L2), out_ = turn * Vector3.forward, side = turn * Vector3.right;
                for (int i = 0; i < Of(120); i++)
                {
                    float late = R(.05f, T.Worm / (float)T.SlugV), h = late * (float)T.SlugV - .3f, x = R(-1.05f, 1.05f);
                    bool drip = i % 3 == 0;
                    One(Slugs, foot + side * x + out_ * .5f + Vector3.up * Mathf.Max(h, .05f), drip ? out_ * R(.1f, .5f) + side * R(-.2f, .2f) : out_ * R(.6f, 2.6f) + side * R(-1.4f, 1.4f) + Vector3.up * R(-.3f, 2.2f),
                        Light(drip ? new Color(1f, .45f, .10f) : new Color(1f, .62f, .22f)), late, drip ? R(.5f, .8f) : R(.25f, .55f), drip ? R(.03f, .05f) : R(.010f, .020f), drip ? .06f : .05f, 1f);
                }
            }
            // where a joint tears open
            Vector3 along = (B.BridgeB - B.BridgeA).normalized, aside = Vector3.Cross(Vector3.up, along);
            for (int k = 0; k < B.JointsAt.Length; k++)
                for (int i = 0; i < Of(26); i++)
                {
                    float end = i % 2 == 0 ? -.7f : .7f;
                    One(Opens + k, B.BridgeA + along * (B.JointsAt[k] + end) + aside * R(-1.2f, 1.2f), along * (Mathf.Sign(end) * R(-.2f, 1.6f)) + aside * R(-1.4f, 1.4f) + Vector3.up * R(1.2f, 4f), Light(i % 3 == 0 ? Silver : Ember),
                        R(0f, .10f), R(.35f, .75f), R(.010f, .020f), .05f, 1f);
                }
            // with the ring, over the deck
            for (int i = 0; i < Of(80); i++)
            {
                float d = R(B.SteamFrom, B.DeckHi - (B.QuietTo - B.QuietFrom));
                if (d > B.QuietFrom) d += B.QuietTo - B.QuietFrom;
                var out_ = V(Mathf.Cos(d * Mathf.Deg2Rad), 0f, Mathf.Sin(d * Mathf.Deg2Rad));
                One(Rings, B.Polar(B.StillC, B.NeckR + .1f, d, B.L4 + R(1.05f, 1.45f)), out_ * R(4.2f, 6.2f) + Vector3.up * R(-.3f, .7f), Light(i % 3 == 0 ? Gold : new Color(.32f, .30f, .27f)), R(0f, .06f), R(.5f, .8f), R(.012f, .024f), .07f, .12f);
            }
            return m.Make(Hall, 3);
        }

        static Mesh MetalMesh(System.Random chance)
        {
            var m = new Points();
            // the slug: a thick roll across the coil, round at its ends
            {
                var turn = Quaternion.LookRotation(V(Mathf.Cos(B.WormDeg * Mathf.Deg2Rad), 0f, Mathf.Sin(B.WormDeg * Mathf.Deg2Rad)), Vector3.up);
                Vector3 foot = B.Polar(B.EastT, B.TowerR + B.WormDepth, B.WormDeg, B.L2) + turn * Vector3.forward * .06f, side = turn * Vector3.right, out_ = turn * Vector3.forward;
                const int parts = 26, round = 14;
                float half = (B.WormW - .2f) * .5f, high = (float)T.SlugLen * .5f;
                int first = m.At.Count;
                for (int r = 0; r <= parts; r++)
                {
                    float x = Mathf.Lerp(-1f, 1f, r / (float)parts), cap = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(x), 9f)));
                    for (int i = 0; i <= round; i++)
                    {
                        float a = 2f * Mathf.PI * i / round;
                        Vector3 n = Vector3.up * Mathf.Sin(a) + out_ * Mathf.Cos(a);
                        m.Add(side * (x * half) + (Vector3.up * (Mathf.Sin(a) * high * .92f) + out_ * (Mathf.Cos(a) * .26f)) * cap, (n * cap + side * (x * (1f - cap))).normalized, new Color(1f, .42f, .08f, 1f), new Vector4(x, a, 1f, 0f),
                              new Vector4(foot.x, foot.y, foot.z, 0f));
                    }
                }
                m.Weave(first, parts + 1, round);
            }
            // the drops that show a throw's way, the grey balls' arcs, times and size
            float g = -Physics.gravity.y;
            void Way(Vector3 from, Vector3 to, float clearance)
            {
                Vector3 go = LaunchPad.ArcVelocity(from, to, clearance, g);
                float seconds = LaunchPad.ArcSeconds(to.y - from.y, clearance, g);
                const int drops = 8, sides = 10, rings = 7;
                for (int k = 0; k < drops; k++)
                {
                    int first = m.At.Count;
                    for (int r = 0; r <= rings; r++)
                        for (int i = 0; i <= sides; i++)
                        {
                            float b = Mathf.PI * r / rings, a = 2f * Mathf.PI * i / sides;
                            m.Add(from + Vector3.up * ThrowGuide.Over, V(Mathf.Cos(a) * Mathf.Sin(b), -Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b)), new Color(1f, .58f, .10f, .55f), new Vector4(k / (float)drops, ThrowGuide.Size * .5f, 2f, 0f), new Vector4(go.x, go.y, go.z, seconds));
                        }
                    m.Weave(first, rings + 1, sides);
                }
            }
            for (int i = 0; i < 2; i++) { Way(B.Hop3From[i], B.Hop3To[i], T.JumpClearance); Way(B.Hop5From[i], B.Hop5To[i], T.JumpClearance); }
            Way(B.OnAxis(0f, -B.ForkRow, B.L4), B.TankLanding, T.ForkClearance);
            Way(B.OnAxis(0f, .6f, B.L4), B.FlaskLanding, T.TankClearance);
            // the two threads over a landing
            foreach (var to in Landings())
                for (int s = 0; s < 3; s++)                                     // the third is the staff they wind round
                {
                    const int parts = 44, round = 6;
                    float seed = (float)chance.NextDouble();
                    int first = m.At.Count;
                    for (int r = 0; r <= parts; r++)
                        for (int i = 0; i <= round; i++)
                            m.Add(to, Vector3.up, new Color(1f, .58f, .10f, .9f), new Vector4(r / (float)parts, 2f * Mathf.PI * i / round, 3f, s), new Vector4(5f, B.RingD * .5f - .06f, .045f, seed));
                    m.Weave(first, parts + 1, round);
                }
            return m.Make(Hall, 2);
        }

        static IEnumerable<Vector3> Landings()
        {
            foreach (var p in B.Hop3To) yield return p;
            foreach (var p in B.Hop5To) yield return p;
            yield return B.TankLanding;
            yield return B.FlaskLanding;
        }

        static Mesh FrothMesh(System.Random chance)
        {
            var m = new Points();
            const int rows = 22, round = 56;
            for (int k = 0; k < 3; k++)
            {
                Vector3 c = B.Polar(B.EastT, B.PotR, B.PotsDeg[k], B.L3);
                float seed = (float)chance.NextDouble();
                int first = m.At.Count;
                for (int r = 0; r <= rows; r++)
                    for (int i = 0; i <= round; i++) m.Add(c, Vector3.up, Color.white, new Vector4(r / (float)rows, 2f * Mathf.PI * i / round, k, seed), new Vector4(B.EastT.x, B.EastT.y, B.TowerR - .12f, 0f));
                m.Weave(first, rows + 1, round);
            }
            return m.Make(Hall, 2);
        }

        static Mesh RingMesh()
        {
            var m = new Points();
            var axis = V(B.StillC.x, B.L4, B.StillC.y);
            foreach (var (from, to) in new[] { (B.SteamFrom, B.QuietFrom), (B.QuietTo, B.DeckHi) })
            {
                int parts = Mathf.CeilToInt((to - from) / 2f);
                void Band(int kind, int across, Func<int, float> own)
                {
                    int first = m.At.Count;
                    for (int r = 0; r <= parts; r++)
                    {
                        float d = Mathf.Lerp(from, to, r / (float)parts), end = Mathf.Min(d - from, to - d) * Mathf.Deg2Rad * 6f;            // m from the arc's end
                        for (int i = 0; i <= across; i++) m.Add(axis, Vector3.up, Color.white, new Vector4(d * Mathf.Deg2Rad, own(i), kind, end));
                    }
                    m.Weave(first, parts + 1, across);
                }
                // (drawn in this order: what lies on the deck, the veil, the roll)
                Band(2, 6, i => -1f + i / 3f);
                Band(3, 4, i => -1f + i / 2f);
                Band(1, 6, i => i / 6f);
                Band(0, 14, i => 2f * Mathf.PI * i / 14f);
            }
            return m.Make(Hall, 1);
        }

        static Mesh SignMesh()
        {
            var m = new Points();
            float n = 0f;
            foreach (var to in Landings())
            {
                const float r = .98f;
                int first = m.At.Count;
                for (int i = 0; i < 4; i++)
                {
                    float x = i % 2 == 0 ? -1f : 1f, y = i < 2 ? -1f : 1f;
                    m.Add(to + V(x * r, .055f, y * r), Vector3.up, Color.white, new Vector4(x, y, 0f, n));
                }
                m.Weave(first, 2, 1);
                n += .17f;
            }
            {
                var turn = Quaternion.LookRotation(V(Mathf.Cos(B.WormDeg * Mathf.Deg2Rad), 0f, Mathf.Sin(B.WormDeg * Mathf.Deg2Rad)), Vector3.up);
                Vector3 foot = B.Polar(B.EastT, B.TowerR + B.WormDepth, B.WormDeg, B.L2) + turn * Vector3.forward * .03f, side = turn * Vector3.right;
                int first = m.At.Count;
                for (int i = 0; i < 4; i++)
                {
                    float x = i % 2 == 0 ? -1f : 1f, y = i < 2 ? .05f : B.L3 - B.L2 - .05f;
                    m.Add(foot + side * (x * (B.WormW * .5f - .12f)) + Vector3.up * y, Vector3.up, Color.white, new Vector4(x, y, 1f, 0f));
                }
                m.Weave(first, 2, 1);
            }
            return m.Make(Hall, 1);
        }
    }
}
