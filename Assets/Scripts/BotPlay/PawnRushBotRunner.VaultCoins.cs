using System;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.ProtectKing;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.BotPlay
{
    // 왕실 금고실's coin field (beat B, R928/R929/R958): from the forecourt (local z 18) to J1 (60.65) two lanes (x -+3.2) of
    // seven rows of round coin stacks, a step higher each, 0.85 m apart on the lane line; rows 5 - 7 ride pistons (0.35 m up and
    // down on 4 s, the lanes half a cycle apart), gems swing across the gaps after rows 2, 4 and 6, and six guards on the side
    // walls (three a side, each watching its lane's half of two rows) turn to a pawn they see, hold a red laser on its chest,
    // lock it and shoot down the locked line - a hit knocks the pawn down and pushes it across the top, into the pit. The
    // route's bots hop blind and stand where they are shot: vb2 (12-19) fell 68 times here, 57 of them 1 - 2 s after a
    // knockdown, 49 off row 5 (the first piston row, guard 5's band). Here as the game's own vault test bot does it
    // (Assets/Scripts/PawnRushEditor/RoyalVaultBotTest.cs, Towers, HopHeld and GuardDodge; its Sprint and Jumper rules, by bot):
    // a lane (lined up on the forecourt and on the rest pair), a hop off or onto a piston row or over a gem's gap only when the
    // Rules say it lands and clears the gem (TowerHopOk, CoinHopGoes) with a margin either side; the Jumper also waits for the
    // next top's middle to be free (and may take the other lane on the rest); under a guard's shot coming (its laser locked,
    // or the shot due within 0.5 s, its gun on the bot's chest) a bot goes on at once when that takes it 1.2 m off the shot's
    // line in time, else it steps across the line and holds there until the shot is past. Through: on J1 (the bridge helper
    // takes it on). -botNoVaultCoins: the route's rules as before.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoVaultCoins = Array.IndexOf(BotPlayConfig.Args, "-botNoVaultCoins") >= 0;

        public sealed class VaultCoinRun
        {
            public int Node = -1, Hops, Dodges, DodgeHops, Hits, DodgeGuard = -1, DodgedGuard = -1, Switches;
            public bool Going, InAir, Careful, DodgeHop;
            public float Lane, Since, TakeoffAt = -99f, SettledOn = -99f, LastJump = -99f, LaneSwitchedAt = -99f, HeldSince = -1f, HeldMost;
            public double DodgedShot = double.NaN, DodgePast;
            public Vector3 DodgeTo;
            public string Held;
        }

        const float CoinTakeoffEdge = .2f, CoinTopTaken = 1.3f, CoinTouchdown = .45f, CoinHopDecide = 1.2f;
        const double CoinStartup = .25, DodgeLead = .5, DodgeBeyond = 1.5, DodgeHopMargin = 0;
        const float DodgeNear = 1f, DodgeStep = 1.2f, DodgeKeepSide = .35f, DodgeRoom = .5f, DodgeThere = .25f;

        static float CoinRadius(int k) => (float)R.TowerDiameter(k) / 2f;

        static float CoinTopY(int k, int side, double t) =>
            k <= 0 ? (float)R.Ground : k > R.TowerCount ? (float)R.Gallery : (float)R.TowerTop(k, side, t);

        static float CoinLineUpZ(int k) => k == 0 ? (float)R.ForecourtZ1 - 1.4f : (float)R.TowerZ(k);

        static Vector3 CoinAim(float lane, int next, double t) =>
            new Vector3(lane, CoinTopY(next, lane < 0f ? R.SideWest : R.SideEast, t), next > R.TowerCount ? (float)R.J1Z0 + 1.5f : (float)R.TowerZ(next));

        static bool CoinTimed(int k) => R.TowerMoves(k) || R.TowerMoves(k + 1) || R.GemAfterRow(k) >= 0;

        // Which top the bot stands on by its ground's height and footprint (-1 none): 0 the forecourt .. TowerCount + 1 J1.
        static int CoinTopUnder(Vector3 p, float ground, double t)
        {
            float lane = (float)R.TowerLaneX;
            int near = p.x < 0f ? R.SideWest : R.SideEast;
            for (int k = 0; k <= R.TowerCount + 1; k++)
            {
                if (Mathf.Abs(ground - CoinTopY(k, near, t)) > .25f) continue;
                if (k == 0) { if (p.z <= R.ForecourtZ1 + .1f) return k; continue; }
                if (k > R.TowerCount) { if (p.z >= R.J1Z0 - .1f) return k; continue; }
                float z = (float)R.TowerZ(k), r = CoinRadius(k);
                for (int s = -1; s <= 1; s += 2)
                    if (new Vector2(p.x - s * lane, p.z - z).magnitude <= r + .1f) return k;
            }
            return -1;
        }

        // How far along dir the bot is from its top's edge.
        static float CoinEdgeAhead(int k, Vector3 p, Vector3 dir)
        {
            if (k == 0)
            {
                float edgeZ = (float)R.ForecourtZ1;
                return dir.z > .05f ? (edgeZ - p.z) / dir.z : edgeZ - p.z;
            }
            float r = CoinRadius(k);
            var c = new Vector3(p.x >= 0f ? (float)R.TowerLaneX : -(float)R.TowerLaneX, 0f, (float)R.TowerZ(k));
            var d = new Vector3(p.x - c.x, 0f, p.z - c.z);
            float b = Vector3.Dot(d, dir), disc = b * b - (d.sqrMagnitude - r * r);
            return disc < 0f ? 0f : -b + Mathf.Sqrt(disc);
        }

        // How far inside its top a point is (the nearer stack of the row).
        static float CoinInsideTop(int k, Vector3 p)
        {
            if (k == 0) return (float)R.ForecourtZ1 - p.z;
            if (k > R.TowerCount) return p.z - (float)R.J1Z0;
            float r = CoinRadius(k), z = (float)R.TowerZ(k), lane = (float)R.TowerLaneX;
            return Mathf.Max(r - new Vector2(p.x - lane, p.z - z).magnitude, r - new Vector2(p.x + lane, p.z - z).magnitude);
        }

        // Why a timed hop off row k on lane `side` taken off at `at` at v does not go, m either side: "coin" while the pistons
        // would not let it land, "gem" while the gem would meet it (RoyalVaultBotTest.HopHeld); null when it goes.
        static string CoinHopHeld(int k, int side, double at, double v, double m)
        {
            if (R.TowerMoves(k) || R.TowerMoves(k + 1))
                for (int i = -1; i <= 1; i++)
                    if (!R.TowerHopOk(k, side, at + i * m, v)) return "coin";
            if (R.GemAfterRow(k) < 0) return null;
            double edge = at + CoinTakeoffEdge / v;
            for (int i = -1; i <= 1; i++)
                if (!R.CoinHopGoes(k, side, edge + i * m, v)) return "gem";
            return null;
        }

        // Another bot standing near the next top's middle.
        bool CoinTaken(Bot self, Transform frame, Vector3 top)
        {
            foreach (var o in bots)
            {
                if (o == self || o.Pawn == null || o.Pawn.Hips == null || o.Section != self.Section) continue;
                var q = frame.InverseTransformPoint(o.Pawn.Hips.position);
                if (q.y < top.y - .3f || q.y > top.y + 1.6f) continue;
                if (new Vector2(q.x - top.x, q.z - top.z).magnitude < CoinTopTaken) return true;
            }
            return false;
        }

        static readonly RaycastHit[] coinRays = new RaycastHit[16];

        // The ground's height under the hips (the frame's), NaN with none within 1.2 m.
        static float CoinGround(Transform frame, RagdollPawn pawn)
        {
            var from = pawn.Hips.position + frame.up * .1f;
            int n = Physics.RaycastNonAlloc(from, -frame.up, coinRays, 1.3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 at = default;
            for (int i = 0; i < n; i++)
            {
                if (coinRays[i].collider.GetComponentInParent<RagdollPawn>() != null) continue;
                if (coinRays[i].distance < best) { best = coinRays[i].distance; at = coinRays[i].point; }
            }
            return best < float.MaxValue ? frame.InverseTransformPoint(at).y : float.NaN;
        }

        void VaultCoinsEnd(Bot b) => b.Coins = null;

        void OnVaultGuardStruck(int g, ImportedObstacleActor actor)
        {
            var who = actor?.gameObject;
            if (who == null) return;
            foreach (var b in bots)
            {
                if (b.Pawn == null || (b.Pawn.gameObject != who && !who.transform.IsChildOf(b.Pawn.transform) && !b.Pawn.transform.IsChildOf(who.transform))) continue;
                var c = b.Coins;
                if (c != null) c.Hits++;
                log.Line("vault_guard_hit", RaceClock).S("bot", b.Name).I("guard", g + 1).I("top", c != null ? c.Node : -1)
                   .B("dodging", c != null && c.DodgeGuard == g).End();
                if (c != null && c.DodgeGuard == g) { c.DodgeGuard = -1; c.DodgeHop = false; }
                return;
            }
        }

        bool VaultCoinsStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoVaultCoins || b.Pawn == null || b.Pawn.Hips == null || b.InCorridor || round == null || b.Section < 0
                || b.Section >= round.Sections.Count)
            {
                if (b.Coins != null) VaultCoinsEnd(b);
                return false;
            }
            var face = VaultFaceIn(b.Section);
            if (face == null) { if (b.Coins != null) VaultCoinsEnd(b); return false; }
            if (!face.GuardsLooked)
            {
                face.GuardsLooked = true;
                face.Guards = face.Vault.GetComponentInChildren<VaultGuards>(true);
                if (face.Guards != null) face.Guards.Struck += OnVaultGuardStruck;
            }
            var pawn = b.Pawn;
            var frame = face.Vault.transform;
            var p = frame.InverseTransformPoint(pawn.Hips.position);
            var c = b.Coins;
            int j1 = R.TowerCount + 1;
            bool near = p.z > 10f && p.z < R.J1Z0 + .8 && Mathf.Abs(p.x) < 9f && p.y > -1.2f && p.y < 6f;
            if (!near)
            {
                if (c != null && p.y <= -1.2f)
                    log.Line("vault_coin_fall", clock).S("bot", b.Name).I("top", c.Node).F("lane", c.Lane, "0.#").I("hits", c.Hits)
                       .S("held", c.Held ?? "-").B("careful", c.Careful).F("secs", clock - c.Since, "0.#").End();
                if (c != null) VaultCoinsEnd(b);
                return false;
            }
            bool feet = pawn.Grounded && pawn.State == PawnState.Active;
            if (c == null)
            {
                // (never on J1 itself: through there, it is the bridge's - a run started there ended at once, every frame)
                if (!feet || p.z >= R.J1Z0 - .3) return false;
                c = b.Coins = new VaultCoinRun { Since = clock, Careful = b.Index % 2 == 1 };
                c.Lane = ((b.Index / 2) % 2 == 0 ? -1f : 1f) * (float)R.TowerLaneX;
                log.Line("vault_coin_start", clock).S("bot", b.Name).V("at", p).F("lane", c.Lane, "0.#").B("careful", c.Careful).End();
            }
            double t = ObstacleClock.Now;
            float ground = feet ? CoinGround(frame, pawn) : float.NaN;
            if (feet && !float.IsNaN(ground))
            {
                int top = CoinTopUnder(p, ground, t);
                bool down = p.y - ground < CoinTouchdown || clock - c.TakeoffAt > 1.2f;
                if (c.InAir && clock - c.TakeoffAt > .25f && down) { c.InAir = false; c.SettledOn = clock; }
                if (!c.InAir && top >= 0) c.Node = top;
            }
            if (c.Node < 0)
            {
                if (p.z < R.ForecourtZ1 && feet) c.Node = 0;
                else return false;
            }
            if (c.Node >= j1)
            {
                log.Line("vault_coin_through", clock).S("bot", b.Name).F("lane", c.Lane, "0.#").B("careful", c.Careful).F("secs", clock - c.Since, "0.#")
                   .I("hops", c.Hops).I("dodges", c.Dodges).I("dodge_hops", c.DodgeHops).I("hits", c.Hits).I("switches", c.Switches)
                   .F("held_most", c.HeldMost, "0.#").End();
                VaultCoinsEnd(b);
                return false;
            }
            if (c.DodgeGuard >= 0 && t >= c.DodgePast)
            {
                log.Line("vault_guard_dodged", clock).S("bot", b.Name).I("guard", c.DodgeGuard + 1).B("hop", c.DodgeHop).I("top", c.Node).End();
                c.DodgeGuard = -1;
                c.DodgeHop = false;
            }
            int k = c.Node, next = k + 1, side = c.Lane < 0f ? R.SideWest : R.SideEast;
            bool careful = c.Careful, timed = CoinTimed(k);
            double v = !careful && pawn.Stamina >= ScaleSprintStamina ? R.SprintSpeed : R.RunSpeed, margin = careful ? .25 : .1;
            var aim = CoinAim(c.Lane, next, t);
            Vector3 dir = Vector3.zero;
            bool jump = false, waiting = false;
            if (CoinGuardDodge(b, c, face, frame, p, ground, k, next, side, careful, timed, aim, v, clock, t, out var away, out bool holding))
            {
                dir = away;
                waiting = holding;
                if (holding) c.Held = "guard";
            }
            else
            {
                bool decided = true;
                if ((k == 0 || k == R.TowerRest) && !c.InAir && feet)
                {
                    if (k == R.TowerRest && careful && !c.Going && clock - c.LaneSwitchedAt > 2f && CoinTaken(b, frame, aim)
                        && !CoinTaken(b, frame, CoinAim(-c.Lane, next, t)))
                    {
                        c.Lane = -c.Lane;
                        side = c.Lane < 0f ? R.SideWest : R.SideEast;
                        c.LaneSwitchedAt = clock;
                        c.Switches++;
                        aim = CoinAim(c.Lane, next, t);
                    }
                    if (Mathf.Abs(p.x - c.Lane) > .5f)
                    {
                        dir = ScaleToward(p, new Vector3(c.Lane, p.y, CoinLineUpZ(k)));
                        decided = false;
                    }
                }
                if (decided)
                {
                    dir = ScaleToward(p, aim);
                    if (!c.InAir && feet)
                    {
                        float edge = CoinEdgeAhead(k, p, dir);
                        if (!c.Going && edge < CoinHopDecide && ((careful && next < j1) || timed))
                        {
                            string held = null;
                            if (careful && next < j1 && CoinTaken(b, frame, aim)) held = "taken";
                            else if (timed)
                            {
                                bool standing = frame.InverseTransformDirection(pawn.Hips.linearVelocity).z < .5 * v;
                                double at = t + (standing ? CoinStartup : 0) + Math.Max(0, edge - CoinTakeoffEdge) / v;
                                held = CoinHopHeld(k, side, at, v, margin);
                            }
                            if (held != null)
                            {
                                waiting = true;
                                dir = Vector3.zero;
                                c.Held = held;
                                if (c.HeldSince < 0f) c.HeldSince = clock;
                            }
                            else
                            {
                                c.Going = true;
                                c.HeldSince = -1f;
                            }
                        }
                        if (!waiting && clock - c.SettledOn >= .15f && clock - c.LastJump >= .6f
                            && (edge <= CoinTakeoffEdge || !ScaleTopAhead(frame, p, dir, CoinTopY(k, side, t))))
                        {
                            jump = true;
                            c.InAir = true;
                            c.Going = false;
                            c.TakeoffAt = clock;
                            c.LastJump = clock;
                            c.Hops++;
                        }
                    }
                }
            }
            if (waiting)
            {
                c.HeldMost = Mathf.Max(c.HeldMost, c.HeldSince >= 0f ? clock - c.HeldSince : 0f);
                if (clock - c.Since < 90f) b.Waiting = true;
            }
            var fwd = frame.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
            var move = frame.TransformDirection(dir);
            move.y = 0f;
            input = default;
            input.move = move.sqrMagnitude > 1e-4f ? Vector3.ClampMagnitude(move, 1f) : Vector3.zero;
            input.aim = move.sqrMagnitude > .01f ? move.normalized : fwd;
            input.sprint = !careful && !waiting && dir.sqrMagnitude > 1e-4f;
            input.jump = jump;
            return true;
        }

        // RoyalVaultBotTest.GuardDodge: a guard whose laser is locked, or whose shot is due within DodgeLead s, its gun's point
        // within DodgeNear of the bot's chest, is a shot coming. The bot goes on at once when its way on (the hop it waits for, if
        // that goes now by the Rules) carries the body DodgeStep off the shot's line by the time the shot reaches it; else it steps
        // across the line - toward its top's middle, or on the side it stands if DodgeKeepSide off, keeping DodgeRoom inside its
        // top - and holds there until the shot is DodgeBeyond past. True while it steers a step (`dir`; holding: at the spot).
        bool CoinGuardDodge(Bot b, VaultCoinRun c, VaultFace face, Transform frame, Vector3 p, float ground, int k, int next, int side,
                            bool careful, bool timed, Vector3 aim, double v, float clock, double t, out Vector3 dir, out bool holding)
        {
            dir = Vector3.zero;
            holding = false;
            var guards = face.Guards;
            if (guards == null) return false;
            var gf = guards.Frame != null ? guards.Frame : frame;
            if (c.DodgeGuard >= 0)
            {
                if (c.DodgeHop) return false;
                dir = ScaleHoldTight(p, c.DodgeTo);
                holding = new Vector2(c.DodgeTo.x - p.x, c.DodgeTo.z - p.z).magnitude < DodgeThere;
                return true;
            }
            if (c.InAir || !b.Pawn.Grounded || k < 1 || k > R.TowerCount) return false;
            var hipsW = b.Pawn.Hips.position;
            float gy = float.IsNaN(ground) ? p.y - .3f : ground;
            var chest = gf.InverseTransformPoint(frame.TransformPoint(new Vector3(p.x, gy, p.z))) + Vector3.up * (float)R.GuardAimLift;
            int g = -1;
            var s = default(R.GuardState);
            for (int i = 0; i < R.GuardCount && g < 0; i++)
            {
                var state = guards.State(i);
                bool coming = state.Phase == R.GuardPhase.Lock || (state.Phase == R.GuardPhase.Track && R.GuardFireAt(state) - t < DodgeLead);
                if (!coming || (new Vector3((float)state.AimX, (float)state.AimY, (float)state.AimZ) - chest).magnitude > DodgeNear) continue;
                g = i;
                s = state;
            }
            if (g < 0) return false;
            double fire = R.GuardFireAt(s);
            if (g == c.DodgedGuard && Math.Abs(fire - c.DodgedShot) < 1e-3) return false;
            R.GuardShotLine(g, s, out double mx, out double my, out double mz, out double dx, out double dy, out double dz);
            var u = new Vector2((float)dx, (float)dz);
            if (u.sqrMagnitude < 1e-6f) u = new Vector2(-R.GuardSide(g), 0f);
            u.Normalize();
            var n = new Vector3(-u.y, 0f, u.x);
            float off = (chest.x - (float)mx) * n.x + (chest.z - (float)mz) * n.z;
            double along = Math.Max(0, (chest.x - mx) * dx + (chest.y - my) * dy + (chest.z - mz) * dz);
            double reaches = fire + along / R.GuardShotSpeed, past = fire + (along + DodgeBeyond) / R.GuardShotSpeed;
            var way = ScaleToward(p, aim);
            bool lined = k != R.TowerRest || Mathf.Abs(p.x - c.Lane) <= .5f;
            if (lined && way.sqrMagnitude > 0f)
            {
                bool standing = frame.InverseTransformDirection(b.Pawn.Hips.linearVelocity).z < .5 * v;
                double startup = standing ? CoinStartup : 0;
                float edge = CoinEdgeAhead(k, p, way);
                bool free = !(careful && next <= R.TowerCount && CoinTaken(b, frame, aim)), within = c.Going || edge <= CoinHopDecide;
                bool goes = c.Going || (free && (!timed || CoinHopHeld(k, side, t + startup + Math.Max(0, edge - CoinTakeoffEdge) / v, v, DodgeHopMargin) == null));
                double cap = within ? (goes ? double.PositiveInfinity : 0) : timed || !free ? Math.Max(0, edge - CoinHopDecide) : double.PositiveInfinity;
                double travel = Math.Min(v * Math.Max(0, reaches - t - startup), cap);
                var across = gf.InverseTransformDirection(frame.TransformDirection(way));
                if (Mathf.Abs(off + (across.x * n.x + across.z * n.z) * (float)travel) >= DodgeStep)
                {
                    if (within && goes) c.Going = true;
                    CoinStartDodge(b, c, g, fire, past, true, p, clock, k);
                    return false;
                }
            }
            var pg = gf.InverseTransformPoint(hipsW);
            var mid = gf.InverseTransformPoint(frame.TransformPoint(new Vector3(p.x >= 0f ? (float)R.TowerLaneX : -(float)R.TowerLaneX, p.y, (float)R.TowerZ(k))));
            int first = Mathf.Abs(off) >= DodgeKeepSide ? (off > 0f ? 1 : -1) : ((mid.x - pg.x) * n.x + (mid.z - pg.z) * n.z >= 0f ? 1 : -1);
            for (int i = 0; i < 4; i++)
            {
                int sign = i % 2 == 0 ? first : -first;
                float share = i < 2 ? 1f : .75f;
                var to = frame.InverseTransformPoint(gf.TransformPoint(pg + n * ((sign * DodgeStep - off) * share)));
                to.y = p.y;
                if (CoinInsideTop(k, to) < DodgeRoom) continue;
                CoinStartDodge(b, c, g, fire, past, false, to, clock, k);
                c.Going = false;
                dir = ScaleHoldTight(p, to);
                return true;
            }
            return false;
        }

        void CoinStartDodge(Bot b, VaultCoinRun c, int g, double fire, double past, bool hop, Vector3 to, float clock, int k)
        {
            c.DodgeGuard = c.DodgedGuard = g;
            c.DodgedShot = fire;
            c.DodgePast = past;
            c.DodgeHop = hop;
            c.DodgeTo = to;
            c.Dodges++;
            if (hop) c.DodgeHops++;
            log.Line("vault_guard_dodge", clock).S("bot", b.Name).I("guard", g + 1).B("hop", hop).I("top", k).F("in", (float)(fire - ObstacleClock.Now), "0.##").End();
        }
    }
}
