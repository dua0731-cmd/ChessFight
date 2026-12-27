using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Over the royal library's giant chess board (GiantChessCourse, the study's last beat; ChessBoard.cs has what it shows and the
    // way across). A person crossing it looks where the way is open, goes there, keeps off the red squares, runs or throws himself
    // off one that lights under him, and when the pieces stand in a row right across waits before the one that will let him by,
    // and has his fun with the others who wait there. So does a bot; most of them know chess and see from the piece in the air
    // where it will strike. No prepared piece knows this round's game, so the pieces' pilot only lends its legs and its dives
    // (RoutePilot.Cross.cs).
    public sealed partial class SmartBot
    {
        const float ChessRuns = 3.4f, ChessSlow = 2.4f;   // m a second over it at a sprint, and out of breath
        const float ChessNear = .8f;                  // m it stops before a square that is about to be struck
        const float ChessKeeps = .2f;                 // breath it keeps for getting out of the way
        Vector3 chessTo;
        bool chessShut;
        double chessLook = -1, chessSince = -1, chessLast = -1;
        float chessStood, chessClosed;
        int chessReds, chessFlings;
        bool chessHot;
        float chessEye = -1f;                         // s till it has seen what lights
        bool chessKnows;                              // it reads off a flying piece where that will strike
        ChessBoard chessOn;                           // the one it is on, and the squares there that it knows are about to be struck
        ulong chessRed;

        enum Off { No, Run, Floor, Jump }             // how it gets off a red square: at a run, with a dive from the floor or out of a jump

        // On a giant chess board: the input over it (true), else false (the route on).
        bool ChessStep(RagdollPawn pawn, out PawnInput input)
        {
            input = default;
            var hips = pawn.Hips.position;
            foreach (var b in ChessBoard.All)
            {
                if (b.Root == null) continue;
                var p = b.Root.InverseTransformPoint(hips);
                if (!b.Holds(p)) continue;
                p.y = 0f;
                b.Look(T);
                float dt = chessLast < 0 || T - chessLast > .2 ? 0f : (float)(T - chessLast);
                chessLast = T;
                if (chessEye < 0f)
                {
                    chessKnows = P.Skill == "good" || rng.NextDouble() < (P.Skill == "novice" ? .3 : .75);
                    chessEye = P.Skill == "good" ? .12f : P.Skill == "novice" ? .28f : .18f;
                }
                if (chessSince < 0) { chessSince = T; chessStood = chessClosed = 0f; chessReds = chessFlings = 0; chessLook = -1; }
                if (T >= chessLook) { chessLook = T + .1; chessTo = b.Aim(p, out chessShut); }
                ulong red = chessRed = b.Doomed(chessKnows, chessEye, T);
                chessOn = b;
                bool hot = b.On(red, p);
                if (hot && !chessHot) chessReds++;
                chessHot = hot;
                var v = b.Root.InverseTransformDirection(pawn.Hips.linearVelocity);
                bool run = pawn.Stamina > ChessKeeps && !pawn.Exhausted;
                var to = p;
                var off = Off.No;
                if (hot)
                {
                    WsEnd("red");
                    off = ChessOff(b, red, p, v, b.Left(b.Square(p), T), !pawn.Exhausted, out to);
                    if (off != Off.No) { run = true; Intent = "빨간 칸에서 벗어나기"; }
                }
                // (somebody to have it out with: not while the red is close)
                else if (Ways != null && Ways.Crossing(T) && WaySocial(pawn, out input)) { wayPilot.Track(pawn, T); Ways.CrossLed(T); return true; }
                input = default;
                if (off == Off.No) to = ChessOn(b, red, p, !pawn.Exhausted, ref run);
                if (chessShut) chessClosed += dt;
                bool dive = off == Off.No && ChessMayDive(b, red, p, to, v);
                var at = b.Root.TransformPoint(to);
                at.y = hips.y;
                bool stands = (at - hips).sqrMagnitude < .09f, dived = false, jumped = false;
                if (stands) chessStood += dt;
                if (wayPilot == null || !(off > Off.Run ? wayPilot.Fling(pawn, eyesSection, at, off == Off.Floor, T, out input, out dived, out jumped)
                        : wayPilot.Cross(pawn, eyesSection, stands ? hips : at, run, dive, T, out input, out dived, out jumped)))
                {
                    var way = stands ? Vector3.zero : Flat(at - hips).normalized;
                    input.move = way;
                    input.aim = stands ? Flat(b.Root.forward).normalized : way;
                    input.sprint = run && !stands;
                }
                if (jumped) Jumps++;
                if (dived)
                {
                    if (off > Off.Run && T - divedAt > .5) chessFlings++;
                    Dives++;
                    ownDive = true;
                    tapUp = true;
                    divedAt = T;
                }
                return true;
            }
            if (chessSince >= 0 && T - chessLast > 1.0)
            {
                world.Line("chess_over")?.S("bot", Name).F("secs", (float)(chessLast - chessSince), "0.#").F("closed", chessClosed, "0.#").F("stood", chessStood, "0.#")
                    .I("reds", chessReds).I("flings", chessFlings).I("knows", chessKnows ? 1 : 0).End();
                chessSince = -1;
                chessShut = false;
                chessOn = null;
            }
            return false;
        }

        // Would a dive at somebody that way leave it lying where the next strike comes? (Two who fell out before a closed board threw
        // themselves at each other all the time and were blown back together eleven times in a minute, 12-25.)
        bool ChessForbids(RagdollPawn pawn, Vector3 way)
        {
            if (chessOn == null || T - chessLast > .1) return false;
            var p = chessOn.Root.InverseTransformPoint(pawn.Hips.position);
            p.y = 0f;
            return !ChessMayDive(chessOn, chessRed, p, p + Flat(chessOn.Root.InverseTransformDirection(way)).normalized * 6f, chessOn.Root.InverseTransformDirection(pawn.Hips.linearVelocity));
        }

        // Off a square that is struck in `left` seconds. On along its way where that leads off it in time (No); else at a run, the
        // way that brings it on best; else thrown off it, whichever way is soonest (what a dive reaches: RoutePilot.Hops.cs).
        Off ChessOff(ChessBoard b, ulong red, Vector3 p, Vector3 v, float left, bool fresh, out Vector3 to)
        {
            to = p;
            float pace = fresh ? ChessRuns : ChessSlow, far = Flat(chessTo - p).magnitude;
            if (far > 1f && b.OffRed(red, p, Flat(chessTo - p) / far, 0f) is float on && on < far && on < pace * (left - .2f)) return Off.No;
            float best = float.NegativeInfinity, here = b.ToGo(p);
            Vector3 way, there = p;
            var how = Off.No;
            for (int k = 0; k < 24; k++)
            {
                way = Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward;
                float e = b.OffRed(red, p, way, 0f) + .2f, along = Mathf.Clamp(Vector3.Dot(v, way), 0f, 3.6f), floor = (along + 3f) * .64f, jump = (along + 3f) * .97f;
                if (float.IsPositiveInfinity(e)) continue;
                Weigh(Off.Run, e + .6f, e / pace + (pace - Mathf.Min(along, pace)) * .08f);
                if (e < floor) Weigh(Off.Floor, floor, .05f + e / ((along + 3f) * .8f));
                if (e < jump - .2f) Weigh(Off.Jump, jump, .18f + e / ((along + 3f) * .92f));
            }
            to = there;
            return how;

            void Weigh(Off by, float reach, float takes)
            {
                var end = p + way * reach;
                float spare = left - takes, score = (spare > .1f ? by == Off.Run ? 34f : 30f : spare * 20f) - takes * 2f + Mathf.Clamp((here - b.ToGo(end)) / reach, -1f, 1f) * 3f;
                if (score <= best || by != Off.Run && (b.On(red, end) || !b.Clear(p, way, reach))) return;
                best = score;
                how = by;
                there = end;
            }
        }

        // On across: to where the way is open, round what is about to be struck or up to it till it has been.
        Vector3 ChessOn(ChessBoard b, ulong red, Vector3 p, bool fresh, ref bool run)
        {
            var way = Flat(chessTo - p);
            float far = way.magnitude;
            Intent = chessShut ? "말이 비킬 때까지 기다리기" : "체스판 건너기";
            if (far < (chessShut ? .9f : .1f)) return p;
            way /= far;
            if (red == 0) return chessTo;
            float near = Mathf.Min(far, 9f), at = b.ToRed(red, p, way, near), pace = fresh ? ChessRuns : ChessSlow;
            if (at >= near) return chessTo;
            float left = b.Left(b.Square(p + way * at), T);
            if (at > pace * left + .5f) return chessTo;                                                     // (over before it gets there)
            if (b.OffRed(red, p, way, at) < pace * (left - .2f)) { run = fresh; return chessTo; }           // (and through before it comes)
            float here = b.ToGo(p), best = .45f, open = 0f;
            var round = Vector3.zero;
            for (int k = 0; k < 16; k++)
            {
                var d = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                float free = b.Free(red, p, d, 4f) - .5f;
                if (free < 1.4f) continue;
                float on = (here - b.ToGo(p + d * free)) / free;
                if (on <= best) continue;
                best = on;
                round = d;
                open = free;
            }
            if (open > 0f) return p + round * open;
            Intent = "빨간 칸 앞에서 기다리기";
            run = false;
            return at > ChessNear + .4f ? p + way * (at - ChessNear) : p;
        }

        // Is it a time for a dive along its way? It lies there for half a second after one, and whoever is on a square as that is
        // struck is thrown back a square and a half (bots that dived as they liked were three to four times a minute, 12-25). So
        // only where it knows what will be struck next and is on none of it then, right after a strike, or while nothing moves.
        bool ChessMayDive(ChessBoard b, ulong red, Vector3 p, Vector3 to, Vector3 v)
        {
            if (b.Calm(T)) return true;
            var way = Flat(to - p);
            float far = way.magnitude, left = b.Next(chessKnows, chessEye, T);
            if (far < 4f) return false;
            if (left <= 0f) return b.Since(T) < .25f;
            way /= far;
            float len = (Mathf.Clamp(Vector3.Dot(v, way), 0f, 3.7f) + 3f) * .97f, last = Mathf.Min(len, 6f * (left + .15f)) + .4f;
            for (float d = Mathf.Clamp(4.8f * (left - .15f), 0f, len); d < last; d += .4f) if (b.On(red, p + way * d)) return false;
            return true;
        }
    }
}
