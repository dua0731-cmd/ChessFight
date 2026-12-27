using System;
using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using Tread = ChessFight.BotPlay.RouteCourse.Tread;

namespace ChessFight.BotPlay
{
    // Back to its way on foot (R1152, 12-25). Down off the banquet hall's trays, or behind a counter, no piece begins that one could
    // walk straight to: it goes round what stands in between, on to what a jump gets on and over a gap, as anybody does who has come
    // down beside the course (RouteCourse.Home.cs finds that way), and the first piece it can join on it has it again. Before, the
    // eyes had it there and it hopped about on the spot. -botRouteNoHome: as before.
    public sealed partial class RoutePilot
    {
        public static readonly bool NoHome = Array.IndexOf(BotPlayConfig.Args, "-botRouteNoHome") >= 0;

        const float HomeAt = .42f;                    // m from a place of its way it is at
        const int HomeAhead = 16;                     // places further on that it looks straight at
        const double HomeSlow = 3.5;                  // s to one place, and the walk there: it does not get on
        const double HomeLater = 6.0;                 // s till it looks again where there was no way
        const double HomeStill = 2.5;                 // s it stands and looks for one at the most
        const float HomeFly = .62f;                   // s of a running jump that count for a gap's width

        RouteCourse.WayHome home;
        int stride, homeBlind;                        // the place of its way it goes to; looks in a row that did not see it
        bool homeRun;                                 // it has had its run-up for the gap before it
        double homeFrom, homeSeen = -1, strideAt, homeLook, homeNext = -1, homeJump = -1;
        readonly List<(Vector3 at, float cost)> shunned = new List<(Vector3, float)>();
        public int Homes, HomeStuck;

        // It has looked at all the floor it can get to and nowhere on it does a piece begin: behind the drill yard's wall, on the
        // ground outside the kitchen's, in the menagerie's back court (12-27). Nobody walks back from there; what a person does is
        // hold R (PawnRushBotRunner.Unstick.cs).
        const float NoWayOff = 25f;                   // m from where it looked: put back meanwhile
        double nowaySince = -1;
        Vector3 nowayAt;

        /// <summary>Seconds since it found that no way leads back from where it is (0: one does, or it has not looked yet).</summary>
        public float NoWayFor => nowaySince < 0 || now < nowaySince || (hips - nowayAt).sqrMagnitude > NoWayOff * NoWayOff ? 0f : (float)(now - nowaySince);

        // (not at the brink of a hole in the book: there it only looks for what lies beyond)
        void NoWay(bool sure, double T)
        {
            if (!sure || beyond >= 0f) { nowaySince = -1; return; }
            if (NoWayFor <= 0f) nowaySince = T;
            nowayAt = hips;
        }

        bool Homing => home != null && home.Done && home.Way.Count > 0;

        // (a jump, a drop or a gap comes next: no time for a skill)
        bool HomeBusy => Homing && (!ground || Special(stride) || Special(stride + 1));

        bool Special(int i) => i < home.Way.Count && home.Way[i].By != Tread.Walk;

        // At the near bank of a hole in the book (RouteCourse.Holes.cs): only what is on the far side is of use from here, the
        // pieces behind it lead no further than this place.
        const float BrinkOff = 15f;                   // m from where it stood there: shoved or fallen back, any piece will do again
        float beyond = -1f;                           // a piece on the far side has fewer seconds left than that (-1: not at a hole)
        Vector3 brinkAt;
        double brinkLook;

        void AtBrink(Clip bank, double T)
        {
            world.Line("route_brink")?.S("bot", name).I("piece", bank.Index).F("left", course.ToGo(bank), "0.#").B("stood", bank == stood).V("pos", hips - course.Origin).End();
            beyond = course.Beyond(bank);
            brinkAt = hips;
            stood = null;
            searching = patient = deadEnd = false;
            looksRound = 0;
            idleSince = T - .7;
            HomeReset();
            homeNext = -1;
        }

        void HomeReset()
        {
            home = null;
            stride = homeBlind = 0;
            homeRun = false;
        }

        // A piece has it again.
        void HomeOver(double T)
        {
            if (Homing) world.Line("route_home_end")?.S("bot", name).F("secs", (float)(T - homeFrom), "0.#").I("stride", stride).I("of", home.Way.Count).I("meant", home.Piece).I("piece", clip != null ? clip.Index : -1).V("pos", hips - course.Origin).End();
            HomeReset();
        }

