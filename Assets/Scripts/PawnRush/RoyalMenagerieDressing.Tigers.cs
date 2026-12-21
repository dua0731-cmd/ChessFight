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
        AnimationClip[] tigerClips;

        // the tiger FBX's own clips (AN_Tiger_*, its takes)
        AnimationClip[] TigerClips => tigerClips ??= Resources.LoadAll<AnimationClip>(AnimalFolder + "Tiger");
    }

    // A rigged animal turned on its pivot by its spine at rest (bind poses: spine_01's root to neck_01's root, both on the
    // middle line in the tiger's and the crocodile's rigs) rather than by its shoulders as posed: the tiger's rest
    // shoulders are 0.12 m apart along its length (the Tripo model), and an FBX with takes comes in posed by its first one.
    static class MenagerieFace
    {
        // The pivot (a child of the host, with the model under it) turned so the spine points along `facing` (the host's
        // frame, level); returns how far it turned from where it was (degrees), or NaN without the bones.
        public static float Along(Transform pivot, Transform model, Vector3 facing, string back = "spine_01", string front = "neck_01")
        {
            var skin = MenagerieRest.Full(model);
            Quaternion was = pivot.localRotation;
            pivot.localRotation = Quaternion.identity;
            Vector3? b = null, f = null;
            foreach (var kv in MenagerieRest.World(skin))
            {
                if (kv.Key.name == back) b = kv.Value.GetColumn(3);
                else if (kv.Key.name == front) f = kv.Value.GetColumn(3);
            }
            if (b == null || f == null) { pivot.localRotation = was; return float.NaN; }
            Vector3 dir = pivot.InverseTransformVector(f.Value - b.Value);
            dir.y = 0f;
            facing.y = 0f;
            if (dir.sqrMagnitude < 1e-8f || facing.sqrMagnitude < 1e-8f) { pivot.localRotation = was; return float.NaN; }
            pivot.localRotation = Quaternion.Euler(0f, Vector3.SignedAngle(dir, facing, Vector3.up), 0f);
            return Quaternion.Angle(was, pivot.localRotation);
        }
    }

    // A tiger's gallop (R1121, 12-22: baked by the tiger's rigging session from its Blender test - ArtSource/PawnRush/
    // RoyalMenagerieModels/animals/tiger/NOTES.md 'Unity 클립'), sampled, never played. The clips are in place: MeatLineTiger
    // carries the body along its line and pitches it with the bank. The stride's phase is the distance run (one 4.38 m
    // stride a clip, five down a straight line), so the paws never slide whatever the speed; on the bank's slope the
    // downhill gallop (paws further ahead, hips lower) is blended in by the line's pitch; each run's lead leg is the test's
    // or its mirror by a hash of (tiger, k, run), the same on every PC. Out of its runs (the wiggle on the top, the turn to
    // the rail, eating) it has no clips yet: it stands at rest as before, its tail swinging with the grey rump, the gallop
    // fading in and out over 0.15 s at a run's ends.
    [DefaultExecutionOrder(1090)]
    public sealed class TigerMotion : MonoBehaviour
    {
        const int TigerId = 2;                          // the hash's animal (tiger/NOTES.md 'Unity 클립')
        const float Stride = 4.38f, BankDeg = 22.74f, Fade = .15f;
        static readonly string[] Inputs = { "AN_Tiger_Run", "AN_Tiger_RunDown", "AN_Tiger_Run_M", "AN_Tiger_RunDown_M" };

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it

        MeatLineTiger tiger;
        Transform model, rump;
        Renderer[] drawn = Array.Empty<Renderer>();
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        Transform[] bones = Array.Empty<Transform>(), tail = Array.Empty<Transform>();
        Vector3[] restAt = Array.Empty<Vector3>();
        Quaternion[] restTurn = Array.Empty<Quaternion>();

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] runs = new AnimationClipPlayable[4];

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public float Swing { get; private set; }      // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public string Now { get; private set; } = "-";
        public float Phase { get; private set; }      // the stride's phase now (0..1)
        public float Refaced { get; private set; }    // how far its spine turned it from the shoulders' guess (degrees)
        public readonly SortedSet<string> Played = new SortedSet<string>(StringComparer.Ordinal);

        public void Configure(MeatLineTiger t, Transform m, Transform greyRump, AnimationClip[] all)
        {
            tiger = t;
            model = m;
            rump = greyRump;
            Refaced = MenagerieFace.Along(m.parent, m, Vector3.forward);
            clips = RoyalMenagerieDressing.ClipsNamed(all, "AN_Tiger_");
            drawn = m.GetComponentsInChildren<Renderer>(true);
            // its rest from its bind poses: an FBX with takes comes in standing in its first take's first frame
            var world = MenagerieRest.World(MenagerieRest.Full(m));
            var list = new List<Transform>(world.Keys);
            bones = list.ToArray();
            restAt = new Vector3[bones.Length];
            restTurn = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                Matrix4x4 parent = b.parent == null ? Matrix4x4.identity
                                 : world.TryGetValue(b.parent, out var p) ? p : b.parent.localToWorldMatrix;
                Matrix4x4 local = parent.inverse * world[b];
                restAt[i] = local.GetColumn(3);
                Vector3 f = local.GetColumn(2), u = local.GetColumn(1);
                restTurn[i] = f.sqrMagnitude > 1e-10f && u.sqrMagnitude > 1e-10f ? Quaternion.LookRotation(f, u) : b.localRotation;
            }
            var tails = new List<Transform>();
            foreach (var n in new[] { "tail_01", "tail_02", "tail_03", "tail_04", "tail_05", "tail_06" })
            {
                int at = list.FindIndex(b => b.name == n);
                if (at >= 0) tails.Add(list[at]);
            }
            tail = tails.ToArray();
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        void LateUpdate()
        {
            if (tiger == null || model == null || clips.Count < Inputs.Length) return;
            bool seen = PoseUnseen;
            if (!seen) foreach (var shown in drawn) if (shown != null && shown.isVisible) { seen = true; break; }
            if (!seen) return;
            if (!graph.IsValid() && !Build()) return;
            double now = tiger.Clock;
            int k = tiger.Index;
            var does = T.Tiger(k, now, out float r, out _, out float pitch, out _, out _);
            Gallop(k, does, r, pitch, out float run, out float d, out float down);
            float w = run;
            if (w > 0f)
            {
                bool mirror = MixHash(TigerId, k, (int)T.TigerRun(k, now, does), 1) < .5;
                Phase = (float)T.Mod(d / Stride, 1.0);   // the double clock is already wound into r (PITFALLS 158)
                int a = mirror ? 2 : 0;
                for (int i = 0; i < runs.Length; i++) mixer.SetInputWeight(i, 0f);
                mixer.SetInputWeight(a, 1f - down);
                mixer.SetInputWeight(a + 1, down);
                for (int i = 0; i < runs.Length; i++) runs[i].SetTime(Phase * runs[i].GetAnimationClip().length);
                graph.Evaluate(0f);
                Now = Inputs[down >= .5f ? a + 1 : a] + " at " + Phase.ToString("F2") + (down > 0f && down < 1f ? " (downhill " + down.ToString("F2") + ")" : "");
                Played.Add(Inputs[a]);
                if (down > 0f) Played.Add(Inputs[a + 1]);
            }
            else Now = "rest (" + does + ")";
            // toward its rest where the gallop fades (all of it out of the runs)
            if (w < 1f)
                for (int i = 0; i < bones.Length; i++)
                {
                    var b = bones[i];
                    b.localPosition = Vector3.Lerp(restAt[i], b.localPosition, w);
                    b.localRotation = Quaternion.Slerp(restTurn[i], b.localRotation, w);
                }
            // the grey rump's wiggle on the tail where it is not galloping
            if (w < 1f && rump != null && tail.Length > 0)
            {
                rump.localRotation.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                float about = Vector3.Dot(axis, Vector3.up) * angle * (1f - w);
                Vector3 up = rump.parent.TransformDirection(Vector3.up);
                if (Mathf.Abs(about) > .01f)
                    foreach (var b in tail) b.rotation = Quaternion.AngleAxis(about / tail.Length, up) * b.rotation;
            }
            Live = true;
            if (PoseUnseen)
                for (int i = 0; i < bones.Length; i++)
                {
                    float a = Quaternion.Angle(restTurn[i], bones[i].localRotation);
                    if (a > Swing) { Swing = a; SwingBone = bones[i].name; }
                }
        }

        // How much it gallops (0..1), the plan distance run so far in this run (m) and the downhill gallop's share, all
        // read from its radius on its line (RoyalMenagerieTimes.Tiger): the run down and back up, and the turn and the
        // rise that end and start them.
        static void Gallop(int k, T.TigerDoes does, float r, float pitch, out float run, out float d, out float down)
        {
            run = 0f;
            d = 0f;
            down = 0f;
            switch (does)
            {
                case T.TigerDoes.Down:
                    d = T.LineDistance(k, r);
                    run = Mathf.Clamp01(d / (T.TigVDown * Fade));
                    down = Mathf.Clamp01(pitch / BankDeg);
                    return;
                case T.TigerDoes.Turn:
                    d = T.LineDistance(k, T.TigStop);
                    run = 1f - Mathf.InverseLerp(T.TigStop, T.TigPin, r);
                    return;
                case T.TigerDoes.Rise:
                    run = Mathf.InverseLerp(T.TigPin, T.TigStop, r);
                    return;
                case T.TigerDoes.Up:
                {
                    float lane = T.BankFoot - T.TigStop, bank = T.LineDistance(k, T.BankFoot);
                    d = (Mathf.Min(r, T.BankFoot) - T.TigStop) + Mathf.Max(0f, bank - T.LineDistance(k, r));
                    run = Mathf.Clamp01((lane + bank - d) / (T.TigVBank * Fade));
                    return;
                }
            }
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
            graph = PlayableGraph.Create("RM tiger " + tiger.Index);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "tiger", animator);
            mixer = AnimationMixerPlayable.Create(graph, Inputs.Length);
            for (int i = 0; i < Inputs.Length; i++)
            {
                runs[i] = AnimationClipPlayable.Create(graph, clips[Inputs[i]]);
                runs[i].SetApplyFootIK(false);
                graph.Connect(runs[i], 0, mixer, i);
                mixer.SetInputWeight(i, i == 0 ? 1f : 0f);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
            return true;
        }

        // FNV-1a over each int's 4 little-endian bytes, then murmur3's fmix32; in [0, 1) (the crab's MixHash,
        // crab/NOTES.md 'Unity 클립')
        static double MixHash(params int[] k)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (int x in k)
                    for (int i = 0; i < 4; i++) { h ^= (uint)((x >> (8 * i)) & 0xFF); h *= 16777619u; }
                h ^= h >> 16; h *= 0x85EBCA6Bu;
                h ^= h >> 13; h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (h >> 8) / 16777216.0;
            }
        }
    }
}
