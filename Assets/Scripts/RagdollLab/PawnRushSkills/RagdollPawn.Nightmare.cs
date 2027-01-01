using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// N-궁 나이트메어 (KNIGHTMARE; JY-skill-lab, 2026-11-22, Docs/Skills/PAWN_RUSH_SKILL_KITS.md 6.2): the only piece that
    /// jumps over heads, the fork and the knight's tour - for 10 s (×1.5 15, ×2 20) the knight leaps from head to head.
    ///
    ///   aim      the camera's look on the floor within the leap's reach; on an enemy's red mark (within 4 m of it, open
    ///            sky over it) it fastens on that enemy. Under a roof or a bridge there is nowhere to come down.
    ///   leap     the left click: high (7 m + 0.14 m a metre) and long; the first 40 m, after a stomp 60 m, after two in a
    ///            row 80 m. In the air the move keys shift the landing up to 7 m; fastened, the landing follows its enemy
    ///            until the last 0.5 s (the red circle every screen sees: a quick enemy can still get out).
    ///   land     every enemy within 3 m of the landing is stomped (two or more: a fork, all of them): 2 s flat, then
    ///            thrown 15 m back. A stomp lengthens the next leap; an empty landing takes it back to 40 m. On a head the
    ///            knight stands on it (up to 1.2 s) until the next click. An enemy is stomped once an ultimate.
    ///   end      its time out (a leap in the air comes down first): the judgement by how many it stomped.
    ///
    /// planNote: the level (0..2: 40, 60, 80 m), and NmBlocked, NmSnapped, NmFlying, NmRiding. planPoint the aimed or
    /// landing floor point, planTarget the enemy it is fastened on. Not seen in Unity yet.
    ///
    /// Sword Fight (R1038 ②): a stomped piece is not floored by the floor the knight coming down on it pushes it into
    /// (NmPressed) and is thrown off as a body (NmFling) - since ② 다듬기 2 (사용자 12-09 "밟는 순간 바로 날려야 해") the moment
    /// it is stomped: no squash, and no standing on its head. Its aim and landing stay on the board (qdZone), and the
    /// fastening is made for pieces that run (사용자 "온라인에서는 움직이면서 궁극기를 써야하니까 맞추기가 상당히 어려울 거
    /// 같아"): the look itself fastens too (nmAssist), a fastened landing holds on (nmHoldOn), leads its enemy's run
    /// (nmLead) and lets it get a little farther (nmCatch). Pawn Rush as it was.
    /// </summary>
    public partial class RagdollPawn
    {
        public const byte NmLevelMask = 3, NmBlocked = 4, NmSnapped = 8, NmFlying = 16, NmRiding = 32;

        int nmLevel;
        bool nmFlying;
        float nmRideLeft;
        Vector3 nmBase, nmOffset;
        static readonly List<RagdollPawn> nmScratch = new List<RagdollPawn>();

        /// <summary>R1038 (사용자 "상대한테 내려 찍을 때 캔슬이 돼"): the ultimate carries the knight's body - through the air onto a
        /// head, and standing on it - so a bump with a piece then is no hit (SkillShielded) and neither is a wall in the way
        /// (OnPartCollision); what the landing does to the pieces under it is the stomp's own rule. A skill or a sword hit that
        /// floors it still cuts it, as before.</summary>
        bool NmCarried => nmFlying || nmRideLeft > 0f;

        /// <summary>R1038: how long after the knight comes down (onto the floor, or off the head it stood on) a bump is still the
        /// ultimate's - it comes down among the pieces it stomped, or falls off the one under it.</summary>
        const float NmLandGrace = 0.8f;

        /// <summary>R1038: a piece this knight's 나이트메어 stomped is the ultimate's to its end - flattened under the knight, then
        /// thrown off from under it when the squash ends (Sword Fight: thrown at once, ② 다듬기 2): a bump between the two
        /// floors neither of them.</summary>
        bool NmStomped(RagdollPawn other) => other != null && planPhase != PlanPhase.None
                                             && activeSkill == PawnRushSkillIds.Nightmare && driveHit.Contains(other);

        /// <summary>R1038 ② (사용자 12-09 "나이트가 상대한테 쓰면 상대가 날라가야 하는데 그 자리에서 넘어져"; Sword Fight): until this
        /// moment the knight's body is on this piece - coming down onto its head - so the floor it is pressed into floors it
        /// no more than the knight does (OnPartCollision). It used to go down there before the stomp, and a piece lying then
        /// was never thrown: now it stands until the stomp throws it (NmFling).</summary>
        float nmPressedUntil;
        bool NmPressed => Time.time < nmPressedUntil;

        /// <summary>R1038 ②: how long before the hips come down the knight's legs are already on what is under it (s).</summary>
        const float NmPressAhead = 0.3f;

        /// <summary>R1038 ②: how high over its start the thrown piece's hips go (m, and 5 cm more a metre thrown).</summary>
        const float NmFlingRise = 0.8f;

        /// <summary>The leap's reach at a level (0 the first, 1 after a stomp, 2 after two in a row).</summary>
        public static float NmRange(PawnRushSkillParams s, int level) => level <= 0 ? s.nmRange0 : level == 1 ? s.nmRange1 : s.nmRange2;

        /// <summary>
        /// Where the knight would come down (the host's rule, and the knight's own screen's from the same look): the floor
        /// point the camera looks at within <paramref name="reach"/>, fastened onto a standing enemy within nmSnap of it
        /// (within reach, open sky over it, not in <paramref name="skip"/>). <paramref name="blocked"/>: no sky over the
        /// point (nowhere to come down).
        /// R1038 ② 다듬기 2 (Sword Fight; 사용자 12-09 "판 밖에도 예고가 그려지며 판 안에서만 그려지게", "온라인에서는 움직이면서
        /// 궁극기를 써야하니까 맞추기가 상당히 어려울 거 같아"): the point kept on the board (qdZone: a look past its edge comes
        /// to the edge, as the queen's dive does), no enemy off it fastened on, and an enemy within nmAssist° of the look
        /// itself fastened on too - a glance at a running piece from a running knight misses its feet on the floor by more
        /// than a square far more often than it misses the piece - whichever way it is nearer counting; <paramref name="keep"/>
        /// (the one fastened on a moment ago) holds on a little longer, so the mark does not flicker between two. Pawn Rush
        /// as it was.
        /// </summary>
        public static Vector3 NmAim(RagdollPawn knight, Vector3 aim, float reach, PawnRushSkillParams s, ICollection<RagdollPawn> skip,
                                    out RagdollPawn snapped, out bool blocked, RagdollPawn keep = null)
        {
            snapped = null;
            blocked = false;
            if (knight == null || s == null) return Vector3.zero;
            Vector3 point = DriveAimPoint(knight, aim, reach, out _), me = knight.FeetPoint;
            bool zoned = QdZoned(s), assist = s.nmAssist > 0f && aim.sqrMagnitude > 1e-6f;
            if (zoned) point = QdZoneAim(s, point);
            Vector3 eye = assist ? DriveEye(knight, aim) : Vector3.zero, look = assist ? aim.normalized : Vector3.zero;
            // How near the aim each one is: 0 on it, 1 at the edge - its feet from the floor point over nmSnap, or (Sword Fight)
            // the look's angle from its hips or feet over nmAssist.
            float best = 1f;
            foreach (var e in All)
            {
                if (!knight.UltFoe(e) || skip != null && skip.Contains(e)) continue;
                Vector3 feet = e.FeetPoint;
                if (Flat(feet - me).magnitude > reach + s.nmSnap) continue;
                if (zoned && (!s.qdZone.Contains(new Vector2(feet.x, feet.z)) || feet.y < s.qdZoneY - 1f || QdAtStatue(s, feet, 0f, out _))) continue;
                float near = Mathf.Abs(feet.y - point.y) > 4f ? float.MaxValue : Flat(feet - point).magnitude / Mathf.Max(0.01f, s.nmSnap);
                if (assist)
                {
                    float angle = Mathf.Min(Vector3.Angle(look, e.bodies[0].position - eye), Vector3.Angle(look, feet - eye));
                    near = Mathf.Min(near, angle / s.nmAssist);
                    if (e == keep) near *= 0.7f;
                }
                if (near > best) continue;
                if (!SkyOver(feet, s.nmSky)) continue;
                best = near;
                snapped = e;
            }
            if (snapped != null) return snapped.FeetPoint;
            blocked = !SkyOver(point, s.nmSky);
            return point;
        }

        void UpdateNightmare(PawnRushSkillParams s, bool press, float dt)
        {
            switch (planPhase)
            {
                case PlanPhase.None:
                    if (!press || !CanStartSkill(true)) break;
                    BeginDrive(s, PawnRushSkillIds.Nightmare, s.nmSeconds, 0, "나이트메어 — 좌클릭으로 착지점 (빨간 표식에 붙음)");
                    nmLevel = 0;
                    nmFlying = false;
                    nmRideLeft = 0f;
                    ultHead = null;
                    NmNote(false);
                    break;
                case PlanPhase.Active:
                    planTime += dt;
                    if (nmFlying)
                    {
                        // A click early in the flight is spent; one in its last quarter second goes on landing.
                        if (ultFlightTime - ultFlightT > 0.25f) TakeClick();
                        if (NmFly(s, dt)) NmLand(s);
                        NmNote(false);
                        break;
                    }
                    if (nmRideLeft > 0f)
                    {
                        nmRideLeft -= dt;
                        if (nmRideLeft > 0f && ultHead != null && ultHead.State == PawnState.Active) TourRide(dt);
                        else NmStepDown();
                    }
                    if (DriveLeft <= 0f)
                    {
                        if (nmRideLeft > 0f) NmStepDown();
                        FinishDrive(s);
                        break;
                    }
                    planPoint = NmAim(this, AimDir(), NmRange(s, nmLevel), s, driveHit, out var snapped, out bool blocked, planTarget);
                    planTarget = snapped;
                    planDir = FlatDir(planPoint - FeetPoint);
                    NmNote(blocked);
                    if (!TakeClick()) break;
                    if (blocked)
                    {
                        Fx(SkillFxKind.SkillFail, null, planPoint, planDir, (int)PieceKind.Knight);
                        Log("나이트메어: 하늘이 막힌 곳에는 못 내려섬");
                        break;
                    }
                    NmLeap(s);
                    NmNote(false);
                    break;
                case PlanPhase.Recovery:
                    UpdateDriveRecovery(s, dt);
                    break;
                default:
                    EndPlanSkill();
                    break;
            }
        }

        void NmNote(bool blocked)
        {
            planNote = (byte)(Mathf.Clamp(nmLevel, 0, 2) | (blocked ? NmBlocked : 0) | (planTarget != null ? NmSnapped : 0)
                              | (nmFlying ? NmFlying : 0) | (nmRideLeft > 0f ? NmRiding : 0));
        }

        /// <summary>Where the hips come down: on the enemy's head when fastened (and not steered off it), else over the floor.</summary>
        Vector3 NmLandingHips()
        {
            if (planTarget != null && nmOffset.magnitude < 1f) return planTarget.bodies[(int)BodyId.Head].position + Vector3.up * 0.35f;
            return planPoint + Vector3.up * standHeight;
        }

        /// <summary>How high an arc from <paramref name="from"/> to <paramref name="to"/> may rise under what is over it (a
        /// ceiling, a bridge): at least 1.5 m.</summary>
        static float NmHeadroom(Vector3 from, Vector3 to)
        {
            float room = 60f;
            for (int i = 0; i <= 2; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i * 0.5f) + Vector3.up * 0.5f;
                foreach (var h in Physics.RaycastAll(p, Vector3.up, 60f, ~0, QueryTriggerInteraction.Ignore))
                    if (h.collider.GetComponentInParent<RagdollPawn>() == null) room = Mathf.Min(room, h.distance - 1.5f);
            }
            return Mathf.Max(1.5f, room);
        }

        void NmLeap(PawnRushSkillParams s)
        {
            nmRideLeft = 0f;
            DropHook();
            DropRope();
            EndClimbPose();
            LetGo(0.3f);
            nmBase = planPoint;
            nmOffset = Vector3.zero;
            ultHead = planTarget;
            ultFrom = bodies[0].position;
            ultTo = NmLandingHips();
            float across = Flat(ultTo - ultFrom).magnitude;
            ultFlightT = 0f;
            ultFlightTime = s.nmAir + across / 100f * s.nmAirPer100;
            ultFlightTop = Mathf.Min(s.nmHigh + across * s.nmHighPer, NmHeadroom(ultFrom, ultTo));
            nmFlying = true;
            Fx(SkillFxKind.UltGo, planTarget, planPoint, planDir, PawnRushSkillIds.Nightmare, ultFlightTime);
            Log($"나이트메어: {across:0} m 도약" + (planTarget != null ? $" → {planTarget.DisplayName}" : ""));
        }

        /// <summary>The flight this step: the move keys shift the landing, a fastened landing follows its enemy until the
        /// last moment; true once it is down.</summary>
        bool NmFly(PawnRushSkillParams s, float dt)
        {
            ultFlightT += dt;
            grabImmune = Mathf.Max(grabImmune, 0.25f);
            float left = ultFlightTime - ultFlightT;
            Vector3 keys = Flat(skillMoveRaw);
            // R1038 ② 다듬기 2 (Sword Fight, nmHoldOn): a fastened landing is its enemy's - the move keys a runner keeps down
            // no longer steer it off that enemy (they steer again once it is lost).
            if (!(s.nmHoldOn && planTarget != null) && left > 0.12f && keys.sqrMagnitude > 0.01f)
            {
                nmOffset += (keys.sqrMagnitude > 1f ? keys.normalized : keys) * (s.nmSteer * dt);
                if (nmOffset.magnitude > s.nmSteerMax) nmOffset = nmOffset.normalized * s.nmSteerMax;
            }
            var target = planTarget;
            // (R1049, ultSparesUlts - Sword Fight only: one that began an ultimate of its own since the leap is let go too, UltSpared.)
            if (target != null && (target.State != PawnState.Active || target.Floating || nmOffset.magnitude > s.nmStomp || UltSpared(target))) planTarget = target = null;
            if (target != null && left > s.nmLock) nmBase = Vector3.MoveTowards(nmBase, NmLeadPoint(s, target), s.nmHome * dt);
            Vector3 spot = nmBase + nmOffset;
            planPoint = DriveFloor(spot, 6f, 12f) ?? spot;
            if (QdZoned(s)) planPoint = QdZoneAim(s, planPoint);   // R1038 ② 다듬기 2 (Sword Fight): on the board, steered or not
            // Past the lock the spot stays: an enemy that got out of its circle is no longer under the knight.
            if (target != null && left <= s.nmLock && NmOutOfCircle(s, target)) planTarget = null;
            if (s.ultOffEdge && left <= NmPressAhead) NmPressBelow(s);   // R1038 ② (Sword Fight: ultOffEdge is its alone)
            ultHead = planTarget;
            ultTo = Vector3.MoveTowards(ultTo, NmLandingHips(), 40f * dt);
            if (ultFlightT >= ultFlightTime) return true;
            Vector3 at = bodies[0].position, next = UltArc((ultFlightT + dt) / ultFlightTime);
            Fly(next, (next - at) / Mathf.Max(1e-4f, dt), 0f, default, 18f);
            return false;
        }

        /// <summary>R1038 ② 다듬기 2 (Sword Fight, nmLead): where a fastened enemy will be when its landing locks in - its feet
        /// ahead along its run by the lock's time, at most nmLead m (on the board) - so a piece that runs straight on is under
        /// the knight when it comes down, and one that turns or stops on seeing the circle stop gets out. Pawn Rush: its feet.</summary>
        /// <summary>R1038 ② 다듬기 3: whether <paramref name="p"/> is over a rook statue's square (Sword Fight, qdKeepOff; never in
        /// Pawn Rush): for what is drawn on whole squares. What may be aimed at or landed on goes by the statue itself, QdAtStatue.</summary>
        public static bool QdKeptOff(PawnRushSkillParams s, Vector3 p)
        {
            if (s == null || s.qdKeepOff == null) return false;
            foreach (var r in s.qdKeepOff)
                if (r.Contains(new Vector2(p.x, p.z))) return true;
            return false;
        }

        static Vector3 NmLeadPoint(PawnRushSkillParams s, RagdollPawn e)
        {
            Vector3 feet = e.FeetPoint;
            if (s.nmLead <= 0f) return feet;
            Vector3 run = Flat(e.bodies[0].linearVelocity) * Mathf.Max(0f, s.nmLock);
            if (run.magnitude > s.nmLead) run = run.normalized * s.nmLead;
            return QdZoned(s) ? QdZoneAim(s, feet + run) : feet + run;
        }

        /// <summary>Past the lock: the fastened enemy has got out of the landing's circle (the stomp's reach round the spot).
        /// R1038 ② 다듬기 2 (Sword Fight): nmCatch more for it, and not one still running at the spot it was led to (nmLead)
        /// - it is there when the knight comes down.</summary>
        bool NmOutOfCircle(PawnRushSkillParams s, RagdollPawn e)
        {
            Vector3 to = Flat(planPoint - e.FeetPoint);
            float far = to.magnitude, r = s.nmStomp + s.nmCatch;
            if (far <= r) return false;
            if (s.nmLead <= 0f || far > r + s.nmLead) return true;
            return Vector3.Dot(Flat(e.bodies[0].linearVelocity), to / far) < 1f;   // (coming at it at 1 m/s or more: not out)
        }

        void NmLand(PawnRushSkillParams s)
        {
            nmFlying = false;
            // Where it really came down (a wall taller than the arc can stop it short of the spot), on the spot's floor.
            Vector3 hips = bodies[0].position, at = new Vector3(hips.x, planPoint.y, hips.z);
            if (Flat(at - planPoint).magnitude > 2f) at = DriveFloor(hips, 2f, 20f) ?? at;
            nmScratch.Clear();
            foreach (var e in All)
            {
                // (R1049, Sword Fight only - DriveFoe: one driving its own ultimate is not stomped and nothing is kept of it, here
                // before NmStomp records anything; one lying under the landing is stomped too.)
                if (!DriveFoe(e)) continue;
                Vector3 feet = e.FeetPoint;
                // (R1038 ② 다듬기 2, Sword Fight: the one fastened on nmCatch farther, as its circle let it.)
                float reach = e == planTarget ? s.nmStomp + s.nmCatch : s.nmStomp;
                if (Flat(feet - at).magnitude > reach || Mathf.Abs(feet.y - at.y) > 3f) continue;
                nmScratch.Add(e);
            }
            if (nmScratch.Count == 0)
            {
                EndFlight(Vector3.zero);
                KeepSkillLandingSafe();
                skillGrace = Mathf.Max(skillGrace, NmLandGrace);   // R1038
                ultHead = null;
                nmLevel = 0;
                Fx(SkillFxKind.DriveLand, null, at, planDir, 0, 0f);
                FeelMiss(at, planDir);
                Log($"나이트메어: 빈 땅 — 다음 도약 {NmRange(s, 0):0} m");
                return;
            }
            bool fork = nmScratch.Count >= 2;
            // (Sword Fight's limit, RagdollPawn.UltLimit.cs: of several under one landing those nearest the edge go off.)
            if (UltLimited(s)) nmScratch.Sort((a, b) => UltRoom(s, a.bodies[0].position).CompareTo(UltRoom(s, b.bodies[0].position)));
            foreach (var e in nmScratch) NmStomp(s, e, at, fork);
            nmLevel = Mathf.Min(2, nmLevel + 1);
            Fx(SkillFxKind.DriveLand, null, at, planDir, nmScratch.Count, nmLevel);
            FeelHit(null, at, planDir, FeelUltimate, nmScratch.Count, false);
            // Standing on its head - not in Sword Fight (R1038 ② 다듬기 2): the head it came down on is thrown off at once, and
            // the knight drops on through where it was to the floor.
            if (!s.ultOffEdge && ultHead != null && nmScratch.Contains(ultHead)) nmRideLeft = s.nmRide;
            else
            {
                EndFlight(s.ultOffEdge ? Vector3.down * 2.5f : Vector3.zero);
                KeepSkillLandingSafe();
                skillGrace = Mathf.Max(skillGrace, NmLandGrace);   // R1038: down among the pieces it stomped
                ultHead = null;
            }
            Log($"나이트메어: {(fork ? $"포크! {nmScratch.Count}명" : "밟음")} — 다음 도약 {NmRange(s, nmLevel):0} m");
        }

        void NmStomp(PawnRushSkillParams s, RagdollPawn e, Vector3 at, bool fork)
        {
            driveHit.Add(e);
            ultTaken.Add(e);
            Vector3 away = Flat(e.FeetPoint - at), head = e.bodies[(int)BodyId.Head].position;
            if (s.ultOffEdge)
            {
                // R1038 ② 다듬기 2 (Sword Fight: ultOffEdge is its alone; 사용자 12-09 "밟는 순간 바로 날려야 해" - its rule, 1.2 s
                // flat and then thrown, changed in the user's own words): thrown off as a body the moment it is stomped - the
                // one under the knight on along the leap, one beside the landing out from it; the blow told first (its credit),
                // as the rook's. One carried by another skill is left to it.
                Fx(SkillFxKind.UltStrike, e, head, planDir, driveHit.Count, fork ? 1f : 0f);
                FeelHit(e, head, planDir, FeelHard, driveHit.Count, true);
                e.LastSkillHit = $"나이트메어: {(fork ? "포크! " : "")}{s.nmBounce:0.#} m 날림";
                Vector3 way = FlatDir(away / Mathf.Max(0.5f, s.nmStomp) * 1.5f + planDir);
                float metres = s.nmBounce;
                if (UltLimited(s))
                {
                    // Sword Fight's limit (RagdollPawn.UltLimit.cs): the same throw, cut short on the board once it is reached.
                    Vector3 feet = e.FeetPoint, to = Flat(UltThrowTo(s, e, feet + way * metres, 0.7f) - feet);
                    metres = Mathf.Max(0.3f, to.magnitude);
                    if (to.magnitude > 0.3f) way = to.normalized;
                }
                e.NmFling(way, metres, this);
                return;
            }
            if (e.Squash(s.nmSquash, 0f)) e.GaugeKnocked(this);
            away = away.sqrMagnitude > 0.04f ? away.normalized : FlatDir(e.facing);
            e.slideAt = Time.time + s.nmSquash;
            e.slideDir = FlatDir(away * 0.6f - RunWay(e));
            e.slideMetres = s.nmBounce;
            e.LastSkillHit = $"나이트메어: {(fork ? "포크! " : "")}납작 {s.nmSquash:0.#}초, {s.nmBounce:0} m 튕김";
            Fx(SkillFxKind.UltStrike, e, head, planDir, driveHit.Count, fork ? 1f : 0f);
            FeelHit(e, head, planDir, FeelHard, driveHit.Count, true);
        }

        /// <summary>R1038 ② (Sword Fight): the stomp's throw - knocked off its feet as a body and thrown loose
        /// <paramref name="metres"/> along <paramref name="way"/> (over the board's edge if that is where it goes: aimed at the
        /// height it stood at, so it flies the whole way before it drops; a little short of the spot, as a body rolls on where
        /// it comes down - the rook's pins, R1029), turning head over heels away (as the king's wave throws, R1028 ② 다듬기 7),
        /// then lying as any fall does. Its own skill stops. Since ② 다듬기 2 (사용자 12-09 "밟는 순간 바로 날려야 해") the
        /// moment it is stomped. Not a piece in the water, back from a fall (its shield), or carried or flown by another skill
        /// (false: left to that skill); one a close guard keeps on its feet slides.</summary>
        bool NmFling(Vector3 way, float metres, RagdollPawn by)
        {
            if (NetworkPuppet || Floating || SkillUntargetable || OuterFlying || castleCarry || chainCarry || kingCarry) return false;
            // R1049 (ultSparesUlts, Sword Fight only): nor one driving its own ultimate - left to it, its skill not stopped.
            if (by != null && by.UltSpared(this)) return false;
            // R1049 (ultHitsDowned, Sword Fight only): one stomped where it lay (NmLand's DriveFoe: UltDownOk) is thrown the
            // same way from there, and lies again from here.
            bool downed = State != PawnState.Active && by != null && by.UltDownOk(this);
            way = FlatDir(way);
            Vector3 feet = FeetPoint, end = feet + way * metres;
            Vector3 floor = DriveFloor(end, 4f, 3f) ?? new Vector3(end.x, feet.y, end.z);   // (no floor there: on over the edge)
            if (SkillRunning) ClearSkills();
            Knockdown(PawnRushSkillBook.Name(PawnRushSkillIds.Nightmare));
            if (State != PawnState.Ragdoll)
            {
                if (State == PawnState.Active) Kick(way, metres, 0.5f, false);
                return true;
            }
            if (downed) UltLieAgain(0f);   // (R1049: a fall's plain time from the stomp, as one stomped on its feet gets)
            nmPressedUntil = 0f;   // (down now: what it hits from here is a fall's)
            LetGo(0.3f);
            ReleaseHolders(0.5f);
            heldTimer = struggleTimer = escapeProgress = 0f;
            holder = null;
            heldCollider = null;
            float g = Mathf.Max(1f, -Physics.gravity.y);
            Vector3 from = bodies[0].position;
            float dist = Flat(floor - from).magnitude * 0.85f;
            float rise = NmFlingRise + 0.05f * dist;
            float vy = Mathf.Sqrt(2f * g * rise);
            float drop = Mathf.Max(0f, from.y + rise - (floor.y + 0.25f));
            float time = vy / g + Mathf.Sqrt(2f * drop / g);
            Vector3 v = way * (dist / Mathf.Max(0.25f, time)) + Vector3.up * vy;
            Vector3 spin = Vector3.Cross(Vector3.up, way) * Random.Range(5f, 7f) + Vector3.up * Random.Range(-2.5f, 2.5f)
                           + way * Random.Range(-1.5f, 1.5f);
            // One body turning: each part's speed is the middle's plus the turn's at that part (no part pulls on another).
            Vector3 middle = Vector3.zero;
            float mass = 0f;
            foreach (var rb in bodies)
            {
                if (rb == null) continue;
                middle += rb.worldCenterOfMass * rb.mass;
                mass += rb.mass;
            }
            middle = mass > 0f ? middle / mass : from;
            foreach (var rb in bodies)
            {
                if (rb == null || rb.isKinematic) continue;
                rb.linearVelocity = v + Vector3.Cross(spin, rb.worldCenterOfMass - middle);
                rb.angularVelocity = spin;
            }
            freeFlight = Mathf.Max(freeFlight, vy / g + 0.2f);
            airTimer = Mathf.Max(airTimer, 0.2f);
            Grounded = false;
            if (by != null && IsEnemyOf(by)) GaugeKnocked(by);
            return true;
        }

        /// <summary>R1038 ② (Sword Fight): in the flight's last moment the pieces the landing will stomp are pressed (NmPressed) -
        /// the knight's legs are on them before its hips are down (the one fastened on wherever it is: the knight comes down
        /// on its head).</summary>
        void NmPressBelow(PawnRushSkillParams s)
        {
            foreach (var e in All)
            {
                if (!DriveFoe(e)) continue;
                Vector3 feet = e.FeetPoint;
                if (e != planTarget && (Flat(feet - planPoint).magnitude > s.nmStomp + 0.5f || Mathf.Abs(feet.y - planPoint.y) > 3f)) continue;
                e.nmPressedUntil = Mathf.Max(e.nmPressedUntil, Time.time + 0.2f);
            }
        }

        /// <summary>Off the head it stood on, onto the floor.</summary>
        void NmStepDown()
        {
            nmRideLeft = 0f;
            ultHead = null;
            EndFlight(Vector3.zero);
            KeepSkillLandingSafe();
            skillGrace = Mathf.Max(skillGrace, NmLandGrace);   // R1038: falling off the head it stood on
        }

        void ClearNightmare()
        {
            if (nmFlying || nmRideLeft > 0f) EndFlight();
            nmFlying = false;
            nmRideLeft = 0f;
            nmLevel = 0;
        }
    }
}
