using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A revolving door by the hands (WayMap.Spin.cs): in its quarter, beside the wing it is to push (clockwise: the wing
    // ahead, so it stands more than 45 degrees past the one behind - RevolvingDoor.Judge's side), the button held against it,
    // walked round till its quarter opens onto where it goes; let go and out. Not while the servant's bell rings or he
    // pushes back (from 7 s of every 10, PortraitGalleryTimes.Servant): it waits in its quarter for him to be done.
    public sealed partial class WayPilot
    {
        public int Spins, SpinsDone;
        bool spinning;

        static Vector3 Polar(Vector3 c, float deg, float r) => c + new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad), 0f, Mathf.Cos(deg * Mathf.Deg2Rad)) * r;
        static float AtOf(Vector3 c, Vector3 p) => Mathf.Atan2(p.x - c.x, p.z - c.z) * Mathf.Rad2Deg;

        bool Spin(ref PawnInput input, RagdollPawn pawn, double T, WayMap.Hand x)
        {
            var l = leap;
            var door = x.Body != null ? x.Body.GetComponent<RevolvingDoor>() : null;
            if (door == null) { Cancel("no_door"); return false; }
            var c = x.Origin;
            float angle = door.Angle, at = AtOf(c, feet), landAt = AtOf(c, l.Land);
            int Quarter(float a) => Mathf.FloorToInt(Mathf.Repeat(a - (angle + 45f), 360f) / 90f);
            float Past(float a) => Mathf.Repeat(a - (angle + 45f), 90f);
            bool holds = HoldsOn(pawn, x);
            float r = Flat(feet - c).magnitude;
            // its quarter open onto the landing: out
            var toLand = Flat(l.Land - feet);
            if (Quarter(at) == Quarter(landAt) && Past(landAt) > 14f && Past(landAt) < 76f || r > 2.7f && toLand.magnitude < 1.6f)
            {
                if (holds) { input.aim = toLand.sqrMagnitude > 1e-4f ? toLand.normalized : Vector3.forward; input.move = input.aim * .3f; return true; }   // (the button up)
                Intent = "회전문 나가기";
                if (Flat(l.Land - feet).magnitude < .5f)
                {
                    if (spinning) SpinsDone++;
                    spinning = false;
                    Lands++;
                    world.Line("way_land")?.S("bot", name).I("sec", section).S("why", "spin").S("how", "walk").B("ok", true).S("to", "floor").V("pos", feet).End();
                    Settle(T);
                    return false;
                }
                GoTo(ref input, l.Land, WayMap.RunTop, false);
                if (T - l.Since > 40.0) { Cancel("no_out"); return false; }
                return true;
            }
            if (!pawn.Grounded) return false;
            if (T - l.Since > 40.0) { Cancel("no_spin"); return false; }
            float u = (float)PortraitGalleryTimes.Mod(ObstacleClock.Now, PortraitGalleryTimes.ServantEvery);
            bool servant = u >= PortraitGalleryTimes.ServantEvery - PortraitGalleryTimes.ServantTurn - PortraitGalleryTimes.ServantWarn - .3f;
            // the wing to push and where to stand by it
            int q = Quarter(at);
            float wing = angle + 45f + 90f * (x.Sign > 0f ? q + 1 : q);
            float stand = wing - x.Sign * 24f;
            var spot = Polar(c, stand, 1.35f);
            var tangent = new Vector3(Mathf.Cos(at * Mathf.Deg2Rad), 0f, -Mathf.Sin(at * Mathf.Deg2Rad)) * x.Sign;
            var toWing = Flat(Polar(c, wing, 1.35f) - feet);
            if (holds && !servant)
            {
                if (!spinning)
                {
                    spinning = true;
                    Spins++;
                    world.Line("way_spin")?.S("bot", name).I("sec", section).F("angle", angle, "0").F("at", at, "0").F("sign", x.Sign, "0").V("pos", feet).End();
                }
                Intent = "회전문 밀기";
                input.grab = true;
                input.move = (tangent * .8f + Flat(c - feet).normalized * (r > 1.6f ? .3f : r < 1f ? -.3f : 0f));
                input.aim = toWing.sqrMagnitude > 1e-4f ? toWing.normalized : tangent;
                return true;
            }
            if (servant)
            {
                // (wait in the quarter, hands off, in its middle)
                Intent = "회전문 기다리기";
                var mid = Polar(c, angle + 45f + 90f * q + 45f, 1.3f);
                GoTo(ref input, mid, 1.5f, false);
                if (Flat(mid - feet).magnitude < .25f) input.move = Vector3.zero;
                input.grab = false;
                l.Since = T - System.Math.Min(T - l.Since, 30.0);
                return true;
            }
            Intent = "회전문 잡기";
            float d = Flat(spot - feet).magnitude;
            if (d > .3f)
            {
                GoTo(ref input, spot, WayMap.RunTop, false);
                input.grab = d < .9f;
                if (d < 1.2f && toWing.sqrMagnitude > 1e-4f) input.aim = toWing.normalized;
            }
            else
            {
                input.grab = true;
                input.move = toWing.sqrMagnitude > 1e-4f ? toWing.normalized * .5f : tangent * .5f;
                input.aim = toWing.sqrMagnitude > 1e-4f ? toWing.normalized : tangent;
            }
            return true;
        }
    }
}
