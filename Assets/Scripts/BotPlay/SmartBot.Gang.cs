using System.Collections.Generic;
using ChessFight.Network;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // One gang-up (Stage 2b-5): two or three of a team on one opponent. A called gang (why pest or lone) has roles: the
    // holder grabs and holds, the hitter dives or headbutts when the victim is free and standing, a third blocks its way.
    // A rescue or payback gang (why rescue or payback) only records that a second attacker joined on purpose; its
    // members keep their own acts.
    public sealed class Gang
    {
        public int Team;
        public SmartBot Victim, Caller, Holder;
        public readonly List<SmartBot> Members = new List<SmartBot>();
        public readonly Dictionary<SmartBot, string> Roles = new Dictionary<SmartBot, string>();
        public readonly Dictionary<SmartBot, double> JoinedAt = new Dictionary<SmartBot, double>();
        public double Since, Until, NextTurnAt, EndAt = -1;
        public int Turns, MaxTurns, Size;
        public string Why, EndWhy;
        public bool ThirdOk;                       // the victim hit a member: a third may join
        public bool Called => Why == "pest" || Why == "lone";
        public string RoleOf(SmartBot b) => Roles.TryGetValue(b, out var r) ? r : null;
    }

    // Each match's gangs (BotWorld.Gangs): the open ones, each team's next call, the victims' cool-downs, the pair limit
    // of rescue and payback gangs (S1), and the recent hurts that make a pest.
    public sealed class GangBoard
    {
        public readonly List<Gang> Open = new List<Gang>();
        public readonly double[] NextAt = { -1, -1 };
        public readonly Dictionary<SmartBot, double> VictimFreeAt = new Dictionary<SmartBot, double>();
        public readonly Dictionary<(SmartBot, SmartBot), double> PairAt = new Dictionary<(SmartBot, SmartBot), double>();
        public readonly List<(SmartBot victim, SmartBot by, double at)> Hurts = new List<(SmartBot, SmartBot, double)>();
        public int Chain, ChainMax;                // linked gangs (one opening within 10 s of another's end, S1 info)
        public double LastEnd = -999;

        public Gang On(int team, SmartBot victim)
        {
            foreach (var gg in Open) if (gg.Team == team && gg.Victim == victim) return gg;
            return null;
        }

        public bool CalledOpen(int team)
        {
            foreach (var gg in Open) if (gg.Team == team && gg.Called) return true;
            return false;
        }

        public void NoteHurt(SmartBot victim, SmartBot by, double at)
        {
            Hurts.Add((victim, by, at));
            Hurts.RemoveAll(h => at - h.at > 30.0);
        }
    }

    // Stage 2b-5's gang-ups (RigWork/ai-bot-test/human_ref/STAGE2B_SPEC.md 2b-5, skeptic corrections M3, M8, M9, S1): a
    // teammate's call, joins, roles, turns and the end of a gang, and MayAttack, the one cap every attack entry asks. All
    // of it runs only under -botHuman gang and draws only from mrng.
    public sealed partial class SmartBot
    {
        Gang gang;                                 // the gang it is in
        double gangLeaveAt = -1;                   // its own leave after the gang's end (U(0, 1.5) s: not all in one frame)
        readonly Dictionary<SmartBot, double> gangRoll = new Dictionary<SmartBot, double>();   // the opportunity a call was rolled for
        readonly Dictionary<SmartBot, double> loneSince = new Dictionary<SmartBot, double>();
        readonly Dictionary<Gang, double> gangJoinAt = new Dictionary<Gang, double>();
        readonly HashSet<Gang> gangRolled = new HashSet<Gang>();

        bool GangHunt => gang != null && act == Act.Hunt && actWhy == "gang";

        // Teammates (not itself) on x now: an act on it, or a dive or headbutt at it a moment ago.
        int AttackersOn(SmartBot x)
        {
            int n = 0;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Team != Team) continue;
                if ((o.target == x && (o.act == Act.Hunt || o.act == Act.Toy || o.act == Act.Drag))
                    || (o.diveAt == x && T - o.divedAt < .8) || (o.buttOn == x && T - o.buttAt < 1.2)) n++;
            }
            return n;
        }

        // The one cap (M9) every attack asks: hunt, camp, toy, scuffle, Dive, SocialDive, headbutt and gang turn. Never at
        // one that is maneuvering (M3). Only a gang's members go for its victim, at most 3; any other victim takes one
        // attacker a team. A rescue or a payback on its own attacker is exempt from all but the cap of 3 (M8), and a full
        // gang makes room for it. At most 2 acts with a target on the quay and the boats together (the lobby cap).
        bool MayAttack(SmartBot x, string why)
        {
            if (!H.Gang) return true;
            if (x == null || x.Pawn == null || x.Maneuvering()) return false;
            bool exempt = why == "rescue" || why == "revenge";
            var gg = world.Gangs.On(Team, x);
            int n = AttackersOn(x);
            if (gg != null)
            {
                if (gg.Members.Contains(this)) return n < 3;
                if (!exempt) return false;
                return n < 3 || GangMakeRoom(gg);
            }
            if (n >= (exempt ? 3 : 1)) return false;
            return exempt || LobbyOk(x);
        }

        bool LobbyOk(SmartBot x)
        {
            if (x.Stage != GardenStage.Quay && x.Stage != GardenStage.Boats) return true;
            int n = 0;
            foreach (var o in world.Bots)
                if (o != this && o.target != null && (o.act == Act.Hunt || o.act == Act.Toy || o.act == Act.Drag)
                    && (o.target.Stage == GardenStage.Quay || o.target.Stage == GardenStage.Boats)) n++;
            return n < 2;
        }

        // M8: a full gang lets a rescuer or a payback in: its longest-serving member that is not holding leaves.
        bool GangMakeRoom(Gang gg)
        {
            SmartBot out_ = null;
            double first = double.MaxValue;
            foreach (var m in gg.Members)
            {
                if (m == gg.Holder || m.act == Act.Drag || !gg.JoinedAt.TryGetValue(m, out var at) || at >= first) continue;
                first = at;
                out_ = m;
            }
            if (out_ == null) return false;
            if (out_.act != Act.None) out_.EndAct("gang_room");
            else out_.GangLeave("gang_room");
            return true;
        }

        // ---- the board

        Gang GangOpen(SmartBot x, string why, double until)
        {
            var board = world.Gangs;
            var gg = new Gang { Team = Team, Victim = x, Caller = this, Since = T, Until = until, NextTurnAt = T, Why = why,
                MaxTurns = 2 + mrng.Next(3) };
            board.Open.Add(gg);
            board.Chain = T - board.LastEnd <= 10.0 ? board.Chain + 1 : 1;
            board.ChainMax = Mathf.Max(board.ChainMax, board.Chain);
            if (!gg.Called) board.PairAt[(this, x)] = T;
            GangCalls++;
            world.Line("soc_gang")?.S("bot", Name).I("team", Team).S("victim", x.Name).S("caller", Name).S("why", why)
                 .S("stage", x.Stage.ToString()).I("chain", board.Chain).End();
            return gg;
        }

        void GangAdd(Gang gg, string how)
        {
            if (gg.Members.Contains(this)) return;
            gg.Members.Add(this);
            gg.JoinedAt[this] = T;
            gg.Size = Mathf.Max(gg.Size, gg.Members.Count);
            gang = gg;
            gangLeaveAt = -1;
            GangRoles(gg);
            if (gg.Caller != this)
            {
                GangJoins++;
                world.Line("soc_gang_join")?.S("bot", Name).S("victim", gg.Victim.Name).S("role", gg.RoleOf(this) ?? how)
                     .F("after_s", (float)(T - gg.Since), "0.##").S("social", P.Social).End();
            }
        }

        // Roles among the members on the gang's own hunt (or holding its victim): the holder is the one dragging, else the
        // one that held before, else the one with the most GrabLove; then the hitter, then the blocker, by join time.
        void GangRoles(Gang gg)
        {
            gg.Roles.Clear();
            var core = new List<SmartBot>();
            foreach (var m in gg.Members)
                if (m == this || (m.act == Act.Drag && m.target == gg.Victim) || (m.act == Act.Hunt && m.actWhy == "gang")) core.Add(m);
            if (!gg.Called) { foreach (var m in gg.Members) gg.Roles[m] = gg.Why; return; }
            if (core.Count < 2) { foreach (var m in core) gg.Roles[m] = "wait"; return; }
            SmartBot holder = null;
            foreach (var m in core) if (m.act == Act.Drag && m.target == gg.Victim) holder = m;
            if (holder == null && gg.Holder != null && core.Contains(gg.Holder)) holder = gg.Holder;
            if (holder == null) foreach (var m in core) if (holder == null || m.P.GrabLove > holder.P.GrabLove) holder = m;
            gg.Holder = holder;
            gg.Roles[holder] = "hold";
            core.Remove(holder);
            core.Sort((a, b) => gg.JoinedAt[a].CompareTo(gg.JoinedAt[b]));
            for (int i = 0; i < core.Count; i++) gg.Roles[core[i]] = i == 0 ? "hit" : "block";
        }

        public void GangLeave(string why)
        {
            var gg = gang;
            if (gg == null) return;
            gang = null;
            gangLeaveAt = -1;
            gg.Members.Remove(this);
            gg.Roles.Remove(this);
            if (gg.Holder == this) gg.Holder = null;
            // (a called gang's members move on: that one is left alone 8-20 s)
            if (gg.Called && gg.Victim != null)
            {
                var r = RelOf(gg.Victim);
                r.LeftUntil = System.Math.Max(r.LeftUntil, T + 8.0 + 12.0 * mrng.NextDouble());
            }
            if (gg.EndAt < 0 && (gg.Members.Count == 0 || (!gg.Called && gg.Members.Count < 2)))
            {
                gg.EndAt = T;
                gg.EndWhy = gg.Members.Count == 0 ? why : "size";
            }
            if (!gg.Called && gg.Members.Count < 2)
                foreach (var m in gg.Members.ToArray()) { m.gang = null; gg.Members.Remove(m); }
            if (gg.Members.Count == 0) GangClose(gg);
            else GangRoles(gg);
        }

        void GangClose(Gang gg)
        {
            var board = world.Gangs;
            if (!board.Open.Remove(gg)) return;
            board.LastEnd = T;
            board.VictimFreeAt[gg.Victim] = T + 60.0;
            // (a called gang: the team's next in 40-80 s, or 15-30 s when nobody joined; a rescue or a payback: 20 s at the
            // least, S1)
            double next = gg.Called ? T + (gg.Size >= 2 ? 40.0 + 40.0 * mrng.NextDouble() : 15.0 + 15.0 * mrng.NextDouble()) : T + 20.0;
            board.NextAt[Team] = System.Math.Max(board.NextAt[Team], next);
            world.Line("soc_gang_end")?.S("bot", Name).I("team", Team).S("victim", gg.Victim.Name).S("why", gg.EndWhy ?? "gone")
                 .S("kind", gg.Why).F("s", (float)(T - gg.Since), "0.#").I("turns", gg.Turns).I("size", gg.Size)
                 .I("chain_max", board.ChainMax).End();
        }

        // ---- the think tick

        // Every think tick of a member (before anything else): the gang's end and its own leave a moment later.
        void GangTick()
        {
            var gg = gang;
            if (gg == null) return;
            if (!world.Gangs.Open.Contains(gg)) { gang = null; return; }
            if (gg.EndAt < 0)
            {
                string w = GangEndWhy(gg);
                if (w != null) { gg.EndAt = T; gg.EndWhy = w; }
                else if (gg.Called && budget <= 0f && act != Act.Drag) { if (act != Act.None) EndAct("budget"); else GangLeave("budget"); return; }
                else GangRoles(gg);
            }
            if (gg.EndAt < 0) return;
            if (gangLeaveAt < 0) gangLeaveAt = T + 1.5 * mrng.NextDouble();
            if (T < gangLeaveAt || act == Act.Drag) return;
            if (act != Act.None) EndAct("gang_end");
            else GangLeave("gang_end");
        }

        string GangEndWhy(Gang gg)
        {
            var x = gg.Victim;
            if (x == null || x.Pawn == null || x.Pawn.Floating || x.respawnedAt > gg.Since) return "water";
            if (T > gg.Until) return "time";
            if (gg.Called && gg.Turns >= gg.MaxTurns && T >= gg.NextTurnAt && !x.Pawn.BeingHeld && !HeldByMember(gg)) return "turns";
            if (!Reachable(x)) return "out_of_reach";
            bool near = false;
            foreach (var m in gg.Members) if (Flat(m.Local - x.Local).magnitude <= 14f) near = true;
            if (!near) return "far";
            foreach (var o in world.Bots)
                if (o.Team == x.Team && o.act == Act.Hunt && o.actWhy == "rescue" && o.target != null && gg.Members.Contains(o.target)
                    && Flat(o.Local - o.target.Local).magnitude < 3f) return "rescuer";
            if (gg.Called && gg.Members.Count < 2 && T - gg.Since > 4.5) return "alone";
            return null;
        }

        bool HeldByMember(Gang gg)
        {
            foreach (var m in gg.Members) if (m.act == Act.Drag && m.target == gg.Victim) return true;
            return false;
        }

        // On the think clock with no act (Think, before the hunt choice): join a teammate's gang, or call one.
        bool GangThink()
        {
            var board = world.Gangs;
            // Joins: one roll a gang, U(0.5, 3) s after the call, within 10 m.
            foreach (var gg in board.Open)
            {
                if (gg.Team != Team || !gg.Called || gg.EndAt >= 0 || gg.Members.Contains(this) || gangRolled.Contains(gg)) continue;
                var x = gg.Victim;
                if (x == null || x.Pawn == null || Flat(x.Local - pL).magnitude > 10f) continue;
                if (!gangJoinAt.TryGetValue(gg, out var at)) gangJoinAt[gg] = at = gg.Since + .5 + 2.5 * mrng.NextDouble();
                if (T < at) continue;
                int size = gg.Why == "pest" || gg.ThirdOk ? 3 : 2;
                if (gg.Members.Count >= size || x.Maneuvering() || !Reachable(x, true)) continue;
                gangRolled.Add(gg);
                float p = P.GangJoin * (P.Social == "answerer" && T - RelOf(x).HurtAt <= 30.0 ? 2f : 1f);
                if (mrng.NextDouble() >= p) continue;
                GangAdd(gg, "join");
                Begin(Act.Hunt, x, "gang");
                GangActStart(gg);
                return true;
            }
            if (board.NextAt[Team] < 0) board.NextAt[Team] = 15.0 + 20.0 * mrng.NextDouble();
            if (T < board.NextAt[Team] || board.CalledOpen(Team)) return false;
            foreach (var o in world.Bots)
            {
                if (o.Team == Team || o.Pawn == null || o.Pawn.State != PawnState.Active || o.Pawn.Floating || !Reachable(o, true)) continue;
                float d = Flat(o.Local - pL).magnitude;
                var r = RelOf(o);
                if (d > 10f || Mathf.Abs(o.Local.y - pL.y) > 1.4f || T - r.Seen > 2.5 || T < r.LeftUntil || o.Maneuvering()
                    || (board.VictimFreeAt.TryGetValue(o, out var free) && T < free) || AttackersOn(o) > 0 || board.On(Team, o) != null)
                    continue;
                double stamp;
                bool pest = Pest(o, out stamp);
                if (!pest)
                {
                    if (!Lone(o)) { loneSince.Remove(o); continue; }
                    if (!loneSince.TryGetValue(o, out stamp)) loneSince[o] = stamp = T;
                }
                // (one roll an opportunity: a new pest event, or the victim coming into range alone)
                if (gangRoll.TryGetValue(o, out var had) && had == stamp) continue;
                // (a call needs a teammate free to hear it)
                if (!Hearer(o)) continue;
                gangRoll[o] = stamp;
                if (mrng.NextDouble() >= P.Revenge * .5f + (pest ? .3f : 0f) || !LobbyOk(o) || !ClearPath(o.Local)) continue;
                var gg = GangOpen(o, pest ? "pest" : "lone", T + 8.0 + 10.0 * mrng.NextDouble());
                GangAdd(gg, "call");
                Begin(Act.Hunt, o, "gang");
                GangActStart(gg);
                return true;
            }
            return false;
        }

        void GangActStart(Gang gg, bool count = true)
        {
            actUntil = gg.Until + 3.0;
            closeSince = -1;
            huntGrab = false;
            if (count) SocHunts++;
            GangRoles(gg);
        }

        // A pest: it hurt 2+ of my team, or one of us 3 times, in 30 s, or knocked me down in the last 8 s.
        bool Pest(SmartBot o, out double stamp)
        {
            stamp = -1;
            var seen = new HashSet<SmartBot>();
            int hits = 0, most = 0;
            var per = new Dictionary<SmartBot, int>();
            foreach (var h in world.Gangs.Hurts)
            {
                if (h.by != o || h.victim.Team != Team || T - h.at > 30.0) continue;
                seen.Add(h.victim);
                hits++;
                per[h.victim] = per.TryGetValue(h.victim, out var k) ? k + 1 : 1;
                most = Mathf.Max(most, per[h.victim]);
                if (h.at > stamp) stamp = h.at;
            }
            if (seen.Count >= 2 || most >= 3) return true;
            var r = RelOf(o);
            if (T - r.DownAt <= 8.0) { stamp = r.DownAt; return true; }
            return false;
        }

        // A lone opponent: none of its team within 6 m, two or more of mine within 8 m.
        bool Lone(SmartBot o)
        {
            int mine = 0;
            foreach (var b in world.Bots)
            {
                if (b == o || b.Pawn == null) continue;
                float d = Flat(b.Local - o.Local).magnitude;
                if (b.Team == o.Team && d < 6f && b.Pawn.State == PawnState.Active) return false;
                if (b.Team == Team && d < 8f) mine++;
            }
            return mine >= 2;
        }

        bool Hearer(SmartBot o)
        {
            foreach (var b in world.Bots)
                if (b != this && b.Team == Team && b.act == Act.None && b.gang == null && b.P.GangJoin > 0f && b.Pawn != null
                    && Flat(b.Local - o.Local).magnitude < 10f && b.Allowed(true)) return true;
            return false;
        }

        // A rescue or a payback that makes a second attacker on one victim (StartHunt, after Begin): a gang of its own
        // (why rescue or payback), or a place in the team's gang on that victim. No roll and no team cool-down; at most once
        // a pair in 60 s (S1).
        void GangExempt(SmartBot x, string why)
        {
            var board = world.Gangs;
            var gg = board.On(Team, x);
            if (gg != null) { GangAdd(gg, why); return; }
            if (gang != null) return;
            bool other = false;   // (a teammate's act on it, not just a dive a moment ago)
            foreach (var o in world.Bots)
                if (o != this && o.Team == Team && o.target == x && (o.act == Act.Hunt || o.act == Act.Toy || o.act == Act.Drag)) other = true;
            if (!other) return;
            if (board.PairAt.TryGetValue((this, x), out var at) && T - at < 60.0) return;
            gg = GangOpen(x, why, T + 18.0);
            GangAdd(gg, why);
            foreach (var o in world.Bots)
                if (o != this && o.Team == Team && o.gang == null && o.target == x && gg.Members.Count < 3
                    && (o.act == Act.Hunt || o.act == Act.Toy || o.act == Act.Drag)) o.GangAdd(gg, "on");
        }

        // After an act ends (EndAct): a called gang's holder that let go goes back to the gang's hunt in the same moment;
        // everything else leaves the gang.
        void GangAfterAct(string why, Act was)
        {
            var gg = gang;
            if (gg == null) return;
            bool resume = gg.Called && gg.EndAt < 0 && was == Act.Drag && gg.Members.Count >= 2 && world.Gangs.Open.Contains(gg)
                && (why == "let_go" || why == "thrown" || why == "escaping" || why == "time" || why == "lost_grip")
                && Pawn != null && Pawn.State == PawnState.Active;
            if (!resume) { GangLeave(why); return; }
            Begin(Act.Hunt, gg.Victim, "gang");
            GangActStart(gg, false);
            socialRest = T;
        }

        void GangTurn(string kind)
        {
            var gg = gang;
            if (gg == null) return;
            gg.Turns++;
            // (after a teammate's hit the next waits 0.3-2 s; a dive's flight and the fall come first)
            gg.NextTurnAt = T + .3 + 1.7 * mrng.NextDouble() + (kind == "dive" ? .8 : 0.0);
            world.Line("soc_gang_turn")?.S("bot", Name).S("victim", gg.Victim.Name).S("kind", kind).I("turn", gg.Turns).End();
        }

        // Its dive line passes at least 0.9 m from every teammate (dives have no team test).
        bool LineClear(Vector3 dir)
        {
            foreach (var o in world.Bots)
            {
                if (o == this || o.Team != Team || o.Pawn == null) continue;
                var rel = Flat(o.Local - pL);
                float along = Mathf.Clamp(Vector3.Dot(rel, dir), 0f, 3.4f);
                if ((rel - dir * along).magnitude < .9f) return false;
            }
            return true;
        }

        // ---- the gang's hunt (Hunt, actWhy "gang")

        bool GangStep(out PawnInput input)
        {
            input = default;
            var gg = gang;
            var x = target;
            if (x == null || x.Pawn == null) { EndAct("gone"); return false; }
            var rel = Flat(x.Local - pL);
            float d = rel.magnitude;
            var dir = d > .01f ? rel / d : Flat(g.LDir(Pawn.Facing)).normalized;
            bool down = x.Pawn.State != PawnState.Active, held = x.Pawn.BeingHeld;
            bool ready = T >= gg.NextTurnAt && gg.EndAt < 0 && gg.Turns < gg.MaxTurns && !x.Maneuvering();
            string role = gg.RoleOf(this) ?? "wait";
            Cmd c;
            if (role == "hold")
            {
                const string label = "같이 괴롭히기 (잡기)";
                // (its turn, or the victim just knocked down - a downed one cannot struggle: take it at once)
                bool grabNow = !held && gg.EndAt < 0 && gg.Turns < gg.MaxTurns && !x.Maneuvering() && (ready || down);
                if (grabNow)
                {
                    var lead = d > 1.5f && !down ? Vector3.ClampMagnitude(Flat(x.LocalVel) * .35f, 1.5f) : Vector3.zero;
                    c = new Cmd { Goal = x.Local + lead, Speed = RunSpeed, Stop = .1f, Intent = label };
                    if (d > 2.5f && Pawn.Stamina > P.SprintReserve + .1f) { c.Speed = SprintSpeed; c.Sprint = true; }
                    input = d < 1.6f ? HandsFacing(c, dir, 360f) : Hands(c);
                    if (d < .95f && T >= letGoUntil && !x.Pawn.GrabImmune && !Pawn.Grabbing) input.grab = true;
                    return true;
                }
                // (else close beside it, off the hitter's dive line)
                SmartBot hitter = null;
                foreach (var m in gg.Members) if (gg.RoleOf(m) == "hit") hitter = m;
                var axis = hitter != null ? Flat(x.Local - hitter.Local) : dir;
                axis = axis.sqrMagnitude > 1e-4f ? axis.normalized : dir;
                var beside = Vector3.Cross(Vector3.up, axis);
                if (Vector3.Dot(pL - x.Local, beside) < 0f) beside = -beside;
                c = new Cmd { Goal = x.Local + beside * 1.3f, Speed = RunSpeed, Stop = .3f, Intent = label };
                if (d > 4f && Pawn.Stamina > P.SprintReserve + .1f) { c.Speed = SprintSpeed; c.Sprint = true; }
            }
            else if (role == "hit")
            {
                const string label = "같이 괴롭히기 (때리기)";
                if (ready && !held && !down)
                {
                    // the headbutt with water behind it, from a front diagonal
                    if (d > .7f && d < 2.4f && T - buttPressAt > 1.0 && SkillReady(1, PawnRushSkillIds.DiagHit) && WaterBehind(x, dir)
                        && ButtTakes(x))
                    {
                        float side = Vector3.SignedAngle(Flat(g.LDir(Pawn.Facing)), dir, Vector3.up);
                        float s = side >= 0f ? 1f : -1f;
                        FaceTo(Quaternion.AngleAxis(-s * 45f, Vector3.up) * dir, 540f);
                        float a = Mathf.Abs(side);
                        Intent = label;
                        if (a >= 28f && a <= 62f)
                        {
                            // (the turn is taken when the game takes the key: PressCheck)
                            input.ability = true;
                            Press("headbutt", x, -1, true);
                        }
                        return true;
                    }
                    // the dive at 1.3-3.1 m, its line clear of teammates
                    if (d >= 1.3f && d <= 3.1f && Pawn.Grounded && T >= diveCooldown && Pawn.Stamina > .1f && !Pawn.Exhausted)
                    {
                        var aim = Flat(x.Local + x.LocalVel * (d / 6f) - pL);
                        var ad = aim.sqrMagnitude > .01f ? aim.normalized : dir;
                        if (SlideOk(ad) && EdgeOk(ad) && LineClear(ad) && world.Claim(this, x, T, T + 1.5))
                        {
                            GangTurn("dive");
                            input = SocialDive(x, ad, "gang");
                            Intent = label;
                            return true;
                        }
                    }
                    c = new Cmd { Goal = x.Local - dir * 2.2f, Speed = RunSpeed, Stop = .3f, Intent = label };
                    if (d > 4f && Pawn.Stamina > P.SprintReserve + .1f) { c.Speed = SprintSpeed; c.Sprint = true; }
                }
                else
                {
                    // held or not its turn: 1.8-2.5 m off, on the far side from the holder
                    var h = gg.Holder;
                    var away = h != null && h != this ? Flat(x.Local - h.Local) : -dir;
                    away = away.sqrMagnitude > 1e-4f ? away.normalized : -dir;
                    c = new Cmd { Goal = x.Local + away * 2.1f, Speed = RunSpeed, Stop = .35f, Intent = label };
                }
            }
            else if (role == "block")
            {
                // 2-3 m from the victim on its way ahead
                var way = Flat(g.L(x.RouteTarget) - x.Local);
                way = way.sqrMagnitude > 1e-4f ? way.normalized : -dir;
                c = new Cmd { Goal = x.Local + way * 2.5f, Speed = RunSpeed, Stop = .4f, Intent = "같이 괴롭히기 (막기)" };
            }
            else
            {
                // the caller before anyone joins: close by, not in yet
                c = new Cmd { Goal = x.Local - dir * 2.5f, Speed = RunSpeed, Stop = .4f, Intent = "같이 괴롭히기" };
            }
            if (!Solid(c.Goal, feetY)) c.Goal = x.Local - dir * Mathf.Min(d, 2f);
            input = d < 2.6f ? HandsFacing(c, dir, 300f) : Hands(c);
            return true;
        }
    }
}
