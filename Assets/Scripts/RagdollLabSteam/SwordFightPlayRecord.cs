#if !CHESSFIGHT_STORE
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using ChessFight.Game;
using ChessFight.Network;
using Steamworks;
using UnityEngine;

namespace ChessFight.RagdollLab.Net
{
    /// <summary>
    /// R1125 (2026-12-20, the user: "소드 파이트도 기록 남게 만들어"): the Sword Fight play record - Pawn Rush's (R1116,
    /// PawnRushPlayRecord) for the fight, so the team can set the bots' play beside people's (the bot loop of R1124) and
    /// learn from it. Docs/Network/PLAY_RECORDS.md "소드 파이트" is the description.
    ///
    /// Two kinds of file, one match key (PlayRecordFiles.MatchKey) to join them, named "sf_" beside Pawn Rush's "pr_":
    /// - "host": written by the PC that simulates the fighters (online the host - every player's input passes its
    ///   SwordFightPawn.SetInput and skill keys; offline this PC). match_start, seat_info, bot_info, phase, fight_start,
    ///   rec_info, rec (20 a second: every seat's body, input, piece, hurt meter, ultimate, charge and skill stages), press
    ///   (each press at its moment: jump, cut, F, E, the aim's cancel, Q, with a remote player's sequence and send time),
    ///   hit (a sword cut landed), struck (a cut that put a piece down), down (the ragdoll's own cause), fx (the skills'
    ///   moments), ult, fall (off the board: who, whose credit, the cause), score, board (squares out), net (each remote
    ///   player's link once a second), join, left, consent, host_change, match_end, seat_summary (every seat), quit.
    ///   The names and the summary's counts are the bot build's own Sword Fight log's (SwordBotRunner: bot_info, phase,
    ///   score, ult, fall, struck, bot_summary's cuts · charges · ults · guards · hits · struck · falls · play_s · down_s ·
    ///   edge_s · moved_m), so people and bots read side by side.
    /// - "pc": written by a client for its own player - the camera, the raw keys and whether the game held them back,
    ///   the frame rate; its seat_info with the anonymous key, experience and settings.
    ///
    /// Seats only (W1..B6), never a name or a Steam id; pk is Pawn Rush's (the same key and secret, so one person is one key
    /// in both games). The same settings switch and room word (cfrec) turn it off, as Pawn Rush's: the host writes that
    /// seat's seat line and nothing else, and that PC writes no file. The settings notice already speaks of every test match.
    ///
    /// It only watches: nothing in the game reads it, nothing is sent (the protocol unchanged). On in every test build
    /// (NetworkRuntime.TestRules); -noPlayRecord keeps it off, -playRecord turns it on anyway. Files go to the same folder
    /// as Pawn Rush's (PlayRecords), gzipped at the match's end; the log sharing (R1013) sends them with Pawn Rush's.
    /// R1190: like Pawn Rush's, not in the build for Steam (BuildKind.Store).
    /// </summary>
    [DefaultExecutionOrder(1001)]   // after the fighters, the skills and the match's own step
    public sealed class SwordFightPlayRecord : MonoBehaviour
    {
        // ------------------------------------------------------------------ knobs

        public static bool Enabled;
        /// <summary>Samples a second (as Pawn Rush's).</summary>
        public static float Hz = 20f;
        /// <summary>Seconds between two disk flushes.</summary>
        public static float FlushEvery = 5f;
        /// <summary>Seconds (unscaled: the end's slow motion) the record goes on once the result is in.</summary>
        public static float AfterEnd = 3f;

        // The presses a rec row counts and a press line names: the fighter's input (jump, the left click's cut), then the
        // skill keys (2 + SwordFightSkills.KeyF .. KeyUlt).
        static readonly string[] PressNames = { "jump", "cut", "skill", "edge", "cancel", "ult" };
        const int PressJump = 0, PressCut = 1, PressKeys = 2;

        static SwordFightPlayRecord instance;

        /// <summary>This PC agreed to be recorded (the settings switch, on unless turned off: Pawn Rush's).</summary>
        static bool Agreed => GameSettings.Bool(SettingsWindow.RecordSwitch, true);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (HasArgument(PawnRushPlayRecord.OffArgument)) return;
            if (NetworkRuntime.TestRules || HasArgument(PawnRushPlayRecord.OnArgument)) TurnOn();
        }

        public static void TurnOn()
        {
            if (HasArgument(PawnRushPlayRecord.OffArgument)) return;
            Enabled = true;
            if (instance != null || !Application.isPlaying) return;
            var holder = new GameObject("SwordFightPlayRecord");
            DontDestroyOnLoad(holder);
            instance = holder.AddComponent<SwordFightPlayRecord>();
            ZipLeftovers();
        }

