using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;
using Queens = ChessFight.BotPlay.RouteCourse.Waltz;

namespace ChessFight.BotPlay
{
    // Over the banquet hall's dance floor on a queen's shoulders (RouteCourse.Waltz.cs): from a line before the opening in the
    // balustrade with a run-up on to a place of its own beside her collar as she comes round, still there while she carries it
    // across, and off on to the rostrum as she swings up to it, when her own turn throws it that way.
    public sealed partial class RoutePilot
    {
        const float WaltzRunUp = .22f;                // s on her shoulders before the leap off them
        const float WaltzFrom = -1.35f, WaltzLast = .7f;   // s round her stand before the rostrum: no leap before, none after
        const double WaltzFor = 60.0, WaltzOff = 10.0, WaltzIdle = 2.4;   // (s to its jump from which it has time for somebody else)
        Queens.Step waltz;
        bool waltzHas, waltzOver;
        double waltzAsk, waltzHop = -1, waltzRun = -1;
        int waltzOn = -1, waltzSeat = -1;
        Vector3 waltzTo, waltzDrift;                  // where it comes down on the rostrum; m/s of what it leapt off

        void LeaveWaltz(double off = 0.0)
        {
            if (device != Device.Waltz) return;
            course.Dance.Riders.Leave(this);
            waltzHas = waltzOver = false;
            waltzHop = waltzRun = -1;
            waltzOn = waltzSeat = -1;
            Release(Device.Waltz, off);
        }

        void TellWaltz(string what, int k, int seat, Vector3 p, double T) =>
            world.Line("route_waltz")?.S("bot", name).S("what", what).I("queen", k).I("seat", seat).F("s", (float)(T - deviceFrom), "0.#")
                 .F("till", k >= 0 ? course.Dance.Till(k, T) : 0f, "0.#").V("pos", p).End();

        // True: nothing else steers now.
        bool OnWaltz(ref PawnInput input, double T, ref bool dived, ref bool jumped)
        {
            var s = course.Dance;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int on = s.On(p, feet, T, out float turn, out float r);
            bool dais = on < 0 && Queens.AtDais(p, feet);
            if (device != Device.Waltz && on < 0 && !dais) return false;
            if (!Engage(Device.Waltz, T, "여왕 어깨에 타고 건너가기")) return false;
            if (!ground)
            {
                if (waltzHop >= 0 && T - waltzHop < 1.3)
                {
                    float left = Mathf.Max(.1f, Queens.Flight - (float)(T - waltzHop));
                    var own = Flat((waltzOver ? waltzTo : s.Seat(waltz.Queen, waltz.Seat, T + left)) - p) / left - (waltzOver ? waltzDrift : Vector3.zero);
                    // (too far for a jump: the rest of it on its belly)
                    if (waltzOver && !dove && T - waltzHop > .1 && T - waltzHop < .4 && own.magnitude > WayMap.SprintTop)
                    {
                        dove = dived = true;
                        Dives++;
                        input.move = input.aim = own.normalized;
                        input.shove = true;
                        return true;
                    }
                    Move(ref input, Vector3.ClampMagnitude(own, WayMap.SprintTop), true);
                    return true;
                }
                if (feet < B.DaisY - 1.2f || T - lastGround > 1.8) { LeaveWaltz(); return false; }
                return true;
            }
            dove = false;
            if (on < 0 && Queens.AtRostrum(p, feet)) { TellWaltz("over", waltzOn, waltzSeat, p, T); LeaveWaltz(); return false; }
            if (on < 0 && !dais || T - deviceFrom > WaltzFor) { LeaveWaltz(dais ? WaltzOff : 0.0); return false; }
            if (on >= 0)
            {
                if (waltzHop >= 0 && T - waltzHop > .3) { waltzHop = -1; waltzOver = false; }
                if (on != waltzOn)
                {
                    waltzOn = on;
                    waltzRun = -1;
                    waltzSeat = NearPlace(s, on, turn, T);
                    TellWaltz("on", on, waltzSeat, p, T);
                }
                if (waltzHop < 0) OnShoulders(ref input, s, on, turn, r, p, T, ref jumped);
                return true;
            }
            if (waltzHop >= 0 && T - waltzHop > .3) { waltzHop = -1; waltzHas = waltzOver = false; Misses++; TellWaltz("miss", waltz.Queen, waltz.Seat, p, T); }
            waltzOn = waltzSeat = -1;
            waltzRun = -1;
            AwaitQueen(ref input, s, p, T, ref jumped);
            return true;
        }

