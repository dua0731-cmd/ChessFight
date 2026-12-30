using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the bishop's prayer (dy 2026-12-30). The key held: he kneels and prays, everyone hears it and sees where he is.
    /// How long he prayed is the step (PawnRushPrayer.StepAt); letting go draws one result, which the same key uses within
    /// twenty seconds. Knocked, pushed or held meanwhile, all he gathered is gone. What each result does: RagdollPawn.PrayerGifts.cs;
    /// the looks: PawnRushSkillFx.Prayer.cs; the view from the sky: PrayerSky.cs. The host's, as every skill's judgement.
    /// </summary>
    public partial class RagdollPawn
    {
        /// <summary>What a <see cref="SkillFxKind.Prayer"/> moment tells (its count); size: the step or the result.</summary>
        public const int PrayStart = 1, PrayStep = 2, PrayLost = 3, PrayDraw = 4, PrayGone = 5, PrayMiss = 6, PrayCast = 7,
            PrayHit = 8, PrayBonk = 9, PrayBreak = 10, PrayNothing = 11, PraySwing = 12;

        int prayGift, prayGiftSlot;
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
        /// <summary>He is on his knees now, how long, and the step he has reached.</summary>
        public bool Praying => planPhase == PlanPhase.Windup && activeSkill == PawnRushSkillIds.Prayer;
        public float PrayedFor => Praying ? planTime : 0f;
        public int PrayedStep => Praying ? planNote : 0;
        /// <summary>The result he is using now (0: none).</summary>
        public int PrayerInUse => planPhase != PlanPhase.None && PawnRushPrayer.IsGift(activeSkill) ? activeSkill : 0;

        /// <summary>Another PC's: what the host says he holds.</summary>
        public void SetPrayerGift(int id, int slot, float left)
        {
            prayGift = id;
            prayGiftSlot = slot;
            prayGiftLeft = left;
        }

        /// <summary>The prototype's way (PawnRushLoadout.prayDraw off): the result this player picked, in his hands at once and as
        /// long as he likes. Where the skills run.</summary>
        public bool PickPrayer(int id)
        {
            var lo = Loadout;
            if (lo == null || lo.prayDraw || !PawnRushPrayer.IsGift(id) || PrayerInUse != 0) return false;
            for (int k = 0; k < PawnRushLoadout.MaxNormal; k++)
            {
                if (BaseOfSlot(k) != PawnRushSkillIds.Prayer) continue;
                SetPrayerGift(id, k, 0f);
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
                if (Loadout != null && !Loadout.prayDraw) return;   // (he picks: PawnRushSkillWindow.Pick.cs on his own PC)
                SkillUses++;
                planPhase = PlanPhase.Windup;
                planTime = 0f;
                planNote = 0;
                planTarget = null;
                planDir = FlatDir(facing);
                planPoint = FeetPoint;
                prayGathered = 0.001f;
                prayStill = 0f;
                SkillDetail = "기도: 누르고 있는 만큼 좋은 것이 나옵니다";
                PrayFx(PrayStart, null, FeetPoint, planDir);
                return;
            }
            planTime += dt;
            prayGathered = planTime;
            prayStill = OnFloor ? 0f : prayStill + dt;
            bool crawling = Loadout != null && Loadout.prayCrawl;
            float pushed = (Flat(bodies[0].linearVelocity) - carryVel).magnitude;
            if (Staggered || BeingHeld || HoldBreaks4 || CcBlocksStart4 || prayStill > 0.5f || pushed > (crawling ? 4f : 2.6f))
            {
                LosePrayer();
                return;
            }
            int step = PawnRushPrayer.StepAt(planTime, n.one, n.two, n.three);
            if (step != planNote)
            {
                planNote = (byte)step;
                PrayFx(PrayStep, null, bodies[(int)BodyId.Head].position, planDir, step);
                SkillDetail = $"기도: {step}단계";
            }
            if (PrayKeyDown(cdSlot)) return;
            // Let go: one result of the step's list.
            int gift = 0;
            if (step > 0)
            {
                int foes = 0, behind = 0;
                float mine = RaceOf(this);
                foreach (var e in All)
                {
                    if (e == null || e == this || !IsEnemyOf(e)) continue;
                    foes++;
                    if (RaceOf(e) < mine) behind++;
                }
                gift = PawnRushPrayer.Draw(Loadout, PawnRushPrayer.Ahead(Loadout, behind, foes), step, (uint)Random.Range(0, int.MaxValue));
            }
            prayGathered = 0f;
            int slot = cdSlot;
            EndPlanSkill();
            if (gift == 0)
            {
                SkillDetail = "기도: 너무 짧아 아무것도 나오지 않았습니다";
                PrayFx(PrayNothing, null, bodies[(int)BodyId.Head].position, facing);
                return;
            }
            prayGift = gift;
            prayGiftSlot = slot;
            prayGiftLeft = n.keep;
            SkillDetail = $"기도: {PawnRushSkillBook.Name(gift)}!";
            Log($"{DisplayName}: 기도 {step}단계 → {PawnRushSkillBook.Name(gift)}");
            PrayFx(PrayDraw, null, bodies[(int)BodyId.Head].position, facing, gift);
        }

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
            if (prayGathered > 0f && !Praying) LosePrayer();
            if (planPhase == PlanPhase.None && prayThing != null) prayThing = null;
            if (prayGift != 0)
            {
                // (Not counted while it is being used: choosing from the sky is using it.)
                bool drawn = Loadout != null && Loadout.prayDraw;   // (one he picked does not run out)
                if (drawn && (planPhase == PlanPhase.None || activeSkill != prayGift)) prayGiftLeft -= dt;
                bool gone = Loadout == null || BaseOfSlot(prayGiftSlot) != PawnRushSkillIds.Prayer;
                if ((drawn && prayGiftLeft <= 0f) || gone)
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
            prayGift = 0;
            prayGiftLeft = prayGathered = 0f;
            prayStrike = false;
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
            if (Praying)
            {
                Vector3 crawl = Loadout != null && Loadout.prayCrawl ? input.move * s.pray.crawl : Vector3.zero;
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
                        if (t.phase == 1) input.sprint = false;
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
                    }
                }
                return false;
            }
        }

        // ---------------------------------------------------------------- the body

        /// <summary>How far the hips come down on his knees (UpdateRun; 0 for everyone else).</summary>
        float PrayStance => PawnRushSkills == null ? 0f
            : Praying || PrayerKneels ? 0.13f : 0f;

        /// <summary>On its knees for the bishop's confession book.</summary>
        bool PrayerKneels
        {
            get
            {
                var t = PrayerThings.On(this, PawnRushSkillIds.Confession);
                return t != null && t.target == this;
            }
        }

        static Quaternion PrayArm(bool left, float forward, float down) =>
            left ? Quaternion.Euler(0f, forward, down) : Quaternion.Euler(0f, -forward, -down);

        /// <summary>The prayer's part of the body pose (SkillPose), its results' and their victims'. Arms: forward 90 straight
        /// ahead, more crosses the chest; down positive.</summary>
        bool PrayerPose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head,
                        ref Quaternion thighL, ref Quaternion thighR, ref Quaternion footL, ref Quaternion footR)
        {
            float now = Time.time;
            if (Praying)
            {
                // Down on the knees, the palms together before the chest, the head bowed; a little rocking, and shaking harder the
                // further he gets.
                float rock = Mathf.Sin(now * 2.4f), shake = planNote >= 2 ? Mathf.Sin(now * 46f) * (planNote - 1) * 1.6f : 0f;
                bool crawl = input.move.sqrMagnitude > 0.01f;
                float walk = crawl ? Mathf.Sin(now * 9f) : 0f;
                armL = PrayArm(true, 108f, -22f + shake);
                armR = PrayArm(false, 108f, -22f - shake);
                chest = Quaternion.Euler(12f + 5f * rock, 6f * walk, shake);
                head = Quaternion.Euler(20f + 5f * rock, 0f, shake);
                thighL = Quaternion.Euler(-70f + 26f * walk, 0f, -5f);
                thighR = Quaternion.Euler(-70f - 26f * walk, 0f, 5f);
                footL = footR = Quaternion.Euler(100f, 0f, 0f);
                return true;
            }
            var all = PrayerThings.All;
            for (int i = 0; i < all.Count; i++)
            {
                var t = all[i];
                if (t.id == PawnRushSkillIds.Confession && t.owner == this)
                {
                    // Preaching: the book held out in the left, the right finger wagging, the head going with every word.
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
                    case PawnRushSkillIds.Greed:
                    {
                        if (t.phase == 0) break;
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
            switch (PrayerInUse)
            {
                case PawnRushSkillIds.Pole: return PolePose(ref armL, ref armR, ref chest);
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
