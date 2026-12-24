using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// JY-sword-rework (2026-12-05): the new versions' HUD (Core/SwordVariants.cs), IMGUI like the rest of the match's:
    /// <list type="bullet">
    /// <item>(R1019: no kicker over a time match's clock - its words ran past the plate) while a fall scores two, a pulsing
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
            StepUltHud();   // R1039: the ultimates' own glass, read once a frame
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
        /// locked with the time left until the clock opens it. Its picture (UltIcon); without one, the piece on a dark square.</summary>
        void DrawUltSlot(Rect r, SwordFightPawn me, PieceKind piece, int team, bool alive, float s, float pulse)
        {
            var sk = me.Skills;
            var info = view.Find(me.Id);
            float gauge = HudAuthority ? (sk != null ? sk.UltGauge : 0f) : info.HasValue ? info.Value.Ult : 0f;
            bool running = HudAuthority ? sk != null && sk.UltActive : info.HasValue && info.Value.UltOn;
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
            Slot(r, UltIcon(piece, team), piece, team, "Q", look, left, share, look == SlotLook.Now ? HudGoldText : HudGold, Loc.T(UltName(piece)), s, pulse);
            if (look == SlotLook.Cooling && byGauge)
            {
                Fill(new Rect(r.x, r.yMax - r.height * share, r.width, r.height * share), new Color(HudGold.r, HudGold.g, HudGold.b, .2f));
                Lit(r, Percent(gauge), displayStyle, 22f * s, HudIvory, TextAnchor.MiddleCenter, 2f);
            }
            // A deep ultimate waiting for its second press (the queen's next sword, the rook's pushing wall, the knight's
            // next leap). Only where the fight is run: a client has no such state, so it draws nothing.
            if (HudAuthority && alive && sk != null && sk.DeepUltWantsAgain) DrawUltAgain(r, s, pulse, Loc.T("Q 다시"));
            // (2026-12-06 RushUlt: a Pawn Rush ultimate under way said its keys on a gold plate here; R1039 moved them into
            // the control column, DrawDock.)
        }

        // ---------------------------------------------------------------- R1039: the ultimates' own glass

        // R1039 (사용자 12-09: "소드파이트 궁극기 UI 배치랑 디자인을 소드 파이트에서 쓰는 UI로 교체 하고 싶은데 시안 보여줘"
        // → canvas https://claude.ai/artifact/HeyztFFxHzZMWLhnYSikUX → "A안으로 해줘"): Pawn Rush's ultimate HUD is off in
        // the match (PawnRushSkillFx.SwordHud) and the ultimates are drawn here in the match's glass -
        //   the cast        the band stamp on every screen: the team's chip, "킹 워크!", whose;
        //   the plate       under the clock (its seam runs into it), between the rosters' rows: the ultimate's name (another
        //                   player's: theirs and its name), the seconds left and a draining line; gold glass for my own, a
        //                   sky sliver for an ally's, a red rim for an enemy's (spectators: gold); two at most, mine first;
        //   the chips       under my own plate: its progress (DriveLine's parts: 행렬 3명 · 충격파 2번 · 날린 적 1);
        //   the warning     under an enemy's plate, while it aims at the piece played here (red, the "2배" badge's look -
        //                   the locked rules keep danger warnings);
        //   the keys        the control column shows the ultimate's keys while it runs, F and E dimmed (DrawDock).

        readonly List<PawnRushSkillFx.SwordUlt> ultReads = new List<PawnRushSkillFx.SwordUlt>();
        readonly List<PawnRushSkillFx.SwordUlt> ultShown = new List<PawnRushSkillFx.SwordUlt>(2);
        readonly HashSet<object> ultStamped = new HashSet<object>();
        readonly List<string> ultChips = new List<string>();
        string ultChipsOf;

        /// <summary>Every frame (Update): this screen's ultimates read once, and each new one's stamp.</summary>
        void StepUltHud()
        {
            ultReads.Clear();
            if (rushFx == null || !rushFx.SwordHud || !RushOn || !Live(view.Phase))
            {
                ultStamped.Clear();
                return;
            }
            rushFx.SwordUltReadout(ultReads);
            for (int i = 0; i < ultReads.Count; i++)
                if (ultReads[i].playing && ultStamped.Add(ultReads[i].key)) StampUltCast(ultReads[i]);
            if (ultStamped.Count > ultReads.Count) ultStamped.RemoveWhere(UltGone);
        }

        bool UltGone(object key)
        {
            for (int i = 0; i < ultReads.Count; i++) if (ultReads[i].key == key) return false;
            return true;
        }

        /// <summary>The cast: the band stamp on the other screens, its title the ultimate's English name (R1039 이어서:
        /// "KING WALK"; the Korean name if it has none). The caster's own screen has Pawn Rush's typed neon call in its place
        /// (PawnRushSkillFx.SwordCallGui), so no stamp there.</summary>
        void StampUltCast(PawnRushSkillFx.SwordUlt u)
        {
            // R1106 (팀 12-16, 박승규: "소드 파이트에서 궁극기 인게임 화면 거슬림 (궁극기!는 필요시 지워도 됨)"): the band
            // across the middle of the other players' screens is gone - it covered the fight right when an ultimate starts.
            // The ultimate's own picture, sounds, the plates under the clock and the caster's call stay.
            if (!UltCastBand) return;
            var by = u.by;
            if (by == null || by == LocalPawn()) return;
            string name = SwordFightSkills.RushUltLabel(by.Piece);
            if (string.IsNullOrEmpty(name)) name = "궁극기";
            string title = !string.IsNullOrEmpty(u.call) ? u.call : Loc.F("{0}!", Loc.T(name));
            Stamp(title, Loc.F("{0}의 궁극기", by.DisplayName), 1.2f, 0f, Loc.T(by.Team == 1 ? "흑팀" : "백팀"), by.Team);
        }

        /// <summary>R1106: whether another player's ultimate stamps the "KING WALK / 누구의 궁극기" band on this screen (off).</summary>
        static readonly bool UltCastBand = false;

        enum UltSide { Own, Ally, Foe, Watcher }

        /// <summary>The plates under the clock, the chips under my own, the warning under an enemy's that aims at me.</summary>
        void DrawUltPlates(float w, float s)
        {
            if (ultReads.Count == 0 || !Live(view.Phase)) return;
            var me = LocalPawn();
            // Two at most: my own first, then the latest of the others.
            ultShown.Clear();
            for (int i = 0; i < ultReads.Count; i++) if (me != null && ultReads[i].by == me) { ultShown.Add(ultReads[i]); break; }
            for (int i = ultReads.Count - 1; i >= 0 && ultShown.Count < 2; i--) if (ultReads[i].by != me) ultShown.Add(ultReads[i]);

            int pw = Px(232, s), ph = Px(64, s);
            float gap = 12f * s, total = ultShown.Count * pw + (ultShown.Count - 1) * gap;
            float x = Mathf.Round(w * 0.5f - total / 2f), y = Mathf.Round(122f * s);
            var old = GUI.color;
            for (int i = 0; i < ultShown.Count; i++, x += pw + gap)
            {
                var u = ultShown[i];
                var side = me == null ? UltSide.Watcher : u.by == me ? UltSide.Own : me.Team == u.by.Team ? UltSide.Ally : UltSide.Foe;
                GUI.color = new Color(old.r, old.g, old.b, old.a * u.alpha);
                var plate = new Rect(x, y, pw, ph);
                DrawUltPlate(plate, u, side, s);
                float under = plate.yMax + 6f * s;
                if (side == UltSide.Own && u.playing) DrawUltChips(plate.center.x, under, u.line, s);
                if (!string.IsNullOrEmpty(u.warning)) DrawUltWarning(plate.center.x, under, u.warning, s);
            }
            GUI.color = old;
        }

        void DrawUltPlate(Rect r, PawnRushSkillFx.SwordUlt u, UltSide side, float s)
        {
            float lean = 12f * s, line = Mathf.Max(1f, 1.5f * s);
            int pw = (int)r.width, ph = (int)r.height;
            Texture2D tex;
            switch (side)
            {
                case UltSide.Ally:
                    tex = Baked("ult-ally", () => Slant(pw, ph, lean, line, HudGold, (a, b) => Color.Lerp(HudOursTint, HudGlass, a / 0.62f), -1, HudOurs, s));
                    break;
                case UltSide.Foe:
                    tex = Baked("ult-foe", () => Slant(pw, ph, lean, line, HudTheirs, (a, b) => Color.Lerp(HudTheirsTint, HudGlass, (1f - a) / 0.62f), 1, HudTheirs, s));
                    break;
                default:
                    tex = Baked("ult-own", () => Slant(pw, ph, lean, line, HudGold,
                        (a, b) => Color.Lerp(new Color(30 / 255f, 24 / 255f, 18 / 255f, .96f), new Color(14 / 255f, 12 / 255f, 10 / 255f, .96f), b)));
                    break;
            }
            Image(r, tex);
            string name = Loc.T(SwordFightSkills.RushUltLabel(u.by.Piece));
            string kicker = side == UltSide.Own ? name : Loc.F("{0}의 {1}", u.by.DisplayName, name);
            Words(new Rect(r.x + 18f * s, r.y + 7f * s, r.width - 36f * s, 16f * s), kicker, bodyStyle, Mathf.RoundToInt(11f * s),
                  side == UltSide.Foe ? HudTheirs : HudKick);
            bool late = u.playing && u.left <= 3f;
            Lit(new Rect(r.x, r.y + 21f * s, r.width, 32f * s), u.left.ToString("0.0"), displayStyle, 28f * s,
                side == UltSide.Foe ? HudIvory : late ? HudLate : HudGoldText, TextAnchor.MiddleCenter, 2f);
            var bar = new Rect(r.x + 24f * s, r.yMax - 9f * s, r.width - 48f * s, Mathf.Max(1f, 3f * s));
            Color tone = side == UltSide.Foe ? HudTheirs : side == UltSide.Ally ? HudOurs : HudGold;
            Fill(bar, new Color(tone.r, tone.g, tone.b, .2f));
            float k = u.total > 0f ? Mathf.Clamp01(u.left / u.total) : 0f;
            Fill(new Rect(bar.x, bar.y, Mathf.Round(bar.width * k), bar.height), tone);
        }

        /// <summary>My own ultimate's progress as small pills, its parts split from DriveLine (cut again only when it changes).</summary>
        void DrawUltChips(float cx, float y, string line, float s)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (line != ultChipsOf)
            {
                ultChipsOf = line;
                ultChips.Clear();
                foreach (var part in line.Split('·'))
                {
                    string p = part.Trim();
                    if (p.Length > 0) ultChips.Add(p);
                }
            }
            float size = 11f * s, pad = 9f * s, gap = 6f * s, total = 0f;
            for (int i = 0; i < ultChips.Count; i++) total += Measure(bodyStyle, ultChips[i], size) + 2f * pad + (i > 0 ? gap : 0f);
            int bh = Px(20, s), ends = Mathf.CeilToInt(7f * s) + 1;
            var pill = Baked("ult-chip", () => Rounded(ends * 2 + 4, bh, 7f * s, new Color(20 / 255f, 13 / 255f, 8 / 255f, .85f), HudLineSoft, Mathf.Max(1f, s)));
            float x = Mathf.Round(cx - total / 2f);
            for (int i = 0; i < ultChips.Count; i++)
            {
                float cw = Mathf.Round(Measure(bodyStyle, ultChips[i], size) + 2f * pad);
                var r = new Rect(x, Mathf.Round(y), cw, bh);
                Sliced(r, pill, ends);
                Words(r, ultChips[i], bodyStyle, size, HudIvory);
                x += cw + gap;
            }
        }

        /// <summary>An enemy ultimate aiming at the piece played here: a pulsing red line (the locked rules keep it).</summary>
        void DrawUltWarning(float cx, float y, string text, float s)
        {
            text = Loc.T(text);
            float pulse = 0.7f + 0.3f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f));
            int bh = Px(26, s), ends = Mathf.CeilToInt(7f * s) + 1;
            float bw = Mathf.Round(Measure(bodyStyle, text, 12f * s) + 28f * s);
            var r = new Rect(Mathf.Round(cx - bw / 2f), Mathf.Round(y), bw, bh);
            var old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * pulse);
            Sliced(r, Baked("ult-warn", () => Rounded(ends * 2 + 4, bh, 7f * s, new Color(58 / 255f, 14 / 255f, 10 / 255f, .92f), HudLate, Mathf.Max(1f, 1.5f * s))), ends);
            Words(r, text, bodyStyle, 12f * s, HudLate);
            GUI.color = old;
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
            string name = SwordReworkNow.Has(SwordFeature.RushUlt) ? SwordFightSkills.RushUltLabel(piece)
                : SwordReworkNow.Has(SwordFeature.DeepUlt) ? SwordFightSkills.DeepUltName(piece) : SwordFightSkills.UltName(piece);
            return string.IsNullOrEmpty(name) ? "궁극기" : name;
        }
    }
}
