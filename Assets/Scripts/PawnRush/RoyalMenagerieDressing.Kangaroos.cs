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
        // The model's origin (between its feet) ahead of the grey kangaroo's root, whose grey feet stand 0.35 m ahead of it
        // (animals/kangaroo/NOTES.md 'Unity 클립').
        const float KangarooAhead = .35f;

        AnimationClip[] kangarooClips, orangutanClips;

        AnimationClip[] KangarooClips => kangarooClips ??= Resources.LoadAll<AnimationClip>(AnimalFolder + "Kangaroo");
        AnimationClip[] OrangutanClips => orangutanClips ??= Resources.LoadAll<AnimationClip>(AnimalFolder + "Orangutan");

        // An FBX's takes by their own names (the part after the last '|').
        internal static Dictionary<string, AnimationClip> ClipsNamed(AnimationClip[] all, string prefix)
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var clip in all)
            {
                if (clip == null) continue;
                string name = clip.name;
                int bar = name.LastIndexOf('|');
                if (bar >= 0) name = name.Substring(bar + 1);
                if (name.StartsWith(prefix, StringComparison.Ordinal)) clips[name] = clip;
            }
            return clips;
        }
    }

    // A skinned model's bones at rest, from its bind poses (bind = bone's world-to-local times the skin's local-to-world,
    // at rest): an FBX with takes is instantiated in its first take's first frame, not at rest.
    static class MenagerieRest
    {
        public static Dictionary<Transform, Matrix4x4> World(SkinnedMeshRenderer skin)
        {
            var rest = new Dictionary<Transform, Matrix4x4>();
            if (skin == null || skin.sharedMesh == null) return rest;
            var bones = skin.bones;
            var bind = skin.sharedMesh.bindposes;
            Matrix4x4 mesh = skin.transform.localToWorldMatrix;
            for (int i = 0; i < bones.Length && i < bind.Length; i++)
                if (bones[i] != null && !rest.ContainsKey(bones[i])) rest[bones[i]] = mesh * bind[i].inverse;
            return rest;
        }

        // Each bone's rest turn in its parent (where the parent is a bone of the skin too).
        public static Dictionary<Transform, Quaternion> Local(SkinnedMeshRenderer skin)
        {
            var world = World(skin);
            var local = new Dictionary<Transform, Quaternion>();
            foreach (var kv in world)
            {
                if (kv.Key.parent == null || !world.TryGetValue(kv.Key.parent, out var parent)) continue;
                Matrix4x4 m = parent.inverse * kv.Value;
                Vector3 f = m.GetColumn(2), u = m.GetColumn(1);
                if (f.sqrMagnitude < 1e-10f || u.sqrMagnitude < 1e-10f) continue;
                local[kv.Key] = Quaternion.LookRotation(f, u);
            }
            return local;
        }

        // The model's own (largest) skin, not the LOD's half.
        public static SkinnedMeshRenderer Full(Transform model)
        {
            SkinnedMeshRenderer best = null;
            foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.sharedMesh != null && (best == null || s.sharedMesh.vertexCount > best.sharedMesh.vertexCount)) best = s;
            return best;
        }
    }

    // A fixed integer hash to [0, 1) - the same sums as the rigging sessions' Python hash01 (animals/kangaroo/NOTES.md):
    // each value XORed whole (two's complement, low 32 bits), FNV's multiply, then a murmur2-like finish.
    static class MenagerieHash
    {
        public static double Hash01(params long[] k)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (long v in k) h = (h ^ (uint)v) * 16777619u;
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                return h / 4294967296.0;
            }
        }

        public static double Smooth(double x)
        {
            x = x < 0.0 ? 0.0 : x > 1.0 ? 1.0 : x;
            return x * x * (3.0 - 2.0 * x);
        }
    }

    // A pouch kangaroo's hop (R1121; made again 12-25, ArtSource/PawnRush/RoyalMenagerieModels/animals/kangaroo/NOTES.md),
    // sampled, never played: kangaroo i holds AN_Kangaroo_Cycle_i at RooPhase(i, its clock) - waiting, stamping, looking round,
    // turning in small hops, the leap, tipping the pouch, turning and the leap home - while its device carries it (place and
    // yaw). Over the clip: with someone in its pouch it sinks a little on its legs (the feet stay where they are) and the
    // sack's floor hangs lower and swings (PouchKangaroo.SagAt, what is judged too); its ears flick now and then from a hash
    // of (kangaroo, ear, 0.6 s slot), the same on every PC.
    [DefaultExecutionOrder(1090)]
    public sealed class KangarooMotion : MonoBehaviour
    {
        const int Kangaroos = 3;
        // the ears' flicks: a slot's length, its chance, a flick's length (s)
        const double Slot = .6, PFlick = .2, Flick = .4;

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it

        PouchKangaroo roo;
        Transform model;
        Renderer[] drawn = Array.Empty<Renderer>();
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        readonly Transform[] ears = new Transform[2];
        readonly Transform[] thighs = new Transform[2], shins = new Transform[2], feet = new Transform[2];
        Transform hips, floor;
        Transform[] bones = Array.Empty<Transform>();
        Quaternion[] rest = Array.Empty<Quaternion>();

        PlayableGraph graph;
        AnimationClipPlayable cycle;

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public float Swing { get; private set; }      // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public string Now => cycle.IsValid() ? cycle.GetAnimationClip().name : "-";
        public float Phase { get; private set; }

        public void Configure(PouchKangaroo k, Transform m, AnimationClip[] all)
        {
            roo = k;
            model = m;
            clips = RoyalMenagerieDressing.ClipsNamed(all, "AN_Kangaroo_");
            drawn = m.GetComponentsInChildren<Renderer>(true);
            foreach (var t in m.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "ear_01_l": ears[0] = t; break;
                    case "ear_01_r": ears[1] = t; break;
                    case "thigh_l": thighs[0] = t; break;
                    case "thigh_r": thighs[1] = t; break;
                    case "shin_l": shins[0] = t; break;
                    case "shin_r": shins[1] = t; break;
                    case "foot_l": feet[0] = t; break;
                    case "foot_r": feet[1] = t; break;
                    case "hips": hips = t; break;
                    case "pouch_floor": floor = t; break;
                }
            }
            // the rest each bone's turn is measured from (the check's): its bind pose, not the take it came in posed by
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
            if (roo == null || model == null || clips.Count == 0) return;
            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen) return;
            if (!graph.IsValid() && !Build()) return;
            double now = roo.Clock;
            Phase = T.RooPhase(roo.Index, now);   // the double clock wound to one cycle, then float (PITFALLS 158)
            cycle.SetTime(Math.Min(Phase, cycle.GetAnimationClip().length));
            graph.Evaluate(0f);
            Vector3 up = model.up;
            Weigh(roo.SagAt(now), up);
            for (int e = 0; e < 2; e++)
            {
                if (ears[e] == null) continue;
                float deg = (float)EarFlick(roo.Index, e, now);
                if (Mathf.Abs(deg) > .01f) ears[e].rotation = Quaternion.AngleAxis(deg, up) * ears[e].rotation;
            }
            Live = true;
            if (PoseUnseen)
                for (int i = 0; i < bones.Length; i++)
                {
                    float a = Quaternion.Angle(rest[i], bones[i].localRotation);
                    if (a > Swing) { Swing = a; SwingBone = bones[i].name; }
                }
        }

        // The rider's weight on the pose: the hips go down with a part of the sag, the legs give so the feet keep their places, the
        // sack's floor hangs the rest lower and a little fuller. (A bone whose curve never moves is not written back by the
        // graph, so what is changed here is set from the clip's pose each time: all of these move in every clip.)
        void Weigh(float sag, Vector3 up)
        {
            if (hips == null || floor == null) return;
            if (floorScale == Vector3.zero) floorScale = floor.localScale;
            floor.localScale = floorScale;
            if (Mathf.Abs(sag) < 1e-4f) return;
            Vector3 down = up * (-sag * PouchKangaroo.HipsShare);
            for (int e = 0; e < 2; e++)
                if (feet[e] != null) { footAt[e] = feet[e].position; footTurn[e] = feet[e].rotation; }
            hips.position += down;
            for (int e = 0; e < 2; e++)
                if (feet[e] != null && shins[e] != null && thighs[e] != null) Leg(thighs[e], shins[e], feet[e], footAt[e], footTurn[e]);
            floor.position += up * (-sag * (1f - PouchKangaroo.HipsShare));
            floor.localScale = floorScale * (1f + .35f * Mathf.Max(0f, sag));
        }

        Vector3 floorScale;
        readonly Vector3[] footAt = new Vector3[2];
        readonly Quaternion[] footTurn = new Quaternion[2];

        // Two bones to a point: the knee's bend first, then the thigh onto it, the knee kept in the plane it was in.
        static void Leg(Transform thigh, Transform shin, Transform foot, Vector3 to, Quaternion turn)
        {
            Vector3 a = thigh.position, b = shin.position, c = foot.position;
            float la = (b - a).magnitude, lb = (c - b).magnitude, d = Mathf.Clamp((to - a).magnitude, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);
            Vector3 axis = Vector3.Cross(a - b, c - b);
            if (axis.sqrMagnitude < 1e-10f || la < 1e-4f || lb < 1e-4f) return;
            float is_ = Vector3.Angle(a - b, c - b), want = Mathf.Acos(Mathf.Clamp((la * la + lb * lb - d * d) / (2f * la * lb), -1f, 1f)) * Mathf.Rad2Deg;
            shin.rotation = Quaternion.AngleAxis(want - is_, axis.normalized) * shin.rotation;
            thigh.rotation = Quaternion.FromToRotation(foot.position - a, to - a) * thigh.rotation;
            foot.SetPositionAndRotation(to, turn);
        }

        bool Build()
        {
            if (!clips.TryGetValue("AN_Kangaroo_Cycle_" + ((roo.Index % Kangaroos + Kangaroos) % Kangaroos), out var clip)) return false;
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            graph = PlayableGraph.Create("RM kangaroo " + roo.Index);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "kangaroo", animator);
            cycle = AnimationClipPlayable.Create(graph, clip);
            cycle.SetApplyFootIK(false);
            output.SetSourcePlayable(cycle);
            graph.Play();
            return true;
        }

        // rm_anim_kangaroo.py ear_flick: in each 0.6 s slot one chance in five of a flick at a hashed moment in it, 25-40
        // degrees about the model's up, out in 0.08 s and slowly back by 0.4 s. `now` stays double (about 1.8e9 online).
        static double EarFlick(int i, int ear, double now, int seed = 0)
        {
            double sum = 0.0;
            long n0 = (long)Math.Floor(now / Slot);
            for (long n = n0 - 1; n <= n0; n++)
            {
                if (MenagerieHash.Hash01(seed, i, ear, n, 1) >= PFlick) continue;
                double d = now - (n + MenagerieHash.Hash01(seed, i, ear, n, 2)) * Slot;
                if (d < 0.0 || d >= Flick) continue;
                double amp = (25.0 + 15.0 * MenagerieHash.Hash01(seed, i, ear, n, 3)) * (MenagerieHash.Hash01(seed, i, ear, n, 4) < .5 ? 1.0 : -1.0);
                sum += amp * (MenagerieHash.Smooth(d / .08) - MenagerieHash.Smooth((d - .12) / (Flick - .12)));
            }
            return sum;
        }
    }
}
