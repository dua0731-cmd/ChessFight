using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1259: a giant pawn as every PC draws it (RagdollPawn.Giant.cs): the small body's own skin and bones once more, many times bigger,
    /// grown from its feet, its shivers smoothed out. The small body itself is not drawn meanwhile. And the camera of the one who is it.
    /// </summary>
    [DefaultExecutionOrder(120)]   // after the bones (RagdollVisualSync, 100), before the cameras (150)
    public sealed class GiantPawnBody : MonoBehaviour
    {
        static readonly Dictionary<RagdollPawn, GiantPawnBody> all = new Dictionary<RagdollPawn, GiantPawnBody>();

        RagdollPawn pawn;
        SkinnedMeshRenderer source, copy;
        Mesh worn;
        Transform[] from = new Transform[0], to = new Transform[0];
        Vector3[] rel;
        Quaternion[] rot;
        bool fresh = true;
        float floor, shown = 1f;
        int hipsAt = -1;

        /// <summary>Its feet, and how tall it is now.</summary>
        public Vector3 Feet { get; private set; }
        public float Scale => shown;
        /// <summary>Where its own player's camera looks: over its shoulders.</summary>
        public Vector3 Shoulders { get; private set; }

        public static GiantPawnBody Of(RagdollPawn p) => p != null && all.TryGetValue(p, out var b) && b != null ? b : null;

        public static void Begin(RagdollPawn p)
        {
            var body = Of(p);
            if (body == null)
            {
                var go = new GameObject("Giant pawn");
                body = go.AddComponent<GiantPawnBody>();
                body.pawn = p;
                all[p] = body;
            }
            body.fresh = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void HookCamera()
        {
            all.Clear();
            OrbitCamera.BodyWiden = Back;
            OrbitCamera.Within = Inside;
        }

        static RagdollPawn asked;
        static Transform askedBody;

        /// <summary>The giant a camera follows, or null.</summary>
        public static GiantPawnBody Followed(Transform body)
        {
            if (all.Count == 0 || body == null) return null;
            if (body != askedBody || asked == null) { askedBody = body; asked = body.GetComponentInParent<RagdollPawn>(); }
            return Of(asked);
        }

        static Vector2 Back(Transform body)
        {
            var g = Followed(body);
            if (g == null || g.shown < 1.02f) return Vector2.zero;
            // While it swells the camera is on its way to where the full size needs it: else it would be inside the body.
            float s = g.pawn != null && g.pawn.GiantNow && g.pawn.GiantAge < GiantFeel.Grow ? Mathf.Lerp(g.shown, g.pawn.GiantPeak, 0.85f) : g.shown;
            return new Vector2(9f * Mathf.Clamp01((s - 1f) / 6f), Mathf.Max(0.01f, 0.72f * (s - 1f)));
        }

        static readonly RaycastHit[] behind = new RaycastHit[24];

        // (what it could break stands in the camera's way until it is broken)
        static bool Stands(Collider c) => c != null && !c.isTrigger && !RagdollPawn.ColliderOwner.ContainsKey(c) && !(c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic);

        /// <summary>A giant's camera looks through everything but stays in the hall; back through the doorway only as far as nothing stands there.</summary>
        static float Inside(Transform body, Vector3 pivot, Vector3 back, float reach)
        {
            var g = Followed(body);
            var hall = LateHelp.Hall;
            if (g == null || g.shown < 1.02f || hall == null) return reach;
            Vector3 p = hall.InverseTransformPoint(pivot), d = hall.InverseTransformDirection(back);
            var box = LateHelp.HallBox;
            const float skin = 0.6f;
            float far = reach;
            bool door = false;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(d[i]) < 1e-4f) continue;
                float wall = d[i] > 0f ? box.max[i] - skin : box.min[i] + skin;
                float to = Mathf.Max(0f, (wall - p[i]) / d[i]);
                if (to < far) { far = to; door = i == 2 && d.z < 0f; }
            }
            if (door)
            {
                float from = Mathf.Max(0f, far - 1f), left = Mathf.Min(reach - from, 14f);
                int n = Physics.SphereCastNonAlloc(pivot + back * from, 0.5f, back, behind, left, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) if (behind[i].distance < left && Stands(behind[i].collider)) left = behind[i].distance;
                far = Mathf.Max(far, from + left);
            }
            return Mathf.Max(0.6f, far);
        }

        void Dress()
        {
            source = pawn.skin;
            if (source == null) return;
            if (copy == null)
            {
                copy = gameObject.AddComponent<SkinnedMeshRenderer>();
                copy.updateWhenOffscreen = true;
                copy.shadowCastingMode = ShadowCastingMode.On;
            }
            foreach (var t in to) if (t != null) Destroy(t.gameObject);
            worn = source.sharedMesh;
            from = source.bones;
            to = new Transform[from.Length];
            rel = new Vector3[from.Length];
            rot = new Quaternion[from.Length];
            Transform root = null;
            for (int i = 0; i < from.Length; i++)
            {
                to[i] = new GameObject("Bone " + i).transform;
                to[i].SetParent(transform, false);
                if (from[i] == source.rootBone) root = to[i];
            }
            copy.sharedMesh = worn;
            copy.bones = to;
            copy.rootBone = root != null ? root : (to.Length > 0 ? to[0] : transform);
            copy.sharedMaterials = source.sharedMaterials;
            copy.gameObject.layer = source.gameObject.layer;
            copy.renderingLayerMask = source.renderingLayerMask;
            copy.lightProbeUsage = source.lightProbeUsage;
            copy.quality = SkinQuality.Bone4;
            fresh = true;
        }

        void LateUpdate()
        {
            if (pawn == null || !pawn.GiantNow)
            {
                End();
                return;
            }
            if (source == null || source != pawn.skin || source.sharedMesh != worn) Dress();
            if (source == null) return;
            float dt = Time.deltaTime, s = shown = pawn.GiantScale, might = GiantFeel.Might(s);
            source.forceRenderingOff = true;
            copy.enabled = source.enabled;

            Vector3 hips = pawn.Hips.transform.position;
            float ground = RagdollPawn.GiantGround(hips, hips.y - pawn.standHeight, s);
            floor = fresh ? ground : Mathf.Lerp(floor, ground, 1f - Mathf.Exp(-12f * dt));
            float lift = Mathf.Max(0f, hips.y - floor - pawn.standHeight - 0.015f);
            var under = new Vector3(hips.x, floor + lift, hips.z);
            float k = fresh ? 1f : 1f - Mathf.Exp(-dt / Mathf.Lerp(0.012f, 0.05f, might));
            Feet = new Vector3(hips.x, floor, hips.z);
            Vector3 root = Feet + Vector3.up * (lift * GiantFeel.Lift(s));
            for (int i = 0; i < from.Length; i++)
            {
                if (from[i] == null) continue;
                Vector3 r = from[i].position - under;
                rel[i] = fresh ? r : Vector3.Lerp(rel[i], r, k);
                rot[i] = fresh ? from[i].rotation : Quaternion.Slerp(rot[i], from[i].rotation, k);
                to[i].SetPositionAndRotation(root + rel[i] * s, rot[i]);
                to[i].localScale = from[i].lossyScale * s;
            }
            fresh = false;
            Shoulders = root + Vector3.up * (0.74f * s + 0.26f);
        }

        void End()
        {
            if (source != null) source.forceRenderingOff = false;
            if (pawn != null) all.Remove(pawn);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (source != null) source.forceRenderingOff = false;
            if (pawn != null && all.TryGetValue(pawn, out var b) && b == this) all.Remove(pawn);
        }
    }
}
