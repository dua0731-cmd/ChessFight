using ChessFight.RagdollLab;
using UnityEngine;
using H = ChessFight.PawnRush.KingsCabinetHall;
using Stair = ChessFight.BotPlay.RouteCourse.Stair;

namespace ChessFight.BotPlay
{
    // Up the cabinet's number board (RouteCourse.Flaps.cs): in line before it, two at a time at the floor's south edge, where no
    // flap sweeps; up on the first flap as it comes level, and from each on to the next one as that one does, till the board's
    // top. Whoever is thrown off gets into line again.
    public sealed partial class RoutePilot
    {
        const float Lift = .16f;                      // s a jump takes to be nearly half a metre up
        const float HopFor = .53f;                    // s till it comes down that much higher
        const float BodyR = .2f;
        bool hopping;
        int upTo;
        double upAt;
        public int Climbs;

        void LeaveBoard(string how = null)
        {
            if (device != Device.Board) return;
            if (how != null) world.Line("route_board")?.S("bot", name).S("what", how).F("s", (float)(now - deviceFrom), "0.#").V("pos", hips - course.Origin).End();
            course.Board.Line.Leave(this);
            hopping = false;
            Release(Device.Board);
        }

        // True: nothing else steers now.
        bool Flaps(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            var s = course.Board;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            if (!Stair.Near(p, feet)) { LeaveBoard(); return false; }
            int on = ground ? Stair.At(p, feet) : Stair.Between;
            if (on == Stair.Top)
            {
                if (device == Device.Board) { Climbs++; LeaveBoard("up"); }
                return false;
            }
            if (device != Device.Board) hopping = false;
            if (!Engage(Device.Board, T, "순번판 오르기")) return false;
            if (hopping)
            {
                float since = (float)(T - upAt);
                if (ground && since > .2f) hopping = false;
                else
                {
                    if (ground && since > .08f && since < .2f) { input.jump = true; jumped = true; }   // (it did not take: again)
                    Hop(ref input, p, feet, since);
                    return true;
                }
            }
            if (!ground) { Hold(ref input, p); return true; }
            if (on == Stair.Floor) Foot(ref input, s, p, T, ref jumped);
            else if (on >= 0) Up(ref input, on, p, T, ref jumped);
            else
            {
                // (on somebody's head: on to what is nearest)
                int k = Mathf.Clamp(Mathf.RoundToInt((p.x - H.FlapX(0)) / H.FlapPitch), 0, H.Flaps - 1);
                Leap(ref input, k, p, T, ref jumped);
            }
            return true;
        }

        // On a flap: on to the next one as it comes level, off the last one on to the board's top.
        void Up(ref PawnInput input, int k, Vector3 p, double T, ref bool jumped)
        {
            course.Board.Line.Leave(this);
            if (k == H.Flaps - 1) { GoTo(ref input, course.Origin + new Vector3(H.FlapX(k) + .5f, p.y, H.BoardZ + .8f), WayMap.RunTop); return; }
            float u = Stair.Turn(k, T), x = p.x - H.FlapX(k), v = Mathf.Max(0f, vel.x);
            // (no part of it where the next one swings up, and that one under its feet when it comes there)
            bool open = u > H.FlapEvery + Stair.LevelFrom - Lift && u < Stair.LevelTill - .04f;
            float last = H.FlapPitch - Stair.HalfW - BodyR - Lift * Mathf.Max(v, 1f);
            if (open && x < last && (Room(H.FlapX(k + 1) - .15f, H.FlapTop(k + 1)) || u > Stair.LevelTill - .5f)) { Leap(ref input, k + 1, p, T, ref jumped); return; }
            float to = open ? -.1f : -.05f;
            if (!open && Mathf.Abs(x - to) < .22f && Mathf.Abs(p.z - Middle) < .25f) { Waiting = true; input.aim = Vector3.right; return; }
            GoTo(ref input, course.Origin + new Vector3(H.FlapX(k) + to, p.y, Middle), 2f);
        }

        const float Middle = Stair.Lip + .5f;

        // Before it: its turn at one of the two places, or its place in the line.
        static readonly float[] PadX = { -4.5f, -5.1f };
        const float PadZ = Stair.Lip - BodyR - .02f;

