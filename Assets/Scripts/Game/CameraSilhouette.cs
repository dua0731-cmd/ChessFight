using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.Game
{
    // R1127 ⑥ (12-22, the user: "이전에 카메라 컷오프로 원형 창을 내는 방식으로 구현했었는데, 이거 대신 실루엣만 보이게
    // 하는 식으로 수정해줘"). Replaces the round window of ④ ⑤ (CameraCutaway, gone): what stands between the follow camera
    // and the piece stays as it is, and the piece is drawn again over it as one flat, see-through shape - its silhouette.
    //
    // How: each frame, once the follow camera is placed, the piece's models are taken as they stand (its skinned mesh baked
    // for the frame - the pose is final by then, RagdollVisualSync runs before the camera - and any plain mesh under it).
    // As that camera's own frame begins to be drawn they are drawn three times more in it alone (Graphics.DrawMesh with
    // that camera), after the opaque things and the sky, before the transparent ones, with Resources/Gfx/CameraSilhouette:
    //   1. mark (queue MarkQueue): no colour; where nothing hides the piece's nearest surface (depth test LessEqual),
    //      stencil bit SeenBit;
    //   2. fill (queue FillQueue): the colour Tint where the piece is behind something (depth test Greater), not on SeenBit
    //      (else its far parts - the other arm, behind what lies on the near one - were painted there) and once a pixel
    //      (DrawnBit): its parts behind one another are one shape;
    //   3. edge (queue EdgeQueue): the same rule, grown EdgeWidth out along its normals on the screen: a thin dark line
    //      round the fill, on what hides the piece only. The light fill reads on dark walls and wood, the dark line on
    //      bright marble and the pale devices, where the fill alone was faint (12-22, the pictures from Unity).
    // All three are pulled towards the eye along their line of sight (they keep their place on the screen, only their depth
    // changes): what stands less than that in front of the piece does not hide it. With something of the place on its sight
    // lines (CameraSight.Covered, and CoverHold longer: no flicker running along posts) that is PullLow at its lowest part -
    // the floor its feet sink a little into - and PullHigh over it, so a rail or a board it is pressed against hides it too;
    // with nothing there PullLow all over it (another piece's hands on it). A rope or a chain that a skill winds round it
    // would be painted over by so little: with something of a skill's on it (SkillsUnder, Roped) it is Pull, and only what
    // begins right in front of the piece (within CoverNear) brings the short ones back. (12-24, in Unity: with that rule for
    // every place the banquet's timpanist, a figure without a collider the pawn stood half inside, left a hole in it.)
    // The draws are asked for as the camera's frame begins, not in LateUpdate: a draw asked for lasts for one render only
    // (12-22 in Unity: one render request took LateUpdate's), and so it is there too when a paused Editor draws the view again.
    // R1241 (12-31, the user: "지금 언제는 파랗게 뜨고, 언제는 반투명해져. 파랗게 되는건 없애고 반투명하게 되는걸로 통일해서"): the fill
    // lays down no colour any more, only its bit. Where the piece is hidden it is drawn again in its own materials, blended
    // over what hides it (Again), with the edge round it as before: always PropShare of the prop and the rest the piece,
    // whether the prop is whole (a wall, a prop that has not begun to fade) or see-through (CameraFade).
    // Every pixel of the piece that something hides shows. Which hiding things bring the camera in is CameraSight's
    // (R1127 ⑤'s rule kept: walls, broad slabs and the floor do; obstacles do not - the silhouette shows the piece).
    // Not with the camera nearer the piece than MinDepth (its body is not drawn for the camera within 0.7 m).
    public sealed class CameraSilhouette : System.IDisposable
    {
        // Off: no silhouette, and the camera comes in to whatever hides the piece, as in R1127 ③ (a switch for comparing).
        public static bool On = true;
        // The edge's colour; its alpha is how much it covers what hides the piece (0: none).
        static readonly Color FirstEdge = new Color(.03f, .08f, .2f, .85f);
        public static Color Edge = FirstEdge;
        // How far the edge is grown out, in pixels of a screen 1080 high (the line it leaves is about 2 wide).
        public const float EdgeWidth = 2.5f;

        // R1239 (12-31, the user: "컷오프로 푸른 색이 되니 뭔가 어색한 느낌", then of the picture with the pawn's outline: "이런 식으로
        // 테두리 있는게 나은 것 같아"; "폰도 결국 물체 뒤에 있는거니까 투명도를 살짝 낮추면 더 좋을 것 같아 … 물체 뒤에 있다는 것만
        // 느껴지면 돼"): how much of what hides the piece lies over it.
        public const float PropShare = .28f;
        // Something on the way is drawn see-through in this frame (CameraFade), and how much is left of it.
        public bool Through;
        public float Left = 1f;
        // The own look left out (the check's masks).
        public static bool Bare;
        static readonly int SeenId = Shader.PropertyToID("_Seen"), SeenSrcId = Shader.PropertyToID("_SeenSrc"), SeenDstId = Shader.PropertyToID("_SeenDst"),
                            SeenRefId = Shader.PropertyToID("_SeenRef"), SeenCompId = Shader.PropertyToID("_SeenComp");

        // The nearest the camera may be (m). How far in front of the piece's surface a thing must stand to hide it (m): PullLow;
        // with something of the place on its sight lines PullLow up to LowTo above its lowest point and PullHigh from HighFrom
        // up, in between by height. With a skill's rope on it Pull, and of the place only what begins within CoverNear of its
        // middle counts for the other two (its body reaches 0.3 m out, so what begins further off hides it by Pull too). How
        // long the place goes on counting once it has left the sight lines, and the rope once it is gone (s).
        // (Pull: the skills' ropes and chains lie up to 0.36 m from the piece's middle; worked out on the pawn's mesh, at
        // 0.25 m the sides of its body still showed through them, at 0.4 m next to nothing does.)
        public const float MinDepth = 1.2f, Pull = .4f, PullLow = .25f, PullHigh = .05f, LowTo = .06f, HighFrom = .14f, CoverNear = .8f, CoverHold = .3f;
        // The stencil bits (URP leaves the low four to the user; the motion vectors' pass for XR takes 1): the piece seen,
        // the silhouette drawn. The render queues: after the sky (the opaque range ends at 2500), before the transparent
        // things (3000), so glass and effects still lie over it.
        const int SeenBit = 8, DrawnBit = 4, MarkQueue = 2970, FillQueue = 2972, EdgeQueue = 2997, HoleQueue = 2988, OpaqueLast = 2500;
        // How often the piece's models are listed again (s): a piece's model swapped in, a marker added; and how often a
        // skill's rope is looked for on it.
        const float Relist = 1f, Relook = .1f;
        const string ShaderPath = "Gfx/CameraSilhouette";

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int PullId = Shader.PropertyToID("_Pull");
        static readonly int PullHighId = Shader.PropertyToID("_PullHigh");
        static readonly int RiseId = Shader.PropertyToID("_Rise");
        static readonly int GrowId = Shader.PropertyToID("_Grow");
        static readonly int ZTestId = Shader.PropertyToID("_ZTest");
        static readonly int ColorMaskId = Shader.PropertyToID("_ColorMask");
        static readonly int RefId = Shader.PropertyToID("_StencilRef");
        static readonly int ReadId = Shader.PropertyToID("_StencilRead");
        static readonly int WriteId = Shader.PropertyToID("_StencilWrite");
        static readonly int CompId = Shader.PropertyToID("_StencilComp");
        static readonly List<Material> materials = new List<Material>();
        // What the skills' effects are drawn under (SkillsUnder).
        static readonly List<Transform> skills = new List<Transform>();
        static Shader shader;
        static bool looked, warnedUnreadable;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            On = true;
            Bare = false;
            Edge = FirstEdge;
            warnedUnreadable = false;
            skills.Clear();
        }

        // The skills' effects are drawn under `root` (RagdollLab's SkillInkKit tells): an opaque one on the piece - a rope, a
        // chain - lies on it and is no part of the place.
        public static void SkillsUnder(Transform root)
        {
            skills.RemoveAll(t => t == null);
            if (root != null && !skills.Contains(root)) skills.Add(root);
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

        // A model of the piece as it stands in this frame.
        struct Stand { public Renderer from; public Mesh mesh; public Matrix4x4 matrix; public int layer; }

        readonly Camera view;
        Material mark, fill, edge;
        Transform root;
        float listedAt = float.NegativeInfinity;
        readonly List<Renderer> found = new List<Renderer>();
        readonly List<Renderer> models = new List<Renderer>();
        readonly Dictionary<SkinnedMeshRenderer, Mesh> baked = new Dictionary<SkinnedMeshRenderer, Mesh>();
        // What stands for the silhouette, and the frame it was taken in.
        readonly List<Stand> stands = new List<Stand>();
        readonly List<Vector3> points = new List<Vector3>();
        int takenIn = -1;
        // Whether something of the place is on the piece's sight lines (last seen there at `coveredAt`), and the height of
        // the piece's lowest point then (world, m). Whether a skill's rope is on it (looked for last at `lookedAt`, seen last
        // at `ropedAt`).
        bool covered, roped;
        float coveredAt = float.NegativeInfinity, low;
        float lookedAt = float.NegativeInfinity, ropedAt = float.NegativeInfinity;

        public CameraSilhouette(Camera view)
        {
            this.view = view;
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        // Each frame, once the follow camera is placed at `eye`: the piece (`body`: its steady point; `own`: its root) as it
        // stands, for the silhouette drawn in this frame. A frame without this call has none.
        public void Frame(Vector3 eye, Vector3 body, Transform own)
        {
            stands.Clear();
            takenIn = Time.frameCount;
            if (view == null || own == null || !Works || (eye - body).sqrMagnitude < MinDepth * MinDepth) return;
            if (own != root || Time.unscaledTime >= listedAt + Relist) List(own);
            if (mark == null) Make();
            bool rope = Roped();
            if (rope && !roped) coveredAt = float.NegativeInfinity;   // (what stood further off no longer counts, nor is it held)
            roped = rope;
            if (CameraSight.Covered(eye, body, view.transform.right, own, roped ? CoverNear : float.PositiveInfinity)) coveredAt = Time.time;
            covered = Time.time - coveredAt < CoverHold;
            low = float.PositiveInfinity;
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
                    if (covered) low = Mathf.Min(low, Lowest(mesh, matrix.GetRow(1)));
                }
                else
                {
                    if (!r.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
                    mesh = filter.sharedMesh;
                    matrix = r.localToWorldMatrix;
                    low = Mathf.Min(low, r.bounds.min.y);
                }
                stands.Add(new Stand { from = r, mesh = mesh, matrix = matrix, layer = r.gameObject.layer });
            }
        }

        // The follow camera's frame begins to be drawn: the silhouette asked for in it.
        void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (camera != view || stands.Count == 0 || takenIn != Time.frameCount) return;
            edge.SetColor(ColorId, Edge);
            Reach(mark);
            Reach(fill);
            Reach(edge);
            // (the mark and the fill come before the faded props lay their depth (CameraFade, 2980): nothing of them hides the piece)
            if (Through)
            {
                // seen: what nothing but a faded prop stands in front of (a hair's pull: the baked skin is not quite the drawn one)
                mark.SetFloat(PullId, .015f);
                mark.SetFloat(PullHighId, .015f);
            }
            if (!Bare)
            {
                // (behind a faded prop some of it shows already: so much more of it that the prop is left its share)
                if (Through) Again(seen, HoleQueue, 1f - PropShare / Mathf.Max(Left, PropShare));
                Again(hidden, HoleQueue + 3, 1f - PropShare);
            }
            foreach (var one in stands)
            {
                if (one.mesh == null) continue;
                for (int s = 0; s < one.mesh.subMeshCount; s++)
                {
                    Graphics.DrawMesh(one.mesh, one.matrix, mark, one.layer, view, s, null, false, false, false);
                    Graphics.DrawMesh(one.mesh, one.matrix, fill, one.layer, view, s, null, false, false, false);
                    if (Edge.a > 0f) Graphics.DrawMesh(one.mesh, one.matrix, edge, one.layer, view, s, null, false, false, false);
                }
            }
        }

        // The piece drawn again on the pixels of one stencil bit: their depth thrown to the far end, its nearest surface's depth (an arm
        // before the body is not blended over it), then copies of its own materials, `share` of the way.
        sealed class Layer
        {
            public int bit;
            public Material hole, depth;
            public readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
        }
        readonly Layer seen = new Layer { bit = SeenBit }, hidden = new Layer { bit = DrawnBit };
        MaterialPropertyBlock block;

        void Again(Layer layer, int queue, float share)
        {
            if (layer.hole == null)
            {
                var hole = layer.hole = new Material(shader) { name = "Camera silhouette (hole)", hideFlags = HideFlags.HideAndDontSave, renderQueue = queue };
                hole.SetFloat(ZTestId, (float)CompareFunction.Always);
                hole.SetFloat("_ZWrite", 1f);
                hole.SetFloat("_Far", 1f);
                hole.SetFloat(ColorMaskId, 0f);
                hole.SetFloat(RefId, layer.bit);
                hole.SetFloat(ReadId, layer.bit);
                hole.SetFloat(WriteId, 0f);
                hole.SetFloat(CompId, (float)CompareFunction.Equal);
                layer.depth = new Material(Resources.Load<Shader>("Gfx/CameraFade")) { name = "Camera silhouette (depth)", hideFlags = HideFlags.HideAndDontSave, renderQueue = queue + 1 };
            }
            if (block == null) block = new MaterialPropertyBlock();
            foreach (var one in stands)
            {
                if (one.mesh == null || one.from == null) continue;
                one.from.GetSharedMaterials(materials);
                one.from.GetPropertyBlock(block);
                for (int s = 0; s < one.mesh.subMeshCount && s < materials.Count; s++)
                {
                    var own = materials[s];
                    if (own == null) continue;
                    if (!layer.copies.TryGetValue(own, out var copy) || copy == null)
                        layer.copies[own] = copy = new Material(own) { name = own.name + " (again)", hideFlags = HideFlags.HideAndDontSave };
                    copy.CopyPropertiesFromMaterial(own);
                    copy.renderQueue = queue + 2;
                    if (copy.HasProperty(SeenId))   // (the pieces' shader; a model in another one is drawn whole)
                    {
                        copy.SetFloat(SeenId, share);
                        copy.SetFloat(SeenSrcId, (float)BlendMode.SrcAlpha);
                        copy.SetFloat(SeenDstId, (float)BlendMode.OneMinusSrcAlpha);
                        copy.SetFloat(SeenRefId, layer.bit);
                        copy.SetFloat(SeenCompId, (float)CompareFunction.Equal);
                    }
                    Graphics.DrawMesh(one.mesh, one.matrix, layer.hole, one.layer, view, s, null, false, false, false);
                    Graphics.DrawMesh(one.mesh, one.matrix, layer.depth, one.layer, view, s, null, false, false, false);
                    Graphics.DrawMesh(one.mesh, one.matrix, copy, one.layer, view, s, block, false, true, true);
                }
            }
            materials.Clear();
        }

        // How near a thing may stand and still hide the piece: the pull at its lowest part and above it, and the world
        // heights it goes over from the one to the other. The same for all three, so that the mark and the fill part the
        // piece's nearest surface between them.
        void Reach(Material m)
        {
            float bare = roped ? Pull : PullLow;
            m.SetFloat(PullId, covered ? PullLow : bare);
            m.SetFloat(PullHighId, covered ? PullHigh : bare);
            m.SetVector(RiseId, covered ? new Vector4(low + LowTo, low + HighFrom, 0f, 0f) : new Vector4(0f, 1f, 0f, 0f));
        }

        // Whether something opaque that a skill draws is on the piece: its box meets the piece's, 0.1 m larger all round (one
        // much larger than what it holds only means the rule for a rope). Looked for every Relook s and believed CoverHold
        // longer, so that a rope's box passing the piece's does not flicker.
        bool Roped()
        {
            if (skills.Count == 0) return false;
            if (Time.unscaledTime >= lookedAt + Relook)
            {
                lookedAt = Time.unscaledTime;
                if (SkillOnIt()) ropedAt = Time.unscaledTime;
            }
            return Time.unscaledTime - ropedAt < Relook + CoverHold;
        }

        bool SkillOnIt()
        {
            Bounds piece = default;
            bool any = false;
            foreach (var r in models)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (any) piece.Encapsulate(r.bounds);
                else piece = r.bounds;
                any = true;
            }
            piece.Expand(.2f);
            bool on = false;
            for (int i = skills.Count - 1; i >= 0 && any && !on; i--)
            {
                if (skills[i] == null) { skills.RemoveAt(i); continue; }
                skills[i].GetComponentsInChildren(false, found);
                foreach (var r in found)
                    if (r.enabled && !r.forceRenderingOff && r.bounds.Intersects(piece) && Opaque(r)) { on = true; break; }
                found.Clear();
            }
            return on;
        }

        // The height of a baked skin's lowest point (`up`: its matrix's row for y), of every fourth vertex - they lie a
        // centimetre or two apart.
        float Lowest(Mesh mesh, Vector4 up)
        {
            mesh.GetVertices(points);
            float least = float.PositiveInfinity;
            for (int i = 0; i < points.Count; i += 4)
            {
                var v = points[i];
                float y = up.x * v.x + up.y * v.y + up.z * v.z;
                if (y < least) least = y;
            }
            return least + up.w;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            stands.Clear();
            Gone(mark);
            Gone(fill);
            Gone(edge);
            foreach (var layer in new[] { seen, hidden })
            {
                Gone(layer.hole);
                Gone(layer.depth);
                foreach (var m in layer.copies.Values) Gone(m);
                layer.copies.Clear();
            }
            mark = fill = edge = null;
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
                coveredAt = lookedAt = ropedAt = float.NegativeInfinity;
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
            mark.SetFloat(ZTestId, (float)CompareFunction.LessEqual);
            mark.SetFloat(ColorMaskId, 0f);
            mark.SetFloat(RefId, SeenBit);
            mark.SetFloat(ReadId, 255f);
            mark.SetFloat(WriteId, SeenBit);
            mark.SetFloat(CompId, (float)CompareFunction.Always);
            fill = Behind("fill", FillQueue, 0f);
            fill.SetFloat(ColorMaskId, 0f);
            edge = Behind("edge", EdgeQueue, EdgeWidth);
        }

        // Drawn where the piece is behind something, once a pixel, not on its visible ones: the fill, and the edge grown
        // round it (it comes after, so it is drawn only outside the fill).
        static Material Behind(string part, int queue, float grow)
        {
            var m = new Material(shader) { name = "Camera silhouette (" + part + ")", hideFlags = HideFlags.HideAndDontSave, renderQueue = queue };
            m.SetFloat(GrowId, grow);
            m.SetFloat(ZTestId, (float)CompareFunction.Greater);
            m.SetFloat(ColorMaskId, 15f);
            // drawn where neither bit is set: (ref & read) = DrawnBit > (stencil & read) only for 0, as SeenBit > DrawnBit
            m.SetFloat(RefId, DrawnBit);
            m.SetFloat(ReadId, SeenBit | DrawnBit);
            m.SetFloat(WriteId, DrawnBit);
            m.SetFloat(CompId, (float)CompareFunction.Greater);
            return m;
        }

        static void Gone(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
