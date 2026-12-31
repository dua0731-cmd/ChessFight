using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the bishop's second way to his results, dy's third idea of 2026-12-31 06:10 ("F 스킬을 11조 걷기로 해가지고 돈을 걷어가지고 그거를 소모해서
    /// 룰렛을 돌려가지고 뽑기로 스킬을 얻는"), planned by Claude on dy's word (06:12: "너 알아서 기획해서 만들어 줄래? 그것도 프로토타입 보고 판단하게") as a light
    /// prototype from end to end, beside the rope and the prayer:
    ///   F, 십일조 걷기: an offering bag on a long pole is thrust out; whoever it reaches - a team mate too - loses coins, and so much stamina
    ///   with them. They swell the sack on his back for all to see; knocked down he spills half of it, and anybody may pick it up.
    ///   E, 룰렛: 3, 6 or 10 coins turn a wheel over his head while he runs on; a blow meanwhile knocks it one wedge further. What it stops
    ///   on is in his hand like a prayer's result, and the same key uses it.
    /// Since 2027-01-01 (dy: "비숍도 영대로 가서 F 스킬이 그거고, 이 스킬은 11조 룰렛으로 가자") E does both by itself and F is his stole: whoever is on the stole
    /// pays - a coin as it winds round him and with every hop he is hauled along, two for a slam or a yank - and with too few for any
    /// wheel E thrusts out the offering bag. The wheel can be turned while he has somebody on the stole.
    /// Behind, every wedge reaches those ahead (dy 06:16), in the ways dy named at 06:19: by itself ("바로 자동으로 날아가서": the doves), or set
    /// down out of the sky from a view over the foremost enemy ("그 하나의 시점으로 이동해 가지고 앞에 공중에서 설치해야 하는 그 방식": bell, choir, gate). With
    /// them two new ones for the foremost (06:24): 화형 and 파문. The host's, as every skill's judgement; looks: PawnRushSkillFx.PrayerCoins.cs.
    /// </summary>
    public partial class RagdollPawn
    {
        // ---------------------------------------------------------------- the sack

        /// <summary>What a moment of the coins tells (a PrayHit's normal.y): taken from an enemy, from a team mate, picked up, fallen from the
        /// sky, shaken or beaten out of one on his stole; and how the wheel does (knocked on, stopped, stopped on nothing).</summary>
        public const int CoinFoe = 0, CoinMate = 1, CoinPicked = 2, CoinFound = 3, CoinShaken = 4, CoinBeaten = 5, WheelJolt = 1, WheelWon = 2, WheelLost = 3;

        float coinClock;      // until the next coin out of the sky
        bool coinDown;        // knocked down already in this fall
        bool wheelStruck;     // the blow the wheel has already felt
        RagdollPawn stolePayer;                    // who is on his stole and has paid for that
        bool stoleHop, stoleDown, stoleHauled;     // this hop, this slam, this yank is paid for
        readonly HashSet<RagdollPawn> coinMet = new HashSet<RagdollPawn>();

        PrayerThing MyThing(int id, int phase)
        {
            var all = PrayerThings.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i].id == id && all[i].owner == this && (phase < 0 || all[i].phase == phase) && !all[i].over) return all[i];
            return null;
        }

        /// <summary>The coins in the sack on his back, on every PC (it is a thing of the prayer's: its count).</summary>
        public int PrayerCoins { get { var sack = MyThing(PawnRushSkillIds.TitheWalk, 0); return sack != null ? sack.count : 0; } }
        /// <summary>The wheel turning (or just stopped) over his head.</summary>
        public PrayerThing WheelOut => MyThing(PawnRushSkillIds.Roulette, -1);
        /// <summary>His pole is out for the tithe now.</summary>
        public bool PrayerCollects => planPhase != PlanPhase.None && (activeSkill == PawnRushSkillIds.TitheWalk || activeSkill == PawnRushSkillIds.Roulette);
        /// <summary>He has a sack for coins: either of the two is in his slots.</summary>
        public bool TakesCoins => HasSkill(PawnRushSkillIds.TitheWalk) || HasSkill(PawnRushSkillIds.Roulette);
        /// <summary>The wheel his coins would turn now (0: none, or one is turning, or he has still to use what it gave him), on every PC.</summary>
        public int WheelToTurn => PawnRushSkills != null && prayGift == 0 && HasSkill(PawnRushSkillIds.Roulette) && WheelOut == null ? PawnRushSkills.pray.WheelFor(PrayerCoins) : 0;

        void AddCoins(int k)
        {
            var sack = MyThing(PawnRushSkillIds.TitheWalk, 0);
            if (sack == null)
            {
                if (k <= 0 || PawnRushSkills == null) return;
                sack = PrayerThings.Add(PawnRushSkillIds.TitheWalk, this, null, Chest, FlatDir(facing), 0f);
            }
            sack.count = (byte)Mathf.Clamp(sack.count + k, 0, PawnRushSkills.pray.coinMost);
            if (sack.count == 0) sack.over = true;
        }

        /// <summary>Every step on the host (UpdatePrayerStates): the coins out of the sky, and what a fall spills.</summary>
        void UpdateCoins(PrayerNumbers n, float dt)
        {
            if (!TakesCoins) return;
            StoleTithe(n);
            bool down = State == PawnState.Ragdoll && !Diving;
            int have = PrayerCoins;
            if (down && !coinDown && have >= 2)
            {
                int lose = (have + 1) / 2;
                AddCoins(-lose);
                var pile = PrayerThings.Add(PawnRushSkillIds.TitheWalk, this, null, FloorUnder4(FeetPoint, FeetPoint.y), FlatDir(facing), n.coinLies);
                pile.phase = 1;
                pile.count = (byte)lose;
                PrayFx(PrayBreak, null, Chest, facing, PawnRushSkillIds.TitheWalk, new Vector3(lose, 0f, 0f));
            }
            coinDown = down;
            // Running alone he still gets somewhere: now and then one falls out of the sky, oftener when he is behind.
            if (State != PawnState.Active || Floating || Flat(bodies[0].linearVelocity).sqrMagnitude < 4f || have >= n.coinMost) return;
            coinClock += dt / Mathf.Max(0.5f, PrayAhead ? n.coinDripAhead : n.coinDrip);
            if (coinClock < 1f) return;
            coinClock = 0f;
            AddCoins(1);
            PrayFx(PrayHit, this, HeadAt, Vector3.up, PawnRushSkillIds.TitheWalk, new Vector3(1f, CoinFound, 0f));
        }

        /// <summary>The one on his stole pays (RagdollPawn.BishopCord.cs and BishopStole.cs, only read here): as it winds round him, with every
        /// hop he is hauled along, for each slam and for the yank.</summary>
        void StoleTithe(PrayerNumbers n)
        {
            var on = cordPhase == CordPhase.Hold || cordPhase == CordPhase.Slam || cordPhase == CordPhase.Yank ? cordOn : null;
            if (on == null) { stolePayer = null; return; }
            bool hop = stoleLoose, slammed = cordPhase == CordPhase.Slam && slamDown, hauled = cordPhase == CordPhase.Yank && yankDone;
            if (stolePayer != on)
            {
                stolePayer = on;
                stoleHop = hop;
                stoleDown = stoleHauled = false;
                StolePays(on, n, n.stoleCaught, CoinShaken);
            }
            if (hop && !stoleHop) StolePays(on, n, n.stoleHopped, CoinShaken);
            if (slammed && !stoleDown) StolePays(on, n, n.stoleSlammed, CoinBeaten);
            if (hauled && !stoleHauled) StolePays(on, n, n.stoleYanked, CoinBeaten);
            stoleHop = hop;
            stoleDown = slammed;
            stoleHauled = hauled;
        }

        void StolePays(RagdollPawn e, PrayerNumbers n, int coins, int how)
        {
            if (coins <= 0 || e.bodies == null) return;
            float full = Mathf.Max(0.01f, e.P.climbStaminaMax);
            e.UseStamina(e.P, Mathf.Min(full * n.coinWorth * coins, e.stamina - full * n.stoleLeaves));
            AddCoins(coins);
            PrayFx(PrayHit, e, e.bodies[0].position, FlatDir(bodies[0].position - e.bodies[0].position), PawnRushSkillIds.TitheWalk, new Vector3(coins, how, Random.Range(0, 24)));
        }

        /// <summary>He runs ahead of at least half of his enemies.</summary>
        bool PrayAhead
        {
            get
            {
                int foes = 0, behind = 0;
                float mine = RaceOf(this);
                foreach (var e in All)
                {
                    if (e == null || e == this || !IsEnemyOf(e)) continue;
                    foes++;
                    if (RaceOf(e) < mine) behind++;
                }
                return PawnRushPrayer.Ahead(Loadout, behind, foes);
            }
        }

        // ---------------------------------------------------------------- F: 십일조 걷기

        /// <summary>The nearest one the pole can reach, enemy or team mate, above and below too.</summary>
        RagdollPawn CoinGiver(PrayerNumbers n, Vector3 aim, float more = 0f)
        {
            RagdollPawn best = null;
            float near = float.MaxValue;
            foreach (var e in All)
            {
                if (e == null || e == this || e.bodies == null || coinMet.Contains(e) || e.Floating || e.SkillUntargetable) continue;
                bool mate = IsAllyOf(e);
                if (!mate && !PrayerFoe(e)) continue;
                Vector3 to = e.bodies[0].position - bodies[0].position;
                float d = Flat(to).magnitude;
                if (d > n.walkReach + more || GapUp(e) > n.walkHigh || (d > 0.7f && Vector3.Angle(Flat(to), aim) > n.walkFront + more * 12f) || !SeesFoe(e)) continue;
                if (mate) d += 1.5f;   // (an enemy first)
                if (d >= near) continue;
                near = d;
                best = e;
            }
            return best;
        }

        void UpdateTitheWalk(PawnRushSkillParams s, bool press, float dt)
        {
            var n = s.pray;
            Vector3 aim = AimFlat();
            if (planPhase == PlanPhase.None)
            {
                if (!press || !CanStartSkill(true)) return;
                SkillUses++;
                coinMet.Clear();
                planPhase = PlanPhase.Windup;
                planTime = 0f;
                planNote = 0;
                planTarget = CoinGiver(n, aim);
                planDir = WalkWay(planTarget, aim);
                PrayFx(PrayCast, planTarget, Chest, planDir, PawnRushSkillIds.TitheWalk);
                return;
            }
            planTime += dt;
            if (planPhase != PlanPhase.Recovery)
            {
                if (planTarget == null) planTarget = CoinGiver(n, aim);
                planDir = WalkWay(planTarget, aim);
                Face(Flat(planDir));
            }
            switch (planPhase)
            {
                case PlanPhase.Windup:
                    if (planTime < n.walkWind) return;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    return;
                case PlanPhase.Active:
                    if (planTime < n.walkOut) return;
                    // Out it is. Two at a time where they run side by side.
                    for (int i = 0; i < 2; i++)
                    {
                        var e = CoinGiver(n, aim, 0.7f);
                        if (e == null) break;
                        coinMet.Add(e);
                        TakeTithe(e, n);
                    }
                    if (coinMet.Count == 0) PrayFx(PrayMiss, null, Chest + planDir * n.walkReach, planDir, PawnRushSkillIds.TitheWalk);
                    planPhase = PlanPhase.Recovery;
                    planTime = 0f;
                    return;
                default:
                    if (planTime < n.walkBack) return;
                    EndPlanSkill();
                    StartCooldown(n.walkCooldown);
                    return;
            }
        }

        /// <summary>Where the pole points: at the one it is after, else where he looks (not into the floor).</summary>
        Vector3 WalkWay(RagdollPawn e, Vector3 aim)
        {
            if (e != null) return (e.HeadAt - Chest).normalized;
            float up = Mathf.Clamp(AimDir().y, -0.1f, 0.5f);
            return (aim + Vector3.up * up).normalized;
        }

        void TakeTithe(RagdollPawn e, PrayerNumbers n)
        {
            bool mate = IsAllyOf(e);
            float full = Mathf.Max(0.01f, e.P.climbStaminaMax);
            int got = Mathf.Min(mate ? n.coinMate : n.coinFoe, Mathf.FloorToInt(e.stamina / (full * n.coinWorth) + 0.02f));
            Vector3 way = FlatDir(e.bodies[0].position - bodies[0].position);
            if (got > 0)
            {
                e.UseStamina(e.P, full * n.coinWorth * got * (mate ? 0.5f : 1f));
                AddCoins(got);
            }
            if (!mate)
            {
                e.AddVelocity(-Flat(e.bodies[0].linearVelocity) * 0.45f + way * 0.8f + Vector3.up * 1.6f);
                e.Stagger(0.35f);
            }
            FeelHit(e, e.HeadAt, way, FeelHard);
            PrayFx(PrayHit, e, e.HeadAt, way, PawnRushSkillIds.TitheWalk, new Vector3(got, mate ? CoinMate : CoinFoe, Random.Range(0, 24)));
        }

        /// <summary>The sack (phase 0), or coins spilt on the floor (phase 1): everyone who runs over them takes one after another, a coin's
        /// worth of stamina each; the bishop has them back in his sack.</summary>
        void StepSack(PrayerThing t, PrayerNumbers n)
        {
            if (t.phase == 0)
            {
                t.at = Chest;
                if (!TakesCoins) t.over = true;
                return;
            }
            if (t.age >= t.life || t.count == 0) { t.over = true; return; }
            if (t.age < 0.9f || t.clock > 0f) return;
            foreach (var p in All)
            {
                if (p == null || p.bodies == null || p.State != PawnState.Active || p.Floating) continue;
                Vector3 rel = p.FeetPoint - t.at;
                if (Flat(rel).magnitude > 1.35f || Mathf.Abs(rel.y) > 1.7f) continue;
                t.clock = 0.13f;
                t.count--;
                if (p.TakesCoins) p.AddCoins(1);
                else p.GiveStamina(n.coinWorth);
                PrayFx(PrayHit, p, p.HeadAt, Vector3.up, PawnRushSkillIds.TitheWalk, new Vector3(1f, CoinPicked, t.met.Add(p) ? 1f : 0f));
                return;
            }
        }

        // ---------------------------------------------------------------- E: 룰렛

        /// <summary>Its key: coins enough turn the dearest wheel they pay for; with too few it holds out the offering bag instead (the
        /// tithe's own thrust), so that E alone does all of it.</summary>
        void UpdateRoulette(PawnRushSkillParams s, bool press, float dt)
        {
            if (planPhase != PlanPhase.None) { UpdateTitheWalk(s, press, dt); return; }
            if (!press || WheelOut != null || !CanStartSkill(true)) return;
            if (s.pray.WheelFor(PrayerCoins) > 0) TurnWheel(s.pray);
            else UpdateTitheWalk(s, true, dt);
        }

        /// <summary>The wheel's key while his stole is out (RunSlots, before the stole gets its own): the wheel turns over his head meanwhile. What it
        /// has given him he wants now: he lets go of the one on the stole, and it goes as soon as his hands are free. Only the hand bell he takes
        /// out as he is and rings at the one he drags along (then RingByKey; dy 2026-12-30: "밧줄과 연계해서 효과적으로 농락 가능").</summary>
        void WheelByKey(PawnRushSkillParams s)
        {
            if (!SkillRunning || activeSkill != PawnRushSkillIds.CrossRope || cordPhase == CordPhase.None && skillStage == SkillStage.None) return;
            for (int k = 0; k < PawnRushLoadout.MaxNormal && k < slotPress.Length; k++)
            {
                if (!slotPress[k] || BaseOfSlot(k) != PawnRushSkillIds.Roulette) continue;
                slotPress[k] = false;
                if (State != PawnState.Active || SlotLocked(k)) return;
                if (prayGift == PawnRushSkillIds.HandBell) { if (HandBellOut == null) TakeBell(s); }
                else if (prayGift != 0)
                {
                    if (cordPhase == CordPhase.None) ClearSkills();   // (only aiming)
                    else if (cordPhase != CordPhase.Rewind && cordPhase != CordPhase.Snap) LetGoCord(s, "룰렛에서 뽑은 것을 쓰려고");
                    feelKept[k] = 0.7f;
                }
                else if (WheelOut == null && slotCd[k] <= 0f)
                {
                    int have = PrayerCoins;
                    if (s.pray.WheelFor(have) > 0) TurnWheel(s.pray);
                    else PrayFx(PrayMiss, null, HeadAt, Vector3.up, PawnRushSkillIds.Roulette, new Vector3(have, s.pray.wheelBronze, 0f));
                }
                return;
            }
        }

        void TurnWheel(PrayerNumbers n)
        {
            int wheel = n.WheelFor(PrayerCoins);
            SkillUses++;
            AddCoins(-n.WheelCost(wheel));
            bool ahead = PrayAhead;
            var wedges = PawnRushPrayer.Wheel(wheel, ahead);
            int stop = Random.Range(0, wedges.Length);
            // (The skill tree's "이것만": that one, where the wheel has it.)
            if (Loadout != null && Loadout.prayAlways != 0)
                for (int i = 0; i < wedges.Length; i++)
                    if (wedges[(stop + i) % wedges.Length] == Loadout.prayAlways) { stop = (stop + i) % wedges.Length; break; }
            var t = PrayThing(PawnRushSkillIds.Roulette, null, HeadAt, AimFlat(), n.wheelSpin);
            t.count = (byte)stop;
            t.size = wheel + (ahead ? 10f : 0f);
            wheelStruck = Staggered;
            SkillDetail = "룰렛: 도는 중";
        }

        /// <summary>The wedges of a wheel out now.</summary>
        public static int[] WedgesOf(PrayerThing t) => PawnRushPrayer.Wheel(Mathf.RoundToInt(t.size) % 10, t.size > 9f);

        void StepWheel(PrayerThing t, PrayerNumbers n)
        {
            t.at = HeadAt;
            int slot = -1;
            for (int k = 0; k < PawnRushLoadout.MaxNormal; k++) if (BaseOfSlot(k) == PawnRushSkillIds.Roulette) slot = k;
            if (slot < 0) { t.over = true; return; }
            var wedges = WedgesOf(t);
            if (t.phase == 0)
            {
                // Struck while it turns: it jumps one wedge on, and what was coming goes by.
                bool struck = Staggered || BeingHeld || (State == PawnState.Ragdoll && !Diving);
                if (struck && !wheelStruck && t.life - t.age > 0.12f)
                {
                    t.count = (byte)((t.count + 1) % wedges.Length);
                    t.life = Mathf.Min(n.wheelSpin * 2.2f, Mathf.Max(t.life, t.age + n.wheelJolt));
                    PrayHitFx(t, this, HeadAt, Vector3.up, WheelJolt);
                }
                wheelStruck = struck;
                if (t.age < t.life) return;
                int id = wedges[t.count % wedges.Length];
                t.Go(1, 1.3f);
                PrayHitFx(t, this, HeadAt, Vector3.up, id == 0 ? WheelLost : WheelWon);
                if (id == 0) { SkillDetail = "룰렛: 꽝"; return; }
                prayGift = id;
                prayGiftSlot = slot;
                prayGiftLeft = 0f;
                SkillDetail = $"룰렛: {PawnRushSkillBook.Name(id)}!";
                Log($"{DisplayName}: 룰렛 → {PawnRushSkillBook.Name(id)}");
                return;
            }
            // Nothing: the wheel comes down on his own head.
            if (wedges[t.count % wedges.Length] == 0 && t.age > 0.42f && t.met.Add(this) && State == PawnState.Active) Knockdown("룰렛 꽝", 0.3f);
            if (t.age >= t.life) t.over = true;
        }

        // ---------------------------------------------------------------- by itself, over any distance: the doves

        void UpdateDoves(PawnRushSkillParams s, bool press, float dt)
        {
            var n = s.pray;
            if (planPhase == PlanPhase.None)
            {
                if (!press || !CanStartSkill(true)) return;
                if (FirstFoe() == null) { SkipNoTarget4(PawnRushSkillBook.Name(PawnRushSkillIds.Doves)); return; }
                planPhase = PlanPhase.Windup;
                planTime = 0f;
                planNote = 0;
                planTarget = null;
                planDir = AimFlat();
                return;
            }
            planTime += dt;
            if (planTime < 0.3f) return;
            SpendGift(PawnRushSkillIds.Doves);
            // Out of his arms they rise, and a flock goes to each of the foremost; he runs on.
            var lead = LeadFoes(n.doveMany);
            for (int i = 0; i < lead.Count; i++)
            {
                float far = (lead[i].HeadAt - HeadAt).magnitude;
                PrayThing(PawnRushSkillIds.Doves, lead[i], HeadAt + Vector3.up * 0.5f, FlatDir(lead[i].HeadAt - HeadAt), Mathf.Clamp(n.doveFly + far / Mathf.Max(5f, n.doveSpeed) + 0.18f * i, n.doveFly, 5f));
            }
            SkillDetail = lead.Count > 0 ? $"비둘기 떼: {lead[0].DisplayName}에게 날아갑니다" : "비둘기 떼";
            FinishGift(s);
        }

        // ---------------------------------------------------------------- set down out of the sky, ahead of the foremost enemy

        Vector3 placeAim;      // where he looked as his view went up
        Vector2 placeMoved;    // how far the keys have moved the place since (m: aside, on)

        /// <summary>One he sets down from over the foremost enemy (the bell, the choir, the gate).</summary>
        public static bool Placed(int id) => id == PawnRushSkillIds.GreatBell || id == PawnRushSkillIds.Choir || id == PawnRushSkillIds.ChurchGate;

        void UpdatePlacedGift(int id, PawnRushSkillParams s, bool press, bool confirm, bool cancel, float dt)
        {
            var n = s.pray;
            string name = PawnRushSkillBook.Name(id);
            if (planPhase == PlanPhase.None)
            {
                if (!press || !CanStartSkill()) return;
                var first = FirstFoe();
                if (first == null) { SkipNoTarget4(name); return; }
                planPhase = PlanPhase.Aim;
                planTime = 0f;
                planNote = 0;
                planTarget = first;
                placeAim = AimDir();
                placeMoved = Vector2.zero;
                prayStrike = false;
                PlaceMark(n, id);
                SkillDetail = $"{name}: 떨어뜨릴 자리를 고르는 중";
                return;
            }
            planTime += dt;
            if (planPhase == PlanPhase.Active)
            {
                if (id != PawnRushSkillIds.GreatBell) { Watch(s, 0f); return; }   // (its time is counted above)
                // The bell he goes on steering from up there; a click, and he is back while it rolls on.
                if (prayThing == null || prayThing.over || !PrayerThings.All.Contains(prayThing) || (planTime > 1f && prayStrike))
                {
                    if (prayThing != null) prayThing.clock2 = 0f;
                    FinishGift(s);
                    return;
                }
                prayStrike = false;
                planPoint = prayThing.at;
                planDir = prayThing.dir;
                prayThing.clock2 = Mathf.Clamp(Vector3.Dot(skillMoveRaw, Vector3.Cross(Vector3.up, prayThing.dir)), -1f, 1f);
                return;
            }
            if (cancel) { EndPlanSkill(); return; }   // (kept: he may choose again)
            if (!PrayerFoe(planTarget)) planTarget = FirstFoe();
            if (planTarget == null) { EndPlanSkill(); SkipNoTarget4(name); return; }
            Vector3 look = AimFlat();
            placeMoved += new Vector2(Vector3.Dot(skillMoveRaw, Vector3.Cross(Vector3.up, look)), Vector3.Dot(skillMoveRaw, look)) * (n.placeMove * dt);
            PlaceMark(n, id);
            if (planTime < 0.25f || (!confirm && !press && planTime < n.placePick)) return;
            SpendGift(id);
            Vector3 at = planPoint, way = planDir;
            PrayerThing t;
            switch (id)
            {
                case PawnRushSkillIds.GreatBell:
                    t = PrayThing(id, null, at + Vector3.up * (n.bellRadius + 9f), -way, 4f);
                    t.size = n.bellRadius;
                    t.body = PrayBall(t.at, n.bellRadius, 400f);
                    planTarget = null;
                    planDir = -way;
                    SkillDetail = "대종 굴리기: A·D로 굴러가는 길을 바꿉니다";
                    break;
                case PawnRushSkillIds.Choir:
                    t = PrayThing(id, null, at, -way, n.choirSeconds);
                    t.size = n.choirRadius;
                    break;
                default:
                    t = PrayThing(id, planTarget, at, way, n.gateSeconds);
                    t.size = n.gateWide;
                    break;
            }
            prayThing = t;
            planPhase = PlanPhase.Active;
            planTime = 0f;
            planNote = (byte)(id == PawnRushSkillIds.GreatBell ? 3 : 2);
        }

        /// <summary>The place under his mark: so far ahead of the foremost enemy along the course and so far aside, as mouse and keys have it.
        /// It goes with him as he runs.</summary>
        void PlaceMark(PrayerNumbers n, int id)
        {
            Vector3 aim = AimDir(), from = planTarget.FeetPoint, way = RaceWay(from, planTarget), side = Vector3.Cross(Vector3.up, way);
            float turn = Vector3.SignedAngle(FlatDir(placeAim), FlatDir(aim), Vector3.up), tilt = (Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(placeAim.y, -1f, 1f))) * Mathf.Rad2Deg;
            float start = id == PawnRushSkillIds.GreatBell ? n.bellAhead : id == PawnRushSkillIds.ChurchGate ? n.gateAhead : n.placeAhead;
            float aside = turn * n.placeTurn + placeMoved.x, on = start + tilt * n.placeTilt + placeMoved.y;
            // (What goes past the ends is not saved up: the mark turns at once.)
            float a = Mathf.Clamp(aside, -n.placeAside, n.placeAside), o = Mathf.Clamp(on, 1.5f, n.placeFar);
            placeMoved += new Vector2(a - aside, o - on);
            planDir = way;
            for (int go = 0; go < 24; go++)
            {
                float d = o - go;
                if (d < 1f) break;
                for (int k = 0; k < 3; k++)
                {
                    var floor = UltFloor(from + way * d + side * (a * (1f - 0.5f * k)));
                    if (!floor.HasValue || Mathf.Abs(floor.Value.y - from.y) > 6f) continue;
                    planPoint = floor.Value;
                    return;
                }
            }
            planPoint = from + way * 1.5f;
        }

        // ---------------------------------------------------------------- 화형: the foremost enemy at the stake

        /// <summary>Phase 0: he may not be taken yet; 1: up on the pile of logs, tied to its post; 2: his behind is on fire, he runs about with it,
        /// back the way he came, and whoever he brushes catches it; only water puts it out sooner.</summary>
        void StepStake(PrayerThing t, PrayerNumbers n)
        {
            var v = t.target;
            if (v == null) { t.over = true; return; }
            if (t.phase == 0)
            {
                t.at = v.FeetPoint;
                if (v.Floating || v.SkillUntargetable || v.CurrentCc == Cc4.Frozen || v.flight) { if (t.age > 12f) t.over = true; return; }
                v.StandUp();
                t.from = v.bodies[0].position;
                t.at = v.FeetPoint;
                t.dir = FlatDir(-RaceWay(t.at, v));
                t.Go(1, n.stakeHold);
                PrayHitFx(t, v, t.at, Vector3.up);
                return;
            }
            if (v.SkillUntargetable && !v.flight) { t.over = true; return; }
            if (t.phase == 1)
            {
                float k = Smooth01(t.age / 0.35f);
                v.Fly(t.from + Vector3.up * n.stakeHigh * k, Vector3.zero, 0f, t.dir, 14f);
                if (t.age < t.life) return;
                // Up in flames: off he goes like a rocket.
                v.EndFlight(Vector3.up * n.stakeJump + t.dir * 3.5f);
                Burn(t, v, n.stakeBurn);
                PrayHitFx(t, v, v.bodies[0].position, Vector3.up, 1f);
                return;
            }
            StepBurning(t, v, n);
        }

        static void Burn(PrayerThing t, RagdollPawn v, float seconds)
        {
            t.Go(2, seconds);
            t.clock = 0.7f;
            t.vel = new Vector3(Random.value * 6f, Random.value < 0.5f ? 1f : -1f, 0f);
        }

        void StepBurning(PrayerThing t, RagdollPawn v, PrayerNumbers n)
        {
            t.at = v.bodies[0].position;
            if (t.age >= t.life || v.Floating)
            {
                PrayHitFx(t, v, t.at, Vector3.up, v.Floating ? 4f : 3f);
                t.over = true;
                return;
            }
            // Zigzag, back along the course; his own keys only bend it.
            Vector3 back = -RaceWay(v.FeetPoint, v), side = Vector3.Cross(Vector3.up, back), want = back * 0.75f + side * (1.15f * Mathf.Sin(t.age * 3.4f + t.vel.x)) + Flat(v.skillMoveRaw) * 0.45f;
            // (Not off an edge of his own accord: along it, or on the spot.)
            for (int i = 0; i < 6; i++)
            {
                Vector3 go = Quaternion.Euler(0f, (i + 1) / 2 * (i % 2 == 0 ? -40f : 40f), 0f) * FlatDir(want);
                if (i < 5 && !UltFloor(v.FeetPoint + go * 1.6f).HasValue) continue;
                t.dir = go;
                break;
            }
            foreach (var e in All)
            {
                if (e == v || !PrayerFoe(e) || e.State != PawnState.Active || PrayerThings.On(e, PawnRushSkillIds.Stake) != null || t.met.Contains(e)) continue;
                if ((e.bodies[0].position - v.bodies[0].position).magnitude > n.stakeCatch) continue;
                t.met.Add(e);
                var next = PrayerThings.Add(PawnRushSkillIds.Stake, this, e, e.bodies[0].position, t.dir, n.stakeNext);
                next.met.Add(v);
                next.count = 1;   // (caught from another: not tied to a stake first)
                Burn(next, e, n.stakeNext);
                e.AddVelocity(Vector3.up * 4.5f);
                PrayHitFx(next, e, e.bodies[0].position, Vector3.up, 2f);
                return;
            }
        }

        /// <summary>He is on fire now (on every PC).</summary>
        public PrayerThing Burning
        {
            get
            {
                var t = PrayerThings.On(this, PawnRushSkillIds.Stake);
                return t != null && t.phase == 2 ? t : null;
            }
        }

        // ---------------------------------------------------------------- 파문 선고: kicked out of the church, and alone

        /// <summary>Phase 0: the bell tolls over him; 1: a great foot comes out of the sky and kicks him back the way he came; 2: with the stamp on his
        /// forehead he and his own team mates throw each other off whenever they come near.</summary>
        void StepBan(PrayerThing t, PrayerNumbers n)
        {
            var v = t.target;
            if (v == null) { t.over = true; return; }
            t.at = t.phase == 1 ? t.at : v.HeadAt;
            if (t.phase == 0)
            {
                int toll = Mathf.Min(2, Mathf.FloorToInt(t.age / (n.banWarn / 3f)));
                if (toll >= t.count)
                {
                    t.count = (byte)(toll + 1);
                    PrayHitFx(t, v, v.HeadAt, Vector3.up, toll);
                }
                if (t.age < t.life) return;
                if (v.Floating || v.SkillUntargetable || v.flight) { if (t.age > t.life + 10f) t.over = true; return; }
                v.StandUp();
                t.dir = FlatDir(-RaceWay(v.FeetPoint, v));
                t.at = v.bodies[0].position;
                t.Go(1, 0.34f);
                return;
            }
            if (t.phase == 1)
            {
                t.at = v.bodies[0].position;
                v.AddVelocity(-Flat(v.bodies[0].linearVelocity) * 0.3f);
                if (t.age < t.life) return;
                PrayThrow(v, t.dir, n.banKick, n.banHigh, "파문");
                t.Go(2, n.banSeconds);
                PrayHitFx(t, v, v.bodies[0].position, t.dir, 3f);
                return;
            }
            if (t.age >= t.life) { t.over = true; return; }
            if (v.State != PawnState.Active || v.Floating) return;
            foreach (var m in All)
            {
                if (m == null || m == v || m.bodies == null || !v.IsAllyOf(m) || m.State != PawnState.Active || m.Floating || m.SkillUntargetable) continue;
                Vector3 to = m.bodies[0].position - v.bodies[0].position;
                if (to.magnitude > n.banReach || (t.seen.TryGetValue(m, out float last) && t.age - last < 1f)) continue;
                t.seen[m] = t.age;
                Vector3 off = Flat(to).sqrMagnitude > 0.01f ? FlatDir(to) : FlatDir(v.facing);
                m.Launch(m.CcThrow4(off * n.banPush + Vector3.up * 3.6f));
                m.Stagger(0.4f);
                v.Launch(v.CcThrow4(-off * n.banPush * 0.8f + Vector3.up * 3.2f));
                v.Stagger(0.3f);
                PrayHitFx(t, m, m.HeadAt, off, 4f);
            }
        }

        void ClearCoins()
        {
            foreach (var t in PrayerThings.All)
                if (t.owner == this && (t.id == PawnRushSkillIds.Roulette || t.id == PawnRushSkillIds.TitheWalk)) t.over = true;
            coinClock = 0f;
            coinDown = wheelStruck = false;
            stolePayer = null;
            coinMet.Clear();
        }
    }
}
