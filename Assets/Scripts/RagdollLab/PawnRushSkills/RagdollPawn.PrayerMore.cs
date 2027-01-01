using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: dy's three results of 2026-12-30 21:38.
    /// 제네시스 (step 3, behind), as dy has it since 2026-12-31 05:18 and 05:22: "주변에 살벌한 빗기둥이 막 내려찍으면서 나한테 다가오는 그런 느낌", "한 번 맞으면
    /// 크게 넉백되면서 날아가야 되고, 한 방 한 방이 강력하고 더 커야", "당한 시점에서 더 살벌하게 빗줄기들이 오래 쫓아오면서 방해": great pillars of light hammer down from
    /// afar closer and closer round each enemy and last on him, again and again; one hit sends him flying a long way, and then the
    /// sky leaves him alone till he runs again (nobody is juggled); at the end it falls on all of them at once (StepGenesis). (The
    /// name goes before release: PawnRushSkillBook only.)
    /// 십일조 (step 2, behind): "적들 스테미너를 조금씩 뗴서 우리팀 전체한테 줌".
    /// 딸랑이 종 (step 2, ahead): "근접무기처럼 생기는건데 적 공격하는건 아니고 좌클릭할때마다 종을 울려서 적한테 안좋은 cc기를 거는거야. 밧줄과 연계해서 효과적으로
    /// 농락 가능" - held, not a skill under way, so the rope's key still works with it in the hand; the prayer's key rings it too, also
    /// while the rope is out. The host's, like the others (RagdollPawn.PrayerGifts.cs); numbers: PrayerNumbers.
    /// </summary>
    public partial class RagdollPawn
    {
        // ---------------------------------------------------------------- 제네시스

        /// <summary>One pillar: it strikes, stands a moment, and goes out. Whoever is in it or comes into it is thrown.</summary>
        sealed class GenLight
        {
            public Vector3 at;
            public float from, until, radius, high;
            public bool great;
        }

        /// <summary>The pillars that come for one enemy: how many of this approach are down or on their way, when the next one goes, on
        /// which side of him they began; struck: thrown by one, and left alone until he is on his feet again.</summary>
        sealed class GenHunt
        {
            public float next, side = 1f, struckAt = -9f;
            public int beat;
            public bool struck;
        }

        readonly List<GenLight> genLights = new List<GenLight>();   // on their way down, or standing
        readonly Dictionary<RagdollPawn, GenHunt> genHunts = new Dictionary<RagdollPawn, GenHunt>();

        /// <summary>One approach, seen from where he will be when it strikes: how far out (a share of genFar) and how many degrees off the
        /// way he runs. Left and right in turn, closer and closer, then round behind him; the last two on himself: where he will be,
        /// and where he is if he stops.</summary>
        static readonly Vector2[] genPath =
        {
            new Vector2(1f, -20f), new Vector2(0.86f, 25f), new Vector2(0.73f, -33f), new Vector2(0.6f, 41f), new Vector2(0.48f, -60f),
            new Vector2(0.38f, 80f), new Vector2(0.31f, -115f), new Vector2(0.27f, 145f), Vector2.zero, Vector2.zero,
        };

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

        /// <summary>The sky opens (0), the pillars hunt them (1), the end falls on all at once (2).</summary>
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
                if (t.age >= t.life) t.Go(1, n.genSeconds);
                return;
            }
            if (t.phase == 1)
            {
                foreach (var e in All) if (PrayerFoe(e)) HuntFoe(t, e, n);
                if (t.age < t.life) return;
                LastLights(t, n);
                t.Go(2, n.genLastWarn + n.genStand + 0.8f);
                return;
            }
            if (t.age >= t.life && genLights.Count == 0) t.over = true;
        }

        void HuntFoe(PrayerThing t, RagdollPawn e, PrayerNumbers n)
        {
            if (!genHunts.TryGetValue(e, out var h)) genHunts[e] = h = new GenHunt { next = t.age + Random.Range(0f, 0.4f), side = Random.value < 0.5f ? -1f : 1f };
            if (h.struck)
            {
                // He flies, lands, gets up and runs; then it comes for him again, from afar. (Hung up somewhere: after a while all the same.)
                float since = Time.fixedTime - h.struckAt;
                if (since < 0.6f || since < 7f && (e.State != PawnState.Active || !e.OnFloor)) return;
                h.struck = false;
                h.beat = 0;
                h.next = t.age + n.genRest;
            }
            if (t.age < h.next || t.age > t.life - 0.3f) return;
            // (Several close together are hunted as one: the sky is wide enough for that, and the last ones fall on each of them.)
            if (h.beat == 0 && HuntedBeside(e, n.genPack)) { h.next = t.age + 0.3f; return; }
            int beat = h.beat;
            AimLight(t, e, n, beat, h.side);
            if (beat == genPath.Length - 2)
                foreach (var o in All)
                    if (o != e && PrayerFoe(o) && (o.FeetPoint - e.FeetPoint).magnitude < n.genPack && !(genHunts.TryGetValue(o, out var his) && (his.struck || his.beat > 0))) AimLight(t, o, n, beat, h.side);
            if (++h.beat < genPath.Length)
            {
                // Faster and faster as they close in.
                h.next = t.age + n.genBeat * Mathf.Lerp(1f, 0.5f, beat / (genPath.Length - 2f));
                return;
            }
            h.beat = 0;
            h.side = -h.side;
            h.next = t.age + n.genPause;
        }

        bool HuntedBeside(RagdollPawn e, float reach)
        {
            foreach (var kv in genHunts)
                if (kv.Key != e && kv.Value.beat > 0 && !kv.Value.struck && PrayerFoe(kv.Key) && (kv.Key.FeetPoint - e.FeetPoint).sqrMagnitude < reach * reach) return true;
            return false;
        }

        /// <summary>One pillar of an approach sent down; its place shows at once on every PC, on the floor and in the sky.</summary>
        void AimLight(PrayerThing t, RagdollPawn e, PrayerNumbers n, int beat, float side)
        {
            Vector2 step = genPath[beat];
            Vector3 v = Vector3.ClampMagnitude(Flat(e.bodies[0].linearVelocity), 9f), way = v.sqrMagnitude > 1f ? v.normalized : FlatDir(e.WantWay());
            Vector3 there = e.FeetPoint + v * (n.genWarn * (beat == genPath.Length - 1 ? 0.3f : n.genLead));
            Vector3 beside = Quaternion.Euler(0f, step.y * side + (step.x > 0f ? Random.Range(-9f, 9f) : 0f), 0f) * way * (step.x * n.genFar);
            if (!LightFloor(there, beside, way, out Vector3 floor)) return;
            float high = Mathf.Max(n.genHigh, step.x > 0f ? 0f : e.FeetPoint.y - floor.y + 4f);   // (he may be up in the air)
            genLights.Add(new GenLight { at = floor, from = Time.fixedTime + n.genWarn, until = Time.fixedTime + n.genWarn + n.genStand, radius = n.genRadius, high = high });
            PrayFx(PrayHit, e, floor, way, t.id, new Vector3(beat, t.uid, high));
        }

        /// <summary>The floor under a pillar out there: on a narrow way nearer its middle, on steps and ledges at their own height; none over
        /// an abyss.</summary>
        bool LightFloor(Vector3 there, Vector3 beside, Vector3 way, out Vector3 floor)
        {
            Vector3 along = way * Vector3.Dot(beside, way), across = beside - along;
            float up = SolidRay(there + Vector3.up * 1.2f, Vector3.up, 4f, out var roof) ? 0.9f + roof.distance : 5f;
            for (int i = 0; i < 3; i++)
            {
                if (SolidRay(there + along + across * (1f - 0.42f * i) + Vector3.up * up, Vector3.down, up + 14f, out var hit) && hit.normal.y > 0.4f)
                {
                    floor = hit.point;
                    return true;
                }
                if (across.sqrMagnitude < 0.04f) break;
            }
            floor = there;
            return false;
        }

        /// <summary>Where the pillars of the end stand round one: he in the middle, six about him.</summary>
        public static Vector3 LastLightAt(Vector3 mid, Vector3 way, int i, float round) =>
            i == 0 ? mid : mid + Quaternion.Euler(0f, 60f * i, 0f) * (way.sqrMagnitude > 0.01f ? way.normalized : Vector3.forward) * round;

        void LastLights(PrayerThing t, PrayerNumbers n)
        {
            var mids = new List<Vector3>();
            foreach (var e in LeadFoes(12))
            {
                Vector3 v = Vector3.ClampMagnitude(Flat(e.bodies[0].linearVelocity), 9f), way = v.sqrMagnitude > 1f ? v.normalized : FlatDir(e.WantWay());
                if (!LightFloor(e.FeetPoint + v * (n.genLastWarn * 0.5f), Vector3.zero, way, out Vector3 mid)) continue;
                bool taken = false;   // (one close by is under the same pillars)
                foreach (var m in mids) taken |= (m - mid).magnitude < 2.5f;
                if (taken) continue;
                mids.Add(mid);
                for (int i = 0; i < 7; i++)
                    if (SolidRay(LastLightAt(mid, way, i, n.genLastRound) + Vector3.up * 3f, Vector3.down, 9f, out var hit))
                        genLights.Add(new GenLight { at = hit.point, from = Time.fixedTime + n.genLastWarn, until = Time.fixedTime + n.genLastWarn + n.genStand, radius = n.genLastRadius, high = n.genHigh + 2f, great = true });
                PrayFx(PrayHit, e, mid, way, t.id, new Vector3(20f, t.uid, n.genHigh + 2f));
            }
        }

        void StandLight(PrayerThing t, GenLight light, PrayerNumbers n)
        {
            foreach (var e in All)
            {
                if (!PrayerFoe(e)) continue;
                if (!genHunts.TryGetValue(e, out var h)) genHunts[e] = h = new GenHunt { next = t.age };
                // One blow, one flight: nothing strikes him again on the way.
                if (h.struck && (!light.great || Time.fixedTime - h.struckAt < 1.2f)) continue;
                Vector3 rel = e.bodies[0].position - light.at;
                if (Flat(rel).magnitude > light.radius + 0.25f || rel.y < -1.2f || rel.y > light.high) continue;
                h.struck = true;
                h.struckAt = Time.fixedTime;
                // Back the way he came, and away from it.
                Vector3 away = Flat(rel), way = -RaceWay(e.FeetPoint, e) + (away.magnitude > 0.2f ? away.normalized * 0.6f : Vector3.zero);
                Vector3 v = ThrowArc(way, light.great ? n.genLastBack : n.genBack, light.great ? n.genLastHop : n.genHop);
                SkillHit(e, v, true, "제네시스", false, n.genDown);   // (limp until he has landed: up in the air he would run against it)
                if (skillHitFloored) e.Launch(e.CcThrow4(v));
                if (light.great) e.GiveCc(Cc4.Dizzy, n.genDizzy, this);
                PrayHitFx(t, e, e.Chest, FlatDir(way) + Vector3.up * 0.7f, 21f);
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
            if (press && CanStartSkill()) TakeBell(s);
        }

        void TakeBell(PawnRushSkillParams s)
        {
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
