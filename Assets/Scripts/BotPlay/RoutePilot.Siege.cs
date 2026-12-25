using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.RookRampartBuilder;
using L = ChessFight.PawnRush.RookRampartTimes;
using Ladders6 = ChessFight.BotPlay.RouteCourse.SiegeLadders;

namespace ChessFight.BotPlay
{
    // Over the rampart's first wall by its siege ladders (RouteCourse.Siege.cs): to the one it is up the soonest by, beside it till
    // it leans on the wall and whoever is before it is up a body's length, and up.
    public sealed partial class RoutePilot
    {
        const double SiegeFor = 50.0, SiegeOff = 8.0, SiegeIdle = 2.5;   // (s to its moment from which it has time for somebody else)
        int siege = -1, siegeRank;
        double siegeAsk, siegeAt;
        float siegeSide = 1f;

        void LeaveSiege(double off = 0.0)
        {
            if (device != Device.Siege) return;
            course.Storm.Riders.Leave(this);
            siege = -1;
            faceHeld = false;
            Release(Device.Siege, off);
        }

        void TellSiege(string what, double T) =>
            world.Line("route_siege")?.S("bot", name).S("what", what).I("ladder", siege + 1).I("rank", siegeRank).F("in", (float)(siegeAt - T), "0.#").F("s", (float)(T - deviceFrom), "0.#")
                 .F("sta", breath, "0.##").V("pos", hips - course.Origin).End();

        // True: nothing else steers now.
        bool OnSiege(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var s = course.Storm;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            if (device != Device.Siege)
            {
                if (!Ladders6.Before(p, feet) || !Engage(Device.Siege, T, "공성 사다리로 올라가기")) return false;
                siege = -1;
                siegeAsk = 0;
                faceHeld = false;
                faceFrom = -1;
            }
            Intent = "공성 사다리로 올라가기";
            if (siege >= 0)
            {
                var f = s.Faces[siege];
                if (!faceHeld && (pawn.Climbing || pawn.ToppingOut)) TellSiege("hold", T);
                if (UpFace(ref input, pawn, f, T)) { s.Take(siege, siegeRank, siegeAt, this, T); return true; }
                if (ground && f.Top - hips.y < .5f) { TellSiege("up", T); WallsDone++; LeaveSiege(); return false; }
                if (faceHeld)
                {
                    if (OffFace(ref input, f, T)) return true;
                    TellSiege("off", T);
                    s.Riders.Leave(this);
                    siege = -1;
                }
            }
            if (!ground) { if (T - lastGround < 1.6) return true; LeaveSiege(); return false; }
            if (!Ladders6.Before(p, feet) || T - deviceFrom > SiegeFor) { LeaveSiege(Ladders6.Before(p, feet) ? SiegeOff : 0.0); return false; }
            bool due = siege >= 0 && siegeAt - T < 1.0;
            if (siege < 0 || T >= siegeAsk && !due || T > siegeAt + .9)
            {
                siegeAsk = T + .4;
                int had = siege;
                if (!s.Best(p, T, this, had, out int i, out int rank, out double at)) { Waiting = true; input.aim = Vector3.forward; return true; }
                if (i != had)
                {
                    s.Riders.Leave(this);
                    siegeSide = p.x >= L.Ladders[i] ? 1f : -1f;
                }
                siege = i;
                siegeRank = rank;
                siegeAt = at;
                s.Take(i, rank, at, this, T);
                if (i != had) TellSiege("take", T);
            }
            s.Take(siege, siegeRank, siegeAt, this, T);
            float till = (float)(siegeAt - T);
            var face = s.Faces[siege];
            var hold = face.At(0, 0f);
            var q = Flat(hold - hips);
            loose = till > SiegeIdle;
            if (till > q.magnitude / 2.6f + .1f || pawn.Stamina < face.Breath && till > -.5f)
            {
                Waiting = true;
                var wait = Ladders6.Wait(siege, siegeRank, siegeSide);
                wait.y = p.y;
                if (Under(s, p, ref wait, T)) GoTo(ref input, course.Origin + wait, WayMap.RunTop);
                else StandBy(ref input, course.Origin + wait, Vector3.forward, keeps: .45f);
                return true;
            }
            // (somebody hangs right over its hold, or takes hold beside it)
            if (world.Walls.Ask(this, hold, face.Into, q.magnitude, T) > 0 || q.magnitude < .8f && !world.Walls.Free(this, hold, pawn, T))
            {
                Waiting = true;
                faceFrom = -1;
                if (q.magnitude < 1.35f) Move(ref input, new Vector3(siegeSide * 1.2f, 0f, -.6f), false);
                input.aim = Vector3.forward;
                return true;
            }
            float along = Vector3.Dot(q, face.Into), aside = (q - face.Into * along).magnitude;
            if (!OnToFace(ref input, pawn, face, hold, along, aside, T, ref jumped)) { siege = -1; s.Riders.Leave(this); }
            return true;
        }

        // On its way to a place on the mound: before a ladder that comes down there first, till it is up again. `to`: where it goes
        // for now.
        static bool Under(Ladders6 s, Vector3 p, ref Vector3 to, double T)
        {
            float way = Mathf.Sign(to.x - p.x), least = float.MaxValue;
            bool stop = false;
            for (int i = 0; i < L.Ladders.Length; i++)
            {
                float ahead = (L.Ladders[i] - p.x) * way;
                if (ahead < -.6f || ahead > Mathf.Abs(to.x - p.x) || p.z < B.LadderFootZ - B.LadderL - 1f && to.z < p.z + 1f) continue;
                float there = Mathf.Max(0f, ahead) / 2.5f;
                if (ahead < Ladders6.Clear - .3f || ahead >= least || !s.Falls(i, T, there - .45f, there + .5f)) continue;
                least = ahead;
                stop = true;
                to = new Vector3(L.Ladders[i] - way * Ladders6.Clear, to.y, p.z);
            }
            return stop && Mathf.Abs(to.x - p.x) > .2f;
        }
    }
}
