using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalClockTowerBuilder;
using Clock = ChessFight.PawnRush.RoyalClockTowerTimes;
using Drum = ChessFight.BotPlay.RouteCourse.Drums;

namespace ChessFight.BotPlay
{
    // Over the clock tower's winding drums (RouteCourse.Drums.cs): along each at a sprint and at a slant, as much against its turn as
    // it runs, from one still floor to the next by a jump that comes down in the middle of it. Never a dive: a body that slides goes
    // where the drum goes.
    public sealed partial class RoutePilot
    {
        const double DrumsFor = 40.0, DrumsOff = 8.0;
        const float DrumSway = 4.5f;                  // m/s back to its line for each metre it is off it
        const float DrumRoom = .8f;                   // m behind somebody on the same drum
        int drumRest = -1, drumOn = -1;
        float drumLine, drumLate;                     // m off the middle that it goes; s after the drum that it takes note of it
        double drumJump = -1, drumShut = -1;

        void LeaveDrums(double off = 0.0)
        {
            if (device != Device.Drums) return;
            drumRest = drumOn = -1;
            drumJump = drumShut = -1;
            Release(Device.Drums, off);
        }

        void TellDrums(string what, int k, double T) =>
            world.Line("route_drum")?.S("bot", name).S("what", what).I("k", k).F("s", (float)(T - deviceFrom), "0.#").F("sta", breath, "0.##").V("pos", hips - course.Origin).End();

        // True: nothing else steers now.
        bool OnDrums(ref PawnInput input, RagdollPawn pawn, double T, ref bool jumped)
        {
            if (course.Winders == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int rest = ground ? Drum.Rest(p, feet) : -1, on = ground && rest < 0 ? Drum.On(p, feet) : -1;
            if (device != Device.Drums)
            {
                if (on < 0 && (rest < 0 || rest == Drum.Count)) return false;
                if (!Engage(Device.Drums, T, "감는 드럼 건너기")) return false;
                drumLate = .04f + .16f * (float)rng.NextDouble();
            }
            else Engage(Device.Drums, T, "감는 드럼 건너기");
            loose = false;
            if (!ground)
            {
                if (drumJump >= 0 && T - drumJump < 1.1 && feet > B.DeckY - .9f) { DrumFlies(ref input, p, feet); return true; }
                // (off it: down the shaft, and back on the floor before it)
                if (T - lastGround > 1.2) LeaveDrums();
                return false;
            }
            if (rest == Drum.Count) { TellDrums("over", rest, T); LeaveDrums(); return false; }
            if (rest < 0 && on < 0) { LeaveDrums(); return false; }
            if (T - deviceFrom > DrumsFor) { LeaveDrums(DrumsOff); return false; }
            if (drumJump >= 0 && T - drumJump < .12) { DrumFlies(ref input, p, feet); return true; }
            drumJump = -1;
            if (rest >= 0 && rest != drumRest || on >= 0 && on != drumOn)
            {
                drumLine = -.12f + .24f * ((float)rng.NextDouble() - .5f);
                drumShut = -1;
                TellDrums(rest >= 0 ? "rest" : "drum", rest >= 0 ? rest : on, T);
            }
            drumRest = rest;
            drumOn = on;
            int i = rest >= 0 ? rest : on;
            if (rest >= 0) FromRest(ref input, i, p, T, ref jumped);
            else AlongDrum(ref input, i, p, T, ref jumped);
            return true;
        }

        // Somebody before it, on the way from here to there: how far (float.MaxValue: nobody), and how fast he goes on.
        float DrumAhead(Vector3 p, float to, float wide, out float goes)
        {
            float best = float.MaxValue;
            goes = 0f;
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var q = o.Hips.position - course.Origin;
                float d = q.z - p.z;
                if (d < .05f || q.z > to || d >= best || Mathf.Abs(q.x - p.x) > wide || q.y < B.DeckY - .6f || q.y > B.DeckY + 1.6f) continue;
                best = d;
                goes = o.Hips.linearVelocity.z;
            }
            return best;
        }

