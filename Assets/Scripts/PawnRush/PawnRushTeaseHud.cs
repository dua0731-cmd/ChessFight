using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // 12-05, the tease loop (놀림 고리 1, part B; PawnRushTease.Tease.cs; spec 폰러쉬-스킬-재미_12-05/04_구현/요청_놀림고리.md 3절,
    // 5절): what this PC's own screen shows of the teases, on top of the pictures over the heads (PawnRushTeaseShow).
    //
    //   the blamer's tease   the enemy that just made my piece fall over or fall pressed C within 3 s: its picture big for
    //                        1.2 s - in the middle of my fall notice while it is up (PawnRushFallNotice.MineShowing), else
    //                        at the top middle - with its piece, name and set's name small under it
    //   my blamer's... reply the piece I just made fall over or fall pressed C within 3 s: its picture on my screen's right
    //                        edge for 1.5 s, sliding in
    //   key hints            one small line at the bottom: "C 메롱!" for 3 s after I was blamed for an enemy's fall, "C
    //                        대꾸!" for 3 s after an enemy was blamed for mine (each until I press it, and not while the
    //                        wait after my last press would turn the key down), and "Ctrl+1~5
    //                        감정표현 · C 메롱" while the start bar counts down. The key is the bound one.
    //
    // A white rounded bubble with an ink edge and the mood's words, drawn with OnGUI like the fall notice, over it. The
    // teases this PC's player chose not to see stay away (settings → 다른 사람의 놀림, PawnRushTease.Shows); no numbers or
    // rules are written anywhere. Pawn Rush rounds only (CourseSkills.SkillTree), not made with -noTease. Nothing is sent:
    // each PC reads what it heard (PawnRushTease). Not seen in Unity yet.
    public sealed class PawnRushTeaseHud : MonoBehaviour
    {
        static PawnRushTeaseHud instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!PawnRushTease.Enabled || instance != null) return;   // (-noTease: PawnRushTease read it already)
            var holder = new GameObject("PawnRushTeaseHud");
            DontDestroyOnLoad(holder);
            instance = holder.AddComponent<PawnRushTeaseHud>();
        }

        static readonly Color Ivory = new Color(.98f, .94f, .86f), Edge = new Color(.1f, .09f, .13f);
        readonly GUIContent content = new GUIContent();
        GUIStyle letters, line;

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void OnGUI()
        {
            GUI.depth = -5;   // over the fall notice (0), whose middle a tease may stand in (set on every event, left set)
            if (Event.current.type != EventType.Repaint || !PawnRushTease.Enabled || !CourseSkills.SkillTree) return;
            if (LoadingScreenView.Showing || SettingsWindow.IsOpen) return;
            var driver = MiniGameBase.LocalDriver;
            var mine = driver is Component c && c != null ? c.gameObject : PawnRushTease.SelfPawn;
            if (mine == null) return;   // (a spectator: nobody's tease is at it)
            int myTeam = driver is ITeamMember member && driver is Component d && d != null ? member.Team : PawnRushTease.SelfTeam;
            if (letters == null)
            {
                letters = new GUIStyle { font = RuntimePanels.KoreanFont, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                                         richText = false, wordWrap = false, clipping = TextClipping.Overflow };
                line = new GUIStyle(letters);
            }
            var color = GUI.color;
            VictimTease(mine, myTeam);
            Reply(mine, myTeam);
            Hint(mine);
            GUI.color = color;
        }

        // The enemy that just made my piece fall over or fall teased me: big, for TeaseSeconds.
        void VictimTease(GameObject mine, int myTeam)
        {
            if (!PawnRushTease.VictimScreen || !PawnRushTease.LastTeaseOn(mine, out var n) || n.By == null || n.By == mine) return;
            float life = Mathf.Max(.3f, PawnRushTease.TeaseSeconds), t = n.Age;
            if (t < 0f || t > life || !PawnRushTease.Shows(n.By, n.ByTeam, mine, myTeam)) return;
            float h = Screen.height;
            // (upper middle at 0.37: under part A's "복수!" stamp and its name line, PawnRushBlameLook, 0.2 to 0.28)
            var centre = new Vector2(Screen.width * .5f, h * (PawnRushFallNotice.MineShowing ? .5f : .37f));
            // In with a pop (130% to 100% in 0.12 s), out over its last 0.25 s.
            float pop = t < .12f ? Mathf.Lerp(1.3f, 1f, t / .12f) : 1f;
            float alpha = Mathf.Clamp01(t / .05f) * Mathf.Clamp01((life - t) / .25f);
            float still = .085f * h * (n.Small ? PawnRushTease.RepeatScale : 1f), size = still * pop;
            // R1174: its bubble and the name under it as one row of the top column (still: without the pop, so nothing shakes)
            float bubble = Measure(Loc.T(n.Word), still).y + still * .4f, tall = bubble + .05f * h;
            centre.y = HudRows.Down("tease", HudRows.Tease, centre.y - bubble * .5f, tall) + bubble * .5f;
            var box = Sticker(centre, Loc.T(n.Word), size, PawnRushTease.Ink(n.Mood), alpha);
            string who = Loc.T(ChessPieces.Name(n.ByPiece)) + " " + n.ByName + " (" + PawnRushTease.SetName(n.ByPiece) + ")";
            Line(new Vector2(centre.x, box.yMax + .024f * h), who, .024f * h, Ivory, alpha);
        }

        // The piece I just made fall over or fall answered back: on the right edge, for ReplySeconds.
        void Reply(GameObject mine, int myTeam)
        {
            if (!PawnRushTease.ReplyEdge || !PawnRushTease.LastReplyTo(mine, out var r) || r.By == null || r.By == mine) return;
            float life = Mathf.Max(.3f, PawnRushTease.ReplySeconds), t = r.Age;
            if (t < 0f || t > life || !PawnRushTease.Shows(r.By, r.ByTeam, mine, myTeam)) return;
            float h = Screen.height;
            float size = .05f * h * (r.Small ? PawnRushTease.RepeatScale : 1f);
            float alpha = Mathf.Clamp01((life - t) / .3f);
            string word = Loc.T(r.Word);
            float width = Measure(word, size).x + size * .9f;
            // Slides in from the edge in 0.15 s.
            float slide = 1f - Mathf.Clamp01(t / .15f);
            slide *= slide;
            var centre = new Vector2(Screen.width - .02f * h - width * .5f + slide * (width + .02f * h), h * .42f);
            var box = Sticker(centre, word, size, PawnRushTease.Ink(r.Mood), alpha);
            string who = Loc.T(ChessPieces.Name(r.ByPiece)) + " " + r.ByName;
            Line(new Vector2(box.center.x, box.yMax + .018f * h), who, .02f * h, Ivory, alpha);
        }

        // One small line at the bottom: what the tease key does now.
        void Hint(GameObject mine)
        {
            if (!PawnRushTease.KeyHints || !PawnRushTease.TeaseKey) return;
            string key = GameSettings.KeyCap(GameKey.Tease), text = null;
            float window = PawnRushTease.TeaseContext;
            // (LastTeaseBy keeps real presses only, not the automatic joy after a revenge; a press still inside the wait
            // means the key would be turned down now, so no hint promises it)
            bool pressed = PawnRushTease.LastTeaseBy(mine, out var mineLast);
            bool waiting = pressed && mineLast.Age < PawnRushTease.TeaseEvery;
            bool asAttacker = PawnRushTease.LastBlameAsAttacker(mine, out var a) && !waiting && a.Age <= window && !(pressed && mineLast.At >= a.At);
            bool asVictim = PawnRushTease.LastBlameAsVictim(mine, out var v) && !waiting && v.Age <= window && !(pressed && mineLast.At >= v.At);
            if (asAttacker && (!asVictim || a.At >= v.At)) text = Loc.F("{0} 메롱!", key);
            else if (asVictim) text = Loc.F("{0} 대꾸!", key);
            else if (StartBar.Current != null && StartBar.Current.Remaining > 0f)
                text = GamePad.Showing ? Loc.F("{0} 감정표현    {1} 메롱", GameSettings.KeyCap(GameKey.EmoteWheel), key) : Loc.F("Ctrl+1~5 감정표현    {0} 메롱", key);
            if (text == null) return;
            float unit = Mathf.Max(.75f, Screen.height / 1080f);
            float tall = 32f * unit, wide = Measure(text, 24f * unit).x;
            Line(new Vector2(Screen.width * .5f, HudRows.Up("tease key", HudRows.TeaseKey, 169f * unit, tall, wide) + tall * .5f), text, 24f * unit, Ivory, 1f);
        }

        // A white rounded bubble round the words, with a dark edge; returns the bubble's rectangle.
        Rect Sticker(Vector2 centre, string word, float size, Color ink, float alpha)
        {
            Vector2 extent = Measure(word, size);
            float padX = size * .45f, padY = size * .2f;
            var rect = new Rect(centre.x - extent.x * .5f - padX, centre.y - extent.y * .5f - padY, extent.x + padX * 2f, extent.y + padY * 2f);
            float radius = rect.height * .45f, edge = Mathf.Max(2f, size * .06f);
            var outer = new Rect(rect.x - edge, rect.y - edge, rect.width + edge * 2f, rect.height + edge * 2f);
            GUI.DrawTexture(outer, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(Edge.r, Edge.g, Edge.b, .9f * alpha), 0f, radius + edge);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, .97f * alpha), 0f, radius);
            GUI.color = new Color(ink.r, ink.g, ink.b, alpha);
            GUI.Label(rect, content, letters);   // (content and the size were set by Measure)
            return rect;
        }

        Vector2 Measure(string word, float size)
        {
            // (font sizes in 2 px steps: a dynamic font makes a texture for each)
            letters.fontSize = Mathf.Max(8, Mathf.RoundToInt(size * .5f) * 2);
            letters.normal.textColor = Color.white;
            content.text = word;
            return letters.CalcSize(content);
        }

        // A small line centred on a point, with a soft shadow.
        void Line(Vector2 centre, string text, float size, Color fill, float alpha)
        {
            line.fontSize = Mathf.Max(8, Mathf.RoundToInt(size * .5f) * 2);
            line.normal.textColor = Color.white;
            content.text = text;
            Vector2 extent = line.CalcSize(content);
            var rect = new Rect(centre.x - extent.x * .5f, centre.y - extent.y * .5f, extent.x, extent.y);
            float off = Mathf.Max(1f, line.fontSize / 14f);
            GUI.color = new Color(0f, 0f, 0f, .75f * alpha);
            GUI.Label(new Rect(rect.x + off, rect.y + off, rect.width, rect.height), content, line);
            GUI.color = new Color(fill.r, fill.g, fill.b, alpha);
            GUI.Label(rect, content, line);
        }
    }
}
