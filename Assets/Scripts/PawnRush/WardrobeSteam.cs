using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's steam ring (R967, beat 3): an iron that has just stopped puffs steam all round it
    // (RoyalWardrobeRules.IronSteaming - the clock's, the same on every PC), and whoever stands within SteamRadius of its
    // middle is pushed straight away from it at SteamPush, so nobody rests against a parked iron. It rides its iron (a child of
    // the iron's mover). The push is given only on the PC that simulates the characters (ObstacleClock.Authority), the way the
    // vault's wind is (VaultWindJet): a pawn's own wind ease, or a plain acceleration for bodies that have none. The ring
    // picture is shown while it steams.
    public sealed class WardrobeSteam : MonoBehaviour
    {
        const float BodyPush = 14f;

        [Tooltip("The iron (RoyalWardrobeRules.IronX index)")]
        [SerializeField] int iron;
        [SerializeField] GameObject ring;

        static readonly Collider[] found = new Collider[256];
        readonly HashSet<ImportedObstacleActor> visited = new HashSet<ImportedObstacleActor>();

        public int Iron => iron;
        public bool Steaming => RoyalWardrobeRules.IronSteaming(iron, ObstacleClock.Now);
        // Characters pushed since it woke, one a physics step each (the checks and the bots read it).
        public int Pushed { get; private set; }

        public void Configure(int iron, GameObject ring)
        {
            this.iron = iron;
            this.ring = ring;
        }

        void Awake() => Show(Steaming);

        void Update() => Show(Steaming);

        void FixedUpdate()
        {
            if (!Steaming || !ObstacleClock.Authority) return;
            Vector3 centre = transform.position;
            float radius = (float)RoyalWardrobeRules.SteamRadius, speed = (float)RoyalWardrobeRules.SteamPush;
            int n = Physics.OverlapSphereNonAlloc(centre, radius, found, ~0, QueryTriggerInteraction.Ignore);
            visited.Clear();
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(found[i]);
                if (actor == null || !actor.CanReceiveObstacle || !visited.Add(actor)) continue;
                Vector3 way = found[i].bounds.center - centre;
                way.y = 0f;
                way = way.sqrMagnitude > 1e-4f ? way.normalized : transform.right;
                if (!actor.Blow(way * speed)) actor.Accelerate(way * BodyPush, speed, Time.fixedDeltaTime);
                Pushed++;
            }
        }

        void Show(bool steaming)
        {
            if (ring != null && ring.activeSelf != steaming) ring.SetActive(steaming);
        }
    }
}
