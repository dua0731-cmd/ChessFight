using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // R1072 12-18 (the user, a picture from under a lunging stall horse - its belly, a hoof at the lens: "목 빼는 나이트
    // 구간에 카메라가 이렇게 되는 버그가 있어"). The horses a device moves are see-through to the follow camera
    // (KnightStablesHorse.Solidify: CameraSeeThrough - the camera jerked in and out as a horse lunged past), so a camera
    // behind a piece knocked down at a horse's feet, or one the horse lunged out over, sat inside the horse. Now, while a
    // game camera's eye is inside a horse's space (its skin's box, 0.3 m round it), that horse is not drawn for that camera
    // - its shadow stays - and is drawn again for the next. Nothing of its colliders, its clock or the network changes.
    // Play only (the validation's pictures stand where they like). KnightStablesDressing adds it to every horse with
    // colliders of its own.
    public sealed class KnightStablesHorseHide : MonoBehaviour
    {
        const float Margin = .3f;

        static readonly List<KnightStablesHorseHide> all = new List<KnightStablesHorseHide>();
        static bool hooked;

        Renderer[] views = new Renderer[0];
        ShadowCastingMode[] modes = new ShadowCastingMode[0];
        Renderer skin;
        bool hidden;

        // How many it hides now (the checks read it).
        public static int Hidden { get { int n = 0; foreach (var h in all) if (h.hidden) n++; return n; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            all.Clear();
            if (hooked)
            {
                RenderPipelineManager.beginCameraRendering -= Begin;
                RenderPipelineManager.endCameraRendering -= End;
                hooked = false;
            }
        }

        public static int Make(Transform content)
        {
            if (!Application.isPlaying || content == null) return 0;
            int n = 0;
            foreach (var horse in content.GetComponentsInChildren<KnightStablesHorse>(true))
            {
                if (!horse.Solid || horse.GetComponent<KnightStablesHorseHide>() != null) continue;
                horse.gameObject.AddComponent<KnightStablesHorseHide>();
                n++;
            }
            if (n > 0) Debug.Log("[나이트 마구간 말 카메라] 카메라가 말 안에 들어가면 그 말을 안 그림: 말 " + n + "마리");
            return n;
        }

        void Awake()
        {
            var list = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                list.Add(r);
                if (skin == null && r is SkinnedMeshRenderer) skin = r;
            }
            views = list.ToArray();
            modes = new ShadowCastingMode[views.Length];
        }

        void OnEnable()
        {
            all.Add(this);
            if (!hooked)
            {
                RenderPipelineManager.beginCameraRendering += Begin;
                RenderPipelineManager.endCameraRendering += End;
                hooked = true;
            }
        }

        void OnDisable()
        {
            Show();
            all.Remove(this);
        }

        bool Holds(Vector3 eye)
        {
            if (skin == null || !skin.enabled || !skin.gameObject.activeInHierarchy) return false;
            var box = skin.bounds;
            box.Expand(2f * Margin);
            return box.Contains(eye);
        }

        void Hide()
        {
            if (hidden) return;
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] == null) continue;
                modes[i] = views[i].shadowCastingMode;
                if (modes[i] == ShadowCastingMode.Off) views[i].forceRenderingOff = true;   // no shadow of its own to keep
                else views[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            hidden = true;
        }

        void Show()
        {
            if (!hidden) return;
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] == null) continue;
                if (modes[i] == ShadowCastingMode.Off) views[i].forceRenderingOff = false;
                else views[i].shadowCastingMode = modes[i];
            }
            hidden = false;
        }

        static void Begin(ScriptableRenderContext context, Camera camera)
        {
            // R1127 ⑤: not the follow camera's round window (CameraCutaway), which takes models out for its own frame - two
            // scripts hiding and restoring the same model in one frame left it hidden
            if (camera == null || camera.cameraType != CameraType.Game || ChessFight.Game.CameraCutaway.IsWindow(camera)) return;
            Vector3 eye = camera.transform.position;
            foreach (var h in all)
                if (h != null && h.Holds(eye)) h.Hide();
        }

        static void End(ScriptableRenderContext context, Camera camera)
        {
            foreach (var h in all)
                if (h != null) h.Show();
        }
    }
}
