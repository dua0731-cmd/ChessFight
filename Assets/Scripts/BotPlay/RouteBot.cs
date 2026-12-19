using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Stage 0's bot brain (AI bot test, path B): it only follows the way on. It steers at a point a few metres along
    // the route the runner gives it (the section's ProgressPath for its team, else a straight line), sprints while it
    // has stamina, and jumps when it is blocked, when the floor ahead ends, when a low ledge is in front of it, or when
    // the route climbs. No skills, no grabbing, no fighting, no climbing, no human errors beyond a little wobble: the
    // later stages add those. Plain C#: the runner calls Step once a physics step and gives the result to SetInput.
    public sealed class RouteBot
    {
        // Tunables (stage 0: fixed; stage 1 moves them into personas).
        const float JumpCooldown = 1.1f;
        const float BlockedSpeed = .6f, BlockedSeconds = .5f;
        const float GapProbeAhead = 1.6f, GapProbeDepth = 3.5f;
        // A gap is jumped from its edge, not from a stride before it, and run at: from 1.6 m before the royal library's 2 m
        // gap (its start table to the dispatch table) a jump at 3.6 m/s came down in it - 125 falls a match, every bot
        // carried over by a rescue (m3002, 12-18). One wider than the jump's reach at the speed it has is dived across at
        // the jump's top, as the way pilot does (RoyalVaultRules.JumpDiveReach).
        const float EdgeJump = .2f, EdgeStep = .1f, GapSoon = 3.2f, FarLook = 4.5f, FarMargin = .3f;
        const float LedgeProbeLength = 1.1f, LedgeLow = .35f, LedgeHigh = 1.6f;
        const float ClimbRise = 1.2f, ClimbNear = 3f;
        const float SprintOn = .6f, SprintOff = .25f;
        const float WobbleDegrees = 6f, WobbleHz = .35f;

        readonly System.Random random;
        readonly float wobblePhase;
        float lastJump = -99f, blockedFor;
        bool sprinting;
        float gapJumpAt = -99f;
        Vector3 gapDir;
        bool gapDive;
        public int GapJumps { get; private set; }
        public int GapDives { get; private set; }

        public Vector3 Target { get; private set; }
        public bool Waiting { get; private set; }
        public string LastJumpReason { get; private set; } = "";
        public int Jumps { get; private set; }

        public RouteBot(int seed)
        {
            random = new System.Random(seed);
            wobblePhase = (float)random.NextDouble() * 100f;
        }

        // target: where to head now; wait: stand (a closed mini-game gate, the race not started); now: the race clock.
        public PawnInput Step(RagdollPawn pawn, Vector3 target, bool wait, float now, float dt)
        {
            Target = target;
            Waiting = wait;
            var hips = pawn.Hips;
            Vector3 at = hips.position;
            Vector3 flat = target - at;
            flat.y = 0f;
            float distance = flat.magnitude;
            var input = new PawnInput();
            if (wait && distance < 1.5f)
            {
                blockedFor = 0f;
                sprinting = false;
                input.aim = pawn.transform.forward;
                return input;
            }
            Vector3 dir = distance > 1e-3f ? flat / distance : pawn.transform.forward;
            // A slow wobble around the line, so twelve bots do not walk one rail.
            float wobble = Mathf.Sin((now + wobblePhase) * WobbleHz * Mathf.PI * 2f) * WobbleDegrees;
            dir = Quaternion.Euler(0f, wobble, 0f) * dir;
            input.move = dir;
            input.aim = dir;

            float stamina = pawn.Stamina;
            if (sprinting && stamina < SprintOff) sprinting = false;
            else if (!sprinting && stamina > SprintOn) sprinting = true;
            bool gapSoon = !wait && pawn.Grounded && stamina > .05f && !pawn.Exhausted
                           && (GapAhead(at, dir, GapProbeAhead) || GapAhead(at, dir, GapSoon));
            input.sprint = (sprinting || gapSoon) && !wait;

            if (pawn.State != PawnState.Active) { blockedFor = 0f; gapDive = false; return input; }

            Vector3 v = hips.linearVelocity;
            float speed = new Vector2(v.x, v.z).magnitude;
            blockedFor = speed < BlockedSpeed ? blockedFor + dt : 0f;

            // (over a gap too wide for the jump: the dive at the jump's top, along the way it was jumped)
            if (gapDive && !pawn.Grounded && now - gapJumpAt >= WayMapApex - .02f)
            {
                gapDive = false;
                input.move = gapDir;
                input.aim = gapDir;
                input.shove = true;
                input.sprint = true;
                GapDives++;
                return input;
            }
            if (now - gapJumpAt > 1.5f) gapDive = false;

            if (now - lastJump < JumpCooldown || !pawn.Grounded) return input;
            string reason = null;
            if (blockedFor > BlockedSeconds) reason = "blocked";
            else if (GapAhead(at, dir, GapProbeAhead))
            {
                float edge = EdgeAhead(at, dir);
                if (edge >= 0f && edge > EdgeJump + speed * dt) return input;   // (on to its edge)
                reason = "gap";
                float far = FarSide(at, dir, Mathf.Max(edge, 0f), out float rise);
                gapJumpAt = now;
                gapDir = dir;
                gapDive = far < 0f || far > (float)ChessFight.Network.RoyalVaultRules.JumpReach(rise, Mathf.Max(speed, 2f)) - FarMargin;
                GapJumps++;
            }
            else if (LedgeAhead(at, dir)) reason = "ledge";
            else if (target.y - at.y > ClimbRise && distance < ClimbNear) reason = "climb";
            if (reason != null)
            {
                input.jump = true;
                lastJump = now;
                blockedFor = 0f;
                LastJumpReason = reason;
                Jumps++;
            }
            return input;
        }

        static readonly RaycastHit[] hits = new RaycastHit[8];

        static readonly float WayMapApex = WayMap.ApexTime;

        // No floor under the point `ahead` metres on (within GapProbeDepth below the hips).
        static bool GapAhead(Vector3 hips, Vector3 dir, float ahead)
        {
            Vector3 from = hips + dir * ahead + Vector3.up * .3f;
            return !SolidHit(from, Vector3.down, GapProbeDepth + .3f);
        }

        // How far on the floor ends (to EdgeStep), -1 if not within GapProbeAhead.
        static float EdgeAhead(Vector3 hips, Vector3 dir)
        {
            int steps = Mathf.RoundToInt(GapProbeAhead / EdgeStep);
            for (int i = 0; i <= steps; i++)
                if (GapAhead(hips, dir, i * EdgeStep)) return i * EdgeStep;
            return -1f;
        }

        // Where the floor goes on again past the edge (metres from the hips), -1 if not within FarLook; rise: its top over the
        // floor the bot stands on.
        static float FarSide(Vector3 hips, Vector3 dir, float edge, out float rise)
        {
            rise = 0f;
            float y0 = FloorY(hips, out float under) ? under : hips.y - .3f;
            int steps = Mathf.RoundToInt(FarLook / EdgeStep);
            for (int i = Mathf.RoundToInt(edge / EdgeStep) + 1; i <= steps; i++)
                if (FloorY(hips + dir * (i * EdgeStep), out float y)) { rise = y - y0; return i * EdgeStep; }
            return -1f;
        }

        // The top of the floor under p (from 0.3 m over it down to GapProbeDepth under it).
        static bool FloorY(Vector3 p, out float y)
        {
            y = float.MinValue;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * .3f, Vector3.down, hits, GapProbeDepth + .3f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].collider != null && hits[i].collider.GetComponentInParent<RagdollPawn>() == null && hits[i].point.y > y) y = hits[i].point.y;
            return y > float.MinValue;
        }

        // Something at shin height in front, nothing at head height: a lip to hop.
        static bool LedgeAhead(Vector3 hips, Vector3 dir)
        {
            Vector3 feet = hips - Vector3.up * .55f;
            return SolidHit(feet + Vector3.up * LedgeLow, dir, LedgeProbeLength)
                && !SolidHit(feet + Vector3.up * LedgeHigh, dir, LedgeProbeLength);
        }

        // A hit on anything that is not a pawn's own body part (a character's colliders carry an ICharacterDriver above).
        static bool SolidHit(Vector3 from, Vector3 dir, float length)
        {
            int n = Physics.RaycastNonAlloc(from, dir, hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].collider != null && hits[i].collider.GetComponentInParent<RagdollPawn>() == null) return true;
            return false;
        }
    }
}
