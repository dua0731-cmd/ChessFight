using System;
using System.Globalization;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The pads' side of PawnRushPromoFun (12-05 fun test, builder 3): a team's size, what it has taken and holds, read
    // from the finish's runner list (CrownFinish.Runners: everyone in the match now, bots too) and the pads. Every PC
    // reads the same list (the host decides; a client only draws the count and dims the cards with it).
    //
    // Leaving and joining: the quota follows the team's runners now. A runner who leaves takes its piece out of the
    // count (its pad may open again); one who comes back comes back as the piece it was and counts again. A piece given
    // is never taken back, so a team that shrinks below what it holds just finds its pads shut.
    public static class PawnRushPromoTeam
    {
        /// <summary>The count's moments for a log, in PawnRushPlayLog.External's shape (ev, who, target, "key=value" words):
        /// promo_count (a promotion with the count on), promo_pad (a pad opened or shut by the count), promo_dupe_refused
        /// (a held piece asked for). Raised where it is decided (offline that PC, online the host). Nothing in the game
        /// listens; the play log may join it with one line (PawnRushPromoTeam.Logged += PawnRushPlayLog.External).</summary>
        public static event Action<string, GameObject, GameObject, string> Logged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Logged = null;

        static CrownFinish Finish => CrownFinish.Current;

        /// <summary>The count plays on this pad: the room's choice is one, and there is a runner list to count.</summary>
        public static bool Counts(StationPromotion pad) =>
            pad != null && pad.Station != null && PawnRushPromoFun.Counting && Finish != null && TeamSize(pad.Station.Team) > 0;

        static bool Alive(ICharacterDriver driver) => driver != null && !(driver is UnityEngine.Object o && o == null);

        /// <summary>The team's runners in the match now, bots too.</summary>
        public static int TeamSize(int team)
        {
            var finish = Finish;
            if (finish == null) return 0;
            int n = 0;
            foreach (var r in finish.Runners) if (r != null && r.Team == team && Alive(r.Driver)) n++;
            return n;
        }

        static PieceKind PieceOf(ICharacterDriver driver) => driver is IPromotable p ? p.Piece : PieceKind.Pawn;

        /// <summary>The pieces the team's runners hold (PawnRushPromoFun.Bit's mask) and how many of them are promoted.</summary>
        public static int Held(int team, out int promoted)
        {
            promoted = 0;
            int mask = 0;
            var finish = Finish;
            if (finish == null) return 0;
            foreach (var r in finish.Runners)
            {
                if (r == null || r.Team != team || !Alive(r.Driver)) continue;
                var piece = PieceOf(r.Driver);
                if (!PawnRushPromotion.Gives(piece)) continue;
                promoted++;
                mask |= PawnRushPromoFun.Bit(piece);
            }
            return mask;
        }

        /// <summary>Promoted runners and pawns choosing on a pad now (each will be one).</summary>
        public static int Taken(int team)
        {
            Held(team, out int taken);
            foreach (var pad in StationPromotion.All)
                if (pad != null && pad.Station != null && pad.Station.Team == team && Alive(pad.Choosing)) taken++;
            return taken;
        }

        /// <summary>How many rooms the team's pads are in (two at least: the first room's share is half).</summary>
        public static int Rooms(int team)
        {
            int rooms = 2;
            foreach (var pad in StationPromotion.All)
                if (pad != null && pad.Station != null && pad.Station.Team == team) rooms = Mathf.Max(rooms, pad.Station.Plaza);
            return rooms;
        }

        public static int Quota(int team) => PawnRushPromoFun.Quota(PawnRushPromoFun.CountChoice, TeamSize(team));

        /// <summary>What the team may hold once this pad's room is done.</summary>
        public static int Cap(StationPromotion pad)
        {
            int team = pad.Station.Team;
            return PawnRushPromoFun.RoomCap(Quota(team), pad.Station.Plaza, Rooms(team));
        }

        /// <summary>The next pawn of the pad's team may promote here.</summary>
        public static bool HasShare(StationPromotion pad) => Taken(pad.Station.Team) < Cap(pad);

        /// <summary>Promotions left on this pad's room share (0 when it is used up).</summary>
        public static int Left(StationPromotion pad) => Mathf.Max(0, Cap(pad) - Taken(pad.Station.Team));

        /// <summary>The card may be picked by the pad's chooser (no duplicates: a piece the team holds is not, until it holds
        /// all four).</summary>
        public static bool Offered(StationPromotion pad, PieceKind piece)
        {
            if (!PawnRushPromotion.Gives(piece)) return false;
            if (!PawnRushPromoFun.NoDuplicates || pad == null || pad.Station == null || Finish == null) return true;
            return PawnRushPromoFun.Allowed(Held(pad.Station.Team, out _), piece);
        }

        /// <summary>The name of the team's runner who holds the piece; "" when nobody does.</summary>
        public static string Holder(int team, PieceKind piece)
        {
            var finish = Finish;
            if (finish == null) return "";
            foreach (var r in finish.Runners)
                if (r != null && r.Team == team && Alive(r.Driver) && PieceOf(r.Driver) == piece) return r.Name ?? "";
            return "";
        }

        /// <summary>The piece of a chooser who did not choose in time: as before (any of the four), or one it may have.</summary>
        public static PieceKind RandomPiece(StationPromotion pad)
        {
            var pieces = PawnRushPromotion.Pieces;
            if (!PawnRushPromoFun.NoDuplicates || pad == null || pad.Station == null || Finish == null)
                return pieces[UnityEngine.Random.Range(0, pieces.Length)];
            int held = Held(pad.Station.Team, out _), n = 0;
            foreach (var p in pieces) if (PawnRushPromoFun.Allowed(held, p)) n++;
            if (n == 0) return pieces[UnityEngine.Random.Range(0, pieces.Length)];
            int pick = UnityEngine.Random.Range(0, n);
            foreach (var p in pieces)
                if (PawnRushPromoFun.Allowed(held, p) && pick-- == 0) return p;
            return pieces[0];
        }

        // ------------------------------------------------------------------ the log

        static GameObject Body(ICharacterDriver driver) => Alive(driver) && driver is Component c ? c.gameObject : null;

        static string Words(StationPromotion pad)
        {
            int team = pad.Station.Team;
            return string.Format(CultureInfo.InvariantCulture, "room={0} size={1} quota={2} cap={3} taken={4} left={5}",
                                 pad.Station.Plaza, TeamSize(team), Quota(team), Cap(pad), Taken(team), Left(pad));
        }

        static void Raise(string ev, GameObject who, string kv)
        {
            var hook = Logged;
            if (hook == null) return;
            try { hook(ev, who, null, kv); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>A promotion (the host's, or offline): the count after it.</summary>
        public static void NotePromoted(StationPromotion pad, ICharacterDriver who, PieceKind kind)
        {
            if (!Counts(pad) && !PawnRushPromoFun.NoDuplicates) return;
            string words = (Counts(pad) ? Words(pad) : "count=off") + " piece=" + kind + " dupes=" + (PawnRushPromoFun.NoDuplicates ? "first4" : "any");
            Debug.Log($"[PawnRush] 승격 수: {Teams.Name(pad.Station.Team)}팀 {ChessPieces.Name(kind)} · {words}");
            Raise("promo_count", Body(who), words);
        }

        /// <summary>A pad opened or shut by the count.</summary>
        public static void NotePad(StationPromotion pad, bool shut)
        {
            string words = Words(pad) + " shut=" + (shut ? "1" : "0");
            Debug.Log($"[PawnRush] 승격 발판 {(shut ? "닫힘" : "열림")}: 광장 {pad.Station.Plaza} {Teams.Name(pad.Station.Team)}팀 · {words}");
            Raise("promo_pad", null, words);
        }

        /// <summary>A held piece was asked for (no duplicates): the cards stay up.</summary>
        public static void NoteRefused(StationPromotion pad, ICharacterDriver who, PieceKind kind)
        {
            int held = Held(pad.Station.Team, out _);
            string words = string.Format(CultureInfo.InvariantCulture, "room={0} piece={1} held={2}", pad.Station.Plaza, kind, held);
            Debug.Log($"[PawnRush] 승격: {ChessPieces.Name(kind)}은(는) 팀에 이미 있어요 (거절) · {words}");
            Raise("promo_dupe_refused", Body(who), words);
        }
    }
}