        bool Homeward(ref PawnInput input, double T, ref bool dived, ref bool jumped)
        {
            if (NoHome) return false;
            if (home == null)
            {
                if (!ground || T < homeNext) return false;
                home = course.Homewards(hips, Like, shunned, beyond >= 0f ? beyond : float.MaxValue);
                homeFrom = T;
            }
            bool fresh = !home.Done;
            if (fresh)
            {
                Intent = "돌아갈 길 찾기";
                long t0 = HostBotCost.Now;
                course.Seek(home);
                HostBotCost.Inside("home_seek", t0);
                if (!home.Done) return T - homeFrom < HomeStill;
                world.Line("route_home")?.S("bot", name).F("secs", home.Secs, "0.#").I("strides", home.Way.Count).I("piece", home.Piece).I("looked", home.Looked).F("took", (float)(T - homeFrom), "0.##").V("pos", hips - course.Origin).End();
            }
            if (home.Way.Count == 0)
            {
                // (or somebody had looked about there in vain just before: till 12-27 one stood that out, up to eight seconds at a time,
                // on its way back by a way of no steps)
                if (RouteCourse.Explain && home.Looked > 0 && home.Looked < 9) world.Line("route_home_why")?.S("bot", name).S("why", course.WhyNone(hips)).V("pos", hips - course.Origin).End();
                NoWay(home.Barren, T);
                HomeReset();
                homeNext = T + HomeLater;
                return false;
            }
            if (fresh)
            {
                nowaySince = -1;
                Homes++;
                stride = homeBlind = 0;
                homeRun = false;
                strideAt = homeSeen = T;
                homeLook = 0;
                // (moved on meanwhile: from here, then)
                if (Flat(home.Start - hips).sqrMagnitude > 2.25f) { HomeReset(); return true; }
            }
            if (T - homeSeen > .3) { strideAt = T; homeLook = 0; homeRun = false; }
            homeSeen = T;
            var way = home.Way;
            Intent = "길로 돌아가기";
            if (!ground)
            {
                // over a gap, up on to something or off an edge: on to where it means to come down
                if (T - lastGround > 1.6) { HomeReset(); return false; }
                Move(ref input, Vector3.ClampMagnitude(Flat(way[Mathf.Min(stride, way.Count - 1)].At - hips) / .22f, 3.6f), true);
                return true;
            }
            for (int j = Mathf.Min(way.Count - 1, stride + 4); j >= stride; j--)
            {
                if (Flat(way[j].At - hips).magnitude > HomeAt || Mathf.Abs(way[j].At.y - hips.y) > .3f) continue;
                stride = j + 1;
                strideAt = T;
                homeLook = 0;
                homeRun = false;
                break;
            }
            if (stride >= way.Count)
            {
                // (there, and no piece will have it: to another one next time)
                if (T - strideAt > 1.2)
                {
                    bad.TryGetValue(home.Piece, out float b);
                    bad[home.Piece] = Mathf.Min(8f, b + 4f);
                    HomeReset();
                }
                return true;
            }
            var next = way[stride];
            float d = Flat(next.At - hips).magnitude;
            if (T - strideAt > HomeSlow + d / 2.5f)
            {
                HomeStuck++;
                world.Line("route_home_stuck")?.S("bot", name).S("by", next.By.ToString()).V("at", next.At - course.Origin).V("pos", hips - course.Origin).End();
                if (shunned.Count >= 12) shunned.RemoveAt(0);
                shunned.Add((next.At, 5f));
                HomeReset();
                return true;
            }
            switch (next.By)
            {
                case Tread.Walk: return Along(ref input, T, ref dived, ref jumped);
                case Tread.Leap: Over(ref input, next.At, T, ref jumped); return true;
                case Tread.Up:
                {
                    var to = Flat(next.At - hips) / Mathf.Max(d, .01f);
                    Move(ref input, to * 3.2f, true);
                    if (d < .95f && T - homeJump > .6 && (Vector3.Dot(Flat(vel), to) > 1.2f || T - strideAt > .4)) { input.jump = jumped = true; homeJump = T; }
                    return true;
                }
                default: Move(ref input, Flat(next.At - hips) / Mathf.Max(d, .01f) * 2.5f, false); return true;
            }
        }

        // Straight at the furthest place of it that it sees.
        bool Along(ref PawnInput input, double T, ref bool dived, ref bool jumped)
        {
            var way = home.Way;
            if (T >= homeLook)
            {
                homeLook = T + .15;
                if (course.Parted(hips, way[stride].At, T)) { HomeReset(); return true; }   // (gone since)
                if (course.Walk(hips, way[stride].At)) homeBlind = 0;
                else if (++homeBlind > 4) { HomeReset(); return true; }   // (shoved away: from here anew)
                for (int j = stride + 1; j < way.Count && j <= stride + HomeAhead && way[j].By == Tread.Walk && course.Walk(hips, way[j].At) && !course.Parted(hips, way[j].At, T); j++) { stride = j; strideAt = T; homeBlind = 0; }
            }
            var at = way[stride].At;
            float d = Flat(at - hips).magnitude;
            if (HopTo(ref input, at, d, T, ref dived, ref jumped)) return true;
            // (through it, unless something else than walking comes after it)
            if (stride + 1 < way.Count && way[stride + 1].By == Tread.Walk && d > .05f) Move(ref input, Flat(at - hips) / d * 3.6f, true);
            else GoTo(ref input, at, 3.6f);
            return true;
        }

        // A gap: a few steps back for the run it takes, and over it from the edge.
        void Over(ref PawnInput input, Vector3 to, double T, ref bool jumped)
        {
            var edge = stride > 0 ? home.Way[stride - 1].At : home.Start;
            var over = Flat(to - edge);
            float len = Mathf.Max(.1f, over.magnitude), fast = Mathf.Clamp(len / HomeFly, 1.5f, 3.5f);
            var dir = over / len;
            if (!homeRun)
            {
                var from = edge - dir * RouteCourse.RunNeed(fast);
                homeRun = Vector3.Dot(Flat(vel), dir) >= fast - .4f || Flat(from - hips).magnitude < .3f || !course.Walk(hips, from);
                if (!homeRun) { GoTo(ref input, from, 3f); return; }
            }
            var q = Flat(to - hips);
            Move(ref input, q.normalized * 3.6f, true);
            if (Vector3.Dot(q, dir) <= len + .15f && T - homeJump > .6) { input.jump = jumped = true; homeJump = T; }
        }
    }
}
