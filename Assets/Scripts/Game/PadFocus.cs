using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace ChessFight.Game
{
    /// <summary>
    /// The menus by controller (R1237, the user 2026-12-30: "마우스 포인터로 움직이는게 아니라 컨트롤러로 다 움직여야 해"): one thing on the screen is
    /// chosen, the left stick and the d-pad go from it to the next one that way, A presses it, B goes back, LB and RB turn the tabs and
    /// the right stick scrolls. PadRing lights the chosen thing.
    ///
    /// No screen says where the stick goes: whatever can be pressed is found as the mouse would find it - every Button of every UI
    /// Toolkit panel that shows, is on and has nothing lying over it - and the nearest one in the stick's direction is next. A screen
    /// only says what cannot be seen from outside: something pressed that is no Button (<see cref="Mark"/>), a value A
    /// takes in hand (<see cref="Adjust"/>), a list that scrolls (<see cref="Scroller"/>), a row of tabs (<see cref="Tabs"/>), a line to write
    /// in (<see cref="Text"/>), where to begin (<see cref="First"/>). The screens drawn with IMGUI say it as they draw (<see cref="Offer"/>).
    ///
    /// The real cursor stays where the player left it, unseen, and has no part in this (the user 2026-12-30: "마우스가 같이 따라가면서
    /// 패드랑 같이 움직였어"). UI Toolkit is sent the pointer events of a mouse standing on the chosen thing; a screen drawn with IMGUI asks
    /// <see cref="Took(string)"/> and <see cref="Under"/>, one that reads the mouse itself <see cref="Took(VisualElement)"/>. The mouse moved
    /// or a key pressed, it is seen again and the light goes.
    /// </summary>
    public static class PadFocus
    {
        // ---------------------------------------------------------------- what a screen says

        sealed class Note
        {
            public int First;
            public bool Press, Skip, Triggers, Writes, Sends;
            public Action<int> Step, Turn;
            public Action<float> Scroll;
            public Action Do, Done, Left, Lit;
            public Func<bool> Turns;
            public string Row;
        }

        static readonly ConditionalWeakTable<VisualElement, Note> notes = new ConditionalWeakTable<VisualElement, Note>();

        static Note Of(VisualElement e) => notes.GetOrCreateValue(e);
        static Note Said(VisualElement e) => e != null && notes.TryGetValue(e, out var note) ? note : null;

        /// <summary>Pressed like a button without being one.</summary>
        public static void Mark(VisualElement e) { if (e != null) Of(e).Press = true; }
        /// <summary>The things in here light the whole row of this class they stand in, not themselves alone (a value of the settings).</summary>
        public static void Rowed(VisualElement e, string rowClass) { if (e != null) Of(e).Row = rowClass; }
        /// <summary>Never chosen (the same thing can be pressed elsewhere).</summary>
        public static void Skip(VisualElement e) { if (e != null) Of(e).Skip = true; }
        /// <summary>A screen begins on the one with the most of this (else on its gold button).</summary>
        public static void First(VisualElement e, int weight = 10) { if (e != null) Of(e).First = weight; }
        /// <summary>A value: A takes it in hand, then left and right change it, and A or B lets it go (the user 2026-12-30: "L을 왼쪽으로 가고
        /// 싶어도 안가 이런 조절 하는 건 a를 누른 후 조절을 할 수 있게 해"). Until then the stick goes past it like past a button. In hand it has
        /// the class <see cref="InHand"/>. What is inside is not chosen by itself.</summary>
        public static void Adjust(VisualElement e, Action<int> step)
        {
            if (e == null) return;
            var note = Of(e);
            note.Press = true;
            note.Step = step;
        }
        /// <summary>A list longer than its window: <paramref name="by"/> scrolls it, in the panel's units, down being more.</summary>
        public static void Scroller(VisualElement window, Action<float> by) { if (window != null) Of(window).Scroll = by; }
        /// <summary>A row of tabs LB and RB turn (LT and RT: <paramref name="triggers"/>), -1 or 1.</summary>
        public static void Tabs(VisualElement row, Action<int> turn, bool triggers = false, Func<bool> when = null)
        {
            if (row == null) return;
            var note = Of(row);
            note.Turn = turn;
            note.Triggers = triggers;
            note.Turns = when;
        }
        /// <summary>A line to write in: A opens the keyboard on the screen (PadKeyboard), whose 완료 (보내기: <paramref name="sends"/>) does
        /// <paramref name="done"/>; gone back from with B it does <paramref name="left"/>.</summary>
        public static void Text(TextField field, Action done, bool sends = false, Action left = null)
        {
            if (field == null) return;
            var note = Of(field);
            note.Press = note.Writes = true;
            note.Done = done;
            note.Sends = sends;
            note.Left = left;
        }
        /// <summary>Told each time it becomes the chosen one (a list that lights a row itself).</summary>
        public static void WhenChosen(VisualElement e, Action what) { if (e != null) Of(e).Lit = what; }
        /// <summary>A does this, without the mouse (the keyboard on the screen: a click would take the focus from the line written in).</summary>
        public static void Do(VisualElement e, Action what)
        {
            if (e == null) return;
            var note = Of(e);
            note.Press = true;
            note.Do = what;
        }
        /// <summary>The page was turned: the choice begins anew on what is there now.</summary>
        public static void Afresh()
        {
            Hand(null);
            now = default;
            past.Clear();
            wanted = null;
            lostAt = -1f;
            chooseAt = 0f;
        }
        /// <summary>This one is chosen as soon as it can be; of a window, where it begins. Only for who has the controller in hand.</summary>
        public static void To(VisualElement e)
        {
            if (!GamePad.Showing) return;
            wanted = e;
            wantedUntil = Time.unscaledTime + .8f;
            wantAt = 0f;
        }

        struct Offered { public Rect At; public float Lean; public int Frame; public bool First; }
        static readonly Dictionary<string, Offered> offers = new Dictionary<string, Offered>();
        static readonly List<string> stale = new List<string>();

        /// <summary>A screen drawn with IMGUI: this can be pressed there now (the game's pixels, y down). Said each time it is drawn;
        /// while anything is offered, nothing under it is chosen.</summary>
        public static void Offer(string id, Rect at, float lean = 0f, bool first = false)
        {
            if (!GamePad.InMenu || !GamePad.Showing || Event.current == null || Event.current.type != EventType.Repaint) return;
            offers[id] = new Offered { At = at, Lean = lean, Frame = Time.frameCount, First = first };
        }

        // ---------------------------------------------------------------- what others may ask

        /// <summary>The controller is choosing now: the cursor is not to be seen (who shows it every frame asks this).</summary>
        public static bool Active { get; private set; }
        /// <summary>The chosen thing (an IMGUI one: its name), for the light on it and the capture tools.</summary>
        public static VisualElement Chosen => now.What;
        public static string ChosenId => now.Id;

        internal static bool HasChoice => Active && now.Is && seen;
        internal static Rect ChosenAt => now.At;
        /// <summary>The row lit in its place (<see cref="Rowed"/>); none for most.</summary>
        internal static VisualElement ChosenRow
        {
            get
            {
                for (var e = now.What; e != null; e = e.hierarchy.parent)
                {
                    string row = Said(e)?.Row;
                    if (row == null) continue;
                    for (var up = now.What; up != null && up != e; up = up.hierarchy.parent) if (up.ClassListContains(row)) return up;
                    return null;
                }
                return null;
            }
        }
        /// <summary>How far its sides lean for each pixel of height (WalnutPlate).</summary>
        internal static float ChosenLean => now.What != null ? WalnutPlate.Slope(now.What) : now.Id != null && offers.TryGetValue(now.Id, out var said) ? said.Lean : 0f;
        /// <summary>The class of a value that is in hand.</summary>
        public const string InHand = "pad-hand";
        static VisualElement hand;
        /// <summary>A value is in hand: left and right change it.</summary>
        public static bool Adjusting => Active && hand != null && now.What == hand;

        static void Hand(VisualElement e)
        {
            if (hand == e) return;
            hand?.RemoveFromClassList(InHand);
            hand = e;
            hand?.AddToClassList(InHand);
        }

        /// <summary>B: the value in hand is let go, and that B does nothing else.</summary>
        internal static bool Release()
        {
            if (!Adjusting) return false;
            Hand(null);
            MenuSound.Play(MenuSound.Kind.Close);
            return true;
        }
        /// <summary>Counts up with every press, for the light to flash.</summary>
        internal static int Pressed { get; private set; }

        // ---------------------------------------------------------------- the panels on the screen

        sealed class Sheet
        {
            public VisualElement Root;
            public IPanel Panel;
            public float Order, Unit;   // Unit: the game's pixels to one of the panel's
        }

        struct Spot
        {
            public VisualElement What, View;   // View: the scrolling window it lies outside of now
            public string Id;
            public Rect At, Way;               // where it is; the part of it the stick's way is reckoned from
            public Vector2 Touch;
            public Sheet On;
            public int First;
            public bool Is => What != null || Id != null;
            public bool Same(in Spot other) => What != null ? What == other.What : Id != null && Id == other.Id;
        }

        static readonly List<Sheet> sheets = new List<Sheet>();
        static readonly List<Spot> spots = new List<Spot>();
        static readonly List<(VisualElement window, Sheet on)> views = new List<(VisualElement, Sheet)>();
        static readonly List<(VisualElement row, Sheet on, int live)> rows = new List<(VisualElement, Sheet, int)>();
        static float foundAt = -1f;

        static void FindSheets()
        {
            sheets.Clear();
            foreach (var document in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                var root = document.rootVisualElement;
                var settings = document.panelSettings;
                if (root?.panel == null || settings == null) continue;
                if (settings.targetTexture != null && !GamePad.Pretending) continue;   // (a picture, not a screen; the capture tool draws the screens so)
                bool there = false;
                foreach (var one in sheets) there |= one.Panel == root.panel;
                if (there) continue;
                float wide = root.panel.visualTree.layout.width;
                if (float.IsNaN(wide) || wide < 1f) continue;
                sheets.Add(new Sheet
                {
                    Root = root.panel.visualTree, Panel = root.panel, Order = settings.sortingOrder,
                    Unit = (settings.targetTexture != null ? settings.targetTexture.width : Screen.width) / wide
                });
            }
            sheets.Sort((a, b) => b.Order.CompareTo(a.Order));
        }

        // Everything that can be chosen now.
        static void Find()
        {
            foundAt = Time.unscaledTime;
            spots.Clear();
            views.Clear();
            rows.Clear();
            bool writing = PadKeyboard.IsOpen;
            if (!writing && FindOffers()) { Renew(); return; }
            FindSheets();
            foreach (var sheet in sheets)
                if (!writing) Walk(sheet, sheet.Root, null, null);
                else if (PadKeyboard.Root?.panel == sheet.Panel) Walk(sheet, PadKeyboard.Root, null, null);
            // A button inside another: the outer one is what is left of it.
            for (int i = 0; i < spots.Count; i++)
                for (int j = 0; j < spots.Count; j++)
                {
                    if (i == j || spots[i].What == null || spots[j].What == null || !spots[i].What.Contains(spots[j].What)) continue;
                    var outer = spots[i];
                    float cut = spots[j].At.xMin - 1f;
                    if (cut > outer.Way.xMin + 8f && cut < outer.Way.xMax) { outer.Way.xMax = cut; spots[i] = outer; }
                }
            Renew();
        }

        // What is chosen, as it was just found (its window may have moved, the screen another size).
        static void Renew()
        {
            foreach (var spot in spots) if (spot.Same(now)) { now = spot; return; }
        }

        static bool FindOffers()
        {
            stale.Clear();
            foreach (var pair in offers)
            {
                if (Time.frameCount - pair.Value.Frame > 2) { stale.Add(pair.Key); continue; }
                spots.Add(new Spot { Id = pair.Key, At = pair.Value.At, Way = pair.Value.At, Touch = pair.Value.At.center, First = pair.Value.First ? 10 : 0 });
            }
            foreach (var id in stale) offers.Remove(id);
            return spots.Count > 0;
        }

        static Rect Scaled(Rect r, float by) => new Rect(r.x * by, r.y * by, r.width * by, r.height * by);

        static bool Gone(VisualElement e)
        {
            var style = e.resolvedStyle;
            return style.display == DisplayStyle.None || style.visibility == Visibility.Hidden || style.opacity < .05f;
        }

        // `window`: the scrolling one it is in; `inRow`: the row of tabs.
        static void Walk(Sheet sheet, VisualElement e, VisualElement window, VisualElement inRow)
        {
            if (Gone(e)) return;
            var note = Said(e);
            if (note != null)
            {
                if (note.Skip) return;
                if (note.Scroll != null)
                {
                    window = e;
                    if (Reached(sheet, e, e.worldBound, null, out _)) views.Add((e, sheet));
                }
                if (note.Turn != null && note.Turns?.Invoke() != false) { inRow = e; rows.Add((e, sheet, 0)); }
            }
            if (Presses(e, note))
            {
                if (Take(sheet, e, note, window, out var spot))
                {
                    spots.Add(spot);
                    if (inRow != null)
                        for (int i = 0; i < rows.Count; i++) if (rows[i].row == inRow) rows[i] = (inRow, sheet, rows[i].live + 1);
                }
                if (note != null && (note.Step != null || note.Writes)) return;
            }
            var inside = e.hierarchy;
            for (int i = 0; i < inside.childCount; i++) Walk(sheet, inside[i], window, inRow);
        }

        static bool Presses(VisualElement e, Note note) =>
            (note != null && note.Press || e is Button || e is TextField) && (e.pickingMode == PickingMode.Position || note?.Step != null || e is TextField) && e.enabledInHierarchy;

        static bool IsBack(VisualElement e) =>
            e.ClassListContains("ms-back") || e.ClassListContains("panel-x") || e.name == "s2-back" || e.name == "name-back" || e.name == "fc-close";

        static bool Take(Sheet sheet, VisualElement e, Note note, VisualElement window, out Spot spot)
        {
            spot = default;
            var box = e.worldBound;
            if (float.IsNaN(box.width) || box.width < 4f || box.height < 4f) return false;
            VisualElement outside = null;
            Vector2 touch;
            if (window != null && !window.worldBound.Contains(box.center))
            {
                // Beyond the window's edge: it can be chosen, and is scrolled to.
                if (!Reached(sheet, window, window.worldBound, null, out _)) return false;
                outside = window;
                touch = box.center;
            }
            else if (!Reached(sheet, e, box, note, out touch)) return false;
            var at = Scaled(box, sheet.Unit);
            spot = new Spot { What = e, View = outside, At = at, Way = at, Touch = touch * sheet.Unit, On = sheet, First = Weight(e, note) };
            return true;
        }

        // Where a screen begins when it does not say: on its one gold button, else on what is not its frame (tabs, a cross, the way back).
        static int Weight(VisualElement e, Note note)
        {
            if (note != null && note.First != 0) return note.First;
            if (e.ClassListContains("fb-gold") || e.ClassListContains("load-btn-gold")) return 5;
            if (e.ClassListContains("ms-card-on") || e.ClassListContains("pg-on") && e.ClassListContains("pg-card")) return 6;
            if (e.ClassListContains("a-top") || e.ClassListContains("chat-head") || e.ClassListContains("chat-send") || e.ClassListContains("chat-field")
                || e.ClassListContains("s2-quit") || e.ClassListContains("s2-reset")) return -8;
            if (e.ClassListContains("a-tab") || e.ClassListContains("s2-tab") || e.ClassListContains("s2-sub") || IsBack(e)) return -6;
            return 0;
        }

        static readonly Vector2[] Tries = { new Vector2(.5f, .5f), new Vector2(.2f, .5f), new Vector2(.8f, .5f), new Vector2(.5f, .22f), new Vector2(.5f, .78f), new Vector2(.08f, .5f) };

        // Whether the mouse would find it, and where on it.
        static bool Reached(Sheet sheet, VisualElement e, Rect box, Note note, out Vector2 touch)
        {
            bool window = note == null && Said(e)?.Scroll != null;
            foreach (var share in Tries)
            {
                touch = new Vector2(box.x + box.width * share.x, box.y + box.height * share.y);
                var hit = sheet.Panel.Pick(touch);
                if (hit == null) continue;
                // (a value's own place may let the mouse through to the line it stands on)
                bool on = window ? e == hit || e.Contains(hit) : note?.Step != null ? e == hit || e.Contains(hit) || hit.Contains(e) : Owner(hit) == e;
                if (on && !Covered(sheet, touch)) return true;
            }
            touch = box.center;
            return false;
        }

        static VisualElement Owner(VisualElement hit)
        {
            for (var e = hit; e != null; e = e.hierarchy.parent)
                if (e is Button || e is TextField || Said(e)?.Press == true) return e;
            return null;
        }

        static bool Covered(Sheet sheet, Vector2 at)
        {
            foreach (var above in sheets)
            {
                if (above == sheet || above.Order <= sheet.Order) return false;   // (from the top down)
                if (above.Panel.Pick(at * (sheet.Unit / above.Unit)) != null) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- the choice

        static Spot now;
        static readonly List<Spot> past = new List<Spot>();   // where the choice was before: the way back once a window over it shuts
        static VisualElement wanted;
        static float wantedUntil, wantAt, lostAt = -1f, chooseAt;
        static bool seen, reveal;
        const int Kept = 12;
        const float Lost = .09f, Late = .35f;

        internal static void Clear()
        {
            Afresh();
            offers.Clear();
            sheets.Clear();
            spots.Clear();
            there.Clear();
            parted = false;
            views.Clear();
            rows.Clear();
            Active = seen = reveal = pressing = holding = false;
            held = default;
            took = null;
            tookId = null;
            tookFrame = -10;
            hoverOn = null;
            stick = Vector2Int.zero;
            foundAt = -1f;
            Pressed = 0;
        }

        // The chosen thing is still there; where it is now.
        static bool Still()
        {
            if (!now.Is) return false;
            if (now.Id != null)
            {
                if (PadKeyboard.IsOpen || !offers.TryGetValue(now.Id, out var said) || Time.frameCount - said.Frame > 2) return false;
                now.At = now.Way = said.At;
                now.Touch = said.At.center;
                return true;
            }
            var e = now.What;
            if (e.panel == null || !e.enabledInHierarchy || offers.Count > 0 && !PadKeyboard.IsOpen && AnyOffer()) return false;
            VisualElement window = null;
            for (var p = e; p != null; p = p.hierarchy.parent)
            {
                if (Gone(p)) return false;
                if (window == null && Said(p)?.Scroll != null) window = p;
            }
            if (!Take(now.On, e, Said(e), window, out var fresh)) return false;
            now = fresh;
            return true;
        }

        static bool AnyOffer()
        {
            foreach (var one in offers.Values) if (Time.frameCount - one.Frame <= 2) return true;
            return false;
        }

        static void Choose(in Spot spot, bool keep)
        {
            bool other = !now.Same(spot);
            if (other) Hand(null);
            if (keep && now.Is && other)
            {
                past.Add(now);
                if (past.Count > Kept) past.RemoveAt(0);
            }
            now = spot;
            seen = true;
            reveal = true;
            stuck = 0;
            lostAt = -1f;
            if (other) Said(spot.What)?.Lit?.Invoke();
        }

        // The wanted thing itself, else where the window begins that is wanted.
        static bool Take(VisualElement want)
        {
            int best = Best(want);
            if (best < 0) return false;
            wanted = null;
            if (!spots[best].Same(now)) Choose(spots[best], true);
            return true;
        }

        // Where a screen begins: the heaviest, the highest panel's before a lower one's, then the one at the top left.
        static int Best(VisualElement inside = null)
        {
            int best = -1;
            float score = 0f;
            for (int i = 0; i < spots.Count; i++)
            {
                var spot = spots[i];
                if (inside != null && spot.What == inside) return i;   // (Contains leaves the thing itself out)
                if (inside != null && (spot.What == null || !inside.Contains(spot.What))) continue;
                float mine = -spot.First * 1e7f - (spot.On?.Order ?? 0f) * 1e4f + spot.At.yMin + spot.At.xMin * .25f;
                if (best >= 0 && mine >= score) continue;
                best = i;
                score = mine;
            }
            return best;
        }

        static string Kind(VisualElement e)
        {
            foreach (var one in e.GetClasses()) if (!one.StartsWith("unity-", StringComparison.Ordinal)) return one;
            return "";
        }

        // A list drawn anew: the same kind of thing where the chosen one was.
        static int Heir()
        {
            if (now.What == null || now.What.panel != null || now.On == null) return -1;
            string kind = Kind(now.What);
            int best = -1;
            float least = Mathf.Max(24f, Mathf.Min(now.At.width, now.At.height) * .6f);
            for (int i = 0; i < spots.Count; i++)
            {
                if (spots[i].What == null || spots[i].On.Panel != now.On.Panel || Kind(spots[i].What) != kind) continue;
                float far = (spots[i].At.center - now.At.center).magnitude;
                if (far > least) continue;
                best = i;
                least = far;
            }
            return best;
        }

        static readonly List<Spot> there = new List<Spot>();   // what could be chosen when the choice was last good
        static bool parted;

        static bool Among(List<Spot> all, in Spot one)
        {
            foreach (var spot in all) if (spot.Same(one)) return true;
            return false;
        }

        // Nothing is chosen, or it is gone: back to where the choice was before a window opened over it, else where the screen begins.
        static void Begin()
        {
            if (!parted) { parted = true; there.Clear(); there.AddRange(spots); }
            Find();
            if (spots.Count == 0) { seen = false; return; }   // (what was chosen may come back: a curtain between two screens)
            if (wanted != null && Take(wanted)) return;
            int heir = Heir();
            if (heir >= 0)
            {
                bool inHand = hand != null && hand == now.What;
                Choose(spots[heir], false);
                if (inHand && Said(now.What)?.Step != null) Hand(now.What);   // (its row was drawn anew by the change itself)
                return;
            }
            // The way back is to what the window covered. What could be chosen all along is none: a screen that opens and leaves the
            // frame's buttons standing begins where it begins. Where nothing new came, only the chosen thing went: back one step.
            bool news = false;
            foreach (var spot in spots) news |= !Among(there, spot);
            for (int i = past.Count - 1; i >= 0; i--)
                foreach (var spot in spots)
                    if (spot.Same(past[i]) && (!news || !Among(there, spot))) { past.RemoveRange(i, past.Count - i); Choose(spot, false); return; }
            int best = Best();
            if (spots[best].First < 0 && Time.unscaledTime - lostAt < Late) { seen = false; return; }   // (only its frame is there yet: the page itself is still coming)
            // (a window that opened over what was chosen: that is where it goes back to)
            Choose(spots[best], now.Is && (now.Id != null || now.What.panel != null));
        }

        // ---------------------------------------------------------------- one step that way

        static bool Go(Vector2Int way)
        {
            if (way.x != 0 && Adjusting)
            {
                Said(now.What).Step(way.x);
                Pressed++;
                return true;
            }
            Hand(null);   // (up and down leave the value as it is now)
            Find();
            int best = Next(way, now);
            if (best < 0) return false;
            Choose(spots[best], true);
            return true;
        }

        static int Next(Vector2Int way, in Spot from)
        {
            int best = -1;
            for (int i = 0; i < spots.Count; i++)
                if (!spots[i].Same(from) && Better(way, from.Way, spots[i].Way, best < 0 ? (Rect?)null : spots[best].Way)) best = i;
            return best;
        }

#if UNITY_EDITOR
        /// <summary>For the capture tool: how many things can be chosen on the screen now, and those the stick never comes to from the chosen one.</summary>
        public static int Reach(List<string> missed)
        {
            Find();
            var been = new bool[spots.Count];
            var todo = new List<int>();
            for (int i = 0; i < spots.Count; i++) if (spots[i].Same(now)) { been[i] = true; todo.Add(i); }
            for (int at = 0; at < todo.Count; at++)
                foreach (var way in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                {
                    int next = Next(way, spots[todo[at]]);
                    if (next < 0 || been[next]) continue;
                    been[next] = true;
                    todo.Add(next);
                }
            for (int i = 0; i < spots.Count; i++)
                if (!been[i]) missed.Add((spots[i].Id ?? spots[i].What.name + " " + Kind(spots[i].What) + " " + (spots[i].What as TextElement)?.text) + " " + spots[i].At);
            return spots.Count;
        }
#endif

        // Which of two things is the next one that way: the rule Android's own focus goes by. One straight ahead comes before one to the
        // side; else the way there counts much more than how far it is to the side.
        static bool Better(Vector2Int way, Rect from, Rect a, Rect? other)
        {
            if (!Ahead(way, from, a)) return false;
            if (other == null) return true;
            var b = other.Value;
            if (Straight(way, from, a, b)) return true;
            if (Straight(way, from, b, a)) return false;
            return Far(way, from, a) < Far(way, from, b);
        }

        static bool Ahead(Vector2Int way, Rect from, Rect to)
        {
            if (way.x < 0) return (from.xMax > to.xMax || from.xMin >= to.xMax) && from.xMin > to.xMin;
            if (way.x > 0) return (from.xMin < to.xMin || from.xMax <= to.xMin) && from.xMax < to.xMax;
            if (way.y > 0) return (from.yMax > to.yMax || from.yMin >= to.yMax) && from.yMin > to.yMin;
            return (from.yMin < to.yMin || from.yMax <= to.yMin) && from.yMax < to.yMax;
        }

        static bool Beside(Vector2Int way, Rect a, Rect b) => way.x != 0 ? b.yMax > a.yMin + 2f && b.yMin < a.yMax - 2f : b.xMax > a.xMin + 2f && b.xMin < a.xMax - 2f;

        static bool Straight(Vector2Int way, Rect from, Rect a, Rect b)
        {
            if (!Beside(way, from, a) || Beside(way, from, b)) return false;
            bool clear = way.x < 0 ? from.xMin >= b.xMax : way.x > 0 ? from.xMax <= b.xMin : way.y > 0 ? from.yMin >= b.yMax : from.yMax <= b.yMin;
            return !clear || way.x != 0 || Gap(way, from, a) < Edge(way, from, b);
        }

        static float Gap(Vector2Int way, Rect from, Rect to) =>
            Mathf.Max(0f, way.x < 0 ? from.xMin - to.xMax : way.x > 0 ? to.xMin - from.xMax : way.y > 0 ? from.yMin - to.yMax : to.yMin - from.yMax);
        static float Edge(Vector2Int way, Rect from, Rect to) =>
            Mathf.Max(1f, way.x < 0 ? from.xMin - to.xMin : way.x > 0 ? to.xMax - from.xMax : way.y > 0 ? from.yMin - to.yMin : to.yMax - from.yMax);

        static float Far(Vector2Int way, Rect from, Rect to)
        {
            float ahead = Gap(way, from, to), aside = way.x != 0 ? from.center.y - to.center.y : from.center.x - to.center.x;
            return 13f * ahead * ahead + aside * aside;
        }

        // ---------------------------------------------------------------- the frame (GamePad.Frame)

        static Vector2Int stick;
        static float againAt;
        const float Wait = .36f, Again = .11f, AgainValue = .06f;

        /// <summary>What the pad says this frame: the buttons down and just gone down, the two sticks.</summary>
        internal static void Frame(bool on, int held, int fresh, Vector2 left, Vector2 right, float dt)
        {
            if (!on)
            {
                if (Active) { LetGo(); Hand(null); hoverOn = null; Active = false; seen = false; }
                if (!GamePad.InMenu) { now = default; past.Clear(); }   // (back in the match: the menu begins anew the next time)
                stick = Heading(held, left);   // (a stick held on the way into a menu chooses nothing until it is let go)
                return;
            }
            bool came = !Active;
            Active = true;
            float time = Time.unscaledTime;
            if (came) { stick = Heading(held, left); lostAt = -1f; chooseAt = 0f; cameAt = time; }

            if (wanted != null && time > wantedUntil) wanted = null;
            if (wanted != null && now.What == wanted) wanted = null;
            if (wanted != null && time >= wantAt)
            {
                wantAt = time + .05f;
                Find();
                Take(wanted);
            }
            if (Still()) { seen = true; parted = false; lostAt = -1f; if (time - foundAt > .25f) Find(); }
            else
            {
                if (lostAt < 0f) lostAt = time;
                if ((!now.Is || time - lostAt > Lost) && (wanted == null || time - lostAt > Late))
                {
                    seen = false;
                    if (time >= chooseAt) { chooseAt = time + .06f; Begin(); }
                }
            }

            Reveal();
            PadKeyboard.Step(held, fresh);
            var way = Heading(held, left);
            if (holding) stick = way;   // (a button held down stays the chosen one)
            else if (way != stick)
            {
                stick = way;
                if (way != Vector2Int.zero && now.Is) { Go(way); againAt = time + Wait; }
            }
            else if (way != Vector2Int.zero && time >= againAt && now.Is)
            {
                Go(way);
                againAt = time + (way.x != 0 && Adjusting ? AgainValue : Again);
            }

            if ((fresh & (GamePad.LB | GamePad.RB | GamePad.LT | GamePad.RT)) != 0 && !PadKeyboard.IsOpen && !Busy) Shoulder(fresh);
            Roll(right, dt);
            // (a jump pressed as the promotion cards came up over the match takes no card)
            if ((fresh & GamePad.A) != 0 && now.Is && seen && time - cameAt > Settle && !Busy) Press();
            Send((held & GamePad.A) != 0);
            Hover();
        }

        const float Settle = .22f;
        static float cameAt;

        // The d-pad, else the stick once it is well over; it stays that way until it is nearly back.
        static Vector2Int Heading(int held, Vector2 left)
        {
            int x = ((held & GamePad.Right) != 0 ? 1 : 0) - ((held & GamePad.Left) != 0 ? 1 : 0), y = ((held & GamePad.Up) != 0 ? 1 : 0) - ((held & GamePad.Down) != 0 ? 1 : 0);
            if (y != 0) return new Vector2Int(0, y);
            if (x != 0) return new Vector2Int(x, 0);
            float need = stick != Vector2Int.zero ? .3f : .5f;
            if (left.magnitude < need) return Vector2Int.zero;
            // (between two ways it keeps to the one it has)
            float side = Mathf.Abs(left.x) * (stick.x != 0 ? 1.25f : 1f), ahead = Mathf.Abs(left.y) * (stick.y != 0 ? 1.25f : 1f);
            return side > ahead ? new Vector2Int(left.x > 0f ? 1 : -1, 0) : new Vector2Int(0, left.y > 0f ? 1 : -1);
        }

        static void Shoulder(int fresh)
        {
            Find();
            bool triggers = (fresh & (GamePad.LT | GamePad.RT)) != 0;
            int by = (fresh & (GamePad.RB | GamePad.RT)) != 0 ? 1 : -1;
            float top = float.NegativeInfinity;
            VisualElement row = null;
            foreach (var one in rows)
                if (one.live > 1 && Said(one.row).Triggers == triggers && one.on.Order > top) { row = one.row; top = one.on.Order; }
            if (row == null) return;
            // (a turn of the triggers leaves the choice where it is, if it can)
            if (!triggers) Afresh();
            Said(row).Turn(by);
            chooseAt = 0f;
        }

        // ---------------------------------------------------------------- scrolling

        const float ScrollSpeed = 900f, Above = 54f, Below = 26f;

        // The chosen thing comes into its window.
        static void Reveal()
        {
            if (!reveal || !now.Is) return;
            if (now.What == null) { reveal = false; return; }
            VisualElement window = null;
            for (var p = now.What.hierarchy.parent; p != null && window == null; p = p.hierarchy.parent) if (Said(p)?.Scroll != null) window = p;
            if (window == null) { reveal = false; return; }
            Rect room = window.worldBound, box = now.What.worldBound;
            float margin = Mathf.Max(0f, Mathf.Min(1f, (room.height - box.height) / (Above + Below)));
            float up = box.yMin - (room.yMin + Above * margin), down = box.yMax - (room.yMax - Below * margin), by = up < 0f ? up : down > 0f ? down : 0f;
            if (Mathf.Abs(by) < .7f) { reveal = false; return; }
            float before = box.yMin;
            Said(window).Scroll(Mathf.Abs(by) < 3f ? by : by * Mathf.Clamp01(Time.unscaledDeltaTime * 22f));
            // At the end of the list it goes no further.
            if (Mathf.Abs(before - lastTop) < .05f) { if (++stuck > 4) reveal = false; }
            else stuck = 0;
            lastTop = before;
        }

        static float lastTop;
        static int stuck;

        static void Roll(Vector2 right, float dt)
        {
            float roll = Mathf.Abs(right.y) > Mathf.Abs(right.x) * .8f ? right.y * Mathf.Abs(right.y) : 0f;
            if (roll == 0f) return;
            // The list the choice is in, else the largest.
            VisualElement window = null;
            float most = 0f;
            foreach (var view in views)
            {
                if (view.window.panel == null) continue;
                var box = view.window.worldBound;
                float size = now.What != null && view.window.Contains(now.What) ? float.MaxValue : box.width * box.height;
                if (size > most) { window = view.window; most = size; }
            }
            if (window == null) return;
            reveal = false;
            Said(window).Scroll(-roll * ScrollSpeed * dt);
            // The choice stays in the window.
            if (now.What == null || now.View == null || !window.Contains(now.What)) return;
            Find();
            int best = -1;
            float least = 0f;
            for (int i = 0; i < spots.Count; i++)
            {
                if (spots[i].What == null || spots[i].View != null || !window.Contains(spots[i].What)) continue;
                float far = Mathf.Abs(spots[i].At.center.y - now.At.center.y) + Mathf.Abs(spots[i].At.center.x - now.At.center.x) * .5f;
                if (best >= 0 && far >= least) continue;
                best = i;
                least = far;
            }
            if (best < 0) return;
            Choose(spots[best], false);
            reveal = false;
        }

        // ---------------------------------------------------------------- pressing

        // A goes down on what is chosen and up again as it is let go, as the mouse's button would - but the real cursor has no part in
        // it (user 2026-12-30: it was seen going along). UI Toolkit is told by events of its own; IMGUI (Took) and the screens that read
        // the mouse themselves (Took, Holds) ask.
        static bool pressing, holding;
        static int holdFrame, tookFrame = -10;
        static float pressedAt;
        static Spot held;
        static string tookId;
        static VisualElement took;

        /// <summary>A press is on its way or not let go yet: the choice stays where it is.</summary>
        internal static bool Busy => pressing || holding;

        /// <summary>A screen that reads the mouse itself: A is down on this.</summary>
        public static bool Holds(VisualElement e) => holding && e != null && held.What == e;
        /// <summary>A was let go on this in this frame.</summary>
        public static bool Took(VisualElement e) => e != null && took == e && tookFrame == Time.frameCount;
        /// <summary>IMGUI: A is down on this (<see cref="Offer"/>).</summary>
        public static bool Holds(string id) => holding && held.Id != null && held.Id == id;
        /// <summary>IMGUI: A was let go on this. True once, in whichever event asks first.</summary>
        public static bool Took(string id)
        {
            if (tookId == null || tookId != id || Time.frameCount - tookFrame > 2) return false;
            tookId = null;
            return true;
        }
        /// <summary>IMGUI: this is under the pointer - under the mouse, or chosen while the controller chooses (the mouse's place says nothing then).</summary>
        public static bool Under(string id, bool mouse) => Active ? now.Id == id && HasChoice : mouse;

        // The press goes to its panel once the chosen thing has come into its window.
        static void Send(bool down)
        {
            if (holding)
            {
                if (down || Time.frameCount <= holdFrame) return;
                holding = false;
                tookFrame = Time.frameCount;
                took = held.What;
                tookId = held.Id;
                if (held.What?.panel != null) Tell(EventType.MouseUp, held.On, held.Touch / held.On.Unit);
                return;
            }
            if (!pressing) return;
            bool lost = !now.Is || now.What != null && now.What.panel == null;
            if (lost || Time.unscaledTime - pressedAt > .7f) { pressing = false; return; }
            if (!seen || now.View != null) return;
            pressing = false;
            holding = true;
            holdFrame = Time.frameCount;
            held = now;
            if (held.What != null) Tell(EventType.MouseDown, held.On, held.Touch / held.On.Unit);
        }

        /// <summary>The press is over without a click: the window went behind another, the mouse was taken up.</summary>
        internal static void LetGo()
        {
            pressing = false;
            if (!holding) return;
            holding = false;
            if (held.What?.panel != null) Tell(EventType.MouseUp, held.On, Nowhere);
        }

        static readonly Vector2 Nowhere = new Vector2(-10000f, -10000f);
        static Sheet hoverOn;
        static Vector2 hoverAt;

        // What is chosen lights up and says what it is as under the mouse (:hover, PointerEnter). The panel takes this for the pointer's
        // place until the mouse is moved again.
        static void Hover()
        {
            if (holding || !now.Is || !seen || now.View != null) return;
            if (hoverOn != null && (now.On == null || now.On.Panel != hoverOn.Panel))
            {
                if (hoverOn.Root?.panel != null) Tell(EventType.MouseMove, hoverOn, Nowhere);
                hoverOn = null;
            }
            if (now.On == null || now.What?.panel == null) return;
            var at = now.Touch / now.On.Unit;
            if (hoverOn != null && (at - hoverAt).sqrMagnitude < 4f) return;
            hoverOn = now.On;
            hoverAt = at;
            Tell(EventType.MouseMove, now.On, at);
        }

        static void Press()
        {
            Pressed++;
            var note = Said(now.What);
            if (note?.Do != null)
            {
                WalnutPlate.Pulse(now.What);
                note.Do();
                return;
            }
            if (note?.Step != null)
            {
                bool takes = hand != now.What;
                Hand(takes ? now.What : null);
                MenuSound.Play(takes ? MenuSound.Kind.Click : MenuSound.Kind.Close);
                return;
            }
            pressing = true;
            pressedAt = Time.unscaledTime;
            if (now.What is TextField field) PadKeyboard.Ask(field, note?.Done, note != null && note.Sends, note?.Left);
        }

        static void Tell(EventType type, Sheet on, Vector2 at)
        {
            var system = new Event { type = type, mousePosition = at, button = 0, clickCount = type == EventType.MouseMove ? 0 : 1, pointerType = UnityEngine.PointerType.Mouse };
            EventBase told = type == EventType.MouseDown ? PointerDownEvent.GetPooled(system)
                           : type == EventType.MouseUp ? PointerUpEvent.GetPooled(system) : (EventBase)PointerMoveEvent.GetPooled(system);
            using (told) on.Root.SendEvent(told);
        }
    }
}
