using System;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.BotPlay
{
    // 왕실 금고실's great scales (beat H, R928): from the terrace's lip (local z 132) two columns of round pans (x -+4.9, south
    // z 138.55, north 148.35, 6.5 m round) to the mint landing (z 154.9), every gap 3.3 m - over what a jump carries, so every
    // hop is a jump and a dive (the left click pressed in the air, the user's "점프+슬라이딩") - and the pans tilt under their
    // riders' weight with a sway on the clock (VaultScales, up to 0.5 m higher or lower than the terrace). The route's rules
    // never dive: every one of vp9's 12 no_progress rescues (12-19) came at the lip. Here as the game's own vault test bot
    // does it (Assets/Scripts/PawnRushEditor/RoyalVaultBotTest.cs, Scales and ScaleHopAhead, its careful rule): a column, the
    // one fewer bots are making for; two places a floor in single file on its line (the lip, the south pan, the north pan),
    // the first RunUp short of the floor's far edge, more bots queued behind the lip; the bot on a floor's first place hops
    // when a jump and a dive carries onto the next floor as the scales will stand when it comes down (the live state stepped
    // on by RoyalVaultRules.ScaleStep through the run-up and the air time, the hopping bot off its pan) with a margin of rise,
    // and a place there is free; it sprints to the edge, jumps within TakeoffEdge of it (or once the floor ahead is gone),
    // and dives as late as still carries. After ScaleStallBreak s at a first place the margin is dropped. Through: on its
    // feet on the mint landing. -botNoVaultScales: the route's rules as before.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoVaultScales = Array.IndexOf(BotPlayConfig.Args, "-botNoVaultScales") >= 0;

        public sealed class VaultScaleRun
        {
            public int Col, Floor = -2, Hops, Dives, Landings;
            public bool Going, InAir, Waiting;
            public float Since, TakeoffAt = -99f, SettledOn = -99f, LastJump = -99f, DiveAt = -1f, StallSince = -1f, StallMost;
            public double DiveDelay = -1;
        }

        const float ScaleRunUp = 1.5f, ScaleFileGap = 1f, ScaleStallBreak = 6f, ScaleTakeoffEdge = .2f, ScaleQueueNear = 1.2f;
        const double ScaleStartup = .25, ScaleDiveSpare = .3, ScaleDiveLatest = .5, ScaleSprintStamina = .3;
        const int ScaleSlots = 2;
        static readonly RaycastHit[] scaleRays = new RaycastHit[8];

        struct ScaleState
        {
            public float Roll, RollSpeed, Pitch, PitchSpeed;
            public int SouthWest, SouthEast, NorthWest, NorthEast;
            public double Clock;
        }

        static int ScaleRowOf(int floor) => floor == 0 ? R.ScaleSouth : floor == 1 ? R.ScaleNorth : 0;

        static float ScaleLineX(int col) => R.ScalePanCentreX(col);

        // Floor f's far edge on the line x of column col (the near side of the gap after it): the terrace's lip, a pan's rim.
        static float ScaleFarEdge(int col, int floor, float x)
        {
            if (floor < 0) return (float)R.ChasmZ0;
            float d = x - ScaleLineX(col), r = (float)R.ScalePanRadius;
            return (float)(floor == 0 ? R.ScaleSouthZ : R.ScaleNorthZ) + Mathf.Sqrt(Mathf.Max(0f, r * r - d * d));
        }

        static int ScaleTableAt(int col, int floor) => ((col > 0 ? 1 : 0) * 3 + floor + 1) * ScaleSlots;

        static Vector3 ScaleSpotAt(int col, int floor, int q)
        {
            float line = ScaleLineX(col);
            return new Vector3(line, (float)R.Terrace, ScaleFarEdge(col, floor, line) - ScaleRunUp - ScaleFileGap * q);
        }

        static Vector3 ScaleQueueAt(int col, Bot b) =>
            new Vector3(ScaleLineX(col) + (b.Index % 3 - 1) * .9f, (float)R.Terrace,
                        (float)R.ChasmZ0 - ScaleRunUp - ScaleFileGap * ScaleSlots - .9f * (1 + b.Index / 3 % 3));

        // The floor under the hips (col: whose pan): -1 the terrace, 0 / 1 a south / north pan, 2 the mint landing, -2 a gap.
        static int ScaleFloorOf(Vector3 p, out int col)
        {
            col = p.x < 0f ? R.ScaleWest : R.ScaleEast;
            if (p.z < R.ChasmZ0 + .05) return -1;
            if (p.z > R.ChasmZ1 - .05) return 2;
            for (int c = R.ScaleWest; c <= R.ScaleEast; c += 2)
                for (int row = R.ScaleSouth; row <= R.ScaleNorth; row += 2)
                    if (R.ScaleOverPan(c, row, p.x, p.z))
                    {
                        col = c;
                        return row < 0 ? 0 : 1;
                    }
            return -2;
        }

        static float ScaleTopOf(in ScaleState s, int col, int floor) =>
            floor < 0 || floor > 1 ? (float)R.Terrace : R.ScalePanTop(col, ScaleRowOf(floor), s.Roll, s.Pitch);

        static float ScaleRiseSpeed(in ScaleState s, int col, int floor) =>
            floor < 0 || floor > 1 ? 0f : -R.ScaleArm * (col * s.RollSpeed + ScaleRowOf(floor) * s.PitchSpeed);

        static void StepScaleState(ref ScaleState s, double seconds, float dt)
        {
            int steps = Mathf.Max(0, Mathf.RoundToInt((float)(seconds / dt)));
            for (int i = 0; i < steps; i++)
            {
                int west = s.SouthWest + s.NorthWest, east = s.SouthEast + s.NorthEast, south = s.SouthWest + s.SouthEast, north = s.NorthWest + s.NorthEast;
                R.ScaleStep(ref s.Roll, ref s.RollSpeed, R.ScaleRollTarget(east, west, s.Clock), dt);
                R.ScaleStep(ref s.Pitch, ref s.PitchSpeed, R.ScalePitchTarget(north, south, s.Clock), dt);
                s.Clock += dt;
            }
        }

        // Whether a hop off `floor` of `col` taken toTakeoff s from now at v carries over `gap` onto the next floor with `margin`
        // of rise to spare, as a jump and a dive (diveAfter: the latest dive that still does). RoyalVaultBotTest.ScaleHopAhead.
        static bool ScaleHopCarries(ScaleState s, int col, int floor, double toTakeoff, double gap, double v, double margin, out double diveAfter)
        {
            float dt = Mathf.Max(.005f, Time.fixedDeltaTime);
            StepScaleState(ref s, toTakeoff, dt);
            if (floor == 0 && col < 0) s.SouthWest = Math.Max(0, s.SouthWest - 1);
            if (floor == 0 && col > 0) s.SouthEast = Math.Max(0, s.SouthEast - 1);
            if (floor == 1 && col < 0) s.NorthWest = Math.Max(0, s.NorthWest - 1);
            if (floor == 1 && col > 0) s.NorthEast = Math.Max(0, s.NorthEast - 1);
            double h0 = ScaleTopOf(s, col, floor), up = Math.Max(.5, R.JumpUpSpeed + ScaleRiseSpeed(s, col, floor));
            double boost = (up * up - R.JumpUpSpeed * R.JumpUpSpeed) / (2 * R.RiseGravity);
            double rise = ScaleTopOf(s, col, floor + 1) - h0 - boost;
            StepScaleState(ref s, R.JumpAirSeconds(rise), dt);
            rise = ScaleTopOf(s, col, floor + 1) - h0 - boost;
            double need = ScaleTakeoffEdge + gap + ScaleDiveSpare;
            for (double after = ScaleDiveLatest; after >= R.DiveAfter - 1e-9; after -= .02)
                if (R.JumpDiveReach(rise + margin, v, after) + R.DiveChest >= need)
                {
                    diveAfter = after;
                    return true;
                }
            diveAfter = -1;
            return false;
        }

        static ScaleState LiveScaleState(VaultScales scales)
        {
            var s = new ScaleState { Clock = ObstacleClock.Now };
            if (scales == null) return s;
            s.Roll = scales.Roll;
            s.RollSpeed = scales.RollSpeed;
            s.Pitch = scales.Pitch;
            s.PitchSpeed = scales.PitchSpeed;
            s.SouthWest = scales.Riders(R.ScaleWest, R.ScaleSouth);
            s.SouthEast = scales.Riders(R.ScaleEast, R.ScaleSouth);
            s.NorthWest = scales.Riders(R.ScaleWest, R.ScaleNorth);
            s.NorthEast = scales.Riders(R.ScaleEast, R.ScaleNorth);
            return s;
        }

        // Places: the one the bot holds in table[first..first+count), else the lowest free one (now its), else -1; with moveUp a
        // bot holding one moves to a lower one as it frees. A place whose bot left the scales is free.
        static int ScaleClaim(Bot[] t, int first, int count, Bot b, bool moveUp)
        {
            int held = -1;
            for (int i = first; i < first + count; i++)
            {
                if (t[i] != null && t[i] != b && t[i].Scale == null) t[i] = null;
                if (t[i] == b) held = i;
            }
            if (held >= 0 && !moveUp) return held;
            for (int i = first; i < first + count; i++)
            {
                if (held >= 0 && i >= held) return held;
                if (t[i] == null)
                {
                    if (held >= 0) t[held] = null;
                    t[i] = b;
                    return i;
                }
            }
            return held;
        }

        static void ScaleFree(Bot[] t, int first, int count, Bot b)
        {
            for (int i = first; i < first + count; i++)
                if (t[i] == b) t[i] = null;
        }

        void VaultScalesEnd(Bot b, VaultFace face)
        {
            if (face != null) ScaleFree(face.ScalePlaces, 0, face.ScalePlaces.Length, b);
            b.Scale = null;
        }

        bool ScaleTopAhead(Transform frame, Vector3 p, Vector3 dir, float topY)
        {
            var from = frame.TransformPoint(p + dir * .25f + Vector3.up * .1f);
            float length = Mathf.Max(.3f, p.y - topY + .5f);
            int n = Physics.RaycastNonAlloc(from, -frame.up, scaleRays, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (scaleRays[i].collider.GetComponentInParent<RagdollPawn>() != null) continue;
                if (frame.InverseTransformPoint(scaleRays[i].point).y >= topY - .15f) return true;
            }
            return false;
        }

        bool VaultScalesStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoVaultScales || b.Pawn == null || b.Pawn.Hips == null || b.InCorridor || round == null || b.Section < 0
                || b.Section >= round.Sections.Count)
            {
                if (b.Scale != null) VaultScalesEnd(b, null);
                return false;
            }
            var face = VaultFaceIn(b.Section);
            if (face == null) { if (b.Scale != null) VaultScalesEnd(b, null); return false; }
            if (!face.ScalesLooked)
            {
                face.ScalesLooked = true;
                face.Scales = face.Vault.GetComponentInChildren<VaultScales>(true);
            }
            var pawn = b.Pawn;
            var frame = face.Vault.transform;
            var p = frame.InverseTransformPoint(pawn.Hips.position);
            var c = b.Scale;
            bool near = p.z > R.TerraceZ0 + .5 && p.z < R.ChasmZ1 + 2.5 && Mathf.Abs(p.x) < (float)R.TerraceX1 + .5f
                        && p.y > R.Terrace - 1.2 && p.y < R.Terrace + 1.6;
            if (!near)
            {
                if (c != null && p.y < R.Terrace - 1.2 && p.z > R.ChasmZ0 - .5)
                    log.Line("vault_scale_fall", clock).S("bot", b.Name).I("col", c.Col).I("floor", c.Floor).I("hops", c.Hops)
                       .I("landings", c.Landings).F("secs", clock - c.Since, "0.#").End();
                if (c != null) VaultScalesEnd(b, face);
                return false;
            }
            var fwd = frame.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
            bool feet = pawn.Grounded && pawn.State == PawnState.Active;
            if (c == null)
            {
                // (it starts on its feet on the terrace, never in a hop it did not make)
                if (!feet || p.z > R.ChasmZ0) return false;
                c = b.Scale = new VaultScaleRun { Since = clock };
            }
            // Landed after a hop: down on a floor, never stuck in the air.
            if (c.InAir && feet && clock - c.TakeoffAt > .25f) { c.InAir = false; c.SettledOn = clock; }
            if (c.InAir && clock - c.TakeoffAt > 1.6f) { c.InAir = false; c.SettledOn = clock; }
            if (!c.InAir && feet && p.z >= R.ChasmZ1 + R.BodyHalf)
            {
                log.Line("vault_scale_through", clock).S("bot", b.Name).I("col", c.Col).F("secs", clock - c.Since, "0.#").I("hops", c.Hops)
                   .I("dives", c.Dives).I("landings", c.Landings).F("stall", c.StallMost, "0.#").End();
                VaultScalesEnd(b, face);
                return false;
            }
            var places = face.ScalePlaces;
            if (c.Col == 0)
            {
                int near0 = p.x < 0f ? R.ScaleWest : R.ScaleEast, west = 0, east = 0;
                foreach (var o in bots)
                    if (o != b && o.Scale != null && o.Scale.Col != 0 && o.Section == b.Section)
                    {
                        if (o.Scale.Col < 0) west++;
                        else east++;
                    }
                c.Col = west == east ? near0 : west < east ? R.ScaleWest : R.ScaleEast;
                log.Line("vault_scale_start", clock).S("bot", b.Name).I("col", c.Col).V("at", p).F("stamina", pawn.Stamina, "0.##").End();
            }
            Vector3 dir;
            bool jump = false, waiting = false;
            if (c.InAir || !feet)
            {
                c.StallSince = -1f;
                dir = ScaleToward(p, new Vector3(ScaleLineX(c.Col), p.y, p.z + 2f));
            }
            else
            {
                int floor = ScaleFloorOf(p, out int under);
                if (floor == -2 || floor == 2)
                    dir = ScaleToward(p, new Vector3(floor == 2 ? p.x : ScaleLineX(c.Col), p.y, p.z + 2f));
                else
                {
                    if (floor >= 0 && under != c.Col)
                    {
                        // Pushed onto the other column's pan: on from that column.
                        ScaleFree(places, 0, places.Length, b);
                        c.Col = under;
                        c.Floor = -2;
                    }
                    int col = c.Col;
                    if (floor != c.Floor)
                    {
                        if (floor == c.Floor + 1 && c.Floor >= -1)
                        {
                            c.Landings++;
                            log.Line("vault_scale_land", clock).S("bot", b.Name).I("col", col).I("floor", floor).F("secs", clock - c.Since, "0.#").End();
                        }
                        for (int f = -1; f < floor; f++) ScaleFree(places, ScaleTableAt(col, f), ScaleSlots, b);
                        c.Floor = floor;
                        c.Going = false;
                        c.StallSince = -1f;
                    }
                    int first = ScaleTableAt(col, floor), place = ScaleClaim(places, first, ScaleSlots, b, true);
                    if (place < 0)
                    {
                        // (only behind the lip: a pan's place is claimed before the hop onto it)
                        c.StallSince = -1f;
                        waiting = true;
                        var at = floor < 0 ? ScaleQueueAt(col, b) : new Vector3(ScaleLineX(col), p.y, p.z);
                        dir = floor < 0 ? ScaleHold(p, at, .3f) : ScaleHoldTight(p, at);
                    }
                    else
                    {
                        int q = place - first;
                        var spot = ScaleSpotAt(col, floor, q);
                        if (c.Going && p.z < spot.z - .6f) c.Going = false;   // pushed back: decide again
                        dir = Vector3.zero;
                        bool decided = c.Going;
                        if (!c.Going)
                        {
                            float off = new Vector2(spot.x - p.x, spot.z - p.z).magnitude;
                            if (q > 0 || off > ScaleQueueNear)
                            {
                                c.StallSince = -1f;
                                if (off > .35f) dir = ScaleToward(p, spot);
                                else { waiting = true; dir = ScaleHoldTight(p, spot); }
                            }
                            else
                            {
                                int next = floor + 1;
                                bool carries = ScaleHopFrom(b, c, face, frame, p, col, floor, clock);
                                if (!carries || (next <= 1 && ScaleClaim(places, ScaleTableAt(col, next), ScaleSlots, b, false) < 0))
                                {
                                    if (c.StallSince < 0f) c.StallSince = clock;
                                    c.StallMost = Mathf.Max(c.StallMost, clock - c.StallSince);
                                    waiting = true;
                                    dir = ScaleHoldTight(p, spot);
                                }
                                else
                                {
                                    c.StallSince = -1f;
                                    c.Going = true;
                                    decided = true;
                                }
                            }
                        }
                        if (decided)
                        {
                            // On to the edge along the line and over: a jump within TakeoffEdge of it, or once no floor is ahead.
                            float edge = ScaleFarEdge(col, floor, p.x);
                            dir = ScaleToward(p, new Vector3(ScaleLineX(col), p.y, edge + 1.5f));
                            if (clock - c.SettledOn >= .15f && clock - c.LastJump >= .6f
                                && (edge - p.z <= ScaleTakeoffEdge || !ScaleTopAhead(frame, p, dir, ScaleTopOf(LiveScaleState(face.Scales), col, floor))))
                            {
                                jump = true;
                                c.InAir = true;
                                c.TakeoffAt = clock;
                                c.LastJump = clock;
                                c.Hops++;
                                c.DiveAt = clock + (float)(c.DiveDelay >= 0 ? c.DiveDelay : R.DiveAfter);
                                log.Line("vault_scale_hop", clock).S("bot", b.Name).I("col", col).I("floor", floor).F("dive", c.DiveAt - clock, "0.##")
                                   .F("stamina", pawn.Stamina, "0.##").F("edge", edge - p.z, "0.##").End();
                                c.DiveDelay = -1;
                            }
                        }
                    }
                }
            }
            // The dive, pressed once at its time (set with the hop's jump).
            bool dive = c.DiveAt > 0f && clock >= c.DiveAt;
            if (dive)
            {
                c.DiveAt = -1f;
                c.Dives++;
            }
            c.Waiting = waiting;
            // (a planned wait is no lack of progress, for a minute)
            if (waiting && clock - c.Since < 60f) b.Waiting = true;
            var move = frame.TransformDirection(dir);
            move.y = 0f;
            input = default;
            input.move = move.sqrMagnitude > 1e-4f ? Vector3.ClampMagnitude(move, 1f) : Vector3.zero;
            input.aim = move.sqrMagnitude > 1e-4f ? move.normalized : fwd;
            input.sprint = !waiting && dir.sqrMagnitude > 1e-4f;
            input.jump = jump;
            input.shove = dive;
            return true;
        }

        // Whether the bot at its floor's first place hops now (RoyalVaultBotTest.ScaleHopFrom, the careful rule): its take-off at
        // its pace from where it stands (Startup more from standing), the sprint while the stamina holds, a margin of rise (none
        // after ScaleStallBreak s stalled there).
        bool ScaleHopFrom(Bot b, VaultScaleRun c, VaultFace face, Transform frame, Vector3 p, int col, int floor, float clock)
        {
            double v = b.Pawn.Stamina >= ScaleSprintStamina ? R.SprintSpeed : R.RunSpeed;
            double margin = .05 + .05 * (b.Index % 2);
            if (c.StallSince >= 0f && clock - c.StallSince >= ScaleStallBreak) margin = 0;
            bool standing = frame.InverseTransformDirection(b.Pawn.Hips.linearVelocity).z < .5 * v;
            double toTakeoff = (standing ? ScaleStartup : 0) + Math.Max(0, ScaleFarEdge(col, floor, p.x) - ScaleTakeoffEdge - p.z) / v;
            double d = Math.Abs(p.x - ScaleLineX(col)), gap = floor == 0 ? R.ScaleRowGap(d) : R.ScaleLedgeGap(d);
            bool go = ScaleHopCarries(LiveScaleState(face.Scales), col, floor, toTakeoff, gap, v, margin, out double after);
            if (go) c.DiveDelay = after;
            return go;
        }

        static Vector3 ScaleToward(Vector3 from, Vector3 to)
        {
            var d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.zero;
        }

        static Vector3 ScaleHold(Vector3 p, Vector3 at, float within)
        {
            var d = at - p;
            d.y = 0f;
            return d.magnitude > within ? d.normalized : Vector3.zero;
        }

        static Vector3 ScaleHoldTight(Vector3 p, Vector3 at)
        {
            var off = at - p;
            off.y = 0f;
            float d = off.magnitude;
            return d > .1f ? off / Mathf.Max(d, .5f) : Vector3.zero;
        }
    }
}
