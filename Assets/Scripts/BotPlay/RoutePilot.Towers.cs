using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.RookRampartBuilder;
using R = ChessFight.PawnRush.RookRampartTimes;
using Siege = ChessFight.BotPlay.RouteCourse.SiegeTowers;

namespace ChessFight.BotPlay
{
    // Over the rampart's lower ward with a siege tower (RouteCourse.Towers.cs). On the outer wall's walk it waits for the trip that
    // sets it down on the middle wall first, going by the clock and by who is in line before it; aboard, it goes up the three
    // ladders one after another, each taken hold of when nobody is near enough to be thrown down by that, and over the bridge
    // when there is time enough before it goes up again.
    public sealed partial class RoutePilot
    {
        const float TowersFrom = B.GateX1 + 1.2f, TowersTo = 32.4f;       // x of the walk it waits on: past the last trapdoor, before the round tower
        const float TowerFoot = -2.25f;               // z from a tower's middle: where one stands to take hold (it is open behind, at -3)
        const float TowerHoldZ = -2.05f, TowerClear = 1.4f;   // the hold itself; nobody that near then
        const float TowerStep = 1.7f, TowerStorey = 4.4f, TowerOut = 2.3f;   // s: from one to the next at a ladder, for a ladder and the way to the next, from the last over the bridge
        const float TowerBreath = .36f;               // of a whole breath: a ladder takes 2.6 s of climbing
        const float TowerAhead = .6f;                 // s before a tower stands: near enough to step over
        const double TowersFor = 110.0, TowersOff = 8.0;
        static readonly Vector2[] TowerDeck = { new Vector2(.08f, -2.15f), new Vector2(1.08f, -2.15f), new Vector2(2.08f, -2.15f), new Vector2(.2f, -1.1f), new Vector2(1.2f, -1.1f), new Vector2(2.2f, -1.1f), new Vector2(.2f, 0f), new Vector2(1.2f, 0f) };
        int towerLine = -1;                           // the trip it waits for (SiegeTowers.Trips)
        double towerHold = -1, towerNext;             // since when it takes hold; not before then again
        double towerIn = -1;                          // since when it stands at a ladder's foot

        void LeaveTowers(double off = 0.0)
        {
            if (device != Device.Towers) return;
            course.Siege.Leave(this);
            towerLine = -1;
            towerHold = towerIn = -1;
            Release(Device.Towers, off);
        }

        // True: nothing else steers now.
        bool Towers(ref PawnInput input, RagdollPawn pawn, double T)
        {
            var s = course.Siege;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int k = Siege.On(p, feet, T);
            bool walk = k < 0 && p.x > TowersFrom && p.x < TowersTo && p.z < Siege.Quay + .1f && p.z > B.Face1 + B.Parapet && Mathf.Abs(feet - B.W1) < .6f;
            if (k < 0 && !walk)
            {
                if (device == Device.Towers && feet > B.W2 - .4f) world.Line("route_tower")?.S("bot", name).S("what", "over").F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End();
                LeaveTowers();
                return false;
            }
            if (!Engage(Device.Towers, T, "공성탑 타기")) return false;
            if (T - deviceFrom > TowersFor && walk) { LeaveTowers(TowersOff); return false; }
            if (walk) { AwaitTower(ref input, s, p, T); return true; }
            var q = new Vector3(p.x - B.SiegeX[k], feet, p.z - Siege.Z(k, T));
            if (pawn.Climbing || pawn.ToppingOut)
            {
                s.Leave(this);
                towerLine = -1;
                towerHold = towerIn = -1;
                input.grab = true;
                input.aim = Vector3.forward;
                input.move = pawn.ToppingOut ? Vector3.forward * .3f : OverOnLadder(p) ? Vector3.zero : Vector3.forward;
                return true;
            }
            if (!ground) { input.aim = Vector3.forward; return true; }
            int f = Siege.Floor(feet);
            if (f == Siege.Top || q.z > Siege.Half) OffTower(ref input, s, k, q, T);
            else UpTower(ref input, pawn, s, k, f, q, p, T);
            return true;
        }

