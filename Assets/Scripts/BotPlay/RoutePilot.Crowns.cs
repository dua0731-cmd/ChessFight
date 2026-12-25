using System;
using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;
using Lamps = ChessFight.BotPlay.RouteCourse.Crowns;

namespace ChessFight.BotPlay
{
    // Along the banquet hall by its chandeliers (RouteCourse.Crowns.cs): to the brink as its own one comes, hands on it as it hangs
    // out to there, off it at the other end - and with the next rank's nobody's in that swing just down on the board and up again;
    // else over to a free place on it, clear of whoever takes the next one then, and there till its own turn.
    public sealed partial class RoutePilot
    {
        const float CrownLow = .4f, CrownHigh = 1.5f; // m over its end that it hangs: to go straight on; to get off beside somebody
        const float CrownDrop = .3f, CrownStep = .08f, CrownLeap = .35f;   // s before its far end that it lets go: straight on; to stay; with a jump
        const float CrownAgain = .52f;                // s after one that the hands take the next
        const float CrownElbow = .9f;                 // m to the others
        const double CrownFor = 120.0, CrownOff = 8.0;
        int crownRank = -1, crownLine, crownOn = -1, crownOnLine;   // the one it means to take, the one it hangs on or came off
        double crownAt, crownFrom, crownTill;         // when that one hangs out over here; from when to when it is in reach
        double crownAsk, crownEnd, crownLeft = -1, crownSpotAt;
        bool crownRides, crownPass;
        Vector3 crownTo, crownSpot;                   // where it comes down; where it waits (section frame)
        public int CrownRides, CrownPasses, CrownMisses;

        void LeaveCrowns(double off = 0.0)
        {
            if (device != Device.Crowns) return;
            course.Lights.Leave(this);
            crownRank = crownOn = -1;
            crownRides = crownPass = false;
            crownLeft = -1;
            crownAsk = crownSpotAt = 0;
            Release(Device.Crowns, off);
        }

        void TellCrown(string what, int k, int line, double T) =>
            world.Line("route_crown")?.S("bot", name).S("what", what).I("rank", k).S("line", line == 0 ? "west" : "east").I("safe", k >= 0 && k < Lamps.Ranks ? course.Lights.Safe(k) : -1)
                 .F("s", (float)(T - deviceFrom), "0.#").V("vel", vel).V("pos", hips - course.Origin).End();

        // True: nothing else steers now.
        bool OnCrowns(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var s = course.Lights;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int k = -1, line = -1, deck = ground ? Lamps.Deck(p, feet) : -1;
            bool hangs = device == Device.Crowns && pawn.OnRope && s.Which(pawn.HeldRope, out k, out line);
            if (device != Device.Crowns && (deck < 0 || deck >= Lamps.Ranks || deck == 0 && p.z < 1.5f)) return false;
            if (!Engage(Device.Crowns, T, "샹들리에 타고 건너가기")) return false;
            if (hangs) { RideCrown(ref input, pawn, s, k, line, T, ref jumped); return true; }
            if (crownRides) { crownRides = false; crownLeft = T; }
            if (!ground)
            {
                float under = Lamps.Floor(crownOn >= 0 ? crownOn + 1 : 4);
                if (feet < under - 1.2f || T - lastGround > 1.4 && T - crownLeft > 1.6) { LeaveCrowns(); return false; }
                if (crownOn >= 0 && T - crownLeft < 1.6) FlyCrown(ref input, pawn, s, p, feet, T);
                return true;
            }
            if (deck == Lamps.Ranks) { TellCrown("over", deck, crownOnLine, T); LeaveCrowns(); return false; }
            if (deck < 0 || T - deviceFrom > CrownFor) { LeaveCrowns(deck >= 0 ? CrownOff : 0.0); return false; }
            if (crownOn >= 0 && T - crownLeft > .7) crownOn = -1;
            AtBrink(ref input, pawn, s, deck, p, T);
            return true;
        }

        // ------------------------------------------------------------------ before one

        // Does it go for one it knows nothing of while somebody else is about to show which holds? (its own nature, another for each rank)
        bool CrownBold(int k) => (seed * 31 + k * 57 & 0x7fffffff) % 100 < 40;
        int CrownLikes(int k) => (seed * 13 + k * 29 & 0x7fffffff) % 7 < 4 ? 1 : 0;

