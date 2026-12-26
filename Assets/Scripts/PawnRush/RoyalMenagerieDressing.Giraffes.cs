using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // A giraffe's drawn bones (R1121, 12-25: made again - RoyalMenagerieTimes.Giraffes): every bone of the model put where the
    // giraffe's own sums have it on the device's clock, the same sums its solid parts ride. No clips any more: they were baked
    // beside the judged neck and did not lie on it while it rose and came down. Drawn a physics step behind, as the parts are
    // (bodies drawn between their last two steps), so the feet of a pawn riding the neck stay on the skin.
    // The sprig of browse in its mouth (12-22) is kept: pulled out of the rack as the neck rises, hanging from the mouth's
    // corner, eaten down to a stub; since 12-25 a short one at each bite too.
    [DefaultExecutionOrder(1090)]
    public sealed class GiraffeMotion : MonoBehaviour
    {
        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it

        int index;
        Transform stand;                 // the giraffe's own frame: between its hooves, on the pen's floor, facing the beach
        Renderer[] drawn = Array.Empty<Renderer>();
        Transform[] bones = Array.Empty<Transform>();           // as GirBone
        Quaternion[] rest = Array.Empty<Quaternion>();          // their turns at rest in that frame

        const float SprigLength = 1.1f;
        Transform sprig;
        static Mesh sprigMesh;
        static Material sprigMat;

        public int Index => index;
        public bool Live { get; private set; }
        public float Phase { get; private set; }        // where in its cycle it is drawn (s)
        public int Bones { get; private set; }          // of the model, found
        public float Swing { get; private set; }        // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public string Now => Live ? "cycle " + Phase.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s" : "-";
        public Transform Stand => stand;
        public Transform Head => bones.Length > 0 ? bones[T.GirHead] : null;
        public Transform Jaw => bones.Length > 0 ? bones[T.GirJaw] : null;
        public Transform Sprig => sprig;
        public float SprigShown { get; private set; }   // seconds of a cycle the sprig has shown up there (a check's)
        public float ChewMost { get; private set; }     // the most the jaw has opened while chewing (degrees)
        public Vector3 MouthTip { get; private set; }
        public T.GirPose Pose { get; private set; }     // what is drawn now

        public double DrawnClock => ObstacleClock.Now - (Application.isPlaying ? Time.fixedDeltaTime : 0f);

        public void Configure(int giraffe, Transform frame, Transform model)
        {
            index = giraffe;
            stand = frame;
            drawn = model.GetComponentsInChildren<Renderer>(true);
            var byName = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            var full = MenagerieRest.Full(model);
            var world = MenagerieRest.World(full);
            bones = new Transform[T.GirBones];
            rest = new Quaternion[T.GirBones];
            Bones = 0;
            for (int b = 0; b < bones.Length; b++)
            {
                if (!byName.TryGetValue(T.GirBone[b], out bones[b])) { bones[b] = null; continue; }
                Bones++;
                // from the bind poses: the skin at rest, whatever the FBX came in standing in
                Quaternion turn = bones[b].rotation;
                if (world.TryGetValue(bones[b], out var m) && m.GetColumn(2).sqrMagnitude > 1e-12f) turn = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
                rest[b] = Quaternion.Inverse(stand.rotation) * turn;
            }
            // The culling box round every pose, not the rest pose's: the lowered neck reaches 2.3 m past it, and from its
            // back the neck went out of the picture with the body behind the camera.
            foreach (var r in drawn)
            {
                if (!(r is SkinnedMeshRenderer skin)) continue;
                var root = skin.rootBone != null ? skin.rootBone : skin.transform;
                var box = new Bounds(root.InverseTransformPoint(stand.TransformPoint(new Vector3(0f, 5.3f, 1.9f))), Vector3.zero);
                for (int c = 0; c < 8; c++)
                    box.Encapsulate(root.InverseTransformPoint(stand.TransformPoint(new Vector3((c & 1) == 0 ? -2f : 2f, (c & 2) == 0 ? -.2f : 11f, (c & 4) == 0 ? -2.9f : 6.7f))));
                skin.localBounds = box;
            }
            MakeSprig();
        }

        void LateUpdate()
        {
            if (stand == null || bones.Length == 0) return;
            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (seen) Draw(DrawnClock);
        }

        public void Draw(double time)
        {
            var pose = T.GirPoseAt(index, time);
            Pose = pose;
            Phase = T.GirPhase(index, time, out _);
            Vector3 at = stand.position;
            Quaternion turn = stand.rotation;
            // the belly's breath: the middle of the back swells, what hangs on it does not
            if (bones[T.GirSpine + 1] != null) bones[T.GirSpine + 1].localScale = Vector3.one * pose.Breath;
            if (bones[T.GirSpine + 2] != null) bones[T.GirSpine + 2].localScale = Vector3.one / pose.Breath;
            for (int b = 0; b < bones.Length; b++)
            {
                if (bones[b] == null) continue;
                bones[b].SetPositionAndRotation(at + turn * pose.At[b], turn * pose.Turn[b] * rest[b]);
                if (!PoseUnseen) continue;
                float d = Quaternion.Angle(Quaternion.identity, pose.Turn[b]);
                if (d > Swing) { Swing = d; SwingBone = T.GirBone[b]; }
            }
            MouthTip = at + turn * pose.Of(T.GirJaw, T.GirLips);
            if (pose.Chew > .9f) ChewMost = Mathf.Max(ChewMost, Quaternion.Angle(pose.Turn[T.GirHead], pose.Turn[T.GirJaw]));
            PlaceSprig(pose, at, turn, Phase);
            Live = true;
        }

        // The sprig: at each bite a short one, then from the neck's rise (pulled out of the rack) to just before it goes down
        // again, eaten down to a stub.
        void PlaceSprig(T.GirPose pose, Vector3 at, Quaternion turn, float u)
        {
            if (sprig == null) return;
            float rise = T.GirDown, up = rise + T.GirRise, lower = up + T.GirUp;
            bool browse = u > rise - .3f && u < lower - .3f;
            float bite = T.GirBiteAge(index, u, Pose.Cycle);
            bool shown = browse || bite >= .38f && bite < .98f;
            if (sprig.gameObject.activeSelf != shown) sprig.gameObject.SetActive(shown);
            if (!shown) return;
            if (PoseUnseen && browse) SprigShown = Mathf.Max(SprigShown, u - (rise - .3f));
            // at the mouth's corner (its lips' tip, back 0.05 m, out to its left), out to the side and drooping
            Vector3 tip = pose.Of(T.GirJaw, T.GirLips), along = (tip - pose.At[T.GirJaw]).normalized;
            Vector3 left = Vector3.Cross(along, Vector3.up).normalized;
            Vector3 outward = (left * .85f - along * .25f + Vector3.down * .35f).normalized;
            float chew = pose.Chew * Mathf.Sin(2f * Mathf.PI * 1.2f * (u - up));
            float k = browse ? Mathf.Max(.12f, 1f - T.Ease((u - (up + .2f)) / (lower - .5f - up - .2f))) * T.Ease((u - (rise - .3f)) / .25f + .15f)
                             : .5f * (1f - T.Ease((bite - .55f) / .4f)) + .06f;
            sprig.SetPositionAndRotation(at + turn * (tip - along * .05f + left * .1f), turn * Quaternion.AngleAxis(6f * chew, along) * Quaternion.LookRotation(outward, Vector3.up));
            sprig.localScale = new Vector3(Mathf.Min(1f, .35f + k), Mathf.Min(1f, .35f + k), k);
        }

        void MakeSprig()
        {
            sprig = new GameObject("RM giraffe's sprig").transform;
            sprig.SetParent(stand, false);
            sprig.gameObject.AddComponent<MeshFilter>().sharedMesh = sprigMesh != null ? sprigMesh : (sprigMesh = SprigMesh());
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

        // A sprig of browse along +z: a drooping stem with leaves either side (both faces), 1.1 m (the giraffe is 10.6 m).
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
    }
}
