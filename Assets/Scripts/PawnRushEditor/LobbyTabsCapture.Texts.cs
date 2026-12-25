using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1135: words that do not fit, found by measuring rather than by eye. In the menus a picture shows, every text wider or
    // higher than its box, out of its button or out of the window, or lying on another text is named (in all languages: the
    // same picture in each). A player's name cut with "..." is meant to be; it is named too, marked so.
    public static partial class LobbyTabsCapture
    {
        sealed class Word { public TextElement Of; public Rect Drawn; }
        static readonly List<string> misfits = new List<string>();
        // Here even a name must not be cut: a player's own, as long as one can be (in the top bar there may be no room).
        static readonly HashSet<string> WholeNames = new HashSet<string> { "12k_longest_names", "19d_name_longest" };

        // The pictures' made-up players. Asked for, each of them shows a name of twelve Korean letters instead, the longest there
        // can be, wherever it stands: what is cut then is in the list of what does not fit.
        static readonly string[] MadeUp =
        {
            "나이트메어", "그랜드마스터", "체크메이트", "앙파상", "프로모션", "룩마스터", "퀸사이드", "폰스타", "비숍킹", "스테일메이트", "시실리안", "캐슬링", "폰드림",
            "검은기사", "룩앤롤", "캐슬러", "미들게임", "나이트워치", "다크비숍", "퀸즈갬빗", "츠크츠방", "백랭크", "오픈파일", "핀과포크", "화이트폰", "더블체크",
            "엔드게임", "정원사", "비숍러버", "오프닝", "龙骑士",
        };
        static bool lengthen;

        public static string LiveLongNames(bool on)
        {
            lengthen = on;
            return on ? "every name is twelve letters long" : "the usual names";
        }

        static void Lengthen()
        {
            if (!lengthen) return;
            foreach (var document in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                document.rootVisualElement?.Query<TextElement>().ForEach(t =>
                {
                    if (string.IsNullOrEmpty(t.text) || t.GetFirstAncestorOfType<TextField>() != null) return;
                    for (int i = 0; i < MadeUp.Length; i++) if (t.text.Contains(MadeUp[i])) { t.text = t.text.Replace(MadeUp[i], Longest[i % 2]); break; }
                });
        }

        /// <summary>What did not fit in the pictures since last asked, written to a file.</summary>
        public static string LiveMisfits(string file)
        {
            int n = misfits.Count;
            System.IO.File.WriteAllLines(file, misfits);
            misfits.Clear();
            return n + " do not fit";
        }

        static void FindMisfits(string picture)
        {
            foreach (var document in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                var root = document.rootVisualElement;
                if (root?.panel == null) continue;
                var words = new List<Word>();
                Gather(root, root.panel.visualTree.layout, words, false);
                for (int i = 0; i < words.Count; i++)
                    for (int k = i + 1; k < words.Count; k++)
                        if (OnEachOther(words[i], words[k])) Misfit(words[i].Of, $"lies on '{Short(words[k].Of.text)}'");
            }

            void Misfit(TextElement of, string how)
            {
                if (WholeNames.Contains(picture) && !of.ClassListContains("a-btn-text")) errors.Add($"{picture}: '{Short(of.text)}' {how}");
                misfits.Add($"{Loc.Lang} {picture}: '{Short(of.text)}' {how} ({string.Join(".", of.GetClasses().Where(c => !c.StartsWith("unity-")))} in {string.Join(".", of.parent.GetClasses())})");
            }

            void Gather(VisualElement e, Rect page, List<Word> words, bool scrolled)
            {
                var look = e.resolvedStyle;
                if (look.display == DisplayStyle.None || look.visibility == Visibility.Hidden || look.opacity < .05f) return;
                if (e is TextElement t && !string.IsNullOrWhiteSpace(t.text) && t.contentRect.width > 0f)
                {
                    var box = t.contentRect;
                    bool wraps = look.whiteSpace == WhiteSpace.Normal || look.whiteSpace == WhiteSpace.PreWrap;
                    var need = t.MeasureTextSize(t.text, wraps ? box.width + 1.5f : 0f, wraps ? VisualElement.MeasureMode.AtMost : VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
                    string mark = look.textOverflow == TextOverflow.Ellipsis ? " ..." : "";
                    if (need.x > box.width + 1.5f) Misfit(t, $"needs {need.x:0} wide, has {box.width:0}{mark}");
                    if (wraps && need.y > box.height + 3f) Misfit(t, $"needs {need.y:0} high, has {box.height:0}");
                    var drawn = Drawn(box, new Vector2(Mathf.Min(need.x, mark != "" ? box.width : need.x), need.y), look.unityTextAlign);
                    var at = t.LocalToWorld(drawn);
                    if (!scrolled)
                    {
                        if (at.xMin < page.xMin - 1f || at.xMax > page.xMax + 1f || at.yMin < page.yMin - 4f || at.yMax > page.yMax + 4f) Misfit(t, "runs out of the window");
                        var button = e as Button ?? e.GetFirstAncestorOfType<Button>();
                        if (button != null && (at.xMin < button.worldBound.xMin - 1f || at.xMax > button.worldBound.xMax + 1f)) Misfit(t, "runs out of its button");
                        words.Add(new Word { Of = t, Drawn = at });
                    }
                }
                foreach (var child in e.hierarchy.Children()) Gather(child, page, words, scrolled || e is ScrollView || e.ClassListContains("s2-view"));   // the settings' own scrolled list
            }
        }

        static string Short(string text) => text.Length <= 44 ? text.Replace("\n", " / ") : text.Substring(0, 42).Replace("\n", " / ") + "..";

        // Where the text lies in its box.
        static Rect Drawn(Rect box, Vector2 size, TextAnchor anchor)
        {
            int column = (int)anchor % 3, row = (int)anchor / 3;
            return new Rect(box.x + (box.width - size.x) * column / 2f, box.y + (box.height - size.y) * row / 2f, size.x, size.y);
        }

        // Two texts of which each hides some of the other: their middles (a line's letters are about six tenths of its height)
        // cross, and nothing solid of the later one's own lies between them.
        static bool OnEachOther(Word a, Word b)
        {
            if (a.Of.text == b.Of.text) return false;   // the silver title: one text in many thin bands
            Rect p = Letters(a.Drawn), q = Letters(b.Drawn);
            float w = Mathf.Min(p.xMax, q.xMax) - Mathf.Max(p.xMin, q.xMin), h = Mathf.Min(p.yMax, q.yMax) - Mathf.Max(p.yMin, q.yMin);
            if (w < 3f || h < 2f) return false;
            var common = a.Of.FindCommonAncestor(b.Of);
            if (common == a.Of || common == b.Of) return false;
            for (var e = (VisualElement)b.Of; e != null && e != common; e = e.hierarchy.parent)
            {
                var look = e.resolvedStyle;
                if ((look.backgroundColor.a > .85f || look.backgroundImage.texture != null) && e.worldBound.Overlaps(p) && e.worldBound.Contains(p.center)) return false;
            }
            return true;
        }

        static Rect Letters(Rect r) => new Rect(r.x, r.y + r.height * .2f, r.width, r.height * .6f);
    }
}
