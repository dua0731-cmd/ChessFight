using System;
using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;
using Light = ChessFight.BotPlay.RouteCourse.Gems;

namespace ChessFight.BotPlay
{
    // Along the jewel workshop's lights (RouteCourse.Gems.cs): into the mouth, sprinting along it, to the side the polishing arms
    // will not be at, a shove for an opponent beside it; of a prism's three rings the one that is known to lead on, one nobody else
    // is trying while none is.
    public sealed partial class RoutePilot
    {
        const double LightsFor = 40.0, LightsOff = 4.0;
        const float LightBefore = 1.35f;              // m before a ring that it lines up with it
        const float LightShoveEvery = 1.05f;
        const float LightRoom = .12f;                 // m to an arm that it goes by without another thought
        const double LightWait = 5.0;                 // s it waits for the arms before it goes in
        const float LightIn = 1.6f;                   // m along a light that it is taken at
        int lightAt = -1, lightRing = -1;
        double lightAsk, lightShove, lightSeen = -1;
        float lightAim;
        bool lightRides;
        ICharacterDriver lightWho;

        void LeaveLights(double off = 0.0)
        {
            if (device != Device.Lights) return;
            course.Beams.Tries.Leave(this);
            lightAt = lightRing = -1;
            lightSeen = -1;
            lightRides = false;
            Release(Device.Lights, off);
        }

        void TellLight(string what, Vector3 p, double T) =>
            world.Line("route_light")?.S("bot", name).S("what", what).I("mouth", lightRing).F("side", lightAim, "0.0").F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End();

        // True: nothing else steers now.
        bool OnLights(ref PawnInput input, RagdollPawn pawn, double T)
        {
            var s = course.Beams;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            if (pawn.OuterFlying)
            {
                int on = s.On(hips, out float along, out float side, out var right);
                if (device != Device.Lights)
                {
                    // (a piece's dive or leap took it in)
                    if (on < 0 || Engaged) return false;
                    leaping = dove = going = hanging = scaling = false;
                    device = Device.Lights;
                    deviceFrom = T;
                    Drop("device");
                }
                Lost = false;
                idleSince = asideSince = -1;
                Intent = "빛 타고 가기";
                lastGround = lightSeen = T;
                if (!lightRides) { lightRides = true; lightRing = on; lightAim = side; TellLight("ride", p, T); }
                if (on >= 0) Rides(ref input, s, on, along, side, right, T);
                return true;
            }
            if (lightRides)
            {
                // (set down at its end, or out of it and into the vat)
                if (!ground && T - lightSeen < 3.0) return true;
                TellLight(ground ? "down" : "out", p, T);
                LeaveLights();
                return false;
            }
            int near = ground ? s.Group(p, feet) : -1;
            if (device != Device.Lights)
            {
                if (near < 0 || !Engage(Device.Lights, T, "빛 타러 가기")) return false;
                lightAsk = 0;
            }
            Intent = "빛 타러 가기";
            loose = false;
            if (!ground) { if (T - lastGround < 1.5) return true; LeaveLights(); return false; }
            if (near < 0) { TellLight("away", p, T); LeaveLights(1.0); return false; }
            if (T - deviceFrom > LightsFor) { TellLight("long", p, T); LeaveLights(LightsOff); return false; }
            if (near != lightAt || T >= lightAsk || lightRing < 0 || s.Dead(lightRing)) Picks(s, near, p, T);
            if (Light.Ring(lightRing)) s.Tries.Take(lightRing, 0, this, T);
            Vector3 to = s.Mouth(lightRing) - p, into = s.Into(lightRing);
            to.y = 0f;
            // (it has ridden this one and was put back over the gap: the light takes it no more. Off the plate's front: the fall brings
            // it back beyond; R1123, 12-27)
            bool spent = s.Used(lightRing, lightWho ??= pawn.GetComponentInParent<ICharacterDriver>());
            if (spent && !Light.Ring(lightRing))
            {
                to = s.Off(lightRing) - p;
                to.y = 0f;
            }
            else if (Light.Ring(lightRing))
            {
                // (through the ring, not against its gold)
                float before = Vector3.Dot(to, into);
                var aside = to - into * before;
                if (aside.magnitude > .3f && before < LightBefore + .4f) to = aside - into * Mathf.Max(0f, LightBefore - before)
                    + (before > LightBefore ? into * (before - LightBefore) : Vector3.zero);
                else if (before < .4f) to = into;
            }
            // (the arms will be all over it: a moment yet. Whoever came back from a fall to walk straight in met the same arm at the same
            // moment of its swing, fifty times running; 12-26)
            if (!spent && skill != "novice" && to.magnitude < 1.5f && T - deviceFrom < LightWait && !Light.Ring(lightRing))
            {
                double then = T + to.magnitude / 3f + .15;
                if (Mathf.Max(s.Room(lightRing, LightIn, 0f, 3f, true, then, 0f, out _), s.Room(lightRing, LightIn, 0f, 3f, false, then, 0f, out _)) < LightRoom)
                {
                    Waiting = true;
                    StandBy(ref input, Spaced(hips), into);
                    return true;
                }
            }
            Move(ref input, to.normalized * (to.magnitude > 1.2f ? WayMap.SprintTop : WayMap.RunTop), to.magnitude > 1.2f);
            return true;
        }

