#if !CHESSFIGHT_STORE
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using Steamworks;
using UnityEngine;

namespace ChessFight.RagdollLab.Net
{
    /// <summary>
    /// R1116 (2026-12-18; the AI-learning record request of 12-15 "AI 학습용으로 게임에 추가할 기록과 기능", items 2 and 3):
    /// the Pawn Rush play record - every player's motion and input 20 times a second, in the bot build's record format
    /// (version 1: RECORD_FORMAT.md, the same line names and fields, so the bot side's record_report.py reads both), with the
    /// moments the request asks for. Docs/Network/PLAY_RECORDS.md is the description.
    ///
    /// Two kinds of file, one match key (PlayRecordFiles.MatchKey) to join them:
    /// - "host": written by the PC that simulates the pawns (online the host - every player's input passes its
    ///   RagdollPawn.SetInput; offline this PC). match_start, seat_info, race_start, rec_info, rec (20 Hz on the obstacle
    ///   clock's grid), beat_name, press (each press at its own moment, with the client's sequence and send time), net (each
    ///   remote player's input age, round trip, delay and loss once a second), down (who or what put a pawn down), fall
    ///   (the beat it started falling from), fx, join, left, host_change, match_end, quit. Its own player's camera rides
    ///   the rec lines ("cam").
    /// - "pc": written by a client for its own player - the camera, the raw keys and whether the game held them back,
    ///   the frame rate, the obstacle clock this PC drew; and its seat_info with the anonymous key, experience and settings
    ///   (the host does not know them).
    ///
    /// Seats only (W1..B6), never a name or a Steam id; the anonymous key pk is an HMAC of the Steam id under this test
    /// build's secret. A player who turned the record off (settings, 플레이 로그 → 움직임 기록) says so in the match room
    /// (member data cfrec = 0): the host writes that seat's seat line and nothing else, and that PC writes no file.
    ///
    /// It only watches: nothing in the game reads it, nothing is sent (RagdollNetProtocol and the protocol unchanged). On
    /// in every test build (NetworkRuntime.TestRules while TestSwitch.Logs) and, R1183, in no other: -playRecord, which turned
    /// it on in a released one, is gone. -noPlayRecord keeps it off. Files go to the game's data folder (PlayRecords), gzipped at the match's end; the log sharing (R1013) sends the gzipped ones.
    /// R1190 (the user 12-22: "main에는 남기고 스팀 심사 빌드는 넣지 않을 것임"): the build for Steam does not have this file at all, the
    /// secret and the start arguments with it (BuildKind.Store; StoreBuildCheck looks for them in the finished build).
    /// </summary>
    [DefaultExecutionOrder(1001)]   // after the pawns (-50) and the [PRLOG] (1000)
    public sealed class PawnRushPlayRecord : MonoBehaviour
    {
        // ------------------------------------------------------------------ knobs

        public static bool Enabled;
        public const string OffArgument = "-noPlayRecord";
        /// <summary>Samples a second (the bot build's default).</summary>
        public static float Hz = 20f;
        /// <summary>Seconds between two disk flushes.</summary>
        public static float FlushEvery = 5f;
        /// <summary>Seconds the record goes on after the match is decided (the finish line, the celebrations).</summary>
        public static float AfterEnd = 3f;
        /// <summary>Falls of one pawn this close together are one fall (as the [PRLOG]).</summary>
        public static float SameFall = 1.5f;

        // The test build's secret for pk (PlayRecordFiles.PlayerKey). Test builds stay inside the team; a release build must
        // not carry it (hash on a server instead) - PLAY_RECORDS.md "익명 키". R1125: the Sword Fight record keys with it too.
        internal static readonly byte[] Secret =
        {
            0xb3, 0x13, 0x67, 0xed, 0x0e, 0x34, 0x91, 0x72, 0x60, 0x43, 0x2f, 0x26, 0x5f, 0xcb, 0xa4, 0x9f,
            0xdb, 0xce, 0x27, 0x5a, 0x1c, 0x88, 0x0d, 0x61,
        };

        static readonly string[] PressNames = { "jump", "shove", "skill", "ability", "ability2", "ability3", "emote" };
        const string CorridorBeat = "구간 사이 복도";   // as SectionPlaytest's CSV names a corridor

        static PawnRushPlayRecord instance;