        void Foot(ref PawnInput input, Stair s, Vector3 p, double T, ref bool jumped)
        {
            int n = s.Line.At(this, T), pad = s.Line.SpotOf(this);
            float u = Stair.Turn(0, T);
            if (pad < 0 && n < 2)
            {
                pad = s.Line.Spots[0] == null ? 0 : s.Line.Spots[1] == null ? 1 : -1;
                if (pad >= 0) s.Line.Spots[pad] = this;
            }
            if (pad < 0)
            {
                // (the next one before the third flap's sweep, the rest in a row along the board, where the flaps are over everybody's
                // head, and as far from the brink as there is room)
                n = Mathf.Max(0, n - 2);
                var at = n == 0 ? new Vector3(-2.45f, p.y, 51.2f) : new Vector3(-1.6f + .62f * (n - 1), p.y, 51.75f);
                Waiting = true;
                StandBy(ref input, course.Origin + at, Vector3.left, keeps: .4f);
                return;
            }
            float dx = PadX[pad] - p.x, dz = PadZ - p.z;
            bool there = Mathf.Abs(dx) < .24f && dz < .1f && dz > -.06f;
            if (there)
            {
                Waiting = true;
                input.aim = Vector3.forward;
                // (whoever has waited longer first: both see the same flap free at the same moment, and one let four newcomers by)
                s.Ready[pad] = T;
                bool mine = n == 0 || T - s.Ready[1 - pad] > .1;
                if (mine && u > Stair.LevelFrom - Lift - .02f && u < Stair.LevelTill - .95f && T > s.NextUp && Room(H.FlapX(0), H.FlapTop(0), Stair.HalfW + BodyR))
                {
                    s.NextUp = T + .3;
                    s.Line.Leave(this);
                    Leap(ref input, 0, p, T, ref jumped);
                }
                else if (Mathf.Abs(dz) > .04f) Move(ref input, new Vector3(0f, 0f, dz * 4f), false);
                return;
            }
            // (along the edge where a flap may swing out: south first, then west)
            var to = new Vector3(dx, 0f, dz);
            if (p.x < H.FlapX(1) + Stair.HalfW + .3f && Mathf.Abs(dz) > .08f && Mathf.Abs(dx) > .1f) to.x *= Mathf.Clamp01(.12f / Mathf.Abs(dz));
            GoTo(ref input, hips + to, 2f);
        }

        void Leap(ref PawnInput input, int to, Vector3 p, double T, ref bool jumped)
        {
            hopping = true;
            upTo = to;
            upAt = T;
            input.jump = true;
            jumped = true;
            Leaps++;
            world.Line("route_board")?.S("bot", name).S("what", "hop").I("to", to).F("turn", Stair.Turn(to, T), "0.##").V("pos", p).V("vel", vel).End();
            Hop(ref input, p, p.y - course.Book.Stand, 0f);
        }

        // In the air: over the edge once it is high enough for it, and down in the flap's west half.
        void Hop(ref PawnInput input, Vector3 p, float feet, float since)
        {
            float top = H.FlapTop(upTo), rem = Mathf.Max(.1f, HopFor - since);
            var to = new Vector3(upTo == 0 ? Mathf.Clamp(p.x, H.FlapX(0) - .35f, H.FlapX(0) + .3f) : H.FlapX(upTo) - .15f, 0f, Middle);
            var want = Flat(to - p) / rem;
            if (feet < top - .1f)
            {
                // (still under its top: not into its side)
                if (upTo == 0) want.z = Mathf.Min(want.z, (Stair.Lip - BodyR - p.z) / Mathf.Max(.05f, Lift - since));
                else want.x = Mathf.Min(want.x, (H.FlapX(upTo) - Stair.HalfW - BodyR - p.x) / Mathf.Max(.05f, Lift - since));
            }
            want = Vector3.ClampMagnitude(want, WayMap.SprintTop);
            var ask = want + (want - Flat(vel)) * .7f;
            Move(ref input, ask, ask.magnitude > 2.4f);
            if (want.sqrMagnitude > .04f) input.aim = want.normalized;
        }

        // Thrown up or falling: over the floor at least.
        void Hold(ref PawnInput input, Vector3 p)
        {
            var to = new Vector3(Mathf.Clamp(p.x, -Stair.FloorX + .4f, Stair.FloorX - .4f), 0f, Mathf.Clamp(p.z, 51.2f, 51.9f));
            var want = Flat(to - p) * 3f - Flat(vel) * .5f;
            Move(ref input, want, false);
        }

        // Nobody where it would come down?
        bool Room(float x, float top, float by = .42f)
        {
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var q = o.Hips.position - course.Origin;
                float over = q.y - course.Book.Stand - top;
                if (over < -.15f || over > 1f || q.z < Stair.Lip - .1f) continue;
                if (Mathf.Abs(q.x - x) < by) return false;
            }
            return true;
        }
    }
}
