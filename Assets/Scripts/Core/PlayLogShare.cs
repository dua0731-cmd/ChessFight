using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ChessFight.Network
{
    // R1013 (user 12-05: "12월 7일에 빌드 테스트를 해 봐야하는데 빌드 파일에 다른 사람 플레이 로그도 다 볼 수 있는 장치 심어 줄 수
    // 있어?"): the play-log share of test builds (Docs/Network/PLAY_LOGS.md). Until now a build test's logs came only from
    // the players who found their Player.log and sent it by hand (12-01: two PCs of four, no section CSVs). Now a test
    // build sends its Player.log and its Pawn Rush section CSVs over Steam's P2P messages to any player in the same
    // party, match room or practice yard who turned on "다른 플레이어 로그 받기" (the collector), and the collector keeps
    // them in a folder next to its game, one folder a player. This file is the part without Steam or Unity: the
    // messages, the names, the pace, the sending side and the collector's files. Network/SteamPlayLogs carries it.
    //
    // A file is sent as pieces from where the collector stands: the sender offers a file (its key and size), the
    // collector answers with how much of it it has (Want), the sender sends the next piece from there, the collector
    // appends it and answers again. One piece is in flight at a time. The collector's files are the truth, so a
    // dropped connection, a restarted game or a collector that went away and came back all go on where they stopped.

    // R1190: the build for Steam has none of the share (BuildKind): only PlayLogFiles stays, whose marker names each run in its
    // own Player.log.

#if !CHESSFIGHT_STORE
    /// <summary>R1013: the play-log messages on Steam's P2P channel <see cref="SteamChannel"/>. Each starts with
    /// <see cref="Magic"/>, <see cref="Version"/>, its type and the file's key.</summary>
    public static class PlayLogWire
    {
        // 31 motion, 32 lab, 33 the old Sword Fight link, 34 Pawn Rush, 35 match lab, 36 practice yard, 40 voice.
        public const int SteamChannel = 37;
        public const byte Magic = 0xCF, Version = 1;
        public const byte TypeOffer = 1, TypeWant = 2, TypeData = 3;
        /// <summary>A Want of this: send no more of that file (the collector's limits).</summary>
        public const long Stop = -1;
        /// <summary>The longest piece: Steam takes up to 512 KB in one message.</summary>
        public const int MaxPiece = 256 * 1024;
        public const int MaxName = 40;
        const int Head = 4;

        public static byte[] Offer(string key, long size, string name)
        {
            var w = Start(TypeOffer, key);
            Put64(w, size);
            byte[] n = Encoding.UTF8.GetBytes(Clip(name ?? "", MaxName));
            w.Add((byte)n.Length);
            w.AddRange(n);
            return w.ToArray();
        }

        public static byte[] Want(string key, long offset)
        {
            var w = Start(TypeWant, key);
            Put64(w, offset);
            return w.ToArray();
        }

        /// <summary>A piece of a file: <paramref name="count"/> bytes of <paramref name="raw"/> that start at
        /// <paramref name="offset"/> in it, deflated when that makes it smaller (log text shrinks four to ten times).
        /// After the offset come the piece's length and the length it is stored in: a stored length below the piece's
        /// means deflated. The stored length lets a reader refuse a cut message, which a deflate stream alone does not
        /// always show (its last byte may hold nothing but the end of the stream).</summary>
        public static byte[] Data(string key, long offset, byte[] raw, int count)
        {
            count = Math.Max(0, Math.Min(count, Math.Min(MaxPiece, raw?.Length ?? 0)));
            byte[] packed = Deflate(raw, count);
            bool deflated = packed.Length < count;
            var w = Start(TypeData, key);
            Put64(w, offset);
            Put32(w, count);
            Put32(w, deflated ? packed.Length : count);
            if (deflated) w.AddRange(packed);
            else for (int i = 0; i < count; i++) w.Add(raw[i]);
            return w.ToArray();
        }

        /// <summary>One message read back; false for anything that is not a whole, well-formed play-log message.</summary>
        public static bool TryRead(byte[] bytes, int length, out PlayLogMessage message)
        {
            message = default;
            try
            {
                if (bytes == null || length < Head + 1 || length > bytes.Length) return false;
                if (bytes[0] != Magic || bytes[1] != Version) return false;
                byte type = bytes[2];
                int keyLength = bytes[3];
                int at = Head;
                if (keyLength == 0 || at + keyLength > length) return false;
                string key = Encoding.ASCII.GetString(bytes, at, keyLength);
                at += keyLength;
                if (!PlayLogFiles.ValidKey(key)) return false;
                message.Type = type;
                message.Key = key;
                switch (type)
                {
                    case TypeOffer:
                    {
                        if (at + 9 > length) return false;
                        message.Size = Get64(bytes, at); at += 8;
                        int nameLength = bytes[at++];
                        if (at + nameLength != length) return false;
                        message.Name = Encoding.UTF8.GetString(bytes, at, nameLength);
                        return message.Size >= 0;
                    }
                    case TypeWant:
                        if (at + 8 != length) return false;
                        message.Offset = Get64(bytes, at);
                        return message.Offset >= 0 || message.Offset == Stop;
                    case TypeData:
                    {
                        if (at + 16 > length) return false;
                        message.Offset = Get64(bytes, at); at += 8;
                        int count = Get32(bytes, at); at += 4;
                        int stored = Get32(bytes, at); at += 4;
                        if (message.Offset < 0 || count < 0 || count > MaxPiece || stored < 0 || stored > count || at + stored != length) return false;
                        var raw = new byte[count];
                        if (stored < count)
                        {
                            if (Inflate(bytes, at, stored, raw) != count) return false;
                        }
                        else Buffer.BlockCopy(bytes, at, raw, 0, count);
                        message.Raw = raw;
                        return true;
                    }
                    default: return false;
                }
            }
            catch (Exception)
            {
                // A broken deflate stream, a bad length: not a message of ours.
                message = default;
                return false;
            }
        }

        static List<byte> Start(byte type, string key)
        {
            if (!PlayLogFiles.ValidKey(key)) throw new ArgumentException("not a play-log key: " + key);
            byte[] k = Encoding.ASCII.GetBytes(key);
            var w = new List<byte>(Head + k.Length + 32) { Magic, Version, type, (byte)k.Length };
            w.AddRange(k);
            return w;
        }

        static string Clip(string text, int max) => text.Length <= max ? text : text.Substring(0, max);

        static void Put64(List<byte> w, long v) { for (int i = 0; i < 8; i++) w.Add((byte)(v >> (8 * i))); }
        static void Put32(List<byte> w, int v) { for (int i = 0; i < 4; i++) w.Add((byte)(v >> (8 * i))); }
        static long Get64(byte[] b, int at) { long v = 0; for (int i = 7; i >= 0; i--) v = (v << 8) | b[at + i]; return v; }
        static int Get32(byte[] b, int at) { int v = 0; for (int i = 3; i >= 0; i--) v = (v << 8) | b[at + i]; return v; }

        static byte[] Deflate(byte[] raw, int count)
        {
            if (count == 0) return Array.Empty<byte>();
            using (var output = new MemoryStream())
            {
                using (var deflate = new DeflateStream(output, CompressionLevel.Fastest, true)) deflate.Write(raw, 0, count);
                return output.ToArray();
            }
        }

        // Inflates into `raw` and never past it: a piece that would grow beyond its stated length is no piece of ours.
        static int Inflate(byte[] bytes, int at, int count, byte[] raw)
        {
            using (var input = new MemoryStream(bytes, at, count, false))
            using (var inflate = new DeflateStream(input, CompressionMode.Decompress))
            {
                int total = 0;
                while (total < raw.Length)
                {
                    int n = inflate.Read(raw, total, raw.Length - total);
                    if (n <= 0) break;
                    total += n;
                }
                if (total == raw.Length && inflate.Read(new byte[1], 0, 1) > 0) return -1;
                return total;
            }
        }
    }

    /// <summary>R1013: one play-log message as read (<see cref="PlayLogWire.TryRead"/>).</summary>
    public struct PlayLogMessage
    {
        public byte Type;
        public string Key, Name;
        public long Offset, Size;
        public byte[] Raw;
    }
#endif

    /// <summary>R1013: which files a build offers and what they are called at the collector.</summary>
    public static class PlayLogFiles
    {
        /// <summary>Each run writes this line with its session near the top of its Player.log (Network/SteamPlayLogs, before
        /// the first scene). It names that log wherever it is found later: Player.log while the game runs, Player-prev.log
        /// after the next start - so a log the collector got half of goes on in the same file. After the session come
        /// Application.version and, since R1054, the build's own id (<see cref="FindBuild"/>).</summary>
        public const string Marker = "[ChessFight] 플레이 로그 세션 ";
        /// <summary>How far into a log the marker is looked for (the engine's own start-up lines come first).</summary>
        public const int MarkerScan = 1 << 20;
        /// <summary>Section CSVs younger than this are offered (one build test, with a day either side).</summary>
        public static readonly TimeSpan CsvAge = TimeSpan.FromDays(3);
        public const string CsvPattern = "sections_*.csv";

        static readonly Regex SessionIn = new Regex(Regex.Escape(Marker) + @"(\d{8}-\d{6}-[0-9a-f]{4})", RegexOptions.CultureInvariant);
        static readonly Regex BuildIn = new Regex(Regex.Escape(Marker) + @"\d{8}-\d{6}-[0-9a-f]{4} · [^\r\n]*? · ([0-9A-Za-z._\-]{1,64})",
                                                  RegexOptions.CultureInvariant);
        static readonly Regex KeyShape = new Regex(@"^[A-Za-z0-9][A-Za-z0-9_.\-]{0,95}\z", RegexOptions.CultureInvariant);
        // R1183: what the game really sends (LogKey, UnmarkedKey, SectionPlaytest's CSV, PlayRecordFiles.FileName + ".gz").
        static readonly Regex Known = new Regex(@"^(?:(?:prev-\d{8}-\d{6}|\d{8}-\d{6}-[0-9a-f]{4})_Player\.log|sections_\d{8}_\d{6}\.csv|(?:pr|sf)_[A-Za-z0-9_\-]{1,80}\.jsonl\.gz)\z",
                                                 RegexOptions.CultureInvariant);

        /// <summary>A new run's session: its local start time and four random hex digits.</summary>
        public static string NewSession(DateTime localNow, Random random) =>
            localNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" +
            random.Next(0x10000).ToString("x4", CultureInfo.InvariantCulture);

        /// <summary>The session named in the beginning of a log, or null.</summary>
        public static string FindSession(string head)
        {
            if (string.IsNullOrEmpty(head)) return null;
            var m = SessionIn.Match(head);
            return m.Success ? m.Groups[1].Value : null;
        }

        /// <summary>R1054: the build named in the beginning of a log - the marker line's third part, after the session and
        /// Application.version (every build says 0.1.0, so the build's own id follows it) - or null (a build before R1054).</summary>
        public static string FindBuild(string head)
        {
            if (string.IsNullOrEmpty(head)) return null;
            var m = BuildIn.Match(head);
            return m.Success ? m.Groups[1].Value : null;
        }

        /// <summary>R1054 (BUILD_TEST 12-09 §13-2): the run before's log is offered only when <paramref name="build"/> wrote
        /// it too - a crash or a restart during the same test. On 12-09 the Player-prev.logs came from the 11-15, 11-24 and
        /// 12-01 builds, and one of them (263 MB of a warning fixed since) was most of what every collector got.</summary>
        public static bool SameBuild(string head, string build) =>
            !string.IsNullOrEmpty(build) && string.Equals(FindBuild(head), build, StringComparison.Ordinal);

        public static string LogKey(string session) => session + "_Player.log";

        /// <summary>A Player-prev.log from a build before R1013 (no marker): named by when it was last written.</summary>
        public static string UnmarkedKey(DateTime lastWriteLocal) =>
            "prev-" + lastWriteLocal.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "_Player.log";

        /// <summary>The only names a collector writes: plain letters, digits, '_', '.' and '-', no "..", nothing that
        /// leaves the player's folder.</summary>
        public static bool ValidKey(string key) => key != null && KeyShape.IsMatch(key) && !key.Contains("..");

        /// <summary>R1183: whether the game sends files of this name. A collector takes no other: a changed game could leave
        /// anything at all, an .exe or a .bat too, in the folder its owner opens.</summary>
        public static bool KnownKey(string key) => ValidKey(key) && Known.IsMatch(key);

        /// <summary>A player's folder at the collector: their name made safe for Windows, and their Steam ID (the ID
        /// finds the folder again whatever the name is later).</summary>
        public static string Folder(string name, ulong id) => Safe(name) + IdSuffix(id);
        public static string IdSuffix(ulong id) => " (" + id.ToString(CultureInfo.InvariantCulture) + ")";

        public static string Safe(string name)
        {
            var b = new StringBuilder();
            foreach (char c in name ?? "")
            {
                if (b.Length >= 32) break;
                b.Append(c < 32 || "\\/:*?\"<>|".IndexOf(c) >= 0 ? '_' : c);
            }
            string safe = b.ToString().Trim().TrimEnd('.', ' ');
            return safe.Length == 0 ? "player" : safe;
        }

        /// <summary>What a build offers, in order: this run's log, the run before's, then the section CSVs, oldest
        /// first. <paramref name="previous"/> is null when there is no Player-prev.log.</summary>
        public static List<PlayLogSource> Pick(PlayLogSource current, PlayLogSource previous,
                                               IEnumerable<(string path, DateTime lastWrite)> csvs, DateTime now)
        {
            var list = new List<PlayLogSource>();
            if (current != null && ValidKey(current.Key)) list.Add(current);
            if (previous != null && ValidKey(previous.Key) && list.All(s => s.Key != previous.Key)) list.Add(previous);
            if (csvs != null)
                foreach (var csv in csvs.Where(c => now - c.lastWrite <= CsvAge).OrderBy(c => Path.GetFileName(c.path), StringComparer.Ordinal))
                {
                    string key = Path.GetFileName(csv.path);
                    // (KnownKey: a collector gives no answer to any other, and the files after it would wait for ever.)
                    if (KnownKey(key) && list.All(s => s.Key != key)) list.Add(new PlayLogSource(key, csv.path));
                }
            return list;
        }

        /// <summary>"12.4 MB", "830 KB": sizes on the settings page.</summary>
        public static string SizeText(long bytes)
        {
            if (bytes >= 1L << 20) return (bytes / (double)(1L << 20)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
            return Math.Max(0, (bytes + 1023) / 1024).ToString(CultureInfo.InvariantCulture) + " KB";
        }
    }

    /// <summary>R1013: one file a build offers - its name at the collector and where it is read here.</summary>
    public sealed class PlayLogSource
    {
        public readonly string Key, Path;
        /// <summary>Its size when it was last looked at (<see cref="Measured"/>); -1: not looked at.</summary>
        public readonly long Size;
        public PlayLogSource(string key, string path, long size = -1) { Key = key; Path = path; Size = size; }

        /// <summary>R1149: the same with its size now (any thread).</summary>
        public PlayLogSource Measured() => new PlayLogSource(Key, Path, SizeOf(Path));

        /// <summary>A file's size, -1 when there is none.</summary>
        public static long SizeOf(string path)
        {
            try
            {
                var info = new FileInfo(path);
                return info.Exists ? info.Length : -1;
            }
            catch (Exception) { return -1; }
        }
    }

#if !CHESSFIGHT_STORE
    /// <summary>R1013: how fast pieces go. A match (or the waiting room, the practice yard) shares Steam's connection to
    /// the collector with the game's own streams, so there a piece is small and waits until nothing else is queued -
    /// still far faster than a log grows (normal play writes well under 1 KB a second). In the lobby pieces are big.
    /// Behind a loading screen nothing goes: that is when sessions are set up (R683).</summary>
    public static class PlayLogPace
    {
        public enum Mode : byte { Paused, Busy, Idle }
        // R1134: 4 KB, not 16: Steam paces a connection at 256 KB a second, so a piece holds up the game's packets behind it for
        // its size over that - 16 KB for 62 ms, longer than a client's playback delay at 60 snapshots a second (37 ms).
        public const int BusyPiece = 4 * 1024, IdlePiece = PlayLogWire.MaxPiece;
        public const float BusyGap = .25f;
        /// <summary>In a match, the next piece only while less than this waits in Steam's queue to that player.</summary>
        public const int BusyQueue = 1024;
        /// <summary>R1054 (BUILD_TEST 12-09 §13-2): in a match a file with more than this still to go waits for the lobby -
        /// its pieces ran through whole matches on the same Steam connection, the match's physics host's included. A log
        /// grows well under 1 KB a second, so this run's log and the section CSVs keep going.</summary>
        public const long BusyBacklog = 1L << 20;
        /// <summary>No answer for this long: ask again where the collector stands.</summary>
        public const float AnswerWait = 15f;

        public static int Piece(Mode mode) => mode == Mode.Idle ? IdlePiece : BusyPiece;

        public static bool MaySend(Mode mode, float sinceLast, int queued) =>
            mode == Mode.Idle || (mode == Mode.Busy && sinceLast >= BusyGap && queued < BusyQueue);

        /// <summary>R1054: a file with <paramref name="left"/> bytes still to go waits for the lobby.</summary>
        public static bool WaitsForLobby(Mode mode, long left) => mode != Mode.Idle && left > BusyBacklog;
    }

    /// <summary>R1013: what a collector keeps. The 12-01 log was 263 MB of one warning repeated (R983 fixed it): a file
    /// is kept up to <see cref="MaxFile"/>, a player up to <see cref="MaxPlayer"/>.</summary>
    public static class PlayLogLimits
    {
        public const long MaxFile = 256L << 20;
        public const long MaxPlayer = 1L << 30;
        public const int MaxFiles = 300;
    }

    /// <summary>R1013: the sending side for one collector. <see cref="Update"/> with the files to offer every few seconds
    /// (R1149: their sizes measured already, on another thread), <see cref="OnWant"/> with each answer, and
    /// <see cref="Next"/> every frame for the next message to send (null: nothing now).</summary>
    public sealed class PlayLogSender : IDisposable
    {
        sealed class FileState
        {
            public PlayLogSource Source;
            public long Size;
            // Where the collector stands; -1 until it has said.
            public long Acked = -1;
            // The piece sent and not answered yet: where it starts, -1 for none.
            public long PieceAt = -1;
            public float AskedAt = float.NegativeInfinity, SentAt = float.NegativeInfinity;
            public bool Stopped;
        }

        readonly string name;
        readonly List<FileState> files = new List<FileState>();
        readonly Dictionary<string, FileStream> readers = new Dictionary<string, FileStream>();
        readonly byte[] buffer = new byte[PlayLogWire.MaxPiece];
        float lastPiece = float.NegativeInfinity;

        /// <summary>Bytes the collector confirmed during this run.</summary>
        public long Delivered { get; private set; }

        /// <summary>The collector has everything there is so far (and has answered for every file).</summary>
        public bool CaughtUp => files.All(f => f.Stopped || (f.Acked >= Math.Min(f.Size, PlayLogLimits.MaxFile) && f.PieceAt < 0));

        public PlayLogSender(string name) { this.name = name ?? ""; }

        public void Update(IReadOnlyList<PlayLogSource> sources)
        {
            var next = new List<FileState>();
            foreach (var source in sources)
            {
                long size = source.Size >= 0 ? source.Size : PlayLogSource.SizeOf(source.Path);
                if (size < 0) continue;
                var f = files.FirstOrDefault(s => s.Source.Key == source.Key) ?? new FileState();
                if (f.Source != null && f.Source.Path != source.Path) Forget(f.Source.Path);
                f.Source = source;
                f.Size = size;
                next.Add(f);
            }
            foreach (var gone in files.Where(f => !next.Contains(f))) Forget(gone.Source.Path);
            files.Clear();
            files.AddRange(next);
        }

        public void OnWant(string key, long offset)
        {
            var f = files.FirstOrDefault(s => s.Source.Key == key);
            if (f == null) return;
            f.PieceAt = -1;
            if (offset == PlayLogWire.Stop) { f.Stopped = true; Forget(f.Source.Path); return; }
            if (offset < 0) return;
            if (f.Acked >= 0 && offset > f.Acked) Delivered += offset - f.Acked;
            f.Acked = offset;
        }

        public byte[] Next(float now, PlayLogPace.Mode mode, int queued)
        {
            if (mode == PlayLogPace.Mode.Paused) return null;
            foreach (var f in files)
            {
                if (f.Stopped) continue;
                if (f.Acked < 0)
                {
                    // Its answer first: one file at a time, in order.
                    if (now - f.AskedAt < PlayLogPace.AnswerWait) return null;
                    f.AskedAt = now;
                    return PlayLogWire.Offer(f.Source.Key, f.Size, name);
                }
                if (f.PieceAt >= 0)
                {
                    if (now - f.SentAt < PlayLogPace.AnswerWait) return null;
                    // No answer to the piece (a dropped session, a collector that restarted): ask where it stands.
                    f.PieceAt = -1;
                    f.Acked = -1;
                    f.AskedAt = now;
                    return PlayLogWire.Offer(f.Source.Key, f.Size, name);
                }
                long end = Math.Min(f.Size, PlayLogLimits.MaxFile);
                if (f.Acked >= end) continue;
                // R1054: a big file's rest goes in the lobby; the files after it go on.
                if (PlayLogPace.WaitsForLobby(mode, end - f.Acked)) continue;
                if (!PlayLogPace.MaySend(mode, now - lastPiece, queued)) return null;
                int want = (int)Math.Min(PlayLogPace.Piece(mode), end - f.Acked);
                int got = Read(f.Source.Path, f.Acked, want);
                if (got <= 0) continue;
                f.PieceAt = f.Acked;
                f.SentAt = lastPiece = now;
                return PlayLogWire.Data(f.Source.Key, f.Acked, buffer, got);
            }
            return null;
        }

        // A log the game is still writing is read shared, never locked; a stream stays open while its file is offered.
        int Read(string path, long offset, int count)
        {
            try
            {
                if (!readers.TryGetValue(path, out var stream))
                {
                    stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);
                    readers[path] = stream;
                }
                stream.Seek(offset, SeekOrigin.Begin);
                int total = 0;
                while (total < count)
                {
                    int n = stream.Read(buffer, total, count - total);
                    if (n <= 0) break;
                    total += n;
                }
                return total;
            }
            catch (IOException) { Forget(path); return 0; }
            catch (UnauthorizedAccessException) { Forget(path); return 0; }
        }

        void Forget(string path)
        {
            if (path != null && readers.TryGetValue(path, out var stream))
            {
                stream.Dispose();
                readers.Remove(path);
            }
        }

        public void Dispose()
        {
            foreach (var stream in readers.Values) stream.Dispose();
            readers.Clear();
        }
    }

    /// <summary>R1013: the collector's files - under <see cref="Root"/>, a folder a player
    /// (<see cref="PlayLogFiles.Folder"/>), each file by its key. <see cref="Offer"/> and <see cref="Data"/> give the answer
    /// to send back (null: none). Streams stay open while a player sends (a match's pieces come several times a second
    /// on the PC that may also be the match's physics host) and close after <see cref="IdleClose"/> seconds.</summary>
    public sealed class PlayLogStore : IDisposable
    {
        sealed class Player
        {
            public string Folder, Name;
            public long Total, ThisRun;
            public int Files;
            public float Last = float.NegativeInfinity;
            public readonly Dictionary<string, long> Have = new Dictionary<string, long>();
        }

        sealed class Open { public FileStream Stream; public float Used; }

        public const float IdleClose = 30f;
        public string Root { get; }
        readonly Dictionary<ulong, Player> players = new Dictionary<ulong, Player>();
        readonly Dictionary<string, Open> open = new Dictionary<string, Open>();
        byte[] copy;

        public PlayLogStore(string root) { Root = root; }

        /// <summary>Players who sent something during this run, and how much.</summary>
        public int PlayersThisRun => players.Values.Count(p => p.ThisRun > 0);
        public long BytesThisRun => players.Values.Sum(p => p.ThisRun);
        public IEnumerable<(string name, long bytes, float last)> ThisRun =>
            players.Values.Where(p => p.ThisRun > 0).OrderByDescending(p => p.Last).Select(p => (p.Name, p.ThisRun, p.Last));

        public byte[] Offer(ulong from, string name, string key, long size)
        {
            if (from == 0 || !PlayLogFiles.ValidKey(key)) return null;
            var p = Of(from, name);
            long have = Have(p, key);
            if (have < 0 && p.Files >= PlayLogLimits.MaxFiles) return PlayLogWire.Want(key, PlayLogWire.Stop);
            if (p.Total >= PlayLogLimits.MaxPlayer && Math.Max(0, have) < Math.Min(size, PlayLogLimits.MaxFile))
                return PlayLogWire.Want(key, PlayLogWire.Stop);
            return PlayLogWire.Want(key, Math.Max(0, have));
        }

        public byte[] Data(ulong from, string name, string key, long offset, byte[] raw, int count, float now)
        {
            if (from == 0 || !PlayLogFiles.ValidKey(key) || raw == null) return null;
            count = Math.Min(count, raw.Length);
            var p = Of(from, name);
            long have = Have(p, key);
            if (offset != Math.Max(0, have)) return PlayLogWire.Want(key, Math.Max(0, have));
            if (have < 0 && p.Files >= PlayLogLimits.MaxFiles) return PlayLogWire.Want(key, PlayLogWire.Stop);
            long room = Math.Min(PlayLogLimits.MaxFile - Math.Max(0, have), PlayLogLimits.MaxPlayer - p.Total);
            if (room <= 0) return PlayLogWire.Want(key, PlayLogWire.Stop);
            int n = (int)Math.Min(count, room);
            Append(p, key, raw, n, now);
            if (have < 0) p.Files++;
            p.Have[key] = Math.Max(0, have) + n;
            p.Total += n;
            p.ThisRun += n;
            p.Last = now;
            return PlayLogWire.Want(key, p.Have[key]);
        }

        /// <summary>The collector's own files, copied in as they grow (no network): appends what is new in
        /// <paramref name="source"/> since the last call. The bytes copied.</summary>
        public long Mirror(ulong self, string name, PlayLogSource source, float now)
        {
            if (self == 0 || source == null || !PlayLogFiles.ValidKey(source.Key)) return 0;
            var p = Of(self, name);
            long have = Math.Max(0, Have(p, source.Key));
            // R1149: nothing new in it: not opened (opening every file every 5 s stopped a collector's game for 0.1 - 0.3 s).
            if (source.Size >= 0 && Math.Min(source.Size, PlayLogLimits.MaxFile) <= have) return 0;
            long copied = 0;
            try
            {
                using (var input = new FileStream(source.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1))
                {
                    long end = Math.Min(input.Length, PlayLogLimits.MaxFile);
                    if (end <= have) return 0;
                    if (copy == null) copy = new byte[1 << 20];
                    input.Seek(have, SeekOrigin.Begin);
                    while (have < end)
                    {
                        int n = input.Read(copy, 0, (int)Math.Min(copy.Length, end - have));
                        if (n <= 0) break;
                        bool fresh = !p.Have.ContainsKey(source.Key) || p.Have[source.Key] < 0;
                        Append(p, source.Key, copy, n, now);
                        if (fresh) p.Files++;
                        have += n;
                        copied += n;
                        p.Have[source.Key] = have;
                        p.Total += n;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return copied;
        }

        /// <summary>Closes streams nobody wrote to for <see cref="IdleClose"/> seconds (call now and then).</summary>
        public void CloseIdle(float now)
        {
            foreach (var path in open.Where(o => now - o.Value.Used >= IdleClose).Select(o => o.Key).ToList())
            {
                open[path].Stream.Dispose();
                open.Remove(path);
            }
        }

        public void Dispose()
        {
            foreach (var o in open.Values) o.Stream.Dispose();
            open.Clear();
        }

        Player Of(ulong id, string name)
        {
            if (players.TryGetValue(id, out var p))
            {
                if (!string.IsNullOrEmpty(name)) p.Name = name;
                return p;
            }
            // A folder from an earlier run is found by the Steam ID, whatever the player was called then.
            string folder = null;
            if (Directory.Exists(Root))
                folder = Directory.GetDirectories(Root, "*" + PlayLogFiles.IdSuffix(id)).OrderBy(d => d, StringComparer.Ordinal).FirstOrDefault();
            p = new Player
            {
                Folder = folder ?? Path.Combine(Root, PlayLogFiles.Folder(name, id)),
                Name = string.IsNullOrEmpty(name) ? id.ToString(CultureInfo.InvariantCulture) : name,
            };
            if (Directory.Exists(p.Folder))
                foreach (var file in Directory.GetFiles(p.Folder))
                {
                    p.Total += new FileInfo(file).Length;
                    p.Files++;
                }
            players[id] = p;
            return p;
        }

        // How much of the file the collector has; -1 when there is no such file yet.
        static long Have(Player p, string key)
        {
            if (p.Have.TryGetValue(key, out long have)) return have;
            var info = new FileInfo(Path.Combine(p.Folder, key));
            have = info.Exists ? info.Length : -1;
            p.Have[key] = have;
            return have;
        }

        void Append(Player p, string key, byte[] bytes, int count, float now)
        {
            string path = Path.Combine(p.Folder, key);
            if (!open.TryGetValue(path, out var o))
            {
                Directory.CreateDirectory(p.Folder);
                o = new Open { Stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete) };
                open[path] = o;
            }
            o.Stream.Write(bytes, 0, count);
            o.Stream.Flush();
            o.Used = now;
        }
    }
#endif
}
