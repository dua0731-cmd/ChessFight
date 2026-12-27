using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;
using Waiters = ChessFight.BotPlay.RouteCourse.Trays;

namespace ChessFight.BotPlay
{
    // From the banquet hall's counter on to the long table by a waiter's tray (RouteCourse.Trays.cs): a run along the counter beside
    // the tray as it comes past, a jump on to a place of its own there, round the stack of plates to where nobody is in reach, up
    // it, and off the top with a jump-dive once the table is beside it.
    public sealed partial class RoutePilot
    {
        const float TrayFlight = .66f;                // s from the counter's edge on to a tray, as high as the counter
        const float TrayBeside = .3f, TrayAhead = .55f, TrayChase = 2.2f;   // m along the counter: abreast of its place; it starts to run; as far behind it as that it runs after it
        const float TrayReach = 1.3f;                 // m round a hold that has to be free: what the hands do as they close on it floors whoever is nearer
        const float TrayOff = 17.5f, TrayLast = 22.6f, TrayUp = 21.4f;   // z of the waiter: the table is beside the top's leap; no later than; nobody starts up it any more
        const double TraysFor = 70.0, TraysOff = 12.0;
        int tray = -1, traySeat;
        double trayAsk, trayHop = -1, trayHold = -1, trayNext, trayLunge, trayDive = -1, trayOn = -1;
        bool trayGo, trayUp;

        void LeaveTrays(double off = 0.0)
        {
            if (device != Device.Trays) return;
            course.Waiters.Riders.Leave(this);
            tray = -1;
            trayHop = trayHold = trayDive = trayOn = -1;
            trayGo = trayUp = false;
            Release(Device.Trays, off);
        }

        void TellTray(string what, int k, Vector3 p, double T) =>
            world.Line("route_tray")?.S("bot", name).S("what", what).I("waiter", k).I("seat", traySeat).F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End();

        // True: nothing else steers now.
        bool OnTrays(ref PawnInput input, RagdollPawn pawn, double T, ref bool dived, ref bool jumped)
        {
            var s = course.Waiters;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int on = s.On(p, feet, T, out var l, out bool top);
            bool counter = on < 0 && Waiters.AtCounter(p, feet);
            if (device != Device.Trays && on < 0 && !counter) return false;
            if (!Engage(Device.Trays, T, "웨이터 쟁반 타기")) return false;
            if (trayDive >= 0)
            {
                // off the top and on its way over to the table
                if (T - trayDive < .16f) { Move(ref input, new Vector3(-3.4f, 0f, 1f), true); return true; }
                if (T - trayDive < .45f && !ground)
                {
                    if (!dove) Dives++;
                    dove = true;
                    input.move = input.aim = new Vector3(-1f, 0f, .35f).normalized;
                    input.shove = dived = true;
                    return true;
                }
                if (!ground && T - lastGround < 1.6) return true;
                dove = false;
                trayDive = -1;
            }
            if (Waiters.AtTable(p, feet) && on < 0)
            {
                TellTray("over", tray, p, T);
                LeaveTrays();
                return false;
            }
            if (pawn.Climbing || pawn.ToppingOut)
            {
                if (on < 0) { if (feet < B.TrayY - .5f) { LeaveTrays(); return false; } return true; }
                Clamber(ref input, pawn, s, on, l, T, ref jumped);
                return true;
            }
            if (!ground)
            {
                if (trayHop >= 0 && T - trayHop < 1.3 && tray >= 0)
                {
                    // on to the tray, which goes on meanwhile
                    float left = Mathf.Max(.12f, TrayFlight - (float)(T - trayHop));
                    var to = Flat(s.Foot(tray, T + left) + Waiters.Land(traySeat) - p) / left;
                    Move(ref input, Vector3.ClampMagnitude(to, WayMap.SprintTop), true);
                    return true;
                }
                if (feet < B.TrayY - 1.2f || T - lastGround > 2.0) { LeaveTrays(); return false; }
                return true;
            }
            if (on >= 0)
            {
                trayHop = -1;
                trayGo = false;
                if (trayOn < 0) { trayOn = T; TellTray("on", on, p, T); }
                if (top) OffTop(ref input, s, on, l, p, T, ref jumped);
                else AboardTray(ref input, pawn, s, on, l, p, T, ref jumped);
                return true;
            }
            trayOn = -1;
            if (trayHop >= 0) { trayHop = -1; Misses++; TellTray("miss", tray, p, T); }
            if (!counter || T - deviceFrom > TraysFor) { LeaveTrays(counter ? TraysOff : 0.0); return false; }
            AwaitTray(ref input, s, p, T, ref jumped);
            return true;
        }

