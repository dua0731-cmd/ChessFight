using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 암전 (the reworked queen's E, SwordVariant.Trio) as one piece's own screen has it (2026-12-31, the user: "암전을 쓸 때
    /// 상대 화면에는 검은 화면과 암전 눈 밖에 보이지 않아야 해"): whoever is caught in the dark sees black and the eyes, nothing
    /// else, until her last cut opens the black along its line. Since the dark stands and shuts them in (the user, the same
    /// day: "암전으로 가둔 플레이어 칼을 휘두르면 상대 화면에 칼 휘두르는 게 보이게 해줘"), her eyes are where her own are, as large as she
    /// is near, and when she swings her sword its blade and the way it has come burn in the black: at its true place by her
    /// eyes, seen from this piece's own view, all of it half as large again (<see cref="Larger"/>).
    /// Caught: whoever the host has shut in, told the same way here (<see cref="SwordFightSkills.DarkTakes"/>). Only a
    /// picture: it reads the queen's state and her drawn body and sword, which every PC has already.
    /// One of these is one screen: the player's own (<see cref="SwordDarkScreen"/>), the test scene's rival view
    /// (<see cref="SwordRivalView"/>) and the film's all draw through it, so what is filmed is what is played.
    /// </summary>
    public sealed class SwordDarkView
    {
        enum Phase { None, Dark, Cut, Fade }

        /// <summary>The black is whole this long after the screen is caught (s); the cut opens it over this long; called off
        /// (she was struck), it is gone in this.</summary>
        const float CloseTime = 0.09f, CutTime = 0.34f, FadeTime = 0.12f;
        /// <summary>What her blade leaves behind it in the black goes out in this (s).</summary>
        const float TrailTime = 0.24f;
        /// <summary>She stands in the black this much larger than she is, round her own eyes: with nothing else to see, a sword
        /// as large as it is was a small stroke.</summary>
        public const float Larger = 1.5f;
        /// <summary>The eyes over the floor (m): where her own will be.</summary>
        public const float EyeHeight = 1.3f;

        static readonly int CloseId = Shader.PropertyToID("_Close"), OpenId = Shader.PropertyToID("_Open"), FierceId = Shader.PropertyToID("_Fierce"),
            LungeId = Shader.PropertyToID("_Lunge"), FadeId = Shader.PropertyToID("_Fade"), EyeId = Shader.PropertyToID("_Eye"),
            LookId = Shader.PropertyToID("_Look"), SlashId = Shader.PropertyToID("_Slash"), ClockId = Shader.PropertyToID("_Clock");

        /// <summary>Her blade at one frame, from her head: where it was, and how hard it was swung (0..1).</summary>
        struct Blade { public float at, swung; public Vector3 root, tip; }

        Phase phase;
        RagdollPawn who;
        SwordFightSkills by;
        float since, dark, after, clock, angle;
        float stand;          // s since she came out of the eyes (below 0: not yet)
        float near, fierce, lit;
        Vector2 eye;          // half screen heights from the middle
        Vector2 cutEye;       // where the eyes were as she cut, and how large
        float cutSize, drawnSize;
        Vector2 drawnAt;
        readonly List<Blade> blades = new List<Blade>();
        Vector3 headAt, camAt, camRight, camUp, camOn;
        float camTan = 0.577f;
        Material material;
        bool looked;

        /// <summary>This screen is not the world's now: draw it.</summary>
        public bool On => phase != Phase.None;
        /// <summary>Black all over, the eyes apart (for the film's check).</summary>
        public bool Closed => phase == Phase.Dark && since >= CloseTime;

        /// <summary>Her blade is seen in the black now (for the film's check).</summary>
        public bool Swung => phase == Phase.Dark && blades.Count > 0 && lit > 0.05f;

        public void Reset() { phase = Phase.None; by = null; who = null; blades.Clear(); }

        public void Destroy()
        {
            Reset();
            if (material != null) Object.Destroy(material);
            material = null;
            looked = false;
        }

        /// <summary>The piece's skills if it is standing in the match, else null.</summary>
        static SwordFightSkills Living(RagdollPawn pawn)
        {
            if (pawn == null) return null;
            foreach (var s in SwordFightSkills.All)
                if (s != null && s.Pawn == pawn) return s.Fighter != null && s.Fighter.Alive ? s : null;
            return null;
        }

        /// <summary>The queen whose dark has this piece in it now, or null. (<paramref name="had"/>: the one that had it the
        /// frame before; it is let go a little past the edge.)</summary>
        public static SwordFightSkills Catching(RagdollPawn viewer, SwordFightSkills had = null)
        {
            SwordFightSkills me = null;
            foreach (var s in SwordFightSkills.All)
            {
                if (s == null || !s.DarkUp || viewer == null || s.Pawn == null || s.Pawn == viewer || s.Fighter == null || !s.Fighter.Alive) continue;
                if (me == null && (me = Living(viewer)) == null) return null;
                if (s.DarkTakes(me, s == had)) return s;
            }
            return null;
        }

        /// <summary>Every frame: this piece's screen, seen through this camera.</summary>
        public void Step(RagdollPawn viewer, Camera cam, float dt)
        {
            if (viewer == null || cam == null || Living(viewer) == null) { Reset(); return; }
            if (viewer != who) { Reset(); who = viewer; }
            clock += dt;
            if (phase == Phase.Dark)
            {
                since += dt;
                if (by != null && Catching(viewer, by) == by) Told();
                else
                {
                    after = 0f;
                    phase = by != null && by.EdgeStage == SfEdge.Recovery ? Phase.Cut : Phase.Fade;
                    if (phase == Phase.Cut)
                    {
                        // Down across the picture, the way she sends whoever she cuts.
                        dark = SwordFightSkills.Third.darkWarn;
                        cutEye = drawnAt;
                        cutSize = drawnSize;
                        bool right = Vector3.Dot(by.EdgeOut, cam.transform.right) >= 0f;
                        angle = right ? -0.46f : Mathf.PI + 0.46f;
                    }
                }
            }
            else if (phase != Phase.None)
            {
                after += dt;
                if (after >= (phase == Phase.Cut ? CutTime : FadeTime)) phase = Phase.None;
            }
            if (phase != Phase.Dark)
            {
                var queen = Catching(viewer);
                if (queen != null)
                {
                    by = queen;
                    phase = Phase.Dark;
                    since = 0f;
                    fierce = 0f;
                    blades.Clear();
                    Told();
                    clock = queen.EdgeAt.x * 3.1f + queen.EdgeAt.z * 1.7f;   // (its noise: another each time)
                }
            }
            var c = cam.transform;
            camAt = c.position;
            camRight = c.right;
            camUp = c.up;
            camOn = c.forward;
            camTan = Mathf.Tan(Mathf.Clamp(cam.fieldOfView, 20f, 130f) * 0.5f * Mathf.Deg2Rad);
            if (phase != Phase.Dark) return;
            var head = by.Pawn.bodies[(int)BodyId.Head].transform.position;
            headAt = stand < 0f ? by.EdgeLand + Vector3.up * EyeHeight : head;
            Vector2 seen = Place(cam, headAt);
            // (She steps out of the eyes' own spot: no jump, and no jitter of a body online.)
            eye = since <= dt || stand < 0f ? seen : Vector2.Lerp(eye, seen, 1f - Mathf.Exp(-18f * dt));
            float off = Vector3.Dot(headAt - camAt, camOn);
            near = 0.8f * Larger / (Mathf.Max(0.6f, off > 0.6f ? off : (headAt - camAt).magnitude) * camTan);
            StepBlade(head, dt);
        }

        /// <summary>Her clock: the half second before she is there, then how long she has stood in it.</summary>
        void Told()
        {
            stand = by.DarkOn ? by.EdgeTime : -1f;
            dark = by.DarkOn ? SwordFightSkills.Third.darkWarn : by.EdgeTime;
        }

        /// <summary>Her sword this frame, kept while what it leaves behind burns.</summary>
        void StepBlade(Vector3 head, float dt)
        {
            for (int i = blades.Count - 1; i >= 0; i--) if (clock - blades[i].at > TrailTime) blades.RemoveAt(i);
            var f = by.Fighter;
            bool cuts = stand >= 0f && f != null && f.Cutting && f.WeaponVisible && f.SwordTransform != null && by.Pawn.State == PawnState.Active;
            lit = Mathf.MoveTowards(lit, cuts ? 1f : 0f, dt / (cuts ? 0.05f : 0.16f));
            fierce = Mathf.MoveTowards(fierce, cuts ? 1f : 0f, dt / (cuts ? 0.08f : 0.35f));
            if (!cuts && lit <= 0f) return;
            if (f == null || f.SwordTransform == null) return;
            var sword = f.SwordTransform;
            var now = new Blade { at = clock, root = sword.position + sword.forward * 0.05f - head, tip = f.DrawnTip - head };
            if (blades.Count > 0 && dt > 1e-5f)
            {
                var last = blades[blades.Count - 1];
                // (A body turning on its feet turns its sword as well: that alone is no swing, but the tip hardly moves with it.)
                float speed = Vector3.Distance(now.tip, last.tip) / Mathf.Max(1e-4f, now.at - last.at);
                now.swung = cuts ? Mathf.Clamp01((speed - 2.5f) / 6f) : 0f;
            }
            blades.Add(now);
        }

        /// <summary>A place by its way from her head, in the picture (half screen heights from the middle), drawn at the eyes:
        /// they are kept in the picture where she is not.</summary>
        Vector2 Seen(Vector3 fromHead)
        {
            Vector3 v = headAt - camAt;
            float x = Vector3.Dot(v, camRight), y = Vector3.Dot(v, camUp), z = Vector3.Dot(v, camOn);
            float ox = Vector3.Dot(fromHead, camRight), oy = Vector3.Dot(fromHead, camUp), oz = Vector3.Dot(fromHead, camOn);
            if (z <= 0.6f)
            {
                float far = Mathf.Max(1.5f, v.magnitude) * camTan;   // behind the view: as if across from it
                return drawnAt + new Vector2(ox, oy) * (Larger / far);
            }
            float deep = Mathf.Max(0.5f, z + oz);
            return drawnAt + new Vector2((x + ox) / deep - x / z, (y + oy) / deep - y / z) * (Larger / camTan);
        }

        /// <summary>Where a point is in the picture, kept inside it (behind the view: at the side it is on).</summary>
        static Vector2 Place(Camera cam, Vector3 world)
        {
            float aspect = Mathf.Max(0.2f, cam.aspect);
            Vector3 v = cam.WorldToViewportPoint(world);
            Vector2 p = v.z > 0.2f ? new Vector2((v.x * 2f - 1f) * aspect, v.y * 2f - 1f)
                : new Vector2(Vector3.Dot(world - cam.transform.position, cam.transform.right) >= 0f ? 9f : -9f, 0f);
            float wide = Mathf.Max(0f, aspect - 0.62f);
            return new Vector2(Mathf.Clamp(p.x, -wide, wide), Mathf.Clamp(p.y, -0.5f, 0.55f));
        }

        static float Smooth(float from, float to, float x)
        {
            float k = Mathf.Clamp01((x - from) / Mathf.Max(1e-4f, to - from));
            return k * k * (3f - 2f * k);
        }

        Material Look()
        {
            if (material != null || looked) return material;
            looked = true;
            var shader = Shader.Find("ChessFight/Sword Dark Screen");
            if (shader == null) shader = Resources.Load<Shader>("SwordFightSkillFx/SwordDarkScreen");
            if (shader == null || !shader.isSupported) return null;
            return material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Sword dark screen" };
        }

        /// <summary>This screen now, drawn into <paramref name="into"/> (colour and alpha over the world's picture). False if
        /// it cannot be (its shader is missing): plain black then.</summary>
        public bool Render(RenderTexture into)
        {
            var m = Look();
            if (m == null || into == null) return false;
            float warn = Mathf.Max(0.05f, SwordFightSkills.Third.darkWarn), k = Mathf.Clamp01(dark / warn);
            float open = Smooth(0.17f, 0.44f, k), narrow = Smooth(0.46f, 0.82f, k), rush = Mathf.Clamp01((k - 0.85f) / 0.15f);
            float lunge = rush * rush, aspect = into.width / (float)Mathf.Max(1, into.height);
            float size = 0.46f + 0.10f * Smooth(0.2f, 0.85f, k);
            if (stand >= 0f)
            {
                // There: they fall back into her own face, as large as she is near, wide until she swings; now and then they shut.
                float back = Smooth(0f, 0.3f, stand);
                lunge = 1f - back;
                size = Mathf.Lerp(size, Mathf.Clamp(near, 0.2f, 0.75f), back);
                narrow = Mathf.Lerp(1f, 0.35f + 0.65f * fierce, back);
                float blink = Mathf.Repeat(stand + 0.55f, 1.35f) - 1.2f;
                if (blink > 0f && fierce < 0.05f) open *= 1f - Mathf.Sin(blink / 0.15f * Mathf.PI) * 0.94f;
            }
            // Coming on: larger, and in from wherever they are toward the middle of the view.
            size += 0.85f * lunge;
            Vector2 at = Vector2.Lerp(eye, eye * 0.3f, lunge);
            if (phase == Phase.Cut)
            {
                at = cutEye;
                size = cutSize * (1f + 1.2f * Mathf.Clamp01(after / 0.12f));
            }
            else if (phase == Phase.Dark) { drawnAt = at; drawnSize = size; }
            else { at = drawnAt; size = drawnSize; }
            float flash = Game.GameSettings.FlashScale;
            m.SetFloat(CloseId, phase == Phase.Dark ? Mathf.Clamp01(since / CloseTime) : 1f);
            m.SetFloat(OpenId, open);
            m.SetFloat(FierceId, narrow);
            m.SetFloat(LungeId, phase == Phase.Dark ? lunge : 1f);
            m.SetFloat(FadeId, phase == Phase.Fade ? 1f - Mathf.Clamp01(after / FadeTime) : 1f);
            m.SetVector(EyeId, new Vector4(at.x, at.y, size, aspect));
            m.SetVector(LookId, new Vector4(Mathf.Clamp(-at.x * 0.03f, -0.035f, 0.035f), Mathf.Clamp(-at.y * 0.03f, -0.02f, 0.02f), 0f, 0f));
            m.SetVector(SlashId, new Vector4(phase == Phase.Cut ? Mathf.Clamp(after / CutTime, 0.02f, 1f) : 0f, angle, Mathf.Lerp(0.45f, 1f, flash), 0f));
            m.SetFloat(ClockId, clock);
            var was = RenderTexture.active;
            Graphics.Blit(Texture2D.blackTexture, into, m, 0);
            if (phase == Phase.Dark) DrawBlade(into, m, aspect, Mathf.Lerp(0.55f, 1f, flash));
            RenderTexture.active = was;
            return true;
        }

        /// <summary>A place of her swing in the picture: the blade's root and tip, how old (0..1), how hard.</summary>
        struct Way { public Vector2 root, tip; public float old, hard; }
        readonly List<Way> ways = new List<Way>();

        /// <summary>Her sword over the black (light only: what the black hides stays hidden): the way it has come as a sheet of
        /// embers, the line its point has drawn (a cut that comes straight at the view shows no sheet), then the blade itself.
        /// The shader's second pass; x along the blade or how old, y across or how old, z which.</summary>
        void DrawBlade(RenderTexture into, Material m, float aspect, float strength)
        {
            int n = blades.Count;
            if (n == 0 || m.passCount < 2 || !m.SetPass(1)) return;
            RenderTexture.active = into;
            GL.PushMatrix();
            GL.LoadOrtho();
            GL.Begin(GL.QUADS);
            void Point(Vector2 p, float along, float across, float kind)
            {
                GL.MultiTexCoord3(0, along, across, kind);
                GL.Vertex3((p.x / aspect + 1f) * 0.5f, (p.y + 1f) * 0.5f, 0f);
            }
            ways.Clear();
            for (int i = 1; i < n; i++)
            {
                Blade a = blades[i - 1], b = blades[i];
                Vector3 da = a.tip - a.root, db = b.tip - b.root;
                int cuts = Mathf.Clamp(Mathf.CeilToInt(Vector3.Angle(da, db) / 4f), 1, 16);
                for (int j = i == 1 ? 0 : 1; j <= cuts; j++)
                {
                    float u = j / (float)cuts;
                    Vector3 root = Vector3.Lerp(a.root, b.root, u);
                    ways.Add(new Way
                    {
                        root = Seen(root), tip = Seen(root + Vector3.Slerp(da, db, u)),
                        old = Mathf.Clamp01((clock - Mathf.Lerp(a.at, b.at, u)) / TrailTime), hard = Mathf.Lerp(a.swung, b.swung, u) * strength,
                    });
                }
            }
            float line = Mathf.Clamp(0.20f * near, 0.03f, 0.15f);
            Vector2 lastSide = Vector2.zero;
            for (int i = 0; i < ways.Count; i++)
            {
                Way b = ways[i];
                Vector2 go = ways[Mathf.Min(i + 1, ways.Count - 1)].tip - ways[Mathf.Max(0, i - 1)].tip;
                Vector2 across = go.sqrMagnitude > 1e-8f ? new Vector2(-go.y, go.x).normalized : lastSide;
                if (Vector2.Dot(across, lastSide) < 0f && lastSide != Vector2.zero) across = -across;   // (it doubles back: no twist)
                if (i > 0)
                {
                    Way a = ways[i - 1];
                    if (a.hard > 0f || b.hard > 0f)
                    {
                        Color ca = new Color(1f, 1f, 1f, a.hard), cb = new Color(1f, 1f, 1f, b.hard);
                        GL.Color(ca);
                        Point(a.root, 0f, a.old, 0f);
                        Point(a.tip, 1f, a.old, 0f);
                        GL.Color(cb);
                        Point(b.tip, 1f, b.old, 0f);
                        Point(b.root, 0f, b.old, 0f);
                        float wa = line * (1f - 0.7f * a.old), wb = line * (1f - 0.7f * b.old);
                        GL.Color(ca);
                        Point(a.tip - lastSide * wa, a.old, -1f, 2f);
                        Point(a.tip + lastSide * wa, a.old, 1f, 2f);
                        GL.Color(cb);
                        Point(b.tip + across * wb, b.old, 1f, 2f);
                        Point(b.tip - across * wb, b.old, -1f, 2f);
                    }
                }
                lastSide = across;
            }
            if (lit > 0.01f)
            {
                var now = blades[n - 1];
                Vector2 root = Seen(now.root), tip = Seen(now.tip), way = tip - root;
                float len = way.magnitude;
                if (len > 1e-3f)
                {
                    way /= len;
                    float wide = Mathf.Clamp(0.30f * near, 0.05f, 0.2f);
                    Vector2 side = new Vector2(-way.y, way.x) * wide;
                    root -= way * wide * 0.4f;
                    tip += way * wide * 0.4f;
                    GL.Color(new Color(1f, 1f, 1f, lit * strength));
                    Point(root - side, 0f, -1f, 1f);
                    Point(tip - side, 1f, -1f, 1f);
                    Point(tip + side, 1f, 1f, 1f);
                    Point(root + side, 0f, 1f, 1f);
                }
            }
            GL.End();
            GL.PopMatrix();
        }

        /// <summary>Its shader drawn once, off the screen (SwordFightPrewarm: no freeze at the first dark of a match).</summary>
        public void Warm()
        {
            var rt = RenderTexture.GetTemporary(32, 18, 0, RenderTextureFormat.ARGB32);
            Render(rt);
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    /// <summary>The player's own screen in 암전: <see cref="SwordDarkView"/> over everything the match draws, its HUD too, but
    /// under the pause menu (its depth is -100). Made by <see cref="SwordFightSkillFx"/> beside itself the first time it is
    /// needed, and off - no cost at all - while the screen is the world's.</summary>
    public sealed class SwordDarkScreen : MonoBehaviour
    {
        const int Depth = -50, MostHigh = 1080;

        readonly SwordDarkView view = new SwordDarkView();
        RenderTexture picture;
        bool drawn;

        public bool On => view.On;
        /// <summary>What lies over the player's screen now (null: nothing).</summary>
        public RenderTexture Picture => view.On && drawn ? picture : null;

        /// <summary>Every frame, after the view camera is where it stays: is this player's screen dark, and what is on it.</summary>
        public void Step(RagdollPawn viewer, Camera cam, float dt)
        {
            view.Step(viewer, cam, dt);
            if (enabled != view.On) enabled = view.On;
            if (!view.On) return;
            int h = Mathf.Clamp(Screen.height, 2, MostHigh), w = Mathf.Max(2, Mathf.RoundToInt(h * (float)Screen.width / Mathf.Max(1, Screen.height)));
            if (picture == null || picture.width != w || picture.height != h)
            {
                Drop();
                picture = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "Sword dark screen", hideFlags = HideFlags.HideAndDontSave };
            }
            drawn = view.Render(picture);
        }

        public void Warm() { view.Warm(); enabled = view.On; }

        void OnGUI()
        {
            // (The depth first, on every event: the order of the frame's drawing is taken from it.)
            GUI.depth = Depth;
            if (!view.On || Event.current.type != EventType.Repaint) return;
            var all = new Rect(0f, 0f, Screen.width, Screen.height);
            if (drawn && picture != null) { GUI.DrawTexture(all, picture, ScaleMode.StretchToFill, true); return; }
            GUI.color = Color.black;
            GUI.DrawTexture(all, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Drop()
        {
            if (picture == null) return;
            picture.Release();
            Destroy(picture);
            picture = null;
        }

        void OnDestroy()
        {
            view.Destroy();
            Drop();
        }
    }
}
