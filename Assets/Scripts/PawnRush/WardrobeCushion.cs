using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // A bouncing cushion of the royal wardrobe's pearl necklaces (R1027; R1028: beat 2, between the cutting table and the
    // ironing board): whoever comes down on its pad on its feet is thrown (ILaunchable.Launch: the body is SET to the throw,
    // so every bounce flies the same arc whatever the pawn was doing) - RoyalWardrobeRules.CushionUp up, and across by how
    // it steers as it lands:
    //   not at all              straight up: it bounces on the spot, and may wait there for the pendulums to open.
    //   toward the next stop    within CushionAim degrees of the way there: onto the middle of that stop (`next`, in this
    //                           object's frame: the next cushion's top, or past the last one the board's rest), in the
    //                           time the throw takes to come down that high (CushionAirTo) - so a pawn that keeps
    //                           steering on rides the whole row, wherever on a pad it comes down.
    //   another way             that way, at CushionCarry.
    // "Comes down on its pad": its hips are over the pad, no higher than a standing pawn's a little over it, and it is not
    // on its way up. A pawn that is knocked down is left lying until it is up again, and nobody is thrown twice within
    // CushionRethrow.
    //
    // StateDrivenMover: what it does is decided by who lands on it, not by the obstacle clock - HANDOFF absolute rule 7 is
    // about poses, and the cushion itself never moves. Judged on the PC that simulates the characters (YardKit.Movable), in
    // FixedUpdate; a network puppet ignores the throw and moves as its host sends it. This object's y = 0 is the pad's top
    // and its +z the way on.
    public sealed class WardrobeCushion : MonoBehaviour
    {
        // How far past the pad's edge a pawn's hips may be, how far over a standing pawn's and under the pad's top, how fast
        // it may still be rising, and the least steering that counts as steering.
        const float Margin = .15f, Over = .15f, Under = .1f, MaxRise = 1f, DeadZone = .2f;

        [Tooltip("0 the first cushion past the cutting table")]
        [SerializeField] int index;
        [SerializeField] float side = 2.6f;
        [Tooltip("The stop it throws on to, in this object's frame: the middle of the next cushion's top, or where the last throw comes down on the board's rest")]
        [SerializeField] Vector3 next = new Vector3(0f, 0f, 7.2f);

        static readonly Collider[] found = new Collider[256];
        readonly Dictionary<ICharacterDriver, float> thrownAt = new Dictionary<ICharacterDriver, float>();
        readonly HashSet<ICharacterDriver> seen = new HashSet<ICharacterDriver>();

        public int Index => index;
        // Characters thrown since it woke, and how many of those on to the next stop (the checks and the bots read them).
        public int Thrown { get; private set; }
        public int ThrownOn { get; private set; }
        // The stop it throws on to, in the world.
        public Vector3 Next => transform.TransformPoint(next);

        public void Configure(int index, float side, Vector3 next)
        {
            this.index = index;
            this.side = side;
            this.next = next;
        }

        // The throw of a pawn whose feet are over `from` (the world) and that steers `move` (the world, flat, 0..1), and
        // whether that is a throw on to the next stop.
        public Vector3 ThrowFor(Vector3 from, Vector3 move, out bool on)
        {
            Vector3 up = Vector3.up * (float)RoyalWardrobeRules.CushionUp;
            on = false;
            move.y = 0f;
            if (move.magnitude < DeadZone) return up;
            Vector3 way = Next - from;
            way.y = 0f;
            if (way.sqrMagnitude > 1e-4f && Vector3.Angle(move, way) <= (float)RoyalWardrobeRules.CushionAim)
            {
                on = true;
                // `next.y`: how much higher the stop's top lies than this pad's (the board's rest lies lower).
                return way / (float)RoyalWardrobeRules.CushionAirTo(next.y) + up;
            }
            return move.normalized * (float)RoyalWardrobeRules.CushionCarry + up;
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            float reach = (float)RoyalWardrobeRules.PawnHips + Over, half = side * .5f + Margin, now = Time.time;
            Vector3 centre = transform.TransformPoint(new Vector3(0f, (reach - Under) * .5f, 0f));
            int n = Physics.OverlapBoxNonAlloc(centre, new Vector3(half, (reach + Under) * .5f + .3f, half), found, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            seen.Clear();
            for (int i = 0; i < n; i++)
            {
                if (!YardKit.Movable(found[i], out var driver, out _) || !seen.Add(driver)) continue;
                if (thrownAt.TryGetValue(driver, out float last) && now - last < (float)RoyalWardrobeRules.CushionRethrow) continue;
                if (!(driver is Component who)) continue;
                var launch = driver as ILaunchable ?? who.GetComponentInParent<ILaunchable>();
                if (launch == null) continue;
                var pawn = driver as IMiniGamePawn ?? who.GetComponentInParent<IMiniGamePawn>();
                if (pawn != null && pawn.Down) continue;
                var hips = driver.FollowTarget;
                Vector3 local = transform.InverseTransformPoint(hips != null ? hips.position : found[i].bounds.center);
                if (Mathf.Abs(local.x) > half || Mathf.Abs(local.z) > half || local.y < -Under || local.y > reach) continue;
                var body = hips != null ? hips.GetComponent<Rigidbody>() : null;
                float rise = pawn != null ? pawn.HipsVelocity.y : body != null ? body.linearVelocity.y : 0f;
                if (rise > MaxRise) continue;
                Vector3 velocity = ThrowFor(launch.LaunchFrom, pawn != null ? pawn.MoveInput : Vector3.zero, out bool on);
                launch.Launch(velocity);
                thrownAt[driver] = now;
                Thrown++;
                if (on) ThrownOn++;
            }
            if (thrownAt.Count > 64) Forget(now);
        }

        // Whoever was thrown long ago, or is gone.
        void Forget(float now)
        {
            var old = new List<ICharacterDriver>();
            foreach (var pair in thrownAt)
                if (now - pair.Value > 10f || (pair.Key is Object o && o == null)) old.Add(pair.Key);
            foreach (var key in old) thrownAt.Remove(key);
        }
    }
}
