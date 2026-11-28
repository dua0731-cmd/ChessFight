using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // A round deck that tips about its own middle line (R927, Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v5.md 4.2: the royal
    // vault's chandeliers over fork 3's chasm). This object sits on the deck's top centre: the deck is a `diameter` disc
    // `thick` deep under it, and it turns about local +z (the way on) by `degrees(time)` - a RoyalVaultRules function of the
    // obstacle clock and nothing else (HANDOFF absolute rule 7; the chandeliers' ChandelierAngle, positive tipping the west
    // edge down). VaultPlate turns its leaf about a hinge on one edge and reads PlateAngle itself; this deck turns about its
    // middle, so one edge goes down as the other comes up while the two rim points on the turning line stay put, and the
    // builder hands it the angle function (as VaultMover), so it knows nothing of chandeliers.
    //
    // Riders slide off as on a VaultPlate (TiltingWoodenBridge's wet planks): while steeper than `slipAngle` either way the
    // deck is slippery and the PC that moves them (ObstacleClock.Authority) pulls them down its slope, capped, through
    // ImportedObstacleActor.Accelerate; nobody is moved by script otherwise. Downhill is the lowered edge's way: off the deck
    // into the pit (the chandeliers' west side, respawn CP7), never toward a neighbour along the turning line.
    //
    // Configure builds the deck at once, not in Awake: the validators build the vault in Edit mode, where Awake never runs,
    // and must still find the deck, its collider and its CourseFloor (PITFALLS #90). Configure it on an INACTIVE object; a
    // lambda handed to it must not capture a loop variable (copy the index first, PITFALLS #91). The rim cue is the cue
    // builder's child of this root, the chandelier's arms and cage the builder's pictures on it.
    public sealed class VaultTipDeck : Obstacle
    {
        public const string DeckName = "RV tip deck";

        // The see-through threshold (deg).
        const float SeeAngle = .5f;

        [SerializeField] float diameter = (float)RoyalVaultRules.ChandelierDiameter;
        [SerializeField] float thick = (float)RoyalVaultRules.ChandelierThick;
        [SerializeField] float slipAngle = (float)RoyalVaultRules.ChandelierSlipAngle;
        // The pull down the slope while slipping (m/s^2) and its speed cap (m/s): VaultPlate's 6 and 4 unless Configure says.
        [SerializeField] float slideAssist = 6f, slideLimit = 4f;
        // R927: the throw as it turns steeper than slipAngle - once a tip, per character: knocked down throwKnockdown s and pushed
        // throwPush m/s down its slope, throwLift up (0 s: none). The deck turns about the way on, so a rider on its turning line
        // hardly moves as it tips, and a pawn walks a 35 deg slope: without the throw the slide alone threw nobody off.
        [SerializeField] float throwPush, throwLift, throwKnockdown;
        // Steeper than this (deg) the deck throws; the slide starts at slipAngle (a rider still stepping off as it starts to
        // tip is only pulled).
        [SerializeField] float throwAngle = 20f;

        // VaultPlate's wet planks, a material of this deck's own (made the first time a deck turns steep, in Play only).
        static PhysicsMaterial wet;

        Func<double, double> degrees;
        GameObject deck;
        Collider deckCollider;
        CameraSeeThrough see;
        bool built;
        float angle;
        readonly HashSet<Collider> riders = new HashSet<Collider>();
        readonly HashSet<ImportedObstacleActor> pulled = new HashSet<ImportedObstacleActor>();
        readonly HashSet<ImportedObstacleActor> thrown = new HashSet<ImportedObstacleActor>();   // this tip's (cleared once level)

        // The deck's collider (its transform's up shows which way it tips).
        public Collider Deck => deckCollider;
        // Degrees it was turned about local +z at the last physics step.
        public float Angle => angle;
        // Steeper than SlipAngle at the last physics step: the deck is wet and pulls its riders down.
        public bool Slipping => Mathf.Abs(angle) > slipAngle;
        public float SlipAngle => slipAngle;
        public float Diameter => diameter;

        // The turn at a clock time (what Evaluate is given), for validators and bots.
        public double DegreesAt(double time) => degrees != null ? degrees(time) : 0.0;

        // On an inactive object, before Awake. Builds the deck now, once: a later call changes the turn, not the deck.
        public void Configure(Func<double, double> degrees, double slipAngle, float diameter, float thick, float slideAssist = 6f, float slideLimit = 4f,
                              float throwPush = 0f, float throwLift = 0f, float throwKnockdown = 0f, float throwAngle = 20f)
        {
            this.throwAngle = throwAngle;
            this.degrees = degrees;
            this.slipAngle = (float)slipAngle;
            this.diameter = diameter;
            this.thick = thick;
            this.slideAssist = slideAssist;
            this.slideLimit = slideLimit;
            this.throwPush = throwPush;
            this.throwLift = throwLift;
            this.throwKnockdown = throwKnockdown;
            Build();
        }

        // The throw's push, lift and knockdown (the validators read them).
        public float ThrowPush => throwPush;
        public float ThrowLift => throwLift;
        public float ThrowKnockdown => throwKnockdown;
        public float ThrowAngle => throwAngle;

        // The pull's strength and cap (the validators read them).
        public float SlideAssist => slideAssist;
        public float SlideLimit => slideLimit;

        protected override void Awake()
        {
            Build();   // a no-op after Configure
            base.Awake();
        }

        void Build()
        {
            if (built) return;
            built = true;
            // A deck already under this root (a copy of a built one) is kept, not doubled.
            var old = transform.Find(DeckName);
            deck = old != null
                ? old.gameObject
                : YardKit.Cylinder(transform, DeckName, new Vector3(0f, -thick * .5f, 0f), Vector3.up, diameter, thick,
                                   RoyalVaultLook.Greybox, YardKit.Solid.NoClimb);
            if (!deck.TryGetComponent<CourseFloor>(out _)) deck.AddComponent<CourseFloor>();
            if (!deck.TryGetComponent(out see))
            {
                see = deck.AddComponent<CameraSeeThrough>();
                see.enabled = false;
            }
            deckCollider = deck.GetComponent<Collider>();
        }

        static PhysicsMaterial Wet
        {
            get
            {
                if (wet == null)
                    wet = new PhysicsMaterial("RV wet deck")
                    {
                        dynamicFriction = .04f,
                        staticFriction = .04f,
                        frictionCombine = PhysicsMaterialCombine.Minimum,
                        bounciness = 0f,
                        hideFlags = HideFlags.DontSave
                    };
                return wet;
            }
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            position = StartPosition;
            // Wrapped in double before narrowing (Obstacle.WrapDegrees). Turning about local +z lifts the local +x edge.
            rotation = degrees == null ? StartRotation : StartRotation * Quaternion.AngleAxis((float)(degrees(time) % 360.0), Vector3.forward);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            angle = (float)DegreesAt(ObstacleClock.Now + phase);
            bool tilted = Mathf.Abs(angle) > SeeAngle;
            if (see != null && see.enabled != tilted) see.enabled = tilted;
            bool slip = Slipping;
            if (deckCollider != null)
            {
                var surface = slip ? Wet : null;
                if (deckCollider.sharedMaterial != surface) deckCollider.sharedMaterial = surface;
            }
            if (!slip) thrown.Clear();   // level again: the next tip throws anew
            if (!slip || !ObstacleClock.Authority || deck == null)
            {
                riders.Clear();
                return;
            }
            // Down the deck's slope, along its surface: off its lowered edge.
            var downhill = Vector3.ProjectOnPlane(Vector3.down, deck.transform.up).normalized;
            pulled.Clear();
            foreach (var c in riders)
            {
                var actor = ImportedObstacleActor.Find(c);
                if (actor == null || !pulled.Add(actor)) continue;
                if (throwKnockdown > 0f && Mathf.Abs(angle) > throwAngle && thrown.Add(actor))
                {
                    var push = downhill * throwPush + Vector3.up * throwLift;
                    actor.AddObstacleHit(push, throwKnockdown);
                    YardKit.ReportHit(c.GetComponentInParent<ICharacterDriver>(), this, new Vector3(push.x, 0f, push.z), throwKnockdown);
                }
                actor.Accelerate(downhill * slideAssist, slideLimit, Time.fixedDeltaTime);
            }
            riders.Clear();
        }

        // The deck's collisions arrive here (it is this body's collider): whoever touches it this step. Only collected; the
        // pull is given in the next FixedUpdate (HANDOFF absolute rule 14).
        void OnCollisionStay(Collision c)
        {
            if (c.collider != null && c.collider.GetComponentInParent<ICharacterDriver>() != null) riders.Add(c.collider);
        }
    }
}
