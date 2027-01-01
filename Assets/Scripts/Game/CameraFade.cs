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
    // line still enters it, and HoldFor longer. Never a wall, a broad slab or a floor (the camera comes in to those),
    // nothing the piece stands in or on, no person (a skinned model), nothing cut out or see-through already: there the
    // silhouette alone shows, as before.
    //
    // R1240 (12-31, the user: "이런 난간같은 것도 전부 반투명한 소품으로 보이게 하면 안 돼?"): an obstacle no model of its own stands
    // for - a railing that is one model with its floor - fades too, that part of the model alone (Cuts, CameraFadeCut); and
    // a material that cannot be blended is drawn as it is with what is behind it laid over it (Resources/Gfx/CameraFadeVeil).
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

        // How much of it is left.
        const float SeenAlpha = .5f;
        // R1239 (12-31, the user: "반투명화된 오브젝트의 테두리 선만 따서 해당 오브젝트의 사이즈와 형태가 어떻게 되어 있는지 정도는 구분
        // 가능하게 해줘"): a light line round the outline of what is faded, LineWidth pixels of a screen 1080 high
        // (Resources/Gfx/CameraFadeLine). The pawn behind it: CameraSilhouette.Through.
        const float LineWidth = 2.5f;
        static readonly Color LineColor = new Color(1f, .97f, .88f, .85f);
        const int MarkQueue = 2986, LineQueue = 2987;
        static readonly int LineColorId = Shader.PropertyToID("_Color"), ShiftId = Shader.PropertyToID("_Shift");
        Material mark;
        readonly Material[] round = new Material[8];
        const float FadeIn = .18f, FadeOut = .3f, StartAfter = .1f, HoldFor = .35f;
        const float StartArea = .01f, MinSide = .4f;
        // (R1241, the user: "언제는 파랗게 뜨고, 언제는 반투명해져": 3 -> 1, .04 -> .01, .7 -> .4 - whatever hides a part of the piece fades)
        const int StartLines = 1;
        // How far a sight line's entry (on a grey box) may lie off the drawn model's box; how often the lines are looked at (s);
        // how long the list of the models near the piece lasts (s) and how far it reaches (m).
        const float Near = .2f, LookEvery = .08f, ListFor = 3f, BareFor = 20f, ListReach = 40f;
        const int DepthQueue = 2980, ColourQueue = 2984, OpaqueLast = 2500;
        static readonly int VeilId = Shader.PropertyToID("_Veil");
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
            // R1240: its own shader is not blended, what is behind it is laid over it (CameraFadeVeil); the part of a model it
            // is (CameraFadeCut) and the obstacle it stands for; its levels of detail.
            public Material veil;
            public CameraFadeCut.Part part;
            public Collider by;
            public LODGroup levels;
            public int level;
        }

        readonly Camera view;
        readonly List<CameraSight.Entry> entries = new List<CameraSight.Entry>();
        readonly List<MeshRenderer> near = new List<MeshRenderer>();
        readonly Dictionary<MeshRenderer, float> waiting = new Dictionary<MeshRenderer, float>();
        readonly Dictionary<MeshRenderer, Prop> props = new Dictionary<MeshRenderer, Prop>();
        readonly List<MeshRenderer> gone = new List<MeshRenderer>();
        readonly List<MeshRenderer> parts = new List<MeshRenderer>();
        Shader shader, veilShader;
        readonly CameraFadeCut cut = new CameraFadeCut();
        readonly List<MeshRenderer> large = new List<MeshRenderer>();
        readonly Dictionary<Collider, int> met = new Dictionary<Collider, int>();
        readonly Dictionary<Collider, float> metSince = new Dictionary<Collider, float>();
        readonly Dictionary<Collider, float> bare = new Dictionary<Collider, float>();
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
            veilShader = Resources.Load<Shader>("Gfx/CameraFadeVeil");
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        // The longest the cutting took of a frame (ms; the check).
        public double Longest => cut.Longest;
        // The models faded now, wholly or in part (the check).
        public int Count => props.Count;
        // How much is left of the most faded one (1: nothing has faded).
        public float Left
        {
            get
            {
                float left = 1f;
                foreach (var p in props.Values) left = Mathf.Min(left, p.shown);
                return left;
            }
        }
        public IEnumerable<MeshRenderer> Faded => props.Keys;
        // The models that would have faded but for their materials (the check).
        public readonly HashSet<MeshRenderer> Refused = new HashSet<MeshRenderer>();

        // Each frame, once the follow camera is placed at `eye`: `body` the piece's steady point, `own` its root.
        public void Frame(Vector3 eye, Vector3 body, Transform own, float dt)
        {
            float now = Time.unscaledTime;
            bool works = On && shader != null && own != null && GraphicsSettings.currentRenderPipeline != null
                         && (eye - body).sqrMagnitude > CameraSilhouette.MinDepth * CameraSilhouette.MinDepth;
            if (!works) { waiting.Clear(); listedAt = float.NegativeInfinity; }
            else if (now >= lookedAt + LookEvery)
            {
                lookedAt = now;
                Look(eye, body, own, now);
            }
            cut.Step();
            if (props.Count == 0) return;
            gone.Clear();
            foreach (var pair in props)
            {
                var p = pair.Value;
                bool hides = works && now - p.seenAt < HoldFor;
                p.shown = Mathf.MoveTowards(p.shown, hides ? SeenAlpha : 1f, dt * (1f - SeenAlpha) / (hides ? FadeIn : FadeOut));
                if (p.renderer == null || (p.shown >= 1f && !hides)) { gone.Add(pair.Key); continue; }
                if (p.veil != null) p.veil.SetFloat(VeilId, 1f - p.shown);
                for (int i = 0; i < p.worn.Length; i++)
                {
                    if (p.worn[i] == null || p.veil != null) continue;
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
            Cuts(body, now);
        }

        // R1240: the obstacles no faded model stands for - a railing that is one model with its floor: the part of the models
        // that stands in the obstacle's box is taken out and faded.
        void Cuts(Vector3 body, float now)
        {
            met.Clear();
            int mask = 0;
            foreach (var e in entries)
            {
                if (e.by == null) continue;
                bool known = false;
                foreach (var p in props.Values)
                {
                    if (p.by == e.by) { p.seenAt = now; known = true; }
                    else if (p.by == null && !known && p.renderer != null && Within(p.renderer, e.point)) known = true;
                }
                if (known) continue;
                met.TryGetValue(e.by, out int lines);
                met[e.by] = lines | 1 << e.line;
                mask |= 1 << e.line;
            }
            if (mask == 0) { metSince.Clear(); return; }
            foreach (var pair in met)
            {
                var c = pair.Key;
                if (asked.ContainsKey(c)) continue;
                if (bare.TryGetValue(c, out float until) && now < until) continue;
                if (!metSince.TryGetValue(c, out float since)) { metSince[c] = now; continue; }
                if (now - since < StartAfter) continue;
                metSince.Remove(c);
                CutFor(c, body);
            }
        }

        static bool Within(MeshRenderer r, Vector3 point)
        {
            var b = r.bounds;
            b.Expand(2f * Near);
            return b.Contains(point);
        }

        // The obstacles whose parts are being taken out: how many models are still looked through, and whether one had some.
        readonly Dictionary<Collider, (int left, bool any)> asked = new Dictionary<Collider, (int, bool)>();

        void Cut(Collider c, MeshRenderer from, CameraFadeCut.Part part)
        {
            bool worn = false;
            float now = Time.unscaledTime;
            if (part != null)
            {
                worn = Wear(part.renderer, now);
                if (!worn) cut.Back(part);
                else
                {
                    var p = props[part.renderer];
                    p.part = part;
                    p.by = c;
                }
            }
            if (!asked.TryGetValue(c, out var one)) return;
            one = (one.left - 1, one.any || worn);
            if (one.left > 0) { asked[c] = one; return; }
            asked.Remove(c);
            if (!one.any) bare[c] = now + BareFor;
        }

        void CutFor(Collider c, Vector3 body)
        {
            // (a wall among the obstacles is a railing whose box reaches far down: CameraSight.Rail)
            bool rail = CameraFadeCut.BoxOf(c, 0f, out var box, out var sides) && CameraSight.IsWall(sides);
            if (!CameraFadeCut.BoxOf(c, rail ? CameraSight.RailTall : 0f, out box, out sides)
                || Mathf.Max(sides.x, Mathf.Max(sides.y, sides.z)) < MinSide) { bare[c] = Time.unscaledTime + BareFor; return; }
            var feet = box.to.MultiplyPoint3x4(body + Vector3.down * (CameraSight.FeetBelow + .1f));
            if (CameraFadeCut.Holds(box, feet) || CameraFadeCut.Holds(box, box.to.MultiplyPoint3x4(body))) return;
            var bounds = c.bounds;
            parts.Clear();
            foreach (var r in large)
                if (r != null && r.enabled && r.gameObject.activeInHierarchy && r.bounds.Intersects(bounds) && !props.ContainsKey(r) && Shown(r, out _, out _)
                    && (Blendable(r) || Veiled(r))) parts.Add(r);
            if (parts.Count == 0) { bare[c] = Time.unscaledTime + ListFor; return; }   // (it may not be in the list yet)
            asked[c] = (parts.Count, false);
            foreach (var r in parts) { var from = r; cut.Take(r, box, part => Cut(c, from, part)); }
            parts.Clear();
        }

        // Whether this is the level of detail the camera draws of it (a model without levels: always).
        bool Shown(MeshRenderer r, out LODGroup group, out int level)
        {
            level = 0;
            group = null;
            if (!levelOf.TryGetValue(r, out var one) || one.group == null) return true;
            group = one.group;
            level = one.level;
            return Level(group, group.GetLODs()) == level;
        }

        readonly Dictionary<Renderer, (LODGroup group, int level)> levelOf = new Dictionary<Renderer, (LODGroup, int)>();

        int Level(LODGroup group, LOD[] levels)
        {
            var s = group.transform.lossyScale;
            float size = group.size * Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
            float off = Vector3.Distance(group.transform.TransformPoint(group.localReferencePoint), view.transform.position);
            float height = size * QualitySettings.lodBias / Mathf.Max(2f * off * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad), 1e-3f);
            for (int i = QualitySettings.maximumLODLevel; i < levels.Length; i++)
                if (height >= levels[i].screenRelativeTransitionHeight) return i;
            return levels.Length;
        }

        bool Drawn(Prop p) => p.renderer != null && p.mesh != null && p.renderer.enabled && p.renderer.gameObject.activeInHierarchy
                              && (p.levels == null || Level(p.levels, p.levels.GetLODs()) == p.level);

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
            return longest >= MinSide && !CameraSight.IsWall(sides);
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
            large.Clear();
            levelOf.Clear();
            foreach (var g in Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!g.enabled) continue;
                var levels = g.GetLODs();
                for (int i = levels.Length - 1; i >= 0; i--)
                    foreach (var r in levels[i].renderers) if (r != null) levelOf[r] = (g, i);
            }
            Refused.RemoveWhere(r => r == null);
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                var b = r.bounds;
                if (b.SqrDistance(body) > ListReach * ListReach || (props.TryGetValue(r, out var p) && p.part != null)) continue;
                (CameraSight.IsWall(Sides(r)) ? large : near).Add(r);
                if (large.Count == 0 || large[large.Count - 1] != r) large.Add(r);
            }
        }

        static bool Blendable(MeshRenderer r)
        {
            if (r.isPartOfStaticBatch || r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly
                || !r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) return false;
            r.GetSharedMaterials(slots);
            bool all = slots.Count > 0;
            foreach (var m in slots)
                all &= m != null && Blended.ContainsKey(m.shader.name) && m.renderQueue <= OpaqueLast && !m.IsKeywordEnabled("_ALPHATEST_ON");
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

        // Whether what is behind it can be laid over it: opaque and not cut out, whatever its shader.
        bool Veiled(MeshRenderer r)
        {
            if (veilShader == null || r.isPartOfStaticBatch || r.forceRenderingOff || !r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) return false;
            r.GetSharedMaterials(slots);
            bool any = false;
            foreach (var m in slots)
            {
                if (m == null || m.renderQueue > OpaqueLast) continue;
                if (m.IsKeywordEnabled("_ALPHATEST_ON") || m.renderQueue >= (int)RenderQueue.AlphaTest) return false;
                any = true;
            }
            return any;
        }

        bool Wear(MeshRenderer r, float now)
        {
            bool blends = Blendable(r);
            if (!blends && !Veiled(r)) return false;
            var p = new Prop { renderer = r, mesh = r.GetComponent<MeshFilter>().sharedMesh, own = r.sharedMaterials, seenAt = now };
            p.worn = new Material[p.own.Length];
            p.depth = new Material[p.own.Length];
            for (int i = 0; i < p.own.Length; i++)
            {
                if (p.own[i] == null || p.own[i].renderQueue > OpaqueLast) { p.worn[i] = p.own[i]; continue; }   // (its glass stays as it is)
                var m = new Material(p.own[i]) { name = p.own[i].name + " (seen through)", hideFlags = HideFlags.HideAndDontSave, renderQueue = ColourQueue };
                p.worn[i] = m;
                if (!blends) continue;
                m.SetFloat(SurfaceId, Blended[m.shader.name]);
                m.SetFloat(SrcId, (float)BlendMode.SrcAlpha);
                m.SetFloat(DstId, (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat(SrcAlphaId, (float)BlendMode.One);
                m.SetFloat(DstAlphaId, (float)BlendMode.OneMinusSrcAlpha);
                var d = new Material(shader) { name = "Camera fade (depth)", hideFlags = HideFlags.HideAndDontSave, renderQueue = DepthQueue };
                if (m.HasProperty(CullId)) d.SetFloat(CullId, m.GetFloat(CullId));
                p.depth[i] = d;
            }
            if (!blends) p.veil = new Material(veilShader) { name = "Camera fade (veil)", hideFlags = HideFlags.HideAndDontSave, renderQueue = ColourQueue + 1 };
            Shown(r, out p.levels, out p.level);
            r.sharedMaterials = p.worn;
            props[r] = p;
            return true;
        }

        // Its own materials back. A slot that somebody else gave another material meanwhile is left alone.
        void Whole(Prop p)
        {
            Gone(p.veil);
            if (p.part != null) cut.Back(p.part);
            if (p.renderer != null)
            {
                var worn = p.renderer.sharedMaterials;
                for (int i = 0; i < worn.Length && i < p.own.Length; i++)
                    if (worn[i] == null || worn[i].renderQueue == ColourQueue) worn[i] = p.own[i];
                p.renderer.sharedMaterials = worn;
            }
            for (int i = 0; i < p.worn.Length; i++) if (p.worn[i] != p.own[i]) Gone(p.worn[i]);
            foreach (var m in p.depth) Gone(m);
        }

        // The follow camera's frame begins to be drawn: the faded models' depth asked for in it.
        void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (camera != view || props.Count == 0) return;
            Lines();
            foreach (var p in props.Values)
            {
                var r = p.renderer;
                if (!Drawn(p)) continue;
                for (int s = 0; s < p.mesh.subMeshCount && s < p.depth.Length; s++)
                    if (p.veil != null && p.worn[s] != p.own[s]) Graphics.DrawMesh(p.mesh, r.localToWorldMatrix, p.veil, r.gameObject.layer, view, s, null, false, false, false);
                    else if (p.depth[s] != null) Graphics.DrawMesh(p.mesh, r.localToWorldMatrix, p.depth[s], r.gameObject.layer, view, s, null, false, false, false);
            }
        }

        // The lines come and go with the fade.
        void Lines()
        {
            if (mark == null)
            {
                var s = Resources.Load<Shader>("Gfx/CameraFadeLine");
                if (s == null) return;
                Material Make(int queue) => new Material(s) { name = "Camera fade (line)", hideFlags = HideFlags.HideAndDontSave, renderQueue = queue };
                mark = Make(MarkQueue);
                mark.SetFloat("_ColorMask", 0f);
                mark.SetFloat("_ZTest", (float)CompareFunction.Always);
                mark.SetFloat("_StencilComp", (float)CompareFunction.Always);
                for (int i = 0; i < round.Length; i++) round[i] = Make(LineQueue);
            }
            var c = LineColor;
            c.a *= Mathf.Clamp01((1f - Left) / (1f - SeenAlpha));
            for (int i = 0; i < round.Length; i++)
            {
                float turn = i * Mathf.PI / 4f;
                round[i].SetColor(LineColorId, c);
                round[i].SetVector(ShiftId, new Vector4(Mathf.Cos(turn), Mathf.Sin(turn), 0f, 0f) * LineWidth);
            }
            foreach (var p in props.Values)
            {
                var r = p.renderer;
                if (!Drawn(p)) continue;
                for (int s = 0; s < p.mesh.subMeshCount; s++)
                {
                    if (s < p.own.Length && p.worn[s] == p.own[s]) continue;
                    Graphics.DrawMesh(p.mesh, r.localToWorldMatrix, mark, r.gameObject.layer, view, s, null, false, false, false);
                    foreach (var m in round) Graphics.DrawMesh(p.mesh, r.localToWorldMatrix, m, r.gameObject.layer, view, s, null, false, false, false);
                }
            }
        }

        // Every model whole again at once (no piece followed, the camera switched off).
        public void Clear()
        {
            foreach (var p in props.Values) Whole(p);
            props.Clear();
            waiting.Clear();
            near.Clear();
            large.Clear();
            metSince.Clear();
            bare.Clear();
            asked.Clear();
            cut.Finish();
            foreach (var p in props.Values) Whole(p);   // (parts that came out just now)
            props.Clear();
            cut.Finish();
            cut.Forget();
            Refused.Clear();
            listedAt = lookedAt = float.NegativeInfinity;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            Clear();
            Gone(mark);
            foreach (var m in round) Gone(m);
        }

        static void Gone(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
