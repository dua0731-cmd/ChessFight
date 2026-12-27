using System;
using ChessFight.RagdollLab;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.BotPlay
{
    // Up the three keyboards of the Royal Chapel's organ (R1186 ④): before the key whose turn is the next that this body gets to in
    // time, on to it while it is down, up with it, off on to the strip behind, and so to the next keyboard; from the ledge round to
    // the trumpets. The tune is the clock's and the round's seed's. Three to a note; whoever finds it full takes the next.
    public sealed partial class RoutePilot
    {
        const double KeysFor = 80.0, KeysOff = 6.0;
        const float KeyPace = 3f;                     // m/s along the strip that it counts on
        const float KeyWaitOn = .36f;                 // m before a keyboard's front that it waits: the middle of the strip
        const int KeyNotes = 16;
        const double KeysIdle = 1.0;                  // s without a piece before the organ: it walks up to it by itself
        long keyNote = -1;
        int keyBoard = -1, keySeat = -1;

        void LeaveKeys(double off = 0.0)
        {
            if (device != Device.Keys) return;
            course.KeySeats.Leave(this);
            keyNote = -1;
            keyBoard = keySeat = -1;
            Release(Device.Keys, off);
        }

        void TellKey(string what, Vector3 p, double T) =>
            world.Line("route_key")?.S("bot", name).S("what", what).I("board", keyBoard).I("seat", keySeat).F("s", (float)(T - deviceFrom), "0.#").V("vel", vel).V("pos", p).End();

        // Which keyboard is to be climbed next from there (3: none any more, it is up on the ledge or the walk from there), and whether it
        // stands on a key of it now; -1: not at the organ.
        static int KeyBoardAt(double right, double on, float feet, out bool riding)
        {
            riding = false;
            if (Math.Abs(right) > RC.OrganHalf + RC.LedgeWalk + .2 || on < -3.4 || on > RC.LedgeOn + RC.LedgeDeep) return -1;
            if (feet > RC.LedgeY - .6 && (on > RC.LedgeOn - .1 || right < -RC.OrganHalf - .05 && on > RC.WalkOn)) return RC.KeyboardCount;
            if (on < .05) return feet < RC.KeyLow + .8 ? 0 : -1;
            int b = (int)(on / RC.KeyDeep);
            if (b >= RC.KeyboardCount) return -1;
            if (Math.Abs(right) > RC.OrganHalf + .2 || feet < RC.KeyLowY(b) - .4 || feet > RC.KeyRestY(b) + 1.2) return -1;
            riding = on < RC.StripOn(b) + .02;
            return riding ? b : b + 1;
        }

        // The floor before the organ and beside it: from the wax chute's foot to the nave's wall, between its two low walls (they are the
        // builder's: RoyalChapelBuilder.Nave).
        static bool Forecourt(double right, double on, float feet) =>
            feet > RC.NaveY - .5 && feet < RC.KeyLow + .8 && right > -20.5 && right < RC.OrganHalf && on > RC.OrganX - RC.CourtX1
            && on < (right < -RC.OrganHalf - RC.LedgeWalk ? RC.OrganX - RC.PitX1 : .05);

        // True: nothing else steers now.
        bool OnKeys(ref PawnInput input, double T, ref bool jumped)
        {
            var round = course.Chapel;
            if (round == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            RC.OrganFrame.From(p.x, p.z, out double right, out double on);
            int board = KeyBoardAt(right, on, feet, out bool riding);
            // (Come down half a metre short of there, or run beside the case from somebody, one stood for 20 s: the pieces near all begin
            // on the keys, so it took the place for a quay. One bot in forty, 12-28.)
            if (board < 0 && (device == Device.Keys || clip == null && idleSince >= 0 && T - idleSince > KeysIdle) && Forecourt(right, on, feet)) board = 0;
            if (board < 0 || board == RC.KeyboardCount && course.BeforeTrumpets(new Vector3(p.x, feet, p.z)))
            {
                if (device != Device.Keys) return false;
                // (in the air for a moment, or thrown off: down on the floor before them it begins anew)
                if (board < 0 && T - lastGround < 1.2 && Math.Abs(right) < RC.OrganHalf + 2.0 && on > -4.0 && on < 11.0) { StandBy(ref input, hips, KeysAhead); return true; }
                TellKey(board < 0 ? "off" : "over", p, T);
                LeaveKeys();
                return false;
            }
            if (!Engage(Device.Keys, T, "오르간 건반 타고 오르기")) return false;
            if (T - deviceFrom > KeysFor) { TellKey("long", p, T); LeaveKeys(KeysOff); return false; }
            loose = false;
            Waiting = false;
            if (board != keyBoard)
            {
                TellKey(board > keyBoard ? "up" : "down", p, T);
                keyBoard = board;
                keyNote = -1;
            }
            if (board == RC.KeyboardCount)
            {
                // over the ledge to its south end and round on to the walk before the trumpets
                GoTo(ref input, right > -RC.OrganHalf - .3 ? Organ(-RC.OrganHalf - .75, Math.Max(on, RC.LedgeOn + .6), hips.y)
                    : course.Origin + new Vector3((float)RC.TrumpetMid, p.y, (float)(RC.LedgeSouth + RC.LedgeWalk * .5)), WayMap.SprintTop);
                return true;
            }
            int seed = round.Seed;
            if (riding)
            {
                int key = RC.KeyAt(right, on);
                if (key < 0) key = RC.KeyIndex(board, Math.Max(0, Math.Min(RC.KeyCount - 1, (int)Math.Floor((right + RC.OrganHalf) / RC.KeyWide))));
                double up = (RC.KeyTop(T, seed, key) - RC.KeyLowY(board)) / RC.KeyLift, middle = RC.KeyX(RC.KeyPlace(key));
                if (up > .9 && RC.KeySince(T, seed, key) > RC.KeyBeat(board))
                {
                    // up: off it, on to the strip
                    keyNote = -1;
                    GoTo(ref input, Organ(right, RC.StripOn(board) + .38, hips.y), WayMap.RunTop);
                    return true;
                }
                // (down, or on its way up: in its middle, those behind come on yet)
                double keeps = Math.Max(middle - .3, Math.Min(middle + .3, right));
                StandBy(ref input, Organ(keeps, RC.KeyOn(board) + .45, hips.y), KeysAhead, WayMap.RunTop, .12f);
                input.aim = KeysAhead;
                return true;
            }
            if (board == 0 && right < -RC.OrganHalf - RC.LedgeWalk + .4 && on > -.9)
            {
                // beside the case: round its south cheek first
                GoTo(ref input, Organ(right, -1.6, hips.y), WayMap.SprintTop);
                return true;
            }
            // on the strip (or the floor) before a keyboard: to the key that is down next that it gets to
            if (!TakeNote(seed, board, right, T, out int next, out double from, out double till))
            {
                Waiting = true;
                StandBy(ref input, Spaced(hips), KeysAhead);
                return true;
            }
            double x = RC.KeyX(next) + (keySeat == 1 ? -.34 : keySeat == 2 ? .34 : 0.0), front = board * RC.KeyDeep;
            bool open = T > from + RC.KeySink * .75 && T < till && RC.KeyTop(T, seed, RC.KeyIndex(board, next)) < RC.KeyLowY(board) + .3;
            if (open && Math.Abs(right - RC.KeyX(next)) < RC.KeyWide * .5 + .1)
            {
                GoTo(ref input, Organ(Math.Max(RC.KeyX(next) - .35, Math.Min(RC.KeyX(next) + .35, right)), front + (keySeat == 0 ? 1.5 : 1.1), hips.y), WayMap.SprintTop);
                return true;
            }
            Waiting = true;
            var at = Organ(x, front - (board == 0 ? .5 : KeyWaitOn), hips.y);
            if (Flat(at - hips).magnitude > .5f) { GoTo(ref input, at, WayMap.SprintTop); return true; }
            StandBy(ref input, at, KeysAhead, 2.4f, .12f);
            return true;
        }

        static readonly Vector3 KeysAhead = new Vector3((float)RC.OrganFrame.Fx, 0f, (float)RC.OrganFrame.Fz);

        Vector3 Organ(double right, double on, float y)
        {
            RC.OrganFrame.To(right, on, out double x, out double z);
            return new Vector3((float)x + course.Origin.x, y, (float)z + course.Origin.z);
        }

        // Its note on that keyboard, and a place in it: the soonest it gets to. `from`, `till`: its key goes down, and one gets on to it no more.
        bool TakeNote(int seed, int board, double right, double T, out int key, out double from, out double till)
        {
            var seats = course.KeySeats;
            double beat = RC.KeyBeat(board);
            long n = RC.KeyNote(T, seed, board, out double into);
            key = 0;
            from = till = 0;
            for (long m = keyNote >= n && keyNote < n + 10 ? keyNote : n; m < n + 10; m++)
            {
                from = T - into + (m - n) * beat;
                till = from + beat - .12;
                key = RC.TuneKey(seed, board, m);
                double off = Math.Max(0, Math.Abs(RC.KeyX(key) - right) - .4), there = T + (off > 0 ? .15 + off / KeyPace : 0) + .15;
                if (there > till) continue;
                int thing = board * KeyNotes + (int)((m % KeyNotes + KeyNotes) % KeyNotes), seat = seats.Of(thing, this, T);
                for (int i = 0; seat < 0 && i < seats.Each; i++) if (seats.Open(thing, i, this, T)) seat = i;
                if (seat < 0) continue;
                if (m != keyNote) seats.Leave(this);
                seats.Take(thing, seat, this, T);
                keyNote = m;
                keySeat = seat;
                return true;
            }
            keyNote = -1;
            return false;
        }
    }
}
