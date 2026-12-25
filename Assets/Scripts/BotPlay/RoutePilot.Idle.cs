using System.Reflection;
using ChessFight.RagdollLab;
using UnityEngine;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // Standing about, and getting under way again, as people do it (12-25). Somebody who waits stops more or less where he meant to
    // and stands there till it is time. The bots went on stepping to and fro for the last hand's breadth, turned back for the first
    // place of a way they had run past already, and stood at that for the half second they were early: they turned on their heel 22
    // times a minute where people do 6, and came to a halt 18 times for people's 10 (Tools/BotBench/motion.py).
    public sealed partial class RoutePilot
    {
        const float IdleReach = 1.5f, IdleSlack = .4f;  // m from the place it is to wait at that will do as well; and so much more once it stands
        const float IdleAfloat = .3f;                   // the same on a part that moves
        const float IdleRoom = .62f;                    // m to whoever stands there already
        const float Trails = .085f;                     // s a body goes on for, at the speed it has, once its keys are let go of (.26 m from 3 m/s, .06 m from 1; measured 12-25)
        double idleSeen = -1, idleLook;
        bool idling, idleFits;
        string idleNot = "";                            // what kept it from standing where it was, for the log (Whereabouts)

        // Its own speed over what it stands on, and where that takes it if it lets go of its keys now.
        Vector3 OwnVel => Flat(vel) - carried;
        Vector3 StopsAt => hips + OwnVel * Trails;

        static readonly FieldInfo CarryField = typeof(RagdollPawn).GetField("carryVel", BindingFlags.Instance | BindingFlags.NonPublic);
        Vector3 carried;                                // what it stands on moves it by, m/s

        void SeeCarry(RagdollPawn pawn) => carried = CarryOf(pawn, vel);

        static Vector3 CarryOf(RagdollPawn pawn, Vector3 v) =>
            pawn.Grounded && CarryField != null && Mathf.Abs(pawn.GroundSpeed - Flat(v).magnitude) > .02f ? Flat((Vector3)CarryField.GetValue(pawn)) : Vector3.zero;

        // How it runs, over what it stands on.
        public static Vector3 Runs(RagdollPawn pawn)
        {
            var v = pawn.Hips.linearVelocity;
            return Flat(v) - CarryOf(pawn, v);
        }

        // It is getting out of something's way just now: no time to lose (PawnRushBotRunner.Hand.cs).
        public bool Flees { get; private set; }

        // To a place, and still there. (Steered by where it was just then it ran past every place it was to stop at, turned back, and
        // past it again: a second and three turns for a step aside of 70 cm.)
        const float Settle0 = .05f, Settle1 = .1f, Settles = 10f;   // m from it that it lets go, starts again from; m/s for a metre to go
        const float StopNear = 1f, StopPace = .9f, StopBeside = .26f;   // m and m/s: runs past a place as near as that; how far beside it (75 degrees)
        Vector3 settledAt;
        bool settled;

        void GoTo(ref PawnInput input, Vector3 at, float speed)
        {
            var q = Flat(at - StopsAt);
            float d = q.magnitude;
            settled = d < (settled && (at - settledAt).sqrMagnitude < .01f ? Settle1 : Settle0);
            settledAt = at;
            if (settled) { input.move = Vector3.zero; return; }
            // (it runs past it, on either side: first it stops. Steering for it all the while it ran round and round it, for a second
            // and a half on the wardrobe's scissors as they began to open under it, 12-25)
            var own = OwnVel;
            float pace = own.magnitude;
            if (ground && d < StopNear && pace > StopPace && Vector3.Dot(own, q) < StopBeside * pace * d) { input.move = Vector3.zero; input.aim = q / d; return; }
            var want = q / d * Mathf.Min(speed, Settles * d);
            if (ground) want = Eased(want, stood != null ? course.Carries(stood, stood.R.Length - 1, now) : Vector3.zero);
            Move(ref input, want, d > 1f);
        }

        // Waits by a place for so long: where it has come to a stop near it, else there.
        void WaitBy(ref PawnInput input, Vector3 place, double T, float secs, float speed = 2.5f, float reach = IdleReach)
        {
            if (!Idles(ref input, place, T, secs, reach)) GoTo(ref input, place, speed);
        }

        // A device's place to wait at, while others are before it or what it is for is away: near enough will do, and there it stays
        // though its place moves by less than a step. (To the very place, and after it at every change in the line: up to five turns
        // a bot at every device, 12-25.)
        const float StandReach = .3f, StandKeeps = .6f;
        double standSeen = -1;

        void StandBy(ref PawnInput input, Vector3 at, Vector3 face, float speed = WayMap.RunTop, float keeps = StandKeeps)
        {
            bool was = now >= standSeen && now - standSeen < .25;
            if (!ground || Flat(at - StopsAt).magnitude > (was ? keeps : StandReach)) { standSeen = -1; GoTo(ref input, at, speed); return; }
            standSeen = now;
            input.move = Vector3.zero;
            input.sprint = false;
            input.aim = face;
        }

        // True: it stands where it is.
        bool Idles(ref PawnInput input, Vector3 place, double T, float secs, float reach = IdleReach)
        {
            bool was = idling && T - idleSeen < .25;
            idling = false;
            idleNot = "air";
            if (!ground) return false;
            bool afloat = riding || (clip != null && row > 0 ? clip.R[row].Kind : stood != null ? stood.R[stood.R.Length - 1].Kind : On.Ground) == On.Mover;
            var at = StopsAt;
            if (afloat) reach = Mathf.Min(reach, IdleAfloat);
            idleNot = "far";
            if (Flat(place - at).magnitude > (was ? reach + (afloat ? .1f : IdleSlack) : reach)) return false;
            if (!afloat)
            {
                if (T >= idleLook || T < idleLook - 1.0)
                {
                    idleLook = T + (was ? .25 : .08);
                    idleFits = Fits(at, T, secs, was);
                }
                if (!idleFits) { idleNot = fitsNot; return false; }
            }
            idleNot = "";
            idling = true;
            idleSeen = T;
            input.move = Vector3.zero;
            input.sprint = false;
            return true;
        }

        // It has all but stopped, or will before it is off the floor there.
        bool Steady(double T)
        {
            return ground && (OwnVel.magnitude < 1f || course.Broad(StopsAt));
        }

        // Floor all round, nothing that comes over it, nobody's hands about to take hold there, and nobody who had it before.
        string fitsNot = "";

        bool Fits(Vector3 at, double T, float secs, bool was)
        {
            fitsNot = "edge";
            if (!course.Broad(at)) return false;
            fitsNot = "hands";
            if (world.Walls.Near(at, this, T, out _, out _)) return false;
            fitsNot = "struck there";
            var by = clip ?? stood ?? about;
            float calm = Mathf.Min(secs, was ? 1.2f : 2.4f);
            if (by != null && calm > 0f && course.ClearSpot(by, at, T, calm) < calm - .01f) return false;
            if (was) return true;
            fitsNot = "taken";
            var self = Me;
            foreach (var b in world.Bots)
            {
                if (b == self || b.Pawn == null || b.Pawn.Hips == null) continue;
                var q = b.Pawn.Hips.position - at;
                if (Mathf.Abs(q.y) < 1.2f && q.x * q.x + q.z * q.z < IdleRoom * IdleRoom) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ not back for what lies behind

        const int CutFar = 60, CutTimed = 16;           // looks further on along the piece that it may go to at once; on one that has its time
        const int CutClear = 9;                         // looks it is in line before a leap
        const float CutPace = 3.2f, CutLeast = .12f;    // m/s; s that has to save
        const float CutBend = .7f;                      // m of a detour that is worth cutting while it runs along the piece
        double cutLook;

        // What turning round for a place costs, s, by the way it runs just now.
        float TurnTakes(Vector3 to)
        {
            float v = Flat(vel).magnitude, d = to.magnitude;
            return v < 1f || d < .2f ? 0f : .22f * (1f - Vector3.Dot(Flat(vel) / v, to / d)) * Mathf.Min(1f, v / 3f) * Mathf.Min(1f, d);
        }

        // s it takes to a place that far off over open floor (the longer ways by jumping and diving, RoutePilot.Hops.cs).
        static float Takes(float d) => d < 3f ? d / CutPace : 3f / CutPace + (d - 3f) / 4f;

        // The place further along its piece that it is sooner at than by way of the next one, over floor (-1: none). On a piece that
        // has its time: one that it is at no later than that time, and that is a good place to wait for it.
        int Ahead(double T, float least, float bend)
        {
            if (!ground || T < cutLook && T > cutLook - 1.0 || clip.R[row].Kind != On.Ground) return -1;
            cutLook = T + .12;
            bool plain = course.Plain(clip);
            int a = act;
            while (a < clip.Acts.Length && course.Level(clip, a)) a++;
            int stop = Mathf.Min(row + (plain ? CutFar : CutTimed), a < clip.Acts.Length ? clip.Acts[a].Row - CutClear : clip.R.Length - 1);
            var here = Flat(course.Place(clip, row, T) - hips);
            float cost = Takes(here.magnitude) + TurnTakes(here), most = least, way = here.magnitude;
            int to = -1;
            for (int j = row + 1; j <= stop && clip.R[j].Kind != On.Mover; j++)
            {
                way += Flat(clip.R[j].P - clip.R[j - 1].P).magnitude;
                if ((j - row) % 3 != 0 || clip.R[j].Kind != On.Ground) continue;
                var q = course.Place(clip, j, T) - hips;
                if (Mathf.Abs(q.y) > .5f) break;
                q.y = 0f;
                float d = q.magnitude, takes = Takes(d);
                if (!plain && T + takes + .1 > t0 + j * Step) continue;
                float gain = cost + (plain ? (j - row) * Step : (way - here.magnitude) / CutPace) - takes - TurnTakes(q);
                if (gain <= most || way - d < bend) continue;
                most = gain;
                to = j;
            }
            // (straight there over the floor, or half as far on)
            for (int pass = 0; to > row + 2 && pass < 2; pass++, to = row + (to - row) / 2)
            {
                if (clip.R[to].Kind != On.Ground) continue;
                var at = course.Place(clip, to, T);
                if (!course.Walk(hips, at) || !course.WayClear(hips, at, T)) continue;
                if (plain) return to;
                double there = T + Takes(Flat(at - hips).magnitude);
                float wait = (float)(t0 + to * Step - there);
                if (course.ClearSpot(clip, at, there, wait + .1f) >= wait) return to;
            }
            return -1;
        }

        // On its way to the piece: to the place of it that it is soonest at.
        bool Shorten(double T)
        {
            int to = Ahead(T, CutLeast, 0f);
            if (to < 0) return false;
            row = to;
            act = ActAfter(row);
            rowWas = -1;
            startRun = startBack = 0f;
            return true;
        }

        // ------------------------------------------------------------------ along a line

        const int SeesNear = 3, SeesFar = 6;            // looks ahead of the piece's clock that it is steered for
        double seesLook;
        bool seesFar;

        // How far ahead: a good step where there is floor all the way there and beside it, and nothing it has to come to exactly. (For
        // where the person was three looks later it took every corner square, and the first place of each piece to the hand's
        // breadth before it turned into it: it swerved 34 times a minute where people do 21, 12-25.)
        int Sees(double T)
        {
            const int Exact = SeesFar + 5;              // looks before a leap from which it goes where that sets off
            int a = ActAfter(row), last = clip.R.Length - 1, over = row + SeesFar - last;
            if (!ground || a < clip.Acts.Length && clip.Acts[a].Row - row < Exact) return SeesNear;
            // (over the end of it into the next one, if that follows at once)
            var next = over > 0 && legs.Count > 0 && legs[0].From == 0 && StartsSoon() ? legs[0].C : null;
            if (over > 0 && (next == null || over >= next.R.Length || next.Acts.Length > 0 && next.Acts[0].Row + last - row < Exact)) return SeesNear;
            if (T >= seesLook || T < seesLook - 1.0)
            {
                seesLook = T + .1;
                seesFar = false;
                bool floor = true;
                for (int j = row; j <= Mathf.Min(last, row + SeesFar) && floor; j++) floor = clip.R[j].Kind == On.Ground;
                for (int j = 0; next != null && j <= over && floor; j++) floor = next.R[j].Kind == On.Ground;
                if (floor)
                {
                    var to = over > 0 ? course.Place(next, over, T) : course.Place(clip, row + SeesFar, T);
                    seesFar = Mathf.Abs(to.y - hips.y) < .4f && course.Walk(hips, to) && course.Foothold((hips + to) * .5f);
                }
            }
            return seesFar ? SeesFar : SeesNear;

            bool StartsSoon() => course.AnyTime(clip, legs[0].C) || legs[0].T0 - (t0 + last * Step) < .15;
        }

        const float SeesLeast = .9f, SeesMost = 2.4f;   // m on along the way that it runs for
        const float PaceLeast = 2.3f;                   // m/s it runs at where the person dawdled

        // Nothing moves near the piece and its next leap is a while off: it runs along it as somebody who looks where he goes.
        bool Follows(double T) => ground && course.Plain(clip) && clip.R[row].Kind == On.Ground && row + 3 < clip.R.Length
            && (act >= clip.Acts.Length || clip.Acts[act].Row - row > CutClear);

        // For a place a stride or two on along it, at the pace the person went there at. (By where the person was three looks later it
        // was forever a hand's breadth beside that or past it, and steered back: a dive that slid further than the person's, 12-25.)
        Vector3 Along(double T)
        {
            int last = clip.R.Length - 1, stop = act < clip.Acts.Length ? Mathf.Min(last, clip.Acts[act].Row) : last, k = row;
            float far = Mathf.Clamp(Flat(vel).magnitude * .4f, SeesLeast, SeesMost), path = 0f, secs = 0f;
            var at = course.Place(clip, k, T);
            while (k < stop && (k == row || Flat(at - hips).magnitude < far))
            {
                float step = Flat(clip.R[k + 1].P - clip.R[k].P).magnitude;
                if (step > .04f) { path += step; secs += Step; }
                at = course.Place(clip, ++k, T);
            }
            float d = Flat(at - hips).magnitude, pace = Mathf.Clamp(secs > .1f ? path / secs : 0f, PaceLeast, 3.6f);
            if ((clip.R[row].Keys & RouteBook.Sprint) != 0) pace = 3.6f;
            if (k >= stop && d < far)
            {
                if (stop < last || clip.Goal) at += Way(clip, stop) * (far - d);
                else if (legs.Count > 0 && legs[0].From == 0 && course.AnyTime(clip, legs[0].C))
                {
                    // (over into the next one)
                    var c = legs[0].C;
                    for (int j = 0; j < c.R.Length && c.R[j].Kind == On.Ground && (j == 0 || Flat(at - hips).magnitude < far); j++) at = course.Place(c, j, T);
                }
                else pace = Mathf.Min(pace, Mathf.Max(.6f, Settles * (d - pace * Trails)));
            }
            var to = Flat(at - hips);
            return to.magnitude > .05f ? to.normalized * pace : Vector3.zero;
        }
    }
}
