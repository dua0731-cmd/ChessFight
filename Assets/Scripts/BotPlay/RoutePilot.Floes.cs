using System;
using ChessFight.RagdollLab;
using UnityEngine;
using Pan = ChessFight.BotPlay.RouteCourse.Floes;
using Face = ChessFight.BotPlay.RouteCourse.Face;

namespace ChessFight.BotPlay
{
    // From the ice pond's jetty over its two rings of floes to the pavilion's roof (RouteCourse.Floes.cs): three abreast at the
    // brink, off as a floe nobody is on comes within a hop; from it on to one of the inner ring as that comes by the other way; from
    // there at the wall with the hands out once the cart's snow is past, and up it on to the roof. Two on one floe tip it, so each
    // has its own.
    public sealed partial class RoutePilot
    {
        const double FloesFor = 75.0, FloesOff = 4.0;
        const float FloesFrom = 16.5f;                // m from the pavilion's middle: from here on it is in the line before the moat
        const float FloeRun = 4f, JettyRun = 3f;      // m/s² a run up to a hop has on a floe, on the jetty's ice (measured, 12-26)
        const float FloeBack = .3f, FloeRim = .66f;   // m behind the middle of its floe that it waits; m before it that it leaves it at the latest
        static readonly float[] floeSoon = { 0f, .1f, .2f, .3f, .4f, .5f, .65f };
        int floeOn = -1, floeTo = -1, floeSeat = -1;
        double floeAt = -1, floeAsk, floeWallAt = -1;
        bool floeHop, floeRuns, floeWall;
        readonly Face floeFace = new Face();

        void LeaveFloes(double off = 0.0)
        {
            if (device != Device.Floes) return;
            course.Pans.Ice.Leave(this);
            course.Pans.Places.Leave(this);
            floeOn = floeTo = floeSeat = -1;
            floeAt = floeWallAt = -1;
            floeHop = floeRuns = floeWall = false;
            Release(Device.Floes, off);
        }

        void TellFloe(string what, Vector3 p, double T) =>
            world.Line("route_floe")?.S("bot", name).S("what", what).I("on", floeOn).I("to", floeTo).I("seat", floeSeat).F("s", (float)(T - deviceFrom), "0.#")
                 .F("deg", course.Pans.Bearing(p), "0").F("r", course.Pans.Radius(p), "0.#").V("vel", vel).V("pos", p).End();

        // True: nothing else steers now.
        bool OnFloes(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var s = course.Pans;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int on = ground ? s.Under(p, feet, T) : -1;
            bool jetty = on < 0 && s.OnJetty(p, feet, FloesFrom);
            if (device != Device.Floes)
            {
                if (on < 0 && !jetty || !Engage(Device.Floes, T, "떠다니는 얼음 밟고 건너기")) return false;
                floeAsk = 0;
            }
            if (T - deviceFrom > FloesFor) { TellFloe("long", p, T); LeaveFloes(FloesOff); return false; }
            Intent = "떠다니는 얼음 밟고 건너기";
            loose = false;
            if (s.OnRoof(p, feet) && !pawn.Climbing)
            {
                // (from here on by the pieces: people run round it with the cart to the bridge)
                TellFloe("roof", p, T);
                faceHeld = false;
                LeaveFloes();
                return false;
            }
            if (floeWall) { AtLattice(ref input, s, pawn, p, T, ref jumped); return true; }
            if (feet < s.Eave - 3.9f || !ground && T - lastGround > 1.8) { TellFloe("off", p, T); LeaveFloes(); return false; }
            if (floeHop)
            {
                float since = (float)(T - floeAt);
                if (!ground || since < .3f)
                {
                    if (ground && since > .08f && since < .2f) input.jump = jumped = true;      // (it did not take: again)
                    FlyFloe(ref input, s, p, T);
                    return true;
                }
                floeHop = false;
                floeOn = on;
                floeTo = -1;
                TellFloe(on >= 0 ? "on" : "missed", p, T);
            }
            if (!ground)
            {
                // (shoved off: to whatever is nearest)
                var to = Nearby(s, p, T);
                Move(ref input, Vector3.ClampMagnitude(Flat(to - p) * 3f - Flat(vel) * .5f, WayMap.SprintTop), true);
                return true;
            }
            if (on >= 0) { OnFloe(ref input, s, on, p, T, ref jumped); return true; }
            if (jetty) { AtMoat(ref input, s, p, T, ref jumped); return true; }
            // (back on the ice round the moat: that is for the pieces)
            LeaveFloes();
            return false;
        }

