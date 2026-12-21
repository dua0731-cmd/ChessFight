using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // An orangutan's hands (R1121, 12-22: baked by its rigging session - ArtSource/PawnRush/RoyalMenagerieModels/animals/
    // orangutan/NOTES.md 'Unity 클립'), sampled, never played, from its two grey hands' own state (OrangutanHand: the trip's
    // start, the withdrawal), so every PC sees the same: sat waiting (AN_Orangutan_Idle, each one's breath a hashed phase
    // apart), a hand carrying its riders (Trip_<R|L>_<Up|Down> at the trip's own time: hand 0 is its right hand, the right
    // hand carries a step up - to its right - the wrong one a step down), the wrong hand gone up to scratch its head for the
    // round (Scratch_<hand>, eased in over the grey hand's 0.8 s) and the right hand carrying meanwhile (Trip_<R|L>_Up_
    // Scratch<other>: the same trunk and carrying arm as Trip_<R|L>_Up, so the two blend arm only). Both hands carrying at
    // once: the one that started first drives the body, the other's arm rides a layer masked to that arm. A change of clip
    // crossfades in 0.2 s. The clips' palms work within the model's reach (2.5 m ahead, side by side), not on the grey palms
    // (5.1 / 11.1 m ahead), which stay the floor the pawns ride: NOTES lists how far apart they are.
    [DefaultExecutionOrder(1090)]
    public sealed class OrangutanMotion : MonoBehaviour
    {
        const float Fade = .2f, Withdraw = .8f;
        const double IdleLength = 4.0;
        static readonly string[] SideOf = { "R", "L" };   // hand 0 is its right hand (its grey arm leaves the right shoulder)

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it

        int orang;
        readonly OrangutanHand[] hands = new OrangutanHand[2];
        Transform model;
        Renderer[] drawn = Array.Empty<Renderer>();
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        Transform[] bones = Array.Empty<Transform>();
        Quaternion[] rest = Array.Empty<Quaternion>();

        PlayableGraph graph;
        AnimationLayerMixerPlayable layers;
        AnimationMixerPlayable body;
        readonly List<AnimationClipPlayable> bodyClips = new List<AnimationClipPlayable>();
        readonly Dictionary<string, int> bodyIn = new Dictionary<string, int>();
        float[] weight = Array.Empty<float>();
        readonly float[] armWeight = new float[2];
        readonly AnimationClipPlayable[] armClip = new AnimationClipPlayable[2];
        readonly AnimationMixerPlayable[] arm = new AnimationMixerPlayable[2];
        readonly Dictionary<string, int>[] armIn = { new Dictionary<string, int>(), new Dictionary<string, int>() };

        // this frame's wanted weights and times
        readonly Dictionary<string, (float w, double at)> want = new Dictionary<string, (float, double)>();
        float lastTime = -1f;

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public float Swing { get; private set; }
        public string SwingBone { get; private set; }
        public string Now { get; private set; } = "-";
        public readonly HashSet<string> Played = new HashSet<string>();

        public void Configure(int o, OrangutanHand hand0, OrangutanHand hand1, Transform m, AnimationClip[] all)
        {
            orang = o;
            hands[0] = hand0;
            hands[1] = hand1;
            model = m;
            clips = RoyalMenagerieDressing.ClipsNamed(all, "AN_Orangutan_");
            drawn = m.GetComponentsInChildren<Renderer>(true);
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
            if (model == null || clips.Count == 0 || hands[0] == null || hands[1] == null) return;
            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen) { lastTime = -1f; return; }
            if (!graph.IsValid() && !Build()) return;
            Want(out int armSide, out string armName, out double armAt);
            // ease every weight toward the wanted one (a fresh start - first seen - jumps there)
            float step = lastTime < 0f ? 1f : Mathf.Clamp01((Time.time - lastTime) / Fade);
            lastTime = Time.time;
            float sum = 0f;
            for (int i = 0; i < bodyClips.Count; i++)
            {
                string name = bodyClips[i].GetAnimationClip().name;
                float target = 0f;
                if (want.TryGetValue(Short(name), out var w))
                {
                    target = w.w;
                    bodyClips[i].SetTime(Held(bodyClips[i], w.at));
                }
                weight[i] = Mathf.MoveTowards(weight[i], target, step);
                sum += weight[i];
            }
            string top = "-";
            float topW = 0f;
            for (int i = 0; i < bodyClips.Count; i++)
            {
                float w = sum > 1e-4f ? weight[i] / sum : 0f;
                body.SetInputWeight(i, w);
                if (w > topW) { topW = w; top = Short(bodyClips[i].GetAnimationClip().name); }
            }
            for (int s = 0; s < 2; s++)
            {
                bool on = armSide == s && armName != null && armIn[s].ContainsKey(armName);
                if (on)
                {
                    int k = armIn[s][armName];
                    for (int j = 0; j < arm[s].GetInputCount(); j++) arm[s].SetInputWeight(j, j == k ? 1f : 0f);
                    var p = (AnimationClipPlayable)arm[s].GetInput(k);
                    p.SetTime(Held(p, armAt));
                    armClip[s] = p;
                }
                armWeight[s] = Mathf.MoveTowards(armWeight[s], on ? 1f : 0f, step);
                layers.SetInputWeight(1 + s, armWeight[s]);
            }
            graph.Evaluate(0f);
            Now = top + (armSide >= 0 && armName != null ? " + " + armName + " (arm)" : "");
            Played.Add(top);
            Live = true;
            if (PoseUnseen)
                for (int i = 0; i < bones.Length; i++)
                {
                    float a = Quaternion.Angle(rest[i], bones[i].localRotation);
                    if (a > Swing) { Swing = a; SwingBone = bones[i].name; }
                }
        }

        static string Short(string name)
        {
            int bar = name.LastIndexOf('|');
            return bar >= 0 ? name.Substring(bar + 1) : name;
        }

        static double Held(AnimationClipPlayable p, double s) => Math.Max(0.0, Math.Min(s, p.GetAnimationClip().length));

        // What the body plays now (clip -> weight, time) and the second carrying hand's arm (side, clip, time).
        void Want(out int armSide, out string armName, out double armAt)
        {
            want.Clear();
            armSide = -1;
            armName = null;
            armAt = 0.0;
            var trip = new double[2];
            var away = new double[2];
            for (int h = 0; h < 2; h++)
            {
                var hand = hands[h];
                double now = hand.Clock, u = now - hand.StartedAt;
                trip[h] = !double.IsNaN(u) && u >= 0.0 && u < T.HandTrip ? u : double.NaN;
                away[h] = hand.Withdrawn && now >= hand.WithdrawnAt ? T.Ease((float)((now - hand.WithdrawnAt) / Withdraw)) : 0.0;
            }
            int first = -1, second = -1;
            for (int h = 0; h < 2; h++)
            {
                if (double.IsNaN(trip[h])) continue;
                if (first < 0) first = h;
                else if (hands[h].StartedAt < hands[first].StartedAt) { second = first; first = h; }
                else second = h;
            }
            if (first >= 0)
            {
                int other = 1 - first;
                string clip = "AN_Orangutan_Trip_" + SideOf[first] + "_" + (hands[first].Right ? "Up" : "Down");
                string both = clip + "_Scratch" + SideOf[other];
                float w = (float)away[other];
                if (w > 0f && clips.ContainsKey(both))
                {
                    Add(clip, 1f - w, trip[first]);
                    Add(both, w, trip[first]);
                }
                else Add(clip, 1f, trip[first]);
                if (second >= 0)
                {
                    armSide = second;
                    armName = "AN_Orangutan_Trip_" + SideOf[second] + "_" + (hands[second].Right ? "Up" : "Down");
                    armAt = trip[second];
                }
                return;
            }
            // waiting: the breath a hashed phase apart for each orangutan; a withdrawn hand scratching from its withdrawal
            double clock = hands[0].Clock;
            double idleAt = T.Mod(clock + IdleLength * MenagerieHash.Hash01(1121, orang, 7), IdleLength);
            float scratch = 0f;
            int wrong = -1;
            for (int h = 0; h < 2; h++) if (away[h] > scratch) { scratch = (float)away[h]; wrong = h; }
            if (wrong >= 0)
            {
                string name = "AN_Orangutan_Scratch_" + SideOf[wrong];
                if (clips.TryGetValue(name, out var sc))
                {
                    Add(name, scratch, T.Mod(hands[wrong].Clock - hands[wrong].WithdrawnAt, sc.length));
                    if (scratch < 1f) Add("AN_Orangutan_Idle", 1f - scratch, idleAt);
                    return;
                }
            }
            Add("AN_Orangutan_Idle", 1f, idleAt);
        }

        void Add(string clip, float w, double at)
        {
            if (w <= 0f) return;
            want[clip] = (w, at);
        }

        bool Build()
        {
            if (!clips.ContainsKey("AN_Orangutan_Idle")) return false;
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            graph = PlayableGraph.Create("RM orangutan " + orang);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "orangutan", animator);
            layers = AnimationLayerMixerPlayable.Create(graph, 3);
            var names = new List<string>(clips.Keys);
            names.Sort(StringComparer.Ordinal);
            body = AnimationMixerPlayable.Create(graph, names.Count);
            for (int i = 0; i < names.Count; i++)
            {
                var p = AnimationClipPlayable.Create(graph, clips[names[i]]);
                p.SetApplyFootIK(false);
                graph.Connect(p, 0, body, i);
                body.SetInputWeight(i, 0f);
                bodyClips.Add(p);
                bodyIn[names[i]] = i;
            }
            weight = new float[names.Count];
            graph.Connect(body, 0, layers, 0);
            layers.SetInputWeight(0, 1f);
            for (int s = 0; s < 2; s++)
            {
                var trips = new List<string>();
                foreach (var dir in new[] { "Up", "Down" })
                {
                    string n = "AN_Orangutan_Trip_" + SideOf[s] + "_" + dir;
                    if (clips.ContainsKey(n)) trips.Add(n);
                }
                arm[s] = AnimationMixerPlayable.Create(graph, trips.Count);
                for (int j = 0; j < trips.Count; j++)
                {
                    var p = AnimationClipPlayable.Create(graph, clips[trips[j]]);
                    p.SetApplyFootIK(false);
                    graph.Connect(p, 0, arm[s], j);
                    armIn[s][trips[j]] = j;
                }
                graph.Connect(arm[s], 0, layers, 1 + s);
                layers.SetInputWeight(1 + s, 0f);
                layers.SetLayerMaskFromAvatarMask((uint)(1 + s), ArmMask(SideOf[s].ToLowerInvariant()));
            }
            output.SetSourcePlayable(layers);
            graph.Play();
            return true;
        }

        // every transform of the model, on only for one arm: its clavicle, upper arm, forearm, hand and fingers
        AvatarMask ArmMask(string side)
        {
            var all = model.GetComponentsInChildren<Transform>(true);
            var mask = new AvatarMask { transformCount = all.Length };
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name;
                bool on = n.EndsWith("_" + side, StringComparison.Ordinal)
                          && (n.StartsWith("clavicle", StringComparison.Ordinal) || n.StartsWith("upperarm", StringComparison.Ordinal)
                              || n.StartsWith("lowerarm", StringComparison.Ordinal) || n.StartsWith("hand", StringComparison.Ordinal)
                              || n.StartsWith("thumb", StringComparison.Ordinal) || n.StartsWith("index", StringComparison.Ordinal)
                              || n.StartsWith("middle", StringComparison.Ordinal) || n.StartsWith("ring", StringComparison.Ordinal));
                mask.SetTransformPath(i, PathOf(all[i]));
                mask.SetTransformActive(i, on);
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
    }
}
