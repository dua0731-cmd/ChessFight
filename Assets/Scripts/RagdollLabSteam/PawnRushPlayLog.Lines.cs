#if !CHESSFIGHT_STORE
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.RagdollLab.Net
{
    // The play log's records, its measure of the course, the emotes, and the lines it writes (PawnRushPlayLog.cs).
    public sealed partial class PawnRushPlayLog
    {
        // ------------------------------------------------------------------ records

        sealed class CastRec
        {
            public int Serial, Skill, Slot, Hits;
            public float T;
        }

        sealed class SkillRec
        {
            public int Id, Slot = -1, Casts, CastsHit, Hits, Downs, CcN, Kills, NoCd, HitDistN, AheadHits;
            public float CcSec, ReadySum, ReadyMax, HitDist;
        }

        sealed class Sum
        {
            public int Casts, CastsHit, Hits, HitsTaken, NoCd, Fails, CcGivenN, CcTakenN, Downs, DownsGiven, Falls, FallsTouched,
                       Kills, Emotes, EmotesFull, Grabs, Throws, Escapes, Grabbed, Clashes, Dives, Tackles, Promotes;
            public float CcGiven, CcTaken, EmoteSec;
            public readonly int[] DownsBy = new int[DownNames.Length];
            public readonly int[] FallsBy = new int[FallNames.Length];

            public void Clear()
            {
                Casts = CastsHit = Hits = HitsTaken = NoCd = Fails = CcGivenN = CcTakenN = Downs = DownsGiven = Falls = FallsTouched = 0;
                Kills = Emotes = EmotesFull = Grabs = Throws = Escapes = Grabbed = Clashes = Dives = Tackles = Promotes = 0;
                CcGiven = CcTaken = EmoteSec = 0f;
                System.Array.Clear(DownsBy, 0, DownsBy.Length);
                System.Array.Clear(FallsBy, 0, FallsBy.Length);
            }
        }

        sealed class Rec
        {
            public RagdollPawn Pawn;
            public RagdollDriver Driver;
            public int Id, Team, Seen;
            public string Seat;   // W1..B6 (SeatOf): null until it is known, then never changed in the match
            public PieceKind Piece;
            public bool Live, EverLive, Gone;
            public int Bot = -1, Self, Host;
            // the pawn's counters and state as last read
            public int Knockdowns, Tackles, TackleRise, Clashes, Active = -1, WasActive = -1;
            public bool Diving, FeelPress;
            public Vector3 Hips;
            public readonly int[] Slot = new int[Slots];
            public readonly bool[] Locked = new bool[Slots];
            public readonly float[] Cd = new float[Slots], ReadyAt = new float[Slots];
            public readonly CastRec[] Last = new CastRec[Slots];
            public CastRec Latest;
            // along the course (Place)
            public int Section = -1, Rank;
            public float Through, P, M;
            public bool Placed;
            // who did what to it, and when
            public Rec TouchBy, HitBy, ThrownBy, CcBy, Holding, Holder;
            public string TouchHow, HitCause;
            public int TouchSkill, HitSkill, CcSkill, HeldEscapes;
            public float TouchT, HitT, ThrownT, HurtT, CastT, ObstacleT, LastFallT, DownedEnemyT, CcStart, HoldStart, FallT, FallM;
            public Cc4 Cc;
            public bool Throwing, FallOpen, Carried;   // Carried: taken over from the old host this step (Refresh, Grab)
            // 12-05 fun test: its run of hits on one enemy (rep=), an enemy's body contact (the fall's src=brawl), how far
            // the last enemy that touched it was (the fall's dist=), and what one enemy's doing is costing it (LossOpen)
            public Rec RepOn, LossBy;
            public int Rep, LossSkill, LossHits;
            public float RepT, BrawlT, TouchDist, LossT, LossM, LossFreeT;
            public string LossHow;
            public bool LossFell;
            // an emote under way
            public bool Emoting, EmoteLoop;
            public float EmoteStart, EmoteLen;
            public int EmoteNo;
            public PieceKind EmotePiece;
            public string EmoteLabel;
            public MonoBehaviour Show;
            // totals
            public readonly Sum S = new Sum();
            public readonly Dictionary<int, SkillRec> Skills = new Dictionary<int, SkillRec>();
            public readonly StringBuilder Pieces = new StringBuilder();
        }

        SkillRec Skill(Rec r, int id, int slot)
        {
            if (!r.Skills.TryGetValue(id, out var s)) r.Skills[id] = s = new SkillRec { Id = id };
            if (slot >= 0) s.Slot = slot;
            return s;
        }

        // ------------------------------------------------------------------ one step's contacts: a "hit" line each

        // Everything one piece's skills did to another in one step (a push, a hindrance, a rope) is one hit.
        sealed class Contact
        {
            public Rec By, To;
            public CastRec Cast;
            public string Src, Cause, Result, Fx;
            public Cc4 Cc;
            public float CcSec;
        }

        readonly List<Contact> contacts = new List<Contact>();
        int contactCount;

        Contact ContactOf(Rec by, Rec to, string cause)
        {
            for (int i = 0; i < contactCount; i++)
                if (contacts[i].By == by && contacts[i].To == to)
                {
                    var known = contacts[i];
                    if (cause != null && known.Src != "run" && known.Src != "cause")
                    {
                        known.Cast = Attribute(by, cause, out string src);
                        known.Src = src;
                    }
                    return known;
                }
            if (contactCount == contacts.Count) contacts.Add(new Contact());
            var c = contacts[contactCount++];
            c.By = by;
            c.To = to;
            c.Cast = Attribute(by, cause, out c.Src);
            c.Cause = c.Result = c.Fx = null;
            c.Cc = Cc4.None;
            c.CcSec = 0f;
            return c;
        }

        void FlushContacts()
        {
            for (int i = 0; i < contactCount; i++)
            {
                var c = contacts[i];
                Rec a = c.By, b = c.To;
                int id = c.Cast != null ? c.Cast.Skill : 0;
                bool ally = !Teams.AreEnemies(a.Team, b.Team);
                a.S.Hits++;
                b.S.HitsTaken++;
                var s = Skill(a, id, -1);
                s.Hits++;
                if (c.Cast != null)
                {
                    if (c.Cast.Hits == 0)
                    {
                        a.S.CastsHit++;
                        s.CastsHit++;
                    }
                    c.Cast.Hits++;
                }
                float dist = a.Pawn != null && b.Pawn != null ? Vector3.Distance(a.Pawn.Hips.position, b.Pawn.Hips.position) : 0f;
                s.HitDist += dist;
                s.HitDistN++;
                bool ahead = a.Placed && b.Placed && b.P > a.P;
                if (ahead && !ally) s.AheadHits++;
                var line = Line("hit", a, b).Append(" skill=").Append(id).Append(" name=").Append(SkillName(id))
                    .Append(" slot=").Append(SlotKey(c.Cast != null ? c.Cast.Slot : -1)).Append(" src=").Append(c.Src);
                if (c.Cast != null) line.Append(" n=").Append(c.Cast.Serial);
                if (c.Cause != null) line.Append(" cause=").Append(Clean(c.Cause));
                if (c.Result != null) line.Append(" result=").Append(Clean(c.Result));
                if (c.Cc != Cc4.None) line.Append(" cc=").Append(CcKey(c.Cc)).Append(" ccSec=").Append(F1(c.CcSec));
                if (c.Fx != null) line.Append(" fx=").Append(c.Fx);
                line.Append(" dist=").Append(F1(dist)).Append(" ahead=").Append(ahead ? 1 : 0).Append(" tRank=").Append(b.Rank);
                // 12-05 fun test: rank = b's place in the whole race (both teams; 0: no place yet; tRank is its team's),
                // rep = how many hits in a row a has put on b (each within RepWindow of the last; an enemy only)
                line.Append(" rank=").Append(RaceRank(b));
                if (!ally)
                {
                    if (a.RepOn == b && now - a.RepT <= RepWindow) a.Rep++;
                    else
                    {
                        a.RepOn = b;
                        a.Rep = 1;
                    }
                    a.RepT = now;
                    line.Append(" rep=").Append(a.Rep);
                }
                if (ally) line.Append(" ally=1");
                Emit();
                if (!ally) LossOpen(b, a, "skill", id);   // (after Emit: a "next" closing writes its own line)
            }
            contactCount = 0;
        }

        // ------------------------------------------------------------------ along the course

        // A section's measure, kept from the round's build (as PawnRushStandingsHud: ProgressPath.World allocates).
        sealed class Seg
        {
            public PawnRushSection Section;
            public MiniGameSection Mini;
            public string Name;
            public readonly List<Vector3>[] Path = new List<Vector3>[2];
            public readonly float[] Len = new float[2], Cum = new float[2], TeamProgress = new float[2];
        }

        readonly List<Seg> segs = new List<Seg>();
        int segCount;

        void BuildSegments(PawnRushRound round)
        {
            var built = round.Sections;
            segCount = 0;
            for (int i = 0; i < built.Count; i++)
            {
                if (segs.Count <= i) segs.Add(new Seg());
                var g = segs[i];
                var section = built[i];
                g.Section = section;
                g.Mini = section != null ? section.GetComponent<MiniGameSection>() : null;
                g.Name = section != null ? Clean(section.DisplayName) : "-";
                var path = section != null ? section.GetComponentInChildren<ProgressPath>(true) : null;
                for (int team = 0; team < 2; team++)
                {
                    g.Path[team] = path != null && path.Count >= 2 ? path.World(team) : null;
                    g.Len[team] = g.Path[team] != null ? ProgressPath.Length(g.Path[team])
                        : section != null ? Vector3.Distance(section.EntryWorld.position, section.ExitWorld.position) : 0f;
                    g.Cum[team] = i == 0 ? 0f : segs[i - 1].Cum[team] + segs[i - 1].Len[team];
                    g.TeamProgress[team] = 0f;
                }
                segCount = i + 1;
            }
        }

        bool SegmentsCurrent(PawnRushRound round)
        {
            var built = round.Sections;
            if (built.Count != segCount) return false;
            for (int i = 0; i < segCount; i++)
                if (segs[i].Section != built[i]) return false;
            return true;
        }

        // Where r is along the course: its section's number and how far through it (0..1; a mini-game: its team's
        // progress there), P = section + through, and M = metres from the course's start (the sections' paths added up;
        // a mini-game counts its entry-to-exit distance - a rough measure).
        void Place(Rec r, Vector3 at)
        {
            var round = openRound;
            if (round == null) return;
            var section = round.SectionAt(at, out _);
            int index = -1;
            if (section != null)
                for (int i = 0; i < segCount; i++)
                    if (segs[i].Section == section) { index = i; break; }
            int team = r.Team == Teams.Black ? 1 : 0;
            if (index < 0)
            {
                // between two sections: past the end of the one it was in (or still before the first)
                if (!r.Placed || !round.InCorridor(at)) return;
                r.Through = r.Through > .5f ? 1f : 0f;
            }
            else
            {
                var s = segs[index];
                r.Section = index;
                r.Placed = true;
                if (s.Mini != null) r.Through = s.TeamProgress[team];
                else if (s.Path[team] != null && s.Len[team] > .5f) r.Through = Mathf.Clamp01(ProgressPath.Along(s.Path[team], at, out _) / s.Len[team]);
                else
                {
                    Vector3 a = section.EntryWorld.position, ab = section.ExitWorld.position - a;
                    r.Through = ab.sqrMagnitude > .01f ? Mathf.Clamp01(Vector3.Dot(at - a, ab) / ab.sqrMagnitude) : 0f;
                }
            }
            if (r.Section < 0 || r.Section >= segCount) return;
            var g = segs[r.Section];
            r.P = r.Section + r.Through;
            r.M = g.Cum[team] + r.Through * g.Len[team];
        }

        void MiniProgress()
        {
            for (int i = 0; i < segCount; i++)
            {
                var g = segs[i];
                if (g.Mini == null) continue;
                var stations = g.Mini.Stations;
                if (stations == null) continue;
                for (int k = 0; k < stations.Length; k++)
                {
                    var station = stations[k];
                    if (station == null || (station.Team != Teams.White && station.Team != Teams.Black)) continue;
                    var game = station.Game;
                    bool opened = (station.Gate != null && station.Gate.IsOpen) || (game != null && game.Completed);
                    g.TeamProgress[station.Team] = opened ? 1f : game != null ? Mathf.Clamp01(game.Progress01) : 0f;
                }
            }
        }

        void Sample()
        {
            if (now < nextSample) return;
            nextSample = now + SampleEvery;
            if (!SegmentsCurrent(openRound)) BuildSegments(openRound);
            MiniProgress();
            for (int i = 0; i < list.Count; i++)
                if (list[i].Live) Place(list[i], list[i].Hips);
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (!r.Live || !r.Placed) continue;
                r.Rank = 1;
                for (int k = 0; k < list.Count; k++)
                {
                    var o = list[k];
                    if (o != r && o.Live && o.Placed && o.Team == r.Team && o.P > r.P) r.Rank++;
                }
            }
            if (now >= nextGap)
            {
                nextGap = now + GapEvery;
                Gap();
            }
        }

        // The two teams' leaders apart (course progress and metres), and each team's spread from its first to its last.
        void Gap()
        {
            Rec wFirst = null, wLast = null, bFirst = null, bLast = null;
            int wN = 0, bN = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (!r.Live || !r.Placed) continue;
                if (r.Team == Teams.White)
                {
                    wN++;
                    if (wFirst == null || r.P > wFirst.P) wFirst = r;
                    if (wLast == null || r.P < wLast.P) wLast = r;
                }
                else if (r.Team == Teams.Black)
                {
                    bN++;
                    if (bFirst == null || r.P > bFirst.P) bFirst = r;
                    if (bLast == null || r.P < bLast.P) bLast = r;
                }
            }
            if (wN == 0 && bN == 0) return;
            var line = MatchLine("gap");
            if (wFirst != null && bFirst != null)
            {
                float dP = wFirst.P - bFirst.P, dM = wFirst.M - bFirst.M;
                line.Append(" lead=").Append(dP > 0.005f ? "W" : dP < -0.005f ? "B" : "even").Append(" dP=").Append(F2(dP)).Append(" dM=").Append(F1(dM));
            }
            if (wFirst != null)
                line.Append(" wP=").Append(F2(wFirst.P)).Append(" wM=").Append(F1(wFirst.M)).Append(" wSection=").Append(wFirst.Section)
                    .Append(" wLead=").Append(SeatOf(wFirst)).Append(" wSpreadP=").Append(F2(wFirst.P - wLast.P))
                    .Append(" wSpreadM=").Append(F1(wFirst.M - wLast.M)).Append(" wN=").Append(wN);
            if (bFirst != null)
                line.Append(" bP=").Append(F2(bFirst.P)).Append(" bM=").Append(F1(bFirst.M)).Append(" bSection=").Append(bFirst.Section)
                    .Append(" bLead=").Append(SeatOf(bFirst)).Append(" bSpreadP=").Append(F2(bFirst.P - bLast.P))
                    .Append(" bSpreadM=").Append(F1(bFirst.M - bLast.M)).Append(" bN=").Append(bN);
            Emit();
        }

        // ------------------------------------------------------------------ emotes

        void EmoteStart(Rec r, int packed)
        {
            if (!EmoteSlots.Unpack(packed, out var piece, out int number)) return;
            if (r.Emoting) EmoteEnd(r, "new");
            EmoteInfo(piece, number, out string label, out float length, out bool loop);
            r.Emoting = true;
            r.EmoteStart = now;
            r.EmoteNo = number;
            r.EmotePiece = piece;
            r.EmoteLabel = Clean(label);
            r.EmoteLen = length;
            r.EmoteLoop = loop;
            r.Show = FindShow(r.Pawn, piece);
            r.S.Emotes++;
            var near = Nearest(r, r.Hips, NearRange, true);
            var line = Line("emote", r).Append(" piece=").Append(PieceName(piece)).Append(" e=").Append(number).Append(" name=").Append(r.EmoteLabel)
                .Append(" len=").Append(F1(length)).Append(" loop=").Append(loop ? 1 : 0).Append(" shown=").Append(ShowPlaying(r.Show) ? 1 : 0)
                .Append(" near=").Append(near != null ? F1(Vector3.Distance(near.Hips, r.Hips)) : "-")
                .Append(" lastHurt=").Append(r.DownedEnemyT > Never ? F1(now - r.DownedEnemyT) : "-");
            Where(r);
            Emit();
        }

        // Its show stopped (each screen ends an emote by itself: a move, a hit, a skill... - GameEmotes): why, as a guess
        // from what the pawn was doing.
        void EmoteCheck(Rec r)
        {
            if (r.Show != null && ShowPlaying(r.Show)) return;
            var p = r.Pawn;
            string why;
            if (r.Show == null) why = "noshow";
            else if (now - r.HurtT <= 0.2f) why = "hit";
            else if (now - r.CastT <= 0.2f) why = "skill";
            else if (p.State != PawnState.Active) why = "down";
            else if (p.Grabbing || p.BeingHeld) why = "grab";
            else if (p.Diving) why = "dive";
            else if (!p.Grounded) why = "air";
            else if (p.HorizontalSpeed > 0.7f) why = "move";
            else why = "cut";
            EmoteEnd(r, why);
        }

        void EmoteEnd(Rec r, string why)
        {
            float played = Mathf.Max(0f, now - r.EmoteStart);
            bool full = !r.EmoteLoop && r.EmoteLen > 0f && played >= r.EmoteLen - 0.25f;
            if (full) r.S.EmotesFull++;
            r.S.EmoteSec += played;
            Line("emote_end", r).Append(" piece=").Append(PieceName(r.EmotePiece)).Append(" e=").Append(r.EmoteNo).Append(" name=").Append(r.EmoteLabel).Append(" full=").Append(full ? 1 : 0)
                .Append(" sec=").Append(F1(played)).Append(" len=").Append(F1(r.EmoteLen)).Append(" loop=").Append(r.EmoteLoop ? 1 : 0)
                .Append(" why=").Append(full ? "full" : why);
            Emit();
            r.Emoting = false;
            r.Show = null;
        }

        static void EmoteInfo(PieceKind piece, int number, out string label, out float length, out bool loop)
        {
            label = "-";
            length = 0f;
            loop = false;
            if (number < 0) return;
            switch (piece)
            {
                case PieceKind.Pawn:
                    if (number < PawnEmoteCatalog.All.Length) { var x = PawnEmoteCatalog.Of(PawnEmoteCatalog.All[number]); label = x.label; length = x.length; loop = x.loop; }
                    break;
                case PieceKind.Rook:
                    if (number < RookEmoteCatalog.All.Length) { var x = RookEmoteCatalog.Of(RookEmoteCatalog.All[number]); label = x.label; length = x.length; loop = x.loop; }
                    break;
                case PieceKind.Bishop:
                    if (number < BishopEmoteCatalog.All.Length) { var x = BishopEmoteCatalog.Of(BishopEmoteCatalog.All[number]); label = x.label; length = x.length; loop = x.loop; }
                    break;
                case PieceKind.Knight:
                    if (number < KnightEmoteCatalog.All.Length) { var x = KnightEmoteCatalog.Of(KnightEmoteCatalog.All[number]); label = x.label; length = x.length; loop = x.loop; }
                    break;
                case PieceKind.Queen:
                    if (number < QueenEmoteCatalog.All.Length) { var x = QueenEmoteCatalog.Of(QueenEmoteCatalog.All[number]); label = x.label; length = x.length; loop = x.loop; }
                    break;
            }
        }

        static MonoBehaviour FindShow(RagdollPawn pawn, PieceKind piece)
        {
            if (pawn == null) return null;
            switch (piece)
            {
                case PieceKind.Pawn: return pawn.GetComponent<PawnEmoteShow>();
                case PieceKind.Rook: return pawn.GetComponent<RookEmoteShow>();
                case PieceKind.Bishop: return pawn.GetComponent<BishopEmoteShow>();
                case PieceKind.Knight: return pawn.GetComponent<KnightEmoteShow>();
                case PieceKind.Queen: return pawn.GetComponent<QueenEmoteShow>();
                default: return null;
            }
        }

        static bool ShowPlaying(MonoBehaviour show)
        {
            if (show == null) return false;
            if (show is PawnEmoteShow pawnShow) return pawnShow.Playing;
            if (show is RookEmoteShow rookShow) return rookShow.Playing;
            if (show is BishopEmoteShow bishopShow) return bishopShow.Playing;
            if (show is KnightEmoteShow knightShow) return knightShow.Playing;
            if (show is QueenEmoteShow queenShow) return queenShow.Playing;
            return false;
        }

        // ------------------------------------------------------------------ the end: one summary per person

        void End(string reason)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (r.Emoting) EmoteEnd(r, "end");
                if (r.Holding != null) EndHold(r);
                CcClose(r);
                LossClose(r, "end");   // (12-05 fun test)
            }
            var finish = CrownFinish.Current;
            int winner = finish != null ? finish.Winner : PawnRushFinish.None;
            MatchLine("end").Append(" reason=").Append(reason).Append(" winner=").Append(TeamKey(winner))
                .Append(" clock=").Append(finish != null ? F1(winner != PawnRushFinish.None ? finish.WinClock : finish.Clock) : "-")
                .Append(" role=").Append(role);
            Emit();
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (!r.EverLive) continue;
                SummaryLine(r);
                foreach (var s in r.Skills.Values) SkillLine(r, s);
            }
            ended = true;
        }

        void SummaryLine(Rec r)
        {
            var s = r.S;
            var line = Line("summary", r).Append(" id=").Append(r.Id).Append(" bot=").Append(BotKey(r)).Append(" pieces=").Append(r.Pieces.ToString())
                .Append(" casts=").Append(s.Casts).Append(" castsHit=").Append(s.CastsHit).Append(" noCd=").Append(s.NoCd).Append(" fails=").Append(s.Fails)
                .Append(" hits=").Append(s.Hits).Append(" hitsTaken=").Append(s.HitsTaken)
                .Append(" ccGivenN=").Append(s.CcGivenN).Append(" ccGiven=").Append(F1(s.CcGiven))
                .Append(" ccTakenN=").Append(s.CcTakenN).Append(" ccTaken=").Append(F1(s.CcTaken))
                .Append(" downs=").Append(s.Downs).Append(" downsBy=");
            Counts(line, DownNames, s.DownsBy);
            line.Append(" downsGiven=").Append(s.DownsGiven).Append(" falls=").Append(s.Falls).Append(" fallsBy=");
            Counts(line, FallNames, s.FallsBy);
            line.Append(" fallsTouched=").Append(s.FallsTouched).Append(" kills=").Append(s.Kills)
                .Append(" emotes=").Append(s.Emotes).Append(" emotesFull=").Append(s.EmotesFull).Append(" emoteSec=").Append(F1(s.EmoteSec))
                .Append(" grabs=").Append(s.Grabs).Append(" throws=").Append(s.Throws).Append(" escapes=").Append(s.Escapes)
                .Append(" grabbed=").Append(s.Grabbed).Append(" clashes=").Append(s.Clashes).Append(" dives=").Append(s.Dives)
                .Append(" tackles=").Append(s.Tackles).Append(" promotes=").Append(s.Promotes)
                .Append(" endP=").Append(F2(r.P)).Append(" endM=").Append(F1(r.M));
            Emit();
        }

        void SkillLine(Rec r, SkillRec s)
        {
            Line("skill", r).Append(" skill=").Append(s.Id).Append(" name=").Append(SkillName(s.Id)).Append(" slot=").Append(SlotKey(s.Slot))
                .Append(" casts=").Append(s.Casts).Append(" castsHit=").Append(s.CastsHit).Append(" hits=").Append(s.Hits)
                .Append(" downs=").Append(s.Downs).Append(" ccN=").Append(s.CcN).Append(" ccSec=").Append(F1(s.CcSec))
                .Append(" kills=").Append(s.Kills).Append(" noCd=").Append(s.NoCd)
                .Append(" readyAvg=").Append(F1(s.Casts > 0 ? s.ReadySum / s.Casts : 0f)).Append(" readyMax=").Append(F1(s.ReadyMax))
                .Append(" hitDist=").Append(F1(s.HitDistN > 0 ? s.HitDist / s.HitDistN : 0f)).Append(" aheadHits=").Append(s.AheadHits);
            Emit();
        }

        static void Counts(StringBuilder line, string[] names, int[] counts)
        {
            bool any = false;
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] == 0) continue;
                if (any) line.Append(',');
                line.Append(names[i]).Append(':').Append(counts[i]);
                any = true;
            }
            if (!any) line.Append('-');
        }

        // ------------------------------------------------------------------ lines

        void PlayerLine(Rec r)
        {
            var line = Line("player", r).Append(" id=").Append(r.Id).Append(" piece=").Append(PieceName(r.Piece))
                .Append(" bot=").Append(BotKey(r)).Append(" self=").Append(r.Self).Append(" host=").Append(r.Host)
                .Append(" live=").Append(r.Pawn != null && !r.Pawn.NetworkPuppet ? 1 : 0).Append(" slots=");
            for (int k = 0; k < Slots; k++)
            {
                if (k > 0) line.Append('/');
                line.Append(r.Slot[k]);
                if (r.Slot[k] != 0 && r.Locked[k]) line.Append('L');
            }
            Emit();
        }

        void SlotLine(Rec r, int k)
        {
            if (!going) return;
            Line("slot", r).Append(" skill=").Append(r.Slot[k]).Append(" name=").Append(SkillName(r.Slot[k])).Append(" slot=").Append(SlotKey(k))
                .Append(" locked=").Append(r.Locked[k] ? 1 : 0);
            Emit();
        }

        // Where r is: its section, its progress and its place (measured now).
        void Where(Rec r)
        {
            if (r.Pawn != null && r.Pawn.Hips != null) Place(r, r.Pawn.Hips.position);
            Vector3 at = r.Hips;
            sb.Append(" section=").Append(r.Placed ? r.Section : -1).Append(" p=").Append(F2(r.P)).Append(" rank=").Append(r.Rank)
              .Append(" at=").Append(F1(at.x)).Append(',').Append(F1(at.y)).Append(',').Append(F1(at.z));
        }

        const float NearRange = 1000f;   // (the nearest enemy anywhere on the course)

        void Near(Rec r)
        {
            var near = Nearest(r, r.Hips, NearRange, true);
            sb.Append(" near=").Append(near != null ? F1(Vector3.Distance(near.Hips, r.Hips)) : "-");
        }

        readonly StringBuilder sb = new StringBuilder(512);
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // Format 2: "[PRLOG] ev=event t=clock", then for a person "team=W seat=W1", then for a second person "target=B2".
        StringBuilder Line(string ev)
        {
            sb.Length = 0;
            return sb.Append(Tag).Append(" ev=").Append(ev).Append(" t=").Append(F1(now));
        }

        // A line about the whole match (start, go, gap, role, clock, end): no person, team=- seat=- (every line has both keys).
        StringBuilder MatchLine(string ev) => Line(ev).Append(" team=- seat=-");

        StringBuilder Line(string ev, Rec r) => Line(ev).Append(" team=").Append(TeamKey(r.Team)).Append(" seat=").Append(SeatOf(r));

        // A moment between two: seat = the one who did it, target = the one it was done to.
        StringBuilder Line(string ev, Rec actor, Rec target) => Line(ev, actor).Append(" target=").Append(SeatOf(target));

        void Emit() => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", sb.ToString());

        // ------------------------------------------------------------------ seats (format 2: people by seat, no names)

        // A person's seat: its team's letter and a number from 1, W1..W6 / B1..B6. Online it is the lobby's place - the
        // roster's team and slot (SteamSession.Roster; R538 Starters keep it for the match: a player who leaves and comes
        // back gets the same seat, nobody else is let into it), which SteamPawnRushLink.Spawn registers on the
        // CrownFinish as Seat = SkillWire.Ref(team, slot), on every PC. The offline bot runner registers its bots with
        // SkillWire.Ref(team, slot) the same way (and names them W1..B6). A pawn with no place there (the offline
        // playtest's own pawn: SectionPlaytest registers it without one) takes its team's lowest number nobody holds.
        // Fixed the first time a line needs it (or the roster gives it: Runners); never renumbered in the match.
        string SeatOf(Rec r)
        {
            if (r.Seat == null) r.Seat = RosterSeat(r.Pawn) ?? FreeSeat(r);
            return r.Seat;
        }

        // A pawn's seat for a line written by another feature (External): its record's, else the roster's, else "-".
        string SeatOf(RagdollPawn pawn)
        {
            if (pawn == null) return "-";
            if (recs.TryGetValue(pawn, out var r)) return SeatOf(r);
            return RosterSeat(pawn) ?? "-";
        }

        // The roster's place of a pawn (CrownFinish.Runner.Seat) as a seat, or null.
        internal static string RosterSeat(RagdollPawn pawn)
        {
            var finish = CrownFinish.Current;
            if (finish == null || pawn == null) return null;
            var runners = finish.Runners;
            for (int i = 0; i < runners.Count; i++)
            {
                var driver = runners[i] != null ? runners[i].Driver as RagdollDriver : null;
                if (driver != null && driver.Pawn == pawn) return SeatCode(runners[i].Seat);
            }
            return null;
        }

        // SkillWire.Ref(team, slot) as "W1".."B8"; null for none.
        internal static string SeatCode(byte seat)
        {
            if (seat == SkillWire.None) return null;
            SkillWire.Place(seat, out int team, out int slot);
            if ((team != Teams.White && team != Teams.Black) || slot < 0) return null;
            return (team == Teams.White ? "W" : "B") + (slot + 1).ToString(Inv);
        }

        // The lowest number of r's team that no other record holds and no runner's roster place is (N = no team).
        string FreeSeat(Rec r)
        {
            string letter = r.Team == Teams.White ? "W" : r.Team == Teams.Black ? "B" : "N";
            for (int n = 1; ; n++)
            {
                string code = letter + n.ToString(Inv);
                if (!SeatTaken(code, r)) return code;
            }
        }

        bool SeatTaken(string code, Rec self)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != self && list[i].Seat == code) return true;
            var finish = CrownFinish.Current;
            if (finish != null)
                for (int i = 0; i < finish.Runners.Count; i++)
                    if (finish.Runners[i] != null && SeatCode(finish.Runners[i].Seat) == code) return true;
            return false;
        }

        // ------------------------------------------------------------------ another feature's line (External)

        readonly StringBuilder ext = new StringBuilder(256);

        // The log's own events: another feature's line with one of these names is written as "ext_" + name, so a reader
        // never takes it for the log's own moment.
        static readonly string[] OwnEvents =
        {
            "start", "go", "player", "slot", "cast", "cast_end", "hit", "cc", "down", "fall", "respawn", "warp", "grab", "throw",
            "escape", "release", "emote", "emote_end", "promote", "fail", "gap", "role", "clock", "left", "end", "summary", "skill",
            "lost", "incoming", "pin",   // (12-05 fun test)
        };

        // hasWho / hasTarget: the caller gave that person (it may still be unknown here: "-").
        void WriteExternal(string ev, RagdollPawn who, bool hasWho, RagdollPawn target, bool hasTarget, string kv)
        {
            float t = (float)(ObstacleClock.Now - openRound.StartClock);   // (now, not this PC's last step)
            string name = Clean(ev);
            if (System.Array.IndexOf(OwnEvents, name) >= 0) name = "ext_" + name;
            ext.Length = 0;
            ext.Append(Tag).Append(" ev=").Append(name).Append(" t=").Append(F1(t));
            // seat = who; with no who the one it was done to takes the seat (no target), as the log's own one-person
            // lines; nobody: team=- seat=-. Every line has team and seat.
            RagdollPawn first = hasWho ? who : hasTarget ? target : null;
            ext.Append(" team=").Append(first != null ? TeamKey(first.Team) : "-").Append(" seat=").Append(SeatOf(first));
            if (hasWho && hasTarget) ext.Append(" target=").Append(SeatOf(target));
            if (!string.IsNullOrEmpty(kv))
            {
                int start = ext.Length;
                ext.Append(' ').Append(kv.Trim());
                for (int i = start; i < ext.Length; i++)
                    if (ext[i] == '\n' || ext[i] == '\r' || ext[i] == '\t') ext[i] = ' ';   // (one line)
            }
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", ext.ToString());
        }

        // The start line's match=: not the Steam lobby id itself (the bot side's rule: no Steam ids in the logs) but a
        // short hash of it (FNV-1a, 8 hex digits). Every PC of one match gets the same value, so the summary tool still
        // tells the copies of one match apart from other matches. 0 = offline.
        static string MatchKey(ulong lobby)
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

        static string F1(float v) => v.ToString("0.0", Inv);
        static string F2(float v) => v.ToString("0.00", Inv);

        // One word: no spaces, '=' or '|' (the lines are split on them).
        static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "-";
            bool bad = false;
            for (int i = 0; i < s.Length && !bad; i++) bad = s[i] <= ' ' || s[i] == '=' || s[i] == '|';
            if (!bad) return s;
            var chars = s.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (chars[i] <= ' ' || chars[i] == '=' || chars[i] == '|') chars[i] = '_';
            return new string(chars);
        }

        readonly Dictionary<int, string> skillNames = new Dictionary<int, string>();

        string SkillName(int id)
        {
            if (id == 0) return "-";
            if (!skillNames.TryGetValue(id, out var name)) skillNames[id] = name = Clean(PawnRushSkillBook.Name(id));
            return name;
        }

        static string BotKey(Rec r) => r.Bot < 0 ? "?" : r.Bot == 1 ? "1" : "0";
        static string SlotKey(int k) => k == 0 ? "F" : k == 1 ? "E" : k == 2 ? "R" : k == 3 ? "Q" : "?";
        static string TeamKey(int team) => team == Teams.White ? "W" : team == Teams.Black ? "B" : "-";

        static readonly string[] PieceNames = { "Pawn", "Rook", "Bishop", "Knight", "King", "Queen" };
        static string PieceName(PieceKind piece) => (int)piece < PieceNames.Length ? PieceNames[(int)piece] : "Piece" + (int)piece;

        static readonly string[] CcNames = { "None", "Flop", "Dizzy", "Tired", "Heavy", "BoundHop", "BoundRoot", "Slippery", "Tiny", "Pinned", "Flat", "Frozen" };
        static string CcKey(Cc4 kind) => (int)kind < CcNames.Length ? CcNames[(int)kind] : "Cc" + (int)kind;

        const int DownSkill = 0, DownDive = 1, DownBump = 2, DownImpact = 3, DownThrow = 4, DownObstacle = 5, DownCc = 6, DownOther = 7;
        static readonly string[] DownNames = { "skill", "dive", "bump", "impact", "throw", "obstacle", "cc", "other" };
        static readonly string[] FallNames = { "kill", "water", "fell", "zone" };
    }
}
#endif
