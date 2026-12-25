using ChessFight.RagdollLab;
using UnityEngine;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // What the person layer and the mind ask of a bot on prepared ways (12-24). Till then such a bot had no answer - no map, no
    // node, so "busy" at any time - and the ones that finished every course hardly touched one another: 0.02 grabs a bot a
    // minute for the 0.37 of the planner's, half the skills, no payback at all. WayPilot hands these on.
    public sealed partial class RoutePilot
    {
        // Its piece and the place on it, for the log of its turns (PawnRushBotRunner.Turns.cs).
        public string Whereabouts => Engaged ? "device" : clip == null ? stood == null ? "" : "after " + stood.Index + " " + idleNot
            : going ? $"{clip.Index}:{row} {steers}" : $"{clip.Index}:{row} {Flat(course.Place(clip, row, now) - hips).magnitude:0.0} m off, in {t0 + row * Step - now:0.0} s, {(startRun > 0f ? $"run-up {startRun:0.0} s, " : "")}{(headed ? "headed" : "")} {idleNot}";

        public RouteCourse Course => course;
        public double Now => now;

        // Where its body is while somebody else moves it.
        public void Track(RagdollPawn pawn, double T)
        {
            me = pawn;
            now = T;
            hips = pawn.Hips.position;
            vel = pawn.Hips.linearVelocity;
            ground = pawn.Grounded;
            SeeCarry(pawn);
            exhausted = pawn.Exhausted;
            breath = pawn.Stamina;
            if (ground) { lastGround = T; Foot(); }
        }

        // What keeps it from leaving its line (WayPilot.BusyWhy's numbers): 0 nothing, 1 it has no way at all, 2 it is on
        // something that moves or at a device, 3 in the air or about to be, 6 its next start is due.
        public int Tied(double T)
        {
            if (course == null || me == null) return 1;
            if (Crossing(T)) return bounding || !ground && T - lastGround > .1 ? 3 : 0;
            if (Lost && !leaning) return 1;
            if (Engaged && !loose || gate != null || riding) return 2;
            if (leaping || bounding || hanging || turning || scaling || !ground && T - lastGround > .1) return 3;
            if (clip != null && going)
            {
                if (clip.R[row].Kind != On.Ground) return 2;
                return act < clip.Acts.Length && clip.Acts[act].Row - row < 9 && !course.Needless(clip, act) ? 3 : 0;
            }
            if (stood != null && stood.R[stood.R.Length - 1].Kind != On.Ground) return 2;
            return clip != null && t0 + row * Step - T < .9 && !course.Plain(clip) ? 6 : 0;
        }

        float edgeHere = 99f;
        Vector3 edgeFor;

        // Metres from its own feet to the nearest drop (RouteCourse.BrinkMost: none near).
        public float EdgeHere
        {
            get
            {
                if (course == null) return 99f;
                if (edgeHere > 98f || (edgeFor - hips).sqrMagnitude > .04f) { edgeFor = hips; edgeHere = course.BrinkAt(hips).At; }
                return edgeHere;
            }
        }

        public bool AtEase(double T, bool quiet) => Tied(T) == 0 && EdgeHere >= 1f && (!quiet || course.Quiet(hips, T, 1.5f) >= 1.4f);

        public int CalmWhy(double T)
        {
            int tied = Tied(T);
            return tied != 0 ? tied : EdgeHere < 1f ? 7 : course.Quiet(hips, T, 1.5f) < 1.4f ? 8 : 0;
        }

        // It waits for a start a second and a half off or more, on floor.
        public bool QueueIdle(double T) =>
            Tied(T) == 0 && EdgeHere >= .8f && (Crossing(T) ? Waiting : clip == null ? stood != null : !going && t0 + row * Step - T > 1.5);

        public bool SocialOk(double T) => QueueIdle(T) || Tied(T) == 0 && EdgeHere >= .6f && course.Quiet(hips, T, 1f) >= .9f;

        // Standing till its time comes.
        public bool WaitsOnPlan => Waiting && Tied(now) == 0;

        // Down on to the floor, for a place that is somebody's in the air.
        Vector3 Floored(Vector3 at) => course.Under(at, out var on) ? on : at;

        // The straight way from one place to another is floor, with nothing coming over it.
        public bool OpenLine(Vector3 from, Vector3 to, double T) =>
            course != null && RouteCourse.Room() && course.Clear(from, Mathf.Abs(to.y - from.y) < 1.8f ? Floored(to) : to, T, 3.2f, .8f);

        // The same, whatever comes along there meanwhile.
        public bool Reaches(Vector3 to) => course != null && RouteCourse.Room() && course.Walk(hips, Floored(to));

        // The next steps of a chase: floor, no drop within half a metre of where they lead, nothing coming.
        public bool ShortClear(Vector3 from, Vector3 way, float len, double T, double t)
        {
            if (course == null || !RouteCourse.Room() || !course.Under(from + way * len, out var to)) return false;
            return course.BrinkAt(to).At >= .5f && course.Clear(from, to, T, 3.2f, (float)t);
        }

        // Room for a dive of its own that way, slide and all.
        public bool DiveRoom(Vector3 from, Vector3 way, float len, double T) => course != null && RouteCourse.Room() && course.Lane(from, way, len + .6f, T, 5.2f, .6f, .35f);

        // Which way it is going, a second and a bit on.
        public bool Ahead(out Vector3 way)
        {
            way = overWay;
            if (Crossing(now)) return !Waiting && !bounding;
            way = Vector3.zero;
            if (clip == null || !going || leaping) return false;
            var to = Flat(course.Place(clip, Mathf.Min(row + 24, act < clip.Acts.Length ? clip.Acts[act].Row : clip.R.Length - 1), now) - hips);
            if (to.magnitude < .6f) return false;
            way = to.normalized;
            return true;
        }
    }
}
