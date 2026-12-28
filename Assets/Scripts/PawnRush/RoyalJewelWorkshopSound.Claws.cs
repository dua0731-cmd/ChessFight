using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using R = ChessFight.Network.JewelClawRules;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // R1123 12-26, sign 1's other half: the claws that pick players (the list's B1, B2, C8 - C16). A claw's state is already on
    // every PC (RawStoneClaw: the host decides it and sends it, a phase's start as a time on the shared clock), so its sounds
    // are read off that state here and nothing more is sent.
    //   wakes to somebody (B1) - the bridge running after them, faster is louder and higher (C8), its brake where it checks
    //   (C9) - stops over them, the warning, R.Warning before the jaws (B2) - the chain running out (C10) - the jaws meeting
    //   (C11) - and, if somebody is in them, the knock (C12) - wound up (C13, heavier with somebody) - swaying (C14) - let go
    //   over the pit (C15) - and the thud from below as they go into the dust (C16, instead of the pit's own D3).
    public sealed partial class RoyalJewelWorkshopSound
    {
        sealed class Crane
        {
            public RawStoneClaw claw;
            public AudioSource run, lift;
            public JewelClawPhase phase;
            public bool drawn, shut = true, held, tilted;
            public Vector3 at;             // its trolley, last frame
            public float y, speed, wind;   // its hub's height last frame; how fast the trolley runs and the chain winds, smoothed
            public float top;              // the most it ran lately, for the brake
            public float wakeFrom, brakeFrom, swayFrom, letAt = -99f, letZ;
        }

        // Seconds: a phase first seen later than this into it plays nothing (joining late, a clock set back).
        // The warning is worth hearing late: a client on a slow line learns of it late, and still has half a second then.
        const float ClawLate = .3f, WarnLate = .5f;
        // The clip's loudest moment (bake.py's `lead`): the moment the jaws meet.
        const float ShutLead = .009f;
        const float WakeRest = 1.5f, BrakeRest = .9f, SwayRest = 1.3f;
        const float RunLeast = .25f, RunMost = 6f, BrakeFrom = 2.6f, BrakeTo = .45f, WindLeast = .3f, WindMost = 6f;
        const float SwayTilt = .075f;      // radians off the plumb
        const float LetToDust = 2.5f;      // a fall this soon after a claw let go near it is that claw's
        readonly List<Crane> cranes = new List<Crane>();

        void FindClaws()
        {
            foreach (var claw in GetComponentsInChildren<RawStoneClaw>(true))
            {
                if (claw.Hub == null || claw.Trolley == null) continue;
                var c = new Crane { claw = claw, phase = claw.State.Phase };
                c.run = Loop("JwClawRun", claw.Trolley.position, 3f, 20f);
                c.lift = Loop("JwClawLift", claw.Trolley.position, 3f, 20f);
                // three alike: not in step with one another
                if (c.run != null) c.run.time = c.run.clip.length * claw.Index / 3f;
                if (c.lift != null) c.lift.time = c.lift.clip.length * claw.Index / 3f;
                cranes.Add(c);
            }
        }

        void Claws(double now, float dt)
        {
            if (dt < 1e-4f) return;
            foreach (var c in cranes)
            {
                if (c.claw == null) continue;
                var s = c.claw.State;
                R.Advance(ref s, c.claw.Index, now);
                float since = (float)(now - s.Since);
                Vector3 hub = c.claw.Hub.position, trolley = c.claw.Trolley.position;
                bool changed = s.Phase != c.phase;
                c.phase = s.Phase;
                if (changed && s.Phase == JewelClawPhase.Shut) c.shut = c.held = false;
                if (changed && since < (s.Phase == JewelClawPhase.Lock ? WarnLate : ClawLate))
                    switch (s.Phase)
                    {
                        case JewelClawPhase.Track:
                            if (Time.time < c.wakeFrom) break;   // the same pawn at the edge of its stretch, in and out
                            c.wakeFrom = Time.time + WakeRest;
                            Play("JwClawWake", trolley, 3f, 22f);
                            break;
                        case JewelClawPhase.Lock:
                            c.top = 0f;   // this brake is the warning's own
                            Play("JwClawLock", hub, 3f, 26f);
                            break;
                        case JewelClawPhase.Drop:   // heard half way down
                            Play("JwClawDrop", Spot(s, ((float)R.AimY + (float)R.LowY) * .5f), 3f, 26f);
                            break;
                        case JewelClawPhase.Let:
                            c.letAt = Time.time;
                            c.letZ = (float)s.Z;
                            Play("JwClawLet", hub, 3f, 24f);
                            break;
                    }
                if (!c.shut && s.Phase == JewelClawPhase.Shut && since >= (float)R.GrabAt - ShutLead)
                {
                    c.shut = true;
                    Play("JwClawShut", hub + Vector3.down, 3f, 34f);
                }
                // whoever is in them: at once where it is judged, elsewhere as that PC is told (Held in the claw's state)
                bool grips = s.Phase == JewelClawPhase.Shut || s.Phase == JewelClawPhase.Lift;
                if (s.Held && !c.held && grips) Play("JwClawGrab", hub + Vector3.down * T.ClawHang, 3f, 26f);
                if (s.Held) c.held = true;

                R.Hub(s, now, out _, out double y, out _);
                Moves(c, s, trolley, hub, (float)y, dt);
            }
        }

        Vector3 Spot(in JewelClawState s, float y) => frame.TransformPoint(new Vector3((float)s.X, y, (float)s.Z));

        void Moves(Crane c, in JewelClawState s, Vector3 trolley, Vector3 hub, float y, float dt)
        {
            float speed = c.drawn ? (trolley - c.at).magnitude / dt : 0f, wind = c.drawn ? Mathf.Abs(y - c.y) / dt : 0f;
            c.at = trolley;
            c.y = y;
            c.drawn = true;
            if (speed > 14f) speed = c.speed;   // set somewhere else, not run there
            if (wind > 14f) wind = c.wind;
            float k = 1f - Mathf.Exp(-dt / .06f);
            c.speed = Mathf.Lerp(c.speed, speed, k);
            c.wind = Mathf.Lerp(c.wind, wind, k);

            bool runs = s.Phase == JewelClawPhase.Track || s.Phase == JewelClawPhase.Watch;
            c.top = runs ? Mathf.Max(c.speed, c.top - 6f * dt) : 0f;
            if (c.top > BrakeFrom && c.speed < c.top * BrakeTo && Time.time >= c.brakeFrom)
            {
                Play("JwClawBrake", trolley, 3f, 18f, Mathf.Lerp(.6f, 1f, c.top / RunMost));
                c.brakeFrom = Time.time + BrakeRest;
                c.top = 0f;
            }

            float run = Mathf.InverseLerp(RunLeast, RunMost, c.speed);
            Turn(c.run, "JwClawRun", trolley, c.speed < RunLeast ? 0f : Mathf.Lerp(.25f, 1f, Mathf.Sqrt(run)), Mathf.Lerp(.85f, 1.25f, run), dt);
            // the chain's winding; the fall has a sound of its own
            bool falls = s.Phase == JewelClawPhase.Drop || s.Phase == JewelClawPhase.Shut;
            float pull = falls || c.wind < WindLeast ? 0f : Mathf.Lerp(.4f, 1f, c.wind / WindMost) * (s.Held ? 1f : .75f);
            Turn(c.lift, "JwClawLift", trolley, pull, s.Held ? .88f : 1.05f, dt);

            // hanging off the plumb: a clink each time it swings out (braked from Lock to Lift)
            Vector3 hangs = trolley - hub;
            float tilt = new Vector2(hangs.x, hangs.z).magnitude / Mathf.Max(.3f, hangs.y);
            bool braked = s.Phase >= JewelClawPhase.Lock && s.Phase <= JewelClawPhase.Lift;
            if (!braked && !c.tilted && tilt > SwayTilt && Time.time >= c.swayFrom)
            {
                c.swayFrom = Time.time + SwayRest;
                Play(Take("JwClawSway", 2), hub, 2f, 12f, Mathf.Lerp(.7f, 1f, tilt / .2f), Random.Range(.94f, 1.06f));
            }
            c.tilted = tilt > (c.tilted ? SwayTilt * .6f : SwayTilt);
        }

        // A machine's loop: swells and dies in `over` s, and stops altogether while nothing of it moves.
        static void Turn(AudioSource a, string name, Vector3 at, float gain, float pitch, float dt, float over = .1f)
        {
            if (a == null) return;
            a.transform.position = at;
            float to = VolumeOf(name) * gain;
            a.volume = Mathf.MoveTowards(a.volume, to, VolumeOf(name) * dt / over);
            a.pitch = Mathf.Lerp(a.pitch, pitch, 1f - Mathf.Exp(-dt / .08f));
            if (a.volume <= 0f) { if (a.isPlaying) a.Pause(); }
            else if (!a.isPlaying) a.UnPause();
        }

        // Whether a fall into the dust here is somebody a claw has just let go of.
        bool Dropped(Vector3 at)
        {
            Vector3 here = frame.InverseTransformPoint(at);
            foreach (var c in cranes)
                if (Time.time - c.letAt < LetToDust && Mathf.Abs(here.x - T.ClawDropX) < 2.5f && Mathf.Abs(here.z - c.letZ) < 2.5f) return true;
            return false;
        }

        // For the check: how loud a claw's two loops are now, of their own volume.
        public (float run, float lift) Machine(int claw)
        {
            foreach (var c in cranes)
                if (c.claw != null && c.claw.Index == claw)
                    return (c.run != null ? c.run.volume / VolumeOf("JwClawRun") : 0f, c.lift != null ? c.lift.volume / VolumeOf("JwClawLift") : 0f);
            return (0f, 0f);
        }
    }
}
