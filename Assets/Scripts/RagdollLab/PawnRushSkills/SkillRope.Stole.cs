using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// A tied stole's pull on whoever is on it (R1250, the user 2027-01-01: "팽팽하거나 탄성이 있는 긴 천 느낌"): he runs off, the cloth gets
    /// longer and he slower, and then it has him back, hopping, like someone on a rubber band; two enemies on one stole come flying at each
    /// other. PROTOTYPE, only while <see cref="PawnRushSkillParams.ropeStole"/> (held in the bishop's hands: RagdollPawn.BishopStole.cs).
    /// </summary>
    public sealed partial class SkillRope
    {
        struct Spring
        {
            public float speed;    // how fast it draws him now (m/s)
            public bool loose;     // his feet have given way
            public float looseAt;
        }

        Spring springA, springB;

        /// <summary>He is on his way back along a tied stole, or how far it holds him already (0..1); which way it draws him.</summary>
        public float StoleHeld(RagdollPawn p, PawnRushSkillParams s, out Vector3 way, out bool loose)
        {
            way = Flat(NextFrom(p) - p.LassoBelly).normalized;
            loose = p == a.piece ? springA.loose : springB.loose;
            return Mathf.Clamp01(Stretch / Mathf.Max(0.2f, s.stoleHeels));
        }

        Vector3 StolePull(RagdollPawn p, PawnRushSkillParams s, out bool firm)
        {
            firm = false;
            bool first = p == a.piece;
            float dt = Time.fixedDeltaTime, over = Stretch;
            var other = first ? b : a;
            bool pair = other.kind == RopeEndKind.Piece && other.piece != null;
            Vector3 to = NextFrom(p) - p.LassoBelly;
            float d = to.magnitude;
            if (d < 1e-3f) return Vector3.zero;
            if (pair && p.RopeFalling(s.bishopRopeDrop)) return Vector3.zero;   // (one that falls takes the other along)
            Spring g = first ? springA : springB;
            float away = -Vector3.Dot(p.Hips.linearVelocity, to / d), heels = s.stoleHeels * (p.JyStrongNow || p.JyGiantNow ? s.stoleHeavy : 1f);
            // As far as it goes, or standing in it with no way on: it has him.
            if (!g.loose && p.Grounded && p.State == PawnState.Active && (over > heels || (over > heels * 0.55f && away < 0.35f)))
            {
                Loosed(ref springA, a, s);
                Loosed(ref springB, b, s);
                g = first ? springA : springB;
            }
            bool hopping = g.loose && Time.time - g.looseAt < 0.6f;
            Vector3 pull = Vector3.zero;
            float level = Flat(to).magnitude / d;
            if (p.Grounded || hopping || p.State != PawnState.Active)
            {
                if (g.loose && over > 0f) g.speed += (s.stoleSpring * (pair ? 0.7f : 1f) * over - s.stoleDrag * g.speed) * dt;
                else g.speed = Mathf.MoveTowards(g.speed, 0f, s.stoleSlide * dt);
                if (g.loose && over <= 0f && p.Grounded && !hopping) g.loose = false;   // slack: he may run again
                g.speed = Mathf.Clamp(g.speed, 0f, s.stoleMost);
                // Until then it only slows him, the more the longer it is.
                float speed = g.loose || over <= 0f ? g.speed : Mathf.Max(g.speed, Mathf.Max(0f, away) * 1.5f * Mathf.Clamp01(over / heels));
                pull = level > 0.2f ? Flat(to).normalized * speed : to / d * speed;
            }
            // At its longest it gives no more.
            float beyond = over - s.stoleGive;
            if (beyond > 0f)
            {
                firm = true;
                float speed = Mathf.Max(0f, away) / Mathf.Max(0.35f, level) + beyond * 6f;
                if (speed > pull.magnitude) pull = p.Grounded && level > 0.2f ? Flat(to).normalized * speed : to / d * speed;
            }
            if (first) springA = g;
            else springB = g;
            return pull;
        }

        /// <summary>The feet of the one at an end give way: he hops and is on his way.</summary>
        static void Loosed(ref Spring g, in End e, PawnRushSkillParams s)
        {
            var p = e.kind == RopeEndKind.Piece ? e.piece : null;
            if (p == null || g.loose || !p.Grounded || p.State != PawnState.Active) return;
            g.loose = true;
            g.looseAt = Time.time;
            p.StoleHop(p.JyStrongNow || p.JyGiantNow ? s.stoleHop * 0.6f : s.stoleHop);
        }
    }
}
