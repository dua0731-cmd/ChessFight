using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The skill test scene's second screen (2026-12-31, the user, of 암전: "상대 화면 시점도 보여줘"): what the enemy being tried
    /// on would see on their own PC - the match camera's view from behind that piece, and over it what a skill puts on their
    /// screen (암전: black and the eyes, <see cref="SwordDarkView"/>, the same picture a real opponent gets; every skill that lands
    /// on them: <see cref="SwordHitView"/>, 2027-01-01). Whole screen it is their screen in full: my skills in a foe's red too (R534).
    /// O goes round: a small window at the right, the whole screen, off. Without a choice made it is the small window while the
    /// reworked queen is tried, and off for the others (a second camera costs a frame's drawing again). Test scene only, alone
    /// only: online there are people there, on their own PCs.
    /// </summary>
    [DefaultExecutionOrder(220)]   // after the effects have stepped (210)
    public sealed class SwordRivalView : MonoBehaviour
    {
        public enum Size { Off, Small, Full }

        SwordFightSkillBed bed;
        Size? chosen;
        Camera cam;
        RenderTexture seen, dark;
        readonly SwordDarkView view = new SwordDarkView();
        readonly SwordHitView hit = new SwordHitView();
        SwordFightPawn rival;
        Vector3 focus, focusVelocity;
        float yaw, otherFor;
        bool cutIn, drawn;
        GUIStyle label;

        /// <summary>The piece whose screen it is now (null: none).</summary>
        public SwordFightPawn Rival => rival;
        /// <summary>Their screen: the world through their camera, and what lies over it (null while nothing does).</summary>
        public RenderTexture Seen => seen;
        public RenderTexture Over => drawn && view.On ? dark : null;
        public SwordDarkView View => view;
        public SwordHitView Hit => hit;

        /// <summary>The film's: the picture this many pixels high instead of what the window needs (0: that).</summary>
        public int PixelsHigh { get; set; }
        public Camera Eye => cam;

        public void Init(SwordFightSkillBed owner)
        {
            bed = owner;
            SwordFightSkills.Fx += OnFx;
        }

        void OnFx(SfFxEvent e)
        {
            if (cam == null || !cam.enabled || rival == null || !SwordFightSkillFx.StrikesViewer(e, rival.Pawn)) return;
            hit.Strike(e, cam, Now == Size.Full);
        }

        public Size Now
        {
            get
            {
                if (bed == null || LabNetLink.SwordOnline) return Size.Off;
                if (chosen.HasValue) return chosen.Value;
                var me = bed.Local;
                return me != null && me.Skills != null && me.Skills.QueenNew ? Size.Small : Size.Off;
            }
        }

        /// <summary>O: small, whole screen, off.</summary>
        public string Next()
        {
            if (LabNetLink.SwordOnline) return "상대가 보는 화면은 혼자 시험할 때만 켤 수 있어요";
            chosen = Now == Size.Small ? Size.Full : Now == Size.Full ? Size.Off : Size.Small;
            return chosen == Size.Small ? "상대가 보는 화면: 작은 창" : chosen == Size.Full ? "상대가 보는 화면: 전체 화면" : "상대가 보는 화면: 끔";
        }

        public void Choose(Size size) => chosen = size;

        void LateUpdate()
        {
            var size = Now;
            var main = bed != null && bed.Game != null && bed.Game.CameraRig != null ? bed.Game.CameraRig.Cam : null;
            if (size == Size.Off || main == null) { Stop(); return; }
            Pick();
            if (rival == null) { Stop(); return; }
            MakeCamera(main, size);
            float dt = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Follow(main, dt);
            view.Step(rival.Pawn, cam, dt * (Time.timeScale > 0f ? Time.timeScale : 1f));
            drawn = view.On && view.Render(dark);
            // (Last: it knocks this camera, which is put back in its place every frame.)
            hit.Step(rival.Pawn, cam, dt * (Time.timeScale > 0f ? Time.timeScale : 1f));
            var fx = bed.FxLayer;
            if (fx != null) fx.SeenBy = size == Size.Full ? Seer : null;
        }

        RagdollPawn Seer() => rival != null ? rival.Pawn : null;

        /// <summary>Whom: the enemy the edge skill is on or would take, else the nearest; not changed while a skill runs, nor
        /// for one only passing nearer.</summary>
        void Pick()
        {
            var me = bed.Local;
            if (me == null || me.Pawn == null || me.Skills == null) { rival = null; return; }
            bool standing = rival != null && rival.Alive && rival.Pawn != null && rival.Pawn.Team != me.Pawn.Team;
            if (standing && (me.Skills.EdgeStage != SfEdge.None || view.On)) return;
            var target = me.Skills.EdgeTarget != null ? me.Skills.EdgeTarget.GetComponent<SwordFightPawn>() : null;
            var best = target != null && target.Alive ? target : bed.NearestEnemy(me);
            if (best == rival) { otherFor = 0f; return; }
            otherFor += Time.unscaledDeltaTime;
            if (standing && target == null && otherFor < 0.5f) return;
            if (best == null && standing) return;
            rival = best;
            otherFor = 0f;
            cutIn = true;
        }

        void MakeCamera(Camera main, Size size)
        {
            bool whole = size == Size.Full && PixelsHigh <= 0;
            int h = PixelsHigh > 0 ? PixelsHigh : whole ? Mathf.Clamp(Screen.height, 2, 1080) : 450;
            int w = Mathf.Max(2, Mathf.RoundToInt(h * (whole ? (float)Screen.width / Mathf.Max(1, Screen.height) : 16f / 9f)));
            if (seen == null || seen.width != w || seen.height != h)
            {
                if (cam != null) cam.targetTexture = null;
                Drop(ref seen);
                Drop(ref dark);
                seen = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "Rival's screen", hideFlags = HideFlags.HideAndDontSave };
                dark = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "Rival's screen (dark)", hideFlags = HideFlags.HideAndDontSave };
            }
            if (cam == null)
            {
                var go = new GameObject("Rival's camera (test scene)");
                go.transform.SetParent(transform, false);
                cam = go.AddComponent<Camera>();
                cam.CopyFrom(main);
                cam.depth = main.depth - 1f;
                cam.rect = new Rect(0f, 0f, 1f, 1f);
#if CF_URP
                var data = cam.GetUniversalAdditionalCameraData();
                var from = main.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = from.renderPostProcessing;
                data.volumeLayerMask = from.volumeLayerMask;
                data.antialiasing = from.antialiasing;
                data.renderShadows = from.renderShadows;
#endif
                cutIn = true;
            }
            cam.targetTexture = seen;
            if (!cam.enabled) { cam.enabled = true; cutIn = true; }
        }

        /// <summary>Behind them as the match camera is behind its own player (LabCamera), looking where the piece looks. It
        /// does not turn while the dark is on or they are down: a player's view does not either.</summary>
        void Follow(Camera main, float dt)
        {
            var rig = bed.Game.CameraRig;
            var pawn = rival.Pawn;
            Vector3 want = pawn.CameraPoint + Vector3.up * rig.lookHeight;
            float facing = Mathf.Atan2(pawn.Facing.x, pawn.Facing.z) * Mathf.Rad2Deg;
            if (cutIn || (want - focus).sqrMagnitude > 36f)
            {
                focus = want;
                focusVelocity = Vector3.zero;
                yaw = facing;
                cutIn = false;
            }
            else
            {
                focus = Vector3.SmoothDamp(focus, want, ref focusVelocity, 0.14f, Mathf.Infinity, Mathf.Max(1e-4f, dt));
                if (!view.On && pawn.State == PawnState.Active) yaw = Mathf.LerpAngle(yaw, facing, 1f - Mathf.Exp(-3f * dt));
            }
            var rot = Quaternion.Euler(14f, yaw, 0f);
            Vector3 back = rot * Vector3.back;
            float reach = Mathf.Clamp(GameSettings.CameraDistance, rig.minDistance, rig.maxDistance), allowed = reach;
            foreach (var h in Physics.SphereCastAll(focus, rig.collisionRadius, back, reach, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance <= 0f || RagdollPawn.ColliderOwner.ContainsKey(h.collider) || CameraSeeThrough.Skips(h.collider)) continue;
                allowed = Mathf.Min(allowed, h.distance);
            }
            cam.transform.SetPositionAndRotation(focus + back * Mathf.Max(0.3f, allowed), rot);
            cam.fieldOfView = rig.baseFov + GameSettings.Fov - 60f;
        }

        void OnGUI()
        {
            var size = Now;
            GUI.depth = size == Size.Full ? -40 : -5;   // whole screen: over the HUD, under the pause menu
            if (size == Size.Off || seen == null || rival == null || cam == null || !cam.enabled || SwordFightSkillBed.Scripted || LabGame.CleanView) return;
            if (Event.current.type != EventType.Repaint) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label)
                {
                    font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Segoe UI", "Arial" }, 14),
                    alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, wordWrap = false,
                };
                label.normal.textColor = new Color(0.93f, 0.94f, 0.96f);
            }
            float s = Mathf.Max(0.6f, Screen.height / 1080f), bar = Mathf.Round(30f * s);
            Rect at;
            if (size == Size.Full) at = new Rect(0f, 0f, Screen.width, Screen.height);
            else
            {
                float w = Mathf.Round(Mathf.Clamp(Screen.width * 0.31f, 300f, 720f)), h = Mathf.Round(w * 9f / 16f);
                at = new Rect(Screen.width - w - Mathf.Round(18f * s), Mathf.Round(Screen.height * 0.26f), w, h);
                Fill(new Rect(at.x - 2f, at.y - bar - 2f, at.width + 4f, at.height + bar + 4f), new Color(0.04f, 0.05f, 0.08f, 0.94f));
            }
            GUI.DrawTexture(at, seen, ScaleMode.StretchToFill, false);
            if (view.On)
            {
                if (drawn) GUI.DrawTexture(at, dark, ScaleMode.StretchToFill, true);
                else Fill(at, Color.black);
            }
            label.fontSize = Mathf.RoundToInt(16f * s);
            string who = $"상대가 보는 화면 ({rival.Pawn.DisplayName})", keys = size == Size.Full ? "O 끄기" : "O 크게 보기";
            var line = size == Size.Full ? new Rect(at.x + 16f * s, at.y + 12f * s, 460f * s, bar) : new Rect(at.x + 8f * s, at.y - bar, at.width - 16f * s, bar);
            if (size == Size.Full) Fill(new Rect(line.x - 8f * s, line.y, line.width, line.height), new Color(0.04f, 0.05f, 0.08f, 0.8f));
            label.alignment = TextAnchor.MiddleLeft;
            GUI.Label(line, who, label);
            label.alignment = TextAnchor.MiddleRight;
            GUI.Label(size == Size.Full ? new Rect(line.x, line.y, line.width - 16f * s, line.height) : line, keys, label);
        }

        static void Fill(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Stop()
        {
            if (cam != null && cam.enabled) cam.enabled = false;
            view.Reset();
            hit.Reset();
            if (bed != null && bed.FxLayer != null) bed.FxLayer.SeenBy = null;
            drawn = false;
            rival = null;
        }

        static void Drop(ref RenderTexture rt)
        {
            if (rt == null) return;
            rt.Release();
            Destroy(rt);
            rt = null;
        }

        void OnDestroy()
        {
            SwordFightSkills.Fx -= OnFx;
            hit.Destroy();
            if (cam != null) { cam.targetTexture = null; Destroy(cam.gameObject); }
            Drop(ref seen);
            Drop(ref dark);
            view.Destroy();
        }
    }
}
