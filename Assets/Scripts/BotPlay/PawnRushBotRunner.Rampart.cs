using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;
using ChessFight.Gameplay;
using RB = ChessFight.PawnRush.RookRampartBuilder;
using RT = ChessFight.PawnRush.RookRampartTimes;

namespace ChessFight.BotPlay
{
    // 룩 성벽길 (Early_1-5_RookRampart) ③ the siege towers, while the section is walked by the route's rules (its map knows no
    // way across). A tower is boarded from its open back at the outer wall, rolls 12 s over the lower ward to the middle wall,
    // drops its bridge onto the wall's sill for 3.4 s and rolls back; inside, three leaning ladders (west, east, west: local
    // x -1.5, +1.5, -1.5 at z -1.8, RookRampartBuilder.SiegeTowers) go from floor to floor through hatches. The route's line
    // runs straight from the first floor to the top floor's front: s2 (12-19) had every bot ride it back and forth on its
    // first floor until the rescue (12 of 12). Here, inside a tower: to the foot of the ladder from the floor it stands on
    // (round its hatch, not over it), Grab and up it (the stamina for it first); on the top floor to the front, and over the
    // bridge onto the middle wall once it lies down (its plank level: SiegeBridge's pose). "rampart_tower_*" lines.
    // -botNoRampartTower: the route's rules as before.
    public sealed partial class PawnRushBotRunner
    {
        static readonly bool NoRampartTower = Array.IndexOf(BotPlayConfig.Args, "-botNoRampartTower") >= 0;
        static readonly float[] TowerLadderXs = { -1.5f, 1.5f, -1.5f };   // RookRampartBuilder.SiegeTowers' TowerLadderX
        const float TowerLadderZs = -1.8f, TowerHalf = 3f;

        sealed class RampartTowers
        {
            public SiegeTower[] Towers;
            public Transform[] Bridges;   // the drop-bridge of each tower (null: none found)
        }

        sealed class TowerRun
        {
            public int Floor = -1, Climbs, Crossings;
            public bool Wall, Crossing;
            public float Since;
        }

        readonly Dictionary<int, RampartTowers> towersBy = new Dictionary<int, RampartTowers>();
        readonly Dictionary<int, object> towersSections = new Dictionary<int, object>();
        readonly Dictionary<Bot, TowerRun> towerRuns = new Dictionary<Bot, TowerRun>();

        RampartTowers TowersIn(int si)
        {
            var s = round.Sections[si];
            if (towersBy.TryGetValue(si, out var t) && towersSections.TryGetValue(si, out var was) && ReferenceEquals(was, s)) return t;
            t = null;
            if (s != null && s.GetComponent<RookRampartSection>() != null)
            {
                var towers = s.GetComponentsInChildren<SiegeTower>(true);
                var bridges = s.GetComponentsInChildren<SiegeBridge>(true);
                t = new RampartTowers { Towers = towers, Bridges = new Transform[towers.Length] };
                for (int i = 0; i < towers.Length; i++)
                {
                    float best = 1.5f;
                    foreach (var br in bridges)
                    {
                        float d = Mathf.Abs(br.transform.position.x - towers[i].transform.position.x);
                        if (d < best) { best = d; t.Bridges[i] = br.transform; }
                    }
                }
            }
            towersBy[si] = t;
            towersSections[si] = s;
            return t;
        }