        // At the counter: which tray and which place on it, along beside it as it comes, and over.
        void AwaitTray(ref PawnInput input, Waiters s, Vector3 p, double T, ref bool jumped)
        {
            if (tray < 0 || T >= trayAsk && !trayGo)
            {
                trayAsk = T + .3;
                int best = -1, seat = 0;
                double least = double.MaxValue;
                for (int k = 0; k < s.Count; k++)
                    for (int i = 0; i < Waiters.Seats; i++)
                    {
                        if (!s.Riders.Open(k, i, this, T)) continue;
                        double at = s.Boards(k, i, p, T);
                        if (at > T + 60.0) continue;
                        at += Mathf.Abs(Waiters.Wait(i, 0).z - p.z) * .06 - (k == tray && i == traySeat ? .7 : 0.0);
                        if (at < least) { least = at; best = k; seat = i; }
                    }
                if (best != tray || seat != traySeat) s.Riders.Leave(this);
                tray = best;
                traySeat = seat;
            }
            Waiting = true;
            if (tray < 0) { StandBy(ref input, course.Origin + new Vector3(B.CounterX0 + 1f, p.y, p.z), Vector3.right, 2f); return; }
            s.Riders.Take(tray, traySeat, this, T);
            var foot = s.Foot(tray, T);
            float z = foot.z + Waiters.Land(traySeat).z, v = s.Speed(tray, T), dz = z - p.z;
            // (gone by without it)
            if (trayGo && !Waiters.Beside(z)) { trayGo = false; tray = -1; Move(ref input, Vector3.left, false); return; }
            // (one that stands before the counter is there to be got on to at any place)
            bool soon = z > B.CounterZ0 - .5f && Waiters.Beside(z) && dz > -TrayAhead - (v < .5f ? 9f : 0f) && dz < TrayChase;
            if (!soon && !trayGo)
            {
                float comes = Mathf.Max(0f, Waiters.Wait(traySeat, 0).z - z) / B.WaiterSpeed;
                if (z > Waiters.Wait(traySeat, 0).z + .5f) comes = (B.WaiterLane - z + Waiters.Wait(traySeat, 0).z) / B.WaiterSpeed;
                var at = Waiters.Wait(traySeat, Mathf.Clamp((int)(comes / 3.2f), 0, 3));
                at.y = p.y;
                StandBy(ref input, course.Origin + at, Vector3.forward);
                return;
            }
            trayGo = true;
            Waiting = false;
            float over = (B.TrayX + Waiters.Land(traySeat).x - Waiters.EdgeX) / TrayFlight;
            bool abreast = Mathf.Abs(dz) < TrayBeside;
            var own = new Vector3(0f, 0f, v + Mathf.Clamp(dz * 4f, -1.4f, 1.6f));
            if (abreast) own.x = Mathf.Max(1.6f, over);
            else own.x = Mathf.Clamp((Waiters.Wait(0, 0).x - p.x) * 4f, -1.5f, 2.2f);
            // (nobody in the way over there: the hands of one that closes on the stack floor whoever is by it)
            if (p.x > Waiters.EdgeX - .06f)
            {
                if (abreast)
                {
                    input.jump = jumped = true;
                    trayHop = T;
                    trayGo = false;
                    Leaps++;
                    own.x = over;
                }
                else own.x = Mathf.Min(0f, (Waiters.EdgeX - .1f - p.x) * 4f);
            }
            Move(ref input, own, true);
        }