        // The great chandelier's stem stands in the way from one line to the other.
        static Vector3 CrownVia(int deck, Vector3 p, Vector3 to)
        {
            if (deck != 3) return to;
            var stem = new Vector3(0f, p.y, B.GreatZ);
            Vector3 d = Flat(to - p), q = Flat(stem - p);
            float len = d.magnitude, on = len > .1f ? Vector3.Dot(q, d) / len : 0f;
            if (on < 0f || on > len) return to;
            var off = d / len * on - q;
            if (off.magnitude > .95f) return to;
            return stem + (off.sqrMagnitude > .01f ? off.normalized : Vector3.right) * 1.5f;
        }

        static float CrownWalk(int deck, Vector3 p, Vector3 to)
        {
            var via = CrownVia(deck, p, to);
            return (Flat(via - p).magnitude + Flat(to - via).magnitude) / 2.7f;
        }

        // Which of the rank's two, and in which swing: the one that holds; while nobody knows, the one it likes, or once it has been seen.
        void PickCrown(Lamps s, int k, Vector3 p, double T)
        {
            int safe = s.Safe(k), likes = CrownLikes(k), line = -1;
            double shown = safe < 0 && !CrownBold(k) ? s.Shown(k, this, me, T) : double.MaxValue, least = double.MaxValue, at = 0;
            for (int l = 0; l < 2; l++)
            {
                if (safe >= 0 && safe < 2 && safe != l) continue;
                float walk = CrownWalk(k, p, Lamps.Take(k, l, p.y));
                double t = s.End(k, l, false, T + Math.Max(0.0, walk - .25));
                for (int n = 0; n < 12 && (!s.Free(k, l, t, this, T) || shown < double.MaxValue && t < shown); n++) t = s.End(k, l, false, t + s.Later(k, l));
                double cost = t - T + (safe < 0 && l != likes ? 1.5 : 0.0) - (crownRank == k && crownLine == l && Math.Abs(t - crownAt) < 1.0 ? .8 : 0.0);
                if (cost >= least) continue;
                least = cost;
                line = l;
                at = t;
            }
            if (crownRank != k || crownLine != line || Math.Abs(at - crownAt) > .5)
            {
                s.Leave(this);
                s.Window(k, line, at, course.Origin, course.Book.Stand, out crownFrom, out crownTill);
                crownSpotAt = 0;
                if (RouteCourse.Explain) world.Line("route_crown")?.S("bot", name).S("what", "means").I("rank", k).S("line", line == 0 ? "west" : "east").I("safe", safe).F("in", (float)(at - T), "0.#").F("from", (float)(crownFrom - at), "0.##").F("till", (float)(crownTill - at), "0.##").V("pos", p).End();
            }
            crownRank = k;
            crownLine = line;
            crownAt = at;
            s.Say(k, line, at, this, T);
        }

        void AtBrink(ref PawnInput input, RagdollPawn pawn, Lamps s, int k, Vector3 p, double T)
        {
            if (crownRank != k || T >= crownAsk || T > crownTill)
            {
                if (crownRank == k && T > crownTill) { CrownMisses++; TellCrown("miss", k, crownLine, T); crownRank = -1; }
                crownAsk = T + .25;
                // (as it comes, nothing is weighed again)
                if (crownRank != k || T < crownFrom - .3) PickCrown(s, k, p, T);
            }
            s.Say(k, crownLine, crownAt, this, T);
            var place = Lamps.Take(k, crownLine, p.y);
            float till = (float)(crownFrom - T), walk = CrownWalk(k, p, place);
            Intent = "샹들리에 기다리기";
            input.aim = Vector3.forward;
            if (till > walk + .9f)
            {
                Waiting = true;
                loose = till > walk + 2.4f;
                var at = CrownWait(s, k, p, T);
                var round = CrownVia(k, p, at);
                if (round == at) StandBy(ref input, course.Origin + at, Vector3.forward);
                else GoTo(ref input, course.Origin + round, WayMap.RunTop);
                return;
            }
            Waiting = till > .5f;
            var q = Flat(place - p);
            if (q.magnitude > .1f)
            {
                var via = CrownVia(k, p, place);
                if (q.magnitude > 1.2f && till < walk + .1f) Move(ref input, Flat(via - p).normalized * WayMap.SprintTop, true);
                else GoTo(ref input, course.Origin + via, 3f);
                if (q.magnitude < .8f) input.aim = Vector3.forward;
            }
            else if (Vector3.Dot(Flat(pawn.Facing).normalized, Vector3.forward) < .8f) input.move = Vector3.forward * .25f;
            input.grab = T - crownLeft > CrownAgain && !pawn.Grabbing && T > crownFrom - .25 && s.Near(k, crownLine, hips, Flat(pawn.Facing).normalized, T) && !s.Ridden(k, crownLine, me);
        }

