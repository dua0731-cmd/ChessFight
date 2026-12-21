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
        AnimationClip[] crabClips;

        // the crab FBX's own clips (AN_Crab_*, its takes)
        AnimationClip[] CrabClips => crabClips ??= Resources.LoadAll<AnimationClip>(AnimalFolder + "Crab");
    }

    // A beach crab's clips (R1121, 12-21 night: baked by the crab's rigging session from its Blender tests -
    // ArtSource/PawnRush/RoyalMenagerieModels/animals/crab/NOTES.md, 'Unity 클립'), sampled, never played. Crab k walks
    // AN_Crab_Walk<k> at the shared clock's time in its 10 s file cycle (frame 0 = setting out; BeachCrab carries it), and
    // its gestures - feeding, looking round, a claw at a neighbour - come from a hash of (crab, cycle, slot), so every PC
    // sees the same crab do the same thing at the same moment. Its threat display and its pinch follow the pawns this PC
    // sees (no bytes online): both claws or the near one up when a pawn comes within 2 m of the point 1.25 m before it,
    // down when it goes, and the pinch with the throw toward the pond when one is in the box BeachCrab judges with. The
    // gestures ride a layer masked to the claws, eyestalks and mouth parts over the walk, crossfaded in 0.1 s; a pinch
    // cuts a display, a display cuts a hashed gesture.
    [DefaultExecutionOrder(1090)]
    public sealed class CrabMotion : MonoBehaviour
    {
        // NOTES.md 'Unity 클립': a slot's chance of a gesture, the gestures' weights, the two slots of a cycle (s into it:
        // walking out, walking back)
        const int Crabs = 4;
        const double PAct = .40, BothShare = .79;
        static readonly (string name, double w)[] Acts = { ("feed", .45), ("look", .35), ("spar", .20) };
        static readonly (double lo, double hi)[] Slots = { (.3, 2.0), (5.3, 7.0) };
        static readonly HashSet<string> Masked = new HashSet<string>
        {
            "claw_merus_l", "claw_propodus_l", "claw_dactyl_l", "claw_merus_r", "claw_propodus_r", "claw_dactyl_r",
            "eyestalk_l", "eyestalk_r", "mouth_l", "mouth_r",
        };
        // the crossfade; the display's point before the crab (its pinch box's front), in and out (a little apart, so a
        // pawn on the line does not flicker the claws); how far round from straight back a throw is still 'Back'
        const float Fade = .1f, DisplayAhead = 1.25f, DisplayIn = 2f, DisplayOut = 2.25f, ThrowSplit = 30f;

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it

        enum Show { None, Up, Down }

        BeachCrab crab;
        Transform model, leg;
        Quaternion legRest;
        Renderer[] drawn = Array.Empty<Renderer>();
        readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();

        PlayableGraph graph;
        AnimationLayerMixerPlayable layers;
        AnimationMixerPlayable gestures;
        AnimationClipPlayable walk;
        readonly List<AnimationClipPlayable> gestureClips = new List<AnimationClipPlayable>();
        readonly Dictionary<string, int> inputOf = new Dictionary<string, int>();

        // the gestures of the cycle `cachedN`: clip and start (clock time) per slot
        int cachedN = int.MinValue;
        readonly string[] slotClip = new string[2];
        readonly double[] slotAt = new double[2];

        // what this PC's pawns set off
        Show show;
        string showSide;
        double showAt, pinchAt = double.NegativeInfinity;
        string pinchClip;
        readonly Dictionary<ILaunchable, double> pinchedAt = new Dictionary<ILaunchable, double>();

        // the layer's crossfade: what plays now and what it came from (inputs, -1 none), started at (clock), switched at (real)
        int curIn = -1, prevIn = -1;
        double curAt, prevAt;
        float switchedAt;

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public float LegSwing { get; private set; }   // the most a walking leg has turned from its rest (degrees)
        public string Now => curIn >= 0 ? gestureClips[curIn].GetAnimationClip().name : "walk";

        public void Configure(BeachCrab c, Transform m, AnimationClip[] all)
        {
            crab = c;
            model = m;
            foreach (var clip in all)
            {
                if (clip == null) continue;
                string name = clip.name;
                int bar = name.LastIndexOf('|');
                if (bar >= 0) name = name.Substring(bar + 1);
                if (name.StartsWith("AN_Crab_", StringComparison.Ordinal)) clips[name] = clip;
            }
            drawn = m.GetComponentsInChildren<Renderer>(true);
            foreach (var t in m.GetComponentsInChildren<Transform>(true))
                if (t.name == "leg2_merus_l") { leg = t; legRest = t.localRotation; break; }
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        void LateUpdate()
        {
            if (crab == null || model == null || clips.Count == 0) return;
            double t = crab.Clock;
            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen)
            {
                show = Show.None;
                return;
            }
            if (!graph.IsValid() && !Build()) return;
            Sense(t);
            Want(t, out string want, out double wantAt);
            int wantIn = want != null && inputOf.TryGetValue(want, out int w) ? w : -1;
            if (wantIn != curIn || wantIn >= 0 && wantAt != curAt)
            {
                prevIn = curIn == wantIn ? -1 : curIn;   // the same clip again starts over without a blend
                prevAt = curAt;
                curIn = wantIn;
                curAt = wantAt;
                switchedAt = Time.time;
            }
            float a = Mathf.Clamp01((Time.time - switchedAt) / Fade);

            float walkLen = walk.GetAnimationClip().length;
            walk.SetTime(Math.Min(T.Mod(t, T.CrabCycle), walkLen));
            for (int i = 0; i < gestureClips.Count; i++) gestures.SetInputWeight(i, 0f);
            float layer;
            if (curIn >= 0 && prevIn >= 0)
            {
                gestures.SetInputWeight(prevIn, 1f - a);
                gestures.SetInputWeight(curIn, a);
                layer = 1f;
            }
            else if (curIn >= 0)
            {
                gestures.SetInputWeight(curIn, 1f);
                layer = a;
            }
            else if (prevIn >= 0 && a < 1f)
            {
                gestures.SetInputWeight(prevIn, 1f);
                layer = 1f - a;
            }
            else layer = 0f;
            if (curIn >= 0) gestureClips[curIn].SetTime(Held(curIn, t - curAt));
            if (prevIn >= 0) gestureClips[prevIn].SetTime(Held(prevIn, t - prevAt));
            layers.SetInputWeight(1, layer);
            graph.Evaluate(0f);
            Live = true;
            if (leg != null) LegSwing = Mathf.Max(LegSwing, Quaternion.Angle(legRest, leg.localRotation));
        }

        double Held(int input, double s) => Math.Max(0.0, Math.Min(s, gestureClips[input].GetAnimationClip().length));

        float Length(string clip) => clip != null && clips.TryGetValue(clip, out var c) ? c.length : 0f;

        bool Build()
        {
            if (!clips.TryGetValue("AN_Crab_Walk" + ((crab.Index % Crabs + Crabs) % Crabs), out var walkClip)) return false;
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            graph = PlayableGraph.Create("RM crab " + crab.Index);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "crab", animator);
            layers = AnimationLayerMixerPlayable.Create(graph, 2);
            walk = AnimationClipPlayable.Create(graph, walkClip);
            walk.SetApplyFootIK(false);
            graph.Connect(walk, 0, layers, 0);
            layers.SetInputWeight(0, 1f);
            var names = new List<string>();
            foreach (var name in clips.Keys) if (!name.StartsWith("AN_Crab_Walk", StringComparison.Ordinal)) names.Add(name);
            names.Sort(StringComparer.Ordinal);
            gestures = AnimationMixerPlayable.Create(graph, names.Count);
            for (int i = 0; i < names.Count; i++)
            {
                var p = AnimationClipPlayable.Create(graph, clips[names[i]]);
                p.SetApplyFootIK(false);
                graph.Connect(p, 0, gestures, i);
                gestures.SetInputWeight(i, 0f);
                gestureClips.Add(p);
                inputOf[names[i]] = i;
            }
            graph.Connect(gestures, 0, layers, 1);
            layers.SetInputWeight(1, 0f);
            layers.SetLayerMaskFromAvatarMask(1, Mask());
            output.SetSourcePlayable(layers);
            graph.Play();
            return true;
        }

        // every transform of the model, on only for the claws, the eyestalks and the mouth parts (the clips key every
        // bone: unmasked, a gesture would hold the legs at rest)
        AvatarMask Mask()
        {
            var all = model.GetComponentsInChildren<Transform>(true);
            var mask = new AvatarMask { transformCount = all.Length };
            for (int i = 0; i < all.Length; i++)
            {
                mask.SetTransformPath(i, PathOf(all[i]));
                mask.SetTransformActive(i, Masked.Contains(all[i].name));
            }
            return mask;
        }

        string PathOf(Transform t)
        {
            if (t == model) return "";
            string path = t.name;
            for (var p = t.parent; p != null && p != model; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        // the pawns this PC sees: one in the pinch box sets off a pinch (once in PinchAgain each, as BeachCrab throws), one
        // near the box's front raises the claws until none is
        void Sense(double t)
        {
            var frame = crab.transform;
            bool pinching = t - pinchAt < Length(pinchClip);
            crab.PinchBox(out var centre, out var half);
            foreach (var one in MenagerieReach.Launchables(centre, half, frame.rotation))
            {
                if (pinchedAt.TryGetValue(one, out double at) && t - at < T.PinchAgain) continue;
                pinchedAt[one] = t;
                if (pinching && t - pinchAt < .6) continue;            // still closing on the last one
                Vector3 p = frame.InverseTransformPoint(one.LaunchFrom);
                Vector3 q = frame.InverseTransformPoint(crab.ThrowTo);
                float toward = Mathf.Atan2(q.z, -q.x) * Mathf.Rad2Deg;   // from straight back, toward its left (+z)
                string dir = Mathf.Abs(toward) <= ThrowSplit ? "Back" : toward > 0f ? "Left" : "Right";
                pinchClip = "AN_Crab_Pinch_" + (p.z > 0f ? "L" : "R") + "_" + dir;
                pinchAt = t;
                pinching = true;
                show = Show.None;
            }
            if (pinching) return;
            float nearest = float.MaxValue, side = 0f;
            Vector3 front = frame.TransformPoint(new Vector3(DisplayAhead, T.CrabH * .5f, 0f));
            foreach (var one in MenagerieReach.Launchables(front, new Vector3(DisplayOut, 1.6f, DisplayOut), frame.rotation))
            {
                Vector3 p = frame.InverseTransformPoint(one.LaunchFrom);
                float d = new Vector2(p.x - DisplayAhead, p.z).magnitude;
                if (d < nearest) { nearest = d; side = p.z; }
            }
            if (show != Show.Up && nearest <= DisplayIn)
            {
                int n = (int)Math.Floor(t / T.CrabCycle);
                showSide = MixHash(crab.Index, n, 6) >= BothShare ? "Both" : side > 0f ? "L" : "R";
                show = Show.Up;
                showAt = t;
            }
            else if (show == Show.Up && nearest > DisplayOut)
            {
                show = Show.Down;
                showAt = t;
            }
            else if (show == Show.Down && t - showAt >= Length("AN_Crab_Display_" + showSide + "_Down")) show = Show.None;
        }

        // what the gesture layer plays now and since when (clock time), or null
        void Want(double t, out string clip, out double at)
        {
            if (t - pinchAt < Length(pinchClip)) { clip = pinchClip; at = pinchAt; return; }
            if (show == Show.Up) { clip = "AN_Crab_Display_" + showSide + "_Up"; at = showAt; return; }
            if (show == Show.Down) { clip = "AN_Crab_Display_" + showSide + "_Down"; at = showAt; return; }
            int n = (int)Math.Floor(t / T.CrabCycle);
            if (n != cachedN)
            {
                cachedN = n;
                for (int s = 0; s < Slots.Length; s++)
                {
                    slotClip[s] = Pick(crab.Index, n, s, out double start);
                    slotAt[s] = n * (double)T.CrabCycle + start;
                }
            }
            for (int s = 0; s < Slots.Length; s++)
                if (slotClip[s] != null && t >= slotAt[s] && t < slotAt[s] + Length(slotClip[s]))
                {
                    clip = slotClip[s];
                    at = slotAt[s];
                    return;
                }
            clip = null;
            at = 0.0;
        }

        // ---- the gestures' hash, as rm_anim_crab_acts.py has it (NOTES.md 'Unity 클립': the same numbers on every PC)

        // FNV-1a over each int's 4 little-endian bytes, then murmur3's fmix32; in [0, 1)
        static double MixHash(int a, int b, int c) => Finish(Bytes(Bytes(Bytes(2166136261u, a), b), c));

        static double MixHash(int a, int b, int c, int d) => Finish(Bytes(Bytes(Bytes(Bytes(2166136261u, a), b), c), d));

        static uint Bytes(uint h, int x)
        {
            unchecked
            {
                for (int i = 0; i < 4; i++)
                {
                    h ^= (uint)((x >> (8 * i)) & 0xFF);
                    h *= 16777619u;
                }
                return h;
            }
        }

        static double Finish(uint h)
        {
            unchecked
            {
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (h >> 8) / 16777216.0;
            }
        }

        static string BasePick(int crab, int n, int slot)
        {
            if (MixHash(crab, n, slot, 1) >= PAct) return null;
            double u = MixHash(crab, n, slot, 2), acc = 0.0;
            foreach (var a in Acts)
            {
                acc += a.w;
                if (u < acc) return a.name;
            }
            return Acts[Acts.Length - 1].name;
        }

        static string PickName(int crab, int n, int slot, int depth = 6)
        {
            string name = BasePick(crab, n, slot);
            if (name == null) return null;
            // a chorus: all four gesture in this slot -> all four do crab 0's
            bool all = true;
            for (int k = 0; k < Crabs; k++)
                if (BasePick(k, n, slot) == null) { all = false; break; }
            if (all) return BasePick(0, n, slot);
            // never its own gesture of the slot before: then one of the other two, by their weights
            int pn = slot > 0 ? n : n - 1, ps = slot > 0 ? slot - 1 : Slots.Length - 1;
            if (depth > 0 && PickName(crab, pn, ps, depth - 1) == name)
            {
                double sum = 0.0;
                foreach (var a in Acts) if (a.name != name) sum += a.w;
                double u = MixHash(crab, n, slot, 5) * sum, acc = 0.0;
                string last = null;
                foreach (var a in Acts)
                    if (a.name != name)
                    {
                        acc += a.w;
                        last = a.name;
                        if (u < acc) return a.name;
                    }
                return last;
            }
            return name;
        }

        // the crab's gesture in slot `slot` of cycle n: its clip and start (s into the cycle), or null
        static string Pick(int crab, int n, int slot, out double start)
        {
            start = 0.0;
            string name = PickName(crab, n, slot);
            if (name == null) return null;
            var (lo, hi) = Slots[slot];
            start = lo + (hi - lo) * MixHash(crab, n, slot, 3);
            switch (name)
            {
                case "feed": return MixHash(crab, n, slot, 4) < .5 ? "AN_Crab_Feed_L" : "AN_Crab_Feed_R";
                case "look": return "AN_Crab_Look";
                default:
                {
                    // a claw at a neighbour: crab k's left is crab k + 1
                    string side = crab == 0 ? "L" : crab == Crabs - 1 ? "R" : MixHash(crab, n, slot, 4) < .5 ? "L" : "R";
                    // two neighbours both sparring face each other and start together: pairs 0-1 and 2-3 first, then 1-2
                    bool taken0 = false, taken1 = false, taken2 = false, taken3 = false;
                    foreach (var (a, b) in new[] { (0, 1), (2, 3), (1, 2) })
                    {
                        bool ta = a == 0 ? taken0 : a == 1 ? taken1 : a == 2 ? taken2 : taken3;
                        bool tb = b == 0 ? taken0 : b == 1 ? taken1 : b == 2 ? taken2 : taken3;
                        if (ta || tb || PickName(a, n, slot) != "spar" || PickName(b, n, slot) != "spar") continue;
                        foreach (int k in new[] { a, b })
                            switch (k) { case 0: taken0 = true; break; case 1: taken1 = true; break; case 2: taken2 = true; break; default: taken3 = true; break; }
                        if (crab == a || crab == b)
                        {
                            side = crab == a ? "L" : "R";
                            start = lo + (hi - lo) * MixHash(a, n, slot, 3);
                        }
                    }
                    return "AN_Crab_Spar_" + side;
                }
            }
        }
    }
}
