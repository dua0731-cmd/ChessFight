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
            // R1030 ② 다듬기 2: the queen's flight zone is this board (her flight on the host reads it; the aim on every PC).
            if (on && rushParams != null && floor != null && floor.Found)
            {
                RushZone(rushParams, floor.Area, floor.Top, Cell);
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
                    // R1028 ② 다듬기 8 (사용자 "응, 고쳐줘", 12-08): the rule (PROTOTYPE_SPEC §부활: 1.25 s protection, sword and
                    // skills ignored) for the ultimates too - no piece under its respawn protection is a target of any (UltFoe,
                    // DriveFoe: RagdollPawn.SkillUntargetable). The host's pick, from the match state.
                    // R1049 (D10 "붙잡힌 기물의 주인은 하나다"): nor one a skill has seized - RushUntouchable.
                    RagdollPawn.SkillUntouchable = RushUntouchable;
                }
                else
                {
                    RagdollPawn.SkillFx -= OnRushFx;
                    RagdollPawn.TeamComeback = null;
                    RagdollPawn.SkillUntouchable = null;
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
                rushFx.SwordLook = true;   // R1028: the pieces done so far drawn as their F and E (PawnRushSkillFx.SwordLook.cs)
                rushFx.SwordHud = true;    // R1039: the match draws the ultimates' HUD in its own glass (SwordFightMatch.ReworkHud.cs)
                rushFx.ShieldedOverride = RushShielded;   // R1028 ② 다듬기 8: the protected kept plain under the night
                rushFx.effects = want;
                // The marks' squares are the board's (its a1 corner half a square off a multiple of the square).
                PawnRushSkillFx.GridShift = new Vector2(Cell * 0.5f, Cell * 0.5f);
            }
            else DropRushPictures();
        }

        /// <summary>The board the ultimates play on (every frame: the match, and the skill bed): its rect and height, and the
        /// rook statues' squares (R1038 ② 다듬기 3, 사용자: "다른 기물들 궁극기도 여기 위에는 하지 않게 해"), on whose
        /// statues no ultimate comes down (RagdollPawn.QdAtStatue; the board centred on its rect, as SwordBoard.Centre has it).</summary>
        internal static void RushZone(PawnRushSkillParams p, Rect area, float top, float cell, bool statues = true)
        {
            p.qdZone = area;
            p.qdZoneY = top;
            if (!statues) { p.qdKeepOff = null; return; }
            int n = SwordBoard.Obstacles.Length;
            if (p.qdKeepOff == null || p.qdKeepOff.Length != n) p.qdKeepOff = new Rect[n];
            for (int i = 0; i < n; i++)
            {
                SwordBoard.Centre(SwordBoard.Obstacles[i], cell, out double cx, out double cz);
                p.qdKeepOff[i] = new Rect(area.center.x + (float)cx - cell * 0.5f, area.center.y + (float)cz - cell * 0.5f, cell, cell);
            }
        }

        RagdollPawn LocalPawn() => game != null && game.Local != null ? game.Local.Pawn : null;

        /// <summary>R1028 ② 다듬기 8: a piece under its respawn protection now (its bubble on: every PC from the match state).</summary>
        bool RushShielded(RagdollPawn p)
        {
            if (game == null || p == null) return false;
            foreach (var f in game.Fighters.Values)
                if (f != null && f.Pawn == p) return f.Alive && f.Protection > 0f;
            return false;
        }

        /// <summary>R1049 (Sword Fight's skill priority, D10): what no ultimate takes - a piece under its respawn protection
        /// (RushShielded: every PC) or, where the fight is judged, one that is seized: the queen's edge cut has gone
        /// through it, or another bishop's chains hold it (SwordFightSkills.SeizedPawn). The night's picture of the
        /// protected (rushFx.ShieldedOverride) stays the protection's alone.</summary>
        bool RushUntouchable(RagdollPawn p) => RushShielded(p) || SwordFightSkills.SeizedPawn(p);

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
                RagdollPawn.SkillUntouchable = null;
                rushHooked = false;
            }
            PawnRushSkillFx.GridShift = Vector2.zero;
        }

        /// <summary>The host: an ultimate's blow on an enemy is the caster's credit if that piece falls. So is the king shoving
        /// one aside as he walks (2027-01-01, the user: "틀린 것 다 고쳐줘" - those went down as falls of their own).</summary>
        void OnRushFx(SkillFxEvent e)
        {
            HitScreenRush(e);   // R1107: every PC - an ultimate's blow on this PC's own piece (SwordFightMatch.HitScreen.cs)
            if (!Authority || e.by == null || e.target == null) return;
            bool shove = e.kind == SkillFxKind.PawnHit && e.by.Piece == PieceKind.King && e.by.DriveUltRunning;   // KwShoveAhead
            if (e.kind != SkillFxKind.UltStrike && !shove) return;
            var by = e.by.GetComponent<SwordFightPawn>();
            var victim = e.target.GetComponent<SwordFightPawn>();
            if (by == null || victim == null || by == victim || by.Pawn.Team == victim.Pawn.Team) return;
            rules.Hit(by.Id, victim.Id, SwordCause.Ultimate, (byte)by.Pawn.Piece);
        }

        /// <summary>Pawn Rush's numbers for a board of <paramref name="c"/> m squares: the driven ultimates made to fit an
        /// 8 x 8 board (Pawn Rush's are for a 300 m course) and a little shorter; each piece's Q its own one; no gauge, no
        /// cooldown to speak of (the item is what Sword Fight waits for), no kept keys or hit stops on the bodies; a throw
        /// with no floor at its end goes over the edge (ultOffEdge). First guesses, for JY to tune.</summary>
        internal static PawnRushSkillParams RushParams(float c)
        {
            var p = new PawnRushSkillParams
            {
                testCooldown = 0f, realGauge = false, ultGauge = 0.5f, getUpGuard = 0f, feel = false, ultOffEdge = true,
                // R1049 (Docs/Skills/SWORD_FIGHT_SKILL_PRIORITY_v0.1.md §4-2 · D2 · D4 · U4; Sword Fight's alone, as ultOffEdge -
                // the match and the skill bed both build their numbers here): an ultimate does nothing to a piece driving its
                // own, takes one that is knocked down too, and a hard bump with a body does not floor a piece driving one.
                ultSparesUlts = true, ultHitsDowned = true, ultNoBump = true,
                famSquare = c,
                // 2027-01-01 (the user: "궁극기 밸런스도 맞춰줘 … 아무리 궁극기여도 다 죽이면 안돼"): one ultimate sends at most half of
                // the other team off the board (RagdollPawn.UltLimit.cs); measured by Tools/Run-SwordUltBalance.ps1.
                ultOutShare = 0.5f,
                // 나이트메어: leaps of 3.5-6.5 squares, a stomp of about a square.
                nmSeconds = 8f, nmRange0 = 3.5f * c, nmRange1 = 5f * c, nmRange2 = 6.5f * c, nmSnap = c, nmSky = 4f,
                nmHigh = 3.5f, nmSteer = 4f, nmSteerMax = 2f * c, nmStomp = 0.9f * c, nmSquash = 1.2f, nmBounce = 5.8f * c,
                // R1038 ② 다듬기 2 (사용자 12-09 "밟는 순간 바로 날려야 해": nmSquash no longer used here - thrown the moment
                // it is stomped - 2.5 squares then, 5.8 since 2027-01-01, R1038 (the user: "나이트도 약간만 더 올려"): it took the fewest off the board of the five; "온라인에서는 움직이면서 궁극기를 써야하니까 맞추기가 상당히 어려울 거 같아"): the look
                // fastens on an enemy within 8° of it too, a fastened leap holds on (the move keys do not take it off), follows
                // its enemy until 0.25 s before it comes down (was 0.5 s) led along its run (up to 1.25 squares), and the one
                // fastened on gets out only 0.35 squares past the stomp's reach.
                nmLock = 0.25f, nmAssist = 8f, nmLead = 1.25f * c, nmCatch = 0.35f * c, nmHoldOn = true,
                // 롱 다이애거널: a beam across the board; whoever it threads is pushed on along it (Pawn Rush pulls them in).
                gdSeconds = 8f, gdShots = 3, gdLength = 40f, gdPull = -3f * c, gdKnock = 1.2f,
                // 룩앤롤: a column about a square across, rolling 2.5-5 squares a second.
                rrSeconds = 7f, rrRadius = 0.45f * c, rrLength = 1.3f * c, rrSpeed0 = 2.5f * c, rrSpeed1 = 5f * c,
                rrSpeedMin = 1.75f * c, rrTurnSlow = 200f, rrTurnFast = 120f, rrJumpUp = 7f, rrThrow = 2.8f * c,   // (R1029 ⑨, the user 2027-01-01 "룩 조금 올려주고": 2.4 → 2.8 squares)
                rrKnock = 1.3f,
                rrStrike = 3, rrLift = 0f,
                // 여왕 강림: flying 2.1 squares up, diving within 6 squares, a blast of 1.4 squares (the sacrifice 2.5).
                // (R1030 ② 다듬기 8, 사용자 12-09 "나는 높이를 약간만 낮춰줘": 2.5 → 2.1 squares.)
                qdSeconds = 8f, qdDives = 3, qdHigh = 2.1f * c, qdSpeed = 4f * c, qdReach = 6f * c, qdRadius = 1.4f * c,
                qdSacRadius = 2.5f * c, qdThrow = 3f * c, qdKnock = 1.4f,
                // R1030 ② (사용자: "궁극기 날 때 조작이 ai 같은 특유의 느낌"): her flight with weight - full speed in about half a
                // second (Pawn Rush's 60 m/s² was there in a blink), a glide of about a second to a stop, leaning into her way,
                // a slow hover sway, and the rise kicking a little past her height before it settles.
                // 다듬기 2 (사용자: "조작을 약간 더 무겁게", "찍을 때 바닥에 떨어져야", "판 주위로 돌 수 있게 구역을 세팅"): heavier
                // (about 0.7 s to full speed, a glide of about 1.1 s), down on the floor 0.45 s after each dive, and her zone
                // the board and 1.5 squares round it, corners rounded by 2 squares (qdZone · qdZoneY set every frame, StepRush).
                qdAccel = 6f * c, qdBrake = 3.5f * c, qdLean = 16f, qdBob = 0.12f * c, qdRiseKick = 0.12f,
                qdLandHold = 0.45f, qdZoneMargin = 1.5f * c, qdZoneRound = 2f * c,
                // 킹 워크: a wave reaching 4 squares. The procession is on since 2027-01-01 (R1028 ⑰, the user: "어 켜 주고"): a
                // teammate who steps on the carpet (as wide as it is drawn) is brought up behind him, 0.9 squares apart; two of
                // them and he is as big and as fast as he gets. A rider hops off with jump, and a blow breaks it out.
                kwSeconds = 9f, kwWaves = 3, kwSpeed = 1.4f, kwSpeedBig = 1.6f, kwCarpet = 3f * c, kwHalfWidth = 1f,
                kwGap = 0.9f * c, kwPullSpeed = 6f * c, kwMajority = 2, kwFreeRide = true,
                kwWaveReach = 4f * c, kwThrow = 2.8f * c, kwKnock = 1.3f,
                kwLimpTop = 1.3f, kwShoveJolt = 2.5f,   // R1028 ② 다듬기 7: thrown and shoved as bodies are (same distance, time, down time)
                // R1033 성검 소환 (the previz's beats; about 11 s since ② 다듬기 5): up about a square over 1 s, the chains
                // 0.45 s, reeled in to the four middle squares over 2.6 s (사용자 12-09 "천천히 끌어 당기는": was 1 s), the
                // sword coming down over 3.2 s (its last 0.22 s the plunge), thrown out along the diagonals 1.5 squares past
                // the board's edge, down again 3 s after the blow (사용자 "궁극기 시간을 늘려도 돼": was 0.9 s - the sword
                // crumbles to dust meanwhile, PawnRushSkillFx.HolyDescent.cs).
                hdRise = 1.25f, hdLift = 1.05f * c, hdChain = 0.45f, hdCatchLift = 0.5f, hdDrag = 2.6f, hdDragArc = 0.25f * c, hdHoldUp = 0.15f,
                hdDescend = 3.2f, hdPlunge = 0.22f, hdAfter = 3f, hdDown = 0.6f,
                hdThrowTime = 0.8f, hdThrowTop = 1.1f * c, hdPast = 1.5f * c, hdKnock = 1.3f,
                // R1033 ⑧ (2027-01-01, "비숍은 너무 사기야 다 죽이잖아"): the holes before the chains, and where those the blow keeps
                // on the board come down (short of the rook statues on the same diagonals).
                hdHole = 1f, hdHoleR = 0.75f * c, hdHoleLead = 0.8f, hdHoleFar = 1.6f * c, hdShort = 2.1f * c,   // (R1033 ⑨, the user 2027-01-01 "비숍 피할 때 조금 더 올려줘": the holes 0.6 → 0.75 squares)
                // 체크메이트 일섬 (R1030, 2027-01-01; Docs/Skills/SWORD_FIGHT_QUEEN_CHECKMATE_v0.1.md): three cuts, each a square wide.
                // (Measured to the user's "퀸은 목표 1.8": 48 casts at four, 1.81 fell a cast; at the table's first 2 squares and
                // 1.5 / 2.25 / 3 squares thrown 0.4 did.)
                // (cmAim: the three aims' time together. Only the left click cuts, the user 2027-01-01.)
                cmStart = 0.9f, cmCuts = 3, cmAim = 9f, cmWarn = 0.3f, cmDash = 0.15f, cmLength = 3.5f * c, cmHalf = 0.5f * c,
                cmStagger = 0.25f, cmStill = 0.4f, cmThrow1 = 3.5f * c, cmThrow2 = 4.5f * c, cmThrow3 = 5.5f * c, cmKnock = 1.4f,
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
