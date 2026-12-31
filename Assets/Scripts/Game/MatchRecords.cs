using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R736 (user 11-21, the lobby's 전적 tab): this player's record of online matches, kept on this PC, one book for each
    // Steam account (NetworkRuntime sets Owner). The rules and the text are Core's (RecordBook, RecordBuild, RecordText).
    //
    // How a match gets in: the match's network link arms it once the match has started with this player seated in it
    // (never a spectator, never an offline scene), the mode writes its end (Finish: Pawn Rush when the race is decided,
    // Sword Fight on its result), and a link that goes away with the match still armed writes "나감" (Abandon). The mode
    // keeps Note up to date for that: the piece and the sides as they are now.
    //
    // R745 (user 11-21: a game killed from the task manager, or one that crashed, left no "나감" - only the link's
    // OnDestroy wrote it): the "나감" goes into the book, and onto the disk, the moment the match is armed (Hold), and
    // again shortly after the piece or the sides change (nothing is written on a clock: no save in the middle of play
    // that the match did not ask for); the match's end takes its place. So whatever stops the game mid-match leaves
    // the "나감" behind, and coming back into the same match and seeing its end still replaces it. While a match is
    // armed its held "나감" is not this player's result yet: the Steam side (SteamLeaderboards) uploads nothing then.
    // The link also says, when it arms, whether the match is a ranked one (RankRules.RankedMatch); the record carries
    // it.
    public static class MatchRecords
    {
        static readonly string KeyPrefix = SteamEdition.SavedKey("ChessFight.Records.");
        // The held "나감" of a match under way is written again this soon after the piece or the sides changed.
        const float HoldAfterNote = 2f;

        static string owner = "0";
        static RecordBook book;
        public static bool Previewing { get; private set; }
        static ulong armed;
        static string armedMode = "";
        static bool armedRanked;
        // R1052: the armed match is in a room a player made (no "나감" is held or left: only its end is written), and
        // which match of the room it is (the room opens again with the same id after each, R1048).
        static bool armedCustom;
        static int armedRound;
        // R1262 (왕관 길, CrownRules.IdlePresses): the presses of anything since this player came into it, and when that was.
        static int presses;
        static float armedAt;
        static bool written;
        static PieceKind notedPiece;
        static int notedOurs, notedTheirs;
        static MatchDetail log;
        static float holdAt;
        // R1108 (RankGuard): the ranked matches of each mode this PC started since its last upload, and whether the
        // saved book failed its seal (edited outside the game: nothing goes up to the 순위 boards then).
        static int pendingRush, pendingSword;
        // R1138 (R1): the ranked matches of each mode armed - new, or again after their "나감" - since the count now on its
        // way to Steam was taken (Sending): they are not in it.
        static int laterRush, laterSword;
        static bool tampered;
        const string SealSuffix = ".seal", PendingSuffix = ".pending";

        // R742: the armed match's detail, written by the modes as it goes (null when no match is armed). It goes into
        // the match's record (its end, or its "나감").
        public static MatchDetail Log => Armed ? log : null;

        // The book changed (a match was written, another account's book was loaded, Steam's count came back).
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            owner = "0";
            Previewing = false;
            book = null;
            armed = 0;
            armedMode = "";
            armedRanked = false;
            armedCustom = false;
            armedRound = presses = 0;
            armedAt = 0f;
            written = false;
            log = null;
            holdAt = 0f;
            sinceStart = double.NaN;
            pendingRush = pendingSword = 0;
            laterRush = laterSword = 0;
            tampered = false;
            Changed = null;
        }

        // Whose book: the Steam account (its id as text).
        public static string Owner
        {
            get => owner;
            set
            {
                string next = string.IsNullOrEmpty(value) ? "0" : value;
                if (next == owner) return;
                owner = next;
                Previewing = false;
                book = null;
                Changed?.Invoke();
            }
        }

        public static RecordBook Book => book ?? (book = Load());

        // Editor captures only (PawnRushEditor/LobbyTabsCapture): this book is shown instead of the saved one until the
        // owner changes. Nothing is saved.
        public static void Preview(RecordBook shown)
        {
            Previewing = true;
            book = shown ?? new RecordBook();
            Changed?.Invoke();
        }

        static RecordBook Load()
        {
            try
            {
                string text = PlayerPrefs.GetString(KeyPrefix + owner, "");
                string pending = PlayerPrefs.GetString(KeyPrefix + owner + PendingSuffix, "");
                string seal = PlayerPrefs.GetString(KeyPrefix + owner + SealSuffix, "");
                RankGuard.ReadPending(pending, out pendingRush, out pendingSword);
                tampered = false;
                var loaded = RecordBook.Decode(text);
                if (string.IsNullOrEmpty(seal))
                {
                    // R1108: a book from before the seal (or none yet) is taken as it is, once, with nothing still to go
                    // up, and sealed from here on.
                    // R1183: not taken as it is any more: whoever deleted the seal got two free wins a start. It waits,
                    // unsealed, for Steam's numbers (Settle).
                    pendingRush = pendingSword = 0;
                    tampered = !string.IsNullOrEmpty(text);
                }
                else if (!RankGuard.Sealed(owner, text, pending, seal))
                {
                    tampered = true;
                    Debug.LogWarning("[ChessFight] 전적 기록이 게임 밖에서 바뀌었어요 - 순위 판수를 Steam에 보관된 숫자로 되돌립니다 (R1108, R1183)");
                }
                return loaded;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return new RecordBook();
            }
        }

        static void Save()
        {
            string text = Book.Encode();
            PlayerPrefs.SetString(KeyPrefix + owner, text);
            // A book that failed its seal stays unsealed: playing on does not make an edited book good again.
            if (!tampered) WriteSeal(text);
            PlayerPrefs.Save();
        }

        static void WriteSeal(string text)
        {
            string pending = RankGuard.PendingText(pendingRush, pendingSword);
            PlayerPrefs.SetString(KeyPrefix + owner + PendingSuffix, pending);
            PlayerPrefs.SetString(KeyPrefix + owner + SealSuffix, RankGuard.Seal(owner, text, pending));
        }

        // R1108: the saved book does not match its seal (edited outside the game). The 순위 boards get nothing from it.
        public static bool Tampered { get { var _ = Book; return tampered; } }

        // R1108: the ranked matches of a mode this PC started since its last upload to Steam (RankGuard.Growth).
        public static int Pending(string mode)
        {
            var _ = Book;
            return mode == GameModes.SwordFight.Key ? pendingSword : mode == GameModes.KingRush.Key ? pendingRush : 0;
        }

        // R1138 (R1): the Steam side, as it takes this account's whole count to send it.
        // R1183: nor is the end of a match under way (its "나감" goes up while it is played, SteamLeaderboards.UploadHeld).
        public static void Sending()
        {
            laterRush = laterSword = 0;
            if (!ArmedRanked) return;
            if (armedMode == GameModes.SwordFight.Key) laterSword = 1;
            else if (armedMode == GameModes.KingRush.Key) laterRush = 1;
        }

        // R1108: the Steam side, once this account's whole count went up: nothing of it is still to go. R1138: the end of a
        // match armed while it was on its way is, whether written by now or not (its "나감" was in it, or it was not yet).
        public static void Sent()
        {
            var _ = Book;
            int rush = Math.Min(pendingRush, laterRush), sword = Math.Min(pendingSword, laterSword);
            if (rush == pendingRush && sword == pendingSword) return;
            pendingRush = rush;
            pendingSword = sword;
            // R1138: the book saved with its seal. The book in hand has moved on with the match under way (its log): a seal
            // over it without its text made a game stopped before the next save read its own book as edited outside the game,
            // and nothing of this player's went up any more.
            if (!tampered && !Previewing) Save();
        }

        static double Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        // A started online match (its room) this player plays in, of this mode; `ranked` whether it counts for the
        // 순위 boards (settled at its start, the same for a player who comes back). Called every frame by the links;
        // only a new match, or the same one again after its "나감" (the player came back), arms it anew. R745: arming
        // writes the match's "나감" at once (Hold), and the calls after it keep that up to date.
        // R1052: `custom` - a room a player made (SteamSession.PrivateRoom): nothing is held, only the end is written, apart
        // from random matchmaking's; `round` - which match of its room (SteamSession.RoomRound), so the room's next match
        // (R1048, the same id) is a match of its own.
        public static void Arm(ulong match, string mode, bool ranked = false, bool custom = false, int round = 0)
        {
            if (match == 0 || string.IsNullOrEmpty(mode)) return;
            if (!SteamEdition.Leaderboards) ranked = false;   // R1226: nothing to count it for
            // R1183: only a room a player made opens again (R1048), so in random matchmaking's the round is always 0. Its host
            // writes that number: one that counted it up during a match made every other PC write a ranked loss a number.
            if (!custom) round = 0;
            bool same = armed == match && armedMode == mode && armedRound == round;
            if (same && !written)
            {
                if (LegacyKeys.AnyDown()) presses++;
                if (!armedCustom && Time.realtimeSinceStartup >= holdAt) Hold();
                return;
            }
            // Armed again only after a "나감" (the player came back): not once the match's end is written. R1052: a room a
            // player made's match left has nothing written, so a player back in it is armed again too.
            if (same && written && HasEnd(match, mode, round)) return;
            // R1108: a ranked match this PC really starts may grow the book over Steam's count by one (RankGuard.Growth);
            // a player back in the same match after its "나감" counts it once.
            if (ranked && !custom && !same)
            {
                var _ = Book;
                if (mode == GameModes.SwordFight.Key) pendingSword++;
                else if (mode == GameModes.KingRush.Key) pendingRush++;
            }
            // R1138 (R1): its "나감" may have gone up meanwhile (Sent: nothing left to go). Its end still has to, in that one's
            // place, or a win after coming back was held for a forged one until this player lost a match.
            else if (ranked && !custom) KeepOnePending(mode);
            if (ranked && !custom && mode == GameModes.SwordFight.Key) laterSword++;
            else if (ranked && !custom && mode == GameModes.KingRush.Key) laterRush++;
            if (!same)
            {
                presses = 0;
                armedAt = Time.realtimeSinceStartup;
            }
            armed = match;
            armedMode = mode;
            armedRanked = ranked && !custom;
            armedCustom = custom;
            armedRound = round;
            sinceStart = double.NaN;
            written = false;
            notedPiece = PieceKind.Pawn;
            notedOurs = notedTheirs = 0;
            log = new MatchDetail();
            if (!custom) Hold();
        }

        // R1183: seconds since the armed match's shared start by Steam's clock (the links, every frame), for ResultCheck; NaN
        // while it is not known.
        static double sinceStart = double.NaN;
        // The first one read stands and this PC's own clock counts on from it: the room's owner can write the start again in
        // the middle of the match (then its "we won" of the fifth second passed, or everybody's honest end did not). One that
        // wrote it hours back from the very first is still believed.
        static double startedReal;
        public static void Running(double seconds)
        {
            double real = Time.realtimeSinceStartupAsDouble;
            if (!double.IsNaN(sinceStart)) sinceStart = real - startedReal;
            else if (!double.IsNaN(seconds) && seconds >= 0) { startedReal = real - seconds; sinceStart = seconds; }
        }

        static void KeepOnePending(string mode)
        {
            var _ = Book;
            if (mode == GameModes.SwordFight.Key) pendingSword = Math.Max(1, pendingSword);
            else if (mode == GameModes.KingRush.Key) pendingRush = Math.Max(1, pendingRush);
        }

        // R1262: sat through without playing (a player who came in only at its end is not judged).
        static bool Idle => presses < CrownRules.IdlePresses && Time.realtimeSinceStartup - armedAt >= CrownRules.IdleAfter;

        static bool HasEnd(ulong match, string mode, int round)
        {
            foreach (var r in Book.Recent)
                if (r.Match == match && r.Mode == mode && r.Round == round) return r.Result != RecordResult.Left;
            return false;
        }

        // A match is armed and not yet written: its "나감" is held in the book until its end (or the leaving) is.
        public static bool Armed => armed != 0 && !written;

        // The armed match counts for the 순위 boards.
        public static bool ArmedRanked => Armed && armedRanked;
        public static ulong ArmedMatch => Armed ? armed : 0;

        // The piece this player is now and the players a side, for a "나감".
        public static void Note(PieceKind piece, int ours, int theirs)
        {
            if (!Armed || (piece == notedPiece && ours == notedOurs && theirs == notedTheirs)) return;
            notedPiece = piece;
            notedOurs = ours;
            notedTheirs = theirs;
            // The held "나감" follows shortly (not at once: the sides fill up a player a frame as a match starts).
            holdAt = Mathf.Min(holdAt, Time.realtimeSinceStartup + HoldAfterNote);
        }

        static MatchRecord LeftNow()
        {
            var left = RecordBuild.Left(armedMode, notedPiece, notedOurs, notedTheirs, log);
            left.Match = armed;
            left.Ranked = armedRanked;
            left.Custom = armedCustom;   // R1052 (the book refuses a "나감" of these)
            left.Round = armedRound;
            left.When = Now;
            return left;
        }

        // R745: the armed match's "나감" as it stands now, into the book and onto the disk.
        static void Hold()
        {
            holdAt = float.PositiveInfinity;
            try
            {
                if (Book.Hold(LeftNow())) Save();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        // The armed match's end, as its mode saw it: it takes the held "나감"'s place. Nothing when no match of that
        // mode is armed.
        public static void Finish(MatchRecord record)
        {
            if (!Armed || record == null || record.Mode != armedMode) return;
            written = true;
            // R1183: an end the rules make impossible moves nobody's place (the held "나감" goes with it).
            if (armedRanked && !ResultCheck.Possible(record, sinceStart, out string why))
            {
                armedRanked = false;
                Debug.LogWarning("[ChessFight] 이 판은 순위에 세지 않음 (R1183 결과 확인): " + why);
            }
            record.Match = armed;
            record.Ranked = armedRanked;
            record.Custom = armedCustom;   // R1052
            record.Round = armedRound;
            record.When = Now;
            try
            {
                try { CourtCloset.Refresh(); } catch (Exception e) { Debug.LogException(e); }
                if (!Book.Add(record)) return;
                Save();
                try { CourtCloset.OnMatchSaved(record, Idle); } catch (Exception e) { Debug.LogException(e); }
                Debug.Log(LogLine(record));
                Changed?.Invoke();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        // The armed match is going away before its end: this player left it ("나감", a loss). The held "나감" stays,
        // with the piece and the sides as they were last.
        // Player.log's line for a record. R983 (the 12-01 build test: "전적 기록: 폰 러쉬 탈주 ·  · 순위 판"): a match left
        // has no headline (RecordText.Headline), so no empty part between two dots.
        static string LogLine(MatchRecord r)
        {
            string head = RecordText.Headline(r);
            return $"[ChessFight] 전적 기록: {RecordText.ModeName(r.Mode)} {RecordText.Badge(r.Result)}" +
                   (string.IsNullOrEmpty(head) ? "" : " · " + head) + (r.Ranked ? " · 순위 판" : "") + (r.Custom ? " · 방 생성 판" : "");
        }

        public static void Abandon()
        {
            if (!Armed) return;
            written = true;
            // R1052: a room a player made's match left before its end leaves nothing (no "탈주").
            if (armedCustom)
            {
                Debug.Log($"[ChessFight] 전적: 방 생성 판 {RecordText.ModeName(armedMode)}을(를) 끝나기 전에 나감 - 기록하지 않음");
                return;
            }
            try
            {
                var left = LeftNow();
                // Nothing to write for a match whose end the book already has (seen before the game was started again).
                if (Book.Hold(left))
                {
                    Save();
                    Debug.Log(LogLine(left));
                }
                // The held "나감" is this player's result from here on: the Steam side may send it.
                Changed?.Invoke();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        // R1183: Steam has answered with its count of this account (null: it keeps none). A book edited outside the game or
        // without its seal takes Steam's ranked numbers and is sealed again: an edit wins nothing, and an honest book that lost
        // its seal goes up again from the next match. The same for a book counted for other boards (`boards`: the App ID and the
        // progress board's name): on new, empty ones its old matches would be held for forged ones for good (RankGuard.Growth).
        const string BoardsSuffix = ".boards", FirstBoards = "480/" + RankRules.ProgressBoard;
        public static void Settle(RankProgress kept, string boards)
        {
            if (Armed || Previewing || string.IsNullOrEmpty(boards)) return;
            try
            {
                var b = Book;
                bool moved = PlayerPrefs.GetString(KeyPrefix + owner + BoardsSuffix, FirstBoards) != boards;
                if (!tampered && !moved) return;
                RankProgress.Settle(b, kept);
                pendingRush = pendingSword = laterRush = laterSword = 0;
                tampered = false;
                PlayerPrefs.SetString(KeyPrefix + owner + BoardsSuffix, boards);
                Save();
                Debug.Log("[ChessFight] 순위 판수를 Steam에 보관된 숫자에 맞춤 (R1183): " + (moved ? "새 순위표" : "전적 기록의 봉인이 맞지 않음"));
                Changed?.Invoke();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        // R745: this account's count as Steam kept it (the progress board, RankProgress) into the book, mode by mode
        // where Steam kept more matches - a new PC, a reinstall. Never while a match is armed (its held "나감" is in
        // the book and not on Steam). Returns whether the book changed.
        public static bool Restore(RankProgress kept)
        {
            if (kept == null || Armed) return false;
            try
            {
                int before = Book.All.Games;
                if (!kept.RestoreInto(Book)) return false;
                Save();
                Debug.Log($"[ChessFight] 전적 판수 되살림: Steam에 보관된 {kept.Games}판 (이 PC {before}판 → {Book.All.Games}판)");
                Changed?.Invoke();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return false;
            }
        }
    }
}
