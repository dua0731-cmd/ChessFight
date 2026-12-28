using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// R1185: the top of a Pawn Rush match as the user's pick "비스듬한 호두나무" draws it. The course is one row of a chess board: the
    /// squares I have passed turn gold, the mini-games are leaning boxes on it, the crown stands at its end, my team's pieces walk on top
    /// and the other team's under it. In the throne room each team's places on the crown platform stand there instead. My place in the
    /// race and the short list are one block at the top right, with no box of its own round them.
    /// Only drawing: who is where comes from PawnRushStandingsHud (and from the pictures' samples).
    /// </summary>
    public static class HudCourse
    {
        public sealed class Part
        {
            public float Start, Width;      // 0..1 of the row
            public bool Mini, Done;         // Done: my team is through it
            public string Name = "";
        }

        public struct Runner
        {
            public float At;                // 0..1 of the row
            public bool Ours;
            public PieceKind Piece;
        }

        public struct Line
        {
            public int Rank, Team;
            public string Name;
            public PieceKind Piece;
            public bool Own, Skipped;       // Own: me, or the one I watch; Skipped: racers are left out over it
        }

        /// <summary>The row's place on the 1280 x 720 canvas.</summary>
        public const float Wide = 467f, Top = 38f, Tall = 11f;
        const float Row = 23.4f, RowGap = 2f, ListWide = 168f, Edge = 18.7f;

        static Texture2D board, gone;
        static int bakedFor;

        /// <summary>The row of squares with everyone on it. <paramref name="me"/> is my place on it (below 0: none), <paramref name="here"/>
        /// the name shown under me (null: none), <paramref name="myTeam"/> whose pieces walk on top. Returns its lower edge in px.</summary>
        public static float Course(IReadOnlyList<Part> parts, IReadOnlyList<Runner> runners, float me, PieceKind mine, int mineTeam, int myTeam, string here, float hereAlpha,
                                   int oursOn, int oursNeed, int theirsOn, int theirsNeed, float s, float top)
        {
            float left = (Screen.width - Wide * s) * .5f, y = top + Top * s, w = Wide * s, h = Mathf.Round(Tall * s);
            var row = new Rect(left, Mathf.Round(y), w, h);
            Bake(parts, w, h, s);
            float pad = 3f * s;
            HudGlass.Dusk(new Rect(row.x - 2f * s, row.y - 2f * s, row.width + 4f * s, row.height + 4f * s), 6f * s, 3f * s, .5f, RowLean);
            GUI.DrawTexture(new Rect(row.x - pad, row.y - pad, row.width + 2f * pad, row.height + 2f * pad), board, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, GUI.color.a), 0f, 0f);
            if (me > 0f)
            {
                float share = Mathf.Clamp01((me * w + pad) / (w + 2f * pad));
                var old = GUI.color;
                GUI.DrawTextureWithTexCoords(new Rect(row.x - pad, row.y - pad, (row.width + 2f * pad) * share, row.height + 2f * pad), gone, new Rect(0, 0, share, 1));
                GUI.color = old;
                HudGlass.Slant(new Rect(row.x + me * w - 1f * s, row.y, 2f * s, row.height), RowLean, HudGlass.Ebony);
            }

            // the ones who are not me: my team on top, the other under it
            foreach (var r in runners)
            {
                float x = row.x + r.At * w, iw = 14.7f * s, ih = 18.7f * s;
                HudGlass.Piece(new Rect(x - iw * .5f, r.Ours ? row.y + 1f * s - ih : row.yMax + .7f * s, iw, ih), r.Piece, r.Ours ? myTeam : 1 - myTeam, s);
            }
            // the mini-games' boxes and the crown
            float box = 23f * s;
            foreach (var p in parts)
            {
                if (!p.Mini) continue;
                var at = new Rect(row.x + (p.Start + p.Width * .5f) * w - box * .5f, row.center.y - box * .5f, box, box);
                bool now = !p.Done && me >= p.Start && me <= p.Start + p.Width;
                if (p.Done) HudGlass.Framed(at, HudGlass.Wood.Gold, HudGlass.Ebony, 1.7f * s, s);
                else if (now) HudGlass.Framed(at, HudGlass.Wood.Ivory, HudGlass.Amber, 2.4f * s, s);
                else HudGlass.Framed(at, HudGlass.Wood.Ebony, HudGlass.Cream, 1.6f * s, s);
                HudGlass.Sign(new Rect(at.x + 4.5f * s, at.y + 4.5f * s, box - 9f * s, box - 9f * s), p.Done ? HudGlass.Mark.Check : HudGlass.Mark.Board, p.Done || now ? HudGlass.Ink : HudGlass.Cream);
            }
            var goal = new Rect(row.xMax + 1.5f * s, row.center.y - box * .5f, box, box);
            HudGlass.Framed(goal, HudGlass.Wood.Ebony, HudGlass.Amber, 1.6f * s, s);
            HudGlass.Image(new Rect(goal.x + 4f * s, goal.y + 5.2f * s, 15f * s, 12.75f * s), HudGlass.Crown(12.75f * s), 1f, 1f, 0f, ScaleMode.StretchToFill);
            // who stands on the crown platform already, beside the crown
            if (oursOn > 0 || theirsOn > 0)
                for (int k = 0; k < 2; k++)
                {
                    string count = (k == 0 ? oursOn : theirsOn) + " / " + (k == 0 ? oursNeed : theirsNeed);
                    HudGlass.Edged(new Rect(goal.xMax + 8f * s, goal.y - 1.5f * s + k * 13f * s, 60f * s, 13f * s), count, HudGlass.Body, 11f * s, k == 0 ? HudGlass.Ours : HudGlass.Theirs, TextAnchor.MiddleLeft, 1.4f * s, true);
                }

            if (me >= 0f)
            {
                float x = row.x + me * w, iw = 24f * s, ih = 29.3f * s;
                var at = new Rect(x - iw * .5f, row.y + 1f * s - ih, iw, ih);
                var icon = HudGlass.ChessIcon(mine, mineTeam);
                // a warm rim, so that mine is found at once
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    var c = GUI.color;
                    GUI.color = new Color(1f, .75f, .22f, .5f * c.a);
                    GUI.DrawTexture(new Rect(at.x + Mathf.Cos(a) * 1.7f * s, at.y + Mathf.Sin(a) * 1.7f * s, at.width, at.height), icon, ScaleMode.ScaleToFit);
                    GUI.color = c;
                }
                HudGlass.Piece(at, mine, mineTeam, s);
            }
            float bottom = row.yMax + 19.5f * s;
            if (!string.IsNullOrEmpty(here) && hereAlpha > 0f)
            {
                float size = 10.6f * s, wide = HudGlass.Width(here, HudGlass.Body, size, true) + 22f * s, x = row.x + Mathf.Max(0f, me) * w;
                var tag = new Rect(Mathf.Max(row.x - 30f * s, x - wide * .5f), row.yMax + 21.5f * s, wide, 19f * s);
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, old.a * hereAlpha);
                HudGlass.Plate(tag, HudGlass.Wood.Ebony, s);
                HudGlass.Text(tag, here, HudGlass.Body, size, HudGlass.Ivory, TextAnchor.MiddleCenter, true);
                GUI.color = old;
                bottom = Mathf.Lerp(bottom, tag.yMax, hereAlpha);
            }
            return bottom;
        }

        const float RowLean = .287f;

        // The row's two pictures, ivory and brown and all gold: its squares, the dark rim, a cut between two courses that stand side by side.
        static void Bake(IReadOnlyList<Part> parts, float w, float h, float s)
        {
            int key = Mathf.RoundToInt(w) * 397 ^ Mathf.RoundToInt(h);
            for (int i = 1; i < parts.Count; i++)
                if (!parts[i].Mini && !parts[i - 1].Mini) key = key * 397 ^ Mathf.RoundToInt(parts[i].Start * 1000f);
            if (bakedFor == key && board != null && gone != null) return;
            bakedFor = key;
            var cuts = new List<float>();
            for (int i = 1; i < parts.Count; i++) if (!parts[i].Mini && !parts[i - 1].Mini) cuts.Add(parts[i].Start * w);
            if (board != null) Object.Destroy(board);
            if (gone != null) Object.Destroy(gone);
            float pad = 3f * s;
            int tw = Mathf.RoundToInt(w + 2f * pad), th = Mathf.RoundToInt(h + 2f * pad);
            board = Picture(tw, th);
            gone = Picture(tw, th);
            var a = new Color[tw * th];
            var b = new Color[tw * th];
            Color ivory = HudGlass.Hex(0xF5DCAE), brown = HudGlass.Hex(0xA3662F), deep = HudGlass.Hex(0xFFA91F), bright = HudGlass.Hex(0xFFD564);
            float square = w / Mathf.Max(1, Mathf.RoundToInt(w / h)), cos = .961f;
            for (int y = 0; y < th; y++)
                for (int x = 0; x < tw; x++)
                {
                    float v = th - y - .5f - pad, u = x + .5f - pad + RowLean * (v - h * .5f);   // u along the row, its lean taken out
                    float d = Mathf.Max(Mathf.Max(-u, u - w) * cos, Mathf.Max(-v, v - h));
                    float cover = Mathf.Clamp01(2f * s - d + .5f);
                    if (cover <= 0f) { a[y * tw + x] = b[y * tw + x] = Color.clear; continue; }
                    float at = Mathf.Repeat(u / square, 2f), off = Mathf.Min(Mathf.Repeat(at, 1f), 1f - Mathf.Repeat(at, 1f)) * square * cos;
                    float pale = Mathf.Clamp01(.5f + (at < 1f ? off : -off)), inside = Mathf.Clamp01(.5f - d), shade = Mathf.Lerp(1.05f, .9f, Mathf.Clamp01(v / h));
                    foreach (float cut in cuts) inside = Mathf.Min(inside, Mathf.Clamp01(Mathf.Abs(u - cut) * cos - 1.2f * s + .5f));
                    var rim = HudGlass.Ebony;
                    var c = Color.Lerp(rim, Color.Lerp(brown, ivory, pale) * shade, inside);
                    var g = Color.Lerp(rim, Color.Lerp(deep, bright, pale) * shade, inside);
                    c.a = g.a = cover;
                    a[y * tw + x] = c;
                    b[y * tw + x] = g;
                }
            board.SetPixels(a);
            board.Apply(false, true);
            gone.SetPixels(b);
            gone.Apply(false, true);
        }

        static Texture2D Picture(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };

        /// <summary>In the throne room: how many of each team stand on the crown platform, of how many it takes, and what wins. Returns its
        /// lower edge in px.</summary>
        public static float Crown(int oursOn, int oursNeed, int theirsOn, int theirsNeed, int myTeam, string rule, float s, float top)
        {
            float tall = 37f * s, y = top + 20f * s, mid = Screen.width * .5f, box = 43f * s;
            for (int k = 0; k < 2; k++)
            {
                bool ours = k == 0;
                int on = ours ? oursOn : theirsOn, need = Mathf.Max(1, ours ? oursNeed : theirsNeed);
                string name = Loc.T(ours ? "우리 팀" : "상대 팀");
                float size = 12.5f * s, words = HudGlass.Width(name, HudGlass.Display(name), size), icon = 17f * s, step = Mathf.Min(20f * s, 90f * s / need);
                float wide = 18f * s + words + 9f * s + need * step + 14f * s;
                var r = new Rect(ours ? mid - box * .5f - 7f * s - wide : mid + box * .5f + 7f * s, y, wide, tall);
                HudGlass.Dusk(r, 7f * s, 4f * s, .45f);
                HudGlass.Plate(r, ours ? HudGlass.Wood.Ivory : myTeam == 1 ? HudGlass.Wood.Walnut : HudGlass.Wood.Brown, s, 3f * s);   // (theirs as light or dark as their pieces need)
                HudGlass.Slant(new Rect(ours ? r.x : r.xMax - 4f * s, r.y, 4f * s, r.height), new Rect(r.x, Mathf.Round(r.y), r.width, r.height), HudGlass.Lean, ours ? HudGlass.Ours : HudGlass.Theirs);
                float x = r.x + 18f * s, high = r.height - 3f * s;
                HudGlass.Text(new Rect(x, r.y, words + 4f, high), name, HudGlass.Display(name), size, ours ? HudGlass.Ink : HudGlass.Ivory, TextAnchor.MiddleLeft);
                x += words + 9f * s;
                for (int i = 0; i < need; i++)
                    HudGlass.Piece(new Rect(x + i * step, r.y + (high - 23f * s) * .5f, icon, 23f * s), PieceKind.Pawn, ours ? myTeam : 1 - myTeam, s, i < on ? 1f : .26f);
            }
            var middle = new Rect(mid - box * .5f, y + (tall - box) * .5f - 1f * s, box, box);
            HudGlass.Dusk(middle, 8f * s, 4f * s, .5f);
            HudGlass.Framed(middle, HudGlass.Wood.Ebony, HudGlass.Amber, 2f * s, s);
            HudGlass.Image(new Rect(middle.x + 8f * s, middle.y + 10f * s, 27f * s, 23f * s), HudGlass.Crown(23f * s), 1f, 1f, 0f, ScaleMode.StretchToFill);
            float foot = middle.yMax + 4f * s;
            if (!string.IsNullOrEmpty(rule))
            {
                float size = 11f * s, wide = HudGlass.Width(rule, HudGlass.Body, size, true) + 24f * s;
                var tag = new Rect(mid - wide * .5f, foot + 2f * s, wide, 21f * s);
                HudGlass.Plate(tag, HudGlass.Wood.Ebony, s);
                HudGlass.Text(tag, rule, HudGlass.Body, size, HudGlass.Ivory, TextAnchor.MiddleCenter, true);
                foot = tag.yMax;
            }
            return foot;
        }

        /// <summary>My place in the race and the short list under it, at the top right. <paramref name="rank"/> 0: only the list, with
        /// <paramref name="word"/> over it. Returns the block's left edge in px.</summary>
        public static float Places(int rank, int of, string ordinal, string word, IReadOnlyList<Line> lines, float s, float top)
        {
            float right = Screen.width - Edge * s, left = right - ListWide * s, line = top + 62f * s;   // the big number's baseline
            if (rank > 0)
            {
                string number = rank.ToString(), count = Loc.F("{0}명 중", of);
                var ink = rank == 1 ? HudGlass.Amber : Color.white;
                float x = right - HudGlass.Width(count, HudGlass.Body, 12f * s, true);
                Stand(x, line, count, HudGlass.Body, 12f * s, HudGlass.Ivory, 1.7f * s, true);
                var small = HudGlass.Display(ordinal);
                x -= 6.5f * s + HudGlass.Width(ordinal, small, 21f * s);
                Stand(x, line, ordinal, small, 21f * s, ink, 2.2f * s, false);
                var big = HudGlass.Display(number);
                x -= 3.5f * s + HudGlass.Width(number, big, 58f * s);
                Stand(x, line, number, big, 58f * s, ink, 3.2f * s, false);
            }
            else if (!string.IsNullOrEmpty(word))
            {
                var face = HudGlass.Display(word);
                Stand(right - HudGlass.Width(word, face, 26f * s), line, word, face, 26f * s, Color.white, 2.4f * s, false);
            }
            float y = line + 11f * s;
            foreach (var l in lines)
            {
                if (l.Skipped) y += 3.5f * s;
                var r = new Rect(left - (l.Own ? 7f * s : 0f), y, right - left + (l.Own ? 7f * s : 0f), Row * s);
                if (l.Own) HudGlass.Dusk(r, 5f * s, 2f * s, .4f);
                HudGlass.Plate(r, l.Own ? HudGlass.Wood.Gold : HudGlass.Wood.Ebony, s, l.Own ? 2f * s : 0f, l.Own ? 1f : .94f);
                float high = r.height - (l.Own ? 2f * s : 0f);
                var ink = l.Own ? HudGlass.Ink : HudGlass.Ivory;
                HudGlass.Text(new Rect(left + 2f * s, r.y, 22f * s, high), l.Rank.ToString(), HudGlass.Body, 12f * s, l.Own ? HudGlass.Ink : HudGlass.Cream, TextAnchor.MiddleCenter, true);
                HudGlass.OnSquare(new Rect(left + 25f * s, r.y + 1.6f * s, 20f * s, high - 3.2f * s), l.Piece, l.Team, s);
                float room = right - 10f * s - (left + 50f * s);
                HudGlass.Text(new Rect(left + 50f * s, r.y, room, high), HudGlass.Fit(l.Name, room, 11.4f * s), HudGlass.Body, 11.4f * s, ink, TextAnchor.MiddleLeft, true);
                y += (Row + RowGap) * s;
            }
            return left - 7f * s;
        }

        // Words standing on a line.
        static void Stand(float x, float baseline, string text, Font font, float size, Color colour, float edge, bool bold) =>
            HudGlass.Edged(new Rect(x, baseline - HudGlass.Ascent(font, size), 400f, size * 1.6f), text, font, size, colour, TextAnchor.UpperLeft, edge, bold);
    }
}
