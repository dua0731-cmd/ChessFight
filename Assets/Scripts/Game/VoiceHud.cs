using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // One player on the match sheet (the runtime fills these from the session).
    public struct SheetPlayer
    {
        public ulong Id;
        public string Name;
        public bool Me, Party, Bot, VoiceOff;
    }

    // Who is on the match sheet: my team on the left, the other on the right, best first.
    public sealed class SheetData
    {
        // 0 white, 1 black: my team's colour (the pieces and the headings follow it).
        public int MyTeam;
        public readonly List<SheetPlayer> Mine = new List<SheetPlayer>();
        public readonly List<SheetPlayer> Theirs = new List<SheetPlayer>();
    }

    // The voice chat in a match (Docs/Architecture/UI.md "음성 채팅", R131), one panel on the persistent
    // runtime object like the chat:
    //   - top left, only while someone talks: their name and a loudspeaker in their channel's colour
    //     (party green, team blue), so nothing covers the match the rest of the time;
    //   - P shows the match sheet (경기 명단) in the middle while it is held: my team on the left, the other on the right, a leaning
    //     plate for each player (R1185; a ruled scoresheet called 기보지 before). Party members carry a green edge,
    //     the other teammates a blue one; each teammate has a mute button; "내 목소리" picks the party or the whole team.
    // While the sheet is open the mouse is the sheet's (GameSettings.PointerTaken): the camera stops
    // turning and the mouse buttons do nothing in the match, but the keys still move the character.
    // Steam-agnostic: the runtime hands over the sheet's players and the names.
    [DefaultExecutionOrder(-40)]
    [DisallowMultipleComponent]
    public sealed class VoiceHud : MonoBehaviour
    {
        public enum Layout { Hidden, Lobby, Match }

        // Over the scenes' HUDs, under the chat (50), the loading screen (100) and the settings (200).
        const float SortingOrder = 45f;
        const int TalkerRows = 8;
        const float FadeSeconds = .14f;

        static VoiceHud current;
        // True while the sheet is open and for a frame after Esc closed it: that Esc must not also leave
        // the match (Pawn Rush) or open a menu (Sword Fight).
        public static bool EscapeHeld => current != null && (current.open || Time.frameCount - current.closedFrame <= 1);
        public static bool SheetOpen => current != null && current.open;

        public Layout Where { get; set; }
        // True while a loading screen stands over the scene the sheet is for: the sheet and the talkers' names are drawn once
        // behind it, too faint to see. R1168 (user 12-24 "마이크도 확인해줘"): the sheet's first opening stopped the match for
        // about 64 ms, and the first word of someone new for up to 18, as their letters were made.
        public bool Behind { get; set; }
        const int WarmFrames = 3;
        const float WarmAlpha = .01f;
        bool wasBehind;
        int warmLeft;

        // How far down the talker list starts (a scene's own corner badge above it).
        public float TalkersTop { get; set; } = 18f;
        // The runtime's answers: who is on the sheet, and anyone's name.
        public Func<SheetData> Sheet;
        public Func<ulong, string> NameOf;

        PanelSettings ownedPanel;
        VisualElement root, talkersBox, sheetBox;
        readonly List<Talker> talkers = new List<Talker>();
        readonly List<Row> rows = new List<Row>();
        Label mineHead, theirsHead, keyCap, voiceNote;
        VisualElement mineKing, theirsKing;
        VisualElement legend, theirsLegend, picker;
        Button pickParty, pickTeam;
        bool open, cursorWasLocked;
        int closedFrame = -10;
        float sheetAlpha;

        sealed class Talker
        {
            public VisualElement Box, Tile;
            public ChessGlyphs.SpeakerMark Speaker;
            public ChessGlyphs.TalkBars Bars;
            public Label Name;
            public ulong Id;
            public float Alpha;
            public bool Wanted;
        }

        sealed class Side
        {
            public VisualElement Box, Tile, Piece;
            public Label Name, Tag;
            public ChessGlyphs.TalkBars Bars;
            public Button Mute;
            public ChessGlyphs.SpeakerMark MuteMark;
            public ulong Id;
        }

        sealed class Row
        {
            public Side Mine, Theirs;
        }

        public void Build()
        {
            current = this;
            root = RuntimePanels.Create(gameObject, Resources.Load<VisualTreeAsset>("VoiceHud"),
                                        Resources.Load<ThemeStyleSheet>("NetworkTheme"), null,
                                        new Vector2Int(1280, 720), out ownedPanel);
            if (root == null) return;
            if (ownedPanel != null) ownedPanel.sortingOrder = SortingOrder;
            // Not named after the UXML: Resources.Load<StyleSheet>("VoiceHud") returns the UXML's own
            // inline style sub-asset instead of a .uss of the same name.
            var sheetStyle = Resources.Load<StyleSheet>("VoiceChat");
            if (sheetStyle != null) root.styleSheets.Add(sheetStyle);
            else Debug.LogError("[ChessFight] Resources/VoiceChat.uss를 불러오지 못했습니다.");
            root.pickingMode = PickingMode.Ignore;
            talkersBox = root.Q<VisualElement>("vh-talkers");
            sheetBox = root.Q<VisualElement>("vh-sheet");
            if (talkersBox == null || sheetBox == null)
            { Debug.LogError("[ChessFight] VoiceHud.uxml의 이름이 VoiceHud와 맞지 않습니다."); root = null; return; }
            for (int i = 0; i < TalkerRows; i++) talkers.Add(NewTalker());
            BuildSheet();
            Show(sheetBox, false);
        }

        // ---------- the talker list ----------

        Talker NewTalker()
        {
            var t = new Talker { Box = Add(talkersBox, "vh-talker") };
            WalnutPlate.On(t.Box);
            t.Tile = Add(t.Box, "vh-talker-tile");
            t.Speaker = new ChessGlyphs.SpeakerMark(OnColour, 2.4f);
            t.Speaker.AddToClassList("vh-talker-icon");
            t.Tile.Add(t.Speaker);
            t.Name = Text(t.Box, "vh-talker-name", "");
            RuntimePanels.ChatFace(t.Name);   // R1168: a name never drawn before stopped the match for up to 34 ms as it came up
            t.Bars = new ChessGlyphs.TalkBars(VoiceBoard.TeamColor, talkers.Count * .11f);
            t.Bars.AddToClassList("vh-talker-bars");
            t.Box.Add(t.Bars);
            t.Box.style.display = DisplayStyle.None;
            return t;
        }

        void DrawTalkers(float dt)
        {
            talkersBox.style.top = TalkersTop;
            bool show = Where == Layout.Match && VoiceBoard.Running;
            foreach (var t in talkers) t.Wanted = false;
            if (show)
                foreach (var talking in VoiceBoard.Talking)
                {
                    // Theirs if they are on the list, else a free one (loops, not lambdas: this runs every frame).
                    Talker slot = null, free = null;
                    foreach (var t in talkers)
                    {
                        if (t.Id == talking.Id && (t.Alpha > 0f || t.Wanted)) { slot = t; break; }
                        if (free == null && t.Alpha <= 0f && !t.Wanted) free = t;
                    }
                    if (slot == null) slot = free;
                    if (slot == null) break;
                    slot.Wanted = true;
                    if (slot.Id != talking.Id || slot.Alpha <= 0f)
                    {
                        slot.Id = talking.Id;
                        string name = NameOf?.Invoke(talking.Id) ?? "";
                        slot.Name.text = talking.Id == VoiceBoard.Self ? Loc.F("{0} (나)", name) : name;
                        // The newest speaker goes to the bottom of the list.
                        slot.Box.BringToFront();
                    }
                    var color = VoiceBoard.ColorOf(talking.Channel);
                    slot.Speaker.Set(ChessGlyphs.SpeakerMark.Look.Talking, OnColour);
                    slot.Bars.SetColor(color);
                    slot.Tile.style.backgroundColor = color;
                }
            foreach (var t in talkers)
            {
                t.Alpha = Mathf.MoveTowards(t.Alpha, t.Wanted ? 1f : 0f, dt / FadeSeconds);
                t.Box.style.opacity = t.Alpha;
                t.Box.style.display = t.Alpha > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        // The mark on a tile of its channel's colour.
        static readonly Color OnColour = new Color(28 / 255f, 16 / 255f, 8 / 255f);

        // ---------- the match sheet ----------

        void BuildSheet()
        {
            sheetBox.pickingMode = PickingMode.Position;
            WalnutPlate.On(sheetBox);

            // The heading: 경기 명단, and on the right where my voice goes and the key that shows it.
            var head = Add(sheetBox, "vh-head");
            RuntimePanels.Display(Text(head, "vh-title", Loc.T("경기 명단")));
            Add(head, "vh-grow");
            voiceNote = Text(head, "vh-voice-label", Loc.T("내 목소리"));
            picker = Add(head, "vh-picker");
            picker.pickingMode = PickingMode.Position;
            pickParty = Pick(picker, Loc.T("파티"), VoiceBoard.PartyColor, VoiceChannel.Party);
            pickTeam = Pick(picker, Loc.T("팀 전체"), VoiceBoard.TeamColor, VoiceChannel.Team);
            keyCap = Text(head, "vh-keycap", "P");

            // My team on the left, theirs on the right: the king's head over a plate for each player.
            var teams = Add(sheetBox, "vh-teams");
            var mine = Team(teams, true, Loc.T("백") + " (" + Loc.T("우리 팀") + ")", out mineKing, out mineHead);
            legend = Add(mine.Q<VisualElement>("vh-colhead"), "vh-legend");
            Swatch(legend, VoiceBoard.PartyColor, Loc.T("파티"));
            Swatch(legend, VoiceBoard.TeamColor, Loc.T("팀원"));
            var theirs = Team(teams, false, Loc.T("흑") + " (" + Loc.T("상대 팀") + ")", out theirsKing, out theirsHead);
            // R1193: they hear me, and I them, as pieces.
            theirsLegend = Add(theirs.Q<VisualElement>("vh-colhead"), "vh-legend");
            Swatch(theirsLegend, VoiceBoard.AllColor, Loc.T("기물 목소리"));
            for (int i = 0; i < MaxRows; i++) rows.Add(new Row { Mine = NewSide(mine, i, true), Theirs = NewSide(theirs, i, false) });
            RuntimePanels.ApplyDisplay(sheetBox);
        }

        const int MaxRows = 6;   // (a team of a room, at most)

        static VisualElement Team(VisualElement parent, bool mine, string words, out VisualElement king, out Label text)
        {
            var team = Add(parent, mine ? "vh-team vh-team-mine" : "vh-team");
            var head = Add(team, "vh-colhead");
            head.name = "vh-colhead";
            king = Add(head, "vh-colhead-king");
            text = Text(head, "vh-colhead-text", words);
            Add(head, "vh-grow");
            return team;
        }

        Button Pick(VisualElement parent, string label, Color color, VoiceChannel channel)
        {
            var button = new Button { focusable = false };
            button.AddToClassList("vh-pick");
            WalnutPlate.On(button);
            var dot = Add(button, "vh-pick-dot");
            dot.style.backgroundColor = color;
            Text(button, "vh-pick-text", label);
            button.clicked += () => { VoiceBoard.Picked = channel; Refresh(); };
            parent.Add(button);
            return button;
        }

        static void Swatch(VisualElement parent, Color color, string label)
        {
            var dot = Add(parent, "vh-swatch");
            dot.style.backgroundColor = color;
            Text(parent, "vh-swatch-text", label);
        }

        Side NewSide(VisualElement parent, int at, bool mine)
        {
            var side = new Side { Box = Add(parent, mine ? "vh-side vh-side-mine" : "vh-side vh-side-theirs") };
            WalnutPlate.On(side.Box);
            side.Tile = Add(side.Box, "vh-piece-tile");
            side.Piece = Add(side.Tile, "vh-piece");
            side.Name = Text(side.Box, "vh-name", "");
            RuntimePanels.ChatFace(side.Name);
            side.Bars = new ChessGlyphs.TalkBars(VoiceBoard.TeamColor, at * .43f);
            side.Bars.AddToClassList("vh-name-bars");
            side.Box.Add(side.Bars);
            Add(side.Box, "vh-grow");
            side.Tag = Text(side.Box, "vh-tag", "");
            // The other team's too (R1193): they are heard while the whole match talks.
            side.Mute = new Button { focusable = false };
            side.Mute.AddToClassList("vh-mute");
            side.MuteMark = new ChessGlyphs.SpeakerMark(Muted, 2.4f);
            side.MuteMark.AddToClassList("vh-mute-icon");
            side.Mute.Add(side.MuteMark);
            side.Mute.clicked += () => { if (side.Id != 0) { VoiceBoard.ToggleMuted(side.Id); Refresh(); } };
            side.Box.Add(side.Mute);
            return side;
        }

        static readonly Color Muted = new Color(191 / 255f, 174 / 255f, 142 / 255f);

        void SetOpen(bool value)
        {
            if (open == value) return;
            open = value;
            if (open)
            {
                cursorWasLocked = UnityEngine.Cursor.lockState == CursorLockMode.Locked;
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;
                GameSettings.PointerTaken = true;
                Show(sheetBox, true);
                Refresh();
            }
            else
            {
                closedFrame = Time.frameCount;
                GameSettings.PointerTaken = false;
                if (cursorWasLocked && Application.isFocused)
                {
                    UnityEngine.Cursor.lockState = CursorLockMode.Locked;
                    UnityEngine.Cursor.visible = false;
                }
            }
        }

        void Refresh()
        {
            if (open && root != null) DrawSheet();
        }

        void DrawSheet()
        {
            var data = Sheet?.Invoke();
            int myTeam = data != null ? Mathf.Clamp(data.MyTeam, 0, 1) : 0;
            bool white = myTeam == 0;
            mineHead.text = (white ? Loc.T("백") : Loc.T("흑")) + " (" + Loc.T("우리 팀") + ")";
            theirsHead.text = (white ? Loc.T("흑") : Loc.T("백")) + " (" + Loc.T("상대 팀") + ")";
            Picture(mineKing, PieceKind.King, myTeam);
            Picture(theirsKing, PieceKind.King, 1 - myTeam);
            keyCap.text = GamePad.Showing ? GamePad.NameOf(GameKey.Sheet) : GameSettings.KeyName(GameSettings.Key(GameKey.Sheet));

            bool running = VoiceBoard.Running;
            Show(picker, running);
            Show(legend, true);
            Show(theirsLegend, VoiceBoard.AllUsable);
            voiceNote.text = running ? Loc.T("내 목소리") : Loc.T("음성 채팅 꺼짐");
            Choice(pickParty, VoiceBoard.Target == VoiceChannel.Party, VoiceBoard.PartyUsable);
            Choice(pickTeam, VoiceBoard.Target == VoiceChannel.Team, VoiceBoard.TeamUsable);

            for (int i = 0; i < rows.Count; i++)
            {
                DrawSide(rows[i].Mine, data != null && i < data.Mine.Count ? data.Mine[i] : (SheetPlayer?)null, myTeam, true);
                DrawSide(rows[i].Theirs, data != null && i < data.Theirs.Count ? data.Theirs[i] : (SheetPlayer?)null, 1 - myTeam, false);
            }
        }

        // The match HUD's picture of a piece (HudGlass.OnSquare).
        static void Picture(VisualElement element, PieceKind kind, int team)
        {
            var picture = HudGlass.ChessIcon(kind, team);
            if (element.style.backgroundImage.value.texture != picture) element.style.backgroundImage = new StyleBackground(picture);
        }

        static void Choice(Button button, bool chosen, bool usable)
        {
            button.EnableInClassList("vh-pick-on", chosen);
            button.SetEnabled(usable);
        }

        void DrawSide(Side side, SheetPlayer? who, int team, bool mine)
        {
            if (who == null)
            {
                side.Id = 0;
                Show(side.Box, false);
                return;
            }
            var p = who.Value;
            side.Id = p.Id;
            Show(side.Box, true);
            side.Box.EnableInClassList("vh-side-me", p.Me);
            side.Box.EnableInClassList("vh-side-party", mine && p.Party);
            side.Name.text = p.Name ?? "";
            bool known = MatchPieces.Of(p.Id, out var piece);
            Show(side.Tile, known);
            if (known)
            {
                Picture(side.Piece, piece, team);
                side.Tile.style.backgroundColor = HudGlass.Square(team);
            }
            bool heard = mine || VoiceBoard.AllUsable;
            bool muted = heard && !p.Me && VoiceBoard.IsMuted(p.Id);
            var channel = VoiceChannel.Team;
            bool talking = VoiceBoard.Running && !muted && heard && VoiceBoard.IsTalking(p.Id, out channel);
            Show(side.Bars, talking);
            side.Box.EnableInClassList("vh-side-talks", talking);
            if (talking) side.Bars.SetColor(VoiceBoard.ColorOf(channel));
            side.Name.EnableInClassList("vh-name-quiet", muted || p.VoiceOff);
            side.Tag.text = p.Me ? Loc.T("나") : p.Bot ? "AI" : heard && p.VoiceOff ? Loc.T("음성 꺼짐") : "";
            Show(side.Mute, heard && !p.Me && !p.Bot && !p.VoiceOff);
            side.Mute.EnableInClassList("vh-mute-on", muted);
            side.MuteMark.Set(muted ? ChessGlyphs.SpeakerMark.Look.Muted : ChessGlyphs.SpeakerMark.Look.Quiet,
                              muted ? VoiceBoard.MutedColor : Muted);
            side.Mute.tooltip = muted ? Loc.F("음소거 풀기: {0}", p.Name) : Loc.F("음소거: {0}", p.Name);
        }

        // ---------- the frame ----------

        void Update()
        {
            if (root == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            bool match = Where == Layout.Match && !NameScreen.Showing;
            if (!match && open) SetOpen(false);
            if (match && !ChatBox.KeysHeld && !SettingsWindow.IsOpen)
            {
                // Held open: it shows while the key is down and closes when it is let go.
                if (!open && GameSettings.Pressed(GameKey.Sheet)) SetOpen(true);
                else if (open && (!GameSettings.Held(GameKey.Sheet) || LegacyKeys.Down(KeyCode.Escape))) SetOpen(false);
            }
            // The chat opened over it, or the settings: the sheet steps aside.
            if (open && (ChatBox.KeysHeld || SettingsWindow.IsOpen)) SetOpen(false);
            if (open) Refresh();

            sheetAlpha = Mathf.MoveTowards(sheetAlpha, open ? 1f : 0f, dt / FadeSeconds);
            sheetBox.style.opacity = sheetAlpha;
            float scale = .97f + .03f * sheetAlpha;
            sheetBox.style.scale = new Scale(new Vector3(scale, scale, 1f));
            Show(sheetBox, sheetAlpha > 0f);
            sheetBox.pickingMode = open ? PickingMode.Position : PickingMode.Ignore;
            DrawTalkers(dt);
            Warm();
        }

        // The first frames behind a loading screen, once for each time one comes up (another match has other names).
        void Warm()
        {
            if (Behind && !wasBehind) warmLeft = WarmFrames;
            wasBehind = Behind;
            if (!Behind) warmLeft = 0;
            if (warmLeft <= 0 || sheetAlpha > 0f) return;
            warmLeft--;
            DrawSheet();
            sheetBox.style.opacity = WarmAlpha;
            Show(sheetBox, true);
            var mine = Sheet?.Invoke()?.Mine;
            for (int i = 0; mine != null && i < mine.Count && i < talkers.Count; i++)
            {
                var t = talkers[i];
                if (t.Alpha > 0f || t.Wanted) continue;
                t.Name.text = mine[i].Me ? Loc.F("{0} (나)", mine[i].Name) : mine[i].Name ?? "";
                t.Box.style.opacity = WarmAlpha;
                t.Box.style.display = DisplayStyle.Flex;
            }
        }

        // ---------- helpers ----------

        static Label Text(VisualElement parent, string classes, string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            foreach (var c in classes.Split(' ')) if (c.Length > 0) label.AddToClassList(c);
            parent.Add(label);
            return label;
        }

        static VisualElement Add(VisualElement parent, string classes)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (var c in classes.Split(' ')) if (c.Length > 0) element.AddToClassList(c);
            parent.Add(element);
            return element;
        }

        static void Show(VisualElement element, bool show)
        {
            if (element != null) element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void OnDestroy()
        {
            if (open) GameSettings.PointerTaken = false;
            if (current == this) current = null;
            if (ownedPanel != null) Destroy(ownedPanel);
        }
    }
}