        static bool HasArgument(string name)
        {
            try
            {
                foreach (var arg in Environment.GetCommandLineArgs())
                    if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (Exception) { }
            return false;
        }

        // ------------------------------------------------------------------ state

        sealed class Seat
        {
            public SwordFightPawn Fighter;
            public ulong Id;
            public string Code;
            public int Team;
            public bool Bot, Self, OptOut, Gone;
            public PawnInput Given;
            public readonly int[] Presses = new int[6];
            public readonly int[] Totals = new int[6];
            public readonly long[] PressedAt = { -1, -1, -1, -1, -1, -1 };
            // the bot log's counts (SwordBotRunner.Watch), the same way: starts of a cut, a charge, an ultimate, the king's
            // guard; falls; seconds played, down, near an edge; metres walked. Points = falls credited to it (the rules'),
            // Hits = its cuts that put a piece down (Struck), Struck = times it was, Landed = its cuts that landed at all.
            public int Cuts, Charges, Ults, Guards, Falls, Points, Hits, Struck, Landed;
            public float Play, Down, Edge, Moved;
            public bool WasAttacking, WasCharging, WasUlt, WasGuard, WasAlive = true, HasLast, Stood;
            // where it last stood alive (a fall's "at"; kept through the fall: HasLast only joins the metres walked)
            public Vector3 Last;
            public string Play_;   // the bot's "level/type" once dealt (bot_info), null for a person
        }

        SwordFightMatch openMatch;
        int openSeed, matchNumber, part, warnings, feedSeen, seatsWritten, steps;
        bool open, going, decided;
        float fileStart, nextSample, nextNet, nextLook, nextFlush, endAt;
        SwordPhase phaseSeen;
        ulong offSeen;
        int whiteSeen, blackSeen;
        string role = "", fileRole = "", matchKey = "", selfSeat = "";
        StreamWriter writer;
        string writing;
        readonly List<Seat> seats = new List<Seat>();
        readonly Dictionary<SwordFightPawn, Seat> byFighter = new Dictionary<SwordFightPawn, Seat>();
        readonly Dictionary<RagdollPawn, Seat> byPawn = new Dictionary<RagdollPawn, Seat>();
        readonly Dictionary<ulong, Seat> byId = new Dictionary<ulong, Seat>();
        readonly StringBuilder line = new StringBuilder(8192);
        float frameTime, frames;
        ulong saidIn;
        string said;

        void OnEnable()
        {
            SwordFightPawn.InputGiven += OnInput;
            SwordFightSkills.KeyGiven += OnKey;
            SwordFightSkills.Fx += OnFx;
            SwordFightPawn.Cut += OnCut;
            SwordFightPawn.Struck += OnStruck;
            RagdollPawn.KnockedDown += OnDown;
        }

        void OnDisable()
        {
            SwordFightPawn.InputGiven -= OnInput;
            SwordFightSkills.KeyGiven -= OnKey;
            SwordFightSkills.Fx -= OnFx;
            SwordFightPawn.Cut -= OnCut;
            SwordFightPawn.Struck -= OnStruck;
            RagdollPawn.KnockedDown -= OnDown;
        }

        void OnApplicationQuit()
        {
            try
            {
                if (writer != null)
                {
                    Begin("quit").Bool("fighting", going && !decided);
                    End();
                }
                Close(true);
            }
            catch (Exception e) { Warn(e); }
        }

        void Warn(Exception e)
        {
            if (warnings++ < 3) Debug.LogWarning("[SwordFightPlayRecord] warn: the play record failed a step (the game is not affected): " + e);
        }

        void Update()
        {
            frames++;
            frameTime += Time.unscaledDeltaTime;
        }

        void FixedUpdate()
        {
            steps++;
            if (!Enabled) { if (writer != null) Close(false); return; }
            try { Step(); }
            catch (Exception e) { Warn(e); }
        }

        // ------------------------------------------------------------------ every step

        void Step()
        {
            var match = SwordFightMatch.Playing;
            var game = match != null ? match.Game : null;
            if (match == null || game == null || game.sandbox)
            {
                if (writer != null) { Begin("left_scene"); End(); Close(false); }
                open = false;
                openMatch = null;
                return;
            }
            var view = match.View;
            if (!open || match != openMatch || (openSeed != 0 && view.Seed != 0 && view.Seed != openSeed)) Open(match, game);
            if (openSeed == 0) openSeed = view.Seed;   // a client's first word from its host
            string current = Role(game);
            if (current.Length == 0) return;   // online, the link not up yet
            if (current != role)
            {
                string was = role;
                role = current;
                if (writer != null && was.Length > 0)
                {
                    Begin("host_change").Str("from", was).Str("to", role);
                    End();
                }
            }
            string kind = role == "client" ? "pc" : "host";
            if (writer != null && kind != fileRole) Close(false);   // a host change: this PC's part of the match changes kind
            // (before the file: a PC that turned the record off writes none, and still has to tell the host so)
            Look(game);
            if (writer == null && !decided && view.Phase != SwordPhase.Pick)
            {
                if (kind == "pc" && !Agreed) return;   // turned off: a client writes nothing
                if (view.Phase == SwordPhase.Result) { decided = true; return; }   // came in at the end: nothing to keep
                StartFile(match, game, kind);
            }
            if (writer == null) return;
            if (kind == "host") Seats(game);
            Phases(match, view);
            if (kind == "host" && going && !decided) { Watch(view); Feed(view); Board(view); Score(view); }
            if (Time.unscaledTime >= nextSample)
            {
                float step = 1f / Mathf.Max(1f, Hz);
                nextSample += step;
                if (nextSample <= Time.unscaledTime) nextSample = Time.unscaledTime + step;
                if (kind == "host") Sample(match); else Camera(match, game);
            }
            if (kind == "host" && Time.unscaledTime >= nextNet)
            {
                nextNet = Time.unscaledTime + 1f;
                Net();
            }
            if (decided && Time.unscaledTime >= endAt) { Close(false); return; }
            if (Time.unscaledTime >= nextFlush)
            {
                nextFlush = Time.unscaledTime + FlushEvery;
                writer.Flush();
            }
        }

        static string Role(SwordFightGame game)
        {
            if (!game.Networked) return "offline";
            var link = LabNetLink.Current;
            if (link == null || !link.MatchActive) return "";
            return link.IsHost ? "host" : "client";
        }

        static SteamSession Session => NetworkRuntime.Instance != null ? NetworkRuntime.Instance.Session : null;

        static ulong Room(SwordFightGame game)
        {
            var session = Session;
            return game != null && game.Networked && session != null ? session.Match : 0UL;
        }

        // A new match (a new scene, or the same scene's next): its numbers set, no file yet (StartFile writes the header).
        void Open(SwordFightMatch match, SwordFightGame game)
        {
            if (writer != null) { Begin("rebuilt"); End(); Close(false); }
            openMatch = match;
            openSeed = match.View.Seed;
            open = true;
            going = decided = false;
            matchNumber++;
            part = 0;
            fileRole = "";
            role = "";
            seats.Clear();
            byFighter.Clear();
            byPawn.Clear();
            byId.Clear();
            seatsWritten = 0;
            selfSeat = "";
            matchKey = "";   // set with the first file: online, the link may not be up yet
        }

        void StartFile(SwordFightMatch match, SwordFightGame game, string kind)
        {
            if (matchKey.Length == 0)
            {
                var session = Session;
                matchKey = PlayRecordFiles.MatchKey(Room(game), session != null ? session.RoomRound : 0, matchNumber);
            }
            string name = PlayRecordFiles.FileName(PlayRecordFiles.SwordPrefix, SteamPlayLogs.Session.Length > 0 ? SteamPlayLogs.Session : "nosession",
                                                   matchKey, kind, part);
            part++;
            Directory.CreateDirectory(PawnRushPlayRecord.Folder);
            writing = Path.Combine(PawnRushPlayRecord.Folder, name);
            writer = new StreamWriter(writing, false, new UTF8Encoding(false), 1 << 16);
            fileRole = kind;
            fileStart = Time.unscaledTime;
            nextSample = Time.unscaledTime;
            nextNet = Time.unscaledTime;
            nextLook = 0f;
            nextFlush = Time.unscaledTime + FlushEvery;
            seatsWritten = 0;
            going = false;
            phaseSeen = match.View.Phase;
            offSeen = match.View.Off;
            whiteSeen = match.View.White;
            blackSeen = match.View.Black;
            // the falls before this file are in the file before it (another PC's, or this PC's other kind)
            feedSeen = 0;
            foreach (var e in match.View.Feed) feedSeen = Math.Max(feedSeen, e.Seq);
            Header(match, game, kind);
            if (Live(phaseSeen)) Go(match);   // a host change, a late scene: the fight had started
        }

        static bool Live(SwordPhase p) => p == SwordPhase.Playing || p == SwordPhase.SuddenDeath;

        void Header(SwordFightMatch match, SwordFightGame game, string kind)
        {
            var view = match.View;
            var session = Session;
            int white = 0, black = 0;
            foreach (var f in game.Fighters.Values)
                if (f != null && f.Pawn != null) { if (f.Pawn.Team == 0) white++; else black++; }
            Begin("match_start").Int("version", PlayRecordFiles.SwordVersion).Str("recorder", "game").Str("game", "sword").Str("kind", kind)
                .Int("seed", view.Seed).Str("variant", view.Variant.ToString()).Raw("features", ((uint)view.Features).ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Int("team_size", Math.Max(white, black)).Int("target", view.Target).Int("duration", view.Duration).Int("double_s", view.DoubleSeconds)
                .Raw("cell", PlayRecordFiles.Num(view.Cell > 0f ? view.Cell : match.Cell, 2)).Str("phase", view.Phase.ToString())
                .Str("build", SteamPlayLogs.BuildId).Str("protocol", SteamSession.Protocol).Bool("dev", Debug.isDebugBuild)
                .Bool("editor", Application.isEditor).Str("match", matchKey).Int("room", session != null ? session.RoomRound : 0)
                .Str("role", role).Bool("custom", session != null && session.Match != 0 && session.PrivateRoom)
                .Str("utc", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture))
                .Raw("physics_hz", PlayRecordFiles.Num(1f / Mathf.Max(1e-4f, Time.fixedDeltaTime), 1))
                .Int("solver", Physics.defaultSolverIterations).Int("solver_vel", Physics.defaultSolverVelocityIterations)
                .Int("notice", PlayRecordFiles.NoticeVersion).Raw("hz", PlayRecordFiles.Num(Hz, 2));
            End();
            if (kind != "pc") return;
            var me = game.Local;
            if (me != null && me.Pawn != null) selfSeat = PlayRecordFiles.SeatCode(me.Pawn.Team, me.Slot);
            SelfInfo(null, game);
        }

        // This PC's own player's line (what only this PC knows): the anonymous key, the experience, the settings, the party.
        void SelfInfo(Seat seat, SwordFightGame game)
        {
            var session = Session;
            var book = MatchRecords.Book;
            int sword = book.Mode(GameModes.SwordFight.Key).Games + book.CustomMode(GameModes.SwordFight.Key).Games;
            int all = book.All.Games + book.CustomAll.Games;
            var me = game != null ? game.Local : null;
            Begin("seat_info").Str("bot", seat != null ? seat.Code : selfSeat).Int("team", me != null && me.Pawn != null ? me.Pawn.Team : 0)
                .Bool("human", true).Str("input", "keyboard_mouse").Bool("self", true).Bool("host", role != "client")
                .Str("pc", me != null && me.Pawn != null ? me.Pawn.Piece.ToString() : null)
                .Str("pk", PlayRecordFiles.PlayerKey(PawnRushPlayRecord.Secret, session != null ? session.Self : 0UL))
                .Str("party", session != null && session.Party != 0UL ? PlayRecordFiles.PlayerKey(PawnRushPlayRecord.Secret, session.Party) : null)
                .Int("games", all).Int("sword_games", sword).Bool("first", sword == 0)
                .Raw("run_min", PlayRecordFiles.Num(Time.realtimeSinceStartup / 60f, 1))
                .Raw("sens", PlayRecordFiles.Num(GameSettings.MouseScale, 2)).Bool("invert", GameSettings.InvertY)
                .Raw("fov", PlayRecordFiles.Num(GameSettings.Fov, 1)).Raw("cam_dist", PlayRecordFiles.Num(GameSettings.CameraDistance, 2))
                .Bool("classic", game == null || game.ClassicControls).Bool("consent", Agreed).Int("notice", PlayRecordFiles.NoticeVersion);
            End();
        }

        // ------------------------------------------------------------------ seats (host)

        // Every fighter of the game, by its team and its place in it; one not there yet gets a seat when it is.
        void Seats(SwordFightGame game)
        {
            bool grew = false;
            foreach (var pair in game.Fighters)
            {
                var f = pair.Value;
                if (f == null || f.Pawn == null || f.Pawn.Hips == null || byFighter.ContainsKey(f)) continue;
                string code = PlayRecordFiles.SeatCode(f.Pawn.Team, f.Slot);
                bool bot = f.Bot || BotIdentity.IsBot(pair.Key);
                var s = new Seat { Fighter = f, Id = pair.Key, Code = code, Team = f.Pawn.Team, Bot = bot, Self = !bot && pair.Key == game.LocalId };
                // a fighter that took a seat someone left keeps that seat's column (the rows' order stays rec_info's)
                int at = seats.FindIndex(x => x.Code == code);
                if (at >= 0)
                {
                    Forget(seats[at]);
                    seats[at] = s;
                }
                else seats.Add(s);
                byFighter[f] = s;
                byPawn[f.Pawn] = s;
                byId[pair.Key] = s;
                grew = true;
                if (s.Self) selfSeat = code;
                if (going)
                {
                    SeatLine(s, game);
                    Begin("join").Str("bot", code);
                    End();
                }
            }
            for (int i = 0; i < seats.Count; i++)
            {
                var s = seats[i];
                bool gone = s.Fighter == null || s.Fighter.Pawn == null || s.Fighter.Pawn.Hips == null
                            || !game.Fighters.TryGetValue(s.Id, out var now) || now != s.Fighter;
                if (gone && !s.Gone && going)
                {
                    Begin("left").Str("bot", s.Code);
                    End();
                }
                s.Gone = gone;
            }
            if (grew && going) RecInfo();
        }

        void Forget(Seat s)
        {
            if ((object)s.Fighter != null) byFighter.Remove(s.Fighter);
            foreach (var pair in new List<KeyValuePair<RagdollPawn, Seat>>(byPawn)) if (pair.Value == s) byPawn.Remove(pair.Key);
            if (byId.TryGetValue(s.Id, out var was) && was == s) byId.Remove(s.Id);
        }

        void SeatLine(Seat s, SwordFightGame game)
        {
            if (s.Self) { SelfInfo(s, game); return; }
            var f = s.Fighter;
            Begin("seat_info").Str("bot", s.Code).Int("team", s.Team).Bool("human", !s.Bot).Str("input", s.Bot ? "bot" : "keyboard_mouse")
                .Bool("self", false).Bool("host", false).Bool("consent", !s.OptOut)
                .Str("pc", f != null && f.Pawn != null ? f.Pawn.Piece.ToString() : null);
            End();
        }

        // Every 2 s: this PC's word in the match room (cfrec = "0" when it turned the record off), and the others' words.
        void Look(SwordFightGame game)
        {
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 2f;
            ulong room = Room(game);
            if (room == 0UL) return;
            try
            {
                var lobby = new CSteamID(room);
                // set only when it changes (every member data change reaches every PC in the room)
                string word = Agreed ? "" : "0";
                if (room != saidIn || word != said)
                {
                    SteamMatchmaking.SetLobbyMemberData(lobby, PlayRecordFiles.OptOutKey, word);
                    saidIn = room;
                    said = word;
                }
                if (fileRole != "host") return;
                foreach (var s in seats)
                {
                    bool off;
                    if (s.Self) off = !Agreed;
                    else if (s.Bot || s.Id == 0UL) off = false;
                    else off = SteamMatchmaking.GetLobbyMemberData(lobby, new CSteamID(s.Id), PlayRecordFiles.OptOutKey) == "0";
                    if (off != s.OptOut && going)
                    {
                        Begin("consent").Str("bot", s.Code).Bool("on", !off);
                        End();
                    }
                    s.OptOut = off;
                }
            }
            catch (Exception) { }   // Steam not up (offline)
        }

        // ------------------------------------------------------------------ the match's moments

        void Phases(SwordFightMatch match, SwordMatchState view)
        {
            if (view.Phase == phaseSeen) return;
            phaseSeen = view.Phase;
            Begin("phase").Str("phase", view.Phase.ToString()).Raw("clock", PlayRecordFiles.Num(match.Clock, 1))
                .Int("white", view.White).Int("black", view.Black);
            End();
            if (Live(view.Phase)) Go(match);
            if (view.Phase == SwordPhase.Result && !decided)
            {
                decided = true;
                endAt = Time.unscaledTime + AfterEnd;
                if (fileRole == "host") { Feed(view); Score(view); }   // the last fall, if it came with the result
                Begin("match_end").Str("reason", view.Winner < 0 ? "draw" : view.Target > 0 && Math.Max(view.White, view.Black) >= view.Target ? "target" : "time")
                    .Str("winner", view.Winner == 0 ? "white" : view.Winner == 1 ? "black" : "draw").Int("white", view.White).Int("black", view.Black)
                    .Raw("clock", PlayRecordFiles.Num(match.Clock, 1));
                End();
                if (fileRole == "host") Summary();
            }
        }

        void Go(SwordFightMatch match)
        {
            if (going) return;
            var game = match.Game;
            if (fileRole == "host" && game != null) Seats(game);   // (before going: no join lines for the seats there now)
            going = true;
            Begin("fight_start").Raw("clock", PlayRecordFiles.Num(match.Clock, 3))
                .Str("utc", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture));
            End();
            if (fileRole != "host") return;
            foreach (var s in seats) SeatLine(s, game);
            RecInfo();
        }

