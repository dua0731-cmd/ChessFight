using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// JY-sword-rework (2026-12-05, lanes-spec-r2 "bot"): a dummy that fights. Played alone in a new version of the match
    /// (the Bots switch; never in Classic, never online), every dummy (<see cref="SwordFightPawn.Bot"/>) gets one of these
    /// on the host, stepped every physics step by <see cref="SwordFightGame"/> (StepBots) before the skills and the swords
    /// step. Its hands are a remote player's on the host (LabNetLink.SwordFixedUpdate): <see cref="SwordFightPawn.SetInput"/>
    /// (the walk, the aim, the sprint, the click and its hold) and the skills' PressKey / CancelAim / PressEdge /
    /// PressUlt, one key a step and no click in that step, its aim point given as a client's is (OverrideAim). So it plays
    /// by every rule a player does: the countdown's lock, the skill stages that swallow the click, the cooldowns, the
    /// clock's unlocks.
    /// <para>Mild on purpose (JY must be able to win): it looks for the nearest enemy it can hurt every 0.3 s (one a
    /// teammate is already nearer to counts as a little further) and walks at it, sprinting from 5 m; it cuts from 1.7 m
    /// every 0.6-1.0 s with a few degrees of aim error, seldom cuts a piece that is down, stops for a moment now and then,
    /// and keeps 1 m off every edge (a hole's too) unless it is shoving an enemy over it; in Retouch it walks off a square
    /// the board's move warns of (most of the time, a moment late) and never on to one. F now and then when its piece's
    /// skill has someone to hit (the king's guard when a cut comes at him), E when the edge skill lights up (most of the
    /// time, a little late), Q when the ultimate is ready and has someone in reach (and while a deep one runs, Q again for
    /// its next beat).</para>
    /// Every number is a first guess for JY to tune; nobody has seen it in Unity yet.
    /// </summary>
    public sealed class SwordReworkBot
    {
        // ---------------------------------------------------------------- how it plays

        /// <summary>How often it looks round for its target (s).</summary>
        const float LookEvery = .3f;
        /// <summary>A click cut from this close (hips to hips, flat, m); it walks in to CloseIn, and to ShellOff of an enemy
        /// still in its respawn shell (no camping on a spawn).</summary>
        const float CutReach = 1.7f, CloseIn = 1.2f, ShellOff = 3f;
        /// <summary>It sprints at a target further than this (m).</summary>
        const float SprintFrom = 5f;
        /// <summary>It never walks on to a point nearer an edge than EdgeKeep, unless its target stands between it and that
        /// edge: then not nearer than EdgePush (the enemy goes over, not itself). It looks LookAhead m ahead of its hips.</summary>
        const float EdgeKeep = 1f, EdgePush = .45f, LookAhead = .9f;
        /// <summary>Seconds between two click presses.</summary>
        const float CutMin = .6f, CutMax = 1f;
        /// <summary>A downed enemy in reach is cut only this share of the times it could be.</summary>
        const float DownedCut = .25f;
        /// <summary>The aim's error: up to this many degrees either way, a new one every 0.6-1.2 s.</summary>
        const float Wobble = 7f;
        /// <summary>The share of the times F, the king's guard, E, the king's catch and Q could go that they do.</summary>
        const float SkillChance = .45f, GuardChance = .4f, EdgeChance = .6f, CatchChance = .75f, UltChance = .8f;
        // 2026-12-29 (개편판, SwordFeature.Third): one roll each time the third skill has someone to hit.
        const float ThirdChance = .5f;
        /// <summary>Retouch's board moves: the share of the warned squares it stands on that it walks off (the rest catch it -
        /// mild, and funny), and its reaction after the warning shows (s).</summary>
        const float DodgeChance = .7f, DodgeMin = .25f, DodgeMax = .7f;

        public SwordFightPawn Me { get; }

        readonly System.Random rng;
        SwordFightPawn target;
        // This step's look at the world (Step sets them before anything reads them).
        SwordFightEdgeFloor floor;
        Vector3 hips, way;
        float dist;
        PieceKind piece;
        // awake: it is acting (in play, alive); off for a step, it takes a moment before it starts again (Wake).
        bool awake, foeWasCutting, edgeSeen, ultSeen, inReach;
        float lookIn, cutIn, skillIn, edgeIn, ultIn, againIn, pauseIn, pauseLeft, wobbleIn, wobble, aimIn,
            bishopIn, stepLeft, thirdIn;
        int aimTries, agains;
        Vector3 stepWay;
        // Board moves (BoardMoves): the match this step (null without the moves), the warned square it stands on and whether
        // it dodges that one (rolled once a square), its reaction left.
        SwordFightMatch board;
        int threatCell = -1;
        bool dodgeRoll;
        float dodgeIn;

        public SwordReworkBot(SwordFightPawn me)
        {
            Me = me;
            rng = new System.Random(unchecked((int)(me != null ? me.Id : 0UL) * 7919 + System.Environment.TickCount));
        }

        // ---------------------------------------------------------------- the step

        /// <summary>One physics step (the host, offline): what it sees, then its keys and its input.</summary>
        public void Step(SwordFightGame game, float dt)
        {
            var me = Me;
            if (me == null || me.Pawn == null) return;
            // Out of the match a fighter takes no input (SetInput drops it).
            if (!me.Alive) { Sleep(); target = null; return; }
            bool classic = game.ClassicControls;
            // Nothing before play or after it, while the countdown or the result holds everyone, or while my menu is open.
            if (SwordFightGame.InputLocked || game.Finished || game.MenuOpen || !SwordReworkNow.Live)
            {
                Sleep();
                me.SetInput(Still(me, classic));
                return;
            }
            if (!awake) Wake();
            Tick(dt);
            var pawn = me.Pawn;
            var skills = me.Skills;
            floor = SwordFightEdgeFloor.Current;
            if (floor != null && !floor.Find()) floor = null;
            board = SwordReworkNow.Has(SwordFeature.BoardMoves) ? game.Match : null;
            hips = pawn.Hips.position;
            piece = pawn.Piece;

            if (lookIn <= 0f || !CanHit(target)) { target = Pick(game); lookIn = LookEvery; }
            dist = 0f;
            way = Flat(pawn.Facing);
            if (target != null)
            {
                Vector3 to = Flat(target.Pawn.Hips.position - hips);
                dist = to.magnitude;
                if (dist > .05f) way = to / dist;
            }
            if (way.sqrMagnitude < .01f) way = Vector3.forward;
            way.Normalize();
            if (wobbleIn <= 0f) { wobble = Range(-Wobble, Wobble); wobbleIn = Range(.6f, 1.2f); }
            Vector3 aim = Quaternion.AngleAxis(wobble, Vector3.up) * way;
            if (pauseIn <= 0f) { pauseLeft = Range(.4f, 1f); pauseIn = Range(4f, 8f); }

            bool down = pawn.State != PawnState.Active;
            bool busy = skills != null && (skills.Stage != SfStage.None || skills.EdgeStage != SfEdge.None || skills.UltActive
                                           || skills.ThirdStage != SfThird.None);
            bool key = false;
            if (skills != null)
            {
                // Its point aims (the bishop's and the knight's F, the queen's and the knight's Q) go to its target, as a
                // client's go where its camera looks - never this PC's camera.
                skills.OverrideAim(null, target != null ? target.Pawn.Hips.position : hips + way * 3f);
                key = Keys(skills, down, busy, ref aim);
            }

            // The click: a cut in reach. A target just come into reach gets a moment first (a player who walks in may strike first).
            bool reach = target != null && dist <= CutReach;
            if (reach && !inReach) cutIn = Mathf.Max(cutIn, Range(.2f, .45f));
            inReach = reach;
            bool press = false;
            if (!key && !down && !busy && pauseLeft <= 0f && cutIn <= 0f && target != null && target.Protection <= 0f && dist <= CutReach)
            {
                cutIn = Range(CutMin, CutMax);
                // Mild: a piece that is down is seldom cut again (it would roll a downed player to the edge every time).
                if (target.Pawn.State == PawnState.Active || Chance(DownedCut)) press = true;
            }

            // The walk: at its target (sprinting when far), the pawn's two steps along their diagonal, kept on the board.
            Vector3 move = Vector3.zero;
            bool sprint = false;
            if (stepLeft > 0f) move = stepWay;
            else if (target != null && pauseLeft <= 0f && !down && dist > (target.Protection > 0f ? ShellOff : CloseIn))
            {
                move = way;
                sprint = dist > SprintFrom;
            }
            if (!down && Dodge(out var off)) { move = off; sprint = true; }
            if (!down && !busy && OffGroove(game, out var aside)) { move = aside; sprint = true; }
            // 2026-12-06 (UltBox, RushUlt): a box near enough is cut open and its item walked onto; a Pawn Rush ultimate under
            // way is driven at the target (SwordFightMatch.Box.cs, SwordFightSkills.UltRush.cs).
            bool rushHold = false;
            if (!down && skills != null && skills.ShadeBelow)
            {
                // Under the board (그림자 비숍): to its target's feet, and up.
                move = target != null && dist > .35f ? way * Mathf.Clamp01(dist) : Vector3.zero;
                sprint = false;
                press = target != null && dist <= .7f;
                me.SetInput(new PawnInput { move = move, aim = aim, ability2 = classic, shove = press });
                return;
            }
            if (!down && skills != null && skills.RushDriving) DriveRush(dt, game, ref move, ref aim, ref press, ref rushHold);
            else if (!down && !busy && stepLeft <= 0f) GoForBox(game, skills, ref move, ref aim, ref sprint, ref press);
            if (!down) move = KeepOn(move);

            me.SetInput(new PawnInput
            {
                move = move, aim = aim, sprint = sprint, ability2 = classic,
                shove = press, shoveHeld = press || rushHold,
            });
        }

        // ---------------------------------------------------------------- the ultimate's boxes (2026-12-06)

        float rushHeld;

        /// <summary>A box (or its item) the match has, nearer than its target or not much further: walk to it and cut it, or
        /// walk onto the item. Not for a pawn (no ultimate) nor one already holding an item.</summary>
        void GoForBox(SwordFightGame game, SwordFightSkills skills, ref Vector3 move, ref Vector3 aim, ref bool sprint, ref bool press)
        {
            var match = game.Match;
            if (match == null || skills == null || !skills.HasUlt || skills.HoldsUlt) return;
            if (!match.NearestBox(hips, out var at, out bool item)) return;
            Vector3 to = Flat(at - hips);
            float d = to.magnitude;
            if (target != null && d > dist + 4f) return;   // an enemy much nearer comes first
            Vector3 w = d > .05f ? to / d : way;
            aim = w;
            move = item || d > 1.0f ? w : Vector3.zero;
            sprint = d > SprintFrom;
            press = !item && d <= 1.6f && cutIn <= 0f;
            if (press) cutIn = Range(CutMin, CutMax);
        }

        /// <summary>A Pawn Rush ultimate under way: at the target, a click now and then (the bishop holds it 0.65 s to
        /// gather its shot and lets go).</summary>
        void DriveRush(float dt, SwordFightGame game, ref Vector3 move, ref Vector3 aim, ref bool press, ref bool hold)
        {
            if (piece == PieceKind.Queen) { QueenCut(game, ref move, ref aim, ref press); return; }
            if (target != null) move = way;
            if (rushHeld > 0f)
            {
                rushHeld -= dt;
                hold = rushHeld > 0f;
                return;
            }
            if (cutIn > 0f || target == null) return;
            cutIn = Range(1f, 1.6f);
            press = true;
            if (piece == PieceKind.Bishop) { rushHeld = .65f; hold = true; }
        }

        float queenAimed, queenWaits;

        /// <summary>The queen's 체크메이트 일섬 (R1030): she looks along the line with the most of the others on it - one cut
        /// before she cut already counts for more - and cuts a moment after she has it. With nobody within a cut she waits a
        /// second for one, then cuts toward the nearest to come nearer (no cut goes by itself).</summary>
        void QueenCut(SwordFightGame game, ref Vector3 move, ref Vector3 aim, ref bool press)
        {
            move = Vector3.zero;
            var pawn = Me.Pawn;
            var s = pawn.PawnRushSkills;
            if (s == null || pawn.ActiveSkill != PawnRushSkillIds.CheckmateCut || pawn.CmStageNow > RagdollPawn.CmAim) { queenAimed = 0f; return; }
            float best = 0f;
            Vector3 line = way;
            foreach (var to in game.Fighters.Values)
            {
                if (!CanHit(to)) continue;
                Vector3 d = Flat(to.Pawn.Hips.position - hips);
                if (d.sqrMagnitude < .04f || d.magnitude > s.cmLength) continue;
                d.Normalize();
                float worth = 0f;
                foreach (var f in game.Fighters.Values)
                {
                    if (!CanHit(f)) continue;
                    Vector3 off = Flat(f.Pawn.Hips.position - hips);
                    float along = Vector3.Dot(off, d);
                    if (along > .2f && along < s.cmLength && Mathf.Abs(off.x * d.z - off.z * d.x) < s.cmHalf * .8f) worth += f == target ? 1.2f : 1f;
                }
                if (worth <= best) continue;
                best = worth;
                line = d;
            }
            if (best <= 0f)
            {
                float near = float.MaxValue;
                foreach (var to in game.Fighters.Values)
                {
                    if (!CanHit(to)) continue;
                    Vector3 d = Flat(to.Pawn.Hips.position - hips);
                    if (d.sqrMagnitude < .04f || d.sqrMagnitude >= near) continue;
                    near = d.sqrMagnitude;
                    line = d.normalized;
                }
            }
            aim = Quaternion.AngleAxis(wobble * .5f, Vector3.up) * line;
            if (pawn.CmStageNow != RagdollPawn.CmAim) { queenAimed = 0f; return; }
            if (queenAimed <= 0f) { queenAimed = Time.time + Range(.3f, .7f); queenWaits = Time.time + 1f; }
            press = Time.time >= (best > 0f ? queenAimed : queenWaits);
            if (press) queenAimed = 0f;
        }

        /// <summary>The Bots switch went off (the F5 panel, F6 back to Classic): the dummy stands as it does in Classic - still,
        /// its sword at its hip (the match never gives a dummy a control style: the drag style's, off) - and its aim points
        /// go back to the skills.</summary>
        public void Rest()
        {
            Sleep();
            target = null;
            if (Me == null || Me.Pawn == null) return;
            if (Me.Skills != null) Me.Skills.OverrideAim(null, null);
            // Empty, as main's dummy holds it (review2 #14): a held aim would turn the piece back to this facing after its
            // next respawn, which main never does.
            Me.SetInput(default);
        }

        // ---------------------------------------------------------------- F, E and Q

        /// <summary>F, E and Q: at most one a step (as the host takes a remote player's). True if one went (no click then).
        /// <paramref name="aim"/> may be turned (the bishop's slide goes toward the board's middle).</summary>
        bool Keys(SwordFightSkills skills, bool down, bool busy, ref Vector3 aim)
        {
            bool cutComing = target != null && dist <= 2.4f && target.Attacking;
            bool cutStarts = cutComing && !foeWasCutting;
            foeWasCutting = cutComing;

            // E: the edge skill lit up (its condition, its cooldown, nothing else running). The king's catch, falling, is quick.
            if (skills.EdgeReady)
            {
                if (!edgeSeen) { edgeSeen = true; edgeIn = piece == PieceKind.King ? Range(.08f, .25f) : Range(.2f, .5f); }
                else if (edgeIn <= 0f)
                {
                    edgeIn = 1.2f;   // one roll, then a look again a little later
                    if (WantsEdge(skills) && Chance(piece == PieceKind.King ? CatchChance : EdgeChance))
                    {
                        skills.PressEdge();
                        bishopIn = Range(.3f, .6f);
                        return true;
                    }
                }
            }
            else edgeSeen = false;
            // The bishop picking his diagonal (his E's aim): toward the board's middle, then E again sends him.
            if (skills.EdgeStage == SfEdge.Aim)
            {
                // 2026-12-31 (개편판: he slides from anywhere): away from the edge he goes past his target, brushing it aside.
                Vector3 mid = Flat(skills.EdgeAnywhere && target != null && !ByEdge(skills) ? target.Pawn.Hips.position - hips : Middle() - hips);
                if (mid.sqrMagnitude > .01f) aim = mid.normalized;
                if (bishopIn > 0f) return false;
                skills.PressEdge();
                bishopIn = 1f;
                return true;
            }

            // F's aim (the queen's and the rook's line, the bishop's and the knight's point): a moment's aim, then F again -
            // or the right click when there is nothing to hit any more (or it did not go).
            if (skills.Stage == SfStage.Aim)
            {
                if (aimIn > 0f) return false;
                aimTries++;
                if (aimTries == 1 && WantsSkill(skills)) skills.PressKey();
                else skills.CancelAim();
                aimIn = .5f;
                return true;
            }
            aimTries = 0;

            // The king's guard (F; in the match it takes swords only): when the enemy close by starts a cut, one roll a cut.
            if (piece == PieceKind.King && cutStarts && !down && !busy && skills.Stage == SfStage.None
                && skills.Cooldown <= 0f && Chance(GuardChance))
            {
                skills.PressKey();
                return true;
            }

            // Q: ready, with someone in reach; a moment after it is first seen ready.
            if (skills.UltReady && !busy && !down)
            {
                if (!ultSeen) { ultSeen = true; ultIn = Range(.6f, 1.6f); }
                else if (ultIn <= 0f)
                {
                    ultIn = .5f;
                    if (WantsUlt() && Chance(UltChance))
                    {
                        skills.PressUlt();
                        againIn = Range(1f, 1.5f);
                        agains = 0;
                        return true;
                    }
                }
            }
            else if (!skills.UltReady) ultSeen = false;
            // Expansion's deep ultimate: Q again while it runs is its next beat (the queen's next sword, the knight's next
            // leap, the rook's push down the corridor).
            if (skills.UltActive && skills.UltDeep && target != null && againIn <= 0f && agains < 3)
            {
                skills.PressUlt();
                agains++;
                againIn = Range(.9f, 1.4f);
                return true;
            }

            // 2026-12-29 (개편판, SwordFeature.Third): the third skill, now and then, when it has someone to hit. Never
            // without SwordFeature.Third (HasThird).
            if (skills.HasThird && thirdIn <= 0f && !down && !busy && skills.ThirdCooldown <= 0f)
            {
                thirdIn = Range(1f, 2f);
                if (WantsThird(skills) && Chance(ThirdChance))
                {
                    skills.PressThird();
                    return true;
                }
            }

            // F: now and then, when the piece's skill has someone to hit.
            if (skillIn <= 0f && !down && !busy && piece != PieceKind.King && skills.Cooldown <= 0f
                && (skills.HasSkill || SwordFightSkills.PawnSteps))
            {
                skillIn = Range(1.5f, 3f);
                if (WantsSkill(skills) && Chance(SkillChance))
                {
                    skills.PressKey();
                    aimIn = Range(.25f, .5f);
                    // The pawn's two steps go where its keys say: past its target on a diagonal (head-on they bounce off).
                    if (piece == PieceKind.Pawn)
                    {
                        stepWay = Quaternion.AngleAxis(Chance(.5f) ? 40f : -40f, Vector3.up) * way;
                        stepLeft = .7f;
                    }
                    return true;
                }
            }
            return false;
        }

        /// <summary>It stands in the edge zone (where the rook has his E).</summary>
        bool ByEdge(SwordFightSkills skills) => SwordFightEdgeFloor.Current != null && skills.EdgeParams != null
            && SwordFightEdgeFloor.Current.Nearest(hips, out var near) && near.distance <= skills.EdgeParams.edgeZone;

        /// <summary>The third skill has someone to hit now. The king's 왕명: his target well inside the circle (it has a
        /// second to walk out of it).</summary>
        bool WantsThird(SwordFightSkills skills)
        {
            if (target == null || target.Protection > 0f) return false;
            switch (piece)
            {
                case PieceKind.King: return dist <= SwordFightSkills.Third.kingCircle - .9f;
                // The rook's sweep takes a second and a half to come: only at someone well inside it.
                case PieceKind.Rook: return dist <= SwordFightSkills.Third.rookRadius - 1.5f;
                // The knight's path runs 7.5 m ahead: at someone on its way, not right at its feet.
                case PieceKind.Knight: return dist >= 1.5f && dist <= 6.5f && FloorAhead(way, 3f);
                // The bishop's from anywhere on the board: at someone he can get under in his time.
                case PieceKind.Bishop: return dist >= 2.5f && dist <= 11f && skills.ThirdOpen(out _);
                // The queen's chain reaches 7 m: at someone too far for the sword.
                case PieceKind.Queen: return dist >= 2.5f && dist <= SwordFightSkills.Third.queenChain - .7f;
                default: return false;
            }
        }

        /// <summary>F has someone to hit now (the target, in the skill's reach, the floor safe where it goes).</summary>
        bool WantsSkill(SwordFightSkills skills)
        {
            var p = skills.S;
            if (target == null || target.Protection > 0f || p == null) return false;
            switch (piece)
            {
                // 꼬치 베기 dashes her whole line and sails off the board where it ends: only with floor past it.
                // 2026-12-29 (개편판): the new queen's F is her eight swords - up when someone is close enough to cut her.
                case PieceKind.Queen when skills.QueenNew: return dist <= 3.5f;
                case PieceKind.Queen: return dist >= 2f && dist <= p.queenLength - 1f && FloorAhead(way, p.queenLength + 1f);
                case PieceKind.Rook: return dist >= 1.5f && dist <= Mathf.Min(6.5f, p.rookLength);
                case PieceKind.Bishop: return dist >= 2f && dist <= p.bishopRange - .5f;
                case PieceKind.Knight:
                    return dist >= Mathf.Max(2f, p.knightMinRange) && dist <= p.knightRange - .5f && LandsOn(target.Pawn.Hips.position);
                case PieceKind.Pawn: return dist >= .8f && dist <= 1.8f;
                default: return false;   // the king's guard is rolled on its own (Keys)
            }
        }

        /// <summary>The lit edge skill is worth it now (EdgeReady has said it may go).</summary>
        bool WantsEdge(SwordFightSkills skills)
        {
            switch (piece)
            {
                case PieceKind.Rook:
                {
                    // 성벽 붕괴 drops its chunk with everyone on it: only with its target on it and itself well off it.
                    if (target == null) return false;
                    var chunk = skills.EdgeChunk;
                    Vector3 t = target.Pawn.Hips.position;
                    var wide = new Rect(chunk.x - .5f, chunk.y - .5f, chunk.width + 1f, chunk.height + 1f);
                    return chunk.Contains(new Vector2(t.x, t.z)) && !wide.Contains(new Vector2(hips.x, hips.z));
                }
                // 대각선 미끄럼 is the way out of a corner: with an enemy close.
                case PieceKind.Bishop: return target != null && dist <= 2.5f;
                // 2026-12-31 (개편판): the new queen's dark reaches the whole board; at someone she is already fighting.
                case PieceKind.Queen when skills.QueenNew: return target != null && target.Protection <= 0f && dist <= 7f;
                // The king's catch, the queen's cut, the knight's flip: whenever they light up.
                default: return true;
            }
        }

        /// <summary>The ultimate has someone in reach (the light ones' numbers, SwordFightSkills.UltLight.cs; the deep ones'
        /// from the spec: their first beat).</summary>
        bool WantsUlt()
        {
            if (target == null || target.Protection > 0f) return false;
            bool deep = SwordReworkNow.Has(SwordFeature.DeepUlt);
            switch (piece)
            {
                case PieceKind.King: return dist <= 4f;   // the shout's ring, 5 m
                case PieceKind.Queen: return dist <= 7f;   // (체크메이트 일섬, R1030: a cut goes 8.75 m)
                case PieceKind.Rook: return dist <= 6f;   // the wall slides 8 m ahead (deep: the corridor's walls)
                case PieceKind.Bishop:
                    // The light beam runs the board's diagonal nearest the aim: only with the target near that line. The deep
                    // one folds space (a portal on the target).
                    return deep ? dist <= 9f : dist <= 9.5f && OffDiagonal(target.Pawn.Hips.position - hips) <= .8f;
                case PieceKind.Knight: return dist <= (deep ? 5.5f : 7.5f) && LandsOn(target.Pawn.Hips.position);
                default: return false;
            }
        }

        // ---------------------------------------------------------------- whom, and where it may walk

        /// <summary>The nearest enemy it can hurt: one in its respawn shell counts as much further, one a teammate is nearer
        /// to as a little further (two dummies seldom pile on one piece), the one it has as a little nearer (no dithering).</summary>
        SwordFightPawn Pick(SwordFightGame game)
        {
            SwordFightPawn best = null;
            float bestScore = float.MaxValue;
            foreach (var f in game.Fighters.Values)
            {
                if (!CanHit(f)) continue;
                Vector3 at = f.Pawn.Hips.position;
                float mine = Flat(at - hips).magnitude, score = mine;
                if (f.Protection > 0f) score += 8f;
                if (f == target) score -= 1.5f;
                foreach (var mate in game.Fighters.Values)
                {
                    if (mate == null || mate == Me || !mate.Alive || mate.Pawn == null || mate.Pawn.Team != Me.Pawn.Team) continue;
                    if (Flat(at - mate.Pawn.Hips.position).magnitude < mine) score += 2f;
                }
                if (score < bestScore) { bestScore = score; best = f; }
            }
            return best;
        }

        /// <summary>An enemy in the match, on the board (one going over an edge is gone already).</summary>
        bool CanHit(SwordFightPawn f)
        {
            if (f == null || f == Me || !f.Alive || f.Pawn == null || f.Pawn.Team == Me.Pawn.Team || !f.Pawn.IsFinite()) return false;
            return floor == null || floor.OnFloor(f.Pawn.Hips.position);
        }

        /// <summary>The walk kept on the board: never on to a point under EdgeKeep from an edge (the rim, a hole's side) unless
        /// its target stands between it and that edge (then not under EdgePush: it shoves the enemy over, not itself) - the
        /// part of the walk toward that edge is taken away, so it slides along it - and a step in when it stands that near
        /// an edge itself with nobody to shove. A chunk cracking under a rook's 성벽 붕괴 (the floor still has it) falls with
        /// whoever is on it: it walks off one and never on to one.</summary>
        Vector3 KeepOn(Vector3 move)
        {
            if (floor == null) return move;
            foreach (var c in floor.Collapses)
                if (c.phase == SwordFightEdgeFloor.Phase.Crack && c.rect.Contains(new Vector2(hips.x, hips.z))) return -Flat(c.outward);
            Vector3 flat = Flat(move);
            if (floor.Nearest(hips, out var here) && here.distance < EdgeKeep * .7f && !Between(here))
                flat = Vector3.ClampMagnitude(flat - here.outward * .7f, 1f);
            float speed = flat.magnitude;
            if (speed < .05f) return Vector3.zero;
            bool warnedHere = Threatened(hips);
            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 dir = flat / speed;
                Vector3 ahead = hips + dir * LookAhead;
                if (Cracking(ahead)) return Vector3.zero;
                // Never on to a square a board move warns of (off one it is on, it walks: Dodge).
                if (!warnedHere && Threatened(ahead)) return Vector3.zero;
                if (!floor.Nearest(ahead, out var e)) break;
                float inside = floor.OnFloor(ahead) ? e.distance : -e.distance;
                if (inside >= (Between(e) ? EdgePush : EdgeKeep)) break;
                float outward = Vector3.Dot(dir, e.outward);
                if (outward <= 0f) break;   // already walking away from it
                flat = (dir - e.outward * outward) * speed;
                speed = flat.magnitude;
                if (speed < .15f) return Vector3.zero;
            }
            return flat;
        }

        /// <summary>Retouch's board moves: standing on a square a move warns of (SwordFightMatch.MoveThreatens), it walks to
        /// the middle of the nearest neighbour no move threatens and the floor still has - a moment after it first stands
        /// warned, and only DodgeChance of the times. True with the way off in <paramref name="off"/>.</summary>
        bool Dodge(out Vector3 off)
        {
            off = Vector3.zero;
            int here = board != null ? board.CellAt(hips) : -1;
            if (here < 0 || !board.MoveThreatens(here)) { threatCell = -1; return false; }
            if (threatCell < 0)
            {
                // Newly warned: roll once whether it dodges (a warned square it crosses on the way keeps the roll).
                dodgeRoll = Chance(DodgeChance);
                dodgeIn = Range(DodgeMin, DodgeMax);
            }
            threatCell = here;
            if (!dodgeRoll || dodgeIn > 0f) return false;
            int x = SwordBoard.X(here), y = SwordBoard.Y(here);
            float best = float.MaxValue;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int c = SwordBoard.Cell(x + dx, y + dy);
                    if (c < 0 || c == here || board.MoveThreatens(c)) continue;
                    Vector3 centre = board.CellCentre(c);
                    if (floor != null && !floor.OnFloor(centre)) continue;
                    Vector3 to = Flat(centre - hips);
                    float score = to.magnitude - .3f * Vector3.Dot(to.normalized, way);   // its target's side a little first
                    if (score < best) { best = score; off = to; }
                }
            if (best == float.MaxValue || off.sqrMagnitude < .0001f) return false;
            off.Normalize();
            return true;
        }

        bool grooveOn, grooveRoll;
        float grooveAt;

        /// <summary>An enemy queen's 체크메이트 일섬 (R1030) has drawn its groove under it: a step to the nearer side, a moment after it
        /// is drawn and only DodgeChance of the times. She cuts 0.3 s after it, so it is often caught all the same.</summary>
        bool OffGroove(SwordFightGame game, out Vector3 off)
        {
            off = Vector3.zero;
            foreach (var f in game.Fighters.Values)
            {
                if (!CanHit(f) || f.Pawn.ActiveSkill != PawnRushSkillIds.CheckmateCut || f.Pawn.CmStageNow != RagdollPawn.CmWarn) continue;
                var s = f.Pawn.PawnRushSkills;
                Vector3 line = Flat(f.Pawn.PlanDir), d = Flat(hips - f.Pawn.Hips.position);
                if (s == null || line.sqrMagnitude < .01f) continue;
                line.Normalize();
                Vector3 side = new Vector3(line.z, 0f, -line.x);
                float along = Vector3.Dot(d, line), across = Vector3.Dot(d, side);
                if (along < -.4f || along > s.cmLength + .5f || Mathf.Abs(across) > s.cmHalf + .4f) continue;
                if (!grooveOn) { grooveOn = true; grooveRoll = Chance(DodgeChance); grooveAt = Time.time + Range(.05f, .2f); }
                if (!grooveRoll || Time.time < grooveAt) return false;
                off = across >= 0f ? side : -side;
                return true;
            }
            grooveOn = false;
            return false;
        }

        /// <summary>A board move warns of or strikes the square under this point.</summary>
        bool Threatened(Vector3 p) => board != null && board.MoveThreatens(board.CellAt(p));

        /// <summary>The point is on a chunk that is cracking (about to fall, SwordFightEdgeFloor.Phase.Crack).</summary>
        bool Cracking(Vector3 p)
        {
            foreach (var c in floor.Collapses)
                if (c.phase == SwordFightEdgeFloor.Phase.Crack && c.rect.Contains(new Vector2(p.x, p.z))) return true;
            return false;
        }

        /// <summary>Its target stands close by between it and this edge (nearer the void, still about on the board).</summary>
        bool Between(EdgeHit e)
        {
            if (target == null || target.Pawn == null) return false;
            Vector3 t = target.Pawn.Hips.position;
            if (Flat(t - hips).sqrMagnitude > 2.5f * 2.5f) return false;
            float mine = Vector3.Dot(Flat(e.point - hips), e.outward), theirs = Vector3.Dot(Flat(e.point - t), e.outward);
            return theirs < mine - .2f && theirs > -.6f;
        }

        /// <summary>The floor goes on along this way from the hips for this long (no hole, no edge).</summary>
        bool FloorAhead(Vector3 dir, float length)
        {
            if (floor == null) return true;
            for (float s = .5f; s <= length; s += .5f)
                if (!floor.OnFloor(hips + dir * s)) return false;
            return true;
        }

        /// <summary>A landing there is on the board and not at its edge.</summary>
        bool LandsOn(Vector3 p) => floor == null || (floor.OnFloor(p) && (!floor.Nearest(p, out var e) || e.distance >= 1f));

        Vector3 Middle()
        {
            if (floor == null) return Vector3.zero;
            Vector2 c = floor.Area.center;
            return new Vector3(c.x, 0f, c.y);
        }

        /// <summary>How far a flat offset lies off the board's diagonal nearest it (the floor is square to x/z).</summary>
        static float OffDiagonal(Vector3 d)
        {
            float x = d.x >= 0f ? 1f : -1f, z = d.z >= 0f ? 1f : -1f;
            return Mathf.Abs(d.x * z - d.z * x) * .70710678f;
        }

        // ---------------------------------------------------------------- its clocks

        /// <summary>Acting again (in play, alive): it takes a moment before it starts.</summary>
        void Wake()
        {
            awake = true;
            lookIn = 0f;
            cutIn = Range(.8f, 1.4f);
            skillIn = Range(2f, 4f);
            thirdIn = Range(3f, 6f);
            pauseIn = Range(4f, 8f);
        }

        /// <summary>Not acting (out, locked, not in play): nothing held, nothing half done.</summary>
        void Sleep()
        {
            awake = false;
            edgeSeen = ultSeen = foeWasCutting = inReach = false;
            aimTries = agains = 0;
            pauseLeft = stepLeft = 0f;
            threatCell = -1;
        }

        void Tick(float dt)
        {
            lookIn -= dt; cutIn -= dt; skillIn -= dt; edgeIn -= dt; ultIn -= dt; againIn -= dt;
            pauseIn -= dt; pauseLeft -= dt; wobbleIn -= dt; aimIn -= dt; bishopIn -= dt; stepLeft -= dt; dodgeIn -= dt;
            thirdIn -= dt;
        }

        // ---------------------------------------------------------------- small helpers

        static PawnInput Still(SwordFightPawn me, bool classic) => new PawnInput { ability2 = classic, aim = Flat(me.Pawn.Facing) };

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        bool Chance(float p) => rng.NextDouble() < p;
    }
}
