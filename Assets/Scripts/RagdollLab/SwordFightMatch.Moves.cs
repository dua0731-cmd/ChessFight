using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// JY-sword-rework (2026-12-05), 다듬은 판's "판이 체스를 둬요" (Core/SwordMoves.cs): with BoardMoves the board plays a
    /// chess move every <see cref="SwordTune.MoveEvery"/> s instead of Classic's ghost passes, and only the queen still
    /// takes the rim for good, a minute before the end (SwordMoves.Ghosts, played by the passes' own code in Board.cs).
    /// <list type="bullet">
    /// <item>Every move first warns for 1.5 s: its squares glow in its colour and a see-through ghost of its piece comes
    /// over them (the old ghosts' look), with a line at the top of the screen (<see cref="DrawBoardBanner"/>).</item>
    /// <item>The rook (blue) drops onto the first square of a whole line and rolls to its end in 1.1 s: the host shoves
    /// what stands on the line just ahead of it - knocked down at the first touch, then kept ahead of the rook - so it
    /// goes on to the line's end and over the edge unless it got off the line in time.</item>
    /// <item>The bishop (violet): its diagonal drops out (the floor's Off list, the arena's squares sink) and comes back
    /// <see cref="SwordTune.BishopOut"/> s later, once no limb lies in the hole (after 2 s the host lifts out whoever does).</item>
    /// <item>The knight (orange) slams down on its L: what stands there is thrown up and a little outward.</item>
    /// </list>
    /// Every PC works the same moves out from the seed and the clock (made once per seed with the plan); only the squares
    /// the host has out ride on the wire (round5 network-2: SwordMatchState.Off, the match text's fourth part), because
    /// the host's wait for a square to empty has no end the clock knows. The host's knocks go through the door
    /// (<see cref="SwordFightPawn.Down"/>, kind Board, no credit) and leave protected pieces alone. Nothing here runs in
    /// Classic or in a version without BoardMoves: the moves are never made, and every entry below returns at once.
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        /// <summary>This match's moves (null without BoardMoves), made with the plan.</summary>
        List<SwordMove> moves;
        /// <summary>The plan in play is a BoardMoves one (the queen's pass alone, plus the moves).</summary>
        bool planMoves;
        /// <summary>How long a diagonal stays out in this match (the tune's when the moves were made: a slider moved later
        /// counts from the next round, like MoveEvery).</summary>
        double movesBishopOut = 6;
        bool[] moveSeen = new bool[0];    // every PC: the move's own moment was shown here (rings, jolt, shake)
        bool[] moveWarned = new bool[0];  // every PC: the move's warning rumble was played here
        bool[] moveActed = new bool[0];   // the host: the knight's slam has thrown
        int rookFor = -1;                 // the rook move rookTouched belongs to
        readonly HashSet<RagdollPawn> rookTouched = new HashSet<RagdollPawn>();
        // review2 #11: the rules this PC runs the board's host physics with, and the clock it began at (a new host's
        // TakeOver makes new rules). A rook already rolling then only carries (its first touches were the old host's), a
        // knight already landed never slams again.
        SwordMatchRules hostRules;
        double hostSince;
        // review2 #4: the rook's first touch is a small knock (Sway may scale it); the carrying is the top-up's, which the
        // door never scales.
        const float RookKnock = 3f, RookKnockUp = 1.5f;
        // review2 #8: ChooseSpawn also keeps off the squares busy this long after the respawn lands (RingLead), so a
        // piece never lands just before a move's warning starts under it.
        const double SpawnAhead = 0.6;

        // The diagonals out (the windows of Core's SwordMoves.OutAt, ActAt to EndAt): each bishop move's state only goes
        // forward - 0 not yet, 1 out, 2 over - so a client's clock stepping back a hair when a text arrives never brings a
        // square back up for a frame. cellHeld: how many diagonals out now hold a square. What the floor and the arena
        // have is cellOff: a square stays out past its time while any limb lies in its slab or its rail's box (review2
        // #3; offDue: when it was due back, Time.time). After OffWait s the host lifts whoever is still there out through
        // the door, every LiftEvery s, and waits on. A client never knocks: it keeps a square out while the host's last
        // text says the host still has it out (round5 network-2, HostHolds), then waits on its own drawn bodies and gives
        // up ClientGiveUp s after OffWait (its bodies are the host's, lifted by then).
        byte[] moveOut = new byte[0];
        readonly int[] cellHeld = new int[SwordBoard.Count];
        readonly bool[] cellOff = new bool[SwordBoard.Count];
        readonly float[] offDue = new float[SwordBoard.Count];
        readonly float[] offLift = new float[SwordBoard.Count];   // the host's last lift out of the square (Time.time)
        readonly List<Rect> offBatch = new List<Rect>(8);
        readonly List<int> offCells = new List<int>(8);
        const float OffWait = 2f;
        // The lift: up and away from the square's middle, a short knockdown (kind Board).
        const float LiftUp = 3f, LiftAway = 1.5f, LiftDown = 0.4f, LiftEvery = 0.75f;
        const float ClientGiveUp = 3f;
        // The slab's test stays this far inside the square's sides and under its top: a piece standing at the hole's
        // edge (a foot over it, resting on the floor's top) is not lying in it.
        const float OffSkin = 0.02f;
        readonly Collider[] offHits = new Collider[96];
        readonly List<SwordFightPawn> offIn = new List<SwordFightPawn>(4), offLifted = new List<SwordFightPawn>(4);

        // Pictures: one ghost a kind (a kind's moves are three moves apart, never on the screen together).
        readonly GameObject[] moveGhosts = new GameObject[3];
        readonly Material[] moveGhostMats = new Material[3];
        readonly bool[] moveGhostShown = new bool[3];
        readonly List<Vector3> movePath = new List<Vector3>();
        SwordMove bannerMove;
        string bannerText;

        /// <summary>The moves' colours: the rook's, the bishop's, the knight's (SwordMoveKind's order).</summary>
        static readonly string[] MoveHex = { "#8fd3ff", "#c9a2ff", "#ff9a66" };
        static readonly Color[] MoveTint = { SwordFightShapes.Hex("#8fd3ff"), SwordFightShapes.Hex("#c9a2ff"), SwordFightShapes.Hex("#ff9a66") };
        static readonly string[] BannerKeys = { "board-move-0", "board-move-1", "board-move-2" };

        // ---------------------------------------------------------------- the plan

        /// <summary>The moves from the seed (StepBoard, with the plan, on every PC); each move's squares marked on the arena
        /// for its warning and its own moment.</summary>
        void MakeMoves(int seed)
        {
            var tune = settings.Tune;
            moves = SwordMoves.Plan(seed, settings.Duration, tune);
            movesBishopOut = tune != null ? tune.BishopOut : 6;
            moveSeen = new bool[moves.Count];
            moveWarned = new bool[moves.Count];
            moveActed = new bool[moves.Count];
            moveOut = new byte[moves.Count];
            if (arena == null) return;
            for (int i = 0; i < moves.Count; i++)
            {
                var m = moves[i];
                double end = m.EndAt(movesBishopOut);
                var tint = MoveTint[Mathf.Clamp((int)m.Kind, 0, 2)];
                for (int k = 0; k < m.Cells.Length; k++)
                    arena.MarkMove(m.Cells[k], m.Kind, m.At, m.ActAt, m.Kind == SwordMoveKind.RookSweep ? m.RollsOver(k) : m.ActAt, end, tint);
            }
        }

        /// <summary>ResetBoard: no moves, nothing out (the floor and the arena are cleared by ResetBoard itself).</summary>
        void ResetMoves()
        {
            moves = null;
            planMoves = false;
            rookFor = -1;
            rookTouched.Clear();
            bannerMove = null;
            for (int c = 0; c < SwordBoard.Count; c++) { cellOff[c] = false; cellHeld[c] = 0; offDue[c] = -1f; offLift[c] = -100f; }
            for (int k = 0; k < moveGhosts.Length; k++) if (moveGhosts[k] != null) moveGhosts[k].SetActive(false);
        }

        void DestroyMovePictures()
        {
            for (int k = 0; k < moveGhosts.Length; k++)
            {
                if (moveGhosts[k] != null) Destroy(moveGhosts[k]);
                if (moveGhostMats[k] != null) Destroy(moveGhostMats[k]);
            }
        }

        /// <summary>ChooseSpawn's squares with BoardMoves: the erased ones, the ones a move is about to use or still uses
        /// (Core's SwordMoves.Busy, now and as the piece lands: the square is chosen RingLead s before) and the ones out
        /// now, so nobody is put back on a move's squares.</summary>
        bool[] MovesErasedNow()
        {
            double clock = Clock;
            var mask = SwordMoves.Busy(moves, clock, movesBishopOut);
            var ahead = SwordMoves.Busy(moves, clock + settings.RingLead + SpawnAhead, movesBishopOut);
            var gone = SwordMoves.OutAt(moves, clock, movesBishopOut);
            for (int c = 0; c < SwordBoard.Count; c++) mask[c] |= ahead[c] || erased[c] || gone[c] || cellOff[c];
            return mask;
        }

        // ---------------------------------------------------------------- every PC, every frame

        /// <summary>StepBoard, once play has begun: the ghosts, the diagonals out and back, each move's moment here.</summary>
        void StepMoves(double clock)
        {
            if (moves == null || floor == null || arena == null) return;
            StepMoveGhosts(clock);
            StepOff(clock);
            for (int i = 0; i < moves.Count; i++)
            {
                var m = moves[i];
                if (!moveWarned[i] && clock >= m.At)
                {
                    moveWarned[i] = true;
                    if (clock - m.At < 0.5) MoveSound(m, false);
                }
                if (moveSeen[i] || clock < m.ActAt) continue;
                moveSeen[i] = true;
                if (clock - m.ActAt < 0.5) MoveMoment(m);   // a late joiner skips the ones long over
            }
        }

        // The board's moves borrow the skills' clips (SwordFightSkillSfx; their own once JY has played them): a low rumble
        // under the warning, then the rook's slam where it drops, the floor's fall for the diagonal, the knight's landing,
        // and a softer rumble as sunk squares come back. Every PC plays them from its own clock, like the pictures, at a
        // fixed share (the board is everyone's, not a far player's cut).
        const float MoveWarnShare = 0.45f, MoveActShare = 0.9f, MoveBackShare = 0.3f;

        static void MoveSound(string clip, Vector3 at, float pitch, float share) =>
            SwordFightSkillSfx.Moment(clip, at, null, pitch, share);

        void MoveSound(SwordMove m, bool acting)
        {
            if (m.Cells.Length == 0) return;
            var at = Vector3.zero;
            foreach (int c in m.Cells) at += CellCentre(c);
            at /= m.Cells.Length;
            if (!acting) { MoveSound("RookTremble", at, 0.9f, MoveWarnShare); return; }
            switch (m.Kind)
            {
                case SwordMoveKind.RookSweep: MoveSound("RookSlam", CellCentre(m.Cells[0]), 0.85f, MoveActShare); break;
                case SwordMoveKind.BishopOut: MoveSound("RookCollapse", at, 1.05f, MoveActShare); break;
                case SwordMoveKind.KnightSlam: MoveSound("KnightLand", at, 0.8f, MoveActShare); break;
            }
        }

        // ---------------------------------------------------------------- the offline bots' look (SwordReworkBot)

        /// <summary>A board move warns of or strikes this square now: from its warning until it is over, a rook's square
        /// only until the rook has rolled past it. False without BoardMoves (no moves made).</summary>
        public bool MoveThreatens(int cell)
        {
            if (moves == null || cell < 0 || cell >= SwordBoard.Count) return false;
            double clock = Clock;
            foreach (var m in moves)
            {
                if (clock < m.At || clock >= m.EndAt(movesBishopOut)) continue;
                for (int k = 0; k < m.Cells.Length; k++)
                    if (m.Cells[k] == cell && (m.Kind != SwordMoveKind.RookSweep || clock < m.RollsOver(k) + 0.25)) return true;
            }
            return false;
        }

        /// <summary>The square under a world point (-1 off the board).</summary>
        public int CellAt(Vector3 p) => Cell > 0f ? SwordBoard.At(p.x, p.z, Cell) : -1;

        /// <summary>A move happening, on this screen: the rook's landing, the diagonal dropping, the knight's slam.</summary>
        void MoveMoment(SwordMove m)
        {
            if (m.Cells.Length == 0) return;
            MoveSound(m, true);
            string hex = MoveHex[Mathf.Clamp((int)m.Kind, 0, 2)];
            switch (m.Kind)
            {
                case SwordMoveKind.RookSweep:
                    Ring(CellCentre(m.Cells[0]) + Vector3.up * 0.3f, 1.2f * K, hex);
                    shake = Mathf.Max(shake, 0.07f);
                    arena.Jolt(0.25f);
                    break;
                case SwordMoveKind.BishopOut:
                    shake = Mathf.Max(shake, 0.08f);
                    arena.Jolt(0.35f);
                    break;
                case SwordMoveKind.KnightSlam:
                    foreach (int c in m.Cells) Ring(CellCentre(c) + Vector3.up * 0.25f, 1.1f * K, hex);
                    shake = Mathf.Max(shake, 0.12f);
                    arena.Jolt(0.5f);
                    break;
            }
        }

        /// <summary>The diagonals out now into the floor (a hole on every PC; the host knocks loose what stands there) and
        /// the arena (the squares sink), from ActAt (a late joiner's first look inside the window too, without the knock;
        /// after it, the squares the host still holds); back once EndAt has come and no limb lies in the square's volume
        /// (the host lifting out whoever is still there from OffWait s on; a client first waiting for its host to let the
        /// square back, then giving up ClientGiveUp s after OffWait).</summary>
        void StepOff(double clock)
        {
            offBatch.Clear();
            offCells.Clear();
            for (int i = 0; i < moves.Count; i++)
            {
                var m = moves[i];
                if (m.Kind != SwordMoveKind.BishopOut || moveOut[i] == 2 || clock < m.ActAt) continue;
                bool over = clock >= m.EndAt(movesBishopOut);
                if (moveOut[i] == 0)
                {
                    moveOut[i] = over ? (byte)2 : (byte)1;   // over already (joined late): nothing to do
                    if (over)
                    {
                        // round5 network-2: ... but what the host still holds of it (a limb lay in it there past its time)
                        // goes out here too, without the knock (a client's); the return below then waits for the host. A
                        // square the queen has erased is a hole for good already.
                        foreach (int c in m.Cells)
                            if (HostHolds(c) && !cellOff[c] && !erased[c] && !offCells.Contains(c)) { offBatch.Add(CellRect(c)); offCells.Add(c); }
                        continue;
                    }
                    foreach (int c in m.Cells)
                    {
                        cellHeld[c]++;
                        offDue[c] = -1f;   // (out again before it was back: its wait starts over when it is due)
                        if (!cellOff[c] && !offCells.Contains(c)) { offBatch.Add(CellRect(c)); offCells.Add(c); }
                    }
                }
                else if (over)
                {
                    moveOut[i] = 2;
                    foreach (int c in m.Cells) if (cellHeld[c] > 0) cellHeld[c]--;
                }
            }
            if (offBatch.Count > 0)
            {
                floor.SetOff(offBatch, true, game.Authority);
                foreach (int c in offCells) { cellOff[c] = true; arena.SetOff(c, true); }
            }
            offBatch.Clear();
            offCells.Clear();
            offLifted.Clear();
            for (int c = 0; c < SwordBoard.Count; c++)
            {
                if (cellHeld[c] > 0 || !cellOff[c]) continue;
                // round5 network-2: a client keeps the square out while its host does (the host's wait has no cap; this
                // screen's bodies are drawn a playback delay late), and only then starts its own wait.
                if (HostHolds(c)) { offDue[c] = -1f; continue; }
                if (offDue[c] < 0f) offDue[c] = Time.time;
                float waited = Time.time - offDue[c];
                // Never back inside a body (review2 #3): a static box appearing in a ragdoll's limbs throws it about with
                // no door, credit or hurt. The host lifts out whoever is still there and waits on; a client never knocks.
                bool lift = game.Authority && rules != null && rules.Live && waited >= OffWait && Time.time - offLift[c] >= LiftEvery;
                offIn.Clear();
                if (BodyIn(c, lift ? offIn : null))
                {
                    if (lift) LiftOut(c);
                    if (game.Authority || waited < OffWait + ClientGiveUp) continue;
                }
                offBatch.Add(CellRect(c));
                offCells.Add(c);
            }
            if (offBatch.Count > 0)
            {
                floor.SetOff(offBatch, false, false);
                foreach (int c in offCells) { cellOff[c] = false; offDue[c] = -1f; arena.SetOff(c, false); }
                MoveSound("RookTremble", CellCentre(offCells[0]), 1.15f, MoveBackShare);
            }
        }

        /// <summary>Any limb of a living piece is in this square's volume - its slab, and on files a and h its rail's box
        /// (falling through it, lying in its mouth, bridging it). With <paramref name="into"/>, every such piece is listed
        /// there (once each); without, the first one found answers.</summary>
        bool BodyIn(int cell, List<SwordFightPawn> into)
        {
            var r = CellRect(cell);
            float top = floor.Top - OffSkin, bottom = floor.Bottom;
            var centre = new Vector3(r.center.x, (top + bottom) * 0.5f, r.center.y);
            var half = new Vector3(r.width * 0.5f - OffSkin, Mathf.Max(0.01f, (top - bottom) * 0.5f), r.height * 0.5f - OffSkin);
            bool any = LivingIn(Physics.OverlapBoxNonAlloc(centre, half, offHits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore), into);
            if ((into != null || !any) && arena.RailBox(cell, out var railAt, out var railHalf, out var railTurn))
                any |= LivingIn(Physics.OverlapBoxNonAlloc(railAt, railHalf, offHits, railTurn, ~0, QueryTriggerInteraction.Ignore), into);
            return any;
        }

        bool LivingIn(int hits, List<SwordFightPawn> into)
        {
            bool any = false;
            for (int k = 0; k < hits; k++)
            {
                if (!RagdollPawn.ColliderOwner.TryGetValue(offHits[k], out var owner) || owner == null) continue;
                SwordFightPawn who = null;
                foreach (var f in game.Fighters.Values) if (f != null && f.Pawn == owner) { who = f; break; }
                if (who == null || !who.Alive) continue;   // an eliminated body is a kinematic puppet: nothing to throw
                any = true;
                if (into == null) return true;
                if (!into.Contains(who)) into.Add(who);
            }
            return any;
        }

        /// <summary>The host, a square due back with someone still in it (offIn): each is lifted up and away from the square
        /// (hips over the hole itself: toward the nearest floor) through the door - kind Board, a short knockdown - so it
        /// can come back. Protected pieces are waited for; nobody is lifted twice a frame (a diagonal's squares touch).</summary>
        void LiftOut(int cell)
        {
            offLift[cell] = Time.time;
            var r = CellRect(cell);
            foreach (var f in offIn)
            {
                if (f.Protection > 0f || f.Pawn == null || offLifted.Contains(f)) continue;
                offLifted.Add(f);
                var p = f.Pawn;
                Vector3 h = p.Hips.position;
                Vector3 away = new Vector3(h.x - Mathf.Clamp(h.x, r.xMin, r.xMax), 0f, h.z - Mathf.Clamp(h.z, r.yMin, r.yMax));
                // Hips over this square, or over any other hole (the diagonal's next square, an erased one, the void): toward
                // the nearest floor - "away from this square" could throw the body further over a hole.
                if ((away.sqrMagnitude < 0.0025f || !floor.OnFloor(h)) && floor.Nearest(h, out var edge)) away = -edge.outward;
                away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.zero;
                SwordFightPawn.Down(p, (Vector3.up * LiftUp + away * LiftAway) * SwordFightPawn.SameFall(p), LiftDown, 0f, true, SwordHurtKind.Board, null);
                f.StopCombat();
            }
        }

        // ---------------------------------------------------------------- the host's held squares (round5 network-2)

        /// <summary>The host's text: the squares out here now, one bit a square (SwordMatchState.Off). With the host's
        /// wait uncapped, nothing else tells a client, a late joiner or a new host that a square is still a hole there.</summary>
        ulong OffMask()
        {
            ulong mask = 0UL;
            for (int c = 0; c < SwordBoard.Count; c++) if (cellOff[c]) mask |= 1UL << c;
            return mask;
        }

        /// <summary>A client, and its host's last text says the host still has this square out.</summary>
        bool HostHolds(int cell) => !game.Authority && ((view.Off >> cell) & 1UL) != 0UL;

        /// <summary>TakeOver, the new host: a square the old host still had out (<paramref name="hostOff"/>, its last
        /// text) that this screen has back is taken out again - without the knock - where a living limb lies in it: those
        /// bodies are dynamic from now on, and a static box inside them would throw them out with no door, credit or hurt
        /// (review2 #3). StepOff then waits and lifts as a host always does. An empty square stays (nothing to throw), and
        /// a square the old host had back is never opened. Nothing without moves (Classic, a version without BoardMoves).</summary>
        void HoldOffAfterTakeOver(ulong hostOff)
        {
            if (hostOff == 0UL || moves == null || floor == null || arena == null || game == null) return;
            offBatch.Clear();
            offCells.Clear();
            for (int c = 0; c < SwordBoard.Count; c++)
            {
                if (((hostOff >> c) & 1UL) == 0UL || cellOff[c] || erased[c] || SwordBoard.Obstacle(c)) continue;
                if (BodyIn(c, null)) { offBatch.Add(CellRect(c)); offCells.Add(c); }
            }
            if (offBatch.Count > 0)
            {
                floor.SetOff(offBatch, true, false);
                foreach (int c in offCells) { cellOff[c] = true; offDue[c] = -1f; arena.SetOff(c, true); }
            }
            offBatch.Clear();
            offCells.Clear();
        }

        // ---------------------------------------------------------------- the ghosts

        void StepMoveGhosts(double clock)
        {
            for (int k = 0; k < moveGhostShown.Length; k++) moveGhostShown[k] = false;
            for (int i = 0; i < moves.Count; i++)
            {
                var m = moves[i];
                int k = (int)m.Kind;
                if (k < 0 || k > 2 || moveGhostShown[k] || m.Cells.Length == 0) continue;
                double t0 = m.At - 0.35, t1 = (m.Kind == SwordMoveKind.RookSweep ? m.ActAt + SwordMove.RollTime : m.ActAt) + 0.5;
                if (clock < t0 || clock > t1) continue;
                moveGhostShown[k] = true;
                MoveGhost(k, m, clock, t0, t1);
            }
            for (int k = 0; k < moveGhosts.Length; k++)
                if (!moveGhostShown[k] && moveGhosts[k] != null && moveGhosts[k].activeSelf) moveGhosts[k].SetActive(false);
        }

        /// <summary>A move's ghost (the old ghosts' size and glass, in the move's colour), fading in 0.35 s before its warning
        /// and out 0.5 s after it is over. The rook hangs over its first square, drops onto it as the move starts and rolls
        /// leaning to the line's end; the bishop glides over its diagonal and the knight over its L through the warning,
        /// then slam down as the move happens.</summary>
        void MoveGhost(int k, SwordMove m, double clock, double t0, double t1)
        {
            if (moveGhosts[k] == null)
            {
                moveGhostMats[k] = SwordFightShapes.Glow(MoveHex[k], 0f);
                moveGhosts[k] = SwordFightShapes.Piece(m.Piece, moveGhostMats[k]);
                moveGhosts[k].name = "Board move ghost (" + m.Piece + ")";
                moveGhosts[k].transform.localScale = Vector3.one * 3.4f * K;
                foreach (var r in moveGhosts[k].GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            var go = moveGhosts[k];
            if (!go.activeSelf) go.SetActive(true);
            float fade = Mathf.Min(Mathf.Clamp01((float)((clock - t0) / 0.35)), Mathf.Clamp01((float)((t1 - clock) / 0.5)));
            var c = moveGhostMats[k].color;
            c.a = 0.5f * fade;
            moveGhostMats[k].color = c;
            float bob = Mathf.Sin(Time.time * 3f) * 0.12f, spin = Time.time * 0.6f * Mathf.Rad2Deg;
            Vector3 at;
            float y;
            if (m.Kind == SwordMoveKind.RookSweep)
            {
                Vector3 a = CellCentre(m.Cells[0]), b = CellCentre(m.Cells[m.Cells.Length - 1]);
                float u = Mathf.Clamp01((float)((clock - m.ActAt) / SwordMove.RollTime));
                at = Vector3.Lerp(a, b, u);
                float land = Mathf.Clamp01((float)((clock - (m.ActAt - 0.2)) / 0.2));
                y = Mathf.Lerp(3.4f + bob, 0f, land * land) - Mathf.Clamp01((float)((clock - m.ActAt - SwordMove.RollTime) / 0.5)) * 0.6f;
                Vector3 way = new Vector3(b.x - a.x, 0f, b.z - a.z);
                bool rolling = u > 0f && u < 1f;
                go.transform.rotation = way.sqrMagnitude > 1e-4f && rolling
                    ? Quaternion.AngleAxis(10f, Vector3.Cross(Vector3.up, way.normalized)) * Quaternion.Euler(0f, spin, 0f)
                    : Quaternion.Euler(0f, spin, 0f);
            }
            else
            {
                movePath.Clear();
                foreach (int cell in m.Cells) movePath.Add(CellCentre(cell));
                float u = Mathf.Clamp01((float)((clock - m.At) / SwordMove.Warning));
                at = PathPoint(movePath, Ease(u));
                float slam = clock > m.ActAt ? Mathf.Min(1f, (float)((clock - m.ActAt) / 0.18)) : 0f;
                y = 3.4f - slam * 2.8f + bob;
                go.transform.rotation = Quaternion.Euler(0f, spin, 0f);
            }
            go.transform.position = new Vector3(at.x, at.y + y, at.z);
        }

        // ---------------------------------------------------------------- the host's physics

        /// <summary>The host, every physics step (SwordFightMatch.FixedUpdate, after the rules' step): the rook shoving what
        /// stands on its line ahead of it, the knight's slam throwing what stands on its L. Only in play.</summary>
        void StepBoardHost()
        {
            if (!planMoves || moves == null || !Authority || !rules.Live || floor == null || game == null) return;
            double clock = rules.Clock;
            if (hostRules != rules) { hostRules = rules; hostSince = clock; }
            for (int i = 0; i < moves.Count; i++)
            {
                var m = moves[i];
                if (m.Kind == SwordMoveKind.RookSweep)
                {
                    if (clock >= m.ActAt && clock <= m.ActAt + SwordMove.RollTime + 0.15) RookShove(i, m, clock);
                }
                else if (m.Kind == SwordMoveKind.KnightSlam && !moveActed[i] && clock >= m.ActAt)
                {
                    moveActed[i] = true;
                    // a new host looking back at an old move does nothing (one that landed before it took over included)
                    if (clock - m.ActAt < 0.5 && m.ActAt >= hostSince) KnightSlam(m);
                }
            }
        }

        /// <summary>The rook rolling (no collider: the push is the code): a piece whose hips are on the line just ahead of it
        /// is knocked down with a small knock at the first touch, then its speed along the line is topped up while the rook
        /// passes (PawnRushKitWall's way), so it rolls to the line's end and over the edge. A rank that ends at a low rail
        /// (files a and h) lifts the body a little over its last square. Protected pieces are left alone. A roll that began
        /// before this PC took the match over only carries: the old host gave its first touches.</summary>
        void RookShove(int i, SwordMove m, double clock)
        {
            int n = m.Cells.Length;
            if (n < 2) return;
            if (rookFor != i) { rookFor = i; rookTouched.Clear(); }
            bool late = m.ActAt < hostSince;
            Vector3 a = CellCentre(m.Cells[0]), b = CellCentre(m.Cells[n - 1]);
            Vector3 line = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float len = line.magnitude;
            if (len < 0.1f) return;
            Vector3 dir = line / len, side = new Vector3(dir.z, 0f, -dir.x);
            float u = Mathf.Clamp01((float)((clock - m.ActAt) / SwordMove.RollTime));
            Vector3 rook = a + dir * (len * u);
            float speed = len / (float)SwordMove.RollTime, half = Cell * 0.5f;
            bool railEnd = m.Dx != 0 && SwordBoard.Rail(m.Cells[n - 1]);
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || !f.Alive || f.Pawn == null || f.Protection > 0f) continue;
                var p = f.Pawn;
                Vector3 h = p.Hips.position, d = new Vector3(h.x - rook.x, 0f, h.z - rook.z);
                float along = Vector3.Dot(d, dir), across = Vector3.Dot(d, side), rise = h.y - floor.Top;
                if (Mathf.Abs(across) > half + 0.15f || along < -half * 0.6f || along > half + 0.8f || rise < -1f || rise > 3f) continue;
                if (!late && rookTouched.Add(p))
                {
                    // review2 #4: a knock, not the launch (speed + 1 was 14-17 m/s, 44 with Sway); the top-up carries it
                    SwordFightPawn.Down(p, (dir * RookKnock + Vector3.up * RookKnockUp) * SwordFightPawn.SameFall(p), 0.65f, 0f, true, SwordHurtKind.Board, null);
                    f.StopCombat();
                    continue;
                }
                Vector3 v = p.Hips.linearVelocity;
                float ahead = Vector3.Dot(new Vector3(v.x, 0f, v.z), dir), want = speed + 0.8f;
                if (ahead < want) p.AddVelocity(dir * (want - ahead));
                if (railEnd && v.y < 2.5f && Vector3.Dot(new Vector3(h.x - a.x, 0f, h.z - a.z), dir) > len - half)
                    p.AddVelocity(Vector3.up * (2.5f - v.y));
            }
        }

        /// <summary>The knight landing: what stands on its L is thrown up and a little outward (knockdown 0.8 s).</summary>
        void KnightSlam(SwordMove m)
        {
            if (m.Cells.Length == 0) return;
            Vector3 mid = Vector3.zero;
            foreach (int c in m.Cells) mid += CellCentre(c);
            mid /= m.Cells.Length;
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || !f.Alive || f.Pawn == null || f.Protection > 0f) continue;
                var p = f.Pawn;
                Vector3 h = p.Hips.position;
                if (h.y < floor.Bottom - 0.2f || h.y > floor.Top + 1.5f || !OnCells(m.Cells, h)) continue;
                Vector3 away = new Vector3(h.x - mid.x, 0f, h.z - mid.z);
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                SwordFightPawn.Down(p, (Vector3.up * 7f + away * 2.2f) * SwordFightPawn.SameFall(p), 0.8f, 0f, true, SwordHurtKind.Board, null);
                f.StopCombat();
            }
        }

        bool OnCells(int[] cells, Vector3 p)
        {
            var v = new Vector2(p.x, p.z);
            foreach (int c in cells) if (CellRect(c).Contains(v)) return true;
            return false;
        }

        // ---------------------------------------------------------------- the banner

        /// <summary>The move coming, a short line at the top centre under the score and the rosters (the HUD's OnGUI calls
        /// it after the glass): the piece's icon and "룩이 빛나는 줄을 밀어요" / "비숍 대각선이 잠깐 빠져요" / "나이트가 내려찍어요",
        /// from the move's warning until just after it happens. Nothing in Classic (no moves).</summary>
        public void DrawBoardBanner()
        {
            if (!planMoves || moves == null || displayStyle == null || glassSliced == null || !Live(view.Phase)) return;
            double clock = Clock;
            var m = SwordMoves.Current(moves, clock, movesBishopOut);
            if (m == null || clock >= m.ActAt + 0.3) return;
            if (m != bannerMove) { bannerMove = m; bannerText = BannerText(m); }
            float fade = Mathf.Min(Mathf.Clamp01((float)((clock - m.At) / 0.2)), Mathf.Clamp01((float)((m.ActAt + 0.3 - clock) / 0.3)));
            if (fade <= 0f || string.IsNullOrEmpty(bannerText)) return;
            float s = HudScale(Screen.height), size = 15f * s, icon = 20f * s, pad = 12f * s;
            int k = Mathf.Clamp((int)m.Kind, 0, 2);
            float tw = Measure(displayStyle, bannerText, size);
            int bh = Px(30, s), ends = Mathf.CeilToInt(9f * s) + 1;
            float bw = Mathf.Round(tw + icon + pad * 2f + 6f * s);
            var r = new Rect(Mathf.Round(Screen.width * 0.5f - bw / 2f), Mathf.Round(124f * s), bw, bh);
            float hurry = Mathf.Clamp01((float)((clock - m.At) / SwordMove.Warning));
            float pulse = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * (6f + 10f * hurry));
            if (!glass.TryGetValue(BannerKeys[k], out var plate) || plate == null) plate = BannerPlate(k, bh, ends, s);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade * old.a);
            Sliced(r, plate, ends);
            Icon(new Rect(r.x + pad, r.center.y - icon / 2f, icon, icon), ChessIcon(m.Piece, 0), pulse);
            Words(new Rect(r.x + pad + icon + 6f * s, r.y, tw + 4f * s, r.height), bannerText, displayStyle, size, HudIvory, TextAnchor.MiddleLeft);
            GUI.color = old;
        }

        /// <summary>The banner's plate, baked once per screen height and kind (dark glass, a rim in the move's colour).</summary>
        Texture2D BannerPlate(int k, int bh, int ends, float s)
        {
            var tint = MoveTint[k];
            return Baked(BannerKeys[k], () => Rounded(ends * 2 + 4, bh, 9f * s, HudGlass, new Color(tint.r, tint.g, tint.b, .85f), Mathf.Max(1f, 1.5f * s)));
        }

        static string BannerText(SwordMove m)
        {
            switch (m.Kind)
            {
                case SwordMoveKind.RookSweep:
                    if (m.Cells.Length == 0) return null;
                    // round5 intent-4: the board shows no coordinates (no rank numbers, no file letters, and a rank counted
                    // from White's side is another line to Black): the line is the one glowing under the ghost rook.
                    return Loc.T("룩이 빛나는 줄을 밀어요");
                case SwordMoveKind.BishopOut: return Loc.T("비숍 대각선이 잠깐 빠져요");
                case SwordMoveKind.KnightSlam: return Loc.T("나이트가 내려찍어요");
            }
            return null;
        }
    }
}
