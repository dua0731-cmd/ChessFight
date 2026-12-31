using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// One pose of the queen at her greatsword (R1252, the fourth plan, dy 2026-12-31 11:12 KST). Lengths in metres, angles in degrees;
    /// +z is the way she faces, +x her right. All of it counts from the blow's own frame (its home and heading, <see cref="QueenFigure.Set"/>).
    /// </summary>
    public sealed class QueenPose
    {
        /// <summary>Where she is from home (y: off the floor) and the way she faces.</summary>
        public float x, y, z, yaw;
        /// <summary>All of her tipped forward / to her right, on her rim, as a chess piece tips.</summary>
        public float tilt, roll;
        /// <summary>Her back curled forward / to her right / turned to her right; her head on top of that.</summary>
        public float bend, side, twist, nod, look, cock;
        /// <summary>1 her height; less: pressed down and wider; more: drawn out. Her base so far before the middle between her feet.</summary>
        public float sq = 1f, bz;
        /// <summary>Her feet: where, and how turned (toes down, out, tipped); hl, hr 1: that foot hangs on her base, 0: it is on the floor.</summary>
        public Vector3 fl = new Vector3(-0.11f, 0f, 0f), fr = new Vector3(0.11f, 0f, 0f), flr, frr;
        public float hl, hr;
        /// <summary>Her arms: outwards, up, length (1: as modelled).</summary>
        public Vector3 ra = new Vector3(35f, -35f, 1f), la = new Vector3(35f, -35f, 1f);
        /// <summary>The way the sword points: to her right, up.</summary>
        public float sy, sp;
        /// <summary>1: her left hand is on the hilt too, so far from the middle of the grip (minus: towards the pommel).</summary>
        public float two, lo = -0.15f;
        /// <summary>1: the sword is not in her hand but at gp; hold 1: her right hand is on the hilt all the same; world 1: gp counts from home.</summary>
        public float free, hold, world;
        public Vector3 gp;
        /// <summary>How far an arm may be drawn out. drag 1: the sword's tip rests on the floor.</summary>
        public float reach = 1.75f, drag;
        Quaternion turn;
        bool turned;

        public Quaternion Blade
        {
            get => turned ? turn : Quaternion.Euler(-sp, sy, 0f);
            set { turn = value; turned = true; }
        }

        public QueenPose Copy() => (QueenPose)MemberwiseClone();
        public QueenPose With(Action<QueenPose> change) { var o = Copy(); change(o); return o; }
        /// <summary>The same pose somewhere else.</summary>
        public QueenPose At(float px, float py, float pz, float facing) { var o = Copy(); o.x = px; o.y = py; o.z = pz; o.yaw = facing; return o; }

        /// <summary>A sword out of her hand is counted from home from here on (so that two poses mix whatever each was counted from).</summary>
        public QueenPose Fixed()
        {
            if (free <= 0f || world > 0.5f) return this;
            Quaternion face = Quaternion.Euler(0f, yaw, 0f), way = Blade;
            gp = new Vector3(x, y, z) + face * gp;
            Blade = face * way;
            world = 1f;
            return this;
        }

        public static QueenPose Mix(QueenPose a, QueenPose b, float t)
        {
            float F(float p, float q) => Mathf.LerpUnclamped(p, q, t);
            Vector3 V(Vector3 p, Vector3 q) => Vector3.LerpUnclamped(p, q, t);
            var o = new QueenPose
            {
                x = F(a.x, b.x), y = F(a.y, b.y), z = F(a.z, b.z), yaw = F(a.yaw, b.yaw), tilt = F(a.tilt, b.tilt), roll = F(a.roll, b.roll),
                bend = F(a.bend, b.bend), side = F(a.side, b.side), twist = F(a.twist, b.twist), nod = F(a.nod, b.nod), look = F(a.look, b.look), cock = F(a.cock, b.cock),
                sq = F(a.sq, b.sq), bz = F(a.bz, b.bz), fl = V(a.fl, b.fl), fr = V(a.fr, b.fr), flr = V(a.flr, b.flr), frr = V(a.frr, b.frr), hl = F(a.hl, b.hl), hr = F(a.hr, b.hr),
                ra = V(a.ra, b.ra), la = V(a.la, b.la), two = F(a.two, b.two), lo = F(a.lo, b.lo), free = F(a.free, b.free), hold = F(a.hold, b.hold), world = F(a.world, b.world),
                gp = V(a.gp, b.gp), reach = F(a.reach, b.reach), drag = F(a.drag, b.drag),
            };
            // (A sword let go of or taken up is where the free one is.)
            if (a.free < 0.01f) { o.gp = b.gp; o.world = b.world; }
            else if (b.free < 0.01f) { o.gp = a.gp; o.world = a.world; }
            o.Blade = Quaternion.Slerp(a.Blade, b.Blade, t);
            return o;
        }
    }

    /// <summary>
    /// The queen drawn anew while she is at her greatsword: her own model cut into a body that bends along its whole length, tips on its rim and
    /// squashes, two short arms that can be drawn out, and two loose feet. The ragdoll's few stiff parts cannot take the poses this skill
    /// needs; the ragdoll stays where the host's rules put it and is not drawn meanwhile. Every PC makes the same figure from the moments'
    /// own places and times, so it never trails behind the network.
    /// </summary>
    public sealed class QueenFigure
    {
        sealed class Limb
        {
            public Quaternion pre;
            public Vector3 sh, dir, mitt;
            public float len;
            public int joint, stubPart, mittPart;
            public Transform stub, end;
        }

        /// <summary>A model cut up: kept as long as the game runs, one for every queen who wears it.</summary>
        sealed class Cut
        {
            public Mesh[] part;       // 0 body, 1 left stub, 2 left mitt, 3 right stub, 4 right mitt, 5 left foot, 6 right foot
            public float[] high;      // the joints her body bends in, from the floor
            public float low;
            public Limb left, right;
            public Vector3 footL, footR;
        }

        static readonly Dictionary<Mesh, Cut> cuts = new Dictionary<Mesh, Cut>();
        static readonly HashSet<string> BodyBones = new HashSet<string> { "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head", "HeadTop_End" };
        /// <summary>How much of a bend each joint takes: a stiff base, supple from the skirt to the neck, a stiff head and crown.</summary>
        static readonly float[] Share = { 0f, 0.03f, 0.07f, 0.12f, 0.15f, 0.16f, 0.15f, 0.13f, 0.11f, 0.08f };
        const float Rim = 0.205f;

        readonly Cut cut;
        readonly GameObject go;
        readonly Transform root;
        readonly Transform[] chain;
        readonly Limb left, right;
        readonly Transform footL, footR;
        readonly Renderer[] drawn;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        SkinnedMeshRenderer skin;

        /// <summary>The middle of the sword's grip, its turn (world), and where her crown is.</summary>
        public Vector3 Grip { get; private set; }
        public Quaternion Blade { get; private set; } = Quaternion.identity;
        public Vector3 Head { get; private set; }
        public Vector3 Feet => root.position;
        /// <summary>How big she is drawn (쪼꼬미: smaller).</summary>
        public float Big = 1f;

        /// <summary>Cuts her model now, so that it does not cost a frame when she calls her sword. False: it cannot be read or is no such queen.</summary>
        public static bool Ready(SkinnedMeshRenderer skin) => Of(skin) != null;

        public static QueenFigure Make(SkinnedMeshRenderer skin, Transform under)
        {
            var cut = Of(skin);
            return cut != null ? new QueenFigure(cut, skin, under) : null;
        }

        static Cut Of(SkinnedMeshRenderer skin)
        {
            var mesh = skin != null ? skin.sharedMesh : null;
            if (mesh == null) return null;
            if (cuts.TryGetValue(mesh, out var c)) return c;
            try { c = Saw(mesh, skin.bones); }
            catch (Exception ex) { Debug.LogException(ex); c = null; }
            return cuts[mesh] = c;
        }

        static Cut Saw(Mesh mesh, Transform[] bones)
        {
            if (!mesh.isReadable) return null;
            var v = mesh.vertices;
            var n = mesh.normals;
            var uv = mesh.uv;
            var paint = mesh.colors32;
            var w = mesh.boneWeights;
            if (v.Length == 0 || w.Length != v.Length || n.Length != v.Length) return null;
            // The model as it was made, standing: metres, feet on 0.
            var stands = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), Vector3.one * 100f);
            float low = float.MaxValue;
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = stands.MultiplyPoint3x4(v[i]);
                n[i] = stands.MultiplyVector(n[i]).normalized;
                low = Mathf.Min(low, v[i].y);
            }
            var part = new int[v.Length];
            var box = new Bounds[7];
            var any = new bool[7];
            for (int i = 0; i < v.Length; i++)
            {
                v[i].y -= low;
                int b = w[i].boneIndex0;
                string name = b < bones.Length && bones[b] != null ? bones[b].name.Replace("mixamorig:", "") : "";
                int k = BodyBones.Contains(name) ? 0
                    : name == "LeftArm" || name == "LeftForeArm" || name == "LeftShoulder" ? 1 : name.StartsWith("LeftHand") ? 2
                    : name == "RightArm" || name == "RightForeArm" || name == "RightShoulder" ? 3 : name.StartsWith("RightHand") ? 4
                    : name.StartsWith("Left") ? 5 : name.StartsWith("Right") ? 6 : 0;
                part[i] = k;
                if (any[k]) box[k].Encapsulate(v[i]);
                else { box[k] = new Bounds(v[i], Vector3.zero); any[k] = true; }
            }
            for (int k = 0; k < 7; k++) if (!any[k]) return null;
            // (Whichever way the model was mirrored: left is her left, -x.)
            Limb Arm(int stub, int mitt)
            {
                var a = new Limb { stubPart = stub, mittPart = mitt, mitt = box[mitt].center };
                float inner = Mathf.Min(Mathf.Abs(box[stub].min.x), Mathf.Abs(box[stub].max.x));
                Vector3 sum = Vector3.zero;
                int many = 0;
                for (int i = 0; i < v.Length; i++)
                    if (part[i] == stub && Mathf.Abs(v[i].x) < inner + 0.02f) { sum += v[i]; many++; }
                a.sh = sum / Mathf.Max(1, many);
                a.dir = (a.mitt - a.sh).normalized;
                a.len = Mathf.Max(0.02f, (a.mitt - a.sh).magnitude);
                a.pre = Quaternion.FromToRotation(a.dir, Vector3.forward);
                return a;
            }
            var c = new Cut { low = box[0].min.y, part = new Mesh[7] };
            var one = Arm(1, 2);
            var two = Arm(3, 4);
            c.left = one.mitt.x <= 0f ? one : two;
            c.right = one.mitt.x <= 0f ? two : one;
            int fl = box[5].center.x <= 0f ? 5 : 6, fr = 11 - fl;
            c.footL = new Vector3(box[fl].center.x, 0f, box[fl].center.z);
            c.footR = new Vector3(box[fr].center.x, 0f, box[fr].center.z);
            c.high = new[] { c.low, c.low + 0.10f, 0.27f, 0.35f, 0.43f, 0.50f, 0.56f, 0.62f, 0.68f, 0.74f };
            foreach (var a in new[] { c.left, c.right })
                for (int i = 0; i < c.high.Length; i++) if (c.high[i] <= a.sh.y) a.joint = i;

            Mesh Piece(int k, Vector3 about, Quaternion turn)
            {
                var map = new Dictionary<int, int>();
                var pv = new List<Vector3>();
                var pn = new List<Vector3>();
                var pu = new List<Vector2>();
                var pc = new List<Color32>();
                var tris = new List<List<int>>();
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var t = mesh.GetTriangles(s);
                    var into = new List<int>();
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        if (part[t[i]] != k) continue;
                        for (int j = 0; j < 3; j++)
                        {
                            int from = t[i + j];
                            if (!map.TryGetValue(from, out int to))
                            {
                                to = map[from] = pv.Count;
                                pv.Add(turn * (v[from] - about));
                                pn.Add(turn * n[from]);
                                if (uv.Length == v.Length) pu.Add(uv[from]);
                                if (paint.Length == v.Length) pc.Add(paint[from]);
                            }
                            into.Add(to);
                        }
                    }
                    tris.Add(into);
                }
                var o = new Mesh { name = "Queen's figure " + k, hideFlags = HideFlags.HideAndDontSave, indexFormat = pv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                o.SetVertices(pv);
                o.SetNormals(pn);
                if (pu.Count > 0) o.SetUVs(0, pu);
                if (pc.Count > 0) o.SetColors(pc);
                o.subMeshCount = tris.Count;
                for (int s = 0; s < tris.Count; s++) o.SetTriangles(tris[s], s);
                if (k == 0)
                {
                    var bw = new BoneWeight[pv.Count];
                    for (int i = 0; i < bw.Length; i++)
                    {
                        float h = pv[i].y;
                        int j = 0;
                        while (j < c.high.Length - 2 && h > c.high[j + 1]) j++;
                        float t = h >= c.high[c.high.Length - 1] ? 1f : Mathf.Clamp01((h - c.high[j]) / (c.high[j + 1] - c.high[j]));
                        bw[i] = new BoneWeight { boneIndex0 = j, weight0 = 1f - t, boneIndex1 = j + 1, weight1 = t };
                    }
                    var bind = new Matrix4x4[c.high.Length];
                    for (int i = 0; i < bind.Length; i++) bind[i] = Matrix4x4.Translate(-Vector3.up * c.high[i]);
                    o.boneWeights = bw;
                    o.bindposes = bind;
                }
                o.RecalculateBounds();
                return o;
            }
            c.part[0] = Piece(0, Vector3.zero, Quaternion.identity);
            foreach (var a in new[] { c.left, c.right })
            {
                c.part[a.stubPart] = Piece(a.stubPart, a.sh, a.pre);
                c.part[a.mittPart] = Piece(a.mittPart, a.mitt, Quaternion.identity);
            }
            c.part[5] = Piece(fl, c.footL, Quaternion.identity);
            c.part[6] = Piece(fr, c.footR, Quaternion.identity);
            return c;
        }

        QueenFigure(Cut c, SkinnedMeshRenderer from, Transform under)
        {
            cut = c;
            go = new GameObject("Queen's figure");
            root = go.transform;
            root.SetParent(under, false);
            var all = new List<Renderer>();
            Transform Part(string name, Mesh mesh)
            {
                var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                g.transform.SetParent(root, false);
                g.GetComponent<MeshFilter>().sharedMesh = mesh;
                all.Add(g.GetComponent<MeshRenderer>());
                return g.transform;
            }
            chain = new Transform[c.high.Length];
            for (int i = 0; i < chain.Length; i++)
            {
                chain[i] = new GameObject("Joint " + i).transform;
                chain[i].SetParent(root, false);
                chain[i].localPosition = Vector3.up * c.high[i];
            }
            var bg = new GameObject("Body");
            bg.transform.SetParent(root, false);
            var body = bg.AddComponent<SkinnedMeshRenderer>();
            body.sharedMesh = c.part[0];
            body.bones = chain;
            body.rootBone = chain[0];
            body.quality = SkinQuality.Bone2;
            body.updateWhenOffscreen = true;
            body.localBounds = new Bounds(Vector3.up * 0.5f, Vector3.one * 4f);
            all.Add(body);
            Limb Arm(Limb a) => new Limb { pre = a.pre, sh = a.sh, dir = a.dir, mitt = a.mitt, len = a.len, joint = a.joint, stub = Part("Arm", c.part[a.stubPart]), end = Part("Hand", c.part[a.mittPart]) };
            left = Arm(c.left);
            right = Arm(c.right);
            footL = Part("Left foot", c.part[5]);
            footR = Part("Right foot", c.part[6]);
            drawn = all.ToArray();
            Wear(from);
        }

        void Wear(SkinnedMeshRenderer from)
        {
            skin = from;
            foreach (var r in drawn)
            {
                r.sharedMaterials = from.sharedMaterials;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = from.receiveShadows;
                r.renderingLayerMask = from.renderingLayerMask;
                r.lightProbeUsage = from.lightProbeUsage;
                r.gameObject.layer = from.gameObject.layer;
            }
        }

        /// <summary>What her own skin wears now (a hit's flash, a tint) her figure wears too.</summary>
        public void Dress(SkinnedMeshRenderer from)
        {
            if (from == null) return;
            if (from != skin || drawn[0].sharedMaterial != from.sharedMaterial) Wear(from);
            from.GetPropertyBlock(block);
            foreach (var r in drawn) r.SetPropertyBlock(block);
        }

        public void Show(bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }

        public void Destroy()
        {
            if (go != null) UnityEngine.Object.Destroy(go);
        }

        /// <summary>She is put into <paramref name="p"/>, counted from <paramref name="home"/> and <paramref name="heading"/>.</summary>
        /// <param name="floor">The floor's height so far before home.</param>
        /// <param name="swordSize">How big her sword is drawn (its tip on the floor).</param>
        public void Set(QueenPose p, Vector3 home, float heading, Func<float, float> floor, float swordSize)
        {
            Quaternion field = Quaternion.Euler(0f, heading, 0f), face = Quaternion.Euler(0f, heading + p.yaw, 0f);
            Vector3 at = home + field * new Vector3(p.x, 0f, p.z);
            at.y = floor(p.z) + p.y;
            root.SetPositionAndRotation(at, face);
            root.localScale = Vector3.one * Big;
            // Tipped on her rim: the lowest point of her base stays where the base stood.
            Quaternion tip = Quaternion.AngleAxis(p.tilt, Vector3.right) * Quaternion.AngleAxis(-p.roll, Vector3.forward);
            float thick = 1f / Mathf.Sqrt(Mathf.Max(0.2f, p.sq));
            Vector3 up = tip * Vector3.up;
            float lift = Rim * thick * Mathf.Sqrt(Mathf.Max(0f, 1f - up.y * up.y));
            Vector3 pos = new Vector3(0f, cut.low + lift, p.bz);
            Quaternion rot = tip;
            for (int i = 0; i < chain.Length; i++)
            {
                if (i > 0) pos += rot * Vector3.up * ((cut.high[i] - cut.high[i - 1]) * p.sq);
                float s = Share[i];
                rot *= Quaternion.AngleAxis(p.twist * s, Vector3.up) * Quaternion.AngleAxis(p.bend * s, Vector3.right) * Quaternion.AngleAxis(-p.side * s, Vector3.forward);
                bool last = i == chain.Length - 1;
                if (last) rot *= Quaternion.Euler(p.nod, p.look, -p.cock);
                float k = last ? Mathf.Lerp(1f, p.sq, 0.35f) : p.sq, wide = 1f / Mathf.Sqrt(Mathf.Max(0.2f, k));
                chain[i].localPosition = pos;
                chain[i].localRotation = rot;
                chain[i].localScale = new Vector3(wide, k, wide);
            }
            Head = root.TransformPoint(pos + rot * Vector3.up * 0.15f);

            Vector3 rs = Shoulder(right, out var rc), ls = Shoulder(left, out var lc);
            Vector3 rTo = Quaternion.Euler(-p.ra.y, p.ra.x, 0f) * Vector3.forward, lTo = Quaternion.Euler(-p.la.y, -p.la.x, 0f) * Vector3.forward;
            Vector3 rm = Point(right, rTo, right.len * p.ra.z, rs, rc);
            Quaternion blade = p.Blade;
            Vector3 loose = p.gp;
            if (p.world > 0.5f && p.free > 0f)
            {
                Vector3 there = home + field * p.gp;
                there.y = floor(p.gp.z) + p.gp.y;
                loose = root.InverseTransformPoint(Vector3.Lerp(at, there, Big));
                blade = Quaternion.Inverse(face) * field * blade;
            }
            Vector3 grip = Vector3.Lerp(rm, loose, p.free);
            if (p.drag > 0.001f)
            {
                // Its tip on the floor, however high her hand is.
                float down = Mathf.Asin(Mathf.Clamp((p.y / Big + grip.y) / (QueenBladeTuning.Tip * swordSize), -1f, 1f));
                Vector3 way = blade * Vector3.forward, flat = new Vector3(way.x, 0f, way.z);
                flat = flat.sqrMagnitude < 1e-4f ? Vector3.forward : flat.normalized;
                blade = Quaternion.Slerp(blade, Quaternion.LookRotation(flat * Mathf.Cos(down) - Vector3.up * Mathf.Sin(down), blade * Vector3.up), p.drag);
            }
            if (p.free > 0.5f && p.hold > 0.001f)
            {
                Vector3 to = Vector3.Lerp(rm, grip, p.hold) - rs;
                Point(right, to, Mathf.Clamp(to.magnitude, 0.06f, right.len * p.reach), rs, rc);
            }
            Vector3 lm = ls + lTo * (left.len * p.la.z);
            if (p.two > 0.001f) lm = Vector3.Lerp(lm, grip + blade * Vector3.forward * p.lo, p.two);
            Point(left, lm - ls, Mathf.Clamp((lm - ls).magnitude, 0.06f, left.len * p.reach), ls, lc);

            Vector3 under = chain[0].localPosition - tip * Vector3.up * cut.low;
            Foot(footL, p.fl, p.flr, p.hl);
            Foot(footR, p.fr, p.frr, p.hr);
            Grip = root.TransformPoint(grip);
            Blade = face * blade;

            void Foot(Transform foot, Vector3 where, Vector3 turned, float hangs)
            {
                Quaternion q = Quaternion.Euler(turned);
                foot.localPosition = Vector3.Lerp(where, under + tip * where, hangs);
                foot.localRotation = Quaternion.Slerp(q, tip * q, hangs);
            }
        }

        Vector3 Shoulder(Limb a, out Quaternion chest)
        {
            var c = chain[a.joint];
            chest = c.localRotation;
            return c.localPosition + chest * Vector3.Scale(a.sh - Vector3.up * cut.high[a.joint], c.localScale);
        }

        static Vector3 Point(Limb a, Vector3 to, float len, Vector3 sh, Quaternion chest)
        {
            Vector3 way = to.sqrMagnitude > 1e-8f ? to.normalized : a.dir;
            Quaternion turn = chest * Quaternion.FromToRotation(a.dir, Quaternion.Inverse(chest) * way);
            Vector3 mitt = sh + way * len;
            a.stub.localPosition = sh;
            a.stub.localRotation = turn * Quaternion.Inverse(a.pre);
            a.stub.localScale = new Vector3(1f, 1f, Mathf.Max(1f, len / a.len));
            a.end.localPosition = mitt;
            a.end.localRotation = turn;
            return mitt;
        }
    }
}
