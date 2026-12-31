using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 팀원 방해 막기's 말랑하게 as every PC draws it. dy, 2026-12-31: "팀원한테 다이빙하면 푸딩, 젤리처럼 되는걸 원했던거야",
    /// "그냥 소프트바디 피직스같은거 못써?", "젤리인데 탄성보다는 좀 흐물흐물하게 해서 옆으로 흘렀으면 좋겠어. 대신 이건 멀티게임인건
    /// 잊지말고", "쉐이프키 애니메이션같은거 넣지마. 물리로만해", "이펙트는 필요없고". So: the one who threw itself at the shielded
    /// teammate is one lump of soft flesh for a moment (JellyFlesh) with the speed it came with. It runs into the teammate and the floor,
    /// gives way, flows off to the side; then its strength comes back and it gathers itself up. No pose and no curve is drawn by hand.
    /// Every PC works its own lump out from the same moment told by the host. Where it goes is the host's: there the body follows the
    /// lump, and on the others the lump is drawn along to where the host has the body.
    /// </summary>
    [DefaultExecutionOrder(130)]   // after the bones (RagdollVisualSync, 100), before the cameras (150)
    public sealed class JellyBody : MonoBehaviour
    {
        // ---------------------------------------------------------------- numbers

        public static float Cell = 0.115f, FeelEvery = 0.07f;    // m: between two points of the grid; between two places that touch
        public static float Speed = 5.5f, Drop = 0.6f;           // m/s: what it comes with
        public static float Shape = 0.6f, Volume = 420f, Thick = 90f, Even = 0.015f, EvenHit = 0.06f;     // JellyFlesh: how it holds together while it is soft (EvenHit: as it strikes, for a quarter of a second)
        public static float TeammateGrip = 0.1f, FloorGrip = 0.8f, Heavy = 1.2f;   // (how it slides; how many times its own weight)
        public static float Side = 17f, SideFar = 95f, Hug = 1f;    // m/s² round the teammate on the side it is to leave by, until it is this far round (degrees); and in to it, a share of that
        public static float Weak = 0.9f;                       // s without any strength
        public static float Strong = 90f, PullMost = 360f, PullCalm = 16f;      // and what comes back: the hold of its shape, the pull of its own bones, how soon it is at rest there
        public static float StrongIn = 0.45f, FootFirst = 0.3f, Settle = 0.12f;    // s until all of it is back; how much later the head's than the foot's; the last of it, onto the body itself
        const float Along = 60f, AlongCalm = 14f, AlongMost = 45f;   // 1/s², 1/s, m/s²: how a PC that is only told where the body is draws the lump there
        const float LongestStep = 0.05f, SmallStep = 1f / 600f;

        // ---------------------------------------------------------------- one at a time for each pawn

        static readonly Dictionary<RagdollPawn, JellyBody> all = new Dictionary<RagdollPawn, JellyBody>();

        /// <summary>For checks: this pawn is drawn as jelly now.</summary>
        public static bool Shows(RagdollPawn p) => p != null && all.TryGetValue(p, out var j) && j != null;

        /// <summary>For the host: where the lump's middle is, for the body to be there, as long as it has no strength of its own.</summary>
        public static bool Leads(RagdollPawn p, out Vector3 middle)
        {
            middle = default;
            if (p == null || !all.TryGetValue(p, out var j) || j == null || j.flesh == null || j.age > Weak) return false;
            middle = j.middle;
            return true;
        }

        /// <summary><paramref name="way"/> is the way it is to leave by; <paramref name="much"/> 1 for a dive, less for a push on foot;
        /// it is itself again after <paramref name="seconds"/>.</summary>
        public static void Begin(RagdollPawn p, Vector3 way, float much, float seconds)
        {
            if (p == null || p.skin == null) return;
            if (!all.TryGetValue(p, out var j) || j == null)
            {
                j = new GameObject("Jelly body").AddComponent<JellyBody>();
                j.pawn = p;
                all[p] = j;
            }
            j.Hit(way, much, seconds);
        }

        RagdollPawn pawn, on;
        SkinnedMeshRenderer skin;
        MeshRenderer drawn;
        // Drawn by turns: one whose points are set again while it is still being drawn could stand still on the screen.
        readonly Mesh[] turns = new Mesh[4];
        Mesh baked;
        MeshFilter filter;
        int turn;
        readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>(), bodyPoints = new List<Vector3>();
        Vector3[] ownNormals;
        public JellyFlesh flesh;
        Vector3 go = Vector3.forward, aside, middle, going, postWas;
        float age, seconds, much;
        public string Told;     // for checks

        void Hit(Vector3 way, float how, float time)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            skin = pawn.skin;
            much = how;
            seconds = time;
            age = 0f;
            way.y = 0f;
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;
            // Whom it ran into: the nearest one, whichever way it is.
            on = null;
            float near = 1.6f;
            Vector3 hips = pawn.Hips.transform.position;
            foreach (var other in RagdollPawn.All)
            {
                if (other == null || other == pawn) continue;
                Vector3 to = other.Hips.transform.position - hips;
                to.y = 0f;
                if (to.magnitude > near || other.Team != pawn.Team) continue;
                near = to.magnitude;
                go = to.sqrMagnitude > 1e-4f ? to.normalized : way;
                on = other;
            }
            if (on == null) go = way;
            aside = way - go * Vector3.Dot(way, go);
            aside = aside.magnitude > 0.2f ? aside.normalized : Vector3.zero;

            if (drawn == null)
            {
                baked = new Mesh { name = "Jelly body (baked)", hideFlags = HideFlags.HideAndDontSave };
                for (int i = 0; i < turns.Length; i++) turns[i] = new Mesh { name = "Jelly body " + i, hideFlags = HideFlags.HideAndDontSave };
                filter = gameObject.AddComponent<MeshFilter>();
                drawn = gameObject.AddComponent<MeshRenderer>();
            }
            gameObject.layer = skin.gameObject.layer;
            drawn.sharedMaterials = skin.sharedMaterials;
            drawn.shadowCastingMode = skin.shadowCastingMode;
            drawn.receiveShadows = skin.receiveShadows;
            drawn.renderingLayerMask = skin.renderingLayerMask;

            Baked(points, normals);
            ownNormals = normals.ToArray();
            Vector3 up = pawn.bodies[(int)BodyId.Head].transform.position - hips;
            up = up.sqrMagnitude > 1e-4f ? up.normalized : Vector3.up;
            Vector3 front = Vector3.ProjectOnPlane(pawn.Hips.transform.forward, up);
            if (front.sqrMagnitude < 1e-4f) front = Vector3.ProjectOnPlane(Vector3.forward, up);
            flesh = new JellyFlesh(points, Faces(baked), Quaternion.LookRotation(front, up), Cell, FeelEvery) { Fall = Physics.gravity * Heavy };
            Bones();
            flesh.Against = on != null ? Thickness(on) : null;
            flesh.Throw((go * Speed + Vector3.down * Drop) * much, Vector3.zero);
            middle = flesh.Middle(out going);
            foreach (var m in turns) m.Clear();
            Told = $"{flesh.Points} points, {flesh.Pyramids} pyramids, {flesh.Feelers} feelers, {flesh.Flesh * 1000f:0} l, made in {clock.Elapsed.TotalMilliseconds:0.0} ms";
        }

        void OnDestroy()
        {
            if (skin != null) skin.forceRenderingOff = false;
            foreach (var m in turns) if (m != null) Destroy(m);
            if (baked != null) Destroy(baked);
            if (pawn != null && all.TryGetValue(pawn, out var j) && j == this) all.Remove(pawn);
        }

        // ---------------------------------------------------------------- the body's own skin

        /// <summary>The skin as its bones have it now, in the world.</summary>
        void Baked(List<Vector3> at, List<Vector3> facing)
        {
            skin.BakeMesh(baked, true);
            Matrix4x4 place = skin.transform.localToWorldMatrix;
            baked.GetVertices(at);
            for (int i = 0; i < at.Count; i++) at[i] = place.MultiplyPoint3x4(at[i]);
            if (facing == null) return;
            baked.GetNormals(facing);
            for (int i = 0; i < facing.Count; i++) facing[i] = place.MultiplyVector(facing[i]).normalized;
        }

        static readonly Dictionary<Mesh, BoneWeight[]> weightsOf = new Dictionary<Mesh, BoneWeight[]>();

        static int[] Faces(Mesh m) => m.triangles;

        // Which bones every point of the grid goes by, and where on them it is.
        const int PerPoint = 3;
        int[] bone;
        float[] boneShare;
        Vector3[] onBone;

        void Bones()
        {
            var mesh = skin.sharedMesh;
            if (!weightsOf.TryGetValue(mesh, out var weights)) weightsOf[mesh] = weights = mesh.boneWeights;
            var bones = skin.bones;
            int n = flesh.Points, b = bones.Length;
            var sum = new float[n * b];
            for (int s = 0; s < weights.Length; s++)
            {
                var w = weights[s];
                flesh.Share(s, (point, share) =>
                {
                    int o = point * b;
                    sum[o + w.boneIndex0] += share * w.weight0;
                    sum[o + w.boneIndex1] += share * w.weight1;
                    sum[o + w.boneIndex2] += share * w.weight2;
                    sum[o + w.boneIndex3] += share * w.weight3;
                });
            }
            bone = new int[n * PerPoint];
            boneShare = new float[n * PerPoint];
            onBone = new Vector3[n * PerPoint];
            flesh.PullTo = new Vector3[n];
            flesh.PullShare = new float[n];
            flesh.PullNow = new float[n];
            for (int i = 0; i < n; i++)
            {
                float whole = 0f;
                for (int k = 0; k < PerPoint; k++)
                {
                    int best = 0;
                    for (int c = 1; c < b; c++) if (sum[i * b + c] > sum[i * b + best]) best = c;
                    bone[i * PerPoint + k] = best;
                    whole += boneShare[i * PerPoint + k] = sum[i * b + best];
                    sum[i * b + best] = 0f;
                    if (bones[best] != null) onBone[i * PerPoint + k] = bones[best].InverseTransformPoint(flesh.Home(i));
                }
                for (int k = 0; k < PerPoint; k++) boneShare[i * PerPoint + k] /= Mathf.Max(1e-6f, whole);
                float full = flesh.Full(i, Cell);
                flesh.PullShare[i] = 0.35f + 0.65f * full;
            }
        }

        /// <summary>Where its bones would have every point of the grid now, and how much of its strength each has back: the foot
        /// first, so that it stands on the floor and grows up from there.</summary>
        void BonesNow()
        {
            var bones = skin.bones;
            float ground = pawn.FeetPoint.y, tall = Mathf.Max(0.3f, pawn.bodies[(int)BodyId.Head].transform.position.y - ground);
            for (int i = 0; i < flesh.Points; i++)
            {
                Vector3 p = Vector3.zero;
                for (int k = 0; k < PerPoint; k++)
                {
                    float w = boneShare[i * PerPoint + k];
                    if (w <= 0f) continue;
                    p += bones[bone[i * PerPoint + k]].TransformPoint(onBone[i * PerPoint + k]) * w;
                }
                flesh.PullTo[i] = p;
                float now = Mathf.Clamp01((age - Weak - FootFirst * Mathf.Clamp01((p.y - ground) / tall)) / StrongIn);
                flesh.PullNow[i] = now * now;
            }
        }

        // ---------------------------------------------------------------- what it runs into

        /// <summary>The one it ran into, as thick at every height as it is drawn, without its arms.</summary>
        JellyFlesh.Post Thickness(RagdollPawn who)
        {
            var post = new JellyFlesh.Post();
            var mesh = new Mesh();
            who.skin.BakeMesh(mesh, true);
            Matrix4x4 place = who.skin.transform.localToWorldMatrix;
            var at = new List<Vector3>();
            mesh.GetVertices(at);
            Destroy(mesh);
            Vector3 hips = who.Hips.transform.position, up = Axis(who);
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < at.Count; i++)
            {
                Vector3 p = at[i] = place.MultiplyPoint3x4(at[i]) - hips;
                float h = Vector3.Dot(p, up);
                low = Mathf.Min(low, h);
                high = Mathf.Max(high, h);
            }
            const int Round = 12;
            int rows = post.thick.Length;
            var most = new float[rows * Round];
            Vector3 a = Vector3.Cross(up, Vector3.right).normalized, b = Vector3.Cross(up, a);
            foreach (Vector3 p in at)
            {
                float h = Vector3.Dot(p, up), x = Vector3.Dot(p, a), y = Vector3.Dot(p, b);
                int row = Mathf.Clamp(Mathf.RoundToInt((h - low) / (high - low) * (rows - 1)), 0, rows - 1), side = Mathf.Clamp((int)((Mathf.Atan2(y, x) / (2f * Mathf.PI) + 0.5f) * Round), 0, Round - 1);
                most[row * Round + side] = Mathf.Max(most[row * Round + side], Mathf.Sqrt(x * x + y * y));
            }
            var ring = new float[Round];
            for (int r = 0; r < rows; r++)
            {
                System.Array.Copy(most, r * Round, ring, 0, Round);
                System.Array.Sort(ring);
                post.thick[r] = ring[Round / 2 - 1];     // (the middle one of them: an arm is only on two or three sides)
            }
            post.thick[rows - 1] = 0f;
            post.tall = high - low;
            postLow = low;
            post.up = up;
            post.foot = hips + up * low;
            postWas = post.foot;
            return post;
        }

        float postLow;

        static Vector3 Axis(RagdollPawn who)
        {
            Vector3 up = who.bodies[(int)BodyId.Head].transform.position - who.Hips.transform.position;
            return up.sqrMagnitude > 1e-4f ? up.normalized : Vector3.up;
        }

        static readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>The floor under every place that touches: looked for once a frame.</summary>
        void Floors()
        {
            for (int i = 0; i < flesh.Feelers; i++)
            {
                Vector3 p = flesh.Feeler(i);
                int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.35f, Vector3.down, hits, 1.1f, ~0, QueryTriggerInteraction.Ignore), best = -1;
                for (int k = 0; k < n; k++)
                    if (hits[k].distance > 0f && (best < 0 || hits[k].distance < hits[best].distance) && !RagdollPawn.ColliderOwner.ContainsKey(hits[k].collider)) best = k;
                flesh.Floor(i, best >= 0, best >= 0 ? hits[best].point : default, best >= 0 ? hits[best].normal : Vector3.up);
            }
        }

        // ---------------------------------------------------------------- each frame

        public static double StepMs, DrawMs;     // for checks: the last frame's work

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, LongestStep);
            if (pawn == null || skin == null || flesh == null || (age += Time.deltaTime) > seconds) { Destroy(gameObject); return; }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            if (dt > 1e-5f)
            {
                Floors();
                var post = flesh.Against;
                if (post != null && on != null)
                {
                    post.up = Axis(on);
                    post.foot = on.Hips.transform.position + post.up * postLow;
                    post.going = Vector3.ClampMagnitude((post.foot - postWas) / dt, 8f);
                    postWas = post.foot;
                }
                else flesh.Against = null;

                float back = Mathf.Clamp01((age - Weak) / StrongIn);       // its strength
                flesh.Shape = Shape;
                flesh.Firm = Strong;
                flesh.Volume = Volume;
                flesh.Thick = Thick;
                flesh.Even = Mathf.Lerp(EvenHit, Even, age / 0.25f);
                flesh.Fall = Physics.gravity * Mathf.Lerp(Heavy, 1f, back);
                flesh.AgainstGrip = TeammateGrip;
                flesh.FloorGrip = FloorGrip;
                flesh.Pull = back > 0f ? PullMost : 0f;
                flesh.PullCalm = PullCalm;
                flesh.PullSpeed = pawn.Hips.linearVelocity;
                if (back > 0f)
                {
                    BonesNow();
                    flesh.Rest(flesh.PullTo);
                }
                Vector3 push = Vector3.zero;
                if (back <= 0f && aside != Vector3.zero && on != null)
                {
                    // Round the teammate, like water round a stone: along its side, from in front of it to beside it.
                    Vector3 from = middle - on.Hips.transform.position;
                    from.y = 0f;
                    Vector3 along = Vector3.Cross(Vector3.up, from.normalized);
                    if (Vector3.Dot(Vector3.Cross(Vector3.up, -go), aside) < 0f) along = -along;
                    float past = Mathf.Atan2(Vector3.Dot(from, aside), -Vector3.Dot(from, go)) * Mathf.Rad2Deg;     // 0 in front of it, 90 beside it
                    push = along * (Side * much * Mathf.Clamp01((SideFar - past) / 25f)) + Vector3.ProjectOnPlane(-from, Vector3.up).normalized * (Side * much * Hug * Mathf.Clamp01((SideFar - past) / 25f));
                }
                if (pawn.NetworkPuppet && back <= 0f)
                {
                    Vector3 to = pawn.Hips.transform.position - middle;
                    to.y = 0f;
                    push += Vector3.ClampMagnitude(to * Along - new Vector3(going.x, 0f, going.z) * AlongCalm, AlongMost);
                }
                flesh.Push = push;
                flesh.Step(dt, Mathf.Clamp(Mathf.CeilToInt(dt / SmallStep), 1, 40));
                middle = flesh.Middle(out going);
            }
            StepMs = clock.Elapsed.TotalMilliseconds;
            Draw();
            DrawMs = clock.Elapsed.TotalMilliseconds - StepMs;
        }

        void Draw()
        {
            flesh.Skin(points);
            flesh.Normals(ownNormals, normals);
            float home = Mathf.Clamp01((age - (seconds - Settle)) / Settle);
            if (home > 0f)
            {
                Baked(bodyPoints, null);
                for (int i = 0; i < points.Count; i++) points[i] = Vector3.LerpUnclamped(points[i], bodyPoints[i], home);
            }
            var mesh = turns[turn = (turn + 1) % turns.Length];
            if (mesh.vertexCount != points.Count) Wear(mesh);
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            skin.forceRenderingOff = true;
        }

        /// <summary>The faces and the paint of the skin: only its points move after this.</summary>
        void Wear(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = baked.indexFormat;
            mesh.SetVertices(points);
            var paint = new List<Vector2>();
            baked.GetUVs(0, paint);
            mesh.SetUVs(0, paint);
            mesh.subMeshCount = baked.subMeshCount;
            for (int i = 0; i < baked.subMeshCount; i++) mesh.SetTriangles(baked.GetTriangles(i), i, false);
        }
    }
}
