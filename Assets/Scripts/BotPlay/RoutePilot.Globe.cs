using System;
using ChessFight.RagdollLab;
using UnityEngine;
using Dome = ChessFight.BotPlay.RouteCourse.Globe;

namespace ChessFight.BotPlay
{
    // Over the floor of the observatory's great globe (RouteCourse.Globe.cs): to the shadow it is to be in as the lamp flares, along
    // with it till that is over, and on to the next one or out by the far gate. Who would not be in one in time stays before the
    // gate. In the shade with time to spare it has time for the others.
    public sealed partial class RoutePilot
    {
        const double GlobeFor = 90.0, GlobeOff = 8.0, GlobeLook = .25;
        const float GlobeMeet = .35f, GlobeLead = .1f;    // s before the flare it goes along with its shadow from; that it looks ahead then
        const float GlobeIdle = 1.6f;                 // s till then, from which it has time for the others
        const float GlobeLies = 1.4f;                 // s a leap with a dive takes, till it is up again
        int globeTo = Dome.Never;
        Vector2 globeOwn;
        double globeLook, globeBurns, globeGot;

        void LeaveGlobe(double off = 0.0)
        {
            if (device != Device.Globe) return;
            course.Orrery.Leave(this);
            globeTo = Dome.Never;
            globeLook = 0;
            Release(Device.Globe, off);
        }

        void TellGlobe(string what, Vector3 p, double T, float left = 0f, float spare = 0f) =>
            world.Line("route_globe")?.S("bot", name).S("what", what).I("to", globeTo).F("s", (float)(T - deviceFrom), "0.#").F("flare", (float)(globeBurns - T), "0.##").F("left", left, "0.#").F("spare", spare, "0.##")
                 .F("sta", breath, "0.##").V("own", p).End();

        // Pressed against the little step at either gate: over it.
        void OverStep(ref PawnInput input, double T, ref bool jumped)
        {
            if (!ground || Flat(vel).magnitude > .8f || T < globeGot - 1.0) { globeGot = T; return; }
            if (T - globeGot < .25) return;
            globeGot = T + .4;
            input.jump = jumped = true;
        }

        // True: nothing else steers now.
        bool OnGlobe(ref PawnInput input, double T, double gap, ref bool dived, ref bool jumped)
        {
            var g = course.Orrery;
            if (g == null) return false;
            bool at = device == Device.Globe;
            if (at && bounding && Hopping(ref input, T, gap, ref dived, ref jumped)) return true;
            var p = g.In(hips + Vector3.down * course.Book.Stand);
            bool over = g.Over(p);
            if (over || !g.On(p))
            {
                if (at) { TellGlobe(over ? "over" : "off", p, T); LeaveGlobe(); }
                return false;
            }
            if (!at && bounding || !Engage(Device.Globe, T, "행성 그림자를 따라 건너기")) return false;
            if (T - deviceFrom > GlobeFor) { TellGlobe("long", p, T); LeaveGlobe(GlobeOff); return false; }
            var q = new Vector2(p.x, p.z);
            double b = g.Burns(T);
            bool burning = T >= b;
            float pace = exhausted ? 2.4f : Mathf.Lerp(2.6f, 3.35f, breath * 3f);
            if (Math.Abs(b - globeBurns) > .5) { globeBurns = b; globeTo = Dome.Never; globeLook = 0; }
            if (!burning && (T >= globeLook || T < globeLook - 1.0) && (globeTo < 0 || globeTo == g.Gate || b - T > .4))
            {
                globeLook = T + GlobeLook * (.8 + .4 * rng.NextDouble());
                float left = g.Next(q, T, pace, this, globeTo, out int to, out float spare);
                if (to >= 0 && to < g.Planets)
                {
                    if (to != globeTo || b - T > .9) globeOwn = g.Spot(q, T, to, pace, this);
                    g.Take(this, to, globeOwn);
                }
                else g.Leave(this);
                if (to != globeTo) { globeTo = to; TellGlobe(to == Dome.Out ? "out" : to == g.Gate ? "waits" : "shade", p, T, left, spare); }
            }
            if (globeTo == Dome.Never) { Waiting = true; globeGot = T; return true; }   // (knocked down, and up again while it burns: that one is over for it)
            if (globeTo == g.Gate)
            {
                // before the gate, clear of the light, till the flare is over
                var wait = Spaced(g.At(new Vector2(-g.Radius - .75f, Mathf.Clamp(q.y, -2.6f, 2.6f))));
                Waiting = true;
                globeGot = T;
                loose = b + g.Burn - T > GlobeIdle;
                StandBy(ref input, wait, g.Way(Vector2.right), WayMap.SprintTop);
                return true;
            }
            if (globeTo == Dome.Out)
            {
                var door = g.Door(q);
                float d = (door - q).magnitude;
                if (T + GlobeLies < b && HopTo(ref input, g.At(door + new Vector2(1.6f, 0f)), d + 1.6f, T, ref dived, ref jumped)) return true;
                Move(ref input, Apart(Flat(g.Way(door + new Vector2(.6f, 0f) - q)).normalized * WayMap.SprintTop), true);
                OverStep(ref input, T, ref jumped);
                return true;
            }
            double meet = b - GlobeMeet;
            if (T < meet)
            {
                // to where the shadow will be
                var to = g.Place(globeTo, globeOwn, meet);
                float d = (to - q).magnitude, time = (float)(meet - T);
                if (d > 4.5f && T + GlobeLies + Mathf.Max(0f, d - 5.5f) / pace < meet && HopTo(ref input, g.At(to), d, T, ref dived, ref jumped)) return true;
                if (d < .5f || d < 1.2f && time > d / 1.5f + .3f)
                {
                    Waiting = true;
                    globeGot = T;
                    loose = time > GlobeIdle;
                    StandBy(ref input, g.At(to), Flat(g.Way(g.Place(globeTo, globeOwn, meet + .1) - to)).normalized, WayMap.RunTop, .35f);
                    return true;
                }
                Move(ref input, Apart(Flat(g.Way(to - q)).normalized * (d / Mathf.Max(.05f, time) > 2f || exhausted ? WayMap.SprintTop : WayMap.RunTop)), true);
                OverStep(ref input, T, ref jumped);
                return true;
            }
            // along with it
            globeGot = T;
            Vector2 on = g.Place(globeTo, globeOwn, T + GlobeLead), goes = (g.Place(globeTo, globeOwn, T + 2f * GlobeLead) - on) / GlobeLead;
            Move(ref input, Vector3.ClampMagnitude(Flat(g.Way(goes + (on - goes * GlobeLead - q) * 4f)), WayMap.SprintTop), true);
            return true;
        }
    }
}
