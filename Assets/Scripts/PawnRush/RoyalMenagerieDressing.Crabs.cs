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
    // sees the same crab do the same thing at the same moment. Its grip (12-22, '집게 판정') is BeachCrab's: the strike, the
    // lift, the toss or the miss it does now, from when it began, the body turned as it says (the model turns about the
    // crab's middle). Its threat display follows the pawns this PC sees (no bytes online): both claws or the near one up
    // when a pawn comes within 2 m of the point 1.25 m before it, down when it goes. The gestures ride a layer masked to
    // the claws, eyestalks and mouth parts over the walk, crossfaded in 0.1 s (a grip clip that carries on from the last
    // one - the strike's close into its lift or miss, the lift into the toss - without one); a grip cuts a display, a
    // display cuts a hashed gesture.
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
        // the crossfade; the display's point before the crab, in and out (a little apart, so a pawn on the line does not
        // flicker the claws)
        const float Fade = .1f, DisplayAhead = 1.25f, DisplayIn = 2f, DisplayOut = 2.25f;

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it
        // a check's pictures: its gesture clock moved on by this (s; 0 in the game, where nothing sets it)
        public static double CheckShift;
        public static bool CheckQuiet;   // a check's: no pawn sets anything off and its grip is not drawn (its own gestures only)

        enum Show { None, Up, Down }

        BeachCrab crab;
        Transform model, leg;
        Quaternion legRest, turnRest = Quaternion.identity;
        Vector3 placeRest;
        bool placed;
        Renderer[] drawn = Array.Empty<Renderer>();
        readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();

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
        double showAt;

        // the layer's crossfade: what plays now and what it came from (inputs, -1 none), started at (clock), switched at (real)
        int curIn = -1, prevIn = -1;
        double curAt, prevAt;
        float switchedAt;

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public float LegSwing { get; private set; }   // the most a walking leg has turned from its rest (degrees)
        public string Now => curIn >= 0 ? gestureClips[curIn].GetAnimationClip().name : "walk";
        // how far the model was moved and turned onto the device's frame (its claw shoulders onto CrabGrip's), m and deg
        public float SetOff { get; private set; }
        public float SetTurn { get; private set; }

        // the last pose: clock time, the grip clip drawn without a blend (null: none), s into it, the body's turn (deg) and
        // step (its crab's frame, m)
        public double PosedAt { get; private set; }
        public string PosedGrip { get; private set; }
        public double PosedGripAt { get; private set; }
        public float PosedYaw { get; private set; }
        public Vector3 PosedLunge { get; private set; }
        public float PosedRaise { get; private set; }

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
                if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            if (bones.TryGetValue("leg2_merus_l", out leg)) legRest = leg.localRotation;
            Place();
        }

        // The model onto the device's frame: its claw shoulders at rest (from the skin's bind poses; the FBX comes in
        // standing in its first take's first frame) where CrabGrip has them - the facing the dressing gave it from its
        // shoulders leaves it about 5 degrees off (they are not mirror images), and its strikes are judged in this frame.
        void Place()
        {
            var host = transform.parent;
            var skin = MenagerieRest.Full(model);
            if (host == null || skin == null) return;
            var rest = MenagerieRest.World(skin);
            Transform l = Bone("claw_merus_l"), r = Bone("claw_merus_r");
            if (l == null || r == null || !rest.TryGetValue(l, out var lm) || !rest.TryGetValue(r, out var rm)) return;
            Quaternion inv = Quaternion.Inverse(host.rotation);
            Vector3 la = inv * ((Vector3)lm.GetColumn(3) - host.position), ra = inv * ((Vector3)rm.GetColumn(3) - host.position);
            Vector3 have = la - ra, want = CrabGrip.ShoulderL - CrabGrip.ShoulderR;
            have.y = want.y = 0f;
            float turn = Vector3.SignedAngle(have, want, Vector3.up);
            var spin = Quaternion.AngleAxis(turn, Vector3.up);
            Vector3 mid = spin * ((la + ra) * .5f), wantMid = (CrabGrip.ShoulderL + CrabGrip.ShoulderR) * .5f;
            transform.localRotation = Quaternion.AngleAxis(turn, Vector3.up) * transform.localRotation;
            transform.position += host.rotation * (wantMid - mid);
            turnRest = transform.localRotation;
            placeRest = transform.localPosition;
            placed = true;
            SetTurn = turn;
            SetOff = (wantMid - mid).magnitude;
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        void LateUpdate()
        {
            if (crab == null || model == null || clips.Count == 0) return;
            double t = crab.Clock + CheckShift;
            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen)
            {
                show = Show.None;
                return;
            }
            if (!graph.IsValid() && !Build()) return;
            bool grip = !CheckQuiet && crab.Does != BeachCrab.Act.Walk;
            if (CheckQuiet || grip) show = Show.None;
            else Sense(t);
            Want(t, grip, out string want, out double wantAt);
            int wantIn = want != null && inputOf.TryGetValue(want, out int w) ? w : -1;
            if (wantIn != curIn || wantIn >= 0 && wantAt != curAt)
            {
                // a grip clip that carries on from the last (the close into the lift or the miss, the lift into the toss)
                // starts where that one stopped: no blend
                bool carriesOn = wantIn >= 0 && curIn >= 0 && CrabGrip.IsGrip(want) && !want.StartsWith("AN_Crab_Strike_", StringComparison.Ordinal)
                                 && CrabGrip.IsGrip(gestureClips[curIn].GetAnimationClip().name);
                prevIn = curIn == wantIn || carriesOn ? -1 : curIn;   // the same clip again starts over without a blend
                prevAt = curAt;
                curIn = wantIn;
                curAt = wantAt;
                switchedAt = carriesOn ? Time.time - Fade : Time.time;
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
            // the body's turn (its aim, the toss's way) about the crab's middle, and its step toward its aim
            float yaw = grip ? crab.YawAt(t) : 0f;
            Vector3 lunge = grip ? crab.LungeAt(t) : Vector3.zero;
            transform.localRotation = Quaternion.AngleAxis(-yaw, Vector3.up) * turnRest;
            if (placed) transform.localPosition = placeRest + lunge;
            // the striking arm raised at its shoulder toward the neck's height (12-22 3rd; CrabGrip.Raised - the same turn)
            float raise = grip ? crab.RaiseAt(t) : 0f;
            Transform shoulder = raise != 0f ? Bone(crab.Side == 0 ? "claw_merus_l" : "claw_merus_r") : null;
            if (shoulder != null && transform.parent != null)
            {
                Vector3 axis = transform.parent.rotation * CrabGrip.Turned(CrabGrip.RaiseAxis(crab.Side, crab.Reach), yaw);
                shoulder.rotation = Quaternion.AngleAxis(raise, axis) * shoulder.rotation;
            }
            PosedAt = t;
            PosedYaw = yaw;
            PosedLunge = lunge;
            PosedRaise = shoulder != null ? raise : 0f;
            bool clean = grip && curIn >= 0 && prevIn < 0 && a >= 1f;
            PosedGrip = clean ? want : null;
            PosedGripAt = clean ? wantAt : 0.0;
            Live = true;
            if (leg != null) LegSwing = Mathf.Max(LegSwing, Quaternion.Angle(legRest, leg.localRotation));
        }

        // ---- for a check (12-22): its gestures by the same hash, its bones, a point in its crab's frame

        public int Index => crab != null ? crab.Index : -1;
        public double CheckClock => crab != null ? crab.Clock + CheckShift : 0.0;
        public float ClipLength(string clip) => Length(clip);
        public static string GestureOf(int crab, int n, int slot, out double start) => Pick(crab, n, slot, out start);
        public Transform Bone(string name) => name != null && bones.TryGetValue(name, out var b) ? b : null;

        // a world point in its crab's frame (metres from its middle on the beach; +x its claws' way, +z its left), as drawn now
        public Vector3 InCrab(Vector3 world)
        {
            var host = crab != null ? crab.transform : transform.parent;
            return Quaternion.Inverse(host.rotation) * (world - host.position);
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

        // the pawns this PC sees: one near the front raises the claws until none is
        void Sense(double t)
        {
            var frame = crab.transform;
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
        void Want(double t, bool grip, out string clip, out double at)
        {
            if (grip) { clip = crab.Clip; at = crab.DoesAt; return; }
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
