using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalMenagerieDressing
    {
        AnimationClip[] crocodileClips;

        // the crocodile FBX's own clips (AN_Crocodile_*, its takes)
        AnimationClip[] CrocodileClips => crocodileClips ??= Resources.LoadAll<AnimationClip>(AnimalFolder + "Crocodile");
    }

    // A crocodile's swim and hunt (R1121, 12-22: baked by the crocodile's rigging session from its Blender tests -
    // ArtSource/PawnRush/RoyalMenagerieModels/animals/crocodile/NOTES.md 'Unity 클립'), sampled, never played. The clips are
    // in place: BridgeCrocodile carries it (place and yaw). On its loop it swims AN_Crocodile_Swim_In (crocodiles 0, 1) or
    // _Swim_Out (2, 3) at its place on the loop (the body bending through the half turns); when it starts to track someone
    // it plays AN_Crocodile_Hunt_R or _L once from that moment - the side the ring is on - rearing onto the deck, biting,
    // falling back with the catch and rolling; then it swims straight (AN_Crocodile_Swim) until it is back on its loop.
    // The hunt clips hold the body's own pitch and roll, so the device's pitch is taken off the model while one plays.
    // Crossfaded: 0.2 s into a hunt, 0.5 s back onto the loop.
    [DefaultExecutionOrder(1090)]
    public sealed class CrocodileMotion : MonoBehaviour
    {
        const string Swim = "AN_Crocodile_Swim", SwimIn = "AN_Crocodile_Swim_In", SwimOut = "AN_Crocodile_Swim_Out",
                     HuntR = "AN_Crocodile_Hunt_R", HuntL = "AN_Crocodile_Hunt_L";
        static readonly string[] Inputs = { Swim, SwimIn, SwimOut, HuntR, HuntL };
        const float IntoHunt = .2f, OntoLoop = .5f, Else = .15f;

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it

        BridgeCrocodile croc;
        Transform model, pivot;
        Quaternion facing;
        Renderer[] drawn = Array.Empty<Renderer>();
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        Transform[] bones = Array.Empty<Transform>();
        Quaternion[] rest = Array.Empty<Quaternion>();

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] players = new AnimationClipPlayable[Inputs.Length];

        // the hunt in hand: the clock time its Track began and its clip
        double huntAt = double.NaN;
        int huntIn = -1;
        // the crossfade: what plays now and what it came from (inputs, -1 none), each one's start (clock, for a hunt),
        // switched at (real time) over `fade`
        int curIn = -1, prevIn = -1;
        double curAt, prevAt;
        float switchedAt, fade;

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public int Hunts { get; private set; }
        public float Refaced { get; private set; }    // how far its spine turned it from the shoulders' guess (degrees)
        public float Swing { get; private set; }      // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public string Now => curIn >= 0 ? Inputs[curIn] : "-";
        public readonly SortedSet<string> Played = new SortedSet<string>(StringComparer.Ordinal);

        public void Configure(BridgeCrocodile c, Transform m, AnimationClip[] all)
        {
            croc = c;
            model = m;
            pivot = m.parent;
            Refaced = MenagerieFace.Along(pivot, m, Vector3.forward);
            facing = pivot.localRotation;
            clips = RoyalMenagerieDressing.ClipsNamed(all, "AN_Crocodile_");
            drawn = m.GetComponentsInChildren<Renderer>(true);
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
            if (croc == null || model == null || clips.Count < Inputs.Length) return;
            double t = croc.Clock;
            // a new hunt: its Track has begun (it starts over if one comes while the last still plays)
            if (croc.Doing == BridgeCrocodile.Does.Track && croc.Since != huntAt)
            {
                huntAt = croc.Since;
                // the ring on its right (its model faces the device's +z): the hunt as tested, else the mirror
                var frame = croc.transform;
                Vector3 ring = frame.InverseTransformPoint(frame.parent.TransformPoint(croc.RingAt));
                huntIn = Array.IndexOf(Inputs, ring.x >= 0f ? HuntR : HuntL);
                Hunts++;
            }
            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen)
            {
                pivot.localRotation = facing;
                return;
            }
            if (!graph.IsValid() && !Build()) return;

            int wantIn;
            double wantAt = 0.0;
            if (huntIn >= 0 && t - huntAt >= 0.0 && t - huntAt < players[huntIn].GetAnimationClip().length)
            {
                wantIn = huntIn;
                wantAt = huntAt;
            }
            else wantIn = Array.IndexOf(Inputs, croc.OnItsLoop ? (croc.Index < 2 ? SwimIn : SwimOut) : Swim);
            if (wantIn != curIn || wantAt != curAt)
            {
                prevIn = curIn == wantIn ? -1 : curIn;   // the same clip again starts over without a blend
                prevAt = curAt;
                fade = curIn < 0 ? 0f : wantIn >= 3 ? IntoHunt : Inputs[wantIn] == Swim ? Else : OntoLoop;
                curIn = wantIn;
                curAt = wantAt;
                switchedAt = Time.time;
            }
            float a = fade > 0f ? Mathf.Clamp01((Time.time - switchedAt) / fade) : 1f;
            if (a >= 1f) prevIn = -1;
            for (int i = 0; i < players.Length; i++) mixer.SetInputWeight(i, 0f);
            mixer.SetInputWeight(curIn, prevIn >= 0 ? a : 1f);
            players[curIn].SetTime(TimeOf(curIn, t, curAt));
            if (prevIn >= 0)
            {
                mixer.SetInputWeight(prevIn, 1f - a);
                players[prevIn].SetTime(TimeOf(prevIn, t, prevAt));
            }
            graph.Evaluate(0f);
            Played.Add(Inputs[curIn]);
            // the hunt clips carry their own pitch: the device's comes off the model as much as a hunt plays
            float hunting = (curIn >= 3 ? (prevIn >= 0 ? a : 1f) : 0f) + (prevIn >= 3 ? 1f - a : 0f);
            pivot.localRotation = Quaternion.Euler(-croc.Pitch * hunting, 0f, 0f) * facing;
            Live = true;
            if (PoseUnseen)
                for (int i = 0; i < bones.Length; i++)
                {
                    float d = Quaternion.Angle(rest[i], bones[i].localRotation);
                    if (d > Swing) { Swing = d; SwingBone = bones[i].name; }
                }
        }

        // a clip's time now: a hunt from its start, a loop at its place on the loop, the straight swim on the clock
        double TimeOf(int input, double t, double at)
        {
            float length = players[input].GetAnimationClip().length;
            string name = Inputs[input];
            if (name == HuntR || name == HuntL) return Math.Max(0.0, Math.Min(t - at, length));
            if (name == Swim) return T.Mod(t, length);
            // RoyalMenagerieTimes.Croc's u, wound in double and then float (PITFALLS 158), over its loop
            int k = croc.Index;
            float loop = T.CrocLoopLength(k);
            float u = (float)T.Mod(t * T.CrocV + (k < 2 ? 0.0 : loop * .5), loop);
            return Math.Min(u / loop * length, length);
        }

        bool Build()
        {
            for (int i = 0; i < Inputs.Length; i++) if (!clips.ContainsKey(Inputs[i])) return false;
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            graph = PlayableGraph.Create("RM crocodile " + croc.Index);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "crocodile", animator);
            mixer = AnimationMixerPlayable.Create(graph, Inputs.Length);
            for (int i = 0; i < Inputs.Length; i++)
            {
                players[i] = AnimationClipPlayable.Create(graph, clips[Inputs[i]]);
                players[i].SetApplyFootIK(false);
                graph.Connect(players[i], 0, mixer, i);
                mixer.SetInputWeight(i, 0f);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
            return true;
        }
    }
}
