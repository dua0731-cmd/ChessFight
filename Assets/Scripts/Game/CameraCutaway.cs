using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.Game
{
    // R1127 ④ (12-21, the user: "카메라 컷오프가 필요할 것 같아. 현재 구현된 장애물 구간들을 보면 좁은 공간을 이동하는 부분이
    // 많아. 가려진 부분만 한 번더 그리는 실루엣 방식으로 갈지, 동그란 창을 내어 플레이어 캐릭터를 보이게 할지 생각해서
    // 구현해줘"). The follow camera's round window: when the piece is hidden by obstacles, a circle round it shows the
    // scene without them - the piece, the floor and the things round it, lit as they are - so the camera need not come in
    // to them.
    //
    // Chosen over a silhouette (the piece's outline drawn again over what hides it): in the courses' narrow places the
    // player has to see the ledge, the rung, the gap next to the piece, not only the piece - a silhouette shows the body
    // alone, on a wall. And the window needs nothing from the maps' own materials (some 150 shaders): it is a second
    // camera.
    //
    // R1127 ⑤ (12-21, the user after playing ④ in the King's Cabinet: "첨부 이미지처럼 되는 곳이 있고 안되는 곳이 있어 …
    // 컷오프가 되는 기준을 명확히 해야 해"). ④ cut with the second camera's near plane, CutAhead (0.5 m) in front of the
    // piece: what stood within 0.5 m of the piece (a railing it leans on, a cabin's side, a shelf beside the aisle) was not
    // cut, and the floor in front of the piece was cut away with the rest - a black band under the piece where the view
    // went under the floor. Now the second camera draws the scene as the follow camera does, with only the obstacles that
    // hide the piece taken out (CameraSight.Look: what each thing is - an obstacle is cut, a wall, a slab or the floor
    // never; their drawn models are shadows only for that camera's frame, so their shadows stay). Kept KeepCut s after a
    // line last met them, so the hole does not flicker as the lines pass a corner.
    //
    // How: the second camera (a child of the follow camera: the same place, field of view and layers) draws, into a small
    // texture, only the square round the circle (its projection cropped to it). In the follow camera's own frame (after
    // the transparent things, before post processing: the grading and bloom are the same over it) a full-screen triangle
    // lays that texture over the pixels inside the circle whose surface is nearer than the piece (its depth + Behind).
    // Soft edge, faded in and out.
    //
    // When (R1127 ⑤): it opens once, for OnAfter s, at least OpenCuts of the piece's six points are seen only through
    // obstacles - or one, with at most OpenClear in plain view; it closes once none has been for OffAfter s. Never with the
    // piece nearer than MinDepth. The second camera draws only while the window shows (an extra, narrow view of the scene
    // with its shadows - the cost to watch on a weak machine).
    public sealed class CameraCutaway
    {
        // Off: no window, and the camera comes in to every wall as in R1127 ③ (a switch for comparing).
        public static bool On = true;

        // The piece's floor line is FloorUp over its feet, which are FeetBelow under its steady point (OrbitCamera.SteadyPoint,
        // the hips' height); the window's centre CentreUp over that point; no window for a piece nearer than MinDepth.
        public const float FloorUp = .15f, FeetBelow = .26f, MinDepth = 1.2f, CentreUp = .2f;
        // The circle: WorldRadius m round its centre, kept between MinRadius and MaxRadius of the screen's height; its soft
        // edge Edge of the radius. What it lays over: surfaces nearer than the piece's depth + Behind (m).
        const float WorldRadius = 1.3f, MinRadius = .1f, MaxRadius = .3f, Edge = .25f, Behind = .3f;
        // When it shows (points of six; seconds), how fast it fades (s), how long an obstacle stays out after its last line.
        const int OpenCuts = 2, OpenClear = 3;
        const float OnAfter = .08f, OffAfter = .35f, FadeIn = .12f, FadeOut = .25f, KeepCut = .4f;
        const string ShaderPath = "Gfx/CameraCutaway";

        static readonly int TexId = Shader.PropertyToID("_CutTex");
        static readonly int RectId = Shader.PropertyToID("_CutRect");
        static readonly int CircleId = Shader.PropertyToID("_CutCircle");
        static readonly int DepthId = Shader.PropertyToID("_CutDepth");
        static readonly List<Camera> windows = new List<Camera>();
        static Shader shader;
        static bool looked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            On = true;
            windows.Clear();
        }

        // Whether the window can be drawn here: switched on, the URP and the window's shader there.
        public static bool Works
        {
            get
            {
#if CF_URP
                if (!On) return false;
                if (!looked)
                {
                    looked = true;
                    shader = Resources.Load<Shader>(ShaderPath);
                    if (shader == null || !shader.isSupported)
                        Debug.LogWarning("[CameraCutaway] the window's shader (Resources/" + ShaderPath + ") is missing or unsupported: no window");
                }
                return shader != null && shader.isSupported;
#else
                return false;
#endif
            }
        }

        // Whether `camera` draws a round window (what hides models for a game camera's frame leaves it alone:
        // KnightStablesHorseHide).
        public static bool IsWindow(Camera camera) => camera != null && windows.Contains(camera);

        readonly Camera view;
        Camera window;
        RenderTexture target;
        Material material;
        Mesh triangle;
        bool showing, hooked;
        float fade, onTime, offTime, cutDepth;
        Vector3 centre;
        // the obstacles' models and when a line last met them; those out for the second camera's frame, and how they were
        readonly List<Renderer> found = new List<Renderer>();
        readonly Dictionary<Renderer, float> kept = new Dictionary<Renderer, float>();
        readonly List<Renderer> dropped = new List<Renderer>();
        readonly List<Renderer> hidden = new List<Renderer>();
        readonly List<ShadowCastingMode> modes = new List<ShadowCastingMode>();

        public CameraCutaway(Camera view) { this.view = view; }

        // How far the window is faded in (0..1), and how many models it takes out.
        public float Fade => fade;
        public int Hiding => kept.Count;

        // Each frame, once the follow camera is placed: what hides the piece (`body`: its steady point; `right`: the view's
        // right) from `eye`, the window eased in or out and drawn.
        public void Frame(Vector3 eye, Vector3 body, Vector3 right, Transform own, float dt)
        {
            Show();   // (a second camera's frame that never ended leaves nothing out)
            if (view == null) return;
            float depth = Vector3.Dot(body - eye, view.transform.forward);
            if (!Works || depth < MinDepth) { Stop(); return; }
            found.Clear();
            CameraSight.Look(eye, body, right, view.transform.up, own, showing, found, out int clear, out int cuts, out _);
            float now = Time.unscaledTime;
            foreach (var r in found) kept[r] = now;
            dropped.Clear();
            foreach (var pair in kept)
                if (pair.Key == null || now - pair.Value > KeepCut) dropped.Add(pair.Key);
            foreach (var r in dropped) kept.Remove(r);
            if (!showing)
            {
                onTime = cuts >= OpenCuts || (cuts > 0 && clear <= OpenClear) ? onTime + dt : 0f;
                if (onTime >= OnAfter) { showing = true; offTime = 0f; }
            }
            else
            {
                offTime = cuts == 0 ? offTime + dt : 0f;
                if (offTime >= OffAfter) { showing = false; onTime = 0f; }
            }
            fade = Mathf.MoveTowards(fade, showing ? 1f : 0f, dt / (showing ? FadeIn : FadeOut));
            if (fade <= 0f || kept.Count == 0)
            {
                if (fade <= 0f) kept.Clear();
                Rest();
                return;
            }
            centre = body + Vector3.up * CentreUp;
            cutDepth = depth + Behind;
            if (!Ready()) { Stop(); return; }
            if (!window.gameObject.activeSelf) window.gameObject.SetActive(true);
            // Bounds round the camera itself (the mesh's are huge): never culled, nor hidden by what hides the piece.
            Graphics.DrawMesh(triangle, Matrix4x4.Translate(view.transform.position), material, FirstLayer(view.cullingMask), view, 0, null, false, false);
        }

        // No window, at once (the free camera, no piece, the camera in close).
        public void Stop()
        {
            showing = false;
            fade = onTime = offTime = 0f;
            kept.Clear();
            Rest();
        }

        // The second camera off while nothing is shown.
        void Rest()
        {
            Show();
            if (window != null && window.gameObject.activeSelf) window.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            Show();
            if (hooked)
            {
                RenderPipelineManager.beginCameraRendering -= Begin;
                RenderPipelineManager.endCameraRendering -= End;
            }
            hooked = false;
            if (window != null)
            {
                windows.Remove(window);
                Object.Destroy(window.gameObject);
            }
            if (target != null) { target.Release(); Object.Destroy(target); }
            if (material != null) Object.Destroy(material);
            if (triangle != null) Object.Destroy(triangle);
            window = null;
            target = null;
            material = null;
            triangle = null;
            kept.Clear();
        }

        bool Ready()
        {
            if (shader == null) return false;
            if (material == null) material = new Material(shader) { name = "Camera cutaway", hideFlags = HideFlags.HideAndDontSave };
            if (triangle == null)
            {
                // Three vertices; the shader places them over the whole screen by their index.
                triangle = new Mesh { name = "Camera cutaway triangle", hideFlags = HideFlags.HideAndDontSave };
                triangle.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
                triangle.triangles = new[] { 0, 1, 2 };
                triangle.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            }
            // The texture: the square round the largest circle at the screen's own resolution.
            int side = Mathf.Clamp(Mathf.RoundToInt(view.pixelHeight * 2f * MaxRadius), 128, 1024);
            if (target == null || target.width != side)
            {
                if (window != null) window.targetTexture = null;
                if (target != null) { target.Release(); Object.Destroy(target); }
                target = new RenderTexture(side, side, 24, RenderTextureFormat.DefaultHDR)
                {
                    name = "Camera cutaway",
                    useMipMap = false,
                    antiAliasing = 1,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                target.Create();
                material.SetTexture(TexId, target);
                if (window != null) window.targetTexture = target;
            }
            if (window == null) MakeWindow();
            return window != null;
        }

        void MakeWindow()
        {
            var go = new GameObject("Camera cutaway window");
            go.SetActive(false);
            go.transform.SetParent(view.transform, false);
            window = go.AddComponent<Camera>();
            window.CopyFrom(view);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            window.depth = view.depth - 1f;   // drawn before the follow camera, which reads it
            window.targetTexture = target;
            window.useOcclusionCulling = false;   // what the follow camera's eye cannot see is the point
            window.allowMSAA = false;
            window.allowHDR = true;
            window.allowDynamicResolution = false;
            window.stereoTargetEye = StereoTargetEyeMask.None;
#if CF_URP
            var data = window.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderType = CameraRenderType.Base;
                data.renderPostProcessing = false;   // the follow camera grades it with the rest of its frame
                data.antialiasing = AntialiasingMode.None;
                data.renderShadows = true;
                data.requiresColorOption = CameraOverrideOption.Off;
                data.requiresDepthOption = CameraOverrideOption.Off;
                data.stopNaN = false;
                data.dithering = false;
                var main = view.GetUniversalAdditionalCameraData();
                if (main != null)
                {
                    data.volumeLayerMask = main.volumeLayerMask;
                    data.volumeTrigger = main.volumeTrigger;
                }
            }
#endif
            windows.Add(window);
            if (!hooked)
            {
                RenderPipelineManager.beginCameraRendering += Begin;
                RenderPipelineManager.endCameraRendering += End;
            }
            hooked = true;
        }

        // Just before the second camera draws (every script has moved the follow camera by then): its projection, the
        // square round the circle, what the follow camera's frame needs to lay it in, and the obstacles out. The follow
        // camera itself always draws everything.
        void Begin(ScriptableRenderContext context, Camera camera)
        {
            if (camera == view) { Show(); return; }
            if (camera != window || window == null || view == null || material == null) return;
            Vector3 c = view.WorldToViewportPoint(centre);
            float fov = view.fieldOfView, aspect = view.aspect, near = view.nearClipPlane, far = view.farClipPlane;
            if (c.z < MinDepth || aspect <= 0f)
            {
                material.SetVector(DepthId, Vector4.zero);   // nothing laid in this frame
                return;
            }
            float tanY = Mathf.Tan(fov * .5f * Mathf.Deg2Rad);
            float radius = Mathf.Clamp(WorldRadius / (2f * c.z * tanY), MinRadius, MaxRadius);
            var size = new Vector2(2f * radius / aspect, 2f * radius);
            var min = new Vector2(c.x - size.x * .5f, c.y - size.y * .5f);
            window.fieldOfView = fov;
            window.nearClipPlane = near;
            window.farClipPlane = far;
            window.cullingMask = view.cullingMask;
            window.clearFlags = view.clearFlags;
            window.backgroundColor = view.backgroundColor;
            // The view's projection with the square [min, min + size] (viewport) stretched to the whole texture.
            var crop = Matrix4x4.identity;
            crop.m00 = 1f / size.x;
            crop.m03 = -(2f * c.x - 1f) / size.x;
            crop.m11 = 1f / size.y;
            crop.m13 = -(2f * c.y - 1f) / size.y;
            window.projectionMatrix = crop * Matrix4x4.Perspective(fov, aspect, near, far);
            material.SetVector(RectId, new Vector4(min.x, min.y, size.x, size.y));
            material.SetVector(CircleId, new Vector4(c.x, c.y, radius, aspect));
            material.SetVector(DepthId, new Vector4(cutDepth, 0f, fade, Edge));
            Hide();
        }

        void End(ScriptableRenderContext context, Camera camera)
        {
            if (camera == window) Show();
        }

        // The obstacles' models as shadows only (one with no shadow of its own: not drawn at all) for the second camera's
        // frame. One already shadows only or not drawn is left as it is (another script's - its own restore puts it back).
        void Hide()
        {
            if (hidden.Count > 0) return;
            foreach (var r in kept.Keys)
            {
                if (r == null || !r.enabled || r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                hidden.Add(r);
                modes.Add(r.shadowCastingMode);
                if (r.shadowCastingMode == ShadowCastingMode.Off) r.forceRenderingOff = true;
                else r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        void Show()
        {
            for (int i = 0; i < hidden.Count; i++)
            {
                var r = hidden[i];
                if (r == null) continue;
                if (modes[i] == ShadowCastingMode.Off) r.forceRenderingOff = false;
                else r.shadowCastingMode = modes[i];
            }
            hidden.Clear();
            modes.Clear();
        }

        static int FirstLayer(int mask)
        {
            for (int i = 0; i < 32; i++)
                if ((mask & (1 << i)) != 0) return i;
            return 0;
        }
    }
}
