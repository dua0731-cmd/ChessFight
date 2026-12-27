using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Its turn at a wall (WallTurns): it takes hold when nobody is near enough to be floored by it, and stands in line while it
    // is somebody else's turn. Twelve bots stood 40 to 70 s at the foot of the kitchen's wall before that, floored again and
    // again by whoever got a hand on it (12-24).
    public sealed partial class RoutePilot
    {
        const int WallSoon = 24;                      // looks: a wall this near a piece's start is waited for at that start
        const double RoomWait = 5.0, TurnWait = 20.0; // s it waits for the room round its hold (a person may stand there for good), for its turn
        const float RowWide = .95f;                   // m between those in line
        const float LineReach = .5f;                  // m from its place in it that will do
        double queueFrom = -1, roomFrom = -1, turnLine;
        double queueSeen = -1;                        // when it last stood in line, or for its breath, at a wall further along its piece
        Vector3 backTo, backOf;
        int backAs;
        double backLook = -1;

        // The next wall the piece goes up, if the hands take it soon after the look it is at (-1: none).
        int WallAhead(int soon)
        {
            for (int i = ActAfter(row); i < clip.Acts.Length && clip.Acts[i].Row - row <= soon; i++)
                if (clip.Acts[i].Climbs) return clip.Acts[i].Wall - row <= soon + 8 ? i : -1;
            return -1;
        }

        // How many are before it there (0: its turn), and is there room round the hold?
        int Before(int i, double T, out Vector3 hold, out Vector3 into, out bool room)
        {
            course.Wall(clip, clip.Acts[i], t0, T, out hold, out into);
            int n = world.Walls.Ask(this, hold, into, Flat(hips - hold).magnitude, T);
            var me = Me?.Pawn;
            // (after 1.5 s one that stands a little way off is near no more: since 12-27 a body takes hold in a quarter of a second instead of
            // at once and floors nobody there. Whoever's turn it was waited five seconds before that, one after the other)
            room = n == 0 && world.Walls.Free(this, hold, me, T);
            if (room) roomFrom = -1;
            else if (n == 0 && (roomFrom < 0 || T - roomFrom > RoomWait + 2.0)) roomFrom = T;
            if (n == 0 && !room && T - roomFrom > RoomWait) room = true;
            if (RouteCourse.Explain && !room && T > turnLine)
            {
                turnLine = T + 1.0;
                world.Line("route_turn")?.S("bot", name).I("before", n).I("piece", clip.Index).V("hold", hold - course.Origin).V("pos", hips - course.Origin).S("near", WallTurns.Who(hold, me, course.Origin)).End();
            }
            return n;
        }

        // On its way to a piece that begins at a wall: true while it waits for its turn or for the room.
        bool Lines(ref PawnInput input, int i, Vector3 start, float d, float left, double T, float dt)
        {
            int before = Before(i, T, out var hold, out var into, out bool room);
            if (before == 0 && (room || d > .6f))
            {
                queueFrom = -1;
                // (sooner than it had meant to: nobody is before it now)
                float soon = d > .5f ? d / 2.8f : 0f;
                if (left > soon + .3f && course.Plain(clip)) { t0 = T + soon - row * Step; Later(); }
                return false;
            }
            if (queueFrom < 0) queueFrom = T;
            if (Sidewards(i, T)) return true;
            if (T - queueFrom > TurnWait) return false;
            if (left < .12f)
            {
                t0 = T + (before == 0 ? .12 : .12 + d / 2.8) - row * Step;
                if (!course.Plain(clip) && !course.Still(clip, row, t0, 100)) { Closed++; Drop("late_start"); return true; }
                Later();
            }
            Waiting = true;
            WaitSeconds += dt;
            Intent = "벽 차례 기다리기";
            if (Dodge(ref input, clip, T)) return true;   // (the king's banner floored its whole line every eight seconds, 12-25)
            WaitBy(ref input, before == 0 ? start : InLine(hold, into, before - 1, T), T, 1f, 2.5f, LineReach);
            return true;
        }

        // It has not the breath yet for the wall its piece begins at: not at the wall's foot meanwhile, where nobody else gets by it.
        bool Rested(ref PawnInput input, Vector3 start, double T, float dt)
        {
            int i = WallAhead(WallSoon);
            if (i < 0) return false;
            course.Wall(clip, clip.Acts[i], t0, T, out var hold, out var into);
            if (Flat(start - hold).magnitude > WallTurns.Room + .2f) return false;
            Waiting = true;
            WaitSeconds += dt;
            Intent = "숨 고르기";
            if (Dodge(ref input, clip, T)) return true;
            WaitBy(ref input, InLine(hold, into, world.Walls.Line(hold, this, T), T), T, 1f, 2.5f, LineReach);
            return true;
        }

        // A wall that goes by the clock (the wardrobe's robes come past every two seconds, the rampart's ladders are pushed off
        // every twelve): each has a moment of its own there, 1.6 s from the next one's (RouteCourse.Crowd), so nobody need stand
        // at the hold before that. Nine bots did, all at the one place, and 75 times in three minutes whoever took hold went
        // down with them (12-24). True while it keeps behind.
        double noRoom = -1;

        bool Keeps(ref PawnInput input, int i, Vector3 start, float d, float left, double T, float dt)
        {
            int before = Books(i, T, out var hold, out var into);
            float walk = d / 2.8f + .3f;
            if (before == 0 && left <= walk)
            {
                // (a run-up before it: whoever stands there is told to clear out 1.3 s before the hands come to it, and at the start
                // had had a tenth of a second for that. Every tray of the banquet's waiters went by with nobody on it, 12-24)
                bool late = t0 + clip.Acts[i].Wall * Step - T > .8;
                if (left > .3f || late || WallTurns.Free(hold, Me?.Pawn)) { if (left <= .3f) noRoom = -1; return false; }
                // (somebody lies there still: a later one - but not for ever)
                if (noRoom < 0 || T - noRoom > 12.0) noRoom = T;
                if (T - noRoom > RoomWait) return false;
                Closed++;
                Drop("no_room");
                return true;
            }
            if ((before > 0 || left > walk + FaceSoon) && Sidewards(i, T)) return true;
            if (left < .15f) { Closed++; Drop("late_start"); return true; }
            Waiting = true;
            WaitSeconds += dt;
            Intent = "벽 차례 기다리기";
            if (Dodge(ref input, clip, T)) return true;
            WaitBy(ref input, InLine(hold, into, before == 0 ? 0 : before - 1, T), T, 1f, 2.5f, LineReach);
            return true;
        }

        // It says when and where it takes hold of act i's wall: how many do sooner.
        int Books(int i, double T, out Vector3 hold, out Vector3 into)
        {
            var a = clip.Acts[i];
            double take = t0 + a.Wall * Step;
            // (a part that comes past: where it will be then; one it rides on itself: where that is now)
            int r = a.Wall;
            while (r > row && clip.R[r].Kind != RouteBook.On.Mover && !clip.R[r].Stands) r--;
            course.Wall(clip, a, t0, clip.R[r].Kind == RouteBook.On.Mover ? T : Mathf.Max((float)(take - T), 0f) + T, out hold, out into);
            return world.Walls.Book(this, hold, into, take, T);
        }

        // At a wall further along the piece it is on, the same. (What goes by the clock would be gone by then: it goes on and
        // takes its chance.)
        bool Awaits(ref PawnInput input, int i, double T)
        {
            int before = Before(i, T, out var hold, out var into, out bool room);
            var place = course.Place(clip, row, T);
            bool open = before == 0 && room;
            if (open && (queueFrom < 0 || Flat(place - hips).magnitude < .5f || Flat(hold - hips).magnitude < .6f)) { queueFrom = -1; return false; }
            if (queueFrom < 0) queueFrom = T;
            queueSeen = T;
            if (Sidewards(i, T)) return true;
            if (T - queueFrom > TurnWait || !course.Plain(clip) && !course.Still(clip, row, T + .1 - row * Step, 100)) return false;
            OnTime(T);
            Later();
            Waiting = true;
            Intent = "벽 차례 기다리기";
            if (Dodge(ref input, clip, T)) return true;
            // (its turn, and room: to its place, all the way. It stood where it was as near enough, .8 m off and closer to the wall than
            // that, which was not near enough to go on: it was first in the wardrobe's line for twenty seconds, and five others
            // waited for it, 12-25)
            if (open) GoTo(ref input, place, 2.5f);
            else WaitBy(ref input, before == 0 ? place : InLine(hold, into, before - 1, T), T, 1f, 2.5f, LineReach);
            return true;
        }

        // Still in line there (or getting its breath back), however far behind the wall its place is. (Asked at the wall's foot alone, it
        // stepped back to its place, on to the wall, and back to its place, twice a second, till it was given up as pushed aside, 12-25.)
        bool Lingers(ref PawnInput input, RagdollPawn pawn, double T)
        {
            if (!ground || T - queueSeen > .25 || act >= clip.Acts.Length || !clip.Acts[act].Climbs) return false;
            if (!(restSince >= 0 && Rests(ref input, pawn, act, T)) && !(clip != null && queueFrom >= 0 && Awaits(ref input, act, T))) return false;
            asideSince = -1;
            rowSince = T;
            return true;
        }

        // Where the k-th in line stands: three in a row behind the one whose turn it is, on the side it is on, where there is
        // floor all round and nothing comes down; where it stands already for as long as that will do. (Where there was no such
        // place it was to stand where it was just then, and ran round and round after that at 2 m/s on the fountain's rims, 12-25.)
        Vector3 InLine(Vector3 hold, Vector3 into, int k, double T)
        {
            bool same = T < backLook + 1.0 && T > backLook - 1.0 && (backOf - hold).sqrMagnitude < .09f;
            if (same && T < backLook && backAs == k) return backTo;
            backLook = T + .35;
            backOf = hold;
            backAs = k;
            bool afloat = clip != null ? clip.R[row].Kind == RouteBook.On.Mover : stood != null ? stood.R[stood.R.Length - 1].Kind == RouteBook.On.Mover : riding;
            var stands = StopsAt;
            stands.y = hips.y;
            var before = same && !afloat && Flat(backTo - hips).magnitude < 3f ? backTo : stands;
            before.y = hips.y;
            var d = Flat(hips - hold);
            float on = Vector3.Dot(d, into);
            d = d.sqrMagnitude > .02f ? d.normalized : -into;
            if (on > -.3f * d.magnitude)
            {
                d -= into * (Vector3.Dot(d, into) + .3f);
                d = d.sqrMagnitude > .01f ? d.normalized : -into;
            }
            var by = clip ?? stood ?? about;
            var me = Me;
            k = Mathf.Clamp(k, 0, 11);
            float behind = Flat(before - hold).magnitude - WallTurns.Room - .2f - k / 3 * RowWide;
            float best = (behind < 0f ? -behind : .3f * behind) + InPlace(before);
            backTo = best < float.MaxValue || same && ground && course.Foothold(before) ? before : stands;
            best -= .35f;
            for (int back = k / 3; back < 6 && best > (back == k / 3 ? 0f : 1f); back++)
                for (int i = 0; i < 7; i++)
                {
                    float turn = (i + 1) / 2 * 30f * (((i + seed) & 1) == 0 ? 1f : -1f);
                    var q = hold + Quaternion.AngleAxis(turn, Vector3.up) * d * (WallTurns.Room + .2f + back * RowWide);
                    q.y = hips.y;
                    if (Vector3.Dot(q - hold, into) > .1f) continue;
                    float cost = (i + 1) / 2 * .2f + (back - k / 3) * .3f;
                    if (cost >= best || (cost += InPlace(q)) >= best) continue;
                    best = cost;
                    backTo = q;
                }
            if (RouteCourse.Explain && T > turnLine)
            {
                turnLine = T + 1.0;
                world.Line("route_line")?.S("bot", name).S("intent", Intent).I("k", k).V("hold", hold - course.Origin).V("pos", hips - course.Origin).V("to", backTo - course.Origin).F("cost", Mathf.Min(best, 99f), "0.#").End();
            }
            return backTo;

            // What speaks against a place (infinite: it is none).
            float InPlace(Vector3 q)
            {
                if (world.Walls.Near(q, this, T, out _, out _)) return float.MaxValue;
                float cost = 0f;
                foreach (var o in world.Bots)
                    if (o != me && o.Pawn != null && o.Pawn.Hips != null && (o.Pawn.Hips.position - q).sqrMagnitude < .75f * .75f) { cost = 1f; break; }
                if (afloat) return course.Decked(hips, q) ? cost : float.MaxValue;
                if (!course.Broad(q)) { if (!course.Foothold(q)) return float.MaxValue; cost += .6f; }
                return course.Walk(hips, q) && (by == null || course.ClearSpot(by, q, T, 1.5f) >= 1.5f) ? cost : float.MaxValue;
            }
        }

        // A place it means to stand at, or where somebody else is about to take hold near it: behind all of them.
        Vector3 StandBack(Vector3 want, double T) => world.Walls.Near(want, this, T, out var at, out var into) ? InLine(at, into, world.Walls.Line(at, this, T) - 1, T) : want;
    }
}
