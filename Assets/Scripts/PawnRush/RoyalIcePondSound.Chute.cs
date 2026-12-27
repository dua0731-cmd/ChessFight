using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalIcePondBuilder;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // R1120 12-27, sign 1: the sled hill's chute, which the players go down themselves (the list's C1 - C3).
    //   C1  whoever goes down it faster than Slow shaves its snow: one loop a slider, on them, louder and higher the faster -
    //       from the same speed as the snow thrown up from their feet (RoyalIcePondWorks.Feet). The four nearest the ear only,
    //       each softer than the one before, so a crowd at the start is no wall of noise.
    //   C2  the snow sprayed out ahead as they shoot off its foot onto the ice.
    //   C3  the loose snow trickling on down for a moment behind them.
    // Speeds are measured from where each pawn is drawn, so a client's kinematic pawns sound as the host's do.
    public sealed partial class RoyalIcePondSound
    {
        const float Slow = 2.6f, Fast = 4.6f;      // m/s: where C1 starts, where it is loudest (running down it 3.7, sprinting 4.6)
        const float LookEvery = .15f, Reach = 3f;  // who is by the chute is looked for this often, this far round it
        const float SlideNear = 9f, SlideFar = 20f;   // full to the camera's place behind its own pawn
        const int Slides = 4;
        static readonly float[] SlideShare = { 1f, .7f, .5f, .4f };
        const float SprayRest = .12f, TrickleAfter = .5f, TrickleRest = 1f;
        static readonly float[] TrickleAt = { .3f, .72f };   // shares of the chute's length

        sealed class Sledder
        {
            public Vector3 was;            // its feet, chute's own frame (x across, y off its face, z down it)
            public float speed, onAt = -9f, sprayAt = -9f, away;
            public bool on, seen;
            public ICharacterDriver who;
        }

        readonly Dictionary<ICharacterDriver, Sledder> sledders = new Dictionary<ICharacterDriver, Sledder>();
        readonly List<ICharacterDriver> left = new List<ICharacterDriver>();
        readonly List<Sledder> sliding = new List<Sledder>();
        readonly List<(float at, Vector3 spot)> trickles = new List<(float, Vector3)>();
        readonly AudioSource[] slides = new AudioSource[Slides];
        readonly Sledder[] ridden = new Sledder[Slides];
        readonly float[] slideGain = new float[Slides], trickleFrom = new float[2];
        Vector3 chuteWay, chuteSide, chuteUp;
        float chuteLength, lookAt, sprayFrom;

        // For the check: how many slides sound, and how loud the loudest is (0 .. 1).
        public int Sliding { get { int n = 0; foreach (float g in slideGain) if (g > .02f) n++; return n; } }
        public float SlideLoud => Mathf.Max(slideGain);
        public float SlidePitch => slides[0] == null ? 0f : slides[0].pitch;

        void FindChute()
        {
            Vector3 down = T.ChuteFoot - T.Gate;
            chuteLength = down.magnitude;
            chuteWay = down / chuteLength;
            chuteSide = new Vector3(chuteWay.z, 0f, -chuteWay.x).normalized;
            chuteUp = Vector3.Cross(chuteWay, chuteSide);
            var clip = Clip("IpChuteSlide");
            for (int i = 0; i < Slides && clip != null; i++)
            {
                var go = new GameObject("Ice pond chute slide " + (i + 1));
                go.transform.SetParent(transform, false);
                go.transform.position = frame.TransformPoint(T.ChuteFoot);
                slides[i] = Source(go, SlideNear, SlideFar);
                slides[i].clip = clip;
                slides[i].loop = true;
            }
        }

        // A world spot in the chute's own frame.
        Vector3 OnChute(Vector3 world)
        {
            Vector3 p = frame.InverseTransformPoint(world) - T.Gate;
            return new Vector3(Vector3.Dot(p, chuteSide), Vector3.Dot(p, chuteUp), Vector3.Dot(p, chuteWay));
        }

        Vector3 ChuteSpot(float down) => frame.TransformPoint(T.Gate + chuteWay * down);

        void LookForSledders()
        {
            foreach (var s in sledders.Values) s.seen = false;
            var middle = frame.TransformPoint(T.Gate + chuteWay * (chuteLength * .5f) + chuteUp * .8f);
            var turn = frame.rotation * Quaternion.LookRotation(chuteWay, chuteUp);
            foreach (var one in IcePondReach.Drivers(middle, new Vector3(B.ChuteHalf + 1f, 2.2f, chuteLength * .5f + Reach), turn))
            {
                if (!sledders.TryGetValue(one, out var s)) sledders[one] = s = new Sledder { who = one, was = OnChute(IcePondReach.Feet(one)) };
                s.seen = true;
            }
            left.Clear();
            foreach (var kv in sledders) if (!kv.Value.seen) left.Add(kv.Key);
            foreach (var g in left) sledders.Remove(g);
        }

        void Sledders(float dt)
        {
            if (Time.time >= lookAt) { lookAt = Time.time + LookEvery; LookForSledders(); }
            sliding.Clear();
            foreach (var s in sledders.Values)
            {
                s.on = false;
                if (s.who as Component == null) continue;
                var world = IcePondReach.Feet(s.who);
                var at = OnChute(world);
                var was = s.was;
                s.was = at;
                float v = (at - was).magnitude / dt;
                if (v > 30f) { s.speed = 0f; s.onAt = -9f; continue; }   // put back at a checkpoint, not a motion
                s.speed = Mathf.Lerp(s.speed, v, 1f - Mathf.Exp(-14f * dt));
                bool over = Mathf.Abs(at.x) < B.ChuteHalf + .3f;
                // feet on its face, or lying on it (their "feet" are then under it: hips less a standing height)
                s.on = over && at.z > 0f && at.z < chuteLength && at.y > -1f && at.y < .35f;
                if (s.on) s.onAt = Time.time;
                float work = Work(s.speed);
                if (over && was.z < chuteLength && at.z >= chuteLength && work > 0f && Time.time - s.onAt < .3f && Time.time - s.sprayAt > 1f && Time.time >= sprayFrom)
                {
                    s.sprayAt = Time.time;
                    sprayFrom = Time.time + SprayRest;
                    Play(Take("IpChuteSpray", 2), ChuteSpot(chuteLength) + frame.TransformVector(chuteSide) * at.x, 2f, 18f, Mathf.Lerp(.5f, 1f, work), Random.Range(.94f, 1.06f));
                }
                if (!s.on || work <= 0f) continue;
                for (int i = 0; i < TrickleAt.Length; i++)
                {
                    float mark = chuteLength * TrickleAt[i];
                    if (was.z >= mark || at.z < mark || Time.time < trickleFrom[i]) continue;
                    trickleFrom[i] = Time.time + TrickleRest;
                    trickles.Add((Time.time + TrickleAfter, ChuteSpot(mark) + frame.TransformVector(chuteSide) * at.x));
                }
                s.away = (SectionSoundGate.EarOr(world) - world).sqrMagnitude;
                sliding.Add(s);
            }
            for (int i = trickles.Count - 1; i >= 0; i--)
            {
                if (Time.time < trickles[i].at) continue;
                Play(Take("IpChuteTrickle", 2), trickles[i].spot, 2f, 10f, 1f, Random.Range(.92f, 1.08f));
                trickles.RemoveAt(i);
            }
            Slidings(dt);
        }

        static float Work(float speed) => Mathf.Clamp01((speed - Slow) / (Fast - Slow));

        // Each of the nearest sliders keeps the loop it has; a loop let go fades out where it was, then serves another.
        void Slidings(float dt)
        {
            sliding.Sort((a, b) => a.away.CompareTo(b.away));
            for (int rank = 0; rank < sliding.Count && rank < Slides; rank++)
            {
                var s = sliding[rank];
                int has = System.Array.IndexOf(ridden, s);
                for (int i = 0; i < Slides && has < 0; i++)
                    if (slides[i] != null && slideGain[i] <= .001f && (ridden[i] == null || sliding.IndexOf(ridden[i]) < 0))
                    {
                        has = i;
                        ridden[i] = s;
                        slides[i].time = Random.Range(0f, slides[i].clip.length * .95f);   // never two in step
                        slides[i].Play();
                    }
            }
            for (int i = 0; i < Slides; i++)
            {
                var a = slides[i];
                if (a == null || ridden[i] == null) continue;
                var s = ridden[i];
                int rank = sliding.IndexOf(s);
                bool live = rank >= 0 && rank < Slides;
                float work = live ? Work(s.speed) : 0f, want = live ? Mathf.Lerp(.35f, 1f, work) * SlideShare[rank] : 0f;
                slideGain[i] = Mathf.MoveTowards(slideGain[i], want, dt * (want > slideGain[i] ? 6f : 5f));
                if (live)
                {
                    a.transform.position = IcePondReach.Feet(s.who);
                    a.pitch = Mathf.MoveTowards(a.pitch, Mathf.Lerp(.9f, 1.14f, work), dt * 1.5f);
                }
                a.volume = VolumeOf("IpChuteSlide") * slideGain[i];
                if (live || slideGain[i] > 0f) continue;
                a.Stop();
                a.pitch = .9f;
                ridden[i] = null;
            }
        }
    }
}
