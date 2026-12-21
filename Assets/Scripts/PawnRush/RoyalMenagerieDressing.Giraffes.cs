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
        AnimationClip[] giraffeClips;

        // the giraffe FBX's own clips (AN_Giraffe_Cycle_0 / _1, its takes)
        AnimationClip[] GiraffeClips => giraffeClips ??= Resources.LoadAll<AnimationClip>(AnimalFolder + "Giraffe");
    }

    // A giraffe's neck cycle (R1121, 12-22: baked from its Blender test - ArtSource/PawnRush/RoyalMenagerieModels/animals/
    // giraffe/NOTES.md 'Unity에 넣음'), sampled, never played: giraffe i holds AN_Giraffe_Cycle_i at the place its grey neck
    // (GiraffeNeck) is in its cycle - Mod(clock - GirOff[i], GirCycle), wound in double and then float - so the neck is down,
    // rises, chews up high and comes down when the grey neck does. Each clip carries its own giraffe's neck: the bones spaced
    // x 0.911 / 1.091 (its keyed places) and lowered to its own fitted angles; the head bites, tugs the hay, chews and looks
    // round, the ears flick their warning in the last second down, the tail swishes.
    [DefaultExecutionOrder(1090)]
    public sealed class GiraffeMotion : MonoBehaviour
    {
        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it

        GiraffeNeck neck;
        Transform model, withers, head;
        Renderer[] drawn = Array.Empty<Renderer>();
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        string clipName;
        Transform[] bones = Array.Empty<Transform>();
        Quaternion[] rest = Array.Empty<Quaternion>();

        PlayableGraph graph;
        AnimationClipPlayable player;

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public float Phase { get; private set; }      // where in its cycle the clip is now (s)
        public float Swing { get; private set; }      // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public float NeckGapDown { get; private set; }  // the most the model's neck (withers to head) has stood off the grey neck, down
        public float NeckGapUp { get; private set; }    // ... and up (degrees)
        public string Now => Live ? clipName + " at " + Phase.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s" : "-";

        public void Configure(GiraffeNeck n, Transform m, AnimationClip[] all)
        {
            neck = n;
            model = m;
            clips = RoyalMenagerieDressing.ClipsNamed(all, "AN_Giraffe_");
            clipName = "AN_Giraffe_Cycle_" + Mathf.Clamp(n != null ? n.Index : 0, 0, 1);
            drawn = m.GetComponentsInChildren<Renderer>(true);
            foreach (var t in m.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "neck_01") withers = t;
                else if (t.name == "head") head = t;
            }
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
            if (neck == null || model == null || !clips.ContainsKey(clipName)) return;
            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen) return;
            if (!graph.IsValid() && !Build()) return;
            int i = Mathf.Clamp(neck.Index, 0, T.GirOff.Length - 1);
            // the grey neck's own place in its cycle (RoyalMenagerieTimes.NeckAngle's u): double, then float (PITFALLS 158)
            Phase = (float)T.Mod(neck.Clock - T.GirOff[i], T.GirCycle);
            player.SetTime(Math.Min(Phase, player.GetAnimationClip().length));
            graph.Evaluate(0f);
            Live = true;
            if (!PoseUnseen) return;
            for (int b = 0; b < bones.Length; b++)
            {
                float d = Quaternion.Angle(rest[b], bones[b].localRotation);
                if (d > Swing) { Swing = d; SwingBone = bones[b].name; }
            }
            if (withers != null && head != null)
            {
                float gap = Vector3.Angle(head.position - withers.position, neck.transform.forward);
                double u = T.Mod(neck.Clock - T.GirOff[i], T.GirCycle);
                // held down / held up only (the rise and the lowering are on their way between the two)
                if (u > .3 && u < T.GirDown - .1) NeckGapDown = Mathf.Max(NeckGapDown, gap);
                else if (u > T.GirDown + T.GirRise + .3 && u < T.GirDown + T.GirRise + T.GirUp - .1) NeckGapUp = Mathf.Max(NeckGapUp, gap);
            }
        }

        bool Build()
        {
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            graph = PlayableGraph.Create("RM giraffe " + neck.Index);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "giraffe", animator);
            player = AnimationClipPlayable.Create(graph, clips[clipName]);
            player.SetApplyFootIK(false);
            output.SetSourcePlayable(player);
            graph.Play();
            return true;
        }
    }
}
