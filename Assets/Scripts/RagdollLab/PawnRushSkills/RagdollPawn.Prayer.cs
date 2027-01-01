using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the bishop's prayer (dy 2026-12-30). The key held for a second he lays out his mat, candles and book; from then on he
    /// prays by himself ("F키를 처음에 한 1초 정도 꾹 누르는 동안에는 뭐 돗자리를 깔던지 … 그 다음에는 이제 자동으로 차징이 되는 건데 캔슬 없는 한 계속되고"): five
    /// seconds the first step, fifteen the second, twenty-five the third (PawnRushPrayer.StepAt), heard by everyone in the match. The
    /// key again ends it, the third step ends it by itself; then he picks one result of the steps he reached (or one is drawn:
    /// PawnRushLoadout.prayWay), and the same key uses it. Knocked, pushed or held meanwhile, all he gathered is gone. What each
    /// result does: RagdollPawn.PrayerGifts.cs; the looks: PawnRushSkillFx.Prayer.cs; the view from the sky: PrayerSky.cs. The
    /// host's, as every skill's judgement.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>What a <see cref="SkillFxKind.Prayer"/> moment tells (its count); size: the step or the result.</summary>
        public const int PrayStart = 1, PrayStep = 2, PrayLost = 3, PrayDraw = 4, PrayGone = 5, PrayMiss = 6, PrayCast = 7,
            PrayHit = 8, PrayBonk = 9, PrayBreak = 10, PrayNothing = 11, PraySwing = 12, PrayKneel = 13, PrayHeard = 14;

        /// <summary>The prayer's small number (PlanNote) while he still lays his mat out; else the step.</summary>
        public const byte PrayLay = 9;

        int prayGift, prayGiftSlot;
        int prayEarned;            // the step he has prayed up to and may still pick a result of (0: none)
        float prayGiftLeft;
        float prayGathered;        // the seconds of a prayer that has not ended yet (0: none)
        float prayStill;           // how long he has been off the floor in it
        bool prayStrike;           // a click while a thing in his hands takes it (the pole, the reliquary)
        RagdollPawn prayFirst;     // the first of the two a fate pin is to join
        PrayerThing prayThing;     // what his skill under way has made (a bell he steers, a box he carries)

        /// <summary>What he has drawn and not used yet (0: nothing), its slot and how long he may keep it.</summary>
        public int PrayerGift => prayGift;
        public int PrayerGiftSlot => prayGiftSlot;
        public float PrayerGiftLeft => Mathf.Max(0f, prayGiftLeft);
        /// <summary>The step he has prayed up to and may pick a result of (0: none), until he has picked.</summary>
        public int PrayerEarned => prayEarned;
        /// <summary>What he has to use or to pick (the number of the one, or the step of the other), 0 for nothing.</summary>
        public int PrayerHeld => prayGift != 0 ? prayGift : prayEarned;
        /// <summary>He is laying out his mat (the key held), how long.</summary>
        public bool PrayerLaying => planPhase == PlanPhase.Windup && activeSkill == PawnRushSkillIds.Prayer && planNote == PrayLay;
        /// <summary>He is on his knees now, how long, and the step he has reached.</summary>
        public bool Praying => planPhase == PlanPhase.Windup && activeSkill == PawnRushSkillIds.Prayer && planNote != PrayLay;
        /// <summary>His prayer has been heard: he rises in the light.</summary>
        public bool PrayerRising => planPhase == PlanPhase.Recovery && activeSkill == PawnRushSkillIds.Prayer;
        public float PrayedFor => Praying ? planTime : 0f;
        /// <summary>Where he is in the prayer's act (PrayerAct's clock).</summary>
        public float PrayerActAt
        {
            get
            {
                var n = PawnRushSkills != null ? PawnRushSkills.pray : null;
                return n == null || !Praying ? 0f : PrayerAct.At(planTime, n.one, n.two, n.three);
            }
        }
        public int PrayedStep => Praying || PrayerRising ? planNote : 0;
        /// <summary>The result he is using now (0: none).</summary>
        public int PrayerInUse => planPhase != PlanPhase.None && PawnRushPrayer.IsGift(activeSkill) ? activeSkill : 0;

        /// <summary>Another PC's: what the host says he holds.</summary>
        public void SetPrayerGift(int id, int slot, float left)
        {
            // (A step - 1..3 - where a result's number would be: he has still to pick.)
            prayEarned = id > 0 && id <= PawnRushPrayer.Steps ? id : 0;
            prayGift = PawnRushPrayer.IsGift(id) ? id : 0;
            prayGiftSlot = slot;
            prayGiftLeft = left;
        }

        /// <summary>He may pick this result now (his own screen asks too: PawnRushSkillWindow.Pick.cs).</summary>
        public bool MayPick(int id)
        {
            var lo = Loadout;
            return lo != null && !lo.prayDraw && PawnRushPrayer.IsGift(id) && (lo.prayFree || PawnRushPrayer.StepOf(id) <= prayEarned);
        }

        /// <summary>The prototype's way (PawnRushLoadout.prayWay): the result this player picked, in his hands at once and as long as
        /// he likes. Where the skills run.</summary>
        public bool PickPrayer(int id)
        {
            if (!MayPick(id) || PrayerInUse != 0 || Praying || PrayerLaying) return false;
            for (int k = 0; k < PawnRushLoadout.MaxNormal; k++)
            {
                if (BaseOfSlot(k) != PawnRushSkillIds.Prayer) continue;
                SetPrayerGift(id, k, 0f);   // (and nothing more to pick)
                SkillDetail = $"기도: {PawnRushSkillBook.Name(id)} 고름";
                PrayFx(PrayDraw, null, bodies[(int)BodyId.Head].position, facing, id);
                return true;
            }
            return false;
        }

        void PrayFx(int moment, RagdollPawn target, Vector3 at, Vector3 dir, float size = 0f, Vector3 normal = default) =>
            Fx(SkillFxKind.Prayer, target, at, dir, moment, size, normal);

        // ---------------------------------------------------------------- who is where in the race

        /// <summary>How far along the race a piece is (m): the course's own word, else as the skills count it.</summary>
        static float RaceOf(RagdollPawn p) =>
            CourseSkills.RaceMetres != null ? CourseSkills.RaceMetres(p.FeetPoint, (int)p.Team) : Progress(p);

        /// <summary>The way the race goes at a place, for a team (flat).</summary>
        static Vector3 RaceWay(Vector3 at, RagdollPawn p)
        {
            Vector3 way = CourseSkills.RaceWay != null ? CourseSkills.RaceWay(at, (int)p.Team) : Vector3.zero;
            way.y = 0f;
            return way.sqrMagnitude > 1e-4f ? way.normalized : RunWay(p);
        }

        /// <summary>The foremost enemy a skill can take now.</summary>
        RagdollPawn FirstFoe()
        {
            RagdollPawn best = null;
            float far = float.NegativeInfinity;
            foreach (var e in All)
            {
                if (!PrayerFoe(e)) continue;
                float p = RaceOf(e);
                if (p <= far) continue;
                best = e;
                far = p;
            }
            return best;
        }

        /// <summary>One a prayer's result can take: an enemy in the race, standing or down (not one just respawned, finished or in
        /// the water).</summary>
        bool PrayerFoe(RagdollPawn e) =>
            e != null && e != this && e.bodies != null && IsEnemyOf(e) && !e.SkillUntargetable && !e.Floating && !UltSpared(e);

        // ---------------------------------------------------------------- the prayer

        bool PrayKeyDown(int slot) => slot == 0 ? input.skillHeld : slot == 1 ? input.abilityHeld : slot == 2 && input.ability3Held;

        void UpdatePrayer(PawnRushSkillParams s, bool press, float dt)
        {
            var n = s.pray;
            if (planPhase == PlanPhase.None)
            {
                if (!press || !CanStartSkill()) return;
                // (He picks at once, or has still to pick from the last one: PawnRushSkillWindow.Pick.cs on his own PC.)
                if (Loadout != null && Loadout.prayFree || prayEarned != 0) return;
                SkillUses++;
                planPhase = PlanPhase.Windup;
                planTime = 0f;
                planNote = PrayLay;
                planTarget = null;
                planDir = FlatDir(facing);
                planPoint = FeetPoint;
                prayGathered = 0.001f;
                prayStill = 0f;
                SkillDetail = "기도: 돗자리를 까는 중";
                PrayFx(PrayStart, null, FeetPoint, planDir);
                return;
            }
            planTime += dt;
            if (planPhase == PlanPhase.Recovery)
            {
                if (planTime >= (planNote >= 3 ? n.riseThree : n.rise)) EndPlanSkill();
                return;
            }
            prayGathered = Mathf.Max(0.001f, planTime);
            prayStill = OnFloor ? 0f : prayStill + dt;
            bool crawling = Loadout != null && Loadout.prayCrawl;
            float pushed = (Flat(bodies[0].linearVelocity) - carryVel).magnitude;
            if (Staggered || BeingHeld || HoldBreaks4 || CcBlocksStart4 || prayStill > 0.5f || pushed > (crawling ? 4f : 2.6f))
            {
                LosePrayer();
                return;
            }
            if (planNote == PrayLay)
            {
                if (!PrayKeyDown(cdSlot))
                {
                    // Let go before all is laid out: rolled up again, nothing lost.
                    prayGathered = 0f;
                    EndPlanSkill();
                    SkillDetail = "기도: 돗자리를 다 깔 때까지 누르고 있어야 합니다";
                    PrayFx(PrayNothing, null, bodies[(int)BodyId.Head].position, facing);
                    return;
                }
                if (planTime < n.lay) return;
                planTime = 0f;
                planNote = 0;
                planPoint = FeetPoint;
                SkillDetail = "기도: 저절로 찹니다";
                PrayFx(PrayKneel, null, FeetPoint, planDir);
                return;
            }
            int step = PawnRushPrayer.StepAt(planTime, n.one, n.two, n.three);
            if (step != planNote)
            {
                planNote = (byte)step;
                PrayFx(PrayStep, null, bodies[(int)BodyId.Head].position, planDir, step);
                SkillDetail = $"기도: {step}단계";
            }
            // On and on by himself, until his key ends it or the last step is reached.
            if (!press && step < PawnRushPrayer.Steps) return;
            prayGathered = 0f;
            if (step == 0)
            {
                EndPlanSkill();
                SkillDetail = "기도: 너무 짧아 아무것도 나오지 않았습니다";
                PrayFx(PrayNothing, null, bodies[(int)BodyId.Head].position, facing);
                return;
            }
            // Heard: he rises in the light. One result of the step's list is drawn, or he picks one himself.
            planPhase = PlanPhase.Recovery;
            planTime = 0f;
            Log($"{DisplayName}: 기도 {step}단계");
            PrayFx(PrayHeard, null, FeetPoint, planDir, step);
            if (Loadout == null || !Loadout.prayDraw)
            {
                prayEarned = step;
                prayGiftSlot = cdSlot;
                SkillDetail = $"기도 {step}단계: 원하는 것을 고르세요";
                return;
            }
            int foes = 0, behind = 0;
            float mine = RaceOf(this);
            foreach (var e in All)
            {
                if (e == null || e == this || !IsEnemyOf(e)) continue;
                foes++;
                if (RaceOf(e) < mine) behind++;
            }
            int gift = PawnRushPrayer.Draw(Loadout, PawnRushPrayer.Ahead(Loadout, behind, foes), step, (uint)Random.Range(0, int.MaxValue));
            prayGift = gift;
            prayGiftSlot = cdSlot;
            prayGiftLeft = n.keep;
            SkillDetail = $"기도: {PawnRushSkillBook.Name(gift)}!";
            Log($"{DisplayName}: 기도 {step}단계 → {PawnRushSkillBook.Name(gift)}");
            PrayFx(PrayDraw, null, bodies[(int)BodyId.Head].position, facing, gift);
        }

        /// <summary>Hit, shoved or lifted off his knees: what he has gathered is gone.</summary>
        void LosePrayer()
        {
            prayGathered = 0f;
            EndPlanSkill();
            SkillDetail = "기도: 방해를 받아 모은 것이 날아갔습니다";
            PrayFx(PrayLost, null, bodies[(int)BodyId.Head].position, facing);
        }

        /// <summary>Every step, on the host, for every piece (UpdateSetFourStates): a prayer cut off by a fall, what he drew running
        /// out, the shoes that turn a body round.</summary>
        void UpdatePrayerStates(PawnRushSkillParams s, float dt)
        {
            if (prayGathered > 0f && !Praying && !PrayerLaying) LosePrayer();
            StepBoxPass(dt);
            if (prayEarned != 0 && (Loadout == null || Loadout.prayDraw || BaseOfSlot(prayGiftSlot) != PawnRushSkillIds.Prayer)) prayEarned = 0;
            if (planPhase == PlanPhase.None && prayThing != null) prayThing = null;
            if (prayGift != 0)
            {
                // (Not counted while it is being used: choosing from the sky is using it.)
                int from = BaseOfSlot(prayGiftSlot);
                bool drawn = Loadout != null && Loadout.prayDraw && from == PawnRushSkillIds.Prayer;   // (one he picked, or paid the wheel for, does not run out)
                if (drawn && (planPhase == PlanPhase.None || activeSkill != prayGift) && HandBellOut == null) prayGiftLeft -= dt;
                bool gone = Loadout == null || !PawnRushSkillIds.GivesGift(from);
                if ((drawn && prayGiftLeft <= 0f && HandBellOut == null) || gone)
                {
                    if (!gone) PrayFx(PrayGone, null, bodies[(int)BodyId.Head].position, facing, prayGift);
                    if (activeSkill == prayGift && planPhase == PlanPhase.Aim) EndPlanSkill();
                    prayGift = 0;
                }
            }
            var shoes = PrayerThings.On(this, PawnRushSkillIds.SaintSandals);
            if (shoes != null && shoes.target == this && shoes.phase == 1 && State == PawnState.Active) Face(prayFace);
            UpdateCoins(s.pray, dt);
        }

        int BaseOfSlot(int slot) => PawnRushSkillIds.BaseOf(SlotSkill(slot));

        /// <summary>ResetSkill (a piece switch, a new round): nothing prayed for is left.</summary>
        void ClearPrayer()
        {
            prayGift = prayEarned = 0;
            prayGiftLeft = prayGathered = 0f;
            StepBoxPass(0f, true);
            prayStrike = prayRing = false;
            prayFirst = null;
            prayThing = null;
            ClearCoins();
        }

        // ---------------------------------------------------------------- the keys

        Vector3 prayFace = Vector3.forward;

        void PrayNoKeys()
        {
            input.move = Vector3.zero;
            input.jump = false;
            input.sprint = false;
            input.shove = false;
            input.shoveHeld = false;
            input.grab = false;
        }

        /// <summary>Before the run (PlanKeys): what his prayer or the result in use lets the keys do, and what the results others
        /// have put on this piece do to them.</summary>
        void PrayerKeys()
        {
            var s = PawnRushSkills;
            if (s == null) return;
            if (Praying || PrayerLaying || PrayerRising)
            {
                Vector3 crawl = Praying && Loadout != null && Loadout.prayCrawl ? input.move * s.pray.crawl : Vector3.zero;
                PrayNoKeys();
                input.move = crawl;
            }
            else if (PrayerInUse != 0)
                switch (activeSkill)
                {
                    case PawnRushSkillIds.Pole:
                        // The click strikes with it; the hands are full.
                        prayStrike |= input.shove;
                        input.shove = false;
                        input.shoveHeld = false;
                        input.grab = false;
                        break;
                    case PawnRushSkillIds.Reliquary:
                        prayStrike |= input.shove;
                        input.shove = false;
                        input.shoveHeld = false;
                        input.grab = false;
                        input.move *= 0.85f;
                        break;
                    case PawnRushSkillIds.AngelFeather:
                    case PawnRushSkillIds.SaintSandals:
                    case PawnRushSkillIds.Doves:   // (they fly by themselves: he runs on)
                        break;
                    case PawnRushSkillIds.HolyOil:
                    case PawnRushSkillIds.LastCandles:
                    case PawnRushSkillIds.Flock:
                    case PawnRushSkillIds.HeavenKey:
                    case PawnRushSkillIds.FakeHeaven:
                    case PawnRushSkillIds.Organ:
                    case PawnRushSkillIds.Tithe:
                        input.move *= 0.4f;   // (setting it down)
                        input.jump = input.sprint = false;
                        break;
                    default:
                        // His eyes are in the sky, his body stands there helpless. (Aiming, the clicks go on to PreSkills.)
                        input.move = Vector3.zero;
                        input.jump = false;
                        input.sprint = false;
                        if (planPhase != PlanPhase.Aim)
                        {
                            prayStrike |= input.shove;
                            input.shove = false;
                            input.grab = false;
                        }
                        input.shoveHeld = false;
                        break;
                }
            var all = PrayerThings.All;
            if (all.Count == 0) return;
            if (!SkillRunning && HandBellOut != null)
            {
                // The bell in his hand: the click rings it. (With the rope out the clicks are the rope's, and the prayer's key rings.)
                prayRing |= input.shove;
                input.shove = false;
                input.shoveHeld = false;
            }
            if (TitheOnMe != null) input.move *= s.pray.titheSlow;
            for (int i = 0; i < all.Count; i++)
            {
                var t = all[i];
                if (!t.Holds(this)) continue;
                var n = s.pray;
                switch (t.id)
                {
                    case PawnRushSkillIds.Doves:
                        if (t.phase == 1) input.move *= n.doveSlow;
                        break;
                    case PawnRushSkillIds.SaintSandals:
                        if (t.phase != 1 || State != PawnState.Active) break;
                        // The shoes walk backwards on their own; the body still looks and leans where it wants to go.
                        prayFace = FlatDir(input.move.sqrMagnitude > 0.04f ? input.move : input.aim.sqrMagnitude > 0.1f ? input.aim : facing);
                        input.move = -prayFace * n.sandalBack;
                        input.sprint = false;
                        break;
                    case PawnRushSkillIds.SinWeight:
                        if (t.phase == 1 && t.clock > 0f) input.move *= n.sinSlow;
                        if (t.phase == 1) input.sprint = input.jump = false;
                        break;
                    case PawnRushSkillIds.HandBell:
                        if (t.phase == 3) PrayNoKeys();   // (asleep)
                        break;
                    case PawnRushSkillIds.SaintFinger:
                        if (t.phase != 1) break;
                        PrayNoKeys();
                        input.move = FlatDir(t.dir);
                        input.sprint = true;
                        break;
                    case PawnRushSkillIds.BitingSkull:
                        if (t.phase == 1) input.move *= n.skullSlow;
                        break;
                    case PawnRushSkillIds.BackBell:
                        if (t.phase == 1) PrayNoKeys();
                        break;
                    case PawnRushSkillIds.Stake:
                        if (t.phase == 0) break;
                        PrayNoKeys();
                        if (t.phase != 2 || State != PawnState.Active) break;
                        input.move = FlatDir(t.dir);   // (his behind is on fire: he runs)
                        input.sprint = true;
                        break;
                    case PawnRushSkillIds.Ban:
                        if (t.phase == 1) PrayNoKeys();
                        break;
                    case PawnRushSkillIds.Congrats:
                        if (t.phase == 1) PrayNoKeys();
                        break;
                    case PawnRushSkillIds.Confession:
                    case PawnRushSkillIds.Choir:
                    case PawnRushSkillIds.Skewer:
                        if (t.id != PawnRushSkillIds.Skewer || t.phase == 1) PrayNoKeys();
                        break;
                }
            }
        }

        /// <summary>No skill starts while one of these has the piece (CanStartSkill).</summary>
        bool PrayerHeldHere
        {
            get
            {
                var all = PrayerThings.All;
                for (int i = 0; i < all.Count; i++)
                {
                    var t = all[i];
                    if (!t.Holds(this)) continue;
                    switch (t.id)
                    {
                        case PawnRushSkillIds.Confession:
                        case PawnRushSkillIds.Choir: return true;
                        case PawnRushSkillIds.BackBell:
                        case PawnRushSkillIds.Greed:
                        case PawnRushSkillIds.Congrats:
                        case PawnRushSkillIds.Skewer:
                        case PawnRushSkillIds.HeavenKey:
                        case PawnRushSkillIds.Stake: if (t.phase >= 1) return true; break;
                        case PawnRushSkillIds.Ban: if (t.phase == 1) return true; break;
                        case PawnRushSkillIds.Reliquary: return true;
                        case PawnRushSkillIds.HandBell: if (t.phase == 3) return true; break;
                    }
                }
                return false;
            }
        }

        // ---------------------------------------------------------------- the body

        /// <summary>He hangs in the air over his mat, and that counts as standing on it (SenseGround).</summary>
        bool PrayerFloats => (Praying && planNote >= 2) || (PrayerRising && planNote >= 3);

        /// <summary>Which arms a prayer's pose (PrayerPose) moves now: the worn piece's arms are drawn where their bodies are then, not
        /// calmed (RagdollVisualSync). From the piece's public state, so on every PC.</summary>
        public void PrayerArms(out bool left, out bool right)
        {
            left = right = false;
            if (PawnRushSkills == null || State == PawnState.Ragdoll || PoseOverride != null) return;
            if (!PrayerLaying && !Praying && !PrayerRising && PrayerInUse == 0 && !PrayerCollects && PrayerThings.All.Count == 0) return;
            var none = new Quaternion(0f, 0f, 0f, 0f);
            Quaternion armL = none, armR = none, rest = Quaternion.identity;
            if (!PrayerPose(ref armL, ref armR, ref rest, ref rest, ref rest, ref rest, ref rest, ref rest)) return;
            left = armL.x != 0f || armL.y != 0f || armL.z != 0f || armL.w != 0f;
            right = armR.x != 0f || armR.y != 0f || armR.z != 0f || armR.w != 0f;
        }

        /// <summary>How far the hips come down on his knees (UpdateRun; false for everyone else). After the second step he rises off the
        /// floor, mat and all (PrayerAct.Lift); heard, he sinks back and gets up.</summary>
        bool PrayStance(out float down)
        {
            down = 0f;
            if (PawnRushSkills == null) return false;
            var n = PawnRushSkills.pray;
            if (Praying) down = 0.13f - PrayerAct.Lift(PrayerActAt);
            else if (PrayerKneels) down = 0.13f;
            else if (PrayerLaying) down = 0.13f * Mathf.SmoothStep(0f, 1f, (planTime / Mathf.Max(0.1f, n.lay) - 0.55f) / 0.4f);
            else if (PrayerRising) down = 0.13f * (1f - Mathf.SmoothStep(0f, 1f, (planTime - n.UpAt(planNote)) / 0.32f)) - (planNote >= 3 ? PrayerAct.Sink(planTime) : 0f);
            else return false;
            return true;
        }

        /// <summary>How far the whole body leans forward as he bows (degrees; chest and head do the rest).</summary>
        float PrayLean => Praying ? 13f * PrayerAct.Bow(PrayerActAt + 0.12f) : 0f;

        /// <summary>On its knees: before the bishop's confession book, or put to sleep by his hand bell.</summary>
        bool PrayerKneels => PrayerThings.On(this, PawnRushSkillIds.Confession) != null || PrayerDozes;

        static Quaternion PrayArm(bool left, float forward, float down) =>
            left ? Quaternion.Euler(0f, forward, down) : Quaternion.Euler(0f, -forward, -down);

        /// <summary>On his knees, still and upright, the palms together; only his breath moves him, and a slow bow at the end of each
        /// phrase (PrayerAct.Bow, a little ahead: a body follows its joints late). With each step the hands and the face come up a
        /// little, to the light.</summary>
        static void PrayingPose(float a, ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head)
        {
            float bow = PrayerAct.Bow(a + 0.12f), breath = Mathf.Sin(a * 1.8f);
            float one = Mathf.SmoothStep(0f, 1f, (a - PrayerAct.One) / 2f), two = Mathf.SmoothStep(0f, 1f, (a - PrayerAct.Two) / 4f);
            float hands = -20f - 6f * one - 4f * two + 6f * bow;
            armL = PrayArm(true, 122f, hands);
            armR = PrayArm(false, 122f, hands);
            chest = Quaternion.Euler(10f - 4f * one - 4f * two + 1.5f * breath + 15f * bow, 0f, 0f);
            head = Quaternion.Euler(17f - 9f * one - 11f * two + 1f * breath + 21f * bow, 0f, 0f);
        }

        /// <summary>The prayer's part of the body pose (SkillPose), its results' and their victims'. Arms: forward 90 straight
        /// ahead, more crosses the chest; down positive.</summary>
        bool PrayerPose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head,
                        ref Quaternion thighL, ref Quaternion thighR, ref Quaternion footL, ref Quaternion footR)
        {
            float now = Time.time;
            if (PrayerLaying)
            {
                // The roll held up, thrown open before him, bending after it; then down on his knees, the palms together.
                float k = Mathf.Clamp01(planTime / Mathf.Max(0.1f, PawnRushSkills.pray.lay));
                float up = Mathf.SmoothStep(0f, 1f, k / 0.2f), over = Mathf.SmoothStep(0f, 1f, (k - 0.24f) / 0.26f), knees = Mathf.SmoothStep(0f, 1f, (k - 0.56f) / 0.38f);
                float bend = over * (1f - knees);
                armL = PrayArm(true, Mathf.Lerp(84f, 122f, knees), Mathf.Lerp(Mathf.Lerp(-52f * up, 38f, over), -20f, knees));
                armR = PrayArm(false, Mathf.Lerp(84f, 122f, knees), Mathf.Lerp(Mathf.Lerp(-52f * up, 38f, over), -20f, knees));
                chest = Quaternion.Euler(-12f * up * (1f - over) + 44f * bend + 8f * knees, 0f, 0f);
                head = Quaternion.Euler(-14f * up * (1f - over) + 12f * bend + 20f * knees, 0f, 0f);
                thighL = Quaternion.Euler(-70f * knees - 22f * bend, 0f, -5f * knees);
                thighR = Quaternion.Euler(-70f * knees - 22f * bend, 0f, 5f * knees);
                footL = footR = Quaternion.Euler(100f * knees + 10f * bend, 0f, 0f);
                return true;
            }
            if (Praying)
            {
                PrayingPose(PrayerActAt, ref armL, ref armR, ref chest, ref head);
                float walk = input.move.sqrMagnitude > 0.01f ? Mathf.Sin(now * 9f) : 0f;
                thighL = Quaternion.Euler(-70f + 26f * walk, 0f, -5f);
                thighR = Quaternion.Euler(-70f - 26f * walk, 0f, 5f);
                footL = footR = Quaternion.Euler(100f, 0f, 0f);
                return true;
            }
            if (PrayerRising)
            {
                // Heard. One slow nod, "아멘"; and he gets up in the light, the palms still together.
                var n = PawnRushSkills.pray;
                float at = n.UpAt(planNote), nod = Mathf.SmoothStep(0f, 1f, (planTime - n.AmenAt(planNote)) / 0.4f) * (1f - Mathf.SmoothStep(0f, 1f, (planTime - at + 0.1f) / 0.35f));
                float legs = 1f - Mathf.SmoothStep(0f, 1f, (planTime - at) / 0.32f);
                armL = PrayArm(true, 122f, -28f);
                armR = PrayArm(false, 122f, -28f);
                chest = Quaternion.Euler(5f + 11f * nod - 4f * (1f - legs), 0f, 0f);
                head = Quaternion.Euler(2f + 24f * nod - 10f * (1f - legs), 0f, 0f);
                thighL = Quaternion.Euler(-70f * legs, 0f, -5f);
                thighR = Quaternion.Euler(-70f * legs, 0f, 5f);
                footL = footR = Quaternion.Euler(100f * legs, 0f, 0f);
                return true;
            }
            var all = PrayerThings.All;
            for (int i = 0; i < all.Count; i++)
            {
                var t = all[i];
                if (t.id == PawnRushSkillIds.Confession && t.owner == this)
                {
                    // Preaching ("왈왈왈왈": dy 2026-12-31 04:52, "그냥 원래 걸로 돌리자"): the book held out in the left, the right finger
                    // wagging, the head going with every word. The last "왈!!" throws arms and book wide.
                    if (t.phase == 1)
                    {
                        float shout = Mathf.SmoothStep(0f, 1f, t.age / 0.1f) * Mathf.SmoothStep(0f, 1f, (t.life - t.age) / 0.35f);
                        armL = Quaternion.Slerp(PrayArm(true, 78f, 8f), Quaternion.Euler(0f, 24f, -38f), shout);
                        armR = Quaternion.Slerp(PrayArm(false, 58f, -40f), Quaternion.Euler(0f, -24f, 38f), shout);
                        chest = Quaternion.Euler(24f * shout, 0f, 0f);
                        head = Quaternion.Euler(-6f + 18f * shout, 0f, 0f);
                        return true;
                    }
                    float w = Mathf.Sin(t.age * 17f), big = Mathf.Sin(t.age * 5.1f);
                    armL = PrayArm(true, 78f, 14f);
                    armR = PrayArm(false, 66f, -34f + 24f * w);
                    chest = Quaternion.Euler(10f + 8f * big, 10f * big, 0f);
                    head = Quaternion.Euler(-12f + 10f * w, 6f * big, 5f * w);
                    return true;
                }
                if (!t.Holds(this)) continue;
                switch (t.id)
                {
                    case PawnRushSkillIds.Confession:
                    {
                        // On his knees, rubbing the palms, bowing at each word.
                        float bow = Mathf.Max(0f, Mathf.Sin(t.age * 6.5f)), rub = Mathf.Sin(t.age * 24f);
                        armL = PrayArm(true, 106f + 7f * rub, -26f);
                        armR = PrayArm(false, 106f - 7f * rub, -26f);
                        chest = Quaternion.Euler(8f + 34f * bow, 0f, 0f);
                        head = Quaternion.Euler(-16f + 36f * bow, 0f, 6f * rub);
                        thighL = Quaternion.Euler(-70f, 0f, -5f);
                        thighR = Quaternion.Euler(-70f, 0f, 5f);
                        footL = footR = Quaternion.Euler(100f, 0f, 0f);
                        return true;
                    }
                    case PawnRushSkillIds.Choir:
                    {
                        // Singing with the hands together, the head thrown back on the long notes, swaying with the others.
                        float sway = Mathf.Sin(now * 3.1f), high = 0.5f + 0.5f * Mathf.Sin(now * 1.55f);
                        armL = PrayArm(true, 104f, -12f);
                        armR = PrayArm(false, 104f, -12f);
                        chest = Quaternion.Euler(-6f - 8f * high, 0f, 11f * sway);
                        head = Quaternion.Euler(-14f - 16f * high, 0f, 9f * sway);
                        return true;
                    }
                    case PawnRushSkillIds.Congrats:
                        if (t.phase != 1) break;
                        armL = Quaternion.Euler(0f, 0f, -74f + 9f * Mathf.Sin(now * 15f));
                        armR = Quaternion.Euler(0f, 0f, 74f + 9f * Mathf.Sin(now * 15f));
                        chest = Quaternion.Euler(-10f, 0f, 6f * Mathf.Sin(now * 9f));
                        head = Quaternion.Euler(-16f, 0f, 0f);
                        return true;
                    case PawnRushSkillIds.HandBell:
                    {
                        if (t.phase == 1 && t.age < 0.75f)
                        {
                            // Startled: both hands over the ears.
                            armL = Quaternion.Euler(0f, 62f, -70f);
                            armR = Quaternion.Euler(0f, -62f, 70f);
                            chest = Quaternion.Euler(-10f, 0f, 9f * Mathf.Sin(now * 32f));
                            head = Quaternion.Euler(-8f, 0f, 12f * Mathf.Sin(now * 27f));
                            return true;
                        }
                        if (t.phase != 3) break;
                        // Asleep on his knees: the head sinks lower and lower, jerks up, and sinks again.
                        float nod = Mathf.Repeat(t.age, 1.5f) / 1.5f, low = nod < 0.86f ? Mathf.SmoothStep(0f, 1f, nod / 0.86f) : 1f - (nod - 0.86f) / 0.14f;
                        armL = PrayArm(true, 24f, 62f);
                        armR = PrayArm(false, 24f, 62f);
                        chest = Quaternion.Euler(6f + 20f * low, 0f, 7f * Mathf.Sin(t.age * 1.6f));
                        head = Quaternion.Euler(8f + 44f * low, 0f, 14f * low);
                        thighL = Quaternion.Euler(-70f, 0f, -5f);
                        thighR = Quaternion.Euler(-70f, 0f, 5f);
                        footL = footR = Quaternion.Euler(100f, 0f, 0f);
                        return true;
                    }
                    case PawnRushSkillIds.Greed:
                    {
                        if (t.phase == 0 || t.phase >= 3) break;
                        if (t.phase == 1)
                        {
                            // Rising: arms and legs paddling at nothing.
                            float a = Mathf.Sin(now * 17f), b = Mathf.Sin(now * 14f + 1.3f);
                            armL = Quaternion.Euler(0f, 20f * b, -30f + 42f * a);
                            armR = Quaternion.Euler(0f, -20f * a, 30f + 42f * b);
                            thighL = Quaternion.Euler(-34f * a, 0f, -8f);
                            thighR = Quaternion.Euler(34f * a, 0f, 8f);
                            head = Quaternion.Euler(18f, 14f * b, 0f);
                            return true;
                        }
                        // Bound tight: only a wriggle is left.
                        float w = Mathf.Sin(now * 13f), v = Mathf.Sin(now * 8.3f + 0.7f);
                        armL = Quaternion.Euler(0f, 5f * v, 80f);
                        armR = Quaternion.Euler(0f, -5f * v, -80f);
                        chest = Quaternion.Euler(6f * v, 12f * w, 8f * v);
                        head = Quaternion.Euler(-10f + 6f * w, -14f * w, -7f * v);
                        thighL = Quaternion.Euler(10f * w, 0f, 4f);
                        thighR = Quaternion.Euler(10f * w, 0f, -4f);
                        return true;
                    }
                    case PawnRushSkillIds.Stake:
                    {
                        if (t.phase == 0) break;
                        if (t.phase == 1)
                        {
                            // Tied to the post, the arms behind it; only the head and the feet can still protest.
                            float w1 = Mathf.Sin(now * 15f), w2 = Mathf.Sin(now * 11f + 1f);
                            armL = PrayArm(true, -52f, 44f + 5f * w1);
                            armR = PrayArm(false, -52f, 44f - 5f * w1);
                            chest = Quaternion.Euler(-4f, 7f * w2, 0f);
                            head = Quaternion.Euler(6f + 12f * w1, 18f * w2, 0f);
                            thighL = Quaternion.Euler(-26f * Mathf.Max(0f, w1), 0f, -4f);
                            thighR = Quaternion.Euler(-26f * Mathf.Max(0f, -w1), 0f, 4f);
                            return true;
                        }
                        // "앗뜨뜨뜨!": both hands beating at his burning behind, then up in the air, and again.
                        bool beats = Mathf.Repeat(t.age, 1.7f) < 1.15f;
                        float b1 = Mathf.Sin(now * 31f), b2 = Mathf.Sin(now * 27f + 1.4f);
                        armL = beats ? PrayArm(true, -58f, 46f + 15f * b1) : Quaternion.Euler(0f, 10f, -62f + 20f * b1);
                        armR = beats ? PrayArm(false, -58f, 46f - 15f * b1) : Quaternion.Euler(0f, -10f, 62f + 20f * b2);
                        chest = Quaternion.Euler(beats ? -9f : 6f, 0f, 7f * b2);
                        head = Quaternion.Euler(-17f, beats ? 34f * Mathf.Sin(now * 5f) : 0f, 8f * b1);
                        return true;
                    }
                    case PawnRushSkillIds.Doves:
                    {
                        if (t.phase != 1) break;
                        // Swatting at them without end.
                        float a = Mathf.Sin(now * 19f), b = Mathf.Sin(now * 16f + 2f);
                        armL = Quaternion.Euler(0f, 46f, -52f + 24f * a);
                        armR = Quaternion.Euler(0f, -46f, 52f + 24f * b);
                        head = Quaternion.Euler(12f, 16f * b, 10f * a);
                        return true;
                    }
                    case PawnRushSkillIds.Skewer:
                        if (t.phase != 1) break;
                        armL = Quaternion.Euler(0f, 0f, -20f + 22f * Mathf.Sin(now * 14f));
                        armR = Quaternion.Euler(0f, 0f, 20f + 22f * Mathf.Sin(now * 14f));
                        return true;
                    case PawnRushSkillIds.SaintFinger:
                        if (t.phase != 1) break;
                        armL = Quaternion.Euler(0f, 0f, -58f + 14f * Mathf.Sin(now * 21f));
                        armR = Quaternion.Euler(0f, 0f, 58f + 14f * Mathf.Sin(now * 21f));
                        head = Quaternion.Euler(-14f, 0f, 0f);
                        return true;
                    case PawnRushSkillIds.SaintSandals:
                        if (t.phase != 1) break;
                        armL = Quaternion.Euler(0f, 60f, 10f + 30f * Mathf.Sin(now * 15f));
                        armR = Quaternion.Euler(0f, -60f, -10f + 30f * Mathf.Sin(now * 15f));
                        chest = Quaternion.Euler(26f, 0f, 0f);
                        return true;
                }
            }
            var bell = SkillRunning ? null : HandBellOut;
            if (bell != null)
            {
                // The hand bell: held up at his shoulder, shaken hard over the head at each ring.
                float ring = Mathf.Clamp01(1f - bell.size / 0.55f), shake = Mathf.Sin(now * 38f);
                armR = Quaternion.Slerp(PrayArm(false, 62f, -34f), Quaternion.Euler(0f, -44f, 58f + 22f * shake), Mathf.SmoothStep(0f, 1f, ring * 3f));
                chest = Quaternion.Euler(-6f * ring, -10f * ring, 4f * ring * shake);
                head = Quaternion.Euler(0f, 0f, 6f * ring * shake);
                return true;
            }
            if (PrayerCollects)
            {
                // The tithe's pole drawn back to the hip, and thrust out with the whole body behind it.
                var pn = PawnRushSkills.pray;
                float thrust = planPhase == PlanPhase.Windup ? 0f : planPhase == PlanPhase.Active ? Smooth01(planTime / Mathf.Max(0.03f, pn.walkOut)) : 1f - Smooth01(planTime / Mathf.Max(0.05f, pn.walkBack));
                armR = Quaternion.Slerp(PrayArm(false, 8f, 26f), PrayArm(false, 96f, -4f), thrust);
                armL = Quaternion.Slerp(PrayArm(true, 88f, 22f), PrayArm(true, 104f, 2f), thrust);
                chest = Quaternion.Euler(Mathf.Lerp(-4f, 22f, thrust), Mathf.Lerp(26f, -14f, thrust), 0f);
                return true;
            }
            switch (PrayerInUse)
            {
                case PawnRushSkillIds.Pole: return PolePose(ref armL, ref armR, ref chest);
                case PawnRushSkillIds.Doves:
                    // The arms thrown wide: out they fly.
                    armL = Quaternion.Euler(0f, 24f, -58f);
                    armR = Quaternion.Euler(0f, -24f, 58f);
                    chest = Quaternion.Euler(-14f, 0f, 0f);
                    head = Quaternion.Euler(-16f, 0f, 0f);
                    return true;
                case PawnRushSkillIds.Genesis:
                {
                    // Both arms to the sky he has opened, the face up, swaying as the light pours down.
                    float w = Mathf.Sin(now * 2.2f);
                    armL = Quaternion.Euler(0f, 22f, -62f - 5f * w);
                    armR = Quaternion.Euler(0f, -22f, 62f - 5f * w);
                    chest = Quaternion.Euler(-16f, 5f * w, 0f);
                    head = Quaternion.Euler(-30f, 4f * w, 0f);
                    return true;
                }
                case PawnRushSkillIds.Tithe:
                    // The offering bag held out and up.
                    armL = PrayArm(true, 92f, -34f);
                    armR = PrayArm(false, 92f, -34f);
                    chest = Quaternion.Euler(-8f, 0f, 0f);
                    return true;
                case PawnRushSkillIds.Reliquary:
                    armL = Quaternion.Euler(0f, 36f, -72f);
                    armR = Quaternion.Euler(0f, -36f, 72f);
                    chest = Quaternion.Euler(-6f, 0f, 0f);
                    return true;
                case PawnRushSkillIds.Confession:
                {
                    // The book drawn back, then slapped down.
                    float k = Mathf.Clamp01(planTime / Mathf.Max(0.05f, PawnRushSkills.pray.bookSwing));
                    armR = Quaternion.Slerp(Quaternion.Euler(0f, 10f, 66f), Quaternion.Euler(0f, -96f, -34f), k * k);
                    chest = Quaternion.Euler(Mathf.Lerp(-10f, 20f, k), Mathf.Lerp(24f, -18f, k), 0f);
                    return true;
                }
                case PawnRushSkillIds.AngelFeather:
                    armR = Quaternion.Euler(0f, -92f, -8f + 16f * Mathf.Sin(now * 30f));
                    chest = Quaternion.Euler(12f, 0f, 0f);
                    return true;
                case PawnRushSkillIds.SaintSandals:
                case PawnRushSkillIds.BitingSkull:
                    armR = Quaternion.Euler(0f, -90f, 10f);
                    chest = Quaternion.Euler(14f, -14f, 0f);
                    return true;
                case PawnRushSkillIds.HolyOil:
                case PawnRushSkillIds.LastCandles:
                case PawnRushSkillIds.Flock:
                case PawnRushSkillIds.HeavenKey:
                case PawnRushSkillIds.FakeHeaven:
                case PawnRushSkillIds.Organ:
                    armL = PrayArm(true, 86f, 30f);
                    armR = PrayArm(false, 86f, 30f);
                    chest = Quaternion.Euler(34f, 0f, 0f);
                    return true;
                case 0: return false;
                default:
                    // Eyes shut, one hand raised to the sky: the body he has left behind.
                    armR = Quaternion.Euler(0f, -30f, 70f);
                    armL = PrayArm(true, 104f, -8f);
                    head = Quaternion.Euler(-20f, 0f, 0f);
                    return true;
            }
        }
    }
}
