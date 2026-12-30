using UnityEngine;
#if CF_URP
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1259 (dy, 2026-12-31: "화면에 이제 막 빨라지는 이펙트 뜨면서 묵직하게 빠르게"): the rush of a late one over its own player's screen. Lines as in a
    /// comic shoot in from the edges to the point it runs at, flickering, longer and more of them the faster it goes; streaks of air fly
    /// past; the edges darken and the lens bends. Drawn under everything the HUD writes. Asked for every frame (Blow); not asked, it dies
    /// down.
    /// </summary>
    public sealed class SeventhRushLines : MonoBehaviour
    {
        struct Line { public float angle, wide, inner, age, life, bright; public bool gold; }
        struct Streak { public float angle, age, life, from, thick, bright; public bool gold; }

        const int MostLines = 64, MostStreaks = 34;

        static SeventhRushLines shown;
        readonly Line[] lines = new Line[MostLines];
        readonly Streak[] streaks = new Streak[MostStreaks];
        Material paint;
        float power, asked, burst;
        int askedAt;
        Vector2 centre;              // off the middle of the screen, in halves of it
        Vector3 going;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => shown = null;

        /// <summary>This frame the wind blows so hard (0..1) on this screen, for one going that way.</summary>
        public static void Blow(float hard, Vector3 way)
        {
            if (shown == null)
            {
                if (hard <= 0.02f) return;
                var go = new GameObject("Seventh rank's rush");
                DontDestroyOnLoad(go);
                shown = go.AddComponent<SeventhRushLines>();
            }
            shown.asked = Mathf.Clamp01(hard);
            shown.askedAt = Time.frameCount;
            shown.going = way;
            shown.enabled = true;
        }

        /// <summary>All of it at once for a moment: it begins.</summary>
        public static void Burst(Vector3 way)
        {
            Blow(1f, way);
            if (shown != null) shown.burst = 1f;
        }

        void Update()
        {
            float dt = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            burst = Mathf.MoveTowards(burst, 0f, dt / 0.9f);
            float want = Mathf.Max(Time.frameCount - askedAt <= 1 ? asked : 0f, Mathf.Clamp01(burst * 1.6f));
            power = Mathf.Lerp(power, want, 1f - Mathf.Exp((want > power ? -10f : -5f) * dt));
            if (power < 0.01f && want <= 0f) { power = 0f; Lens(); enabled = false; return; }
            Lens();

            // They come from where it runs to.
            var cam = Camera.main;
            Vector2 to = Vector2.zero;
            if (cam != null && going.sqrMagnitude > 0.01f)
            {
                Vector3 v = cam.transform.InverseTransformDirection(going.normalized);
                if (v.z > 0.15f) to = new Vector2(Mathf.Clamp(v.x / v.z * 0.5f, -0.4f, 0.4f), Mathf.Clamp(-v.y / v.z * 0.5f, -0.25f, 0.25f));
            }
            centre = Vector2.Lerp(centre, to, 1f - Mathf.Exp(-5f * dt));

            int alive = Mathf.RoundToInt(MostLines * Mathf.Clamp01(0.15f + 0.85f * power));
            for (int i = 0; i < MostLines; i++)
            {
                var l = lines[i];
                l.age += dt;
                if (l.age >= l.life)
                {
                    if (i >= alive) { l.life = 0f; lines[i] = l; continue; }
                    // (evenly round the edge, a little shaken, so that there are no holes)
                    l.angle = (i * 0.618034f % 1f + Random.Range(-0.012f, 0.012f)) * Mathf.PI * 2f;
                    l.wide = Random.Range(0.0035f, 0.0125f) * (Random.value < 0.16f ? 1.9f : 1f);
                    l.inner = Mathf.Lerp(0.97f, 0.6f, power) + Random.Range(-0.06f, 0.16f);
                    l.life = Random.Range(0.05f, 0.12f);
                    l.age = 0f;
                    l.bright = Random.Range(0.4f, 1f);
                    l.gold = Random.value < 0.3f;
                }
                lines[i] = l;
            }
            alive = Mathf.RoundToInt(MostStreaks * power);
            for (int i = 0; i < MostStreaks; i++)
            {
                var s = streaks[i];
                s.age += dt;
                if (s.age >= s.life)
                {
                    if (i >= alive) { s.life = 0f; streaks[i] = s; continue; }
                    s.angle = Random.value * Mathf.PI * 2f;
                    s.life = Mathf.Lerp(0.3f, 0.16f, power) * Random.Range(0.75f, 1.3f);
                    s.age = 0f;
                    s.from = 0.4f + Random.value * 0.3f;
                    s.thick = Random.Range(0.6f, 1.5f);
                    s.bright = Random.Range(0.45f, 1f);
                    s.gold = Random.value < 0.35f;
                }
                streaks[i] = s;
            }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || power <= 0.01f) return;
            GUI.depth = 80;
            if (paint == null) paint = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
            float w = Screen.width, h = Screen.height, px = h / 720f;
            float soft = ChessFight.Game.GameSettings.ReduceFlash ? 0.5f : 1f;
            Vector2 mid = new Vector2(w * 0.5f * (1f + centre.x), h * 0.5f * (1f + centre.y));
            GL.PushMatrix();
            paint.SetPass(0);
            GL.LoadPixelMatrix(0f, w, h, 0f);
            GL.Begin(GL.TRIANGLES);

            // The edges close in.
            const int Round = 40;
            float dark = 0.46f * power * soft;
            Color none = new Color(0.03f, 0.015f, 0f, 0f), edge = new Color(0.03f, 0.015f, 0f, dark);
            for (int i = 0; i < Round; i++)
            {
                float a = i * Mathf.PI * 2f / Round, b = (i + 1) * Mathf.PI * 2f / Round;
                Vector2 da = new Vector2(Mathf.Cos(a) * w, Mathf.Sin(a) * h) * 0.5f, db = new Vector2(Mathf.Cos(b) * w, Mathf.Sin(b) * h) * 0.5f, c = new Vector2(w, h) * 0.5f;
                Quad(c + da * 0.8f, c + db * 0.8f, c + db * 1.5f, c + da * 1.5f, none, edge);
            }

            // The lines: broad at the edge, a point where they end.
            foreach (var l in lines)
            {
                if (l.life <= 0f || l.age >= l.life) continue;
                float at = Edge(l.angle, mid, w, h), a = l.bright * soft * Mathf.Clamp01(power * 1.5f);
                float tip = l.inner + 0.05f * (l.age / l.life);
                Vector2 way = new Vector2(Mathf.Cos(l.angle), Mathf.Sin(l.angle)), side = new Vector2(-way.y, way.x);
                float half = Mathf.Lerp(0.6f, 1f, power) * l.wide * at;
                // (a dark one under a light one: seen over marble as well as over night)
                Wedge(mid + way * (at * (tip - 0.02f)), mid + way * (at * 1.04f), side * (half * 1.9f), new Color(0.09f, 0.045f, 0.015f, 0.34f * a));
                Wedge(mid + way * (at * tip), mid + way * (at * 1.04f), side * half, l.gold ? new Color(1f, 0.83f, 0.38f, 0.92f * a) : new Color(1f, 0.99f, 0.95f, 0.88f * a));
            }

            // Air flying past, faster and faster.
            foreach (var s in streaks)
            {
                if (s.life <= 0f || s.age >= s.life) continue;
                float t = s.age / s.life, at = Edge(s.angle, mid, w, h);
                float head = Mathf.Lerp(s.from, 1.3f, t * t), tail = Mathf.Lerp(s.from, head, 0.35f + 0.25f * t);
                Vector2 way = new Vector2(Mathf.Cos(s.angle), Mathf.Sin(s.angle)), side = new Vector2(-way.y, way.x) * (s.thick * (0.7f + 1.5f * head) * px);
                Vector2 p1 = mid + way * (at * tail), p2 = mid + way * (at * head), thick = Vector2.Lerp(p1, p2, 0.7f);
                float a = s.bright * soft * Mathf.Clamp01(power * 1.3f) * Mathf.Clamp01(t * 4f);
                var c = s.gold ? new Color(1f, 0.84f, 0.42f, 0.75f * a) : new Color(1f, 0.99f, 0.95f, 0.75f * a);
                Wedge(p1, thick, side, c);
                Wedge(p2, thick, side, c);
            }
            GL.End();
            GL.PopMatrix();
        }

        /// <summary>From a point on the screen that way to the screen's edge.</summary>
        static float Edge(float angle, Vector2 from, float w, float h)
        {
            float x = Mathf.Cos(angle), y = Mathf.Sin(angle);
            float a = Mathf.Abs(x) < 1e-4f ? float.MaxValue : ((x > 0f ? w : 0f) - from.x) / x, b = Mathf.Abs(y) < 1e-4f ? float.MaxValue : ((y > 0f ? h : 0f) - from.y) / y;
            return Mathf.Min(a, b);
        }

        /// <summary>A point that grows into a broad end.</summary>
        static void Wedge(Vector2 point, Vector2 end, Vector2 across, Color c)
        {
            GL.Color(new Color(c.r, c.g, c.b, 0.1f * c.a));
            GL.Vertex3(point.x, point.y, 0f);
            GL.Color(c);
            GL.Vertex3(end.x + across.x, end.y + across.y, 0f);
            GL.Vertex3(end.x - across.x, end.y - across.y, 0f);
        }

        static void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color inside, Color outside)
        {
            GL.Color(inside); GL.Vertex3(a.x, a.y, 0f); GL.Vertex3(b.x, b.y, 0f);
            GL.Color(outside); GL.Vertex3(c.x, c.y, 0f);
            GL.Color(inside); GL.Vertex3(a.x, a.y, 0f);
            GL.Color(outside); GL.Vertex3(c.x, c.y, 0f); GL.Vertex3(d.x, d.y, 0f);
        }

#if CF_URP
        // The lens bends and its colours part at the edges (where the graphics grade draws such things at all).
        Volume volume;
        VolumeProfile profile;
        LensDistortion bend;
        ChromaticAberration parts;

        void Lens()
        {
            if (volume == null)
            {
                if (power <= 0.01f) return;
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.hideFlags = HideFlags.HideAndDontSave;
                bend = profile.Add<LensDistortion>(false);
                bend.intensity.overrideState = bend.scale.overrideState = true;
                parts = profile.Add<ChromaticAberration>(false);
                parts.intensity.overrideState = true;
                volume = gameObject.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 130f;
                volume.sharedProfile = profile;
            }
            float k = power * (ChessFight.Game.GameSettings.ReduceFlash ? 0.5f : 1f);
            volume.enabled = k > 0.01f;
            volume.weight = 1f;
            bend.intensity.value = -0.26f * k;
            bend.scale.value = 1f + 0.05f * k;
            parts.intensity.value = 0.2f * k;
        }
#else
        void Lens() { }
#endif

        void OnDestroy()
        {
            if (paint != null) Destroy(paint);
#if CF_URP
            if (profile != null) Destroy(profile);
#endif
        }
    }
}