        // On the jetty: in its place in the line, and off from the brink when a free floe comes within a hop.
        void AtMoat(ref PawnInput input, Pan s, Vector3 p, double T, ref bool jumped)
        {
            floeOn = -1;
            if (floeSeat < 0 || T >= floeAsk || !s.Places.Open(0, floeSeat, this, T))
            {
                floeAsk = T + .4;
                int best = -1;
                float least = float.MaxValue;
                for (int k = 0; k < s.Places.Each; k++)
                {
                    if (!s.Places.Open(0, k, this, T)) continue;
                    // (the next rank up first; in it the nearest)
                    float d = Flat(s.Place(k) - p).magnitude + 3f * (k / 3) - (k == floeSeat ? .5f : 0f);
                    if (d < least) { least = d; best = k; }
                }
                if (best != floeSeat) s.Places.Leave(this);
                floeSeat = best;
            }
            Waiting = true;
            if (floeSeat < 0) { StandBy(ref input, Spaced(hips), s.Over); return; }
            s.Places.Take(0, floeSeat, this, T);
            if (Pan.Front(floeSeat) && s.Before(p) < Pan.Brink + .7f)
            {
                s.AtBrink(floeSeat, this, T);
                if ((floeRuns || !s.Owes(floeSeat, T)) && HopsOn(ref input, s, 0, p, T, s.Before(p) > Pan.Brink - .35f, ref jumped)) return;
            }
            loose = !Pan.Front(floeSeat);
            StandBy(ref input, course.Origin + AtHeight(s.Place(floeSeat), p.y), s.Over, 2.6f, .35f);
        }

        // On a floe: the outer ring's to an inner one, the inner ring's to the wall.
        void OnFloe(ref PawnInput input, Pan s, int on, Vector3 p, double T, ref bool jumped)
        {
            if (on != floeOn) { floeOn = on; floeRuns = false; s.Places.Leave(this); floeSeat = -1; }
            s.Ice.Take(on, 0, this, T);
            Waiting = true;
            var mid = s.At(on, T);
            var o = s.Out(mid);
            float inward = -Vector3.Dot(p - mid, o);          // m from its middle towards the pavilion
            if (Pan.Outer(on)) { if (HopsOn(ref input, s, 1, p, T, inward < .62f, ref jumped)) return; }
            else if (s.Clear(s.Bearing(p) + 3f, T))
            {
                Waiting = false;
                floeWall = true;
                floeWallAt = T;
                floeHop = false;
                TellFloe("wall", p, T);
                AtLattice(ref input, s, me, p, T, ref jumped);
                return;
            }
            // (its own place: a little to the far side, for the run-up to the next hop; the wall is a step away)
            var to = mid + o * (Pan.Outer(on) ? FloeBack : -.1f);
            var own = Flat(to - p);
            Move(ref input, own.magnitude > .12f ? Vector3.ClampMagnitude(own * 4f, 2f) : Vector3.zero, false);
            input.aim = -o;
        }

