using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // R1123 12-26, sign 2: riding a light (the list's C17 - C23, and the brass where one steps in, A6). Only the PC that judges
    // knows who rides (LightRides), and nothing is sent about it, so every PC reads it off the pawns it sees: one that is
    // carried along a light's middle line, at the ride's height and faster than it could be otherwise.
    //   is lifted into it (C17) - a hovering ship and the air rushing past for as long as it glides (12-27, the user: "빛 타는 사운드가
    //   처음만 슝 나고 안나 탈 때 계속 나야"), brighter and higher when it sprints (C18) - round a
    //   mirror (C19) - out through the hoop (C20), or off the light on the way: over its side, knocked out, the light gone (C21).
    //   riders who bump (C22) or shove (C23): where it is judged, as it happens (LightRides.Met); elsewhere from how near the
    //   two are and how fast one is thrown aside.
    // The prisms' six branches sound alike in all of it, up to the frame: which one is right must not be heard.
    public sealed partial class RoyalJewelWorkshopSound
    {
        // A light as it is ridden: from over its ring to its hoop or frame (without the way down from there).
        sealed class Glow
        {
            public LightRides.Way light;
            public int branch = -1;            // a prism's, else -1
        }

        sealed class Glider
        {
            public ICharacterDriver who;
            public Transform hips;
            public Glow on;
            public bool known, rides;
            public Vector3 last, speed;        // the frame's; its speed smoothed
            public float s, side, aside;       // along its light, off its middle, and how fast sideways
            public float since, seen, calm, bumpFrom, shoveFrom, bumped = -9f, away;
        }

        const int GlideVoices = 6;
        // C18 as its rider hears it: in full to GlideFull (the riding camera is about 7 m behind), the others' softer. It comes
        // up under the end of the lift (C17) and dies away under the arrival or the fall.
        const float GlideFull = 9f, GlideFar = 24f, OthersGlide = .5f, GlideUp = .3f, GlideDown = .35f;
        const float LookEvery = .05f, KeepFor = .5f, GlideNear = 28f;
        const float RideHigh = .45f, LiftedFrom = -.22f, JoinFrom = 2.6f, JoinWithin = 4f, SeenFrom = 9f;
        const string BrassStep = "RoyalClockTowerSfx/CtBrassStep", BrassLand = "RoyalClockTowerSfx/CtBrassLand";

        readonly List<Glow> glows = new List<Glow>();
        readonly List<Glider> gliders = new List<Glider>();
        readonly AudioSource[] glides = new AudioSource[GlideVoices], winds = new AudioSource[GlideVoices];
        readonly Glider[] gliding = new Glider[GlideVoices];
        LightRides rides;
        PrismFrames prisms;
        float lookIn, metFrom;

        void FindLights()
        {
            foreach (var beam in GetComponentsInChildren<JewelBeam>(true))
            {
                var c = beam.Corners();
                var line = new Vector3[c.Length - 1];
                System.Array.Copy(c, line, line.Length);
                glows.Add(new Glow { light = new LightRides.Way(line) });
            }
            prisms = GetComponentInChildren<PrismFrames>(true);
            if (prisms != null)
                for (int k = 0; k < prisms.Count; k++)
                {
                    var c = prisms.Corners(k, false);
                    glows.Add(new Glow { light = new LightRides.Way(new[] { c[0], c[1] }), branch = k });
                }
            for (int v = 0; v < GlideVoices; v++)
            {
                glides[v] = Loop("JwLightRide", frame.position, GlideFull, GlideFar);
                winds[v] = Loop("JwLightWind", frame.position, GlideFull, GlideFar);
            }
            rides = GetComponentInChildren<LightRides>(true);
            if (rides != null) rides.Met += Met;
        }

        void ForgetLights()
        {
            if (rides != null) rides.Met -= Met;
        }

        // A6: the brass plates of the three jewels and the prisms' six rings are pictures on a marble floor: a round patch of
        // the floor under each sounds of brass (CourseSurfaceSound.Round), and what holds a pawn there stays as it is.
        int MarkBrass(Transform root)
        {
            var spots = new List<(Vector3 at, float r)>();
            foreach (var beam in GetComponentsInChildren<JewelBeam>(true)) spots.Add((beam.Plate, RoyalJewelWorkshopBuilder.PlateR));
            var prisms = GetComponentInChildren<PrismFrames>(true);
            if (prisms != null)
                for (int k = 0; k < prisms.Count; k++)
                {
                    prisms.Mouth(k, out Vector3 centre, out _, out _);
                    spots.Add((centre - Vector3.up * ((T.MouthLow + T.MouthHigh) * .5f), T.RingD * .5f));
                }
            var floors = GetComponentsInChildren<Collider>(true);
            int laid = 0;
            foreach (var (at, r) in spots)
            {
                Vector3 world = root.TransformPoint(at);
                bool any = false;
                foreach (var c in floors)
                {
                    if (c.isTrigger) continue;
                    Bounds b = c.bounds;
                    if (Mathf.Abs(b.max.y - world.y) > .15f || (new Vector3(world.x, b.max.y, world.z) - b.ClosestPoint(new Vector3(world.x, b.max.y, world.z))).sqrMagnitude > r * r) continue;
                    var under = c.GetComponent<CourseSurfaceSound>();
                    if (under == null) under = c.gameObject.AddComponent<CourseSurfaceSound>();   // no sounds of its own yet
                    var patch = new GameObject("Jewel workshop brass patch");
                    patch.transform.SetParent(c.transform, false);
                    patch.transform.position = world;
                    var brass = patch.AddComponent<CourseSurfaceSound>();
                    brass.step = BrassStep;
                    brass.stepTakes = FloorSteps;
                    brass.stepGain = FloorStepGain;
                    brass.land = BrassLand;
                    brass.landTakes = FloorLands;
                    under.Round(brass, r);
                    any = true;
                }
                if (any) laid++;
            }
            return laid;
        }

        void Lights(float dt)
        {
            if (dt < 1e-4f || glows.Count == 0) return;
            lookIn -= dt;
            if (lookIn <= 0f) { lookIn = LookEvery; Look(); }
            for (int i = gliders.Count - 1; i >= 0; i--)
            {
                var g = gliders[i];
                if ((g.who is Object o && o == null) || g.hips == null || (!g.rides && Time.time > g.seen + KeepFor)) { gliders.RemoveAt(i); continue; }
                Follow(g, dt);
            }
            if (!ObstacleClock.Authority) Meetings();
            Glides(dt);
        }

        // The pawns in or near a light, or standing where one steps in.
        void Look()
        {
            Vector3 ear = frame.InverseTransformPoint(SectionSoundGate.EarOr(frame.position));
            Vector3? watched = Watched != null ? frame.InverseTransformPoint(Watched.position) : (Vector3?)null;
            foreach (var glow in glows)
            {
                glow.light.Nearest(ear, out float away);
                if (away > GlideNear && watched.HasValue) glow.light.Nearest(watched.Value, out away);
                if (away > GlideNear) continue;
                var p = glow.light.points;
                for (int i = 1; i < p.Length; i++)
                {
                    Vector3 way = p[i] - p[i - 1];
                    float low = i == 1 ? 1.5f : .8f;   // the first leg down to who walks into the ring
                    Vector3 half = new Vector3(T.SideOut + .3f, (low + .8f) * .5f, way.magnitude * .5f + .3f);
                    var turn = Quaternion.LookRotation(way);
                    Vector3 mid = (p[i] + p[i - 1]) * .5f + turn * Vector3.up * ((.8f - low) * .5f);
                    foreach (var who in WorkshopReach.Drivers(frame.TransformPoint(mid), half, frame.rotation * turn))
                    {
                        if (who.FollowTarget == null) continue;
                        Glider mine = null;
                        foreach (var g in gliders) if (ReferenceEquals(g.who, who)) { mine = g; break; }
                        if (mine == null) gliders.Add(mine = new Glider { who = who, hips = who.FollowTarget, on = glow });
                        if (!mine.rides) mine.on = glow;
                        mine.seen = Time.time;
                    }
                }
            }
        }

        void Follow(Glider g, float dt)
        {
            Vector3 p = frame.InverseTransformPoint(g.hips.position), went = p - g.last;
            g.last = p;
            if (!g.known) { g.known = true; g.speed = Vector3.zero; return; }
            if (went.magnitude > Mathf.Max(2.5f, 30f * dt)) { g.rides = false; g.speed = Vector3.zero; return; }   // put somewhere else
            g.speed = Vector3.Lerp(went / dt, g.speed, Mathf.Exp(-dt / .06f));

            var light = g.on.light;
            float was = g.s;
            g.s = light.Nearest(p, out _);
            Vector3 q = light.Point(g.s, out Vector3 dir), right = Vector3.Cross(Vector3.up, dir).normalized;
            g.side = Vector3.Dot(p - q, right);
            g.aside = Vector3.Dot(g.speed, right);
            float along = Vector3.Dot(g.speed, dir), high = p.y - q.y;
            if (!g.rides)
            {
                if (Time.time < g.calm || g.s > light.Length - .6f || Mathf.Abs(high) > RideHigh + .3f || Mathf.Abs(g.side) > T.SideOut) return;
                bool joins = g.s < JoinWithin;
                bool carried = ObstacleClock.Authority && rides != null && rides.IsRiding(g.who);   // known here: at once
                if (!carried && (along < (joins ? JoinFrom : SeenFrom) || high < LiftedFrom)) return;   // who runs through the ring is lower
                if (g.on.branch >= 0 && prisms.Tipped(g.on.branch)) return;               // that light is out
                g.rides = true;
                g.since = Time.time;
                if (joins) Play("JwLightIn", g.hips.position, 2f, 22f);   // else first seen on its way: only the glide
                return;
            }
            if (light.points.Length > 2 && was < light.at[1] && g.s >= light.at[1])
                Play("JwMirrorBend", frame.TransformPoint(light.points[1]), 3f, 24f);
            if (g.s >= light.Length - .3f)
            {
                Leave(g);
                Play("JwLightOut", frame.TransformPoint(light.points[light.points.Length - 1]), 2f, 20f);
                return;
            }
            // Off it: its speed along the light is gone at once (T.FallKeep) and it drops or is over the side.
            bool stopped = along < 4f && Time.time > g.since + .4f && (high < -.1f || high > .3f || Mathf.Abs(g.side) > T.SideOut - .2f);
            if (stopped || high < -.6f || high > .9f || Mathf.Abs(g.side) > T.SideOut + .1f)
            {
                Leave(g);
                Play("JwLightFall", g.hips.position, 2f, 20f);
            }
        }

        static void Leave(Glider g)
        {
            g.rides = false;
            g.calm = Time.time + .6f;
        }

        // C22, C23 where it is judged.
        void Met(Vector3 at, bool shove)
        {
            if (!ready || Time.time < metFrom) return;
            metFrom = Time.time + .1f;
            if (shove) Play("JwRiderShove", at, 2f, 22f);
            else Play("JwRiderBump", at, 2f, 20f);
        }

        // ... and elsewhere: two within reach of each other's bodies bump as often as the ride lets them (T.BumpCool); one
        // thrown aside faster than it can steer, with somebody near who did not just bump it, was shoved.
        void Meetings()
        {
            for (int i = 0; i < gliders.Count; i++)
            {
                var a = gliders[i];
                if (!a.rides) continue;
                bool company = false;
                for (int j = 0; j < gliders.Count; j++)
                {
                    var b = gliders[j];
                    if (j == i || !b.rides || b.on != a.on) continue;
                    float ds = Mathf.Abs(b.s - a.s), side = Mathf.Abs(b.side - a.side);
                    if (ds < T.ShoveReach + .4f && side < T.ShoveSide + .8f) company = true;
                    if (j < i || ds > T.MeetAlong + .05f || side > T.MeetSide + .05f || Time.time < a.bumpFrom || Time.time < b.bumpFrom) continue;
                    a.bumpFrom = b.bumpFrom = Time.time + T.BumpCool;
                    if (Time.time < a.shoveFrom - .5f || Time.time < b.shoveFrom - .5f) continue;   // the shove's own
                    a.bumped = b.bumped = Time.time;
                    Play("JwRiderBump", (a.hips.position + b.hips.position) * .5f, 2f, 20f);
                }
                if (company && Mathf.Abs(a.aside) > T.SideV + .9f && Time.time >= a.shoveFrom && Time.time > a.bumped + .3f)
                {
                    a.shoveFrom = Time.time + .9f;
                    Play("JwRiderShove", a.hips.position, 2f, 22f);
                }
            }
        }

        // C18: a voice for each rider, the nearest to the ear first.
        void Glides(float dt)
        {
            Vector3 ear = SectionSoundGate.EarOr(frame.position);
            int riding = 0;
            Glider nearest = null;
            foreach (var g in gliders)
            {
                g.away = g.rides ? (g.hips.position - ear).sqrMagnitude : float.PositiveInfinity;
                if (g.rides) riding++;
                if (g.rides && (nearest == null || g.away < nearest.away)) nearest = g;
            }
            if (riding > GlideVoices) gliders.Sort((a, b) => a.away.CompareTo(b.away));
            for (int v = 0; v < GlideVoices; v++)
                if (gliding[v] != null && (!gliding[v].rides || (riding > GlideVoices && gliders.IndexOf(gliding[v]) >= GlideVoices))) gliding[v] = null;
            int given = 0;
            foreach (var g in gliders)
            {
                if (!g.rides) continue;
                if (++given > GlideVoices) break;
                if (System.Array.IndexOf(gliding, g) >= 0) continue;
                int free = -1;
                for (int v = 0; v < GlideVoices; v++)
                    if (gliding[v] == null && glides[v] != null && (free < 0 || glides[v].volume < glides[free].volume)) free = v;
                if (free >= 0) gliding[free] = g;
            }
            for (int v = 0; v < GlideVoices; v++)
            {
                var a = glides[v];
                if (a == null) continue;
                var g = gliding[v];
                if (g == null)
                {
                    Turn(a, "JwLightRide", a.transform.position, 0f, a.pitch, dt, GlideDown);
                    if (winds[v] != null) Turn(winds[v], "JwLightWind", winds[v].transform.position, 0f, winds[v].pitch, dt, GlideDown);
                    continue;
                }
                float speed = g.speed.magnitude, rush = (speed - T.RideV) / (T.SprintV - T.RideV);
                float gain = speed < T.RideV ? Mathf.Lerp(.6f, .85f, speed / T.RideV) : Mathf.Lerp(.85f, 1f, rush);
                float wind = speed < T.RideV ? Mathf.Lerp(.45f, .8f, speed / T.RideV) : Mathf.Lerp(.8f, 1f, rush);
                float pitch = speed < T.RideV ? Mathf.Lerp(.88f, 1f, speed / T.RideV) : Mathf.Lerp(1f, 1.18f, rush);
                float mine = g == nearest ? 1f : OthersGlide;
                Turn(a, "JwLightRide", g.hips.position, gain * mine, pitch, dt, GlideUp);
                Turn(winds[v], "JwLightWind", g.hips.position, wind * mine, pitch, dt, GlideUp);
            }
        }

        // For the check: how loud the glide reaches the ear now (the two loops' AudioSource volumes after the distance and the
        // section's gate, of their own).
        public (float ride, float wind) GlideAtEar
        {
            get
            {
                Vector3 ear = SectionSoundGate.EarOr(frame.position);
                float ride = 0f, wind = 0f;
                for (int v = 0; v < GlideVoices; v++)
                {
                    if (glides[v] != null) ride = Mathf.Max(ride, AtEar(glides[v], ear) / VolumeOf("JwLightRide"));
                    if (winds[v] != null) wind = Mathf.Max(wind, AtEar(winds[v], ear) / VolumeOf("JwLightWind"));
                }
                return (ride, wind);
            }
        }

        static float AtEar(AudioSource a, Vector3 ear)
        {
            if (!a.isPlaying) return 0f;
            float d = (a.transform.position - ear).magnitude, gate = a.TryGetComponent(out SectionSoundGate g) ? g.Gain : 1f;
            return a.volume * gate * (1f - Mathf.Clamp01((d - a.minDistance) / (a.maxDistance - a.minDistance)));
        }

        /// <summary>The hips whose ride is asked for (Ride): its light is looked at wherever the ear is.</summary>
        public Transform Watched;

        /// <summary>Whether the body with these hips rides a light now, for its own screen (RoyalJewelWorkshopRideView): the way it
        /// goes there (world), its speed (m/s) and how far is left (m).</summary>
        public bool Ride(Transform hips, out Vector3 way, out float speed, out float left)
        {
            foreach (var g in gliders)
            {
                if (!g.rides || g.hips != hips) continue;
                g.on.light.Point(g.s, out Vector3 dir);
                way = frame.TransformDirection(dir);
                speed = g.speed.magnitude;
                left = g.on.light.Length - g.s;
                return true;
            }
            way = Vector3.zero;
            speed = left = 0f;
            return false;
        }

        // For the check: the riders heard now, and the loudest glide's volume (of its own) and pitch.
        public (int riders, float gain, float pitch) Gliding
        {
            get
            {
                int n = 0;
                float gain = 0f, pitch = 0f;
                foreach (var g in gliders) if (g.rides) n++;
                foreach (var a in glides)
                    if (a != null && a.volume / VolumeOf("JwLightRide") > gain) { gain = a.volume / VolumeOf("JwLightRide"); pitch = a.pitch; }
                return (n, gain, pitch);
            }
        }
    }
}
