// The film's story, posed by the game's own code: it stands in the yard and greets, leaps off, beats, glides through a turn, dives with a cry, pulls out,
// shows its faces and lands. The numbers are YardEagle.Anim's (PosePerched, PoseTakeOff, PoseFlight) without what only a match has.
using System; using System.IO; using System.Text; using UnityEngine; using ChessFight.Gameplay;

static partial class H
{
    const int Fps = 24, Sub = 4;

    static void Film(string path)
    {
        Vector3 pos = Vector3.up * EagleBody.StandHeight;
        float t = 0f, yaw = 0f, speed = 0f, climb = 0f, phase = 0f, weight = 0f, hover = 0f, reach = 0f, fold = 0f, tuck = 0f, bank = 0f, look = 0f, lookWant = 0f, lastVy = 0f, pull = 0f;
        float leaveAt = 4.3f, vy = 0f, cryAt = 11.2f, landAt = -1f;
        var o = new StringBuilder("["); bool first = true;
        float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
        void Write(float pitch, float roll)
        {
            o.Append(first ? "" : ",\n").Append("{\"t\":").Append(F(t)).Append(",\"at\":[").Append(F(pos.x)).Append(',').Append(F(shownY)).Append(',').Append(F(pos.z)).Append("],\"turn\":[")
             .Append(F(yaw)).Append(',').Append(F(pitch)).Append(',').Append(F(roll)).Append("],\"bones\":{"); first = false; bool f = true; Quaternion back = Quaternion.Inverse(root.rotation);
            foreach (var b in bones)
            {
                var q = back * b.rotation * Quaternion.Inverse(rest[b.name]); var p = root.InverseTransformPoint(b.position);
                o.Append(f ? "" : ",").Append('"').Append(b.name).Append("\":["); f = false;
                foreach (float v in new[] { q.x, q.y, q.z, q.w, p.x, p.y }) o.Append(F(v)).Append(',');
                o.Append(F(p.z)).Append(']');
            }
            o.Append("}}");
        }
        void Perched(float dt, float since, EagleMood mood)
        {
            var b = new EagleBody.Bird(); EagleBody.Glide(ref b, 0f);
            float breath = Mathf.Sin(t * 1.7f), shift = Mathf.Sin(t * .43f), settle = Mathf.Clamp01(since / .9f);
            EagleBody.Fold(ref b, landAt > 0f ? Smooth(0f, .55f, since) : 1f);
            float give = settle < 1f && landAt > 0f ? Mathf.Sin(Mathf.Clamp01(settle * 2.4f) * Mathf.PI) * (1f - settle) : 0f;
            b.raiseL += breath; b.raiseR += breath; b.breath = 1.1f * breath;
            EagleBody.Legs(ref b, EagleBody.Standing, EagleBody.Squatting, .75f * give); b.ground = pos - Vector3.up * EagleBody.StandHeight; b.stand = landAt > 0f ? Smooth(0f, .15f, since) : 1f;
            look = Mathf.MoveTowards(look, lookWant, 420f * dt);
            b.neckPitch = 24f; b.curl = 22f + 8f * give; b.neckYaw = look * .8f; b.headYaw = look * .2f; b.headRoll = 5f * Mathf.Sin(t * .9f); b.eyeYaw = Mathf.Clamp((lookWant - look) * .5f, -24f, 24f); b.tailPitch = 4f + 4f * give;
            float pitch = -30f + 1.2f * breath + 9f * give, roll = 2.2f * shift, lift = .01f * breath - .17f * give;
            eagle.Mood = mood; eagle.AddGesture(ref b, ref lift, ref pitch, ref roll);
            shownY = pos.y + lift; eagle.Apply(pos + Vector3.up * lift, yaw, pitch, roll, b); LastPitch = pitch; LastRoll = roll;
        }
        void TakeOff(float dt, float since)
        {
            float crouch = Smooth(0f, .18f, since), leap = Mathf.Clamp01((since - .18f) / .55f); var b = new EagleBody.Bird(); EagleBody.Glide(ref b, 0f); b.ground = Vector3.zero; float pitch, drop, rise = 0f;
            if (leap <= 0f)
            {
                EagleBody.Fold(ref b, 1f - .85f * crouch); b.raiseL = b.raiseR = Mathf.Lerp(b.raiseL, 46f, crouch); b.handRaiseL = b.handRaiseR = Mathf.Lerp(b.handRaiseL, 12f, crouch);
                EagleBody.Legs(ref b, EagleBody.Standing, EagleBody.Squatting, crouch); b.stand = 1f; pitch = Mathf.Lerp(-30f, -14f, crouch); drop = .2f * crouch; b.spread = 5f * crouch;
                b.neckPitch = Mathf.Lerp(24f, 4f, crouch); b.curl = Mathf.Lerp(22f, 4f, crouch); b.tailPitch = Mathf.Lerp(4f, 26f, crouch); vy = LeapUp; speed = LeapSpeed;
            }
            else
            {
                phase += 2.7f * dt; vy = Mathf.MoveTowards(vy, 2f, 4f * dt); speed = Mathf.MoveTowards(speed, 7f, 6f * dt); pos += new Vector3(0f, vy * dt, speed * dt);
                EagleBody.Beat(ref b, phase, 1f, 14f, 50f, out rise, out float kick); float push = Mathf.Clamp01(leap / .22f), draw = Smooth(.3f, 1f, leap);
                var legs = Vector3.Lerp(Vector3.Lerp(EagleBody.Squatting, new Vector3(-14f, -8f, -34f), push), EagleBody.Tucked, draw); b.Legs(legs.x, legs.y, legs.z);
                b.stand = 1f - push; b.toes = 14f * Mathf.Max(draw, .6f * push); pitch = Mathf.Lerp(-26f, -8f, Mathf.SmoothStep(0f, 1f, leap)) + kick * 1.5f; drop = .2f * (1f - push); b.neckPitch = -pitch * .7f; b.tailPitch = Mathf.Lerp(30f, 8f, leap);
            }
            weight = 1f; climb = 14f; eagle.Mood = EagleMood.Keen; shownY = pos.y + rise - drop; eagle.Apply(pos + Vector3.up * (rise - drop), yaw, pitch, 0f, b); LastPitch = pitch; LastRoll = 0f;
        }
        void Fly(float dt, EagleMood mood, float wantWeight, float rate, float wantSpeed, float wantClimb, float turnRate, float lookSide)
        {
            weight = Mathf.MoveTowards(weight, wantWeight, 2.2f * dt); speed = Mathf.MoveTowards(speed, wantSpeed, 7f * dt); climb = Mathf.MoveTowards(climb, wantClimb, 46f * dt);
            // (the beat runs on to the end of its stroke before it stops)
            phase += rate * dt; yaw += turnRate * dt; vy = speed * Mathf.Sin(climb * Mathf.Deg2Rad); float flat = speed * Mathf.Cos(climb * Mathf.Deg2Rad);
            pos += new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * flat, vy, Mathf.Cos(yaw * Mathf.Deg2Rad) * flat) * dt;
            float fast = Mathf.Clamp01(speed / 9f), up = Mathf.Clamp01(climb / 40f), down = Mathf.Clamp01(-climb / 40f), want = Mathf.Clamp((vy - lastVy) / dt / 14f, -1f, 1f); lastVy = vy; pull = Mathf.Lerp(pull, want, 1f - Mathf.Exp(-7f * dt));
            float lift = Mathf.Max(0f, pull) * fast; tuck = Mathf.MoveTowards(tuck, fold > .01f ? .78f : 0f, 2.2f * dt); bank = Mathf.Lerp(bank, Mathf.Clamp(turnRate / 75f, -1.2f, 1.2f), 1f - Mathf.Exp(-5f * dt)); float hard = Mathf.Abs(bank), air = Mathf.Sin(t * 1.3f);
            var b = new EagleBody.Bird(); EagleBody.Glide(ref b, air); b.handRaiseL += 4f * fast + 16f * lift; b.handRaiseR += 4f * fast + 16f * lift; b.raiseL += 5f * lift; b.raiseR += 5f * lift; b.twist -= 4f * lift; b.load -= .14f * fast + .6f * lift;
            EagleBody.Beat(ref b, phase, weight, Mathf.Lerp(8f, 18f, hover) + 5f * up + 9f * reach, Mathf.Lerp(31f + 9f * Mathf.Max(up, .4f), 44f, hover), out float rise, out float kick);
            float scull = Mathf.Sin(phase * Mathf.PI * 2f) * hover * weight; b.sweep -= 13f * scull; b.twist -= 9f * scull + 9f * reach * weight;
            EagleBody.Tuck(ref b, tuck); float open = 1f - tuck, inR = Mathf.Max(0f, bank) * open, inL = Mathf.Max(0f, -bank) * open;
            b.sweepR += 11f * inR - 3f * inL; b.sweepL += 11f * inL - 3f * inR; b.elbowR -= 13f * inR; b.elbowL -= 13f * inL; b.handSweepR += 15f * inR; b.handSweepL += 15f * inL; b.raiseR += -5f * inR + 5f * inL; b.raiseL += -5f * inL + 5f * inR; b.twistR += 4f * inR; b.twistL += 4f * inL;
            b.toes = Mathf.Lerp(Mathf.Lerp(14f, 8f, hover), -14f, reach); var legs = Vector3.Lerp(EagleBody.Tucked, new Vector3(22f, -50f, 4f), .8f * hover * (1f - reach)); legs = Vector3.Lerp(legs, EagleBody.Reaching, reach); b.Legs(legs.x, legs.y, legs.z);
            float pitch = -climb * .8f + kick - 28f * hover * (1f - reach) - 26f * reach - 7f * lift - 3f * hard * open, roll = -Mathf.Clamp(turnRate * .5f, -48f, 48f) * (hard > 0f ? Mathf.Min(1f, hard / Mathf.Max(.01f, Mathf.Abs(turnRate) / 75f)) : 0f) + 1.2f * air * (1f - hover) * open;
            if (Mathf.Abs(turnRate) < .01f) roll += -bank * 37f;
            b.tailPitch = 4f * Mathf.Abs(roll) / 45f + 30f * hover + 12f * up + 16f * lift + 14f * reach - 5f * tuck - .8f * kick; b.tailRoll = -roll * .45f; b.tailYaw = 13f * bank * open;
            look = Mathf.MoveTowards(look, lookSide, 240f * dt);
            b.neckPitch = -pitch * .85f + 6f * reach + 30f * rise; b.curl = 9f * hover + 6f * reach - 4f * tuck; b.headRoll = -roll * .65f; b.neckYaw = Mathf.Clamp(bank * 26f, -32f, 32f) + look * .8f; b.headYaw = Mathf.Clamp(bank * 8f, -10f, 10f) + look * .2f; b.headPitch = 6f * down; b.eyeYaw = Mathf.Clamp((lookSide - look) * .5f, -24f, 24f);
            float cry = Mathf.Clamp01((t - cryAt) / 1.1f); if (cry > 0f && cry < 1f)
            {
                float call = Mathf.Sin(Mathf.Sqrt(cry) * Mathf.PI), tremble = Mathf.Sin(t * 43f) * call; mood = EagleMood.Angry;
                b.neckPitch -= 24f * call; b.headPitch -= 12f * call; b.curl -= 5f * call; b.headYaw += 3.5f * tremble; b.headRoll += 3f * tremble; b.jaw += 27f * call; b.crest += 15f * call;
            }
            eagle.StopGesture(); eagle.Mood = mood; shownY = pos.y + rise; eagle.Apply(pos + Vector3.up * rise, yaw, pitch, roll, b); LastPitch = pitch; LastRoll = roll;
        }
        for (int i = 0; i < Fps * 25; i++)
        {
            for (int k = 0; k < Sub; k++)
            {
                float dt = 1f / Fps / Sub; Step(dt); t += dt;
                if (t < leaveAt) { lookWant = t < .5f ? -10f : t < 3.6f ? 34f : 0f; if (k == 0 && i == Fps) eagle.Play(EagleGesture.Greet); Perched(dt, t, t < .9f ? EagleMood.Calm : EagleMood.Happy); }
                else if (t < leaveAt + .73f) TakeOff(dt, t - leaveAt);
                else if (t < 8f) Fly(dt, EagleMood.Calm, 1f, 1.7f, 8f, 24f, 0f, 0f);
                else if (t < 10.6f) Fly(dt, EagleMood.Calm, 0f, 1.1f, 8f, -2f, 62f * Smooth(8.2f, 8.9f, t) * (1f - Smooth(9.9f, 10.6f, t)), 0f);
                else if (t < 12.3f) { fold = 1f; Fly(dt, EagleMood.Keen, 0f, 1f, 14f, -28f, 0f, 0f); }
                else if (t < 14f) { fold = 0f; Fly(dt, EagleMood.Keen, t < 13f ? 0f : 1f, 1.8f, 10f, 22f, 0f, 0f); }
                else if (t < 20.4f) Fly(dt, t < 15.6f ? EagleMood.Calm : t < 17.2f ? EagleMood.Displeased : t < 18.8f ? EagleMood.Happy : EagleMood.Wink, t < 14.4f ? 1f : 0f, 1.2f, 7f, 0f, 0f, 38f);
                else
                {
                    // down onto the stone: hovering strokes, the legs thrown forward, then the wings folded away
                    if (landAt < 0f && t < 22.6f)
                    {
                        float x = Smooth(20.4f, 21.4f, t); hover = x; reach = Smooth(21.3f, 21.9f, t); float ground = EagleBody.StandHeight + .02f; float left = 22.6f - t; float wantY = Mathf.Lerp(pos.y, ground, Mathf.Clamp01(dt / Mathf.Max(left, dt))); 
                        Fly(dt, EagleMood.Keen, 1f, 2.4f, Mathf.Lerp(5f, .15f, x), 0f, 0f, 0f); pos.y = wantY;
                    }
                    else { if (landAt < 0f) { landAt = t; pos.y = EagleBody.StandHeight; } lookWant = t - landAt > .8f ? 34f : 0f; Perched(dt, t - landAt, t - landAt > .7f ? EagleMood.Happy : EagleMood.Calm); }
                }
            }
            Write(LastPitch, LastRoll);
        }
        o.Append("]\n"); File.WriteAllText(path, o.ToString()); Console.WriteLine("film " + Fps * 25 + " frames, lowest " + F(pos.y));
    }
    static float LastPitch, LastRoll, shownY;
}
