using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The prototype match's development keys (spec §12), in development builds and the editor only, so one person can
    /// check the rules without a fighting bot. They act on the host (this PC offline); a client's F8 asks the host.
    /// <list type="table">
    /// <item>F7: the enemy you look at is thrown off the board where it stands (the credit is yours).</item>
    /// <item>F8: your piece goes to the next kind (the pawn included).</item>
    /// <item>F9: the clock to 1:55 of play (just before the board starts to shrink).</item>
    /// <item>F10: every cooldown over.</item>
    /// <item>F11: a still dummy on the other side, each press the next piece (seen only on the host's screen online).</item>
    /// <item>F12: the hit volumes shown: the sword's cone, the ring-out line, when a falling piece "starts to fall".</item>
    /// <item>JY-sword-rework, offline and a lab room's host only: F5 the switch panel (R1025: F6's version cycling is gone,
    /// every match plays the user's fixed version; the panel only tries a switch for a test, never kept) (a toggle per SwordFeature, sliders for a few SwordTune numbers - the board's only
    /// offline; they act at once on the host). In a lab room F5 is the link's team draw (LabNetLink.Sword.cs), so there
    /// Shift+F6 (anywhere) opens the panel.</item>
    /// </list>
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        bool debugView;
        int dummies;
        readonly List<LineRenderer> lines = new List<LineRenderer>();
        LineRenderer outLine;

        static readonly PieceKind[] Cycle = { PieceKind.Pawn, PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight };

        void DevKeys()
        {
            if (!Debug.isDebugBuild || ChatBox.KeysHeld || game.MenuOpen) return;
            if (Input.GetKeyDown(KeyCode.F12)) { debugView = !debugView; if (!debugView) ClearLines(); }
            if (debugView) DrawLines();
            var me = game.Local;
            if (Input.GetKeyDown(KeyCode.F8) && me != null)
            {
                int i = System.Array.IndexOf(Cycle, me.Pawn.Piece);
                var next = Cycle[(i + 1) % Cycle.Length];
                if (Authority) DevSetPiece(me.Id, next);
                else LabNetLink.Current?.AskSwordPiece(next);
            }
            if (!Authority) return;
            if (Input.GetKeyDown(KeyCode.F7) && me != null) ThrowLookedAt(me);
            if (Input.GetKeyDown(KeyCode.F9)) rules.SetClock(115);
            if (Input.GetKeyDown(KeyCode.F10))
                foreach (var f in game.Fighters.Values) f?.Skills?.ClearCooldowns();
            if (Input.GetKeyDown(KeyCode.F11) && me != null) AddDummy(1 - me.Pawn.Team);
            ReworkDevKeys();   // JY-sword-rework: F5 the switch panel (R1025: F6 no longer changes the version)
        }

        // ---------------------------------------------------------------- JY-sword-rework: F6, F5

        bool reworkPanel;
        GUIStyle reworkToggle;

        /// <summary>The switch panel is up: the cursor is the panel's (Update) and OnGUI draws it last. Never in Classic.</summary>
        bool ReworkPanelOpen => reworkPanel && settings.Rework && Debug.isDebugBuild && Authority && !PicksBefore;

        void ReworkDevKeys()
        {
            if (PicksBefore) { reworkPanel = false; return; }
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            // 2026-12-29 (the user's skill rework; SwordTrial in Core/SwordVariants.cs): F6 alone, offline, flips this run
            // between the user's fixed version and 개편판 (SwordVariant.Trio) and starts the round again. It is the way to
            // look at 개편판 in the Editor; the fixed version itself is not changed (R1025 stays LOCKED), nothing is saved,
            // and a room never reads this key.
            if (!shift && Input.GetKeyDown(KeyCode.F6) && TestSwitch.InEveryBuild && game != null && !game.Networked)
            {
                SwordTrial.On = !SwordTrial.On;
                reworkPanel = false;
                UseLocalVariant();
                game.ResetRound();
                Debug.Log($"[SwordFight] F6: {SwordRework.Name(settings.Variant)} ({settings.Variant}), switches {settings.Features}");
                return;
            }
            // R1025 (LOCKED, HANDOFF §4 rule 16): F6 no longer changes the version - every match plays the user's fixed one.
            // Classic (the hit-feel check) has no panel, so F5 and Shift+F6 stay main's there (review #8).
            if (!settings.Rework) { reworkPanel = false; return; }
            if ((Input.GetKeyDown(KeyCode.F5) && !LabNetLink.SwordOnline) || (shift && Input.GetKeyDown(KeyCode.F6))) reworkPanel = !reworkPanel;
        }

        /// <summary>The panel's switches: the version's numbers stay (only the length, the goal and the double window
        /// follow the switches, as SwordRework.Apply sets them).</summary>
        void SetReworkFeatures(SwordFeature features)
        {
            var tune = settings.Tune;
            SwordRework.Apply(settings, settings.Variant, features);
            settings.Tune = tune;
        }

        static readonly (SwordFeature flag, string name)[] ReworkSwitches =
        {
            (SwordFeature.TimeMatch, "시간제 (목표 점수 없음)"), (SwordFeature.LateDouble, "막판 30초 2점"),
            (SwordFeature.GoalText, "목표 문구 · 2배 표시"), (SwordFeature.BoardMoves, "판이 체스를 둠"),
            (SwordFeature.Hurt, "피해 게이지 (머리 위 칸)"), (SwordFeature.Sway, "맞을수록 멀리"),
            (SwordFeature.SlowRise, "맞을수록 늦게 일어남"), (SwordFeature.DownDelay, "누운 상대 추가타"),
            (SwordFeature.HurtFade, "게이지 서서히 비움"), (SwordFeature.Charge, "모아 베기"),
            (SwordFeature.Ultimate, "궁극기 (Q)"), (SwordFeature.UltGauge, "궁극기 게이지 충전"),
            (SwordFeature.DeepUlt, "깊은 궁극기"), (SwordFeature.Unlocks, "시간 해금 (E 1:00, Q 2:00)"),
            (SwordFeature.Awakening, "각성 (3:00)"), (SwordFeature.Bots, "더미가 싸움"),
            (SwordFeature.UltBox, "궁극기 상자 (5번 떨어질 때마다)"), (SwordFeature.RushUlt, "폰러시 궁극기 (임시)"),
            (SwordFeature.Third, "셋째 스킬 (우클릭)"), (SwordFeature.Combo, "연계 베기 (스킬 뒤 베기 1.35배)"),
        };

        /// <summary>F5's panel (OnGUI, last): the version, a toggle per switch, sliders for the numbers tried most.</summary>
        void DrawReworkPanel(float ui)
        {
            if (reworkToggle == null) reworkToggle = new GUIStyle(GUI.skin.toggle);
            reworkToggle.fontSize = Mathf.RoundToInt(12 * ui);
            float pad = 14f * ui, row = 21f * ui, colW = 196f * ui, slider = 34f * ui;
            int rows = (ReworkSwitches.Length + 1) / 2;
            // Every PC plans the board's moves from its own Tune, which is never sent: in a room only the version's own
            // MoveEvery and BishopOut, or the boards would disagree (review #5).
            bool boardNumbers = !game.Networked;
            float pw = 2f * colW + 3f * pad;
            float ph = 2f * pad + 46f * ui + rows * row + 10f * ui + 3f * slider + (boardNumbers ? 2f * slider : 20f * ui) + row + 8f * ui;
            var r = new Rect(14f * ui, 110f * ui, pw, ph);
            Panel(r, pickPanelTex, 16);
            float x = r.x + pad, y = r.y + pad, iw = pw - 2f * pad;
            Text(new Rect(x, y, iw, 26f * ui), "소드 파이트 판: " + Loc.T(SwordRework.Name(settings.Variant)), displayStyle, Mathf.RoundToInt(18 * ui), Amber, TextAnchor.MiddleLeft);
            y += 26f * ui;
            Text(new Rect(x, y, iw, 20f * ui), "F5 (방에서는 Shift+F6): 닫기 · 시험용, 저장 안 됨", bodyStyle, Mathf.RoundToInt(11 * ui), Muted, TextAnchor.MiddleLeft);
            y += 20f * ui;
            for (int i = 0; i < ReworkSwitches.Length; i++)
            {
                var (flag, name) = ReworkSwitches[i];
                var cell = new Rect(x + (i % 2) * (colW + pad), y + (i / 2) * row, colW, row);
                bool on = settings.Has(flag);
                if (GUI.Toggle(cell, on, " " + name, reworkToggle) != on) SetReworkFeatures(settings.Features ^ flag);
            }
            y += rows * row + 10f * ui;
            // 2026-12-06 (UltBox): a box at once to try (the host's), and F10's items said where people look for them.
            if (GUI.Button(new Rect(x, y, colW, row), "상자 바로 만들기")) DevBox();
            Text(new Rect(x + colW + pad, y, colW, row), "F10: 모두에게 궁극기 아이템", bodyStyle, Mathf.RoundToInt(11 * ui), Muted, TextAnchor.MiddleLeft);
            y += row + 8f * ui;
            // A number changes only when its slider moves (snapped then): opening the panel leaves the version's own.
            var t = settings.Tune;
            float v;
            if ((v = ReworkSlider(new Rect(x, y, iw, slider), ui, "날려 보내기 최대 (FlyMax)", t.FlyMax, 0.5f, 4f, "0.00")) != t.FlyMax) t.FlyMax = Snap(v, 0.05f);
            y += slider;
            if ((v = ReworkSlider(new Rect(x, y, iw, slider), ui, "눕는 시간 최대 배수 (DownMax)", t.DownMax, 0.5f, 4f, "0.00")) != t.DownMax) t.DownMax = Snap(v, 0.05f);
            y += slider;
            if ((v = ReworkSlider(new Rect(x, y, iw, slider), ui, "궁극기 초당 충전 (UltPerSecond)", t.UltPerSecond, 0f, 5f, "0.00")) != t.UltPerSecond) t.UltPerSecond = Snap(v, 0.05f);
            y += slider;
            if (!boardNumbers)
            {
                Text(new Rect(x, y, iw, 20f * ui), "판의 수 숫자 (간격 · 비숍)는 오프라인에서만 바꿔요", bodyStyle, Mathf.RoundToInt(11 * ui), Muted, TextAnchor.MiddleLeft);
                return;
            }
            if ((v = ReworkSlider(new Rect(x, y, iw, slider), ui, "판이 두는 간격 초 (MoveEvery)", (float)t.MoveEvery, 5f, 60f, "0")) != (float)t.MoveEvery) t.MoveEvery = Snap(v, 1f);
            y += slider;
            if ((v = ReworkSlider(new Rect(x, y, iw, slider), ui, "비숍 대각선 꺼짐 초 (BishopOut)", (float)t.BishopOut, 1f, 15f, "0.0")) != (float)t.BishopOut) t.BishopOut = Snap(v, 0.5f);
        }

        float ReworkSlider(Rect r, float ui, string name, float value, float min, float max, string format)
        {
            Text(new Rect(r.x, r.y, r.width, 16f * ui), name + "  " + value.ToString(format), bodyStyle, Mathf.RoundToInt(11 * ui), Parch, TextAnchor.MiddleLeft);
            return GUI.HorizontalSlider(new Rect(r.x, r.y + 18f * ui, r.width, 12f * ui), value, min, max);
        }

        static float Snap(float value, float step) => step > 0f ? Mathf.Round(value / step) * step : value;

        void DevSetPiece(ulong id, PieceKind kind)
        {
            if (!game.Fighters.TryGetValue(id, out var f) || f == null) return;
            var r = rules.Get(id);
            if (r != null) { r.Piece = kind; r.Picked = true; }
            f.Pawn.SetPiece(kind);
            f.Skills?.Ready(0f);
        }

        void ThrowLookedAt(SwordFightPawn me)
        {
            var cam = game.CameraRig != null ? game.CameraRig.Cam : Camera.main;
            if (cam == null) return;
            SwordFightPawn best = null;
            float bestAngle = 35f;
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || !f.Alive || f.Pawn.Team == me.Pawn.Team) continue;
                float a = Vector3.Angle(cam.transform.forward, f.Pawn.Hips.position - cam.transform.position);
                if (a < bestAngle) { bestAngle = a; best = f; }
            }
            if (best == null) return;
            rules.Hit(me.Id, best.Id, SwordCause.Debug, (byte)me.Pawn.Piece);
            // Off the nearest side of the board, from where it stands.
            Vector3 p = best.Pawn.Hips.position;
            float half = SwordBoard.Size * Cell * 0.5f;
            Vector3 off = Mathf.Abs(p.x) > Mathf.Abs(p.z) ? new Vector3(Mathf.Sign(p.x) * (half + 1.5f), 0f, p.z) : new Vector3(p.x, 0f, Mathf.Sign(p.z == 0 ? 1 : p.z) * (half + 1.5f));
            best.Pawn.Teleport(off + Vector3.up * (floor.Top + best.Pawn.standHeight + 0.5f), best.Pawn.Facing);
            best.StopCombat();
        }

        void AddDummy(int team)
        {
            dummies++;
            ulong id = 9000UL + (ulong)dummies;
            int slot = 0;
            foreach (var f in game.Fighters.Values) if (f != null && f.Pawn.Team == team) slot++;
            var piece = SwordMatchRules.Pickable[(dummies - 1) % SwordMatchRules.Pickable.Length];
            var d = game.Add(id, team, slot, true, $"더미 {dummies}");
            var r = rules.Get(id);
            if (r != null) { r.Piece = piece; r.Picked = true; }
            if (rules.Phase != SwordPhase.Pick) { d.Pawn.SetPiece(piece); d.Skills?.Ready(0f); }
        }

        // ---------------------------------------------------------------- F12

        void ClearLines()
        {
            foreach (var l in lines) if (l != null) Destroy(l.gameObject);
            lines.Clear();
            if (outLine != null) Destroy(outLine.gameObject);
            outLine = null;
        }

        LineRenderer Line(Color c)
        {
            var go = new GameObject("Debug line");
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = Made(SwordFightShapes.Glow("#ffffff", 1f));
            l.startColor = l.endColor = c;
            l.startWidth = l.endWidth = 0.04f;
            l.useWorldSpace = true;
            return l;
        }

        void DrawLines()
        {
            // The ring-out line: 3 m under the board's top, round the board.
            if (outLine == null)
            {
                outLine = Line(new Color(1f, 0.2f, 0.2f, 0.9f));
                float half = SwordBoard.Size * Cell * 0.5f, y = floor.Top - 3f;
                outLine.loop = true;
                outLine.positionCount = 4;
                outLine.SetPositions(new[] { new Vector3(-half, y, -half), new Vector3(half, y, -half), new Vector3(half, y, half), new Vector3(-half, y, half) });
            }
            // The sword's cone (±45°, 1.45 m, spec §7.1) for every fighter.
            int n = 0;
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || !f.Alive) continue;
                if (n >= lines.Count) lines.Add(Line(new Color(1f, 0.9f, 0.2f, 0.8f)));
                var l = lines[n++];
                l.gameObject.SetActive(true);
                Vector3 o = f.Pawn.Hips.position;
                o.y = floor.Top + 0.05f;
                Vector3 fwd = f.Pawn.Facing;
                fwd.y = 0f;
                fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
                l.loop = true;
                l.positionCount = 7;
                l.SetPosition(0, o);
                for (int k = 0; k <= 4; k++) l.SetPosition(k + 1, o + Quaternion.AngleAxis(-45f + 22.5f * k, Vector3.up) * fwd * 1.45f);
                l.SetPosition(6, o);
            }
            for (int i = n; i < lines.Count; i++) lines[i].gameObject.SetActive(false);
        }

        /// <summary>"떨어지기 시작" over a piece once it is off the board's edge in the air, or 0.25 m under its top (spec §5).</summary>
        void DrawFallStart(SwordFightPawn f, Vector3 screen, float h)
        {
            Vector3 p = f.Pawn.Hips.position;
            bool off = !floor.OnFloor(p) || p.y - f.Pawn.standHeight < floor.Top - 0.25f;
            if (off) Text(new Rect(screen.x - 110f, h - screen.y - 44f, 220f, 22f), "떨어지기 시작", bodyStyle, 13, new Color(1f, 0.35f, 0.3f));
        }
    }
}
