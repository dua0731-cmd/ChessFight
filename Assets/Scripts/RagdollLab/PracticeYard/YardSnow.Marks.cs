using System.Collections.Generic;
using System.Threading.Tasks;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The snow a ball leaves where it lands (R1159 ②; user 12-25: "눈에 맞은 부분이 플랫해가지고 캐릭터 머리처럼 둥근 부분에
    /// 맞으면은 뚫고 가더라고"). It used to be one flat clump, and every round part went through it. Now it is shaped after what
    /// it lies on (YardSnowSplash): on a body a piece of its own drawn skin, raised, that hangs on the same bones; on the map a
    /// lump felt over the wall or the floor. It spreads from its middle as it lands and draws back into it as it melts (one
    /// blend shape that takes it under the surface).
    ///   Cutting it out of a skin of some ten thousand points takes a few milliseconds, so that is done beside the game, one
    ///   after another, and the snow is there a frame or two after the hit.
    /// </summary>
    public sealed partial class YardSnow
    {
        const int MostMarks = 80, MostOnOne = 6;
        const float Melts = 1.6f, Comes = 0.12f, SplashRadius = 0.115f, SplashHigh = 0.036f;

        // Snow left somewhere.
        sealed class Mark
        {
            public SkinnedMeshRenderer model;
            public Mesh mesh;
            public bool body;                 // on a drawn body (else on the map)
            public SkinnedMeshRenderer on;    // that body's skin, and what it wore when it was hit
            public Mesh worn;
            public float born, stays, comes = Comes;
        }

        // A body that was hit and has not got its snow yet.
        sealed class Splash
        {
            public SkinnedMeshRenderer on;
            public Mesh worn;
            public YardSnowSplash.Skin skin;
            public Transform[] hangs;
            public Matrix4x4[] bones;
            public int most, seed;
            public Vector3 at, way;
            public float radius, high;
            public Thrower cap;               // it is the cap that has snowed on this one (YardSnow.Weather.cs)
        }

        readonly List<Mark> marks = new List<Mark>();
        readonly Dictionary<Mesh, YardSnowSplash.Skin> skins = new Dictionary<Mesh, YardSnowSplash.Skin>();
        readonly Queue<Splash> waiting = new Queue<Splash>();
        readonly YardSnowSplash.Patch cutOut = new YardSnowSplash.Patch(), felt = new YardSnowSplash.Patch();
        Splash cutting;
        Task<bool> cut;
        int splashes;

        /// <summary>For the check: how many splashes there are on a body as this screen draws it now.</summary>
        public int MarksOn(SkinnedMeshRenderer body)
        {
            int n = 0;
            foreach (var m in marks) if (m.body && m.born >= 0f && body != null && m.on == body) n++;
            return n;
        }

        /// <summary>For the check: the newest splash on this body as it is drawn now - every point of it, in the world.</summary>
        public bool MarkPoints(SkinnedMeshRenderer body, List<Vector3> into)
        {
            into.Clear();
            for (int k = marks.Count - 1; k >= 0; k--)
            {
                var m = marks[k];
                if (!m.body || m.born < 0f || body == null || m.on != body) continue;
                var bones = m.model.bones;
                var binds = m.mesh.bindposes;
                var points = m.mesh.vertices;
                var weights = m.mesh.boneWeights;
                for (int i = 0; i < points.Length; i++)
                {
                    var w = weights[i];
                    Vector3 Part(int bone, float share) => share <= 0f ? Vector3.zero : (bones[bone].localToWorldMatrix * binds[bone]).MultiplyPoint3x4(points[i]) * share;
                    into.Add(Part(w.boneIndex0, w.weight0) + Part(w.boneIndex1, w.weight1) + Part(w.boneIndex2, w.weight2) + Part(w.boneIndex3, w.weight3));
                }
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ on a body

        // On whoever was hit, or on one of the figures of the pieces' row: `way` is how the ball came.
        void Stick(SkinnedMeshRenderer on, Vector3 at, Vector3 way, float bigger = 1f)
        {
            var splash = Splashed(on, at, way, SplashRadius * bigger * Random.Range(0.86f, 1.16f), SplashHigh * bigger * Random.Range(0.85f, 1.15f));
            if (splash != null) waiting.Enqueue(splash);
        }

        // Snow so wide and so high on a body, as it stands now, ready to be cut out of its skin (null: it has none, or too many wait).
        Splash Splashed(SkinnedMeshRenderer on, Vector3 at, Vector3 way, float radius, float high)
        {
            if (on == null || on.sharedMesh == null || waiting.Count >= 12) return null;
            var skin = SkinOf(on.sharedMesh);
            if (skin == null) return null;
            var hangs = on.bones;
            if (hangs.Length < skin.binds.Length) return null;
            var bones = new Matrix4x4[hangs.Length];
            for (int i = 0; i < bones.Length; i++) bones[i] = hangs[i] != null ? hangs[i].localToWorldMatrix : Matrix4x4.identity;
            return new Splash
            {
                on = on, worn = on.sharedMesh, skin = skin, hangs = hangs, bones = bones, most = Weights(on), seed = ++splashes, at = at,
                way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.down, radius = radius, high = high,
            };
        }

        // How many bones a point of this skin is drawn with.
        static int Weights(SkinnedMeshRenderer skin)
        {
            switch (skin.quality)
            {
                case SkinQuality.Bone1: return 1;
                case SkinQuality.Bone2: return 2;
                case SkinQuality.Bone4: return 4;
            }
            var all = QualitySettings.skinWeights;
            return all == SkinWeights.OneBone ? 1 : all == SkinWeights.TwoBones ? 2 : 4;
        }

        YardSnowSplash.Skin SkinOf(Mesh mesh)
        {
            if (skins.TryGetValue(mesh, out var known)) return known;
            YardSnowSplash.Skin read = null;
            if (mesh.isReadable)
            {
                read = new YardSnowSplash.Skin { points = mesh.vertices, triangles = mesh.triangles, weights = mesh.boneWeights, binds = mesh.bindposes };
                if (read.weights.Length != read.points.Length || read.binds.Length == 0) read = null;
            }
            return skins[mesh] = read;
        }

        static bool Still(Splash s) => s.on != null && s.on.sharedMesh == s.worn;

        // One body after another, beside the game; what is ready is put on here.
        void CutOut()
        {
            if (cut != null)
            {
                if (!cut.IsCompleted) return;
                if (cut.IsFaulted) Debug.LogException(cut.Exception);
                else if (cut.Result && Still(cutting)) Put(cutting);
                cut = null;
                cutting = null;
            }
            while (waiting.Count > 0)
            {
                var next = waiting.Dequeue();
                if (!Still(next)) continue;
                cutting = next;
                cut = Task.Run(() => YardSnowSplash.OnSkin(next.skin, next.bones, next.most, next.at, next.way, next.radius, next.high, next.seed, cutOut));
                return;
            }
        }

        void Put(Splash s)
        {
            if (s.cap != null && s.cap.capped == 0) return;   // it has moved meanwhile
            int on = 0;
            for (int i = marks.Count - 1; i >= 0; i--)
                if (marks[i].body && marks[i].born >= 0f && marks[i].on == s.on && ++on >= MostOnOne)
                {
                    marks[i].stays = Mathf.Min(marks[i].stays, Time.time - marks[i].born);   // the oldest goes now
                    break;
                }
            var mark = Another(true);
            mark.on = s.on;
            mark.worn = s.worn;
            mark.stays = L.SnowSticks * Random.Range(0.8f, 1.2f);
            if (s.cap != null) PutCap(s.cap, mark, Time.time);
            Fill(mark.mesh, cutOut, s.skin.binds);
            var model = mark.model;
            // Under its skin, in the same place: hidden with it from a camera that is too near, gone with it when the pawn goes.
            model.transform.SetParent(s.on.transform, false);
            model.gameObject.layer = s.on.gameObject.layer;
            model.bones = s.hangs;
            model.rootBone = s.on.rootBone;
            model.localBounds = s.on.localBounds;
            model.quality = s.on.quality;
            model.renderingLayerMask = s.on.renderingLayerMask;
        }

        // ------------------------------------------------------------------ on the map

        void Lay(Vector3 at, Vector3 normal)
        {
            float radius = Random.Range(0.17f, 0.22f);
            if (!YardSnowSplash.OnMap(FeelMap, at, normal, radius, radius * 0.27f, ++splashes, felt)) return;
            var mark = Another(false);
            mark.stays = L.SnowLies * Random.Range(0.85f, 1.15f);
            Fill(mark.mesh, felt, null);
            mark.model.transform.SetPositionAndRotation(at, Quaternion.identity);
            var bounds = mark.mesh.bounds;
            bounds.Expand(0.1f);
            mark.model.localBounds = bounds;
        }

        // The map's own surface, whoever stands before it.
        bool FeelMap(Vector3 from, Vector3 way, float far, out Vector3 at, out Vector3 normal)
        {
            at = from;
            normal = -way;
            float best = far + 1f;
            int n = Physics.RaycastNonAlloc(from, way, hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider == null || hits[i].distance >= best || hits[i].rigidbody != null || RagdollPawn.ColliderOwner.ContainsKey(hits[i].collider)) continue;
                best = hits[i].distance;
                at = hits[i].point;
                normal = hits[i].normal;
            }
            return best <= far;
        }

        // ------------------------------------------------------------------ all of them

        static void Fill(Mesh mesh, YardSnowSplash.Patch patch, Matrix4x4[] binds)
        {
            mesh.ClearBlendShapes();
            mesh.Clear();
            mesh.SetVertices(patch.points);
            if (binds != null)
            {
                mesh.boneWeights = patch.weights.ToArray();
                mesh.bindposes = binds;
            }
            mesh.SetTriangles(patch.triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.AddBlendShapeFrame("Melted", 100f, patch.sunk.ToArray(), null, null);
        }

        // A mark to use: one that has melted, a new one, or the oldest there is.
        Mark Another(bool body)
        {
            Mark mark = null, oldest = null;
            foreach (var m in marks)
            {
                if (m.body != body) continue;
                if (m.born < 0f) { mark = m; break; }
                if (oldest == null || m.born < oldest.born) oldest = m;
            }
            if (mark == null && (marks.Count < MostMarks || oldest == null))
            {
                var go = new GameObject(body ? "Snow on a body" : "Snow on the map");
                go.transform.SetParent(transform, false);
                mark = new Mark { body = body, mesh = Own(new Mesh { name = "Yard splash" }), model = go.AddComponent<SkinnedMeshRenderer>() };
                mark.model.sharedMaterial = ballLook;
                mark.model.sharedMesh = mark.mesh;
                mark.model.shadowCastingMode = ShadowCastingMode.Off;
                mark.model.skinnedMotionVectors = false;
            }
            else if (mark == null) mark = oldest;
            marks.Remove(mark);
            marks.Add(mark);   // the newest last
            mark.born = Time.time;
            mark.comes = Comes;
            mark.on = null;
            mark.worn = null;
            mark.model.enabled = true;
            mark.model.gameObject.SetActive(true);
            return mark;
        }

        void DrawMarks(float now)
        {
            CutOut();
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                if (m.model == null)
                {
                    // It hung on a pawn that is gone.
                    made.Remove(m.mesh);
                    Destroy(m.mesh);
                    marks.RemoveAt(i);
                    continue;
                }
                if (m.born < 0f) continue;
                float age = now - m.born;
                if (age > m.stays + Melts || (m.body && (m.on == null || m.on.sharedMesh != m.worn)))
                {
                    m.born = -1f;
                    m.on = null;
                    m.model.gameObject.SetActive(false);
                    m.model.transform.SetParent(transform, false);
                    continue;
                }
                // It spreads as it lands, and at the end draws back into its middle.
                float come = Mathf.Clamp01(age / m.comes), gone = Mathf.Clamp01((age - m.stays) / Melts);
                m.model.SetBlendShapeWeight(0, 100f * Mathf.Max((1f - come) * (1f - come) * 0.85f, gone));
                if (m.body) m.model.enabled = m.on.enabled;   // not while an emote draws another body there
            }
        }
    }
}
