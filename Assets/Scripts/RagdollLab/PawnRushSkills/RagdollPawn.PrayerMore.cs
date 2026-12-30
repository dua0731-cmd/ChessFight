using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: dy's three results of 2026-12-30 21:38.
    /// 제네시스 (step 3, behind): "적 팀 전체한테 하늘에서 광선이 떨어져서 공격하는 패턴이 생김. 아주 운 좋으면 피할수 있지만 대부분은 광선에 연속적으로 당하며
    /// 시간이 크게 끌리게됨" - the sky opens over the enemy team, and volley after volley of lights follows each of them about
    /// (StepGenesis); every place shows on the floor a moment before; a last great one ends it. (The name goes before release:
    /// PawnRushSkillBook only.)
    /// 십일조 (step 2, behind): "적들 스테미너를 조금씩 뗴서 우리팀 전체한테 줌".
    /// 딸랑이 종 (step 2, ahead): "근접무기처럼 생기는건데 적 공격하는건 아니고 좌클릭할때마다 종을 울려서 적한테 안좋은 cc기를 거는거야. 밧줄과 연계해서 효과적으로
    /// 농락 가능" - held, not a skill under way, so the rope's key still works with it in the hand; the prayer's key rings it too, also
    /// while the rope is out. The host's, like the others (RagdollPawn.PrayerGifts.cs); numbers: PrayerNumbers.
    /// </summary>
    public partial class RagdollPawn
    {
        // ---------------------------------------------------------------- 제네시스

        /// <summary>One light: it strikes, stands a while, and goes out. Whoever is in it or comes into it is thrown, once.</summary>
        sealed class GenLight
        {
            public Vector3 at;
            public float from, until;
            public bool big;
            public readonly HashSet<RagdollPawn> met = new HashSet<RagdollPawn>();
        }

        /// <summary>The volleys that follow one enemy about.</summary>
        sealed class GenHunt
        {
            public float next, turn;
            public int beat, left;
        }

        readonly List<GenLight> genLights = new List<GenLight>();   // on their way down, or standing
        readonly Dictionary<RagdollPawn, GenHunt> genHunts = new Dictionary<RagdollPawn, GenHunt>();

        PrayerThing StartGenesis(PrayerNumbers n, RagdollPawn v, Vector3 way)
        {
            genLights.Clear();
            genHunts.Clear();
            return PrayThing(PawnRushSkillIds.Genesis, null, PackMiddle(v.FeetPoint), way, n.genOpen);
        }

        /// <summary>The middle of the enemies round a place.</summary>
        Vector3 PackMiddle(Vector3 near)
        {
            Vector3 sum = Vector3.zero;
            int k = 0;
            foreach (var e in All)
            {
                if (!PrayerFoe(e) || (e.FeetPoint - near).sqrMagnitude > 900f) continue;
                sum += e.FeetPoint;
                k++;
            }
            return k > 0 ? sum / k : near;
        }

        /// <summary>dy 2026-12-30 22:13 to 22:14: "순차적으로 파바바바방 파바바바방 파바바바방 하면서 계속 적 주변에 따라오면서 … 피하기가 진짜 어려워",
        /// "박자는 저것보다는 좀 천천히", "한 3-4개 동시에 4-5개가 될 수도 있고 … 여러 개가 동시에 발사되는데, 그게 처음과 끝이 같은 타이밍이 아니라 순차적으로":
        /// volleys of three to five lights that stand at the same time, each begun and gone a moment after the one before, set round
        /// him where he will be; a short gap; the next volley, wherever he has got to.</summary>
        void StepGenesis(PrayerThing t, PrayerNumbers n)
        {
            t.at = Vector3.Lerp(t.at, PackMiddle(t.at), 0.05f);
            for (int i = genLights.Count - 1; i >= 0; i--)
            {
                var light = genLights[i];
                if (light.from > Time.fixedTime) continue;
                StandLight(t, light, n);
                if (light.until <= Time.fixedTime) genLights.RemoveAt(i);
            }
            if (t.phase == 0)
            {
                if (t.age < t.life) return;
                t.Go(1, n.genSeconds);
                int k = 0;
                foreach (var e in LeadFoes(12)) genHunts[e] = NewHunt(0.09f * k++, n);   // (one after the other, from the foremost)
                return;
            }
            if (t.phase == 1)
            {
                foreach (var e in All)
                {
                    if (!PrayerFoe(e)) continue;
                    if (!genHunts.TryGetValue(e, out var h)) genHunts[e] = h = NewHunt(t.age + Random.Range(0f, 0.3f), n);
                    if (t.age < h.next || (h.beat == 0 && t.age > t.life - 0.6f)) continue;
                    bool last = --h.left <= 0;
                    AimLight(t, e, n, Quaternion.Euler(0f, h.turn + 144f * h.beat, 0f) * Vector3.forward * n.genRound, h.beat + (last ? 10 : 0));
                    h.beat++;
                    if (last) genHunts[e] = NewHunt(t.age + n.genPause, n);
                    else h.next = t.age + n.genBeat * Random.Range(0.92f, 1.12f);
                }
                if (t.age < t.life) return;
                // The last ones: a great light for each, one after the other.
                int k = 0;
                genHunts.Clear();
                foreach (var e in LeadFoes(12)) genHunts[e] = new GenHunt { next = 0.35f + 0.18f * k++ };
                t.Go(2, 0.35f + 0.18f * k + n.genLastWarn + n.genStand + 0.6f);
                return;
            }
            foreach (var kv in genHunts)
            {
                if (kv.Value.beat > 0 || t.age < kv.Value.next) continue;
                kv.Value.beat = 1;
                if (PrayerFoe(kv.Key)) AimLight(t, kv.Key, n, Vector3.zero, 20);
            }
            if (t.age >= t.life && genLights.Count == 0) t.over = true;
        }

        static GenHunt NewHunt(float next, PrayerNumbers n) =>
            new GenHunt { next = next, turn = Random.Range(0f, 360f), left = Random.Range(Mathf.Max(1, n.genFew), Mathf.Max(n.genFew, n.genMany) + 1) };

        /// <summary>One light sent down beside where he will be; its place shows at once on every PC. <paramref name="what"/>: which of
        /// its volley (0 to 4, 10 more for the last one), 20 a great one.</summary>
        void AimLight(PrayerThing t, RagdollPawn e, PrayerNumbers n, Vector3 beside, int what)
        {
            bool big = what == 20;
            float warn = big ? n.genLastWarn : n.genWarn;
            Vector3 at = e.FeetPoint + Vector3.ClampMagnitude(Flat(e.bodies[0].linearVelocity), 9f) * (warn * (big ? 0.55f : n.genLead)) + beside;
            // (He may be high up in the air by now, thrown by the one before; over an abyss no light falls.)
            if (!SolidRay(at + Vector3.up * 1.5f, Vector3.down, 45f, out var floor)) return;
            at = floor.point;
            genLights.Add(new GenLight { at = at, from = Time.fixedTime + warn, until = Time.fixedTime + warn + n.genStand, big = big });
            PrayHitFx(t, e, at, Vector3.up, what);
        }

        void StandLight(PrayerThing t, GenLight light, PrayerNumbers n)
        {
            float r = light.big ? n.genLastRadius : n.genRadius;
            foreach (var e in All)
            {
                if (!PrayerFoe(e) || light.met.Contains(e)) continue;
                // A pillar out of the sky: whoever is in it, on the floor or thrown up by the one before.
                Vector3 rel = e.bodies[0].position - light.at;
                if (Flat(rel).magnitude > r + 0.2f || rel.y < -1.2f || rel.y > 14f) continue;
                light.met.Add(e);
                Vector3 way = Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f) * -RaceWay(e.FeetPoint, e);
                PrayThrow(e, way, light.big ? n.genLastBack : n.genBack, light.big ? n.genLastHop : n.genHop, "제네시스");
                if (!light.big) continue;
                e.GiveCc(Cc4.Dizzy, n.genDizzy, this);
                PrayHitFx(t, e, e.Chest, Vector3.up, 21f);
            }
        }

        // ---------------------------------------------------------------- 십일조

        void UpdateTithe(PawnRushSkillParams s, bool press, float dt)
        {
            if (planPhase == PlanPhase.None)
            {
                if (!press || !CanStartSkill()) return;
                planPhase = PlanPhase.Windup;
                planTime = 0f;
                planNote = 0;
                planTarget = null;
                planDir = AimFlat();
                return;
            }
            planTime += dt;
            if (planTime < 0.4f) return;
            SpendGift(PawnRushSkillIds.Tithe);
            PrayThing(PawnRushSkillIds.Tithe, null, HeadAt + Vector3.up * 0.9f, AimFlat(), s.pray.titheSeconds);
            SkillDetail = "십일조: 적의 스태미나를 떼어 우리 팀에 나눕니다";
            FinishGift(s);
        }

        /// <summary>One share every so often: off every enemy's stamina, and among all of ours.</summary>
        void StepTithe(PrayerThing t, PrayerNumbers n)
        {
            t.at = HeadAt + Vector3.up * 0.9f;
            if (t.age >= t.life) { t.over = true; return; }
            int tick = Mathf.Min(255, Mathf.FloorToInt(t.age / Mathf.Max(0.1f, n.titheEvery)));
            if (tick <= t.count) return;
            t.count = (byte)tick;
            int foes = 0, mates = 0;
            foreach (var p in All)
            {
                if (p == null || p.bodies == null) continue;
                if (p == this || IsAllyOf(p)) mates++;
                else if (PrayerFoe(p)) foes++;
            }
            float share = n.titheTake * Mathf.Clamp(foes / Mathf.Max(1f, mates), 0.5f, 2f);
            foreach (var p in All)
            {
                if (p == null || p.bodies == null || p.P == null) continue;
                if (p == this || IsAllyOf(p)) p.GiveStamina(share);
                else if (PrayerFoe(p)) p.UseStamina(p.P, p.P.climbStaminaMax * n.titheTake);
            }
        }

        /// <summary>So much of a full pool put back (no more than it holds).</summary>
        void GiveStamina(float share) => stamina = Mathf.Min(P.climbStaminaMax, stamina + P.climbStaminaMax * Mathf.Max(0f, share));

        /// <summary>The tithe an enemy's bishop is taking of this piece now (null: none).</summary>
        PrayerThing TitheOnMe
        {
            get
            {
                foreach (var t in PrayerThings.All) if (t.id == PawnRushSkillIds.Tithe && t.owner != null && IsEnemyOf(t.owner)) return t;
                return null;
            }
        }

        // ---------------------------------------------------------------- 딸랑이 종

        bool prayRing;   // to be rung: a click, or the prayer's key

        /// <summary>The bell this bishop has in his hand (null: none), on every PC. Its count: how often it can still be rung.</summary>
        public PrayerThing HandBellOut
        {
            get
            {
                var all = PrayerThings.All;
                for (int i = 0; i < all.Count; i++)
                    if (all[i].id == PawnRushSkillIds.HandBell && all[i].phase == 0 && all[i].owner == this) return all[i];
                return null;
            }
        }

        void UpdateHandBell(PawnRushSkillParams s, bool press)
        {
            if (HandBellOut != null) { prayRing |= press; return; }
            if (!press || !CanStartSkill()) return;
            SkillUses++;
            // (It stays what his key holds until it is used up: prayGift.)
            var t = PrayThing(PawnRushSkillIds.HandBell, null, HeadAt, AimFlat(), s.pray.ringSeconds);
            t.count = (byte)s.pray.ringMany;
            t.size = 9f;
            prayRing = true;   // (out it comes, ringing)
            SkillDetail = "딸랑이 종: 클릭하면 울립니다";
        }

        /// <summary>The prayer's key while another skill is under way (the rope): it rings the bell in his hand (RunSlots).</summary>
        void RingByKey()
        {
            int k = prayGiftSlot;
            if (!SkillRunning || k < 0 || k >= slotPress.Length || !slotPress[k] || prayGift != PawnRushSkillIds.HandBell || HandBellOut == null) return;
            prayRing = true;
            slotPress[k] = false;
        }

        /// <summary>The bell in his hand (phase 0), or what it has done to one enemy so far (1: a start, 2: reeling, 3: asleep).</summary>
        void StepHandBell(PrayerThing t, PawnRushSkillParams s, float dt)
        {
            var n = s.pray;
            if (t.phase > 0)
            {
                var v = t.target;
                if (v == null || t.age >= t.life || v.Floating || v.SkillUntargetable || (t.phase == 3 && v.State != PawnState.Active)) t.over = true;   // (a blow wakes him)
                else t.at = v.HeadAt;
                return;
            }
            t.at = HeadAt;
            t.size += dt;
            bool mine = prayGift == PawnRushSkillIds.HandBell;
            if (!mine || t.age >= t.life || (t.count == 0 && t.size > 0.9f))
            {
                t.over = true;
                prayRing = false;
                if (!mine) return;
                prayGift = 0;
                int was = cdSlot;
                cdSlot = Mathf.Clamp(prayGiftSlot, 0, slotCd.Length - 1);
                StartCooldown(n.CooldownNow(Loadout));
                cdSlot = was;
                return;
            }
            bool ask = prayRing;
            prayRing = false;
            if (!ask || t.count == 0 || t.size < n.ringEvery || State != PawnState.Active || Floating || BeingHeld) return;
            t.size = 0f;
            t.count--;
            PrayFx(PraySwing, null, HeadAt, AimFlat(), PawnRushSkillIds.HandBell, new Vector3(t.count, t.uid, 0f));
            foreach (var e in All)
            {
                if (!PrayerFoe(e) || e.State != PawnState.Active) continue;
                Vector3 to = e.bodies[0].position - bodies[0].position;
                if (to.magnitude > n.ringReach || !SeesFoe(e)) continue;
                PrayerThing had = null;
                foreach (var each in PrayerThings.All)
                    if (each.id == PawnRushSkillIds.HandBell && each.phase > 0 && each.target == e && !each.over) had = each;
                if (had != null && had.phase >= 3) continue;   // (asleep already)
                byte so = (byte)(had == null ? 1 : had.phase + 1);
                if (had == null) had = PrayerThings.Add(PawnRushSkillIds.HandBell, this, e, e.HeadAt, FlatDir(to), n.ringForget);
                had.Go(so, so == 3 ? n.ringDoze : n.ringForget);
                switch (so)
                {
                    case 1:
                        // Startled: hands over the ears, out of step.
                        e.AddVelocity(-Flat(e.bodies[0].linearVelocity) * 0.75f);
                        e.Stagger(n.ringFlinch);
                        break;
                    case 2:
                        e.GiveCc(Cc4.Dizzy, n.ringDizzy, this);
                        break;
                    default:
                        e.AddVelocity(-Flat(e.bodies[0].linearVelocity) * 0.6f);
                        break;
                }
                PrayHitFx(had, e, e.HeadAt, FlatDir(to), so);
            }
        }

        /// <summary>Put to sleep on his knees by a hand bell.</summary>
        bool PrayerDozes
        {
            get
            {
                var all = PrayerThings.All;
                for (int i = 0; i < all.Count; i++) if (all[i].id == PawnRushSkillIds.HandBell && all[i].phase == 3 && all[i].target == this) return true;
                return false;
            }
        }
    }
}
