using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using K = ChessFight.PawnRush.KnightStablesTimes;
using Harness = ChessFight.BotPlay.RouteCourse.Straps;

namespace ChessFight.BotPlay
{
    // Up the stables' tack wall (RouteCourse.Straps.cs): from the two edges of the ridge's catwalk, where a climber has to do with
    // the straps of one column only, when they hang so that it gets up, round the ones the groom lifts away. The catwalk is so
    // narrow that the one at its other edge is in the reach of the hands: whose side is good the sooner goes first, the other
    // stands a step back till then (they kept each other from going for half a minute, 12-25). The rest in two rows behind them.
    public sealed partial class RoutePilot
    {
        const float StrapsZ = B.TowerZ0 - B.Strap;    // their face
        const float StrapStep = StrapsZ - .85f;       // where one stands before it takes hold
        static readonly float[] StrapX = { B.CatX0 + .1f, B.CatX1 - .45f };   // (east of that the groom's heap is in the way)
        const float StrapsClear = 1.35f;              // m up: no longer struck by the next one's hold
        const float StrapsQuick = 6.5f;                // s a way up may take from the foot (a breath is good for 8 s of moving)
        const double StrapsFor = 70.0, StrapsOff = 8.0;
        static readonly float StrapsFrom = K.ChimneyZ[K.ChimneyZ.Length - 1] + 2.3f;
        int strapMove;
        const float StrapBack = 1.3f;                 // m that the one at the other edge stands back while one takes hold (1.53 m apart both went down, 12-25)
        double strapHold = -1, strapNext, strapLook;
        bool strapFirst;

        void LeaveStraps(double off = 0.0)
        {
            if (device != Device.Straps) return;
            course.Tack.Line.Leave(this);
            strapMove = Harness.Hang;
            strapHold = -1;
            Release(Device.Straps, off);
        }

        // True: nothing else steers now.
        bool Straps(ref PawnInput input, RagdollPawn pawn, double T)
        {
            var s = course.TackNow();
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            bool climbs = pawn.Climbing || pawn.ToppingOut;
            if (p.x < B.TackX0 - .3f || p.x > B.TackX1 + .3f || p.z < StrapsFrom || p.z > B.TowerZ0 + .5f || feet < B.RoofY - .6f || feet > B.TowerY - .2f && !climbs)
            {
                if (device == Device.Straps && feet > B.TowerY - .3f) world.Line("route_strap")?.S("bot", name).S("what", "up").F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End();
                LeaveStraps();
                return false;
            }
            if (!Engage(Device.Straps, T, "마구 벽 오르기")) return false;
            var into = Vector3.forward;
            input.aim = into;
            if (climbs)
            {
                strapHold = -1;
                input.grab = true;
                if (pawn.ToppingOut || feet > B.RoofY + StrapsClear) s.Line.Leave(this);
                else s.Line.At(this, T);
                if (pawn.ToppingOut) { input.move = into * .3f; return true; }
                strapMove = s.Next(T, p.x, feet, strapMove);
                if (strapMove == Harness.Up && Over(p) && s.Till(T, p.x, feet) < 99f && s.Till(T + .4, p.x, feet) < 99f) strapMove = Harness.Hang;
                input.move = strapMove == Harness.Up ? into : strapMove == Harness.East ? Vector3.right : strapMove == Harness.West ? Vector3.left : Vector3.zero;
                return true;
            }
            if (!ground)
            {
                // dropped: back over the catwalk
                strapHold = -1;
                Move(ref input, new Vector3((B.CatX0 + B.CatX1) * .5f - p.x, 0f, StrapStep - .4f - p.z) * 2f, false);
                input.aim = into;
                return true;
            }
            if (T - deviceFrom > StrapsFor) { LeaveStraps(StrapsOff); return false; }
            int n = s.Line.At(this, T), spot = s.Line.SpotOf(this);
            if (spot < 0)
            {
                int taken = (s.Line.Spots[0] != null ? 1 : 0) + (s.Line.Spots[1] != null ? 1 : 0);
                if (taken < 2 && n <= taken)
                {
                    spot = s.Line.Spots[0] != null ? 1 : s.Line.Spots[1] != null ? 0 : p.x < (B.CatX0 + B.CatX1) * .5f ? 0 : 1;
                    s.Line.Spots[spot] = this;
                }
            }
            Waiting = true;
            if (spot < 0)
            {
                n = Mathf.Max(0, n - 2);
                var at = new Vector3((B.CatX0 + B.CatX1) * .5f + (n % 2 == 0 ? -.45f : .45f), p.y, Mathf.Max(StrapsFrom + .3f, StrapStep - 2.1f - .8f * (n / 2)));
                StandBy(ref input, course.Origin + at, into);
                return true;
            }
            var stand = new Vector3(StrapX[spot] + (spot == 0 ? .08f : -.05f), p.y, StrapStep);
            if (T >= strapLook || T < strapLook - 1.0)
            {
                strapLook = T + .2;
                float mine = s.Soon(T + .35, StrapX[spot], StrapsQuick), its = s.Line.Spots[1 - spot] != null ? s.Soon(T + .35, StrapX[1 - spot], StrapsQuick) : 99f;
                strapFirst = mine < its - .3f || mine < its + .3f && spot == 0;
            }
            if (!strapFirst && strapHold < 0) stand.z -= StrapBack;
            float dx = stand.x - p.x, dz = stand.z - p.z;
            if (strapHold < 0)
            {
                if (Mathf.Abs(dx) > .12f || dz > .12f || dz < -.25f) { GoTo(ref input, course.Origin + stand, 2.2f); return true; }
                // (one step back and forth turns it to the wall)
                if (Vector3.Dot(Flat(pawn.Facing).normalized, into) < .8f) { input.move = into * .3f; return true; }
                if (!strapFirst || T < strapNext || s.Till(T + .35, StrapX[spot], B.RoofY) > StrapsQuick || !Alone(stand.x)) return true;
                strapHold = T;
            }
            if (T - strapHold > 1.0) { strapHold = -1; strapNext = T + .4; return true; }
            input.grab = true;
            input.move = new Vector3(Mathf.Clamp((StrapX[spot] - p.x) * 3f, -.4f, .4f), 0f, 1f);
            return true;
        }

        // Somebody right over it on the wall?
        bool Over(Vector3 p)
        {
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var q = o.Hips.position - course.Origin;
                if (Mathf.Abs(q.x - p.x) < .5f && q.y > p.y + .3f && q.y < p.y + 1.15f && q.z > StrapsZ - .8f && q.z < StrapsZ + .3f) return true;
            }
            return false;
        }

        // Nobody a hold taken there would throw down? (whoever is so near goes, and it goes with them)
        bool Alone(float x)
        {
            var at = new Vector3(x, B.RoofY + course.Book.Stand, StrapStep + .15f);
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var d = o.Hips.position - course.Origin - at;
                float near = d.y > .9f ? StrapsClear : 1.55f;    // (over it on the wall, or at the foot)
                if (d.sqrMagnitude < near * near) return false;
            }
            return true;
        }
    }
}
