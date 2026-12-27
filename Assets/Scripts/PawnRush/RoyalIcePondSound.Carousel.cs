using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // R1120 12-27, sign 3: the skating carousel and the windmill that turns it (the list's B8, C15 - C23).
    //   B8   a small iron clink where the handles are caught, ComeLead before each one gets there.
    //   C15  the hub's bearing, always.   C16  a hanger creaks as it goes by whoever listens.
    //   C17 - C19  a pawn catches a handle, is carried by it, lets go. Who holds one only the PC that moves the pawns knows, and
    //        nothing is sent about it: every PC reads it off the pawns it sees - one beside a handle and going as it goes
    //        (4.4 m/s; a pawn a handle passes does not).
    //   C20  snow off the arm as someone hangs on, and now and then.
    //   C21  a sail sweeps by its lowest point (four, one every 3.75 s).   C22  the mill's gears.   C23  snow off the sails, at no beat.
    public sealed partial class RoyalIcePondSound
    {
        const double Passing = (double)T.Turn / T.Arms;     // s between two handles at one spot (a float's 1.6667 is 40 s off by the online clock)
        const float ComeLead = .4f, CreakAgain = 1f, SailEvery = 3.75f, SailLead = .15f;
        const float HoldReach = 1.5f, LetReach = 2.1f, HoldSlip = 1.6f, LetSlip = 2.8f, HoldFor = .1f, LetFor = .15f;   // m, m/s, s
        const int RideVoices = 2;
        const float OthersRide = .5f;

        sealed class Rider
        {
            public ICharacterDriver who;
            public Vector3 was, speed;             // the pond's own frame; its speed smoothed
            public int on = -1;                    // the handle
            public float with, off, away;
            public bool known, rides, seen;
        }

        sealed class RideVoice { public AudioSource source; public Rider rider; public float gain; }

        readonly Dictionary<ICharacterDriver, Rider> riders = new Dictionary<ICharacterDriver, Rider>();
        readonly RideVoice[] rideVoices = new RideVoice[RideVoices];
        readonly float[] creakAt = new float[T.Arms];
        AudioSource turning, gears;
        Vector3 sailsAt;                           // the sails' axle
        float riderAt, armSnowIn = 3f, millSnowIn = 5f;

        // For the check.
        public int Riding { get { int n = 0; foreach (var r in riders.Values) if (r.rides) n++; return n; } }
        public float RideLoud { get { float g = 0f; foreach (var v in rideVoices) g = Mathf.Max(g, v.gain); return g; } }

        void FindCarousel()
        {
            var hub = new Vector3(T.K.x, 1.1f, T.K.y);
            turning = Loop("IpCarouselTurn", frame.TransformPoint(hub), 9f, 24f);
            sailsAt = T.Windmill + new Vector3(1.8f, 7.8f, 0f);
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == "IP windmill sails") { sailsAt = frame.InverseTransformPoint(t.position); break; }
            gears = Loop("IpMillGear", frame.TransformPoint(sailsAt - new Vector3(1.8f, 1f, 0f)), 4f, 24f);
            for (int i = 0; i < RideVoices; i++) rideVoices[i] = new RideVoice { source = Loop("IpHandleRide", frame.TransformPoint(hub), 9f, 18f) };
        }

        void Carousel(double now, bool ticks, float dt)
        {
            Hold(turning, "IpCarouselTurn", turning != null ? turning.transform.position : default, 1f);
            Hold(gears, "IpMillGear", gears != null ? gears.transform.position : default, 1f);
            if (ticks)
            {
                if (Beat(now, Passing, -ComeLead)) Play("IpHandleCome", frame.TransformPoint(T.Grab + Vector3.up * T.HandleY), 5f, 14f);
                var ear = frame.InverseTransformPoint(SectionSoundGate.EarOr(frame.position));
                double e = Mathf.Atan2(ear.z - T.K.y, ear.x - T.K.x) * Mathf.Rad2Deg;
                for (int j = 0; j < T.Arms; j++)       // the arms go clockwise: their angle falls through the ear's
                    if (T.Mod(T.ArmAngle(before, j) - e, 360.0) < 90.0 && T.Mod(T.ArmAngle(now, j) - e, 360.0) > 270.0 && Time.time - creakAt[j] > CreakAgain)
                    {
                        creakAt[j] = Time.time;
                        Play(Take("IpHangerCreak", 3), frame.TransformPoint(T.Handle(now, j) + Vector3.up * .8f), 4f, 14f, Random.Range(.7f, 1f), Random.Range(.88f, 1.06f));
                    }
                if (Beat(now, SailEvery, -SailLead)) Play(Take("IpMillSail", 2), frame.TransformPoint(sailsAt + Vector3.down * 4f), 5f, 34f, 1f, Random.Range(.92f, 1.02f));
            }
            armSnowIn -= dt;
            if (armSnowIn <= 0f) { armSnowIn = Random.Range(3f, 7f); ArmSnow(now, Random.Range(0, T.Arms), Random.Range(.5f, .8f)); }
            millSnowIn -= dt;
            if (millSnowIn <= 0f) { millSnowIn = Random.Range(4f, 9f); Play(Take("IpMillSnow", 2), frame.TransformPoint(new Vector3(sailsAt.x + Random.Range(-1f, 2f), T.BankY + 2f, sailsAt.z + Random.Range(-3f, 3f))), 4f, 20f, Random.Range(.7f, 1f), Random.Range(.92f, 1.08f)); }
            Riders(now, dt);
        }

        void ArmSnow(double now, int arm, float gain)
        {
            var h = T.Handle(now, arm);
            Play(Take("IpArmSnow", 2), frame.TransformPoint(new Vector3(Mathf.Lerp(T.K.x, h.x, .75f), 1f, Mathf.Lerp(T.K.y, h.z, .75f))), 4f, 14f, gain, Random.Range(.92f, 1.08f));
        }

        void Riders(double now, float dt)
        {
            if (Time.time >= riderAt)
            {
                riderAt = Time.time + LookEvery;
                foreach (var r in riders.Values) r.seen = false;
                foreach (var one in IcePondReach.Drivers(frame.TransformPoint(new Vector3(T.K.x, 1f, T.K.y)), new Vector3(T.RArm + 2f, 2f, T.RArm + 2f), frame.rotation))
                {
                    if (!riders.TryGetValue(one, out var r)) riders[one] = r = new Rider { who = one };
                    r.seen = true;
                }
                left.Clear();
                foreach (var kv in riders) if (!kv.Value.seen && !kv.Value.rides) left.Add(kv.Key);
                foreach (var g in left) riders.Remove(g);
            }
            left.Clear();
            foreach (var kv in riders)
            {
                var r = kv.Value;
                if (r.who as Component == null) { left.Add(kv.Key); continue; }
                var world = r.who.FollowTarget.position;
                var at = frame.InverseTransformPoint(world);
                r.away = (SectionSoundGate.EarOr(world) - world).sqrMagnitude;
                if (!r.known) { r.known = true; r.was = at; continue; }
                var v = (at - r.was) / dt;
                r.was = at;
                if (v.sqrMagnitude > 900f) { r.speed = Vector3.zero; r.with = 0f; r.rides = false; continue; }     // put back at a checkpoint
                r.speed = Vector3.Lerp(r.speed, v, 1f - Mathf.Exp(-16f * dt));
                int near = 0; float best = float.MaxValue;
                for (int j = 0; j < T.Arms; j++) { float d = (T.Handle(now, j) - at).sqrMagnitude; if (d < best) { best = d; near = j; } }
                float a = T.ArmAngle(now, near) * Mathf.Deg2Rad, turn = T.RArm * 2f * Mathf.PI / T.Turn;
                var goes = new Vector3(Mathf.Sin(a) * turn, 0f, -Mathf.Cos(a) * turn);
                float slip = new Vector2(r.speed.x - goes.x, r.speed.z - goes.z).magnitude;
                bool with = best < (r.rides ? LetReach * LetReach : HoldReach * HoldReach) && slip < (r.rides ? LetSlip : HoldSlip);
                r.with = with ? r.with + dt : 0f;
                r.off = with ? 0f : r.off + dt;
                if (!r.rides && r.with >= HoldFor)
                {
                    r.rides = true;
                    r.on = near;
                    Play("IpHandleGrab", frame.TransformPoint(T.Handle(now, near)), 6f, 20f);
                    ArmSnow(now, near, 1f);
                }
                else if (r.rides && r.off >= LetFor)
                {
                    r.rides = false;
                    Play("IpHandleLet", frame.TransformPoint(T.Handle(now, r.on)), 6f, 20f);
                }
            }
            foreach (var g in left) riders.Remove(g);

            // C18: the riders nearest the ear; one keeps its loop until it lets go
            float nearest = float.MaxValue;
            foreach (var r in riders.Values) if (r.rides) nearest = Mathf.Min(nearest, r.away);
            foreach (var voice in rideVoices)
            {
                if (voice.rider != null && !voice.rider.rides && voice.gain <= 0f) voice.rider = null;
                if (voice.rider == null)
                    foreach (var r in riders.Values)
                        if (r.rides && System.Array.TrueForAll(rideVoices, o => o.rider != r) && (voice.rider == null || r.away < voice.rider.away)) voice.rider = r;
                bool on = voice.rider != null && voice.rider.rides;
                voice.gain = Mathf.MoveTowards(voice.gain, !on ? 0f : voice.rider.away <= nearest ? 1f : OthersRide, dt * 4f);
                if (voice.source != null) Hold(voice.source, "IpHandleRide", on ? frame.TransformPoint(voice.rider.was) : voice.source.transform.position, voice.gain);
            }
        }
    }
}
