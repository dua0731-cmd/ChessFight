using System;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Through the king's cabinet's rolling shelves (RouteCourse.Shelves.cs): to the first aisle it can be through before that closes
    // - the one that is open, or the one the handwheels are about to open - along the shelves to it, in as it opens, and out with a
    // dive where there is the room. While nothing is open there is time for the others.
    public sealed partial class RoutePilot
    {
        const float FileFrom = 2.6f, FileTo = 21.3f, FileMiddle = 1.4f;   // m along the course from which, and to which it goes by them, and how far aside it may be then
        const float FileIn = .3f, FileOut = .4f;      // m before the shelves' front that it is in the aisle; behind them that it is out
        const float FileWait = .95f, FileRow = .9f;   // m before them that it waits, and from one row of those to the next
        const float FileEdge = .6f, FileElbow = .85f; // m a body keeps off a shelf's side, and off the next body
        const float FileEarly = .2f, FileSpare = .3f; // s before the shelves stand still that one may be in; that it wants to be out before they roll
        const float FileIdle = 1.4f;                  // s till it has to run, from which it has time for the others
        const double FilesFor = 60.0, FilesOff = 6.0;
        int fileBank = -1;
        float fileX;
        double fileLook;

        void LeaveFiles(double off = 0.0)
        {
            if (device != Device.Shelves) return;
            fileBank = -1;
            Release(Device.Shelves, off);
        }

        void TellFile(string what, int i, Vector3 p, double T) =>
            world.Line("route_shelf")?.S("bot", name).S("what", what).I("bank", i).F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End();

        // True: nothing else steers now.
        bool OnShelves(ref PawnInput input, double T, double gap, ref bool dived, ref bool jumped)
        {
            var s = course.Files;
            if (s == null) return false;
            bool at = device == Device.Shelves;
            if (at && bounding && Hopping(ref input, T, gap, ref dived, ref jumped)) return true;
            var p = s.In(hips);
            float feet = p.y - course.Book.Stand;
            bool through = p.z > FileTo;
            if (p.z < FileFrom || through && (!at || Mathf.Abs(p.x) < FileMiddle || p.z > FileTo + 1.6f) || Mathf.Abs(p.x) > s.Side + .5f || feet < -.5f || feet > 1.6f)
            {
                if (at) { TellFile(through ? "through" : "off", fileBank, p, T); LeaveFiles(); }
                return false;
            }
            if (!at && bounding || !Engage(Device.Shelves, T, "구르는 책장 지나가기")) return false;
            if (T - deviceFrom > FilesFor) { LeaveFiles(FilesOff); return false; }
            loose = false;
            int i = 0;
            while (i < s.Count && p.z > s.Back(i) + FileOut) i++;
            if (i != fileBank) { fileBank = i; fileLook = 0; }
            if (i == s.Count)
            {
                // past both: to the belt, the only way on
                FileRun(ref input, s, new Vector3(Mathf.Clamp(p.x, -1f, 1f), p.y, FileTo + .5f), p, T, ref dived, ref jumped);
                return true;
            }
            float front = s.Front(i), back = s.Back(i), pace = exhausted ? WayMap.RunTop : WayMap.SprintTop * .97f;
            long step = s.Step(i, T);
            if (p.z > front - FileIn)
            {
                // in it: on and out, or back out if it is hardly in and will not be through
                float aisle = s.Aisle(i, step), next = s.Aisle(i, step + 1), left = (float)(s.Shuts(i, step) - T);
                if (left < 0f && Mathf.Abs(p.x - next - s.Wide * .5f) < Mathf.Abs(p.x - aisle - s.Wide * .5f)) { aisle = next; left = 99f; }
                float on = back + FileOut - p.z, off = p.z - front + FileIn;
                bool goes = on / pace < left || off / WayMap.RunTop > left;
                float aside = Mathf.Clamp(p.x, aisle + FileEdge, aisle + s.Wide - FileEdge) - p.x;
                if (goes && left < on / pace + .5f && HopTo(ref input, s.Out(new Vector3(p.x + aside, p.y, back + 2.5f)), on + 2f, T, ref dived, ref jumped)) return true;
                Move(ref input, s.Way(new Vector3(Mathf.Clamp(aside * 3f, -2f, 2f), 0f, goes ? WayMap.SprintTop : -WayMap.RunTop)), goes);
                return true;
            }
            // which aisle, and from when on it runs for it
            float x = p.x, there = 0f;
            double opens = T;
            for (int n = 0; n < 5; n++, step++)
            {
                float aisle = s.Aisle(i, step);
                x = Mathf.Clamp(fileX, aisle + FileEdge, aisle + s.Wide - FileEdge);
                there = Mathf.Sqrt((x - p.x) * (x - p.x) + (front - p.z) * (front - p.z)) / pace;
                opens = s.Opens(i, step) - FileEarly;
                if (Math.Max(T + there, opens) + (back - front + FileOut) / pace + FileSpare < s.Shuts(i, step)) break;
            }
            float start = s.Aisle(i, step);
            if (T >= fileLook)
            {
                fileLook = T + .3;
                fileX = FilePlace(s, start, front, p);
                x = Mathf.Clamp(fileX, start + FileEdge, start + s.Wide - FileEdge);
            }
            double run = opens - there;
            if (T < run - .15)
            {
                // not yet: before where it will open, one behind the other
                var wait = new Vector3(x, p.y, front - FileWait);
                wait.z -= FileRow * FileAhead(s, wait, p);
                float far = Flat(wait - p).magnitude;
                Waiting = far < .6f;
                loose = run - T > FileIdle;
                if (far > 4f && FileRun(ref input, s, FileRound(s, wait, p), p, T, ref dived, ref jumped)) return true;
                StandBy(ref input, s.Out(FileRound(s, wait, p)), s.Way(Vector3.forward), far > 1.5f ? WayMap.SprintTop : WayMap.RunTop, .35f);
                return true;
            }
            bool aligned = p.x > start + FileEdge * .8f && p.x < start + s.Wide - FileEdge * .8f;
            FileRun(ref input, s, FileRound(s, aligned ? new Vector3(Mathf.Lerp(p.x, x, .5f), p.y, back + 1.6f) : new Vector3(x, p.y, front - .55f), p), p, T, ref dived, ref jumped);
            return true;
        }

        // At a run, thrown along where there is the room.
        bool FileRun(ref PawnInput input, RouteCourse.Shelves s, Vector3 to, Vector3 p, double T, ref bool dived, ref bool jumped)
        {
            var at = s.Out(to);
            float d = Flat(at - hips).magnitude;
            if (HopTo(ref input, at, d, T, ref dived, ref jumped)) return true;
            Move(ref input, Apart(Flat(at - hips).normalized * WayMap.SprintTop), true);
            return true;
        }

        // Out of the door first, before it turns off to one side.
        static Vector3 FileRound(RouteCourse.Shelves s, Vector3 to, Vector3 p)
        {
            float half = s.Door - .55f;
            return p.z < s.DoorEnd + .1f && Mathf.Abs(to.x) > half ? new Vector3(Mathf.Clamp(to.x, -half, half), to.y, s.DoorEnd + .6f) : to;
        }

        // How many stand before a place already, nearer to the shelves than it is.
        int FileAhead(RouteCourse.Shelves s, Vector3 place, Vector3 p)
        {
            int n = 0;
            float own = Flat(place - p).magnitude;
            foreach (var b in world.Bots)
            {
                if (b.Pawn == null || b.Pawn == me || b.Pawn.Hips == null) continue;
                var q = s.In(b.Pawn.Hips.position);
                if (Mathf.Abs(q.x - place.x) < FileElbow * .6f && q.z > place.z - 1.6f && q.z < place.z + .8f && Flat(q - place).magnitude < own - .1f) n++;
            }
            return Mathf.Min(n, 2);
        }

        // Its own place across an aisle: the nearest that nobody else is nearer to.
        float FilePlace(RouteCourse.Shelves s, float aisle, float front, Vector3 p)
        {
            float best = p.x, least = float.MaxValue;
            for (float x = aisle + FileEdge; x <= aisle + s.Wide - FileEdge + .01f; x += (s.Wide - 2f * FileEdge) / 3f)
            {
                float cost = Mathf.Abs(x - p.x);
                foreach (var b in world.Bots)
                {
                    if (b.Pawn == null || b.Pawn == me || b.Pawn.Hips == null) continue;
                    var q = s.In(b.Pawn.Hips.position);
                    if (Mathf.Abs(q.x - x) < FileElbow * .7f && q.z > front - 3f && q.z < front + 1f && Mathf.Abs(q.x - x) < Mathf.Abs(p.x - x)) cost += 1.2f;
                }
                if (cost < least) { least = cost; best = x; }
            }
            return best;
        }
    }
}
