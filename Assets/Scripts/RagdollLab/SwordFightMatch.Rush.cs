using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-06 (RushUlt; SwordFightSkills.UltRush.cs): the Pawn Rush half of the stand-in ultimates, on every PC.
    /// <list type="bullet">
    /// <item>While anyone holds an item or plays one (and 3 s after), every fighter's pawn carries Pawn Rush numbers sized
    /// to the board: only its Q slot holds a skill, its piece's driven ultimate (the victims need the numbers too: Pawn Rush
    /// carries a thrown piece in its own step). The rest of the time no pawn has them, so nothing of Pawn Rush's passive
    /// play (the knight's head stomp) changes the match.</item>
    /// <item>This PC draws them as Pawn Rush does (PawnRushSkillFx, PawnRushSkillSfx): the night, the aura, the banner,
    /// the marks - as an online game's even offline (a hit stop holds only the pictures; the game's time is never
    /// touched), and only while it is needed (its bloom is off the rest of the time).</item>
    /// <item>The host credits a fall after an ultimate's blow to its caster (SwordCause.Ultimate).</item>
    /// </list>
    /// Nothing without the switch. Nobody has seen it in Unity yet.
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        PawnRushSkillParams rushParams;
        float rushCell, rushKeepUntil = -1f;
        bool rushHooked;
        PawnRushSkillFx rushFx;
        PawnRushSkillSfx rushSfx;

        /// <summary>How long the numbers and the pictures stay after the last item or ultimate (s): a piece thrown at the
        /// very end is still carried, the night still fades.</summary>
        const float RushKeep = 3f;

        bool RushOn => settings.Rework && settings.Has(SwordFeature.RushUlt) && settings.Has(SwordFeature.Ultimate);

        /// <summary>Every frame (Update): the pawns' numbers, this PC's pictures, the host's credit.</summary>
        void StepRush()
        {
            bool on = RushOn && Cell > 0f && game != null;
            if (on && (rushParams == null || !Mathf.Approximately(rushCell, Cell)))
            {
                rushParams = RushParams(Cell);
                rushCell = Cell;
            }
            if (on && RushNeeded()) rushKeepUntil = Time.time + RushKeep;
            bool want = on && Time.time < rushKeepUntil;
            if (game != null)
                foreach (var f in game.Fighters.Values)
                {
                    if (f == null || f.Pawn == null) continue;
                    var p = want ? rushParams : null;
                    if (f.Pawn.PawnRushSkills == p) continue;
                    if (p == null && f.Pawn.SkillRunning) f.Pawn.ResetSkill();
                    f.Pawn.PawnRushSkills = p;
                }
            if (on != rushHooked)
            {
                rushHooked = on;
                if (on)
                {
                    RagdollPawn.SkillFx += OnRushFx;
                    // Every piece's ultimate as big as Pawn Rush's even match makes it (no race here to be behind in).
                    RagdollPawn.TeamComeback = _ => 1f;
                    RagdollPawn.ResetTeamGauges();
                }
                else
                {
                    RagdollPawn.SkillFx -= OnRushFx;
                    RagdollPawn.TeamComeback = null;
                }
            }
            if (on)
            {
                if (rushFx == null)
                {
                    rushFx = gameObject.AddComponent<PawnRushSkillFx>();
                    rushSfx = gameObject.AddComponent<PawnRushSkillSfx>();
                }
                rushFx.ParamsOverride = rushParams;
                rushFx.ViewerOverride = LocalPawn;
                rushFx.OnlineOverride = true;
                rushFx.effects = want;
                // The marks' squares are the board's (its a1 corner half a square off a multiple of the square).
                PawnRushSkillFx.GridShift = new Vector2(Cell * 0.5f, Cell * 0.5f);
            }
            else DropRushPictures();
        }

        RagdollPawn LocalPawn() => game != null && game.Local != null ? game.Local.Pawn : null;

        /// <summary>Someone holds an item, or one is being played (every PC: a client's from the text).</summary>
        bool RushNeeded()
        {
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || f.Skills == null) continue;
                if (f.Skills.UltActive || (f.Skills.HasUlt && f.Skills.UltGauge >= SwordFightSkills.UltFull)) return true;
                if (f.Pawn != null && f.Pawn.PawnRushSkills != null && f.Pawn.SkillRunning) return true;
            }
            return false;
        }

        void DropRushPictures()
        {
            if (rushFx != null) Destroy(rushFx);   // (its OnDestroy gives the lights back)
            if (rushSfx != null) Destroy(rushSfx);
            rushFx = null;
            rushSfx = null;
            PawnRushSkillFx.GridShift = Vector2.zero;
        }

        /// <summary>The match is going (OnDestroy): no pawn keeps the numbers, no hook stays.</summary>
        void DropRush()
        {
            if (game != null)
                foreach (var f in game.Fighters.Values)
                    if (f != null && f.Pawn != null && f.Pawn.PawnRushSkills != null)
                    {
                        if (f.Pawn.SkillRunning) f.Pawn.ResetSkill();
                        f.Pawn.PawnRushSkills = null;
                    }
            if (rushHooked)
            {
                RagdollPawn.SkillFx -= OnRushFx;
                RagdollPawn.TeamComeback = null;
                rushHooked = false;
            }
            PawnRushSkillFx.GridShift = Vector2.zero;
        }

        /// <summary>The host: an ultimate's blow on an enemy is the caster's credit if that piece falls.</summary>
        void OnRushFx(SkillFxEvent e)
        {
            if (!Authority || e.kind != SkillFxKind.UltStrike || e.by == null || e.target == null) return;
            var by = e.by.GetComponent<SwordFightPawn>();
            var victim = e.target.GetComponent<SwordFightPawn>();
            if (by == null || victim == null || by == victim || by.Pawn.Team == victim.Pawn.Team) return;
            rules.Hit(by.Id, victim.Id, SwordCause.Ultimate, (byte)by.Pawn.Piece);
        }

        /// <summary>Pawn Rush's numbers for a board of <paramref name="c"/> m squares: the driven ultimates made to fit an
        /// 8 x 8 board (Pawn Rush's are for a 300 m course) and a little shorter; each piece's Q its own one; no gauge, no
        /// cooldown to speak of (the item is what Sword Fight waits for), no kept keys or hit stops on the bodies; a throw
        /// with no floor at its end goes over the edge (ultOffEdge). First guesses, for JY to tune.</summary>
        static PawnRushSkillParams RushParams(float c)
        {
            var p = new PawnRushSkillParams
            {
                testCooldown = 0f, realGauge = false, ultGauge = 0.5f, getUpGuard = 0f, feel = false, ultOffEdge = true,
                famSquare = c,
                // 나이트메어: leaps of 3.5-6.5 squares, a stomp of about a square.
                nmSeconds = 8f, nmRange0 = 3.5f * c, nmRange1 = 5f * c, nmRange2 = 6.5f * c, nmSnap = c, nmSky = 4f,
                nmHigh = 3.5f, nmSteer = 4f, nmSteerMax = 2f * c, nmStomp = 0.9f * c, nmSquash = 1.2f, nmBounce = 2.5f * c,
                // 롱 다이애거널: a beam across the board; whoever it threads is pushed on along it (Pawn Rush pulls them in).
                gdSeconds = 8f, gdShots = 3, gdLength = 40f, gdPull = -3f * c, gdKnock = 1.2f,
                // 룩앤롤: a column about a square across, rolling 2.5-5 squares a second.
                rrSeconds = 7f, rrRadius = 0.45f * c, rrLength = 1.3f * c, rrSpeed0 = 2.5f * c, rrSpeed1 = 5f * c,
                rrSpeedMin = 1.75f * c, rrTurnSlow = 200f, rrTurnFast = 120f, rrJumpUp = 7f, rrThrow = 3.5f * c, rrKnock = 1.3f,
                rrStrike = 3, rrLift = 0f,
                // 여왕 강림: flying 2.5 squares up, diving within 6 squares, a blast of 1.4 squares (the sacrifice 2.5).
                qdSeconds = 8f, qdDives = 3, qdHigh = 2.5f * c, qdSpeed = 4f * c, qdReach = 6f * c, qdRadius = 1.4f * c,
                qdSacRadius = 2.5f * c, qdThrow = 3.5f * c, qdKnock = 1.4f,
                // 킹 워크: a wave reaching 4 squares; no procession (nobody joins his carpet).
                kwSeconds = 9f, kwWaves = 3, kwSpeed = 1.4f, kwSpeedBig = 1.6f, kwCarpet = 3f * c, kwHalfWidth = -1f,
                kwWaveReach = 4f * c, kwThrow = 3f * c, kwKnock = 1.3f,
            };
            var lo = new PawnRushLoadout { system = PawnRushLoadout.One, ultOn = true, supportOn = false, gaugeCheat = false };
            foreach (var piece in new[] { PieceKind.Knight, PieceKind.Bishop, PieceKind.Rook, PieceKind.Queen, PieceKind.King })
                lo.Set(PawnRushLoadout.Row(piece), PawnRushLoadout.UltSlot, SwordFightSkills.RushUltOf(piece));
            p.loadout = lo;
            return p;
        }

        // ---------------------------------------------------------------- for the bots (the host's)

        /// <summary>The box or item nearest <paramref name="from"/> (the host's), its middle and whether it is an item.</summary>
        public bool NearestBox(Vector3 from, out Vector3 at, out bool item)
        {
            at = Vector3.zero;
            item = false;
            float best = float.MaxValue;
            if (!BoxesOn) return false;
            foreach (var b in boxes)
            {
                Vector3 c = BoxCentre(b.Cell);
                float d = (c - from).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                at = c;
                item = b.Item;
            }
            return best < float.MaxValue;
        }
    }
}
