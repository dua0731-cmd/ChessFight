using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // What a Pawn Rush match runs on, for the online link (R508): the stations in the order the course state names them,
    // the crown finish, and the course's own part of the state. Two kinds:
    //   course 01 (the prototype)   two plazas, four stations; the host draws the two games and sends them, and the
    //                               promotion pads (pieces, spent, who is choosing)
    //   a section round (the match) each mini-game section's white then black station (six for three sections); the games
    //                               come with the sections every PC drew from the match's number, each station's
    //                               promotion pad sends whether it is spent and who chooses on it (R516; the player picks
    //                               the piece, so there is no draw), and the sections' own state (ISectionNetPart) rides
    //                               along as one run of bytes
    public abstract class MatchCourse
    {
        public abstract int StationCount { get; }
        public abstract MissionStation Station(int index);
        public abstract CrownFinish Finish { get; }

        // Host: the course's own fields of the state (the link writes the stations and the race).
        public abstract void Write(PawnRushNetState state);
        // Not the host, before the stations are read (course 01 installs the host's draw) and after.
        public virtual void ApplyBefore(PawnRushNetState state) { }
        public abstract void ApplyAfter(PawnRushNetState state);
        // The match's shared start is known (the lobby's go, on the obstacle clock).
        public virtual void StartAt(double clock) { }

        public static MatchCourse Of(PawnRushCourse course) => course != null ? new Course01Match(course) : null;
        public static MatchCourse Of(PawnRushRound round) => round != null ? new RoundMatch(round) : null;
    }

    sealed class Course01Match : MatchCourse
    {
        readonly PawnRushCourse course;

        public Course01Match(PawnRushCourse course) { this.course = course; }

        MissionPicker Picker => course != null ? course.Missions : null;

        public override int StationCount => Picker != null ? 4 : 0;
        // Plaza 1 white, plaza 1 black, plaza 2 white, plaza 2 black.
        public override MissionStation Station(int index) => Picker != null ? Picker.Station(index / 2 + 1, index % 2) : null;
        public override CrownFinish Finish => course != null ? course.Finish : null;

        public override void Write(PawnRushNetState state)
        {
            var picker = Picker;
            if (picker == null) return;
            state.First = (sbyte)picker.First;
            state.Second = (sbyte)picker.Second;
            state.PadFirst = (byte)picker.PadFirst;
            state.PadSecond = (byte)picker.PadSecond;
            state.PadsUsed = picker.PadsUsed;
            picker.Choosers(state.PadChooser);
        }

        public override void ApplyBefore(PawnRushNetState state)
        {
            var picker = Picker;
            if (picker != null && state.First >= 0 && state.Second >= 0 && (picker.First != state.First || picker.Second != state.Second))
                picker.Install(state.First, state.Second);
        }

        public override void ApplyAfter(PawnRushNetState state)
        {
            var picker = Picker;
            if (picker != null) picker.ApplyPads((PieceKind)state.PadFirst, (PieceKind)state.PadSecond, state.PadsUsed, state.PadChooser);
        }
    }

    sealed class RoundMatch : MatchCourse
    {
        readonly PawnRushRound round;
        readonly List<MissionStation> stations = new List<MissionStation>();
        readonly List<ISectionNetPart> parts = new List<ISectionNetPart>();
        int listedSeed, listedSections = -1;
        bool overflowTold;

        public RoundMatch(PawnRushRound round) { this.round = round; }

        // The round's stations and parts, listed again whenever it is another round (offline only: a match builds once).
        void List()
        {
            if (round == null || (listedSections == round.Sections.Count && listedSeed == round.Seed)) return;
            listedSeed = round.Seed;
            listedSections = round.Sections.Count;
            stations.Clear();
            parts.Clear();
            foreach (var section in round.Sections)
            {
                if (section == null) continue;
                var games = section.GetComponent<MiniGameSection>();
                if (games != null && games.Stations != null)
                    for (int team = 0; team < 2; team++)
                        foreach (var station in games.Stations)
                            if (station != null && station.Team == team && stations.Count < PawnRushNetState.MaxStations) stations.Add(station);
                parts.AddRange(section.GetComponentsInChildren<ISectionNetPart>(true));
            }
        }

        public override int StationCount { get { List(); return stations.Count; } }

        public override MissionStation Station(int index)
        {
            List();
            return index >= 0 && index < stations.Count ? stations[index] : null;
        }

        public override CrownFinish Finish => round != null ? round.Finish : null;

        public override void Write(PawnRushNetState state)
        {
            List();
            // R516: the stations' promotion pads, in the stations' order (a bit each for spent, the seat choosing on it).
            state.PadsUsed = 0;
            for (int k = 0; k < stations.Count && k < PawnRushNetState.MaxStations; k++)
            {
                var pad = stations[k] != null ? stations[k].Promotion : null;
                if (pad == null) continue;
                if (pad.Used) state.PadsUsed |= (byte)(1 << k);
                state.PadChooser[k] = pad.ChooserSeat;
            }
            var block = new NetBlock(state.Parts, 0, PawnRushNetState.MaxPartBytes);
            // R1257: the second pads before the sections' own bytes, only in a round that has them (every PC knows from the room's rules).
            if (PawnRushPlus.PadsEach > 1)
                foreach (var station in stations)
                {
                    var pad = station != null ? station.SecondPromotion : null;
                    block.U8(pad != null && pad.Used ? 1 : 0);
                    block.U8(pad != null ? pad.ChooserSeat : PawnRushNetState.NoChooser);
                }
            foreach (var part in parts)
            {
                if (!Fits(block, part.NetBytes)) break;
                int start = block.At;
                part.WriteNet(ref block);
                block.At = start + part.NetBytes;   // exactly its bytes, whatever it wrote
            }
            state.PartsLength = block.Written;
            // R1131: the course eagles (each pawn's, decided here).
            CourseEagles.Write(round != null ? round.Sections : null, state);
        }

        public override void ApplyAfter(PawnRushNetState state)
        {
            List();
            // R516: the host's word on each pad - spent, and who is choosing on it (their cards come up on their own PC).
            for (int k = 0; k < stations.Count && k < PawnRushNetState.MaxStations; k++)
            {
                var pad = stations[k] != null ? stations[k].Promotion : null;
                if (pad == null) continue;
                byte seat = state.PadChooser[k];
                var who = seat != PawnRushNetState.NoChooser && MiniGameBase.DriverOf != null ? MiniGameBase.DriverOf(seat) : null;
                pad.ApplyRemote(pad.Piece, (state.PadsUsed & (1 << k)) != 0, who);
            }
            var block = new NetBlock(state.Parts, 0, Mathf.Min(state.PartsLength, PawnRushNetState.MaxPartBytes));
            if (PawnRushPlus.PadsEach > 1 && block.Left(stations.Count * 2))
                foreach (var station in stations)
                {
                    bool spent = block.ReadU8() != 0;
                    byte seat = (byte)block.ReadU8();
                    var pad = station != null ? station.SecondPromotion : null;
                    if (pad == null) continue;
                    pad.ApplyRemote(pad.Piece, spent, seat != PawnRushNetState.NoChooser && MiniGameBase.DriverOf != null ? MiniGameBase.DriverOf(seat) : null);
                }
            foreach (var part in parts)
            {
                if (!block.Left(part.NetBytes)) break;
                int start = block.At;
                part.ReadNet(ref block);
                block.At = start + part.NetBytes;
            }
            CourseEagles.Read(round != null ? round.Sections : null, state);
        }

        public override void StartAt(double clock)
        {
            if (round != null) round.SetStartClock(clock);
        }

        bool Fits(NetBlock block, int bytes)
        {
            if (block.Left(bytes)) return true;
            if (!overflowTold)
            {
                overflowTold = true;
                Debug.LogWarning("[PawnRush] 이번 판 구간들의 온라인 상태가 " + PawnRushNetState.MaxPartBytes + "바이트를 넘어 뒤쪽 일부는 보내지 않습니다.");
            }
            return false;
        }
    }
}
