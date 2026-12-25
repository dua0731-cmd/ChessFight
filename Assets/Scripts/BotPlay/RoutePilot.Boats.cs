using System;
using ChessFight.RagdollLab;
using UnityEngine;
using Lakes = ChessFight.BotPlay.RouteCourse.Boats;

namespace ChessFight.BotPlay
{
    // Over the water garden's boats (RouteCourse.Boats.cs): along the quay to where a boat comes past, on to it with a run-up, along
    // its deck to where the next lane's comes level, over again, and off the last one on to the gate yard.
    public sealed partial class RoutePilot
    {
        const float BoatEdge = .3f;                   // m before the edge: the jump
        const float BoatRun = .95f;                   // m before the edge: where its run-up begins
        const float BoatNear = .7f, BoatFar = 2f;     // m before it that it may as well begin at, if that is where it stands
        const float BoatAside = .3f;                  // m along the deck that it puts right in the run-up
        const double BoatsFor = 60.0, BoatsOff = 10.0, BoatIdle = 1.6;   // (s to its jump from which it has time for somebody else)
        RouteCourse.Boats.Jump boatNext;
        bool boatHas;
        double boatAsk, boatHop = -1, boatOver;
        float boatDrift;                              // m/s along the lane of what it jumped off
        int boatAt = -2;                              // the lane it stands in (-1: the quay)
        double lastBoard = -1;                        // when it came down on the boat

        void LeaveBoats(double off = 0.0)
        {
            if (device != Device.Boats) return;
            course.Crossing.Leave(this);
            boatHas = false;
            boatHop = -1;
            boatAt = -2;
            Release(Device.Boats, off);
        }

        void TellBoat(string what, int lane, Vector3 p, double T) =>
            world.Line("route_boat")?.S("bot", name).S("what", what).I("lane", lane).F("s", (float)(T - deviceFrom), "0.#").F("over", boatHas ? (float)(boatOver - T) : 0f, "0.#").V("pos", p).End();

        // True: nothing else steers now.
        bool OnBoats(ref PawnInput input, double T, ref bool jumped)
        {
            var s = course.Crossing;
            if (s == null || !s.Going) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int lane = s.On(p, feet, T, out int n, out float l);
            bool quay = lane < 0 && Lakes.AtQuay(p, feet);
            if (device != Device.Boats && lane < 0 && !quay) return false;
            if (!Engage(Device.Boats, T, "배에서 배로 건너가기")) return false;
            if (!ground)
            {
                if (boatHop >= 0 && T - boatHop < 1.4)
                {
                    // on to the next one, which goes on meanwhile (what it jumped off still carries it)
                    float left = Mathf.Max(.12f, Lakes.Flight - (float)(T - boatHop));
                    bool yard = boatNext.Lane == Lakes.Lanes;
                    var to = new Vector3(yard ? p.x : s.X(boatNext.Lane, boatNext.Boat, T + left) + boatNext.To, 0f, yard ? Lakes.YardZ + 1.2f : Lakes.LaneZ(boatNext.Lane) - .35f);
                    var own = Flat(to - p) / left;
                    if (boatAt >= 0) own.x = yard ? 0f : own.x - boatDrift;
                    own.z = Mathf.Max(own.z, 1.5f);
                    Move(ref input, Vector3.ClampMagnitude(own, WayMap.SprintTop), true);
                    return true;
                }
                if (feet < 2.9f || T - lastGround > 1.8) { LeaveBoats(); return false; }
                return true;
            }
            if (Lakes.AtYard(p, feet) && lane < 0) { TellBoat("over", Lakes.Lanes, p, T); LeaveBoats(); return false; }
            if (lane < 0 && !quay || T - deviceFrom > BoatsFor) { LeaveBoats(lane < 0 && !quay ? 0.0 : BoatsOff); return false; }
            if (lane != boatAt)
            {
                if (lane >= 0) { TellBoat("on", lane, p, T); lastBoard = T; }
                boatAt = lane;
                boatHas = false;
                boatAsk = 0;
            }
            if (boatHop >= 0 && T - boatHop > .25) { boatHop = -1; boatHas = false; boatAsk = 0; }
            float edge = lane < 0 ? Lakes.QuayZ : Lakes.LaneZ(lane) + Lakes.DeckZ, dz = edge - p.z;
            bool due = boatHas && boatNext.At - T < .55;
            if (T >= boatAsk && !due || boatHas && T - boatNext.At > .25)
            {
                boatAsk = T + .25;
                // (from the quay's rim it goes back for its run first: four of eighteen that jumped without one went into the water, 12-25)
                float ready = Lakes.Ready(dz) + (lane < 0 && dz < BoatNear ? (BoatRun - dz) / 1.8f + .15f : 0f);
                boatHas = s.Next(p, lane, n, T, ready, this, out var j, out boatOver);
                if (boatHas && (j.Lane != boatNext.Lane || j.Boat != boatNext.Boat || j.Place != boatNext.Place)) s.Leave(this);
                boatNext = j;
            }
            Waiting = true;
            if (!boatHas)
            {
                // (nothing leads over for a while: off the rim, and off what goes in under the tunnel)
                Move(ref input, new Vector3(lane < 0 ? Mathf.Clamp(-p.x, -2f, 2f) * (Mathf.Abs(p.x) > 6f ? 1f : 0f) : Mathf.Clamp(-l, -1f, 1f), 0f, Mathf.Clamp((dz - (lane < 0 ? 2f : Lakes.DeckZ)) * 2f, -1.5f, 1.5f)), false);
                return true;
            }
            s.Take(boatNext, this, T);
            double till = boatNext.At - T;
            loose = lane < 0 && till > BoatIdle;
            float dx = boatNext.From - (lane < 0 ? p.x : l);
            if (till > .18 + Mathf.Max(0f, dz - BoatEdge) / 3f)
            {
                // to where it runs from: anywhere about there (it went back for the last hand's breadth of it after every landing, and
                // steered against its own slide, ten times a crossing, 12-25)
                bool stays = dz > BoatNear && dz < BoatFar;
                var d = new Vector3(Mathf.Abs(dx) < BoatAside ? 0f : dx, 0f, stays ? 0f : dz - BoatRun);
                if (d.magnitude < .12f || lane >= 0 && T - lastBoard < .45 && dz > .35f) { input.aim = Vector3.forward; return true; }
                Move(ref input, Vector3.ClampMagnitude(d * 4f, till > 1.2 ? WayMap.RunTop : WayMap.SprintTop), true);
                return true;
            }
            Waiting = false;
            bool rim = dz < BoatEdge + .08f;
            if (rim && till < .12)
            {
                input.jump = jumped = true;
                boatHop = T;
                boatDrift = lane < 0 ? 0f : s.Speed(lane, n);
                Leaps++;
            }
            float up = rim && till >= .12 ? 0f : WayMap.SprintTop;
            Move(ref input, new Vector3(Mathf.Clamp(dx * 4f, -1.4f, 1.4f), 0f, up), true);
            return true;
        }
    }
}