        // Off to a floe of that ring if one nobody has will be within a hop now, or after the few steps there is still room for.
        bool HopsOn(ref PawnInput input, Pan s, int ring, Vector3 p, double T, bool room, ref bool jumped)
        {
            int best = -1;
            // (while there is still room to run, only with something in hand: every hop from the outer ring that fell short, six of
            // thirty-eight, began in the middle of the floe. And once it runs it goes on with it: stopping at every step that looked
            // a little worse than the last, eight of twenty-four went round on their floes till the match was over. 12-26)
            float soon = 9f, least = float.MaxValue, quick = floeOn >= 0 ? FloeRun : JettyRun;
            Vector3 down = default;
            var under = floeOn >= 0 ? s.Carried(floeOn, p) : Vector3.zero;
            for (int k = Pan.First(ring); k < Pan.End(ring); k++)
            {
                if (Flat(s.At(k, T) - p).sqrMagnitude > 36f || !s.Ice.Open(k, 0, this, T) || Taken(s, k, p, T)) continue;
                for (int i = 0; i < (room ? floeSoon.Length : 1) && floeSoon[i] <= soon; i++)
                {
                    float run = floeSoon[i], most = run > 0f ? Pan.Ease + (floeRuns && k == floeTo ? 1.5f : 0f) : room ? Pan.Ease : Pan.Pull;
                    Vector3 from = p, v = Flat(vel);
                    if (run > 0f)
                    {
                        var way = Flat(s.At(k, T + run + Pan.Air) - p).normalized;
                        v = Vector3.ClampMagnitude(v - under + way * (quick * run), WayMap.RunTop) + under;
                        from = p + (Flat(vel) + v) * (.5f * run);
                        if (floeOn >= 0 && Vector3.Dot(s.At(floeOn, T + run) - from, s.Out(from)) > FloeRim) break;
                    }
                    float needs = s.Needs(k, from, v, T + run, out var to);
                    if (needs >= most || floeSoon[i] == soon && needs >= least) continue;
                    soon = floeSoon[i];
                    least = needs;
                    best = k;
                    down = to;
                }
            }
            if (best < 0) { floeRuns = false; return false; }
            Waiting = false;
            floeTo = best;
            s.Ice.Take(best, 0, this, T);
            if (soon > 0f)
            {
                if (!floeRuns) { floeRuns = true; TellFloe("run", p, T); }
                Move(ref input, Flat(down - p).normalized * WayMap.SprintTop, true);
                return true;
            }
            floeRuns = false;
            floeHop = true;
            floeAt = T;
            input.jump = jumped = true;
            Leaps++;
            TellFloe("hop", p, T);
            FlyFloe(ref input, s, p, T);
            return true;
        }

        // Somebody who has no claim to it stands on it, or is on the way there.
        bool Taken(Pan s, int floe, Vector3 p, double T)
        {
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var q = o.Hips.position - course.Origin;
                if (Flat(q - p).sqrMagnitude > 36f) continue;
                if (s.Under(q, q.y - course.Book.Stand, T) == floe) return true;
            }
            return false;
        }

        void FlyFloe(ref PawnInput input, Pan s, Vector3 p, double T)
        {
            s.Ice.Take(floeTo, 0, this, T);
            float rem = Mathf.Max(.1f, Pan.Air - (float)(T - floeAt));
            var want = Vector3.ClampMagnitude(Flat(s.Nearest(floeTo, p + Flat(vel) * rem, T + rem) - p) / rem, WayMap.SprintTop);
            var ask = want + (want - Flat(vel)) * .7f;
            Move(ref input, ask, ask.magnitude > 2.4f);
            if (want.sqrMagnitude > .04f) input.aim = want.normalized;
        }

        // The nearest thing to come down on.
        Vector3 Nearby(Pan s, Vector3 p, double T)
        {
            var to = s.Place(1);
            float least = Flat(to - p).sqrMagnitude;
            for (int k = 0; k < Pan.Count; k++)
            {
                var at = s.Nearest(k, p, T + .3);
                float d = Flat(at - p).sqrMagnitude;
                if (d < least) { least = d; to = at; }
            }
            return to;
        }

        // At the wall with the hands out, and up it.
        void AtLattice(ref PawnInput input, Pan s, RagdollPawn pawn, Vector3 p, double T, ref bool jumped)
        {
            var into = -s.Out(p);
            floeFace.Into = into;
            floeFace.Top = course.Origin.y + s.Eave + course.Book.Stand;
            Intent = "정자 벽 오르기";
            if (UpFace(ref input, pawn, floeFace, T)) { floeWallAt = T; return; }
            faceHeld = false;
            double since = T - floeWallAt;
            if (since > (ground ? 1.6 : 2.2)) { TellFloe("no hold", p, T); floeWall = false; floeWallAt = -1; return; }
            Move(ref input, into * WayMap.RunTop, false);
            input.aim = into;
            // (off its inner rim; the hands take hold as it comes down again)
            if (ground && T - faceSeen > .5 && (s.Radius(p) < 6.75f || since > .3)) { input.jump = jumped = true; }
            input.grab = since > .15;
        }
    }
}
