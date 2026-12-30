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

        /// <summary>"끄엑!": what he gathered is gone, and he goes over and over, rolled up in his own mat.</summary>
        void LosePrayer()
        {
            prayGathered = 0f;
            EndPlanSkill();
            SkillDetail = "기도: 방해를 받아 모은 것이 날아갔습니다";
            PrayFx(PrayLost, null, bodies[(int)BodyId.Head].position, facing);
            if (BeingHeld || NetworkPuppet) return;
            Vector3 way = Flat(bodies[0].linearVelocity) - carryVel;
            float speed = Mathf.Clamp(way.magnitude, 2.4f, 6f);
            way = way.sqrMagnitude > 0.25f ? way.normalized : -FlatDir(facing);
            if (State == PawnState.Active)
            {
                Launch(way * speed + Vector3.up * 1.7f);
                Knockdown("기도하다 맞음", 0.35f);
            }
            Vector3 over = Vector3.Cross(Vector3.up, way) * 11f;
            foreach (var rb in bodies) rb.angularVelocity += over;
        }

        /// <summary>Every step, on the host, for every piece (UpdateSetFourStates): a prayer cut off by a fall, what he drew running
        /// out, the shoes that turn a body round.</summary>
        void UpdatePrayerStates(PawnRushSkillParams s, float dt)
        {
            if (prayGathered > 0f && !Praying && !PrayerLaying) LosePrayer();
            if (prayEarned != 0 && (Loadout == null || Loadout.prayDraw || BaseOfSlot(prayGiftSlot) != PawnRushSkillIds.Prayer)) prayEarned = 0;
            if (planPhase == PlanPhase.None && prayThing != null) prayThing = null;
            if (prayGift != 0)
            {
                // (Not counted while it is being used: choosing from the sky is using it.)
                bool drawn = Loadout != null && Loadout.prayDraw;   // (one he picked does not run out)
                if (drawn && (planPhase == PlanPhase.None || activeSkill != prayGift) && HandBellOut == null) prayGiftLeft -= dt;
                bool gone = Loadout == null || BaseOfSlot(prayGiftSlot) != PawnRushSkillIds.Prayer;
                if ((drawn && prayGiftLeft <= 0f && HandBellOut == null) || gone)
                {
                    if (!gone) PrayFx(PrayGone, null, bodies[(int)BodyId.Head].position, facing, prayGift);
                    if (activeSkill == prayGift && planPhase == PlanPhase.Aim) EndPlanSkill();
                    prayGift = 0;
                }
            }
            var shoes = PrayerThings.On(this, PawnRushSkillIds.SaintSandals);
            if (shoes != null && shoes.target == this && shoes.phase == 1 && State == PawnState.Active) Face(prayFace);
        }

        int BaseOfSlot(int slot) => PawnRushSkillIds.BaseOf(SlotSkill(slot));

        /// <summary>ResetSkill (a piece switch, a new round): nothing prayed for is left.</summary>
        void ClearPrayer()
        {
            prayGift = prayEarned = 0;
            prayGiftLeft = prayGathered = 0f;
            prayStrike = prayRing = false;
            prayFirst = null;
            prayThing = null;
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
                        break;
                    case PawnRushSkillIds.HolyOil:
                    case PawnRushSkillIds.LastCandles:
                    case PawnRushSkillIds.Flock:
                    case PawnRushSkillIds.HeavenKey:
                    case PawnRushSkillIds.FakeHeaven:
                    case PawnRushSkillIds.Choir:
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
                        case PawnRushSkillIds.HeavenKey: if (t.phase >= 1) return true; break;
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
            if (!PrayerLaying && !Praying && !PrayerRising && PrayerInUse == 0 && PrayerThings.All.Count == 0) return;
            var none = new Quaternion(0f, 0f, 0f, 0f);
            Quaternion armL = none, armR = none, rest = Quaternion.identity;
            if (!PrayerPose(ref armL, ref armR, ref rest, ref rest, ref rest, ref rest, ref rest, ref rest)) return;
            left = armL.x != 0f || armL.y != 0f || armL.z != 0f || armL.w != 0f;
            right = armR.x != 0f || armR.y != 0f || armR.z != 0f || armR.w != 0f;
        }

        /// <summary>How far the hips come down on his knees (UpdateRun; false for everyone else). In the third act the mat floats up
        /// with him; heard, it sinks, and he gets up at the "땡".</summary>
        bool PrayStance(out float down)
        {
            down = 0f;
            if (PawnRushSkills == null) return false;
            var n = PawnRushSkills.pray;
            if (Praying)
            {
                float a = PrayerActAt;
                down = 0.13f - (a >= PrayerAct.Two ? PrayerAct.Lift(a) : 0.1f * PrayerAct.Bow(a + 0.1f));   // (his forehead down, his behind up)
            }
            else if (PrayerKneels) down = 0.13f;
            else if (PrayerLaying) down = 0.13f * Mathf.SmoothStep(0f, 1f, (planTime / Mathf.Max(0.1f, n.lay) - 0.55f) / 0.4f);
            else if (PrayerRising) down = 0.13f * (1f - Mathf.SmoothStep(0f, 1f, (planTime - n.DingAt(planNote) + 0.05f) / 0.2f));
            else return false;
            return true;
        }

        /// <summary>How far the whole body leans forward in his deep bow (degrees; the chest alone bends no further than 30).</summary>
        float PrayLean => Praying ? 64f * PrayerAct.Bow(PrayerActAt + 0.09f) : 0f;

        /// <summary>On its knees: before the bishop's confession book, or put to sleep by his hand bell.</summary>
        bool PrayerKneels => PrayerThings.On(this, PawnRushSkillIds.Confession) != null || PrayerDozes;

        /// <summary>When the preacher clears his throat (s into the sermon; its sound: PrSnd.Sermon), 0 to 1.</summary>
        public const float SermonCough = 2.42f;
        /// <summary>When he comes to his conclusion and grows louder and faster (s into the sermon).</summary>
        public const float SermonHot = 5.4f;
        static float PrayCough(float age) => Mathf.Clamp01(1f - Mathf.Abs(age - SermonCough - 0.24f) / 0.3f);

        static Quaternion PrayArm(bool left, float forward, float down) =>
            left ? Quaternion.Euler(0f, forward, down) : Quaternion.Euler(0f, -forward, -down);

        /// <summary>The three acts of his prayer on his knees (PrayerAct): mumbling and nodding off; begging, his forehead on the mat again
        /// and again; pleading, shaking all over.</summary>
        static void PrayingPose(float a, ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head)
        {
            float now = Time.time;
            if (a < PrayerAct.One)
            {
                float doze = PrayerAct.Doze(a), start = PrayerAct.Start(a), peek = PrayerAct.Peek(a), look = Mathf.Abs(peek), nod = 0f;
                foreach (var m in PrayerAct.Mumbles) if (a >= m.at) nod = Mathf.Max(nod, Mathf.Exp(-(a - m.at) * 9f * m.fast));
                float sway = Mathf.Sin(a * 2.4f);
                // (Asleep the hands sink into his lap and he leans over; woken they fly up.)
                Quaternion sleepL = PrayArm(true, 62f, 44f), sleepR = PrayArm(false, 62f, 44f);
                armL = Quaternion.Slerp(Quaternion.Slerp(PrayArm(true, 122f, -20f - 5f * nod), sleepL, doze), Quaternion.Euler(0f, 28f, -52f), start);
                armR = Quaternion.Slerp(Quaternion.Slerp(PrayArm(false, 122f, -20f - 5f * nod), sleepR, doze), Quaternion.Euler(0f, -28f, 52f), start);
                chest = Quaternion.Euler(13f + 5f * nod + 24f * doze - 30f * start - 6f * look, 17f * peek, 3f * sway * (1f - look) + 17f * doze);
                head = Quaternion.Euler(20f + 13f * nod + 40f * doze - 48f * start - 20f * look, 62f * peek, 4f * sway * (1f - look) + 16f * doze - 9f * peek);
                return;
            }
            if (a < PrayerAct.Two)
            {
                // (A little ahead of the sound: a body follows its joints late.)
                float bow = PrayerAct.Bow(a + 0.09f), rub = PrayerAct.Rub(a), up = 1f - bow, late = Mathf.InverseLerp(PrayerAct.One, PrayerAct.Two, a);
                armL = Quaternion.Slerp(PrayArm(true, 120f, -34f - 8f * late + 17f * rub), PrayArm(true, 96f, -62f), bow);
                armR = Quaternion.Slerp(PrayArm(false, 120f, -34f - 8f * late - 17f * rub), PrayArm(false, 96f, -62f), bow);
                chest = Quaternion.Euler(Mathf.Lerp(-11f - 5f * late, 46f, bow), 0f, 5f * rub * up);
                head = Quaternion.Euler(Mathf.Lerp(-20f, 34f, bow), 0f, 9f * rub * up);
                return;
            }
            // A great breath; then it breaks out of him, hands clasped and pumping, face to the sky.
            float hold = Mathf.SmoothStep(0f, 1f, (a - PrayerAct.Breath) / 0.55f) * (1f - Mathf.SmoothStep(0f, 1f, (a - PrayerAct.Burst + 0.06f) / 0.08f));
            int i = PrayerAct.PleaAt(a);
            float since = i < 0 ? 9f : a - PrayerAct.Pleas[i], whole = i < 0 ? 1f : PrayerAct.PleaLong[i], k = Mathf.Clamp01(since / whole);
            float pump = i < 0 ? 0f : Mathf.Sin(k * Mathf.PI), gasp = i >= 0 && PrayerAct.GaspAfter(i) && since > whole ? Mathf.Clamp01((since - whole) / 0.08f) : 0f;
            float shake = PrayerAct.Shake(a), jerkA = Mathf.Sin(now * 71f), jerkB = Mathf.Sin(now * 57f + 1.1f), no = (i & 1) == 0 ? 1f : -1f;
            float open = Mathf.Max(hold, gasp * 0.7f), lift = -44f - 14f * shake;
            armL = Quaternion.Slerp(PrayArm(true, 120f + 5f * jerkA * shake, lift + 24f * pump), Quaternion.Euler(0f, 26f, -34f), open);
            armR = Quaternion.Slerp(PrayArm(false, 120f + 5f * jerkA * shake, lift + 24f * pump), Quaternion.Euler(0f, -26f, 34f), open);
            chest = Quaternion.Euler(4f + 15f * pump - 30f * open + 5f * jerkA * shake, 7f * no * pump, 5f * jerkB * shake);
            head = Quaternion.Euler(-19f + 11f * pump - 20f * open + 6f * jerkB * shake, (10f + 14f * shake) * no * pump, 7f * jerkA * shake);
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
                float walk = input.move.sqrMagnitude > 0.01f ? Mathf.Sin(now * 9f) : 0f, under = -44f * PrayerAct.Bow(PrayerActAt + 0.09f);
                thighL = Quaternion.Euler(-70f + under + 26f * walk, 0f, -5f);
                thighR = Quaternion.Euler(-70f + under - 26f * walk, 0f, 5f);
                footL = footR = Quaternion.Euler(100f, 0f, 0f);
                return true;
            }
            if (PrayerRising)
            {
                // Heard. Not a hair moves; then, as if he had been like this all along, one slow, dignified nod: "아멘". At the "땡" up
                // he jumps, both arms to the sky.
                var n = PawnRushSkills.pray;
                float ding = n.DingAt(planNote), amen = n.AmenAt(planNote), nod = Mathf.SmoothStep(0f, 1f, (planTime - amen) / 0.35f) * (1f - Mathf.SmoothStep(0f, 1f, (planTime - ding + 0.3f) / 0.2f));
                float up = Mathf.SmoothStep(0f, 1f, (planTime - ding) / 0.13f), legs = 1f - Mathf.SmoothStep(0f, 1f, (planTime - ding) / 0.22f);
                armL = Quaternion.Slerp(PrayArm(true, 122f, -26f), Quaternion.Euler(0f, 16f, -76f), up);
                armR = Quaternion.Slerp(PrayArm(false, 122f, -26f), Quaternion.Euler(0f, -16f, 76f), up);
                chest = Quaternion.Euler(-3f + 13f * nod - 14f * up, 0f, 0f);
                head = Quaternion.Euler(-6f + 32f * nod - 22f * up, 0f, 0f);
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
                    // Preaching, on and on in one tone: the book held out in the left, one finger raised, nodding slowly over the lines;
                    // for each "어흠!" the chest goes back and the fist to the mouth.
                    // From "그리하여! 결론은!" on he works himself up; the last "어흠!!" throws arms and book wide.
                    if (t.phase == 1)
                    {
                        float shout = Mathf.SmoothStep(0f, 1f, t.age / 0.1f) * Mathf.SmoothStep(0f, 1f, (t.life - t.age) / 0.35f);
                        armL = Quaternion.Slerp(PrayArm(true, 78f, 8f), Quaternion.Euler(0f, 24f, -38f), shout);
                        armR = Quaternion.Slerp(PrayArm(false, 58f, -40f), Quaternion.Euler(0f, -24f, 38f), shout);
                        chest = Quaternion.Euler(24f * shout, 0f, 0f);
                        head = Quaternion.Euler(-6f + 18f * shout, 0f, 0f);
                        return true;
                    }
                    float hot = Mathf.Clamp01((t.age - SermonHot) / 1.6f);
                    float w = Mathf.Sin(t.age * 5.2f + hot * hot * 22f), big = Mathf.Sin(t.age * 1.9f), cough = PrayCough(t.age);
                    armL = PrayArm(true, 78f, 8f - 12f * hot);
                    armR = Quaternion.Slerp(PrayArm(false, 58f, -40f + (9f + 26f * hot) * w - 14f * hot), PrayArm(false, 116f, -44f), cough);
                    chest = Quaternion.Euler(9f + (4f + 9f * hot) * big - 16f * cough + 8f * hot * w, 9f * big, 0f);
                    head = Quaternion.Euler(16f + (7f + 8f * hot) * w - 16f * cough, 7f * big, 3f * w);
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
            switch (PrayerInUse)
            {
                case PawnRushSkillIds.Pole: return PolePose(ref armL, ref armR, ref chest);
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
                case PawnRushSkillIds.Choir:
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
