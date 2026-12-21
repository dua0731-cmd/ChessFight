using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalMenagerieDressing
    {
        AnimationClip[] elephantClips;

        // the elephant FBX's own clips (AN_Elephant_Idle, AN_Elephant_Hunt: its takes)
        AnimationClip[] ElephantClips => elephantClips ??= Resources.LoadAll<AnimationClip>(AnimalFolder + "Elephant");
    }

    // An elephant's stance and hunt (R1121, 12-22: baked from its Blender test - ArtSource/PawnRush/RoyalMenagerieModels/
    // animals/elephant/NOTES.md 'Unity에 넣음'), sampled, never played. HuntingElephant carries it (its spot, its turn) and
    // judges every grab as before; this only draws it. Out of a hunt it holds AN_Elephant_Idle on its clock (12 s: breathing,
    // the weight shifting, the ears fanning, the trunk swaying), each elephant at its own place in it (a fixed hash). When
    // its Track begins it plays AN_Elephant_Hunt from that moment: the device's own beats (Track 1 s, Lock 0.55 s, Recover
    // 1.5 s with the lift in its first 0.55 s) - ears out, head up, two steps in place, the reach, the lift, a toss and a
    // trumpet. The trunk is not in the clip from the reach to the toss: it is fitted to a path each frame (the Blender test's
    // '길 따라 맞추기', rm_motion_elephant.coil_path / fit_path) - from its root down to the ring and round whoever stands
    // in it (90 deg as the lock closes), winding tighter round them as they go up (260 deg at the top of the lift, the lift
    // point the device throws them to), then pulled off as they are tossed (the coil unwinding as u^2), then the clip's
    // trunk again. Out of the trunk's reach it stretches up to 1.2 x and stops short (Miss). The wall elephant (no device)
    // holds the idle on the shared clock.
    [DefaultExecutionOrder(1090)]
    public sealed class ElephantMotion : MonoBehaviour
    {
        const string IdleClip = "AN_Elephant_Idle", HuntClip = "AN_Elephant_Hunt";
        const float IntoHunt = .25f, BackToIdle = .4f;
        // the coil (rm_motion_elephant.py): the waist of whoever is caught above the ring, the coil's middle radius, the
        // wraps at the grab and at the top of the lift, the most the trunk stretches, the pull and the settling back (s)
        const float Waist = .65f, CoilR = .27f, CoilGrab = 90f, CoilFull = 260f, MaxStretch = 1.2f, PullT = .35f, SettleT = .25f;
        const float TipOverTrunk10 = .319f / .167f;   // the tip bone's length over trunk_10's (Elephant_rig: no child to measure)
        const int Arc = 48;

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it

        HuntingElephant elephant;
        int seed;
        Transform model;
        Renderer[] drawn = Array.Empty<Renderer>();
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        Transform[] bones = Array.Empty<Transform>();
        Quaternion[] rest = Array.Empty<Quaternion>();
        readonly Transform[] trunk = new Transform[11];
        readonly Quaternion[] clipTurn = new Quaternion[11], pathTurn = new Quaternion[11];
        readonly Vector3[] clipPlace = new Vector3[11];
        Vector3 tipAxis;                       // the tip's length axis in its own frame (trunk_10's, the same bone axes)

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable idle, hunt;

        // the hunt in hand: when its Track began (its clock), the hunt clip's weight as it began (a hunt straight after one)
        double huntAt = double.NaN, lastAt = double.NaN;
        float carry;

        readonly List<Vector3> path = new List<Vector3>(256), approach = new List<Vector3>(Arc + 1);

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public bool Wall => elephant == null;
        public int Hunts { get; private set; }
        public int Fits { get; private set; }        // frames the trunk was fitted to the coil's path
        public float Coil { get; private set; }      // the most it has wound (degrees)
        public float Miss { get; private set; }      // the most the trunk fell short of the coil's start (m), stretched
        public float Stretched { get; private set; } // the most it stretched
        public float Swing { get; private set; }     // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public string Now { get; private set; } = "-";

        public void Configure(HuntingElephant e, Transform m, AnimationClip[] all, int wallSeed = 0)
        {
            elephant = e;
            seed = e != null ? e.Index : 100 + wallSeed;
            model = m;
            clips = RoyalMenagerieDressing.ClipsNamed(all, "AN_Elephant_");
            drawn = m.GetComponentsInChildren<Renderer>(true);
            var byName = new Dictionary<string, Transform>();
            foreach (var t in m.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            for (int i = 0; i < 11; i++) byName.TryGetValue(i < 10 ? "trunk_" + (i + 1).ToString("00") : "trunk_tip", out trunk[i]);
            if (trunk[10] != null) tipAxis = trunk[10].localPosition.normalized;
            var restOf = MenagerieRest.Local(MenagerieRest.Full(m));
            bones = new Transform[restOf.Count];
            rest = new Quaternion[restOf.Count];
            int at = 0;
            foreach (var kv in restOf) { bones[at] = kv.Key; rest[at] = kv.Value; at++; }
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        void LateUpdate()
        {
            if (model == null || !clips.ContainsKey(IdleClip) || !clips.ContainsKey(HuntClip)) return;
            double t = elephant != null ? elephant.Clock : ObstacleClock.Now;
            float huntLength = clips[HuntClip].length;
            // a new hunt: its Track has begun (if the last one still shows, it goes on from its weight now)
            if (elephant != null && elephant.Doing == HuntingElephant.Does.Track && elephant.Since != huntAt)
            {
                carry = double.IsNaN(huntAt) ? 0f : HuntWeight(elephant.Since - huntAt, huntLength, carry);
                lastAt = huntAt;
                huntAt = elephant.Since;
                Hunts++;
            }
            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen) return;
            if (!graph.IsValid() && !Build()) return;

            float idleLength = clips[IdleClip].length;
            // its place in the idle: its clock plus its own offset (a hash), wound in double and then float (PITFALLS 158)
            float idleAt = (float)T.Mod(t + MenagerieHash.Hash01(seed, 7) * idleLength, idleLength);
            double h = double.IsNaN(huntAt) ? double.PositiveInfinity : t - huntAt;
            float w = double.IsInfinity(h) ? 0f : HuntWeight(h, huntLength, carry);
            idle.SetTime(idleAt);
            hunt.SetTime(Math.Max(0.0, Math.Min(h, huntLength)));
            mixer.SetInputWeight(0, 1f - w);
            mixer.SetInputWeight(1, w);
            graph.Evaluate(0f);
            Now = w > .5f ? HuntClip + " at " + ((float)h).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s"
                          : IdleClip + " at " + idleAt.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
            if (elephant != null && !double.IsInfinity(h)) Wrap((float)h);
            Live = true;
            if (PoseUnseen)
                for (int i = 0; i < bones.Length; i++)
                {
                    float d = Quaternion.Angle(rest[i], bones[i].localRotation);
                    if (d > Swing) { Swing = d; SwingBone = bones[i].name; }
                }
        }

        // the hunt clip's weight `h` s after its Track began: in over IntoHunt (from `from`), out over BackToIdle at its end
        static float HuntWeight(double h, float length, float from)
        {
            if (h < 0.0) return 0f;
            if (h < length) return Mathf.Lerp(from, 1f, T.Ease((float)(h / IntoHunt)));
            return 1f - T.Ease((float)((h - length) / BackToIdle));
        }

        // The trunk round whoever is in the ring, `h` s after the Track began (the device's beats).
        void Wrap(float h)
        {
            float lockAt = T.TrackT, grabAt = T.TrackT + T.LockT, tossAt = grabAt + T.LiftT;
            if (h < lockAt || h >= tossAt + PullT + SettleT) return;
            for (int i = 0; i < 11; i++) if (trunk[i] == null) return;
            var frame = elephant.transform.parent;
            Vector3 ring = frame.TransformPoint(elephant.RingAt), up = frame.up;
            Vector3 home = frame.TransformPoint(T.ElephantSpot(elephant.Index));
            float k, theta, settle = 0f;
            Vector3 centre;
            bool search = true;   // the curve's bend found so the coil gets its share (the reach, the lift)
            if (h < grabAt)
            {
                // the reach: from the clip's trunk onto the path as the lock closes, the end hooking round (90 deg)
                k = Smoother((h - lockAt) / T.LockT);
                theta = CoilGrab * T.Ease((h - lockAt - .15f) / (T.LockT - .15f));
                centre = ring + up * Waist;
            }
            else if (h < tossAt)
            {
                // the lift: the coil's middle where the device throws them (up LiftH, a little toward the spot), winding tighter
                float u = h - grabAt;
                k = 1f;
                theta = Mathf.Lerp(CoilGrab, CoilFull, Smoother(u / T.LiftT));
                Vector3 toward = home - ring;
                toward -= Vector3.Dot(toward, up) * up;
                toward = toward.sqrMagnitude > 1e-6f ? toward.normalized : Vector3.zero;
                centre = ring + up * (Waist + T.LiftH * Mathf.Sin(Mathf.PI * .5f * u / T.LiftT)) + toward * .6f * u;
            }
            else
            {
                // the toss: the coil pulled off as u^2 (the test's top string), then back to the clip's trunk
                float u = Mathf.Clamp01((h - tossAt) / PullT);
                k = 1f;
                theta = CoilFull * (1f - u * u);
                Vector3 toward = home - ring;
                toward -= Vector3.Dot(toward, up) * up;
                toward = toward.sqrMagnitude > 1e-6f ? toward.normalized : Vector3.zero;
                centre = ring + up * (Waist + T.LiftH) + toward * .6f * T.LiftT;
                settle = T.Ease((h - tossAt - PullT) / SettleT);
                search = false;
            }
            for (int i = 0; i < 11; i++)
            {
                clipTurn[i] = trunk[i].localRotation;
                clipPlace[i] = trunk[i].localPosition;
            }
            float got = Fit(centre, up, theta, search ? (float?)null : 1f, k);
            for (int i = 0; i < 11; i++)
            {
                pathTurn[i] = trunk[i].localRotation;
                float toPath = k * (1f - settle);
                trunk[i].localRotation = Quaternion.Slerp(clipTurn[i], pathTurn[i], toPath);
                if (i > 0) trunk[i].localPosition = Vector3.Lerp(clipPlace[i], trunk[i].localPosition, toPath);
            }
            Fits++;
            Coil = Mathf.Max(Coil, got);
        }

        // The path (rm_motion_elephant.coil_path): from the trunk's root a curve down to the coil's start beside the waist,
        // round it CCW `theta` deg, then straight on; the trunk's bones turned onto it (fit_path). `bend` null: the curve's
        // bend found so the coil gets `theta` of the trunk; else that bend. Returns the wraps it got (degrees).
        float Fit(Vector3 centre, Vector3 up, float theta, float? bend, float k)
        {
            Vector3 root = trunk[0].position;
            float total = 0f;
            for (int i = 0; i < 10; i++) total += (trunk[i + 1].position - trunk[i].position).magnitude;
            float tip = (trunk[10].position - trunk[9].position).magnitude * TipOverTrunk10;
            total += tip;
            Vector3 away = root - centre;
            away -= Vector3.Dot(away, up) * up;
            if (away.sqrMagnitude < 1e-6f) return 0f;
            away.Normalize();
            Vector3 side = Vector3.Cross(up, away).normalized;
            Vector3 start = centre + side * CoilR;
            // stretched (up to MaxStretch, with the reach) when the coil's start is beyond the trunk at its own length
            float th = theta * Mathf.Deg2Rad, need = (start - root).magnitude + th * CoilR;
            float stretch = Mathf.Lerp(1f, Mathf.Clamp(need / total * 1.02f, 1f, MaxStretch), k);
            if (stretch > 1.0001f)
            {
                for (int i = 1; i < 11; i++) trunk[i].localPosition *= stretch;
                total *= stretch;
                tip *= stretch;
            }
            Stretched = Mathf.Max(Stretched, stretch);
            float coilLength = th * CoilR;
            float lo = .05f, hi = 4f;
            if (bend == null)
            {
                for (int n = 0; n < 30; n++)
                {
                    float mid = (lo + hi) * .5f;
                    if (Approach(root, start, away, up, mid) < total - coilLength) lo = mid;
                    else hi = mid;
                }
                Approach(root, start, away, up, (lo + hi) * .5f);
            }
            else Approach(root, start, away, up, bend.Value);
            float approachLength = Length(approach);
            float left = total - approachLength;
            if (left < coilLength) th = Mathf.Max(0f, left / CoilR);
            if (bend == null) Miss = Mathf.Max(Miss, Mathf.Max(0f, approachLength - total) * k);
            path.Clear();
            path.AddRange(approach);
            int steps = Mathf.Max(2, (int)(th * Mathf.Rad2Deg / 6f));
            for (int i = 1; i <= steps; i++)
            {
                float a = th * i / steps;
                path.Add(centre + (Mathf.Cos(a) * side - Mathf.Sin(a) * away) * CoilR + up * (.05f * a / (2f * Mathf.PI)));
            }
            Vector3 last = -Mathf.Sin(th) * side - Mathf.Cos(th) * away;
            path.Add(path[path.Count - 1] + last * Mathf.Max(.05f, total));
            // each bone turned (no twist) so its end lies on the path at its running length from the root
            float s = 0f;
            for (int i = 0; i < 11; i++)
            {
                Transform b = trunk[i];
                Vector3 head = b.position;
                Vector3 end = i < 10 ? trunk[i + 1].position : head + b.TransformDirection(tipAxis) * tip;
                s += i < 10 ? (end - head).magnitude : tip;
                Vector3 want = PointAt(path, s) - head, cur = end - head;
                if (want.sqrMagnitude < 1e-10f || cur.sqrMagnitude < 1e-10f) continue;
                b.rotation = Quaternion.FromToRotation(cur, want) * b.rotation;
            }
            return th * Mathf.Rad2Deg;
        }

        // The curve from the root to the coil's start (a cubic, its bend `b`), into `approach`; returns its length.
        float Approach(Vector3 root, Vector3 start, Vector3 away, Vector3 up, float b)
        {
            Vector3 p1 = root - up * (.75f * b) - away * (.15f * b), p2 = start + away * (.55f * b) + up * (.25f * b);
            approach.Clear();
            for (int i = 0; i <= Arc; i++)
            {
                float u = (float)i / Arc, a = 1f - u;
                approach.Add(root * (a * a * a) + p1 * (3f * a * a * u) + p2 * (3f * a * u * u) + start * (u * u * u));
            }
            return Length(approach);
        }

        static float Length(List<Vector3> pts)
        {
            float l = 0f;
            for (int i = 1; i < pts.Count; i++) l += (pts[i] - pts[i - 1]).magnitude;
            return l;
        }

        static Vector3 PointAt(List<Vector3> pts, float s)
        {
            float acc = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                float l = (pts[i] - pts[i - 1]).magnitude;
                if (acc + l >= s && l > 1e-9f) return Vector3.Lerp(pts[i - 1], pts[i], (s - acc) / l);
                acc += l;
            }
            Vector3 d = (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized;
            return pts[pts.Count - 1] + d * (s - acc);
        }

        static float Smoother(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * x * (x * (6f * x - 15f) + 10f);
        }

        bool Build()
        {
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            graph = PlayableGraph.Create("RM elephant " + seed);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "elephant", animator);
            mixer = AnimationMixerPlayable.Create(graph, 2);
            idle = AnimationClipPlayable.Create(graph, clips[IdleClip]);
            hunt = AnimationClipPlayable.Create(graph, clips[HuntClip]);
            foreach (var p in new[] { idle, hunt }) p.SetApplyFootIK(false);
            graph.Connect(idle, 0, mixer, 0);
            graph.Connect(hunt, 0, mixer, 1);
            mixer.SetInputWeight(0, 1f);
            mixer.SetInputWeight(1, 0f);
            output.SetSourcePlayable(mixer);
            graph.Play();
            return true;
        }
    }
}
