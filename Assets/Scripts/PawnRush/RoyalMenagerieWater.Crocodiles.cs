using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // R1121 12-23, the user: "여전히 부자연스러워 특히 물고 같이 내려갈 때 데스롤 할 때 물과 상호작용이 안됨 등등". The crocodiles in their pond's
    // water: seven points down each one's back (the bones the model is drawn with), where they are, how fast they go and how
    // fast the body rolls push the water, froth it, drag it along and throw it up. Nothing here is set off by a moment or a
    // stage: a body that breaks the surface, falls in or rolls does it by its own speed. What the crocodiles do comes from the
    // devices' clock, so every PC sees it at the same time and place and nothing is sent.
    // - pushes: a pressure on the surface (metres of water, v^2 / 2g of what goes through it: down where the body comes down
    //   on it, up where it comes up through it; a bow wave before its snout and its swinging tail, a hollow behind; the
    //   rolling body's side going down pushes, the other lifts). As the movers' dents: a pressure moves the water about and
    //   adds none (PITFALLS 169), and the waves it leaves run on and die out by themselves.
    // - stirs: froth where the body tears the surface, up to FoamMost (white patches, never a white pond), and the surface's
    //   own speed there: dragged along behind it, over with the roll, turning round its two ends (the foam and flecks follow).
    // - jets: drops thrown off the breaking surface, off the rolling body's rising side, and run off what has just come out.
    // - gone under after a roll: bubbles still come up where it went down, for BubblesFor seconds.
    public sealed partial class RoyalMenagerieWater
    {
        public const int CrocDrops = 12_288;            // its drops, after the mist (RM_Water.compute _CrocDrops)
        const int MostStirs = 32, MostJets = 32, MostBorn = 1_200;
        const float FoamMost = .75f, PushMost = .13f, PlungeMost = .2f, BowMost = .04f, RollMost = .08f, PushEase = .06f, BubblesFor = 2.6f, DripFor = 1.3f, OneSplashIn = 3f;

        static readonly string[] BackBones = { "head", "neck_01", "spine_03", "hips", "tail_03", "tail_06", "tail_08" };
        // how thick the body is there (m)
        static readonly float[] BackThick = { .3f, .32f, .42f, .4f, .32f, .3f, .3f };
        // which of them roll the water over (the thick of the body)
        static readonly bool[] BackRolls = { false, false, true, true, true, false, false };
        const float Snout = .45f;                       // its snout's middle before the head bone (m)

        // a crocodile's pushes: its seven points, the bow and the hollow of its snout and of its tail's end, the two sides of the
        // three that roll, its bubbles
        const int BowSlot = 7, RollSlot = 11, BubbleSlot = 17, PushSlots = 18;

        sealed class Wader
        {
            public BridgeCrocodile croc;
            public CrocodileMotion motion;
            public readonly Transform[] bones = new Transform[BackBones.Length];
            public readonly Vector3[] was = new Vector3[BackBones.Length];
            public readonly float[] out_ = new float[BackBones.Length];     // since it came out of the water (s)
            public Quaternion chestWas;
            public bool found, known;
            // each push where it was and as strong as it was a frame ago (x, z, radius, metres): it goes on from there, so the
            // pressure never jumps - a jump rings the grid's shortest waves
            public readonly Vector4[] pushes = new Vector4[PushSlots];
            public readonly bool[] pushed = new bool[PushSlots];
            public float rolled;                        // how hard it has been rolling, fading over a second or so
            public Vector3 bubblesAt;
            public float bubbles;                       // seconds of bubbles left
        }

        Wader[] waders = Array.Empty<Wader>();
        readonly Vector4[] stirs = new Vector4[MostStirs * 2], jets = new Vector4[MostJets * 3];
        int stirCount, jetCount, bornNow, dropCursor;
        float bornWanted, bornLeft, wadeDt;
        bool busy;                                      // the validation: what the busiest frame costs
        readonly Dictionary<int, float> splashedAt = new Dictionary<int, float>();

        void FindWaders(Transform content)
        {
            var found = new List<Wader>();
            foreach (var c in content.GetComponentsInChildren<BridgeCrocodile>(true)) found.Add(new Wader { croc = c });
            waders = found.ToArray();
        }

        bool Bones(Wader w)
        {
            if (w.found) return w.bones[0] != null;
            // (the models are put on after the water is made)
            if (w.motion == null) w.motion = w.croc.GetComponentInChildren<CrocodileMotion>();
            if (w.motion == null || w.motion.Pivot == null || !w.motion.Live) return false;
            foreach (var t in w.motion.Pivot.GetComponentsInChildren<Transform>(true))
            {
                int k = Array.IndexOf(BackBones, t.name);
                if (k >= 0 && w.bones[k] == null) w.bones[k] = t;
            }
            w.found = Array.TrueForAll(w.bones, b => b != null);
            return w.found;
        }

        // One frame's pushes, stirs and jets of all of them (`dt` this frame's seconds; the bones moved over the last one's)
        void Wade(float dt)
        {
            stirCount = jetCount = 0;
            bornWanted = 0f;
            float moved = wadeDt;
            wadeDt = dt;
            foreach (var w in waders)
                if (w.croc != null && w.croc.isActiveAndEnabled && Bones(w)) Wade(w, moved, dt);
            if (busy) Busy(dt);
            // how many drops are born this frame: whole ones, the rest kept for the next
            float born = Mathf.Min(bornWanted + bornLeft, MostBorn);
            bornNow = jetCount > 0 ? Mathf.FloorToInt(born) : 0;
            bornLeft = jetCount > 0 ? born - bornNow : 0f;
        }

        void Wade(Wader w, float moved, float dt)
        {
            Vector3 chest = transform.InverseTransformPoint(w.bones[2].position), hips = transform.InverseTransformPoint(w.bones[3].position);
            Vector3 axis = (chest - hips).normalized;
            Quaternion turn = Quaternion.Inverse(transform.rotation) * w.bones[2].rotation;
            bool can = w.known && moved > .002f && moved < .12f;
            float roll = 0f;                            // rad/s about its own length
            if (can)
            {
                (turn * Quaternion.Inverse(w.chestWas)).ToAngleAxis(out float angle, out Vector3 about);
                if (angle > 180f) angle -= 360f;
                if (!float.IsInfinity(about.x)) roll = Mathf.Clamp(angle * Mathf.Deg2Rad / moved * Vector3.Dot(about, axis), -14f, 14f);
                if (Mathf.Abs(roll) < 2f) roll = 0f;    // (its swim's own sway)
            }
            w.chestWas = turn;
            float level = pond.level, deepest = float.NegativeInfinity;
            // the way the top of a body rolling + about its axis goes over, level
            Vector3 over = Vector3.Cross(axis, Vector3.up);
            over.y = 0f;
            over = over.sqrMagnitude > 1e-4f ? over.normalized : Vector3.zero;
            for (int k = 0; k < w.bones.Length; k++)
            {
                Vector3 p = transform.InverseTransformPoint(w.bones[k].position);
                if (k == 0) p += (p - transform.InverseTransformPoint(w.bones[1].position)).normalized * Snout;
                Vector3 v = can ? (p - w.was[k]) / moved : Vector3.zero;
                w.was[k] = p;
                if (v.sqrMagnitude > 144f) v = Vector3.zero;
                float r = BackThick[k], y = p.y - level;
                deepest = Mathf.Max(deepest, y);
                if (!InPond(p.x, p.z, .1f)) { w.out_[k] = 99f; continue; }
                // how much of it meets the surface: none clear of it, all across it, less the deeper it is
                float meets = y >= r ? 0f : y >= -r ? Mathf.SmoothStep(0f, 1f, (r - y) / r) : Mathf.Exp((y + r) / .35f);
                float across = Mathf.Clamp01(1.4f - Mathf.Abs(y) / r);
                if (y < r * .6f) w.out_[k] = 0f; else w.out_[k] += dt;
                Vector2 flat = new Vector2(v.x, v.z);
                float fast = flat.magnitude, surface = BackRolls[k] ? roll * r : 0f;
                if (meets > .01f)
                {
                    Push(w, k, p.x, p.z, r * 1.25f, meets * (v.y < 0f ? .6f : .4f) * v.y * Mathf.Abs(v.y) / 19.62f, v.y < 0f ? PlungeMost : PushMost, dt);
                    if (k == 0 || k == 6)
                    {
                        int at = k == 0 ? BowSlot : BowSlot + 2;
                        Vector2 way = fast > .05f ? flat / fast : Vector2.zero;
                        float bow = meets * .35f * fast * fast / 19.62f;
                        Push(w, at, p.x + way.x * r, p.z + way.y * r, .45f, bow, BowMost, dt);
                        Push(w, at + 1, p.x - way.x * r, p.z - way.y * r, .45f, -bow * .8f, BowMost, dt);
                    }
                    if (surface != 0f)
                    {
                        // over: the way its top goes; that side goes down into the water, the other comes up out of it
                        float lift = meets * .16f * surface * surface / 19.62f;
                        Vector3 side = over * Mathf.Sign(surface) * r * 1.3f;
                        int at = RollSlot + (k - 2) * 2;
                        Push(w, at, p.x + side.x, p.z + side.z, .45f, -lift, RollMost, dt);
                        Push(w, at + 1, p.x - side.x, p.z - side.z, .45f, lift, RollMost, dt);
                    }
                }
                float tears = v.y * v.y + .12f * fast * fast + .8f * surface * surface;
                float froth = meets * Mathf.Clamp((tears - 1.2f) * .3f, 0f, 3.5f);
                Vector2 drag = meets * (.45f * flat + .35f * surface * new Vector2(over.x, over.z));
                float spin = surface == 0f ? 0f : meets * .3f * Mathf.Abs(surface) * (k == 2 ? 1f : k == 4 ? -1f : 0f);
                if (froth > .02f || drag.sqrMagnitude > .02f || spin != 0f) Stir(p.x, p.z, r * 1.3f, froth, drag, spin);
                // drops off the surface it tears
                float hard = v.y * v.y + .06f * fast * fast;
                if (across > 0f && hard > 1.2f)
                {
                    // (a body falling on it throws up a sheet of it, higher and wider the harder it falls; one coming out
                    // draws the water up after it)
                    float s = Mathf.Sqrt(hard), falls = Mathf.Clamp01(-v.y / 1.5f), rises = Mathf.Clamp01(v.y / 1.5f);
                    float up = (.5f + .55f * falls + .25f * rises) * s + .5f, wide = (.42f + .2f * falls) * s;
                    Jet(new Vector3(p.x, level + .03f, p.z), r * (1.1f + .3f * falls), new Vector3(v.x * .3f, up, v.z * .3f), wide,
                        across * Mathf.Min(hard, 16f) * (170f + 480f * falls + 200f * rises) * dt, .0036f + .0028f * Mathf.Max(falls, rises));
                }
                if (across > 0f && Mathf.Abs(surface) > 1.4f)
                {
                    // off its side that comes up: up, and over with its back
                    float s = Mathf.Abs(surface);
                    Vector3 up = -over * Mathf.Sign(surface) * r * .9f, way = over * Mathf.Sign(surface);
                    Jet(new Vector3(p.x + up.x, level + .05f, p.z + up.z), r * .55f, way * s * .22f + Vector3.up * s * .8f, .2f * s, across * s * s * 75f * dt, .0033f);
                }
                // water running off what came out a moment ago
                if (w.out_[k] > 0f && w.out_[k] < DripFor)
                {
                    float left = 1f - w.out_[k] / DripFor;
                    Jet(new Vector3(p.x, p.y - r * .55f, p.z), r * .7f, v * .8f, .22f, 420f * left * left * dt, .0026f);
                }
            }
            w.known = true;
            // it went under rolling: bubbles come up over it a while
            w.rolled = Mathf.Max(w.rolled * Mathf.Exp(-dt / 1.2f), Mathf.Abs(roll));
            if (w.rolled > 4f && deepest < .1f) { w.bubbles = BubblesFor; w.bubblesAt = Vector3.Lerp(chest, hips, .3f); }
            if (w.bubbles > 0f)
            {
                w.bubbles -= dt;
                float left = Mathf.Clamp01(w.bubbles / BubblesFor);
                // from the device's clock: the same burst at the same place everywhere
                double beat = w.croc.Clock * 7.0;
                int n = (int)(Math.Floor(beat) % 4096.0);
                float a = Noise(n * 2 + w.croc.Index * 977) * 6.2832f, far = Noise(n * 2 + 1 + w.croc.Index * 977) * .6f;
                float x = w.bubblesAt.x + Mathf.Cos(a) * far, z = w.bubblesAt.z + Mathf.Sin(a) * far;
                if (InPond(x, z, .1f))
                {
                    float burstNow = Mathf.Sin((float)(beat - Math.Floor(beat)) * Mathf.PI);
                    Push(w, BubbleSlot, x, z, .4f, .03f * left * burstNow, PushMost, dt);
                    Stir(x, z, .28f, 1.6f * left, Vector2.zero, 0f);
                    Jet(new Vector3(x, level + .02f, z), .18f, Vector3.up * 1.1f, .35f, 160f * left * dt, .002f);
                }
            }
            // the pushes that ended die out where they were
            for (int s = 0; s < PushSlots; s++)
            {
                if (!w.pushed[s] && Mathf.Abs(w.pushes[s].w) > .001f) Push(w, s, w.pushes[s].x, w.pushes[s].y, w.pushes[s].z, 0f, PushMost, dt);
                else if (!w.pushed[s]) w.pushes[s] = Vector4.zero;
                w.pushed[s] = false;
            }
        }

        static float Noise(int n)
        {
            unchecked
            {
                uint x = (uint)n * 0x9E3779B9u;
                x ^= x >> 15; x *= 0x7feb352du; x ^= x >> 13;
                return (x & 0xFFFFFF) / 16777216f;
            }
        }

        // A pressure on the pond (metres of water, + lifts it; at most `most`), eased from the frame before's over PushEase
        void Push(Wader w, int slot, float x, float z, float radius, float metres, float most, float dt)
        {
            var was = w.pushes[slot];
            float now = was.w + (Mathf.Clamp(metres, -most, most) - was.w) * (1f - Mathf.Exp(-dt / PushEase));
            var at = new Vector4(x, z, radius, now);
            bool on = was.w != 0f && (new Vector2(was.x, was.y) - new Vector2(x, z)).sqrMagnitude < 1f;
            w.pushes[slot] = at;
            w.pushed[slot] = true;
            if (Mathf.Abs(now) < .001f && Mathf.Abs(was.w) < .001f || pond.moverCount >= MostMovers) return;
            pond.moverStart[pond.moverCount] = on ? was : new Vector4(x, z, radius, 0f);
            pond.moverEnd[pond.moverCount++] = at;
        }

        void Stir(float x, float z, float radius, float froth, Vector2 drag, float spin)
        {
            if (stirCount >= MostStirs) return;
            stirs[stirCount * 2] = new Vector4(x, z, radius, froth);
            stirs[stirCount * 2 + 1] = new Vector4(drag.x, drag.y, spin, 0f);
            stirCount++;
        }

        // `drops` born this frame within `radius` of `at`, thrown `mean` and `spread` m/s outward; `size` the smallest's radius
        void Jet(Vector3 at, float radius, Vector3 mean, float spread, float drops, float size)
        {
            if (jetCount >= MostJets || drops <= 0f) return;
            bornWanted += drops;
            jets[jetCount * 3] = new Vector4(at.x, at.y, at.z, radius);
            jets[jetCount * 3 + 1] = new Vector4(mean.x, mean.y, mean.z, spread);
            jets[jetCount * 3 + 2] = new Vector4(bornWanted, size, 0f, 0f);       // (up to which share of this frame's drops)
            jetCount++;
        }

        // every slot full, too weak to see: what the busiest frame costs (TimeBusy)
        void Busy(float dt)
        {
            var mid = T.P(8f, 44.5f);
            while (pond.moverCount < MostMovers) pond.moverStart[pond.moverCount] = pond.moverEnd[pond.moverCount++] = new Vector4(mid.x, mid.z, .4f, 1e-5f);
            while (stirCount < MostStirs) Stir(mid.x, mid.z, .4f, .0001f, Vector2.zero, 0f);
            while (jetCount < MostJets) Jet(new Vector3(mid.x, pond.level, mid.z), .3f, Vector3.up, .3f, 25f, .001f);
        }

        void SetStirs(bool here)
        {
            cs.SetVectorArray("_Stirs", stirs);
            cs.SetInt("_StirCount", here ? stirCount : 0);
            cs.SetFloat("_StirMost", FoamMost);
        }

        void SetJets()
        {
            cs.SetVectorArray("_Jets", jets);
            cs.SetInt("_JetCount", jetCount);
            cs.SetFloat("_JetDrops", Mathf.Max(bornWanted, 1e-3f));
            cs.SetInts("_CrocDrops", ParticleCount - CrocDrops, CrocDrops, dropCursor, bornNow);
            dropCursor = (dropCursor + bornNow) % CrocDrops;
            bornNow = 0;
        }

        // A splash's crown once in OneSplashIn seconds for each one: someone rolled through the surface in its jaws goes in and out
        // of the water three times
        bool MaySplash(int id)
        {
            if (splashedAt.TryGetValue(id, out float at) && Time.time - at < OneSplashIn && Time.time >= at) return false;
            if (splashedAt.Count > 64) splashedAt.Clear();
            splashedAt[id] = Time.time;
            return true;
        }

        // ------------------------------------------------------------------ for the validation

        public struct PondNumbers
        {
            public float mean, max, rms, foam, white;       // m, m, m, 0 .. 1.6, the share of the pond more than half white
            public int drops;                               // the crocodiles' drops in the air
        }

        public PondNumbers MeasurePond()
        {
            var r = new PondNumbers();
            if (!Ready) return r;
            var state = AsyncGPUReadback.Request(pond.stateA);
            var foam = AsyncGPUReadback.Request(pond.foamA);
            var dots = AsyncGPUReadback.Request(particles, CrocDrops * ParticleStride, (ParticleCount - CrocDrops) * ParticleStride);
            state.WaitForCompletion();
            foam.WaitForCompletion();
            dots.WaitForCompletion();
            if (state.hasError || foam.hasError || dots.hasError) return r;
            var h = state.GetData<float>();
            var f = foam.GetData<float>();
            var d = dots.GetData<float>();
            double sum = 0, square = 0, froth = 0;
            int n = 0, white = 0;
            for (int k = 0; k < pond.water.Length; k++)
            {
                if (!pond.water[k]) continue;
                n++;
                sum += h[k * 2];
                square += h[k * 2] * h[k * 2];
                r.max = Mathf.Max(r.max, Mathf.Abs(h[k * 2]));
                froth += f[k];
                if (f[k] > .9f) white++;
            }
            for (int i = 0; i < CrocDrops; i++) if (d[i * 12 + 3] < d[i * 12 + 7]) r.drops++;
            if (n == 0) return r;
            r.mean = (float)(sum / n);
            r.rms = (float)Math.Sqrt(square / n);
            r.foam = (float)(froth / n);
            r.white = white / (float)n;
            return r;
        }

        // TimeFrames with every push, stir and jet there is room for
        public float TimeBusy(int frames)
        {
            busy = true;
            try { return TimeFrames(frames); }
            finally { busy = false; }
        }
    }
}
