using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The match HUD, laid out on 1280 x 720 and scaled with the screen's height. R1008 (user 12-05, the canvas "B안 3차") gave it its
    /// parts; R1185 (dy 12-28, "비스듬한 호두나무") drew them again with the plates both modes share (Game/HudGlass.Wood.cs, HudSkill.cs):
    /// <list type="bullet">
    /// <item>the score at the top as a chess clock: this player's side always on the left on ivory, the other on the right on brown, the
    /// words only "백팀" / "흑팀" with the king (user: "우리팀 상대팀 색 구분해 글로 쓰지는 마"), the time between them in an amber
    /// frame, red in the last 30 s and in sudden death;</item>
    /// <item>under each plate that side's pieces on the board's squares, mine in an amber frame, a piece that is out dim with the
    /// seconds until it is back;</item>
    /// <item>the fall log at the top right: a leaning row per fall (who, the skill's picture or a sword, who fell), ivory when this
    /// player made it and red when it is this player's own; five at most, each fading after FeedLife;</item>
    /// <item>the big stamp on a diagonal band with the king and "백팀 +1" over it on a fall - only the falls this player made or took and
    /// the skills' named moments; its shape is the user's (R1206: "모양은 그대로 두고 색을 좀 조정해서");</item>
    /// <item>at the bottom right the skills' tiles, the same as Pawn Rush's, and to their left the controls drawn as a mouse with its
    /// button lit (user 12-05, 12-18: the cut; an ultimate's keys while it runs);</item>
    /// <item>while out: "3초 뒤 돌아옵니다" with a ring round the piece, and who did it.</item>
    /// </list>
    /// The name tags over the heads stay as they were (user 12-05: "이름표는 바꾸면 안된다").
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        static readonly Color HudIvory = HudGlass.Ivory, HudStampDrop = SwordFightShapes.Hex("#3a2610"),
            HudStampTitle = SwordFightShapes.Hex("#f6d99a"), HudStampLine = new Color(224 / 255f, 184 / 255f, 112 / 255f, .62f);   // R1206: the big stamp's gold

        /// <summary>The canvas is 1280 x 720; everything scales with the screen's height.</summary>
        static float HudScale(float h) => Mathf.Clamp(h / 720f, 0.7f, 2.4f);

        float glassScale = -1f;
        readonly Dictionary<string, Texture2D> glass = new Dictionary<string, Texture2D>();

        /// <summary>A new screen height drops the baked textures (they are baked at the pixel size they are drawn).</summary>
        void GlassScale(float s)
        {
            if (Mathf.Abs(s - glassScale) < 0.0005f) return;
            DropGlass();
            glassScale = s;
        }

        void DropGlass()
        {
            foreach (var t in glass.Values) if (t != null) Destroy(t);
            glass.Clear();
        }

        Texture2D Baked(string key, Func<Texture2D> make)
        {
            if (!glass.TryGetValue(key, out var t) || t == null) glass[key] = t = make();
            return t;
        }

        // ---------------------------------------------------------------- baking

        static Texture2D NewTex(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        /// <summary>A strip whose alpha follows profile(0..1 along it); vertical strips run top to bottom.</summary>
        static Texture2D Strip(int length, bool vertical, Color colour, Func<float, float> profile)
        {
            var t = vertical ? NewTex(1, length) : NewTex(length, 1);
            for (int i = 0; i < length; i++)
            {
                var c = colour;
                c.a *= profile((i + 0.5f) / length);
                if (vertical) t.SetPixel(0, length - 1 - i, c); else t.SetPixel(i, 0, c);
            }
            t.Apply();
            return t;
        }

        static Texture2D VignetteTex()
        {
            const int n = 128;
            var t = NewTex(n, n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = new Vector2((x + 0.5f) / n - 0.5f, (y + 0.5f) / n - 0.5f).magnitude / (0.5f * 1.41421f);
                    t.SetPixel(x, y, new Color(0f, 0f, 0f, 0.6f * Mathf.Clamp01((r - 0.5f) / 0.5f)));
                }
            t.Apply();
            return t;
        }

        // ---------------------------------------------------------------- icons

        static readonly Dictionary<string, Texture2D> hudIcons = new Dictionary<string, Texture2D>();
        static readonly HashSet<string> hudIconsMissing = new HashSet<string>();

        static Texture2D LoadIcon(string path)
        {
            if (hudIcons.TryGetValue(path, out var t) && t != null) return t;
            if (hudIconsMissing.Contains(path)) return null;
            t = Resources.Load<Texture2D>(path);
            if (t == null)
            {
                hudIconsMissing.Add(path);
                Debug.LogWarning("[소드 파이트 HUD] 아이콘이 없습니다: Resources/" + path);
                return null;
            }
            hudIcons[path] = t;
            return t;
        }

        /// <summary>The lobby's chess icons (Resources/Loading/ChessIcons), the name tags' own drawing if one is missing.</summary>
        static Texture2D ChessIcon(PieceKind kind, int team)
        {
            var t = LoadIcon("Loading/ChessIcons/" + kind + (team == 1 ? "_Black" : "_White"));
            return t != null ? t : MatchNameplate.Icon(kind, team != 1);
        }

        /// <summary>R1008: the skill icons, a set a team (R1163: drawn by Tools/SkillIcons/sword-icons.html), in
        /// Resources/SwordFightSkillIcons. Null for a piece with no such skill (the pawn).</summary>
        static Texture2D SkillIcon(PieceKind kind, bool edge, int team)
        {
            string file = CodexSkillMedia.SwordFile(kind, edge ? SwordSlot.Edge : SwordSlot.Skill);
            return file == null ? null : LoadIcon("SwordFightSkillIcons/" + (team == 1 ? "Black/" : "White/") + file);
        }

        /// <summary>2026-12-31: the third skill's picture, drawn with the others (Tools/SkillIcons/sword-icons.html).</summary>
        static Texture2D ThirdIcon(PieceKind kind, int team)
        {
            string file = CodexSkillMedia.SwordFile(kind, SwordSlot.Third);
            return file == null ? null : LoadIcon("SwordFightSkillIcons/" + (team == 1 ? "Black/" : "White/") + file);
        }

        /// <summary>R1163: the ultimate's picture, a set a team (CodexSkillMedia's names). Null for the pawn, and for the
        /// versions whose ultimate is not the Pawn Rush one it shows.</summary>
        static Texture2D UltIcon(PieceKind kind, int team)
        {
            string file = SwordReworkNow.Has(SwordFeature.RushUlt) ? CodexSkillMedia.SwordUltFile(kind) : null;
            return file == null ? null : LoadIcon("SwordFightSkillIcons/" + (team == 1 ? "Black/" : "White/") + file);
        }

        // ---------------------------------------------------------------- small drawing helpers

        /// <summary>A texture stretched over the rect, darkened by brightness (IMGUI has no grey-out), under GUI.color's alpha.</summary>
        static void Image(Rect r, Texture tex, float brightness = 1f, float alpha = 1f, ScaleMode mode = ScaleMode.StretchToFill)
        {
            if (tex == null || Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = new Color(brightness, brightness, brightness, alpha * old.a);
            GUI.DrawTexture(r, tex, mode);
            GUI.color = old;
        }

        /// <summary>A chess icon kept to its own shape inside the rect (the name tags' drawing is 40 x 64).</summary>
        static void Icon(Rect r, Texture tex, float brightness = 1f, float alpha = 1f) => Image(r, tex, brightness, alpha, ScaleMode.ScaleToFit);

        float Measure(GUIStyle style, string text, float size)
        {
            style.fontSize = Mathf.Max(1, Mathf.RoundToInt(size));
            return style.CalcSize(new GUIContent(text)).x;
        }

        /// <summary>A line of text with a soft dark copy under it (the canvas's text-shadow).</summary>
        void Lit(Rect r, string text, GUIStyle style, float size, Color colour, TextAnchor anchor, float drop = 1f, float alpha = 1f)
        {
            var old = GUI.color;
            Text(new Rect(r.x, r.y + drop, r.width, r.height), text, style, Mathf.RoundToInt(size), new Color(0f, 0f, 0f, 0.75f * alpha * colour.a * old.a), anchor);
            Text(r, text, style, Mathf.RoundToInt(size), HudGlass.Lettered(colour, colour.a * alpha * old.a), anchor);
        }

        // ---------------------------------------------------------------- the score, the clock, the rosters

        void DrawScoreGlass(float w, float s, int myTeam)
        {
            if (Event.current.type != EventType.Repaint) return;
            float cx = Mathf.Round(w * 0.5f), side = 154f * s, tall = 46f * s, lap = 3f * s;
            var clock = new Rect(cx - 51f * s, 12f * s, 102f * s, 54f * s);
            ScoreSide(new Rect(clock.x - side + lap, 16f * s, side, tall), true, myTeam, myTeam == 1 ? view.Black : view.White, s);
            ScoreSide(new Rect(clock.xMax - lap, 16f * s, side, tall), false, 1 - myTeam, myTeam == 1 ? view.White : view.Black, s);

            // The clock: an amber frame, red in the last 30 s (the ticks of the last 10 are StepClockSound's).
            bool sudden = view.Phase == SwordPhase.SuddenDeath, late = sudden || (view.Phase == SwordPhase.Playing && Remaining <= 30f);
            HudGlass.Dusk(clock, 8f * s, 4f * s, .5f);
            HudGlass.Framed(clock, HudGlass.Wood.Ebony, late ? HudGlass.Late : HudGlass.Amber, 2f * s, s);
            // JY-sword-rework: a time match has no target, so no small line - R1019 (2026-12-07, the user: "글이 삐져 나와서 글은
            // 지워줘"): its "4분 · 더 많이 떨어뜨리면 승리" ran past the plate even shrunk, so the plate shows the time alone.
            bool line = !(settings.Rework && !sudden && settings.Target <= 0);
            int left = Mathf.Max(0, Mathf.CeilToInt(Remaining));
            string time = sudden ? Loc.T("서든데스") : $"{left / 60}:{left % 60:00}";
            var face = HudGlass.Display(time);
            float size = (sudden ? 19f : line ? 27f : 31f) * s, room = clock.width - 18f * s, need = HudGlass.Width(time, face, size);
            if (need > room) size *= room / need;
            HudGlass.Text(line ? new Rect(clock.x, clock.y + 3f * s, clock.width, 33f * s) : clock, time, face, size, late ? HudGlass.Late : HudIvory);
            if (line)
                HudGlass.Text(new Rect(clock.x - 2f * s, clock.y + 34f * s, clock.width - 4f * s, 15f * s), Loc.F("먼저 {0}점", sudden ? 1 : settings.Target),
                              HudGlass.Body, 10f * s, HudGlass.Soft, TextAnchor.MiddleCenter, true);
            if (settings.Rework) DrawDoubleBadge(clock, s);   // JY-sword-rework: "2배" while a fall scores two
            if (settings.Rework) DrawBoxCount(clock, s);      // 2026-12-06 (UltBox): falls until the next box
        }

        // One side's words and score on its plate: [king] 흑팀  5 on the left, 7  백팀 [king] on the right.
        void ScoreSide(Rect plate, bool ours, int team, int score, float s)
        {
            HudGlass.Dusk(plate, 8f * s, 4f * s, .45f);
            HudGlass.Plate(plate, ours ? HudGlass.Wood.Ivory : HudGlass.Wood.Brown, s, 3f * s);
            float strip = 4f * s;
            HudGlass.Slant(new Rect(ours ? plate.x : plate.xMax - strip, plate.y, strip, plate.height), plate, HudGlass.Lean, ours ? HudGlass.Ours : HudGlass.Theirs);
            string label = team == 1 ? Loc.T("흑팀") : Loc.T("백팀"), number = score.ToString();
            var ink = ours ? HudGlass.Ink : Color.white;
            var face = HudGlass.Display(number);
            float square = 26f * s, high = plate.height - 3f * s, nw = HudGlass.Width(number, face, 35f * s), words = 12.6f * s;
            var king = new Rect(ours ? plate.x + 14f * s : plate.xMax - 14f * s - square, plate.y + (high - square) * .5f, square, square);
            HudGlass.OnSquare(king, PieceKind.King, team, s);
            var at = ours ? new Rect(plate.xMax - 20f * s - nw, plate.y, nw + 4f * s, high) : new Rect(plate.x + 18f * s, plate.y, nw + 4f * s, high);
            HudGlass.Text(at, number, face, 35f * s, ink, TextAnchor.MiddleLeft);
            float room = ours ? at.x - king.xMax - 14f * s : king.x - at.xMax - 12f * s, need = HudGlass.Width(label, HudGlass.Body, words, true);
            if (need > room) words *= room / need;
            HudGlass.Text(ours ? new Rect(king.xMax + 8f * s, plate.y, room + 4f, high) : new Rect(king.x - 8f * s - room - 4f, plate.y, room + 4f, high),
                          label, HudGlass.Body, words, ink, ours ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, true);
        }

        readonly List<SwordMatchFighter> rosterOurs = new List<SwordMatchFighter>(), rosterTheirs = new List<SwordMatchFighter>();

        /// <summary>Under each plate its side's pieces on their squares: mine last on the left (next to the clock), a piece that is
        /// out dim with its seconds.</summary>
        void DrawRosters(float w, float s, int myTeam)
        {
            // R1019 (2026-12-07, the user: "위에 UI랑 겹치는데 기물 모양 아이콘 지워줘"): while 확장판's box count shows
            // under the clock (DrawBoxCount, as wide as its words) it sits on the pieces next to the clock - the row goes.
            if (Event.current.type != EventType.Repaint || (BoxesOn && Live(view.Phase))) return;
            rosterOurs.Clear();
            rosterTheirs.Clear();
            SwordMatchFighter? self = null;
            foreach (var f in view.Fighters)
            {
                if (!game.Fighters.TryGetValue(f.Id, out var fighter) || fighter == null) continue;
                if (f.Id == game.LocalId) { self = f; continue; }
                (fighter.Pawn.Team == myTeam ? rosterOurs : rosterTheirs).Add(f);
            }
            if (self.HasValue) rosterOurs.Add(self.Value);
            float cx = Mathf.Round(w * 0.5f), size = 23f * s, step = 27f * s, y = Mathf.Round(73f * s);
            float x = cx - 33f * s - size - (rosterOurs.Count - 1) * step;
            foreach (var f in rosterOurs) { RosterPiece(new Rect(x, y, size, size), f, myTeam, s); x += step; }
            x = cx + 33f * s;
            foreach (var f in rosterTheirs) { RosterPiece(new Rect(x, y, size, size), f, 1 - myTeam, s); x += step; }
        }

        void RosterPiece(Rect r, SwordMatchFighter f, int team, float s)
        {
            bool waiting = view.Phase == SwordPhase.Pick && !f.Picked, away = !f.Alive && Live(view.Phase);
            float rim = Mathf.Max(1f, Mathf.Round((f.Id == game.LocalId ? 2f : 1.2f) * s));
            HudGlass.Dusk(r, 4f * s, 2f * s, .4f);
            HudGlass.Slant(new Rect(r.x - rim, r.y - rim, r.width + 2f * rim, r.height + 2f * rim), HudGlass.Lean, f.Id == game.LocalId ? HudGlass.Amber : HudGlass.Ebony);
            HudGlass.OnSquare(r, waiting ? PieceKind.Pawn : f.Piece, team, s, waiting ? .6f : 1f);
            if (!away) return;
            HudGlass.Slant(r, HudGlass.Lean, HudGlass.Alpha(HudGlass.Ebony, .72f));
            string left = Mathf.Max(1, Mathf.CeilToInt(LeftFor(f))).ToString();
            HudGlass.Text(r, left, HudGlass.Display(left), 14f * s, Color.white);
        }

        // ---------------------------------------------------------------- the fall log

        struct FeedRow
        {
            public float At;
            public ulong Victim, Credit;
            public string VictimName, CreditName, Means;
            public PieceKind VictimPiece, CreditPiece, CausePiece;
            public int VictimTeam, CreditTeam;
            public SwordCause Cause;
        }

        const float FeedLife = 8f;
        const int FeedMax = 5;
        readonly List<FeedRow> feedRows = new List<FeedRow>();

        void AddFeedRow(SwordFeed e)
        {
            game.Fighters.TryGetValue(e.Victim, out var victim);
            SwordFightPawn credit = null;
            if (e.Credit != 0) game.Fighters.TryGetValue(e.Credit, out credit);
            feedRows.Insert(0, new FeedRow
            {
                At = Time.time,
                Victim = e.Victim, Credit = e.Credit,
                VictimName = NameOf(e.Victim), CreditName = e.Credit == 0 ? "" : NameOf(e.Credit),
                VictimPiece = victim != null && victim.Pawn != null ? victim.Pawn.Piece : PieceKind.Pawn,
                CreditPiece = credit != null && credit.Pawn != null ? credit.Pawn.Piece : (PieceKind)e.CausePiece,
                VictimTeam = e.VictimTeam,
                CreditTeam = credit != null && credit.Pawn != null ? credit.Pawn.Team : 1 - e.VictimTeam,
                Cause = e.Cause, CausePiece = (PieceKind)e.CausePiece, Means = CauseShown(e),
            });
            if (feedRows.Count > FeedMax) feedRows.RemoveRange(FeedMax, feedRows.Count - FeedMax);
        }

        /// <summary>The picture of what did it; null for the sword alone (a small sword is drawn).</summary>
        static Texture2D CauseMark(FeedRow row) => row.Cause switch
        {
            SwordCause.Skill => SkillIcon(row.CausePiece, false, row.CreditTeam),
            SwordCause.Edge => SkillIcon(row.CausePiece, true, row.CreditTeam),
            SwordCause.Collapse => SkillIcon(PieceKind.Rook, true, row.CreditTeam),
            SwordCause.Third => ThirdIcon(row.CausePiece, row.CreditTeam),
            // JY-sword-rework: the board shows a rook, an ultimate without a picture its piece.
            SwordCause.Ultimate => UltIcon(row.CausePiece, row.CreditTeam) ?? ChessIcon(row.CausePiece, row.CreditTeam),
            SwordCause.Board => ChessIcon(PieceKind.Rook, row.CreditTeam),
            _ => null,
        };

        void DrawFeed(float w, float s)
        {
            for (int i = feedRows.Count - 1; i >= 0; i--)
                if (Time.time - feedRows[i].At > FeedLife) feedRows.RemoveAt(i);
            if (feedRows.Count == 0 || Event.current.type != EventType.Repaint) return;
            // R1100: under the performance line top right while it is up (PerfLine, only for who switched it on).
            float tall = 25f * s, y = Mathf.Round(16f * s + PerfLine.Drop), right = w - 18f * s;
            float size = 11.6f * s, square = 18f * s, gap = 6f * s, pad = 11f * s, most = 128f * s;
            string alone = Loc.T("스스로 떨어짐");
            for (int i = 0; i < feedRows.Count; i++)
            {
                var row = feedRows[i];
                bool self = row.Credit == 0, byMe = !self && row.Credit == game.LocalId, ofMe = row.Victim == game.LocalId;
                float alpha = (i < 3 ? 1f : i == 3 ? 0.85f : 0.7f) * Mathf.Clamp01(FeedLife - (Time.time - row.At));
                if (alpha <= 0f) continue;
                string victim = HudGlass.Fit(row.VictimName, most, size), credit = self ? alone : HudGlass.Fit(row.CreditName, most, size);
                float vw = HudGlass.Width(victim, HudGlass.Body, size, true), cw = HudGlass.Width(credit, HudGlass.Body, size, true);
                float wide = 2f * pad + square + gap + vw + gap + cw + (self ? 0f : 3f * gap + 2f * square);
                var r = new Rect(Mathf.Round(right - wide), y, wide, tall);
                y += tall + 5f * s;
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                HudGlass.Dusk(r, 5f * s, 2.5f * s, .4f);
                if (byMe) HudGlass.Framed(r, HudGlass.Wood.Ivory, HudGlass.Amber, 1.5f * s, s);
                else HudGlass.Plate(r, ofMe ? HudGlass.Wood.Red : HudGlass.Wood.Ebony, s);
                var ink = byMe ? HudGlass.Ink : Color.white;
                float x = r.x + pad;
                if (!self)
                {
                    HudGlass.OnSquare(new Rect(x, r.center.y - square * .5f, square, square), row.CreditPiece, row.CreditTeam, s);
                    x += square + gap;
                    HudGlass.Text(new Rect(x, r.y, cw + 4f, tall), credit, HudGlass.Body, size, ink, TextAnchor.MiddleLeft, true);
                    x += cw + gap;
                    var mark = new Rect(x, r.center.y - square * .5f, square, square);
                    var picture = CauseMark(row);
                    if (picture != null) HudGlass.LeanPicture(mark, picture, .102f, 1f, HudGlass.Ebony, 1.2f * s);
                    else HudGlass.Sign(mark, HudGlass.Mark.Sword, byMe ? HudGlass.InkSoft : HudGlass.Cream);
                    x += square + gap;
                }
                HudGlass.OnSquare(new Rect(x, r.center.y - square * .5f, square, square), row.VictimPiece, row.VictimTeam, s);
                x += square + gap;
                HudGlass.Text(new Rect(x, r.y, vw + 4f, tall), victim, HudGlass.Body, size, ink, TextAnchor.MiddleLeft, true);
                if (self) HudGlass.Text(new Rect(x + vw + gap, r.y, cw + 4f, tall), alone, HudGlass.Body, size, ofMe ? HudGlass.Cream : HudGlass.Soft, TextAnchor.MiddleLeft, true);
                GUI.color = old;
            }
        }

        // ---------------------------------------------------------------- the big stamp

        /// <summary>The stamp on a diagonal glass band between two gold hairlines (the canvas's "장외!"): an optional small line
        /// over the title ("백팀 +1" with the king, no box round it since R1206), the title in the title face, a line under it. It pops in from 1.8x and
        /// fades at the end as before.</summary>
        void BandStamp(float w, float h, string title, string sub, float u, string chip, int chipTeam)
        {
            if (string.IsNullOrEmpty(title) || u < 0f || u > 1f) return;
            float s = HudScale(h);
            float sc = 1f, op = 1f;
            if (u < 0.12f) { float q = u / 0.12f; sc = 1.8f - 0.85f * q; op = q; }
            else if (u < 0.2f) sc = 0.95f + 0.05f * (u - 0.12f) / 0.08f;
            else if (u > 0.82f) op = 1f - (u - 0.82f) / 0.18f;
            var pivot = new Vector2(w * 0.5f, h * 0.41f);
            var saved = GUI.matrix;
            var oldColour = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, op);
            // The band and its hairlines tilt; they do not pop (only the words do).
            GUIUtility.RotateAroundPivot(-7f, pivot);
            var band = new Rect(pivot.x - 750f * s, pivot.y - 70f * s, 1500f * s, 140f * s);
            // R1206 (user 12-27: "모양은 그대로 두고 색을 좀 조정해서 퀄리티 있게 해줘 방해가 좀 안되게"): the band was near-black
            // (.9) over its whole length and hid the fight behind it. Now warm amber-brown glass: darkest (.64) only behind
            // the words, .2 to the sides, soft ends. The place, the size, the tilt and the times are the same.
            Image(band, Baked("band", () => Strip(256, false, new Color(52 / 255f, 28 / 255f, 10 / 255f, 1f), t =>
            {
                float off = (t - .5f) / .115f;
                return Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) / .3f) * (.2f + .44f * Mathf.Exp(-.5f * off * off));
            })));
            var hair = Baked("hairline", () => Strip(256, false, HudStampLine, t => Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) / .4f)));
            Image(new Rect(band.x, band.y, band.width, Mathf.Max(1f, s)), hair);
            Image(new Rect(band.x, band.yMax - Mathf.Max(1f, s), band.width, Mathf.Max(1f, s)), hair);
            GUIUtility.ScaleAroundPivot(Vector2.one * sc, pivot);

            float chipH = string.IsNullOrEmpty(chip) ? 0f : 20f * s, subH = string.IsNullOrEmpty(sub) ? 0f : 20f * s, titleH = 78f * s, gap = 6f * s;
            float total = titleH + (chipH > 0f ? chipH + gap : 0f) + (subH > 0f ? subH + gap : 0f);
            float y = pivot.y - total / 2f;
            if (chipH > 0f)
            {
                // R1206 (user 12-27: "근데 저 UI 상자가 별로 였어"): no box, just the king and the words with a dark drop.
                float tw = Measure(bodyStyle, chip, 13f * s), icon = 16f * s, cx = Mathf.Round(pivot.x - (icon + 5f * s + tw) / 2f);
                Icon(new Rect(cx, y + (chipH - icon) / 2f, icon, icon), ChessIcon(PieceKind.King, chipTeam < 0 ? 0 : chipTeam));
                Lit(new Rect(cx + icon + 5f * s, y, tw + 2f, chipH), chip, bodyStyle, 13f * s, HudStampTitle, TextAnchor.MiddleLeft);
                y += chipH + gap;
            }
            var tr = new Rect(pivot.x - w, y, w * 2f, titleH);
            displayStyle.fontSize = Mathf.RoundToInt(78f * s);
            displayStyle.alignment = TextAnchor.MiddleCenter;
            // R1206: a fine dark edge, so the words read on the pale squares through the clearer glass
            float edge = 1.5f * s;
            GUI.color = HudGlass.Lettered(HudStampDrop, .4f * op);
            GUI.Label(new Rect(tr.x - edge, tr.y, tr.width, tr.height), title, displayStyle);
            GUI.Label(new Rect(tr.x + edge, tr.y, tr.width, tr.height), title, displayStyle);
            GUI.Label(new Rect(tr.x, tr.y - edge, tr.width, tr.height), title, displayStyle);
            GUI.color = HudGlass.Lettered(HudStampDrop, .9f * op);
            GUI.Label(new Rect(tr.x, tr.y + 3f * s, tr.width, tr.height), title, displayStyle);
            GUI.color = HudGlass.Lettered(HudStampTitle, op);
            GUI.Label(tr, title, displayStyle);
            GUI.color = new Color(1f, 1f, 1f, op);
            if (subH > 0f) Lit(new Rect(pivot.x - w, y + titleH + gap, w * 2f, subH), sub, bodyStyle, 15f * s, HudIvory, TextAnchor.MiddleCenter);
            GUI.color = oldColour;
            GUI.matrix = saved;
        }

        // ---------------------------------------------------------------- the bottom: skills, keys, the way back

        /// <summary>The edges' dark while this player is out.</summary>
        void DrawShade(float w, float h, float s, SwordFightPawn me)
        {
            if (me == null || me.Alive || !Live(view.Phase)) return;
            Image(new Rect(0f, 0f, w, h), Baked("vignette", VignetteTex), 1f, .85f);
        }

        // A slot that waited a moment ago and can be used now jumps once (F, Q, E; 2026-12-29: 3 = the third skill).
        readonly bool[] slotWaits = new bool[4];
        readonly float[] slotReadyAt = { -9f, -9f, -9f, -9f };

        float Popped(int slot, bool waits)
        {
            if (slotWaits[slot] && !waits) slotReadyAt[slot] = Time.unscaledTime;
            slotWaits[slot] = waits;
            return Mathf.Clamp01(1f - (Time.unscaledTime - slotReadyAt[slot]) / .35f);
        }

        static string Seconds(float left) => left >= 10f ? Mathf.CeilToInt(left).ToString() : left.ToString("0.0");

        /// <summary>The bottom right: F, the ultimate (Q), E as the tiles both modes share, where Pawn Rush's stand; to their left the
        /// controls. 2026-12-31 (개편판; the user: "지금 스킬 UI 배치가 다 뒤죽박죽이니까 딱딱 맞춰서 정리해"): with third skills the four stand
        /// in one order for every piece, by their keys - Q, F, E, the right click - whichever skill is on them. While out, what the notice says (DrawWayBack).</summary>
        void DrawDock(float w, float h, float s, SwordFightPawn me)
        {
            if (Event.current.type != EventType.Repaint || me == null || me.Pawn == null || !Live(view.Phase)) return;
            var sk = me.Skills;
            var piece = me.Pawn.Piece;
            int team = me.Pawn.Team;
            bool alive = me.Alive, pawn = piece == PieceKind.Pawn;
            bool ult = !pawn && settings.Rework && settings.Has(SwordFeature.Ultimate);
            // R1039 (canvas A안): while my own Pawn Rush ultimate runs the sword is put away - F and E dim and the controls are the
            // ultimate's keys.
            var ultKeys = ult && settings.Has(SwordFeature.RushUlt) ? SwordFightSkills.RushUltKeys(piece) : null;
            bool ultRun = ultKeys != null && ultKeys.Length > 0 && alive && sk != null && sk.RushUltOn;
            bool third = !pawn && sk != null && sk.HasThird, swapped = third && sk.KeysSwapped;
            float box = HudSkill.Size * s, step = HudSkill.Step * s;
            float y = h - (HudSkill.Foot + HudSkill.Whole) * s, last = w - HudSkill.Side * s - box;
            float first = last - ((pawn ? 0f : ult ? 2f : 1f) + (third ? 1f : 0f)) * step;
            // Where the F key's tile stands, the E key's, the ultimate's, and the right click's (with third skills only: the
            // ultimate is then the first tile, at the left end - user 2026-12-31).
            float atF = third && ult ? first + step : first, atE = third ? last - step : last, atUlt = third ? first : last - step, atClick = last;
            GameKey edgeOn = swapped ? GameKey.Grab : GameKey.Skill, thirdOn = swapped ? GameKey.Skill : GameKey.Grab;
            var colour = GUI.color;
            if (ultRun) GUI.color = new Color(colour.r, colour.g, colour.b, colour.a * .42f);

            // (Drawn from the left on: a tile's key stands on its left neighbour's edge.)
            void DrawUlt()
            {
                GUI.color = colour;
                DrawUltSlot(new Rect(atUlt, y, box, box), me, piece, team, alive, s);
                if (ultRun) GUI.color = new Color(colour.r, colour.g, colour.b, colour.a * .42f);
            }
            if (ult && third) DrawUlt();

            // F
            float left = sk != null ? sk.Cooldown : 0f, total = sk != null ? sk.CooldownTotal : 0f;
            HudSkill.Draw(new Rect(atF, y, box, box), new HudSkill.View
            {
                Icon = pawn ? null : SkillIcon(piece, false, team), Blank = piece, Team = team, Key = GameSettings.KeyCap(GameKey.Use),
                Name = pawn ? Loc.T("첫 두 걸음") : Loc.T(SwordFightSkills.Name(piece)),
                Look = !alive ? HudSkill.Look.Out : left > 0f ? HudSkill.Look.Cooling : HudSkill.Look.Ready,
                Middle = left > 0f ? Seconds(left) : null, Done = left > 0f && total > 0f ? 1f - left / total : 0f, Pop = Popped(0, left > 0f)
            }, s);

            // 2026-12-29 (개편판, SwordFeature.Third): the third skill's tile, on the right click (the king's on E). Only for a
            // piece whose third skill is made.
            void DrawThird()
            {
                float wait = sk.ThirdCooldown, whole = sk.ThirdCooldownTotal;
                float under = sk.ShadeLeft;   // 2026-12-31: the bishop under the board (그림자 비숍)
                bool below = under > 0f;
                HudSkill.Draw(new Rect(swapped ? atE : atClick, y, box, box), new HudSkill.View
                {
                    Icon = ThirdIcon(piece, team), Blank = piece, Team = team, Key = GameSettings.KeyCap(thirdOn), Mouse = HudKeys.MouseButton(thirdOn),
                    Name = Loc.T(below ? "솟구치기" : SwordFightSkills.ThirdName(piece)),
                    Look = !alive ? HudSkill.Look.Out : below ? HudSkill.Look.Now : wait > 0f ? HudSkill.Look.Cooling : HudSkill.Look.Ready,
                    Middle = below ? Seconds(under) : wait > 0f ? Seconds(wait) : null, Done = !below && wait > 0f && whole > 0f ? 1f - wait / whole : 0f, Pop = Popped(3, wait > 0f)
                }, s);
            }
            if (swapped) DrawThird();

            // E: quiet while standing, flashing once a fall starts (the moment it can be used). 2026-12-31: one that goes from
            // anywhere on the board (개편판: the queen's, the bishop's) is simply ready, as F is, or it would flash all match.
            if (!pawn)
            {
                left = sk != null ? sk.EdgeCooldown : 0f;
                total = sk != null ? sk.EdgeCooldownTotal : 0f;
                bool now = sk != null && sk.EdgeCondition && sk.EdgeStage == SfEdge.None;
                bool dark = sk != null && sk.DarkOn;   // 2026-12-31 (개편판): her dark stands - E again is its last cut
                // JY-sword-rework (Unlocks): E opens with the clock - locked until then, with the time left (0 in Classic).
                float locked = EdgeLockLeft();
                HudSkill.Draw(new Rect(swapped ? atClick : atE, y, box, box), new HudSkill.View
                {
                    Icon = SkillIcon(piece, true, team), Blank = piece, Team = team, Key = GameSettings.KeyCap(edgeOn), Mouse = HudKeys.MouseButton(edgeOn),
                    Name = Loc.T(dark ? "마지막 베기" : SwordFightSkills.EdgeName(piece)),
                    Look = !alive ? HudSkill.Look.Out : dark ? HudSkill.Look.Now : locked > 0f ? HudSkill.Look.Locked : left > 0f ? HudSkill.Look.Cooling
                        : now ? sk.EdgeAnywhere ? HudSkill.Look.Ready : HudSkill.Look.Now : HudSkill.Look.Quiet,
                    Middle = dark ? Seconds(sk.DarkLeft) : locked > 0f ? Loc.T("잠김") : left > 0f ? Seconds(left) : null, Small = locked > 0f ? Clocked(locked) : null,
                    Done = !dark && left > 0f && total > 0f ? 1f - left / total : 0f, Pop = Popped(2, left > 0f)
                }, s);
                if (third && !swapped) DrawThird();
                GUI.color = colour;
                if (ult && !third) DrawUlt();
            }

            GUI.color = new Color(1f, 1f, 1f, colour.a * (alive ? 1f : .4f));
            DrawControls(first - 20f * s, y + box * .5f, s, ultRun ? ultKeys : null);
            GUI.color = colour;
            DrawWayBack(w, h, s, me);
        }

        // ---------------------------------------------------------------- the controls, left of the tiles

        struct ControlRow
        {
            public GameKey[] Keys;
            public string Text;
            public bool Lit;
        }

        static readonly GameKey[] CutKey = { GameKey.Shove }, RightKey = { GameKey.Grab }, JumpKey = { GameKey.Jump },
            MoveKeys = { GameKey.Forward, GameKey.Left, GameKey.Back, GameKey.Right }, NoKeys = { };
        readonly List<ControlRow> controls = new List<ControlRow>();

        /// <summary>User 12-05: a drawn mouse and drawn keys (no "좌클릭" written, no "·"). R1114 (user 12-18: "오른쪽 하단에 f e 조작키
        /// 지우고 그 밑에 … 조작 안내를 넣어줘"): the cut's mouse row; the skills carry their keys on their tiles. R1039: while the
        /// ultimate runs, its keys. Right-aligned to <paramref name="right"/>, about the height <paramref name="middle"/>.</summary>
        void DrawControls(float right, float middle, float s, (SwordFightSkills.UltKey key, string text)[] ultKeys)
        {
            controls.Clear();
            if (ultKeys != null)
                foreach (var row in ultKeys)
                    controls.Add(new ControlRow
                    {
                        Keys = row.key switch
                        {
                            SwordFightSkills.UltKey.LeftClick => CutKey,
                            SwordFightSkills.UltKey.RightClick => RightKey,
                            SwordFightSkills.UltKey.Move => MoveKeys,
                            SwordFightSkills.UltKey.Jump => JumpKey,
                            _ => NoKeys,
                        },
                        Text = Loc.T(row.text), Lit = true
                    });
            else controls.Add(new ControlRow { Keys = CutKey, Text = Loc.T("베기") });
            float size = 11.6f * s, tall = 26f * s, marks = 0f, words = 0f;
            foreach (var row in controls)
            {
                marks = Mathf.Max(marks, HudKeys.Marks(row.Keys, false, default, s, false));
                words = Mathf.Max(words, HudGlass.Width(row.Text, HudGlass.Body, size, true));
            }
            float x = right - words - (marks > 0f ? marks + 8f * s : 0f), y = middle - controls.Count * tall * .5f;
            foreach (var row in controls)
            {
                float mine = HudKeys.Marks(row.Keys, false, default, s, false);
                HudKeys.Marks(row.Keys, false, new Rect(x + (marks - mine) * .5f, y, mine, tall), s, true);
                HudGlass.Edged(new Rect(right - words, y, words + 4f, tall), row.Text, HudGlass.Body, size, row.Lit ? HudGlass.Amber : HudIvory, TextAnchor.MiddleLeft, 1.3f * s, true);
                y += tall;
            }
        }

        /// <summary>While out: "3초 뒤 돌아옵니다" with the ring round the piece that comes back (the same one, R640), and who did it.
        /// In the lower middle, clear of the stamp and of the fight.</summary>
        void DrawWayBack(float w, float h, float s, SwordFightPawn me)
        {
            if (me.Alive) return;
            var info = view.Find(me.Id);
            float left = info.HasValue ? Mathf.Max(0f, LeftFor(info.Value)) : me.RespawnSeconds, total = Mathf.Max(0.1f, (float)settings.RespawnDelay);
            string by = null;
            foreach (var row in feedRows)
                if (row.Victim == me.Id) { if (row.Credit != 0) by = Loc.F("{0}의 {1}에 당했습니다", row.CreditName, row.Means); break; }
            var said = new HudGlass.Said
            {
                Face = me.Pawn.Piece, Team = me.Pawn.Team, Ring = 1f - Mathf.Clamp01(left / total),
                Title = Loc.F("{0}초 뒤 돌아옵니다", Mathf.Max(1, Mathf.CeilToInt(left))), Line = by
            };
            float room = 460f * s;
            var size = HudGlass.NoticeSize(said, s, room);
            HudGlass.Notice(said, new Rect(Mathf.Round((w - size.x) * .5f), Mathf.Round(h - 256f * s), size.x, size.y), s, room);
        }
    }
}
