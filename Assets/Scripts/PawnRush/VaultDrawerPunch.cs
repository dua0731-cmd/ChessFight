using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The punch of a drawer in the royal vault's climb face (R927, spec v3 D3 and 2.6; R929: one a cell of the 7 x 5 face):
    // while the drawer of its cell punches out (RoyalVaultRules.ClimbCellPunching: the out stroke only), whoever has a part
    // inside this object's box - in front of the drawer's front - lets go of whatever it holds and is pushed off the face:
    // ClimbPunchPush flat along `away` (the face's outward normal, -z) and ClimbPunchLift up, no knockdown, once a punch.
    //
    // Why not a YardImpact, as spec v3 has it: YardImpact judges only the characters YardKit.Movable passes, and Movable leaves
    // out every character whose hips are kinematic - its test for a network puppet - while a pawn on a wall is kinematic from
    // head to foot (RagdollPawn.ApplyClimbPose). So no YardImpact or ClimbPeel ever reaches a climber (the banquet hall's
    // champagne combs, R817: "아무 일도 일어나지 않음"). Nor does this lean on trigger events, which the project's default
    // contact pairs (ProjectSettings/DynamicsManager) may not report between two kinematic bodies: it looks for whoever overlaps
    // its box (Physics.OverlapBox: kinematic or not) every physics step of a punch, on the PC that runs the obstacles
    // (ObstacleClock.Authority), and hands the hit through IHitReceiver - RagdollPawn.TakeHit lets go of the wall first, then
    // pushes, and ignores network puppets. It is the drawer's one hit (one per moving part, PITFALLS #95), for climbers and
    // anyone else. Given in FixedUpdate, never in a physics callback (a hit lets go of what the hands hold, HANDOFF absolute
    // rule 14); judged by the Rules' clock, never by the drawer's speed.
    //
    // Its box is the BoxCollider on this object (a trigger, read only for its place and size); it rides the drawer's VaultMover
    // root. Configure on an inactive object, before Awake.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class VaultDrawerPunch : MonoBehaviour
    {
        [Tooltip("The climb face's file (0 the west) of the cell whose drawer punches")]
        [SerializeField] int file;
        [Tooltip("The climb face's row (0 at the foot) of the cell whose drawer punches")]
        [SerializeField] int row;
        [Tooltip("The push's way in this object's frame: the face's outward normal")]
        [SerializeField] Vector3 away = Vector3.back;

        static readonly Collider[] found = new Collider[256];
        readonly HashSet<ICharacterDriver> punched = new HashSet<ICharacterDriver>();
        BoxCollider box;

        public int File => file;
        public int Row => row;
        // Characters punched since it woke (the checks and the bots read it). R927 (v5 C-F3): every character the box held
        // during a punch, also one RagdollPawn.TakeHit then refuses (a network puppet, a pawn shielded by its king's call) -
        // IHitReceiver.ApplyHit tells nothing back - so a count of punches handed out (an upper bound), not of pawns moved;
        // YardKit.ReportHit's log the same.
        public int Punched { get; private set; }

        // The push a punch gives (world, m/s): ClimbPunchPush flat along `away`, ClimbPunchLift up.
        public Vector3 Push
        {
            get
            {
                var flat = transform.TransformDirection(away);
                flat.y = 0f;
                flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.zero;
                return flat * (float)RoyalVaultRules.ClimbPunchPush + Vector3.up * (float)RoyalVaultRules.ClimbPunchLift;
            }
        }

        public void Configure(int file, int row, Vector3 awayLocal)
        {
            this.file = file;
            this.row = row;
            away = awayLocal.sqrMagnitude > 1e-6f ? awayLocal.normalized : Vector3.back;
        }

        void Awake()
        {
            box = GetComponent<BoxCollider>();
            box.isTrigger = true;
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority || box == null) return;
            // Between punches the list empties: the next punch may hit everyone again.
            if (!RoyalVaultRules.ClimbCellPunching(file, row, ObstacleClock.Now))
            {
                punched.Clear();
                return;
            }
            var t = box.transform;
            Vector3 centre = t.TransformPoint(box.center), half = Vector3.Scale(box.size, YardKit.Abs(t.lossyScale)) * .5f;
            int n = Physics.OverlapBoxNonAlloc(centre, half, found, t.rotation, ~0, QueryTriggerInteraction.Ignore);
            var push = Push;
            for (int i = 0; i < n; i++)
            {
                var driver = found[i].GetComponentInParent<ICharacterDriver>();
                if (driver == null || !punched.Add(driver)) continue;
                var hits = found[i].GetComponentInParent<IHitReceiver>();
                if (hits == null) continue;
                hits.ApplyHit(push, 0f, 0f, true);
                YardKit.ReportHit(driver, this, new Vector3(push.x, 0f, push.z), 0f);
                Punched++;
            }
        }
    }
}
