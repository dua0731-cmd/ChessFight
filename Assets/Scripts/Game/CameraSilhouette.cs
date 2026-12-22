using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.Game
{
    // R1127 ⑥ (12-22, the user: "이전에 카메라 컷오프로 원형 창을 내는 방식으로 구현했었는데, 이거 대신 실루엣만 보이게
    // 하는 식으로 수정해줘"). Replaces the round window of ④ ⑤ (CameraCutaway, gone): what stands between the follow camera
    // and the piece stays as it is, and the piece is drawn again over it as one flat, see-through shape - its silhouette.
    //
    // How: each frame, once the follow camera is placed, the piece's models (its skinned mesh baked for the frame - the
    // pose is final by then, RagdollVisualSync runs before the camera - and any plain mesh under it) are drawn twice more,
    // in the follow camera's own frame only (Graphics.DrawMesh with that camera), after the opaque things and the sky,
    // before the transparent ones, with Resources/Gfx/CameraSilhouette:
    //   1. mark (queue MarkQueue): no colour; where the piece's own surface is the nearest thing (depth test LessEqual,
    //      pulled MarkPull towards the eye against the bake's rounding), stencil bit SeenBit - its visible pixels;
    //   2. fill (queue FillQueue): the colour Tint where the piece is behind something (depth test Greater, pulled Pull
    //      towards the eye along its line of sight, so it keeps its place on the screen and only its depth changes: what
    //      stands less than Pull in front of the piece's surface does not count - the floor its feet sink a little into),
    //      not on its visible pixels (SeenBit) and once a pixel (DrawnBit): its parts behind one another are one shape.
    // Every pixel of the piece that something hides shows. Which hiding things bring the camera in is CameraSight's
    // (R1127 ⑤'s rule kept: walls, broad slabs and the floor do; obstacles do not - the silhouette shows the piece).
    // Not with the camera nearer the piece than MinDepth (its body is not drawn for the camera within 0.7 m).
    public sealed class CameraSilhouette : System.IDisposable
    {
        // Off: no silhouette, and the camera comes in to whatever hides the piece, as in R1127 ③ (a switch for comparing).
        public static bool On = true;
        // The silhouette's colour; its alpha is how much it covers what hides the piece.
        public static Color Tint = new Color(.55f, .85f, 1f, .6f);

        // The nearest the camera may be (m); how far in front of the piece's surface a thing must stand to hide it (m);
        // the mark's own pull (m).
        public const float MinDepth = 1.2f, Pull = .25f, MarkPull = .02f;
        // The stencil bits (URP leaves the low four to the user; the motion vectors' pass for XR takes 1): the piece seen,
        // the silhouette drawn. The render queues: after the sky (the opaque range ends at 2500), before the transparent
        // things (3000), so glass and effects still lie over it.
        const int SeenBit = 8, DrawnBit = 4, MarkQueue = 2990, FillQueue = 2995, OpaqueLast = 2500;
        // How often the piece's models are listed again (s): a piece's model swapped in, a marker added.
        const float Relist = 1f;
        const string ShaderPath = "Gfx/CameraSilhouette";

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int PullId = Shader.PropertyToID("_Pull");
        static readonly int ZTestId = Shader.PropertyToID("_ZTest");
        static readonly int ColorMaskId = Shader.PropertyToID("_ColorMask");
        static readonly int RefId = Shader.PropertyToID("_StencilRef");
        static readonly int ReadId = Shader.PropertyToID("_StencilRead");
        static readonly int WriteId = Shader.PropertyToID("_StencilWrite");
        static readonly int CompId = Shader.PropertyToID("_StencilComp");
        static readonly List<Material> materials = new List<Material>();
        static Shader shader;
        static bool looked, warnedUnreadable;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            On = true;
            Tint = new Color(.55f, .85f, 1f, .6f);
            warnedUnreadable = false;
        }

        // Whether the silhouette can be drawn here: switched on, a render pipeline (the URP) and the shader there.
        public static bool Works
        {
            get
            {
                if (!On || GraphicsSettings.currentRenderPipeline == null) return false;
                if (!looked)
                {
                    looked = true;
                    shader = Resources.Load<Shader>(ShaderPath);
                    if (shader == null || !shader.isSupported)
                        Debug.LogWarning("[CameraSilhouette] the silhouette's shader (Resources/" + ShaderPath + ") is missing or unsupported: no silhouette");
                }
                return shader != null && shader.isSupported;
            }
        }

        readonly Camera view;
        Material mark, fill;
        Transform root;
        float listedAt = float.NegativeInfinity;
        readonly List<Renderer> found = new List<Renderer>();
        readonly List<Renderer> models = new List<Renderer>();
        readonly Dictionary<SkinnedMeshRenderer, Mesh> baked = new Dictionary<SkinnedMeshRenderer, Mesh>();

        public CameraSilhouette(Camera view) { this.view = view; }

        // Each frame, once the follow camera is placed at `eye`: the piece (`body`: its steady point; `own`: its root)
        // drawn again for the silhouette.
        public void Frame(Vector3 eye, Vector3 body, Transform own)
        {
            if (view == null || own == null || !Works || (eye - body).sqrMagnitude < MinDepth * MinDepth) return;
            if (own != root || Time.unscaledTime >= listedAt + Relist) List(own);
            if (mark == null) Make();
            fill.SetColor(ColorId, Tint);
            foreach (var r in models)
            {
                if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy
                    || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                Mesh mesh;
                Matrix4x4 matrix;
                if (r is SkinnedMeshRenderer skin)
                {
                    var from = skin.sharedMesh;
                    if (from == null) continue;
                    if (!from.isReadable)
                    {
                        if (!warnedUnreadable)
                            Debug.LogWarning("[CameraSilhouette] the piece's mesh " + from.name + " is not readable (Read/Write off): no silhouette for it");
                        warnedUnreadable = true;
                        continue;
                    }
                    if (!baked.TryGetValue(skin, out mesh) || mesh == null)
                    {
                        mesh = new Mesh { name = "Camera silhouette (baked)", hideFlags = HideFlags.HideAndDontSave };
                        mesh.MarkDynamic();
                        baked[skin] = mesh;
                    }
                    // Baked in the renderer's own space, its scale left out of the vertices, so drawn with its whole matrix:
                    // the pieces' renderers are scaled 100 (a rig in centimetres). The first version left the scale out
                    // here too and drew the silhouette a hundredth of the piece's size (12-22, "아예 컷오프 기능이 사라졌는데?").
                    skin.BakeMesh(mesh, true);
                    matrix = skin.transform.localToWorldMatrix;
                }
                else
                {
                    if (!r.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
                    mesh = filter.sharedMesh;
                    matrix = r.localToWorldMatrix;
                }
                int layer = r.gameObject.layer;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    Graphics.DrawMesh(mesh, matrix, mark, layer, view, s, null, false, false, false);
                    Graphics.DrawMesh(mesh, matrix, fill, layer, view, s, null, false, false, false);
                }
            }
        }

        public void Dispose()
        {
            Gone(mark);
            Gone(fill);
            mark = fill = null;
            foreach (var mesh in baked.Values) Gone(mesh);
            baked.Clear();
            models.Clear();
            root = null;
        }

        // The piece's models: its mesh renderers whose materials are all opaque (not its name plate, effects or trails).
        void List(Transform own)
        {
            if (own != root)
            {
                foreach (var mesh in baked.Values) Gone(mesh);
                baked.Clear();
            }
            root = own;
            listedAt = Time.unscaledTime;
            models.Clear();
            own.GetComponentsInChildren(false, found);
            foreach (var r in found)
                if ((r is SkinnedMeshRenderer || r is MeshRenderer) && Opaque(r)) models.Add(r);
            found.Clear();
        }

        static bool Opaque(Renderer r)
        {
            r.GetSharedMaterials(materials);
            bool opaque = materials.Count > 0;
            foreach (var m in materials)
                if (m == null || m.renderQueue > OpaqueLast) opaque = false;
            materials.Clear();
            return opaque;
        }

        void Make()
        {
            mark = new Material(shader) { name = "Camera silhouette (mark)", hideFlags = HideFlags.HideAndDontSave, renderQueue = MarkQueue };
            mark.SetFloat(PullId, MarkPull);
            mark.SetFloat(ZTestId, (float)CompareFunction.LessEqual);
            mark.SetFloat(ColorMaskId, 0f);
            mark.SetFloat(RefId, SeenBit);
            mark.SetFloat(ReadId, 255f);
            mark.SetFloat(WriteId, SeenBit);
            mark.SetFloat(CompId, (float)CompareFunction.Always);
            fill = new Material(shader) { name = "Camera silhouette (fill)", hideFlags = HideFlags.HideAndDontSave, renderQueue = FillQueue };
            fill.SetFloat(PullId, Pull);
            fill.SetFloat(ZTestId, (float)CompareFunction.Greater);
            fill.SetFloat(ColorMaskId, 15f);
            // drawn where neither bit is set: (ref & read) = DrawnBit > (stencil & read) only for 0, as SeenBit > DrawnBit
            fill.SetFloat(RefId, DrawnBit);
            fill.SetFloat(ReadId, SeenBit | DrawnBit);
            fill.SetFloat(WriteId, DrawnBit);
            fill.SetFloat(CompId, (float)CompareFunction.Greater);
            fill.SetColor(ColorId, Tint);
        }

        static void Gone(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
