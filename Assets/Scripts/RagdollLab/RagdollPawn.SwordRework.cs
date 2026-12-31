using UnityEngine;

namespace ChessFight.RagdollLab
{
    // JY-sword-rework (2026-12-05, Core/SwordVariants.cs): what Sword Fight's new versions read of a knockdown. Getters only -
    // no mode plays differently because of this file (but PressProne, 2026-12-31: only the king's third skill calls it). The rule itself lives in the mode (SwordFightPawn.Down): a hit on a
    // piece that is already down passes what it still owes plus a little (DownDelay) instead of a fresh count, which
    // Knockdown already takes as "this much more lying" (it restarts the count at the seconds a hit carries).
    public partial class RagdollPawn
    {
        /// <summary>Seconds of lying the pawn still owes before it gets up (BeginGetUp); 0 when it is not knocked down
        /// (standing, getting up, in a dive). A hit's knockdown counts time spent lying (knockdownHold), a fall without one
        /// plain time (GetUpDelay). The host's number: a network puppet keeps no count and reads 0.</summary>
        public float KnockdownLeft => NetworkPuppet || State != PawnState.Ragdoll || Diving ? 0f
            : knockdownHold > 0f ? Mathf.Max(0f, knockdownHold - knockdownLying)
            : Mathf.Max(0f, GetUpDelay(P) - stateTimer);

        /// <summary>The lying a hit's knockdown asked for in all (0 when not down, or down without a hit's count).</summary>
        public float KnockdownHold => NetworkPuppet || State != PawnState.Ragdoll || Diving ? 0f : knockdownHold;

        // ---------------------------------------------------------------- held down flat (2026-12-31, the king's third skill)

        Vector3 proneHead = Vector3.forward;
        float proneUntil = -1f;

        /// <summary>Something holds the knocked-down body flat on its front now (<see cref="PressProne"/>): its arms lie out
        /// ahead of it. Never true outside Sword Fight's reworked version.</summary>
        public bool Prone => proneUntil >= 0f && State == PawnState.Ragdoll && !Diving && Time.fixedTime <= proneUntil;

        /// <summary>
        /// One physics step of being held to the floor, face down, the head toward <paramref name="head"/>: a pawn that is
        /// knocked down (nothing happens to one that is not) is thrown onto its front, stops sliding, and will not start
        /// to get up for <paramref name="keep"/> s more. Call it every step it lasts; let go, the body is limp again and
        /// gets up by itself. The host's (a puppet is where it is told to be).
        /// </summary>
        public void PressProne(Vector3 head, float keep, float dt)
        {
            if (NetworkPuppet || State != PawnState.Ragdoll || Diving || dt <= 0f) return;
            head.y = 0f;
            if (head.sqrMagnitude > 1e-4f) proneHead = head.normalized;
            proneUntil = Time.fixedTime + dt * 2.5f;
            // Lying time still owed: at least this much, whatever kind of fall it was.
            if (knockdownHold <= 0f) { knockdownHold = keep; knockdownLying = 0f; stateTimer = 0f; }
            else if (knockdownHold - knockdownLying < keep) knockdownHold = knockdownLying + keep;
            if (!groundFound || bodies[0].position.y - groundY > standHeight + 0.9f) return;   // in the air: it falls first
            Vector3 n = groundNormal.y > 0.5f ? groundNormal : Vector3.up;
            Vector3 along = Vector3.ProjectOnPlane(proneHead, n);
            if (along.sqrMagnitude < 1e-4f) return;
            // The hips' front faces the floor and their up (the spine) points along the head's way, as a dive lies (R513).
            Quaternion error = Quaternion.LookRotation(-n, along.normalized) * Quaternion.Inverse(bodies[0].rotation);
            error.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            if (!float.IsNaN(axis.x) && axis.sqrMagnitude > 1e-8f)
            {
                Vector3 want = Vector3.ClampMagnitude(axis.normalized * (angle * Mathf.Deg2Rad * ProneTurnGain), ProneTurnRate);
                float follow = 1f - Mathf.Exp(-ProneFollow * dt);
                foreach (int i in ProneCore) bodies[i].angularVelocity = Vector3.Lerp(bodies[i].angularVelocity, want, follow);
            }
            // The weight on its back: down hard until it is flat, then only enough to stay so; and it does not slide.
            float flat = Mathf.Clamp01(1f - Mathf.Abs(angle) / 90f);
            float grip = Mathf.Exp(-ProneGrip * dt);
            foreach (int i in ProneCore)
            {
                bodies[i].AddForce(-n * Mathf.Lerp(PronePush, PronePush * 0.35f, flat), ForceMode.Acceleration);
                Vector3 v = bodies[i].linearVelocity, up = Vector3.Project(v, n);
                bodies[i].linearVelocity = up + (v - up) * grip;
            }
        }

        static readonly int[] ProneCore = { (int)BodyId.Hips, (int)BodyId.Chest };
        // How hard it turns onto its front (1/s of the angle left, at most rad/s; 1/s it takes over from the body's own spin),
        // how hard it is pressed (m/s2, over gravity) and how fast it stops sliding (1/s).
        const float ProneTurnGain = 11f, ProneTurnRate = 10f, ProneFollow = 45f, PronePush = 22f, ProneGrip = 7f;

        /// <summary>One arm laid out on the floor past the head, a little out to its own side.</summary>
        Quaternion ProneReach(bool left)
        {
            Vector3 side = Vector3.Cross(Vector3.up, proneHead);
            Vector3 aim = proneHead + side * (left ? -0.5f : 0.5f) - Vector3.up * 0.04f;
            // Face down the body's left is still its left (it lies along the head's way): the arms do not cross.
            Vector3 local = bodies[(int)BodyId.Chest].transform.InverseTransformDirection(aim.normalized);
            return Quaternion.FromToRotation(left ? Vector3.left : Vector3.right, local);
        }

        /// <summary>2026-12-06 (Sword Fight's RushUlt, SwordFightSkills.UltRush.cs): the ultimate slot's key, as Pawn Rush's Q
        /// presses it - the next step's PlanKeys takes it when the slot holds a skill. Sword Fight never hands the pawn this
        /// bit otherwise (its ability2 is the sword's control style).</summary>
        public void PressUltKey() => input.ability2 = true;

        /// <summary>A press of <see cref="PressUltKey"/> not taken yet is dropped (Q called off before the pawn read it).</summary>
        public void ClearUltKey() => input.ability2 = false;
    }
}
