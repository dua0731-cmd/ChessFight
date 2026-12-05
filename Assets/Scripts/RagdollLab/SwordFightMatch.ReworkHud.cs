using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// JY-sword-rework (2026-12-05): the new versions' HUD (Core/SwordVariants.cs), IMGUI like the rest of the match's:
    /// <list type="bullet">
    /// <item>a time match's kicker over the clock ("3분 · 더 많이 떨어뜨리면 승리") and, while a fall scores two, a pulsing
    /// "2배" under it, with a stamp once as the last seconds begin ("막판 30초 / 떨어뜨리면 2점!");</item>
    /// <item>a ring-out stamp's chip says "+2" when that fall scored two;</item>
    /// <item>the hurt pips over every living piece's name tag (the tag itself as it was: "이름표는 바꾸면 안된다");</item>
    /// <item>the dock's third slot Q (the ultimate) left of E: its gauge, a glow when ready, locked with the time left until
    /// the clock opens it; E locked the same way before 1:00 (확장판);</item>
    /// <item>"각성!" once when the awakening begins.</item>
    /// </list>
    /// Everything here is off in Classic: its callers in Hud.cs, Glass.cs and Result.cs ask <c>settings.Rework</c> first, so
    /// Classic draws what it drew.
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        // ---------------------------------------------------------------- once a match

        bool doubleStamped, awakeStamped;

        /// <summary>Every frame (Update, after StepFeed): the stamps the clock brings, once a round on every PC.</summary>
        void StepReworkHud()
        {
            if (!settings.Rework || view.Phase == SwordPhase.Pick || view.Phase == SwordPhase.Countdown)
            {
                doubleStamped = awakeStamped = false;
                return;
            }
            if (!Live(view.Phase)) return;
            double clock = Clock;
            if (!doubleStamped && settings.Has(SwordFeature.GoalText) && SwordRework.DoubleNow(settings, view.Phase, clock))
            {
                doubleStamped = true;
                Stamp(Loc.F("막판 {0}초", Mathf.RoundToInt((float)settings.DoubleSeconds)), Loc.T("떨어뜨리면 2점!"), 2f);
            }
            if (!awakeStamped && SwordRework.Awake(settings, clock))
            {
                awakeStamped = true;
                Stamp(Loc.T("각성!"), Loc.T("스킬이 빨리 돌아와요"), 2f);
            }
        }

        // ---------------------------------------------------------------- the clock's plate

        /// <summary>A time match's kicker over the clock (no target to say), shrunk to fit the plate.</summary>
        string GoalKick(float width, float s, ref float size)
        {
            int minutes = Mathf.Max(1, Mathf.RoundToInt((float)settings.Duration / 60f));
            string kick = Loc.F("{0}분 · 더 많이 떨어뜨리면 승리", minutes);
            float room = width - 14f * s, tw = Measure(bodyStyle, kick, size);
            if (tw > room && tw > 0f) size = Mathf.Max(7f * s, size * room / tw);
            return kick;
        }

        /// <summary>"2배" under the clock, pulsing, while a fall scores two (LateDouble, with GoalText).</summary>
        void DrawDoubleBadge(Rect clock, float s)
        {
            if (!settings.Has(SwordFeature.GoalText) || !SwordRework.DoubleNow(settings, view.Phase, Clock)) return;
            float pulse = 0.7f + 0.3f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f));
            int bh = Px(22, s), ends = Mathf.CeilToInt(7f * s) + 1;
            float bw = Mathf.Round(56f * s);
            var r = new Rect(Mathf.Round(clock.center.x - bw / 2f), Mathf.Round(clock.yMax + 3f * s), bw, bh);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, pulse);
            Sliced(r, Baked("rw-double", () => Rounded(ends * 2 + 4, bh, 7f * s, new Color(58 / 255f, 14 / 255f, 10 / 255f, .92f), HudLate, Mathf.Max(1f, 1.5f * s))), ends);
            Words(r, Loc.T("2배"), displayStyle, 15f * s, HudLate);
            GUI.color = old;
        }

        /// <summary>The end stamp's reason when the clock ended it: the version's length ("3:00 종료").</summary>
        string EndAtText()
        {
            int d = Mathf.Max(0, Mathf.RoundToInt((float)settings.Duration));
            return Loc.F("{0}:{1:00} 종료", d / 60, d % 60);
        }

        // ---------------------------------------------------------------- LateDouble: which falls scored two

        // The feed has no points: the score's step over the falls a text brought says how many of them were doubles
        // (the latest ones: the window is the end of the clock). Only once the window has come - a late joiner's first
        // text brings the whole score and the old falls at once.
        readonly int[] fallsNew = new int[2], fallsTwo = new int[2], fallsTold = new int[2];
        int scoreWhite, scoreBlack;

        /// <summary>StepFeed, before its loop over the new lines.</summary>
        void CountTwos()
        {
            fallsNew[0] = fallsNew[1] = fallsTwo[0] = fallsTwo[1] = fallsTold[0] = fallsTold[1] = 0;
            if (settings.Rework && settings.Has(SwordFeature.LateDouble) && settings.DoubleSeconds > 0)
            {
                foreach (var e in view.Feed)
                    if (e.Seq > feedSeen && e.VictimTeam >= 0 && e.VictimTeam <= 1) fallsNew[1 - e.VictimTeam]++;
                if (view.Clock >= settings.Duration - settings.DoubleSeconds - 0.5)
                {
                    fallsTwo[0] = Mathf.Clamp(view.White - scoreWhite - fallsNew[0], 0, fallsNew[0]);
                    fallsTwo[1] = Mathf.Clamp(view.Black - scoreBlack - fallsNew[1], 0, fallsNew[1]);
                }
            }
            scoreWhite = view.White;
            scoreBlack = view.Black;
        }

        /// <summary>StepFeed, once for every new line in order: that fall scored two (never in Classic).</summary>
        bool TwoPoints(SwordFeed e)
        {
            if (e.VictimTeam < 0 || e.VictimTeam > 1) return false;
            int side = 1 - e.VictimTeam;
            int i = fallsTold[side]++;
            return fallsTwo[side] > 0 && i >= fallsNew[side] - fallsTwo[side];
        }

        // ---------------------------------------------------------------- the hurt pips

        static readonly Color PipLow = new Color(1f, .86f, .5f), PipHigh = new Color(1f, .3f, .18f),
            PipOff = new Color(1f, 1f, 1f, .22f), PipRim = new Color(.08f, .06f, .05f, .8f);

        /// <summary>The hurt meter as pips over a piece's tag (DrawTags, right after MatchNameplate.Draw), warmer the more
        /// are lit. A piece whose tag is not drawn (my own with 내 이름 off, a far enemy) shows them alone where the tag would
        /// be, once it is hurt.</summary>
        void DrawHurtPips(Camera cam, SwordFightPawn f, SwordMatchFighter? info, bool tagDrawn, Vector3 screen)
        {
            var tune = settings.Tune;
            if (tune == null || tune.Pips <= 0 || f.Pawn == null) return;
            // The host's meter is the fighter's own; a client's comes rounded in the text (taken half a point under it, so
            // a meter right on a pip's edge shows that pip, as the host's screen does, and not the next).
            float hurt = Authority ? f.Hurt : info.HasValue ? info.Value.Hurt - 0.5f : 0f;
            int lit = SwordRework.Pips(tune, hurt);
            float scale = Mathf.Clamp(Screen.height / 900f, .8f, 1.6f);
            float bottom;
            if (tagDrawn) bottom = Screen.height - screen.y - 24f * scale;   // the tag's top (MatchNameplate.Draw's 24 px)
            else
            {
                if (lit == 0 || !MatchNameplate.TryProject(cam, f.Pawn.bodies[(int)BodyId.Head].transform.position, out screen, f.Pawn.NameplateRise)) return;
                bottom = Screen.height - screen.y;
            }
            int n = tune.Pips;
            float pip = 7f * scale, gap = 3f * scale, rim = Mathf.Max(1f, scale);
            float x = screen.x - (n * pip + (n - 1) * gap) / 2f, y = bottom - gap - pip;
            Color on = Color.Lerp(PipLow, PipHigh, n > 1 ? (lit - 1) / (float)(n - 1) : 1f);
            if (lit >= n) on = Color.Lerp(on, Color.white, 0.3f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 8f)));   // full: it flickers
            float alpha = lit == 0 ? 0.55f : 1f;
            for (int i = 0; i < n; i++)
            {
                var r = new Rect(x + i * (pip + gap), y, pip, pip);
                var c = i < lit ? on : PipOff;
                Disc(new Rect(r.x - rim, r.y - rim, r.width + 2f * rim, r.height + 2f * rim), new Color(PipRim.r, PipRim.g, PipRim.b, PipRim.a * alpha));
                Disc(r, new Color(c.r, c.g, c.b, c.a * alpha));
            }
        }

        static void Disc(Rect r, Color c) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, r.height * .5f);

        // ---------------------------------------------------------------- the dock: Q, and the slots the clock opens

        /// <summary>Seconds until E opens (Unlocks); 0 when it is open - always in Classic.</summary>
        float EdgeLockLeft() =>
            settings.Rework && !SwordRework.EdgeOpen(settings, Clock) ? Mathf.Max(0.01f, (float)(settings.Tune.EdgeOpensAt - Clock)) : 0f;

        /// <summary>Seconds until the ultimate opens (확장판: 2:00); 0 when it is open.</summary>
        float UltLockLeft() =>
            SwordRework.UltOpen(settings, Clock) ? 0f : Mathf.Max(0.01f, (float)(settings.Tune.UltOpensAt - Clock));

        static readonly string[] percentText = new string[101];

        static string Percent(float gauge)
        {
            int p = Mathf.Clamp(Mathf.FloorToInt(gauge), 0, 100);
            return percentText[p] ?? (percentText[p] = p + "%");
        }

        /// <summary>The ultimate's slot (Q, left of E): with the gauge (다듬은 판) its share rising over the icon, without it
        /// (확장판) the cooldown's seconds as F and E show theirs; a pulsing glow when ready, a steady ring while it runs,
        /// locked with the time left until the clock opens it. No art yet: the piece on a dark square.</summary>
        void DrawUltSlot(Rect r, SwordFightPawn me, PieceKind piece, int team, bool alive, float s, float pulse)
        {
            var sk = me.Skills;
            var info = view.Find(me.Id);
            float gauge = Authority ? (sk != null ? sk.UltGauge : 0f) : info.HasValue ? info.Value.Ult : 0f;
            bool running = Authority ? sk != null && sk.UltActive : info.HasValue && info.Value.UltOn;
            float locked = UltLockLeft();
            // The same number Q itself asks for (review #9: 99.5 glowed a moment before Q worked).
            bool ready = gauge >= SwordFightSkills.UltFull && !running;
            // 2026-12-06 (UltBox): held or not - no cooldown to count, the slot only waits (quiet) for an item.
            bool byBox = settings.Has(SwordFeature.UltBox);
            var look = !alive ? SlotLook.Out : locked > 0f ? SlotLook.Locked : running ? SlotLook.Ready : ready ? SlotLook.Now
                : byBox ? SlotLook.Quiet : SlotLook.Cooling;
            bool byGauge = settings.Has(SwordFeature.UltGauge);
            float share = Mathf.Clamp01(gauge / 100f);
            float left = look == SlotLook.Locked ? locked
                : look == SlotLook.Cooling && !byGauge ? (1f - share) * Mathf.Max(0f, settings.Tune.UltCooldown) : 0f;
            Slot(r, null, piece, team, "Q", look, left, share, look == SlotLook.Now ? HudGoldText : HudGold, Loc.T(UltName(piece)), s, pulse);
            if (look == SlotLook.Cooling && byGauge)
            {
                Fill(new Rect(r.x, r.yMax - r.height * share, r.width, r.height * share), new Color(HudGold.r, HudGold.g, HudGold.b, .2f));
                Lit(r, Percent(gauge), displayStyle, 22f * s, HudIvory, TextAnchor.MiddleCenter, 2f);
            }
            // A deep ultimate waiting for its second press (the queen's next sword, the rook's pushing wall, the knight's
            // next leap). Only where the fight is run: a client has no such state, so it draws nothing.
            if (Authority && alive && sk != null && sk.DeepUltWantsAgain) DrawUltAgain(r, s, pulse, Loc.T("Q 다시"));
            // 2026-12-06 (RushUlt): a Pawn Rush ultimate under way says its keys (every PC: a client's from the text).
            else if (alive && sk != null && sk.RushUltOn) DrawUltAgain(r, s, pulse, Loc.T(SwordFightSkills.RushUltHow(piece)));
        }

        /// <summary>A line on a small gold plate under the Q slot's name, pulsing with the dock's glow ("Q 다시", or the keys of
        /// a Pawn Rush ultimate under way).</summary>
        void DrawUltAgain(Rect r, float s, float pulse, string text)
        {
            int bh = Px(18, s), ends = Mathf.CeilToInt(6f * s) + 1;
            float bw = Mathf.Round(Mathf.Max(52f * s, Measure(bodyStyle, text, 12f * s) + 16f * s));
            var plate = new Rect(Mathf.Round(r.center.x - bw / 2f), Mathf.Round(r.y + 109f * s), bw, bh);
            var old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * pulse);
            Sliced(plate, Baked("rw-again", () => Rounded(ends * 2 + 4, bh, 6f * s, HudGold, HudGold, 0f)), ends);
            Words(plate, text, bodyStyle, 12f * s, HudDark);
            GUI.color = old;
        }

        /// <summary>A slot the clock has not opened yet (Slot, SlotLook.Locked): "잠김" and the time until it opens.</summary>
        void LockedFace(Rect r, float left, float s)
        {
            int secs = Mathf.Max(0, Mathf.CeilToInt(left));
            Lit(new Rect(r.x, r.y + r.height * .12f, r.width, r.height * .3f), Loc.T("잠김"), bodyStyle, 11f * s, HudIvorySoft, TextAnchor.MiddleCenter);
            Lit(new Rect(r.x, r.y + r.height * .36f, r.width, r.height * .46f), $"{secs / 60}:{secs % 60:00}", displayStyle, 22f * s, HudIvory, TextAnchor.MiddleCenter, 2f);
        }

        /// <summary>The ultimate's name under its slot: 확장판's deep ones (DeepUlt), else the light ones (다듬은 판).</summary>
        static string UltName(PieceKind piece)
        {
            string name = SwordReworkNow.Has(SwordFeature.RushUlt) ? SwordFightSkills.RushUltName(piece)
                : SwordReworkNow.Has(SwordFeature.DeepUlt) ? SwordFightSkills.DeepUltName(piece) : SwordFightSkills.UltName(piece);
            return string.IsNullOrEmpty(name) ? "궁극기" : name;
        }
    }
}
