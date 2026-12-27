using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;
using Fount = ChessFight.BotPlay.RouteCourse.Tiers;

namespace ChessFight.BotPlay
{
    // Up the banquet hall's chocolate fountain (RouteCourse.Tiers.cs): at a side of each tier where nobody takes hold, by a jump at
    // it and hands on it as high as the jump goes, up with jumps on the wall while there is the breath for them; and from the top,
    // when nobody is on the lower half of it, over to the ladder and up to the loft.
    public sealed partial class RoutePilot
    {
        const double TiersFor = 45.0, TiersOff = 10.0;
        const float TierHands = .26f;                 // s after the jump that the hands go out: at its highest
        int tierAt = -1;
        float tierSide;
        double tierAsk, tierJump = -1, tierLunge, tierStuck = -1;
        bool tierLadder, tierHeld, tierTurn, tierRested;

        void LeaveTiers(double off = 0.0)
        {
            if (device != Device.Tiers) return;
            tierAt = -1;
            tierJump = tierStuck = -1;
            tierLadder = tierHeld = tierTurn = tierRested = false;
            Release(Device.Tiers, off);
        }

        void TellTiers(string what, double T) =>
            world.Line("route_tier")?.S("bot", name).S("what", what).I("k", tierAt).F("side", tierSide * Mathf.Rad2Deg, "0").F("s", (float)(T - deviceFrom), "0.#").F("sta", breath, "0.##").V("pos", hips - course.Origin).End();

        // True: nothing else steers now.
        bool OnTiers(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var s = course.Choc;
            if (s == null) return false;
            if (s.Eased(T)) { LeaveTiers(); return false; }
            var p = hips - course.Origin;
            float stand = course.Book.Stand, feet = p.y - stand;
            bool climbs = device == Device.Tiers && (pawn.Climbing || pawn.ToppingOut);
            int k = ground && !climbs ? Fount.Before(p, feet) : -1;
            if (device != Device.Tiers && k < 0) return false;
            if (!Engage(Device.Tiers, T, "초콜릿 분수 오르기")) return false;
            if (climbs) { UpTier(ref input, pawn, p, T); return true; }
            if (!ground)
            {
                bool flies = tierJump >= 0 && T - tierJump < 1.1;
                if (!flies && T - lastGround > 2.5) { LeaveTiers(); return false; }
                var to = tierLadder ? Vector3.back : -Out(p);
                Move(ref input, to * (flies ? 3.2f : .8f), false);
                input.aim = to;
                input.grab = flies && T - tierJump > TierHands;
                return true;
            }
            tierHeld = false;
            if (feet > B.LoftY - .5f && p.z < B.ScreenZ + .6f) { TellTiers("up", T); LeaveTiers(); return false; }
            if (k < 0 || T - deviceFrom > TiersFor) { LeaveTiers(k >= 0 ? TiersOff : 0.0); return false; }
            if (tierJump >= 0 && T - tierJump < .12) { input.move = tierLadder ? Vector3.back : -Out(p); input.aim = input.move; return true; }
            tierJump = -1;
            tierLadder = false;
            if (k != tierAt)
            {
                if (tierAt >= 0 && k > tierAt) TellTiers("tier", T);
                tierAt = k;
                tierAsk = 0;
                tierStuck = -1;
                tierTurn = tierRested = false;
                tierSide = Fount.Side(p);
            }
            if (k == Fount.Count) ToLadder(ref input, pawn, p, T, ref jumped);
            else ToTier(ref input, pawn, k, p, feet, T, ref jumped);
            return true;

            static Vector3 Out(Vector3 q) { var d = new Vector3(q.x - B.Fountain.x, 0f, q.z - B.Fountain.y); return d.sqrMagnitude > .01f ? d.normalized : Vector3.forward; }
        }

