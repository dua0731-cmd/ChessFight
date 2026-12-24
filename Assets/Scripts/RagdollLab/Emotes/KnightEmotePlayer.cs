using System;
using System.Collections.Generic;
using System.Globalization;
using ChessFight.Game;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Plays one knight emote (R947): the baked model (the knight and its devices - flags, helmet, lance, stage, hay,
    /// fences, wall) in the knight's team material, its eyes, lid lines and cheeks on their own bones, the burning mane
    /// and the swaying pennants made here in code, and the preview's effects replayed as glowing shapes (PawnEmoteFx)
    /// with sounds (KnightEmotePlayer.Cues). Driven by <see cref="Evaluate"/> with rising times. It moves no physics:
    /// the knight under it stays where it stands (EMOTES §3.4). The manifest is read with the rook's parser
    /// (RookEmoteData): same format, plus the knight's own "flame" lines.
    /// </summary>
    public sealed partial class KnightEmotePlayer : IDisposable
    {
        // The knight in the preview's Blender units: its height, and where its eye bones are (export_unity.py prints them).
        const float BlendHeight = 1.292f, BlendEyeGap = 0.262f, BlendEyeForward = 0.132f, BlendEyeUp = 0.938f;

        public readonly KnightEmoteId Id;
        public readonly KnightEmoteCatalog.Info Info;

        /// <summary>(sound name in Resources/Emotes/Sfx, level 0..1, pitch, where)</summary>
        public Action<string, float, float, Vector3> Sound;

        readonly Transform root;
        readonly GameObject model;
        readonly AnimationClip clip;
        readonly RookEmoteData data;
        readonly PawnEmoteFx fx;
        readonly List<Material> owned = new List<Material>();
        Material body, alphaShader, addShader;
        Color bodyColor = Color.white;
        MaterialPropertyBlock block;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        struct Part { public string name; public Renderer renderer; }
        readonly List<Part> parts = new List<Part>();                 // renderers with visibility spans
        struct Painted { public Renderer renderer; public RookEmoteData.Mat mat; }
        readonly List<Painted> fading = new List<Painted>();          // see-through or glowing renderers
        struct Cloth { public Transform t; public float phase; }
        readonly List<Cloth> cloths = new List<Cloth>();              // pennant objects that sway (the dance)

        struct Face
        {
            public Transform bone;
            public Vector3 position, scale;
            public Quaternion rotation;
            public Vector3 up, right, normal;       // bone-local: which scale axis is height / width, the eye's way out
            public Vector3 upP, alongP, outP;       // parent-local offset of one world metre up / toward the snout / out
            public float tilt;                      // sign that turns a positive slant into "front end down"
        }
        Face eyeL, eyeR, browL, browR, cheekL, cheekR;
        struct Moving { public RookEmoteData.Poly poly; public Mesh mesh; public Renderer renderer; public int shown; }
        Moving[] polys;
        readonly bool dark;     // the black set: an anger glow has to be brighter to show on it
        Transform head, handL, handR;

        // the preview's axes measured in the model's space (at root scale 1)
        Vector3 blendX, blendY, blendZ, blendOrigin;
        float unit = 1f;        // model metres per Blender unit
        float scale = 1f;       // root scale: the drawn knight over the model

        float time = -1f;
        bool shown = true;

        public bool Valid => model != null && clip != null && data != null && eyeL.bone != null;
        public Transform Root => root;
        public int EffectCount => fx?.Count ?? 0;
        /// <summary>World metres per preview unit: effect positions and sizes are multiplied by it.</summary>
        public float W => unit * scale;

        public float FlashScale { set { flashScale = value; if (fx != null) fx.FlashScale = value; } }
        float flashScale = 1f;

        /// <param name="height">How tall the knight is drawn in the world (m).</param>
        public KnightEmotePlayer(KnightEmoteId id, Material teamMaterial, Vector3 ground, Vector3 facing, float height, bool blackTeam = false, Transform parent = null)
        {
            Id = id;
            dark = blackTeam;
            Info = KnightEmoteCatalog.Of(id);
            root = new GameObject("Knight emote " + id).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            string path = "Emotes/Knight/" + Info.model;
            var source = Resources.Load<GameObject>(path);
            foreach (var c in Resources.LoadAll<AnimationClip>(path))
                if (!c.name.StartsWith("__preview", StringComparison.Ordinal)) { clip = c; break; }
            var text = Resources.Load<TextAsset>(path);
            if (source == null || clip == null || text == null)
            {
                Debug.LogError($"[Emote] Resources/{path}: model {(source != null)}, clip {(clip != null)}, manifest {(text != null)}");
                return;
            }
            data = EmoteTexts.Read(path, text, RookEmoteData.Parse);
            model = Object.Instantiate(source, root, false);
            model.name = Info.model;
            foreach (var a in model.GetComponentsInChildren<Animator>(true)) Destroy(a);
            foreach (var a in model.GetComponentsInChildren<Animation>(true)) Destroy(a);
            clip.SampleAnimation(model, 0f);

            FindBones();
            if (eyeL.bone == null || eyeR.bone == null || head == null)
            {
                Debug.LogError("[Emote] " + Info.model + ": head or eye bones not found (export_unity.py)");
                return;
            }
            Place(ground, facing, height);
            block = new MaterialPropertyBlock();
            Dress(teamMaterial);
            BuildPolys();
            BuildFlames(EmoteTexts.Lines(path, text, "flame\t"));
            fx = new PawnEmoteFx(parent, 3947 + (int)id);
            BuildCues();
        }

        Transform Find(string name)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        void FindBones()
        {
            head = Find("mixamorig:Head");
            handL = Find("mixamorig:LeftHand");
            handR = Find("mixamorig:RightHand");
            eyeL.bone = Find("EyeL");
            eyeR.bone = Find("EyeR");
            browL.bone = Find("BrowL");
            browR.bone = Find("BrowR");
            cheekL.bone = Find("CheekL");
            cheekR.bone = Find("CheekR");
        }

        /// <summary>Measures the preview's axes and unit from the eye bones (the root still at identity), sizes the
        /// model to the drawn knight, turns its snout along <paramref name="facing"/> and stands it on
        /// <paramref name="ground"/>.</summary>
        void Place(Vector3 ground, Vector3 facing, float height)
        {
            Vector3 l = eyeL.bone.position, r = eyeR.bone.position, mid = (l + r) * 0.5f;
            blendZ = Vector3.up;
            blendX = Vector3.ProjectOnPlane(l - r, Vector3.up).normalized;    // the knight's left
            Vector3 face = Vector3.ProjectOnPlane(mid - head.position, Vector3.up);
            face = Vector3.ProjectOnPlane(face, blendX).normalized;
            blendY = -face;
            unit = Mathf.Max(1e-4f, Vector3.Distance(l, r) / BlendEyeGap);
            blendOrigin = mid - (blendZ * BlendEyeUp - blendY * BlendEyeForward) * unit;
            blendOrigin.y = 0f;
            scale = Mathf.Clamp(height / (BlendHeight * unit), 0.05f, 20f);

            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            // About the upright alone: FromToRotation may turn it over sideways when it is to face the very other way (R1135).
            root.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(face, facing, Vector3.up), Vector3.up);
            root.localScale = Vector3.one * scale;
            root.position = ground - root.rotation * (blendOrigin * scale);

            Vector3 forward = Fwd, left = -Side;
            eyeL = Remember(eyeL.bone, forward, left);
            eyeR = Remember(eyeR.bone, forward, -left);
            if (browL.bone != null) browL = Remember(browL.bone, forward, left);
            if (browR.bone != null) browR = Remember(browR.bone, forward, -left);
            if (cheekL.bone != null) cheekL = Remember(cheekL.bone, forward, left);
            if (cheekR.bone != null) cheekR = Remember(cheekR.bone, forward, -left);
        }

        /// <summary>The knight's eyes are on the sides of its head: each one is worked in the plane facing
        /// <paramref name="outward"/>, "along" being toward the snout.</summary>
        static Face Remember(Transform bone, Vector3 forward, Vector3 outward)
        {
            var f = new Face
            {
                bone = bone,
                position = bone.localPosition,
                scale = bone.localScale,
                rotation = bone.localRotation,
                up = bone.InverseTransformDirection(Vector3.up),
                right = bone.InverseTransformDirection(forward),
                normal = bone.InverseTransformDirection(outward),
                tilt = (Quaternion.AngleAxis(10f, outward) * forward).y < 0f ? 1f : -1f,
            };
            if (bone.parent != null)
            {
                f.upP = bone.parent.InverseTransformVector(Vector3.up);
                f.alongP = bone.parent.InverseTransformVector(forward);
                f.outP = bone.parent.InverseTransformVector(outward);
            }
            return f;
        }

        void Dress(Material team)
        {
            if (team != null)
            {
                body = new Material(team) { name = team.name + " (knight emote)" };
                owned.Add(body);
                if (body.HasProperty("_BaseColor")) bodyColor = body.GetColor("_BaseColor");
            }
            var shader = Resources.Load<Shader>("Emotes/CFEmoteFx");
            if (shader != null)
            {
                alphaShader = Flat(shader, UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                addShader = Flat(shader, UnityEngine.Rendering.BlendMode.One);
            }
            var byRenderer = new Dictionary<string, List<RookEmoteData.Mat>>();
            foreach (var m in data.Materials)
            {
                if (!byRenderer.TryGetValue(m.renderer, out var list)) byRenderer[m.renderer] = list = new List<RookEmoteData.Mat>();
                list.Add(m);
            }
            var props = new Dictionary<Color, Material>();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r is SkinnedMeshRenderer skin)
                {
                    skin.updateWhenOffscreen = true;
                    PieceMane.Follow(skin);   // R1171: the film moves the head, the mane sways after it
                }
                if (data.Visible.ContainsKey(r.name)) parts.Add(new Part { name = r.name, renderer = r });
                if (Id == KnightEmoteId.Dance && r.name.StartsWith("Pennant", StringComparison.Ordinal))
                    cloths.Add(new Cloth { t = r.transform, phase = cloths.Count * 1.9f });
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = body;
                if (r.name != "Knight" && byRenderer.TryGetValue(r.name, out var list))
                {
                    foreach (var m in list)
                    {
                        if (m.slot >= mats.Length) continue;
                        // see-through or strongly glowing parts (floor light, flames, beams, rings) are flat effect
                        // colour; solid devices are lit like the pawns, in their own colour
                        bool light = m.hasAlpha || m.alpha < 0.98f || m.glow >= 1f;
                        if (light && alphaShader != null)
                        {
                            bool add = m.alpha < 0.3f || r.name.StartsWith("Beam", StringComparison.Ordinal);
                            mats[m.slot] = add ? addShader : alphaShader;
                            fading.Add(new Painted { renderer = r, mat = m });
                            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }
                        else
                        {
                            if (!props.TryGetValue(m.color, out var made)) props[m.color] = made = Prop(team, m.color);
                            if (made != null) mats[m.slot] = made;
                        }
                    }
                }
                r.sharedMaterials = mats;
            }
            foreach (var p in fading) Paint(p, 1f);
        }

        Material Flat(Shader shader, UnityEngine.Rendering.BlendMode to)
        {
            var m = new Material(shader) { name = "Knight emote light" };
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)to);
            owned.Add(m);
            return m;
        }

        Material Prop(Material team, Color color)
        {
            if (team == null) return null;
            var m = new Material(team) { name = "Knight emote prop" };
            if (m.HasProperty("_Stripes")) m.SetFloat("_Stripes", 0f);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            owned.Add(m);
            return m;
        }

        void Paint(in Painted p, float frame)
        {
            if (p.renderer == null) return;
            Color c = p.mat.color;
            // the preview cools the burning hoof prints over their life; the manifest keeps one colour, so give them fire
            if (p.renderer.name.StartsWith("fire_print", StringComparison.Ordinal)) c = new Color(1f, 0.46f, 0.08f);
            c.a = p.mat.hasAlpha ? p.mat.alphaTrack.At(frame) : p.mat.alpha;
            // the shaft of light behind the profile pose is a faint ray, not a white post
            if (p.renderer.name.StartsWith("Beam", StringComparison.Ordinal)) c.a *= p.renderer.name.StartsWith("BeamCore", StringComparison.Ordinal) ? 0.4f : 0.3f;
            if (p.mat.hasGlow)
            {
                float peak = 0.01f;
                foreach (var v in p.mat.glowTrack.value) peak = Mathf.Max(peak, v);
                float k = Mathf.Lerp(0.55f, 1.1f, p.mat.glowTrack.At(frame) / peak);
                c.r *= k; c.g *= k; c.b *= k;
            }
            p.renderer.GetPropertyBlock(block, p.mat.slot);
            block.SetColor(BaseColor, c);
            p.renderer.SetPropertyBlock(block, p.mat.slot);
        }

        /// <summary>A point given in the preview's coordinates, in the world.</summary>
        Vector3 At(Vector3 blend) => root.TransformPoint(blendOrigin + (blendX * blend.x + blendY * blend.y + blendZ * blend.z) * unit);
        Vector3 At(float x, float y, float z) => At(new Vector3(x, y, z));
        Vector3 Ground => At(0f, 0f, 0f);
        Vector3 HeadCentre => At(0f, -0.02f, 0.95f);
        Vector3 Fwd => (At(0f, -1f, 0f) - At(0f, 0f, 0f)).normalized;
        Vector3 Side => (At(-1f, 0f, 0f) - At(0f, 0f, 0f)).normalized;     // the knight's right hand side

        /// <summary>The emote at <paramref name="t"/> seconds. Times must rise.</summary>
        public void Evaluate(float t, Camera camera)
        {
            if (!Valid) return;
            float from = time;
            time = Mathf.Max(t, time);
            bool on = Info.loop || time < Info.length;
            if (on)
            {
                float clipTime = KnightEmoteCatalog.ClipTime(Info, time);
                clip.SampleAnimation(model, clipTime);
                float frame = clipTime * 30f + 1f;
                int whole = Mathf.RoundToInt(frame);
                foreach (var p in parts)
                    if (p.renderer != null) p.renderer.enabled = data.ShownAt(p.name, whole);
                foreach (var p in fading) Paint(p, frame);
                if (body != null && body.HasProperty("_BaseColor"))
                {
                    float amount = data.Tint.At(frame);
                    Color toward = data.TintColor(frame);
                    if (dark && toward.r > 0.3f && toward.r > toward.g * 2f) toward.r *= 3f;      // red on charcoal
                    body.SetColor("_BaseColor", bodyColor * Color.Lerp(Color.white, toward, amount));
                }
                foreach (var c in cloths)
                    if (c.t != null)    // the little flags flap about their poles
                        c.t.Rotate(Vector3.up, Mathf.Sin(time * 11f + c.phase) * 13f + Mathf.Sin(time * 5.3f + c.phase) * 6f, Space.World);
                PoseFace(FaceAt(time));
                MovePolys(whole);
                MoveFlames(frame, camera);
            }
            if (on != shown)
            {
                shown = on;
                model.SetActive(on);
                if (!on) HideFlames();
            }
            RunCues(from, time);
            fx.Tick(time, camera);
        }

        /// <summary>R1164: back to before its first moment, to be shown again (the shop's stand); what is in the air goes.</summary>
        public void Rewind()
        {
            time = -1f;
            fx?.Clear();
        }

        /// <summary>Stops at once: the model and devices go, and the effects with them.</summary>
        public void Dispose()
        {
            fx?.Dispose();
            if (polys != null)
                foreach (var p in polys)
                    if (p.mesh != null) Destroy(p.mesh);
            if (flameMesh != null) Destroy(flameMesh);
            foreach (var m in owned)
                if (m != null) Destroy(m);
            owned.Clear();
            if (root != null) Destroy(root.gameObject);
        }

        static void Destroy(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        // ------------------------------------------------------------------ the pennant cloth (moving polygons)

        void BuildPolys()
        {
            polys = new Moving[data.Polys.Count];
            for (int i = 0; i < polys.Length; i++)
            {
                var poly = data.Polys[i];
                var go = new GameObject(poly.name);
                go.transform.SetParent(root, false);
                var mesh = new Mesh { name = poly.name, hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.sharedMaterial = alphaShader;      // flat colour, seen from both sides
                block.Clear();
                block.SetColor(BaseColor, poly.color);
                r.SetPropertyBlock(block);
                block.Clear();
                r.enabled = false;
                polys[i] = new Moving { poly = poly, mesh = mesh, renderer = r, shown = -1 };
            }
        }

        void MovePolys(int frame)
        {
            if (polys == null) return;
            for (int i = 0; i < polys.Length; i++)
            {
                var p = polys[i];
                bool on = data.ShownAt(p.poly.name, frame) && p.poly.frames.Count > 0;
                p.renderer.enabled = on;
                if (!on) continue;
                int k = p.poly.frames.BinarySearch(frame);
                if (k < 0) k = Mathf.Max(0, ~k - 1);
                if (k == p.shown) continue;
                var source = p.poly.corners[k];
                var vertices = new Vector3[source.Length];
                for (int v = 0; v < source.Length; v++)
                    vertices[v] = blendOrigin + (blendX * source[v].x + blendY * source[v].y + blendZ * source[v].z) * unit;
                p.mesh.vertices = vertices;
                if (p.shown < 0) p.mesh.triangles = p.poly.triangles;
                p.mesh.RecalculateNormals();
                p.mesh.RecalculateBounds();
                polys[i].shown = k;
            }
        }

        // ------------------------------------------------------------------ the burning mane

        /// <summary>One tongue of flame along the mane: where its foot is and how big it is, frame by frame.</summary>
        sealed class Flame
        {
            public readonly List<int> frames = new List<int>();
            public readonly List<Vector3> foot = new List<Vector3>();
            public readonly List<Vector2> size = new List<Vector2>();     // width, height (preview units)
            public Transform outer, inner;
            public Renderer outerR, innerR;
            public float phase;
        }
        readonly List<Flame> flames = new List<Flame>();
        Mesh flameMesh;

        public int FlameCount => flames.Count;

        void BuildFlames(string[] lines)
        {
            if (alphaShader == null || addShader == null) return;
            foreach (var line in lines)
            {
                var cells = line.Split('\t');
                var flame = new Flame { phase = flames.Count * 2.39f };
                foreach (var key in cells[2].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var v = key.Split(',');
                    float N(int i) => float.Parse(v[i], CultureInfo.InvariantCulture);
                    flame.frames.Add(int.Parse(v[0]));
                    flame.foot.Add(new Vector3(N(1), N(2), N(3)));
                    flame.size.Add(new Vector2(N(4), N(5)));
                }
                if (flameMesh == null) flameMesh = Tongue();
                flame.outer = FlamePart("Mane flame", alphaShader, new Color(1f, 0.38f, 0.05f, 0.92f), out flame.outerR);
                flame.inner = FlamePart("Mane flame core", addShader, new Color(1f, 0.8f, 0.25f, 0.85f), out flame.innerR);
                flames.Add(flame);
            }
        }

        Transform FlamePart(string name, Material material, Color color, out Renderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = flameMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = material;
            block.Clear();
            block.SetColor(BaseColor, color);
            r.SetPropertyBlock(block);
            block.Clear();
            r.enabled = false;
            renderer = r;
            return go.transform;
        }

        /// <summary>A flame tongue one unit high and one wide, its foot at the origin, the tip bent to one side.</summary>
        static Mesh Tongue()
        {
            var outline = new[]
            {
                new Vector3(0f, 0f), new Vector3(0.36f, 0.1f), new Vector3(0.5f, 0.3f), new Vector3(0.36f, 0.55f),
                new Vector3(0.14f, 0.74f), new Vector3(0.18f, 1f), new Vector3(-0.08f, 0.8f), new Vector3(-0.3f, 0.6f),
                new Vector3(-0.5f, 0.32f), new Vector3(-0.36f, 0.1f),
            };
            var vertices = new List<Vector3> { new Vector3(0f, 0.32f) };
            vertices.AddRange(outline);
            var triangles = new List<int>();
            for (int i = 0; i < outline.Length; i++)
            {
                triangles.Add(0);
                triangles.Add(1 + (i + 1) % outline.Length);
                triangles.Add(1 + i);
            }
            var mesh = new Mesh { name = "Knight flame", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void MoveFlames(float frame, Camera camera)
        {
            foreach (var f in flames)
            {
                int n = f.frames.Count;
                bool on = n > 0 && frame >= f.frames[0] && frame <= f.frames[n - 1];
                f.outerR.enabled = f.innerR.enabled = on;
                if (!on) continue;
                int k = f.frames.BinarySearch((int)frame);
                if (k < 0) k = Mathf.Max(0, ~k - 1);
                int next = Mathf.Min(k + 1, n - 1);
                float w = Mathf.Clamp01((frame - f.frames[k]) / Mathf.Max(1f, f.frames[next] - f.frames[k]));
                Vector3 foot = At(Vector3.Lerp(f.foot[k], f.foot[next], w));
                Vector2 size = Vector2.Lerp(f.size[k], f.size[next], w) * W;
                float flicker = 1f + 0.22f * Mathf.Sin(time * 31f + f.phase) + 0.13f * Mathf.Sin(time * 53f + f.phase * 2.3f);
                float sway = 11f * Mathf.Sin(time * 17f + f.phase);
                Quaternion look = Quaternion.identity;
                Vector3 toward = Vector3.zero;
                if (camera != null)
                {
                    Vector3 away = foot - camera.transform.position;
                    away.y = 0f;
                    if (away.sqrMagnitude > 1e-4f) look = Quaternion.LookRotation(away.normalized, Vector3.up);
                    toward = -away.normalized * (0.01f * W);
                }
                // the tongues stand in world space, upright and facing the camera
                f.outer.SetPositionAndRotation(foot, look * Quaternion.Euler(0f, 0f, sway));
                f.inner.SetPositionAndRotation(foot + toward, look * Quaternion.Euler(0f, 0f, sway * 0.6f));
                f.outer.localScale = new Vector3(size.x * 1.25f, size.y * 1.1f * flicker, size.x) / Mathf.Max(1e-4f, scale);
                f.inner.localScale = new Vector3(size.x * 0.62f, size.y * 0.66f * (2f - flicker), size.x) / Mathf.Max(1e-4f, scale);
            }
        }

        void HideFlames()
        {
            foreach (var f in flames) f.outerR.enabled = f.innerR.enabled = false;
        }

        // ------------------------------------------------------------------ eyes, lid lines and cheeks

        /// <summary>What the face does. Angles in degrees; look in preview units along the side of the head
        /// (+ = toward the snout, + = up).</summary>
        struct FacePose
        {
            public float open;          // 1 open, 0.1 shut
            public float size;          // 1 normal, bigger when startled
            public float slant;         // + angry (front ends down), - sad or happy (front ends up)
            public float brow;          // lid line raised (preview units, - = pressed down on the eye)
            public Vector2 look;
            public float spin;          // each eye turns about the way it faces
            public float roll, orbit;   // each eye circles in place (dizzy)
            public float blush;         // cheek size, 1 normal

            public static FacePose Lerp(FacePose a, FacePose b, float w) => new FacePose
            {
                open = Mathf.Lerp(a.open, b.open, w),
                size = Mathf.Lerp(a.size, b.size, w),
                slant = Mathf.Lerp(a.slant, b.slant, w),
                brow = Mathf.Lerp(a.brow, b.brow, w),
                look = Vector2.Lerp(a.look, b.look, w),
                spin = Mathf.Lerp(a.spin, b.spin, w),
                roll = Mathf.Lerp(a.roll, b.roll, w),
                orbit = Mathf.Lerp(a.orbit, b.orbit, w),
                blush = Mathf.Lerp(a.blush, b.blush, w),
            };
        }

        void PoseFace(FacePose p)
        {
            PoseEye(eyeL, p, 1f);
            PoseEye(eyeR, p, -1f);
            PoseBrow(browL, p);
            PoseBrow(browR, p);
            Blush(cheekL, p.blush);
            Blush(cheekR, p.blush);
        }

        void PoseEye(in Face e, in FacePose p, float side)
        {
            if (e.bone == null) return;
            e.bone.localRotation = e.rotation * Quaternion.AngleAxis(p.slant * 0.6f * e.tilt + p.spin * side, e.normal);
            float height = p.size * Mathf.Max(0.1f, p.open);
            float width = p.size * (p.open < 0.35f ? 1.25f : 1f);       // a shut eye reads as a wider line
            e.bone.localScale = Scaled(e, width, height);
            float along = p.look.x, up = p.look.y;
            if (p.orbit > 0f)
            {
                float a = p.roll * side * Mathf.Deg2Rad;
                along += Mathf.Cos(a) * p.orbit;
                up += Mathf.Sin(a) * p.orbit;
            }
            // a widened, moved or dizzy eye stands a little proud of the head so it stays visible
            float proud = Mathf.Max(0f, p.size - 1f) * 0.016f + p.orbit * 0.4f + Mathf.Abs(p.look.x) * 0.25f;
            e.bone.localPosition = e.position + (e.alongP * along + e.upP * up + e.outP * proud) * W;
        }

        void PoseBrow(in Face b, in FacePose p)
        {
            if (b.bone == null) return;
            b.bone.localRotation = b.rotation * Quaternion.AngleAxis(p.slant * b.tilt, b.normal);
            float proud = Mathf.Max(0f, p.size - 1f) * 0.02f + p.orbit * 0.4f + Mathf.Abs(p.slant) * 0.0002f;
            // the line comes down with a shutting eye and lifts with a widened one
            float lift = p.brow - (1f - Mathf.Clamp01(p.open)) * 0.022f + Mathf.Max(0f, p.size - 1f) * 0.028f;
            b.bone.localPosition = b.position + (b.upP * lift + b.outP * proud) * W;
        }

        static Vector3 Scaled(in Face e, float width, float height)
        {
            Vector3 s = e.scale;
            Vector3 up = new Vector3(Mathf.Abs(e.up.x), Mathf.Abs(e.up.y), Mathf.Abs(e.up.z));
            Vector3 right = new Vector3(Mathf.Abs(e.right.x), Mathf.Abs(e.right.y), Mathf.Abs(e.right.z));
            s.x *= up.x > 0.7f ? height : right.x > 0.7f ? width : 1f;
            s.y *= up.y > 0.7f ? height : right.y > 0.7f ? width : 1f;
            s.z *= up.z > 0.7f ? height : right.z > 0.7f ? width : 1f;
            return s;
        }

        void Blush(in Face c, float size)
        {
            if (c.bone == null) return;
            float k = Mathf.Max(0.1f, size);
            c.bone.localScale = Scaled(c, k, k);
            c.bone.localPosition = c.position + c.outP * (Mathf.Max(0f, k - 1f) * 0.012f * W);
        }
    }
}