        // The record's key: the seats' order, the columns and the names in them.
        void RecInfo()
        {
            if (seats.Count == seatsWritten && seatsWritten > 0) return;
            seatsWritten = seats.Count;
            Begin("rec_info").Int("version", PlayRecordFiles.SwordVersion).Raw("hz", PlayRecordFiles.Num(Hz, 2))
                .Raw("seats", List(seats, s => s.Code)).Raw("humans", List(seats.FindAll(s => !s.Bot), s => s.Code))
                .Raw("cols", List(new[] { "x", "y", "z", "vx", "vy", "vz", "yaw", "mx", "mz", "ay", "ap", "held", "pr", "st", "fl", "pc", "hurt", "ult", "chg", "sk", "ed", "us", "cd", "ecd" }, x => x))
                .Raw("pr", List(PressNames, x => x))
                .Raw("held", List(new[] { "sprint", "cut_held", "charge_held", "edge_held" }, x => x))
                .Raw("fl", List(new[] { "grounded", "alive", "attacking", "charging", "protected", "sprinting", "exhausted", "ult_on", "pinned", "slowed", "seized" }, x => x))
                .Raw("st", List(new[] { "Active", "Ragdoll", "GettingUp" }, x => x))
                .Raw("pc", List(Enum.GetNames(typeof(PieceKind)), x => x))
                .Raw("sk", List(Enum.GetNames(typeof(SfStage)), x => x)).Raw("ed", List(Enum.GetNames(typeof(SfEdge)), x => x))
                .Raw("us", List(Enum.GetNames(typeof(SfUlt)), x => x))
                .Raw("cam", List(new[] { "cx", "cy", "cz", "cyaw", "cpitch", "fov", "kx", "ky", "blocked" }, x => x));
            End();
        }

