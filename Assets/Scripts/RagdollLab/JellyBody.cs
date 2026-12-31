using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 팀원 방해 막기's 말랑하게 as every PC draws it. dy, 2026-12-31: "팀원한테 다이빙하면 푸딩, 젤리처럼 되는걸 원했던거야. 사운드도.
    /// 이펙트는 필요없고": the one who threw itself at the shielded teammate is one lump of pudding for a moment. It is pressed flat
    /// against the teammate, comes off, and quivers from its foot to its top, less and less, until it is itself again.
    /// Only the picture: the body's own skin, baked after its bones each frame and bent point by point. Nothing else is drawn.
    /// </summary>
    [DefaultExecutionOrder(130)]   // after the bones (RagdollVisualSync, 100), before the cameras (150)
    public sealed class JellyBody : MonoBehaviour
    {
        // ---------------------------------------------------------------- numbers

        const float SplatIn = 0.08f, SplatHold = 0.07f, SplatOut = 0.2f;   // s: pressed flat on the teammate, held, off it again
        const float SplatMost = 0.54f;          // how much of its depth goes
        const float SplatWide = 1.0f, SplatTall = 0.5f;   // and how much wider and taller it gets for it
        const float TeammateRound = 0.27f;      // m: how thick the one it is pressed against is
        // The quiver, three springs: tall and flat by turns, the top swaying behind the foot, the waist oval this way and that.
        const float TallHz = 3.4f, SwayHz = 2.6f, OvalHz = 4.1f;
        const float Dying = 1.0f;              // 1/s: how fast they come to rest
        const float TallKick = 0.5f, SwayKick = 0.26f, OvalKick = 0.36f;    // how far each swings at first (a share, m, a share)
        const float SwayPull = 0.62f;           // how much of the foot's own starts and stops the top feels
        const float Slump = 0.16f;             // and how far it sinks into itself while it is soft, its foot most of all
        const float Lag = 0.1f;               // s the top is behind the foot: the wave that runs up it
        const float FadeOut = 0.3f;             // s to its own shape again at the end

        // ---------------------------------------------------------------- one at a time for each pawn

        static readonly Dictionary<RagdollPawn, JellyBody> all = new Dictionary<RagdollPawn, JellyBody>();

        /// <summary>For checks: this pawn is drawn as jelly now.</summary>
        public static bool Shows(RagdollPawn p) => p != null && all.TryGetValue(p, out var j) && j != null;

        /// <summary><paramref name="go"/> is the way it was going into the teammate; <paramref name="much"/> 1 for a dive, less for a
        /// push on foot; it is itself again after <paramref name="seconds"/>.</summary>
        public static void Begin(RagdollPawn p, Vector3 go, float much, float seconds)
        {
            if (p == null || p.skin == null) return;
            if (!all.TryGetValue(p, out var j) || j == null)
            {
                j = new GameObject("Jelly body").AddComponent<JellyBody>();
                j.pawn = p;
                all[p] = j;
            }
            j.Hit(go, much, seconds);
        }

        RagdollPawn pawn, on;
        SkinnedMeshRenderer skin;
        MeshRenderer drawn;
        // Drawn by turns: one whose points are set again while it is still being drawn could stand still on the screen.
        readonly Mesh[] turns = new Mesh[4];
        Mesh baked, mesh;
        MeshFilter filter;
        int turn;
        readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        Vector3 go = Vector3.forward, across = Vector3.right, onAt;
        float age, seconds, much, high;
        bool loose;       // the splat has let go: the springs swing

        void Hit(Vector3 way, float how, float time)
        {
            skin = pawn.skin;
            way.y = 0f;
            go = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;
            across = Vector3.Cross(Vector3.up, go);
            much = how;
            seconds = time;
            age = 0f;
            loose = false;
            tall = sway1 = default;
            oval = default;
            footWas = Foot();
            footGoing = Vector3.zero;
            // Whom it is pressed against: the nearest one in its way.
            on = null;
            float near = 1.5f;
            foreach (var other in RagdollPawn.All)
            {
                if (other == null || other == pawn) continue;
                Vector3 to = other.Hips.transform.position - pawn.Hips.transform.position;
                to.y = 0f;
                if (Vector3.Dot(to, go) < -0.1f || to.magnitude > near) continue;
                near = to.magnitude;
                on = other;
            }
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
        }

        Vector3 Foot() => new Vector3(pawn.Hips.transform.position.x, 0f, pawn.Hips.transform.position.z);

        void OnDestroy()
        {
            if (skin != null) skin.forceRenderingOff = false;
            foreach (var m in turns) if (m != null) Destroy(m);
            if (baked != null) Destroy(baked);
            if (pawn != null && all.TryGetValue(pawn, out var j) && j == this) all.Remove(pawn);
        }

        // ---------------------------------------------------------------- the springs

        struct Spring { public float at, speed; }
        Spring tall, sway1, sway2, oval;       // sway1 along `go`, sway2 across it
        Vector3 footWas, footGoing;
        const float Tick = 1f / 240f;
        const int Kept = 64;                    // ticks remembered: the top does what the foot did a moment before
        readonly float[] tallWas = new float[Kept], sway1Was = new float[Kept], sway2Was = new float[Kept], ovalWas = new float[Kept];
        int tick;
        float owed;

        static void Swing(ref Spring s, float hz, float push)
        {
            float w = 2f * Mathf.PI * hz;
            s.speed += (-w * w * s.at - 2f * Dying * s.speed + push) * Tick;
            s.at += s.speed * Tick;
        }

        void Swing(float dt)
        {
            Vector3 foot = Foot(), going = (foot - footWas) / Mathf.Max(1e-4f, dt), start = Vector3.ClampMagnitude((going - footGoing) / Mathf.Max(1e-4f, dt), 45f);
            footWas = foot;
            footGoing = going;
            if (!loose) start = Vector3.zero;
            float a = -Vector3.Dot(start, go) * SwayPull, b = -Vector3.Dot(start, across) * SwayPull;
            for (owed += dt; owed >= Tick; owed -= Tick)
            {
                Swing(ref tall, TallHz, 0f);
                Swing(ref sway1, SwayHz, a);
                Swing(ref sway2, SwayHz, b);
                Swing(ref oval, OvalHz, 0f);
                tick = (tick + 1) % Kept;
                tallWas[tick] = tall.at;
                sway1Was[tick] = sway1.at;
                sway2Was[tick] = sway2.at;
                ovalWas[tick] = oval.at;
            }
        }

        /// <summary>The splat has let go: it springs off tall, away from the teammate and still wide.</summary>
        void LetGo()
        {
            loose = true;
            tall.speed = 2f * Mathf.PI * TallHz * TallKick * much;
            sway1.speed = -2f * Mathf.PI * SwayHz * SwayKick * much;
            oval.speed = 2f * Mathf.PI * OvalHz * OvalKick * much;
        }

        // ---------------------------------------------------------------- the shape

        const int Slices = 24;
        readonly float[] riseAt = new float[Slices + 1], wideAt = new float[Slices + 1], ovalAt = new float[Slices + 1];
        readonly Vector3[] swayAt = new Vector3[Slices + 1];
        float low, tallness, splat;
        Vector3 middle;

        void Slice(float share)
        {
            float rise = 0f, before = 0f;
            for (int i = 0; i <= Slices; i++)
            {
                float u = i / (float)Slices;
                int back = ((tick - Mathf.RoundToInt(u * Lag / Tick)) % Kept + Kept) % Kept;
                float e = Mathf.Clamp((tallWas[back] - Slump * much * (1.3f - 0.6f * u)) * share, -0.6f, 0.8f), top = Mathf.Pow(u, 1.35f) * share;
                if (i > 0) rise += (1f + 0.5f * (e + before)) * tallness / Slices;
                before = e;
                riseAt[i] = rise;
                wideAt[i] = Mathf.Pow(1f + e, -0.62f);
                ovalAt[i] = Mathf.Clamp(ovalWas[back] * share, -0.5f, 0.5f);
                swayAt[i] = Vector3.ClampMagnitude(go * sway1Was[back] + across * sway2Was[back], 0.55f) * top;
            }
        }

        Vector3 Bent(Vector3 p)
        {
            float f = Mathf.Clamp((p.y - low) / tallness, 0f, 1f) * Slices;
            int i = Mathf.Min((int)f, Slices - 1);
            f -= i;
            float wide = Mathf.LerpUnclamped(wideAt[i], wideAt[i + 1], f), egg = Mathf.LerpUnclamped(ovalAt[i], ovalAt[i + 1], f);
            float x = p.x - middle.x, z = p.z - middle.z;
            float ahead = (x * go.x + z * go.z) * wide * (1f - egg), aside = (x * across.x + z * across.z) * wide * (1f + egg);
            Vector3 q = middle + go * ahead + across * aside + Vector3.LerpUnclamped(swayAt[i], swayAt[i + 1], f);
            q.y = low + Mathf.LerpUnclamped(riseAt[i], riseAt[i + 1], f);
            if (splat <= 0.001f) return q;
            // Pressed against the teammate: less deep, spread wide and tall there, its edges bent round the teammate.
            x = q.x - onAt.x;
            z = q.z - onAt.z;
            float deep = -(x * go.x + z * go.z) - TeammateRound, side = x * across.x + z * across.z;
            float near = Mathf.Exp(-Mathf.Max(0f, deep) / 0.3f);
            deep *= deep > 0f ? 1f - splat : Mathf.Max(0f, 1f - splat * 1.7f);
            side *= 1f + splat * SplatWide * (0.45f + near);
            deep -= Mathf.Min(0.3f, side * side * 1.1f) * splat * near;
            Vector3 r = onAt - go * (TeammateRound + deep) + across * side;
            float up = 1f + splat * SplatTall * (0.5f + near);
            r.y = Mathf.Max(low, high + (q.y - high) * up);
            return r;
        }

        /// <summary>The faces and the paint of the skin: only its points move after this.</summary>
        void Wear()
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

        void LateUpdate()
        {
            if (pawn == null || skin == null || (age += Time.deltaTime) > seconds) { Destroy(gameObject); return; }
            float held = SplatIn + SplatHold;
            splat = SplatMost * much * (age < SplatIn ? Mathf.Sin(age / SplatIn * Mathf.PI * 0.5f) : age < held ? 1f : Mathf.Clamp01(1f - (age - held) / SplatOut));
            if (on == null) splat = 0f;
            else { onAt = on.Hips.transform.position; onAt.y = 0f; }
            if (!loose && age >= held) LetGo();
            Swing(Time.deltaTime);

            skin.BakeMesh(baked, true);
            baked.GetVertices(points);
            baked.GetNormals(normals);
            Matrix4x4 place = skin.transform.localToWorldMatrix;
            low = float.MaxValue;
            float top = float.MinValue;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = place.MultiplyPoint3x4(points[i]);
                points[i] = p;
                if (p.y < low) low = p.y;
                if (p.y > top) top = p.y;
            }
            tallness = Mathf.Max(0.3f, top - low);
            high = low + tallness * 0.5f;
            middle = Foot();
            Slice(Mathf.Clamp01((seconds - age) / FadeOut));
            const float Step = 0.004f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i], n = place.MultiplyVector(normals[i]).normalized;
                Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(n, a);
                Vector3 to = Bent(p);
                points[i] = to;
                Vector3 turned = Vector3.Cross(Bent(p + a * Step) - to, Bent(p + b * Step) - to);
                if (Vector3.Dot(Vector3.Cross(a, b), n) < 0f) turned = -turned;
                float long2 = turned.sqrMagnitude;   // (Vector3.normalized gives nothing for one this short)
                normals[i] = long2 > 1e-14f ? turned / Mathf.Sqrt(long2) : n;
            }
            mesh = turns[turn = (turn + 1) % turns.Length];
            if (mesh.vertexCount != points.Count) Wear();
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            skin.forceRenderingOff = true;
        }
    }
}
