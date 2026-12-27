using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // The swinging sieves' chains, link by link (R1123, 2026-12-25; the user: "흔들체 사슬이나 이런 부분도 디테일 넣어줘"). They were
    // four stiff bars of links. Now JW_SieveChains (jw_a03.sieve_chains) is taken apart into its links, shackles and rods, and
    // near the camera each chain hangs as a chain does: its middle lags behind the swing, it rings and its links rattle as
    // the sieve jerks round, and it gives when a pawn lands on the sieve. Its two ends stay where they are: its foot on the
    // tray's corner as that sinks and tips under a pawn (SieveGive), its top on the shaft's collar.
    //
    // A picture, worked out from the obstacle clock (every PC sees the same; only the pawn's knock is each PC's own). The
    // sieve, its floor and its timing are the builder's. Drawn as one skinned mesh a sieve; far off the stiff model and its
    // far half are drawn as before.
    public sealed partial class RoyalJewelWorkshopDressing
    {
        static readonly Action<RoyalJewelWorkshopDressing> LooseChains = d =>
        {
            if (JewelSieveChains.Enabled) d.gameObject.AddComponent<JewelSieveChains>().Set(d);
        };
    }

    [DefaultExecutionOrder(1060)]
    public sealed class JewelSieveChains : MonoBehaviour
    {
        public static bool Enabled = true;
        // Lag: how far a chain's middle hangs back at the end of a swing (m); Ring, Second: how far it rings after a turn, whole and
        // in halves (m); Rattle: how far a link turns about its chain (degrees); Knock: a pawn's landing (m).
        public const float Lag = .055f, Ring = .034f, Second = .013f, Rattle = 9f, Knock = .05f, Near = 24f;
        const float RingRate = 2.1f, SecondRate = 4.7f;       // a second

        struct Link
        {
            public Transform bone;
            public Vector3 home;
            public int chain;
            public float along, turn;                      // 0 at the tray .. 1 at the shaft; its own part of the rattle
        }

        sealed class Set4
        {
            public Transform sieve;
            public SieveGive give;
            public Vector3 modelAt;
            public Quaternion modelTurn;
            public int index;
            public SkinnedMeshRenderer view;
            public Renderer[] stiff = Array.Empty<Renderer>();
            public Transform model;
            public Link[] links;
            public float knock;                            // how hard the last landing was; when
            public double knockAt = -100;
            public bool loose, bent;
        }

        readonly List<Set4> sets = new List<Set4>();
        readonly Vector3[] way = new Vector3[4], across = new Vector3[4], went = new Vector3[4];
        readonly float[] length = new float[4];
        Camera eye;

        // For the check.
        public int Sieves => sets.Count;
        public int Links { get { int n = 0; foreach (var s in sets) n += s.links.Length; return n; } }
        public int Loose { get { int n = 0; foreach (var s in sets) if (s.loose) n++; return n; } }
        public int StiffDrawn { get { int n = 0; foreach (var s in sets) if (s.loose) foreach (var r in Stiff(s.model)) if (r.enabled && !r.forceRenderingOff) n++; return n; } }
        public Vector3 LinkAt(int sieve, int link) => sets[sieve].links[link].bone.localPosition - sets[sieve].links[link].home;
        public float LinkAlong(int sieve, int link) => sets[sieve].links[link].along;

        public void Set(RoyalJewelWorkshopDressing d)
        {
            for (int c = 0; c < 4; c++)
            {
                Vector3 foot = Foot(c), top = new Vector3(Mathf.Sign(foot.x) * .55f, 9.53f, 0f);
                length[c] = (top - foot).magnitude;
                way[c] = (top - foot) / length[c];
                across[c] = Vector3.Cross(way[c], Vector3.right).normalized;
            }
            for (int k = 0; k < T.LineSieves[0]; k++)
                foreach (var sieve in d.FindAll("JW sieve 1-" + (k + 1)))
                {
                    var model = RoyalJewelWorkshopDressing.ModelOn(sieve, "JW_SieveChains");
                    MeshFilter source = null;
                    if (model != null) foreach (var m in model.GetComponentsInChildren<MeshFilter>(true)) if (!m.name.StartsWith(Collars, StringComparison.Ordinal)) { source = m; break; }
                    if (source != null && source.sharedMesh != null && source.sharedMesh.isReadable) TakeApart(sieve, k, model, source);
                }
            if (sets.Count == 0) enabled = false;
        }

        static Vector3 Foot(int chain) => new Vector3(((chain & 1) == 0 ? -1f : 1f) * (T.SieveL * .5f - .12f), .21f, ((chain & 2) == 0 ? -1f : 1f) * (T.SieveW * .5f - .12f));

        void TakeApart(Transform sieve, int index, Transform model, MeshFilter source)
        {
            // (the five sieves' meshes come out alike, but each is its own: their bind poses are made here)
            var skin = JewelPieces.Skin(source, sieve, out var weights, out List<Vector3> middles);
            var holder = new GameObject("JW loose chains").transform;
            holder.SetParent(sieve, false);
            var bones = new Transform[middles.Count];
            var binds = new Matrix4x4[middles.Count];
            var set = new Set4 { sieve = sieve, index = index, model = model, links = new Link[middles.Count],
                                 give = sieve.GetComponent<SwingingSieve>()?.Give, modelAt = model.localPosition, modelTurn = model.localRotation };
            for (int i = 0; i < bones.Length; i++)
            {
                Vector3 at = middles[i];
                int chain = (at.x < 0f ? 0 : 1) + (at.z < 0f ? 0 : 2);
                bones[i] = new GameObject("link").transform;
                bones[i].SetParent(holder, false);
                bones[i].localPosition = at;
                binds[i] = Matrix4x4.Translate(-at);
                set.links[i] = new Link
                {
                    bone = bones[i], home = at, chain = chain, along = Mathf.Clamp01(Vector3.Dot(at - Foot(chain), way[chain]) / length[chain]),
                    turn = Mathf.Sin(i * 12.9898f + index * 4.1f),
                };
            }
            skin.boneWeights = weights;
            skin.bindposes = binds;
            var stiff = source.GetComponent<MeshRenderer>();
            set.view = holder.gameObject.AddComponent<SkinnedMeshRenderer>();
            set.view.sharedMesh = skin;
            set.view.bones = bones;
            set.view.rootBone = holder;
            set.view.quality = SkinQuality.Bone1;
            set.view.updateWhenOffscreen = false;
            set.view.skinnedMotionVectors = false;
            var box = skin.bounds;
            box.Expand(.3f);
            set.view.localBounds = box;
            set.view.sharedMaterials = stiff.sharedMaterials;
            set.view.shadowCastingMode = stiff.shadowCastingMode;
            set.view.enabled = false;
            sets.Add(set);
        }

        void OnDestroy()
        {
            foreach (var s in sets) if (s.view != null) Destroy(s.view.sharedMesh);
        }

        // Somebody came down on a sieve (JewelSieveGems.Land), 0 .. 1 hard.
        public void Landed(int sieve, float hard)
        {
            foreach (var s in sets)
                if (s.index == sieve) { s.knock = hard; s.knockAt = ObstacleClock.Now; }
        }

        void LateUpdate()
        {
            if (eye == null || !eye.isActiveAndEnabled) eye = Camera.main;
            double now = ObstacleClock.Now;
            foreach (var s in sets)
            {
                bool loose = false;
                if (eye != null)
                {
                    Vector3 at = s.sieve.InverseTransformPoint(eye.transform.position);
                    at.y = Mathf.Max(0f, Mathf.Abs(at.y - 2.5f) - 2.5f);        // (from anywhere up its links)
                    loose = at.sqrMagnitude < (s.loose ? Near + 1.5f : Near) * (s.loose ? Near + 1.5f : Near);
                }
                // (the stiff one's far half and lifted copies come some frames late: looked for again now and then)
                if (loose != s.loose || loose && Time.frameCount % 30 == s.index) Swap(s, loose);
                if (loose && s.view.isVisible) Pose(s, now);
                if (s.give != null && (s.bent || !s.give.Still))
                {
                    // the collars, and far off the stiff chains: hung from the shaft still, not tipped with the tray (the stiff
                    // ones' feet are a few cm off its corners then)
                    s.bent = !s.give.Still;
                    var level = Quaternion.Inverse(s.give.Tilt);
                    s.model.SetLocalPositionAndRotation(level * (s.modelAt - Vector3.up * s.give.Sunk), level * s.modelTurn);
                }
            }
        }

        // The model's chains; its other part, the collars they hang from on the shaft, is drawn as it is, near and far.
        const string Collars = "sieve collars";
        static Renderer[] Stiff(Transform model) =>
            Array.FindAll(model.GetComponentsInChildren<Renderer>(true), r => !r.name.StartsWith(Collars, StringComparison.Ordinal) && !r.transform.parent.name.StartsWith(Collars, StringComparison.Ordinal));

        // The stiff model and its far half (hung some frames later, so looked for each time) or the loose one.
        static void Swap(Set4 s, bool loose)
        {
            s.loose = loose;
            s.stiff = Stiff(s.model);
            foreach (var r in s.stiff) r.forceRenderingOff = loose;
            s.view.enabled = loose;
        }

        void Pose(Set4 s, double now)
        {
            float since = JewelSieveGems.SinceTurn(now), half = T.SieveT * .5f;
            if (since < 0f) since += half;                  // (a chain rings on from the last turn until this one)
            Vector2 line = T.LineDir[0];
            Vector3 swing = new Vector3(line.x, 0f, line.y);
            // at a swing's end the sieve is pulled back hardest: the chain's middle hangs on outwards
            float lag = Lag * T.SieveShift(s.index, now) / T.SieveA;
            // which way the turn jerked it: back from the side it was on
            float side = -Mathf.Sign(T.SieveShift(s.index, now - since));
            float die = Mathf.Exp(-since * 1.5f), quick = Mathf.Exp(-since * 2.6f);
            float hit = (float)Math.Min(60, Math.Max(0, now - s.knockAt)), knock = hit < 5f ? s.knock * Mathf.Exp(-hit * 2.2f) : 0f;
            // the tray's own give: the chains hang from the shaft, their feet go with its corners
            Quaternion tilt = s.give != null ? s.give.Tilt : Quaternion.identity, level = Quaternion.Inverse(tilt);
            Vector3 sunk = Vector3.up * (s.give != null ? s.give.Sunk : 0f);
            for (int c = 0; c < 4; c++) { Vector3 foot = Foot(c); went[c] = tilt * foot + sunk - foot; }
            for (int i = 0; i < s.links.Length; i++)
            {
                ref var l = ref s.links[i];
                int c = l.chain;
                float u = l.along, pi = Mathf.PI, off = c * .7f + s.index * 1.3f;
                float one = lag + side * Ring * die * Mathf.Sin(2f * pi * RingRate * since), two = Second * quick * Mathf.Sin(2f * pi * SecondRate * since + off);
                float sag = knock * Knock * Mathf.Sin(2f * pi * 2.6f * hit + c);
                float a = Mathf.Sin(pi * u), b = Mathf.Sin(2f * pi * u);
                Vector3 move = swing * (one * a + two * b) + across[c] * (sag * a + two * .6f * b);
                // how the chain leans there: the same, by u
                float da = pi * Mathf.Cos(pi * u) / length[c], db = 2f * pi * Mathf.Cos(2f * pi * u) / length[c];
                Vector3 lean = swing * (one * da + two * db) + across[c] * (sag * da + two * .6f * db);
                // links rattle; the shackle and the rod at the ends hardly
                float free = Mathf.Clamp01(u * 14f) * Mathf.Clamp01((.62f - u) * 8f);
                float rattle = Rattle * l.turn * free * ((quick + knock) * Mathf.Sin(2f * pi * 5.3f * (knock > quick ? hit : since) + l.turn * 9f) + .25f * T.SieveShift(s.index, now) / T.SieveA);
                move += went[c] * (1f - u);
                lean -= went[c] / length[c];
                l.bone.SetLocalPositionAndRotation(level * (l.home + move - sunk), level * Quaternion.FromToRotation(way[c], way[c] + lean) * Quaternion.AngleAxis(rattle, way[c]));
            }
        }
    }

    // A hung model's mesh as its own loose pieces (what hangs together by triangles is one): used by the sieves' stones and
    // chains.
    static class JewelPieces
    {
        // The source's mesh in `into`'s frame, each corner weighed to its piece's bone; the pieces' middles.
        public static Mesh Skin(MeshFilter source, Transform into, out BoneWeight[] weights, out List<Vector3> middles)
        {
            var skin = Skin(source, into, out weights, out List<List<Vector3>> corners);
            middles = new List<Vector3>(corners.Count);
            foreach (var list in corners)
            {
                Vector3 low = list[0], high = list[0];
                foreach (var p in list) { low = Vector3.Min(low, p); high = Vector3.Max(high, p); }
                middles.Add((low + high) * .5f);
            }
            return skin;
        }

        // The same with each piece's own corners.
        public static Mesh Skin(MeshFilter source, Transform into, out BoneWeight[] weights, out List<List<Vector3>> corners)
        {
            var mesh = source.sharedMesh;
            var to = into.worldToLocalMatrix * source.transform.localToWorldMatrix;
            var points = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            var turn = to.rotation;
            for (int i = 0; i < points.Length; i++) points[i] = to.MultiplyPoint3x4(points[i]);
            for (int i = 0; i < normals.Length; i++) normals[i] = turn * normals[i];
            for (int i = 0; i < tangents.Length; i++)
            {
                Vector3 v = turn * (Vector3)tangents[i];
                tangents[i] = new Vector4(v.x, v.y, v.z, tangents[i].w);
            }
            // the corners in one place are one corner
            var one = new int[points.Length];
            var corner = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < points.Length; i++)
            {
                var key = Vector3Int.RoundToInt(points[i] * 5000f);
                if (!corner.TryGetValue(key, out one[i])) corner[key] = one[i] = i;
            }
            var lead = new int[points.Length];
            for (int i = 0; i < lead.Length; i++) lead[i] = i;
            int Lead(int i) { while (lead[i] != i) i = lead[i] = lead[lead[i]]; return i; }
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    int a = Lead(one[tris[i]]);
                    lead[Lead(one[tris[i + 1]])] = a;
                    lead[Lead(one[tris[i + 2]])] = a;
                }
            }
            var pieceOf = new Dictionary<int, int>();
            corners = new List<List<Vector3>>();
            weights = new BoneWeight[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                int root = Lead(one[i]);
                if (!pieceOf.TryGetValue(root, out int piece))
                {
                    pieceOf[root] = piece = corners.Count;
                    corners.Add(new List<Vector3>());
                }
                if (one[i] == i) corners[piece].Add(points[i]);
                weights[i] = new BoneWeight { boneIndex0 = piece, weight0 = 1f };
            }
            var skin = UnityEngine.Object.Instantiate(mesh);
            skin.name = mesh.name + " (loose)";
            skin.vertices = points;
            if (normals.Length == points.Length) skin.normals = normals;
            if (tangents.Length == points.Length) skin.tangents = tangents;
            skin.RecalculateBounds();
            return skin;
        }
    }
}
