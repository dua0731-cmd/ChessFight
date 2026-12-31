using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1227 (the user, 12-29, with pictures of the long lines over the rook's head and the skill slots: "이런식으로 할건데 필요
    /// 없는 건 안해도 돼", then "시안 넣어줘"): what the hand can do in the middle of a skill, as a drawn key and one word either
    /// side of the piece - in place of the sentence over the slots, the wall's grey box and the sentence on the test scene's
    /// piece. Only the skills with something more to press have any:
    ///   힘세지기     left click 던지기 · right click 잡기 (the one that does nothing now is dim)
    ///   성벽 짓기    the move keys 꺾기, the turns left under it · the skill's key 끝내기
    ///   교차 밧줄    aiming: left click 던지기 · right click 취소; caught: the wheel 밧줄 길이 · right click 놓기
    ///                (폰 러쉬 추가판, R1250) swinging: right click 취소; an enemy on it, two rows: left and right click 패대기, the skill's key
    ///                낚아채기 (held 묶기; over a drop 놓기) · the wheel 밧줄 길이; on the course: left click 묶기 · right click 거두기
    ///   점프&밟기    in the air: the skill's key 밟기
    ///   앙파상-밧줄  left click held 던지기 · the skill's key 넣기
    ///   뜀틀 콱!     ready and an enemy before it: its key over his head; in the air: the skill's key 밟기 (R1253)
    ///   나이트댄스   only while there is something for them: F's key over the head it would hop off, left click 벽차기 by a wall, right
    ///                click 뒷발차기 with an enemy behind it (R1253)
    ///   퀸 대검      after a step that hit: the skill's key and the next step's name (R1252)
    ///   기도의 봉    the skill's key held 막기 · left click 때리기 (R1251)
    ///   기도의 성물함 left click 쏟기 (R1251)
    ///   건축 모드    left click 쌓기 · right click 모두 떨어뜨리기, the skill's key 끝내기 (R1260)
    /// Read from the piece's public state, so a client's screen shows them too, and only on its own player's (PawnRushSkillBar.Draw
    /// calls it: the match, the yard, the tutorial and the skill test scene). The keys are the settings' own.
    /// </summary>
    static class PawnRushSkillPrompts
    {
        // The drafts' canvas, 1280 x 720: how far from the piece, the marks' top (of the screen's height), the sizes.
        const float Side = 240f, Top = .486f, Tall = 63f, Cap = 58f, Small = 36f, Apart = 3f, WordAt = 73f, WordSize = 26f, Pip = 16f, PipStep = 22f, RowStep = 128f;
        /// <summary>The marks and words against the drafts' (the user, 12-29, on seeing them: "살짝만 작게 하면 좋을 듯", then "좀 더 작게"); as far from the piece as before.</summary>
        const float Size = .7f;
        const float Dim = .42f, FadeSeconds = .12f;

        static int shownCase;
        static float shownAt, drawnAt = -10f, middle, wallAt = -10f, kickAt = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            shownCase = 0;
            drawnAt = wallAt = kickAt = -10f;
        }

        /// <summary>From OnGUI's repaint. <paramref name="slotKey"/>: the key of the slot whose skill runs.</summary>
        public static void Draw(RagdollPawn me, string slotKey, PawnRushSkillParams s)
        {
            VaultMark(me);
            int now = Case(me);
            if (now == 0 || GameMenu.IsOpen || !InMiddle(me, out float at))
            {
                shownCase = 0;
                return;
            }
            float time = Time.unscaledTime;
            // The match's camera has the piece a little left of the middle, the wall's clone elsewhere: the marks stand about the
            // piece, and follow it only when it has moved away from between them (they are not to sway with its walk).
            if (now != shownCase || time - drawnAt > .5f)
            {
                shownAt = time;
                middle = at;
            }
            else if (Mathf.Abs(at - middle) > .02f) middle = Mathf.Lerp(middle, at, 1f - Mathf.Exp(-5f * (time - drawnAt)));
            shownCase = now;
            drawnAt = time;
            HudRows.MarksAt();
            var was = GUI.color;
            alpha = was.a * Mathf.Clamp01((time - shownAt) / FadeSeconds);
            u = HudGlass.Scale * Size;
            float side = Side * HudGlass.Scale;
            y = Mathf.Round(Screen.height * Top);
            float left = Mathf.Round(Screen.width * middle - side), right = Mathf.Round(Screen.width * middle + side);
            switch (now)
            {
                case Strong:
                {
                    bool holding = me.JyHolding != null, able = me.State != PawnState.Ragdoll && me.CurrentCc != Cc4.Frozen;
                    Control(left, GameKey.Shove, false, Loc.T("던지기"), holding && able);
                    // (the table's 잡기 is the result screen's count, "Grabs": the other languages have a word of their own here)
                    Control(right, GameKey.Grab, false, Loc.Lang == Loc.Source ? "잡기" : Loc.T("들기"), !holding && able);
                    break;
                }
                case Wall:
                    MoveKeys(left, Loc.T("꺾기"), me.PlanNote < s.jyBuildTurns);
                    Pips(left, s.jyBuildTurns - me.PlanNote, s.jyBuildTurns);
                    Key(right, slotKey, Loc.T("끝내기"));
                    break;
                case RopeAim:
                    Control(left, GameKey.Shove, false, Loc.T("던지기"), true);
                    Control(right, GameKey.Grab, false, Loc.T("취소"), true);
                    break;
                case RopeHeld:
                    Wheel(left, Loc.T("밧줄 길이"));
                    Control(right, GameKey.Grab, false, Loc.T("놓기"), true);
                    break;
                case RopeSwing:
                    Control(right, GameKey.Grab, false, Loc.T("취소"), true);
                    break;
                case CordHeld:
                {
                    // Only while nothing is under way with it can the next be asked for (a slam: the next click is kept).
                    bool free = me.BishopCordPhase == CordPhase.Hold, over = me.RopeOverDrop;
                    Control(left, GameKey.Shove, false, Loc.T("왼쪽 패대기"), true);
                    Control(right, GameKey.Grab, false, Loc.T("오른쪽 패대기"), true);
                    y += RowStep * u;
                    Key(left, slotKey, over ? Loc.T("놓기") : Loc.T("낚아채기 (길게: 묶기)"), free || over);
                    float share = me.RopeTieShare;
                    if (share > 0f)
                    {
                        // F held: how soon he ties his end.
                        var bar = new Rect(left - 60f * u, y + 112f * u, 120f * u, 9f * u);
                        Fade(true);
                        HudGlass.Round(bar, HudGlass.Hex(0x2A180E), 4f * u);
                        HudGlass.Round(new Rect(bar.x + 2f * u, bar.y + 2f * u, (bar.width - 4f * u) * share, bar.height - 4f * u), HudGlass.Gold, 2.6f * u);
                    }
                    Wheel(right, Loc.T(s.ropeStole ? "영대 길이" : "밧줄 길이"), free);
                    break;
                }
                case RopeAnchored:
                    Control(left, GameKey.Shove, false, Loc.T("여기 묶기"), true);
                    Control(right, GameKey.Grab, false, Loc.T("거두기"), true);
                    break;
                case Stomp:
                    Key(right, slotKey, Loc.T("밟기"));
                    break;
                case PawnRope:
                    Control(left, GameKey.Shove, true, Loc.T("던지기"), true);
                    Key(right, slotKey, Loc.T("넣기"));
                    break;
                case Leap:
                    Key(right, slotKey, Loc.T("밟기"));
                    break;
                case Rage:
                    // (Once shown each stays a moment: a chase goes past walls and enemies in no time.)
                    if (me.State == PawnState.Active && (!me.Grounded || me.Hips.linearVelocity.sqrMagnitude < 2f) && me.KdWallBy(out _)) wallAt = time;
                    if (me.State == PawnState.Active && me.KrBehind) kickAt = time;
                    if (time - wallAt < .3f) Control(left, GameKey.Shove, false, Loc.T("벽차기"), true);
                    if (time - kickAt < .3f) Control(right, GameKey.Grab, false, Loc.T("뒷발차기"), true);
                    break;
                case Blade:
                    Key(right, slotKey, QueenBladeNext(me.QueenBladeStep));
                    break;
                case PrayerPole:
                    Key(left, slotKey, Loc.T("막기"));
                    Control(right, GameKey.Shove, false, Loc.T("때리기"), true);
                    break;
                case PrayerBox:
                    Control(right, GameKey.Shove, false, Loc.T("쏟기"), true);
                    break;
                case Build:
                    Control(left, GameKey.Shove, false, Loc.T("쌓기"), me.RookBuildBlocks > 0);
                    Control(right, GameKey.Grab, false, Loc.T("모두 떨어뜨리기"), me.RookHangs > 0);
                    y += RowStep * u;
                    Key(left, slotKey, Loc.T("끝내기"));
                    break;
                case PrayerBell:
                    Control(right, GameKey.Shove, false, $"{Loc.T("종 울리기")} ({me.HandBellOut?.count ?? 0})", true);
                    break;
            }
            // The bishop's hand bell goes on ringing with the prayer's own key while he has the rope (RagdollPawn.RingByKey).
            if ((now == RopeAim || now == RopeHeld || now == CordHeld || now == RopeAnchored) && me.HandBellOut != null)
            {
                y += RowStep * u;
                Key(right, GiftKey, $"{Loc.T("종 울리기")} ({me.HandBellOut.count})");
            }
            // And his wheel turns while he has somebody on the stole; what it gave him makes him let go (RagdollPawn.WheelByKey).
            else if ((now == RopeAim || now == CordHeld || now == RopeAnchored) && (me.WheelToTurn > 0 || (me.PrayerGift != 0 && me.HasSkill(PawnRushSkillIds.Roulette))))
            {
                y += RowStep * u;
                int wheel = me.WheelToTurn;
                Key(right, PrayerSky.KeyOf(me, PawnRushSkillIds.Roulette), wheel > 0 ? $"{(wheel == 3 ? "금" : wheel == 2 ? "은" : "동")} 룰렛 돌리기" : (me.PrayerGift == PawnRushSkillIds.HandBell ? "" : "놓고 ") + PawnRushSkillBook.Name(me.PrayerGift));
            }
            GUI.color = was;
        }

        /// <summary>The key of the slot that holds what the bishop's prayer has given him (PawnRushSkillBar).</summary>
        public static string GiftKey = "E";
        /// <summary>The first slot's key: the knight's F, and while it dances its steps, whatever stands there (PawnRushSkillBar).</summary>
        public static string FirstKey = "F";

        /// <summary>R1253 (dy 2026-12-31: "더 쉽고 초보자들도 쓸수있지만 적이 앞에있어야"): over the head of the enemy the knight would vault now,
        /// or hop off in its dance, its key.</summary>
        static void VaultMark(RagdollPawn me)
        {
            if (me.SkillRunning || me.SpentSeen || me.State != PawnState.Active || GameMenu.IsOpen) return;
            if (!me.RageSeen && (PawnRushSkillIds.BaseOf(me.SlotSkill(0)) != PawnRushSkillIds.KnightLeap || me.SlotCooldown(0) > 0f)) return;
            var cam = Camera.main;
            var who = cam == null ? null : me.RageSeen ? me.KdHead(me.Hips.linearVelocity.sqrMagnitude > 2f ? me.Hips.linearVelocity : cam.transform.forward) : me.KvAhead(cam.transform.forward);
            if (who == null) return;
            var at = cam.WorldToScreenPoint(who.CameraPoint + Vector3.up * .5f);
            if (at.z <= 0f) return;
            var was = GUI.color;
            alpha = was.a;
            u = HudGlass.Scale * Size;
            Fade(true);
            float tall = Cap * .8f * u;
            OneCap(at.x, Screen.height - at.y - tall - 3f * u * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)), tall, FirstKey);
            GUI.color = was;
        }

        const int Strong = 1, Wall = 2, RopeAim = 3, RopeHeld = 4, Stomp = 5, PawnRope = 6, Leap = 7, Rage = 8, Blade = 9, PrayerPole = 10, PrayerBox = 11,
            RopeSwing = 12, RopeAnchored = 13, CordHeld = 14, PrayerBell = 15, Build = 16;

        /// <summary>What the key plays after step <paramref name="step"/> of the queen's greatsword.</summary>
        static string QueenBladeNext(int step) =>
            QueenChainTuning.On ? QueenChainTuning.Names[Mathf.Clamp(step, 0, QueenChainTuning.Steps - 1)] : step == 1 ? Loc.T("캡처") : step == 2 ? Loc.T("퍼페추얼 체크") : step == 3 ? Loc.T("퀸 희생") : Loc.T("체크메이트");

        static int Case(RagdollPawn me)
        {
            if (me.RookBuilding) return Build;
            if (me.JyStrongNow) return Strong;
            if (me.JyBuilding) return Wall;
            if (me.JyRopeOut) return PawnRope;
            if (me.JyCanStomp) return Stomp;
            if (me.KrCanStomp) return Leap;
            if (me.RageSeen) return Rage;
            if (me.QueenBladeReady) return Blade;
            if (me.PrayerInUse == PawnRushSkillIds.Pole) return PrayerPole;
            if (me.PrayerInUse == PawnRushSkillIds.Reliquary && me.PlanPhaseNow == PlanPhase.Active) return PrayerBox;
            if (!me.SkillRunning && me.HandBellOut != null) return PrayerBell;
            if (me.ActiveSkill != PawnRushSkillIds.CrossRope) return 0;
            if (RagdollPawn.CordOn)   // R1250
            {
                if (me.BishopAiming) return RopeAim;
                switch (me.BishopCordPhase)
                {
                    case CordPhase.Swing: return RopeSwing;
                    case CordPhase.Hold:
                    case CordPhase.Slam: return CordHeld;
                    case CordPhase.Anchor: return RopeAnchored;
                    default: return 0;
                }
            }
            return me.BishopAiming ? RopeAim : me.BishopLassoPhase == LassoPhase.Hold ? RopeHeld : 0;
        }

        /// <summary>The camera follows this piece (not another one's race, nor flown away): the marks stand either side of it.</summary>
        static bool InMiddle(RagdollPawn me, out float x)
        {
            var cam = Camera.main;
            x = .5f;
            if (cam == null) return true;
            var at = cam.WorldToViewportPoint(me.CameraFollowOverride ?? me.CameraPoint);
            x = at.x;
            return at.z > 0f && at.x > .3f && at.x < .7f && at.y > -.1f && at.y < 1.1f;
        }

        // ---------------------------------------------------------------- the marks, each centred on x, its top at y

        static float alpha, u, y;

        static void Fade(bool on) => GUI.color = new Color(1f, 1f, 1f, alpha * (on ? 1f : Dim));

        static void Word(float x, string word)
        {
            var r = new Rect(x - 200f * u, y + WordAt * u, 400f * u, WordSize * 1.3f * u);
            if (GUI.color.a > .99f)
            {
                HudGlass.Edged(r, word, HudGlass.Body, WordSize * u, HudGlass.Ivory, TextAnchor.MiddleCenter, 2.4f * u, true);
                return;
            }
            // (seen through, Edged's copies of the dark edge add up to a solid one: thinner ones here)
            var dark = HudGlass.Hex(0x2A180E);
            dark.a = .34f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * .25f;
                HudGlass.Text(new Rect(r.x + Mathf.Cos(a) * 2f * u, r.y + Mathf.Sin(a) * 2f * u, r.width, r.height), word, HudGlass.Body, WordSize * u, dark,
                              TextAnchor.MiddleCenter, true);
            }
            HudGlass.Text(r, word, HudGlass.Body, WordSize * u, HudGlass.Ivory, TextAnchor.MiddleCenter, true);
        }

        /// <summary>A control as the settings bind it: the mouse with its button lit, else a key.</summary>
        static void Control(float x, GameKey control, bool hold, string word, bool on)
        {
            var code = GameSettings.Key(control, 0);
            if (code == KeyCode.None) code = GameSettings.Key(control, 1);
            if (GamePad.Showing || (code != KeyCode.Mouse0 && code != KeyCode.Mouse1))
            {
                Key(x, GameSettings.KeyCap(control), word, on);
                return;
            }
            Fade(on);
            float body = Tall * u, wide = body * 18f / 26f, tall = hold ? body * 34f / 26f : body;
            bool right = code == KeyCode.Mouse1;
            HudGlass.Image(new Rect(Mathf.Round(x - wide * .5f), Mathf.Round(y + body - tall), wide, tall),
                           hold ? HudGlass.HoldMouse(right, tall) : HudGlass.Mouse(right, tall), 1f, 1f, 0f, ScaleMode.StretchToFill);
            Word(x, word);
        }

        static void Wheel(float x, string word, bool on = true)
        {
            if (GamePad.Showing) { Key(x, GamePad.ReelName, word, on); return; }
            Fade(on);
            float tall = Tall * u, wide = tall * 32f / 26f;
            HudGlass.Image(new Rect(Mathf.Round(x - tall * 9f / 26f), y, wide, tall), HudGlass.WheelMouse(tall), 1f, 1f, 0f, ScaleMode.StretchToFill);
            Word(x, word);
        }

        static void Key(float x, string key, string word, bool on = true)
        {
            Fade(on);
            OneCap(x, y + (Tall - Cap) * .5f * u, Cap * u, key);
            Word(x, word);
        }

        /// <summary>A cap <paramref name="tall"/> px high, as wide as its letters need.</summary>
        static void OneCap(float x, float top, float tall, string key, float most = 0f)
        {
            float k = tall * .053f, size = 9.9f, need = HudGlass.Width(key, HudGlass.Body, size * k, true) + tall * .5f;
            if (most > 0f && need > most)
            {
                size *= Mathf.Max(.45f, (most - tall * .3f) / Mathf.Max(1f, need - tall * .5f));   // (one of a block: smaller letters, not a wider key)
                need = tall;
            }
            float wide = Mathf.Max(tall, need);
            HudGlass.KeyCap(new Rect(Mathf.Round(x - wide * .5f), Mathf.Round(top), wide, tall), key, k, size);
        }

        static void MoveKeys(float x, string word, bool on)
        {
            if (GamePad.Showing) { Key(x, GamePad.StickName, word, on); return; }
            Fade(on);
            float cap = Small * u, step = (Small + Apart) * u, top = y - 7f * u;
            OneCap(x, top, cap, GameSettings.KeyCap(GameKey.Forward), cap);
            OneCap(x - step, top + step, cap, GameSettings.KeyCap(GameKey.Left), cap);
            OneCap(x, top + step, cap, GameSettings.KeyCap(GameKey.Back), cap);
            OneCap(x + step, top + step, cap, GameSettings.KeyCap(GameKey.Right), cap);
            Word(x, word);
        }

        /// <summary>The turns left: a gold square each, the ones used dark.</summary>
        static void Pips(float x, int left, int all)
        {
            Fade(true);
            float at = x - ((all - 1) * PipStep + Pip) * .5f * u, top = y + 113f * u;
            for (int i = 0; i < all; i++)
            {
                var r = new Rect(at + i * PipStep * u, top, Pip * u, Pip * u);
                HudGlass.Round(r, HudGlass.Hex(0x2A180E), 4f * u);
                if (i < left) HudGlass.Round(new Rect(r.x + 2f * u, r.y + 2f * u, r.width - 4f * u, r.height - 4f * u), HudGlass.Gold, 2.6f * u);
            }
        }
    }
}
