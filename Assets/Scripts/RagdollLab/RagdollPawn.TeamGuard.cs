using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using Unity.Collections;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 팀원 방해 막기 (dy, 2026-12-30), 폰 러쉬 추가판 only (PawnRushPlus.On; off, nothing here runs): a player's own shield against
    /// teammates who throw themselves at it, picked in the Esc menu (TeamGuardSetting). Two ways:
    ///   딱딱하게 - "내가 딱딱해져서 안 밀리는": to a teammate who pushes, this body is a wall. A diver bounces off it.
    ///   말랑하게 - "미는 쪽이 말랑해져가지고 나는 살짝만 밀리고 밀려고 한 쪽은 흐물흐물해져가지고 옆으로 쏙 빠지고": the one who pushes
    ///   goes soft and slips round this body, the side where there is floor. A dive or a sprint into it flops, a walk only wobbles.
    /// It is only against being pushed: the one who wears it and walks into a teammate itself pushes as ever, so it is no ram.
    /// Runs where the bodies are simulated (offline, the host). The bodies' masses are changed for that one contact alone
    /// (Physics.ContactModifyEvent), so floors, enemies and machines push the shielded one as they always did.
    /// </summary>
    public partial class RagdollPawn
    {
        // ---------------------------------------------------------------- numbers

        const float GuardSoftShare = 0.2f;      // 말랑하게: how much of a teammate's push still gets through
        // How fast the teammate closes on the shielded one (m/s): a diver flops from the first, one on its feet from the second, and
        // wobbles from the third; slower than that is just a touch, until it keeps pushing.
        const float GuardDiveSpeed = 1.2f, GuardFlopSpeed = 6.5f, GuardWobbleSpeed = 2.6f;
        const float GuardPushTime = 0.3f;       // s of leaning on the shielded one before it slips off standing
        const float GuardFlopTime = 0.95f, GuardWobbleTime = 0.6f;   // s of being soft
        const float GuardFlopSide = 4.6f, GuardFlopOn = 2.6f, GuardFlopUp = 1.3f;   // m/s: aside, on past, up
        const float GuardWobbleSide = 3.4f, GuardWobbleOn = 2.4f;
        const float GuardSlideFree = 0.3f;      // s of the flop's slide before it slows down
        const float GuardNudge = 0.7f;          // m/s: the little the shielded one gives way
        const float GuardBounce = 2.6f, GuardBounceUp = 1.8f;        // m/s: a diver off 딱딱하게
        const float GuardAbove = 0.45f;         // m its hips are over the teammate's: it stands on it, that is no push

        /// <summary>The count of a slip's moment (S3Slip) that is this shield's: every PC draws the one who slips as jelly for `size` seconds.</summary>
        internal const int GuardJelly = 7;

        // ---------------------------------------------------------------- who wears it

        int guardGiven;
        bool guardLive;            // its colliders ask for the contact's masses now

        /// <summary>The way this player picked (TeamGuardSetting); 0 outside 폰 러쉬 추가판.</summary>
        public int TeamGuard => PawnRushPlus.On && !NetworkPuppet ? guardGiven : TeamGuardSetting.Off;

        /// <summary>From the player's own PC (SteamPawnRushLink), on the PC that simulates this pawn.</summary>
        public void GiveTeamGuard(int mode) => guardGiven = Mathf.Clamp(mode, TeamGuardSetting.Off, TeamGuardSetting.Soft);

        /// <summary>For checks: how often a teammate slipped off or bounced off this pawn.</summary>
        public int GuardedOff { get; private set; }

        // ---------------------------------------------------------------- the masses in one contact

        const int GuardSlots = 32;
        static readonly RagdollPawn[] guardAt = new RagdollPawn[GuardSlots];
        static readonly Dictionary<int, int> guardSlotOf = new Dictionary<int, int>();   // a body's id -> its pawn's slot
        // [shielded, teammate]: the share of the teammate's push that reaches it. Written before the physics step on the main
        // thread, only read in it (the contact events come on the physics' own threads).
        static readonly float[,] guardShare = new float[GuardSlots, GuardSlots];
        static bool guardHeard;
        static int guardsWorn;
        int guardSlot = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetTeamGuards()
        {
            if (guardHeard)
            {
                Physics.ContactModifyEvent -= GuardContacts;
                Physics.ContactModifyEventCCD -= GuardContacts;
            }
            guardHeard = false;
            guardsWorn = 0;
            guardSlotOf.Clear();
            System.Array.Clear(guardAt, 0, guardAt.Length);
        }

        static void GuardContacts(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
        {
            for (int i = 0; i < pairs.Length; i++)
            {
                var pair = pairs[i];
                if (!guardSlotOf.TryGetValue(pair.bodyInstanceID, out int a) || !guardSlotOf.TryGetValue(pair.otherBodyInstanceID, out int b) || a == b) continue;
                float mine = guardShare[a, b], theirs = guardShare[b, a];
                if (mine >= 1f && theirs >= 1f) continue;
                var m = pair.massProperties;
                m.inverseMassScale = mine;
                m.inverseInertiaScale = mine;
                m.otherInverseMassScale = theirs;
                m.otherInverseInertiaScale = theirs;
                pair.massProperties = m;
            }
        }

        bool TakeGuardSlot()
        {
            if (guardSlot >= 0) return true;
            for (int i = 0; i < GuardSlots; i++)
            {
                if (guardAt[i] != null) continue;
                guardSlot = i;
                guardAt[i] = this;
                foreach (var rb in bodies) guardSlotOf[rb.GetInstanceID()] = i;
                for (int k = 0; k < GuardSlots; k++) guardShare[i, k] = guardShare[k, i] = 1f;
                return true;
            }
            return false;
        }

        void LeaveTeamGuard()   // OnDestroy
        {
            WearGuard(false);
            if (guardSlot < 0) return;
            var gone = new List<int>();
            foreach (var pair in guardSlotOf) if (pair.Value == guardSlot) gone.Add(pair.Key);
            foreach (int id in gone) guardSlotOf.Remove(id);
            guardAt[guardSlot] = null;
            guardSlot = -1;
        }

        void WearGuard(bool on)
        {
            if (guardLive == on) return;
            guardLive = on;
            guardsWorn += on ? 1 : -1;
            foreach (var c in own) if (c != null) c.hasModifiableContacts = on;
            if (!on && guardSlot >= 0) for (int i = 0; i < GuardSlots; i++) guardShare[guardSlot, i] = 1f;
            if (!on || guardHeard) return;
            guardHeard = true;
            Physics.ContactModifyEvent += GuardContacts;
            Physics.ContactModifyEventCCD += GuardContacts;
        }

        // ---------------------------------------------------------------- each step

        /// <summary>FixedUpdate, before anything else of the pawn's.</summary>
        void TeamGuardStep(float dt)
        {
            if (!PawnRushPlus.On && !guardLive) return;
            if (IsSelf) guardGiven = TeamGuardSetting.Mode;
            bool wear = TeamGuard != TeamGuardSetting.Off && (PawnRushPhysics != null || CourseSkills.PawnRush) && TakeGuardSlot();
            WearGuard(wear);
            if (guardsWorn == 0 && guardSoft <= 0f && !guardThrough) return;
            if (!TakeGuardSlot()) return;
            guardGoing = ComVelocity();
            foreach (var by in All)
                if (by != null && by != this && by.guardSlot >= 0) guardShare[guardSlot, by.guardSlot] = wear ? GuardShareOf(by) : 1f;
            GuardLean(dt);
            GuardSoftStep(dt);
        }

        /// <summary>How much of a teammate's push reaches this shielded pawn now: 1 all of it (no teammate, or this one is the pusher).</summary>
        float GuardShareOf(RagdollPawn by)
        {
            if (!PawnRushTeammate(by)) return 1f;
            Vector3 mine = bodies[0].position, theirs = by.bodies[0].position;
            if (mine.y - theirs.y > GuardAbove) return 1f;
            float push = by.GuardPush(this), own = GuardPush(by);
            // Both walking into each other: two bodies that stall, as ever. (Worn by both, too: neither may be a wall to a wall.)
            if (own > 1f && push < own + 2f) return 1f;
            if (by.guardLive && push < own + 0.3f) return 1f;
            if (TeamGuard == TeamGuardSetting.Hard || by.guardOff == this && by.guardSoft > 0f) return 0f;
            return GuardSoftShare;
        }

        /// <summary>How fast this pawn is driving into that one (m/s along the line between them): what it moves with, or, held up
        /// against it, what its keys ask.</summary>
        float GuardPush(RagdollPawn at)
        {
            Vector3 line = at.bodies[0].position - bodies[0].position, flat = Flat(line);
            if (line.sqrMagnitude < 1e-4f) return 0f;
            float going = Vector3.Dot(ComVelocity() - carryVel, line.normalized);
            float asked = State != PawnState.Ragdoll && flat.sqrMagnitude > 0.01f ? Vector3.Dot(Vector3.ClampMagnitude(Flat(givenMove), 1f), flat.normalized) * TopSpeed : 0f;
            return Mathf.Max(going, asked);
        }

        Vector3 guardGoing;   // the body's speed as this physics step began: a contact changes it before it is told

        /// <summary>How fast this pawn was closing on that one when they touched (m/s): two who run along together do not.</summary>
        float GuardClosing(RagdollPawn on) => Vector3.Dot(guardGoing - on.guardGoing, (on.bodies[0].position - bodies[0].position).normalized);

        // ---------------------------------------------------------------- touching

        /// <summary>OnPartCollision: true when the shield has dealt with this pawn's side of the contact.</summary>
        bool TeamGuardTouch(RagdollPawn other, bool enter)
        {
            if (guardsWorn == 0 || guardSlot < 0 || other.guardSlot < 0) return false;
            if (guardLive && guardShare[guardSlot, other.guardSlot] < 1f) return true;   // the shielded one: no stagger, no bump, no fall
            if (!other.guardLive || guardShare[other.guardSlot, guardSlot] >= 1f) return false;
            guardLeansOn = other;
            guardLeanAt = Time.fixedTime;
            if (guardSoft > 0f) return true;    // already soft: it slides along, nothing more happens to it
            float into = GuardClosing(other);
            if (other.TeamGuard == TeamGuardSetting.Hard)
            {
                if (!Diving) return false;      // running into it is running into a wall
                if (enter && into >= GuardDiveSpeed) GuardBounceOff(other);
                return true;
            }
            if (Diving ? into >= GuardDiveSpeed : enter && State != PawnState.Ragdoll && into >= GuardFlopSpeed) GuardSlip(other, true);
            else if (enter && State == PawnState.Active && into >= GuardWobbleSpeed) GuardSlip(other, false);
            return true;
        }

        RagdollPawn guardLeansOn;   // the shielded one it touched last
        float guardLeanAt = -10f, guardLeant;

        /// <summary>Leaning on a shielded one with the keys: off 말랑하게 it slips after a moment; on 딱딱하게 its feet run on the spot.</summary>
        void GuardLean(float dt)
        {
            var on = guardLeansOn;
            bool leaning = false;
            if (on != null && on.guardLive && guardSoft <= 0f && State == PawnState.Active && Time.fixedTime - guardLeanAt < 0.12f)
            {
                Vector3 at = Flat(on.bodies[0].position - bodies[0].position).normalized;
                float asked = Vector3.Dot(Vector3.ClampMagnitude(Flat(givenMove), 1f), at);
                leaning = asked > 0.55f && asked * TopSpeed - Vector3.Dot(on.guardGoing - on.carryVel, at) > 0.8f;   // (it would be faster)
            }
            guardLeant = leaning ? guardLeant + dt : Mathf.Max(0f, guardLeant - dt * 2f);
            if (!leaning) return;
            if (on.TeamGuard == TeamGuardSetting.Hard)
            {
                if (guardLeant > 0.15f) FloorSlip(0.12f);
            }
            else if (guardLeant >= GuardPushTime) GuardSlip(on, false);
        }

        // ---------------------------------------------------------------- 딱딱하게

        float guardHitAt = -10f;

        /// <summary>A dive into a hard teammate: 쿵, back off it and onto the floor; the hard one has not moved.</summary>
        void GuardBounceOff(RagdollPawn off)
        {
            if (Time.fixedTime - guardHitAt < 0.5f) return;
            guardHitAt = Time.fixedTime;
            off.GuardedOff++;
            Vector3 away = Flat(bodies[0].position - off.bodies[0].position);
            away = away.sqrMagnitude > 1e-4f ? away.normalized : -diveDirection;
            float speed = Mathf.Max(3f, ComVelocity().magnitude);
            Vector3 com = ComVelocity(), want = away * GuardBounce + Vector3.up * GuardBounceUp;
            diveCooldown = P.diveCooldown;
            Knockdown("팀원 방해 막기", 0.35f);
            AddVelocity(want - com);
            Vector3 at = Vector3.Lerp(bodies[(int)BodyId.Head].position, off.bodies[(int)BodyId.Chest].position, 0.5f);
            off.Fx(SkillFxKind.CourseLand, null, at, away, 1, speed);
            Say4(this, SayBump);
        }

        // ---------------------------------------------------------------- 말랑하게

        RagdollPawn guardOff;       // the one it is slipping off
        float guardSoft, guardSoftAll, guardAgainAt = -10f, guardAside = 1f;
        bool guardFlop, guardThrough;
        Vector3 guardWay = Vector3.forward;   // the way round, once soft

        /// <summary>For checks: soft now, and flat on the floor with it.</summary>
        public bool GuardSoft => guardSoft > 0f;

        void GuardSlip(RagdollPawn off, bool flop)
        {
            if (Time.fixedTime < guardAgainAt || KingCallShielded || Floating || Climbing) return;
            Vector3 line = Flat(off.bodies[0].position - bodies[0].position), go = Flat(ComVelocity());
            if (go.magnitude < 1.5f || Vector3.Dot(go, line) < 0f) go = Flat(givenMove).sqrMagnitude > 0.04f ? Flat(givenMove) : line;
            if (go.sqrMagnitude < 1e-4f) go = facing;
            go.Normalize();
            Vector3 across = Vector3.Cross(Vector3.up, go);
            // Round it on the side it already is, or the other way than last time; where there is no floor, the other side; and
            // with none on either (a plank), straight on past it.
            float lies = -Vector3.Dot(line, across);
            if (Mathf.Abs(lies) > 0.07f) guardAside = Mathf.Sign(lies);
            else guardAside = -guardAside;
            bool here = GuardRoom(off, across * guardAside, go);
            if (!here && GuardRoom(off, -across * guardAside, go)) { guardAside = -guardAside; here = true; }
            if (guardThrough) GuardPass(guardOff, false);
            guardOff = off;
            guardFlop = flop;
            guardSoft = guardSoftAll = flop ? GuardFlopTime : GuardWobbleTime;
            guardAgainAt = Time.fixedTime + guardSoft + 0.25f;
            guardLeant = 0f;
            off.GuardedOff++;
            GuardPass(off, !here);
            Vector3 aside = across * guardAside;
            Vector3 com = ComVelocity();
            Vector3 want = flop ? (here ? aside * GuardFlopSide : Vector3.zero) + go * (here ? GuardFlopOn : 5f) + Vector3.up * GuardFlopUp
                                : (here ? aside * GuardWobbleSide : Vector3.zero) + go * GuardWobbleOn;
            guardWay = Flat(want).normalized;
            if (flop)
            {
                if (Diving) diveCooldown = P.diveCooldown;   // (as after any dive: Knockdown ends this one)
                Knockdown("팀원 방해 막기", 0.5f);
                if (State == PawnState.Ragdoll)
                {
                    SetRagdollFriction(true, true);
                    SetSlideFriction(0.01f);
                }
            }
            else
            {
                LandSoft(guardSoft, 0.16f);
                Reel(aside, guardSoft, 26f);
                anchorVel = Flat(want);
                want.y = Mathf.Max(com.y, 0f);
            }
            AddVelocity(want - com);
            // It turns round the one it slips off, the top of it first.
            float hipsY = bodies[0].position.y;
            for (int i = 0; i < Count; i++)
            {
                if (bodies[i].isKinematic) continue;
                float up = bodies[i].position.y - hipsY;
                bodies[i].linearVelocity += aside * (up * (flop ? 3f : 1.5f));
                if (flop) bodies[i].angularVelocity += Vector3.up * (guardAside * 5f) + go * (-guardAside * 3f);
            }
            off.AddVelocity(go * GuardNudge);
            Fx(SkillFxKind.S3Slip, this, FeetPoint, aside, GuardJelly, guardSoft + 0.25f);
        }

        /// <summary>Floor to land on and no wall in the way, that side of the shielded one.</summary>
        bool GuardRoom(RagdollPawn off, Vector3 aside, Vector3 go)
        {
            Vector3 from = off.bodies[0].position;
            for (int i = 0; i < 2; i++)
            {
                Vector3 to = aside * (i == 0 ? 0.75f : 1.15f) + go * (i == 0 ? 0f : 0.4f);
                if (GuardSolid(from, to.normalized, to.magnitude)) return false;
                if (!GuardSolid(from + to + Vector3.up * 0.2f, Vector3.down, standHeight + 1.1f)) return false;
            }
            return true;
        }

        bool GuardSolid(Vector3 from, Vector3 way, float far)
        {
            int n = Physics.RaycastNonAlloc(from, way, hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].distance > 0f && !ColliderOwner.ContainsKey(hits[i].collider)) return true;
            return false;
        }

        // Straight on past it: the two do not touch meanwhile.
        void GuardPass(RagdollPawn off, bool through)
        {
            if (guardThrough == through && !through) return;
            guardThrough = through;
            if (off == null) return;
            foreach (var a in own)
                foreach (var b in off.own)
                    if (a != null && b != null) Physics.IgnoreCollision(a, b, through);
        }

        void GuardSoftStep(float dt)
        {
            if (guardSoft <= 0f)
            {
                // (only once they are clear of each other, or they would be thrown apart)
                if (guardThrough && (guardOff == null || Flat(guardOff.bodies[0].position - bodies[0].position).magnitude > 0.95f
                                     || Time.fixedTime > guardAgainAt + 2f)) GuardPass(guardOff, false);
                return;
            }
            guardSoft -= dt;
            float t = guardSoftAll - guardSoft, left = Mathf.Clamp01(guardSoft / guardSoftAll);
            if (guardSoft <= 0f)
            {
                if (guardFlop && State == PawnState.Ragdoll && !Diving) SetRagdollFriction(true);
                return;
            }
            // Past it, it has slipped far enough: it slows down, and hard where the floor ends (it is not to be thrown off a course).
            Vector3 way = Flat(bodies[0].linearVelocity);
            bool edge = way.sqrMagnitude > 0.25f && !GuardSolid(bodies[0].position + way.normalized * 0.7f, Vector3.down, standHeight + 1.1f);
            if (!guardFlop)
            {
                // On its feet: they carry it round, whatever the keys say.
                input.move = edge ? Vector3.zero : guardWay;
                input.jump = input.shove = false;
                if (edge) GuardBrake(12f, dt);
                return;
            }
            if (edge) GuardBrake(14f, dt);
            else if (t > GuardSlideFree) GuardBrake(5f, dt);
            if (State != PawnState.Ragdoll) return;
            // Limp: a wave runs down it from the head, like a fish on the floor.
            float amp = 95f * left * dt, turn = t * 2f * Mathf.PI * 3.6f;
            Wave(BodyId.Head, turn, amp * 1.3f);
            Wave(BodyId.Chest, turn - 0.9f, amp);
            Wave(BodyId.Hips, turn - 2.6f, amp);
        }

        void GuardBrake(float rate, float dt)
        {
            float gone = 1f - Mathf.Exp(-rate * dt);
            foreach (var rb in bodies) if (!rb.isKinematic) rb.linearVelocity -= Flat(rb.linearVelocity - carryVel) * gone;
            anchorVel -= (anchorVel - carryVel) * gone;
        }

        void Wave(BodyId id, float phase, float amp)
        {
            var rb = bodies[(int)id];
            if (rb.isKinematic) return;
            rb.angularVelocity += Vector3.up * (Mathf.Cos(phase) * amp) + rb.transform.right * (Mathf.Sin(phase * 0.8f) * amp * 0.5f);
        }

        void ClearTeamGuard()   // ClearActions: a respawn
        {
            guardSoft = guardLeant = 0f;
            guardAgainAt = guardLeanAt = guardHitAt = -10f;
            if (guardThrough) GuardPass(guardOff, false);
            guardOff = guardLeansOn = null;
        }
    }
}
