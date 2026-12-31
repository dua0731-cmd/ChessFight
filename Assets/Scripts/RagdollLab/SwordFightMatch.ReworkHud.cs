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
            Tag(clock.center.x, clock.yMax + 6f * s, Loc.T("2배"), HudGlass.Wood.Red, Color.white, 13f, s, pulse);
        }

        /// <summary>A short line on a small leaning plate, its middle at <paramref name="cx"/>.</summary>
        static void Tag(float cx, float y, string text, HudGlass.Wood wood, Color ink, float size, float s, float alpha = 1f, Color? edge = null)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(text)) return;
            float wide = HudGlass.Width(text, HudGlass.Body, size * s, true) + 24f * s, tall = Mathf.Round((size + 11f) * s);
            var r = new Rect(Mathf.Round(cx - wide * .5f), Mathf.Round(y), wide, tall);
            var old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * alpha);
            HudGlass.Dusk(r, 5f * s, 2.5f * s, .4f);
            if (edge != null) HudGlass.Framed(r, wood, edge.Value, 1.5f * s, s);
            else HudGlass.Plate(r, wood, s);
            HudGlass.Text(r, text, HudGlass.Body, size * s, ink, TextAnchor.MiddleCenter, true);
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

        /// <summary>Minutes and seconds ("1:05").</summary>
        static string Clocked(float left)
        {
            int secs = Mathf.Max(0, Mathf.CeilToInt(left));
            return $"{secs / 60}:{secs % 60:00}";
        }

        /// <summary>The ultimate's tile (Q, left of E): with the gauge (다듬은 판, 확정판) its share rising over the picture, without it
        /// (확장판) the cooldown's seconds as F and E show theirs; glowing when ready and while it runs, locked with the time left until
        /// the clock opens it. Its picture is UltIcon's; without one, the piece.</summary>
        void DrawUltSlot(Rect r, SwordFightPawn me, PieceKind piece, int team, bool alive, float s)
        {
            var sk = me.Skills;
            var info = view.Find(me.Id);
            float gauge = HudAuthority ? (sk != null ? sk.UltGauge : 0f) : info.HasValue ? info.Value.Ult : 0f;
            bool running = HudAuthority ? sk != null && sk.UltActive : info.HasValue && info.Value.UltOn;
            float locked = UltLockLeft(), share = Mathf.Clamp01(gauge / 100f);
            // The same number Q itself asks for (review #9: 99.5 glowed a moment before Q worked).
            bool ready = gauge >= SwordFightSkills.UltFull && !running;
            // 2026-12-06 (UltBox): held or not - no cooldown to count, the slot only waits (quiet) for an item.
            bool byBox = settings.Has(SwordFeature.UltBox), byGauge = settings.Has(SwordFeature.UltGauge), waits = !ready && !running;
            string middle = locked > 0f ? Loc.T("잠김") : !waits || byBox ? null : byGauge ? Percent(gauge) : Seconds((1f - share) * Mathf.Max(0f, settings.Tune.UltCooldown));
            HudSkill.Draw(r, new HudSkill.View
            {
                Icon = UltIcon(piece, team), Blank = piece, Team = team, Key = GamePad.UltimateName, Name = Loc.T(UltName(piece)),
                Look = !alive ? HudSkill.Look.Out : locked > 0f ? HudSkill.Look.Locked : running ? HudSkill.Look.Running : ready ? HudSkill.Look.Now
                    : byBox ? HudSkill.Look.Quiet : HudSkill.Look.Cooling,
                Middle = middle, Small = locked > 0f ? Clocked(locked) : null, Done = waits && locked <= 0f ? share : 0f, Pop = Popped(1, waits)
            }, s);
            // A deep ultimate waiting for its second press (the queen's next sword, the rook's pushing wall, the knight's
            // next leap). Only where the fight is run: a client has no such state, so it draws nothing.
            if (HudAuthority && alive && sk != null && sk.DeepUltWantsAgain)
                Tag(r.center.x, r.y - 32f * s, GamePad.Showing ? Loc.F("{0} 다시", GamePad.UltimateName) : Loc.T("Q 다시"), HudGlass.Wood.Gold, HudGlass.Ink, 11f, s, 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)));
            // (2026-12-06 RushUlt: a Pawn Rush ultimate under way said its keys on a gold plate here; R1039 moved them into
            // the controls, DrawDock.)
        }

        // ---------------------------------------------------------------- R1039: the ultimates' own glass

        // R1039 (사용자 12-09: "소드파이트 궁극기 UI 배치랑 디자인을 소드 파이트에서 쓰는 UI로 교체 하고 싶은데 시안 보여줘"
        // → canvas https://claude.ai/artifact/HeyztFFxHzZMWLhnYSikUX → "A안으로 해줘"): Pawn Rush's ultimate HUD is off in
        // the match (PawnRushSkillFx.SwordHud) and the ultimates are drawn here in the match's own look (R1185: its plates of wood) -
        //   the cast        the band stamp on every screen: the team's chip, "킹 워크!", whose;
        //   the plate       under the clock and the rosters' rows: the ultimate's name (another player's: theirs and its name),
        //                   the seconds left and a draining gauge; an amber frame for my own (and for spectators), a sky one
        //                   for an ally's, red wood for an enemy's; two at most, mine first;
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
            if (rushFx != null) rushFx.SwordCallOff = !Live(view.Phase);   // R1236: the winner's stamp has the call's place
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
            if (ultReads.Count == 0 || !Live(view.Phase) || Event.current.type != EventType.Repaint) return;
            var me = LocalPawn();
            // Two at most: my own first, then the latest of the others.
            ultShown.Clear();
            for (int i = 0; i < ultReads.Count; i++) if (me != null && ultReads[i].by == me) { ultShown.Add(ultReads[i]); break; }
            for (int i = ultReads.Count - 1; i >= 0 && ultShown.Count < 2; i--) if (ultReads[i].by != me) ultShown.Add(ultReads[i]);

            float pw = 214f * s, ph = Mathf.Round(56f * s);
            float gap = 16f * s, total = ultShown.Count * pw + (ultShown.Count - 1) * gap;
            float x = Mathf.Round(w * 0.5f - total / 2f), y = Mathf.Round(106f * s);
            var old = GUI.color;
            for (int i = 0; i < ultShown.Count; i++, x += pw + gap)
            {
                var u = ultShown[i];
                var side = me == null ? UltSide.Watcher : u.by == me ? UltSide.Own : me.Team == u.by.Team ? UltSide.Ally : UltSide.Foe;
                GUI.color = new Color(old.r, old.g, old.b, old.a * u.alpha);
                var plate = new Rect(x, y, pw, ph);
                DrawUltPlate(plate, u, side, s);
                float under = plate.yMax + 7f * s;
                if (side == UltSide.Own && u.playing) DrawUltChips(plate.center.x, under, u.line, s);
                if (!string.IsNullOrEmpty(u.warning)) DrawUltWarning(plate.center.x, under, u.warning, s);
            }
            GUI.color = old;
        }

        static void DrawUltPlate(Rect r, PawnRushSkillFx.SwordUlt u, UltSide side, float s)
        {
            bool foe = side == UltSide.Foe, late = u.playing && u.left <= 3f;
            HudGlass.Dusk(r, 7f * s, 4f * s, .45f);
            HudGlass.Framed(r, foe ? HudGlass.Wood.Red : HudGlass.Wood.Ebony, foe ? HudGlass.Theirs : side == UltSide.Ally ? HudGlass.Ours : HudGlass.Amber, 1.6f * s, s);
            string name = Loc.T(SwordFightSkills.RushUltLabel(u.by.Piece)), seconds = u.left.ToString("0.0");
            if (side != UltSide.Own) name = Loc.F("{0}의 {1}", u.by.DisplayName, name);
            name = HudGlass.Fit(name, r.width - 30f * s, 11.4f * s);
            HudGlass.Text(new Rect(r.x, r.y + 4f * s, r.width, 17f * s), name, HudGlass.Body, 11.4f * s, foe ? HudIvory : HudGlass.Cream, TextAnchor.MiddleCenter, true);
            HudGlass.Text(new Rect(r.x, r.y + 19f * s, r.width, 26f * s), seconds, HudGlass.Display(seconds), 23f * s, foe ? Color.white : late ? HudGlass.Late : HudGlass.Amber);
            HudGlass.Gauge(new Rect(r.x + 24f * s, r.yMax - 10f * s, r.width - 48f * s, 4f * s), u.total > 0f ? Mathf.Clamp01(u.left / u.total) : 0f,
                           foe ? HudGlass.Theirs : side == UltSide.Ally ? HudGlass.Ours : HudGlass.Amber, s, 0f, HudGlass.Lean);
        }

        /// <summary>My own ultimate's progress as small plates, its parts split from DriveLine (cut again only when it changes).</summary>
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
            float gap = 7f * s, total = -gap;
            for (int i = 0; i < ultChips.Count; i++) total += HudGlass.Width(ultChips[i], HudGlass.Body, 11f * s, true) + 24f * s + gap;
            float x = cx - total / 2f;
            for (int i = 0; i < ultChips.Count; i++)
            {
                float wide = HudGlass.Width(ultChips[i], HudGlass.Body, 11f * s, true) + 24f * s;
                Tag(x + wide * .5f, y, ultChips[i], HudGlass.Wood.Ebony, HudIvory, 11f, s);
                x += wide + gap;
            }
        }

        /// <summary>An enemy ultimate aiming at the piece played here: a pulsing red line (the locked rules keep it).</summary>
        static void DrawUltWarning(float cx, float y, string text, float s) =>
            Tag(cx, y, Loc.T(text), HudGlass.Wood.Red, Color.white, 13f, s, 0.75f + 0.25f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)), HudGlass.Theirs);

        /// <summary>The ultimate's name under its slot: 확장판's deep ones (DeepUlt), else the light ones (다듬은 판).</summary>
        static string UltName(PieceKind piece)
        {
            string name = SwordReworkNow.Has(SwordFeature.RushUlt) ? SwordFightSkills.RushUltLabel(piece)
                : SwordReworkNow.Has(SwordFeature.DeepUlt) ? SwordFightSkills.DeepUltName(piece) : SwordFightSkills.UltName(piece);
            return string.IsNullOrEmpty(name) ? "궁극기" : name;
        }
    }
}
