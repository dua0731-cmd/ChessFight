using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185 (the user 2026-12-28: "어떤 게임 모드든 승리 패배 시는 지금 게임에 있는 걸 말고 그 전에 구현되어 있던 걸 한번 보고 와봐. 레이아웃은 너가 디자인해
    // 준 게 맞긴 한데 UI 디자인 자체는 그때가 더 나았어. 연출도 다 있었고"): how the result screen looks - the walnut slab with brass rails, the word in
    // gold that slams in before turning rays, the crowns and the gold wash of the deciding finish, as before R1157, laid out as in the
    // pictures the user chose (45 to 48): the word at the top over the pieces, one score bar under them and both teams' players below it.
    // A loss is the same in silver. What moves and when is in PawnRushResultHud.cs; the score bar and the players in .Board.cs, the foot
    // in .Foot.cs. Sizes are the 1280 x 720 stage's.
    public sealed partial class PawnRushResultHud
    {
        static readonly Color White = Hex(0xFFF3E2), Warm = Hex(0xFFE7B8), GoldLine = Hex(0xFFC93D), Brass = Hex(0xD9AE62), GreyLine = Hex(0xA49D94),
            GreyBrass = Hex(0x8F8982), Soft = Hex(0xE3D2BA), Dim = Hex(0xCDB79B), Ink = Hex(0x2A1A00), Shade = Rgba(8, 4, 1, .55f),
            Ours = Hex(0x3CD0FF), Theirs = Hex(0xFF4D62), OursName = Hex(0xC9F0FF), TheirsName = Hex(0xFFC6CE), Warn = Hex(0xFFBEB0);

        static readonly (float at, Color c)[] WordGold = { (0f, Hex(0xFFFFFF)), (.40f, Hex(0xFFF2CF)), (.54f, Hex(0xF7D58A)), (.92f, Hex(0xD2922A)) },
            WordGrey = { (0f, Hex(0xF4F1EC)), (.46f, Hex(0xCFC9C1)), (.54f, Hex(0xA49D94)), (.92f, Hex(0x6F6963)) },
            FigureGold = { (0f, Hex(0xFFFFFF)), (.5f, Hex(0xFFE7A0)), (1f, Hex(0xD2922A)) },
            FigureGrey = { (0f, Hex(0xF4F1EC)), (.55f, Hex(0xB9B2A9)), (1f, Hex(0x7E7770)) };

        const float Slant = SlantPlate.Lean;

        // ---------- small parts ----------

        // Drawn with PlateInk (soft edges), again when its size changes or it is asked to be.
        sealed class Inked : VisualElement
        {
            readonly PlateInk ink = new PlateInk();

            public Inked(Action<PlateInk, float, float, float> paint)
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += context =>
                {
                    float w = contentRect.width + resolvedStyle.paddingLeft + resolvedStyle.paddingRight, h = contentRect.height + resolvedStyle.paddingTop + resolvedStyle.paddingBottom;
                    if (!(w > 0f) || !(h > 0f)) return;
                    float pixel = 1f / Mathf.Max(.5f, scaledPixelsPerPoint);
                    ink.Begin(pixel);
                    paint(ink, w, h, pixel);
                    ink.Send(context);
                };
            }
        }

        static readonly List<Vector2> way = new List<Vector2>();

        // A leaning box, `x0` and `x1` its sides at the height `mid`.
        static List<Vector2> Leaning(float x0, float x1, float y0, float y1, float mid)
        {
            way.Clear();
            way.Add(new Vector2(x0 + Slant * (mid - y0), y0));
            way.Add(new Vector2(x1 + Slant * (mid - y0), y0));
            way.Add(new Vector2(x1 + Slant * (mid - y1), y1));
            way.Add(new Vector2(x0 + Slant * (mid - y1), y1));
            return way;
        }

        static Color Faded(Color c, float share) { c.a *= share; return c; }

        static Label Bold(string text, float size, Color color) => Text(text, size, color, true);

        static Label Centred(Label label)
        {
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            return label;
        }

        // A name in the room it has: smaller, then cut.
        static Label Fitted(Label label, float room, float size, float least)
        {
            label.style.maxWidth = room;
            label.style.overflow = Overflow.Hidden;
            label.style.textOverflow = TextOverflow.Ellipsis;
            NetworkHudView.KeepIn(label, room, size, least);
            return label;
        }

        // A row that is too wide for `room` is drawn smaller as a whole, from its left or its right end.
        static void Shrink(VisualElement row, float room, bool right)
        {
            row.style.transformOrigin = new TransformOrigin(Length.Percent(right ? 100f : 0f), Length.Percent(50f));
            row.RegisterCallback<GeometryChangedEvent>(e =>
            {
                float size = e.newRect.width > room ? room / e.newRect.width : 1f;
                row.style.scale = new Scale(new Vector3(size, size, 1f));
            });
        }

        static string TeamName(int team) => team == 0 ? Loc.T("백팀") : Loc.T("흑팀");

        // Letters in a gradient from top to bottom: in every band of the box a copy of the line, cut to it, in the gradient's colour there,
        // over the same line in `under`, `down` lower: its thick side.
        static VisualElement Graded(string text, float size, float w, float h, (float at, Color c)[] stops, int bands, Color under, float down, bool shadow, TextAnchor at = TextAnchor.MiddleCenter)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(box, 0, 0, w, h);
            Label Make(Color c)
            {
                var label = Display(text, size, c);
                Abs(label, 0, 0, w, h);
                label.style.unityTextAlign = at;
                return label;
            }
            var side = Make(under);
            side.style.top = down;
            if (shadow) side.style.textShadow = new TextShadow { offset = new Vector2(0, down * 1.6f), blurRadius = down * 4f, color = Rgba(10, 5, 1, .6f) };
            box.Add(side);
            for (int i = 0; i < bands; i++)
            {
                float y0 = h * i / bands, y1 = h * (i + 1) / bands;
                var clip = new VisualElement { pickingMode = PickingMode.Ignore };
                Abs(clip, 0, y0, w, y1 - y0 + (i < bands - 1 ? .5f : 0f));
                clip.style.overflow = Overflow.Hidden;
                var label = Make(Sample(stops, (y0 + y1) / 2f / h));
                label.style.top = -y0;
                clip.Add(label);
                box.Add(clip);
            }
            return box;
        }

        static Color Sample((float at, Color c)[] stops, float t)
        {
            if (t <= stops[0].at) return stops[0].c;
            for (int i = 1; i < stops.Length; i++)
                if (t <= stops[i].at) return Color.Lerp(stops[i - 1].c, stops[i].c, (t - stops[i - 1].at) / Mathf.Max(1e-5f, stops[i].at - stops[i - 1].at));
            return stops[stops.Length - 1].c;
        }

        // A button of the menus' own kind (NetworkHud.uss, Walnut.uss), its words a label of their own.
        Button Press(string text, string classes, Action onClick)
        {
            var button = new Button { focusable = false };
            foreach (string one in classes.Split(' ')) button.AddToClassList(one);
            var words = new Label(text) { pickingMode = PickingMode.Ignore, name = "words" };
            words.AddToClassList("pr-words");
            button.Add(words);
            WalnutPlate.On(button);
            button.clicked += onClick;
            actions[button] = () => { if (button.enabledInHierarchy) onClick(); };
            return button;
        }

        // ---------- the word, on its slab at the top ----------

        // The word's middle once it has docked and where it slams in, how much larger it is there, and how high its letters are.
        const float WordAt = 69f, SlamAt = 306f, SlamBy = 2.1f, WordTall = 100f, SlabTall = 92f, Rail = 5.3f, WordRoom = 540f;

        VisualElement slab, sub, rays, glow;

        void BuildSlab(MatchResult result, int myTeam, int need, int winner, bool watching)
        {
            var top = Stage(false);
            glow = rays = null;
            if (win)
            {
                glow = new Inked((ink, w, h, pixel) => ink.Blot(V(w / 2, h / 2), w / 2, h / 2, Rgba(255, 206, 104, .36f), 48));
                Abs(glow, 640f - 413f, WordAt - 187f, 826f, 374f);
                rays = new Inked(PaintRays);
                Abs(rays, 640f - 280f, WordAt - 280f, 560f, 560f);
                foreach (var e in new[] { glow, rays })
                {
                    e.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
                    e.style.opacity = 0;
                    top.Add(e);
                }
            }
            slab = new Inked(win ? (Action<PlateInk, float, float, float>)PaintGoldSlab : PaintGreySlab);
            float wide = win ? 373f : 313f;
            Abs(slab, 640f - wide * .5f, WordAt - SlabTall * .5f, wide, SlabTall);
            slab.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            slab.style.scale = new Scale(new Vector2(0f, 1f));
            top.Add(slab);

            // what decided it, on a dark strip under the slab
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(line, 0, 119f, 1280, 26);
            line.style.alignItems = Align.Center;
            top.Add(line);
            sub = new Inked((ink, w, h, pixel) => ink.Fill(Leaning(0, w, 0, h, h / 2), 0f, Rgba(24, 13, 6, .88f), Rgba(24, 13, 6, .88f), 0, 1, pixel));
            sub.style.height = 25;
            sub.style.justifyContent = Justify.Center;
            sub.style.paddingLeft = sub.style.paddingRight = 18;
            sub.style.paddingBottom = 1;
            sub.style.opacity = 0;
            sub.Add(Bold(Said(result, myTeam, need, winner, watching), 14.5f, Warm));
            line.Add(sub);
        }

        // One line: who got there, or by how many falls; for one who only watched, by the sides' colours.
        static string Said(MatchResult result, int myTeam, int need, int winner, bool watching)
        {
            if (winner < 0) return result.Sword ? Loc.F("무승부 {0} : {1}", result.Score[0], result.Score[1]) : Loc.T("두 팀 모두 결승 인원을 채우지 못했습니다");
            if (watching)
            {
                string name = Loc.T(winner == 0 ? "백팀" : "흑팀");
                return result.Sword ? Loc.F("{0} 승리, 장외 {1} : {2}", name, result.Score[0], result.Score[1]) : Loc.F("{0} {1}명이 먼저 결승선을 넘었습니다", name, need);
            }
            bool ours = winner == myTeam;
            if (result.Sword)
                return ours ? Loc.F("상대 팀을 {0}번 떨어뜨렸습니다", result.Score[winner]) : Loc.F("상대 팀이 우리 팀을 {0}번 떨어뜨렸습니다", result.Score[winner]);
            return ours ? Loc.F("우리 팀 {0}명이 먼저 왕좌에 올랐습니다", need) : Loc.F("상대 팀 {0}명이 먼저 왕좌에 올랐습니다", need);
        }

        // 24 rays, soft at their sides, gone at the rim.
        static void PaintRays(PlateInk ink, float w, float h, float pixel)
        {
            var c = V(w / 2, h / 2);
            Color full = Rgba(255, 220, 136, .40f), half = Faded(full, .62f), none = Faded(full, 0f);
            for (int i = 0; i < 24; i++)
            {
                float a = i * 15f * Mathf.Deg2Rad, wide = (i % 2 == 0 ? 4.4f : 2.8f) * Mathf.Deg2Rad;
                Vector2 Way(float turn) => new Vector2(Mathf.Sin(turn), -Mathf.Cos(turn));
                var on = Way(a);
                for (int s = -1; s <= 1; s += 2)
                {
                    var off = Way(a + s * wide);
                    ink.Quad(c + on * 36f, c + on * 130f, c + off * 130f, c + off * 36f, full, half, none, none);
                    ink.Quad(c + on * 130f, c + on * 278f, c + off * 278f, c + off * 130f, half, none, none, none);
                }
            }
        }

        static void PaintGoldSlab(PlateInk ink, float w, float h, float pixel)
        {
            PaintSlab(ink, w, h, pixel, Hex(0x2E1C10), Hex(0x6B4428), Hex(0x4A2E19), Hex(0x3A2414));
            foreach (float y in new[] { 0f, h - Rail })
                ink.Across(0, w, y, y + Rail, h / 2, Slant, pixel, (0f, Hex(0x8A6224)), (.3f, Hex(0xE9C57A)), (.5f, Hex(0xFFF0C2)), (.68f, Hex(0xD9AE62)), (1f, Hex(0x8A6224)));
        }

        static void PaintGreySlab(PlateInk ink, float w, float h, float pixel)
        {
            PaintSlab(ink, w, h, pixel, Hex(0x1E1712), Hex(0x3E3128), Hex(0x2C231C), Hex(0x221A14));
            foreach (float y in new[] { 0f, h - Rail })
                ink.Across(0, w, y, y + Rail, h / 2, Slant, pixel, (0f, Hex(0x5D5852)), (.5f, Hex(0xB9B2A9)), (1f, Hex(0x5D5852)));
        }

        // The wood: its shadow, its colour from left to right, and a few lines of grain.
        static void PaintSlab(PlateInk ink, float w, float h, float pixel, Color a, Color b, Color c, Color d)
        {
            ink.Fill(Leaning(4, w - 4, 10, h + 9, h / 2 + 4), 0f, Shade, Shade, 0, 1, 22f);
            ink.Across(0, w, 0, h, h / 2, Slant, pixel, (0f, a), (.46f, b), (.8f, c), (1f, d));
            Color dark = Rgba(0, 0, 0, .12f), light = Rgba(255, 215, 160, .012f);
            for (int i = 0; i < 15; i++)
            {
                float y = Rail + 3f + i * (h - Rail * 2 - 5f) / 15f + 1.7f * Mathf.Sin(i * 2.4f);
                ink.Across(2f, w - 2f, y, y + 1.1f, h / 2, Slant, pixel, (0f, Faded(dark, .4f)), (.3f + .1f * Mathf.Sin(i), dark), (1f, Faded(dark, .5f)));
                ink.Across(2f, w - 2f, y + 2.6f, y + 3.8f, h / 2, Slant, pixel, (0f, light), (1f, Faded(light, .3f)));
            }
        }

        void BuildWord(int winner)
        {
            ttl = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(ttl, 340, WordAt - WordTall * .5f, 600, WordTall);
            ttl.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            Stage(false).Add(ttl);
            ttlIn = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(ttlIn, 0, 0, 600, WordTall);
            ttlIn.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            ttl.Add(ttlIn);
            word = new VisualElement { pickingMode = PickingMode.Ignore };
            Abs(word, 0, 0, 600, WordTall);
            word.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            ttlIn.Add(word);
            // (made at the size it is seen at when it comes in, twice what it docks at: sharp in both)
            const float Fine = 2f;
            string text = winner < 0 ? Loc.T("무승부") : win ? Loc.T("승리!") : Loc.T("패배");
            var big = Graded(text, WordTall * .94f * Fine, 600 * Fine, WordTall * Fine, win ? WordGold : WordGrey, 32, win ? Hex(0x6D4310) : Hex(0x2B2521), 3.4f * Fine, true);
            Abs(big, -300, -WordTall * .5f, 600 * Fine, WordTall * Fine);
            big.style.scale = new Scale(new Vector2(1f / Fine, 1f / Fine));
            word.Add(big);
            // a longer word (other languages) is drawn smaller, and its slab is as wide as it needs
            var probe = Display(text, WordTall * .94f, White);
            probe.style.position = Position.Absolute;
            probe.style.visibility = Visibility.Hidden;
            word.Add(probe);
            float least = win ? 373f : 313f;
            bool tails = Loc.Lang == "en" || Loc.Lang == "ru";   // letters with tails (y) and capitals: room to the line below
            probe.RegisterCallback<GeometryChangedEvent>(e =>
            {
                float wide = e.newRect.width, size = Mathf.Min(tails ? .8f : 1f, WordRoom / Mathf.Max(1f, wide)), all = Mathf.Max(least, wide * size + 150f);
                if (!(wide > 1f)) return;
                big.style.scale = new Scale(new Vector2(size / Fine, size / Fine));
                slab.style.width = all;
                slab.style.left = 640f - all * .5f;
            });
            ttl.style.opacity = 0;
        }

        // ---------- the 나 tag over my piece ----------

        void BuildTag()
        {
            metag = new VisualElement { pickingMode = PickingMode.Ignore };
            metag.style.position = Position.Absolute;
            metag.style.width = 40;
            metag.style.height = 38;
            var plate = new Inked((ink, w, h, pixel) =>
            {
                Color top = Hex(0xFFF3D6), low = Hex(0xE6C896);
                ink.Fill(Leaning(2, w - 2, 2, 32, 15), 0f, Shade, Shade, 0, 1, 6f);
                way.Clear();
                way.Add(V(w / 2 - 6, 27)); way.Add(V(w / 2 + 6, 27)); way.Add(V(w / 2, 37));
                ink.Fill(way, 0f, low, low, 0, 1, pixel);
                ink.Fill(Leaning(1, w - 1, 0, 29, 15), 0f, top, low, 0, 29, pixel);
            });
            Abs(plate, 0, 0, 40, 38);
            metag.Add(plate);
            var t = Centred(Bold(Loc.T("나"), 16f, Ink));
            Abs(t, 0, 3, 40, 22);
            metag.Add(t);
            metag.style.opacity = 0;
            screen.Add(metag);
        }

        // ---------- the score left while the board is hidden, under its button ----------

        void BuildMini(MatchResult result, int myTeam, bool watching)
        {
            mini = new Inked((ink, w, h, pixel) =>
            {
                ink.Fill(Leaning(2, w - 2, 5, h + 4, h / 2), 0f, Shade, Shade, 0, 1, 9f);
                ink.Fill(Leaning(0, w, 0, h, h / 2), 0f, Rgba(74, 48, 28, .97f), Rgba(38, 24, 14, .97f), 0, h, pixel);
                ink.Across(0, w, 0, 2.2f, h / 2, Slant, pixel, (0f, win ? GoldLine : GreyLine), (1f, win ? GoldLine : GreyLine));
            });
            mini.style.position = Position.Absolute;
            mini.style.left = 27;
            mini.style.top = 68;
            mini.style.height = 40;
            mini.style.flexDirection = FlexDirection.Row;
            mini.style.alignItems = Align.Center;
            mini.style.paddingRight = 18;
            var badge = new Inked((ink, w, h, pixel) => ink.Fill(Leaning(0, w, 0, h, h / 2), 0f, win ? Hex(0xFFE48A) : Hex(0xE6E1DA), win ? Hex(0xF2B94A) : Hex(0x8F8982), 0, h, pixel));
            badge.style.alignSelf = Align.Stretch;
            badge.style.justifyContent = Justify.Center;
            badge.style.paddingLeft = badge.style.paddingRight = 15;
            badge.Add(Display(result.WinningTeam < 0 ? Loc.T("무승부") : win ? Loc.T("승리!") : Loc.T("패배"), 21f, win ? Ink : Hex(0x1E1A16)));
            mini.Add(badge);
            int left = watching ? 0 : myTeam;
            Add(SideName(left, myTeam, watching), OursName, 14f);
            var score = Bold(result.GoalCount(left) + " : " + result.GoalCount(1 - left), 19f, Warm);
            score.style.marginLeft = 11;
            mini.Add(score);
            Add(SideName(1 - left, myTeam, watching), TheirsName, 11f);
            mini.style.opacity = 0;
            screen.Add(mini);

            void Add(string text, Color color, float gap)
            {
                var label = Display(text, 16f, color);
                label.style.marginLeft = gap;
                mini.Add(label);
            }
        }

        static string SideName(int team, int myTeam, bool watching) => watching ? TeamName(team) : team == myTeam ? Loc.T("우리 팀") : Loc.T("상대 팀");
    }
}
