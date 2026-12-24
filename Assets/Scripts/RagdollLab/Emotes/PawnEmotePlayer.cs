using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Plays one pawn emote (R938): the baked emote model (two-piece arms, squash, props) in the pawn's team material,
    /// its eyes on their own bones (spun, squeezed, widened), and the emote's effects and sound cues
    /// (PawnEmotePlayer.Cues). Driven by <see cref="Evaluate"/> with rising times, so the game and the capture check
    /// see the same picture. It moves no physics: the pawn under it stays where it stands (EMOTES §3.4).
    /// </summary>
    public sealed partial class PawnEmotePlayer : IDisposable
    {
        public readonly PawnEmoteId Id;
        public readonly PawnEmoteCatalog.Info Info;

        /// <summary>(sound name in Resources/Emotes/Sfx, level 0..1, pitch, where)</summary>
        public Action<string, float, float, Vector3> Sound;

        readonly Transform root;        // on the ground, facing the pawn's way
        readonly GameObject model;
        readonly AnimationClip clip;
        readonly PawnEmoteFx fx;
        readonly List<Material> owned = new List<Material>();
        Material body;
        Color bodyColor = Color.white;

        Transform head, handL, handR, footL, footR, hips, spine, elbowL, elbowR;
        Vector3 headCentreLocal;        // in the head bone

        struct Eye
        {
            public Transform bone;
            public Vector3 position, scale;
            public Quaternion rotation;
            public Vector3 up, right, forward;     // which way in the bone's own axes
        }
        Eye eyeL, eyeR;

        float time = -1f;
        bool shown = true;

        public bool Valid => model != null && clip != null;
        public Transform Root => root;
        public int EffectCount => fx?.Count ?? 0;

        /// <summary>Screen flashes and glows are turned down by the comfort setting (GameSettings.FlashScale).</summary>
        public float FlashScale { set { if (fx != null) fx.FlashScale = value; } }

        public PawnEmotePlayer(PawnEmoteId id, Material teamMaterial, Vector3 ground, Vector3 facing, Transform parent = null)
        {
            Id = id;
            Info = PawnEmoteCatalog.Of(id);
            root = new GameObject("Emote " + id).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(ground, Quaternion.identity);

            var source = Resources.Load<GameObject>("Emotes/Pawn/" + Info.model);
            foreach (var c in Resources.LoadAll<AnimationClip>("Emotes/Pawn/" + Info.model))
                if (!c.name.StartsWith("__preview", StringComparison.Ordinal)) { clip = c; break; }
            if (source == null || clip == null)
            {
                Debug.LogError($"[Emote] Resources/Emotes/Pawn/{Info.model}: model {(source != null)}, clip {(clip != null)}");
                return;
            }
            model = Object.Instantiate(source, root, false);
            model.name = Info.model;
            foreach (var a in model.GetComponentsInChildren<Animator>(true)) Destroy(a);
            foreach (var a in model.GetComponentsInChildren<Animation>(true)) Destroy(a);
            clip.SampleAnimation(model, PawnEmoteCatalog.ClipLead);

            FindParts();
            Orient(facing);
            Dress(teamMaterial);
            fx = new PawnEmoteFx(parent, 1129 + (int)id);
            BuildCues();
        }

        Transform Find(string name)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        void FindParts()
        {
            head = Find("mixamorig:Head");
            handL = Find("mixamorig:LeftHand");
            handR = Find("mixamorig:RightHand");
            footL = Find("mixamorig:LeftFoot");
            footR = Find("mixamorig:RightFoot");
            hips = Find("mixamorig:Hips");
            spine = Find("mixamorig:Spine1");
            elbowL = Find("ElbowLeft");
            elbowR = Find("ElbowRight");
            eyeL.bone = Find("EyeL");
            eyeR.bone = Find("EyeR");
            if (head == null || eyeL.bone == null || eyeR.bone == null || handL == null || handR == null)
                Debug.LogError("[Emote] " + Info.model + ": head, hand or eye bones not found (re-export with export_unity.py)");
        }

        /// <summary>Turns the root so the face (the eyes' side of the head) looks along <paramref name="facing"/>, and
        /// remembers the head's centre and each eye's own axes in that standing pose.</summary>
        void Orient(Vector3 facing)
        {
            if (eyeL.bone == null || head == null) return;
            Vector3 eyes = (eyeL.bone.position + eyeR.bone.position) * 0.5f;
            Vector3 face = eyes - head.position;
            face.y = 0f;
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            if (face.sqrMagnitude > 1e-6f)
                // About the upright alone: FromToRotation may turn it over sideways when it is to face the very other way (R1135).
                root.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(face, facing, Vector3.up), Vector3.up) * root.rotation;
            eyes = (eyeL.bone.position + eyeR.bone.position) * 0.5f;
            // The eyes sit on the front of the head ball (radius 0.2): its middle is behind and a little above them.
            Vector3 centre = eyes - root.forward * 0.165f + root.up * 0.057f;
            headCentreLocal = head.InverseTransformPoint(centre);
            eyeL = Remember(eyeL.bone);
            eyeR = Remember(eyeR.bone);
        }

        Eye Remember(Transform bone) => new Eye
        {
            bone = bone,
            position = bone.localPosition,
            scale = bone.localScale,
            rotation = bone.localRotation,
            up = bone.InverseTransformDirection(root.up),
            right = bone.InverseTransformDirection(root.right),
            forward = bone.InverseTransformDirection(root.forward),
        };

        void Dress(Material team)
        {
            if (team != null)
            {
                body = new Material(team) { name = team.name + " (emote)" };
                owned.Add(body);
                if (body.HasProperty("_BaseColor")) bodyColor = body.GetColor("_BaseColor");
            }
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                Material m = r.name switch
                {
                    "PaperCrown" => Prop(team, new Color(1f, 0.78f, 0.22f)),
                    "Exclaim" => Prop(team, new Color(1f, 0.36f, 0.18f)),
                    "Handkerchief" => Prop(team, Color.white, HankieCloth()),
                    _ => body,
                };
                if (m == null) continue;
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
                if (r is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
            }
        }

        static Texture2D hankie;

        /// <summary>A checked handkerchief: plain white read as a blank card in front of the face.</summary>
        static Texture2D HankieCloth()
        {
            if (hankie != null) return hankie;
            const int n = 64;
            hankie = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Emote handkerchief", hideFlags = HideFlags.HideAndDontSave };
            Color cloth = new Color(0.93f, 0.95f, 1f), line = new Color(0.36f, 0.6f, 0.95f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool edge = x < 6 || y < 6 || x >= n - 6 || y >= n - 6;
                    bool check = x % 16 < 3 || y % 16 < 3;
                    hankie.SetPixel(x, y, edge ? line : check ? Color.Lerp(cloth, line, 0.55f) : cloth);
                }
            hankie.Apply();
            return hankie;
        }

        Material Prop(Material team, Color color, Texture2D picture = null)
        {
            if (team == null) return null;
            var m = new Material(team) { name = "Emote prop" };
            if (m.HasProperty("_Stripes")) m.SetFloat("_Stripes", 0f);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", picture != null ? picture : Texture2D.whiteTexture);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            owned.Add(m);
            return m;
        }

        public Vector3 HeadCentre => head != null ? head.TransformPoint(headCentreLocal) : root.position + Vector3.up * 0.8f;
        public Vector3 HeadTop => HeadCentre + Vector3.up * 0.22f;
        public Vector3 Ground => root.position;
        Vector3 Hand(bool right) => (right ? handR : handL) != null ? (right ? handR : handL).position : root.position + Vector3.up * 0.5f;
        Vector3 Foot(bool right) => (right ? footR : footL) != null ? (right ? footR : footL).position : root.position;
        Vector3 EyeAt(bool right) => (right ? eyeR : eyeL).bone != null ? (right ? eyeR : eyeL).bone.position : HeadCentre;
        /// <summary>A point on the ground under <paramref name="p"/>.</summary>
        Vector3 Down(Vector3 p) => new Vector3(p.x, root.position.y + 0.012f, p.z);
        Vector3 Fwd => root.forward;
        Vector3 Side => root.right;       // the pawn's right hand side

        /// <summary>The emote at <paramref name="t"/> seconds. Times must rise; effects follow their own ages.</summary>
        public void Evaluate(float t, Camera camera)
        {
            if (!Valid) return;
            float from = time;
            time = Mathf.Max(t, time);
            bool on = Info.loop || time < Info.length;
            if (on)
            {
                clip.SampleAnimation(model, PawnEmoteCatalog.ClipTime(Info, time));
                SitUpDizzy(time);
                PoseEyes(EyesAt(Info.loop ? time % Info.length : time));
                Tint(TintAt(time));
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

        /// <summary>Stops at once: the model goes, and the effects with it.</summary>
        public void Dispose()
        {
            fx?.Dispose();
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

        /// <summary>The tantrum's dizzy hold: the baked pose is still bowed over the floor, so the chest and head are
        /// lifted to show the face, and the whole upper body sways.</summary>
        void SitUpDizzy(float t)
        {
            float w = DizzyWeight(t);
            if (w <= 0f || spine == null || head == null) return;
            float into = t - Info.holdAt;
            // R1181: the elbow balls stand beside the skeleton, not in it: they go with the arms when the chest is turned.
            Vector3 atL = elbowL != null ? spine.InverseTransformPoint(elbowL.position) : Vector3.zero;
            Vector3 atR = elbowR != null ? spine.InverseTransformPoint(elbowR.position) : Vector3.zero;
            spine.rotation = Quaternion.AngleAxis(-34f * w, root.right) *
                             Quaternion.AngleAxis(11f * w * Mathf.Sin(into * 13f), root.forward) * spine.rotation;
            if (elbowL != null) elbowL.position = spine.TransformPoint(atL);
            if (elbowR != null) elbowR.position = spine.TransformPoint(atR);
            head.rotation = Quaternion.AngleAxis(-16f * w + 8f * w * Mathf.Cos(into * 13f), root.right) *
                            Quaternion.AngleAxis(-14f * w * Mathf.Sin(into * 13f), root.forward) * head.rotation;
        }

        /// <summary>0 outside the hold, easing to 1 within it.</summary>
        float DizzyWeight(float t)
        {
            if (Id != PawnEmoteId.Tantrum || Info.holdFor <= 0f) return 0f;
            float into = t - Info.holdAt, left = Info.holdAt + Info.holdFor - t;
            return Mathf.SmoothStep(0f, 1f, into / 0.18f) * Mathf.SmoothStep(0f, 1f, left / 0.16f);
        }

        // ------------------------------------------------------------------ eyes and tint

        /// <summary>What the eyes do. Angles in degrees; look in metres across the face.</summary>
        struct EyePose
        {
            public float openL, openR;      // 1 open, 0.1 shut
            public float size;              // 1 normal, bigger when startled
            public float slant;             // + angry (inner ends down), - sad (inner ends up)
            public Vector2 look;            // right, up
            public float spin;              // the whole eye turns about the way it faces
            public float roll;              // each eye circles in place by this much (dizzy), radius below
            public float orbit;

            public static EyePose Plain => new EyePose { openL = 1f, openR = 1f, size = 1f };

            public static EyePose Lerp(EyePose a, EyePose b, float w) => new EyePose
            {
                openL = Mathf.Lerp(a.openL, b.openL, w),
                openR = Mathf.Lerp(a.openR, b.openR, w),
                size = Mathf.Lerp(a.size, b.size, w),
                slant = Mathf.Lerp(a.slant, b.slant, w),
                look = Vector2.Lerp(a.look, b.look, w),
                spin = Mathf.Lerp(a.spin, b.spin, w),
                roll = Mathf.Lerp(a.roll, b.roll, w),
                orbit = Mathf.Lerp(a.orbit, b.orbit, w),
            };
        }

        void PoseEyes(EyePose p)
        {
            PoseEye(eyeL, p, p.openL, -1f);
            PoseEye(eyeR, p, p.openR, 1f);
        }

        void PoseEye(in Eye e, in EyePose p, float open, float side)
        {
            if (e.bone == null) return;
            e.bone.localPosition = e.position;
            e.bone.localScale = e.scale;
            // side: -1 the pawn's left eye, +1 the right one. Slant tips the inner ends, spin turns both the same way.
            e.bone.localRotation = e.rotation * Quaternion.AngleAxis(p.slant * side + p.spin * side, e.forward);
            Vector3 s = e.scale;
            Vector3 up = new Vector3(Mathf.Abs(e.up.x), Mathf.Abs(e.up.y), Mathf.Abs(e.up.z));
            Vector3 right = new Vector3(Mathf.Abs(e.right.x), Mathf.Abs(e.right.y), Mathf.Abs(e.right.z));
            float height = p.size * Mathf.Max(0.08f, open);
            float width = p.size * (open < 0.35f ? 1.18f : 1f);       // a shut eye reads as a wider line
            s.x *= up.x > 0.7f ? height : right.x > 0.7f ? width : 1f;
            s.y *= up.y > 0.7f ? height : right.y > 0.7f ? width : 1f;
            s.z *= up.z > 0.7f ? height : right.z > 0.7f ? width : 1f;
            e.bone.localScale = s;
            Vector3 move = root.right * p.look.x + root.up * p.look.y;
            if (p.orbit > 0f)
            {
                float a = (p.roll * side) * Mathf.Deg2Rad;
                move += (root.right * Mathf.Cos(a) + root.up * Mathf.Sin(a)) * p.orbit;
            }
            // a widened or dizzy eye stands a little proud of the head so it stays visible
            move += root.forward * Mathf.Max(0f, p.size - 1f) * 0.03f + root.forward * p.orbit * 0.4f;
            if (e.bone.parent != null) e.bone.localPosition = e.position + e.bone.parent.InverseTransformVector(move);
        }

        void Tint(Color multiply)
        {
            if (body == null || !body.HasProperty("_BaseColor")) return;
            body.SetColor("_BaseColor", bodyColor * multiply);
        }
    }
}
