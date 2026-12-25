using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Plays one rook emote (R941): the baked model (the rook and its devices - walls, cannons, bricks, flag lines) in
    /// the rook's team material, its eyes and cheeks on their own bones, and the preview's effects replayed as glowing
    /// shapes (PawnEmoteFx) with sounds (RookEmotePlayer.Cues). Driven by <see cref="Evaluate"/> with rising times.
    /// It moves no physics: the pawn under it stays where it stands (EMOTES §3.4).
    /// </summary>
    public sealed partial class RookEmotePlayer : IDisposable
    {
        // The rook in the preview's Blender units: its height, and where its eye bones are (export_unity.py prints them).
        const float BlendHeight = 1.132f, BlendEyeGap = 0.186f, BlendEyeForward = 0.215f, BlendEyeUp = 0.691f;

        public readonly RookEmoteId Id;
        public readonly RookEmoteCatalog.Info Info;

        /// <summary>(sound name in Resources/Emotes/Sfx, level 0..1, pitch, where)</summary>
        public Action<string, float, float, Vector3> Sound;

        readonly Transform root;
        readonly GameObject model;
        readonly AnimationClip clip;
        readonly RookEmoteData data;
        readonly PawnEmoteFx fx;
        readonly List<Material> owned = new List<Material>();
        Material body, solidGlow, alphaShader, addShader;
        Color bodyColor = Color.white;
        MaterialPropertyBlock block;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        struct Part { public string name; public Renderer renderer; }
        readonly List<Part> parts = new List<Part>();                 // renderers with visibility spans
        struct Painted { public Renderer renderer; public RookEmoteData.Mat mat; }
        readonly List<Painted> fading = new List<Painted>();          // renderers whose alpha or glow changes

        struct Face
        {
            public Transform bone;
            public Vector3 position, scale;
            public Quaternion rotation;
            public Vector3 up, right, forward;
        }
        Face eyeL, eyeR, cheekL, cheekR;
        struct Moving { public RookEmoteData.Poly poly; public Mesh mesh; public Renderer renderer; public int shown; }
        Moving[] polys;
        readonly bool dark;     // the black set: an anger glow has to be brighter to show on it
        Transform head, handL, handR;

        // the preview's axes measured in the model's space (at root scale 1)
        Vector3 blendX, blendY, blendZ, blendOrigin;
        float unit = 1f;        // model metres per Blender unit
        float scale = 1f;       // root scale: the drawn rook over the model

        float time = -1f;
        bool shown = true;

        public bool Valid => model != null && clip != null && data != null && eyeL.bone != null;
        public Transform Root => root;
        public int EffectCount => fx?.Count ?? 0;
        /// <summary>World metres per preview unit: effect positions and sizes are multiplied by it.</summary>
        public float W => unit * scale;

        public float FlashScale { set { if (fx != null) fx.FlashScale = value; } }

        /// <param name="height">How tall the rook is drawn in the world (m).</param>
        public RookEmotePlayer(RookEmoteId id, Material teamMaterial, Vector3 ground, Vector3 facing, float height, bool blackTeam = false, Transform parent = null)
        {
            Id = id;
            dark = blackTeam;
            Info = RookEmoteCatalog.Of(id);
            root = new GameObject("Rook emote " + id).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            string path = "Emotes/Rook/" + Info.model;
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
            fx = new PawnEmoteFx(parent, 2941 + (int)id);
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
            cheekL.bone = Find("CheekL");
            cheekR.bone = Find("CheekR");
        }

        /// <summary>Measures the preview's axes and unit from the eye bones (the root still at identity), sizes the
        /// model to the drawn rook, turns its face along <paramref name="facing"/> and stands it on
        /// <paramref name="ground"/>.</summary>
        void Place(Vector3 ground, Vector3 facing, float height)
        {
            Vector3 l = eyeL.bone.position, r = eyeR.bone.position, mid = (l + r) * 0.5f;
            blendZ = Vector3.up;
            blendX = Vector3.ProjectOnPlane(l - r, Vector3.up).normalized;    // the rook's left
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

            eyeL = Remember(eyeL.bone, face);
            eyeR = Remember(eyeR.bone, face);
            if (cheekL.bone != null) cheekL = Remember(cheekL.bone, face);
            if (cheekR.bone != null) cheekR = Remember(cheekR.bone, face);
        }

        Face Remember(Transform bone, Vector3 modelFace)
        {
            Vector3 forward = root.rotation * modelFace, right = Vector3.Cross(Vector3.up, forward);
            return new Face
            {
                bone = bone,
                position = bone.localPosition,
                scale = bone.localScale,
                rotation = bone.localRotation,
                up = bone.InverseTransformDirection(Vector3.up),
                right = bone.InverseTransformDirection(right),
                forward = bone.InverseTransformDirection(forward),
            };
        }

        void Dress(Material team)
        {
            if (team != null)
            {
                body = new Material(team) { name = team.name + " (rook emote)" };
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
                if (r is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
                if (data.Visible.ContainsKey(r.name)) parts.Add(new Part { name = r.name, renderer = r });
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = body;
                if (r.name != "Rook" && !data.Skin.Contains(r.name) && byRenderer.TryGetValue(r.name, out var list))
                {
                    foreach (var m in list)
                    {
                        if (m.slot >= mats.Length) continue;
                        // see-through or strongly glowing parts (floor light, flames, beams) are flat effect colour;
                        // solid devices are lit like the pawns, in their own colour
                        bool light = m.hasAlpha || m.alpha < 0.98f || m.glow >= 1f;
                        if (light && alphaShader != null)
                        {
                            bool add = m.alpha < 0.3f || r.name.StartsWith("Ray", StringComparison.Ordinal) || r.name.StartsWith("Beam", StringComparison.Ordinal);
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
            var m = new Material(shader) { name = "Rook emote light" };
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)to);
            owned.Add(m);
            return m;
        }

        Material Prop(Material team, Color color)
        {
            if (team == null) return null;
            var m = new Material(team) { name = "Rook emote prop" };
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
            c.a = p.mat.hasAlpha ? p.mat.alphaTrack.At(frame) : p.mat.alpha;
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
        Vector3 HeadCentre => At(0f, 0f, 0.75f);
        Vector3 Fwd => (At(0f, -1f, 0f) - At(0f, 0f, 0f)).normalized;
        Vector3 Side => (At(-1f, 0f, 0f) - At(0f, 0f, 0f)).normalized;     // the rook's right hand side

        /// <summary>The emote at <paramref name="t"/> seconds. Times must rise.</summary>
        public void Evaluate(float t, Camera camera)
        {
            if (!Valid) return;
            float from = time;
            time = Mathf.Max(t, time);
            bool on = Info.loop || time < Info.length;
            if (on)
            {
                float clipTime = RookEmoteCatalog.ClipTime(Info, time);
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
                PoseFace(FaceAt(time));
                MovePolys(whole);
            }
            if (on != shown)
            {
                shown = on;
                model.SetActive(on);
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

        // ------------------------------------------------------------------ the moving pennants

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

        // ------------------------------------------------------------------ eyes and cheeks

        /// <summary>What the face does. Angles in degrees; look in preview units across the face (+ = the rook's
        /// right, + = up).</summary>
        struct FacePose
        {
            public float openL, openR;      // 1 open, 0.1 shut
            public float size;              // 1 normal, bigger when startled
            public float slant;             // + angry (inner ends down), - sad or happy (inner ends up)
            public Vector2 look;
            public float spin;              // each eye turns about the way it faces
            public float roll, orbit;       // each eye circles in place (dizzy)
            public float blush;             // cheek size, 1 normal

            public static FacePose Lerp(FacePose a, FacePose b, float w) => new FacePose
            {
                openL = Mathf.Lerp(a.openL, b.openL, w),
                openR = Mathf.Lerp(a.openR, b.openR, w),
                size = Mathf.Lerp(a.size, b.size, w),
                slant = Mathf.Lerp(a.slant, b.slant, w),
                look = Vector2.Lerp(a.look, b.look, w),
                spin = Mathf.Lerp(a.spin, b.spin, w),
                roll = Mathf.Lerp(a.roll, b.roll, w),
                orbit = Mathf.Lerp(a.orbit, b.orbit, w),
                blush = Mathf.Lerp(a.blush, b.blush, w),
            };
        }

        void PoseFace(FacePose p)
        {
            PoseEye(eyeL, p, p.openL, -1f);
            PoseEye(eyeR, p, p.openR, 1f);
            Blush(cheekL, p.blush);
            Blush(cheekR, p.blush);
        }

        void PoseEye(in Face e, in FacePose p, float open, float side)
        {
            if (e.bone == null) return;
            e.bone.localPosition = e.position;
            e.bone.localRotation = e.rotation * Quaternion.AngleAxis(p.slant * side + p.spin * side, e.forward);
            float height = p.size * Mathf.Max(0.08f, open);
            float width = p.size * (open < 0.35f ? 1.35f : 1f);       // a shut eye reads as a wider line
            e.bone.localScale = Scaled(e, width, height);
            Vector3 forward = Fwd, right = Side;
            Vector3 move = (right * p.look.x + Vector3.up * p.look.y) * W;
            if (p.orbit > 0f)
            {
                float a = p.roll * side * Mathf.Deg2Rad;
                move += (right * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * (p.orbit * W);
            }
            // a widened, moved or dizzy eye stands a little proud of the round tower so it stays visible
            move += forward * ((Mathf.Max(0f, p.size - 1f) * 0.02f + p.orbit * 0.5f + Mathf.Abs(p.look.x) * 0.35f) * W);
            if (e.bone.parent != null) e.bone.localPosition = e.position + e.bone.parent.InverseTransformVector(move);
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
        }
    }
}