        // On a tier or on the ladder by the hands.
        void UpTier(ref PawnInput input, RagdollPawn pawn, Vector3 p, double T)
        {
            var into = tierLadder ? Vector3.back : new Vector3(B.Fountain.x - p.x, 0f, B.Fountain.y - p.z).normalized;
            float top = tierLadder ? B.LoftY : B.TierTop[Mathf.Clamp(tierAt, 0, Fount.Count - 1)], left = top + course.Book.Stand - p.y;
            if (!tierHeld) { tierHeld = true; tierLunge = T + .12; Walls++; TellTiers("hold", T); }
            Waiting = false;
            input.grab = true;
            input.aim = into;
            input.move = pawn.ToppingOut ? into * .3f : into;
            // (a jump on it gets up as far as a second's climbing, for the same breath and in a third of the time)
            if (pawn.ToppingOut || left < .95f || T < tierLunge || pawn.Stamina * FullBreath - 1.2f < Mathf.Max(0f, left - 1f) / (tierLadder ? 1.2f : Fount.Sinks) + .3f) return;
            input.jump = true;
            tierLunge = T + .72 + .15 * rng.NextDouble();
        }

        // Before a tier: to a side of it where nobody is, and at it by a jump.
        void ToTier(ref PawnInput input, RagdollPawn pawn, int k, Vector3 p, float feet, double T, ref bool jumped)
        {
            float r = Fount.Radius(p), mine = Fount.Side(p), hold = Fount.Hold(k), y = hips.y - course.Origin.y;
            bool below = k == 0 && feet < B.BowlTop - .25f;   // (still on the buffet: over the bowl's rim by the same jump)
            if (T >= tierAsk) { tierAsk = T + .3; TierSide(k, mine, r, y, below, T); }
            float off = Fount.Turn(mine, tierSide), aside = Mathf.Abs(off) * Mathf.Min(r, Fount.Rim(k));
            var at = course.Origin + Fount.At(tierSide, hold, y);
            var into = (course.Origin + Fount.At(tierSide, 0f, y) - hips);
            into.y = 0f;
            into = into.normalized;
            float need = (B.TierTop[k] - Fount.Foot(k) - .75f - 1f) / Fount.Sinks + 1.2f + .35f;
            // (with the run-in's breath over, and once it has that, off it goes: at the very least of it one stood 14 s before the bowl -
            // each step at a sprint took what the second before had given it back, 12-25)
            float run = below ? Mathf.Max(0f, r - Fount.RunIn) / 3f : 0f;
            tierRested = !exhausted && pawn.Stamina * FullBreath >= Mathf.Min(FullBreath - .4f, tierRested ? need - .3f : need + run + .5f);
            bool rested = tierRested;
            // (its hold is its own from here on: whoever comes after it looks for another)
            tierTurn = world.Walls.Ask(this, at, into, Flat(at - hips).magnitude, T) == 0;
            bool room = tierTurn && world.Walls.Free(this, at, pawn, T);
            // where it waits, on its own side: before the wall, or on the buffet before the bowl
            float ledge = below ? Fount.RunIn + .25f : Mathf.Min(Fount.Rim(k) - .3f, hold + .3f);
            if (aside > (below ? .8f : .45f))
            {
                // round it, clear of the wall and of the rim; from further off straight there while that does not lead into it
                Waiting = false;
                float round = below ? Mathf.Max(Fount.RunIn, r - .8f) : Mathf.Clamp(r, hold + .05f, Fount.Rim(k) - .2f);
                float step = Mathf.Clamp(off, -1.1f / round, 1.1f / round);
                if (below && Mathf.Abs(off) < 1f) step = off;
                var to = course.Origin + Fount.At(mine + step, round, y);
                Move(ref input, Flat(to - hips).normalized * (below ? WayMap.SprintTop : 2.8f), below);
                return;
            }
            if (!rested || !room)
            {
                Waiting = true;
                if (!rested) Intent = "숨 고르기";
                else if (tierStuck < 0) tierStuck = T;
                if (rested && T - tierStuck > .5) { tierAsk = 0; tierStuck = -1; }
                StandBy(ref input, course.Origin + Fount.At(tierSide, ledge, y), into, 2.6f, .4f);
                return;
            }
            Waiting = false;
            tierStuck = -1;
            float towards = -Vector3.Dot(Flat(vel), Flat(hips - course.Origin - Fount.At(0f, 0f, y)).normalized);
            if (below && r > Fount.RunIn + .1f) { Move(ref input, into * WayMap.SprintTop, r > Fount.RunIn + .6f); return; }
            Move(ref input, into * (below ? WayMap.SprintTop : 2.4f), below);
            // (on a ledge it stands before the wall already: up, and hands on it as high as that goes)
            if (Vector3.Dot(Flat(pawn.Facing).normalized, into) < .75f || below && towards < 1.6f && r > hold + .5f) return;
            input.jump = jumped = true;
            tierJump = T;
            Leaps++;
        }

