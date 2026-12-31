using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The observatory's telescope is shut till three real stars are found among the seven pads on the stage (R1233,
    // TelescopeCover). The people's pieces are older than the cover and run straight into it, so while it is shut the bots do
    // what people do there: each on to a pad nobody else is at and that has not been read, and stand till it has been. They see
    // what everybody sees - which pads are lit, which are dark, which one the finder looks at - and never which ones are real.
    public sealed partial class RoutePilot
    {
        const double CoverFor = 90.0, CoverOff = 8.0;
        const float CoverReach = 8.4f, CoverStand = .45f;   // m from the stage's middle that it is on the stage; near enough to a pad's middle
        int coverPad = -1;
        double coverLook;

        void LeaveCover(double off = 0.0)
        {
            if (device != Device.Cover) return;
            coverPad = -1;
            Release(Device.Cover, off);
        }

        void TellCover(string what, double T) =>
            world.Line("route_cover")?.S("bot", name).S("what", what).I("pad", coverPad).I("found", course.Lid.Found).F("s", (float)(T - deviceFrom), "0.#").V("pos", hips - course.Origin).End();

        // True: nothing else steers now.
        bool OnCover(ref PawnInput input, double T)
        {
            var c = course.Lid;
            if (c == null) return false;
            var from = hips - c.transform.position;
            bool here = Flat(from).magnitude < CoverReach && from.y > -.5f && from.y < 3f;
            if (c.Open || !here)
            {
                if (device == Device.Cover) { TellCover(c.Open ? "open" : "off", T); LeaveCover(); }
                return false;
            }
            if (device != Device.Cover && bounding || !Engage(Device.Cover, T, "망원경 덮개 열기")) return false;
            if (T - deviceFrom > CoverFor) { TellCover("long", T); LeaveCover(CoverOff); return false; }
            Waiting = loose = false;
            if (coverPad >= 0 && c.IsRead(coverPad)) coverPad = -1;
            if (T >= coverLook) { coverLook = T + .35; coverPad = CoverPad(c); }

            // (none left for it: out of the way in the middle, with time for the others)
            var at = coverPad >= 0 ? c.PadAt(coverPad) : c.transform.position + Quaternion.Euler(0f, (seed & 7) * 45f, 0f) * Vector3.forward * 1.8f;
            var to = Flat(at - hips);
            float left = to.magnitude;
            if (left > CoverStand)
            {
                Move(ref input, Apart(to / left * (left > 2f ? WayMap.SprintTop : Mathf.Clamp(left * 3f, 1f, WayMap.RunTop))), left > 2f);
                return true;
            }
            Waiting = true;
            loose = coverPad < 0 || coverPad != c.Reading;
            Move(ref input, left > .2f ? to * 2f : Vector3.zero, false);
            input.aim = left < .01f ? Flat(-from).normalized : Flat(c.transform.position - hips).normalized;
            return true;
        }

        // The nearest pad still to be read that no other bot is nearer to.
        int CoverPad(ChessFight.PawnRush.TelescopeCover c)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < c.Count; i++)
            {
                if (c.IsRead(i)) continue;
                float mine = Flat(c.PadAt(i) - hips).magnitude, cost = mine - (i == coverPad ? .8f : 0f);
                bool taken = false;
                foreach (var b in world.Bots)
                {
                    if (b.Pawn == null || b.Pawn == me || b.Pawn.Hips == null) continue;
                    var q = b.Pawn.Hips.position - c.PadAt(i);
                    if (Mathf.Abs(q.y) < 2f && Flat(q).magnitude < Mathf.Min(1.2f, mine)) { taken = true; break; }
                }
                if (taken || cost >= least) continue;
                least = cost;
                best = i;
            }
            return best;
        }
    }
}
