using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.Game
{
    // R1238 (12-31, the user: "카메라와 캐릭터 사이의 큰 물체를 반투명하게 하는 것도 넣는게 나을까?" -> "카메라 반투명은 권장대로
    // 넣어주고"). A big prop - a crate, a doll, a statue - that hides the followed piece is drawn see-through, so the floor, the
    // gap and the ledge round the piece show as well as its silhouette (CameraSilhouette, which stays and lies over it).
    //
    // Which: the piece's six sight lines (CameraSight.Obstacles) say where they enter an obstacle. A model whose own box has
    // such a point in it on StartLines of them, and that covers StartArea of the screen, begins to fade; it stays so while one
    // line still enters it, and HoldFor longer. Never a wall, a broad slab or a floor (the camera comes in to those), nothing
    // longer than MaxSide (a run of railing, a merged stretch of a map), nothing the piece stands in or on, no person (a
    // skinned model), and nothing whose material cannot be blended (Blendable): there the silhouette alone shows, as before.
    //
    // How: the model wears copies of its own materials, blended, their colour's alpha eased to SeenAlpha: lit exactly as it
    // was, its shadow kept (the shadow pass does not mind the queue). They are drawn after the opaque things and before the
    // silhouette's draws (its queues begin at 2990); the model's depth is laid just before them (Resources/Gfx/CameraFade).
    // No shader keyword is switched, so a player build has every variant it needs. Its own materials are put back once it is
    // whole again. Pictures only: nothing of the physics, the camera's place or the network knows of it.
    public sealed class CameraFade : System.IDisposable
    {
        // Off: nothing fades (a switch for comparing).
        public static bool On = true;

        public const float SeenAlpha = .5f;
        const float FadeIn = .18f, FadeOut = .3f, StartAfter = .1f, HoldFor = .35f;
        const float StartArea = .04f, MinSide = .7f, MaxSide = 6f;
        const int StartLines = 3;
        // How far a sight line's entry (on a grey box) may lie off the drawn model's box; how often the lines are looked at (s);
        // how long the list of the models near the piece lasts (s) and how far it reaches (m).
        const float Near = .2f, LookEvery = .08f, ListFor = 3f, ListReach = 40f;
        const int DepthQueue = 2980, ColourQueue = 2984, OpaqueLast = 2500;
        const string ShaderPath = "Gfx/CameraFade";

        static readonly int SurfaceId = Shader.PropertyToID("_Surface"), SrcId = Shader.PropertyToID("_SrcBlend"), DstId = Shader.PropertyToID("_DstBlend"),
                            SrcAlphaId = Shader.PropertyToID("_SrcBlendAlpha"), DstAlphaId = Shader.PropertyToID("_DstBlendAlpha"),
                            BaseColorId = Shader.PropertyToID("_BaseColor"), CullId = Shader.PropertyToID("_Cull");
        // The lit shaders whose colour's alpha is what they blend by (the value of _Surface that says so: Gfx Lit keeps its
        // surface set with 2).
        static readonly Dictionary<string, float> Blended = new Dictionary<string, float>
        {
            ["Universal Render Pipeline/Lit"] = 1f, ["Universal Render Pipeline/Simple Lit"] = 1f, ["ChessFight/Gfx Lit"] = 2f,
        };
        static readonly List<Material> slots = new List<Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => On = true;

        sealed class Prop
        {
            public MeshRenderer renderer;
            public Mesh mesh;
            public Material[] own, worn, depth;
            public float shown = 1f, seenAt;
        }

        readonly Camera view;
        readonly List<CameraSight.Entry> entries = new List<CameraSight.Entry>();
        readonly List<MeshRenderer> near = new List<MeshRenderer>();
        readonly Dictionary<MeshRenderer, float> waiting = new Dictionary<MeshRenderer, float>();
        readonly Dictionary<MeshRenderer, Prop> props = new Dictionary<MeshRenderer, Prop>();
        readonly List<MeshRenderer> gone = new List<MeshRenderer>();
        readonly List<MeshRenderer> parts = new List<MeshRenderer>();
        Shader shader;
        float listedAt = float.NegativeInfinity, lookedAt = float.NegativeInfinity;

        public CameraFade(Camera view)
        {
            this.view = view;
            shader = Resources.Load<Shader>(ShaderPath);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("[CameraFade] Resources/" + ShaderPath + " is missing or unsupported: nothing fades");
                shader = null;
            }
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        // The models faded now, wholly or in part (the check).
        public int Count => props.Count;
        public IEnumerable<MeshRenderer> Faded => props.Keys;
        // The models that would have faded but for their materials (the check).
        public readonly HashSet<MeshRenderer> Refused = new HashSet<MeshRenderer>();

        // Each frame, once the follow camera is placed at `eye`: `body` the piece's steady point, `own` its root.
        public void Frame(Vector3 eye, Vector3 body, Transform own, float dt)
        {
            float now = Time.unscaledTime;
            bool works = On && shader != null && own != null && GraphicsSettings.currentRenderPipeline != null
                         && (eye - body).sqrMagnitude > CameraSilhouette.MinDepth * CameraSilhouette.MinDepth;
            if (!works) waiting.Clear();
            else if (now >= lookedAt + LookEvery)
            {
                lookedAt = now;
                Look(eye, body, own, now);
            }
            if (props.Count == 0) return;
            gone.Clear();
            foreach (var pair in props)
            {
                var p = pair.Value;
                bool hides = works && now - p.seenAt < HoldFor;
                p.shown = Mathf.MoveTowards(p.shown, hides ? SeenAlpha : 1f, dt * (1f - SeenAlpha) / (hides ? FadeIn : FadeOut));
                if (p.renderer == null || (p.shown >= 1f && !hides)) { gone.Add(pair.Key); continue; }
                for (int i = 0; i < p.worn.Length; i++)
                {
                    if (p.worn[i] == null) continue;
                    var c = p.own[i] != null ? p.own[i].GetColor(BaseColorId) : p.worn[i].GetColor(BaseColorId);
                    c.a = p.shown;
                    p.worn[i].SetColor(BaseColorId, c);
                }
            }
            foreach (var r in gone)
            {
                Whole(props[r]);
                props.Remove(r);
            }
        }

        void Look(Vector3 eye, Vector3 body, Transform own, float now)
        {
            entries.Clear();
            CameraSight.Obstacles(eye, body, view.transform.right, own, entries);
            if (entries.Count == 0) { waiting.Clear(); return; }
            if (now >= listedAt + ListFor) List(body, now);
            foreach (var r in near)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                bool fading = props.TryGetValue(r, out var prop);
                int lines = Lines(r);
                if (fading)
                {
                    if (lines > 0) Keep(prop, now);
                    continue;
                }
                if (lines < StartLines || !Big(r) || Holds(r, body) || Area(r) < StartArea) { waiting.Remove(r); continue; }
                if (!waiting.TryGetValue(r, out float since)) { waiting[r] = now; continue; }
                if (now - since < StartAfter) continue;
                waiting.Remove(r);
                parts.Add(r);
            }
            foreach (var r in parts)
            {
                if (props.ContainsKey(r)) continue;   // (went with another one just now)
                if (!Wear(r, now)) { Refused.Add(r); continue; }
                // the small things that make it up or lie in it go with it (its bands, its nails)
                foreach (var other in near)
                    if (other != null && other != r && !props.ContainsKey(other) && PartOf(other, r)) Wear(other, now);
            }
            parts.Clear();
        }

        // Its parts stay with it.
        void Keep(Prop prop, float now)
        {
            prop.seenAt = now;
            foreach (var p in props.Values)
                if (p != prop && p.renderer != null && PartOf(p.renderer, prop.renderer)) p.seenAt = now;
        }

        static bool PartOf(MeshRenderer r, MeshRenderer whole)
        {
            if (!r.enabled || (r.transform.parent != whole.transform.parent && !r.transform.IsChildOf(whole.transform))) return false;
            if (r.transform.parent == null && whole.transform.parent == null) return false;
            var box = whole.bounds;
            box.Expand(.1f);
            var b = r.bounds;
            return box.Contains(b.min) && box.Contains(b.max);
        }

        // On how many of the six lines an obstacle is entered within this model's own box.
        int Lines(MeshRenderer r)
        {
            var world = r.bounds;
            world.Expand(2f * Near);
            int mask = 0;
            bool taken = false;
            Matrix4x4 to = default;
            Vector3 centre = default, half = default;
            foreach (var e in entries)
            {
                if ((mask & (1 << e.line)) != 0 || !world.Contains(e.point)) continue;
                if (!taken)
                {
                    taken = true;
                    to = r.worldToLocalMatrix;
                    var box = r.localBounds;
                    var s = r.transform.lossyScale;
                    centre = box.center;
                    half = box.extents + new Vector3(Near / Mathf.Max(Mathf.Abs(s.x), 1e-4f), Near / Mathf.Max(Mathf.Abs(s.y), 1e-4f), Near / Mathf.Max(Mathf.Abs(s.z), 1e-4f));
                }
                var at = to.MultiplyPoint3x4(e.point) - centre;
                if (Mathf.Abs(at.x) <= half.x && Mathf.Abs(at.y) <= half.y && Mathf.Abs(at.z) <= half.z) mask |= 1 << e.line;
            }
            int count = 0;
            for (; mask != 0; mask &= mask - 1) count++;
            return count;
        }

        static Vector3 Sides(MeshRenderer r)
        {
            var size = r.localBounds.size;
            var s = r.transform.lossyScale;
            return new Vector3(Mathf.Abs(size.x * s.x), Mathf.Abs(size.y * s.y), Mathf.Abs(size.z * s.z));
        }

        static bool Big(MeshRenderer r)
        {
            var sides = Sides(r);
            float longest = Mathf.Max(sides.x, Mathf.Max(sides.y, sides.z));
            return longest >= MinSide && longest <= MaxSide && !CameraSight.IsWall(sides);
        }

        // Whether the piece is in its box, or stands on it.
        static bool Holds(MeshRenderer r, Vector3 body)
        {
            var box = r.localBounds;
            var to = r.worldToLocalMatrix;
            return box.Contains(to.MultiplyPoint3x4(body)) || box.Contains(to.MultiplyPoint3x4(body + Vector3.down * (CameraSight.FeetBelow + .1f)));
        }

        // How much of the screen its box covers (0..1).
        float Area(MeshRenderer r)
        {
            var box = r.localBounds;
            var to = r.localToWorldMatrix;
            Vector2 min = Vector2.one, max = Vector2.zero;
            for (int i = 0; i < 8; i++)
            {
                var corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                var at = view.WorldToViewportPoint(to.MultiplyPoint3x4(corner));
                if (at.z <= view.nearClipPlane) return 1f;   // it reaches past the lens
                min = Vector2.Min(min, at);
                max = Vector2.Max(max, at);
            }
            min = Vector2.Max(min, Vector2.zero);
            max = Vector2.Min(max, Vector2.one);
            return Mathf.Max(0f, max.x - min.x) * Mathf.Max(0f, max.y - min.y);
        }

        void List(Vector3 body, float now)
        {
            listedAt = now;
            near.Clear();
            Refused.RemoveWhere(r => r == null);
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                var b = r.bounds;
                var size = b.size;
                // (a box MaxSide long turned any way is at most that much times the root of three across)
                if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > MaxSide * 1.75f || b.SqrDistance(body) > ListReach * ListReach) continue;
                near.Add(r);
            }
        }

        static bool Blendable(MeshRenderer r)
        {
            if (r.isPartOfStaticBatch || r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly
                || !r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) return false;
            r.GetSharedMaterials(slots);
            bool all = slots.Count > 0;
            foreach (var m in slots)
                all &= m != null && m.renderQueue <= OpaqueLast && Blended.ContainsKey(m.shader.name) && !m.IsKeywordEnabled("_ALPHATEST_ON");
            if (all && r.HasPropertyBlock())
            {
                // a colour given to the renderer itself would win over the copies' alpha
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                all = !block.HasColor(BaseColorId);
                for (int i = 0; all && i < slots.Count; i++)
                {
                    r.GetPropertyBlock(block, i);
                    all = !block.HasColor(BaseColorId);
                }
            }
            return all;
        }

        bool Wear(MeshRenderer r, float now)
        {
            if (!Blendable(r)) return false;
            var p = new Prop { renderer = r, mesh = r.GetComponent<MeshFilter>().sharedMesh, own = r.sharedMaterials, seenAt = now };
            p.worn = new Material[p.own.Length];
            p.depth = new Material[p.own.Length];
            for (int i = 0; i < p.own.Length; i++)
            {
                var m = new Material(p.own[i]) { name = p.own[i].name + " (seen through)", hideFlags = HideFlags.HideAndDontSave, renderQueue = ColourQueue };
                m.SetFloat(SurfaceId, Blended[m.shader.name]);
                m.SetFloat(SrcId, (float)BlendMode.SrcAlpha);
                m.SetFloat(DstId, (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat(SrcAlphaId, (float)BlendMode.One);
                m.SetFloat(DstAlphaId, (float)BlendMode.OneMinusSrcAlpha);
                p.worn[i] = m;
                var d = new Material(shader) { name = "Camera fade (depth)", hideFlags = HideFlags.HideAndDontSave, renderQueue = DepthQueue };
                if (m.HasProperty(CullId)) d.SetFloat(CullId, m.GetFloat(CullId));
                p.depth[i] = d;
            }
            r.sharedMaterials = p.worn;
            props[r] = p;
            return true;
        }

        // Its own materials back. A slot that somebody else gave another material meanwhile is left alone.
        static void Whole(Prop p)
        {
            if (p.renderer != null)
            {
                var worn = p.renderer.sharedMaterials;
                for (int i = 0; i < worn.Length && i < p.own.Length; i++)
                    if (worn[i] == null || worn[i].renderQueue == ColourQueue) worn[i] = p.own[i];
                p.renderer.sharedMaterials = worn;
            }
            foreach (var m in p.worn) Gone(m);
            foreach (var m in p.depth) Gone(m);
        }

        // The follow camera's frame begins to be drawn: the faded models' depth asked for in it.
        void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (camera != view || props.Count == 0) return;
            foreach (var p in props.Values)
            {
                var r = p.renderer;
                if (r == null || p.mesh == null || !r.enabled || !r.isVisible || !r.gameObject.activeInHierarchy) continue;
                for (int s = 0; s < p.mesh.subMeshCount && s < p.depth.Length; s++)
                    Graphics.DrawMesh(p.mesh, r.localToWorldMatrix, p.depth[s], r.gameObject.layer, view, s, null, false, false, false);
            }
        }

        // Every model whole again at once (no piece followed, the camera switched off).
        public void Clear()
        {
            foreach (var p in props.Values) Whole(p);
            props.Clear();
            waiting.Clear();
            near.Clear();
            Refused.Clear();
            listedAt = lookedAt = float.NegativeInfinity;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            Clear();
        }

        static void Gone(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