        // The jewel's one mouth; of a prism's rings the right one if that is known, else one that nobody else is trying.
        void Picks(Light s, int group, Vector3 p, double T)
        {
            lightAsk = T + .4;
            int was = lightRing;
            lightAt = group;
            int first = Light.First(group), n = Light.End(group) - first;
            lightRing = first;
            if (n > 1)
            {
                int known = s.Known(group);
                if (known >= 0) lightRing = known;
                else
                {
                    float least = float.MaxValue;
                    for (int k = 0; k < n; k++)
                    {
                        int m = first + (k + seed) % n;
                        if (s.Dead(m)) continue;
                        float cost = (s.Tries.Open(m, 0, this, T) ? 0f : 6f) + Flat(s.Mouth(m) - p).magnitude * .25f + k * .4f - (m == was ? 1.5f : 0f);
                        if (cost < least) { least = cost; lightRing = m; }
                    }
                }
            }
            if (was != lightRing) { s.Tries.Leave(this); TellLight("to", p, T); }
        }

        // In the light: to the side with the most room to the arms ahead, at a sprint if that has as much.
        void Rides(ref PawnInput input, Light s, int m, float along, float side, Vector3 right, double T)
        {
            float v = Mathf.Max(3f, Vector3.Dot(vel, Vector3.Cross(right, Vector3.up).normalized));
            bool sprint = breath > .12f && !exhausted;
            float sees = skill == "good" ? 9f : skill == "novice" ? .3f : .65f;
            float aim = 0f;
            if (s.Meets(m, along, v) < sees)
            {
                float room = s.Room(m, along, side, v, sprint, T, lightAim, out aim);
                if (sprint && room < LightRoom && s.Room(m, along, side, v, false, T, lightAim, out float slow) > room + .1f) { sprint = false; aim = slow; }
            }
            lightAim = aim;
            float off = aim - side;
            input.move = right * Mathf.Clamp(off / .12f, -1f, 1f);
            input.sprint = sprint;
            input.aim = Vector3.Cross(right, Vector3.up).normalized;
            // (whoever is beside it or just ahead, and not of its own: out with them)
            if (T < lightShove || mean < .2f) return;
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null || !o.OuterFlying || me.PawnRushTeammate(o)) continue;
                var d = o.Hips.position - hips;
                float ahead = Vector3.Dot(d, input.aim), beside = Vector3.Dot(d, right);
                if (ahead < -.5f || ahead > 1.7f || Mathf.Abs(beside) > 1.3f || Mathf.Abs(d.y) > 1f) continue;
                input.shove = true;
                lightShove = T + LightShoveEvery + (1f - mean);
                TellLight("shove", hips - course.Origin, T);
                return;
            }
        }
    }
}
