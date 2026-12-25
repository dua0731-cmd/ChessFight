using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.BotPlay
{
    // 왕실 금고실's climb face (beat 3, R929): 7 rows x 5 files of drawers on a 5.6 m face, from the landing (Gallery) up to the
    // roof's apron (FaceTop); each drawer punches out once in its own hashed 20 s slot and throws a climber off. The pawn climbs
    // by itself (RagdollPawn.UpdateClimb) while Grab is held and its move goes into the face - and the route's rules never hold
    // Grab: a bot stood at the face's foot until its rescue (vp6/vp7 12-19: W2 40 s there, then the no_progress rescue; the
    // route-walked vp2/vp3 had 23 - 24 no_progress rescues a run). A person reads the file's lamp over the face (ClimbFileCue:
    // green while a climb started now stays clear of every punch) and goes on green. Here as the game's own vault test bot does
    // it (Assets/Scripts/PawnRushEditor/RoyalVaultBotTest.cs, ClimbFace, the careful rule): a foot a file (VaultFoot); the file it
    // gets going from soonest, the walk there, those before it and the drawers counted in; there, the stamina for the climb and
    // 1.5 s of the bar more, then the lamp's green with a clear path from a latch 0.2 s on (ClimbPathClear, 0.3 s either side of
    // every punch) through the bot's own reaction (0.2 - 0.5 s, still clear after it): Grab and the move into the face, the same
    // on the wall till it stands on the roof. A latch not taken in 1.2 s is tried again from the foot; the foot is the next one's
    // once its climber is VaultClimbedOff up. -botNoVaultClimb: the route's rules as before.
    // (12-24: there were two feet a file, 0.8 m apart, and in the step a body takes hold of a wall whoever is within 1.35 m of it
    // goes down with it: 43 times in one match, two neighbours gone green together, and 48 s for twelve bots at the foot. One a
    // file now, 2 m apart, the others in line behind, and nobody takes hold with somebody - a person too - that near: WallTurns.)
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoVaultClimb = Array.IndexOf(BotPlayConfig.Args, "-botNoVaultClimb") >= 0;

        public sealed class VaultClimbRun
        {
            public int File = -1, Tries, Misses, Offs;
            public bool Going, Wall;
            public float Since, GoingAt = -99f, GoAt = -1f, LatchedAt = -99f, Peak, Ready = -1f, LookAt = -99f, Crowded = -1f;
        }

        sealed class VaultFace
        {
            public RoyalVaultSection Vault;
            public readonly List<Bot>[] Lines = NewLines();   // who climbs each file next, in their order
            public readonly Bot[] ScalePlaces = new Bot[ScaleSlots * 6];   // the scales' places (PawnRushBotRunner.VaultScales.cs)
            public VaultScales Scales;
            public VaultGuards Guards;   // the coin field's (PawnRushBotRunner.VaultCoins.cs)
            public bool GuardsLooked;
            public readonly Bot[] FrontPlaces = new Bot[BridgeLanes], CoinPlaces = new Bot[BridgeLanes * R.BridgeCoinCount];   // the bridge's
            public bool ScalesLooked;
        }

        readonly Dictionary<int, VaultFace> vaultFaces = new Dictionary<int, VaultFace>();   // by section index (null: no vault)
        readonly Dictionary<int, object> vaultFaceSections = new Dictionary<int, object>();   // the section each was looked up for

        const float VaultFootBack = .7f, VaultLatchTimeout = 1.2f, VaultLineBack = 1.7f, VaultLinePitch = .95f, VaultClimbedOff = 1.8f,
                    VaultEach = 2.2f, VaultCrowdMost = 4f;
        const double VaultLatchLag = .2, VaultMargin = .3, VaultStaminaSpare = 1.5;

        static List<Bot>[] NewLines()
        {
            var lines = new List<Bot>[R.ClimbFiles];
            for (int i = 0; i < lines.Length; i++) lines[i] = new List<Bot>();
            return lines;
        }

        VaultFace VaultFaceIn(int si)
        {
            var s = round.Sections[si];
            // (kept by section index and section: a new round's section there looks again)
            if (vaultFaces.TryGetValue(si, out var f) && vaultFaceSections.TryGetValue(si, out var was) && ReferenceEquals(was, s)) return f;
            var v = s != null ? s.GetComponent<RoyalVaultSection>() : null;
            f = v != null ? new VaultFace { Vault = v } : null;
            vaultFaces[si] = f;
            vaultFaceSections[si] = s;
            return f;
        }

        // Where the k-th in line at a file stands (the vault's frame): the first at its foot, the hips VaultFootBack off the face's
        // front (the pawn's chest rays reach 0.53 m: a step in and it takes hold), the others behind it, out of the way of his hands.
        static Vector3 VaultFoot(int file, int k)
        {
            float z = (float)R.ClimbFaceFrontZ - VaultFootBack;
            if (k > 0) z -= VaultLineBack + (k - 1) * VaultLinePitch;
            return new Vector3((float)R.ClimbFileX(file) + (k == 0 ? 0f : (k & 1) == 0 ? -.35f : .35f), (float)R.Gallery, Mathf.Max(z, (float)R.LandingZ0 + .6f));
        }

        void VaultRelease(Bot b)
        {
            var c = b.Climb;
            if (c == null) return;
            if (c.File >= 0)
                foreach (var f in vaultFaces.Values)
                    if (f != null) f.Lines[c.File].Remove(b);
            c.File = -1;
        }

        void VaultEnd(Bot b)
        {
            VaultRelease(b);
            b.Climb = null;
        }

        // The file it gets going from soonest: the walk there or those before it, then its first clear latch.
        int VaultFile(Bot b, VaultFace face, Vector3 feet, double now)
        {
            int best = -1;
            double soonest = double.MaxValue;
            for (int s = 0; s < face.Lines.Length; s++)
            {
                var line = face.Lines[s];
                line.RemoveAll(o => o == null || o.Climb == null || o.Climb.File != s);
                int before = line.IndexOf(b);
                bool mine = before >= 0;
                if (!mine) before = line.Count;
                var f = VaultFoot(s, 0);
                double walk = Math.Max(new Vector2(f.x - feet.x, f.z - feet.z).magnitude / R.RunSpeed, before * VaultEach);
                double at = walk + R.ClimbClearIn(s, now + walk + VaultLatchLag, R.ClimbUpSpeed, VaultMargin) + (mine ? 0 : .6);
                if (at < soonest) { soonest = at; best = s; }
            }
            return best;
        }

        bool VaultClimbStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoVaultClimb || b.Pawn == null || b.Pawn.Hips == null || b.InCorridor || round == null || b.Section < 0
                || b.Section >= round.Sections.Count)
            {
                VaultEnd(b);
                return false;
            }
            var face = VaultFaceIn(b.Section);
            if (face == null) { VaultEnd(b); return false; }
            var pawn = b.Pawn;
            var frame = face.Vault.transform;
            // (the hips in the vault's frame: on the landing 0.3 - 1.6 m over Gallery, on the roof over FaceTop)
            var feetW = pawn.Hips.position;
            var feet = frame.InverseTransformPoint(feetW);
            bool wall = pawn.Climbing || pawn.ToppingOut;
            bool near = feet.z > R.LandingZ0 + .3 && feet.z < R.FaceZ + 2.5 && Mathf.Abs(feet.x) < (float)R.LandingX1 + .5f
                        && feet.y > R.Gallery - .5 && feet.y < R.FaceTop + 2.5;
            var c = b.Climb;
            if (!near)
            {
                if (c != null && c.Wall) VaultOff(b, c, clock, feet);
                VaultEnd(b);
                return false;
            }
            var fwd = frame.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
            // Through: on its feet on the roof's apron.
            if (!wall && pawn.Grounded && feet.y > R.FaceTop - .2 && feet.z > R.FaceZ - .5)
            {
                if (c != null && c.LatchedAt > -50f)
                    log.Line("vault_climb_top", clock).S("bot", b.Name).F("secs", clock - c.Since, "0.#").F("wall_s", clock - c.LatchedAt, "0.#")
                       .I("tries", c.Tries).I("misses", c.Misses).F("stamina", pawn.Stamina, "0.##").End();
                VaultEnd(b);
                return false;
            }
            if (wall)
            {
                if (c == null) c = b.Climb = new VaultClimbRun { Since = clock };
                if (!c.Wall)
                {
                    c.Wall = true;
                    c.Tries++;
                    c.LatchedAt = clock;
                    c.Peak = feet.y;
                    int file = R.ClimbFileAt(feet.x);
                    log.Line("vault_climb_latch", clock).S("bot", b.Name).I("file", file).S("lamp", file >= 0 ? R.ClimbFileCue(file, ObstacleClock.Now).ToString() : "-")
                       .B("clear", file >= 0 && R.ClimbPathClear(file, ObstacleClock.Now, R.ClimbUpSpeed, 0)).F("stamina", pawn.Stamina, "0.##")
                       .F("waited", c.Ready >= 0f ? clock - c.Ready : -1f, "0.#").I("try", c.Tries).End();
                }
                c.Peak = Mathf.Max(c.Peak, feet.y);
                c.Going = false;
                // (well up it, its foot is free for the next climber)
                if (pawn.ToppingOut || feet.y > R.FaceFoot + pawn.standHeight + VaultClimbedOff) VaultRelease(b);
                input = default;
                input.move = fwd;
                input.aim = fwd;
                input.grab = true;
                return true;
            }
            if (c != null && c.Wall) VaultOff(b, c, clock, feet);
            // Down after a punch, or in the air: its own way of getting up or coming down.
            if (pawn.State != PawnState.Active || !pawn.Grounded || feet.y > R.Gallery + 1.6) return false;
            if (c == null)
            {
                c = b.Climb = new VaultClimbRun { Since = clock };
                log.Line("vault_climb_start", clock).S("bot", b.Name).V("at", feet).F("stamina", pawn.Stamina, "0.##").End();
            }
            if (!c.Going && (c.File < 0 || clock - c.LookAt > .5f || c.LookAt > clock))
            {
                c.LookAt = clock;
                int file = VaultFile(b, face, feet, ObstacleClock.Now);
                if (file != c.File)
                {
                    VaultRelease(b);
                    c.File = file;
                    face.Lines[file].Add(b);
                    c.GoAt = c.Crowded = -1f;
                }
            }
            int k = face.Lines[c.File].IndexOf(b);
            if (k < 0) { face.Lines[c.File].Add(b); k = face.Lines[c.File].Count - 1; }
            var foot = VaultFoot(c.File, k);
            int f0 = c.File;
            if (!c.Going)
            {
                var to = frame.TransformPoint(foot) - feetW;
                to.y = 0f;
                float off = new Vector2(foot.x - feet.x, foot.z - feet.z).magnitude;
                if (off > (k == 0 ? .25f : .35f))
                {
                    input = default;
                    input.move = to.normalized * Mathf.Clamp(off / .5f, .35f, 1f);
                    input.aim = off > .6f ? to.normalized : fwd;
                    c.GoAt = -1f;
                    if (k > 0 || off > .5f) return true;
                }
                else
                {
                    input = default;
                    input.aim = fwd;
                }
                if (k > 0) return true;
                if (c.Ready < 0f) c.Ready = clock;
                double now = ObstacleClock.Now;
                float need = (float)((R.ClimbStaminaShare(R.FaceTop - R.FaceFoot, 1.0) * R.StaminaSeconds + VaultStaminaSpare) / R.StaminaSeconds);
                bool clear = R.ClimbPathClear(f0, now + VaultLatchLag, R.ClimbUpSpeed, VaultMargin);
                // (whoever is that near would go down with it, and it with them)
                var hold = frame.TransformPoint(new Vector3(foot.x, 0f, (float)R.ClimbFaceFrontZ - .3f));
                hold.y = feetW.y;
                bool room = world.Walls.Ask(b, hold, fwd, off, GardenModel.Now) == 0 && WallTurns.Free(hold, pawn);
                if (room) c.Crowded = -1f;
                else if (c.Crowded < 0f) c.Crowded = clock;
                else if (clock - c.Crowded > VaultCrowdMost) room = true;
                if (pawn.Stamina < need || !clear || !room || (c.GoAt < 0f && R.ClimbFileCue(f0, now) != R.Cue.Go))
                {
                    c.GoAt = -1f;
                    return true;
                }
                if (c.GoAt < 0f)
                {
                    uint h = (uint)(b.Index * 7919 + c.Tries * 104729 + c.Misses * 613 + seed * 31);
                    c.GoAt = clock + .1f + .25f * ((h * 2654435761u >> 16) & 1023) / 1023f;
                }
                if (clock < c.GoAt) return true;
                c.Going = true;
                c.GoingAt = clock;
                c.Crowded = -1f;
            }
            if (clock - c.GoingAt > VaultLatchTimeout)
            {
                // (never took hold - the climb's cooldown after a let-go, a body in the way: back to the foot, then again)
                c.Going = false;
                c.Misses++;
                c.GoAt = -1f;
                input = default;
                input.aim = fwd;
                return true;
            }
            input = default;
            input.move = fwd;
            input.aim = fwd;
            input.grab = true;
            return true;
        }

        void VaultOff(Bot b, VaultClimbRun c, float clock, Vector3 feet)
        {
            c.Wall = false;
            c.Going = false;
            c.GoAt = -1f;
            c.Offs++;
            c.Ready = -1f;
            log.Line("vault_climb_off", clock).S("bot", b.Name).F("wall_s", clock - c.LatchedAt, "0.#").F("peak", c.Peak - (float)R.Gallery, "0.#")
               .F("stamina", b.Pawn.Stamina, "0.##").S("state", b.Pawn.State.ToString()).I("try", c.Tries).End();
        }
    }
}
