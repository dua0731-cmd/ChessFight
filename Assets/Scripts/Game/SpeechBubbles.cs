using System.Collections.Generic;
using System.Text;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1193 (user 12-24: "사람들이 말을 하면 그게 말풍선으로 뜨고", 12-26: "말풍선도 같이 해"): what somebody says, in a bubble over
    // their piece (SpeakingPieces). The words come from the speaker's own PC with the swears covered (SteamVoice.Said, my
    // own from SpeechToText); a covered swear is a few small red pieces. Somebody who talks and has no words yet has "…".
    // Drawn as the name tags are (MatchNameplate): OnGUI, under every panel, none behind a wall.
    [DisallowMultipleComponent]
    public sealed class SpeechBubbles : MonoBehaviour
    {
        static readonly Color Ink = new Color32(29, 21, 48, 255), Paper = new Color32(255, 253, 246, 255), Hot = new Color32(226, 59, 46, 255);
        // Full size to Near metres, Small of it from Far on; gone beyond Gone. My own is Mine of it: it stands before my eyes.
        const float Near = 8f, Far = 24f, Small = .55f, Gone = 45f, Mine = .62f;
        // Letters in one line, about.
        const float LineLetters = 11f;
        const float FadeOut = .25f, Pop = .2f, DotsAfter = .25f;
        // Two side by side do not change places with every step: whoever has the lower place counts as this much nearer.
        const float Keeps = 1.5f;

        public bool On { get; set; } = true;
        // A loading screen or the like stands before the scene: the letters are made ready behind it (Letters).
        public bool Covered { get; set; }

        sealed class Bubble
        {
            public ulong Id;
            public ushort Number;
            public string Text = "";
            public bool Shout, Dots;
            public float Born, Changed, Ends, Talks;
            public readonly List<Part> Parts = new List<Part>();
            public string Laid;
            public int LaidSize;
            public bool LaidShout;
            public float Width, Height;
            // How far its box stands above its place over the head, for whoever is nearer (screen pixels); when it was last drawn.
            public float Lifted, Seen = -1f;
            public Font Font;
        }

        struct Part { public string Text; public int Sign; public float X, Y, W; }

        readonly Dictionary<ulong, Bubble> bubbles = new Dictionary<ulong, Bubble>();
        readonly List<(Bubble bubble, ISpeakingPiece piece, Vector3 at, float far, float order)> shown =
            new List<(Bubble, ISpeakingPiece, Vector3, float, float)>();
        // Where each box goes, and what it takes up with a shout's points around it.
        readonly List<Rect> boxes = new List<Rect>(), taken = new List<Rect>();
        readonly GUIContent content = new GUIContent();
        readonly StringBuilder run = new StringBuilder();
        GUIStyle lettering;
        static Texture2D tail;
        static readonly Texture2D[] signs = new Texture2D[6];

        void Awake() => useGUILayout = false;

        // Words for the bubble of `id`: a new utterance starts it anew, the same one goes on in it.
        public void Say(ulong id, ushort number, bool last, bool shout, string text)
        {
            float now = Time.unscaledTime;
            text = BubbleWire.Clean(text);
            if (!bubbles.TryGetValue(id, out var b)) bubbles[id] = b = new Bubble { Id = id };
            bool fresh = b.Number != number || b.Text == "" || Over(b, now);
            if (fresh && text == "") return;
            if (fresh) { b.Born = now; b.Shout = false; }
            b.Number = number;
            if (text != "") b.Text = text;
            b.Shout |= shout;
            b.Changed = now;
            // Time to read it, once it is all there; and if the end never comes.
            b.Ends = now + (last ? Mathf.Min(4.5f, 1.5f + .07f * b.Text.Length) : 4f);
        }

        public void Clear() => bubbles.Clear();

        static bool Over(Bubble b, float now) => now > b.Ends + FadeOut;

        // What drawing them has taken since this was last asked, in Stopwatch ticks (the runtime's line in the log).
        public long Spent() { long s = spent; spent = 0; return s; }
        long spent;

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !On) return;
            if (Covered) Letters(4f);
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            DrawAll();
            spent += System.Diagnostics.Stopwatch.GetTimestamp() - from;
        }

        void DrawAll()
        {
            if (!SpeakingPieces.Any) { if (bubbles.Count > 0) bubbles.Clear(); return; }
            if (SettingsWindow.IsOpen || LoadingScreenView.Showing) return;
            var camera = Camera.main;
            if (camera == null) return;
            float now = Time.unscaledTime;
            shown.Clear();
            var pieces = SpeakingPieces.All;
            for (int i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[i];
                if (!piece.Shown) continue;
                ulong id = piece.Self ? VoiceBoard.Self : piece.Id;
                bool talks = VoiceBoard.IsTalking(id, out _);
                if (!bubbles.TryGetValue(id, out var b))
                {
                    if (!talks) continue;
                    bubbles[id] = b = new Bubble { Id = id };
                }
                b.Talks = talks ? b.Talks + Time.unscaledDeltaTime : 0f;
                if (b.Text != "" && Over(b, now)) b.Text = "";
                if (b.Text == "")
                {
                    if (b.Talks < DotsAfter) { b.Dots = false; continue; }
                    if (!b.Dots) { b.Dots = true; b.Born = now; }
                }
                float far = Vector3.Distance(camera.transform.position, piece.Head);
                if (far > Gone || !piece.OnScreen(camera, out var at)) continue;
                bool fresh = now - b.Seen > .1f;
                b.Seen = now;
                if (fresh) b.Lifted = -1f;
                shown.Add((b, piece, at, far, fresh || b.Lifted > 1f ? far : far - Keeps));
            }
            if (shown.Count == 0) return;
            // The nearest takes its place first and is drawn last.
            shown.Sort((x, y) => x.order.CompareTo(y.order));
            int depth = GUI.depth;
            var matrix = GUI.matrix;
            var color = GUI.color;
            GUI.depth = 90;
            GUI.color = Color.white;
            float ui = Mathf.Clamp(Screen.height / 900f, .8f, 2.4f);
            boxes.Clear();
            taken.Clear();
            for (int i = 0; i < shown.Count; i++) boxes.Add(Room(shown[i].bubble, shown[i].piece, shown[i].at, shown[i].far, ui));
            for (int i = shown.Count - 1; i >= 0; i--) Draw(shown[i].bubble, shown[i].piece, shown[i].at, boxes[i], ui, now);
            GUI.matrix = matrix;
            GUI.color = color;
            GUI.depth = depth;
        }

        static float Size(Bubble b, ISpeakingPiece piece, float far) =>
            (piece.Self ? Mine : Mathf.Lerp(1f, Small, Mathf.InverseLerp(Near, Far, far))) * (b.Shout ? 1.15f : 1f);

        // Where the bubble's box goes (screen pixels, y down): over the head, over whoever is nearer, inside the screen. A
        // shout's points cover nobody's words, and one that stands over another keeps its tail free of it.
        Rect Room(Bubble b, ISpeakingPiece piece, Vector3 at, float far, float ui)
        {
            int size = Mathf.RoundToInt(30 * ui);
            Lay(b, size);
            float k = Size(b, piece, far), w = b.Width * k, h = b.Height * k, edge = size * .25f;
            // Above the name tag, which stands on the same point.
            float bottom = Screen.height - at.y - (piece.Self && !GameSettings.ShowMyName ? 2f : 27f * Mathf.Clamp(Screen.height / 900f, .8f, 1.6f)) - size * (b.Shout ? 1f : .55f) * k;
            var box = new Rect(Mathf.Clamp(at.x - w / 2, edge, Mathf.Max(edge, Screen.width - w - edge)), bottom - h, w, h);
            bool shout = b.Shout && b.Text != "";
            float points = size * k * (shout ? .5f : .1f), under = size * k * (shout ? .9f : .55f);
            for (int round = 0; round < taken.Count; round++)
                foreach (var other in taken)
                    if (new Rect(box.x - points, box.y - points, w + 2 * points, h + points + under).Overlaps(other)) box.y = other.y - h - under - .5f;
            box.y = Mathf.Max(edge, box.y);
            taken.Add(new Rect(box.x - points, box.y - points, w + 2 * points, h + 2 * points));
            // One that is there already slides to its new place.
            float lift = bottom - box.yMax;
            b.Lifted = b.Lifted < 0f ? lift : Mathf.Lerp(b.Lifted, lift, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            box.y = bottom - b.Lifted - h;
            return box;
        }

        void Draw(Bubble b, ISpeakingPiece piece, Vector3 at, Rect box, float ui, float now)
        {
            int size = Mathf.RoundToInt(30 * ui);
            float age = now - b.Born, k = box.width / b.Width;
            float alpha = b.Text == "" ? 1f : 1f - Mathf.Clamp01((now - b.Ends) / FadeOut);
            if (piece.Self) alpha *= .9f;
            if (alpha <= 0f) return;
            float pop = age < Pop ? 1f + .16f * Mathf.Sin(Mathf.PI * age / Pop) - (1f - age / Pop) * .45f : 1f;
            float shake = b.Shout && !GameSettings.ReduceShake ? Mathf.Sin(now * 34f) * Mathf.Max(0f, 1f - age / 1.1f) * 1.3f : 0f;
            // Drawn around the box's lower middle, one unit a pixel of the full size.
            var foot = new Vector2(box.center.x, box.yMax);
            GUI.matrix = Matrix4x4.TRS(foot, Quaternion.Euler(0, 0, shake), new Vector3(k * pop, k * pop, 1f));
            float w = b.Width, h = b.Height, line = Mathf.Max(2f, size * .1f);
            var body = new Rect(-w / 2, -h, w, h);
            // The tail reaches down to where it would be over the head alone, behind the nearer ones' boxes.
            float up = Mathf.Max(0f, b.Lifted / k), tx = Mathf.Clamp((at.x - foot.x) / k, -w / 2 + size * .7f, w / 2 - size * .7f);
            bool shout = b.Shout && b.Text != "";
            float drop = size * (shout ? 1.05f : .55f) + up, wide = size * (shout ? 1f : .62f) + Mathf.Min(up * .12f, size * .3f);
            if (w < size * 1.4f) tx = 0f;
            Color ink = Fade(Ink, alpha), paper = Fade(Paper, alpha);
            float round = Mathf.Min(h * .5f, size * .8f);
            if (shout)
            {
                // A shout: points all around the box, the outline of all of them first, then the paper.
                GUI.DrawTexture(new Rect(tx - wide / 2, -line, wide, drop + line), Tail(), ScaleMode.StretchToFill, true, 0, ink, 0, 0);
                Points(body, size, line, ink);
                Box(new Rect(body.x - line, body.y - line, w + 2 * line, h + 2 * line), ink, size * .3f + line);
                Points(body, size, 0f, paper);
                Box(body, paper, size * .3f);
                GUI.DrawTexture(new Rect(tx - wide / 2 + line * 1.5f, -line * .6f, wide - line * 3f, drop - line * 2.4f), Tail(), ScaleMode.StretchToFill, true, 0, paper, 0, 0);
            }
            else
            {
                Box(new Rect(body.x - line, body.y - line + size * .12f, w + 2 * line, h + 2 * line), new Color(0, 0, 0, .22f * alpha), round + line);
                GUI.DrawTexture(new Rect(tx - wide / 2, -line, wide, drop + line), Tail(), ScaleMode.StretchToFill, true, 0, ink, 0, 0);
                Box(new Rect(body.x - line, body.y - line, w + 2 * line, h + 2 * line), ink, round + line);
                Box(body, paper, round);
                GUI.DrawTexture(new Rect(tx - wide / 2 + line * 1.3f, -line * .6f, wide - line * 2.6f, drop - line * 1.5f), Tail(), ScaleMode.StretchToFill, true, 0, paper, 0, 0);
            }
            if (b.Text == "")
            {
                float dot = size * .24f;
                for (int i = 0; i < 3; i++)
                {
                    float hop = Mathf.Max(0f, Mathf.Sin(now * 7f - i * .9f)) * size * .16f;
                    Box(new Rect((i - 1) * size * .42f - dot / 2, -h / 2 - dot / 2 - hop, dot, dot), ink, dot / 2);
                }
                return;
            }
            Style(b.Font, size);
            lettering.normal.textColor = ink;
            foreach (var part in b.Parts)
            {
                float x = -w / 2 + part.X, y = -h + part.Y;
                if (part.Sign >= 0)
                    GUI.DrawTexture(new Rect(x, y - size * .08f, part.W, size * 1.05f), Sign(part.Sign), ScaleMode.ScaleToFit, true, 0, Fade(Hot, alpha), 0, 0);
                else
                {
                    content.text = part.Text;
                    lettering.Draw(new Rect(x, y - size * .1f, part.W + size, size * 1.2f), content, false, false, false, false);
                }
            }
        }

        // The points of a shout around its box, each as long as its place says, so that they stand still while it is shown.
        void Points(Rect body, float size, float outline, Color color)
        {
            var basis = GUI.matrix;
            int across = Mathf.Max(2, Mathf.RoundToInt(body.width / (size * .92f))), up = Mathf.Max(1, Mathf.RoundToInt(body.height / (size * 1.05f)));
            float wide = size * 1.12f, inside = size * .3f;
            for (int i = 0; i < 2 * (across + up) + 4; i++)
            {
                Vector2 at, way;
                if (i < 2 * across)
                {
                    float t = (i / 2 + .5f) / across, side = i % 2 == 0 ? -1f : 1f;
                    at = new Vector2(body.x + body.width * t, side < 0f ? body.y : body.yMax);
                    way = new Vector2((t - .5f) * 1.1f, side);
                }
                else if (i < 2 * (across + up))
                {
                    int k = i - 2 * across;
                    float t = (k / 2 + .5f) / up, side = k % 2 == 0 ? -1f : 1f;
                    at = new Vector2(side < 0f ? body.x : body.xMax, body.y + body.height * t);
                    way = new Vector2(side, (t - .5f) * .9f);
                }
                else
                {
                    int k = i - 2 * (across + up);
                    way = new Vector2(k % 2 == 0 ? -1f : 1f, k < 2 ? -.8f : .8f);
                    at = new Vector2(way.x < 0f ? body.x + inside * .5f : body.xMax - inside * .5f, way.y < 0f ? body.y + inside * .5f : body.yMax - inside * .5f);
                }
                float length = size * (.34f + .3f * Mathf.Repeat(Mathf.Sin((i + 3) * 127.1f) * 43758.5f, 1f));
                GUI.matrix = basis * Matrix4x4.TRS(at, Quaternion.Euler(0, 0, Mathf.Atan2(-way.x, way.y) * Mathf.Rad2Deg), Vector3.one);
                GUI.DrawTexture(new Rect(-wide / 2 - outline * 1.6f, -inside, wide + 3.2f * outline, inside + length + outline * 2.6f), Tail(), ScaleMode.StretchToFill, true, 0, color, 0, 0);
            }
            GUI.matrix = basis;
        }

        static Color Fade(Color c, float alpha) { c.a *= alpha; return c; }
        static void Box(Rect r, Color c, float round) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, round);

        // The title face that has every letter, or else all of it in the body font.
        static Font FontOf(string letters)
        {
            var face = RuntimePanels.DisplayFaceFor(letters);
            return face != null ? face : RuntimePanels.BodyFor(letters);
        }

        void Style(Font font, int size)
        {
            if (lettering == null)
                lettering = new GUIStyle { alignment = TextAnchor.MiddleLeft, richText = false, wordWrap = false, clipping = TextClipping.Overflow };
            lettering.font = font;
            lettering.fontStyle = RuntimePanels.IsDisplay(font) ? FontStyle.Normal : FontStyle.Bold;
            lettering.fontSize = size;
        }

        // Words into lines, the covered swears as signs.
        void Lay(Bubble b, int size)
        {
            string text = b.Text == "" ? "…" : b.Text;
            if (b.Laid == text && b.LaidShout == b.Shout && b.LaidSize == size) return;
            b.Laid = text;
            b.LaidShout = b.Shout;
            b.LaidSize = size;
            b.Parts.Clear();
            float padX = size * (b.Shout ? .7f : .55f), padY = size * (b.Shout ? .5f : .34f);
            if (b.Text == "") { b.Width = size * 1.9f; b.Height = size * 1.15f; return; }
            run.Clear();
            foreach (char c in text) if (SpeechFilter.Pieces.IndexOf(c) < 0) run.Append(c);
            string letters = run.ToString();
            b.Font = FontOf(letters);
            Style(b.Font, size);
            float most = size * LineLetters, space = size * .3f, x = 0f, y = 0f, widest = 0f, high = size * 1.18f;
            int from = 0;   // the first part of this line
            void Close()
            {
                widest = Mathf.Max(widest, x);
                lines.Add((from, b.Parts.Count, x));
                from = b.Parts.Count;
                x = 0f;
                y += high;
            }
            lines.Clear();
            foreach (string word in Words(text, most))
            {
                int first = b.Parts.Count;
                float w = 0f;
                run.Clear();
                void Flush()
                {
                    if (run.Length == 0) return;
                    content.text = run.ToString();
                    float wide = lettering.CalcSize(content).x;
                    b.Parts.Add(new Part { Text = content.text, Sign = -1, X = w, Y = y, W = wide });
                    w += wide;
                    run.Clear();
                }
                foreach (char c in word)
                {
                    int sign = SpeechFilter.Pieces.IndexOf(c);
                    if (sign < 0) { run.Append(c); continue; }
                    Flush();
                    b.Parts.Add(new Part { Sign = sign, X = w, Y = y, W = size * .66f });
                    w += size * .72f;
                }
                Flush();
                float start = x > 0f ? x + space : 0f;
                if (x > 0f && start + w > most)
                {
                    // It does not fit: the line ends before it.
                    int count = b.Parts.Count - first;
                    var moved = b.Parts.GetRange(first, count);
                    b.Parts.RemoveRange(first, count);
                    Close();
                    b.Parts.AddRange(moved);
                    start = 0f;
                }
                for (int i = b.Parts.Count - 1, n = b.Parts.Count - from; n > 0 && i >= first; i--, n--)
                {
                    var p = b.Parts[i];
                    p.X += start;
                    p.Y = y;
                    b.Parts[i] = p;
                }
                x = start + w;
            }
            if (b.Parts.Count > from) Close();
            foreach (var l in lines)
                for (int i = l.from; i < l.to; i++)
                {
                    var p = b.Parts[i];
                    p.X += padX + (widest - l.width) / 2;
                    p.Y += padY;
                    b.Parts[i] = p;
                }
            b.Width = Mathf.Max(size * 1.9f, widest + 2 * padX);
            if (widest + 2 * padX < b.Width)
                for (int i = 0; i < b.Parts.Count; i++) { var p = b.Parts[i]; p.X += (b.Width - widest - 2 * padX) / 2; b.Parts[i] = p; }
            b.Height = lines.Count * high + 2 * padY - size * .1f;
        }

        readonly List<(int from, int to, float width)> lines = new List<(int, int, float)>();

        // What is between two spaces; longer than a line (Chinese has none), in even parts, no two of which fit on one.
        IEnumerable<string> Words(string text, float most)
        {
            foreach (string word in text.Split(' '))
            {
                content.text = word;
                int parts = Mathf.CeilToInt(lettering.CalcSize(content).x / most);
                for (int i = 0; i < parts; i++)
                {
                    int from = word.Length * i / parts;
                    yield return word.Substring(from, word.Length * (i + 1) / parts - from);
                }
            }
        }

        // ---------- shapes ----------

        // Behind a loading screen, one a call: the next of the shapes, drawn a point at a time. False when none is left.
        public bool Warm()
        {
            if (tail == null) { Tail(); return true; }
            for (int i = 0; i < signs.Length; i++) if (signs[i] == null) { Sign(i); return true; }
            return false;
        }

        // Inside OnGUI, behind a loading screen: measures the letters people say most (SpokenLetters) in the font a bubble
        // writes them in, until this frame has given `most` milliseconds to it. What it measured, "" when none is left. Unity 6
        // makes a letter when it is first measured or drawn, once for every size and weight, and opens a font's file at its
        // first letter (PITFALLS 71): on the user's PC a new sentence stopped the match for 4 to 20 ms, the first Chinese one
        // for 0.24 to 0.4 s (12-27).
        public string Letters(float most)
        {
            if (readyFor != Loc.Lang) { readyFor = Loc.Lang; ready = 0; }
            string own = SpokenLetters.Of(readyFor);
            int all = own.Length + SpokenLetters.OfEach.Length;
            if (ready >= all) return "";
            run.Clear();
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            float took;
            do
            {
                string next = ready < own.Length ? own.Substring(ready, Mathf.Min(3, own.Length - ready)) : SpokenLetters.OfEach[ready - own.Length];
                ready += ready < own.Length ? next.Length : 1;
                Style(FontOf(next), 30);
                content.text = next;
                lettering.CalcSize(content);
                run.Append(next);
                took = (System.Diagnostics.Stopwatch.GetTimestamp() - from) * 1000f / System.Diagnostics.Stopwatch.Frequency;
            }
            while (took < most && ready < all);
            readyTook += took;
            readyLongest = Mathf.Max(readyLongest, took);
            if (ready >= all)
            {
                Debug.Log($"[ChessFight] 말풍선: 글자 {all}개 준비({readyFor}), 모두 {readyTook:0} ms, 가장 긴 장면 {readyLongest:0.0} ms");
                readyTook = readyLongest = 0f;
            }
            return run.ToString();
        }

        // Unity keeps the letters for as long as the game runs, whichever bubbles asked for them.
        static string readyFor;
        static int ready;
        static float readyTook, readyLongest;

        static Texture2D Tail()
        {
            if (tail != null) return tail;
            const int N = 64;
            tail = Blank(N, N);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // Wide at the top, bent to its point.
                    float t = (y + .5f) / N, half = .5f * Mathf.Pow(t, 1.35f);
                    float d = (half - Mathf.Abs((x + .5f) / N - .5f)) * N;
                    tail.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(d + .5f)));
                }
            tail.Apply();
            return tail;
        }

        // The six pieces a swear is drawn with, in SpeechFilter.Pieces' order.
        static Texture2D Sign(int i)
        {
            if (signs[i] != null) return signs[i];
            var shape = i == 0 ? ChessOutlines.Pawn : i == 1 ? ChessOutlines.Knight : i == 2 ? ChessOutlines.Rook
                      : i == 3 ? ChessOutlines.Bishop : i == 4 ? ChessOutlines.Queen : ChessOutlines.King;
            const int W = 52, H = 80;
            var t = Blank(W, H);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int inside = 0;
                    for (int s = 0; s < 4; s++)
                    {
                        // The outlines are 100 wide, 196 high, y down; made broader here, to read small.
                        var p = new Vector2((x + .25f + .5f * (s & 1)) / W * 100f, 200f - (y + .25f + .5f * (s >> 1)) / H * 200f);
                        bool hit = Inside(shape, p);
                        if (i == 0) hit |= (p - new Vector2(ChessOutlines.PawnHead.x, ChessOutlines.PawnHead.y)).magnitude <= ChessOutlines.PawnHead.z;
                        if (i == 4) foreach (var ball in ChessOutlines.QueenBalls) hit |= (p - new Vector2(ball.x, ball.y)).magnitude <= ball.z;
                        if (hit) inside++;
                    }
                    t.SetPixel(x, y, new Color(1, 1, 1, inside / 4f));
                }
            t.Apply();
            return signs[i] = t;
        }

        static bool Inside(Vector2[] shape, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
                if ((shape[i].y > p.y) != (shape[j].y > p.y) && p.x < (shape[j].x - shape[i].x) * (p.y - shape[i].y) / (shape[j].y - shape[i].y) + shape[i].x)
                    inside = !inside;
            return inside;
        }

        static Texture2D Blank(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
    }
}
