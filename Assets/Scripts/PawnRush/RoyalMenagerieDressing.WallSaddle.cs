using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The wall elephant's saddle (R1121, 2026-12-28, the user with a picture of the red box over its back: "블록아웃으로 된
    // 부분 코끼리랑 자연스럽게 이어지도록 해줘"; ArtSource/PawnRush/RoyalMenagerieModels/rm_z2_saddle.py). The cloth's top is the
    // builder's box, walked on and still; what hangs from it lies on the elephant's own back and flanks. The elephant sways
    // a few centimetres as it eats, so the cloth is bound to its back bone the more the lower it hangs: the skin neither
    // comes through it nor leaves it. A picture only (the box and the held face keep their colliders), on the clip that
    // already runs on the shared clock.
    public sealed partial class RoyalMenagerieDressing
    {
        // Heights in the section's frame: from SaddleStill up the cloth stands still, from SaddleGoes down it goes with the body.
        const float SaddleStill = 4.25f, SaddleGoes = 3.3f;

        // The renderer of the saddle bound to the elephant (null: no such model, or its elephant is not there).
        public SkinnedMeshRenderer WallSaddle { get; private set; }

        void BindWallSaddle(Transform frame, AnimalPose elephant)
        {
            var spine = elephant != null ? elephant.Bone("spine_02") : null;
            var pivots = FindAll("RM_Z2_Saddle (model)");
            if (spine == null || pivots.Count == 0) return;
            var still = pivots[0].GetComponentInChildren<MeshRenderer>(true);
            var filter = still != null ? still.GetComponent<MeshFilter>() : null;
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) return;
            // the back bone as the model was built on it: at rest, whatever pose the clip has it in now
            if (!MenagerieRest.World(MenagerieRest.Full(elephant.transform)).TryGetValue(spine, out var rest)) return;

            var own = still.transform;
            var mesh = Instantiate(filter.sharedMesh);
            mesh.name = filter.sharedMesh.name;
            var points = mesh.vertices;
            var weights = new BoneWeight[points.Length];
            Matrix4x4 toFrame = frame.worldToLocalMatrix * own.localToWorldMatrix;
            for (int i = 0; i < points.Length; i++)
            {
                float t = Mathf.Clamp01((SaddleStill - toFrame.MultiplyPoint3x4(points[i]).y) / (SaddleStill - SaddleGoes));
                t = t * t * (3f - 2f * t);
                weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f - t, boneIndex1 = 1, weight1 = t };
            }
            mesh.boneWeights = weights;
            mesh.bindposes = new[] { Matrix4x4.identity, rest.inverse * own.localToWorldMatrix };

            var go = still.gameObject;
            var materials = still.sharedMaterials;
            var shadows = still.shadowCastingMode;
            bool receives = still.receiveShadows;
            uint layers = still.renderingLayerMask;
            DestroyImmediate(still);
            DestroyImmediate(filter);
            var skin = go.AddComponent<SkinnedMeshRenderer>();      // the far half pairs with it by its name (.Lod.cs)
            skin.sharedMesh = mesh;
            skin.bones = new[] { own, spine };
            skin.rootBone = own;
            var box = mesh.bounds;
            box.Expand(box.size.magnitude * .04f);
            skin.localBounds = box;
            skin.sharedMaterials = materials;
            skin.shadowCastingMode = shadows;
            skin.receiveShadows = receives;
            skin.renderingLayerMask = layers;
            WallSaddle = skin;
            WallEars = elephant.gameObject.AddComponent<WallElephantEars>();
            WallEars.Configure(frame, elephant, MenagerieRest.Full(elephant.transform));
        }

        public WallElephantEars WallEars { get; private set; }

        // Its ears against that saddle: where it stands its ears hang clear of the cloth's front edge, but as it looks round
        // and fans them they swung up to 1.2 m back, through the saddle (its corner stood out of the ear). A real ear would
        // meet the cloth and be held there: each is turned forward about its root by as little as keeps it before the cloth,
        // after the elephant's own motion of the frame. Only drawn, and only this elephant.
        [DefaultExecutionOrder(1099)]
        public sealed class WallElephantEars : MonoBehaviour
        {
            const float Before = 60.42f, Most = 60f, Step = 3f;     // the section's z the ears stay north of; degrees
            const float Loose = .75f;                               // m beside its root: nearer, turning an ear hardly moves it
            Transform frame;
            readonly Transform[] roots = new Transform[2];
            readonly List<(Transform bone, Vector3 at)>[] points = { new List<(Transform, Vector3)>(), new List<(Transform, Vector3)>() };

            public Vector2 Held { get; private set; }      // how far each is held forward now (degrees; its left, its right)
            public float Turned { get; private set; }      // the most one was
            public float Through { get; private set; }     // the most one still reached past Before (m)
            public int Points => points[0].Count + points[1].Count;

            public void Configure(Transform f, AnimalPose elephant, SkinnedMeshRenderer skin)
            {
                frame = f;
                roots[0] = elephant.Bone("ear_01_l");
                roots[1] = elephant.Bone("ear_01_r");
                if (skin == null || skin.sharedMesh == null || !skin.sharedMesh.isReadable) return;
                var mesh = skin.sharedMesh;
                var bones = skin.bones;
                var bind = mesh.bindposes;
                var at = mesh.vertices;
                var weights = mesh.boneWeights;
                int seen = 0;
                for (int i = 0; i < at.Length && i < weights.Length; i++)
                {
                    int b = weights[i].boneIndex0;             // the heaviest first
                    if (b < 0 || b >= bones.Length || bones[b] == null || !bones[b].name.StartsWith("ear_", System.StringComparison.Ordinal)) continue;
                    if (weights[i].weight0 < .5f || seen++ % 4 != 0) continue;
                    int e = bones[b].name.EndsWith("_l", System.StringComparison.Ordinal) ? 0 : 1;
                    Vector3 p = bind[b].MultiplyPoint3x4(at[i]);
                    if (roots[e] == null) continue;
                    Vector3 off = frame.InverseTransformVector(bones[b].TransformPoint(p) - roots[e].position);
                    if (new Vector2(off.x, off.z).magnitude < Loose) continue;
                    points[e].Add((bones[b], p));
                }
            }

            void LateUpdate()
            {
                if (frame == null) return;
                Held = Vector2.zero;
                for (int e = 0; e < 2; e++)
                {
                    var root = roots[e];
                    if (root == null || points[e].Count == 0) continue;
                    Vector3 o = frame.InverseTransformPoint(root.position);
                    // the ear seen from above, about its root
                    seen.Clear();
                    float side = 0f;
                    foreach (var (bone, at) in points[e])
                    {
                        Vector3 p = frame.InverseTransformPoint(bone.TransformPoint(at)) - o;
                        seen.Add(new Vector2(p.x, p.z));
                        side += p.x;
                    }
                    float way = side < 0f ? 1f : -1f, room = Before - o.z;      // forward: clockwise from above for the west ear
                    float Back(float deg)
                    {
                        float a = deg * way * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a), least = float.MaxValue;
                        foreach (var p in seen) least = Mathf.Min(least, p.y * c - p.x * s);
                        return room - least;                                    // how far it reaches past the edge
                    }
                    if (Back(0f) <= 0f) continue;
                    float hi = Step;
                    while (hi < Most && Back(hi) > 0f) hi += Step;
                    float lo = hi - Step;
                    for (int i = 0; i < 8 && Back(hi) <= 0f; i++)
                    {
                        float mid = .5f * (lo + hi);
                        if (Back(mid) > 0f) lo = mid; else hi = mid;
                    }
                    root.rotation = Quaternion.AngleAxis(hi * way, frame.up) * root.rotation;
                    Held += e == 0 ? new Vector2(hi, 0f) : new Vector2(0f, hi);
                    Turned = Mathf.Max(Turned, hi);
                    Through = Mathf.Max(Through, Back(hi));
                }
            }

            readonly List<Vector2> seen = new List<Vector2>(256);
        }
    }
}
