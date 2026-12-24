#if !CHESSFIGHT_STORE
using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ChessFight.Network
{
    /// <summary>
    /// R1116 (2026-12-18, the AI-learning record request of 12-15): the pure part of the Pawn Rush play record
    /// (RagdollLabSteam/PawnRushPlayRecord.cs, Docs/Network/PLAY_RECORDS.md) - the match key every file of one match shares,
    /// the files' names, the anonymous player key and the numbers' text. No Unity, no Steam.
    /// </summary>
    public static class PlayRecordFiles
    {
        /// <summary>The record format (the bot build's RECORD_FORMAT.md, version 1: the same line names and fields).</summary>
        public const int Version = 1;
        /// <summary>The version of the record notice a player agreed to (the settings page's text). Raise it when that text
        /// changes; every file's header carries it.</summary>
        public const int NoticeVersion = 1;
        /// <summary>The folder under the game's data folder (persistentDataPath) the records go in.</summary>
        public const string FolderName = "PlayRecords";
        /// <summary>The finished records the log sharing offers (gzipped at the match's end).</summary>
        public const string SharedPattern = "pr_*.jsonl.gz";
        /// <summary>The member data a player who turned recording off sets to "0" in the match room: the host then writes
        /// nothing of that seat but its seat line.</summary>
        public const string OptOutKey = "cfrec";

        /// <summary>R1125 (2026-12-20, the user: "소드 파이트도 기록 남게 만들어"): the Sword Fight play record
        /// (RagdollLabSteam/SwordFightPlayRecord.cs) - its own files beside Pawn Rush's ("sf_", so a Pawn Rush reader that
        /// takes pr_*.jsonl never meets a fight), the same folder, the same sharing, the same notice and switch.</summary>
        public const string RushPrefix = "pr", SwordPrefix = "sf";
        /// <summary>The finished Sword Fight records the log sharing offers.</summary>
        public const string SwordSharedPattern = "sf_*.jsonl.gz";
        /// <summary>The Sword Fight record's format (its own lines and columns: PLAY_RECORDS.md "소드 파이트").</summary>
        public const int SwordVersion = 1;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>The Steam room's short hash, as the [PRLOG] start line's match= (FNV-1a over the lobby id's eight bytes,
        /// eight hex digits): every PC of one match gets the same value, and no Steam id is written. "0" offline.</summary>
        public static string LobbyHash(ulong lobby)
        {
            if (lobby == 0UL) return "0";
            uint h = 2166136261u;
            unchecked
            {
                for (int i = 0; i < 8; i++)
                {
                    h ^= (uint)(lobby >> (8 * i)) & 0xFFu;
                    h *= 16777619u;
                }
            }
            return h.ToString("x8", Inv);
        }

        /// <summary>The match key: the room's hash and the room's match number (SteamSession.RoomRound - a room made by hand
        /// plays its next match in the same Steam room, R1048), "a1b2c3d4-2"; offline "off" and this run's match number.</summary>
        public static string MatchKey(ulong lobby, int roomRound, int offlineNumber) =>
            lobby == 0UL ? "off" + Math.Max(0, offlineNumber).ToString(Inv)
                         : LobbyHash(lobby) + "-" + Math.Max(0, roomRound).ToString(Inv);

        /// <summary>A record file's name: "pr_&lt;session&gt;_&lt;match key&gt;_&lt;kind&gt;[_&lt;part&gt;].jsonl". kind = "host" (every
        /// player's motion and input, written by the PC that simulates the pawns: the host, or offline this PC) or "pc" (a
        /// client's own camera and keys). part &gt; 0 when this PC wrote this match in pieces (a host change back and forth).
        /// The names fit the log sharing's keys (PlayLogFiles.ValidKey) and the bot side's reader (pr_*.jsonl).</summary>
        public static string FileName(string session, string matchKey, string kind, int part) =>
            FileName(RushPrefix, session, matchKey, kind, part);

        /// <summary>R1125: a record file's name with its game's prefix (<see cref="RushPrefix"/> "pr", <see cref="SwordPrefix"/> "sf").</summary>
        public static string FileName(string prefix, string session, string matchKey, string kind, int part)
        {
            string name = Plain(prefix) + "_" + Plain(session) + "_" + Plain(matchKey) + "_" + Plain(kind);
            if (part > 0) name += "_" + part.ToString(Inv);
            return name + ".jsonl";
        }

        /// <summary>R1125: a seat as the records name it - "W1".."W6" white, "B1".."B6" black (team 0 = white; slot from 0,
        /// a fighter's place in its own team), as the play records and the bot build do.</summary>
        public static string SeatCode(int team, int slot) =>
            (team == 0 ? "W" : "B") + (Math.Max(0, slot) + 1).ToString(Inv);

        /// <summary>The anonymous player key (pk): HMAC-SHA256 of the Steam id under the test build's secret, the first 12
        /// hex digits. The same person gets the same key in every match of the same build line, nobody can turn it back into
        /// the id without the secret; "-" with no id or no secret.</summary>
        public static string PlayerKey(byte[] secret, ulong steamId)
        {
            if (secret == null || secret.Length == 0 || steamId == 0UL) return "-";
            using (var mac = new HMACSHA256(secret))
            {
                byte[] hash = mac.ComputeHash(Encoding.ASCII.GetBytes(steamId.ToString(Inv)));
                var b = new StringBuilder(12);
                for (int i = 0; i < 6; i++) b.Append(hash[i].ToString("x2", Inv));
                return b.ToString();
            }
        }

        /// <summary>A number as the record writes it: invariant culture, at most <paramref name="decimals"/> places, no
        /// trailing zeros, "null" for NaN or infinity (JSON has neither).</summary>
        public static string Num(double v, int decimals = 2)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "null";
            double r = Math.Round(v, Math.Max(0, Math.Min(6, decimals)), MidpointRounding.AwayFromZero);
            if (r == 0d) return "0";   // (no "-0")
            return r.ToString("0.######", Inv);
        }

        /// <summary>A JSON string literal (quotes, backslashes and control characters escaped); "null" for null.</summary>
        public static string Quote(string s)
        {
            if (s == null) return "null";
            var b = new StringBuilder(s.Length + 2);
            b.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (c < 32) b.Append("\\u").Append(((int)c).ToString("x4", Inv));
                        else b.Append(c);
                        break;
                }
            }
            return b.Append('"').ToString();
        }

        // Letters, digits and '-' only (the session and the key already are; anything else becomes '-').
        static string Plain(string s)
        {
            if (string.IsNullOrEmpty(s)) return "x";
            var b = new StringBuilder(s.Length);
            foreach (char c in s) b.Append(c < 128 && (char.IsLetterOrDigit(c) || c == '-') ? c : '-');
            return b.ToString();
        }
    }
}
#endif
