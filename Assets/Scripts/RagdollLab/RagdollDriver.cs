using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Lets the ragdoll be driven by anything that speaks ICharacterDriver: the offline
    /// playtest now, the network host and bots later. The lab's own LabGame keeps calling
    /// RagdollPawn.SetInput directly; both paths end in the same latched input. Attacks reach
    /// the pawn the same way, through IHitReceiver.
    /// </summary>
    [RequireComponent(typeof(RagdollPawn))]
    public sealed class RagdollDriver : MonoBehaviour, ICharacterDriver, IHitReceiver, ITeamMember, ITeamAssignable, IStaminaReadout, IGripReadout, ILaunchable, IStatusReceiver, ISlipReceiver, IFloorSlipReceiver, IPromotable, IMiniGamePawn, IWindReceiver, ICheatFlight, ICarriable, IHangPose
    {
        RagdollPawn pawn;

        public RagdollPawn Pawn => pawn != null ? pawn : (pawn = GetComponent<RagdollPawn>());

        // CharacterCommand has the same shape as PawnInput on purpose.
        public void SetCommand(in CharacterCommand command) => Pawn.SetInput(new PawnInput
        {
            move = command.Move, jump = command.Jump, shove = command.Shove, grab = command.Grab,
            sprint = command.Sprint, ability = command.Ability, ability2 = command.Ability2, ability3 = command.Ability3,
            interact = command.Interact, aim = command.Aim, shoveHeld = command.ShoveHeld,
            skill = command.Skill, emote = command.Emote, reel = command.Reel,
            skillHeld = command.SkillHeld, abilityHeld = command.AbilityHeld, ability3Held = command.Ability3Held,
        });

        public Transform FollowTarget => Pawn.Hips.transform;

        public int Team => Pawn.Team;

        // Set by whoever spawns the pawn outside the lab (the offline playtest of a mode scene).
        public void AssignTeam(int team)
        {
            Pawn.Team = team;
            string name = ChessFight.Game.PlayerProfile.Name;
            Pawn.DisplayName = string.IsNullOrEmpty(name) ? "나" : name;
            Pawn.IsSelf = true;
            MatchNameplate.Attach(Pawn);
            SpeakingPiece.Attach(Pawn, 0);
        }

        public float Stamina01 => Pawn.Stamina;

        // R642: the Pawn Rush grab HUD (GripHudGui).
        public bool GripHeld => Pawn.BeingHeld;
        public float GripEscape01 => Pawn.EscapeProgress;
        public bool HeldAt(out Vector3 grip) => Pawn.HeldGrip(out grip);
        public bool HoldingPiece(out Vector3 grip) => Pawn.HoldingPawn(out grip);

        // R1010: where the grab cue floats - over the piece's drawn top, where its name tag sits (MatchNameplate).
        public bool OverHead(out Vector3 point)
        {
            var head = Pawn.bodies[(int)BodyId.Head];
            point = head != null ? head.position + Vector3.up * Pawn.NameplateRise : default;
            return head != null;
        }

        // `position` is the ground point; the hips go standHeight above it, as LabGame.Respawn does.
        // RagdollPawn.Teleport lets go of everything first (wall, hands, anyone holding it).
        public void Teleport(Vector3 position, Quaternion rotation) =>
            Pawn.Teleport(position + Vector3.up * (Pawn.standHeight + 0.02f), rotation * Vector3.forward);

        public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) =>
            Pawn.TakeHit(push, knockdownSeconds, staminaDamage, dropFromWallOrRide);

        // A launch pad or a spring lift (M7), worked out from where the feet would be standing.
        public Vector3 LaunchFrom => Pawn.Hips.position - Vector3.up * Pawn.standHeight;

        public void Launch(Vector3 velocity) => Pawn.Launch(velocity);

        // Carried along a device's way (R1126, the King's cabinet's pneumatic tubes): the pawn's outer flight.
        public Vector3 HipsPosition => Pawn.Hips.position;

        public void CarryTo(Vector3 hips, Vector3 velocity, float gain) => Pawn.Fly(hips, velocity, 0f, default, gain);

        public void EndCarry(Vector3 velocity) => Pawn.EndFlight(velocity);

        // R1131: carried hanging from the course eagle's legs, the arms up to them.
        public void HangFrom(Vector3 hands) => Pawn.HangFrom(hands);

        // An air vent's drift (Pawn Rush grand stair hall, R301).
        public bool Blow(Vector3 velocity) => Pawn.Blow(velocity);

        // Status effects (M13).
        public bool Squash(float seconds, float immunity) => Pawn.Squash(seconds, immunity);
        public bool Stagger(float seconds) => Pawn.Stagger(seconds);

        // R1111: a course floor's slip (the King's cabinet's fresh ink) - the skills' own 미끌미끌, never over another hindrance,
        // and not given again while more than 0.3 s of it is left (each give is a message and a look on every PC).
        public bool Slip(float seconds)
        {
            var now = Pawn.CurrentCc;
            if (now != Cc4.None && now != Cc4.Slippery) return false;
            if (now == Cc4.Slippery && Pawn.CcLeft > .3f) return true;
            return Pawn.GiveCc(Cc4.Slippery, seconds, null);
        }

        // R1120: a slippery floor without the 미끌미끌 state's look and sound (the royal ice pond's ice).
        public bool FloorSlip(float seconds, float grip = 1f) => Pawn.FloorSlip(seconds, grip);

        // Pawn Rush mini-games v1.0 (R126).
        public bool Down => Pawn.State != PawnState.Active && !Pawn.Diving;
        public bool Diving => Pawn.Diving;
        public Vector3 MoveInput => Pawn.GivenMove;
        public bool SprintHeld => Pawn.SprintHeld;
        public bool GrabHeld => Pawn.GrabHeld;
        // The development builds' flight cheat (R529, DevCheats).
        public bool CheatFlying { get => Pawn.CheatFlying; set => Pawn.CheatFlying = value; }
        public bool Sprinting => Pawn.Sprinting;
        public void SpendStamina(float amount) => Pawn.SpendStamina(amount);
        public Vector3 HipsVelocity => Pawn.Hips.linearVelocity;
        public Collider Held(int hand) => hand == 0 ? (Pawn.handL != null ? Pawn.handL.HeldCollider : null)
                                                   : (Pawn.handR != null ? Pawn.handR.HeldCollider : null);
        public Vector3 HandPosition(int hand) => hand == 0 ? (Pawn.handL != null ? Pawn.handL.Center : Pawn.Hips.position)
                                                           : (Pawn.handR != null ? Pawn.handR.Center : Pawn.Hips.position);
        public bool SkillDashing => Pawn.SkillDashing;
        public int SkillUses => Pawn.SkillUses;
        public bool Carried => Pawn.OuterFlying;
        public float KnightLandedAt { get; private set; } = -1f;
        public Vector3 KnightLandedWhere { get; private set; }
        public void AddVelocity(Vector3 change) => Pawn.AddVelocity(change);
        public void HoldStill(float seconds) => Pawn.HoldStill(seconds);

        void OnEnable()
        {
            RagdollPawn.SkillFx += OnSkillFx;
            PlaytestSpawner.Respawned += OnRespawned;
        }

        void OnDisable()
        {
            RagdollPawn.SkillFx -= OnSkillFx;
            PlaytestSpawner.Respawned -= OnRespawned;
        }

        // R1034: an offline playtest's respawn guards it from the Pawn Rush skills (RagdollPawn.RespawnGuard.cs).
        void OnRespawned(ICharacterDriver who)
        {
            if (ReferenceEquals(who, this) && Pawn != null) Pawn.RespawnGuard();
        }

        void OnSkillFx(SkillFxEvent e)
        {
            if (e.by != Pawn || (e.kind != SkillFxKind.KnightLand && e.kind != SkillFxKind.KnightStomp && e.kind != SkillFxKind.KnightHome)) return;
            KnightLandedAt = Time.time;
            KnightLandedWhere = Pawn.Hips.position;
        }

        // Promotion (M11).
        public PieceKind Piece => Pawn.Piece;
        public void Promote(PieceKind piece)
        {
            Pawn.SetPiece(piece);
            // With the Pawn Rush skills (course 01's pads, R125) the new piece starts its own skill fresh.
            if (Pawn.PawnRushSkills != null) Pawn.ResetSkill();
        }
    }
}
