using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // R1120 12-27, sign 2: the ice saws (IceSawCart, IceSawStrip) and falling into the pond (the list's B2, B3, C4 - C14, D2, D3).
    // Everything the saws do is read off the shared clock (RoyalIcePondTimes), as their bodies and pictures are.
    //   B2   a whir and an iron clunk WarnLead before a standing cart sets off, at either end of its rail.
    //   B3   the metre of strip the cart has just gone over cracks, OpenDelay before it opens; one still open says nothing (one
    //        just closing as the cart comes back over it shuts first, and cracks as any other).
    //   C4   the blade turning, always, softer under the cut.   C5  the cut, louder than all but the warnings; softer over open water.
    //   C6   the wheels, under way only.   C7  a rail joint every three metres (the workshop's own takes).   C8  the buffer at an end.
    //   C9   a metre splits and drops in.   C10  the open water churning, at the open piece nearest the ear.   C11  the halves
    //        knock together and freeze shut.   C12  the chips pattering down on the ice beside the blade.
    //   C13  a hair crack now and then under whoever walks on a strip lying shut.
    //   C14  a running cart shoving a pawn: judged where the pawns are simulated, heard on every PC (CourseHitSound).
    //   D2, D3  whoever falls in: the pool's own splash has its sound (GardenSplashFx); the ice knocked about with it, then the
    //        splashing about until they are taken back. Every PC's own pool tells it.
    // Three metres of strip a second would be a rattle: B3, C9 and C11 are loud at the piece nearest the ear and fade along it.
    public sealed partial class RoyalIcePondSound
    {
        public const int HitSaw = 130;             // CourseHitSound's kinds: the pond's own from 130
        const float WarnLead = .5f;                // s before a cart sets off
        const float JointEvery = 3f, BladeOut = .75f, BladeUp = .45f;
        const float FullPieces = 1f, LastPieces = 6f, FarPieces = .3f;   // m along the rail from the piece nearest the ear
        const float ShutAt = .06f;                 // how far open a piece still is as its halves meet
        const float ShoveAgain = 1f, ShoveApart = .6f, ShoveReach = .16f, CartHalf = .6f, CartSide = 1.5f;
        const float FloatAfter = .3f, Spray = 2f, Walking = 1f, WalkLook = .2f;   // s, m, m/s (slower is sliding to a stop: no sound for that), s

        sealed class Saw { public AudioSource spin, cut, roll; public float over = 1f; }
        sealed class Shoved { public float touched = -9f, hit = -9f; }
        sealed class Walk { public Vector3 was; public float left, at; public bool seen; }

        Saw[] saws;
        AudioSource churn, chips;
        float churnGain, chipGain, walkAt;
        int chipSaw = -1;
        readonly Dictionary<ICharacterDriver, Shoved> shoved = new Dictionary<ICharacterDriver, Shoved>();
        readonly Dictionary<ICharacterDriver, Walk> walks = new Dictionary<ICharacterDriver, Walk>();
        readonly List<(float at, ICharacterDriver who, Vector3 spot)> afloat = new List<(float, ICharacterDriver, Vector3)>();
        GardenSplashPool[] pools = System.Array.Empty<GardenSplashPool>();

        // For the check: each loop's own level now (0 .. 1 of its volume), and the shoves given here.
        public float SpinLoud(int i) => Level(saws?[i].spin, "IpSawSpin");
        public float CutLoud(int i) => Level(saws?[i].cut, "IpSawCut");
        public float RollLoud(int i) => Level(saws?[i].roll, "IpSawRoll");
        public float ChurnLoud => churnGain;
        public float ChipLoud => chipGain;
        public Vector3 ChurnAt => churn != null ? churn.transform.position : Vector3.zero;
        public int Shoves { get; private set; }

        static float Level(AudioSource a, string name)
        {
            if (a == null) return 0f;
            var gate = a.GetComponent<SectionSoundGate>();
            float level = (gate != null ? gate.Gain : 1f) * ChessFight.Game.GameSettings.Effects;   // read after its LateUpdate
            return level <= 0f ? 0f : a.volume / (VolumeOf(name) * level);
        }

        AudioSource Loop(string name, Vector3 at, float near, float far)
        {
            var clip = Clip(name);
            if (clip == null) return null;
            var go = new GameObject("Ice pond loop " + name);
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var a = Source(go, near, far);
            a.clip = clip;
            a.loop = true;
            a.time = Random.Range(0f, clip.length * .95f);   // never two in step
            a.Play();
            return a;
        }

        void FindSaws()
        {
            CourseHitSound.Heard += OnHeard;
            pools = GetComponentsInChildren<GardenSplashPool>(true);
            foreach (var p in pools) p.Splashed += OnSplash;
            saws = new Saw[T.Rails.Length];
            for (int i = 0; i < saws.Length; i++)
            {
                var at = Rail(i, T.RailLen * .5f, BladeUp);
                saws[i] = new Saw { spin = Loop("IpSawSpin", at, 4f, 20f), cut = Loop("IpSawCut", at, 5f, 30f), roll = Loop("IpSawRoll", at, 4f, 22f) };
            }
            churn = Loop("IpStripChurn", Rail(0, T.RailLen * .5f, 0f), 3f, 14f);
            chips = Loop("IpChipRain", Rail(0, T.RailLen * .5f, 0f), 3f, 12f);
        }

        void OnDestroy()
        {
            CourseHitSound.Heard -= OnHeard;
            foreach (var p in pools) if (p != null) p.Splashed -= OnSplash;
        }

        Vector3 Rail(int i, float s, float y) => frame.TransformPoint(T.RailPoint(i, s, y));
        static float Piece(int k) => (k + .5f) * T.RailLen / T.StripSegments;

        // Did the clock pass the moment `u` of saw i's round between the two times?
        static bool Passed(double from, double to, int i, double u) =>
            System.Math.Floor((from - T.SawShift[i] - u) / T.SawCycle) != System.Math.Floor((to - T.SawShift[i] - u) / T.SawCycle);

        static bool Crossed(float from, float to, float mark) => from < mark && to >= mark || from > mark && to <= mark;

        void Saws(double now, bool ticks, float dt)
        {
            var ear = SectionSoundGate.EarOr(Vector3.one * 9999f);
            float bestOpen = float.MaxValue, bestSaw = float.MaxValue;
            Vector3 openAt = default;
            int nearest = -1;
            for (int i = 0; i < saws.Length; i++)
            {
                float at = T.SawAt(now, i), cutting = T.SawCutting(now, i);
                Loops(saws[i], i, now, at, cutting, dt);
                // the piece of this rail nearest the ear
                var e = frame.InverseTransformPoint(ear) - T.RailPoint(i, 0f);
                float along = Mathf.Clamp(Vector3.Dot(e, T.Dir(T.Rails[i])), 0f, T.RailLen);
                if (ticks) Beats(i, now, T.SawAt(before, i), at, along);
                for (int k = 0; k < T.StripSegments; k++)
                {
                    if (T.StripOpen(now, i, Piece(k)) < .5f) continue;
                    var p = Rail(i, Piece(k), 0f);
                    float d = (p - ear).sqrMagnitude;
                    if (d < bestOpen) { bestOpen = d; openAt = p; }
                }
                float away = (Rail(i, at, 0f) - ear).sqrMagnitude;
                if (cutting > 0f && away < bestSaw) { bestSaw = away; nearest = i; }
                if (cutting > 0f && ObstacleClock.Authority) Shoving(i, now, at);
            }
            Churning(bestOpen < float.MaxValue, openAt, dt);
            Chips(nearest, now, dt);
            Walkers(now);
            Afloat();
        }

        // C4 - C6
        void Loops(Saw saw, int i, double now, float at, float cutting, float dt)
        {
            var blade = Rail(i, at + BladeOut, BladeUp);
            saw.over = Mathf.MoveTowards(saw.over, 1f - .45f * T.StripOpen(now, i, Mathf.Clamp(at, 0f, T.RailLen)), dt * 4f);   // back over its own open water
            Set(saw.spin, "IpSawSpin", blade, Mathf.Lerp(1f, .55f, cutting), Mathf.Lerp(.9f, 1.05f, cutting), dt);
            Set(saw.cut, "IpSawCut", blade, cutting * saw.over, Mathf.Lerp(.94f, 1f, cutting), dt);
            Set(saw.roll, "IpSawRoll", Rail(i, at, .1f), cutting, 1f, dt);
        }

        static void Set(AudioSource a, string name, Vector3 at, float gain, float pitch, float dt)
        {
            if (a == null) return;
            a.transform.position = at;
            a.volume = VolumeOf(name) * gain;
            a.pitch = Mathf.MoveTowards(a.pitch, pitch, dt);
        }

        // Saw i's one-offs between the last look and this one; `was`, `at` where it stood, `ear` the metre nearest the ear.
        void Beats(int i, double now, float was, float at, float ear)
        {
            const float run = T.RailLen / T.SawV, outer = T.SawPause + run;
            if (Passed(before, now, i, T.SawPause - WarnLead) || Passed(before, now, i, outer + T.SawPause - WarnLead)) Play("IpSawWarn", Rail(i, at, .6f), 5f, 26f);
            if (Passed(before, now, i, 0.0) || Passed(before, now, i, outer)) Play("IpSawStop", Rail(i, at, .4f), 3f, 22f, 1f, Random.Range(.95f, 1.05f));
            for (float s = JointEvery * .5f; s < T.RailLen; s += JointEvery)
                if (Crossed(was, at, s)) Play(Take("RoyalJewelWorkshopSfx/JwRailJoint", 3), Rail(i, s, .1f), 2f, 12f, 1f, Random.Range(.92f, 1.04f));
            for (int k = 0; k < T.StripSegments; k++)
            {
                float s = Piece(k), off = Mathf.Abs(s - ear);
                if (off > LastPieces) continue;
                float open = T.StripOpen(now, i, s), wasOpen = T.StripOpen(before, i, s), share = Mathf.Lerp(1f, FarPieces, (off - FullPieces) / (4f - FullPieces));
                if (Crossed(was, at, s) && T.StripOpen(now + (T.OpenDelay - .1f), i, s) <= 0f) Play(Take("IpStripCrack", 4), Rail(i, s, 0f), 4f, 18f, share, Random.Range(.94f, 1.06f));
                if (wasOpen <= 0f && open > 0f) Play(Take("IpStripSplit", 4), Rail(i, s, 0f), 4f, 26f, share, Random.Range(.92f, 1.05f));
                if (wasOpen > ShutAt && open <= ShutAt) Play(Take("IpStripShut", 3), Rail(i, s, 0f), 3f, 18f, share, Random.Range(.93f, 1.05f));
            }
        }

        // C10: it glides along with the opening water; to the other rail (or far along) it fades out, then in there.
        void Churning(bool any, Vector3 at, float dt)
        {
            if (churn == null) return;
            var from = churn.transform.position;
            bool near = (at - from).sqrMagnitude < 16f;
            churnGain = Mathf.MoveTowards(churnGain, any && near ? 1f : 0f, dt * 3f);
            if (any && near) churn.transform.position = Vector3.MoveTowards(from, at, dt * 9f);
            else if (any && churnGain <= 0f) churn.transform.position = at;
            churn.volume = VolumeOf("IpStripChurn") * churnGain;
        }

        // C12: beside the nearest saw under way, on the side of its rail the ear is on.
        void Chips(int saw, double now, float dt)
        {
            if (chips == null) return;
            if (saw != chipSaw && chipGain <= 0f) chipSaw = saw;
            bool on = chipSaw >= 0 && chipSaw == saw;
            chipGain = Mathf.MoveTowards(chipGain, on ? T.SawCutting(now, chipSaw) : 0f, dt * 3f);
            if (chipSaw >= 0)
            {
                Vector3 way = T.Dir(T.Rails[chipSaw]), side = Vector3.Cross(Vector3.up, way), at = T.RailPoint(chipSaw, T.SawAt(now, chipSaw) + BladeOut);
                float to = Vector3.Dot(frame.InverseTransformPoint(SectionSoundGate.EarOr(frame.position)) - at, side) < 0f ? -1f : 1f;
                chips.transform.position = frame.TransformPoint(at + side * (to * Spray));
            }
            chips.volume = VolumeOf("IpChipRain") * chipGain;
        }

        // C14: whoever the running cart's front meets. Its body does the shoving (physics); this only hears it.
        void Shoving(int i, double now, float at)
        {
            float u = (float)T.Mod(now - T.SawShift[i], T.SawCycle), way = u < T.SawPause + T.RailLen / T.SawV ? 1f : -1f;
            var turn = frame.rotation * Quaternion.LookRotation(T.Dir(T.Rails[i]), Vector3.up);
            var face = Rail(i, at + way * (CartHalf + ShoveReach * .5f), .8f);
            foreach (var who in IcePondReach.Drivers(face, new Vector3(CartSide, .65f, ShoveReach * .5f + .04f), turn))
            {
                if (!shoved.TryGetValue(who, out var s)) shoved[who] = s = new Shoved();
                bool fresh = Time.time - s.touched > ShoveApart && Time.time - s.hit > ShoveAgain;
                s.touched = Time.time;
                if (!fresh || !(who as Component)) continue;
                s.hit = Time.time;
                Shoves++;
                var feet = frame.InverseTransformPoint(IcePondReach.Feet(who)) - T.RailPoint(i, 0f);
                Vector3 across = Vector3.Cross(Vector3.up, T.Dir(T.Rails[i]));
                CourseHitSound.Hit(who as Component, HitSaw, Rail(i, at + way * CartHalf, .7f) + frame.TransformDirection(across) * Mathf.Clamp(Vector3.Dot(feet, across), -CartSide, CartSide), 1f);
            }
            if (shoved.Count > 32) shoved.Clear();     // (pawns that are gone)
        }

        void OnHeard(int kind, Vector3 at, float strength)
        {
            if (!ready) return;
            if (kind == HitSaw) Play("IpSawShove", at, 5f, 26f, Mathf.Lerp(.6f, 1f, strength));
            else if (kind == HitSnow) Play("IpSnowKnock", at, 7f, 26f, Mathf.Lerp(.6f, 1f, strength));      // C31
            else if (kind == HitWave) Play("IpWaveHit", at, 7f, 26f, Mathf.Lerp(.6f, 1f, strength));        // C40
            else if (kind == HitSlide) Play("IpSlideCatch", at, 7f, 30f, Mathf.Lerp(.6f, 1f, strength));    // C55
        }

        // C13
        void Walkers(double now)
        {
            if (Time.time >= walkAt)
            {
                walkAt = Time.time + LookEvery;
                foreach (var w in walks.Values) w.seen = false;
                for (int i = 0; i < T.Rails.Length; i++)
                {
                    var turn = frame.rotation * Quaternion.LookRotation(T.Dir(T.Rails[i]), Vector3.up);
                    foreach (var one in IcePondReach.Drivers(Rail(i, T.RailLen * .5f, .6f), new Vector3(T.Strip * .5f + 1f, .8f, T.RailLen * .5f), turn))
                    {
                        if (!walks.TryGetValue(one, out var w)) walks[one] = w = new Walk { was = IcePondReach.Feet(one), at = Time.time, left = Random.Range(.3f, 1.1f) };
                        w.seen = true;
                    }
                }
                left.Clear();
                foreach (var kv in walks) if (!kv.Value.seen) left.Add(kv.Key);
                foreach (var g in left) walks.Remove(g);
            }
            foreach (var kv in walks)
            {
                // how far it got since the last look, not each frame's shaking (one standing would add up to a walk)
                float since = Time.time - kv.Value.at;
                if (kv.Key as Component == null || since < WalkLook) continue;
                kv.Value.at = Time.time;
                var feet = IcePondReach.Feet(kv.Key);
                float went = new Vector2(feet.x - kv.Value.was.x, feet.z - kv.Value.was.z).magnitude;
                kv.Value.was = feet;
                if (went > 30f * since || went < Walking * since || !OnShut(now, feet)) continue;
                kv.Value.left -= went;
                if (kv.Value.left > 0f) continue;
                kv.Value.left = Random.Range(1f, 2.2f);
                Play(Take("IpStripTick", 3), feet, 5f, 10f, Random.Range(.7f, 1f), Random.Range(.9f, 1.1f));
            }
        }

        // Feet on a piece of a strip that lies shut?
        bool OnShut(double now, Vector3 feet)
        {
            var p = frame.InverseTransformPoint(feet);
            if (p.y < -.3f || p.y > .3f) return false;
            for (int i = 0; i < T.Rails.Length; i++)
            {
                Vector3 way = T.Dir(T.Rails[i]), off = p - T.RailPoint(i, 0f);
                float s = Vector3.Dot(off, way), side = Vector3.Dot(off, Vector3.Cross(Vector3.up, way));
                if (s < 0f || s >= T.RailLen || Mathf.Abs(side) > T.Strip * .5f) continue;
                return T.StripOpen(now, i, Piece((int)(s * T.StripSegments / T.RailLen))) <= 0f;
            }
            return false;
        }

        // D2 with the pool's own splash, D3 after it.
        void OnSplash(ICharacterDriver who, Vector3 at, Vector3 velocity)
        {
            if (!ready) return;
            Play(Take("IpIceClink", 3), at, 5f, 16f, 1f, Random.Range(.92f, 1.06f));
            afloat.Add((Time.time + FloatAfter, who, at));
        }

        void Afloat()
        {
            for (int i = afloat.Count - 1; i >= 0; i--)
            {
                var one = afloat[i];
                if (Time.time < one.at) continue;
                afloat.RemoveAt(i);
                if (one.who as Component == null) continue;
                // still in the water there (not thrown out of it, not taken back yet)
                var feet = IcePondReach.Feet(one.who);
                if (frame.InverseTransformPoint(feet).y > T.WaterY || (new Vector2(feet.x - one.spot.x, feet.z - one.spot.z)).sqrMagnitude > 16f) continue;
                Play(Take("IpWaterFloat", 2), new Vector3(feet.x, one.spot.y, feet.z), 5f, 14f, 1f, Random.Range(.96f, 1.08f));
            }
        }
    }
}
