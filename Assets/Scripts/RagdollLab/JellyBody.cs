using System.Collections.Generic;
using System.Threading.Tasks;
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
        public static float Shape = 0.6f, Volume = 420f, Thick = 90f, Even = 0.02f, EvenHit = 0.08f;     // JellyFlesh: how it holds together while it is soft (EvenHit: as it strikes, for a quarter of a second)
        public static float TeammateGrip = 0.1f, FloorGrip = 0.8f, Heavy = 1.2f;   // (how it slides; how many times its own weight)
        public static float Side = 13f, SideFar = 0.5f, On = 0.9f, OnFar = 0.45f;    // m/s² off the teammate to the side, until its middle is this far (m) that way; a share of that on past it, until it is this far
        public static float Weak = 0.9f;                       // s without any strength
        public static float Strong = 90f, PullMost = 360f, PullCalm = 16f;      // and what comes back: the hold of its shape, the pull of its own bones, how soon it is at rest there
        public static float StrongIn = 0.45f, FootFirst = 0.3f, Settle = 0.4f;    // s until all of it is back; how much later the head's than the foot's; and the last of it, when it takes hold
        const float Astray = 0.45f, Along = 40f, AlongMost = 30f;   // m, 1/s², m/s²: a PC that is only told where the body is draws its lump back to it, once it is farther off than this
        const float LongestStep = 0.07f, SmallStep = 1f / 400f;

        // ---------------------------------------------------------------- one at a time for each pawn

        static readonly Dictionary<RagdollPawn, JellyBody> all = new Dictionary<RagdollPawn, JellyBody>();

        /// <summary>For checks: this pawn is drawn as jelly now.</summary>
        public static bool Shows(RagdollPawn p) => p != null && all.TryGetValue(p, out var j) && j != null;

        /// <summary>For the host: where the lump's middle is, for the body to be there, as long as it has no strength of its own.</summary>
        public static bool Leads(RagdollPawn p, out Vector3 middle)
        {
            middle = default;
            if (p == null || !all.TryGetValue(p, out var j) || j == null || j.flesh == null || j.age > Weak + StrongIn) return false;
            middle = j.middle;
            return true;
        }

        /// <summary><paramref name="way"/> is the way it is to leave by; <paramref name="much"/> 1 for a dive, less for a push on foot;
        /// it is itself again after <paramref name="seconds"/>; <paramref name="hips"/>: where the host has them at that moment.</summary>
        public static void Begin(RagdollPawn p, Vector3 way, float much, float seconds, Vector3 hips)
        {
            if (p == null || p.skin == null) return;
            if (!all.TryGetValue(p, out var j) || j == null)
            {
                j = new GameObject("Jelly body").AddComponent<JellyBody>();
                j.pawn = p;
                all[p] = j;
            }
            j.Hit(way, much, seconds, hips);
        }

        RagdollPawn pawn, on;
        SkinnedMeshRenderer skin;
        MeshRenderer drawn;
        // Drawn by turns: one whose points are set again while it is still being drawn could stand still on the screen.
        readonly Mesh[] turns = new Mesh[4];
        Mesh baked;
        MeshFilter filter;
        int turn;
        readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        Vector3[] ownNormals;
        public JellyFlesh flesh;            // null while it is still being made
        Vector3 go = Vector3.forward, aside, middle, going, postWas;
        float age, done, seconds, much;     // s: since it struck; as far as it is worked out
        // All the reckoning is another thread's: first the making of the lump, then each frame's step, drawn a frame later. (The game
        // is built with Mono: here it would cost every PC a stop of a tenth of a second and then half of every frame.)
        Task work;
        JellyFlesh made;
        public string Told;     // for checks

        void Hit(Vector3 way, float how, float time, Vector3 told)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            if (work != null) try { work.Wait(); } catch (System.AggregateException) { }
            skin = pawn.skin;
            much = how;
            seconds = time;
            age = done = 0f;
            flesh = made = null;
            skin.forceRenderingOff = false;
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
            drawn.enabled = false;
            gameObject.layer = skin.gameObject.layer;
            drawn.sharedMaterials = skin.sharedMaterials;
            drawn.shadowCastingMode = skin.shadowCastingMode;
            drawn.receiveShadows = skin.receiveShadows;
            drawn.renderingLayerMask = skin.renderingLayerMask;
            foreach (var m in turns) m.Clear();

            // What only this thread may ask: the two skins and the bones as they are now.
            var is_ = Kept(skin.sharedMesh);
            Baked(skin, points, normals);
            Vector3 up = pawn.bodies[(int)BodyId.Head].transform.position - hips;
            up = up.sqrMagnitude > 1e-4f ? up.normalized : Vector3.up;
            Vector3 front = Vector3.ProjectOnPlane(pawn.Hips.transform.forward, up);
            if (front.sqrMagnitude < 1e-4f) front = Vector3.ProjectOnPlane(Vector3.forward, up);
            Quaternion turn = Quaternion.LookRotation(front, up);
            var bones = skin.bones;
            var into = new Matrix4x4[bones.Length];
            for (int i = 0; i < into.Length; i++) into[i] = bones[i] != null ? bones[i].worldToLocalMatrix : Matrix4x4.identity;
            bonesNow = new Matrix4x4[bones.Length];
            List<Vector3> its = null;
            Vector3 itsHips = Vector3.zero, itsUp = Vector3.up;
            if (on != null)
            {
                Baked(on.skin, its = new List<Vector3>(), null);
                itsHips = on.Hips.transform.position;
                itsUp = Axis(on);
            }
            // Everywhere from where the host has it: what is drawn of the others is a moment late.
            Vector3 shift = pawn.NetworkPuppet ? Vector3.ClampMagnitude(told - hips, 0.4f) : Vector3.zero, speed = (go * Speed + Vector3.down * Drop) * much;
            middle = hips + shift;
            double here = clock.Elapsed.TotalMilliseconds;
            work = Task.Run(() =>
            {
                var there = System.Diagnostics.Stopwatch.StartNew();
                ownNormals = normals.ToArray();
                var f = new JellyFlesh(points, is_.faces, turn, Cell, FeelEvery);
                Bones(f, is_.weights, into);
                f.Against = its != null ? Thickness(its, itsHips, itsUp) : null;
                f.Throw(speed, shift);
                f.Skin(points);
                f.Feel();
                made = f;
                Told = $"{f.Points} points, {f.Pyramids} pyramids, {f.Feelers} feelers, {f.Hangs} threads, {f.Flesh * 1000f:0} l, made in {here:0.0} ms here and {there.Elapsed.TotalMilliseconds:0.0} ms there";
            });
        }

        void OnDestroy()
        {
            if (skin != null) skin.forceRenderingOff = false;
            foreach (var m in turns) if (m != null) Destroy(m);
            if (baked != null) Destroy(baked);
            if (pawn != null && all.TryGetValue(pawn, out var j) && j == this) all.Remove(pawn);
        }

        // ---------------------------------------------------------------- the body's own skin

        /// <summary>A skin as its bones have it now, in the world.</summary>
        void Baked(SkinnedMeshRenderer of, List<Vector3> at, List<Vector3> facing)
        {
            of.BakeMesh(baked, true);
            Matrix4x4 place = of.transform.localToWorldMatrix;
            baked.GetVertices(at);
            for (int i = 0; i < at.Count; i++) at[i] = place.MultiplyPoint3x4(at[i]);
            if (facing == null) return;
            baked.GetNormals(facing);
            for (int i = 0; i < facing.Count; i++) facing[i] = place.MultiplyVector(facing[i]).normalized;
        }

        /// <summary>What never changes of a skin, read once.</summary>
        sealed class KeptSkin
        {
            public int[] faces;
            public BoneWeight[] weights;
            public List<Vector2> paint = new List<Vector2>();
            public int[][] parts;
            public IndexFormat format;
        }

        static readonly Dictionary<Mesh, KeptSkin> kept = new Dictionary<Mesh, KeptSkin>();

        static KeptSkin Kept(Mesh of)
        {
            if (kept.TryGetValue(of, out var k)) return k;
            k = new KeptSkin { faces = of.triangles, weights = of.boneWeights, format = of.indexFormat, parts = new int[of.subMeshCount][] };
            of.GetUVs(0, k.paint);
            for (int i = 0; i < k.parts.Length; i++) k.parts[i] = of.GetTriangles(i);
            return kept[of] = k;
        }

        // Which bones every point of the grid goes by, and where on them it is.
        const int PerPoint = 3;
        int[] bone;
        float[] boneShare;
        Vector3[] onBone;

        Matrix4x4[] bonesNow;

        void Bones(JellyFlesh flesh, BoneWeight[] weights, Matrix4x4[] into)
        {
            int n = flesh.Points, b = into.Length;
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
                    onBone[i * PerPoint + k] = into[best].MultiplyPoint3x4(flesh.Home(i));
                }
                for (int k = 0; k < PerPoint; k++) boneShare[i * PerPoint + k] /= Mathf.Max(1e-6f, whole);
                float full = flesh.Full(i, Cell);
                flesh.PullShare[i] = 0.35f + 0.65f * full;
            }
        }

        /// <summary>Where its bones would have every point of the grid now, and how much of its strength each has back: the foot
        /// first, so that it stands on the floor and grows up from there.</summary>
        void BonesNow(float back, float ground, float tall)
        {
            for (int i = 0; i < flesh.Points; i++)
            {
                Vector3 p = Vector3.zero;
                for (int k = 0; k < PerPoint; k++)
                {
                    float w = boneShare[i * PerPoint + k];
                    if (w > 0f) p += bonesNow[bone[i * PerPoint + k]].MultiplyPoint3x4(onBone[i * PerPoint + k]) * w;
                }
                flesh.PullTo[i] = p;
                float now = Mathf.Clamp01((back - FootFirst * Mathf.Clamp01((p.y - ground) / tall)) / StrongIn);
                flesh.PullNow[i] = now * now;
            }
        }

        // ---------------------------------------------------------------- what it runs into

        /// <summary>The one it ran into, as thick at every height as it is drawn, without its arms.</summary>
        JellyFlesh.Post Thickness(List<Vector3> at, Vector3 hips, Vector3 up)
        {
            var post = new JellyFlesh.Post();
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < at.Count; i++)
            {
                Vector3 p = at[i] -= hips;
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
        readonly Dictionary<Vector3Int, (bool here, Vector3 at, Vector3 up)> looked = new Dictionary<Vector3Int, (bool, Vector3, Vector3)>();
        const float Look = 0.1f;        // m: one look down for all that touch within this

        /// <summary>The floor under every place that touches: looked for once a frame.</summary>
        void Floors()
        {
            looked.Clear();
            for (int i = 0; i < flesh.Feelers; i++)
            {
                Vector3 p = flesh.FeelAt(i);
                var key = new Vector3Int(Mathf.FloorToInt(p.x / Look), Mathf.FloorToInt(p.y / 0.4f), Mathf.FloorToInt(p.z / Look));
                if (!looked.TryGetValue(key, out var floor))
                {
                    int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.35f, Vector3.down, hits, 1.1f, ~0, QueryTriggerInteraction.Ignore), best = -1;
                    for (int k = 0; k < n; k++)
                        if (hits[k].distance > 0f && (best < 0 || hits[k].distance < hits[best].distance) && !RagdollPawn.ColliderOwner.ContainsKey(hits[k].collider)) best = k;
                    looked[key] = floor = best >= 0 ? (true, hits[best].point, hits[best].normal) : (false, default, Vector3.up);
                }
                flesh.Floor(i, floor.here, floor.at, floor.up);
            }
        }

        // ---------------------------------------------------------------- each frame

        public static double HereMs, ThereMs, WaitMs;     // for checks: the last frame's work, on the game's thread and on the other; and how long the one stood waiting

        void LateUpdate()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            age += Time.deltaTime;
            if (pawn == null || skin == null || age > seconds) { Destroy(gameObject); return; }
            if (work != null)
            {
                if (flesh == null && !work.IsCompleted) return;     // (its own skin, as it struck, until the lump is there)
                try { work.Wait(); }
                catch (System.AggregateException e) { Debug.LogException(e.InnerException); Destroy(gameObject); return; }
                work = null;
                if (flesh == null) flesh = made;
            }
            if (flesh == null) { Destroy(gameObject); return; }
            WaitMs = clock.Elapsed.TotalMilliseconds;
            middle = flesh.Middle(out going);
            Draw();
            float dt = Mathf.Min(age - done, LongestStep);
            done = age;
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
                float back = age - Weak, ground = 0f, tall = 1f;       // s since its strength began to come back
                if (back > 0f)
                {
                    var bones = skin.bones;
                    for (int i = 0; i < bonesNow.Length; i++) bonesNow[i] = bones[i] != null ? bones[i].localToWorldMatrix : Matrix4x4.identity;
                    ground = pawn.FeetPoint.y;
                    tall = Mathf.Max(0.3f, pawn.bodies[(int)BodyId.Head].transform.position.y - ground);
                }
                flesh.Shape = Shape;
                flesh.Firm = Strong;
                flesh.Volume = Volume;
                flesh.Thick = Thick;
                flesh.Even = Mathf.Lerp(EvenHit, Even, age / 0.25f);
                flesh.Fall = Physics.gravity * Mathf.Lerp(Heavy, 1f, back / StrongIn);
                flesh.AgainstGrip = TeammateGrip;
                flesh.FloorGrip = FloorGrip;
                float whole = Mathf.Clamp01((age - (seconds - Settle)) / (Settle * 0.6f));      // all of it by its end: no jump back into the body itself
                flesh.Pull = back > 0f ? PullMost * (1f + 5f * whole) : 0f;
                flesh.PullCalm = PullCalm * (1f + 2.5f * whole);
                flesh.PullSpeed = pawn.Hips.linearVelocity;
                flesh.Push = Way(back);
                var f = flesh;
                work = Task.Run(() =>
                {
                    var there = System.Diagnostics.Stopwatch.StartNew();
                    if (back > 0f)
                    {
                        BonesNow(back, ground, tall);
                        f.Rest(f.PullTo);
                    }
                    f.Step(dt, Mathf.Clamp(Mathf.CeilToInt(dt / SmallStep), 1, 30));
                    f.Skin(points);
                    f.Normals(ownNormals, normals);
                    f.Feel();
                    ThereMs = there.Elapsed.TotalMilliseconds;
                });
            }
            HereMs = clock.Elapsed.TotalMilliseconds - WaitMs;
        }

        /// <summary>What draws it off to the side while it has no strength (m/s²).</summary>
        Vector3 Way(float back)
        {
            Vector3 push = Vector3.zero;
            if (back > 0f) return push;
            if (aside != Vector3.zero && on != null)
            {
                // Off the teammate to the side and on past it. (Never in to it: hung over it by the middle, it would stay there.)
                Vector3 from = middle - on.Hips.transform.position;
                float off = Vector3.Dot(from, aside), past = Vector3.Dot(from, go);
                push = aside * (Side * much * Mathf.Clamp01((SideFar - off) / 0.25f)) + go * (Side * much * On * Mathf.Clamp01((OnFar - past) / 0.25f) * Mathf.Clamp01(off / 0.3f));
            }
            if (!pawn.NetworkPuppet) return push;
            Vector3 to = pawn.Hips.transform.position - middle;
            to.y = 0f;
            return to.magnitude > Astray ? push + Vector3.ClampMagnitude(to * (1f - Astray / to.magnitude) * Along, AlongMost) : push;
        }

        void Draw()
        {
            var mesh = turns[turn = (turn + 1) % turns.Length];
            if (mesh.vertexCount != points.Count) Wear(mesh);
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            drawn.enabled = true;
            skin.forceRenderingOff = true;
        }

        /// <summary>The faces and the paint of the skin: only its points move after this.</summary>
        void Wear(Mesh mesh)
        {
            var is_ = Kept(skin.sharedMesh);
            mesh.Clear();
            mesh.indexFormat = is_.format;
            mesh.SetVertices(points);
            mesh.SetUVs(0, is_.paint);
            mesh.subMeshCount = is_.parts.Length;
            for (int i = 0; i < is_.parts.Length; i++) mesh.SetTriangles(is_.parts[i], i, false);
        }
    }
}