        // On the walk: which trip, and its place in that one's line at the edge.
        void AwaitTower(ref PawnInput input, Siege s, Vector3 p, double T)
        {
            int best = -1, tower = 0, before = 0;
            double least = double.MaxValue, docks = 0;
            for (int k = 0; k < B.SiegeX.Length; k++)
                for (int j = 0; j < 2; j++)
                {
                    long trip = Siege.Trip(k, T) + j;
                    int line = k * 2 + (int)(trip & 1);
                    double at = Siege.Docks(k, trip);
                    int n = line == towerLine ? s.Trips[line].At(this, T) : s.Trips[line].Count;
                    var foot = new Vector2(B.SiegeX[k] + (n == 0 ? Siege.LadderX[0] : TowerDeck[Mathf.Min(n, TowerDeck.Length) - 1].x) - p.x, Siege.Quay + Siege.Half + TowerFoot - p.z);
                    float way = foot.magnitude / 2.4f + .15f;
                    if (T + way > at + R.Boarding || n > TowerDeck.Length) continue;    // (gone, or full)
                    double up = System.Math.Max(T + way, at - .2) + n * TowerStep + 3f * TowerStorey + TowerOut;
                    double over = System.Math.Max(up, at + Siege.Lands + 1.2) + (up > at + Siege.Lifts + .3 ? R.SiegeCycle : 0f) - (line == towerLine ? 2.0 : 0.0);
                    if (over >= least) continue;
                    least = over;
                    best = line;
                    tower = k;
                    before = n;
                    docks = at;
                }
            if (best < 0) { Waiting = true; return; }
            if (best != towerLine)
            {
                s.Leave(this);
                towerLine = best;
                before = s.Trips[best].At(this, T);
            }
            bool stands = T > docks - TowerAhead;
            Vector3 to;
            if (before == 0) to = new Vector3(B.SiegeX[tower] + Siege.LadderX[0], p.y, stands ? Siege.Z(tower, T) + TowerFoot : Siege.Quay - .5f);
            else
            {
                var d = TowerDeck[Mathf.Min(before, TowerDeck.Length) - 1];
                to = new Vector3(B.SiegeX[tower] + d.x, p.y, stands ? Siege.Z(tower, T) + d.y : Siege.Quay - .6f - (d.y - TowerDeck[0].y));
            }
            if (!stands)
            {
                Waiting = true;
                if (Flat(to - p).magnitude < .12f) { input.aim = Vector3.forward; return; }
            }
            GoTo(ref input, course.Origin + to, WayMap.RunTop);
        }

