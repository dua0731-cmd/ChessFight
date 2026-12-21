using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.Game
{
    // R1127 ④ (12-21, the user: "카메라 컷오프가 필요할 것 같아. 현재 구현된 장애물 구간들을 보면 좁은 공간을 이동하는 부분이
    // 많아. 가려진 부분만 한 번더 그리는 실루엣 방식으로 갈지, 동그란 창을 내어 플레이어 캐릭터를 보이게 할지 생각해서
    // 구현해줘"). The follow camera's round window: when the piece is hidden from where the camera stands, a circle round
    // it shows what lies past the things in between - the piece, the floor and the obstacles round it, lit as they are -
    // so the camera need not come in to the wall (CameraSight.Windowed lets it stay out).
    //
    // Chosen over a silhouette (the piece's outline drawn again over what hides it): in the courses' narrow places the
    // player has to see the ledge, the rung, the gap next to the piece, not only the piece - a silhouette shows the body
    // alone, on a wall. And the window needs nothing from the maps' own materials (some 150 shaders): it is a second
    // camera.
    //
    // How: a second camera (a child of the follow camera: the same place, field of view and layers) draws, into a small
    // texture, only the square round the circle (its projection cropped to it) and only what lies past a plane CutAhead
    // in front of the piece (its near plane) - so nothing between the camera and the piece is in it. In the follow
    // camera's own frame (after the transparent things, before post processing: the grading and bloom are the same over
    // it) a full-screen triangle lays that texture over the pixels inside the circle whose surface is in front of that
    // plane and over the floor line (FloorUp over the piece's feet: the floor in front of the piece stays). Soft edge,
    // faded in and out.
    //
    // When: of the piece's six points (CameraSight) OnSeen or fewer seen for OnAfter s turns it on, OffSeen or more for
    // OffAfter s turns it off; never with the piece nearer than MinDepth. The second camera draws only while the window
    // shows (an extra, narrow view of the scene with its shadows - the cost to watch on a weak machine).
    public sealed class CameraCutaway
    {
        // Off: no window, and the camera comes in to walls as in R1127 ③ (a switch for comparing).
        public static bool On = true;

        // The window's cut: this far in front of the piece (m, view depth); the floor line this high over its feet, which
        // are FeetBelow under its steady point (OrbitCamera.SteadyPoint, the hips' height); no window for a piece nearer
        // than MinDepth.
        public const float CutAhead = .5f, FloorUp = .15f, FeetBelow = .26f, MinDepth = 1.2f;
        // The circle: WorldRadius m round a point CentreUp over the steady point, kept between MinRadius and MaxRadius of
        // the screen's height; its soft edge Edge of the radius.
        const float WorldRadius = 1.3f, CentreUp = .2f, MinRadius = .1f, MaxRadius = .3f, Edge = .25f;
        // When it shows (points of six seen; seconds) and how fast it fades (s).
        const int OnSeen = 3, OffSeen = 5;
        const float OnAfter = .08f, OffAfter = .35f, FadeIn = .12f, FadeOut = .25f;
        const string ShaderPath = "Gfx/CameraCutaway";

        static readonly int TexId = Shader.PropertyToID("_CutTex");
        static readonly int RectId = Shader.PropertyToID("_CutRect");
        static readonly int CircleId = Shader.PropertyToID("_CutCircle");
        static readonly int DepthId = Shader.PropertyToID("_CutDepth");
        static readonly int RayId = Shader.PropertyToID("_CutRay");
        static Shader shader;
        static bool looked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => On = true;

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

        readonly Camera view;
        Camera window;
        RenderTexture target;
        Material material;
        Mesh triangle;
        bool showing, hooked;
        float fade, onTime, offTime;
        Vector3 centre;
        float floorLine;

        public CameraCutaway(Camera view) { this.view = view; }

        // How far the window is faded in (0..1).
        public float Fade => fade;

        // Each frame, once the follow camera is placed: whether the piece (`body`: its steady point; `right`: the view's
        // right) is hidden from `eye`, the window eased in or out and drawn.
        public void Frame(Vector3 eye, Vector3 body, Vector3 right, Transform own, float dt)
        {
            if (view == null) return;
            float depth = Vector3.Dot(body - eye, view.transform.forward);
            if (!Works || depth < MinDepth) { Stop(); return; }
            int seen = CameraSight.SeenCount(eye, body, right, own);
            if (!showing)
            {
                onTime = seen <= OnSeen ? onTime + dt : 0f;
                if (onTime >= OnAfter) { showing = true; offTime = 0f; }
            }
            else
            {
                offTime = seen >= OffSeen ? offTime + dt : 0f;
                if (offTime >= OffAfter) { showing = false; onTime = 0f; }
            }
            fade = Mathf.MoveTowards(fade, showing ? 1f : 0f, dt / (showing ? FadeIn : FadeOut));
            if (fade <= 0f) { Rest(); return; }
            centre = body + Vector3.up * CentreUp;
            floorLine = body.y - FeetBelow + FloorUp;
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
            Rest();
        }

        // The second camera off while nothing is shown.
        void Rest()
        {
            if (window != null && window.gameObject.activeSelf) window.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            if (hooked) RenderPipelineManager.beginCameraRendering -= Begin;
            hooked = false;
            if (window != null) Object.Destroy(window.gameObject);
            if (target != null) { target.Release(); Object.Destroy(target); }
            if (material != null) Object.Destroy(material);
            if (triangle != null) Object.Destroy(triangle);
            window = null;
            target = null;
            material = null;
            triangle = null;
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
            if (!hooked) RenderPipelineManager.beginCameraRendering += Begin;
            hooked = true;
        }

        // Just before the second camera draws (every script has moved the follow camera by then): its projection, the
        // square round the circle, and what the follow camera's frame needs to lay it in.
        void Begin(ScriptableRenderContext context, Camera camera)
        {
            if (camera != window || window == null || view == null || material == null) return;
            var t = view.transform;
            Vector3 c = view.WorldToViewportPoint(centre);
            float fov = view.fieldOfView, aspect = view.aspect, far = view.farClipPlane;
            if (c.z < MinDepth || aspect <= 0f)
            {
                material.SetVector(DepthId, Vector4.zero);   // nothing laid in this frame
                return;
            }
            float tanY = Mathf.Tan(fov * .5f * Mathf.Deg2Rad);
            float radius = Mathf.Clamp(WorldRadius / (2f * c.z * tanY), MinRadius, MaxRadius);
            var size = new Vector2(2f * radius / aspect, 2f * radius);
            var min = new Vector2(c.x - size.x * .5f, c.y - size.y * .5f);
            float near = Mathf.Max(view.nearClipPlane, c.z - CutAhead);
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
            material.SetVector(DepthId, new Vector4(near, floorLine, fade, Edge));
            material.SetVector(RayId, new Vector4(t.position.y, t.forward.y, t.right.y * tanY * aspect, t.up.y * tanY));
        }

        static int FirstLayer(int mask)
        {
            for (int i = 0; i < 32; i++)
                if ((mask & (1 << i)) != 0) return i;
            return 0;
        }
    }
}