        // The side nearest to where it is that is nobody's; the one it is on its way to for as long as that will do.
        void TierSide(int k, float mine, float r, float y, bool below, double T)
        {
            float hold = Fount.Hold(k), best = float.MaxValue, was = tierSide, to = was;
            float step = Fount.Apart * .5f / hold;
            int n = Mathf.Min(24, Mathf.FloorToInt(Mathf.PI / step));
            for (int i = -1; i <= 2 * n; i++)
            {
                float side = i < 0 ? was : mine + (i + 1) / 2 * step * ((i & 1) == 0 ? 1f : -1f);
                if (below && !Fount.RunsIn(side)) continue;
                float cost = Mathf.Abs(Fount.Turn(mine, side)) * Mathf.Max(r, hold) - (i < 0 ? .6f : 0f);
                // (rather a little to the south, where it goes on from)
                cost += .15f * k * Mathf.Abs(Fount.Turn(side, Mathf.PI));
                if (cost >= best) continue;
                var at = course.Origin + Fount.At(side, hold, y);
                if (!(i < 0 && tierTurn) && world.Walls.Line(at, this, T) > 0) cost += 4f;
                if (cost < best && !WallTurns.Free(at, me)) cost += 2.5f;
                if (cost >= best) continue;
                best = cost;
                to = side;
            }
            tierSide = to;
        }

        // On top of it: round the crown to the south, and over to the ladder when it is its turn.
        void ToLadder(ref PawnInput input, RagdollPawn pawn, Vector3 p, double T, ref bool jumped)
        {
            const float Ring = .86f, Need = (B.LoftY - 16.4f - .8f - 1f) / 1.2f + 1.2f + .35f;
            float mine = Fount.Side(p), y = p.y, off = Fount.Turn(mine, Mathf.PI);
            var at = course.Origin + new Vector3(Fount.LadderHold.x, y + .75f, Fount.LadderHold.z);
            bool rested = pawn.Stamina * FullBreath >= Need && !exhausted;
            bool turn = world.Walls.Ask(this, at, Vector3.back, Flat(at - hips).magnitude, T) == 0;
            bool goes = rested && turn && world.Walls.Free(this, at, pawn, T);
            if (!goes)
            {
                Waiting = true;
                if (!rested) Intent = "숨 고르기";
                // (the first of them at the south, the others round the crown behind it)
                float side = turn ? Mathf.PI : Mathf.PI - Mathf.Sign(off == 0f ? 1f : off) * Mathf.Clamp(Mathf.Abs(off), 1.35f, 2.6f);
                RoundCrown(ref input, p, side, Ring, 2.2f);
                if (Mathf.Abs(Fount.Turn(mine, side)) < .4f) input.aim = Vector3.back;
                return;
            }
            Waiting = false;
            if (Mathf.Abs(off) > .4f) { RoundCrown(ref input, p, Mathf.PI, Ring, 2.8f); return; }
            Move(ref input, new Vector3(Mathf.Clamp((Fount.LadderHold.x - p.x) * 3f, -1f, 1f), 0f, -3.4f), false);
            input.aim = Vector3.back;
            if (p.z > B.Fountain.y - B.TierR[Fount.Count - 1] + .32f || Flat(pawn.Facing).normalized.z > -.8f) return;
            tierLadder = true;
            input.jump = jumped = true;
            tierJump = T;
            Leaps++;
        }

        void RoundCrown(ref PawnInput input, Vector3 p, float side, float ring, float speed)
        {
            float mine = Fount.Side(p), off = Fount.Turn(mine, side);
            var to = Fount.At(mine + Mathf.Clamp(off, -.8f, .8f), ring, p.y);
            if (Mathf.Abs(off) < .35f && Flat(to - p).magnitude < .25f) { input.move = Vector3.zero; return; }
            GoTo(ref input, course.Origin + to, speed);
        }
    }
}
