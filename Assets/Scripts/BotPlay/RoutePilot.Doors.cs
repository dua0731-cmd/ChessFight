using System;
using ChessFight.RagdollLab;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.BotPlay
{
    // Through one of the Royal Chapel's three revolving doors (R1186 ②): into the one that has carried this body through the soonest,
    // its place in the compartment, still while the door turns, and out on the other side before it turns back. Which door turns when
    // is the clock's and the round's seed's; a piece's row lies behind the grid wall half of the time, and one bot pushed against that
    // for two hundred seconds (12-26).
    public sealed partial class RoutePilot
    {
        const double DoorsFor = 30.0, DoorsOff = 5.0, DoorShuts = .35;     // s before it turns that nobody steps in any more
        const float DoorsBefore = 4.2f;                                    // m before the front from where on it is about them
        static readonly Vector3[] DoorSeats = { new Vector3(0f, 0f, -1.3f), new Vector3(-.95f, 0f, -1f), new Vector3(.95f, 0f, -1f), new Vector3(-.5f, 0f, -1.85f), new Vector3(.5f, 0f, -1.85f) };
        int door = -1;
        double doorAsk;

        void LeaveDoors(double off = 0.0)
        {
            if (device != Device.Doors) return;
            course.Doorways.Leave(this);
            door = -1;
            doorAsk = 0;
            Release(Device.Doors, off);
        }

        void TellDoor(string what, Vector3 p, double T) => world.Line("route_door")?.S("bot", name).S("what", what).I("door", door).F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End();

        static Vector3 DoorAt(int k) => new Vector3((float)RC.DrumX[k], (float)RC.LoftY, (float)RC.ScreenZ);

        // The door whose floor that is, or -1.
        static int InDoor(Vector3 p)
        {
            for (int k = 0; k < RC.DrumCount; k++) if (Flat(p - DoorAt(k)).sqrMagnitude < RC.DrumRadius * RC.DrumRadius) return k;
            return -1;
        }

        // True: nothing else steers now.
        bool OnDoors(ref PawnInput input, double T)
        {
            var round = course.Chapel;
            if (round == null) return false;
            var p = hips - course.Origin;
            float rim = (float)(RC.ScreenZ + RC.DrumRadius);
            if (Mathf.Abs(p.y - course.Book.Stand - (float)RC.LoftY) > .8f || p.z < (float)RC.FacadeZ - DoorsBefore || p.z > rim + .2f || Mathf.Abs(p.x) > (float)RC.LoftHalf + .3f)
            {
                if (device == Device.Doors)
                {
                    if (!ground && T - lastGround < 1.0) return true;
                    TellDoor(p.z > rim ? "through" : "away", p, T);
                    LeaveDoors();
                }
                return false;
            }
            int on = InDoor(p);
            // (behind the screen beside them there is nothing for it to do)
            if (on < 0 && p.z > (float)RC.ScreenZ)
            {
                if (device == Device.Doors) TellDoor("through", p, T);
                LeaveDoors();
                return false;
            }
            if (!Engage(Device.Doors, T, "회전문으로 들어가기")) return false;
            if (T - deviceFrom > DoorsFor) { TellDoor("long", p, T); LeaveDoors(DoorsOff); return false; }
            loose = false;
            Waiting = false;
            int seed = round.Seed;
            if (on >= 0)
            {
                door = on;
                if (RC.DrumTurns(T, seed, on)) { Waiting = true; return true; }      // (it carries whoever stands on it)
                var at = DoorAt(on);
                if (p.z > at.z)
                {
                    // out, by the middle of its opening
                    course.Doorways.Leave(this);
                    var way = new Vector3(at.x + Mathf.Clamp(p.x - at.x, -.7f, .7f) * .6f, 0f, rim + 1f) - p;
                    Move(ref input, Flat(way).normalized * WayMap.SprintTop, true);
                    return true;
                }
                StandIn(ref input, on, p, T);
                return true;
            }
            if (door < 0 || T >= doorAsk)
            {
                doorAsk = T + .3;
                door = SoonestDoor(seed, p, T);
            }
            // to the front of it, in when it stands
            var front = DoorAt(door);
            float ahead = (float)RC.FacadeZ - p.z, aside = Mathf.Abs(p.x - front.x);
            bool shut = RC.DrumTurns(T + ahead / 3.2, seed, door) || RC.DrumUntil(T, seed, door) < DoorShuts + ahead / 3.2;
            if (!shut && (aside < 1.1f || ahead > 0f && aside < 1.1f + ahead * .8f)) { StandIn(ref input, door, p, T); return true; }
            Waiting = shut;
            int seat = Mathf.Max(0, course.Doorways.Of(door, this, T));
            StandBy(ref input, course.Origin + AtHeight(new Vector3(front.x + ((seat + 1) % 3 - 1) * .85f, 0f, (float)RC.FacadeZ - .7f - seat / 3 * .8f), p.y), Vector3.forward, WayMap.SprintTop, .3f);
            ClaimDoor(door, T);
            return true;
        }

        // Its place in the compartment towards the court, and there till the door turns.
        void StandIn(ref PawnInput input, int k, Vector3 p, double T)
        {
            int seat = ClaimDoor(k, T);
            Waiting = true;
            StandBy(ref input, course.Origin + AtHeight(DoorAt(k) + DoorSeats[Mathf.Max(0, seat)], p.y), Vector3.forward, WayMap.SprintTop, .25f);
        }

        int ClaimDoor(int k, double T)
        {
            var seats = course.Doorways;
            int seat = seats.Of(k, this, T);
            for (int i = 0; seat < 0 && i < seats.Each; i++) if (seats.Open(k, i, this, T)) seat = i;
            if (seat >= 0) seats.Take(k, seat, this, T);
            return seat;
        }

        // The door that has carried it through the soonest.
        int SoonestDoor(int seed, Vector3 p, double T)
        {
            int best = 0;
            double least = double.MaxValue;
            for (int k = 0; k < RC.DrumCount; k++)
            {
                double at = T + Flat(DoorAt(k) + DoorSeats[0] - p).magnitude / 3.2, until = RC.DrumUntil(at, seed, k);
                if (RC.DrumTurns(at, seed, k)) { at += RC.DrumTurnSeconds - RC.DrumSince(at, seed, k) + .01; until = RC.DrumUntil(at, seed, k); }
                if (until < DoorShuts) { at += until + RC.DrumTurnSeconds + .01; until = RC.DrumUntil(at, seed, k); }
                double secs = at + until - T + (course.Doorways.Free(k, this, T) == 0 ? 2 * RC.DoorEvery : 0) - (k == door ? .6 : 0);
                if (secs < least) { least = secs; best = k; }
            }
            return best;
        }
    }
}
