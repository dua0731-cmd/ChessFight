using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using KC = ChessFight.PawnRush.KingsCabinetBuilder;
using KT = ChessFight.PawnRush.KingsCabinetTimes;

namespace ChessFight.BotPlay
{
    // The King's cabinet is walked by the route (its way map has no way: way_map "0m(0,19,318)-"), and two of its machines
    // are not walked: 12-19 s9, 12 no-progress rescues at the first sorting flip board (on the sorting table between it
    // and its landing, 7 m north) and 12 under the notice-scroll reels (the gallery at 8.8 m, under the bench). A person:
    // - a flip board (③): beside it while its next snap flings back (red), on its middle once the next one flings forward
    //   (green) with time to get there, still till it flings (FlipBoard.Snap: whoever stands on it then goes along its
    //   facing, onto the next aisle or the registry loft);
    // - a reel (⑤): under the rod of the reel that comes down soonest, the button held as the rod comes down to the hands
    //   (0.8 m over the floor, 1.4 s), a jump for it if the hands miss, held while it winds up; the reel throws its rider
    //   onto the bench at the top (NoticeReel), where the hands let go.
    public sealed partial class SmartBot
    {
        static FlipBoard[] flipsSeen;
        static NoticeReel[] reelsSeen;
        static float cabinetLooked = -99f;
        public int FlipRides, ReelRides;
        double reelTry = -1;
        int flipOn = -1, reelOn = -1;

        static void CabinetFind()
        {
            if (Time.time - cabinetLooked < 3f && Time.time >= cabinetLooked && (flipsSeen == null || flipsSeen.Length == 0 || flipsSeen[0] != null)) return;
            cabinetLooked = Time.time;
            flipsSeen = Object.FindObjectsByType<FlipBoard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            reelsSeen = Object.FindObjectsByType<NoticeReel>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        }

        bool CabinetStep(RagdollPawn pawn, out PawnInput input)
        {
            input = default;
            CabinetFind();
            if ((flipsSeen == null || flipsSeen.Length == 0) && (reelsSeen == null || reelsSeen.Length == 0)) return false;
            var feet = pawn.Hips.position - Vector3.up * pawn.standHeight;
            if (reelsSeen != null && ReelStep(pawn, feet, ref input)) return true;
            if (flipsSeen != null && FlipStep(pawn, feet, ref input)) return true;
            flipOn = -1;
            return false;
        }

        bool FlipStep(RagdollPawn pawn, Vector3 feet, ref PawnInput input)
        {
            foreach (var board in flipsSeen)
            {
                if (board == null || board.transform.parent == null) continue;
                int k = board.Index;
                if (k < 0 || k >= KT.BoardAt.Length) continue;
                var frame = board.transform.parent;
                var turn = Quaternion.Euler(0f, KT.BoardYaw[k], 0f);
                var f = frame.InverseTransformPoint(feet);
                var q = Quaternion.Inverse(turn) * (f - KT.BoardAt[k]);
                float landAhead = (Quaternion.Inverse(turn) * (KT.LandAt[k] - KT.BoardAt[k])).z;
                // before it: in its aisle or on the table between it and its landing (not yet over)
                // (heights from the board's own floor: structure B's boards stand on the fan's steps, R1126)
                if (q.z < -1.4f || q.z > landAhead - 2.5f || Mathf.Abs(q.x) > 3.2f || q.y < -.5f || q.y > KT.BackTop) continue;
                if (!pawn.Grounded) return false;
                double t = ObstacleClock.Now + WayDangers.PhaseOf(board);
                double cycle = KT.FlipCycle, u = KT.Mod(t - KT.FlipAt[k], cycle), fwdAt = KT.FlipTurn + KT.FlipFwd;
                bool nextForward = u < fwdAt;
                float toForward = (float)(nextForward ? fwdAt - u : cycle - u + fwdAt);
                var fwd = frame.TransformDirection(turn * Vector3.forward);
                var mid = frame.TransformPoint(KT.BoardAt[k] + Vector3.up * KT.BoardTop);
                var aside = frame.TransformPoint(KT.BoardAt[k] + turn * new Vector3(-(KT.BoardW * .5f + .7f), 0f, 0f));
                bool on = Mathf.Abs(q.x) < KT.BoardW * .5f && Mathf.Abs(q.z) < KT.BoardD * .5f;
                float toMid = Flat(mid - feet).magnitude;
                Vector3 goal;
                // (not while it turns, the first FlipTurn of the cycle: 12-19 s10, bots that went on as it turned were put back
                // beside it every cycle - 8 rescues there; on at a sprint once it faces forward)
                bool getOn = nextForward && (on || u >= KT.FlipTurn - .05 && toForward > toMid / 3.2f + .25f);
                if (getOn)
                {
                    goal = mid;
                    Intent = on ? "분류판 위에서 앞으로 튕기기 기다리기" : "분류판 위로";
                    input.sprint = !on;
                    if (flipOn != k && on) { flipOn = k; FlipRides++; world.Line("bot_flip")?.S("bot", Name).I("board", k).F("to_snap", toForward, "0.##").V("pos", feet).End(); }
                }
                else { goal = aside; Intent = "분류판 옆에서 초록 기다리기"; }
                var go = Flat(goal - feet);
                float d = go.magnitude;
                input.move = d > .15f ? go / d * Mathf.Clamp(d, .4f, 1f) : Vector3.zero;
                input.aim = fwd;
                return true;
            }
            return false;
        }

