using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;
using RB = ChessFight.PawnRush.RookRampartBuilder;
using RT = ChessFight.PawnRush.RookRampartTimes;

namespace ChessFight.BotPlay
{
    // 룩 성벽길 ③ boarding a siege tower. Each tower stands at the outer wall's inner edge (z 27) with its back open for 4 s
    // (RookRampartTimes.Siege: Boarding), rolls 12 s to the middle wall, lies its bridge down 3.4 s and rolls back - 31.6 s
    // round. s7 (12-19): 30 falls in 12 bots stepping off the wall's edge after a tower that had gone, and 12 of the 17
    // rescues were bots riding tower 0 back and forth: six boarded it at once and stood round its one ground-floor ladder.
    // What a person does: waits 1.8 m back from the edge, in front of a tower, while it is away; boards a tower standing at
    // the wall with time left to walk in, and only one with fewer than three aboard (the other tower, x 28.5, when the first
    // is full: both bridges lie on the middle wall); "rampart_board_wait", "rampart_board_go". Inside, the ladders are taken
    // one at a time (TowerLadderTaken). Off with -botNoRampartTower.
    public sealed partial class PawnRushBotRunner
    {
        const int TowerSeats = 3;
        readonly Dictionary<Bot, int> boarding = new Dictionary<Bot, int>();   // the tower a bot is walking into
        readonly Dictionary<Bot, int> boardWait = new Dictionary<Bot, int>();  // the tower a bot waits in front of

        // Seconds into tower t's round (its own pose's clock: the obstacle clock and its phase).
        static float TowerRound(SiegeTower t)
        {
            float phase = 0f;
            try { phase = WayDangers.Read<float>(t, "phase"); } catch { }
            return (float)RT.Mod(ObstacleClock.Now + phase - t.Delay, RT.SiegeCycle);
        }

        static bool InTower(SiegeTower t, Vector3 feetW, float pad)
        {
            var l = t.transform.InverseTransformPoint(feetW);
            return Mathf.Abs(l.x) < TowerHalf + pad && Mathf.Abs(l.z) < TowerHalf + pad && l.y > RB.Floors[0] - .7f && l.y < RB.Floors[RB.Floors.Length - 1] + 2f;
        }

        int TowerLoad(int k, SiegeTower t, Bot self)
        {
            int n = 0;
            foreach (var o in bots)
            {
                if (o == self || o.Pawn == null || o.Pawn.Hips == null) continue;
                // (those under its top floor: one on the top floor that missed the bridge leaves at the next one and takes no
                // ladder - s13 had two such riders keep four bots waiting 47 s, two of them rescued)
                var of = o.Pawn.Hips.position - Vector3.up * o.Pawn.standHeight;
                bool below = t.transform.InverseTransformPoint(of).y < RB.Floors[RB.Floors.Length - 1] - .5f;
                if ((InTower(t, of, .1f) && below) || (boarding.TryGetValue(o, out int bk) && bk == k)) n++;
            }
            return n;
        }

        bool RampartBoardStep(Bot b, RampartTowers ts, Transform frame, Vector3 feetW, float clock, ref PawnInput input)
        {
            var pawn = b.Pawn;
            var f = frame.InverseTransformPoint(feetW);
            float edge = RB.Face1 + RB.WallT;
            bool walk = f.y > RB.W1 - .8f && f.y < RB.W1 + 1.6f && f.z > edge - 6f && f.z < edge + .3f
                        && f.x > RB.SiegeX[0] - 4.5f && f.x < RB.SiegeX[RB.SiegeX.Length - 1] + 4.5f;
            if (!walk)
            {
                boarding.Remove(b);
                boardWait.Remove(b);
                return false;
            }
            if (pawn.State != PawnState.Active || !pawn.Grounded) return false;
            // the tower to take: standing at the wall with time to walk in and a seat, else the one back soonest with one
            int go = -1, wait = -1;
            float soonest = float.MaxValue;
            for (int k = 0; k < ts.Towers.Length && k < RB.SiegeX.Length; k++)
            {
                var t = ts.Towers[k];
                if (t == null) continue;
                float u = TowerRound(t), walkS = (Mathf.Abs(f.x - RB.SiegeX[k]) + Mathf.Max(0f, edge + .8f - f.z)) / 3f + .4f;
                bool seat = TowerLoad(k, t, b) < TowerSeats;
                if (u < RT.Boarding - walkS && seat && (go < 0 || k == 0)) go = k;
                float back = u < RT.Boarding ? RT.SiegeCycle - u : RT.SiegeCycle - u;   // (to its next stop at the wall)
                back += seat ? 0f : RT.SiegeCycle;
                if (back < soonest) { soonest = back; wait = k; }
            }
            if (go >= 0)
            {
                if (!boarding.TryGetValue(b, out int was) || was != go)
                {
                    boarding[b] = go;
                    log.Line("rampart_board_go", clock).S("bot", b.Name).I("tower", go).F("round_s", TowerRound(ts.Towers[go]), "0.#").I("aboard", TowerLoad(go, ts.Towers[go], b)).End();
                }
                boardWait.Remove(b);
                MoveLocal(frame, f, new Vector3(RB.SiegeX[go] + (b.Index % 3 - 1) * .9f, f.y, edge + 1.6f), .3f, true, ref input);
                return true;
            }
            if (boarding.TryGetValue(b, out int going) && f.z > edge - .3f)
            {
                // (already at the edge, stepping in: on in)
                MoveLocal(frame, f, new Vector3(RB.SiegeX[going] + (b.Index % 3 - 1) * .9f, f.y, edge + 1.6f), .3f, true, ref input);
                return true;
            }
            boarding.Remove(b);
            if (wait < 0) return false;
            if (!boardWait.TryGetValue(b, out int w) || w != wait)
            {
                boardWait[b] = wait;
                log.Line("rampart_board_wait", clock).S("bot", b.Name).I("tower", wait).F("back_in", soonest, "0.#").V("at", f).End();
            }
            MoveLocal(frame, f, new Vector3(RB.SiegeX[wait] + (b.Index % 3 - 1) * 1.1f, f.y, edge - 1.8f), .5f, false, ref input);
            return true;
        }

        // Someone else at (or on) the ladder from floor `floor` of this tower, nearer its foot than this bot.
        bool TowerLadderTaken(Bot b, SiegeTower t, int floor, float lx, Vector3 q)
        {
            var foot = new Vector3(lx, 0f, TowerLadderZs - .42f);
            float mine = new Vector2(q.x - foot.x, q.z - foot.z).magnitude;
            if (mine < .5f) return false;
            float y0 = RB.Floors[floor], y1 = floor + 1 < RB.Floors.Length ? RB.Floors[floor + 1] : y0 + 4f;
            foreach (var o in bots)
            {
                if (o == b || o.Pawn == null || o.Pawn.Hips == null) continue;
                var l = t.transform.InverseTransformPoint(o.Pawn.Hips.position - Vector3.up * o.Pawn.standHeight);
                if (Mathf.Abs(l.x) > TowerHalf || Mathf.Abs(l.z) > TowerHalf) continue;
                if (o.Pawn.Climbing && Mathf.Abs(l.x - lx) < .8f && l.y > y0 - .5f && l.y < y1) return true;
                if (Mathf.Abs(l.y - y0) > .8f) continue;
                float theirs = new Vector2(l.x - foot.x, l.z - foot.z).magnitude;
                if (theirs < .7f && theirs < mine) return true;
            }
            return false;
        }
    }
}
