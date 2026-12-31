using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 팀원 방해 막기's 말랑하게 as every PC draws it. dy, 2026-12-31: "팀원한테 다이빙하면 푸딩, 젤리처럼 되는걸 원했던거야",
    /// "그냥 소프트바디 피직스같은거 못써?", "젤리인데 탄성보다는 좀 흐물흐물하게 해서 옆으로 흘렀으면 좋겠어. 대신 이건 멀티게임인건
    /// 잊지말고", "쉐이프키 애니메이션같은거 넣지마. 물리로만해", "이펙트는 필요없고", and of the first, stiff and sticky one: "이건
    /// 푸딩이 아니라 떡이잖아. 그것도 질기고 고무에 가까운". So: the one who threw itself at the shielded teammate is one lump of jelly
    /// for a moment (JellyFlesh) with the speed it came with. It runs into the teammate, gives way but never far, is swept on past it
    /// and falls over ("바로 일어나게 하는게 아니라 쓸려 넘어저야지"), lies there quivering, heaves itself up on its foot like a pudding
    /// turned out of its mould and sways until it is firm again. No pose and no curve is drawn by hand.
    /// Every PC works its own lump out from the same moment told by the host. Where it goes is the host's: there the body follows the
    /// lump, and on the others the lump is drawn along to where the host has the body.
    /// </summary>
    [DefaultExecutionOrder(130)]   // after the bones (RagdollVisualSync, 100), before the cameras (150)
    public sealed class JellyBody : MonoBehaviour
    {
        // ---------------------------------------------------------------- numbers

        public static float Cell = 0.115f, FeelEvery = 0.07f;    // m: between two points of the grid; between two places that touch
        public static float Speed = 5.5f, Slip = 1.5f;    // m/s: what it comes with; and to the side, round the teammate
        // JellyFlesh: how it holds together. Soft enough to give way at a touch, with little in it to stop its quivering; but it gets
        // harder the farther it is stretched or pressed, or it would be dough (dy of the first form, stiff and sticky: "떡이잖아").
        // dy, 01-01, of this softness: "바로 일어나게 하는게 아니라 쓸려 넘어저야지"; and of a limper one that did: "흐물흐물거리는
        // 정도는 지난번 정도가 나앗던거같아. 넘어지는것만 유지하면 돼".
        public static float Shape = 4f, Limit = 10f, Volume = 900f, Thick = 0.8f, Even = 0.04f, Reach = 1.32f;
        public static float TeammateGrip = 0.03f, FloorGrip = 0.8f, SlideGrip = 0.25f, Heavy = 1.2f;   // wet: it hardly holds on to the teammate, more to the floor (as it slides, as it stands); how many times its own weight
        public static float Side = 7f, SideFar = 0.55f, On = 1.1f, OnFrom = 0.3f, OnFar = 0.7f;    // m/s² off the teammate to the side, until its middle is this far (m) that way; as many times that on past it, once it is this far aside, until it is this far on
        public static float Brake = 1.3f, BrakeSide = 3f;       // 1/s: how soon it comes to rest once it is past the teammate; and sooner by this to the side: it is swept on the way it came
        public static float Weak = 1.6f;                        // s of being swept over the floor and lying there, before it rises
        public static float Strong = 14f, PullMost = 2500f, PullCalm = 25f;    // and what comes back: the hold of its shape, the pull of its bones on its foot, how soon that is at rest there
        public static float RiseIn = 0.7f, FootFirst = 0.4f, FootIn = 0.3f, Settle = 0.4f;     // s until its strength is back; how much later the head's than the foot's; until its foot is held; and the last of it, when its bones take hold of all of it
        public static float FootTall = 0.2f, HeadHold = 0.06f;    // how much of it is its foot (of its height); and how much of that hold the rest of it feels
        public static float RiseTurn = 35f, RiseReach = 0.25f, RiseCalm = 5f;   // degrees, m: how far on of where it is now it is drawn, as a whole, on its way up; and 1/s: how slowly
        public static float PullUp = 0.4f, PullUpBy = 30f;     // the share of that hold that keeps it from sagging; all of it once it leans this much (degrees) over 15
        public static float PullReach = 0.15f;                  // m: farther off than this its bones pull no harder
        public static float SwayCalm = 0.8f;                    // 1/s: how fast its swaying dies away
        public static float Longer = 1.1f;                      // s of swaying on after the time it was told
        // What it looks like: the skin's own colour, seen through (glass) and lit (coat); its share of each, and how it shines.
        public static float Clear = 0.5f, Bright = 1.15f, Through = 0.2f, Coat = 0.4f, Frost = 0.5f, Bend = 0.03f, Shine = 2.5f, Edge = 1.2f, Mirror = 0.06f;
        const float Astray = 0.45f, Along = 40f, AlongMost = 30f;   // m, 1/s², m/s²: the lump is drawn back to where the body is, once it is farther off than this
        const float LongestStep = 0.07f, SmallStep = 1f / 400f;

        // ---------------------------------------------------------------- one at a time for each pawn

        static readonly Dictionary<RagdollPawn, JellyBody> all = new Dictionary<RagdollPawn, JellyBody>();

        /// <summary>For checks: this pawn is drawn as jelly now.</summary>
        public static bool Shows(RagdollPawn p) => p != null && all.TryGetValue(p, out var j) && j != null;

        /// <summary>For the host: where the lump's middle is, for the body to be there, as long as it has no strength of its own.</summary>
        public static bool Leads(RagdollPawn p, out Vector3 middle)
        {
            middle = default;
            if (p == null || !all.TryGetValue(p, out var j) || j == null || j.flesh == null || j.age > j.weak + FootIn) return false;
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
        MeshFilter filter, shade;
        MeshRenderer shadeDrawn;
        Material front, glass, coat;
        int turn;
        readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>(), theirs = new List<Vector3>();
        Task<Mould> casting;
        Mould mould;
        public JellyFlesh flesh;            // null while its mould is still being made
        JellyFlesh.Post post;
        Vector3 go = Vector3.forward, aside, middle, going, postWas, start, speed;
        float age, done, stepped, seconds, much, weak;   // s: since it struck; as far as it is worked out; .. ; without strength
        int born;
        // All the reckoning is another thread's, each frame's step drawn a frame later. (The game is built with Mono: here it would
        // cost every PC half of every frame.)
        Task work;
        public string Told;     // for checks

        void Hit(Vector3 way, float how, float time, Vector3 told)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            if (work != null) try { work.Wait(); } catch (System.AggregateException) { }
            work = null;
            skin = pawn.skin;
            much = how;
            seconds = time + Longer;
            weak = how >= 1f ? Weak : 0f;
            // Struck again while it still is jelly: the same lump goes on, with what it is struck with now.
            bool again = flesh != null;
            if (!again) skin.forceRenderingOff = false;
            if (!again || weak > 0f) age = done = 0f;
            else { age = Mathf.Max(age, weak + FootIn); seconds += age; }
            way.y = 0f;
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;
            // Whom it ran into: the nearest one, whichever way it is.
            on = null;
            float near = 1.6f;
            Vector3 hips = pawn.Hips.transform.position;
            foreach (var other in RagdollPawn.All)
            {
                if (other == null || other == pawn || !other.isActiveAndEnabled) continue;     // (online, the practice pawn is still there, switched off)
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
            if (!again) drawn.enabled = false;
            gameObject.layer = skin.gameObject.layer;
            Dress();
            drawn.shadowCastingMode = glass != null ? ShadowCastingMode.Off : skin.shadowCastingMode;
            drawn.receiveShadows = skin.receiveShadows;
            drawn.renderingLayerMask = skin.renderingLayerMask;
            if (!again) foreach (var m in turns) m.Clear();

            post = null;
            if (on != null)
            {
                on.skin.BakeMesh(baked, true);
                Matrix4x4 place = on.skin.transform.localToWorldMatrix;
                baked.GetVertices(theirs);
                for (int i = 0; i < theirs.Count; i++) theirs[i] = place.MultiplyPoint3x4(theirs[i]);
                post = Thickness(theirs, on.Hips.transform.position, Axis(on));
            }
            // Everywhere from where the host has it: what is drawn of the others is a moment late.
            start = pawn.NetworkPuppet ? Vector3.ClampMagnitude(told - hips, 0.4f) : Vector3.zero;
            speed = (go * Speed + aside * Slip) * much;
            struck = landed = rising = false;
            press = pressWas = pressLow = 0f;
            if (again)
            {
                flesh.Against = post;
                flesh.Kick(speed);
                return;
            }
            middle = hips + start;
            casting = Prepare(skin);
            ReadBones();
            if (casting.IsCompleted) Cast();
            Told += $"; {clock.Elapsed.TotalMilliseconds:0.0} ms as it struck";
        }

        void ReadBones()
        {
            var bones = skin.bones;
            if (bonesNow == null || bonesNow.Length != bones.Length) bonesNow = new Matrix4x4[bones.Length];
            for (int i = 0; i < bonesNow.Length; i++) bonesNow[i] = bones[i] != null ? bones[i].localToWorldMatrix : Matrix4x4.identity;
        }

        /// <summary>A lump out of its mould, as its bones have it at that moment, with the speed it comes with.</summary>
        void Cast()
        {
            if (casting.IsFaulted) { Debug.LogException(casting.Exception.InnerException); return; }
            mould = casting.Result;
            var f = new JellyFlesh(mould.flesh) { Against = post, PullTo = new Vector3[mould.flesh.Points], PullNow = new float[mould.flesh.Points], FirmNow = new float[mould.flesh.Points] };
            for (int i = 0; i < f.Points; i++) f.Put(i, ByBones(i) + start, speed);
            flesh = f;
            born = Time.frameCount;
            done = age;
            lies = Quaternion.identity;
            points.Clear();
            normals.Clear();
            points.AddRange(mould.normals);
            normals.AddRange(mould.normals);
            work = Task.Run(() => { f.Skin(points); f.Normals(mould.normals, normals); f.Feel(); });
        }

        // ---------------------------------------------------------------- what is to be heard of it

        /// <summary>For whoever plays them (PawnRushSkillFx.Jelly.cs): where; 0 it strikes, 1 it slaps down on the floor, 2 more of it
        /// comes down; and how loud.</summary>
        public static readonly Queue<(Vector3 at, int what, float loud)> Slaps = new Queue<(Vector3, int, float)>();

        float press, pressWas, pressLow, heard;
        bool struck, landed, rising;

        /// <summary>After a step of <paramref name="dt"/>: a slap as more of it begins to come down, none while it only lies there.</summary>
        void Listen(float dt)
        {
            float per = 1f / 30f / dt;
            press += (flesh.Landed * per - press) * (1f - Mathf.Exp(-dt / 0.02f));
            if (!struck && flesh.Struck * per > 5f)
            {
                struck = true;
                Slap(0, 1f);
            }
            rising &= press >= pressWas;
            pressLow = rising ? press : Mathf.Min(pressLow, press);
            pressWas = press;
            if (!struck || press - pressLow < (landed ? 6f : 18f) || age - heard < (landed ? 0.17f : 0.25f)) return;
            Slap(landed ? 2 : 1, landed ? Mathf.Min(0.8f, 0.35f + 0.13f * going.magnitude) : 0.85f);
            landed = rising = true;
        }

        void Slap(int what, float loud)
        {
            heard = age;
            if (Slaps.Count < 16) Slaps.Enqueue((middle, what, loud * much));
        }

        void OnDestroy()
        {
            if (skin != null) skin.forceRenderingOff = false;
            foreach (var m in turns) if (m != null) Destroy(m);
            if (baked != null) Destroy(baked);
            if (front != null) Destroy(front);
            if (glass != null) Destroy(glass);
            if (coat != null) Destroy(coat);
            if (pawn != null && all.TryGetValue(pawn, out var j) && j == this) all.Remove(pawn);
        }

        // ---------------------------------------------------------------- its mould: the skin as it was modelled, made once for each

        const int PerPoint = 3;

        /// <summary>What never changes of a skin: its lump at rest, the bones each point of that goes by, and its faces.</summary>
        sealed class Mould
        {
            public JellyFlesh flesh;
            public Vector3[] normals;
            public int[] bone;              // PerPoint for each point of the grid
            public float[] share;
            public Vector3[] onBone;        // where on that bone it is
            public int[] all, body, rest;   // its faces: and of a skin painted by stripes (ChessFight/Character) its body, and what is on it (eyes, blush, hands, feet)
            public List<Vector2> paint = new List<Vector2>();
            public double ms;
        }

        static readonly Dictionary<(Mesh, int), Task<Mould>> moulds = new Dictionary<(Mesh, int), Task<Mould>>();

        /// <summary>The mould of that skin at its present size: made on another thread the first time it is asked for (a tenth of a second).</summary>
        public static bool Ready(SkinnedMeshRenderer skin) => Prepare(skin).IsCompleted;

        static Task<Mould> Prepare(SkinnedMeshRenderer skin)
        {
            var mesh = skin.sharedMesh;
            var bind = mesh.bindposes;
            float size = (skin.bones[0].localToWorldMatrix * bind[0]).MultiplyVector(Vector3.right).magnitude;
            var key = (mesh, Mathf.RoundToInt(size * 50f));
            if (moulds.TryGetValue(key, out var made)) return made;
            var skinAt = new List<Vector3>();
            mesh.GetVertices(skinAt);
            var m = new Mould { normals = mesh.normals, all = mesh.triangles };
            mesh.GetUVs(0, m.paint);
            var weights = mesh.boneWeights;
            return moulds[key] = Task.Run(() =>
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                Vector3 low = Vector3.one * float.MaxValue, high = -low;
                for (int i = 0; i < skinAt.Count; i++)
                {
                    skinAt[i] *= size;
                    low = Vector3.Min(low, skinAt[i]);
                    high = Vector3.Max(high, skinAt[i]);
                }
                Vector3 tall = high - low, up = tall.y >= tall.x && tall.y >= tall.z ? Vector3.up : tall.z >= tall.x ? Vector3.forward : Vector3.right;
                m.flesh = new JellyFlesh(skinAt, m.all, Quaternion.FromToRotation(Vector3.up, up), Cell, FeelEvery);
                Bones(m, weights, bind, size);
                var body = new List<int>();
                var rest = new List<int>();
                for (int i = 0; i < m.all.Length; i += 3)
                {
                    int a = m.all[i], b = m.all[i + 1], c = m.all[i + 2];
                    var to = m.paint.Count == 0 || (m.paint[a].x + m.paint[b].x + m.paint[c].x) / 3f * 8f < 1f ? body : rest;
                    to.Add(a); to.Add(b); to.Add(c);
                }
                m.body = body.ToArray();
                m.rest = rest.ToArray();
                m.ms = clock.Elapsed.TotalMilliseconds;
                return m;
            });
        }

        static void Bones(Mould m, BoneWeight[] weights, Matrix4x4[] bind, float size)
        {
            var flesh = m.flesh;
            int n = flesh.Points, b = bind.Length;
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
            // Deep inside no skin hangs on a point: it goes by the bones of those round it.
            var has = new bool[n];
            for (int i = 0; i < n; i++)
                for (int c = 0; c < b && !has[i]; c++) has[i] = sum[i * b + c] > 1e-4f;
            for (bool some = true; some;)
            {
                some = false;
                var next = (bool[])has.Clone();
                for (int i = 0; i < n; i++)
                {
                    if (has[i]) continue;
                    flesh.Near(i, near =>
                    {
                        if (!has[near]) return;
                        next[i] = some = true;
                        for (int c = 0; c < b; c++) sum[i * b + c] += sum[near * b + c];
                    });
                }
                has = next;
            }
            m.bone = new int[n * PerPoint];
            m.share = new float[n * PerPoint];
            m.onBone = new Vector3[n * PerPoint];
            for (int i = 0; i < n; i++)
            {
                float whole = 0f;
                for (int k = 0; k < PerPoint; k++)
                {
                    int best = 0;
                    for (int c = 1; c < b; c++) if (sum[i * b + c] > sum[i * b + best]) best = c;
                    m.bone[i * PerPoint + k] = best;
                    whole += m.share[i * PerPoint + k] = sum[i * b + best];
                    sum[i * b + best] = 0f;
                    m.onBone[i * PerPoint + k] = bind[best].MultiplyPoint3x4(flesh.Home(i) / size);
                }
                for (int k = 0; k < PerPoint; k++) m.share[i * PerPoint + k] /= Mathf.Max(1e-6f, whole);
            }
        }

        Matrix4x4[] bonesNow;

        /// <summary>Where its bones would have that point of the grid.</summary>
        Vector3 ByBones(int i)
        {
            Vector3 p = Vector3.zero;
            for (int k = i * PerPoint; k < (i + 1) * PerPoint; k++)
                if (mould.share[k] > 0f) p += bonesNow[mould.bone[k]].MultiplyPoint3x4(mould.onBone[k]) * mould.share[k];
            return p;
        }

        Quaternion lies = Quaternion.identity;      // how the lump is turned against its bones (Rise)

        /// <summary>
        /// How its strength comes back. It rises like a pudding turned out of its mould: its foot is held where the pawn stands, what is
        /// above it is only turned upright, as a whole and as soft as it is, and goes on swaying and slopping; its bones take hold of all
        /// of it in the last moment (<paramref name="whole"/>).
        /// </summary>
        void Rise(float back, float ground, float tall, float whole)
        {
            Vector3 bones = Vector3.zero, lump = Vector3.zero, a = Vector3.zero, b = Vector3.zero, c = Vector3.zero;
            float all = 0f;
            for (int i = 0; i < flesh.Points; i++)
            {
                float m = flesh.Mass(i);
                bones += (flesh.PullTo[i] = ByBones(i)) * m;
                lump += flesh.At(i) * m;
                all += m;
            }
            bones /= all;
            lump /= all;
            // The turn that lays the one best on the other (Müller, Bender, Chentanez, Macklin 2016), from the last one on.
            for (int i = 0; i < flesh.Points; i++)
            {
                Vector3 at = (flesh.At(i) - lump) * flesh.Mass(i), to = flesh.PullTo[i] - bones;
                a += at * to.x;
                b += at * to.y;
                c += at * to.z;
            }
            for (int k = 0; k < 12; k++)
            {
                Vector3 x = lies * Vector3.right, y = lies * Vector3.up, z = lies * Vector3.forward;
                Vector3 turn = (Vector3.Cross(x, a) + Vector3.Cross(y, b) + Vector3.Cross(z, c)) / (Mathf.Abs(Vector3.Dot(x, a) + Vector3.Dot(y, b) + Vector3.Dot(z, c)) + 1e-6f);
                float far = turn.magnitude;
                if (far < 1e-4f) break;
                lies = (Quaternion.AngleAxis(far * Mathf.Rad2Deg, turn / far) * lies).normalized;
            }
            // Not each point straight to its place, or it would be drawn out long: all of them a part of the way round, together.
            Quaternion next = Quaternion.RotateTowards(lies, Quaternion.identity, RiseTurn);
            float leans = (Vector3.Angle(lies * Vector3.up, Vector3.up) - 15f) / PullUpBy;
            flesh.PullUp = Mathf.Lerp(PullUp, 1f, leans);
            flesh.SwayCalm = Mathf.Lerp(SwayCalm, RiseCalm, leans);
            Vector3 middle = lump + Vector3.ClampMagnitude(bones - lump, RiseReach);
            // On the floor with its lowest point, however it is turned: it heaves itself up, it is not lifted.
            float low = float.MaxValue;
            for (int i = 0; i < flesh.Points; i++) low = Mathf.Min(low, (next * (flesh.PullTo[i] - bones)).y);
            middle.y = ground - low;
            for (int i = 0; i < flesh.Points; i++)
            {
                Vector3 p = flesh.PullTo[i];
                float high = Mathf.Clamp01((p.y - ground) / tall), foot = Mathf.Clamp01((FootTall - high) / 0.15f);
                float hold = foot * Mathf.Clamp01(back / FootIn) + (1f - foot) * HeadHold * Mathf.Clamp01(back / RiseIn);
                flesh.PullTo[i] = Vector3.Lerp(middle + next * (p - bones), p, Mathf.Max(foot, whole));
                flesh.PullNow[i] = Mathf.Lerp(hold, 1f, whole * whole);
                flesh.FirmNow[i] = Mathf.SmoothStep(0f, 1f, (back - FootFirst * high) / RiseIn);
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
                    looked[key] = floor = Solid(p + Vector3.up * 0.35f, Vector3.down, 1.1f, out var hit) ? (true, hit.point, hit.normal) : (false, default, Vector3.up);
                }
                flesh.Floor(i, floor.here, floor.at, floor.up);
            }
        }

        // What it may not get past: one look each way from its middle, once a frame, for a wall; and for where the floor ends, or it would
        // pour off a plank its body stays on (it may hang over). What of it lies that way stays on this side of that.
        const int Ways = 12;
        const float WallLook = 1.3f, Over = 0.2f;    // m
        readonly (bool here, Vector3 at, Vector3 up)[] walls = new (bool, Vector3, Vector3)[Ways];

        void Walls()
        {
            bool floor = Solid(middle + Vector3.up * 0.3f, Vector3.down, 1.3f, out _);
            for (int w = 0; w < Ways; w++)
            {
                float turn = (w + 0.5f) * 2f * Mathf.PI / Ways - Mathf.PI;
                Vector3 way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                walls[w] = (false, default, Vector3.up);
                if (Solid(middle, way, WallLook, out var hit))
                {
                    if (Mathf.Abs(hit.normal.y) < 0.6f) walls[w] = (true, hit.point, hit.normal);
                    continue;
                }
                if (!floor) continue;
                float here = 0f, gone = 0f;
                for (float d = 0.3f; d < WallLook && gone == 0f; d += 0.3f)
                    if (Solid(middle + way * d + Vector3.up * 0.3f, Vector3.down, 1.3f, out _)) here = d;
                    else gone = d;
                if (gone == 0f) continue;
                for (int k = 0; k < 3; k++)
                {
                    float d = (here + gone) * 0.5f;
                    if (Solid(middle + way * d + Vector3.up * 0.3f, Vector3.down, 1.3f, out _)) here = d;
                    else gone = d;
                }
                walls[w] = (true, middle + way * (here + Over), -way);
            }
            for (int i = 0; i < flesh.Feelers; i++)
            {
                Vector3 p = flesh.FeelAt(i) - middle;
                var wall = walls[Mathf.Clamp((int)((Mathf.Atan2(p.z, p.x) / (2f * Mathf.PI) + 0.5f) * Ways), 0, Ways - 1)];
                flesh.Wall(i, wall.here, wall.at, wall.up);
            }
        }

        /// <summary>The first thing that way that is no piece.</summary>
        static bool Solid(Vector3 from, Vector3 way, float far, out RaycastHit hit)
        {
            int n = Physics.RaycastNonAlloc(from, way, hits, far, ~0, QueryTriggerInteraction.Ignore), best = -1;
            for (int k = 0; k < n; k++)
                if (hits[k].distance > 0f && (best < 0 || hits[k].distance < hits[best].distance) && !RagdollPawn.ColliderOwner.ContainsKey(hits[k].collider)) best = k;
            hit = best >= 0 ? hits[best] : default;
            return best >= 0;
        }

        // ---------------------------------------------------------------- each frame

        public static double HereMs, ThereMs, WaitMs;     // for checks: the last frame's work, on the game's thread and on the other; and how long the one stood waiting

        void LateUpdate()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            age += Time.deltaTime;
            if (pawn == null || skin == null || age > seconds) { Destroy(gameObject); return; }
            if (flesh == null)
            {
                if (!casting.IsCompleted) return;       // (its own skin, as it struck, until the mould is there)
                Cast();
                if (flesh == null) Destroy(gameObject);
                return;
            }
            if (born == Time.frameCount) return;
            if (work != null)
            {
                try { work.Wait(); }
                catch (System.AggregateException e) { Debug.LogException(e.InnerException); Destroy(gameObject); return; }
                work = null;
            }
            WaitMs = clock.Elapsed.TotalMilliseconds;
            middle = flesh.Middle(out going);
            if (stepped > 0f) Listen(stepped);
            stepped = 0f;
            Shimmer(Mathf.Clamp01((age - (seconds - Settle)) / Settle));
            Draw();
            float dt = Mathf.Min(age - done, LongestStep);
            done = age;
            if (dt > 1e-5f)
            {
                stepped = dt;
                Floors();
                Walls();
                if (post != null && on != null)
                {
                    post.up = Axis(on);
                    post.foot = on.Hips.transform.position + post.up * postLow;
                    post.going = Vector3.ClampMagnitude((post.foot - postWas) / dt, 8f);
                    postWas = post.foot;
                }
                else flesh.Against = null;
                float back = age - weak, ground = 0f, tall = 1f;       // s since its strength began to come back
                if (back > 0f)
                {
                    ReadBones();
                    ground = pawn.FeetPoint.y;
                    tall = Mathf.Max(0.3f, pawn.bodies[(int)BodyId.Head].transform.position.y - ground);
                }
                flesh.Shape = Shape;
                flesh.Firm = Strong;
                flesh.Limit = Limit;
                flesh.Volume = Volume;
                flesh.Thick = Thick;
                flesh.Even = Even;
                flesh.Reach = Reach;
                flesh.Fall = Physics.gravity * Mathf.Lerp(Heavy, 1f, back / RiseIn);
                flesh.AgainstGrip = TeammateGrip;
                flesh.FloorGrip = back > 0f ? FloorGrip : SlideGrip;
                float whole = Mathf.Clamp01((age - (seconds - Settle)) / (Settle * 0.7f));      // all of it by its end: no jump back into the body itself
                flesh.Pull = back > 0f ? PullMost * (1f + 5f * whole) : 0f;
                flesh.PullCalm = PullCalm * (1f + 2.5f * whole);
                flesh.PullReach = PullReach;
                flesh.PullSpeed = pawn.Hips.linearVelocity;
                flesh.Push = Way(back);
                var f = flesh;
                work = Task.Run(() =>
                {
                    var there = System.Diagnostics.Stopwatch.StartNew();
                    if (back > 0f) Rise(back, ground, tall, whole);
                    f.Step(dt, Mathf.Clamp(Mathf.CeilToInt(dt / SmallStep), 1, 30));
                    f.Skin(points);
                    f.Normals(mould.normals, normals);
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
                push = aside * (Side * much * Mathf.Clamp01((SideFar - off) / 0.25f)) + go * (Side * much * On * Mathf.Clamp01((OnFar - past) / 0.25f) * Mathf.Clamp01((off - OnFrom) / 0.2f));
                push -= (new Vector3(going.x, 0f, going.z) * Brake + aside * (Vector3.Dot(going, aside) * BrakeSide)) * Mathf.Clamp01((off - SideFar + 0.1f) / 0.2f);
            }
            // Where the body cannot go (a wall, no floor: RagdollPawn.GuardSoftStep), it does not go either.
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
            if (glass != null) shade.sharedMesh = mesh;
            if (shadeDrawn != null) shadeDrawn.enabled = glass != null;
            skin.forceRenderingOff = true;
        }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), BodyTint = Shader.PropertyToID("_BodyTint"), BaseMap = Shader.PropertyToID("_BaseMap"), Stripes = Shader.PropertyToID("_Stripes");

        /// <summary>Jelly: what is behind shows through it, bent and milky, and it shines. (Plain, the body looked like dough whatever it
        /// did.) Both materials are the game's own: PR_GlassCrystal, URPVariants/Lit Transparent. Its eyes, hands and feet stay as they are.</summary>
        void Dress()
        {
            var own = skin.sharedMaterial;
            if (glass == null)
            {
                Material clear = Resources.Load<Material>("PR_GlassCrystal"), lit = Resources.Load<Material>("URPVariants/Lit Transparent");
                if (clear == null || lit == null || !clear.shader.isSupported || own == null || skin.sharedMaterials.Length != 1) { drawn.sharedMaterials = skin.sharedMaterials; return; }
                // First only how far off its nearest face is (no colour), so that no arm or leg inside it is drawn over it.
                front = new Material(lit) { name = "Jelly (its nearest face)", renderQueue = (int)RenderQueue.Transparent - 1 };
                front.SetFloat("_SrcBlend", (float)BlendMode.Zero);
                front.SetFloat("_DstBlend", (float)BlendMode.One);
                front.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero);
                front.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                front.SetFloat("_ZWrite", 1f);
                glass = new Material(clear) { name = "Jelly (seen through)", renderQueue = (int)RenderQueue.Transparent };
                glass.SetFloat("_FrostRadius", 0.02f);
                glass.SetFloat("_NoiseScale", 2.2f);
                glass.SetFloat("_NoiseSpeed", 0f);
                glass.SetFloat("_FresnelPower", 3f);
                glass.SetFloat("_Smoothness", 0.92f);
                glass.SetFloat("_Iridescence", 0f);
                coat = new Material(lit) { name = "Jelly (lit)", renderQueue = (int)RenderQueue.Transparent + 1 };
                coat.SetFloat("_Metallic", 0f);
                var under = new GameObject("Its shadow");
                under.transform.SetParent(transform, false);
                shade = under.AddComponent<MeshFilter>();
                shadeDrawn = under.AddComponent<MeshRenderer>();
                shadeDrawn.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                shadeDrawn.enabled = false;
            }
            shadeDrawn.sharedMaterials = new[] { own, own };
            drawn.sharedMaterials = new[] { own, front, glass, coat };
            striped = own.HasProperty(Stripes) && own.GetFloat(Stripes) > 0.5f;
            flavour = Color.white;
            if (striped)
            {
                if (own.GetTexture(BaseMap) is Texture2D map && map.isReadable) flavour = map.GetPixelBilinear(1f / 16f, 0.5f);
                flavour *= own.GetColor(BodyTint);
                float light = flavour.maxColorComponent;
                flavour = Color.Lerp(flavour, new Color(light, light * 0.97f, light * 0.9f), Clear) * Bright;
            }
            coat.SetTexture(BaseMap, striped ? null : own.GetTexture(BaseMap));
            Shimmer(0f);
        }

        bool striped;
        Color flavour;

        /// <summary><paramref name="solid"/>: 0 jelly, 1 as good as itself.</summary>
        void Shimmer(float solid)
        {
            if (glass == null) return;
            Color c = flavour;
            c.a = Mathf.Lerp(Through, 1f, solid);
            glass.SetColor(BaseColor, c);
            glass.SetFloat("_Frost", Frost);
            glass.SetFloat("_Distortion", Bend);
            glass.SetFloat("_Reflection", Mirror * (1f - solid));
            glass.SetFloat("_Highlight", Shine * (1f - solid));
            glass.SetFloat("_FresnelStrength", Edge * (1f - solid));
            c.a = Mathf.Lerp(Coat, 1f, solid);
            coat.SetColor(BaseColor, c);
            coat.SetFloat("_Smoothness", Mathf.Lerp(0.92f, 0.4f, solid));
        }

        /// <summary>The faces and the paint of the skin: only its points move after this.</summary>
        void Wear(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(points);
            mesh.SetUVs(0, mould.paint);
            if (glass == null) { mesh.SetTriangles(mould.all, 0, false); return; }
            mesh.subMeshCount = 4;
            mesh.SetTriangles(striped ? mould.rest : new int[0], 0, false);
            for (int i = 1; i < 4; i++) mesh.SetTriangles(striped ? mould.body : mould.all, i, false);
        }
    }
}