        static string List<T>(IList<T> items, Func<T, string> name)
        {
            var s = new StringBuilder("[");
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) s.Append(',');
                s.Append(PlayRecordFiles.Quote(name(items[i])));
            }
            return s.Append(']').ToString();
        }

        // The fall log's new lines (the rules' own: who fell, whose hit counts, the cause), with the score after.
        void Feed(SwordMatchState view)
        {
            int newest = feedSeen;
            for (int pass = 0; pass < view.Feed.Count; pass++)
            {
                // in their order (the log keeps the newest few, newest first or last: read by Seq)
                int pick = -1;
                for (int i = 0; i < view.Feed.Count; i++)
                    if (view.Feed[i].Seq > newest && (pick < 0 || view.Feed[i].Seq < view.Feed[pick].Seq)) pick = i;
                if (pick < 0) break;
                var e = view.Feed[pick];
                newest = e.Seq;
                byId.TryGetValue(e.Victim, out var victim);
                Seat by = null;
                if (e.Credit != 0UL) byId.TryGetValue(e.Credit, out by);
                if (by != null) by.Points++;
                if (victim != null && victim.OptOut && (by == null || by.OptOut)) continue;
                bool shown = victim != null && !victim.OptOut;
                var piece = shown && victim.Fighter != null && victim.Fighter.Pawn != null ? victim.Fighter.Pawn.Piece.ToString() : null;
                // at: where it last stood alive (the bot log's), as the watch saw it
                Begin("fall").Str("bot", shown ? victim.Code : null).Int("team", e.VictimTeam).Str("piece", piece)
                    .Raw("at", shown && victim.Stood ? Vec(victim.Last) : "null")
                    .Str("by", by != null && !by.OptOut ? by.Code : null).Bool("self_fall", e.Credit == 0UL)
                    .Str("cause", e.Cause.ToString()).Str("by_piece", e.Credit != 0UL ? ((PieceKind)e.CausePiece).ToString() : null);
                End();
            }
            feedSeen = newest;
        }

        // The board's squares a skill holds out (the new versions; one bit a square), when they change.
        void Board(SwordMatchState view)
        {
            if (view.Off == offSeen) return;
            offSeen = view.Off;
            Begin("board").Str("off", view.Off.ToString("x16", System.Globalization.CultureInfo.InvariantCulture));
            End();
        }

        // The score when it changes (the bot log's score line; a fall in the double time is two).
        void Score(SwordMatchState view)
        {
            if (view.White == whiteSeen && view.Black == blackSeen) return;
            whiteSeen = view.White;
            blackSeen = view.Black;
            Begin("score").Int("white", view.White).Int("black", view.Black);
            End();
        }

        // Every physics step in play: the bot log's counts for every seat (SwordBotRunner.Watch, the same edges and
        // seconds), the ult line, and a bot's level and play type once the bot code has dealt them.
        void Watch(SwordMatchState view)
        {
            bool playing = Live(view.Phase);
            var floor = SwordFightEdgeFloor.Current;
            float dt = Time.fixedDeltaTime;
            foreach (var s in seats)
            {
                var f = s.Fighter;
                if (s.Gone || f == null || f.Pawn == null || f.Pawn.Hips == null) continue;
                if (s.Bot && s.Play_ == null && MatchBotBrains.SwordPlayOf != null)
                {
                    string play = null;
                    try { play = MatchBotBrains.SwordPlayOf(s.Id); }
                    catch (Exception) { }
                    if (play != null)
                    {
                        s.Play_ = play;
                        int cut = play.IndexOf('/');
                        Begin("bot_info").Str("bot", s.Code).Int("team", s.Team).Str("skill", cut > 0 ? play.Substring(0, cut) : play)
                            .Str("style", cut > 0 ? play.Substring(cut + 1) : null);
                        End();
                    }
                }
                var k = f.Skills;
                bool attacking = f.Attacking, charging = f.Charging, alive = f.Alive;
                bool ult = k != null && k.UltActive, guard = k != null && k.Guarding;
                bool down = f.Pawn.State != PawnState.Active;
                if (playing)
                {
                    if (attacking && !s.WasAttacking) s.Cuts++;
                    if (charging && !s.WasCharging) s.Charges++;
                    if (ult && !s.WasUlt)
                    {
                        s.Ults++;
                        if (!s.OptOut) { Begin("ult").Str("bot", s.Code).Str("piece", f.Pawn.Piece.ToString()); End(); }
                    }
                    if (guard && !s.WasGuard) s.Guards++;
                    if (!alive && s.WasAlive) s.Falls++;
                    if (alive)
                    {
                        s.Play += dt;
                        if (down) s.Down += dt;
                        var p = f.Pawn.Hips.position;
                        if (s.HasLast) s.Moved += Vector3.ProjectOnPlane(p - s.Last, Vector3.up).magnitude;
                        s.Last = p;
                        s.HasLast = s.Stood = true;
                        if (floor != null && floor.Nearest(p, out var hit) && hit.distance < EdgeNear) s.Edge += dt;
                    }
                    else s.HasLast = false;
                }
                s.WasAttacking = attacking; s.WasCharging = charging; s.WasAlive = alive; s.WasUlt = ult; s.WasGuard = guard;
            }
        }

        /// <summary>A fighter this near an edge (m, flat) is "at the edge" (the bot log's EdgeNear).</summary>
        const float EdgeNear = 1f;

        // ------------------------------------------------------------------ the samples

        void Sample(SwordFightMatch match)
        {
            if (!going || seats.Count == 0) return;
            Begin("rec").Raw("rt", PlayRecordFiles.Num(Time.unscaledTime - fileStart, 3));
            line.Append(",\"p\":[");
            Seat own = null;
            for (int i = 0; i < seats.Count; i++)
            {
                if (i > 0) line.Append(',');
                var s = seats[i];
                if (s.Self) own = s;
                Row(s);
            }
            line.Append(']');
            if (own != null && !own.OptOut) line.Append(",\"cam\":{").Append(PlayRecordFiles.Quote(own.Code)).Append(':').Append(CamRow(match.Game)).Append('}');
            End();
        }

        void Row(Seat s)
        {
            var f = s.Fighter;
            var pawn = f != null ? f.Pawn : null;
            if (s.Gone || pawn == null || pawn.Hips == null || s.OptOut)
            {
                line.Append("null");
                Array.Clear(s.Presses, 0, s.Presses.Length);
                return;
            }
            Vector3 p = pawn.Hips.position, v = pawn.Hips.linearVelocity;
            var input = s.Given;
            var k = f.Skills;
            int held = (input.sprint ? 1 : 0) | (input.shoveHeld ? 2 : 0) | (input.grab ? 4 : 0) | (k != null && k.EdgeHeld ? 8 : 0);
            int fl = (pawn.Grounded ? 1 : 0) | (f.Alive ? 2 : 0) | (f.Attacking ? 4 : 0) | (f.Charging ? 8 : 0) | (f.Protection > 0f ? 16 : 0)
                   | (pawn.Sprinting ? 32 : 0) | (pawn.Exhausted ? 64 : 0) | (k != null && k.UltActive ? 128 : 0)
                   | (k != null && k.PinLeft > 0f ? 256 : 0) | (k != null && k.SlowLeft > 0f ? 512 : 0) | (k != null && k.Seized ? 1024 : 0);
            line.Append('[');
            N(p.x); N(p.y); N(p.z); N(v.x); N(v.y); N(v.z); N(Yaw(pawn.Facing)); N(input.move.x); N(input.move.z);
            if (input.aim.sqrMagnitude > 1e-6f) { N(Yaw(input.aim)); N(Pitch(input.aim)); }
            else line.Append("null,null,");
            line.Append(held).Append(",[");
            for (int i = 0; i < s.Presses.Length; i++)
            {
                if (i > 0) line.Append(',');
                line.Append(s.Presses[i]);
                s.Presses[i] = 0;
            }
            line.Append("],").Append((int)pawn.State).Append(',').Append(fl).Append(',').Append((int)pawn.Piece).Append(',');
            N(f.Hurt);
            N(k != null ? k.UltGauge : 0f);
            line.Append(f.ChargeLevel).Append(',');
            if (k != null)
            {
                line.Append((int)k.Stage).Append(',').Append((int)k.EdgeStage).Append(',').Append((int)k.UltStage).Append(',');
                N(k.Cooldown);
                line.Append(PlayRecordFiles.Num(k.EdgeCooldown, 2));
            }
            else line.Append("-1,-1,-1,0,0");
            line.Append(']');
        }

        void N(float v) => line.Append(PlayRecordFiles.Num(v, 2)).Append(',');

        // A client's own view (the pc file): the camera, the raw keys, whether they were held back, the frame rate.
        void Camera(SwordFightMatch match, SwordFightGame game)
        {
            var me = game.Local;
            if (me != null && me.Pawn != null && string.IsNullOrEmpty(selfSeat))
            {
                selfSeat = PlayRecordFiles.SeatCode(me.Pawn.Team, me.Slot);
                SelfInfo(null, game);
            }
            float fps = frameTime > 0f ? frames / frameTime : 0f;
            frames = 0f;
            frameTime = 0f;
            Begin("cam").Raw("rt", PlayRecordFiles.Num(Time.unscaledTime - fileStart, 3)).Str("bot", selfSeat).Raw("cam", CamRow(game))
                .Raw("fps", PlayRecordFiles.Num(fps, 1));
            End();
        }

        static string CamRow(SwordFightGame game)
        {
            var cam = UnityEngine.Camera.main;
            var s = new StringBuilder(96).Append('[');
            if (cam != null)
            {
                var t = cam.transform;
                Vector3 f = t.forward;
                s.Append(PlayRecordFiles.Num(t.position.x)).Append(',').Append(PlayRecordFiles.Num(t.position.y)).Append(',')
                 .Append(PlayRecordFiles.Num(t.position.z)).Append(',').Append(PlayRecordFiles.Num(Yaw(f))).Append(',')
                 .Append(PlayRecordFiles.Num(Pitch(f))).Append(',').Append(PlayRecordFiles.Num(cam.fieldOfView, 1)).Append(',');
            }
            else s.Append("null,null,null,null,null,null,");
            bool blocked = game == null || !game.KeysFree;
            var k = blocked ? Vector2.zero : GameSettings.Move;
            s.Append(PlayRecordFiles.Num(k.x)).Append(',').Append(PlayRecordFiles.Num(k.y)).Append(',').Append(blocked ? 1 : 0).Append(']');
            return s.ToString();
        }

        // Once a second, each remote player's link as the host sees it: how old its newest input is (over the timeout the
        // host stops that fighter - lag, not a player standing still), and the round trip, delay and loss it reports.
        void Net()
        {
            var link = LabNetLink.Current;
            if (!going || link == null) return;
            foreach (var s in seats)
            {
                if (s.Bot || s.Self || s.OptOut || s.Gone || !link.RecordPeerOf(s.Id, out var peer)) continue;
                Begin("net").Str("bot", s.Code).Raw("age", peer.InputAge < 0f ? "null" : PlayRecordFiles.Num(peer.InputAge, 3))
                    .Bool("stale", peer.InputAge > LabNetLink.RecordInputTimeout).Int("rtt", peer.RoundTripMs).Int("delay", peer.DelayMs)
                    .Int("loss", peer.LossPercent);
                End();
            }
        }

        // Every seat, people and bots (the bot log's bot_summary counts, so a match's people and bots read side by side).
        void Summary()
        {
            foreach (var s in seats)
            {
                if (s.OptOut) continue;
                var f = s.Fighter;
                var k = f != null ? f.Skills : null;
                int cut = s.Play_ != null ? s.Play_.IndexOf('/') : -1;
                Begin("seat_summary").Str("bot", s.Code).Int("team", s.Team).Bool("human", !s.Bot)
                    .Str("skill", s.Bot ? (cut > 0 ? s.Play_.Substring(0, cut) : s.Play_) : "person").Str("style", s.Bot ? (cut > 0 ? s.Play_.Substring(cut + 1) : null) : "person")
                    .Str("piece", f != null && f.Pawn != null ? f.Pawn.Piece.ToString() : null)
                    .Int("cuts", s.Cuts).Int("charges", s.Charges).Int("ults", s.Ults).Int("guards", s.Guards).Int("hits", s.Hits).Int("struck", s.Struck)
                    .Int("falls", s.Falls).Int("points", s.Points).Int("landed", s.Landed)
                    .Int("skills", k != null ? k.Uses : 0).Int("edges", k != null ? k.EdgeUses : 0).Raw("presses", "[" + string.Join(",", s.Totals) + "]")
                    .Raw("play_s", PlayRecordFiles.Num(s.Play, 1)).Raw("down_s", PlayRecordFiles.Num(s.Down, 1)).Raw("edge_s", PlayRecordFiles.Num(s.Edge, 1))
                    .Raw("moved_m", PlayRecordFiles.Num(s.Moved, 0));
                End();
            }
        }

        // ------------------------------------------------------------------ moments (host)

        bool Hosting => writer != null && fileRole == "host" && open && going && !decided;

        Seat Watched(SwordFightPawn f) => f != null && byFighter.TryGetValue(f, out var s) && !s.OptOut ? s : null;

        Seat Watched(RagdollPawn p) => p != null && byPawn.TryGetValue(p, out var s) && !s.OptOut ? s : null;

        float Clock => openMatch != null ? (float)openMatch.Clock : 0f;

        void OnInput(SwordFightPawn f, PawnInput input)
        {
            if (!Hosting) return;
            var s = Watched(f);
            if (s == null) return;
            s.Given = input;
            if (input.jump) Press(s, PressJump);
            if (input.shove) Press(s, PressCut);
        }

        void OnKey(SwordFightSkills skills, int key)
        {
            if (!Hosting || skills == null || key < 0 || PressKeys + key >= PressNames.Length) return;
            var s = Watched(skills.Fighter);
            if (s != null) Press(s, PressKeys + key);
        }

        // A press at its own moment, with the fighter as it was, and for a remote player the input's sequence number and
        // the client's send time. One of a kind a step: the same key told twice in one step (two doors) is one press.
        void Press(Seat s, int kind)
        {
            long stamp = ((long)Time.frameCount << 24) | (uint)(steps & 0xFFFFFF);
            if (s.PressedAt[kind] == stamp) return;
            s.PressedAt[kind] = stamp;
            s.Presses[kind]++;
            s.Totals[kind]++;
            var f = s.Fighter;
            var pawn = f.Pawn;
            var k = f.Skills;
            var b = Begin("press", Clock).Str("bot", s.Code).Str("k", PressNames[kind]).Int("st", (int)pawn.State).Bool("gr", pawn.Grounded)
                .Bool("alive", f.Alive).Int("sk", k != null ? (int)k.Stage : -1).Int("ed", k != null ? (int)k.EdgeStage : -1)
                .Raw("cd", k != null ? PlayRecordFiles.Num(kind == PressKeys + SwordFightSkills.KeyE ? k.EdgeCooldown : k.Cooldown, 2) : "null");
            var link = LabNetLink.Current;
            if (!s.Self && !s.Bot && link != null && link.RecordPeerOf(s.Id, out var peer))
                b.Raw("seq", peer.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture))
                 .Raw("cms", peer.ClientTimeMs.ToString(System.Globalization.CultureInfo.InvariantCulture));
            End();
        }

        // A sword cut landed (the hit sound's moment): who cut whom.
        void OnCut(SwordFightPawn victim, SwordFightPawn by)
        {
            if (!Hosting) return;
            var on = Watched(victim);
            var from = by != null && byFighter.TryGetValue(by, out var b) ? b : null;
            if (from != null) from.Landed++;
            if (on == null && (from == null || from.OptOut)) return;
            Begin("hit", Clock).Str("bot", from != null && !from.OptOut ? from.Code : null).Str("on", on != null ? on.Code : null)
                .Int("chg", by != null ? by.ChargeLevel : 0).Raw("at", victim != null && victim.Pawn != null ? Vec(victim.Pawn.Hips.position) : "null");
            End();
        }

        // A cut that put a piece down (its credit for a fall): the bot log's struck line.
        void OnStruck(SwordFightPawn by, SwordFightPawn victim)
        {
            if (!Hosting) return;
            var from = by != null && byFighter.TryGetValue(by, out var b) ? b : null;
            var to = victim != null && byFighter.TryGetValue(victim, out var v) ? v : null;
            if (from != null) from.Hits++;
            if (to != null) to.Struck++;
            bool fromShown = from != null && !from.OptOut, toShown = to != null && !to.OptOut;
            if (!fromShown && !toShown) return;
            Begin("struck", Clock).Str("by", fromShown ? from.Code : null).Str("victim", toShown ? to.Code : null)
                .Bool("team_hit", from != null && to != null && from.Team == to.Team);
            End();
        }

        // A ragdoll put down by its own contacts (the cause words of Pawn Rush's down line).
        void OnDown(RagdollPawn pawn, string cause, RagdollPawn by, string what, bool diving)
        {
            if (!Hosting) return;
            var s = Watched(pawn);
            if (s == null) return;
            string bySeat = by != null && byPawn.TryGetValue(by, out var o) && !o.OptOut ? o.Code : null;
            Begin("down", Clock).Str("bot", s.Code).Str("cause", cause).Str("by", bySeat).Str("what", what).Raw("pos", Vec(pawn.Hips.position));
            End();
        }

        // The skills' moments (casts, hits, landings, the ultimate's beats) as they happen on the host.
        void OnFx(SfFxEvent e)
        {
            if (!Hosting || e.by == null || e.by.NetPuppet) return;
            var s = Watched(e.by.Fighter);
            if (s == null) return;
            string on = e.target != null && byPawn.TryGetValue(e.target, out var t) && !t.OptOut ? t.Code : null;
            Begin("fx", Clock).Str("kind", e.kind.ToString()).Str("by", s.Code).Str("pc", e.by.Piece.ToString()).Str("on", on).Raw("at", Vec(e.at));
            End();
        }

        // ------------------------------------------------------------------ writing

        // A line: {"ev":..,"t":.. (the match clock: seconds of play, the same on every PC; it stands still outside play)
        // and the fields the caller adds, then End.
        Line Begin(string ev) => Begin(ev, Clock);

        Line Begin(string ev, float t)
        {
            line.Length = 0;
            line.Append("{\"ev\":").Append(PlayRecordFiles.Quote(ev)).Append(",\"t\":").Append(PlayRecordFiles.Num(t, 3));
            return new Line(line);
        }

        void End()
        {
            if (writer == null) { line.Length = 0; return; }
            line.Append('}');
            writer.Write(line.ToString());
            writer.Write('\n');
            line.Length = 0;
        }

        readonly struct Line
        {
            readonly StringBuilder b;
            public Line(StringBuilder b) { this.b = b; }
            public Line Str(string k, string v) { b.Append(",\"").Append(k).Append("\":").Append(PlayRecordFiles.Quote(v)); return this; }
            public Line Int(string k, int v) { b.Append(",\"").Append(k).Append("\":").Append(v); return this; }
            public Line Bool(string k, bool v) { b.Append(",\"").Append(k).Append("\":").Append(v ? "true" : "false"); return this; }
            public Line Raw(string k, string v) { b.Append(",\"").Append(k).Append("\":").Append(v); return this; }
        }

        static string Vec(Vector3 v) => "[" + PlayRecordFiles.Num(v.x) + "," + PlayRecordFiles.Num(v.y) + "," + PlayRecordFiles.Num(v.z) + "]";

        static float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        static float Pitch(Vector3 d) => Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;

        // The file closed; gzipped beside it (then the plain one removed) on a worker, or now when the game is closing.
        void Close(bool atOnce)
        {
            if (writer == null) return;
            try { writer.Flush(); writer.Dispose(); }
            catch (Exception e) { Warn(e); }
            writer = null;
            string path = writing;
            writing = null;
            fileRole = "";
            if (string.IsNullOrEmpty(path)) return;
            Debug.Log("[SwordFightPlayRecord] 움직임 기록 저장: " + Path.GetFileName(path) + ".gz");
            if (atOnce) PawnRushPlayRecord.Zip(path);
            else Task.Run(() => PawnRushPlayRecord.Zip(path));
        }

        // A run that crashed or was killed left its record plain: zipped now so the sharing can send it.
        static void ZipLeftovers()
        {
            try
            {
                string dir = PawnRushPlayRecord.Folder;
                if (!Directory.Exists(dir)) return;
                var plain = Directory.GetFiles(dir, PlayRecordFiles.SwordPrefix + "_*.jsonl");
                if (plain.Length == 0) return;
                Task.Run(() => { foreach (string f in plain) PawnRushPlayRecord.Zip(f); });
            }
            catch (Exception) { }
        }
    }
}
#endif
