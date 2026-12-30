using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185: the result's score bar and, under it, both teams' players. My team is on the left whatever its colour. Pawn Rush: the places a
    // team needs, filled as its players came in, and everyone's place and time; Sword Fight: each side's players, their falls caused and
    // taken.
    public sealed partial class PawnRushResultHud
    {
        // The bar, the clock on it, and the two lists (stage units).
        const float BarLeft = 197.3f, BarWide = 885.3f, BarTop = 420f, BarTall = 52f, ClockWide = 117.3f, ClockTall = 70.7f, ClockTop = 410.7f,
            ListTop = 481.3f, ListTall = 165f, ListWide = 424f, HeadTall = 18f, FaceWide = 1.1f;
        static readonly float[] ListLeft = { 189.3f, 664f };

        // One player's line: his place, and what the match says of him.
        struct Line
        {
            public ResultPlayer Player;
            public int Place;
            public float At;
            public string Tag;
            public bool Final;
        }

        ScoreBar bar;

        void BuildBoard(MatchResult result, List<FinishLine> order, int myTeam, int need, int winner, bool watching)
        {
            sb = Stage(true);
            sb.style.opacity = 0;
            int left = watching ? 0 : myTeam;
            bar = new ScoreBar { Cold = !win, Winner = winner < 0 ? -1 : winner == left ? 0 : 1 };
            Abs(bar, BarLeft, BarTop, BarWide, BarTall);
            sb.Add(bar);
            // (two figures of a Sword Fight's score need a wider place; both sides then have it)
            bool two = Mathf.Max(result.GoalCount(0), result.GoalCount(1)) >= 10;
            for (int side = 0; side < 2; side++)
            {
                int team = side == 0 ? left : 1 - left;
                BuildSide(result, order, side, team, SideName(team, myTeam, watching), need, winner, two);
                BuildList(result, order, side, team, need, winner);
            }

            var clock = new Inked((ink, w, h, pixel) =>
            {
                ink.Fill(Leaning(3, w - 3, 8, h + 7, h / 2 + 4), 0f, Rgba(8, 4, 1, .6f), Rgba(8, 4, 1, .6f), 0, 1, 15f);
                var line = win ? Brass : GreyBrass;
                ink.Fill(Leaning(0, w, 0, h, h / 2), 0f, line, line, 0, 1, pixel);
                ink.Fill(Leaning(2.7f, w - 2.7f, 2.7f, h - 2.7f, h / 2), 0f, Hex(0x2C1A0E), Hex(0x150B05), 0, h, pixel);
            });
            Abs(clock, 640f - ClockWide * .5f, ClockTop, ClockWide, ClockTall);
            clock.style.alignItems = Align.Center;
            clock.style.justifyContent = Justify.Center;
            clock.style.paddingBottom = 1;
            clock.Add(Bold(Loc.T("경기 시간"), 11f, Soft));
            clock.Add(Bold(MatchResult.Clock(result.MatchSeconds), 25f, Warm));
            sb.Add(clock);
        }

        // ---------- a side of the bar ----------

        void BuildSide(MatchResult result, List<FinishLine> order, int side, int team, string called, int need, int winner, bool two)
        {
            bool onLeft = side == 0, lost = winner >= 0 && team != winner, won = winner >= 0 && team == winner;
            float room = two ? 292f : 312f;
            var row = Row();
            row.style.position = Position.Absolute;
            row.style.top = BarTop; row.style.height = BarTall;
            if (onLeft) row.style.left = BarLeft + 23f; else row.style.right = 1280f - BarLeft - BarWide + 23f;
            row.style.flexShrink = 0;
            Shrink(row, room, !onLeft);
            sb.Add(row);
            if (lost) lostParts.Add(row);

            var name = Display(called, 20f, onLeft ? OursName : TheirsName);
            name.style.flexShrink = 0;
            name.style.textShadow = new TextShadow { offset = new Vector2(0, 1.5f), blurRadius = 3, color = Rgba(0, 0, 0, .7f) };
            var places = Row();
            places.style.flexShrink = 0;
            if (onLeft) { row.Add(name); places.style.marginLeft = 15; row.Add(places); }
            else { places.style.marginRight = 15; row.Add(places); row.Add(name); }

            var there = order.Where(o => o.Player.Team == team && o.Player.Counted).Take(need).ToList();   // (R1214)
            // (Sword Fight's places also hold the side's players who caused no fall, after the ones who did)
            if (sword)
                foreach (var p in result.NotFinished(team))
                    if (there.Count < need) there.Add(new FinishLine(p, 0, 0, false, false));
            float tall = need > 5 ? 25f : need > 4 ? 27f : 29.3f;
            for (int k = 0; k < need; k++)
            {
                bool goal = !sword && k == need - 1, has = k < there.Count;
                if (sword && !has) continue;
                float high = goal ? tall * 1.09f : tall;
                var place = new VisualElement { pickingMode = PickingMode.Ignore };
                place.style.width = high * FaceWide; place.style.height = high;
                place.style.flexShrink = 0;
                place.style.marginLeft = place.style.marginRight = 2.3f;
                var empty = new HexFace();
                Abs(empty, 0, 0, high * FaceWide, high);
                place.Add(empty);
                // (theirs are filled from the middle out, as mine are from the outside in: both read from the left)
                places.Add(place);
                if (has)
                {
                    var face = new HexFace();
                    Abs(face, 0, 0, high * FaceWide, high);
                    face.Set(Portrait(there[k].Player), team == 0);
                    face.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
                    face.style.opacity = 0;
                    place.Add(face);
                    int turn = order.IndexOf(there[k]);
                    slots.Add((face, turn >= 0 && !sword ? ChipAt(turn) : ChipAt(k)));
                }
                if (goal)
                {
                    var crown = new MenuMarks.CrownMark(GoldLine, Hex(0x5A3A06), 1f);
                    Abs(crown, high * FaceWide * .5f - 9.5f, -13f, 19f, 15f);
                    crown.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(80));
                    place.Add(crown);
                    crowns.Add((crown, won));
                }
            }

            // the score: a reel of figures, each rolling in as a finisher counts
            int n = sword ? Mathf.Clamp(result.GoalCount(team), 0, 99) : Mathf.Min(result.GoalCount(team), there.Count);
            float off = two ? 78f : 66f, wide = 74f;
            var reel = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(reel, onLeft ? 640f - off - wide : 640f + off, BarTop + 1.5f, wide, BarTall - 2f);
            reel.style.overflow = Overflow.Hidden;
            sb.Add(reel);
            if (lost) lostParts.Add(reel);
            var at = onLeft ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            for (int v = 0; v <= n; v++)
            {
                VisualElement figure;
                if (v == n) figure = Graded(v.ToString(), 40f, wide, BarTall - 2f, win ? FigureGold : FigureGrey, 10, Rgba(60, 32, 8, .9f), 2f, false, at);
                else
                {
                    var plain = Display(v.ToString(), 40f, win ? Hex(0xFFE7A0) : Hex(0xCFC9C1));
                    Abs(plain, 0, 0, wide, BarTall - 2f);
                    plain.style.unityTextAlign = at;
                    figure = plain;
                }
                figure.style.opacity = 0;
                reel.Add(figure);
                // R1109: Sword Fight's score rolls up by itself after the board comes in, one every 0.12 s.
                float inAt = sword ? times[2] + .12f * v : v == 0 ? times[2] : ChipAt(order.IndexOf(there[v - 1]));
                float outAt = v < n ? (sword ? times[2] + .12f * (v + 1) : ChipAt(order.IndexOf(there[v]))) : float.MaxValue;
                digits.Add((figure, inAt, outAt));
            }
        }

        static Texture Portrait(ResultPlayer player) =>
            MenuArt.Portrait("room", player.Piece, player.Team == 1 ? 1 : 0, new FigurePose { Arm = .3f }, new Vector2(0, 6), true);

        // The bar's wood with both sides' colours on it. At the decision the winners' half washes gold and a light runs along it; the
        // losers' colour goes.
        sealed class ScoreBar : VisualElement
        {
            readonly PlateInk ink = new PlateInk();
            public bool Cold;
            // 0 left, 1 right, -1 neither.
            public int Winner = -1;
            float won, light = -1f;

            public ScoreBar()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            /// <summary>`share`: how far the decision has gone; `at`: the light on its way along the bar (0 to 1), or below 0.</summary>
            public void Set(float share, float at)
            {
                if (Mathf.Approximately(won, share) && Mathf.Approximately(light, at)) return;
                won = share;
                light = at;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                float w = contentRect.width, h = contentRect.height, mid = h * .5f, pixel = 1f / Mathf.Max(.5f, scaledPixelsPerPoint);
                if (!(w > 1f) || !(h > 1f)) return;
                ink.Begin(pixel);
                ink.Fill(Leaning(3, w - 3, 9, h + 8, mid + 4), 0f, Shade, Shade, 0, 1, 18f);
                ink.Fill(Leaning(0, w, 0, h, mid), 0f, Hex(0x5A3A22), Hex(0x2E1D11), 0, h, pixel);
                for (int side = 0; side < 2; side++)
                {
                    // (gone from the winners' too: gold over blue is no colour)
                    float share = Winner < 0 ? 1f : Winner != side ? Mathf.Lerp(1f, .3f, won) : Cold ? 1f : 1f - won;
                    Color colour = side == 0 ? Ours : Theirs, strong = Faded(colour, .30f * share), weak = Faded(colour, .02f * share);
                    ink.Across(side == 0 ? 0f : w * .5f, side == 0 ? w * .5f : w, 0, h, mid, Slant, pixel, (0f, side == 0 ? strong : weak), (1f, side == 0 ? weak : strong));
                }
                if (Winner >= 0 && won > 0f && !Cold)
                {
                    Color strong = Rgba(255, 178, 40, .40f * won), weak = Rgba(255, 178, 40, .10f * won);
                    ink.Across(Winner == 0 ? 0f : w * .5f, Winner == 0 ? w * .5f : w, 0, h, mid, Slant, pixel, (0f, Winner == 0 ? strong : weak), (1f, Winner == 0 ? weak : strong));
                }
                var line = Cold ? GreyLine : GoldLine;
                ink.Across(0, w, 0, 2.7f, mid, Slant, pixel, (0f, line), (1f, line));
                if (light >= 0f && light <= 1f)
                {
                    const float Half = 52f;
                    float x = Mathf.Lerp(-Half, w + Half, light), from = Mathf.Max(0f, x - Half), to = Mathf.Min(w, x + Half);
                    if (to - from > 4f)
                    {
                        Color At(float p) => new Color(1f, .97f, .86f, (Cold ? .16f : .34f) * Mathf.Clamp01(1f - Mathf.Abs(p - x) / Half));
                        float top = Mathf.Clamp(x, from + 1f, to - 1f);
                        ink.Across(from, to, 0, h, mid, Slant, pixel, (0f, At(from)), ((top - from) / (to - from), At(top)), (1f, At(to)));
                    }
                }
                ink.Send(context);
            }
        }

        // ---------- a team's players ----------

        List<Line> Lines(MatchResult result, List<FinishLine> order, int team, int need)
        {
            var lines = new List<Line>();
            if (sword)
            {
                // (KnockoutOrder's own way of telling who did more, within the side)
                foreach (var p in order.Where(o => o.Player.Team == team).Select(o => o.Player).Concat(result.NotFinished(team)))
                    lines.Add(new Line { Player = p, Place = lines.Count + 1, At = ChipAt(lines.Count), Tag = order.Count > 0 && order[0].Player == p ? Loc.T("최고의 기물") : null });
                return lines;
            }
            for (int i = 0; i < order.Count; i++)
                if (order[i].Player.Team == team)
                    lines.Add(new Line
                    {
                        Player = order[i].Player, Place = i + 1, At = ChipAt(i), Final = order[i].Clinched,
                        Tag = order[i].Clinched ? Loc.T("승리 확정") : order[i].CountsToWin ? Loc.F("{1}명 중 {0}번째", order[i].TeamPlace, need) : null
                    });
            // those who had not come in, the nearest first, over both teams
            var rest = result.NotFinished(0).Concat(result.NotFinished(1)).OrderBy(p => p.MetersLeft < 0 ? float.MaxValue : p.MetersLeft).ToList();
            for (int i = 0; i < rest.Count; i++)
                if (rest[i].Team == team) lines.Add(new Line { Player = rest[i], Place = order.Count + i + 1, At = ChipAt(order.Count) + .06f * i });
            return lines;
        }

        void BuildList(MatchResult result, List<FinishLine> order, int side, int team, int need, int winner)
        {
            var lines = Lines(result, order, team, need);
            int most = Mathf.Max(result.Players.Count(p => p.Team == 0), result.Players.Count(p => p.Team == 1), 1);
            float top = ListTop, x = ListLeft[side];
            if (sword)
            {
                var head = new VisualElement { pickingMode = PickingMode.Ignore };
                Abs(head, x, top, ListWide, HeadTall);
                sb.Add(head);
                heads.Add(head);
                foreach (var (text, right) in new[] { (Loc.T("떨어뜨림"), 77f), (Loc.T("떨어짐"), 16f) })
                {
                    var label = Bold(text, 10.5f, Soft);
                    label.style.position = Position.Absolute;
                    label.style.right = right; label.style.top = 0; label.style.bottom = 0;
                    label.style.unityTextAlign = TextAnchor.MiddleRight;
                    label.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 3, color = Rgba(0, 0, 0, .8f) };
                    head.Add(label);
                }
                top += HeadTall;
            }
            // as tall as the pictures' for three to five, closer together for six
            float pitch = Mathf.Min(most < 5 ? 38f : 31.3f, (ListTop + ListTall - top) / most), tall = pitch - (pitch > 29f ? 3.3f : 2.6f);
            for (int k = 0; k < lines.Count && k < 6; k++)
            {
                var row = BuildLine(lines[k], side, ListWide, tall);
                Abs(row, x, top + k * pitch, ListWide, tall);
                row.style.opacity = 0;
                row.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
                sb.Add(row);
                chips.Add((row, lines[k].At));
            }
        }

        VisualElement BuildLine(Line line, int side, float w, float h)
        {
            var player = line.Player;
            bool me = player.Self;
            var colour = side == 0 ? Ours : Theirs;
            var row = new Inked((ink, wide, high, pixel) =>
            {
                float mid = high * .5f, a = me ? -8f : 0f, b = me ? wide + 4f : wide;
                ink.Fill(Leaning(a + 2, b - 2, 4, high + 4, mid + 2), 0f, Rgba(8, 4, 1, .42f), Rgba(8, 4, 1, .42f), 0, 1, 8f);
                if (me) ink.Fill(Leaning(a, b, 0, high, mid), 0f, Hex(0xFFE48A), Hex(0xF2B94A), 0, high, pixel);
                else ink.Across(a, b, 0, high, mid, Slant, pixel, (0f, Hex(0x6B4527)), (.7f, Hex(0x432916, .78f)), (1f, Hex(0x2E1D11, .82f)));
                ink.Across(a, b, high - 2f, high, mid, Slant, pixel, (0f, colour), (1f, colour));
            });

            float size = h < 26f ? 13f : h > 32f ? 15f : 14f, face = Mathf.Min(h - 4.5f, h > 32f ? 25f : 22.7f);
            var place = Centred(Bold(line.Place.ToString(), size + 1f, me ? Hex(0x7A4A00) : Hex(0xFFD98A)));
            Abs(place, 0, 0, 36, h - 1f);
            row.Add(place);
            var picture = new HexFace();
            Abs(picture, 43, (h - 2f - face) * .5f, face * FaceWide, face);
            picture.Set(Portrait(player), player.Team == 0);
            row.Add(picture);

            float right;
            if (sword)
            {
                Value(player.Knockouts.ToString(), me ? Ink : Warm, 77f, size + .5f, 1f);
                Value(player.Falls.ToString(), me ? Ink : Warm, 16f, size + .5f, .8f);
                right = 128f;
            }
            else if (player.Finished) { Value(MatchResult.Clock(player.FinishSeconds), me ? Ink : Warm, 16f, size + .5f, 1f); right = 66f; }
            else { Value(Loc.T("미도착"), me ? Hex(0x5A3A06) : Dim, 16f, size - 2f, 1f); right = 78f; }

            var who = Row();
            float from = 43f + face * FaceWide + 9f, room = w - from - right;
            Abs(who, from, 0, room, h - 1f);
            row.Add(who);
            var name = Bold(player.Name, size, me ? Ink : White);
            name.style.flexShrink = 1;
            who.Add(name);
            if (line.Tag != null)
            {
                bool final = line.Final;
                var tag = new Inked((ink, wide, high, pixel) =>
                {
                    ink.Fill(Leaning(0, wide, 0, high, high * .5f), 0f, final ? Hex(0x5A3A22) : me ? Hex(0x8A5606) : Hex(0xFFE7A0), final ? Hex(0x2E1D11) : me ? Hex(0x6B4000) : Hex(0xF2B94A), 0, high, pixel);
                    if (final) ink.Across(0, wide, 0, 1.4f, high * .5f, Slant, pixel, (0f, GoldLine), (1f, GoldLine));
                });
                tag.style.height = Mathf.Min(17.5f, h - 8f);
                tag.style.marginLeft = 9;
                tag.style.paddingLeft = tag.style.paddingRight = 8;
                tag.style.justifyContent = Justify.Center;
                tag.style.flexShrink = 0;
                tag.Add(Bold(line.Tag, 10.5f, final ? Hex(0xFFE7A0) : me ? Hex(0xFFE9B0) : Hex(0x3A2400)));
                who.Add(tag);
                // (the name gives way to the tag)
                tag.RegisterCallback<GeometryChangedEvent>(e => name.style.maxWidth = Mathf.Max(40f, room - e.newRect.width - 9f));
            }
            else name.style.maxWidth = room;
            name.style.overflow = Overflow.Hidden;
            name.style.textOverflow = TextOverflow.Ellipsis;
            return row;

            void Value(string text, Color color, float at, float large, float strength)
            {
                var label = Bold(text, large, color);
                label.style.position = Position.Absolute;
                label.style.right = at; label.style.top = 0; label.style.bottom = 1;
                label.style.unityTextAlign = TextAnchor.MiddleRight;
                label.style.opacity = strength;
                row.Add(label);
            }
        }
    }
}
