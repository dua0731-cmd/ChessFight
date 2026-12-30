using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the twenty-seven results of the bishop's prayer (dy's twelve, the six brought back, the six holy relics, dy's three
    /// of 21:38: the light from the sky, the tithe and the hand bell in RagdollPawn.PrayerMore.cs): how each
    /// is used (UpdateGift) and what the thing it leaves does every step (PrayerStep, called by PrayerThings). Three ways, as
    /// planned: in the hand, from the sky (a target chosen in three seconds while the body stands helpless, or by itself on the
    /// foremost enemy), and laid on the floor. Every number is PrayerNumbers', a first value to be tried.
    /// </summary>
    public partial class RagdollPawn
    {
        // ---------------------------------------------------------------- shared

        void UpdateGift(int id, PawnRushSkillParams s, bool press, bool confirm, bool cancel, float dt)
        {
            switch (id)
            {
                case PawnRushSkillIds.Doves:
                case PawnRushSkillIds.OwnPawns:
                case PawnRushSkillIds.SinWeight:
                case PawnRushSkillIds.FatePin:
                case PawnRushSkillIds.BackBell:
                case PawnRushSkillIds.SaintFinger:
                case PawnRushSkillIds.Skewer: UpdateSkyGift(id, s, press, confirm, cancel, dt); break;
                case PawnRushSkillIds.GreatBell: UpdateBellGift(s, press, dt); break;
                case PawnRushSkillIds.Greed:
                case PawnRushSkillIds.ChurchGate:
                case PawnRushSkillIds.Congrats:
                case PawnRushSkillIds.BitingSkull:
                case PawnRushSkillIds.Genesis: UpdateLeaderGift(id, s, press, dt); break;
                case PawnRushSkillIds.Tithe: UpdateTithe(s, press, dt); break;
                case PawnRushSkillIds.HandBell: UpdateHandBell(s, press); break;
                case PawnRushSkillIds.Pole: UpdatePole(s, press, dt); break;
                case PawnRushSkillIds.Confession: UpdateBook(s, press, dt); break;
                case PawnRushSkillIds.Reliquary: UpdateBox(s, press, dt); break;
                case PawnRushSkillIds.AngelFeather: UpdateFeather(s, press, dt); break;
                case PawnRushSkillIds.SaintSandals: UpdateSandals(s, press, dt); break;
                default: UpdateLaidGift(id, s, press, dt); break;
            }
        }

        void SpendGift(int id)
        {
            SkillUses++;
            prayStrike = false;
            prayThing = null;
            if (prayGift == id) prayGift = 0;
        }

        void FinishGift(PawnRushSkillParams s)
        {
            prayThing = null;
            EndPlanSkill();
            StartCooldown(s.pray.CooldownNow(Loadout));
        }

        PrayerThing PrayThing(int id, RagdollPawn target, Vector3 at, Vector3 dir, float life, byte phase = 0)
        {
            var t = PrayerThings.Add(id, this, target, at, FlatDir(dir), life);
            t.phase = phase;
            PrayFx(PrayCast, target, at, t.dir, id);
            return t;
        }

        void PrayHitFx(PrayerThing t, RagdollPawn who, Vector3 at, Vector3 dir, float extra = 0f) =>
            PrayFx(PrayHit, who, at, dir, t.id, new Vector3(extra, t.uid, 0f));

        /// <summary>The next enemy to choose from the sky: they stand in the order of the race; +1 the one ahead.</summary>
        RagdollPawn NextFoe(RagdollPawn from, int step, RagdollPawn not = null)
        {
            var list = new List<RagdollPawn>();
            foreach (var e in All) if (e != not && PrayerFoe(e)) list.Add(e);
            if (list.Count == 0) return null;
            list.Sort((a, b) => RaceOf(a).CompareTo(RaceOf(b)));
            int i = list.IndexOf(from);
            if (i < 0) return list[list.Count - 1];
            return list[(i + step + list.Count) % list.Count];
        }

        /// <summary>The foremost enemies a skill can take now, the first of them first.</summary>
        List<RagdollPawn> LeadFoes(int most)
        {
            var list = new List<RagdollPawn>();
            foreach (var e in All) if (PrayerFoe(e)) list.Add(e);
            list.Sort((a, b) => RaceOf(b).CompareTo(RaceOf(a)));
            if (list.Count > most) list.RemoveRange(most, list.Count - most);
            return list;
        }

        /// <summary>Thrown so far that way (m), <paramref name="high"/> m up at the top of it.</summary>
        void PrayThrow(RagdollPawn e, Vector3 way, float far, float high, string cause)
        {
            Vector3 v = ThrowArc(way, far, high);
            SkillHit(e, v, true, cause);
            if (skillHitFloored) e.Launch(e.CcThrow4(v));
        }

        /// <summary>A blow to every enemy within <paramref name="reach"/> m of a place on the floor, above and below too, unless a
        /// wall is between: away from it they fly.</summary>
        int PrayBlast(Vector3 at, float reach, float far, float high, string cause, RagdollPawn not = null, float dizzy = 0f)
        {
            int hit = 0;
            foreach (var e in All)
            {
                if (e == not || !PrayerFoe(e)) continue;
                Vector3 to = e.bodies[0].position - at;
                if (to.magnitude > reach || !SeesFoe(at, e)) continue;
                PrayThrow(e, Flat(to).sqrMagnitude > 0.01f ? to : -RaceWay(at, e), far, high, cause);
                if (dizzy > 0f) e.GiveCc(Cc4.Dizzy, dizzy, this);
                hit++;
            }
            return hit;
        }

        /// <summary>One that is up against something no body passes: its speed into it taken off, and pushed back out.
        /// <paramref name="moving"/>: how fast the thing itself comes on (m/s).</summary>
        static void SoftWall(RagdollPawn e, Vector3 at, Vector3 outward, float reach, float moving = 0f)
        {
            float d = Vector3.Dot(e.bodies[0].position - at, outward);
            if (d >= reach) return;
            float have = Vector3.Dot(e.bodies[0].linearVelocity, outward), want = Mathf.Min((reach - d) * 8f, 5f) + Mathf.Max(0f, moving);
            if (have < want) e.AddVelocity(outward * (want - have));
        }

        static Rigidbody PrayBall(Vector3 at, float radius, float mass)
        {
            var go = new GameObject("Prayer ball");
            go.transform.position = at;
            var ball = go.AddComponent<SphereCollider>();
            ball.radius = radius;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.maxAngularVelocity = 40f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            foreach (var p in All)
                if (p != null && p.ownColliders != null)
                    foreach (var c in p.ownColliders)
                        if (c != null) Physics.IgnoreCollision(ball, c, true);
            return rb;
        }

        /// <summary>A thing is over (PrayerThings): whoever it still carries is let go, what it was made of is gone.</summary>
        public static void PrayerLetGo(PrayerThing t)
        {
            void Free(RagdollPawn p)
            {
                if (p != null && !p.NetworkPuppet && p.flight) p.EndFlight();
            }
            if ((t.id == PawnRushSkillIds.Greed && t.phase >= 1) || (t.id == PawnRushSkillIds.HeavenKey && t.phase >= 1)
                || t.id == PawnRushSkillIds.Reliquary) Free(t.target);
            if (t.id == PawnRushSkillIds.Skewer || t.id == PawnRushSkillIds.Reliquary) foreach (var p in t.crew) Free(p);
            if (t.id == PawnRushSkillIds.Reliquary && t.owner != null) t.owner.BoxLoose();
            if (t.body != null) Object.Destroy(t.body.gameObject);
            t.body = null;
        }

        // ---------------------------------------------------------------- chosen from the sky

        int prayTurn;

        void UpdateSkyGift(int id, PawnRushSkillParams s, bool press, bool confirm, bool cancel, float dt)
        {
            var n = s.pray;
            string name = PawnRushSkillBook.Name(id);
            switch (planPhase)
            {
                case PlanPhase.None:
                {
                    if (!press || !CanStartSkill()) return;
                    var first = FirstFoe();
                    if (first == null) { SkipNoTarget4(name); return; }
                    planPhase = PlanPhase.Aim;
                    planTime = 0f;
                    planNote = 0;
                    planTarget = first;
                    planPoint = first.FeetPoint;
                    planDir = AimFlat();
                    prayFirst = null;
                    prayTurn = 0;
                    SkillDetail = $"{name}: 고르는 중 (A·D 다른 적, 클릭 결정, 우클릭 취소)";
                    return;
                }
                case PlanPhase.Aim:
                {
                    planTime += dt;
                    if (cancel) { EndPlanSkill(); return; }   // (kept: he may choose again)
                    if (!PrayerFoe(planTarget)) planTarget = NextFoe(null, 1, prayFirst);
                    if (planTarget == null) { EndPlanSkill(); SkipNoTarget4(name); return; }
                    bool pointing = id == PawnRushSkillIds.SaintFinger && planNote == 1;
                    Vector3 look = AimFlat(), right = Vector3.Cross(Vector3.up, look);
                    float x = Vector3.Dot(skillMoveRaw, right), y = Vector3.Dot(skillMoveRaw, look);
                    int turn = x > 0.5f || y > 0.5f ? 1 : x < -0.5f || y < -0.5f ? -1 : 0;
                    if (!pointing && turn != 0 && turn != prayTurn) planTarget = NextFoe(planTarget, turn, prayFirst);
                    prayTurn = turn;
                    planPoint = planTarget.FeetPoint;
                    planDir = look;
                    if (!confirm && !press && planTime < n.skyPick) return;
                    if (planNote == 0 && (id == PawnRushSkillIds.FatePin || id == PawnRushSkillIds.SaintFinger))
                    {
                        var picked = planTarget;
                        if (id == PawnRushSkillIds.FatePin)
                        {
                            var second = NextFoe(picked, 1, picked);
                            if (second == null)
                            {
                                EndPlanSkill();
                                SkillDetail = "핀: 이을 적이 둘은 있어야 합니다";
                                return;
                            }
                            planTarget = second;
                        }
                        prayFirst = picked;
                        planNote = 1;
                        planTime = 0f;
                        PrayFx(PrayHit, picked, picked.Chest, look, 0f);
                        return;
                    }
                    var chosen = planTarget;
                    SpendGift(id);
                    CastSky(id, s, chosen, look);
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    planNote = 2;
                    SkillDetail = $"{name}: {chosen.DisplayName}";
                    return;
                }
                case PlanPhase.Active:
                    Watch(s, dt);
                    return;
            }
        }

        /// <summary>He stays in the sky for the first moments of it; a click brings him back.</summary>
        void Watch(PawnRushSkillParams s, float dt)
        {
            planTime += dt;
            bool light = prayThing != null && prayThing.id == PawnRushSkillIds.Genesis;
            if (light || prayThing != null && prayThing.id == PawnRushSkillIds.BitingSkull && prayThing.phase == 0) planPoint = prayThing.at;
            else if (planTarget != null) planPoint = planTarget.FeetPoint;
            float watch = light ? s.pray.genOpen + 4.2f : prayThing != null && prayThing.id == PawnRushSkillIds.Greed ? s.pray.greedWarn + 2.2f : s.pray.skyWatch;
            if (planTime < watch && !(planTime > 0.6f && prayStrike)) return;
            FinishGift(s);
        }

        void CastSky(int id, PawnRushSkillParams s, RagdollPawn v, Vector3 look)
        {
            var n = s.pray;
            Vector3 way = RaceWay(v.FeetPoint, v);
            switch (id)
            {
                case PawnRushSkillIds.Doves: PrayThing(id, v, v.HeadAt, way, n.doveFly); break;
                case PawnRushSkillIds.OwnPawns: PrayThing(id, v, v.FeetPoint + v.WantWay() * n.pawnsAhead, v.WantWay(), n.pawnsSeconds, 1); break;
                case PawnRushSkillIds.SinWeight:
                {
                    var t = PrayThing(id, v, v.FeetPoint - FlatDir(v.facing) * 0.9f + Vector3.up * 3f, way, n.sinSeconds, 1);
                    t.body = PrayBall(t.at, 0.38f, n.sinMass);
                    break;
                }
                case PawnRushSkillIds.FatePin:
                    PrayThing(id, prayFirst, prayFirst != null ? prayFirst.Chest : v.Chest, way, 0.5f).other = v;
                    break;
                case PawnRushSkillIds.BackBell: PrayThing(id, v, v.Chest, way, n.backWait); break;
                case PawnRushSkillIds.SaintFinger:
                    PrayThing(id, v, v.FeetPoint, look, n.fingerSeconds, 1);
                    foreach (var e in LeadFoes(6))   // (and everyone about him runs along)
                        if (e != v && (e.FeetPoint - v.FeetPoint).magnitude <= n.fingerCrowd) PrayThing(id, e, e.FeetPoint, look, n.fingerSeconds, 1);
                    break;
                case PawnRushSkillIds.Skewer: PrayThing(id, null, v.Chest - look * n.skewerLong * 0.5f, look, 0f).size = n.skewerLong; break;
            }
        }

        Vector3 HeadAt => bodies[(int)BodyId.Head].position;

        /// <summary>The way a piece wants to go: its keys', else its run's.</summary>
        Vector3 WantWay() => Flat(skillMoveRaw).sqrMagnitude > 0.04f ? FlatDir(skillMoveRaw) : RunWay(this);

        // ---------------------------------------------------------------- by itself, on the foremost enemy

        void UpdateLeaderGift(int id, PawnRushSkillParams s, bool press, float dt)
        {
            var n = s.pray;
            if (planPhase != PlanPhase.None) { Watch(s, dt); return; }
            if (!press || !CanStartSkill()) return;
            var v = FirstFoe();
            if (v == null) { SkipNoTarget4(PawnRushSkillBook.Name(id)); return; }
            SpendGift(id);
            Vector3 way = RaceWay(v.FeetPoint, v);
            PrayerThing t = null;
            switch (id)
            {
                case PawnRushSkillIds.Greed:
                {
                    // The foremost three, one a moment after the other.
                    var lead = LeadFoes(n.greedMany);
                    for (int i = lead.Count - 1; i >= 0; i--) t = PrayThing(id, lead[i], lead[i].HeadAt, way, n.greedWarn + 0.3f * i);
                    break;
                }
                case PawnRushSkillIds.Genesis: t = StartGenesis(n, v, way); break;
                case PawnRushSkillIds.ChurchGate:
                    t = PrayThing(id, v, LandAhead(v.FeetPoint, way, n.gateAhead), way, n.gateSeconds);
                    t.size = n.gateWide;
                    break;
                case PawnRushSkillIds.Congrats:
                    t = PrayThing(id, null, v.FeetPoint, way, n.winWait);
                    t.size = RaceOf(v);
                    break;
                case PawnRushSkillIds.BitingSkull:
                    t = PrayThing(id, v, FeetPoint + AimFlat() * 0.8f + Vector3.up * 0.3f, AimFlat(), 14f);
                    break;
            }
            SkillDetail = id == PawnRushSkillIds.Congrats ? "축하합니다!: 다음 구간의 1등을 기다립니다" : $"{PawnRushSkillBook.Name(id)}: {v.DisplayName}";
            planPhase = PlanPhase.Active;
            planTime = 0f;
            planNote = 2;
            planTarget = v;
            planPoint = v.FeetPoint;
            planDir = way;
            prayThing = t;
            if (id == PawnRushSkillIds.Congrats) FinishGift(s);   // (nothing to see yet: the corner shows it when it comes)
        }

        // ---------------------------------------------------------------- the great bell, steered from the sky

        void UpdateBellGift(PawnRushSkillParams s, bool press, float dt)
        {
            var n = s.pray;
            if (planPhase == PlanPhase.None)
            {
                if (!press || !CanStartSkill()) return;
                var v = FirstFoe();
                if (v == null) { SkipNoTarget4("대종 굴리기"); return; }
                SpendGift(PawnRushSkillIds.GreatBell);
                Vector3 way = RaceWay(v.FeetPoint, v);
                Vector3 floor = LandAhead(v.FeetPoint, way, n.bellAhead);
                var t = PrayThing(PawnRushSkillIds.GreatBell, null, floor + Vector3.up * (n.bellRadius + 9f), -way, 4f);
                t.size = n.bellRadius;
                t.body = PrayBall(t.at, n.bellRadius, 400f);
                planPhase = PlanPhase.Active;
                planTime = 0f;
                planNote = 3;
                planTarget = null;
                planPoint = floor;
                planDir = -way;
                prayThing = t;
                SkillDetail = "대종 굴리기: A·D로 굴러가는 길을 바꿉니다";
                return;
            }
            planTime += dt;
            if (prayThing == null || prayThing.over || !PrayerThings.All.Contains(prayThing)) { FinishGift(s); return; }
            planPoint = prayThing.at;
            planDir = prayThing.dir;
            Vector3 side = Vector3.Cross(Vector3.up, prayThing.dir);
            prayThing.clock2 = Mathf.Clamp(Vector3.Dot(skillMoveRaw, side), -1f, 1f);
        }

        // ---------------------------------------------------------------- the pole

        float poleWait, poleStrike;
        readonly Dictionary<RagdollPawn, float> poleMet = new Dictionary<RagdollPawn, float>();

        /// <summary>The pole's hits so far, and whether it is held across now or coming down (planNote, on every PC).</summary>
        public int PoleHitsMade => PrayerInUse == PawnRushSkillIds.Pole ? planNote & 15 : 0;
        public bool PoleAcross => PrayerInUse == PawnRushSkillIds.Pole && (planNote & 16) != 0;

        void UpdatePole(PawnRushSkillParams s, bool press, float dt)
        {
            var n = s.pray;
            if (planPhase == PlanPhase.None)
            {
                if (!press || !CanStartSkill()) return;
                SpendGift(PawnRushSkillIds.Pole);
                planPhase = PlanPhase.Active;
                planTime = poleWait = poleStrike = 0f;
                planNote = 0;
                planTarget = null;
                planDir = AimFlat();
                poleMet.Clear();
                SkillDetail = "봉: 누르고 있으면 가로로 막고, 클릭하면 머리를 때립니다";
                PrayFx(PrayCast, null, Chest, planDir, PawnRushSkillIds.Pole);
                return;
            }
            planTime += dt;
            poleWait -= dt;
            bool strike = prayStrike;
            prayStrike = false;
            int hits = planNote & 15;
            bool across = PrayKeyDown(cdSlot) && poleStrike <= 0f && planTime > 0.15f;
            Vector3 aim = AimFlat();
            if (strike && poleWait <= 0f)
            {
                poleStrike = 0.36f;
                poleWait = 0.55f;
                PrayFx(PraySwing, null, Chest, aim, PawnRushSkillIds.Pole);
            }
            if (poleStrike > 0f)
            {
                bool before = poleStrike > 0.2f;
                poleStrike -= dt;
                Face(aim);
                if (before && poleStrike <= 0.2f)
                {
                    var e = NearFoe(n.poleBonkReach, 75f, aim);
                    if (e != null)
                    {
                        Vector3 way = FlatDir(e.bodies[0].position - bodies[0].position);
                        e.GiveCc(Cc4.Dizzy, n.poleDizzy, this);
                        SkillHit(e, way * 1.6f, false, "봉");
                        e.Stagger(0.3f);
                        FeelHit(e, e.HeadAt, way, FeelHard);
                        hits++;
                        PrayFx(PrayBonk, e, e.HeadAt + Vector3.up * 0.2f, way, PawnRushSkillIds.Pole, new Vector3(hits, 0f, 0f));
                    }
                }
            }
            else if (across)
            {
                Face(aim);
                Vector3 side = Vector3.Cross(Vector3.up, aim), bar = bodies[0].position + aim * 0.75f;
                foreach (var e in All)
                {
                    if (!PrayerFoe(e)) continue;
                    Vector3 rel = e.bodies[0].position - bodies[0].position;
                    if (GapUp(e) > 0.5f || Mathf.Abs(Vector3.Dot(rel, side)) > 1.2f) continue;
                    float along = Vector3.Dot(rel, aim);
                    if (along < -0.1f || along > n.poleReach || !SeesFoe(e)) continue;
                    // By the neck: kept past the bar, and shoved on.
                    float mine = Vector3.Dot(bodies[0].linearVelocity, aim);
                    SoftWall(e, bar, aim, 0.45f, mine);
                    float have = Vector3.Dot(e.bodies[0].linearVelocity, aim), push = Mathf.Max(n.polePush, mine + 1.5f);
                    if (have < push) e.AddVelocity(aim * ((push - have) * Mathf.Min(1f, 12f * dt)));
                    if (poleMet.TryGetValue(e, out float last) && Time.time - last < 1.4f) continue;
                    poleMet[e] = Time.time;
                    e.Stagger(0.25f);
                    hits++;
                    PrayFx(PrayHit, e, Vector3.Lerp(Chest, e.HeadAt, 0.6f), aim, PawnRushSkillIds.Pole, new Vector3(hits, 0f, 0f));
                }
            }
            planNote = (byte)(Mathf.Min(hits, 15) | (across ? 16 : 0) | (poleStrike > 0f ? 32 : 0));
            planDir = aim;
            if (hits >= n.poleHits)
            {
                PrayFx(PrayBreak, null, Chest + aim * 0.6f, aim, PawnRushSkillIds.Pole);
                FinishGift(s);
            }
            else if (planTime >= n.poleSeconds) FinishGift(s);
        }

        bool PolePose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest)
        {
            if (poleStrike > 0f)
            {
                // Up over the head, then down with the whole body.
                float k = 1f - poleStrike / 0.36f;
                float down = Smooth01((k - 0.32f) / 0.2f);
                armL = Quaternion.Slerp(Quaternion.Euler(0f, 60f, -78f), Quaternion.Euler(0f, 98f, 26f), down);
                armR = Quaternion.Slerp(Quaternion.Euler(0f, -60f, 78f), Quaternion.Euler(0f, -98f, -26f), down);
                chest = Quaternion.Euler(Mathf.Lerp(-18f, 32f, down), 0f, 0f);
                return true;
            }
            if ((planNote & 16) != 0)
            {
                armL = PrayArm(true, 74f, -8f);
                armR = PrayArm(false, 74f, -8f);
                chest = Quaternion.Euler(16f, 0f, 0f);
                return true;
            }
            armR = PrayArm(false, 66f, 22f);
            armL = PrayArm(true, 92f, 4f);
            return true;
        }

        // ---------------------------------------------------------------- heights (stairs, slopes, ledges, jumps)

        /// <summary>How far one body is above or below the other, feet to head (m; 0 while they overlap): what a hand has to
        /// reach up or down, whatever floors the two stand on.</summary>
        float GapUp(RagdollPawn e)
        {
            float mine = bodies[0].position.y, his = e.bodies[0].position.y;
            return Mathf.Max(0f, Mathf.Max(his - standHeight - HeadAt.y, mine - standHeight - e.HeadAt.y));
        }

        /// <summary>In sight, chest to chest or, over the edge of a stair or a ledge, by the head.</summary>
        bool SeesFoe(RagdollPawn e) => InSight4(e) || ClearSight(HeadAt + Vector3.up * 0.2f, e.HeadAt + Vector3.up * 0.2f);

        /// <summary>The same from a thing at <paramref name="at"/> (its floor): a song goes over an edge.</summary>
        bool SeesFoe(Vector3 at, RagdollPawn e) => InSight4(at + Vector3.up * 0.9f, e) || ClearSight(at + Vector3.up * 2.6f, e.HeadAt + Vector3.up * 0.2f);

        /// <summary>The floor a laid thing lies on at a place near it: it follows a slope and stairs; where the floor breaks off
        /// or a wall stands, as high as the thing itself. The looks ask the same.</summary>
        public static Vector3 LaidFloor(PrayerThing t, Vector3 at)
        {
            float far = 0.5f + 0.9f * Flat(at - t.at).magnitude;
            at.y = t.at.y;
            return SkillInkKit.FloorUnder(at, far, out var floor) && Mathf.Abs(floor.y - at.y) <= far ? floor : at;
        }

        /// <summary>He stands on the floor the thing lies on.</summary>
        static bool OnLaid(PrayerThing t, RagdollPawn e)
        {
            Vector3 feet = e.FeetPoint;
            return Mathf.Abs(feet.y - LaidFloor(t, feet).y) <= 0.5f;
        }

        /// <summary>The nearest enemy before the bishop: in reach, within <paramref name="half"/> degrees of the way he aims, in
        /// sight; he reaches as far up and down (over his head, under his feet) as ahead.</summary>
        RagdollPawn NearFoe(float reach, float half, Vector3 aim)
        {
            RagdollPawn best = null;
            float near = reach;
            foreach (var e in All)
            {
                if (!PrayerFoe(e)) continue;
                Vector3 to = e.bodies[0].position - bodies[0].position;
                float d = Flat(to).magnitude;
                if (d > near || GapUp(e) > reach || (d > 0.5f && Vector3.Angle(Flat(to), aim) > half) || !SeesFoe(e)) continue;
                best = e;
                near = d;
            }
            return best;
        }

        // ---------------------------------------------------------------- the confession book

        void UpdateBook(PawnRushSkillParams s, bool press, float dt)
        {
            var n = s.pray;
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill()) return;
                    SkillUses++;
                    planPhase = PlanPhase.Windup;
                    planTime = 0f;
                    planNote = 0;
                    planTarget = null;
                    planDir = AimFlat();
                    SkillDetail = "고해성사책";
                    PrayFx(PraySwing, null, Chest, planDir, PawnRushSkillIds.Confession);
                    return;
                case PlanPhase.Windup:
                {
                    planTime += dt;
                    planDir = AimFlat();
                    Face(planDir);
                    if (planTime < n.bookSwing) return;
                    var v = NearFoe(n.bookReach, n.bookFront * 0.5f, planDir);
                    if (v == null || v.State != PawnState.Active)
                    {
                        // Nobody there: the book is still his (it is good for one hit, not for one try).
                        PrayFx(PrayMiss, null, Chest + planDir * 0.9f, planDir, PawnRushSkillIds.Confession);
                        EndPlanSkill();
                        SkillDetail = "고해성사책: 빗나감 (다시 쓸 수 있습니다)";
                        return;
                    }
                    SpendGift(PawnRushSkillIds.Confession);
                    Vector3 way = FlatDir(v.bodies[0].position - bodies[0].position);
                    prayThing = PrayThing(PawnRushSkillIds.Confession, v, Vector3.Lerp(FeetPoint, v.FeetPoint, 0.5f), way, n.bookSeconds);
                    PrayFx(PrayHit, v, v.HeadAt, way, PawnRushSkillIds.Confession);
                    FeelHit(v, v.HeadAt, way, FeelHard);
                    planTarget = v;
                    planPhase = PlanPhase.Active;
                    planTime = 0f;
                    SkillDetail = $"고해성사책: {v.DisplayName}에게 설교 중";
                    return;
                }
                case PlanPhase.Active:
                    planTime += dt;
                    if (prayThing != null && !prayThing.over && PrayerThings.All.Contains(prayThing))
                    {
                        if (press && planTime > 1.2f) prayThing.clock2 = 1f;   // (to the last word at once: StepBook)
                        return;
                    }
                    FinishGift(s);
                    return;
            }
        }

        // ---------------------------------------------------------------- the reliquary, the feather, the sandals

        void UpdateBox(PawnRushSkillParams s, bool press, float dt)
        {
            var n = s.pray;
            if (planPhase == PlanPhase.None)
            {
                if (!press || !CanStartSkill()) return;
                Vector3 look = AimFlat();
                var v = NearFoe(n.boxReach, 60f, look);
                if (v == null) { SkipNoTarget4("성물함"); return; }
                SpendGift(PawnRushSkillIds.Reliquary);
                prayThing = PrayThing(PawnRushSkillIds.Reliquary, v, v.bodies[0].position, look, 0.35f);
                v.StandUp();
                // There is room for more: whoever stands about him goes in with him.
                foreach (var e in LeadFoes(8))
                {
                    if (e == v || prayThing.crew.Count >= n.boxMany - 1) continue;
                    Vector3 to = e.bodies[0].position - bodies[0].position;
                    if (Flat(to).magnitude > n.boxReach || GapUp(e) > n.boxReach || (Flat(to).magnitude > 1f && Vector3.Angle(Flat(to), look) > 80f) || !SeesFoe(e)) continue;
                    prayThing.crew.Add(e);
                    e.StandUp();
                }
                planPhase = PlanPhase.Active;
                planTime = 0f;
                planTarget = v;
                planNote = 0;
                SkillDetail = $"성물함: {1 + prayThing.crew.Count}명을 담았습니다 (클릭: 쏟기)";
                return;
            }
            planTime += dt;
            planDir = AimFlat();
            var t = prayThing;
            if (t == null || t.over || !PrayerThings.All.Contains(t)) { FinishGift(s); return; }
            if (t.phase == 1 && prayStrike) t.clock2 = 1f;   // (poured out: PrayerStep)
            prayStrike = false;
        }

        void UpdateFeather(PawnRushSkillParams s, bool press, float dt)
        {
            var n = s.pray;
            if (planPhase == PlanPhase.None)
            {
                if (!press || !CanStartSkill()) return;
                SkillUses++;
                planPhase = PlanPhase.Windup;
                planTime = 0f;
                planTarget = null;
                planDir = AimFlat();
                return;
            }
            planTime += dt;
            planDir = AimFlat();
            Face(planDir);
            if (planTime < 0.25f) return;
            var v = NearFoe(n.featherReach, 70f, planDir);
            if (v == null)
            {
                PrayFx(PrayMiss, null, Chest + planDir * 0.9f, planDir, PawnRushSkillIds.AngelFeather);
                EndPlanSkill();
                return;
            }
            SpendGift(PawnRushSkillIds.AngelFeather);
            var t = PrayThing(PawnRushSkillIds.AngelFeather, v, v.HeadAt, planDir, 0f, 1);
            t.count = (byte)n.featherSneezes;
            t.clock = 0.7f;
            FinishGift(s);
        }

        void UpdateSandals(PawnRushSkillParams s, bool press, float dt)
        {
            var n = s.pray;
            if (planPhase == PlanPhase.None)
            {
                if (!press || !CanStartSkill()) return;
                var v = AimedFoe4(45f, 120f);
                if (v == null) { SkipNoTarget4("성자의 샌들"); return; }
                SpendGift(PawnRushSkillIds.SaintSandals);
                planPhase = PlanPhase.Recovery;
                planTime = 0f;
                planTarget = v;
                planDir = AimFlat();
                Face(planDir);
                PrayThing(PawnRushSkillIds.SaintSandals, v, Chest + planDir * 0.4f, planDir, n.sandalFly);
                return;
            }
            planTime += dt;
            if (planTime >= 0.3f) FinishGift(s);
        }

        // ---------------------------------------------------------------- laid on the floor

        void UpdateLaidGift(int id, PawnRushSkillParams s, bool press, float dt)
        {
            var n = s.pray;
            if (planPhase == PlanPhase.None)
            {
                if (!press || !CanStartSkill()) return;
                planPhase = PlanPhase.Windup;
                planTime = 0f;
                planNote = 0;
                planTarget = null;
                planDir = AimFlat();
                planPoint = AimFloor4(6f, true);
                return;
            }
            planTime += dt;
            if (planTime < 0.35f) return;
            SpendGift(id);
            Vector3 way = RaceWay(FeetPoint, this), at = planPoint;
            PrayerThing t;
            switch (id)
            {
                case PawnRushSkillIds.HolyOil:
                    t = PrayThing(id, null, at, way, n.oilSeconds);
                    t.size = n.oilWide;
                    break;
                case PawnRushSkillIds.LastCandles:
                    t = PrayThing(id, null, at, way, n.candleSeconds);
                    t.count = 3;
                    t.size = n.candleWide;
                    break;
                case PawnRushSkillIds.Flock:
                    t = PrayThing(id, null, at, way, n.sheepSeconds);
                    t.size = n.sheepRoam;
                    break;
                case PawnRushSkillIds.HeavenKey:
                    t = PrayThing(id, null, at, way, n.keySeconds);
                    t.size = n.keyHalf;
                    break;
                case PawnRushSkillIds.FakeHeaven:
                {
                    // Beside the way, on whichever side has a floor; it looks at those who come.
                    Vector3 side = Vector3.Cross(Vector3.up, way) * n.heavenSide;
                    Vector3 a = FloorUnder4(FeetPoint + side, FeetPoint.y), b = FloorUnder4(FeetPoint - side, FeetPoint.y);
                    bool right = Mathf.Abs(a.y - FeetPoint.y) <= Mathf.Abs(b.y - FeetPoint.y) && !SolidRay(Chest, side.normalized, n.heavenSide, out _);
                    t = PrayThing(id, null, right ? a : b, -way, n.heavenSeconds);
                    break;
                }
                case PawnRushSkillIds.Choir:
                    t = PrayThing(id, null, at, -way, n.choirSeconds);
                    t.size = n.choirRadius;
                    break;
                default:
                    t = PrayThing(id, null, at, way, n.organSeconds);
                    t.size = n.organLong;
                    break;
            }
            SkillDetail = $"{PawnRushSkillBook.Name(id)}: 두었습니다";
            FinishGift(s);
        }

        // ---------------------------------------------------------------- the things, every step (the host's)

        /// <summary>One step of a thing this bishop has made.</summary>
        internal void PrayerStep(PrayerThing t, PawnRushSkillParams s, float dt)
        {
            var n = s.pray;
            t.clock -= dt;
            switch (t.id)
            {
                case PawnRushSkillIds.Doves: StepDoves(t, n); break;
                case PawnRushSkillIds.Greed: StepGreed(t, n, dt); break;
                case PawnRushSkillIds.GreatBell: StepBell(t, n, dt); break;
                case PawnRushSkillIds.Choir: StepChoir(t, n, dt); break;
                case PawnRushSkillIds.Confession: StepBook(t, n); break;
                case PawnRushSkillIds.OwnPawns: StepOwnPawns(t, n, dt); break;
                case PawnRushSkillIds.SaintSandals: StepSandals(t, n); break;
                case PawnRushSkillIds.SinWeight: StepSin(t, n, dt); break;
                case PawnRushSkillIds.FatePin: StepPin(t, n); break;
                case PawnRushSkillIds.BackBell: StepBackBell(t, n, dt); break;
                case PawnRushSkillIds.SaintFinger:
                    if (t.target == null || t.age >= t.life || t.target.Floating) t.over = true;
                    else t.at = t.target.FeetPoint;
                    break;
                case PawnRushSkillIds.ChurchGate: StepGate(t, n, dt); break;
                case PawnRushSkillIds.Congrats: StepCongrats(t, n); break;
                case PawnRushSkillIds.Skewer: StepSkewer(t, n, dt); break;
                case PawnRushSkillIds.BitingSkull: StepSkull(t, n, dt); break;
                case PawnRushSkillIds.HolyOil: StepOil(t, n); break;
                case PawnRushSkillIds.AngelFeather: StepFeather(t, n); break;
                case PawnRushSkillIds.LastCandles: StepCandles(t, n); break;
                case PawnRushSkillIds.Flock: StepFlock(t, n); break;
                case PawnRushSkillIds.HeavenKey: StepKey(t, n); break;
                case PawnRushSkillIds.FakeHeaven: StepHeaven(t, n, dt); break;
                case PawnRushSkillIds.Organ: StepOrgan(t, n); break;
                case PawnRushSkillIds.Reliquary: StepBox(t, n); break;
                case PawnRushSkillIds.Genesis: StepGenesis(t, n); break;
                case PawnRushSkillIds.Tithe: StepTithe(t, n); break;
                case PawnRushSkillIds.HandBell: StepHandBell(t, s, dt); break;
                default: t.over = true; break;
            }
        }

        // 비둘기 떼: they fly in, sit on the head six seconds, peck and flap; a dive or the water sends them off.
        void StepDoves(PrayerThing t, PrayerNumbers n)
        {
            var v = t.target;
            if (v == null || v.SkillUntargetable) { t.over = true; return; }
            t.at = v.HeadAt;
            if (t.phase == 0)
            {
                if (t.age < t.life) return;
                t.Go(1, n.doveSeconds);
                t.clock = 0.35f;
                PrayHitFx(t, v, v.HeadAt, Vector3.up);
                return;
            }
            if (t.age >= t.life || v.Diving || v.Floating) { t.over = true; return; }
            if (t.clock > 0f || v.State != PawnState.Active) return;
            t.clock = n.dovePeck * Random.Range(0.7f, 1.3f);
            Vector2 r = Random.insideUnitCircle.normalized;
            Vector3 push = new Vector3(r.x, 0f, r.y);
            v.AddVelocity(push * n.dovePush);
            PrayHitFx(t, v, v.HeadAt, push, 1f);
        }

        // 욕심의 벌: a warning over the head, up into the air, wound round with a golden rope, slammed down; he bounces, tied still,
        // and must hop till the rope gives. (Not flat: 납작이 is the knight's alone, dy 2026-12-30 22:41.)
        void StepGreed(PrayerThing t, PrayerNumbers n, float dt)
        {
            var v = t.target;
            if (v == null) { t.over = true; return; }
            if (t.phase == 0)
            {
                t.at = v.HeadAt;
                if (t.age < t.life) return;
                // (It cannot be got rid of: in the water, on an eagle or just risen again it waits for him.)
                if (v.Floating || v.SkillUntargetable || v.CurrentCc == Cc4.Frozen || v.flight) { t.age = t.life; return; }
                v.StandUp();
                t.from = v.bodies[0].position;
                float roof = SolidRay(t.from, Vector3.up, n.greedHigh + 1.4f, out var hit) ? Mathf.Max(0.4f, hit.distance - 1.4f) : n.greedHigh;
                t.size = roof;
                t.Go(1, n.greedRise);
                PrayHitFx(t, v, v.Chest, Vector3.up);
                return;
            }
            if (t.phase == 3)
            {
                // On the way down: the floor shakes where he lands, and those about him are thrown off.
                t.at = v.Chest;
                bool down = v.OnFloor || SolidRay(v.bodies[0].position, Vector3.down, v.standHeight + 0.25f, out _);
                if (t.age < 0.06f || (!down && t.age < t.life)) return;
                v.GiveCc(Cc4.BoundHop, n.greedHop, this, null, PawnRushSkillIds.Greed);
                PrayBlast(v.FeetPoint, n.greedWave, 6f, 2.4f, "욕심의 벌", v);
                PrayHitFx(t, v, v.FeetPoint, Vector3.down, 3f);
                t.Go(4, n.greedHop);
                t.count = 0;
                t.clock = 0f;
                return;
            }
            if (t.phase >= 4)
            {
                // "통! 통! 통!", each lower than the last, a little back each time; then he hops with the jump key.
                t.at = v.Chest;
                if (t.age >= t.life || v.Floating || (t.age > 0.3f && v.CurrentCc != Cc4.BoundHop)) { t.over = true; return; }
                if (t.count >= 3 || t.clock > 0f || !(v.OnFloor || v.Grounded)) return;
                Vector3 now = v.bodies[0].linearVelocity;
                float up = n.greedBounce * (1f - 0.25f * t.count);
                t.count++;
                t.clock = 0.3f;
                v.AddVelocity(Vector3.up * (up - now.y) - Flat(now) * 0.6f - RaceWay(v.FeetPoint, v) * 1.6f);
                PrayHitFx(t, v, v.FeetPoint, Vector3.up, 3f + t.count);
                return;
            }
            if (v.SkillUntargetable && !v.flight) { t.over = true; return; }
            if (t.phase == 1)
            {
                float k = Smooth01(t.age / Mathf.Max(0.1f, t.life));
                v.Fly(t.from + Vector3.up * t.size * k, Vector3.up * t.size / Mathf.Max(0.1f, t.life), 0f, default, 10f);
                t.at = v.Chest;
                if (t.age < t.life) return;
                t.Go(2, n.greedBind);
                t.dir = FlatDir(v.facing);
                PrayHitFx(t, v, v.Chest, Vector3.up, 1f);
                return;
            }
            // Wound up: three turns as the rope goes round, then a slow swing like a ham on a string.
            float wind = Mathf.Clamp01(t.age / 1.1f);
            float turn = 1080f * (1f - (1f - wind) * (1f - wind)) + (t.age > 1.1f ? 34f * Mathf.Sin((t.age - 1.1f) * 2.1f) : 0f);
            v.Face(Quaternion.AngleAxis(turn, Vector3.up) * t.dir);
            float sway = t.age > 1.1f ? 13f * Mathf.Sin((t.age - 1.1f) * 3.3f) : 0f;
            Vector3 bob = Vector3.up * (0.12f * Mathf.Sin(t.age * 2.6f)) + Vector3.Cross(Vector3.up, t.dir) * (0.16f * Mathf.Sin(t.age * 1.7f));
            v.Fly(t.from + Vector3.up * t.size + bob, Vector3.zero, sway, t.dir, 12f);
            t.at = v.Chest;
            if (t.age < t.life) return;
            v.EndFlight(Vector3.down * 17f);
            t.Go(3, 1.4f);
            PrayHitFx(t, v, v.Chest, Vector3.down, 2f);
        }

        // 대종 굴리기: down it comes ahead of the first enemy and rolls back along the way they came; the bishop leans it.
        void StepBell(PrayerThing t, PrayerNumbers n, float dt)
        {
            var rb = t.body;
            if (rb == null) { t.over = true; return; }
            t.at = rb.position;
            float r = n.bellRadius;
            bool floor = SolidRay(rb.position, Vector3.down, r + 0.35f, out _);
            if (t.phase == 0)
            {
                Vector3 v0 = rb.linearVelocity;
                rb.linearVelocity = new Vector3(0f, Mathf.Min(v0.y, -4f), 0f);
                if (!floor && t.age < t.life) return;
                t.Go(1, n.bellSeconds);
                t.from = rb.position;
                t.clock = 0.7f;
                t.vel = new Vector3(n.bellToll, 0f, 0f);   // (its x: until the next toll)
                BellToll(rb.position, n);
                PrayHitFx(t, null, rb.position + Vector3.down * r, Vector3.up);   // the first "댕!"
                rb.linearVelocity = Vector3.up * 3f;
                return;
            }
            // Back along the way the leader ran: the course's own way at this place, the other way round.
            var leader = FirstFoe();
            if (CourseSkills.RaceWay != null && leader != null)
            {
                Vector3 back = -RaceWay(rb.position, leader);
                t.dir = FlatDir(Vector3.RotateTowards(t.dir, back, 1.6f * dt, 0f));
            }
            Vector3 side = Vector3.Cross(Vector3.up, t.dir), vel = rb.linearVelocity;
            float speed = n.bellSpeed * Mathf.Clamp01(0.35f + t.age);
            Vector3 want = t.dir * speed + side * (t.clock2 * n.bellSteer);
            Vector3 flat = Vector3.MoveTowards(Flat(vel), want, (floor ? 30f : 8f) * dt);
            float up = vel.y;
            // Stuck against something: with a "댕!" it hops over it.
            if (t.clock <= 0f)
            {
                t.clock = 0.7f;
                bool stuck = Flat(rb.position - t.from).magnitude < 1.6f;
                t.from = rb.position;
                if (stuck && floor)
                {
                    up = 7.5f;
                    PrayHitFx(t, null, rb.position + Vector3.down * r, Vector3.up, 1f);
                }
            }
            rb.linearVelocity = new Vector3(flat.x, up, flat.z);
            rb.angularVelocity = Vector3.Cross(Vector3.up, flat) / r;
            if ((t.vel.x -= dt) <= 0f)
            {
                t.vel.x = n.bellToll;
                BellToll(rb.position, n);
                PrayHitFx(t, null, rb.position + Vector3.down * r, Vector3.up, 3f);
            }
            foreach (var e in All)
            {
                if (!PrayerFoe(e)) continue;
                Vector3 to = e.bodies[0].position - rb.position;
                if (to.magnitude > r + 0.5f) continue;
                if (t.seen.TryGetValue(e, out float last) && t.age - last < 1f) continue;
                t.seen[e] = t.age;
                Vector3 out1 = FlatDir(t.dir * 1.4f + FlatDir(to) * 0.8f);
                PrayThrow(e, out1, n.bellThrow, n.bellThrowHigh, "대종 굴리기");
                e.GiveCc(Cc4.Dizzy, n.bellDizzy, this);
                FeelHit(e, e.Chest, out1, FeelHard);
                PrayHitFx(t, e, Vector3.Lerp(rb.position, e.Chest, 0.8f), out1, 2f);
            }
            if (t.age >= t.life || rb.position.y < t.from.y - 30f) t.over = true;
        }

        /// <summary>One toll: the floor leaps, and every enemy near with it.</summary>
        void BellToll(Vector3 at, PrayerNumbers n)
        {
            foreach (var e in All)
            {
                if (!PrayerFoe(e) || e.State != PawnState.Active || !e.Grounded || (e.bodies[0].position - at).magnitude > n.bellTollReach || !SeesFoe(at + Vector3.down * n.bellRadius, e)) continue;
                e.AddVelocity(Vector3.up * n.bellTollHop - Flat(e.bodies[0].linearVelocity) * 0.6f);
                e.Stagger(0.45f);
            }
        }

        // 성가대: whoever comes within its circle stops and sings along, all out of breath at the end; and again if he lingers.
        void StepChoir(PrayerThing t, PrayerNumbers n, float dt)
        {
            for (int i = t.crew.Count - 1; i >= 0; i--)
            {
                var e = t.crew[i];
                bool sings = e != null && e.State == PawnState.Active && !e.Floating, more = e != null && t.seen.TryGetValue(e, out float until) && t.age < until;
                if (sings && more && t.age < t.life) continue;
                t.crew.RemoveAt(i);
                if (sings) e.GiveCc(Cc4.Tired, n.choirTired, this, null, PawnRushSkillIds.Choir);   // (sung to the end)
            }
            if (t.age >= t.life) { t.over = true; return; }
            if (t.age < 0.5f) return;
            foreach (var e in All)
            {
                if (!PrayerFoe(e) || t.crew.Contains(e) || e.State != PawnState.Active || t.crew.Count >= PrayerThing.CrewMost) continue;
                if (t.seen.TryGetValue(e, out float sung) && t.age < sung + n.choirAgain) continue;
                Vector3 to = e.FeetPoint - t.at;
                if (to.magnitude > n.choirRadius || e.CurrentCc == Cc4.Frozen || !SeesFoe(t.at, e)) continue;
                t.crew.Add(e);
                t.seen[e] = t.age + n.choirSing;
                e.Face(t.at - e.FeetPoint);
                Vector3 v = Flat(e.bodies[0].linearVelocity);
                e.AddVelocity(-v * 0.8f);
                PrayHitFx(t, e, e.HeadAt, FlatDir(to), t.crew.Count);
            }
        }

        // 고해성사책: the one hit and all who can hear it on their knees, the bishop preaching; a blow on him ends it. Preached to the
        // end, or cut short with the key, the last "왈!!" blows them all away.
        void StepBook(PrayerThing t, PrayerNumbers n)
        {
            if (t.phase == 1) { if (t.age >= t.life) t.over = true; return; }
            float shoved = (Flat(bodies[0].linearVelocity) - carryVel).magnitude;
            if (State != PawnState.Active || Floating || Staggered || BeingHeld || (t.age > 0.3f && shoved > 2.6f)) { t.over = true; return; }
            bool Lost(RagdollPawn p) => p == null || p.State != PawnState.Active || p.Floating || p.SkillUntargetable;
            for (int i = t.crew.Count - 1; i >= 0; i--) if (Lost(t.crew[i])) t.crew.RemoveAt(i);
            if (Lost(t.target))
            {
                if (t.crew.Count == 0) { t.over = true; return; }
                t.target = t.crew[0];
                t.crew.RemoveAt(0);
            }
            if (t.age > 0.35f)
                foreach (var e in All)
                {
                    if (e == t.target || t.crew.Contains(e) || t.crew.Count >= PrayerThing.CrewMost || !PrayerFoe(e) || e.State != PawnState.Active || !e.Grounded) continue;
                    if ((e.FeetPoint - FeetPoint).magnitude > n.bookCrowd || e.CurrentCc == Cc4.Frozen || !SeesFoe(e)) continue;
                    t.crew.Add(e);
                    PrayHitFx(t, e, e.HeadAt, FlatDir(e.FeetPoint - FeetPoint), 2f);
                }
            Face(FlatDir(t.target.bodies[0].position - bodies[0].position));
            if (t.age < 0.4f) AddVelocity(-Flat(bodies[0].linearVelocity) * 0.1f);
            Kneel(t.target);
            foreach (var e in t.crew) Kneel(e);
            t.at = Vector3.Lerp(FeetPoint, t.target.FeetPoint, 0.5f);
            if (t.age < t.life && (t.clock2 < 0.5f || t.age < 1.2f)) return;
            t.crew.Clear();
            t.target = null;
            PrayBlast(FeetPoint, n.bookBlow, n.bookThrow, 4f, "고해성사책", null, n.bookDizzy);
            t.Go(1, 0.9f);
            t.at = HeadAt;
            t.dir = FlatDir(facing);
            PrayHitFx(t, null, HeadAt, t.dir, 3f);
        }

        void Kneel(RagdollPawn e)
        {
            e.Face(FlatDir(bodies[0].position - e.bodies[0].position));
            e.AddVelocity(-Flat(e.bodies[0].linearVelocity) * 0.1f);
        }

        // 제 편에 막힌 비숍: six little pawns of his own colour, hand in hand before him wherever he turns.
        void StepOwnPawns(PrayerThing t, PrayerNumbers n, float dt)
        {
            var v = t.target;
            const int all = (1 << 6) - 1;
            if (v == null || v.SkillUntargetable || v.Floating || t.age >= t.life) { t.over = true; return; }
            if ((t.count & all) == all)
            {
                if (t.clock <= 0f) t.over = true;
                return;
            }
            t.dir = FlatDir(Vector3.RotateTowards(t.dir, v.WantWay(), 3.2f * dt, 0f));
            Vector3 want = v.FeetPoint + t.dir * n.pawnsAhead;
            Vector3 at = Vector3.MoveTowards(t.at, want, n.pawnsSpeed * dt);
            t.at = new Vector3(at.x, FloorUnder4(at, v.FeetPoint.y).y, at.z);
            Vector3 side = Vector3.Cross(Vector3.up, t.dir), rel = v.bodies[0].position - t.at;
            float across = Vector3.Dot(rel, side), along = Vector3.Dot(rel, t.dir);
            bool hard = v.Diving || v.shoveTimer > 0f || (v.State == PawnState.Ragdoll && Flat(v.bodies[0].linearVelocity).magnitude > 2.5f);
            for (int i = 0; i < 6; i++)
            {
                if ((t.count & (1 << i)) != 0 || Mathf.Abs(across - PawnSpot(i)) > 0.5f || along > 0.6f) continue;
                if (hard && along > -1f)
                {
                    t.count |= (byte)(1 << i);
                    t.clock = 1.4f;
                    PrayHitFx(t, v, t.at + side * PawnSpot(i) + Vector3.up * 0.4f, t.dir, i);
                    continue;
                }
                SoftWall(v, t.at, -t.dir, 0.55f);
            }
        }

        /// <summary>Where the i-th little pawn stands along their line (m from its middle).</summary>
        public static float PawnSpot(int i) => (i - 2.5f) * 0.62f;

        // 성자의 샌들: on his feet, walking the wrong way; a dive throws them off.
        void StepSandals(PrayerThing t, PrayerNumbers n)
        {
            var v = t.target;
            if (v == null || v.SkillUntargetable) { t.over = true; return; }
            if (t.phase == 0)
            {
                t.at = Vector3.Lerp(t.from, v.FeetPoint, t.age / Mathf.Max(0.05f, t.life)) + Vector3.up * (2.2f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t.age / Mathf.Max(0.05f, t.life))));
                if (t.age < t.life) return;
                t.Go(1, n.sandalSeconds);
                v.prayFace = FlatDir(v.facing);
                PrayHitFx(t, v, v.FeetPoint, Vector3.up);
                return;
            }
            t.at = v.FeetPoint;
            if (t.age >= t.life || v.Diving || v.Floating) t.over = true;
        }

        // 죄의 무게: an iron ball on a chain at the ankle, a real one: dragged on the flat, dragging him down a slope.
        void StepSin(PrayerThing t, PrayerNumbers n, float dt)
        {
            var v = t.target;
            var ball = t.body;
            if (v == null || ball == null || v.SkillUntargetable || v.Floating || t.age >= t.life) { t.over = true; return; }
            Vector3 ankle = v.FeetPoint + Vector3.up * 0.12f, d = ball.position - ankle;
            float far = d.magnitude;
            t.at = ball.position;
            if (far > n.sinChain + 7f)
            {
                // (Left behind by a respawn or a throw across the course.)
                ball.position = ankle + Vector3.up * 1.2f - FlatDir(v.facing) * 0.8f;
                ball.linearVelocity = Vector3.zero;
                return;
            }
            if (far <= n.sinChain || far < 1e-3f) return;
            Vector3 way = d / far;
            Vector3 mine = v.bodies[0].linearVelocity, its = ball.linearVelocity;
            float apart = Vector3.Dot(its - mine, way);
            t.clock = 0.15f;   // (taut: he walks at half his speed, PrayerKeys)
            if (apart > 0f) ball.linearVelocity = its - way * (apart * 0.75f);
            ball.linearVelocity -= way * Mathf.Min(6f, (far - n.sinChain) * 9f) * Mathf.Min(1f, 10f * dt);
            Vector3 flatWay = FlatDir(way);
            float pull = Vector3.Dot(its, flatWay), have = Vector3.Dot(mine, flatWay);
            if (pull > 1.4f && have < pull * 0.9f) v.AddVelocity(flatWay * (pull * 0.9f - have));   // down a slope the ball goes first
        }

        // 핀: joined by a ray of light; one moves over a metre, the other flies; and so on until the light goes out.
        void StepPin(PrayerThing t, PrayerNumbers n)
        {
            RagdollPawn a = t.target, b = t.other;
            if (a == null || b == null || a.SkillUntargetable || b.SkillUntargetable || a.Floating || b.Floating) { t.over = true; return; }
            t.at = a.Chest;
            if (t.phase == 0)
            {
                if (t.age < t.life) return;
                t.Go(1, n.pinSeconds);
                t.from = a.FeetPoint;
                t.vel = b.FeetPoint;
                return;
            }
            if (t.age >= t.life) { t.over = true; return; }
            if (t.clock > 0f) { t.clock2 = 1f; return; }
            if (t.clock2 > 0.5f)
            {
                // Joined still: where the two are now is where they must stay.
                t.clock2 = 0f;
                t.from = a.FeetPoint;
                t.vel = b.FeetPoint;
                return;
            }
            bool first = Strayed(a.FeetPoint - t.from, n.pinMove), second = Strayed(b.FeetPoint - t.vel, n.pinMove);
            if (!first && !second) return;
            var flung = first ? b : a;
            Vector3 way = -RaceWay(flung.FeetPoint, flung);
            PrayThrow(flung, way, n.pinThrow, 4.5f, "핀");
            PrayHitFx(t, flung, flung.Chest, way);
            t.clock = n.pinAgain;
        }

        /// <summary>Gone farther than he may: along the floor, or up or down (a climb or a fall; a jump is let pass).</summary>
        static bool Strayed(Vector3 d, float most) => Flat(d).magnitude > most || Mathf.Abs(d.y) > most + 1.2f;

        // 등 뒤의 종: everyone sees it but he; a mate close by takes it off; then it swallows him, and its stroke throws off the rest.
        void StepBackBell(PrayerThing t, PrayerNumbers n, float dt)
        {
            var v = t.target;
            if (v == null) { t.over = true; return; }
            t.at = t.phase == 0 ? v.Chest : v.FeetPoint;
            if (t.phase == 1)
            {
                if (t.age >= t.life || v.Floating) t.over = true;
                else v.AddVelocity(-Flat(v.bodies[0].linearVelocity) * Mathf.Min(1f, 12f * dt));
                return;
            }
            bool near = false;
            foreach (var p in All)
                if (p != null && p != v && v.IsAllyOf(p) && p.State == PawnState.Active && (p.bodies[0].position - v.bodies[0].position).magnitude < n.backMate) near = true;
            t.clock2 = near ? t.clock2 + dt : 0f;
            if (t.clock2 >= n.backMateTime) { t.over = true; return; }
            if (t.age < t.life) return;
            if (v.SkillUntargetable || v.Floating || v.State != PawnState.Active) { t.age = t.life; return; }
            t.Go(1, n.backHold);
            PrayBlast(v.FeetPoint, n.backWave, 6f, 2.6f, "등 뒤의 종", v);
            PrayHitFx(t, v, v.FeetPoint, Vector3.down);
        }

        // 성당 문: a great door across the leader's way; whoever it falls on bounces off its wood, dazed; one alone pushes long, two
        // far less. (Not flat: 납작이 is the knight's alone, dy 2026-12-30 22:41.)
        void StepGate(PrayerThing t, PrayerNumbers n, float dt)
        {
            if (t.age >= t.life) { t.over = true; return; }
            if (t.phase == 1) return;   // open for good
            if (t.age < 0.35f) return;
            Vector3 side = Vector3.Cross(Vector3.up, t.dir);
            if (t.vel.x < 0.5f)
            {
                t.vel.x = 1f;   // (landed)
                foreach (var e in All)
                {
                    if (!PrayerFoe(e)) continue;
                    Vector3 rel = e.bodies[0].position - t.at;
                    if (Mathf.Abs(Vector3.Dot(rel, side)) > n.gateWide * 0.5f || Mathf.Abs(Vector3.Dot(rel, t.dir)) > 1.1f || rel.y < -1f || rel.y > n.gateHigh) continue;
                    PrayThrow(e, -t.dir, n.gateThrow, 3.6f, "성당 문");
                    e.GiveCc(Cc4.Dizzy, n.gateDizzy, this, null, PawnRushSkillIds.ChurchGate);
                    PrayHitFx(t, e, e.HeadAt, -t.dir, 1f);
                }
            }
            int pushing = 0;
            foreach (var e in All)
            {
                if (!PrayerFoe(e)) continue;
                Vector3 rel = e.bodies[0].position - t.at;
                if (Mathf.Abs(Vector3.Dot(rel, side)) > n.gateWide * 0.5f || rel.y < -1f || rel.y > n.gateHigh) continue;
                float along = Vector3.Dot(rel, t.dir);
                if (!t.seen.ContainsKey(e)) t.seen[e] = along <= 0f ? -1f : 1f;
                float mine = t.seen[e];
                if (Mathf.Abs(along) > 1.4f) { t.seen[e] = along <= 0f ? -1f : 1f; continue; }
                SoftWall(e, t.at, t.dir * mine, 0.62f);
                if (mine < 0f && Mathf.Abs(along) < 1f && Vector3.Dot(e.skillMoveRaw, t.dir) > 0.3f) pushing++;
            }
            if (pushing > 0) t.clock2 += dt / (pushing > 1 ? n.gateTwo : n.gateAlone);
            t.count = (byte)Mathf.Clamp(t.clock2 * 200f, 0f, 200f);
            if (t.clock2 < 1f) return;
            t.phase = 1;
            PrayHitFx(t, null, t.at, t.dir);
        }

        // 축하합니다!: the first three enemies into the next section are made winners, and then dropped through the floor.
        void StepCongrats(PrayerThing t, PrayerNumbers n)
        {
            if (t.phase == 0)
            {
                if (t.age >= t.life || t.count >= n.winMany) { t.over = true; return; }
                int section = CourseSkills.SectionOf != null ? CourseSkills.SectionOf(t.from) : -1;
                foreach (var e in All)
                {
                    if (!PrayerFoe(e) || t.met.Contains(e) || e.State != PawnState.Active || !e.Grounded || t.count >= n.winMany) continue;
                    bool there = section >= 0 ? CourseSkills.SectionOf(e.FeetPoint) > section : RaceOf(e) > t.size + 9f;
                    if (!there) continue;
                    t.met.Add(e);
                    t.count++;
                    var win = PrayThing(PawnRushSkillIds.Congrats, e, e.FeetPoint, e.facing, n.winCheer, 1);
                    win.count = t.count;
                    PrayHitFx(win, e, e.HeadAt, Vector3.up, 10f + t.count);
                }
                return;
            }
            var v = t.target;
            if (v == null || v.Floating) { t.over = true; return; }
            if (t.phase == 1)
            {
                v.AddVelocity(-Flat(v.bodies[0].linearVelocity) * 0.1f);
                t.at = v.FeetPoint;
                if (t.age < t.life) return;
                Vector3 to = v.BackAlong(n.winBack, v.FeetPoint);
                PrayHitFx(t, v, v.FeetPoint, Vector3.down, 1f);
                v.Teleport(to + Vector3.up * (standHeight + 3f), v.facing);
                t.Go(2, 1.2f);
                return;
            }
            if (t.age >= t.life) t.over = true;
        }

        // 스큐어: a long candlestick across the course; all in its line are strung on it, must run as one, and are flung off it.
        void StepSkewer(PrayerThing t, PrayerNumbers n, float dt)
        {
            if (t.phase == 0)
            {
                float was = t.vel.x;
                t.vel.x += 30f * dt;
                t.at = t.from + t.dir * t.vel.x;
                foreach (var e in All)
                {
                    if (!PrayerFoe(e) || t.crew.Contains(e) || t.crew.Count >= Mathf.Min(n.skewerMany, PrayerThing.CrewMost) || e.CurrentCc == Cc4.Frozen) continue;
                    Vector3 rel = e.Chest - t.from;
                    float along = Vector3.Dot(rel, t.dir);
                    if (along < was - 0.5f || along > t.vel.x + 0.3f || Flat(rel - t.dir * along).magnitude > n.skewerWide) continue;
                    // Those on a stair, a ledge or in the air are caught too, unless a floor or a wall is between.
                    if (Mathf.Abs(rel.y) > n.skewerHigh || !ClearSight(t.from + t.dir * along, e.Chest)) continue;
                    t.crew.Add(e);
                    e.StandUp();
                    PrayHitFx(t, e, e.Chest, t.dir, t.crew.Count);
                }
                for (int i = 0; i < t.crew.Count; i++) CarryOn(t, i, t.at - t.dir * (0.6f + 0.8f * i), 14f);
                bool full = t.crew.Count > 0 && t.vel.x > Vector3.Dot(t.crew[0].Chest - t.from, t.dir) + 2.5f && t.vel.x > n.skewerLong * 0.62f;
                if (t.vel.x < n.skewerLong && !full) return;
                if (t.crew.Count == 0) { t.over = true; return; }
                Vector3 sum = Vector3.zero;
                foreach (var e in t.crew) sum += e.bodies[0].position;
                t.at = sum / t.crew.Count;
                t.vel = t.dir * 3f;   // (its x was the way flown)
                t.Go(1, n.skewerSeconds);
                return;
            }
            for (int i = t.crew.Count - 1; i >= 0; i--)
                if (t.crew[i] == null || t.crew[i].Floating || t.crew[i].SkillUntargetable) t.crew.RemoveAt(i);
            if (t.age >= t.life || t.crew.Count == 0)
            {
                foreach (var e in t.crew)
                {
                    e.EndFlight();
                    PrayThrow(e, Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * -RaceWay(e.FeetPoint, e), n.skewerThrow, 3f, "스큐어");
                    PrayHitFx(t, e, e.Chest, Vector3.up, 20f);
                }
                t.crew.Clear();
                t.over = true;
                return;
            }
            Vector3 want = Vector3.zero;
            foreach (var e in t.crew) want += Vector3.ClampMagnitude(Flat(e.skillMoveRaw), 1f);
            want = want / t.crew.Count * (5f * n.skewerSpeed);
            t.vel = Vector3.MoveTowards(t.vel, want, 9f * dt);
            if (!SolidRay(t.at, t.vel.normalized, 0.6f + t.vel.magnitude * dt, out _)) t.at += Flat(t.vel) * dt;
            float ground = FloorUnder4(t.at, t.at.y - standHeight).y;
            t.at.y = Mathf.MoveTowards(t.at.y, ground + standHeight + 0.04f, 5f * dt);
            for (int i = 0; i < t.crew.Count; i++) CarryOn(t, i, t.at + t.dir * (((t.crew.Count - 1) * 0.5f - i) * 0.8f), 14f);
        }

        void CarryOn(PrayerThing t, int i, Vector3 at, float gain)
        {
            var e = t.crew[i];
            float waddle = t.phase == 1 ? 9f * Mathf.Sin(t.age * 9f + i * 2.4f) : 0f;
            e.Fly(at + Vector3.up * (t.phase == 1 ? 0.05f * Mathf.Abs(Mathf.Sin(t.age * 9f + i * 2.4f)) : 0f), t.phase == 1 ? Flat(t.vel) : t.dir * 18f, waddle, t.dir, gain);
            if (t.phase == 1) e.Face(Vector3.Cross(Vector3.up, t.dir) * (i % 2 == 0 ? 1f : -1f));
        }

        // 물어뜯는 해골: rolls after the first enemy, bites, and goes over to whoever touches him; after ten seconds, bang.
        void StepSkull(PrayerThing t, PrayerNumbers n, float dt)
        {
            var v = t.target;
            if (t.phase == 0)
            {
                if (!PrayerFoe(v)) v = t.target = FirstFoe();
                if (v == null || t.age >= t.life) { t.over = true; return; }
                Vector3 to = v.FeetPoint + Vector3.up * 0.3f - t.at;
                float step = n.skullSpeed * dt;
                if (to.magnitude > 0.9f)
                {
                    Vector3 next = t.at + to.normalized * Mathf.Min(step, to.magnitude);
                    float ground = FloorUnder4(next, next.y - 0.3f).y + 0.3f;
                    if (Mathf.Abs(ground - next.y) < 1.2f && Mathf.Abs(to.y) < 0.4f + Flat(to).magnitude * 0.8f) next.y = Mathf.MoveTowards(t.at.y, ground, 9f * dt);
                    t.at = next;
                    t.dir = FlatDir(to);
                    return;
                }
                t.Go(1, n.skullFuse);
                t.clock = 0.6f;
                PrayHitFx(t, v, v.bodies[0].position, FlatDir(to));
                return;
            }
            if (v == null || v.SkillUntargetable || v.Floating) { t.over = true; return; }
            t.at = v.bodies[0].position - FlatDir(v.facing) * 0.32f;
            if (t.age >= t.life)
            {
                PrayThrow(v, -RaceWay(v.FeetPoint, v), n.skullThrow, 5.5f, "물어뜯는 해골");
                v.GiveCc(Cc4.Dizzy, 4f, this);
                PrayBlast(v.FeetPoint, n.skullBlast, n.skullThrow * 0.7f, 4f, "물어뜯는 해골", v, 3.5f);
                PrayHitFx(t, v, v.bodies[0].position, Vector3.up, 2f);
                t.over = true;
                return;
            }
            if (t.clock > 0f) return;
            foreach (var e in All)
            {
                if (e == null || e == v || e.SkillUntargetable || e.Floating || e.bodies == null) continue;
                if ((e.bodies[0].position - v.bodies[0].position).magnitude > n.skullPass) continue;
                t.target = e;
                t.clock = 0.7f;
                PrayHitFx(t, e, e.bodies[0].position, FlatDir(e.bodies[0].position - v.bodies[0].position), 1f);
                return;
            }
        }

        // 성유: slippery while on it; a sharp turn and he is down.
        void StepOil(PrayerThing t, PrayerNumbers n)
        {
            if (t.age >= t.life) { t.over = true; return; }
            foreach (var e in All)
            {
                if (!PrayerFoe(e) || !e.Grounded || e.State != PawnState.Active) continue;
                Vector3 rel = e.FeetPoint - t.at;
                if (Flat(rel).magnitude > n.oilWide * 0.5f || !OnLaid(t, e)) continue;
                if (e.CurrentCc != Cc4.Slippery || e.CcLeft < 0.25f) e.GiveCc(Cc4.Slippery, 1f, this);
                Vector3 v = Flat(e.bodies[0].linearVelocity), w = Flat(e.skillMoveRaw);
                if (v.magnitude < 1.8f || w.sqrMagnitude < 0.1f || Vector3.Angle(v, w) < n.oilTurn) continue;
                if (t.seen.TryGetValue(e, out float last) && t.age - last < 1.6f) continue;
                t.seen[e] = t.age;
                SkillHit(e, v.normalized * 2.5f + Vector3.up * 1.4f, true, "성유");
                PrayHitFx(t, e, e.FeetPoint, v.normalized);
            }
        }

        // 천사의 깃털: three sneezes, each throwing him back.
        void StepFeather(PrayerThing t, PrayerNumbers n)
        {
            var v = t.target;
            if (v == null || v.SkillUntargetable || v.Floating || t.count == 0) { t.over = true; return; }
            t.at = v.HeadAt;
            if (t.clock > 0f || v.State != PawnState.Active) return;
            t.clock = n.featherEvery;
            t.count--;
            Vector3 back = -FlatDir(v.facing), w = back * n.featherBack + Vector3.up * 2.6f;
            v.Launch(v.CcThrow4(w));
            PrayHitFx(t, v, v.HeadAt, -back, t.count);
        }

        // 마지막 촛불: each enemy who passes puts one out and is blown back by it; the third goes off with everyone near.
        void StepCandles(PrayerThing t, PrayerNumbers n)
        {
            if (t.age >= t.life || (t.count == 0 && t.clock <= 0f)) { t.over = true; return; }
            if (t.count == 0) return;
            Vector3 side = Vector3.Cross(Vector3.up, t.dir);
            foreach (var e in All)
            {
                if (!PrayerFoe(e) || t.met.Contains(e)) continue;
                Vector3 rel = e.bodies[0].position - t.at;
                float along = Vector3.Dot(rel, t.dir);
                bool near = Mathf.Abs(Vector3.Dot(rel, side)) < t.size * 0.5f + 0.3f && Mathf.Abs(rel.y) < 4f && Mathf.Abs(along) < 2.5f;
                if (!near) { t.seen.Remove(e); continue; }
                if (!t.seen.TryGetValue(e, out float was)) { t.seen[e] = along; continue; }
                t.seen[e] = along;
                if (was * along > 0f) continue;
                t.met.Add(e);
                t.count--;
                PrayHitFx(t, e, t.at + Vector3.up * 0.7f, t.dir, t.count);
                Vector3 back = -t.dir * Mathf.Sign(along);   // (to the side he came from)
                if (t.count > 0) { PrayThrow(e, back, n.candleThrow, 3f, "마지막 촛불"); continue; }
                t.clock = 1.2f;
                PrayThrow(e, back, n.candleLast, 5f, "마지막 촛불");
                e.GiveCc(Cc4.Dizzy, 4f, this);
                PrayBlast(t.at, n.candleBlast, n.candleLast * 0.8f, 4f, "마지막 촛불", e, 3f);
                return;
            }
        }

        // 양 떼: eight sheep loitering; who bumps into one bounces off, a dive rolls it away.
        void StepFlock(PrayerThing t, PrayerNumbers n)
        {
            if (t.age >= t.life) { t.over = true; return; }
            foreach (var e in All)
            {
                if (!PrayerFoe(e) || (e.State != PawnState.Active && !e.Diving)) continue;
                if (t.seen.TryGetValue(e, out float last) && t.age - last < 0.45f) continue;
                for (int i = 0; i < n.sheepCount && i < 8; i++)
                {
                    if ((t.count & (1 << i)) != 0) continue;
                    Vector3 sheep = SheepAt(t, i, t.age, out _), rel = e.bodies[0].position - sheep;
                    if (Flat(rel).magnitude > 0.85f) continue;
                    rel.y = e.bodies[0].position.y - LaidFloor(t, sheep).y;
                    if (rel.y < -0.4f || rel.y > 1.5f) continue;
                    t.seen[e] = t.age;
                    if (e.Diving)
                    {
                        t.count |= (byte)(1 << i);
                        PrayHitFx(t, e, e.bodies[0].position, FlatDir(-rel), 8 + i);
                        break;
                    }
                    Vector3 v = FlatDir(rel) * n.sheepBounce + Vector3.up * 4.6f;
                    e.Launch(e.CcThrow4(v));
                    e.Stagger(0.5f);
                    PrayHitFx(t, e, e.bodies[0].position, FlatDir(rel), i);
                    break;
                }
            }
        }

        /// <summary>Where the i-th sheep of a flock is at a time (feet; its floor: <see cref="LaidFloor"/>) and the way it looks:
        /// worked out, so every PC sees the same.</summary>
        public static Vector3 SheepAt(PrayerThing t, int i, float age, out Vector3 look)
        {
            float a = t.uid * 1.7f + i * 0.785f, r = t.size * (0.35f + 0.65f * Mathf.Repeat(i * 0.618f + 0.2f, 1f));
            float w = 0.22f + 0.05f * (i % 3), p = a + (i % 2 == 0 ? 1f : -1f) * w * age;
            Vector3 at = t.at + new Vector3(Mathf.Cos(p), 0f, Mathf.Sin(p)) * (r + 0.5f * Mathf.Sin(age * 0.6f + i));
            look = new Vector3(-Mathf.Sin(p), 0f, Mathf.Cos(p)) * (i % 2 == 0 ? 1f : -1f);
            return at;
        }

        // 천국의 열쇠: the floor opens like a door under an enemy on it, shuts, and throws him far back; three of them, one by one.
        void StepKey(PrayerThing t, PrayerNumbers n)
        {
            if (t.phase == 0)
            {
                if (t.age >= t.life) { t.over = true; return; }
                if (t.age < 0.6f) return;
                foreach (var e in All)
                {
                    if (!PrayerFoe(e) || !e.Grounded) continue;
                    Vector3 rel = e.FeetPoint - t.at;
                    if (Flat(rel).magnitude > n.keyHalf || !OnLaid(t, e)) continue;
                    t.target = e;
                    e.StandUp();
                    t.count++;
                    t.clock2 = t.life - t.age;   // (what is left of it for the next)
                    t.Go(1, n.keyHold);
                    PrayHitFx(t, e, t.at, Vector3.down);
                    return;
                }
                return;
            }
            var v = t.target;
            if (t.phase >= 2)
            {
                if (t.age < t.life) return;
                if (t.count >= n.keyMany) { t.over = true; return; }
                t.target = null;
                t.Go(0, Mathf.Max(6f, t.clock2));
                return;
            }
            if (v == null || v.SkillUntargetable && !v.flight) { t.Go(2, 0.7f); return; }
            v.Fly(t.at + Vector3.up * (standHeight + 0.05f), Vector3.zero, 0f, default, 12f);
            if (t.age < t.life) return;
            v.EndFlight(Vector3.zero);
            PrayThrow(v, -RaceWay(t.at, v), n.keyBack, n.keyThrow, "천국의 열쇠");
            PrayHitFx(t, v, t.at, Vector3.up, 1f);
            t.Go(2, 0.7f);
        }

        // 가짜 천국문: its light draws them in; out of the sky they come, far back.
        void StepHeaven(PrayerThing t, PrayerNumbers n, float dt)
        {
            if (t.age >= t.life) { t.over = true; return; }
            if (t.age < 0.6f) return;
            foreach (var e in All)
            {
                if (!PrayerFoe(e) || e.State != PawnState.Active) continue;
                Vector3 rel = e.bodies[0].position - (t.at + Vector3.up * 0.8f);
                if (t.seen.TryGetValue(e, out float last) && t.age - last < 4f) continue;
                float away = rel.magnitude;
                if (away < n.heavenPull && away > 0.6f && SeesFoe(t.at, e))
                {
                    // Harder the nearer; running with all his might he still gets away from its edge.
                    Vector3 to1 = -FlatDir(rel);
                    if (Vector3.Dot(e.bodies[0].linearVelocity, to1) < 6f) e.AddVelocity(to1 * (n.heavenSuck * Mathf.Lerp(1f, 0.45f, away / n.heavenPull) * dt));
                }
                if (Flat(rel).magnitude > 1.15f || rel.y < -1.8f || rel.y > 2.4f) continue;
                t.seen[e] = t.age;
                Vector3 to = e.BackAlong(n.heavenBack, t.at);
                float up = SolidRay(to + Vector3.up * 0.6f, Vector3.up, n.heavenHigh, out var hit) ? Mathf.Max(1.2f, hit.distance - 1.2f) : n.heavenHigh;
                PrayHitFx(t, e, e.Chest, t.dir);
                e.Teleport(to + Vector3.up * (standHeight + up), RaceWay(to, e));
                PrayHitFx(t, e, to + Vector3.up * up, Vector3.down, 1f);
            }
        }

        // 파이프 오르간: the floor is a keyboard; every key blows, and blows him up.
        void StepOrgan(PrayerThing t, PrayerNumbers n)
        {
            if (t.age >= t.life) { t.over = true; return; }
            if (t.age < 0.5f) return;
            Vector3 side = Vector3.Cross(Vector3.up, t.dir);
            foreach (var e in All)
            {
                if (!PrayerFoe(e) || (!e.Grounded && e.State == PawnState.Active)) continue;
                Vector3 rel = e.FeetPoint - t.at;
                float along = Vector3.Dot(rel, t.dir);
                if (Mathf.Abs(along) > n.organLong * 0.5f || Mathf.Abs(Vector3.Dot(rel, side)) > n.organWide * 0.5f || !OnLaid(t, e)) continue;
                if (t.seen.TryGetValue(e, out float last) && t.age - last < 0.4f) continue;
                t.seen[e] = t.age;
                int key = Mathf.Clamp(Mathf.FloorToInt((along / n.organLong + 0.5f) * OrganKeys), 0, OrganKeys - 1);
                float up = Mathf.Sqrt(2f * Gravity4 * n.organHigh) * Random.Range(0.85f, 1.1f);
                Vector3 v = -RaceWay(e.FeetPoint, e) * n.organBack + side * Random.Range(-1.8f, 1.8f);
                e.Launch(e.CcThrow4(v + Vector3.up * up));
                PrayHitFx(t, e, LaidFloor(t, t.at + t.dir * ((key + 0.5f) / OrganKeys - 0.5f) * n.organLong), Vector3.up, key);
            }
        }

        public const int OrganKeys = 10;

        // 성물함: in they go, carried over the bishop's head with only the legs out, and poured out far off where he likes.
        void StepBox(PrayerThing t, PrayerNumbers n)
        {
            for (int i = t.crew.Count - 1; i >= 0; i--) if (t.crew[i] == null || t.crew[i].SkillUntargetable && !t.crew[i].flight || t.crew[i].Floating) t.crew.RemoveAt(i);
            var v = t.target;
            if (v == null || v.SkillUntargetable && !v.flight || v.Floating)
            {
                if (t.crew.Count == 0) { t.over = true; return; }
                t.target = v = t.crew[0];
                t.crew.RemoveAt(0);
            }
            Vector3 over = HeadAt + Vector3.up * 1.05f;
            bool lost = State != PawnState.Active || Floating || PrayerInUse != PawnRushSkillIds.Reliquary;
            int all = 1 + t.crew.Count;
            RagdollPawn At(int i) => i == 0 ? v : t.crew[i - 1];
            // Side by side in the one box.
            Vector3 Spot(int i) => over + Quaternion.Euler(0f, 360f * i / Mathf.Max(1, all) + 90f, 0f) * FlatDir(facing) * (all > 1 ? 0.26f : 0f) + Vector3.up * (0.06f * i);
            if (t.phase == 0)
            {
                if (lost) { t.over = true; return; }
                float k = Mathf.Clamp01(t.age / Mathf.Max(0.05f, t.life));
                for (int i = 0; i < all; i++)
                {
                    var e = At(i);
                    if (!t.seen.ContainsKey(e)) { t.seen[e] = 0f; boxFrom[e] = e.bodies[0].position; BoxPass(e); }
                    e.Fly(Vector3.Lerp(boxFrom.TryGetValue(e, out var from) ? from : t.from, Spot(i), k), Vector3.zero, 180f * k, facing, 18f);
                }
                t.at = over;
                if (k >= 1f)
                {
                    t.Go(1, n.boxSeconds);
                    PrayHitFx(t, v, over, Vector3.down);
                }
                return;
            }
            t.at = over;
            for (int i = 0; i < all; i++) At(i).Fly(Spot(i), Flat(bodies[0].linearVelocity), 180f, Quaternion.Euler(0f, 40f * i, 0f) * facing, 20f);
            if (!lost && t.clock2 < 0.5f && t.age < t.life) return;
            // Poured out: ahead when he asks for it, where he stands when he falls or it can hold them no longer.
            Vector3 way = AimFlat();
            for (int i = 0; i < all; i++)
            {
                var e = At(i);
                e.EndFlight();
                Vector3 to = Quaternion.Euler(0f, (i - (all - 1) * 0.5f) * 14f, 0f) * way, w = lost ? Vector3.up * 1.5f + to : ThrowArc(to, n.boxThrow, 3.2f);
                SkillHit(e, w, true, "성물함");
                if (skillHitFloored || !lost) e.Launch(e.CcThrow4(w));
                if (!lost) e.GiveCc(Cc4.Dizzy, 3.5f, this);
            }
            boxFrom.Clear();
            PrayHitFx(t, v, over, way, 1f);
            t.over = true;
        }

        readonly Dictionary<RagdollPawn, Vector3> boxFrom = new Dictionary<RagdollPawn, Vector3>();
        readonly Dictionary<RagdollPawn, float> boxPass = new Dictionary<RagdollPawn, float>();   // (since when out of it, -1: still in)

        /// <summary>Into the box and out of it they go past the bishop and past each other: bumping into him on the way they knocked him over,
        /// and it all fell out at once.</summary>
        void BoxPass(RagdollPawn e)
        {
            IgnorePiece(e, true);
            foreach (var o in boxPass.Keys) if (o != null && o != e) o.IgnorePiece(e, true);
            boxPass[e] = -1f;
        }

        /// <summary>...and bump into one another again once they are apart.</summary>
        void StepBoxPass(float dt, bool all = false)
        {
            if (boxPass.Count == 0) return;
            foreach (var e in new List<RagdollPawn>(boxPass.Keys))
            {
                float since = boxPass[e];
                if (since < 0f && !all) continue;
                if (e != null && e.bodies != null && !all)
                {
                    boxPass[e] = since += dt;
                    bool near = (e.bodies[0].position - bodies[0].position).magnitude < 1f;
                    foreach (var o in boxPass.Keys) near |= o != null && o != e && o.bodies != null && (o.bodies[0].position - e.bodies[0].position).magnitude < 0.9f;
                    if (near && since < 2.5f) continue;
                }
                boxPass.Remove(e);
                if (e == null || e.bodies == null) continue;
                IgnorePiece(e, false);
                foreach (var o in boxPass.Keys) if (o != null) o.IgnorePiece(e, false);
            }
        }

        void BoxLoose()
        {
            foreach (var e in new List<RagdollPawn>(boxPass.Keys)) if (boxPass[e] < 0f) boxPass[e] = 0f;
        }
    }
}