        // One frame of a bot in a siege tower: true when it has set the input.
        bool RampartTowerStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoRampartTower || b.Pawn == null || b.Pawn.Hips == null || b.InCorridor || round == null || b.Section < 0
                || b.Section >= round.Sections.Count)
            {
                towerRuns.Remove(b);
                return false;
            }
            var ts = TowersIn(b.Section);
            if (ts == null || !RouteWalked(b.Section, b.Team)) { towerRuns.Remove(b); HolesEnd(b, clock, "off"); return false; }
            if (RampartHolesStep(b, round.Sections[b.Section].transform, clock, ref input)) return true;   // (.RampartHoles.cs)
            var pawn = b.Pawn;
            var feetW = pawn.Hips.position - Vector3.up * pawn.standHeight;
            int k = -1;
            Vector3 q = Vector3.zero;
            float top = RB.Floors[RB.Floors.Length - 1];
            for (int i = 0; i < ts.Towers.Length; i++)
            {
                if (ts.Towers[i] == null) continue;
                var l = ts.Towers[i].transform.InverseTransformPoint(feetW);
                if (Mathf.Abs(l.x) < TowerHalf + .2f && Mathf.Abs(l.z) < TowerHalf + .2f && l.y > RB.Floors[0] - .7f && l.y < top + 2f) { k = i; q = l; break; }
            }
            towerRuns.TryGetValue(b, out var run);
            bool wall = pawn.Climbing || pawn.ToppingOut;
            if (k < 0)
            {
                if (run != null && run.Crossing) log.Line("rampart_tower_off", clock).S("bot", b.Name).V("at", feetW).F("secs", clock - run.Since, "0.#").End();
                towerRuns.Remove(b);
                return RampartBoardStep(b, ts, round.Sections[b.Section].transform, feetW, clock, ref input);   // (.RampartBoard.cs)
            }
            var tw = ts.Towers[k].transform;
            var fwd = tw.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
            if (run == null)
            {
                towerRuns[b] = run = new TowerRun { Since = clock };
                log.Line("rampart_tower_in", clock).S("bot", b.Name).I("tower", k).V("local", q).End();
            }
            if (wall)
            {
                if (!run.Wall)
                {
                    run.Wall = true;
                    run.Climbs++;
                    log.Line("rampart_tower_latch", clock).S("bot", b.Name).I("tower", k).I("floor", run.Floor).F("stamina", pawn.Stamina, "0.##").End();
                }
                input = default;
                input.move = fwd;
                input.aim = fwd;
                input.grab = true;
                return true;
            }
            run.Wall = false;
            if (pawn.State != PawnState.Active || !pawn.Grounded) return false;
            int f = 0;
            for (int i = 0; i < RB.Floors.Length; i++) if (q.y >= RB.Floors[i] - .4f) f = i;
            run.Floor = f;
            input = default;
            input.aim = fwd;
            if (f < TowerLadderXs.Length)
            {
                // to its ladder's foot - across the floor first, north of the hatch it came up through
                float lx = TowerLadderXs[f];
                var foot = new Vector3(lx, q.y, TowerLadderZs - .42f);
                // (from the north - a floor above the first is come onto north of its hatch - round the ladder's outer side:
                // it leans north from z -1.8 to -1.2, and s8 had bots walk straight south into its back for a minute)
                float sx = lx + Mathf.Sign(lx) * .8f;
                var to = q.z > foot.z + .35f
                    ? (Mathf.Abs(q.x - sx) > .25f ? new Vector3(sx, q.y, Mathf.Max(q.z, -.85f)) : new Vector3(sx, q.y, foot.z))
                    : foot;
                var d = tw.TransformPoint(to) - tw.TransformPoint(q);
                d.y = 0f;
                // (one at its foot at a time: the others wait at the floor's north middle, clear of the hatches - s7 had six in
                // a tower at one ladder for a minute)
                if (TowerLadderTaken(b, ts.Towers[k], f, lx, q))
                {
                    to = new Vector3((b.Index % 3 - 1) * 1.1f, q.y, 1.6f);
                    d = tw.TransformPoint(to) - tw.TransformPoint(q);
                    d.y = 0f;
                    if (d.magnitude > .2f) input.move = d.normalized * Mathf.Clamp(d.magnitude / .6f, .35f, 1f);
                    return true;
                }
                if (Mathf.Abs(q.x - lx) > .3f || Mathf.Abs(q.z - foot.z) > .35f)
                {
                    input.move = d.normalized * Mathf.Clamp(d.magnitude / .6f, .35f, 1f);
                    return true;
                }
                if (pawn.Stamina < .5f) return true;   // (3.5 m of ladder; three of them)
                input.move = fwd;
                input.grab = true;
                return true;
            }
            // the top floor: at its front till the bridge lies on the wall's sill, then over it
            var bridge = ts.Bridges[k];
            bool down = bridge != null && bridge.forward.y < .15f && Vector3.Dot(bridge.forward, fwd) > .9f;
            if (down)
            {
                if (!run.Crossing)
                {
                    run.Crossing = true;
                    run.Crossings++;
                    log.Line("rampart_tower_bridge", clock).S("bot", b.Name).I("tower", k).F("secs", clock - run.Since, "0.#").I("climbs", run.Climbs).End();
                }
                input.move = fwd;
                return true;
            }
            var front = tw.TransformPoint(new Vector3(Mathf.Clamp(q.x, -1.6f, 1.6f), q.y, TowerHalf - .9f)) - feetW;
            front.y = 0f;
            if (front.magnitude > .2f) input.move = front.normalized * Mathf.Clamp(front.magnitude / .6f, .35f, 1f);
            return true;
        }

        // ------------------------------------------------------------------ ⑤ the rook crane

        // Its crown (a floor CrownR round, flush with the middle wall's walk when low, merlons round it with gaps north and
        // south) stops RcBoard s at the middle wall, rises to the inner wall's height, crosses the ditch, stops RcOff s at the
        // inner wall's hoist door, and comes back (RookRampartTimes.RookCrane on the clock and its Obstacle phase). The route
        // goes onto the crown's low spot and straight up: walked, the bots stepped off the wall's edge into the ditch whenever
        // the crown was away (s2: 12 fall-loop rescues there). Here: waited for 1.3 m back from the wall's inner edge, onto it
        // through its south gap while it stands with time for the walk on, its middle held while it rides, off through its
        // north gap onto the inner wall's walk at the far stop. "rampart_crane_*" lines.
        sealed class CraneRun
        {
            public bool On, Off;
            public float Since, OnAt;
        }

        readonly Dictionary<int, RookCrane> cranesBy = new Dictionary<int, RookCrane>();
        readonly Dictionary<int, object> cranesSections = new Dictionary<int, object>();
        readonly Dictionary<RookCrane, float> cranePhase = new Dictionary<RookCrane, float>();
        readonly Dictionary<Bot, CraneRun> craneRuns = new Dictionary<Bot, CraneRun>();

        RookCrane CraneIn(int si)
        {
            var s = round.Sections[si];
            if (cranesBy.TryGetValue(si, out var c) && cranesSections.TryGetValue(si, out var was) && ReferenceEquals(was, s)) return c;
            c = s != null && s.GetComponent<RookRampartSection>() != null ? s.GetComponentInChildren<RookCrane>(true) : null;
            if (c != null && !cranePhase.ContainsKey(c))
            {
                float ph = 0f;
                try { ph = WayDangers.Read<float>(c, "phase"); } catch (Exception) { }
                cranePhase[c] = ph;
            }
            cranesBy[si] = c;
            cranesSections[si] = s;
            return c;
        }

        bool RampartCraneStep(Bot b, float clock, ref PawnInput input)
        {
            if (NoRampartTower || b.Pawn == null || b.Pawn.Hips == null || b.InCorridor || round == null || b.Section < 0
                || b.Section >= round.Sections.Count)
            {
                craneRuns.Remove(b);
                return false;
            }
            var crane = CraneIn(b.Section);
            if (crane == null || !RouteWalked(b.Section, b.Team)) { craneRuns.Remove(b); return false; }
            var frame = round.Sections[b.Section].transform;
            var pawn = b.Pawn;
            var feet = frame.InverseTransformPoint(pawn.Hips.position - Vector3.up * pawn.standHeight);
            var crown = frame.InverseTransformPoint(crane.transform.position);
            float u = (float)RT.Mod(ObstacleClock.Now + cranePhase[crane] - RT.RcDelay, RT.RcCycle);
            float far0 = RT.RcBoard + RT.RcUp + RT.RcAcross, far1 = far0 + RT.RcOff;
            var flat = new Vector3(feet.x - crown.x, 0f, feet.z - crown.z);
            bool on = flat.magnitude < RB.CrownR - .15f && Mathf.Abs(feet.y - crown.y) < .8f;
            craneRuns.TryGetValue(b, out var run);
            if (on)
            {
                if (run == null) craneRuns[b] = run = new CraneRun { Since = clock };
                if (!run.On)
                {
                    run.On = true;
                    run.OnAt = clock;
                    log.Line("rampart_crane_on", clock).S("bot", b.Name).F("u", u, "0.##").F("secs", clock - run.Since, "0.#").End();
                }
                if (pawn.State != PawnState.Active) return true;
                input = default;
                input.aim = frame.forward;
                if (u >= far0 && u < far1)
                {
                    // the far stop: off through the north gap onto the inner wall's walk
                    if (!run.Off)
                    {
                        run.Off = true;
                        log.Line("rampart_crane_off", clock).S("bot", b.Name).F("u", u, "0.##").F("ride_s", clock - run.OnAt, "0.#").End();
                    }
                    var to = new Vector3(crown.x - feet.x, 0f, crown.z + RB.CrownR + 1.8f - feet.z);
                    input.move = frame.TransformDirection(to.normalized);
                    return true;
                }
                // its middle while it rides (the merlons stand round the rim)
                if (flat.magnitude > .5f) input.move = frame.TransformDirection(-flat.normalized) * Mathf.Clamp(flat.magnitude / 1.2f, .35f, 1f);
                return true;
            }
            if (run != null && run.On) { craneRuns.Remove(b); run = null; }
            // the middle wall's walk in front of the crane's low stop
            float edge = RB.RcLowZ - RB.CrownR - .15f;   // the wall's inner edge there
            bool zone = Mathf.Abs(feet.y - RB.W2) < .8f && Mathf.Abs(feet.x - RB.RookCraneX) < 7f && feet.z > edge - 7f && feet.z < edge + .3f;
            if (!zone) { craneRuns.Remove(b); return false; }
            if (pawn.State != PawnState.Active || !pawn.Grounded) return false;
            if (run == null)
            {
                craneRuns[b] = run = new CraneRun { Since = clock };
                log.Line("rampart_crane_wait", clock).S("bot", b.Name).F("u", u, "0.##").V("at", feet).End();
            }
            var spot = new Vector3(RB.RookCraneX + (b.Index % 3 - 1) * .5f, feet.y, edge - 1.3f);
            float walk = (new Vector2(spot.x - feet.x, spot.z - feet.z).magnitude + 2.8f) / 2.5f + .4f;
            bool low = u < RT.RcBoard && RT.RcBoard - u >= walk && Mathf.Abs(crown.y - RB.W2) < .1f;
            input = default;
            input.aim = frame.forward;
            var target = low ? new Vector3(RB.RookCraneX, feet.y, RB.RcLowZ) : spot;
            var d = new Vector3(target.x - feet.x, 0f, target.z - feet.z);
            if (d.magnitude > .2f) input.move = frame.TransformDirection(d.normalized) * Mathf.Clamp(d.magnitude / .8f, .35f, 1f);
            return true;
        }
    }
}
