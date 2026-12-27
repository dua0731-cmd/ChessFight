using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Pawn Rush's first fun test (12-05, builder 4; knobs in PawnRushFunHud.cs): this PC's screen parts, on the course's
    /// object (PawnRushCourseSkills.Awake adds it). Each PC alike, from what it already has - nothing new on the wire:
    ///
    ///   the arrow   핀! (175) or 행차 (165) in its prep and aimed at the player here (RagdollPawn.FunAimedAt, the synced plan
    ///               state): a red arrow at the screen's edge toward the caster (over its head, pointing down at it, while it
    ///               is on screen), the skill's name beside it, two short ticks as it starts; IncomingLinger after the prep.
    ///               With IncomingCarpetRoll it stays while 행차's carpet still rolls toward the player (S4Carpet count 0, the
    ///               moment every PC gets).
    ///   "?"         SkillFail (the "nothing to go for" press the host sends everyone) of a piece holding a targeted skill
    ///               (PawnRushFunHud.TargetedOf): "?" over its head, one at a time.
    ///   "쿵!"       S4Say with this test's own count (PawnRushFunHud.SayThud), raised by the rook's 단단한 몸.
    /// </summary>
    public sealed class PawnRushFunHudView : MonoBehaviour
    {
        sealed class Threat
        {
            public RagdollPawn by;
            public int id;
            public float since, until, metres;
            public bool seen;
        }

        sealed class Roll
        {
            public RagdollPawn by;
            public Vector3 from, dir;
            public float speed, length, wide, age;
            public CarpetPath4 path;   // R1208
        }

        PawnRushSkillFx fx;
        Func<RagdollPawn> viewer;
        PawnRushSkillParams skills;
        Texture2D arrow;
        readonly List<Threat> threats = new List<Threat>();
        readonly List<Roll> rolls = new List<Roll>();
        readonly Dictionary<RagdollPawn, float> asked = new Dictionary<RagdollPawn, float>();

        /// <summary>The course's effects, the player at this PC and the round's numbers.</summary>
        public void Setup(PawnRushSkillFx effects, Func<RagdollPawn> player, PawnRushSkillParams numbers)
        {
            fx = effects;
            viewer = player;
            skills = numbers;
        }

        void OnEnable() => RagdollPawn.SkillFx += OnFx;

        void OnDisable()
        {
            RagdollPawn.SkillFx -= OnFx;
            threats.Clear();
            rolls.Clear();
            asked.Clear();
        }

        void OnDestroy()
        {
            if (arrow != null) Destroy(arrow);
            arrow = null;
        }

        // ---------------------------------------------------------------- the moments

        void OnFx(SkillFxEvent e)
        {
            if (!PawnRushFunHud.Round) return;
            switch (e.kind)
            {
                case SkillFxKind.SkillFail:
                    Ask(e.by);
                    break;
                case SkillFxKind.S4Say:
                {
                    string word = PawnRushFunHud.Say(e.count);
                    if (word != null && fx != null) fx.FunSay(e.target != null ? e.target : e.by, word, 1.1f);
                    break;
                }
                case SkillFxKind.S4Carpet:
                    // count 0: the carpet sets off (at: where, dir: its way, size: its speed, normal: its length and width).
                    if (e.count == 0 && e.by != null && PawnRushFunHud.IncomingOn && PawnRushFunHud.IncomingCarpetRoll)
                        rolls.Add(new Roll
                        {
                            by = e.by, from = e.at, dir = Flat(e.dir).normalized, speed = Mathf.Max(1f, e.size),
                            length = e.normal.x > 0.1f ? e.normal.x : 20f, wide = e.normal.y > 0.1f ? e.normal.y : 3f,
                            path = CarpetPath4.Lay(e.at, e.dir, e.normal.x > 0.1f ? e.normal.x : 20f, e.normal.y > 0.1f ? e.normal.y : 3f),
                        });
                    break;
            }
        }

        void Ask(RagdollPawn by)
        {
            if (!PawnRushFunHud.QuestionOn || by == null || fx == null) return;
            int id = PawnRushFunHud.TargetedOf(by);
            if (id == 0) return;
            float now = Time.time, life = Mathf.Max(0.3f, PawnRushFunHud.QuestionSeconds);
            if (asked.TryGetValue(by, out float until) && now < until) return;   // one at a time
            asked[by] = now + life;
            fx.FunSay(by, "?", life);
            PawnRushFunHud.RaiseAsked(by, id);
        }

        // ---------------------------------------------------------------- the arrow: who aims at the player here

        void Update()
        {
            float now = Time.time;
            var me = viewer != null ? viewer() : null;
            if (!PawnRushFunHud.IncomingOn || me == null || skills == null)
            {
                threats.Clear();
                rolls.Clear();
                return;
            }
            foreach (var p in RagdollPawn.All)
            {
                if (p == null || p == me) continue;
                int id = p.FunAimedAt(me, skills, out float metres);
                if (id != 0) Warn(p, id, metres, now);
            }
            for (int i = rolls.Count - 1; i >= 0; i--)
            {
                var r = rolls[i];
                r.age += Time.deltaTime;
                float front = r.speed * r.age;
                if (r.by == null || front > r.length + 0.5f)
                {
                    rolls.RemoveAt(i);
                    continue;
                }
                if (!r.by.FunEnemyOf(me)) continue;
                Vector3 d = me.Hips.position - r.from;
                float on = Vector3.Dot(Flat(d), r.dir);
                if (on < front - 0.6f || on > r.length + 0.5f) continue;
                // (R1208: from the carpet's height there, up or down a stair with it, not from where it set off.)
                if (Mathf.Abs(me.Hips.position.y - r.path.HeightUnder(me.Hips.position, out _, out _)) > 1.6f) continue;
                if ((Flat(d) - r.dir * on).magnitude > r.wide * 0.5f + 0.45f + Mathf.Max(0f, PawnRushFunHud.IncomingMargin)) continue;
                Warn(r.by, PawnRushSkillIds.Procession, on - front, now);
            }
            for (int i = threats.Count - 1; i >= 0; i--)
                if (threats[i].by == null || now > threats[i].until) threats.RemoveAt(i);
        }

        void Warn(RagdollPawn by, int id, float metres, float now)
        {
            float linger = Mathf.Max(0f, PawnRushFunHud.IncomingLinger);
            foreach (var t in threats)
            {
                if (t.by != by) continue;
                t.id = id;
                t.metres = metres;
                t.until = now + linger;
                return;
            }
            threats.Add(new Threat { by = by, id = id, metres = metres, since = now, until = now + linger });
            if (fx != null) fx.FunTick(PawnRushFunHud.IncomingTickLevel);
            var me = viewer != null ? viewer() : null;
            PawnRushFunHud.RaiseWarned(me, by, id, metres);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ---------------------------------------------------------------- drawing

        void OnGUI()
        {
            if (threats.Count == 0 || Event.current == null || Event.current.type != EventType.Repaint) return;
            if (LoadingScreenView.Showing || SettingsWindow.IsOpen) return;
            var cam = fx != null ? fx.ViewCamera : Camera.main;
            if (cam == null) return;
            EnsureArrow();
            float now = Time.time;
            foreach (var t in threats)
                if (t.by != null) DrawArrow(cam, t, now);
            GUI.color = Color.white;
        }

        void DrawArrow(Camera cam, Threat t, float now)
        {
            float s = HudGlass.Scale;
            Vector3 world = t.by.Hips.position + Vector3.up * 1.1f;
            Vector3 sp = cam.WorldToScreenPoint(world);
            var c = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            var p = new Vector2(sp.x, Screen.height - sp.y);
            bool behind = sp.z < 0f;
            if (behind) p = c - (p - c);
            // The edges kept: the sides 60, the top 70, the bottom 150 (above the skill bar, under the tease's bottom line).
            float left = 60f * s, right = Screen.width - 60f * s, top = 70f * s, bottom = Screen.height - 150f * s;
            bool onScreen = !behind && p.x > left && p.x < right && p.y > top && p.y < bottom;
            float size = 44f * s;
            float age = now - t.since;
            float pop = Mathf.Clamp01(age / 0.12f);
            size *= 1f + 0.35f * (1f - pop);
            float alpha = (0.78f + 0.22f * Mathf.Sin(age * 16f)) * Mathf.Clamp01((t.until - now) / 0.15f + 0.4f);
            Vector2 at;
            float angle;
            if (onScreen)
            {
                at = p + new Vector2(0f, -size * 0.95f);   // over its head, pointing down at it
                angle = 90f;
            }
            else
            {
                Vector2 d = p - c;
                if (d.sqrMagnitude < 1f) d = Vector2.up;
                float hx = Mathf.Max(1f, (right - left) * 0.5f), hyUp = Mathf.Max(1f, c.y - top), hyDown = Mathf.Max(1f, bottom - c.y);
                float hy = d.y < 0f ? hyUp : hyDown;
                float k = Mathf.Min(hx / Mathf.Max(1e-3f, Mathf.Abs(d.x)), hy / Mathf.Max(1e-3f, Mathf.Abs(d.y)));
                at = c + d * k;
                angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            }
            var keep = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, at);
            float back = size * 1.22f;
            GUI.color = new Color(0f, 0f, 0f, 0.45f * alpha);
            GUI.DrawTexture(new Rect(at.x - back * 0.5f, at.y - back * 0.5f, back, back), arrow);
            GUI.color = new Color(1f, 0.16f, 0.12f, alpha);
            GUI.DrawTexture(new Rect(at.x - size * 0.5f, at.y - size * 0.5f, size, size), arrow);
            GUI.matrix = keep;
            GUI.color = Color.white;
            // The skill's name beside it, toward the middle of the screen.
            string name = Loc.T(PawnRushSkillBook.Name(t.id));
            if (string.IsNullOrEmpty(name)) return;
            Vector2 toward = (c - at).sqrMagnitude > 1f ? (c - at).normalized : Vector2.up;
            Vector2 label = onScreen ? at + new Vector2(0f, -size * 0.85f) : at + toward * (size * 1.05f);
            var r = new Rect(label.x - 60f * s, label.y - 11f * s, 120f * s, 22f * s);
            HudGlass.Text(r, name, HudGlass.Body, 15f * s, new Color(1f, 0.3f, 0.25f, alpha), TextAnchor.MiddleCenter, true, 2f * s);
        }

        /// <summary>A white arrowhead pointing right (+x), soft-edged, made once here (tinted when drawn).</summary>
        void EnsureArrow()
        {
            if (arrow != null) return;
            const int n = 64;
            arrow = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Pawn Rush fun test arrow", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            // The triangle (tip at x 58, the back at x 16 from y 8 to 56) and a short shaft behind it (x 4 to 18, y 25 to 39).
            Vector2 a = new Vector2(58f, 32f), b = new Vector2(16f, 8f), cc = new Vector2(16f, 56f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var q = new Vector2(x + 0.5f, y + 0.5f);
                    float inside = Mathf.Min(Edge(a, b, q), Mathf.Min(Edge(b, cc, q), Edge(cc, a, q)));
                    float shaft = Mathf.Min(Mathf.Min(q.x - 4f, 18f - q.x), Mathf.Min(q.y - 25f, 39f - q.y));
                    float v = Mathf.Clamp01(Mathf.Max(inside, shaft) + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(v * 255f));
                }
            arrow.SetPixels32(px);
            arrow.Apply(false, true);
        }

        /// <summary>Signed distance (px) of <paramref name="q"/> from the edge <paramref name="a"/> to <paramref name="b"/>: positive
        /// on the inner side of the triangle wound tip, back's low end, back's high end (as above).</summary>
        static float Edge(Vector2 a, Vector2 b, Vector2 q)
        {
            Vector2 e = b - a;
            float len = Mathf.Max(1e-4f, e.magnitude);
            return (e.y * (q.x - a.x) - e.x * (q.y - a.y)) / len;
        }
    }
}
