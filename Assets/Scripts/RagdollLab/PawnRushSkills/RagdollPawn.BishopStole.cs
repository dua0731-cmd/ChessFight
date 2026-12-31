using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// How the bishop's stole pulls (R1250, the user 2027-01-01: "밧줄에서 영대로 컨셉이 바뀌면 물리도 좀 더 팽팽하거나 탄성이 있는 긴 천 느낌으로
    /// 가도 될거같아"). The rope's rules (RagdollPawn.BishopCord.cs) with a stretching cloth in place of the rope: the one it is
    /// wound round digs in his heels, the cloth gets longer and longer, then he comes flying after it, slides past its length, and digs in again;
    /// and the bishop walks off ahead with the end over its arm, as one with a dog that does not want to come. PROTOTYPE, only while
    /// <see cref="PawnRushSkillParams.ropeStole"/>.
    /// </summary>
    public partial class RagdollPawn
    {
        float stoleSpeed;     // how fast the cloth draws him now (m/s)
        bool stoleLoose;      // his heels have come loose: he is on his way after it
        float stoleLooseAt;
        Vector3 stoleLean;    // how far he leans, and which way (degrees)

        /// <summary>The bishop goes ahead with its back to the one on its stole, the end held out behind.</summary>
        public bool StoleLeads
        {
            get
            {
                if (cordPhase != CordPhase.Hold || cordOn == null || PawnRushSkills == null || !PawnRushSkills.ropeStole) return false;
                Vector3 way = Flat(cordOn.bodies[0].position - bodies[0].position);
                return way.sqrMagnitude > 0.04f && Vector3.Dot(Flat(facing).normalized, way.normalized) < -0.15f;
            }
        }

        /// <summary>How far the cloth is stretched, 0 to 1 (where his heels give way).</summary>
        float StoleTension => PawnRushSkills == null ? 0f : Mathf.Clamp01((BishopCordStretch + 0.05f) / Mathf.Max(0.2f, PawnRushSkills.stoleHeels));

        /// <summary>Holding, it faces the one on the rope; with the stole it turns to where it goes when that is away from him.</summary>
        Vector3 StoleFacing(PawnRushSkillParams s, Vector3 toward, float dt)
        {
            if (!s.ropeStole) return toward;
            Vector3 go = Flat(input.move), want = toward;
            if (go.sqrMagnitude > 0.04f && Vector3.Dot(go.normalized, toward) < (StoleLeads ? 0.2f : -0.2f)) want = go.normalized;
            Vector3 now = Flat(facing).sqrMagnitude > 1e-4f ? Flat(facing).normalized : toward;
            return Vector3.RotateTowards(now, want, 11f * dt, 0f).normalized;
        }

        /// <summary>The cloth's pull on <paramref name="target"/> this step (m/s): a spring that has to get him going first and lets him slide on
        /// once he is; at its longest it gives no more (what the rope does at its limit). In the air, thrown or falling: the rope's rules.</summary>
        Vector3 StolePullOn(RagdollPawn target, PawnRushSkillParams s)
        {
            var r = cordRope;
            if (cordTowed || r == null || cordPhase == CordPhase.Slam || cordPhase == CordPhase.Yank)
            {
                stoleSpeed = 0f;
                stoleLoose = false;
                return Vector3.zero;
            }
            float dt = Time.fixedDeltaTime;
            Vector3 to = r.NextFrom(target) - target.LassoBelly;
            float d = to.magnitude, length = r.Length, stretch = length - cordRest;
            if (d <= 1e-3f) return Vector3.zero;
            Vector3 mine = r.NextFrom(this) - LassoHands;
            float away = -Vector3.Dot(target.bodies[0].linearVelocity, to / d) - Vector3.Dot(bodies[0].linearVelocity, mine.normalized);
            if (CordThrown(target, s, away)) return Vector3.zero;
            float over = length - CordLimit(s);
            // His heels hold until it is stretched so far; then it has him: a hop, and he comes flying after it.
            float heels = s.stoleHeels * (target.JyStrongNow || target.JyGiantNow ? s.stoleHeavy : 1f);
            if (!stoleLoose && stretch > heels && target.Grounded && target.State == PawnState.Active)
            {
                stoleLoose = true;
                stoleLooseAt = Time.time;
                target.StoleHop(target.JyStrongNow || target.JyGiantNow ? s.stoleHop * 0.6f : s.stoleHop);
            }
            bool hopping = stoleLoose && Time.time - stoleLooseAt < 0.6f && !CordFalling(target, s);
            if (!target.Grounded && !hopping && !(CordAbove(target) && Mathf.Abs(target.bodies[0].linearVelocity.y) < 0.6f))
            {
                if (over <= 0f || CordFalling(target, s)) return Vector3.zero;
                Vector3 across = Flat(to);
                return across.sqrMagnitude < 1e-4f ? Vector3.zero : across.normalized * (Mathf.Max(0f, away) + over * 6f);
            }
            if (stoleLoose && stretch > 0f) stoleSpeed += (s.stoleSpring * stretch - s.stoleDrag * stoleSpeed) * dt;
            else stoleSpeed = Mathf.MoveTowards(stoleSpeed, 0f, s.stoleSlide * dt);
            if (stoleLoose && stretch <= 0f && target.Grounded) stoleLoose = false;   // slack: he digs in again
            // (He does not run the bishop over.)
            stoleSpeed = Mathf.Clamp(stoleSpeed, 0f, Mathf.Min(s.stoleMost, Mathf.Max(0f, length - 0.95f) * 6f));
            float level = Flat(to).magnitude / d, speed = stoleSpeed;
            if (over > 0f) speed = Mathf.Max(speed, Mathf.Max(0f, away) / Mathf.Max(0.35f, level) + over * 6f);
            return level > 0.2f ? Flat(to).normalized * speed : to / d * speed;
        }

        /// <summary>His heels come loose: off the floor with a little hop, all of him at once (as Jump leaves it).</summary>
        internal void StoleHop(float up)
        {
            if (NetworkPuppet || State != PawnState.Active || up <= 0f) return;
            foreach (var part in bodies)
            {
                if (part.isKinematic) continue;
                Vector3 v = part.linearVelocity;
                v.y = Mathf.Max(v.y, up);
                part.linearVelocity = v;
            }
            airTimer = 0.12f;
            jumpTimer = Mathf.Max(jumpTimer, 0.3f);
            freeFlight = Mathf.Max(freeFlight, 0.3f);
            coyote = 0f;
            Grounded = false;
        }

        /// <summary>The one it is wound round (each step, into the body's posture): leaning back with his heels in while the cloth stretches,
        /// pitched forward when it takes him along.</summary>
        Quaternion StoleLean(float dt)
        {
            Vector3 want = Vector3.zero;
            var by = cordBy;
            var s = by != null ? by.PawnRushSkills : null;
            if (s != null && s.ropeStole && by.cordPhase == CordPhase.Hold && by.cordOn == this && by.cordRope != null && State == PawnState.Active && Grounded)
            {
                Vector3 to = Flat(by.cordRope.NextFrom(this) - bodies[0].position);
                if (to.sqrMagnitude > 1e-4f)
                {
                    float held = Mathf.Clamp01((by.cordStretch + 0.1f) / Mathf.Max(0.2f, s.stoleHeels)), going = Mathf.Clamp01((Vector3.Dot(Flat(bodies[0].linearVelocity), to.normalized) - 2.5f) / 3.5f);
                    want = -to.normalized * Mathf.Lerp(30f * held + 1.6f * held * Mathf.Sin(Time.time * 70f), -18f, going);
                }
            }
            else if (State == PawnState.Active && Grounded && PawnRushSkills != null && PawnRushSkills.ropeStole && CordOn && SkillRope.TiedOn(this) is SkillRope tied)
            {
                // Tied to something: bent into it as he runs against the cloth, thrown back when it has him.
                float held = tied.StoleHeld(this, PawnRushSkills, out Vector3 way, out bool loose);
                if (held > 0f) want = way * (loose ? 14f : -24f * held);
            }
            stoleLean = Vector3.MoveTowards(stoleLean, want, 150f * dt);
            float most = stoleLean.magnitude;
            return most > 0.01f ? Quaternion.AngleAxis(most, Vector3.Cross(Vector3.up, stoleLean / most)) : Quaternion.identity;
        }

        /// <summary>Ahead with it: the right arm drawn out behind along the cloth, the left one pumping, bent into it.</summary>
        void StoleLeadPose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head)
        {
            float pull = StoleTension, step = Mathf.Sin(Time.time * 11f) * Mathf.Clamp01(GroundSpeed / 1.5f);
            Transform chestT = bodies[(int)BodyId.Chest].transform;
            Vector3 to = cordOn != null ? chestT.InverseTransformDirection((cordOn.LassoBelly - bodies[(int)BodyId.Chest].position).normalized) : Vector3.back;
            to.x = Mathf.Max(to.x, 0.45f);
            armR = Quaternion.FromToRotation(Vector3.right, to.normalized);
            armL = Quaternion.Euler(0f, 62f + 22f * step, 24f);
            chest = Quaternion.Euler(8f + 14f * pull, 24f, 0f);
            head = Quaternion.Euler(-10f - 6f * pull, -20f, 0f);
        }
    }
}