        /// <summary>This PC agreed to be recorded (the settings switch, on unless turned off).</summary>
        static bool Agreed => GameSettings.Bool(SettingsWindow.RecordSwitch, true);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (HasArgument(OffArgument)) return;
            if (NetworkRuntime.TestRules && TestSwitch.Logs) TurnOn();
        }

        public static void TurnOn()
        {
            if (HasArgument(OffArgument)) return;
            Enabled = true;
            if (instance != null || !Application.isPlaying) return;
            var holder = new GameObject("PawnRushPlayRecord");
            DontDestroyOnLoad(holder);
            instance = holder.AddComponent<PawnRushPlayRecord>();
            // The section CSV's new columns (build, match, seat): this PC's view of them.
            SectionPlaytest.RecordTags = () => instance != null ? instance.CsvTags() : "";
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

        /// <summary>Where the records go: the game's data folder (beside the section CSVs), the project's Logs in the editor.</summary>
        public static string Folder => Application.isEditor
            ? Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", PlayRecordFiles.FolderName)
            : Path.Combine(Application.persistentDataPath, PlayRecordFiles.FolderName);

        // ------------------------------------------------------------------ state

        sealed class Seat
        {
            public RagdollPawn Pawn;
            public string Code;
            public bool Bot, Self, Host, OptOut, Gone;
            public PawnInput Last;
            public readonly int[] Presses = new int[7];
            public readonly int[] Totals = new int[7];
            public int Downs, Falls;
            public float LastFallT = -1e6f;
            // where it last stood (grounded, up): the fall's "from"
            public Vector3 Stood;
            public string StoodSection = "", StoodBeat = "";
        }

        PawnRushRound openRound;
        int openSeed, matchNumber, part, warnings;
        double openStart;
        bool open, going, decided;
        float now, nextSample, nextNet, nextLook, nextFlush, endAt;
        string role = "", fileRole = "", matchKey = "", selfSeat = "";
        StreamWriter writer;
        string writing;
        readonly List<Seat> seats = new List<Seat>();
        readonly Dictionary<RagdollPawn, Seat> byPawn = new Dictionary<RagdollPawn, Seat>();
        readonly Dictionary<string, int> beatIds = new Dictionary<string, int>();
        readonly StringBuilder line = new StringBuilder(8192);
        int seatsWritten;
        float frameTime, frames;
        ulong saidIn;
        string said;

        void OnEnable()
        {
            RagdollPawn.InputGiven += OnInput;
            RagdollPawn.EmoteAsked += OnEmote;
            RagdollPawn.KnockedDown += OnDown;
            RagdollPawn.SkillFx += OnFx;
            KillVolume.Entered += OnKill;
            WaterZone.Entered += OnWater;
            FallDistanceRespawn.Fell += OnFell;
        }

        void OnDisable()
        {
            RagdollPawn.InputGiven -= OnInput;
            RagdollPawn.EmoteAsked -= OnEmote;
            RagdollPawn.KnockedDown -= OnDown;
            RagdollPawn.SkillFx -= OnFx;
            KillVolume.Entered -= OnKill;
            WaterZone.Entered -= OnWater;
            FallDistanceRespawn.Fell -= OnFell;
        }

        void OnApplicationQuit()
        {
            try
            {
                if (writer != null)
                {
                    Begin("quit").Bool("racing", going && !decided);
                    End();
                }
                Close(true);
            }
            catch (Exception e) { Warn(e); }
        }

        void Warn(Exception e)
        {
            if (warnings++ < 3) Debug.LogWarning("[PawnRushPlayRecord] warn: the play record failed a step (the game is not affected): " + e);
        }

        void Update()
        {
            // The frame rate this PC drew at (the pc file's fps): frames over the last second.
            frames++;
            frameTime += Time.unscaledDeltaTime;
        }

        void FixedUpdate()
        {
            if (!Enabled) { if (writer != null) Close(false); return; }
            try { Step(); }
            catch (Exception e) { Warn(e); }
        }

        // ------------------------------------------------------------------ every step

        void Step()
        {
            var round = PawnRushRound.Current;
            if (round == null || !round.HasBuilt)
            {
                if (writer != null) { Begin("left_scene"); End(); Close(false); }
                open = false;
                openRound = null;
                return;
            }
            var finish = CrownFinish.Current;
            if (!open || round != openRound || round.Seed != openSeed || (decided && finish != null && finish.Winner == PawnRushFinish.None && writer == null))
                Open(round);
            now = (float)(ObstacleClock.Now - round.StartClock);
            if (Math.Abs(round.StartClock - openStart) > 0.25)
            {
                openStart = round.StartClock;   // the shared go replaced the first guess (online)
                if (going && now < 0f) going = false;
            }
            string current = Role();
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
            // R1125: the room word before the file - a client that turned the record off writes none and returned before
            // this, so it never told the host (whose file then kept its seat). Look sets the word with or without a file.
            Look();
            if (writer == null && !decided)
            {
                if (kind == "pc" && !Agreed) return;   // turned off: a client writes nothing
                StartFile(round, kind);
            }
            if (writer == null) return;
            if (kind == "host") Seats(finish);
            if (!going && now >= 0f) Go();
            if (now >= nextSample)
            {
                float step = 1f / Mathf.Max(1f, Hz);
                nextSample = Mathf.Ceil(now / step + 1e-4f) * step;
                if (nextSample <= now) nextSample += step;
                if (kind == "host") Sample(round); else Camera(round);
            }
            if (kind == "host" && now >= nextNet)
            {
                nextNet = now + 1f;
                Net();
            }
            if (!decided && finish != null && finish.Winner != PawnRushFinish.None)
            {
                decided = true;
                endAt = now + AfterEnd;
                Begin("match_end").Int("winner", finish.Winner).Str("reason", "winner");
                End();
                if (kind == "host") Summary();
            }
            if (decided && now >= endAt) { Close(false); return; }
            if (Time.unscaledTime >= nextFlush)
            {
                nextFlush = Time.unscaledTime + FlushEvery;
                writer.Flush();
            }
        }

        static string Role()
        {
            var link = SteamPawnRushLink.Live;
            if (link == null || link.MatchRoom == 0UL) return "offline";
            return link.Authority ? "host" : "client";
        }

        // A new round (or the same scene's next match): its numbers set, no file yet (Start writes the header).
        void Open(PawnRushRound round)
        {
            if (writer != null) { Begin("rebuilt"); End(); Close(false); }
            openRound = round;
            openSeed = round.Seed;
            openStart = round.StartClock;
            open = true;
            going = decided = false;
            matchNumber++;
            part = 0;
            fileRole = "";
            selfSeat = "";   // R1149: the next match's own is looked up again - the last match's stood in the records of 12-22
            seats.Clear();
            byPawn.Clear();
            beatIds.Clear();
            seatsWritten = 0;
            var link = SteamPawnRushLink.Live;
            var session = Session;
            matchKey = PlayRecordFiles.MatchKey(link != null ? link.MatchRoom : 0UL, session != null ? session.RoomRound : 0, matchNumber);
        }

        static SteamSession Session => NetworkRuntime.Instance != null ? NetworkRuntime.Instance.Session : null;

        void StartFile(PawnRushRound round, string kind)   // not "Start": Unity reserves that name for its no-argument message
        {
            string name = PlayRecordFiles.FileName(SteamPlayLogs.Session.Length > 0 ? SteamPlayLogs.Session : "nosession", matchKey, kind, part);
            part++;
            Directory.CreateDirectory(Folder);
            writing = Path.Combine(Folder, name);
            writer = new StreamWriter(writing, false, new UTF8Encoding(false), 1 << 16);
            fileRole = kind;
            nextSample = now;
            nextNet = now;
            nextLook = 0f;
            nextFlush = Time.unscaledTime + FlushEvery;
            seatsWritten = 0;
            Header(round, kind);
            // Joined after the go (a host change, a late scene): the race had started.
            if (now >= 0f) Go();
        }

        void Header(PawnRushRound round, string kind)
        {
            var session = Session;
            var b = Begin("match_start").Int("version", PlayRecordFiles.Version).Str("recorder", "game").Str("kind", kind)
                .Int("seed", round.Seed).Int("team_size", round.TeamSize);
            b.Raw("sections", Names(round));
            b.Str("build", SteamPlayLogs.BuildId).Str("protocol", SteamSession.Protocol).Bool("dev", Debug.isDebugBuild)
             .Bool("editor", Application.isEditor).Str("match", matchKey).Int("room", session != null ? session.RoomRound : 0)
             .Str("role", role).Str("mode", PawnRushFunTest.On ? "fun" : "normal").Raw("start_clock", PlayRecordFiles.Num(round.StartClock, 3))
             .Raw("shared_start", session != null && session.Match != 0 ? PlayRecordFiles.Num(session.StartAt, 3) : "null")
             .Str("utc", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture))
             .Raw("physics_hz", PlayRecordFiles.Num(1f / Mathf.Max(1e-4f, Time.fixedDeltaTime), 1))
             .Int("solver", Physics.defaultSolverIterations).Int("solver_vel", Physics.defaultSolverVelocityIterations)
             .Bool("realtime", true).Raw("frame", "null").Int("notice", PlayRecordFiles.NoticeVersion).Raw("hz", PlayRecordFiles.Num(Hz, 2));
            End();
            if (kind == "pc") SelfInfo(null);
        }

