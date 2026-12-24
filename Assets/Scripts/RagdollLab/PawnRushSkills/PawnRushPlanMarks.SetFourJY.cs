using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// What the user's own skills show on the screen of the piece played here (USER_SKILLS 5.3 and 5.4's "화면" column):
    /// never over the middle - only the top, the bottom and the edges (5.2). From each piece's public state, so a client
    /// draws them too. Not seen in Unity yet.
    ///
    ///   납작이    "Space × 5" at the bottom, a dot filling for each press
    ///   멈춤      ⏸ and the time left at the top, the edges greyed
    ///   점프&밟기  a horseshoe at the top while a knight's jump can mark me
    ///   첫 두걸음  "F 한 번 더" at the bottom while the diagonal window is open (my own)
    /// </summary>
    public partial class PawnRushPlanMarks
    {
        GUIStyle jyBig, jySmall;
        float jyHeldSeen = -1f;

        void JyStyles()
        {
            if (jyBig != null) return;
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Segoe UI" }, 32);
            jyBig = new GUIStyle(GUI.skin.label) { font = font, fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            jyBig.normal.textColor = new Color(0.98f, 0.96f, 0.9f);
            jySmall = new GUIStyle(jyBig) { fontSize = 16, fontStyle = FontStyle.Normal };
        }

        /// <summary>The JY hints for the piece played here (OnGUI, before the middle panel).</summary>
        void DrawJyScreen(RagdollPawn me)
        {
            if (me == null || me.PawnRushSkills == null || Event.current.type != EventType.Repaint) return;
            JyStyles();
            var white = Texture2D.whiteTexture;
            var s = me.PawnRushSkills;
            // 납작이: the presses at the bottom.
            if (me.CurrentCc == Cc4.Flat)
            {
                int need = Mathf.Max(1, s.flatPresses), got = Mathf.Clamp(me.FlatPresses, 0, need);
                float w = 300f, h = 64f, x = (Screen.width - w) * 0.5f, y = HudRows.Up("flat", HudRows.Skill, 24f, h, w);   // R1174: over the stamina bar
                Panel(white, new Rect(x, y, w, h));
                GUI.Label(new Rect(x, y + 4f, w, 30f), $"Space × {need}", jyBig);
                float dot = 14f, gap = 10f, dx = x + (w - (need * dot + (need - 1) * gap)) * 0.5f;
                for (int i = 0; i < need; i++)
                {
                    GUI.color = i < got ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 1f, 1f, 0.25f);
                    GUI.DrawTexture(new Rect(dx + i * (dot + gap), y + 40f, dot, dot), white);
                }
                GUI.color = Color.white;
            }
            // 멈춤: ⏸ and the time at the top; the edges greyed.
            if (me.CurrentCc == Cc4.Frozen)
            {
                float edge = Mathf.Min(Screen.width, Screen.height) * 0.06f;
                GUI.color = new Color(0.5f, 0.5f, 0.55f, 0.45f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, edge), white);
                GUI.DrawTexture(new Rect(0f, Screen.height - edge, Screen.width, edge), white);
                GUI.DrawTexture(new Rect(0f, edge, edge, Screen.height - 2f * edge), white);
                GUI.DrawTexture(new Rect(Screen.width - edge, edge, edge, Screen.height - 2f * edge), white);
                GUI.color = Color.white;
                float w = 220f, h = 54f, x = (Screen.width - w) * 0.5f, y = HudRows.Down("frozen", HudRows.Frozen, edge + 8f, h);
                Panel(white, new Rect(x, y, w, h));
                GUI.Label(new Rect(x, y + 4f, w, h - 8f), "⏸  " + Loc.F("{0}초", me.CcLeft.ToString("0.0")), jyBig);
            }
            // 점프&밟기: a knight in the air whose jump reaches me.
            foreach (var k in RagdollPawn.All)
            {
                if (k == null || k == me || k.PlanSkill != PawnRushSkillIds.JumpStomp || k.PlanPhaseNow != PlanPhase.Active) continue;
                if (me.Team != Teams.None && k.Team == me.Team) continue;
                Vector3 from = k.PlanPoint, feet = me.FeetPoint;
                if (new Vector2(feet.x - from.x, feet.z - from.z).magnitude > s.jyMarkRange || feet.y > from.y + s.jyMarkAbove) continue;
                // (R965: no enemy is marked any more - the knight stomps a mark on the floor; the one in reach is warned.)
                string stomp = "∩  " + Loc.T("나이트 밟기! 바닥 편자를 피하세요");
                float w = Mathf.Max(270f, jySmall.CalcSize(new GUIContent(stomp)).x + 32f), h = 46f, x = (Screen.width - w) * 0.5f;
                float y = HudRows.Down("stomp", HudRows.Stomp, 18f, h);
                Panel(white, new Rect(x, y, w, h));
                var old = jySmall.normal.textColor;
                jySmall.normal.textColor = new Color(1f, 0.55f, 0.4f);
                GUI.Label(new Rect(x, y + 4f, w, h - 8f), stomp, jySmall);
                jySmall.normal.textColor = old;
                break;
            }
            // 케틀 궁: everyone is told who is aimed at; the one aimed at gets a red edge; a bullet taken by another is told.
            foreach (var b in RagdollPawn.All)
            {
                if (b == null) continue;
                var aimed = b.JyBowAimingAt;
                string notice = aimed != null ? $"{b.DisplayName} → {aimed.DisplayName} 저격!"
                              : b.JyBowStolen && b.PlanTarget != null ? $"{b.PlanTarget.DisplayName} 대신 맞음!" : null;
                if (notice == null) continue;
                float w = 340f, h = 40f, x = (Screen.width - w) * 0.5f, y = HudRows.Down("aimed", HudRows.Aimed, 72f, h);
                Panel(white, new Rect(x, y, w, h));
                var old = jySmall.normal.textColor;
                jySmall.normal.textColor = aimed != null ? new Color(1f, 0.45f, 0.38f) : new Color(1f, 0.85f, 0.4f);
                GUI.Label(new Rect(x, y + 2f, w, h - 4f), notice, jySmall);
                jySmall.normal.textColor = old;
                if (aimed == me)
                {
                    float edge = Mathf.Min(Screen.width, Screen.height) * 0.025f, beat = 0.35f + 0.25f * Mathf.Sin(Time.time * 12f);
                    GUI.color = new Color(1f, 0.15f, 0.12f, beat);
                    GUI.DrawTexture(new Rect(0f, 0f, Screen.width, edge), white);
                    GUI.DrawTexture(new Rect(0f, Screen.height - edge, Screen.width, edge), white);
                    GUI.DrawTexture(new Rect(0f, edge, edge, Screen.height - 2f * edge), white);
                    GUI.DrawTexture(new Rect(Screen.width - edge, edge, edge, Screen.height - 2f * edge), white);
                    GUI.color = Color.white;
                }
                break;
            }
            // 성벽 짓기: my own build - the way left, the turns left, its keys (R1138: "F" was wrong in the second slot, or bound anew).
            if (me.JyBuilding)
            {
                float built = Mathf.Min(s.jyBuildLength, me.PlanTime * s.jyBuildSpeed), share = 1f - built / Mathf.Max(1f, s.jyBuildLength);
                int turnsLeft = Mathf.Max(0, s.jyBuildTurns - me.PlanNote);
                string keys = Loc.F("성벽 짓기    이동 키로 꺾기    {0} 키로 끝내기", JySkillKey(me));
                float w = Mathf.Max(320f, jySmall.CalcSize(new GUIContent(keys)).x + 40f), h = 70f;
                float x = (Screen.width - w) * 0.5f, y = HudRows.Up("wall", HudRows.Skill, 24f, h, w);
                Panel(white, new Rect(x, y, w, h));
                GUI.Label(new Rect(x, y + 2f, w, 24f), keys, jySmall);
                GUI.color = new Color(0.35f, 0.38f, 0.45f, 1f);
                GUI.DrawTexture(new Rect(x + 20f, y + 32f, w - 40f, 8f), white);
                GUI.color = new Color(0.95f, 0.8f, 0.45f, 1f);
                GUI.DrawTexture(new Rect(x + 20f, y + 32f, (w - 40f) * share, 8f), white);
                for (int i = 0; i < s.jyBuildTurns; i++)
                {
                    GUI.color = i < turnsLeft ? new Color(0.3f, 0.85f, 0.78f) : new Color(1f, 1f, 1f, 0.2f);
                    GUI.DrawTexture(new Rect(x + w * 0.5f - s.jyBuildTurns * 11f + i * 22f, y + 48f, 14f, 14f), white);
                }
                GUI.color = Color.white;
            }
            // 힘세지기: lifted - "잡혔다" and the 3 s it takes to slip out.
            RagdollPawn holder = null;
            foreach (var r in RagdollPawn.All)
                if (r != null && r != me && r.JyHolding == me) holder = r;
            if (holder != null)
            {
                if (jyHeldSeen < 0f) jyHeldSeen = Time.time;
                float left = Mathf.Max(0f, s.jyStrongEscape - (Time.time - jyHeldSeen));
                string held = Loc.F("잡혔습니다!  {0}초", left.ToString("0.0"));
                float w = Mathf.Max(260f, jyBig.CalcSize(new GUIContent(held)).x + 32f), h = 52f, x = (Screen.width - w) * 0.5f;
                float y = HudRows.Down("held", HudRows.Held, 18f, h);
                Panel(white, new Rect(x, y, w, h));
                GUI.Label(new Rect(x, y + 2f, w, 28f), held, jyBig);
                GUI.color = new Color(1f, 0.6f, 0.3f, 1f);
                GUI.DrawTexture(new Rect(x + 20f, y + h - 12f, (w - 40f) * Mathf.Clamp01(left / Mathf.Max(0.1f, s.jyStrongEscape)), 5f), white);
                GUI.color = Color.white;
            }
            else jyHeldSeen = -1f;
            // 성검 던지기 (2026-11-27): held - what the keys do; aiming (my own left click held) - a sight and the sword's way.
            if (me.JySwordHolding) DrawSwordAim(me, s, white);
            else swordAiming = false;
        }

        /// <summary>R1138: this PC's key of the slot the skill under way is in (without the window's note after it: "R (…)").</summary>
        string JySkillKey(RagdollPawn me)
        {
            int slot = Mathf.Max(0, me.ActiveSlot);
            string key = KeyName != null ? KeyName(slot)
                : ChessFight.Game.GameSettings.KeyCap(slot == 0 ? ChessFight.Game.GameKey.Use : ChessFight.Game.GameKey.Skill);
            int note = key.IndexOf(" (", System.StringComparison.Ordinal);
            return note > 0 ? key.Substring(0, note) : key;
        }

        // The aim as this PC sees it, worked out as the host works it out (RagdollPawn.JySwordAimPoint, the side by the
        // mouse's turn since the click).
        bool swordAiming;
        Vector3 swordAimStart;
        float swordSide = 1f;
        readonly RaycastHit[] swordHits = new RaycastHit[16];

        void DrawSwordAim(RagdollPawn me, PawnRushSkillParams s, Texture2D white)
        {
            var cam = Camera.main;
            bool held = ChessFight.Game.GameSettings.Held(ChessFight.Game.GameKey.Shove);
            if (cam == null || !held)
            {
                swordAiming = false;
                float w = 380f, h = 40f, x = (Screen.width - w) * 0.5f, y = HudRows.Up("sword", HudRows.Sword, 150f, h, w);
                Panel(white, new Rect(x, y, w, h));
                GUI.Label(new Rect(x, y + 2f, w, h - 4f), "성검    좌클릭 꾹 눌러 겨누기    F로 넣기", jySmall);
                return;
            }
            Vector3 aim = cam.transform.forward, flatAim = new Vector3(aim.x, 0f, aim.z);
            flatAim = flatAim.sqrMagnitude > 1e-4f ? flatAim.normalized : Vector3.forward;
            if (!swordAiming)
            {
                swordAiming = true;
                swordAimStart = flatAim;
            }
            float turn = Vector3.SignedAngle(swordAimStart, flatAim, Vector3.up);
            if (Mathf.Abs(turn) > s.jySwordSideTurn) swordSide = Mathf.Sign(turn);
            Vector3 eye = me.bodies[(int)BodyId.Head].transform.position + Vector3.up * 0.2f;
            Vector3 end = eye + aim * s.jySwordRange;
            int n = Physics.RaycastNonAlloc(eye, aim, swordHits, s.jySwordRange, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = swordHits[i];
                if (h.collider == null || h.distance >= best || h.collider.GetComponentInParent<RagdollPawn>() != null) continue;
                var rb = h.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                best = h.distance;
                end = h.point;
            }
            // (An enemy on the aim, as the host has it.)
            float reach = (end - eye).magnitude, nearest = float.MaxValue;
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || (me.Team != Teams.None && o.Team == me.Team)) continue;
                Vector3 c = o.bodies[(int)BodyId.Chest].transform.position;
                float t = Vector3.Dot(c - eye, aim);
                if (t < 1f || t > reach || t >= nearest || (eye + aim * t - c).magnitude > 0.7f) continue;
                nearest = t;
                end = c;
            }
            Vector3 flat = end - eye;
            flat.y = 0f;
            if (flat.magnitude < 3f) end = eye + flatAim * 3f + Vector3.down * 0.6f;
            Vector3 hand = me.bodies[(int)BodyId.Chest].transform.position + Vector3.up * 0.4f + flatAim * 0.3f;
            Vector3 diag = RagdollPawn.JySwordDiagonal(hand, end, flatAim, swordSide > 0f);
            Vector3 ctrl = RagdollPawn.JySwordControl(hand, end, diag, s.jySwordBend);
            // The way: gold dots running along it toward where it ends.
            const int Dots = 30;
            float run = Mathf.Repeat(Time.unscaledTime * 1.6f, 1f) / Dots;
            for (int i = 1; i <= Dots; i++)
            {
                float t = Mathf.Clamp01(i / (float)Dots - run);
                Vector3 sp = cam.WorldToScreenPoint(RagdollPawn.JySwordCurve(hand, ctrl, end, t));
                if (sp.z <= 0.2f) continue;
                float size = Mathf.Clamp(90f / sp.z, 4f, 12f);
                GUI.color = new Color(1f, 0.85f, 0.3f, 0.35f + 0.6f * t);
                GUI.DrawTexture(new Rect(sp.x - size * 0.5f, Screen.height - sp.y - size * 0.5f, size, size), white);
            }
            // Where it ends: an X.
            Vector3 ep = cam.WorldToScreenPoint(end);
            if (ep.z > 0.2f)
            {
                var old = jyBig.normal.textColor;
                jyBig.normal.textColor = new Color(1f, 0.85f, 0.3f);
                GUI.Label(new Rect(ep.x - 30f, Screen.height - ep.y - 30f, 60f, 60f), "✕", jyBig);
                jyBig.normal.textColor = old;
            }
            // The sight in the middle.
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            GUI.DrawTexture(new Rect(cx - 9f, cy - 1f, 18f, 2f), white);
            GUI.DrawTexture(new Rect(cx - 1f, cy - 9f, 2f, 18f), white);
            GUI.color = Color.white;
            float w2 = 420f, h2 = 40f, x2 = (Screen.width - w2) * 0.5f, y2 = HudRows.Up("sword", HudRows.Sword, 150f, h2, w2);
            Panel(white, new Rect(x2, y2, w2, h2));
            GUI.Label(new Rect(x2, y2 + 2f, w2, h2 - 4f), swordSide > 0f ? "→ 오른쪽으로 휘어요. 떼면 던지기" : "← 왼쪽으로 휘어요. 떼면 던지기", jySmall);
        }

        static void Panel(Texture2D white, Rect r)
        {
            GUI.color = new Color(0.05f, 0.08f, 0.16f, 0.72f);
            GUI.DrawTexture(r, white);
            GUI.color = Color.white;
        }
    }
}