        // On the tray: round the stack to a place where it is out of the others' reach, and up from there.
        void AboardTray(ref PawnInput input, RagdollPawn pawn, Waiters s, int k, Vector3 l, Vector3 p, double T, ref bool jumped)
        {
            var foot = s.Foot(k, T);
            // (lifted to the table's height: over on foot)
            if (foot.y > B.TableY - B.TrayY - .5f && foot.z > B.TableZ0 + .8f) { Move(ref input, new Vector3(-2.5f, 0f, 0f), false); if (l.x < -B.TrayR + .3f) { input.jump = jumped = true; } return; }
            if (k != tray) { s.Riders.Leave(this); tray = k; traySeat = NearSeat(s, k, l, T); }
            else if (!s.Riders.Open(k, traySeat, this, T)) traySeat = NearSeat(s, k, l, T);
            Waiting = true;
            if (traySeat < 0) { traySeat = 0; tray = -1; return; }
            s.Riders.Take(k, traySeat, this, T);
            float r = Mathf.Max(.05f, l.magnitude);
            var o = l / r;
            var into = -o;
            float turn = Vector3.SignedAngle(o, Waiters.Way(traySeat), Vector3.up);
            var tangent = Vector3.Cross(Vector3.up, o);
            var hold = course.Origin + foot + o * (B.StackR + .17f);
            hold.y = hips.y;
            if (Mathf.Abs(turn) > (trayHold >= 0 ? 40f : 16f))
            {
                trayHold = -1;
                Move(ref input, tangent * Mathf.Clamp(turn * Mathf.Deg2Rad * r * 5f, -2.3f, 2.3f) + o * Mathf.Clamp((Waiters.Ring - r) * 5f, -1.5f, 1.5f), false);
                return;
            }
            input.aim = into;
            if (foot.z > TrayUp) { if (r < Waiters.Ring) input.move = o * .2f; return; }
            int before = world.Walls.Ask(this, hold, into, Mathf.Max(0f, r - B.StackR), T);
            bool room = before == 0 && NobodyAt(hold, TrayReach) || T - trayOn > 2.2;
            if (trayHold < 0)
            {
                if (!room || T < trayNext || Vector3.Dot(Flat(pawn.Facing).normalized, into) < .75f)
                {
                    input.move = o * Mathf.Clamp((Waiters.Ring - r) * 4f, -.6f, .6f);
                    if (input.move.sqrMagnitude < .01f) input.move = into * .06f;
                    input.aim = into;
                    return;
                }
                trayHold = T;
            }
            if (T - trayHold > .8) { trayHold = -1; trayNext = T + .25; return; }
            input.grab = true;
            input.move = into;
            input.aim = into;
            trayLunge = T + .45;
            trayUp = false;
        }

        int NearSeat(Waiters s, int k, Vector3 l, double T)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < Waiters.Seats; i++)
            {
                float off = Vector3.Angle(Waiters.Way(i), l);
                if (off < least && s.Riders.Open(k, i, this, T)) { least = off; best = i; }
            }
            return best;
        }

        // Up the stack by the hands.
        void Clamber(ref PawnInput input, RagdollPawn pawn, Waiters s, int k, Vector3 l, double T, ref bool jumped)
        {
            var into = l.sqrMagnitude > .01f ? -l.normalized : Vector3.right;
            float left = B.StackTop + s.Foot(k, T).y + course.Book.Stand - (hips.y - course.Origin.y);
            if (!trayUp) { trayUp = true; TellTray("up", k, hips - course.Origin, T); }
            if (tray == k && traySeat >= 0) s.Riders.Take(k, traySeat, this, T);
            trayHold = -1;
            input.grab = true;
            input.aim = into;
            input.move = pawn.ToppingOut ? into * .3f : into;
            if (!pawn.ToppingOut && left > 1.2f && T >= trayLunge && pawn.Stamina * FullBreath - left / 1.2f > 1.2f)
            {
                input.jump = true;
                trayLunge = T + .75 + .2 * rng.NextDouble();
            }
        }

        // On the stack: still till the table is beside it, then over with a jump-dive as the people do - where the cloth is not
        // about to be pulled from under it, if that can wait.
        void OffTop(ref PawnInput input, Waiters s, int k, Vector3 l, Vector3 p, double T, ref bool jumped)
        {
            var foot = s.Foot(k, T);
            if (trayUp) { trayUp = false; TellTray("top", k, p, T); }
            if (tray == k && traySeat >= 0) s.Riders.Take(k, traySeat, this, T);
            Waiting = true;
            if (foot.z < TrayOff || foot.z > TrayLast + 3f)
            {
                var place = traySeat <= 0 ? new Vector3(-.4f, 0f, 0f) : new Vector3(-.12f, 0f, traySeat == 1 ? .4f : -.4f);
                var d = place - l;
                input.aim = new Vector3(-1f, 0f, .3f);
                if (d.magnitude > .15f) Move(ref input, d * 2.5f, false);
                return;
            }
            var to = course.Origin + new Vector3(p.x - 3.4f, B.TableY + course.Book.Stand, p.z + 2.4f);
            if (foot.z < TrayLast && course.Quiet(to, T + .7, 1.6f) < 1.5f) { input.aim = new Vector3(-1f, 0f, .3f); return; }
            input.jump = jumped = true;
            trayDive = T;
            dove = false;
            Leaps++;
            Move(ref input, new Vector3(-3.4f, 0f, .4f), true);
        }
    }
}
