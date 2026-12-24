using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Plays one queen emote (R946): the baked model (the queen and the court's things - carpet, fan, cushion, screen,
    /// sceptre, roses, ballroom floor, chandelier) in the queen's team material, her eyes, their glints and lashes on
    /// their own bones, and the preview's effects replayed as flat shapes (PawnEmoteFx) with sounds
    /// (QueenEmotePlayer.Cues). Driven by <see cref="Evaluate"/> with rising times. It moves no physics: the pawn under
    /// it stays where it stands (EMOTES §3.4).
    /// </summary>
    public sealed partial class QueenEmotePlayer : IDisposable
    {
        // The queen in the preview's Blender units: her height, and where her eye bones are (export_unity.py prints them).
        const float BlendHeight = 1.608f, BlendEyeGap = 0.150f, BlendEyeForward = 0.150f, BlendEyeUp = 1.166f;

        public readonly QueenEmoteId Id;
        public readonly QueenEmoteCatalog.Info Info;

        /// <summary>(sound name in Resources/Emotes/Sfx, level 0..1, pitch, where)</summary>
        public Action<string, float, float, Vector3> Sound;

        readonly Transform root;
        readonly GameObject model;
        readonly AnimationClip clip;
        readonly QueenEmoteData data;
        readonly PawnEmoteFx fx;
        readonly List<Material> owned = new List<Material>();
        Material body, alphaShader, addShader;
        Color bodyColor = Color.white;
        MaterialPropertyBlock block;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        struct Part { public string name; public Renderer renderer; }
        readonly List<Part> parts = new List<Part>();                 // renderers with visibility spans
        struct Painted { public Renderer renderer; public QueenEmoteData.Mat mat; }
        readonly List<Painted> fading = new List<Painted>();          // flat slots, painted every frame

        struct Face
        {
            public Transform bone;
            public Vector3 position, scale;
            public Quaternion rotation;
            public Vector3 up, right, forward;
        }
        Face eyeL, eyeR, starL, starR, lashL, lashR;
        struct Moving { public QueenEmoteData.Poly poly; public Mesh mesh; public Renderer renderer; public int shown; }
        Moving[] polys;
        readonly bool dark;     // the black set: the cold tint has to brighten to show on it
        Transform head, handL, handR;

        // the preview's axes measured in the model's space (at root scale 1)
        Vector3 blendX, blendY, blendZ, blendOrigin;
        float unit = 1f;        // model metres per Blender unit
        float scale = 1f;       // root scale: the drawn queen over the model

        float time = -1f;
        bool shown = true;
        Camera eye;             // the camera of the last Evaluate: effects drawn along the screen need it

        public bool Valid => model != null && clip != null && data != null && eyeL.bone != null;
        public Transform Root => root;
        public QueenEmoteData Data => data;
        public int EffectCount => fx?.Count ?? 0;
        /// <summary>World metres per preview unit: effect positions and sizes are multiplied by it.</summary>
        public float W => unit * scale;

        public float FlashScale { set { if (fx != null) fx.FlashScale = value; } }

        /// <param name="height">How tall the queen is drawn in the world (m).</param>
        public QueenEmotePlayer(QueenEmoteId id, Material teamMaterial, Vector3 ground, Vector3 facing, float height, bool blackTeam = false, Transform parent = null)
        {
            Id = id;
            dark = blackTeam;
            Info = QueenEmoteCatalog.Of(id);
            root = new GameObject("Queen emote " + id).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            string path = "Emotes/Queen/" + Info.model;
            var source = Resources.Load<GameObject>(path);
            foreach (var c in Resources.LoadAll<AnimationClip>(path))
                if (!c.name.StartsWith("__preview", StringComparison.Ordinal)) { clip = c; break; }
            var text = Resources.Load<TextAsset>(path);
            if (source == null || clip == null || text == null)
            {
                Debug.LogError($"[Emote] Resources/{path}: model {(source != null)}, clip {(clip != null)}, manifest {(text != null)}");
                return;
            }
            data = EmoteTexts.Read(path, text, QueenEmoteData.Parse);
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
            fx = new PawnEmoteFx(parent, 4127 + (int)id);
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
            starL.bone = Find("StarL");
            starR.bone = Find("StarR");
            lashL.bone = Find("LashL");
            lashR.bone = Find("LashR");
        }

        /// <summary>Measures the preview's axes and unit from the eye bones (the root still at identity), sizes the
        /// model to the drawn queen, turns her face along <paramref name="facing"/> and stands her on
        /// <paramref name="ground"/>.</summary>
        void Place(Vector3 ground, Vector3 facing, float height)
        {
            Vector3 l = eyeL.bone.position, r = eyeR.bone.position, mid = (l + r) * 0.5f;
            blendZ = Vector3.up;
            blendX = Vector3.ProjectOnPlane(l - r, Vector3.up).normalized;    // the queen's left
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
            if (starL.bone != null) starL = Remember(starL.bone, face);
            if (starR.bone != null) starR = Remember(starR.bone, face);
            if (lashL.bone != null) lashL = Remember(lashL.bone, face);
            if (lashR.bone != null) lashR = Remember(lashR.bone, face);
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
                body = new Material(team) { name = team.name + " (queen emote)" };
                owned.Add(body);
                if (body.HasProperty("_BaseColor")) bodyColor = body.GetColor("_BaseColor");
            }
            var shader = Resources.Load<Shader>("Emotes/CFEmoteFx");
            if (shader != null)
            {
                alphaShader = Flat(shader, UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                addShader = Flat(shader, UnityEngine.Rendering.BlendMode.One);
            }
            var byRenderer = new Dictionary<string, List<QueenEmoteData.Mat>>();
            foreach (var m in data.Materials)
            {
                if (!byRenderer.TryGetValue(m.renderer, out var list)) byRenderer[m.renderer] = list = new List<QueenEmoteData.Mat>();
                list.Add(m);
            }
            var props = new Dictionary<Color, Material>();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
                if (data.Visible.ContainsKey(r.name)) parts.Add(new Part { name = r.name, renderer = r });
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = body;
                if (r.name != "Queen" && byRenderer.TryGetValue(r.name, out var list))
                {
                    bool allFlat = true;
                    foreach (var m in list)
                    {
                        if (m.slot >= mats.Length) continue;
                        // floor light, beams, glints of the devices: flat colour; solid things are lit like the pieces
                        if (m.flat && alphaShader != null)
                        {
                            mats[m.slot] = m.additive ? addShader : alphaShader;
                            fading.Add(new Painted { renderer = r, mat = m });
                        }
                        else
                        {
                            allFlat = false;
                            if (!props.TryGetValue(m.color, out var made)) props[m.color] = made = Prop(team, m.color);
                            if (made != null) mats[m.slot] = made;
                        }
                    }
                    if (allFlat) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                if (data.Layers.TryGetValue(r.name, out int layer)) r.sortingOrder = layer;
                r.sharedMaterials = mats;
            }
            foreach (var p in fading) Paint(p, 1f);
        }

        Material Flat(Shader shader, UnityEngine.Rendering.BlendMode to)
        {
            var m = new Material(shader) { name = "Queen emote light" };
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)to);
            owned.Add(m);
            return m;
        }

        Material Prop(Material team, Color color)
        {
            if (team == null) return null;
            var m = new Material(team) { name = "Queen emote prop" };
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
                float k = Mathf.Lerp(0.6f, 1.12f, p.mat.glowTrack.At(frame) / peak);
                c.r *= k; c.g *= k; c.b *= k;
            }
            block.Clear();
            block.SetColor(BaseColor, c);
            p.renderer.SetPropertyBlock(block, p.mat.slot);
        }

        /// <summary>A point given in the preview's coordinates, in the world.</summary>
        Vector3 At(Vector3 blend) => root.TransformPoint(blendOrigin + (blendX * blend.x + blendY * blend.y + blendZ * blend.z) * unit);
        Vector3 At(float x, float y, float z) => At(new Vector3(x, y, z));
        Vector3 Direction(Vector3 blend) => root.TransformDirection(blendX * blend.x + blendY * blend.y + blendZ * blend.z).normalized;
        Vector3 Ground => At(0f, 0f, 0f);
        Vector3 HeadCentre => At(0f, 0f, 1.2f);
        Vector3 Fwd => Direction(new Vector3(0f, -1f, 0f));
        Vector3 Side => Direction(new Vector3(-1f, 0f, 0f));     // the queen's right hand side

        /// <summary>A world point in the preview's coordinates (the batch check compares the hands with it).</summary>
        public Vector3 ToBlend(Vector3 world)
        {
            Vector3 local = (root.InverseTransformPoint(world) - blendOrigin) / unit;
            return new Vector3(Vector3.Dot(local, blendX), Vector3.Dot(local, blendY), Vector3.Dot(local, blendZ));
        }

        /// <summary>Poses the model at a manifest frame without running any effect (batch check).</summary>
        public void Pose(int frame)
        {
            if (Valid) clip.SampleAnimation(model, (frame - 1) / 30f);
        }

        /// <summary>The emote at <paramref name="t"/> seconds. Times must rise.</summary>
        public void Evaluate(float t, Camera camera)
        {
            if (!Valid) return;
            eye = camera;
            float from = time;
            time = Mathf.Max(t, time);
            bool on = Info.loop || time < Info.length;
            if (on)
            {
                float clipTime = QueenEmoteCatalog.ClipTime(Info, time);
                clip.SampleAnimation(model, clipTime);
                float frame = clipTime * 30f + 1f;
                int whole = Mathf.RoundToInt(frame);
                foreach (var p in parts)
                    if (p.renderer != null) p.renderer.enabled = data.ShownAt(p.name, whole);
                foreach (var p in fading) Paint(p, frame);
                if (body != null && body.HasProperty("_BaseColor"))
                {
                    float amount = data.Tint.At(frame);
                    // a blue multiply barely shows on charcoal: the black queen is lifted toward a cold blue instead
                    Color toward = dark ? new Color(0.9f, 1.2f, 2.1f) : new Color(0.62f, 0.83f, 1.2f);
                    body.SetColor("_BaseColor", bodyColor * Color.Lerp(Color.white, toward, Mathf.Clamp01(amount * 2f)));
                }
                PoseFace(FaceAt(time));
                MovePolys(whole);
            }
            if (on != shown)
            {
                shown = on;
                model.SetActive(on);
            }
            TickPool(on);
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
            DisposePool();
            foreach (var m in owned)
                if (m != null) Destroy(m);
            owned.Clear();
            if (root != null)
            {
                root.gameObject.SetActive(false);
                Destroy(root.gameObject);
            }
        }

        static void Destroy(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        // ------------------------------------------------------------------ the waltz's light ribbons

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
                var mats = new Material[poly.colors.Count];
                for (int k = 0; k < mats.Length; k++) mats[k] = alphaShader;      // flat colour, seen from both sides
                r.sharedMaterials = mats;
                for (int k = 0; k < mats.Length; k++)
                {
                    block.Clear();
                    block.SetColor(BaseColor, poly.colors[k]);
                    r.SetPropertyBlock(block, k);
                }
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
                if (p.shown < 0)
                {
                    p.mesh.subMeshCount = p.poly.triangles.Count;
                    for (int s = 0; s < p.poly.triangles.Count; s++) p.mesh.SetTriangles(p.poly.triangles[s], s);
                }
                p.mesh.RecalculateNormals();
                p.mesh.RecalculateBounds();
                polys[i].shown = k;
            }
        }

        // ------------------------------------------------------------------ eyes, their glints and lashes

        /// <summary>What the eyes do. Angles in degrees; look in preview units across the face (+ = the queen's
        /// right, + = up).</summary>
        struct FacePose
        {
            public float openL, openR;      // 1 open, 0.1 shut
            public float size;              // 1 normal, bigger when startled
            public float slant;             // + cold or angry (inner ends down), - soft or happy (inner ends up)
            public Vector2 look;
            public float cross;             // 0..1: both eyes turn in and up to the tip of the nose
            public float star;              // the eight-point glint in the eye, 1 normal

            public static FacePose Lerp(FacePose a, FacePose b, float w) => new FacePose
            {
                openL = Mathf.Lerp(a.openL, b.openL, w),
                openR = Mathf.Lerp(a.openR, b.openR, w),
                size = Mathf.Lerp(a.size, b.size, w),
                slant = Mathf.Lerp(a.slant, b.slant, w),
                look = Vector2.Lerp(a.look, b.look, w),
                cross = Mathf.Lerp(a.cross, b.cross, w),
                star = Mathf.Lerp(a.star, b.star, w),
            };
        }

        void PoseFace(FacePose p)
        {
            // -1 / 1: the side, for slants and crossing (the eye on her left is "L")
            PoseEye(eyeL, starL, lashL, p, p.openL, -1f);
            PoseEye(eyeR, starR, lashR, p, p.openR, 1f);
        }

        void PoseEye(in Face e, in Face glint, in Face lash, in FacePose p, float open, float side)
        {
            if (e.bone == null) return;
            Vector3 forward = Fwd, right = Side;
            // inward is toward the other eye: her left eye moves to her right and the other way round
            Vector3 inward = right * -side;
            Vector3 move = (right * p.look.x + Vector3.up * p.look.y) * W
                         + (inward * 0.015f + Vector3.up * 0.012f) * (p.cross * W);
            // the goblet head widens upward and curves away: a moved or widened eye stands a little proud
            float proud = Mathf.Max(0f, p.size - 1f) * 0.016f + Mathf.Abs(p.look.x) * 0.4f + Mathf.Max(0f, p.look.y) * 0.45f
                          + p.cross * 0.012f;

            float height = p.size * Mathf.Max(0.09f, open);
            float width = p.size * (open < 0.35f ? 1.25f : 1f);       // a shut eye reads as a wider line
            e.bone.localRotation = e.rotation * Quaternion.AngleAxis(p.slant * side, e.forward);
            e.bone.localScale = Scaled(e, width, height);
            Move(e, move + forward * (proud * W));

            if (glint.bone != null)
            {
                // the glint is the queen's "pupil": it leads where she looks, and goes out when the eye shuts
                float k = open < 0.35f ? 0.01f : Mathf.Max(0.01f, p.star);
                glint.bone.localScale = glint.scale * k;
                glint.bone.localPosition = glint.position;
                Vector3 lead = (right * (p.look.x * 0.35f) + Vector3.up * (p.look.y * 0.45f)
                                + (inward * 0.017f + Vector3.up * 0.012f) * p.cross
                                + forward * (0.003f + p.cross * 0.012f + Mathf.Abs(p.look.x) * 0.25f + Mathf.Abs(p.look.y) * 0.2f)) * W;
                if (glint.bone.parent != null) glint.bone.localPosition += glint.bone.parent.InverseTransformVector(lead);
            }

            if (lash.bone != null)
            {
                // the lashes are the lids: they come down with a closing eye and lift with a startled one
                float drop = (1f - Mathf.Clamp(open, 0f, 1f)) * 0.052f - Mathf.Max(0f, p.size - 1f) * 0.05f;
                lash.bone.localRotation = lash.rotation * Quaternion.AngleAxis(p.slant * 1.3f * side, lash.forward);
                lash.bone.localScale = Scaled(lash, open < 0.35f ? 1.12f : 1f, 1f);
                Move(lash, move * 0.6f + (Vector3.up * -drop + forward * (Mathf.Max(0f, -drop) * 0.5f + proud * 0.7f + 0.002f)) * W);
            }
        }

        static void Move(in Face f, Vector3 worldOffset)
        {
            f.bone.localPosition = f.position;
            if (f.bone.parent != null) f.bone.localPosition = f.position + f.bone.parent.InverseTransformVector(worldOffset);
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
    }
}
