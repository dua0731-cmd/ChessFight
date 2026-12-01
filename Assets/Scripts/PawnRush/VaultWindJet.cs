using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The wind of a jet on the royal vault's roof gauntlet (R928, spec v6 §4, V21): while its jet blows
    // (RoyalVaultRules.WindBlowing - a pure function of the obstacle clock, the same on every PC), every character with a part
    // inside this object's box is carried across the walk along `blow` at RoyalVaultRules.WindDrift (times WindAirScale off
    // the ground): off the walk's open edge, unless it leans into the wind or crossed the cell while the jet idled.
    //
    // A carrying wind, not a hit (the grand stair hall's AirVent with a drift speed, R301): the wind's velocity joins the
    // frame the pawn runs in (IWindReceiver, through ImportedObstacleActor.Blow), so its footing cannot cancel it and running
    // against it costs the pawn that much of its own speed; no stagger, no knockdown, the hands keep what they hold. A
    // character that cannot be carried (not a pawn: a test body) has its bodies pushed up to the same speed instead. Asked
    // every physics step of a blow, on the PC that runs the obstacles (ObstacleClock.Authority); a pawn on a wall and a
    // network puppet are kinematic and are left alone (ImportedObstacleActor.CanReceiveObstacle).
    //
    // Its box is the BoxCollider on this object (a trigger, read only for its place and size). `streaks` (pictures of the
    // wind, may be null) show while it blows, on every PC. Configure on an inactive object, before Awake.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class VaultWindJet : MonoBehaviour
    {
        // Bodies that cannot be carried gain speed at this rate up to the drift (m/s²: a pawn's own ease into a wind,
        // RagdollPawn.WindEaseIn).
        const float BodyPush = 14f;

        [Tooltip("The jet (RoyalVaultRules.WindPhase index)")]
        [SerializeField] int jet;
        [Tooltip("The wind's way in this object's frame")]
        [SerializeField] Vector3 blow = Vector3.right;
        [SerializeField] GameObject streaks;

        static readonly Collider[] found = new Collider[256];
        readonly HashSet<ImportedObstacleActor> visited = new HashSet<ImportedObstacleActor>();
        readonly HashSet<ImportedObstacleActor> carried = new HashSet<ImportedObstacleActor>();
        BoxCollider box;

        public int Jet => jet;
        // Whether the jet blows now (the Rules' clock; the same on every PC).
        public bool Blowing => RoyalVaultRules.WindBlowing(jet, ObstacleClock.Now);
        // Characters this blow has carried so far (emptied when the jet stops), and every character of every blow since it
        // woke (the checks and the bots read them; counted on the PC that runs the obstacles only).
        public int Carrying => carried.Count;
        public int Carried { get; private set; }

        // The wind's way (world, flat, unit).
        public Vector3 Way
        {
            get
            {
                var way = transform.TransformDirection(blow);
                way.y = 0f;
                return way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.zero;
            }
        }

        public void Configure(int jet, Vector3 blowLocal, GameObject streaks = null)
        {
            this.jet = jet;
            blow = blowLocal.sqrMagnitude > 1e-6f ? blowLocal.normalized : Vector3.right;
            this.streaks = streaks;
        }

        void Awake()
        {
            box = GetComponent<BoxCollider>();
            box.isTrigger = true;
            Show(Blowing);
        }

        void Update() => Show(Blowing);

        void FixedUpdate()
        {
            if (!Blowing)
            {
                carried.Clear();
                return;
            }
            if (!ObstacleClock.Authority || box == null) return;
            var t = box.transform;
            Vector3 centre = t.TransformPoint(box.center), half = Vector3.Scale(box.size, YardKit.Abs(t.lossyScale)) * .5f;
            int n = Physics.OverlapBoxNonAlloc(centre, half, found, t.rotation, ~0, QueryTriggerInteraction.Ignore);
            var way = Way;
            float drift = (float)RoyalVaultRules.WindDrift, air = (float)RoyalVaultRules.WindAirScale;
            visited.Clear();
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(found[i]);
                if (actor == null || !actor.CanReceiveObstacle || !visited.Add(actor)) continue;
                float speed = drift * (actor.Grounded ? 1f : air);
                if (!actor.Blow(way * speed)) actor.Accelerate(way * BodyPush, speed, Time.fixedDeltaTime);
                if (carried.Add(actor)) Carried++;
            }
        }

        void Show(bool blowing)
        {
            if (streaks != null && streaks.activeSelf != blowing) streaks.SetActive(blowing);
        }
    }
}
