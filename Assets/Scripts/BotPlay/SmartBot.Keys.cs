using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // Stage 2b-13 (flag keys, RigWork/ai-bot-test/human_ref/STAGE2B_SPEC.md): a keyboard and a mouse between the planner
    // and the pawn. A person moves with W, A, S and D, eight ways measured from the camera, at full speed or not at all,
    // and steers by turning the camera: so on a plain walk (KeysKind: no bar, geyser, lip or maneuver in reach) the move
    // is no longer the planner's exact direction but the nearest key's, and the camera follows where the walk wants to go
    // as a hand on a mouse does - it rests while the walk is nearly on its line, comes after it with a lag, and flicks
    // when it is far off. The planners' maneuvers, holds and every Cmd near a hazard keep today's exact steering, and
    // Guard still has the last word. Every draw here is mrng's; with the flag off nothing in this file runs.
    public sealed partial class SmartBot
    {
        // ---- the keys
        int keyK = -1;                             // the key held, in eighths of a turn clockwise from the camera's forward:
                                                   // 0 W, 1 W+D, 2 D, 3 S+D, 4 S, 5 S+A, 6 A, 7 W+A; -1 none
        double keyPressAt = -99;                        // it was pressed (or let go) at
        bool keysOn;                               // the motor had the pawn in the last frame it was asked
        double keysSeen = -99;
        bool keysStopped;                          // the key is up: the goal is a stop's length away
        double keysUpUntil = -1;                   // the key is up until (the first part of a flick over 120 degrees)
        double keysFrozenUntil = -1;               // the key stays as it is until (a flick in flight, a glance that swerves)
        double keysTightUntil = -1;                // Guard stepped in: today's steering until
        double keyTapUntil = -1, keyTapReady = -1; // a strafe key tapped to get back on the line, instead of the mouse
        float keysGoalDist = 3.5f;

        // ---- the camera (camYaw = camBase + camOu)
        float camBase, camOu, camOuTau, camTol;
        bool camMoving;                            // the mouse is moving after the goal (the pursuit); else it rests
        float keysAim = -1f;                       // where the walk goes (deg, garden frame), the camera's goal; -1 none
        double flickAt = -1;                       // a flick in flight since
        float flickA, flickD, flickLen, flickOver;
        bool flickNow;                             // Guard stepped in: flick to the goal

        // ---- glances
        double glanceNext = -1, lookBackNext = -1, glanceUntil = -1;   // (the first two on keysClock)
        double keysClock;                          // seconds the keyboard has had the pawn (the glances' clock)
        float glanceYaw, glanceDrift;
        bool glanceSwerve;
        Vector3 glanceFrom, glanceLine;

        public int Flicks, Glances, LookBacks, KeyTaps, KeySwitches;
        public float FreeSeconds;

        // Which motor a planner's walk gets: Free on a plain walk with nothing in reach that needs exact feet.
        //  plaza      no spin bar's sweep within 3 m (rounding, jumping and stepping back from a bar stay exact)
        //  canal      no geyser within its need + 2.5 m
        //  ramp       all of it (railed)
        //  gate yard  2 m past the boats' edge, no water within 2 m
        // The drums' two landings stay exact: the walk there is the drum planner's way to its ready spot.
        void KeysKind(ref Cmd c, GardenStage stage)
        {
            if (!H.Keys || c.Motor != MotorKind.Exact || c.Tight) return;
            if (c.Jump || c.Shove || c.NoGuard || c.Speed <= 0f || c.Dir.sqrMagnitude > .001f || c.Feed.sqrMagnitude > 1e-6f) return;
            if (Locked() || waitKey != null || tapPhase != 0 || hop != null) return;
            switch (stage)
            {
                case GardenStage.Plaza:
                    foreach (var bar in g.Bars) if (Flat(pL - bar.Pivot).magnitude < bar.Reach + 3f) return;
                    break;
                case GardenStage.Canal:
                    foreach (var gy in g.Geysers) if (Flat(pL - gy.Pos).magnitude <= gy.Radius + .45f + 2.5f) return;
                    break;
                case GardenStage.Ramp:
                    break;
                case GardenStage.GateYard:
                    if (pL.z < GardenModel.YardZ + 2f || KeysNearWater(2f)) return;
                    break;
                default:
                    return;
            }
            c.Motor = MotorKind.Free;
        }

        // Water (or a drop) within r, eight ways round.
        bool KeysNearWater(float r)
        {
            for (int k = 0; k < 8; k++)
                if (!Solid(pL + Quaternion.AngleAxis(k * 45f, Vector3.up) * Vector3.forward * r, feetY)) return true;
            return false;
        }

        // Hands asks, for a Cmd it is about to turn into a stick: does the keyboard take this frame? Only a walk that
        // wants at least a run: a key is full speed, and a planner that slows down to keep its distance (LaneSpeed, a
        // queue) keeps today's steering (s2c_keys16: with every walk on the keys the bots reached the drums bunched,
        // drum falls 79 -> 137; fix of 2b-13).
        bool KeysTake(Cmd c, Vector3 want) =>
            c.Motor == MotorKind.Free && !c.Tight && T >= keysTightUntil && want.sqrMagnitude >= (RunSpeed - .3f) * (RunSpeed - .3f)
            && Pawn.Grounded && Pawn.State == PawnState.Active;

        float KeysU() => (float)mrng.NextDouble();

        // The key for a walk that wants to go along `want` (garden frame, m/s) with `left` m to its goal's stop ring
        // (negative: a run along a direction, no stop): the garden-frame move, length 1 or 0.
        Vector3 KeysMove(Vector3 want, float left)
        {
            FreeSeconds += stepDt;
            keysClock += stepDt;
            float wantYaw = Yaw(want);
            keysAim = wantYaw;
            keysGoalDist = left >= 0f ? Mathf.Max(1f, left) : 3.5f;
            if (!keysOn || T - keysSeen > .25)
            {
                // the hands come onto the keys: the key nearest the way it wants, the mouse on its way after the goal
                keysOn = true;
                keyK = -1;
                keysStopped = false;
                keysUpUntil = keysFrozenUntil = keyTapUntil = -1;
                camMoving = true;
            }
            keysSeen = T;
            GlanceMaybe(wantYaw);
            // a stop: the key comes up where the pawn's own braking (29 m/s2) and a moment's slop end at the goal, and
            // stays up until the goal has moved half a metre on
            if (left >= 0f)
            {
                float v = Flat(vL).magnitude;
                if (!keysStopped && v * v / 58f + v * P.StopSlop >= left) keysStopped = true;
                else if (keysStopped && left > .5f) keysStopped = false;
                if (keysStopped) { KeyUp(); return Vector3.zero; }
            }
            if (T < keysUpUntil) { KeyUp(); return Vector3.zero; }
            // a glance that swerves: the key stays down as the camera turns, until the body is that far off its line
            if (glanceSwerve && T < glanceUntil
                && Mathf.Abs(Vector3.Cross(Flat(pL - glanceFrom), glanceLine).y) >= glanceDrift)
            {
                glanceSwerve = false;
                keysFrozenUntil = -1;
            }
            float off = Mathf.DeltaAngle(camYaw, wantYaw);            // the way it wants, measured from the camera
            int near = ((Mathf.RoundToInt(off / 45f) % 8) + 8) % 8;
            bool held = T - keyPressAt >= P.KeyHold;
            if (keyK < 0) KeyDown(near);
            else if (T < keyTapUntil || T < keysFrozenUntil) { }
            else if (keyTapUntil > 0)
            {
                // the tap is over: W again, and the next correction is the mouse's
                keyTapUntil = -1;
                if (keyK != 0) KeyDown(0);
            }
            else
            {
                float err = Mathf.Abs(Mathf.DeltaAngle(camYaw + 45f * keyK, wantYaw));
                if (err > 35f && held && near != keyK) KeyDown(near);
                else if (keyK != 0 && Mathf.Abs(off) < 12f && held) KeyDown(0);
            }
            return Quaternion.AngleAxis(camYaw + 45f * keyK, Vector3.up) * Vector3.forward;
        }

        void KeyDown(int k)
        {
            if (keyK >= 0 && k != keyK) KeySwitches++;
            keyK = k;
            keyPressAt = T;
        }

        void KeyUp()
        {
            if (keyK < 0) return;
            keyK = -1;
            keyPressAt = T;
        }

        // A frame the keyboard does not take (a maneuver, a hold, a tight spot): the camera goes on following the
        // planner's own move, and the keys start afresh when the next plain walk comes.
        void KeysRest(Vector3 move)
        {
            keysOn = false;
            keysStopped = false;
            glanceUntil = -1;
            glanceSwerve = false;
            keysFrozenUntil = keysUpUntil = keyTapUntil = -1;
            keysAim = move.sqrMagnitude > .0025f ? Yaw(move) : -1f;
        }

        // Guard changed a key's move (an edge ahead of it): today's steering for a second, the camera flicks to the goal,
        // a glance ends.
        void KeysGuarded()
        {
            keysTightUntil = T + 1.0;
            flickNow = true;
            glanceUntil = -1;
            glanceSwerve = false;
        }

        // A dive goes where the body already runs: SocialDive and DiveHop wait for the body to face within 35 degrees of
        // the dive (it turns as the pawn runs on; the callers try again).
        bool KeysFacing(Vector3 dir)
        {
            if (!H.Keys) return true;
            var face = Flat(g.LDir(Pawn.Facing));
            return face.sqrMagnitude < 1e-6f || dir.sqrMagnitude < 1e-6f || Vector3.Angle(face, Flat(dir)) <= 35f;
        }

        // ------------------------------------------------------------------ the camera (MotorWatch, every frame)

        void CamKeys(float dt, float follow)
        {
            if (camOuTau <= 0f)
            {
                camOuTau = .3f + .5f * KeysU();
                camBase = camYaw;
                camTol = CamTol();
            }
            // Outside the keyboard's stretches (a maneuver, a hold, an act, a fall) the hand just follows where the body
            // goes, as before the flag but eased (the bot's PursuitTau, at most 200 degrees a second): no rest, no flick.
            // (s2c_keys16: the camera stood still there and flicked after the body, 94 % of the flicks and 93 % of the
            // glances the tells counted came from those stretches; fix of 2b-13.)
            if ((!keysOn || T - keysSeen > .25) && T >= glanceUntil && flickAt < 0 && !(H.Look && T < lookUntil))
            {
                float e = Mathf.DeltaAngle(camBase, follow);
                camBase += Mathf.Sign(e) * Mathf.Min(Mathf.Abs(e) * (1f - Mathf.Exp(-dt / Mathf.Max(.05f, P.PursuitTau))), 200f * dt);
                camOu += -camOu / camOuTau * dt;
                camMoving = true;   // (the walk that comes next starts with the mouse on its way)
                keysAim = -1f;
                flickNow = false;
                camBase = Mathf.Repeat(camBase, 360f);
                camYaw = Mathf.Repeat(camBase + camOu, 360f);
                return;
            }
            float aim = T < glanceUntil ? glanceYaw
                : H.Look && T < lookUntil && lookDir.sqrMagnitude > .01f ? Yaw(lookDir) : keysAim;
            keysAim = -1f;   // (Hands sets it again in a frame the pawn walks)
            // the hand's own unsteadiness while it moves the mouse (an OU process), fading when it rests
            bool busy = camMoving || flickAt >= 0;
            camOu += -camOu / camOuTau * dt + (busy ? P.CamNoise * Mathf.Sqrt(2f * dt / camOuTau) * BotPersona.Gauss(mrng, 1f) : 0f);
            if (flickAt >= 0)
            {
                float u = (float)((T - flickAt) / Mathf.Max(.02f, flickLen));
                if (u < 1f) camBase = flickA + flickD * (u * u * u * (10f + u * (6f * u - 15f)));   // (minimum jerk)
                else
                {
                    camBase = flickA + flickD;
                    flickAt = -1;
                    // it overshot: a short correction onto the goal
                    if (flickOver != 0f && aim >= 0f) Flick(aim, true);
                    flickOver = 0f;
                }
            }
            else if (aim >= 0f)
            {
                float err = Mathf.DeltaAngle(camBase, aim), a = Mathf.Abs(err);
                if (flickNow || a >= P.FlickAt) Flick(aim, false);
                else if (camMoving)
                {
                    float step = Mathf.Min(a * (1f - Mathf.Exp(-dt / Mathf.Max(.05f, P.PursuitTau))), 200f * dt);
                    camBase += Mathf.Sign(err) * step;
                    if (a - step < 1.5f) { camMoving = false; camTol = CamTol(); }
                }
                else if (a > camTol && T >= keyTapUntil)
                {
                    // off its line by more than the hand lets it be: a tap of a strafe key (W+A or W+D, as long as it takes
                    // to step back onto the line), or the mouse
                    if (keysOn && keyK == 0 && a < 25f && T >= keyTapReady && T >= keysFrozenUntil && T >= glanceUntil
                        && KeysU() < P.StrafeUse)
                    {
                        float v = Mathf.Max(1.5f, Flat(vL).magnitude);
                        float tap = Mathf.Clamp(keysGoalDist * Mathf.Sin(a * Mathf.Deg2Rad) / (.707f * v), P.KeyHold, .5f);
                        KeyDown(err > 0f ? 1 : 7);
                        keyTapUntil = T + tap;
                        keyTapReady = keyTapUntil + 1.0;
                        camTol = CamTol();
                        KeyTaps++;
                    }
                    else camMoving = true;
                }
            }
            flickNow = false;
            camBase = Mathf.Repeat(camBase, 360f);
            camYaw = Mathf.Repeat(camBase + camOu, 360f);
        }

        // How far off the goal the resting hand lets the camera be: wider for a clumsier aim (the persona's AimNoise).
        float CamTol() => Mathf.Max(2f, P.AimNoise * (.6f + KeysU()));

        // A flick to `aim`: (.12 + .0015 x degrees) x the bot's pace seconds, 150 degrees in .28-.40 s; six in ten overshoot
        // by 5-15 degrees and correct in .1-.25 s; one in five of those up to 120 degrees is a slow swing of about a second
        // instead (skeptic correction S8). Over 120 degrees the key comes up for its first 40-60 %; else the key stays as
        // it is while the flick flies (the body turns with the camera). `fix`: the correction after an overshoot.
        void Flick(float aim, bool fix)
        {
            float d = Mathf.DeltaAngle(camBase, aim), a = Mathf.Abs(d);
            flickA = camBase;
            flickAt = T;
            flickOver = 0f;
            camMoving = false;
            if (fix)
            {
                flickD = d;
                flickLen = .1f + .15f * KeysU();
                return;
            }
            bool slow = a <= 120f && KeysU() < .2f;
            flickLen = slow ? (1f + .5f * KeysU()) * Mathf.Clamp(a / 120f, .4f, 1f) : (.12f + .0015f * a) * P.FlickPace;
            if (!slow && KeysU() < .6f) flickOver = Mathf.Sign(d) * Mathf.Min(5f + 10f * KeysU(), .3f * a);
            flickD = d + flickOver;
            Flicks++;
            if (!keysOn) return;
            if (a > 120f) keysUpUntil = T + flickLen * (.4f + .2f * KeysU());
            else if (!slow && T >= glanceUntil) keysFrozenUntil = T + flickLen;
        }

        // ------------------------------------------------------------------ glances (on a plain walk)

        // Now and then (the bot's GlanceRate a minute of plain walking) the camera turns to someone within 9 m who is 40 to
        // 120 degrees off it, a downed one first, for .4-1.2 s and back: the strafe keys hold the line (the bot's StrafeUse)
        // or the body swerves with the camera for half a metre to a metre. Less often (.3-.7 a minute) it whips round to
        // look behind and back after .5-1 s. Both clocks count the seconds the keyboard has the pawn (keysClock), as the
        // rates are meant: on the game's own clock they ran on while a planner steered, so a glance was overdue each time
        // the keyboard took the pawn again - 234 of the 286 glances of s2c_keysb16 came within .3 s of that moment, most
        // of them look-backs (12-14).
        void GlanceMaybe(float wantYaw)
        {
            if (glanceNext < 0)
            {
                // (each bot's own phase, skeptic correction S11)
                glanceNext = keysClock + KeysGap(60f / Mathf.Max(.2f, P.GlanceRate));
                lookBackNext = keysClock + KeysGap(60f / (.3f + .4f * KeysU()));
                return;
            }
            if (T < glanceUntil + .6 || flickAt >= 0 || T < keyTapUntil || T < keysTightUntil + 1.0 || Flat(vL).magnitude < 1.5f) return;
            if (keysClock >= lookBackNext)
            {
                lookBackNext = keysClock + KeysGap(60f / (.3f + .4f * KeysU()));
                glanceYaw = Mathf.Repeat(camBase + 180f + BotPersona.Gauss(mrng, 12f), 360f);
                glanceUntil = T + .4 + .5 + .5 * KeysU();
                glanceSwerve = false;
                LookBacks++;
                world.Line("bot_glance")?.S("bot", Name).S("at", "back").S("stage", Stage.ToString()).End();
                return;
            }
            if (keysClock < glanceNext) return;
            glanceNext = keysClock + KeysGap(60f / Mathf.Max(.2f, P.GlanceRate));
            SmartBot pick = null;
            float best = 9f;
            bool pickDown = false;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Pawn == null) continue;
                var rel = Flat(o.Local - pL);
                float d = rel.magnitude;
                if (d > 9f || d < .8f) continue;
                float ang = Mathf.Abs(Mathf.DeltaAngle(camBase, Yaw(rel)));
                if (ang < 40f || ang > 120f) continue;
                bool down = o.Pawn.State != PawnState.Active;
                if (pick == null || (down && !pickDown) || (down == pickDown && d < best)) { pick = o; best = d; pickDown = down; }
            }
            if (pick == null) { glanceNext = keysClock + 2.0 + 3.0 * KeysU(); return; }   // (nobody to look at: soon again)
            glanceYaw = Yaw(Flat(pick.Local - pL));
            glanceUntil = T + .4 + .8 * KeysU();
            glanceSwerve = KeysU() >= P.StrafeUse;
            glanceDrift = .5f + .5f * KeysU();
            glanceFrom = pL;
            glanceLine = Quaternion.AngleAxis(wantYaw, Vector3.up) * Vector3.forward;
            if (glanceSwerve) keysFrozenUntil = glanceUntil;
            Glances++;
            world.Line("bot_glance")?.S("bot", Name).S("at", pick.Name).S("stage", Stage.ToString())
                 .I("ang", Mathf.RoundToInt(Mathf.DeltaAngle(camBase, glanceYaw))).B("swerve", glanceSwerve).B("down", pickDown).End();
        }

        // An exponential gap with that mean (s).
        double KeysGap(float mean) => -System.Math.Log(1.0 - mrng.NextDouble() * .999) * mean;

        public BotPlayLog KeysSummary(BotPlayLog l) =>
            l?.F("free_s", FreeSeconds, "0.#").I("flicks", Flicks).I("glances", Glances).I("look_backs", LookBacks)
             .I("key_taps", KeyTaps).I("key_switches", KeySwitches);
    }
}
