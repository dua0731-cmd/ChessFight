using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's mover (R967): a part whose pose is a Core function of the obstacle clock and the round's seed and
    // nothing else (HANDOFF absolute rule 7) - a ring, the scepter, the crown, a tiara, an earring, a robe. It stands
    // `offset(time)` from where it was placed (in the frame it was placed in), turned `turn(time)` on top of how it was
    // placed, and may be scaled by `scale(time)` (an earring's chain grows as it swings out). The functions come from
    // RoyalWardrobeRules; the builder only names them. `time` is ObstacleClock.Now + phase, and the phase stays 0: the Rules'
    // functions take the absolute clock.
    //
    // A cut - a part that is there or is not, a round's seed that changes what the Rules answer - is not a motion: the step
    // then puts the body there without sweeping it through what lies between, and nobody standing on it is told it moved
    // (Obstacle.JumpsBetween). `cuts` says so for two clock times; FollowSeed makes a change of seed one.
    //
    // Its CameraSeeThrough parts (any child that has one) are on while it moves and off while it stands still, as VaultMover's;
    // SeeThroughAlways keeps them on (R1057: the giant crown, which stands round whoever it has trapped).
    // Configure it on an INACTIVE object, before Awake evaluates the first pose. Lambdas handed to it must not capture a loop
    // variable: copy the index into a local inside the loop first.
    public sealed class WardrobeMover : Obstacle
    {
        const float MoveSpeed = .01f;

        Func<double, Vector3> offset, scale;
        Func<double, Quaternion> turn;
        Func<double, double, bool> cuts;
        Func<int> seed;
        int lastSeed;
        bool seedKnown, seeAlways;
        readonly List<CameraSeeThrough> sees = new List<CameraSeeThrough>();

        // Whether it moved this physics step.
        public bool Moving { get; private set; }

        public void Configure(Func<double, Vector3> offset, Func<double, Quaternion> turn = null, Func<double, double, bool> cuts = null,
                              Func<double, Vector3> scale = null)
        {
            this.offset = offset;
            this.turn = turn;
            this.cuts = cuts;
            this.scale = scale;
        }

        // The round's seed, read each step: when it changes, the pose it leads to is taken as a cut.
        public void FollowSeed(Func<int> seed) => this.seed = seed;

        public void SeeThroughAlways() => seeAlways = true;

        // Where it stands at a clock time, in the frame it was placed in (what Evaluate is given), for validators and bots.
        public Vector3 OffsetAt(double time) => offset != null ? offset(time) : Vector3.zero;
        public Quaternion TurnAt(double time) => turn != null ? turn(time) : Quaternion.identity;

        protected override bool JumpsBetween(double from, double to)
        {
            bool cut = cuts != null && cuts(from, to);
            if (seed == null) return cut;
            int now = seed();
            if (seedKnown && now != lastSeed) cut = true;
            lastSeed = now;
            seedKnown = true;
            return cut;
        }

        protected override void Awake()
        {
            GetComponentsInChildren(true, sees);
            // R1194: the round's seed comes after this and before the first step, and that step is a cut too (a robe that hangs on
            // no hanger this round went 75 m at a stroke in it, with a warning in every PC's log).
            if (seed != null) { lastSeed = seed(); seedKnown = true; }
            base.Awake();
            Size(ObstacleClock.Now + phase);
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            position = StartPosition + StartRotation * OffsetAt(time);
            rotation = turn != null ? StartRotation * turn(time) : StartRotation;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            double now = ObstacleClock.Now + phase;
            Size(now);
            See(MovingAt(now));
        }

        void Size(double time)
        {
            if (scale == null) return;
            var size = scale(time);
            if ((transform.localScale - size).sqrMagnitude > 1e-8f) transform.localScale = size;
        }

        // From the functions themselves over the last step, not the body: the same answer on every PC.
        bool MovingAt(double time)
        {
            double dt = Math.Max(1e-4, Time.fixedDeltaTime), before = time - dt;
            if (cuts != null && cuts(before, time)) return false;
            if (offset != null && (offset(time) - offset(before)).magnitude > MoveSpeed * dt) return true;
            return turn != null && Quaternion.Angle(turn(time), turn(before)) > .1f * dt;
        }

        void See(bool moving)
        {
            Moving = moving;
            for (int i = 0; i < sees.Count; i++)
            {
                var see = sees[i];
                bool through = moving || seeAlways;
                if (see != null && see.enabled != through) see.enabled = through;
            }
        }
    }
}
