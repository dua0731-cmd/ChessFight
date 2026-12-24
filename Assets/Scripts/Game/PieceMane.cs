using System;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// The knight's mane sways (R1171; dy 12-24: "나이트는 이제 뒤에 갈기를 막 움직일 때마다 부드럽게 움직이도록 리깅하고
    /// 싶었었고"). Its six tufts hang on bones of their own under the head, Mane1 at the brow to Mane6 at the nape, each with a
    /// child at its end (Mane1Tip...). The end of a tuft is a soft spring behind the place where the head holds it: it lags,
    /// swings past and settles, pulls a little at its neighbours, and streams in the air that it runs through. A tuft only
    /// turns about its root, so its shape stays the model's.
    /// Drawing only: it touches no physics and sends nothing, and no emote film moves these bones. A match, the menus and the
    /// emotes use the same component, on the object of the skin.
    /// In a baked body the mane's bind poses come after the pawn's own bones (PieceModelBaker): <see cref="Fit"/> gives a skin
    /// the bones for them. A body without a mane has the pawn's bones alone, and nothing here runs for it.
    /// </summary>
    [DefaultExecutionOrder(280)]   // after the skeleton (100), the emotes (200) and the effects (210) have placed the head
    public sealed class PieceMane : MonoBehaviour
    {
        public const int Tufts = 6;

        // Swings a second and how fast they die down, from the brow to the nape: the small tufts in front are quicker.
        static readonly float[] Swings = { 2.4f, 2.1f, 1.8f, 1.6f, 1.6f, 1.6f }, Damping = { .24f, .22f, .20f, .20f, .21f, .22f };
        const float Neighbour = 60f;     // the pull towards the tufts beside it (1/s^2)
        const float Air = 1.3f;          // how hard the air holds an end back (1/s)
        const float Farthest = .7f;      // how far an end may leave its place, over the tuft's length
        const float Clear = .55f;        // how much of its way out from the neck a tuft keeps: it never dips into it
        const float Step = 1f / 240f, LongestFrame = .1f;
        const float Jump = 1.5f, FastestHead = 60f;   // farther than that in one frame (m; m/s) and it was put there: no swing

        Transform head;
        readonly Transform[] bones = new Transform[Tufts];
        readonly Quaternion[] still = new Quaternion[Tufts];
        readonly Vector3[] root = new Vector3[Tufts], tuft = new Vector3[Tufts];   // where it hangs and from there to its end, at rest, in the head's space
        Vector3 outward;                                       // away from the neck, in the head's space
        readonly Vector3[] end = new Vector3[Tufts], speed = new Vector3[Tufts], home = new Vector3[Tufts], was = new Vector3[Tufts];
        readonly Vector3[] offset = new Vector3[Tufts];
        bool settled;

        /// <summary>A mesh that this skin can wear: made for its own bones, or for them and a mane.</summary>
        public static bool CanWear(SkinnedMeshRenderer skin, Mesh mesh)
        {
            int more = mesh.bindposes.Length - Array.FindAll(skin.bones, b => !IsTuft(b)).Length;
            return more == 0 || more == Tufts;
        }

        /// <summary>Puts a mesh on a skin, and the bones of its mane under the skin's head if it has one. The last one's are gone.</summary>
        public static void Fit(SkinnedMeshRenderer skin, Mesh mesh)
        {
            Transform[] had = skin.bones, own = Array.FindAll(had, b => !IsTuft(b));
            foreach (PieceMane old in skin.GetComponents<PieceMane>()) Remove(old);
            foreach (Transform bone in had)
                if (IsTuft(bone)) Remove(bone.gameObject);
            skin.sharedMesh = mesh;
            Matrix4x4[] poses = mesh != null ? mesh.bindposes : new Matrix4x4[0];
            int at = HeadOf(own);
            if (poses.Length != own.Length + Tufts || at < 0)
            {
                if (had.Length != own.Length) skin.bones = own;
                return;
            }
            var bones = new Transform[poses.Length];
            own.CopyTo(bones, 0);
            Vector3[] ends = Ends(mesh, poses, own.Length);
            for (int k = 0; k < Tufts; k++)
            {
                Transform bone = Child(own[at], "Mane" + (k + 1), poses[at].MultiplyPoint3x4(Root(poses[own.Length + k])));
                Child(bone, bone.name + "Tip", ends[k]);
                bones[own.Length + k] = bone;
            }
            skin.bones = bones;
            Follow(skin);
        }

        /// <summary>Lets a skin's mane sway if its bones are there already (an emote's model brings them in its file).</summary>
        public static void Follow(SkinnedMeshRenderer skin)
        {
            if (Array.FindAll(skin.bones, IsTuft).Length == Tufts) skin.gameObject.AddComponent<PieceMane>();
        }

        /// <summary>The bind pose of a tuft that is rooted at a point of the mesh and turned as the head is.</summary>
        public static Matrix4x4 Pose(Matrix4x4 headPose, Vector3 root) => Matrix4x4.Translate(-headPose.MultiplyPoint3x4(root)) * headPose;

        /// <summary>A mesh whose vertices were scaled about a point: the roots of its mane go with them.</summary>
        public static void ScaleRoots(SkinnedMeshRenderer skin, Mesh mesh, Vector3 about, float scale)
        {
            Transform[] own = Array.FindAll(skin.bones, b => !IsTuft(b));
            Matrix4x4[] poses = mesh.bindposes;
            int at = HeadOf(own);
            if (poses.Length != own.Length + Tufts || at < 0) return;
            for (int k = own.Length; k < poses.Length; k++) poses[k] = Pose(poses[at], about + (Root(poses[k]) - about) * scale);
            mesh.bindposes = poses;
        }

        /// <summary>Mane1 to Mane6: 0 to 5; -1 for any other bone.</summary>
        public static int TuftOf(string bone) =>
            bone.Length == 5 && bone.StartsWith("Mane", StringComparison.Ordinal) && bone[4] >= '1' && bone[4] < '1' + Tufts ? bone[4] - '1' : -1;

        static bool IsTuft(Transform bone) => bone != null && TuftOf(bone.name) >= 0;

        static int HeadOf(Transform[] bones) => Array.FindIndex(bones, b => b != null && b.name.EndsWith("Head", StringComparison.Ordinal));

        static Vector3 Root(Matrix4x4 pose) => pose.inverse.GetColumn(3);

        // Where each tuft ends, in its own bone's space: straight on from the root through the middle of what the bone alone
        // holds, as far as that reaches.
        static Vector3[] Ends(Mesh mesh, Matrix4x4[] poses, int first)
        {
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            var ends = new Vector3[Tufts];
            for (int i = 0; i < vertices.Length; i++)
                if (weights[i].boneIndex0 >= first && weights[i].weight0 > .99f)
                    ends[weights[i].boneIndex0 - first] += poses[weights[i].boneIndex0].MultiplyPoint3x4(vertices[i]);
            var reach = new float[Tufts];
            for (int k = 0; k < Tufts; k++) ends[k] = ends[k].normalized;
            for (int i = 0; i < vertices.Length; i++)
            {
                int k = weights[i].boneIndex0 - first;
                if (k >= 0) reach[k] = Mathf.Max(reach[k], Vector3.Dot(ends[k], poses[k + first].MultiplyPoint3x4(vertices[i])));
            }
            for (int k = 0; k < Tufts; k++) ends[k] *= reach[k];
            return ends;
        }

        static Transform Child(Transform parent, string name, Vector3 at)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = at;
            return child;
        }

        static void Remove(UnityEngine.Object thing)
        {
            if (Application.isPlaying) Destroy(thing);
            else DestroyImmediate(thing);
        }

        void Awake()
        {
            foreach (Transform bone in GetComponent<SkinnedMeshRenderer>().bones)
            {
                int k = bone != null ? TuftOf(bone.name) : -1;
                Transform tip = k >= 0 ? bone.Find(bone.name + "Tip") : null;
                if (tip == null) continue;
                bones[k] = bone;
                root[k] = bone.localPosition;
                still[k] = bone.localRotation;
                tuft[k] = bone.localRotation * tip.localPosition;
                outward += tuft[k];
            }
            outward = outward.normalized;
            enabled = Array.TrueForAll(bones, b => b != null);
            if (enabled) head = bones[0].parent;
        }

        void OnEnable() => settled = false;

        void LateUpdate()
        {
            float frame = Mathf.Min(Time.deltaTime, LongestFrame);
            if (frame <= 0f) return;   // the game stands still
            for (int k = 0; k < Tufts; k++) home[k] = head.TransformPoint(root[k] + tuft[k]);
            if (!settled || (home[0] - was[0]).magnitude > Mathf.Max(Jump, FastestHead * frame))
            {
                for (int k = 0; k < Tufts; k++)
                {
                    end[k] = was[k] = home[k];
                    speed[k] = Vector3.zero;
                }
                settled = true;
            }
            Swing(frame);
            for (int k = 0; k < Tufts; k++)
            {
                Turn(k);
                was[k] = home[k];
            }
        }

        // The ends go after their places, which move on evenly from where they were a frame ago.
        void Swing(float frame)
        {
            int steps = Mathf.CeilToInt(frame / Step);
            float dt = frame / steps;
            for (int s = 1; s <= steps; s++)
            {
                for (int k = 0; k < Tufts; k++) offset[k] = end[k] - Vector3.Lerp(was[k], home[k], (float)s / steps);
                for (int k = 0; k < Tufts; k++)
                {
                    float w = 2f * Mathf.PI * Swings[k];
                    Vector3 pull = -w * w * offset[k] - 2f * Damping[k] * w * (speed[k] - (home[k] - was[k]) / frame) - Air * speed[k];
                    if (k > 0) pull += Neighbour * (offset[k - 1] - offset[k]);
                    if (k < Tufts - 1) pull += Neighbour * (offset[k + 1] - offset[k]);
                    speed[k] += pull * dt;
                    end[k] += speed[k] * dt;
                }
            }
        }

        // The tuft points at its end; one that has gone far is drawn nearer to its place, and none goes into the neck.
        void Turn(int k)
        {
            Vector3 gone = end[k] - home[k];
            float most = Farthest * (home[k] - head.TransformPoint(root[k])).magnitude, far = gone.magnitude;
            if (far > 1e-6f) gone *= most * (float)Math.Tanh(far / most) / far;
            Vector3 to = head.InverseTransformPoint(home[k] + gone) - root[k];
            float missing = Clear * Vector3.Dot(tuft[k], outward) - Vector3.Dot(to, outward);
            if (missing > 0f) to += outward * missing;
            bones[k].localRotation = Quaternion.FromToRotation(tuft[k], to) * still[k];
        }
    }
}
