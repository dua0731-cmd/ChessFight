using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2027-01-01 (R1229; the user: "처치 로그 넣어줘 false에서만 작동 되게 테스트용 빌드에서만"): every fall of a Sword Fight match in
    /// Player.log - who fell, by whom and by what (the sword, which skill, the ultimate, nobody) - and the whole match's
    /// counts by means and by piece at its end. Player.log is what the team sends after a test; the records that had the means
    /// (sf_*.jsonl.gz) were in none of its bundles. Every PC writes its own, from the same feed the fall log on the screen shows.
    /// <para>Only while <see cref="TestSwitch.Logs"/>, that is while SteamEdition.ThisBranch is false: the Steam submission
    /// writes nothing, a development build of it neither. Seats, never names.</para>
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        const string KillTag = "[소드 파이트 처치] ";

        sealed class KillRow
        {
            public string Seat, Piece;
            public int Falls, Alone;
            public readonly int[] By = new int[KillMeans.Length];
        }

        static readonly string[] KillMeans = { "칼", "F 스킬", "가장자리 스킬", "셋째 스킬", "궁극기", "그 밖" };
        readonly Dictionary<ulong, KillRow> killRows = new Dictionary<ulong, KillRow>();
        readonly int[] killTotals = new int[KillMeans.Length];
        int killFalls, killAlone, killMissed, killSeq;

        static int KillMean(SwordCause cause)
        {
            switch (cause)
            {
                case SwordCause.Sword: return 0;
                case SwordCause.Skill: return 1;
                case SwordCause.Edge: case SwordCause.Collapse: return 2;
                case SwordCause.Third: return 3;
                case SwordCause.Ultimate: return 4;
                default: return 5;
            }
        }

        /// <summary>A new line of the feed (StepFeed), once.</summary>
        void KillLog(SwordFeed e)
        {
            if (!TestSwitch.Logs) return;
            try
            {
                // (the feed keeps its last lines only: a PC that came in late, or stood still a while, says how many it never saw)
                if (e.Seq > killSeq + 1) killMissed += e.Seq - killSeq - 1;
                killSeq = e.Seq;
                killFalls++;
                var victim = KillRowOf(e.Victim, e.VictimTeam);
                victim.Falls++;
                string how;
                if (e.Credit == 0) { killAlone++; victim.Alone++; how = "스스로 떨어짐"; }
                else
                {
                    var by = KillRowOf(e.Credit, 1 - e.VictimTeam);
                    int mean = KillMean(e.Cause);
                    killTotals[mean]++;
                    by.By[mean]++;
                    string name = CauseName(e);
                    how = "← " + by.Seat + " " + ChessPieces.Name((PieceKind)e.CausePiece) + " · " + KillMeans[mean]
                        + (name.Length > 0 && name != KillMeans[mean] ? " (" + name + ")" : "");
                }
                double at = Math.Max(0, view.Clock);
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, this, "{0}", string.Format(CultureInfo.InvariantCulture,
                    "{0}{1}:{2:00} · {3} {4} {5} · {6} : {7}", KillTag, (int)(at / 60), (int)(at % 60), victim.Seat, victim.Piece, how, view.White, view.Black));
            }
            catch (Exception x) { Debug.Log(KillTag + "기록 실패: " + x.Message); }
        }

        KillRow KillRowOf(ulong id, int team)
        {
            if (!killRows.TryGetValue(id, out var row)) killRows[id] = row = new KillRow { Seat = IsWhite(team) ? "백?" : "흑?", Piece = "" };
            if (game != null && game.Fighters.TryGetValue(id, out var f) && f != null && f.Pawn != null)
            {
                row.Seat = (IsWhite(f.Pawn.Team) ? "백" : "흑") + (f.Slot + 1) + (f.Bot ? "(봇)" : "");
                row.Piece = ChessPieces.Name(f.Pawn.Piece);
            }
            return row;
        }

        /// <summary>The match's counts: at its result, or as the scene goes before one.</summary>
        void KillSum(string how)
        {
            if (!TestSwitch.Logs) return;
            try
            {
                if (killFalls == 0) return;
                // (those who neither felled nor fell are in the table too)
                int white = 0, black = 0;
                if (game != null)
                    foreach (var f in game.Fighters)
                        if (f.Value != null && f.Value.Pawn != null)
                        {
                            KillRowOf(f.Key, f.Value.Pawn.Team);
                            if (IsWhite(f.Value.Pawn.Team)) white++; else black++;
                        }
                int credited = killFalls - killAlone;
                var t = new StringBuilder(KillTag).Append("정리 · ").Append(how);
                if (white + black > 0) t.Append(" · ").Append(white).Append(" 대 ").Append(black);
                t.Append(" · 판 ").Append(settings.Variant).Append(" · ").Append(view.White).Append(" : ").Append(view.Black)
                 .Append(" · 떨어짐 ").Append(killFalls).Append(" (처치 ").Append(credited).Append(" · 스스로 ").Append(killAlone).Append(')');
                if (killMissed > 0) t.Append(" · 이 PC가 못 본 ").Append(killMissed);
                t.Append("\n  처치:");
                for (int i = 0; i < KillMeans.Length; i++)
                    if (i < KillMeans.Length - 1 || killTotals[i] > 0)
                        t.Append(i == 0 ? " " : " · ").Append(KillMeans[i]).Append(' ').Append(killTotals[i]).Append(" (")
                         .Append(credited > 0 ? Mathf.RoundToInt(100f * killTotals[i] / credited) : 0).Append("%)");
                var rows = new List<KillRow>(killRows.Values);
                rows.Sort((a, b) => string.CompareOrdinal(a.Seat, b.Seat));
                foreach (var r in rows)
                {
                    int all = 0;
                    foreach (int n in r.By) all += n;
                    t.Append("\n  ").Append(r.Seat).Append(' ').Append(r.Piece).Append(": 처치 ").Append(all).Append(" · 떨어짐 ").Append(r.Falls)
                     .Append(" (스스로 ").Append(r.Alone).Append(") |");
                    for (int i = 0; i < KillMeans.Length; i++)
                        if (r.By[i] > 0) t.Append(' ').Append(KillMeans[i]).Append(' ').Append(r.By[i]);
                }
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, this, "{0}", t.ToString());
            }
            catch (Exception x) { Debug.Log(KillTag + "정리 실패: " + x.Message); }
            KillClear();
        }

        void KillClear()
        {
            killRows.Clear();
            Array.Clear(killTotals, 0, killTotals.Length);
            killFalls = killAlone = killMissed = killSeq = 0;
        }
    }
}
