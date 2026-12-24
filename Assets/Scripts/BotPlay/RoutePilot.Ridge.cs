using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using K = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.BotPlay
{
    // Along the stables' ridge past the three forge chimneys: a chimney's sparks sweep three metres of the catwalk every few
    // seconds, so up to them, and past in the quiet after a gust. Whoever is blown into the gutter climbs the sweep's ladder
    // there, one at a time, hangs under its top till the sparks above it are over, and goes on.
    public sealed partial class RoutePilot
    {
        const float SparksHalf = K.GustL * .5f + .32f;    // m either side of a chimney a body is in its sparks
        const float RidgeFrom = 45.6f, RidgeX = (B.CatX0 + B.CatX1) * .5f, RidgeRun = 3.3f;
        const float LadderHang = B.RoofY - 1.12f;         // feet on a ladder below its sparks
        const float LadderLast = 1.75f;                   // s from there to clear of them
        const double RidgeFor = 90.0, RidgeOff = 8.0;
        double ladderHold = -1, ladderNext;

        void LeaveRidge(double off = 0.0)
        {
            if (device != Device.Ridge) return;
            foreach (var line in course.Sweeps) line.Leave(this);
            ladderHold = -1;
            Release(Device.Ridge, off);
        }

        // True: nothing else steers now.
        bool Ridge(ref PawnInput input, RagdollPawn pawn, double T)
        {
            if (course.Sweeps == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            bool climbs = pawn.Climbing || pawn.ToppingOut;
            bool walk = feet > B.RoofY - .35f && feet < B.RoofY + 1.2f && p.x > B.CatX0 - .4f && p.x < B.CatX1 + .4f && p.z > RidgeFrom && p.z < StrapsFrom;
            bool gutter = feet > B.EaveY - .5f && p.x > B.EastX0 - .2f && p.z > B.GutterWalls[0] + .2f && p.z < B.TowerZ0 - .1f
                          && (feet < B.RoofY - .35f && p.x < B.CatX0 + .2f || climbs && p.x < B.CatX0 + .7f && feet < B.RoofY + .3f);
            if (!walk && !gutter || climbs && device != Device.Ridge) { LeaveRidge(); return false; }
            if (!Engage(Device.Ridge, T, "굴뚝 불티 지나가기")) return false;
            if (ground && T - deviceFrom > RidgeFor) { LeaveRidge(RidgeOff); return false; }
            if (climbs) { Sweep(ref input, pawn, p, feet, T); return true; }
            if (walk) Walk(ref input, p, T);
            else Gutter(ref input, pawn, p, feet, T);
            return true;
        }

        // Does chimney c blow between those times?
        static bool Blows(int c, double from, double to)
        {
            for (double t = from; t < to; t += .05) if (K.Chimney(c, t) == 2) return true;
            return K.Chimney(c, to) == 2;
        }

        void Walk(ref PawnInput input, Vector3 p, double T)
        {
            foreach (var line in course.Sweeps) line.Leave(this);
            ladderHold = -1;
            if (!ground) { Move(ref input, new Vector3((RidgeX - p.x) * 2f, 0f, 1f), false); return; }
            int c = 0;
            while (c < K.ChimneyZ.Length && p.z > K.ChimneyZ[c] + SparksHalf) c++;
            float slow = Mathf.Max(0f, RidgeRun - Mathf.Max(0f, vel.z)) / RidgeRun * .18f, side = Mathf.Clamp(p.x, B.CatX0 + .45f, B.CatX1 - .45f);
            if (c < K.ChimneyZ.Length)
            {
                float into = K.ChimneyZ[c] - SparksHalf - p.z, past = into + 2f * SparksHalf;
                bool blown = Blows(c, T + Mathf.Max(0f, into) / RidgeRun, T + past / RidgeRun + slow + .05);
                if (into > 0f && blown)
                {
                    // before it, behind whoever stands there already
                    int ahead = 0;
                    foreach (var o in RagdollPawn.All)
                    {
                        if (o == null || o == me || o.Hips == null) continue;
                        var q = o.Hips.position - course.Origin;
                        if (Mathf.Abs(q.y - p.y) < .8f && q.z > p.z + .02f && q.z < p.z + into + .05f && q.x > B.CatX0 - .2f && q.x < B.CatX1 + .2f) ahead++;
                    }
                    var at = new Vector3(RidgeX + (ahead % 2 == 0 ? -.4f : .4f), p.y, K.ChimneyZ[c] - SparksHalf - .2f - .75f * (ahead / 2));
                    Waiting = true;
                    if (at.z < p.z && at.z > p.z - .5f) at.z = p.z;
                    if (Flat(at - p).magnitude < .15f) { input.aim = Vector3.forward; return; }
                    GoTo(ref input, course.Origin + at, WayMap.RunTop);
                    return;
                }
                // (in it already and it is about to blow: out by the nearer end)
                if (into <= 0f && blown && -into < past && !Blows(c, T, T - into / RidgeRun + .25)) { Move(ref input, Vector3.back * WayMap.SprintTop, true); return; }
            }
            Move(ref input, new Vector3((side - p.x) * 2f, 0f, WayMap.SprintTop), true);
        }

        // In the gutter: to its stretch's ladder, one after the other.
        void Gutter(ref PawnInput input, RagdollPawn pawn, Vector3 p, float feet, double T)
        {
            int c = 0;
            while (c + 1 < B.GutterWalls.Length && p.z > B.GutterWalls[c + 1]) c++;
            float z = K.ChimneyZ[c], foot = B.GutterX1 - .5f;
            if (!ground || feet > B.EaveY + .45f)
            {
                // sliding down the roof
                ladderHold = -1;
                Move(ref input, new Vector3(foot - .4f - p.x, 0f, z - p.z), false);
                return;
            }
            var line = course.Sweeps[c];
            int n = line.At(this, T);
            if (n == 0 && line.Spots[0] == null) line.Spots[0] = this;
            Waiting = true;
            if (line.Spots[0] != this)
            {
                // (clear of whoever takes hold: on this side of it, or beyond it where there is no room)
                n = Mathf.Max(1, n);
                float way = p.z > z ? 1f : -1f, low = B.GutterWalls[c] + .5f, high = (c + 1 < B.GutterWalls.Length ? B.GutterWalls[c + 1] : B.TowerZ0) - .5f;
                float to = z + way * (1.55f + .7f * ((n - 1) / 2));
                if (to < low || to > high) to = Mathf.Clamp(to, low, high);
                var at = new Vector3(n % 2 == 0 ? foot - .2f : foot - 1f, p.y, to);
                if (Flat(at - p).magnitude < .15f) { input.aim = Vector3.right; return; }
                GoTo(ref input, course.Origin + at, WayMap.RunTop);
                return;
            }
            var stand = new Vector3(foot - .15f, p.y, z);
            if (ladderHold < 0)
            {
                if (Flat(stand - p).magnitude > .13f) { GoTo(ref input, course.Origin + stand, 2.2f); return; }
                if (Vector3.Dot(Flat(pawn.Facing).normalized, Vector3.right) < .8f) { input.aim = Vector3.right; input.move = Vector3.right * .3f; return; }
                input.aim = Vector3.right;
                if (T < ladderNext) return;
                foreach (var o in RagdollPawn.All)
                    if (o != null && o != me && o.Hips != null && (o.Hips.position - hips).sqrMagnitude < 1.25f * 1.25f) return;
                ladderHold = T;
            }
            if (T - ladderHold > 1.2) { ladderHold = -1; ladderNext = T + .4; return; }
            input.grab = true;
            input.aim = Vector3.right;
            input.move = new Vector3(1f, 0f, Mathf.Clamp((z - p.z) * 3f, -.4f, .4f));
        }

        // Up the sweep's ladder.
        void Sweep(ref PawnInput input, RagdollPawn pawn, Vector3 p, float feet, double T)
        {
            ladderHold = -1;
            int c = 0;
            while (c + 1 < B.GutterWalls.Length && p.z > B.GutterWalls[c + 1]) c++;
            if (feet > B.EaveY + 1.5f || pawn.ToppingOut) course.Sweeps[c].Leave(this);
            else course.Sweeps[c].At(this, T);
            input.grab = true;
            input.aim = Vector3.right;
            if (pawn.ToppingOut) { input.move = Vector3.right * .3f; return; }
            bool hang = feet > LadderHang - .06f && feet < LadderHang + .3f && Blows(c, T, T + LadderLast);
            input.move = hang ? Vector3.zero : Vector3.right;
            Waiting = hang;
        }
    }
}