        // On one of its lower floors: up the next ladder, or a place out of the way of whoever does.
        void UpTower(ref PawnInput input, RagdollPawn pawn, Siege s, int k, int f, Vector3 q, Vector3 p, double T)
        {
            RouteLine line;
            if (f == 0)
            {
                int trip = k * 2 + (int)(Siege.Trip(k, T + TowerAhead) & 1);
                if (trip != towerLine) { s.Leave(this); towerLine = trip; }
                line = s.Trips[trip];
            }
            else
            {
                if (towerLine >= 0) { s.Leave(this); towerLine = -1; }
                line = s.Steps[k * 2 + f - 1];
            }
            int n = line.At(this, T);
            float lx = Siege.LadderX[f], side = Mathf.Sign(lx);
            var o = course.Origin + new Vector3(B.SiegeX[k], p.y, Siege.Z(k, T));
            if (n > 0)
            {
                towerHold = towerIn = -1;
                Waiting = true;
                var d = f == 0 ? TowerDeck[Mathf.Min(n, TowerDeck.Length) - 1] : new Vector2((n % 2 == 1 ? .1f : 1.1f) * side, -.5f + .95f * ((n - 1) / 2));
                var place = new Vector3(d.x, 0f, d.y);
                if (f == 0 && q.z > -1.7f && d.y < -1.9f && q.x < lx + .75f) place = new Vector3(lx + 1.2f, 0f, -.9f);    // (not through the ladder)
                if (Flat(place - q).magnitude < .15f) { input.aim = Vector3.forward; return; }
                GoTo(ref input, o + place, WayMap.RunTop);
                return;
            }
            // round the hatch it came up by, and round the ladder to where one stands before it
            float dx = lx - q.x;
            if (towerHold < 0)
            {
                Vector3 to;
                if (f > 0 && q.x * side < -.3f) to = new Vector3(0f, 0f, -.5f);
                else if (q.z > -1.7f) to = new Vector3(lx - side * .95f, 0f, -2f);
                else to = new Vector3(lx, 0f, TowerFoot);
                if (Mathf.Abs(dx) > .14f || q.z > -1.9f || q.z < TowerFoot - .4f) { towerIn = -1; GoTo(ref input, o + to, WayMap.RunTop); return; }
                if (towerIn < 0) towerIn = T;
                Waiting = true;
                input.aim = Vector3.forward;
                bool alone = NobodyAt(course.Origin + new Vector3(B.SiegeX[k] + lx, B.Floors[f] + course.Book.Stand, Siege.Z(k, T) + TowerHoldZ), TowerClear);
                if (Vector3.Dot(Flat(pawn.Facing).normalized, Vector3.forward) < .8f) { input.move = Vector3.forward * .3f; return; }
                if (T < towerNext || breath < TowerBreath || !alone && T - towerIn < 5.0) { if (q.z > TowerFoot + .12f) input.move = Vector3.back * .3f; input.aim = Vector3.forward; return; }
                towerHold = T;
            }
            if (T - towerHold > .9) { towerHold = -1; towerNext = T + .3; return; }
            input.grab = true;
            input.aim = Vector3.forward;
            input.move = new Vector3(Mathf.Clamp(dx * 3f, -.4f, .4f), 0f, 1f);
        }

        // On its top floor or its bridge: over it while it is down, or a place before it.
        void OffTower(ref PawnInput input, Siege s, int k, Vector3 q, double T)
        {
            float z = Siege.Z(k, T);
            double left = Siege.Docks(k, Siege.Trip(k, T)) + Siege.Lifts - T;      // s till it goes up again
            float need = (Siege.Half + 2.6f - q.z) / 3.2f;
            if (q.z > Siege.Half - .2f || Siege.Bridge(k, T) < 14f && left > need)
            {
                s.Tops.Leave(this);
                var to = q.z < 1.6f ? new Vector3(Mathf.Clamp(q.x, -1.1f, 1.1f), 0f, 2.6f) : new Vector3(Mathf.Clamp(q.x, -1.5f, 1.1f) - .5f, 0f, q.z + 2f);
                Move(ref input, Flat(to - q).normalized * WayMap.SprintTop, breath > .1f);
                return;
            }
            int seat = s.Tops.Of(k, this, T);
            for (int i = 0; i < (seat < 0 ? Siege.TopSeats : seat); i++)
                if (s.Tops.Open(k, i, this, T)) { s.Tops.Leave(this); seat = i; break; }
            Waiting = true;
            input.aim = Vector3.forward;
            if (seat < 0) return;
            s.Tops.Take(k, seat, this, T);
            var place = new Vector3((seat % 3 - 1) * .95f, 0f, seat < 3 ? 2.2f : 1.2f);
            if (Flat(place - q).magnitude > .15f) GoTo(ref input, course.Origin + new Vector3(B.SiegeX[k] + place.x, 0f, z + place.z), WayMap.RunTop);
        }

        // Somebody right over it on its ladder?
        bool OverOnLadder(Vector3 p)
        {
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var d = o.Hips.position - course.Origin - p;
                if (Mathf.Abs(d.x) < .5f && Mathf.Abs(d.z) < .7f && d.y > .3f && d.y < 1.1f) return true;
            }
            return false;
        }

        bool NobodyAt(Vector3 at, float within)
        {
            foreach (var o in RagdollPawn.All)
                if (o != null && o != me && o.Hips != null && (o.Hips.position - at).sqrMagnitude < within * within) return false;
            return true;
        }
    }
}