        // From a floor that stands on to the drum after it.
        void FromRest(ref PawnInput input, int k, Vector3 p, double T, ref bool jumped)
        {
            float edge = Drum.To(k), start = Drum.Start(k), x = Clock.DrumX + drumLine, side = x - p.x, ahead = DrumAhead(p, start + 2.6f, .7f, out float goes);
            // (whoever is before it on this floor or has just got on goes first; if he stays there it goes past him after a while)
            bool shut = ahead < 1.15f && goes < 1.2f || ahead < 2.6f && p.z + ahead > start - .2f && goes < .4f;
            if (!shut) drumShut = -1;
            else if (drumShut < 0) drumShut = T;
            if (shut && T - drumShut < 1.6)
            {
                Waiting = true;
                loose = T - drumShut > .5;
                StandBy(ref input, course.Origin + new Vector3(Mathf.Clamp(p.x, Clock.DrumX - .5f, Clock.DrumX + (k == 0 ? 1.4f : .5f)), p.y, Mathf.Min(p.z, edge - (k == 0 ? .9f : .6f))), Vector3.forward, 2f, .5f);
                return;
            }
            Waiting = false;
            var way = new Vector3(side, 0f, Mathf.Max(.35f, start + 1f - p.z));
            // (from the stair's head it has to be before the drum first: beside it is a rail and the shaft)
            if (Mathf.Abs(side) > .45f) way.z = Mathf.Max(0f, edge - .45f - p.z);
            Move(ref input, way.normalized * WayMap.SprintTop, true);
            float v = Mathf.Max(0f, vel.z), down = p.z + v * WayMap.AirTime(0f, WayMap.Kick);
            if (Mathf.Abs(side) > .45f || Flat(me.Facing).normalized.z < .5f || down < start + .45f && p.z < edge - .12f) return;
            DrumLeap(ref input, T, ref jumped);
        }

        // Along a drum: as much against it as it runs, the rest of the speed forward.
        void AlongDrum(ref PawnInput input, int i, Vector3 p, double T, ref bool jumped)
        {
            Waiting = false;
            double t = T - drumLate;
            bool winds = Clock.DrumWinding(i, t);
            // (a little up the side it is turned to while it runs, so that a stumble is not its end)
            float line = Clock.DrumX + drumLine - (winds || Clock.DrumWarn(i, t) ? .2f : 0f), top = exhausted ? WayMap.RunTop : WayMap.SprintTop;
            float across = Mathf.Clamp(-Clock.DrumSide(i, t) + (line - p.x) * DrumSway, -top * .96f, top * .96f);
            float on = Mathf.Sqrt(Mathf.Max(0f, top * top - across * across));
            float end = Drum.End(i), ahead = DrumAhead(p, Drum.To(i + 1), .62f, out float goes);
            if (ahead < DrumRoom + .5f) on = Mathf.Clamp(Mathf.Max(0f, goes) + (ahead - DrumRoom) * 3f, 0f, on);
            // The floor after it, while somebody stands there: it runs on the spot.
            float down = Drum.Middle(i + 1), v = Mathf.Max(0f, vel.z), lands = p.z + v * WayMap.AirTime(0f, WayMap.Kick);
            bool full = i + 1 < Drum.Count && DrumFull(i + 1, p);
            if (!full) drumShut = -1;
            else if (drumShut < 0) drumShut = T;
            if (full && T - drumShut < 1.5) on = Mathf.Min(on, Mathf.Max(0f, (end - 1.1f - p.z) * 3f));
            Move(ref input, new Vector3(across, 0f, on), !exhausted);
            input.aim = new Vector3(across * .5f, 0f, Mathf.Max(on, 1f)).normalized;
            if (full && T - drumShut < 1.5 || lands < down && p.z < end - .12f || Mathf.Abs(p.x - Clock.DrumX) > .85f && p.z < end - .4f) return;
            DrumLeap(ref input, T, ref jumped);
        }

        bool DrumFull(int k, Vector3 p)
        {
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var q = o.Hips.position - course.Origin;
                if (q.z < p.z || Mathf.Abs(q.x - Clock.DrumX) > B.BearingHalf + .35f || q.y < B.DeckY - .6f || q.y > B.DeckY + 1.6f) continue;
                if (q.z > Drum.From(k) - .3f && q.z < Drum.To(k) + .3f && o.Hips.linearVelocity.z < 1.2f) return true;
            }
            return false;
        }

        void DrumLeap(ref PawnInput input, double T, ref bool jumped)
        {
            input.jump = jumped = true;
            drumJump = T;
            Leaps++;
        }

        // In the air between them: to the line it goes on along, and down in the middle of a floor.
        void DrumFlies(ref PawnInput input, Vector3 p, float feet)
        {
            float left = Mathf.Max(.08f, WayMap.AirTime(Mathf.Min(.7f, B.DeckY - feet), Mathf.Max(0f, vel.y)));
            float to = float.NaN;
            for (int k = 1; k <= Drum.Count; k++) if (p.z > Drum.End(k - 1) - 1.6f && p.z < Drum.Middle(k)) to = Drum.Middle(k);
            float on = float.IsNaN(to) ? WayMap.SprintTop : Mathf.Clamp((to - p.z) / left, .4f, WayMap.SprintTop);
            Move(ref input, new Vector3(Mathf.Clamp((Clock.DrumX + drumLine - p.x) / Mathf.Max(.2f, left), -2f, 2f), 0f, on), true);
            input.aim = Vector3.forward;
        }
    }
}