        // Where it stands meanwhile: out of the way of whoever takes one or comes in, by itself, no further than need be.
        Vector3 CrownWait(Lamps s, int k, Vector3 p, double T)
        {
            if (T < crownSpotAt && T > crownSpotAt - 2.0) return crownSpot;
            crownSpotAt = T + .7;
            float least = CrownSpot(k, p, p, T) - .4f;
            crownSpot = p;
            for (int i = 0; i < 24; i++)
            {
                float x, z;
                if (k == 0) { x = -4.4f + 1.1f * (i % 8); z = B.ScreenZ - 1.5f - .95f * (i / 8); }
                else if (k == 3) { float turn = i * 30f * Mathf.Deg2Rad, r = i < 12 ? 1.7f : 3f; x = r * Mathf.Sin(turn); z = B.GreatZ + r * Mathf.Cos(turn); }
                else { x = -3.85f + 1.1f * (i % 8); z = Mathf.Lerp(Lamps.South(k, 0f), Lamps.North(k, 0f), .25f + .25f * (i / 8)); }
                var at = new Vector3(x, p.y, z);
                float cost = CrownSpot(k, at, p, T);
                if (cost >= least) continue;
                least = cost;
                crownSpot = at;
            }
            return crownSpot;
        }

        float CrownSpot(int k, Vector3 at, Vector3 p, double T)
        {
            var take = Lamps.Take(k, crownLine, p.y);
            float cost = .5f * Flat(at - p).magnitude + .35f * Flat(at - take).magnitude;
            float south = Lamps.South(k, at.x), north = Lamps.North(k, at.x), lane = Mathf.Abs(Mathf.Abs(at.x) - B.LinesX[1]);
            // (where one comes in and where one leaves; on a board that is all of it)
            if (lane < 1f && (Lamps.Board(k) || at.z > north - 1.3f || k == 3 && at.z < south + 2f)) cost += 3f * (1.2f - lane);
            if (at.z > north - .35f || k > 0 && at.z < south + .35f) cost += 2f;
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var q = o.Hips.position - course.Origin - at;
                if (Mathf.Abs(q.y) > 1.2f) continue;
                q.y = 0f;
                float d = q.magnitude;
                if (d < CrownElbow) cost += 2.5f * (1.3f - d / CrownElbow);
            }
            return cost;
        }

        // ------------------------------------------------------------------ on one, and off it

        void RideCrown(ref PawnInput input, RagdollPawn pawn, Lamps s, int k, int line, double T, ref bool jumped)
        {
            if (!crownRides || crownOn != k || crownOnLine != line)
            {
                crownRides = true;
                crownOn = k;
                crownOnLine = line;
                crownEnd = s.End(k, line, true, T + .1);
                crownPass = false;
                crownAsk = 0;
                CrownRides++;
                TellCrown("take", k, line, T);
            }
            bool leap = k == 2 || k == Lamps.Ranks - 1;
            Waiting = false;
            Intent = "샹들리에 타기";
            // (straight on: said as soon as it can be, so that whoever stands there waits for the next swing)
            if (!leap && T < crownEnd - CrownDrop) crownPass = CrownGoesOn(s, k + 1, line, T);
            if (crownPass) s.Say(k + 1, crownLine, crownAt, this, T);
            carry = Flat(pawn.HeldRope.PointVelocity(pawn.RopeDown + WayMap.RopeHang, T));
            input.aim = Vector3.forward;
            double off = crownEnd - (leap ? CrownLeap : crownPass ? CrownDrop : CrownStep);
            if (T >= off)
            {
                crownTo = CrownLands(s, k, line, T);
                if (leap) { input.grab = input.jump = jumped = true; }
                TellCrown(leap ? "leap" : crownPass ? "pass" : "off", k, line, T);
                if (crownPass) CrownPasses++;
                return;
            }
            input.grab = true;
            // (a hand up or down to where it is to hang)
            float want = leap ? Mathf.Min(pawn.RopeDown, s.Length(k) - .3f) : s.Length(k) - (crownPass ? CrownLow : CrownHigh), low = pawn.RopeDown - want;
            if (T < off - .1 && (low > .15f && pawn.Stamina > .15f || low < -.2f)) input.move = Vector3.forward * Mathf.Sign(low);
        }