        bool ReelStep(RagdollPawn pawn, Vector3 feet, ref PawnInput input)
        {
            NoticeReel held = null;
            for (int h = 0; h < 2 && held == null; h++)
            {
                var hand = h == 0 ? pawn.handL : pawn.handR;
                if (hand == null || !hand.IsHolding || hand.HeldBody == null) continue;
                foreach (var r in reelsSeen)
                    if (r != null && r.Body == hand.HeldBody) { held = r; break; }
            }
            if (held != null)
            {
                Intent = "두루마리 막대 잡고 올라가기";
                if (reelOn != held.Index) { reelOn = held.Index; ReelRides++; world.Line("bot_reel")?.S("bot", Name).I("reel", held.Index).V("pos", feet).End(); }
                input.grab = !pawn.Launched;
                return true;
            }
            reelOn = -1;
            if (reelsSeen.Length == 0 || reelsSeen[0] == null || reelsSeen[0].transform.parent == null) return false;
            var frame = reelsSeen[0].transform.parent;
            var f = frame.InverseTransformPoint(feet);
            if (f.x < -4.8f || f.x > .8f || f.z < 93f || f.z > KC.BenchZ0 + .2f || Mathf.Abs(f.y - KC.UpperY) > 1.2f) return false;
            if (!pawn.Grounded && T - reelTry > 1.2) return false;
            double now = ObstacleClock.Now;
            NoticeReel pick = null;
            float best = float.MaxValue;
            foreach (var r in reelsSeen)
            {
                if (r == null || r.Index < 0 || r.Index >= KT.ReelX.Length) continue;
                float phase = WayDangers.PhaseOf(r), walk = Mathf.Abs(f.x - KT.ReelX[r.Index]) / 2.2f, wait = KT.ReelCycle;
                for (float s = 0f; s < KT.ReelCycle; s += .1f)
                    if (s >= walk && KT.Rod(r.Index, now + phase + s) <= 1.05f) { wait = s; break; }
                if (wait < best) { best = wait; pick = r; }
            }
            if (pick == null) return false;
            float rodH = frame.InverseTransformPoint(pick.transform.position).y - KC.UpperY;
            var rod = pick.transform.position;
            var stand = frame.TransformPoint(new Vector3(KT.ReelX[pick.Index], KC.UpperY, KT.ReelZ - .45f));
            var into = frame.TransformDirection(Vector3.forward);
            var go = Flat(stand - feet);
            float d = go.magnitude;
            Intent = "두루마리 막대 밑으로";
            input.aim = into;
            input.move = d > .15f ? go / d * Mathf.Clamp(d, .35f, 1f) : Vector3.zero;
            if (rodH < 1.4f && d < .6f)
            {
                Intent = "두루마리 막대 잡기";
                input.grab = true;
                var toRod = Flat(rod - feet);
                input.move = toRod.magnitude > .3f ? toRod.normalized * .3f : Vector3.zero;
                if (reelTry < 0 || T - reelTry > 2.5) reelTry = T;
                if (T - reelTry > .5 && T - reelTry < .6 && pawn.Grounded) input.jump = true;   // (the hands missed it: a hop up to it)
            }
            return true;
        }
    }
}