        static string Names(PawnRushRound round)
        {
            var s = new StringBuilder("[");
            for (int i = 0; i < round.Sections.Count; i++)
            {
                if (i > 0) s.Append(',');
                s.Append(PlayRecordFiles.Quote(round.Sections[i] != null ? round.Sections[i].DisplayName : null));
            }
            return s.Append(']').ToString();
        }

        // This PC's own player's line (what only this PC knows): the anonymous key, the experience, the settings, the party.
        void SelfInfo(Seat seat)
        {
            var session = Session;
            var book = MatchRecords.Book;
            int rush = book.Mode(GameModes.KingRush.Key).Games + book.Mode(GameModes.PawnRushFun.Key).Games
                     + book.CustomMode(GameModes.KingRush.Key).Games + book.CustomMode(GameModes.PawnRushFun.Key).Games;
            int all = book.All.Games + book.CustomAll.Games;
            var b = Begin("seat_info").Str("bot", seat != null ? seat.Code : selfSeat).Bool("human", true).Str("input", "keyboard_mouse")
                .Bool("self", true).Bool("host", role != "client")
                .Str("pk", PlayRecordFiles.PlayerKey(Secret, session != null ? session.Self : 0UL))
                .Str("party", session != null && session.Party != 0UL ? PlayRecordFiles.PlayerKey(Secret, session.Party) : null)
                .Int("games", all).Int("rush_games", rush).Bool("first", rush == 0)
                .Raw("run_min", PlayRecordFiles.Num(Time.realtimeSinceStartup / 60f, 1))
                .Raw("sens", PlayRecordFiles.Num(GameSettings.MouseScale, 2)).Bool("invert", GameSettings.InvertY)
                .Str("sprint", GameSettings.SprintToggle ? "toggle" : "hold").Raw("fov", PlayRecordFiles.Num(GameSettings.Fov, 1))
                .Raw("cam_dist", PlayRecordFiles.Num(GameSettings.CameraDistance, 2)).Bool("consent", Agreed)
                .Int("notice", PlayRecordFiles.NoticeVersion);
            End();
        }