        // Is the next rank's on the same line its own in the swing that meets this one's end?
        bool CrownGoesOn(Lamps s, int k, int line, double T)
        {
            int safe = s.Safe(k);
            if (safe == 1 - line || safe < 0 && (CrownLikes(k) != line || !CrownBold(k) && s.Shown(k, this, me, T) < double.MaxValue)) return false;
            double at = s.End(k, line, false, crownEnd - .6);
            if (Math.Abs(at - crownEnd) > .7 || !s.Free(k, line, at, this, T)) return false;
            if (crownRank != k || crownLine != line || Math.Abs(crownAt - at) > .5) s.Window(k, line, at, course.Origin, course.Book.Stand, out crownFrom, out crownTill);
            crownRank = k;
            crownLine = line;
            crownAt = at;
            return true;
        }

        // Where it comes down off rank k's: beside the others, and not where somebody takes the next one then.
        Vector3 CrownLands(Lamps s, int k, int line, double T)
        {
            int deck = k + 1;
            float x0 = B.LinesX[line], y = Lamps.Floor(deck) + course.Book.Stand, best = float.MaxValue;
            if (crownPass) return Lamps.Take(deck, line, y);
            float z = Lamps.South(deck, x0) + (Lamps.Board(deck) ? .75f : 1.4f);
            bool leaves = Lamps.Board(deck) && s.Leaves(deck, line, crownEnd, this, T);
            var to = new Vector3(x0, y, z);
            for (int i = 0; i < 7; i++)
            {
                float aside = (i + 1) / 2 * .55f * (i % 2 == 1 ? -Mathf.Sign(x0) : Mathf.Sign(x0));   // (towards the middle first)
                var at = new Vector3(x0 + aside, y, z);
                if (Mathf.Abs(at.x) > (deck == 3 ? 3.2f : 4.1f)) continue;
                if (deck == 3) at.z = Lamps.South(deck, at.x) + 1.2f;
                float cost = Mathf.Abs(aside) + (leaves && Mathf.Abs(aside) < 1f ? 2f : 0f);
                foreach (var o in RagdollPawn.All)
                {
                    if (o == null || o == me || o.Hips == null || o.OnRope) continue;
                    var q = Flat(o.Hips.position + o.Hips.linearVelocity * .3f - course.Origin - at);
                    if (Mathf.Abs(o.Hips.position.y - course.Origin.y - y) < 1.2f && q.magnitude < 1.1f) cost += 2f * (1.6f - q.magnitude);
                }
                if (cost >= best) continue;
                best = cost;
                to = at;
            }
            return to;
        }

        // From one over to that place, or with its hands out for the next.
        void FlyCrown(ref PawnInput input, RagdollPawn pawn, Lamps s, Vector3 p, float feet, double T)
        {
            float h = feet - Lamps.Floor(crownOn + 1), up = Mathf.Max(0f, vel.y), down = Mathf.Max(0f, -vel.y);
            float left = Mathf.Clamp(up / WayMap.GR + (Mathf.Sqrt(down * down + 2f * WayMap.GF * Mathf.Max(0f, h + up * up / (2f * WayMap.GR))) - down) / WayMap.GF, .1f, 1.4f);
            Vector3 own = Flat(crownTo - p) / left - carry, cur = Flat(vel) - carry, ask = own + (own - cur) * .7f;
            Move(ref input, ask, ask.magnitude > 2.4f);
            input.aim = Vector3.forward;
            if (crownPass) input.grab = T - crownLeft > CrownAgain && s.Near(crownRank, crownLine, hips, Flat(pawn.Facing).normalized, T) && !s.Ridden(crownRank, crownLine, me);
        }
    }
}
