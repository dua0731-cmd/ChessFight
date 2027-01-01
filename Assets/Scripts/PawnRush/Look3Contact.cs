// JY's look (2026-12-27): whoever stands, rolls or lies on the still picture keeps the room's light off it where they touch it.
// The picture's light is baked without them; the sun's shadow they have from the shadow map, but in the shade they seemed to float.
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.VFX;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// Tells the hall picture's shaders (Look3Contact in Shaders/Look3/Look3Light.hlsl) where the nearest residents and
    /// rolling things are, each as one long ball. Reckoned per pixel, no picture of its own, so that it costs next to nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Look3Contact : MonoBehaviour
    {
        const int Most = 16;                                                   // LOOK3_WHO in Look3Light.hlsl
        const float Seen = 45f, Again = .5f;                                   // m from the eye, s between looks for new things
        // a resident: a metre tall, hips a quarter up (RagdollPawn.standHeight); the bell of its body, without the arms
        const float Tall = 1f, Hips = .256f, Round = .27f;

        /// <summary>Off: no such shade.</summary>
        public static bool On = true;
        /// <summary>Whatever else stands in the hall and is no resident and no rolling thing: whoever makes it adds it.</summary>
        public static readonly List<Renderer> Others = new List<Renderer>();

        static readonly int AtId = Shader.PropertyToID("_Look3WhoAt"), AxisId = Shader.PropertyToID("_Look3WhoAxis"), CountId = Shader.PropertyToID("_Look3WhoCount");
        static readonly Vector4[] at = new Vector4[Most], axis = new Vector4[Most];

        // Where a warning glows on the floor: orange light on the blue of the shade (GrandStairHallLight.SkyBlue) was pink.
        const int Warned = 6;                                                  // LOOK3_WARNED in Look3Light.hlsl
        static readonly int WarnId = Shader.PropertyToID("_Look3WarnAt"), WarnCountId = Shader.PropertyToID("_Look3WarnCount");
        static readonly Vector4[] warned = new Vector4[Warned];

        struct Ball { public Vector3 middle, way; public float half, round, far; }

        readonly List<Ball> balls = new List<Ball>();
        readonly List<Transform> residents = new List<Transform>();
        readonly List<Renderer> rolling = new List<Renderer>();
        readonly List<MeshRenderer> found = new List<MeshRenderer>();
        RollingSpawner[] spawners;
        Bounds room;
        float next, visited = -10f;

        void OnEnable()
        {
            spawners = transform.parent != null ? transform.parent.GetComponentsInChildren<RollingSpawner>(true) : new RollingSpawner[0];
            bool first = true;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) { if (first) room = r.bounds; else room.Encapsulate(r.bounds); first = false; }
            room.Expand(2f * Seen);
            RenderPipelineManager.beginCameraRendering += Begin;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            Shader.SetGlobalFloat(CountId, 0f);
            Shader.SetGlobalFloat(WarnCountId, 0f);
        }

        // Who is there, now and then, and only while someone looks at this hall.
        void Update()
        {
            float now = Time.unscaledTime;
            if (now < next || now - visited > 1f) return;
            next = now + Again;
            residents.Clear();
            foreach (var skin in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var who = skin.GetComponentInParent<ICharacterDriver>();
                var hips = who != null ? who.FollowTarget : null;
                if (hips != null && !residents.Contains(hips)) residents.Add(hips);
            }
            rolling.Clear();
            foreach (var spawner in spawners)
            {
                if (spawner == null) continue;
                spawner.GetComponentsInChildren(false, found);
                foreach (var r in found) if (r.GetComponentInParent<Rigidbody>() != null) rolling.Add(r);
            }
            for (int i = Others.Count - 1; i >= 0; i--) if (Others[i] == null) Others.RemoveAt(i);
        }

        void Begin(ScriptableRenderContext context, Camera camera)
        {
            balls.Clear();
            Vector3 eye = camera.transform.position;
            Warnings(eye);
            if (On && camera.cameraType != CameraType.Reflection && camera.cameraType != CameraType.Preview && room.Contains(eye))
            {
                visited = Time.unscaledTime;
                foreach (var hips in residents)
                {
                    if (hips == null || !hips.gameObject.activeInHierarchy) continue;
                    Vector3 up = hips.up;
                    Put(hips.position + up * (Tall * .5f - Hips), up, Tall * .52f, Round, eye);
                }
                foreach (var r in rolling) if (r != null && r.enabled && r.gameObject.activeInHierarchy) Box(r, eye);
                foreach (var r in Others) if (r != null && r.enabled && r.gameObject.activeInHierarchy) Box(r, eye);
            }
            if (balls.Count > Most) balls.Sort((a, b) => a.far.CompareTo(b.far));
            int count = Mathf.Min(balls.Count, Most);
            for (int k = 0; k < count; k++)
            {
                var b = balls[k];
                at[k] = new Vector4(b.middle.x, b.middle.y, b.middle.z, 1f / (b.half * b.half));
                axis[k] = new Vector4(b.way.x, b.way.y, b.way.z, 1f / (b.round * b.round));
            }
            if (count > 0) { Shader.SetGlobalVectorArray(AtId, at); Shader.SetGlobalVectorArray(AxisId, axis); }
            Shader.SetGlobalFloat(CountId, count);
        }

        void Warnings(Vector3 eye)
        {
            int count = 0;
            if (room.Contains(eye))
                foreach (var warning in VfxGroundWarn.All)
                {
                    if (count == Warned) break;                                // (the hall never has as many at a time)
                    if (warning.Shown <= 0f || !warning.gameObject.activeInHierarchy) continue;
                    Vector3 middle = warning.transform.position;
                    if (!room.Contains(middle)) continue;
                    warned[count++] = new Vector4(middle.x, middle.y, middle.z, warning.radius * warning.Shown);
                }
            if (count > 0) Shader.SetGlobalVectorArray(WarnId, warned);
            Shader.SetGlobalFloat(WarnCountId, count);
        }

        // Any other thing: its own box, along its longest side.
        void Box(Renderer r, Vector3 eye)
        {
            var box = r.localBounds;
            var t = r.transform;
            Vector3 size = Vector3.Scale(box.extents, t.lossyScale);
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            int along = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            float a = size[(along + 1) % 3], b = size[(along + 2) % 3], half = size[along], round = (a + b) * .5f;
            if (half < .15f) return;
            Vector3 way = along == 0 ? t.right : along == 1 ? t.up : t.forward;
            Put(t.TransformPoint(box.center), way, half > 2f * round ? half * 1.12f : half, Mathf.Max(.05f, round), eye);      // a roll is no ball: its ends would stand free
        }

        void Put(Vector3 middle, Vector3 way, float half, float round, Vector3 eye)
        {
            float far = (middle - eye).sqrMagnitude;
            if (far < Seen * Seen) balls.Add(new Ball { middle = middle, way = way, half = half, round = round, far = far });
        }
    }
}
