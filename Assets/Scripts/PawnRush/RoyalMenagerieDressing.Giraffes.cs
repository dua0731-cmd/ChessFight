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
    // 12-22 ("전체 동물 남은 점 보완"): a sprig of the trough's leaves in its mouth (the Blender test's hank of hay; the
    // trough here holds green browse, so leaves, RM_Leaf): pulled out as the neck rises, it hangs from the mouth's corner on
    // the jaw (so it rides the chewing) and is eaten down to a stub, gone before the neck goes down again. And the chewing,
    // hard to see from the course (32 m), made bigger: the jaw's own turn from its rest x 1.9 and the head nodding 2.5 deg
    // with each stroke (the clip's 1.1 strokes a second). All on the clip's phase: the device's clock.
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

        // the chewing made bigger (the clip's CHEW_HZ, from GirDown + GirRise), the sprig's beats in the cycle (s)
        const float ChewHz = 1.1f, JawMore = .9f, NodDeg = 2.5f;
        const float SprigLength = 1.1f;
        Transform jaw, sprig;
        Quaternion jawRest;
        Vector3 jawAxis;            // the jaw bone's length axis in its own frame (the one toward the mouth)
        float jawLength;            // its length in its own units (rm_anim_giraffe: 0.9575 m, its head 1.156 m from the head's)
        static Mesh sprigMesh;
        static Material sprigMat;

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public float Phase { get; private set; }      // where in its cycle the clip is now (s)
        public float Swing { get; private set; }      // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public float NeckGapDown { get; private set; }  // the most the model's neck (neck_01 to head) has stood off the grey one (withers to its walk line's end), down
        public float NeckGapUp { get; private set; }    // ... and up (degrees)
        public string Now => Live ? clipName + " at " + Phase.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s" : "-";
        public Transform Head => head;
        public Transform Jaw => jaw;
        public Transform Sprig => sprig;
        public int Index => neck != null ? neck.Index : 0;
        public float SprigShown { get; private set; }   // seconds of a cycle the sprig has shown (a check's)
        public float ChewMost { get; private set; }     // the most the jaw has turned from its rest while chewing (degrees)
        public Vector3 MouthTip => jaw != null ? jaw.TransformPoint(jawAxis * jawLength) : head != null ? head.position : transform.position;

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
                else if (t.name == "jaw") jaw = t;
            }
            var restOf = MenagerieRest.Local(MenagerieRest.Full(m));
            bones = new Transform[restOf.Count];
            rest = new Quaternion[restOf.Count];
            int at = 0;
            foreach (var kv in restOf) { bones[at] = kv.Key; rest[at] = kv.Value; at++; }
            if (jaw != null && head != null && restOf.TryGetValue(jaw, out jawRest))
            {
                // the jaw's length axis: of its own axes, the one along the head's bone toward the mouth (rest pose)
                Vector3 toward = Quaternion.Inverse(jawRest) * jaw.localPosition.normalized;
                jawAxis = Vector3.up;
                float best = -2f;
                foreach (var a in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                    if (Vector3.Dot(a, toward) > best) { best = Vector3.Dot(a, toward); jawAxis = a; }
                jawLength = .9575f * jaw.localPosition.magnitude / 1.156f;
                sprig = new GameObject("RM giraffe's sprig").transform;
                sprig.SetParent(jaw, false);
                var mf = sprig.gameObject.AddComponent<MeshFilter>();
                mf.sharedMesh = sprigMesh != null ? sprigMesh : (sprigMesh = SprigMesh());
                var mr = sprig.gameObject.AddComponent<MeshRenderer>();
                if (sprigMat == null)
                {
                    // the kit's leaf green, matte: the glossy pond leaf mirrors the sky (pale blue) on a sprig held up high
                    var leaf = Resources.Load<Material>("RoyalMenagerie/Materials/RM_Leaf");
                    if (leaf != null)
                    {
                        sprigMat = new Material(leaf) { name = "RM giraffe's sprig (matte leaf)" };
                        if (sprigMat.HasProperty("_Smoothness")) sprigMat.SetFloat("_Smoothness", .2f);
                        if (sprigMat.HasProperty("_SpecColor")) sprigMat.SetColor("_SpecColor", new Color(.06f, .06f, .06f, 1f));
                    }
                }
                if (sprigMat != null) mr.sharedMaterial = sprigMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                sprig.gameObject.SetActive(false);
            }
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
            Chew(Phase);
            PlaceSprig(Phase);
            Live = true;
            if (!PoseUnseen) return;
            for (int b = 0; b < bones.Length; b++)
            {
                float d = Quaternion.Angle(rest[b], bones[b].localRotation);
                if (d > Swing) { Swing = d; SwingBone = bones[b].name; }
            }
            if (withers != null && head != null)
            {
                var line = T.GirNeckLine[i];
                float gap = Vector3.Angle(head.position - withers.position, neck.transform.rotation * line[line.Length - 1]);
                double u = T.Mod(neck.Clock - T.GirOff[i], T.GirCycle);
                // held down / held up only (the rise and the lowering are on their way between the two)
                if (u > .3 && u < T.GirDown - .1) NeckGapDown = Mathf.Max(NeckGapDown, gap);
                else if (u > T.GirDown + T.GirRise + .3 && u < T.GirDown + T.GirRise + T.GirUp - .1) NeckGapUp = Mathf.Max(NeckGapUp, gap);
            }
        }

        // The clip's chewing (rm_motion_giraffe.pose: from T_UP + 0.1 to T_LOWER - 0.4) made bigger: the jaw's turn x 1.9,
        // a nod with each stroke.
        void Chew(float u)
        {
            if (jaw == null || head == null || withers == null) return;
            float up = T.GirDown + T.GirRise, lower = up + T.GirUp;
            float chewing = T.Ease((u - (up + .1f)) / .3f) * (1f - T.Ease((u - (lower - .4f)) / .35f));
            if (chewing <= 0f) return;
            float stroke = Mathf.Sin(2f * Mathf.PI * ChewHz * (u - up));
            Quaternion turn = Quaternion.Inverse(jawRest) * jaw.localRotation;
            jaw.localRotation = jawRest * Quaternion.SlerpUnclamped(Quaternion.identity, turn, 1f + JawMore * chewing);
            ChewMost = Mathf.Max(ChewMost, Quaternion.Angle(jawRest, jaw.localRotation));
            Vector3 fwd = head.position - withers.position;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) return;
            Vector3 right = Vector3.Cross(Vector3.up, fwd.normalized);
            head.rotation = Quaternion.AngleAxis(NodDeg * stroke * chewing, right) * head.rotation;
        }

        // The sprig: from the neck's rise (pulled out of the trough) to just before it goes down, eaten down to a stub.
        void PlaceSprig(float u)
        {
            if (sprig == null) return;
            float rise = T.GirDown, up = rise + T.GirRise, lower = up + T.GirUp;
            bool shown = u > rise + .1f && u < lower - .3f;
            if (sprig.gameObject.activeSelf != shown) sprig.gameObject.SetActive(shown);
            if (!shown) return;
            if (PoseUnseen) SprigShown = Mathf.Max(SprigShown, u - (rise + .1f));
            // at the mouth's corner (the jaw's tip, back 0.15 m, out to its left), out to the side and drooping
            Vector3 tip = jaw.TransformPoint(jawAxis * jawLength), along = (tip - jaw.position).normalized;
            Vector3 left = Vector3.Cross(along, Vector3.up);
            if (left.sqrMagnitude < 1e-6f) left = -head.right;
            left.Normalize();
            float scale = jaw.lossyScale.x != 0f ? 1f / jaw.lossyScale.x : 1f;
            sprig.position = tip + along * .05f + left * .1f;
            Vector3 outward = (left * .85f - along * .25f + Vector3.down * .35f).normalized;
            sprig.rotation = Quaternion.LookRotation(outward, Vector3.up);
            float eaten = T.Ease((u - (up + .2f)) / (lower - .5f - up - .2f));
            float k = Mathf.Max(.12f, 1f - eaten), sway = 6f * Mathf.Sin(2f * Mathf.PI * ChewHz * (u - up));
            sprig.rotation = Quaternion.AngleAxis(sway, along) * sprig.rotation;
            sprig.localScale = new Vector3(scale, scale, scale * k);
        }

        // A sprig of browse along +z: a drooping stem with leaves either side (both faces), 1.1 m (the giraffe is 12.4 m).
        static Mesh SprigMesh()
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            // both faces, each lit from its own side (its normal from its own winding)
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                for (int side = 0; side < 2; side++)
                {
                    int i = verts.Count;
                    verts.AddRange(new[] { a, b, c, d });
                    var nn = (side == 0 ? Vector3.Cross(c - a, b - a) : Vector3.Cross(b - a, c - a)).normalized;
                    normals.AddRange(new[] { nn, nn, nn, nn });
                    uvs.AddRange(new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
                    if (side == 0) tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                    else tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                }
            }
            Vector3 Stem(float s) => new Vector3(0f, -.25f * s * s, SprigLength * s);
            const int Segments = 6;
            for (int k = 0; k < Segments; k++)
            {
                float s0 = (float)k / Segments, s1 = (float)(k + 1) / Segments;
                Vector3 p0 = Stem(s0), p1 = Stem(s1), w = new Vector3(.018f, 0f, 0f);
                Quad(p0 - w, p0 + w, p1 + w, p1 - w);
            }
            var rnd = new System.Random(7);
            for (int n = 0; n < 15; n++)
            {
                float s = .1f + .88f * n / 14f;
                Vector3 at = Stem(s);
                float side = n % 2 == 0 ? 1f : -1f, length = .24f + .08f * (float)rnd.NextDouble(), width = .11f + .04f * (float)rnd.NextDouble();
                var turn = Quaternion.Euler(-25f + 20f * (float)rnd.NextDouble(), side * (40f + 25f * (float)rnd.NextDouble()), side * 25f);
                Vector3 dir = turn * Vector3.forward, across = turn * Vector3.right * width * .5f;
                Vector3 mid = at + dir * (length * .5f), end = at + dir * length;
                Quad(at, mid - across, end, mid + across);
            }
            var mesh = new Mesh { name = "RM giraffe's sprig" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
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
