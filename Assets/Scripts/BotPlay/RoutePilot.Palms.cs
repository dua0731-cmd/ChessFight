using ChessFight.RagdollLab;
using UnityEngine;
using Palm = ChessFight.BotPlay.RouteCourse.Palms;

namespace ChessFight.BotPlay
{
    // Up the menagerie's chess table in the orangutans' hands (RouteCourse.Palms.cs): into the square that is known to be the right
    // one, into either of them while nobody knows, four to a hand, and still till it has set one down; so step by step.
    public sealed partial class RoutePilot
    {
        const double PalmsFor = 120.0, PalmsOff = 4.0;
        int palmStep = -1, palmSquare = -1, palmSpot = -1, palmLine = -1;
        double palmAsk, palmRode = -1;
        bool palmRides;

        void LeavePalms(double off = 0.0)
        {
            if (device != Device.Palms) return;
            course.Table.Seats.Leave(this);
            course.Table.Line.Leave(this);
            palmStep = palmSquare = palmSpot = palmLine = -1;
            palmRode = -1;
            palmRides = false;
            Release(Device.Palms, off);
        }

        void TellPalm(string what, Vector3 p, double T) =>
            world.Line("route_palm")?.S("bot", name).S("what", what).I("step", palmStep).I("square", palmSquare).I("spot", palmSpot).I("line", palmLine)
                 .F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End();

        // True: nothing else steers now.
        bool OnPalms(ref PawnInput input, RagdollPawn pawn, double T)
        {
            var s = course.Table;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int step = s.Step(p, feet);
            if (device != Device.Palms)
            {
                if (step < 0 || step >= Palm.Steps || !Engage(Device.Palms, T, "오랑우탄 손 타기")) return false;
                palmAsk = 0;
            }
            Intent = "오랑우탄 손 타기";
            loose = false;
            int hand = s.Aboard(p, feet, course.Origin, T);
            if (hand >= 0)
            {
                // (in it: still, as people are, till it has set one down)
                if (!palmRides) { palmRides = true; palmStep = hand / 2; palmSquare = hand % 2; TellPalm("up", p, T); s.Line.Leave(this); palmLine = -1; }
                palmRode = T;
                Waiting = true;
                input.move = Vector3.zero;
                input.aim = Flat(s.Toward(palmStep));
                return true;
            }
            if (!ground)
            {
                // (dropped off its fingers, or shoved: whatever is under it)
                if (T - lastGround > 2.5) { TellPalm("off", p, T); LeavePalms(); return false; }
                input.move = Vector3.zero;
                return true;
            }
            if (step < 0 && T - palmRode < 1.2) { input.move = Vector3.zero; return true; }       // (on its fingers yet)
            if (palmRides) { palmRides = false; TellPalm("down", p, T); palmSquare = palmSpot = -1; palmAsk = 0; s.Seats.Leave(this); }
            if (step == Palm.Steps) { TellPalm("over", p, T); LeavePalms(); return false; }
            if (step < 0) { TellPalm("away", p, T); LeavePalms(); return false; }
            if (T - deviceFrom > PalmsFor) { TellPalm("long", p, T); LeavePalms(PalmsOff); return false; }
            if (step != palmStep) { palmStep = step; palmSquare = palmSpot = palmLine = -1; palmAsk = 0; s.Seats.Leave(this); s.Line.Leave(this); }
            ByTheSquares(ref input, s, step, p, T);
            return true;
        }

        // On a step: into a square, or in the line behind them.
        void ByTheSquares(ref PawnInput input, Palm s, int step, Vector3 p, double T)
        {
            if (palmSpot < 0 && palmLine < 0 || T >= palmAsk)
            {
                palmAsk = T + .3;
                int right = s.Right(step, T), square = right >= 0 ? right : palmSquare >= 0 ? palmSquare : (seed + 7 * step) % 2 == 0 ? 0 : 1, spot = -1;
                for (int turn = 0; turn < 2 && spot < 0; turn++)
                {
                    if (turn > 0) { if (right >= 0) break; square = 1 - square; }
                    // (a hand that is just going up with others takes no more, and shuts its walls on whoever steps in beside)
                    float into = s.Into(step, square, T);
                    if (into >= 0f && into < Palm.Aloft) continue;
                    float least = float.MaxValue;
                    for (int k = 0; k < Palm.Spots; k++)
                    {
                        if (!s.Seats.Open(2 * step + square, k, this, T)) continue;
                        float d = Flat(s.Place(step, square, k) - p).magnitude - (square == palmSquare && k == palmSpot ? .8f : 0f);
                        if (d < least) { least = d; spot = k; }
                    }
                    if (spot >= 0 && (square != palmSquare || spot != palmSpot)) { s.Seats.Leave(this); palmSquare = square; palmSpot = spot; TellPalm("to", p, T); }
                }
                if (spot >= 0) { if (palmLine >= 0) s.Line.Leave(this); palmLine = -1; }
                else
                {
                    s.Seats.Leave(this);
                    palmSpot = -1;
                    int line = -1;
                    for (int k = 0; k < Palm.Waits && line < 0; k++) if (s.Line.Open(step, k, this, T)) line = k;
                    if (line != palmLine) { s.Line.Leave(this); palmLine = line; }
                }
            }
            Waiting = true;
            if (palmSpot >= 0)
            {
                s.Seats.Take(2 * step + palmSquare, palmSpot, this, T);
                StandBy(ref input, course.Origin + AtHeight(s.Place(step, palmSquare, palmSpot), p.y), Flat(s.Toward(step)), 3.2f, .3f);
                return;
            }
            loose = true;
            if (palmLine < 0) { StandBy(ref input, Spaced(hips), Flat(s.Toward(step))); return; }
            s.Line.Take(step, palmLine, this, T);
            StandBy(ref input, course.Origin + AtHeight(s.Wait(step, palmLine), p.y), Flat(s.Toward(step)), 3f, .4f);
        }
    }
}