        // ------------------------------------------------------------------ seats (host)

        // Every pawn the crown finish knows, by its roster seat; one not there yet gets one when it is.
        void Seats(CrownFinish finish)
        {
            var link = SteamPawnRushLink.Live;
            var all = RagdollPawn.All;
            bool grew = false;
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                if (p == null || p.Hips == null || byPawn.ContainsKey(p)) continue;
                string code = PawnRushPlayLog.RosterSeat(p);
                if (code == null) continue;   // not a runner (yet)
                var s = new Seat { Pawn = p, Code = code, Stood = p.Hips.position };
                if (link != null && link.RecordPeerOf(p, out var peer))
                {
                    s.Bot = peer.Bot;
                    s.Self = peer.Self;
                    s.Host = peer.Self;
                }
                else Offline(finish, s);
                // a pawn that took a seat someone left keeps that seat's column (the rows' order stays rec_info's)
                int at = seats.FindIndex(x => x.Code == code);
                if (at >= 0)
                {
                    if ((object)seats[at].Pawn != null) byPawn.Remove(seats[at].Pawn);
                    seats[at] = s;
                }
                else seats.Add(s);
                byPawn[p] = s;
                grew = true;
                if (s.Self) selfSeat = code;
                if (going)
                {
                    SeatLine(s);
                    Begin("join").Str("bot", code);
                    End();
                }
            }
            for (int i = 0; i < seats.Count; i++)
            {
                var s = seats[i];
                bool gone = s.Pawn == null || s.Pawn.Hips == null;
                if (gone && !s.Gone && going)
                {
                    Begin("left").Str("bot", s.Code);
                    End();
                }
                s.Gone = gone;
            }
            if (grew && going) RecInfo();
        }

        // Offline (no link): the crown finish says who is this PC's player; the rest are bots.
        static void Offline(CrownFinish finish, Seat s)
        {
            if (finish == null) return;
            foreach (var r in finish.Runners)
            {
                var d = r != null ? r.Driver as RagdollDriver : null;
                if (d == null || d.Pawn != s.Pawn) continue;
                s.Self = r.Self;
                s.Host = r.Self;
                s.Bot = !r.Self;
                return;
            }
        }

        void SeatLine(Seat s)
        {
            if (s.Self) { SelfInfo(s); return; }
            Begin("seat_info").Str("bot", s.Code).Int("team", s.Pawn != null ? s.Pawn.Team : 0).Bool("human", !s.Bot)
                .Str("input", s.Bot ? "bot" : "keyboard_mouse").Bool("self", false).Bool("host", s.Host).Bool("consent", !s.OptOut)
                .Str("pc", s.Pawn != null ? s.Pawn.Piece.ToString() : null);
            End();
        }

        // Every 2 s: this PC's word in the match room (cfrec = "0" when it turned the record off), and the others' words.
        void Look()
        {
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 2f;
            var link = SteamPawnRushLink.Live;
            ulong room = link != null ? link.MatchRoom : 0UL;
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
                    else if (s.Bot || s.Pawn == null || !link.RecordPeerOf(s.Pawn, out var peer) || peer.Id == 0UL) off = false;
                    else off = SteamMatchmaking.GetLobbyMemberData(lobby, new CSteamID(peer.Id), PlayRecordFiles.OptOutKey) == "0";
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

        void Go()
        {
            if (going) return;
            going = true;
            Begin("race_start").Raw("oc", PlayRecordFiles.Num(ObstacleClock.Now, 3)).Str("boat_lanes", "-")
                .Str("utc", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture));
            End();
            if (fileRole != "host") return;
            foreach (var s in seats) SeatLine(s);
            RecInfo();
        }

        // The record's key (as the bot build's): the seats' order, the columns and the names in them.
        void RecInfo()
        {
            if (seats.Count == seatsWritten && seatsWritten > 0) return;
            seatsWritten = seats.Count;
            var b = Begin("rec_info").Int("version", PlayRecordFiles.Version).Raw("hz", PlayRecordFiles.Num(Hz, 2));
            b.Raw("seats", List(seats, s => s.Code)).Raw("humans", List(seats.FindAll(s => !s.Bot), s => s.Code))
             .Raw("cols", List(new[] { "x", "y", "z", "vx", "vy", "vz", "yaw", "mx", "mz", "ay", "ap", "held", "pr", "st", "fl", "sta", "sec", "beat", "gs", "pc" }, x => x))
             .Raw("pr", List(PressNames, x => x))
             .Raw("held", List(new[] { "sprint", "grab", "shove_held", "interact", "skill_held", "support_held" }, x => x))
             .Raw("fl", List(new[] { "grounded", "diving", "held", "grabbing", "sprinting", "exhausted", "climbing", "floating", "outer_flying", "waiting", "respawning" }, x => x))
             .Raw("st", List(new[] { "Active", "Ragdoll", "GettingUp" }, x => x))
             .Raw("gs", "[]").Raw("pc", List(Enum.GetNames(typeof(PieceKind)), x => x))
             .Raw("cam", List(new[] { "cx", "cy", "cz", "cyaw", "cpitch", "fov", "kx", "ky", "blocked" }, x => x))
             .Int("garden_idx", -1).Raw("oc0", PlayRecordFiles.Num(ObstacleClock.Now, 3));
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

        // ------------------------------------------------------------------ the samples

        void Sample(PawnRushRound round)
        {
            if (!going || seats.Count == 0) return;
            var link = SteamPawnRushLink.Live;
            var beatOf = new int[seats.Count];
            var secOf = new int[seats.Count];
            for (int i = 0; i < seats.Count; i++) beatOf[i] = BeatId(round, seats[i], out secOf[i]);
            var b = Begin("rec").Raw("oc", PlayRecordFiles.Num(ObstacleClock.Now, 3));
            line.Append(",\"p\":[");
            Seat own = null;
            for (int i = 0; i < seats.Count; i++)
            {
                if (i > 0) line.Append(',');
                var s = seats[i];
                if (s.Self) own = s;
                Row(s, beatOf[i], secOf[i], link);
            }
            line.Append(']');
            if (own != null && !own.OptOut) line.Append(",\"cam\":{").Append(PlayRecordFiles.Quote(own.Code)).Append(':').Append(CamRow()).Append('}');
            End();
        }

        void Row(Seat s, int beat, int sec, SteamPawnRushLink link)
        {
            var pawn = s.Pawn;
            if (pawn == null || pawn.Hips == null || s.OptOut)
            {
                line.Append("null");
                Array.Clear(s.Presses, 0, s.Presses.Length);
                return;
            }
            Vector3 p = pawn.Hips.position, v = pawn.Hips.linearVelocity;
            var input = s.Last;
            bool respawning = link != null && link.RecordPeerOf(pawn, out var peer) && peer.Respawning;
            int held = (input.sprint ? 1 : 0) | (input.grab ? 2 : 0) | (input.shoveHeld ? 4 : 0) | (input.interact ? 8 : 0)
                     | (input.skillHeld ? 16 : 0) | (input.supportHeld ? 32 : 0);
            int fl = (pawn.Grounded ? 1 : 0) | (pawn.Diving ? 2 : 0) | (pawn.BeingHeld ? 4 : 0) | (pawn.Grabbing ? 8 : 0)
                   | (pawn.Sprinting ? 16 : 0) | (pawn.Exhausted ? 32 : 0) | (pawn.Climbing ? 64 : 0) | (pawn.Floating ? 128 : 0)
                   | (pawn.OuterFlying ? 256 : 0) | (respawning ? 1024 : 0);
            line.Append('[');
            N(p.x); N(p.y); N(p.z); N(v.x); N(v.y); N(v.z); N(Yaw(pawn.Facing)); N(input.move.x); N(input.move.z);
            if (input.aim.sqrMagnitude > 1e-6f) { N(Yaw(input.aim)); N(Pitch(input.aim)); }
            else line.Append("null,null,");
            line.Append(held).Append(",[");
            for (int k = 0; k < s.Presses.Length; k++)
            {
                if (k > 0) line.Append(',');
                line.Append(s.Presses[k]);
                s.Presses[k] = 0;
            }
            line.Append("],").Append((int)pawn.State).Append(',').Append(fl).Append(',');
            N(pawn.Stamina);
            line.Append(sec).Append(',').Append(beat).Append(",-1,").Append((int)pawn.Piece).Append(']');
        }

        void N(float v) => line.Append(PlayRecordFiles.Num(v, 2)).Append(',');

        // The beat a seat is in (its id, a beat_name line the first time), and where it last stood for a fall's "from".
        int BeatId(PawnRushRound round, Seat s, out int sec)
        {
            sec = -1;
            var pawn = s.Pawn;
            if (pawn == null || pawn.Hips == null) return -1;
            Vector3 at = pawn.Hips.position;
            var section = round.SectionAt(at, out string beat);
            if (section != null)
                for (int i = 0; i < round.Sections.Count; i++)
                    if (round.Sections[i] == section) { sec = i; break; }
            string key = section != null ? section.DisplayName + " / " + beat : round.InCorridor(at) ? CorridorBeat : null;
            if (pawn.Grounded && pawn.State == PawnState.Active)
            {
                s.Stood = at;
                s.StoodSection = section != null ? section.DisplayName : key ?? "";
                s.StoodBeat = section != null ? beat : "";
            }
            if (key == null) return -1;
            if (beatIds.TryGetValue(key, out int id)) return id;
            id = beatIds.Count;
            beatIds[key] = id;
            // (written before the rec line that uses it: Sample asks every BeatId before it begins the rec line)
            Begin("beat_name").Int("id", id).Str("name", key).Int("idx", sec);
            End();
            return id;
        }

        // A client's own view (the pc file): the camera, the raw keys, whether they were held back, the frame rate and
        // the obstacle clock this PC drew.
        void Camera(PawnRushRound round)
        {
            var driver = SectionPlaytest.NetworkDriver as RagdollDriver;
            if (driver != null && driver.Pawn != null && string.IsNullOrEmpty(selfSeat))
            {
                selfSeat = PawnRushPlayLog.RosterSeat(driver.Pawn) ?? "";
                if (selfSeat.Length > 0) SelfInfo(null);
            }
            float fps = frameTime > 0f ? frames / frameTime : 0f;
            frames = 0f;
            frameTime = 0f;
            Begin("cam").Raw("oc", PlayRecordFiles.Num(ObstacleClock.Now, 3)).Str("bot", selfSeat).Raw("cam", CamRow())
                .Raw("fps", PlayRecordFiles.Num(fps, 1));
            End();
        }

        static string CamRow()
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
            var k = SteamPawnRushLink.LocalKeys;
            s.Append(PlayRecordFiles.Num(k.x)).Append(',').Append(PlayRecordFiles.Num(k.y)).Append(',').Append(SteamPawnRushLink.LocalBlocked ? 1 : 0).Append(']');
            return s.ToString();
        }

        // Once a second, each remote player's link as the host sees it: how old its newest input is (over the timeout the
        // host plays an empty input - lag, not a player standing still), and the round trip, delay and loss it reports.
        // R1134: and what the host sent (SteamPawnRushLink.Sending).
        void Net()
        {
            var link = SteamPawnRushLink.Live;
            if (!going || link == null) return;
            if (link.Authority)
            {
                var send = link.Sending;
                Begin("send").Int("target", send.Target).Int("sent", send.Snapshots).Int("to", send.Receivers).Int("bytes", send.Bytes)
                    .Bool("held", send.Held).Int("fails", send.Fails).Int("trips", send.Trips).Str("why", send.Why);
                End();
            }
            foreach (var s in seats)
            {
                if (s.Bot || s.Self || s.OptOut || s.Pawn == null || !link.RecordPeerOf(s.Pawn, out var peer)) continue;
                Begin("net").Str("bot", s.Code).Raw("age", peer.InputAge < 0f ? "null" : PlayRecordFiles.Num(peer.InputAge, 3))
                    .Bool("stale", peer.InputAge > link.InputTimeoutSeconds).Int("rtt", peer.RoundTripMs).Int("delay", peer.DelayMs)
                    .Int("loss", peer.LossPercent);
                End();
            }
        }

        void Summary()
        {
            foreach (var s in seats)
            {
                if (s.Bot || s.OptOut) continue;
                Begin("seat_summary").Str("bot", s.Code).Int("downs", s.Downs).Int("fails", s.Falls)
                    .Raw("presses", "[" + string.Join(",", s.Totals) + "]");
                End();
            }
        }

        // ------------------------------------------------------------------ moments (host)

        bool Hosting => writer != null && fileRole == "host" && open;

        Seat Watched(RagdollPawn pawn) =>
            pawn != null && !pawn.NetworkPuppet && byPawn.TryGetValue(pawn, out var s) && !s.OptOut ? s : null;

        float Clock => openRound != null ? (float)(ObstacleClock.Now - openRound.StartClock) : 0f;

        void OnInput(RagdollPawn pawn, PawnInput input)
        {
            if (!Hosting) return;
            var s = Watched(pawn);
            if (s == null) return;
            s.Last = input;
            if (input.jump) Press(s, 0);
            if (input.shove) Press(s, 1);
            if (input.skill) Press(s, 2);
            if (input.ability) Press(s, 3);
            if (input.ability2) Press(s, 4);
            if (input.ability3) Press(s, 5);
        }

        void OnEmote(RagdollPawn pawn, int slot)
        {
            if (!Hosting) return;
            var s = Watched(pawn);
            if (s != null) Press(s, 6);
        }

        // A press at its own moment (to the ms of the match clock), with the body as it was, and for a remote player the
        // input's sequence number and the client's send time (the 50 ms samples lose the order and the timing).
        void Press(Seat s, int kind)
        {
            s.Presses[kind]++;
            s.Totals[kind]++;
            var pawn = s.Pawn;
            var b = Begin("press", Clock).Str("bot", s.Code).Str("k", PressNames[kind]).Int("st", (int)pawn.State)
                .Bool("gr", pawn.Grounded).Bool("dv", pawn.Diving);
            var link = SteamPawnRushLink.Live;
            if (!s.Self && !s.Bot && link != null && link.RecordPeerOf(pawn, out var peer))
                b.Raw("seq", peer.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture))
                 .Raw("cms", peer.ClientTimeMs.ToString(System.Globalization.CultureInfo.InvariantCulture));
            End();
        }

        // Down: who or what did it, as the contact itself knew (no guess) - the pawn that dived into or bumped it, else the
        // object it hit; the cause words; whether it was in its own dive.
        void OnDown(RagdollPawn pawn, string cause, RagdollPawn by, string what, bool diving)
        {
            if (!Hosting || !going) return;
            var s = Watched(pawn);
            if (s == null) return;
            s.Downs++;
            string bySeat = by != null && byPawn.TryGetValue(by, out var o) ? o.Code : by != null ? PawnRushPlayLog.RosterSeat(by) : null;
            var at = pawn.Hips.position;
            var section = openRound.SectionAt(at, out string beat);
            Begin("down", Clock).Str("bot", s.Code).Str("cause", cause).Str("by", bySeat).Str("what", what).Bool("diving", diving)
                .Raw("pos", Vec(at)).Str("section", section != null ? section.DisplayName : null).Str("beat", section != null ? beat : null);
            End();
        }

        void OnFx(SkillFxEvent e)
        {
            if (!Hosting || !going || e.by == null || e.by.NetworkPuppet) return;
            var s = Watched(e.by);
            if (s == null) return;
            string on = e.target != null && byPawn.TryGetValue(e.target, out var t) && !t.OptOut ? t.Code : null;
            Begin("fx", Clock).Str("kind", e.kind.ToString()).Str("by", s.Code).Str("on", on).Raw("at", Vec(e.at));
            End();
        }

        void OnKill(ICharacterDriver who, KillVolume volume) => Fall(who, "kill");
        void OnWater(ICharacterDriver who, WaterZone zone) => Fall(who, "water");
        void OnFell(ICharacterDriver who, FallDistanceRespawn rule) => Fall(who, "drop");

        // A fall, put on the beat the pawn last stood in (not the one whose water or floor it reached: a sluice-gate or
        // dyke fall is not the next beat's), with where it last stood.
        void Fall(ICharacterDriver who, string cause)
        {
            if (!Hosting || !going) return;
            var driver = who as RagdollDriver;
            var s = driver != null ? Watched(driver.Pawn) : null;
            if (s == null) return;
            float t = Clock;
            if (t - s.LastFallT < SameFall) return;
            s.LastFallT = t;
            s.Falls++;
            var at = s.Pawn.Hips.position;
            var section = openRound.SectionAt(at, out string beat);
            Begin("fall", t).Str("bot", s.Code).Str("cause", cause).Str("section", s.StoodSection).Str("beat", s.StoodBeat)
                .Raw("pos", Vec(s.Stood)).Raw("at", Vec(at))
                .Str("into", section != null ? section.DisplayName + " / " + beat : null);
            End();
        }

        // ------------------------------------------------------------------ the CSV's columns

        string CsvTags()
        {
            var link = SteamPawnRushLink.Live;
            if (string.IsNullOrEmpty(selfSeat) && link != null && SectionPlaytest.NetworkDriver is RagdollDriver d && d.Pawn != null)
                selfSeat = PawnRushPlayLog.RosterSeat(d.Pawn) ?? "";
            return Csv(SteamPlayLogs.BuildId) + "," + Csv(open ? matchKey : "") + "," + Csv(selfSeat);
        }

        static string Csv(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace(",", "_").Replace("\"", "_");

        // ------------------------------------------------------------------ writing

        // A line: {"ev":..,"t":.. and the fields the caller adds, then End.
        Line Begin(string ev) => Begin(ev, now);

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
            Debug.Log("[PawnRushPlayRecord] 움직임 기록 저장: " + Path.GetFileName(path) + ".gz");
            if (atOnce) Zip(path);
            else Task.Run(() => Zip(path));
        }

        internal static void Zip(string path)   // R1125: the Sword Fight record's files too
        {
            try
            {
                if (!File.Exists(path)) return;
                // zipped under another name first: the log sharing offers *.jsonl.gz, never a half-written one
                string part = path + ".gz.part", done = path + ".gz";
                using (var src = File.OpenRead(path))
                using (var dst = File.Create(part))
                using (var gz = new GZipStream(dst, System.IO.Compression.CompressionLevel.Optimal))
                    src.CopyTo(gz);
                if (File.Exists(done)) File.Delete(done);
                File.Move(part, done);
                File.Delete(path);
            }
            catch (Exception) { }   // left plain: the next run zips it (ZipLeftovers)
        }

        // A run that crashed or was killed left its record plain: zipped now so the sharing can send it.
        static void ZipLeftovers()
        {
            try
            {
                string dir = Folder;
                if (!Directory.Exists(dir)) return;
                var plain = Directory.GetFiles(dir, "pr_*.jsonl");
                if (plain.Length == 0) return;
                Task.Run(() => { foreach (string f in plain) Zip(f); });
            }
            catch (Exception) { }
        }
    }
}
#endif