        // On the dais: which queen and which place, to the line before the opening, and over.
        void AwaitQueen(ref PawnInput input, Queens s, Vector3 p, double T, ref bool jumped)
        {
            if (waltzHop >= 0) return;
            float run = waltzHas ? new Vector2(waltz.X - p.x, Queens.EdgeZ - p.z).magnitude : 0f;
            // (s from its place in the line to the edge)
            double till = waltzHas ? waltz.At - T : 0.0, needs = run / 3.1 + .12;
            bool due = waltzHas && !waltz.Walk && till < needs + .15;
            if (!waltzHas || T >= waltzAsk && !due || till < -.3 && !waltz.Walk)
            {
                waltzAsk = T + .25;
                bool had = waltzHas;
                waltzHas = s.Boards(p, T, this, waltz, had, out var step);
                if (had && (!waltzHas || step.Queen != waltz.Queen || step.Seat != waltz.Seat)) s.Riders.Leave(this);
                waltz = step;
                till = waltz.At - T;
            }
            Waiting = true;
            if (!waltzHas) { StandBy(ref input, Spaced(course.Origin + AtHeight(Queens.Wait(1 + (seed & 3) % 3, 2), p.y)), Vector3.back, 2f); return; }
            s.Take(waltz, this, T);
            loose = till > WaltzIdle;
            if (waltz.Walk)
            {
                // over the gate, once it is down
                float down = s.Gate(waltz.Queen, 0, T);
                if (down < .97f || p.z > B.DaisZ + 1.6f && Mathf.Abs(p.x - waltz.X) > .5f)
                {
                    var at = AtHeight(Queens.Wait(waltz.Seat, 0), p.y);
                    if (down >= .97f) at = new Vector3(waltz.X, p.y, B.DaisZ + 1.1f);
                    StandBy(ref input, course.Origin + at, Vector3.back, keeps: .4f);
                    return;
                }
                Waiting = false;
                Move(ref input, new Vector3(Mathf.Clamp((waltz.X - p.x) * 4f, -1.5f, 1.5f), 0f, -2.4f), false);
                return;
            }
            if (till > needs)
            {
                var at = AtHeight(Queens.Wait(waltz.Seat, till > 4.0 ? 1 : 0), p.y);
                StandBy(ref input, course.Origin + at, Vector3.back, keeps: .4f);
                return;
            }
            Waiting = false;
            var d = new Vector3(waltz.X - p.x, 0f, Queens.EdgeZ - p.z);
            if (p.z < Queens.EdgeZ + .09f && Mathf.Abs(p.x - Queens.X0) < Queens.Wide + .25f)
            {
                if (till > .14) { Move(ref input, new Vector3(Mathf.Clamp(d.x * 4f, -1.4f, 1.4f), 0f, 0f), false); return; }
                input.jump = jumped = true;
                waltzHop = T;
                waltzOver = false;
                Leaps++;
                var own = Flat(s.Seat(waltz.Queen, waltz.Seat, T + Queens.Flight) - p) / Queens.Flight;
                Move(ref input, Vector3.ClampMagnitude(own, WayMap.SprintTop), true);
                return;
            }
            // (so that it is there on time, running)
            float pace = Mathf.Clamp(d.magnitude / Mathf.Max(.1f, (float)till), 2f, WayMap.SprintTop);
            Move(ref input, d.normalized * pace, true);
        }

        static Vector3 AtHeight(Vector3 at, float y) => new Vector3(at.x, y, at.z);

        int NearPlace(Queens s, int k, float turn, double T)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < Queens.Seats; i++)
            {
                float off = Mathf.Abs(Mathf.DeltaAngle(turn, Queens.Off(i)));
                if (off < least && s.Riders.Open(k, i, this, T)) { least = off; best = i; }
            }
            return best;
        }

        // On her shoulders: still at its place, and off at the rostrum.
        void OnShoulders(ref PawnInput input, Queens s, int k, float turn, float r, Vector3 p, double T, ref bool jumped)
        {
            Waiting = true;
            if (waltzSeat < 0 || !s.Riders.Open(k, waltzSeat, this, T)) waltzSeat = NearPlace(s, k, turn, T);
            if (waltzSeat >= 0) s.Riders.Take(k, waltzSeat, this, T);
            var o = Flat(p - s.Queen(k, T, out _)) / Mathf.Max(.05f, r);
            var tangent = Vector3.Cross(Vector3.up, o);        // (the way the degrees go down)
            float till = s.Till(k, T), gate = s.Gate(k, 1, T);
            if (gate > .97f)
            {
                // over her gate: round to it, then out
                Waiting = false;
                if (Mathf.Abs(turn) > 22f) Move(ref input, tangent * Mathf.Clamp(turn * Mathf.Deg2Rad * r * 5f, -2f, 2f) + o * Mathf.Clamp((Queens.Ring - .06f - r) * 5f, -1f, 1f), false);
                else Move(ref input, new Vector3(-2.4f, 0f, Mathf.Clamp((s.Queen(k, T, out _).z - p.z) * 3f, -1f, 1f)), false);
                return;
            }
            if (!s.Eased(T) && till < -WaltzFrom && till > -WaltzLast && p.x < -12f)
            {
                var drift = s.Carried(k, p, T);
                var to = new Vector3(Queens.OffX - .62f, p.y, Mathf.Clamp(p.z + drift.z * Queens.Flight * .7f, Queens.OffS, Queens.OffN));
                var own = Flat(to - p) / Queens.Flight - drift;
                if (waltzRun < 0 && (own.magnitude < 2.5f || till < .12f)) waltzRun = T;
                if (waltzRun >= 0)
                {
                    Waiting = false;
                    Move(ref input, own.normalized * WayMap.SprintTop, true);
                    if (T - waltzRun < WaltzRunUp && r < Queens.Rim - .1f) return;
                    input.jump = jumped = true;
                    waltzHop = T;
                    waltzOver = true;
                    waltzTo = to;
                    waltzDrift = drift;
                    Leaps++;
                    TellWaltz("off", k, waltzSeat, p, T);
                    return;
                }
            }
            else waltzRun = -1;
            float off = Mathf.DeltaAngle(Queens.Off(Mathf.Max(0, waltzSeat)), turn), ring = s.Eased(T) ? Queens.Ring - .06f : Queens.Ring;
            input.aim = o;
            if (waltzSeat < 0) off = 0f;
            if (Mathf.Abs(off) < 5f && Mathf.Abs(r - ring) < .09f) return;
            Move(ref input, tangent * Mathf.Clamp(off * Mathf.Deg2Rad * r * 4f, -1.8f, 1.8f) + o * Mathf.Clamp((ring - r) * 4f, -1.2f, 1.2f), false);
            input.aim = o;
        }
    }
}
