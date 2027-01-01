using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChessFight.Network
{
    // The Sword Fight prototype match (R149, spec "소드 파이트 프로토타입 구현 명세 v1.0 — 떨어뜨리고 빼앗기",
    // Docs/GameModes/SwordFight/PROTOTYPE.md). Pure rules with no Unity, like SwordFightRules (which the skill test
    // scenes still use): the phases, the score, who gets the credit for a fall and the steal it makes, the respawn
    // queue, the board's squares and the ghost pieces that erase them, and the text the host sends the clients.

    public enum SwordPhase : byte { Pick = 0, Countdown = 1, Playing = 2, SuddenDeath = 3, Result = 4 }

    /// <summary>What made a fall: shown in the kill feed ("흑 2 ← 백 1의 폰 걸음").
    /// JY-sword-rework: Ultimate and Board (a move of the board's) are the new versions' only:
    /// Classic never writes them. (7 was a charged cut's, scrapped 2027-01-01: never another's.)
    /// Third (2027-01-01, the user: "틀린 것 다 고쳐줘"): a piece's third skill, told as the F skill's until then.</summary>
    public enum SwordCause : byte { Self = 0, Sword = 1, Skill = 2, Edge = 3, PawnStep = 4, Collapse = 5, Debug = 6, Ultimate = 8, Board = 9, Third = 10 }

    /// <summary>The match's numbers, in one place (spec §3–§9).</summary>
    public sealed class SwordMatchSettings
    {
        public int Target = 10;
        public double Duration = 240;
        public double PickSeconds = 15;
        public double CountdownSeconds = 3;
        /// <summary>R645 (11-14, 사용자 "경기가 바로 시작 하지 말고 카메라로 맵을 돌아가는 연출을 한 후"): seconds at the start of
        /// the countdown phase the camera flies round the map before 3·2·1 (0: none). Input stays locked all along.</summary>
        public double IntroSeconds = 0;
        public double RespawnDelay = 3;
        public double CreditWindow = 3;
        public double SuddenDeathLimit = 60;
        /// <summary>The respawn tile is chosen this long before the piece comes back (the hand lowering it, the demo).</summary>
        public double RingLead = 0.9;

        // JY-sword-rework (SwordVariants.cs): the version played, its switches and its numbers. The defaults are Classic:
        // main's match. SwordRework.Apply sets them together with Target and Duration. Target 0: no target (TimeMatch).
        public SwordVariant Variant = SwordVariant.Classic;
        public SwordFeature Features = SwordFeature.None;
        /// <summary>LateDouble: a fall in this many last seconds of the clock scores two (0: never).</summary>
        public double DoubleSeconds = 0;
        public SwordTune Tune = new SwordTune();
        public bool Has(SwordFeature feature) => (Features & feature) != 0;
        public bool Rework => Variant != SwordVariant.Classic;
    }

    /// <summary>One line of the kill feed. <see cref="Stolen"/> is the piece the credit took (a pawn's steal), or
    /// 255 when nothing was taken.</summary>
    public struct SwordFeed
    {
        public int Seq;
        public ulong Victim, Credit;   // Credit 0 = "스스로"
        public int VictimTeam;
        public SwordCause Cause;
        public byte CausePiece;        // the credit's piece when it hit (for the skill's name)
        public byte Stolen;
    }

    /// <summary>The outcome of one fall, for the Unity side to act on (the steal, the stamp).</summary>
    public struct SwordRingOut
    {
        public bool Valid;
        public ulong Credit;
        public bool Stole;
        public PieceKind NewPiece;
        public SwordFeed Feed;
    }

    public sealed class SwordMatchRules
    {
        public sealed class Fighter
        {
            public ulong Id;
            public int Team;
            public PieceKind Piece = PieceKind.Pawn;
            public bool Picked, Alive = true;
            public double RespawnAt = -1;
            public int SpawnCell = -1;
            public ulong HitBy;
            public double HitAt = double.NegativeInfinity;
            public SwordCause HitCause;
            public byte HitPiece;
        }

        public const int FeedKeep = 6;
        public static readonly PieceKind[] Pickable = { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight };

        readonly Dictionary<ulong, Fighter> fighters = new Dictionary<ulong, Fighter>();
        readonly List<SwordFeed> feed = new List<SwordFeed>();
        readonly Random draw;
        public SwordMatchSettings Settings { get; }
        public SwordPhase Phase { get; private set; } = SwordPhase.Pick;
        /// <summary>Seconds in the current phase.</summary>
        public double PhaseTime { get; private set; }
        /// <summary>The match clock: seconds of play (Playing and Sudden Death, from the end of the countdown).</summary>
        public double Clock { get; private set; }
        /// <summary>Every second since the match scene started (respawns and credits count on it).</summary>
        public double Time { get; private set; }
        public int White { get; private set; }
        public int Black { get; private set; }
        /// <summary>-1 while playing or a draw, 0 white, 1 black.</summary>
        public int Winner { get; private set; } = -1;
        public bool Draw => Phase == SwordPhase.Result && Winner < 0;
        public readonly int[] Outs = new int[2];     // falls each team caused (its score, also from self falls)
        public readonly int[] Steals = new int[2];   // steals each team made
        public int Seed { get; }
        public int FeedSeq { get; private set; }
        public IReadOnlyList<SwordFeed> Feed => feed;
        public IEnumerable<Fighter> Fighters => fighters.Values;
        public bool Finished => Phase == SwordPhase.Result;
        /// <summary>Time left on the clock (0 in Sudden Death).</summary>
        public double Remaining => Math.Max(0, Settings.Duration - Clock);
        public bool InputLocked => Phase == SwordPhase.Pick || Phase == SwordPhase.Countdown || Phase == SwordPhase.Result;
        public bool Live => Phase == SwordPhase.Playing || Phase == SwordPhase.SuddenDeath;

        public SwordMatchRules(int seed, SwordMatchSettings settings = null)
        {
            Seed = seed;
            Settings = settings ?? new SwordMatchSettings();
            draw = new Random(seed ^ 0x5F3759DF);
        }

        public Fighter Get(ulong id)
        {
            Fighter f;
            return fighters.TryGetValue(id, out f) ? f : null;
        }

        /// <summary>A player in the match (joining late: a pawn, its pick already over).</summary>
        public Fighter Add(ulong id, int team)
        {
            Fighter f = Get(id);
            if (f != null) { f.Team = team; return f; }
            f = new Fighter { Id = id, Team = Math.Max(0, Math.Min(1, team)) };
            if (Phase != SwordPhase.Pick) f.Picked = true;
            fighters[id] = f;
            return f;
        }

        public void Remove(ulong id) { fighters.Remove(id); }

        /// <summary>A teammate already has this piece (picks only: steals may double one up, spec §3.3).</summary>
        public bool Taken(int team, PieceKind piece, ulong except = 0)
        {
            foreach (var f in fighters.Values)
                if (f.Id != except && f.Team == team && f.Picked && f.Piece == piece) return true;
            return false;
        }

        /// <summary>The pick (spec §3.2): once, in the pick phase, not a pawn, not a teammate's.</summary>
        public bool Pick(ulong id, PieceKind piece)
        {
            Fighter f = Get(id);
            if (f == null || Phase != SwordPhase.Pick || f.Picked || Array.IndexOf(Pickable, piece) < 0 || Taken(f.Team, piece, id)) return false;
            f.Piece = piece;
            f.Picked = true;
            return true;
        }

        /// <summary>R624: the piece this fighter was given on the entrance screen (SwordPickDraft.Final), whoever else on
        /// its side holds it (a sixth player doubles one up). Only while the pick is open.</summary>
        public bool Assign(ulong id, PieceKind piece)
        {
            Fighter f = Get(id);
            if (f == null || Phase != SwordPhase.Pick || Array.IndexOf(Pickable, piece) < 0) return false;
            f.Piece = piece;
            f.Picked = true;
            return true;
        }

        /// <summary>Everyone still without a piece gets one of the pieces left on their side, at random.</summary>
        public void PickRest()
        {
            var ids = new List<ulong>(fighters.Keys);
            ids.Sort();
            foreach (ulong id in ids)
            {
                Fighter f = fighters[id];
                if (f.Picked) continue;
                var left = new List<PieceKind>();
                foreach (var p in Pickable) if (!Taken(f.Team, p)) left.Add(p);
                // More than five a side: the sixth doubles one up.
                f.Piece = left.Count > 0 ? left[draw.Next(left.Count)] : Pickable[draw.Next(Pickable.Length)];
                f.Picked = true;
            }
        }

        public bool AllPicked
        {
            get
            {
                if (fighters.Count == 0) return false;
                foreach (var f in fighters.Values) if (!f.Picked) return false;
                return true;
            }
        }

        /// <summary>One step. Returns true when the phase changed this step.</summary>
        public bool Advance(double dt)
        {
            if (double.IsNaN(dt) || double.IsInfinity(dt) || dt <= 0) return false;
            Time += dt;
            PhaseTime += dt;
            switch (Phase)
            {
                case SwordPhase.Pick:
                    if (AllPicked || PhaseTime >= Settings.PickSeconds) { PickRest(); Enter(SwordPhase.Countdown); return true; }
                    return false;
                case SwordPhase.Countdown:
                    if (PhaseTime >= Settings.IntroSeconds + Settings.CountdownSeconds) { Enter(SwordPhase.Playing); return true; }
                    return false;
                case SwordPhase.Playing:
                    Clock = Math.Min(Settings.Duration, Clock + dt);
                    if (Clock >= Settings.Duration)
                    {
                        if (White == Black) Enter(SwordPhase.SuddenDeath);
                        else Finish(White > Black ? 0 : 1);
                        return true;
                    }
                    return false;
                case SwordPhase.SuddenDeath:
                    Clock += dt;
                    if (PhaseTime >= Settings.SuddenDeathLimit) { Finish(-1); return true; }
                    return false;
            }
            return false;
        }

        void Enter(SwordPhase phase)
        {
            Phase = phase;
            PhaseTime = 0;
            entered.Enqueue(phase);
        }

        // R683 (the 11-15 build test: a Sword Fight room stayed "playing" after its result and took everyone back in):
        // every phase entered since the host last asked, oldest first. The host used to compare the phase before and
        // after Advance only, but a fall that decides the match - the tenth point, a point in sudden death - is scored
        // by RingOut later in the same step. By the next step the phase had been the result all along, so the host
        // never entered it: the room was never told the match was over, and no screen saw the last point's slow
        // motion. Only a match that ran out of time (Advance) ended properly.
        readonly Queue<SwordPhase> entered = new Queue<SwordPhase>();

        /// <summary>R683: the next phase the rules entered that the caller has not been given yet, wherever in the step
        /// it was entered (Advance, RingOut, Adopt). False when there is none. A state copied in (Restore) is not one.</summary>
        public bool TakeEntered(out SwordPhase phase)
        {
            if (entered.Count > 0) { phase = entered.Dequeue(); return true; }
            phase = Phase;
            return false;
        }

        void Finish(int winner)
        {
            Winner = winner;
            Enter(SwordPhase.Result);
        }

        /// <summary>A hit that counts for the credit (spec §8.2): the sword, a skill, an edge skill, a pawn's step, a
        /// rook's collapse. An ally's hit does not move the credit (it is not "the last enemy").</summary>
        public void Hit(ulong attacker, ulong victim, SwordCause cause, byte piece)
        {
            Fighter a = Get(attacker), v = Get(victim);
            if (a == null || v == null || a == v || a.Team == v.Team) return;
            v.HitBy = attacker;
            v.HitAt = Time;
            v.HitCause = cause;
            v.HitPiece = piece;
        }

        /// <summary>The fall is final (the hips 3 m under the board, spec §8.1): the point, the credit, the respawn
        /// queue and the feed, once per life (R640: no steal).</summary>
        public SwordRingOut RingOut(ulong id)
        {
            var result = new SwordRingOut();
            Fighter v = Get(id);
            if (v == null || !v.Alive || !Live) return result;
            v.Alive = false;
            v.RespawnAt = Time + Settings.RespawnDelay;
            v.SpawnCell = -1;
            int scorer = 1 - v.Team;
            // JY-sword-rework: two in a LateDouble match's last seconds (always one in Classic). Outs counts falls.
            int points = SwordRework.Points(Settings, Phase, Clock);
            if (scorer == 0) White += points; else Black += points;
            Outs[scorer]++;

            Fighter credit = Get(v.HitBy);
            bool counts = credit != null && credit.Team != v.Team && Time - v.HitAt <= Settings.CreditWindow + 1e-9;
            var line = new SwordFeed { Seq = ++FeedSeq, Victim = id, VictimTeam = v.Team, Stolen = 255,
                Cause = counts ? v.HitCause : SwordCause.Self, CausePiece = counts ? v.HitPiece : (byte)0 };
            result.Valid = true;
            if (counts)
            {
                line.Credit = credit.Id;
                result.Credit = credit.Id;
                // R640 (승규 님: "떨어져도 처음 고른 기물 되살아나게 폰 빼앗기 규칙은 빼줘"): no steal any more. Every
                // piece keeps the piece it picked all match; Stole, Stolen (255) and Steals stay empty (the wire keeps them).
            }
            v.HitBy = 0;
            v.HitAt = double.NegativeInfinity;
            result.Feed = line;
            feed.Add(line);
            while (feed.Count > FeedKeep) feed.RemoveAt(0);

            // JY-sword-rework: a TimeMatch has no target (0) - only the clock, or sudden death's one fall, ends it.
            if (Settings.Target > 0 && (White >= Settings.Target || Black >= Settings.Target)) Finish(White > Black ? 0 : 1);
            else if (Phase == SwordPhase.SuddenDeath) Finish(scorer);
            return result;
        }

        /// <summary>Seconds until this piece comes back (0 when alive).</summary>
        public double RespawnLeft(ulong id)
        {
            Fighter f = Get(id);
            return f == null || f.Alive ? 0 : Math.Max(0, f.RespawnAt - Time);
        }

        /// <summary>Out and due to choose its tile now (the ring shows this long before it comes back).</summary>
        public bool WantsCell(ulong id)
        {
            Fighter f = Get(id);
            return f != null && !f.Alive && f.SpawnCell < 0 && Phase != SwordPhase.Result && f.RespawnAt - Time <= Settings.RingLead;
        }

        /// <summary>Back now: alive again as the piece it picked (R640; spec §3.3 made it a pawn), its out flag cleared
        /// (§8.1).</summary>
        public bool TryRespawn(ulong id)
        {
            Fighter f = Get(id);
            if (f == null || f.Alive || Phase == SwordPhase.Result || Time < f.RespawnAt) return false;
            f.Alive = true;
            f.RespawnAt = -1;
            f.HitBy = 0;
            f.HitAt = double.NegativeInfinity;
            return true;
        }

        /// <summary>
        /// R502: a new host's rules take a piece's life and piece from its body after <see cref="Restore"/>. The body
        /// is newer than the old host's last text (a sword frame and a pose come with every snapshot, the text ten
        /// times a second), and a fall or a comeback in that gap left the two disagreeing: the rules' piece "alive"
        /// with its body out never came back, the rules' piece "out" with its body back fell for ever.
        /// <list type="bullet">
        /// <item>Out on the body, alive in the rules: the fall is counted now, as the old host counted it (the point,
        /// the end at ten). The text does not carry who hit it, so there is no credit and no steal. Out of play the
        /// piece just waits. Either way it comes back after <paramref name="respawnLeft"/>, the body's own count
        /// (the full delay when it has none).</item>
        /// <item>Back on the body, out in the rules: the comeback the old host made (its own piece since R640, its out flag cleared).</item>
        /// <item>In play, a living body's piece is the rules' piece.</item>
        /// </list>
        /// True when anything changed.
        /// </summary>
        public bool Adopt(ulong id, bool alive, PieceKind piece, double respawnLeft)
        {
            Fighter f = Get(id);
            if (f == null) return false;
            bool changed = false;
            if (f.Alive && !alive)
            {
                double wait = respawnLeft > 0 && !double.IsNaN(respawnLeft) ? Math.Min(Settings.RespawnDelay, respawnLeft) : Settings.RespawnDelay;
                f.HitBy = 0;
                f.HitAt = double.NegativeInfinity;
                if (!RingOut(id).Valid) { f.Alive = false; f.SpawnCell = -1; }
                f.RespawnAt = Time + wait;
                changed = true;
            }
            else if (!f.Alive && alive)
            {
                f.Alive = true;
                f.RespawnAt = -1;
                f.SpawnCell = -1;
                f.HitBy = 0;
                f.HitAt = double.NegativeInfinity;
                changed = true;
            }
            if (alive && Live && f.Piece != piece && ChessPieces.IsValid((byte)piece)) { f.Piece = piece; changed = true; }
            return changed;
        }

        /// <summary>A new host carries on from the last state the old one sent (HANDOFF rule 15). R504:
        /// <paramref name="aged"/> is how long ago that state arrived. A client's screen ran its clocks on meanwhile
        /// (<see cref="SwordMatchState.ClockAfter"/>), and the rules go on from what it showed: from the state's own
        /// time the timer stepped back by the whole silence before the takeover, and the squares the ghost had
        /// erased by the clock came back.</summary>
        public void Restore(SwordMatchState s, double aged = 0)
        {
            // R683: the phase copied in is the old host's, not one these rules entered.
            entered.Clear();
            Phase = s.Phase;
            PhaseTime = s.PhaseTimeAfter(aged);
            Clock = s.ClockAfter(aged);
            if (Phase == SwordPhase.Playing) Clock = Math.Min(Settings.Duration, Clock);
            White = s.White;
            Black = s.Black;
            Winner = s.Winner;
            Outs[0] = s.OutsWhite; Outs[1] = s.OutsBlack;
            Steals[0] = s.StealsWhite; Steals[1] = s.StealsBlack;
            FeedSeq = s.FeedSeq;
        }

        /// <summary>Development (F9): the clock jumps.</summary>
        public void SetClock(double seconds)
        {
            if (!Live || double.IsNaN(seconds)) return;
            Clock = Math.Max(0, Math.Min(Settings.Duration - 0.01, seconds));
        }

        /// <summary>Everything a screen needs (the host builds it from the rules, a client reads it off the wire).</summary>
        public SwordMatchState State()
        {
            var s = new SwordMatchState
            {
                Phase = Phase, PhaseTime = PhaseTime, Clock = Clock, Seed = Seed, White = White, Black = Black, Winner = Winner,
                OutsWhite = Outs[0], OutsBlack = Outs[1], StealsWhite = Steals[0], StealsBlack = Steals[1], FeedSeq = FeedSeq,
                Variant = Settings.Variant, Features = Settings.Features, Duration = (int)Math.Round(Settings.Duration),
                Target = Settings.Target, DoubleSeconds = (int)Math.Round(Settings.DoubleSeconds),
            };
            foreach (var f in fighters.Values)
                s.Fighters.Add(new SwordMatchFighter { Id = f.Id, Piece = f.Piece, Picked = f.Picked, Alive = f.Alive,
                    SpawnCell = f.SpawnCell, Respawn = (float)RespawnLeft(f.Id) });
            s.Feed.AddRange(feed);
            return s;
        }
    }

    public struct SwordMatchFighter
    {
        public ulong Id;
        public PieceKind Piece;
        public bool Picked, Alive, EReady;
        public int SpawnCell;
        public float Respawn;
        // JY-sword-rework (never set in Classic): the hurt meter and the ultimate's readiness, 0..100 each (100: the
        // ultimate can be used now); the ultimate running.
        public byte Hurt, Ult;
        public bool UltOn;
    }

    public sealed class SwordMatchState
    {
        public SwordPhase Phase;
        public double PhaseTime, Clock;
        public int Seed, White, Black, Winner = -1;
        public int OutsWhite, OutsBlack, StealsWhite, StealsBlack, FeedSeq;
        /// <summary>R655 (승규 님 온라인 시험: "바닥이 충돌체가 감지가 안되고 플레이어들이 떨어지는 경우"): the side of the board's
        /// squares on the host (m; 0 = not said). Every PC used to choose 2 or 2.5 m from the fighters it knew of, and only
        /// during the pick, so a client could keep a 16 m board under the host's 20 m: pieces fell through squares its
        /// screen still drew, and the ghosts' holes opened elsewhere. A client builds the board the host says.</summary>
        public float Cell;
        public const float MinCell = 1f, MaxCell = 4f;
        // JY-sword-rework: the version the host plays and what a screen needs of it (the match text's fourth section;
        // absent = Classic, the fields then as below). Duration is whole seconds, Target 0 = none.
        public SwordVariant Variant = SwordVariant.Classic;
        public SwordFeature Features = SwordFeature.None;
        public int Duration, Target = SwordRework.ClassicTarget, DoubleSeconds;
        /// <summary>JY-sword-rework (round5 network-2, protocol sfrework2): the board's squares the host has out now - a
        /// bishop's diagonal, and a square it still holds past its time while a living limb lies in it - one bit a square
        /// (<c>1UL &lt;&lt; cell</c>; SwordBoard.Count is 64). The host's wait has no cap, so a client keeps a square out
        /// while its host does, a late joiner takes such squares out, and a new host starts from them
        /// (SwordFightMatch.Moves.cs). The fourth section's sixth field; 0 in Classic, which never writes it.</summary>
        public ulong Off;
        /// <summary>JY-sword-rework (2026-12-06, UltBox, protocol sfrework3): the boxes the falls have brought so far, and the
        /// boxes and items on the board now (at most SwordBoxes.WireMax). The fourth section's seventh field, written only
        /// with the switch on; a new host goes on from them (SwordFightMatch.Box.cs).</summary>
        public int BoxesMade;
        public readonly List<SwordBox> Boxes = new List<SwordBox>();
        public bool Rework => Variant != SwordVariant.Classic;
        public readonly List<SwordMatchFighter> Fighters = new List<SwordMatchFighter>();
        public readonly List<SwordFeed> Feed = new List<SwordFeed>();

        /// <summary>R504: how far a client's clocks run past the last state (the host sends ten a second). A silent
        /// host's match stands still on every screen; the clocks used to run on with no end, and stepped back when the
        /// host was heard again or a new one took over.</summary>
        public const double MoveOnLimit = 1;

        /// <summary>The match clock <paramref name="seconds"/> after this state was sent, as a client's screen runs it:
        /// in play only, at most <see cref="MoveOnLimit"/>.</summary>
        public double ClockAfter(double seconds) =>
            Clock + (Phase == SwordPhase.Playing || Phase == SwordPhase.SuddenDeath ? MovedOn(seconds) : 0);

        /// <summary>The phase time the same way: in every phase but the result.</summary>
        public double PhaseTimeAfter(double seconds) => PhaseTime + (Phase != SwordPhase.Result ? MovedOn(seconds) : 0);

        static double MovedOn(double seconds) => seconds > 0 && !double.IsNaN(seconds) ? Math.Min(seconds, MoveOnLimit) : 0;

        public SwordMatchFighter? Find(ulong id)
        {
            foreach (var f in Fighters) if (f.Id == id) return f;
            return null;
        }
    }

    /// <summary>
    /// The match state as text (RagdollNetProtocol.TypeMatch, as Queen of the Hill's), host to every client a few times
    /// a second. Pieces go by roster place (SkillWire.Ref), not by id, to stay well under the packet's 400 characters:
    /// <c>phase,phaseTime,clock,seed,white,black,winner,outsW,outsB,stealsW,stealsB,feedSeq,boardCell|ref:piece:flags:cell:respawn;…|seq:victim:credit:team:cause:piece:stolen;…</c>
    /// (boardCell since R655, protocol v42).
    /// JY-sword-rework (protocol v71): the new versions add a fourth section,
    /// <c>|variant,features,duration,target,doubleSeconds,off;ref:hurt:ult;…</c>, and three more bits in a fighter's flags
    /// (8 the ultimate running, 16 and 32 the charge's level). Classic writes neither: its text is main's, to the letter.
    /// <c>off</c> (round5 network-2, protocol sfrework2): the squares the host holds out (<see cref="SwordMatchState.Off"/>)
    /// in lowercase hex, at most sixteen digits. <c>boxes</c> (2026-12-06, UltBox only, protocol sfrework3): a seventh field,
    /// <c>made.ccS.ccS</c> (SwordMatchState.Boxes).
    /// </summary>
    public static class SwordMatchWire
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Encode(SwordMatchState s, Func<ulong, byte> refOf)
        {
            var b = new StringBuilder(256);
            b.Append((int)s.Phase).Append(',').Append(s.PhaseTime.ToString("0.##", Inv)).Append(',').Append(s.Clock.ToString("0.##", Inv))
             .Append(',').Append(s.Seed).Append(',').Append(s.White).Append(',').Append(s.Black).Append(',').Append(s.Winner)
             .Append(',').Append(s.OutsWhite).Append(',').Append(s.OutsBlack).Append(',').Append(s.StealsWhite).Append(',').Append(s.StealsBlack)
             .Append(',').Append(s.FeedSeq).Append(',').Append(s.Cell.ToString("0.###", Inv)).Append('|');
            bool first = true;
            foreach (var f in s.Fighters)
            {
                byte r = refOf(f.Id);
                if (r == SkillWire.None) continue;
                if (!first) b.Append(';');
                first = false;
                int flags = (f.Picked ? 1 : 0) | (f.Alive ? 2 : 0) | (f.EReady ? 4 : 0);
                if (s.Variant != SwordVariant.Classic) flags |= f.UltOn ? 8 : 0;   // (16 and 32 were a charged cut's level)
                b.Append(r).Append(':').Append((int)f.Piece).Append(':').Append(flags).Append(':').Append(f.SpawnCell)
                 .Append(':').Append(f.Respawn.ToString("0.#", Inv));
            }
            b.Append('|');
            first = true;
            foreach (var e in s.Feed)
            {
                if (!first) b.Append(';');
                first = false;
                b.Append(e.Seq).Append(':').Append(refOf(e.Victim)).Append(':').Append(e.Credit == 0 ? SkillWire.None : refOf(e.Credit))
                 .Append(':').Append(e.VictimTeam).Append(':').Append((int)e.Cause).Append(':').Append(e.CausePiece).Append(':').Append(e.Stolen);
            }
            if (s.Variant != SwordVariant.Classic)
            {
                // round5 network-2: the held squares last (sfrework2), so the five fields before keep their places.
                b.Append('|').Append((int)s.Variant).Append(',').Append(((uint)s.Features).ToString(Inv)).Append(',').Append(s.Duration)
                 .Append(',').Append(s.Target).Append(',').Append(s.DoubleSeconds).Append(',').Append(s.Off.ToString("x", Inv));
                // 2026-12-06 (UltBox, sfrework3): the boxes, seventh - "made" then ".ccS" a box or item: its square in two hex
                // digits, then the blows it took (0-9) or "i" for the item it left.
                if ((s.Features & SwordFeature.UltBox) != 0)
                {
                    b.Append(',').Append(Math.Max(0, Math.Min(SwordBoxes.MadeMax, s.BoxesMade)));
                    for (int i = 0; i < s.Boxes.Count && i < SwordBoxes.WireMax; i++)
                    {
                        var x = s.Boxes[i];
                        b.Append('.').Append(Math.Max(0, Math.Min(SwordBoard.Count - 1, x.Cell)).ToString("x2", Inv))
                         .Append(x.Item ? 'i' : (char)('0' + Math.Max(0, Math.Min(9, x.Hits))));
                    }
                }
                foreach (var f in s.Fighters)
                {
                    byte r = refOf(f.Id);
                    if (r == SkillWire.None) continue;
                    b.Append(';').Append((int)r).Append(':').Append((int)Math.Min((byte)100, f.Hurt)).Append(':').Append((int)Math.Min((byte)100, f.Ult));
                }
            }
            return b.ToString();
        }

        public static bool Decode(string text, Func<byte, ulong> idOf, out SwordMatchState state)
        {
            state = null;
            if (string.IsNullOrEmpty(text) || text.Length > 1000) return false;
            string[] parts = text.Split('|');
            if (parts.Length != 3 && parts.Length != 4) return false;
            string[] h = parts[0].Split(',');
            if (h.Length != 13) return false;
            var s = new SwordMatchState();
            int phase;
            if (!int.TryParse(h[0], NumberStyles.Integer, Inv, out phase) || phase < 0 || phase > 4) return false;
            s.Phase = (SwordPhase)phase;
            if (!double.TryParse(h[1], NumberStyles.Float, Inv, out s.PhaseTime) || !double.TryParse(h[2], NumberStyles.Float, Inv, out s.Clock)) return false;
            if (!Int(h[3], out s.Seed) || !Int(h[4], out s.White) || !Int(h[5], out s.Black) || !Int(h[6], out s.Winner) ||
                !Int(h[7], out s.OutsWhite) || !Int(h[8], out s.OutsBlack) || !Int(h[9], out s.StealsWhite) || !Int(h[10], out s.StealsBlack) ||
                !Int(h[11], out s.FeedSeq)) return false;
            // R1183: a winner that is no team (7) read as a loss for both sides, a score is never below zero.
            if (s.Winner < -1 || s.Winner > 1 || s.White < 0 || s.Black < 0) return false;
            if (double.IsNaN(s.PhaseTime) || double.IsNaN(s.Clock) || s.Clock < 0 || s.Clock > 3600) return false;
            if (!float.TryParse(h[12], NumberStyles.Float, Inv, out s.Cell) || float.IsNaN(s.Cell)) return false;
            if (s.Cell != 0f && (s.Cell < SwordMatchState.MinCell || s.Cell > SwordMatchState.MaxCell)) return false;
            if (parts[1].Length > 0)
                foreach (string item in parts[1].Split(';'))
                {
                    string[] p = item.Split(':');
                    int r, piece, flags, cell;
                    float respawn;
                    if (p.Length != 5 || !Int(p[0], out r) || !Int(p[1], out piece) || !Int(p[2], out flags) || !Int(p[3], out cell) ||
                        !float.TryParse(p[4], NumberStyles.Float, Inv, out respawn)) return false;
                    if (r < 0 || r > 254 || !ChessPieces.IsValid(piece) || cell < -1 || cell > 255) return false;
                    ulong id = idOf((byte)r);
                    if (id == 0) continue;   // not seated here yet
                    s.Fighters.Add(new SwordMatchFighter { Id = id, Piece = (PieceKind)piece, Picked = (flags & 1) != 0, Alive = (flags & 2) != 0,
                        EReady = (flags & 4) != 0, SpawnCell = cell, Respawn = respawn,
                        UltOn = parts.Length == 4 && (flags & 8) != 0 });
                }
            if (parts[2].Length > 0)
                foreach (string item in parts[2].Split(';'))
                {
                    string[] p = item.Split(':');
                    int seq, victim, credit, team, cause, causePiece, stolen;
                    if (p.Length != 7 || !Int(p[0], out seq) || !Int(p[1], out victim) || !Int(p[2], out credit) || !Int(p[3], out team) ||
                        !Int(p[4], out cause) || !Int(p[5], out causePiece) || !Int(p[6], out stolen)) return false;
                    if (cause < 0 || cause > (parts.Length == 4 ? 10 : 6) || team < 0 || team > 1) return false;
                    s.Feed.Add(new SwordFeed { Seq = seq, Victim = victim >= 0 && victim < 255 ? idOf((byte)victim) : 0,
                        Credit = credit >= 0 && credit < 255 ? idOf((byte)credit) : 0, VictimTeam = team, Cause = (SwordCause)cause,
                        CausePiece = (byte)causePiece, Stolen = (byte)stolen });
                }
            if (parts.Length == 4 && !Rework(parts[3], idOf, s)) return false;
            state = s;
            return true;
        }

        /// <summary>JY-sword-rework: the fourth section into <paramref name="s"/> - the version, then each fighter's
        /// meters (a fighter not seated here is skipped, one the section does not name keeps 0).</summary>
        static bool Rework(string text, Func<byte, ulong> idOf, SwordMatchState s)
        {
            string[] items = text.Split(';');
            string[] g = items[0].Split(',');
            int variant, duration, target, twice;
            uint features;
            // round5 network-2 (sfrework2): a sixth field, the squares the host holds out, in hex digits only (no sign, no
            // "0x", no spaces; a value past 64 bits overflows and is refused). A group of five still reads, none held.
            // 2026-12-06 (sfrework3): a seventh, the boxes (UltBox; Boxes) - only with that switch (the host writes none without).
            ulong off = 0UL;
            if ((g.Length < 5 || g.Length > 7) || !Int(g[0], out variant) || !uint.TryParse(g[1], NumberStyles.None, Inv, out features) ||
                !Int(g[2], out duration) || !Int(g[3], out target) || !Int(g[4], out twice)) return false;
            if (g.Length >= 6 && !ulong.TryParse(g[5], NumberStyles.AllowHexSpecifier, Inv, out off)) return false;
            if (g.Length == 7 && ((features & (uint)SwordFeature.UltBox) == 0 || !Boxes(g[6], s))) return false;
            // (4 is SwordVariant.Trio, Sword Fight as it is played - a build from before 2026-12-29 refuses the text. 3 was the
            // version before it, retired 2027-01-01: refused, so a room of an older build is never played as something else.)
            if (variant < 1 || variant == 3 || variant > 4 || duration < 30 || duration > 3600 || target < 0 || target > 999 || twice < 0 || twice > 600) return false;
            s.Variant = (SwordVariant)variant;
            s.Features = (SwordFeature)features;
            s.Duration = duration;
            s.Target = target;
            s.DoubleSeconds = twice;
            s.Off = off;
            for (int i = 1; i < items.Length; i++)
            {
                string[] p = items[i].Split(':');
                int r, hurt, ult;
                if (p.Length != 3 || !Int(p[0], out r) || !Int(p[1], out hurt) || !Int(p[2], out ult)) return false;
                if (r < 0 || r > 254 || hurt < 0 || hurt > 100 || ult < 0 || ult > 100) return false;
                ulong id = idOf((byte)r);
                if (id == 0) continue;
                for (int k = 0; k < s.Fighters.Count; k++)
                {
                    if (s.Fighters[k].Id != id) continue;
                    var f = s.Fighters[k];
                    f.Hurt = (byte)hurt;
                    f.Ult = (byte)ult;
                    s.Fighters[k] = f;
                    break;
                }
            }
            return true;
        }

        /// <summary>2026-12-06 (UltBox): the boxes' field - "made" (0..MadeMax), then at most WireMax of ".ccS" (a square
        /// 00..3f, then 0-9 blows or "i" the item). Anything else refuses the text.</summary>
        static bool Boxes(string text, SwordMatchState s)
        {
            string[] p = text.Split('.');
            int made;
            if (p.Length - 1 > SwordBoxes.WireMax || !int.TryParse(p[0], NumberStyles.None, Inv, out made) || made > SwordBoxes.MadeMax) return false;
            s.BoxesMade = made;
            for (int i = 1; i < p.Length; i++)
            {
                string x = p[i];
                int cell;
                if (x.Length != 3 || !int.TryParse(x.Substring(0, 2), NumberStyles.AllowHexSpecifier, Inv, out cell) || cell < 0 || cell >= SwordBoard.Count) return false;
                char k = x[2];
                if (k != 'i' && (k < '0' || k > '9')) return false;
                s.Boxes.Add(new SwordBox { Cell = cell, Item = k == 'i', Hits = k == 'i' ? 0 : k - '0' });
            }
            return true;
        }

        /// <summary>
        /// R504: the text comes ten times a second over an unreliable channel, and a text overtaken by the next one
        /// was shown after it: the phase or the score went back for a tenth of a second (the pick screen came back
        /// for a moment at the fight). One host's texts of one round never go back in phase or in phase time, which
        /// runs on in every phase; a new round has a new seed. True for a text older than <paramref name="last"/>:
        /// leave it. A new host's texts are compared from scratch (the caller forgets the last one then).
        /// </summary>
        public static bool Older(SwordMatchState next, SwordMatchState last)
        {
            if (next == null || last == null || next.Seed != last.Seed) return false;
            return next.Phase < last.Phase || (next.Phase == last.Phase && next.PhaseTime < last.PhaseTime);
        }

        static bool Int(string text, out int value) { return int.TryParse(text, NumberStyles.Integer, Inv, out value); }
    }

    /// <summary>JY-sword-rework (2026-12-06, UltBox): a box over a square, or the item it left there once broken.</summary>
    public struct SwordBox
    {
        public int Cell;
        /// <summary>Blows the box has taken (SwordTune.BoxHits break it).</summary>
        public int Hits;
        /// <summary>Broken: its item lies on the square for the first piece to walk onto it.</summary>
        public bool Item;
    }

    /// <summary>
    /// JY-sword-rework (2026-12-06, JY: "5킬 생길때마다 맵 상에 박스가 생기고, 그걸 부수고 나온 아이템?같은걸 얻는 사람이 쓸 수
    /// 있는 시스템"): the ultimate's boxes (SwordFeature.UltBox), pure. The host plays them (SwordFightMatch.Box.cs) and
    /// sends them in the match text; every PC draws them from it.
    /// </summary>
    public static class SwordBoxes
    {
        /// <summary>The most boxes and items the match text carries; SwordTune.BoxMax is held under it.</summary>
        public const int WireMax = 4;
        /// <summary>The most "made" the text carries.</summary>
        public const int MadeMax = 9999;

        /// <summary>How many boxes the falls so far have brought (both sides' falls, SwordMatchRules.Outs).</summary>
        public static int Due(SwordTune t, int falls) => t == null || t.BoxEvery <= 0 || falls <= 0 ? 0 : falls / t.BoxEvery;

        /// <summary>Falls still to come before the next box (the HUD's count).</summary>
        public static int ToNext(SwordTune t, int falls) => t == null || t.BoxEvery <= 0 ? 0 : t.BoxEvery - Math.Max(0, falls) % t.BoxEvery;

        /// <summary>How many boxes and items may be on the board at once (BoxMax, 1..WireMax).</summary>
        public static int Room(SwordTune t) => t == null ? 1 : Math.Max(1, Math.Min(WireMax, t.BoxMax));

        /// <summary>A box is owed and there is room for it.</summary>
        public static bool Wants(SwordTune t, int falls, int made, int onBoard) => made < Due(t, falls) && onBoard < Room(t);

        /// <summary>A blow of <paramref name="strength"/> on a box: true when it breaks (it is the item from now on).</summary>
        public static bool Blow(ref SwordBox box, int strength, SwordTune t)
        {
            if (box.Item || strength <= 0) return false;
            box.Hits = Math.Min(9, box.Hits + strength);
            if (box.Hits < Math.Max(1, t != null ? t.BoxHits : 3)) return false;
            box.Item = true;
            box.Hits = 0;
            return true;
        }

        /// <summary>A new box's square: never a closed one (<paramref name="closed"/>: out, about to go, under a ghost's pass)
        /// nor a pedestal, nor one a box or item already has. Inside the rim and at least <paramref name="clear"/> m from every
        /// piece's hips (<paramref name="xs"/>, <paramref name="zs"/>: board metres) if one can be, then inside the rim, then
        /// anywhere; a random one of those. -1 when no square will do.</summary>
        public static int ChooseCell(bool[] closed, double cellSize, double[] xs, double[] zs, IList<SwordBox> taken, Random draw, double clear = 1.5)
        {
            var far = new List<int>(); var inner = new List<int>(); var any = new List<int>();
            for (int c = 0; c < SwordBoard.Count; c++)
            {
                if ((closed != null && c < closed.Length && closed[c]) || SwordBoard.Obstacle(c) || Has(taken, c)) continue;
                any.Add(c);
                if (SwordBoard.Rim(c)) continue;
                inner.Add(c);
                double x, z;
                SwordBoard.Centre(c, cellSize, out x, out z);
                if (Nearest(x, z, xs, zs) >= clear) far.Add(c);
            }
            var from = far.Count > 0 ? far : inner.Count > 0 ? inner : any;
            if (from.Count == 0) return -1;
            return from[draw != null ? draw.Next(from.Count) : 0];
        }

        static bool Has(IList<SwordBox> boxes, int cell)
        {
            if (boxes == null) return false;
            for (int i = 0; i < boxes.Count; i++) if (boxes[i].Cell == cell) return true;
            return false;
        }

        static double Nearest(double x, double z, double[] xs, double[] zs)
        {
            double best = 1e9;
            if (xs == null || zs == null) return best;
            for (int i = 0; i < Math.Min(xs.Length, zs.Length); i++)
                best = Math.Min(best, Math.Sqrt((xs[i] - x) * (xs[i] - x) + (zs[i] - z) * (zs[i] - z)));
            return best;
        }
    }

    /// <summary>
    /// The board (spec §5, §9): 8 × 8 squares, file x 0..7 (a..h), rank y 0..7 (1..8), white at the bottom (ranks 1–2),
    /// black at the top (7–8). A square is <c>y * 8 + x</c>. The ghost pieces' plan comes from the match's seed only,
    /// so every PC works out the same squares from the seed and the clock (nothing per tick on the wire).
    /// </summary>
    public static class SwordBoard
    {
        public const int Size = 8, Count = Size * Size;
        public static int Cell(int x, int y) => x < 0 || y < 0 || x >= Size || y >= Size ? -1 : y * Size + x;
        public static int X(int cell) => cell % Size;
        public static int Y(int cell) => cell / Size;
        public static bool Rim(int cell) => X(cell) == 0 || Y(cell) == 0 || X(cell) == Size - 1 || Y(cell) == Size - 1;

        /// <summary>The four rook-shaped stone pedestals (R149, the demo's board): b2, g2, b7, g7. Their squares are never
        /// erased and nobody starts or comes back on them.</summary>
        public static readonly int[] Obstacles = { 1 * Size + 1, 1 * Size + 6, 6 * Size + 1, 6 * Size + 6 };
        public static bool Obstacle(int cell) => Array.IndexOf(Obstacles, cell) >= 0;

        /// <summary>The low wooden rails (the demo's board): the outer side of files a and h, ranks 3–6.</summary>
        public static bool Rail(int cell) => (X(cell) == 0 || X(cell) == Size - 1) && Y(cell) >= 2 && Y(cell) <= 5;

        /// <summary>Where slot <paramref name="slot"/> of a team starts: its second rank's middle files, then its first
        /// rank's (the demo lines up on the second rank), never a pedestal.</summary>
        public static int StartCell(int team, int slot)
        {
            int[] files = { 3, 4, 2, 5, 3, 4, 2, 5, 1, 6, 0, 7 };
            int[] ranks = { 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0 };
            int s = Math.Max(0, slot) % files.Length;
            return Cell(files[s], team == 0 ? ranks[s] : Size - 1 - ranks[s]);
        }

        /// <summary>The squares a team may come back on: its ranks 2–3 (6–7 for black); once the queen has cleared the
        /// rim, the inner squares of its half (spec §9).</summary>
        public static List<int> SpawnCells(int team, bool[] erased, bool queenDone)
        {
            var list = new List<int>();
            for (int c = 0; c < Count; c++)
            {
                if ((erased != null && erased[c]) || Obstacle(c)) continue;
                int y = Y(c), x = X(c);
                int own = team == 0 ? y : Size - 1 - y;
                if (queenDone) { if (own >= 1 && own <= 3 && x >= 1 && x <= 6) list.Add(c); }
                else if (own == 1 || own == 2) list.Add(c);
            }
            return list;
        }

        /// <summary>The respawn square (spec §5): not erased, 1.2 m from every other piece, then the one farthest from its
        /// nearest enemy. Positions are board metres (x, z) like <see cref="Centre"/>. Falls back to the farthest square
        /// from any piece when every square is crowded. R1234 (user 12-30: "리스폰 되는 플레이어가 2명 이상이면 리스폰 생성 장소가
        /// 같아져서 뭉쳐서 살아나서"): <paramref name="promised"/>, the squares the others waiting are already about to come back
        /// on, count as pieces standing there - two that fell together had the same best square and burst apart on it.</summary>
        public static int ChooseSpawn(int team, bool[] erased, bool queenDone, double cellSize, double[] othersX, double[] othersZ,
                                      double[] enemiesX, double[] enemiesZ, IList<int> promised = null)
        {
            if (promised != null && promised.Count > 0)
            {
                int had = Math.Min(othersX != null ? othersX.Length : 0, othersZ != null ? othersZ.Length : 0);
                var xs = new double[had + promised.Count];
                var zs = new double[had + promised.Count];
                for (int i = 0; i < had; i++) { xs[i] = othersX[i]; zs[i] = othersZ[i]; }
                for (int i = 0; i < promised.Count; i++) Centre(promised[i], cellSize, out xs[had + i], out zs[had + i]);
                othersX = xs;
                othersZ = zs;
            }
            var cells = SpawnCells(team, erased, queenDone);
            if (cells.Count == 0)
                for (int c = 0; c < Count; c++) if ((erased == null || !erased[c]) && !Obstacle(c)) cells.Add(c);
            int best = -1, crowdedBest = -1;
            double bestScore = double.MinValue, crowdedScore = double.MinValue;
            foreach (int c in cells)
            {
                double cx, cz;
                Centre(c, cellSize, out cx, out cz);
                double nearestAny = Nearest(cx, cz, othersX, othersZ);
                double nearestEnemy = Nearest(cx, cz, enemiesX, enemiesZ);
                if (nearestAny >= 1.2 && nearestEnemy > bestScore) { bestScore = nearestEnemy; best = c; }
                if (nearestAny > crowdedScore) { crowdedScore = nearestAny; crowdedBest = c; }
            }
            return best >= 0 ? best : crowdedBest;
        }

        static double Nearest(double x, double z, double[] xs, double[] zs)
        {
            double best = 1e9;
            if (xs == null || zs == null) return best;
            for (int i = 0; i < Math.Min(xs.Length, zs.Length); i++)
                best = Math.Min(best, Math.Sqrt((xs[i] - x) * (xs[i] - x) + (zs[i] - z) * (zs[i] - z)));
            return best;
        }

        /// <summary>A square's centre in metres, the board centred on the world origin.</summary>
        public static void Centre(int cell, double cellSize, out double x, out double z)
        {
            x = (X(cell) - Size / 2 + 0.5) * cellSize;
            z = (Y(cell) - Size / 2 + 0.5) * cellSize;
        }

        /// <summary>The square under a point (−1 off the board).</summary>
        public static int At(double x, double z, double cellSize)
        {
            int cx = (int)Math.Floor(x / cellSize + Size / 2), cy = (int)Math.Floor(z / cellSize + Size / 2);
            return Cell(cx, cy);
        }

        /// <summary>The squares left are one piece (4-way neighbours). An empty board is not.</summary>
        public static bool Connected(bool[] erased)
        {
            int start = -1, left = 0;
            for (int c = 0; c < Count; c++) if (!erased[c]) { left++; if (start < 0) start = c; }
            if (start < 0) return false;
            var seen = new bool[Count];
            var stack = new Stack<int>();
            stack.Push(start);
            seen[start] = true;
            int reached = 0;
            int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
            while (stack.Count > 0)
            {
                int c = stack.Pop();
                reached++;
                for (int k = 0; k < 4; k++)
                {
                    int n = Cell(X(c) + dx[k], Y(c) + dy[k]);
                    if (n < 0 || erased[n] || seen[n]) continue;
                    seen[n] = true;
                    stack.Push(n);
                }
            }
            return reached == left;
        }
    }

    /// <summary>One ghost piece's pass (spec §9): when it starts its warning, the piece it is, its squares in path order.</summary>
    public sealed class SwordGhost
    {
        public double At;
        public PieceKind Piece;
        public int[] Cells = new int[0];
        public const double Warning = 1.5;
        public double DropAt => At + Warning;
    }

    public static class SwordGhosts
    {
        public static readonly double[] Times = { 120, 150, 180, 210 };

        /// <summary>
        /// The four passes from the seed: a rook's line of six (its ends kept), a bishop's short diagonal of four, a
        /// knight's L of three, then the queen's whole rim. A random line, diagonal or L is drawn again (20 tries, then
        /// that pass is skipped: an empty <see cref="SwordGhost.Cells"/>) unless what is left stays one piece and each team
        /// keeps two respawn squares - both right after it and after the queen's rim too, so no pass ever leaves an island.
        /// </summary>
        public static List<SwordGhost> Plan(int seed)
        {
            var rng = new Random(seed);
            var erased = new bool[SwordBoard.Count];
            var plan = new List<SwordGhost>();
            for (int wave = 0; wave < 4; wave++)
            {
                var g = new SwordGhost { At = Times[wave], Piece = wave == 0 ? PieceKind.Rook : wave == 1 ? PieceKind.Bishop : wave == 2 ? PieceKind.Knight : PieceKind.Queen };
                if (wave == 3)
                {
                    g.Cells = RimPath();
                }
                else
                {
                    for (int attempt = 0; attempt < 20; attempt++)
                    {
                        int[] cells = wave == 0 ? RookLine(rng) : wave == 1 ? BishopDiagonal(rng) : KnightL(rng);
                        if (cells == null) continue;
                        cells = WithoutPedestals(cells);
                        if (cells.Length == 0 || !Fits(erased, cells)) continue;
                        g.Cells = cells;
                        break;
                    }
                }
                foreach (int c in g.Cells) erased[c] = true;
                plan.Add(g);
            }
            return plan;
        }

        /// <summary>A pass goes over a pedestal's square but leaves it (the demo: the stone stays).</summary>
        static int[] WithoutPedestals(int[] cells)
        {
            var kept = new List<int>();
            foreach (int c in cells) if (!SwordBoard.Obstacle(c)) kept.Add(c);
            return kept.ToArray();
        }

        /// <summary>Erasing <paramref name="cells"/> now keeps the board whole with two respawn squares a side, and so does
        /// the queen's rim after it.</summary>
        public static bool Fits(bool[] erased, int[] cells)
        {
            var now = (bool[])erased.Clone();
            foreach (int c in cells) { if (c < 0 || now[c]) return false; now[c] = true; }
            if (!Healthy(now, false)) return false;
            var later = (bool[])now.Clone();
            for (int c = 0; c < SwordBoard.Count; c++) if (SwordBoard.Rim(c)) later[c] = true;
            return Healthy(later, true);
        }

        static bool Healthy(bool[] erased, bool queenDone) =>
            SwordBoard.Connected(erased) && SwordBoard.SpawnCells(0, erased, queenDone).Count >= 2 && SwordBoard.SpawnCells(1, erased, queenDone).Count >= 2;

        static int[] RookLine(Random rng)
        {
            bool rank = rng.Next(2) == 0;
            int line = rng.Next(SwordBoard.Size);
            var cells = new int[6];
            bool forward = rng.Next(2) == 0;
            for (int i = 0; i < 6; i++)
            {
                int k = forward ? 1 + i : 6 - i;
                cells[i] = rank ? SwordBoard.Cell(k, line) : SwordBoard.Cell(line, k);
            }
            return cells;
        }

        static int[] BishopDiagonal(Random rng)
        {
            int dx = rng.Next(2) == 0 ? 1 : -1, dy = rng.Next(2) == 0 ? 1 : -1;
            int x = rng.Next(SwordBoard.Size), y = rng.Next(SwordBoard.Size);
            var cells = new int[4];
            for (int i = 0; i < 4; i++)
            {
                cells[i] = SwordBoard.Cell(x + dx * i, y + dy * i);
                if (cells[i] < 0) return null;
            }
            return cells;
        }

        static int[] KnightL(Random rng)
        {
            int[] ax = { 1, -1, 0, 0 }, ay = { 0, 0, 1, -1 };
            int a = rng.Next(4);
            int px = ay[a], py = ax[a];   // perpendicular
            if (rng.Next(2) == 0) { px = -px; py = -py; }
            int x = rng.Next(SwordBoard.Size), y = rng.Next(SwordBoard.Size);
            int[] cells = { SwordBoard.Cell(x + ax[a], y + ay[a]), SwordBoard.Cell(x + 2 * ax[a], y + 2 * ay[a]), SwordBoard.Cell(x + 2 * ax[a] + px, y + 2 * ay[a] + py) };
            foreach (int c in cells) if (c < 0) return null;
            return cells;
        }

        /// <summary>The rim in path order, round from a1.</summary>
        public static int[] RimPath()
        {
            var list = new List<int>();
            int n = SwordBoard.Size - 1;
            for (int x = 0; x < n; x++) list.Add(SwordBoard.Cell(x, 0));
            for (int y = 0; y < n; y++) list.Add(SwordBoard.Cell(n, y));
            for (int x = n; x > 0; x--) list.Add(SwordBoard.Cell(x, n));
            for (int y = n; y > 0; y--) list.Add(SwordBoard.Cell(0, y));
            return list.ToArray();
        }

        /// <summary>The squares erased (dropped) by this clock (the passes whose warning is over).</summary>
        public static bool[] ErasedAt(List<SwordGhost> plan, double clock)
        {
            var erased = new bool[SwordBoard.Count];
            foreach (var g in plan) if (clock >= g.DropAt) foreach (int c in g.Cells) erased[c] = true;
            return erased;
        }

        public static bool QueenDone(List<SwordGhost> plan, double clock) => plan.Count >= 4 && clock >= plan[3].DropAt;

        /// <summary>
        /// Each square's first pass (the index in <paramref name="plan"/>), -1 for a square no pass takes. The queen's rim
        /// goes round every rim square, the ones an earlier line, diagonal or L already took as well: a square falls with
        /// the first pass over it, and its picture must too (12-06: the picture took the queen's later time, so a rim
        /// square the rook had taken at 2:01 stayed drawn, with no floor under it, until 3:31).
        /// </summary>
        public static int[] FirstPasses(List<SwordGhost> plan)
        {
            var first = new int[SwordBoard.Count];
            for (int c = 0; c < first.Length; c++) first[c] = -1;
            for (int i = 0; i < plan.Count; i++)
                foreach (int c in plan[i].Cells)
                    if (c >= 0 && c < first.Length && (first[c] < 0 || plan[i].DropAt < plan[first[c]].DropAt)) first[c] = i;
            return first;
        }
    }
}
