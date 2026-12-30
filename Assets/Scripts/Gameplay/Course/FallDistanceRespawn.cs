using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // The 8 m drop rule (Pawn Rush course 01 v0.2): a course whose floors are stacked must not let
    // a fall from the upper floor land on the part of the course below, already run. The character
    // remembers the height of the last floor it stood on; once it is more than maxDrop under it, it
    // is reported before it lands, and whoever simulates it puts it back on its last checkpoint
    // (PlaytestSpawner). Stacked floors are 9 m apart, so the report always comes first.
    //
    // A wall being climbed is not a floor: the remembered height stays at the floor under the wall,
    // so falling off a wall back to its foot is never a drop. Short planned drops (a 3 m pit, a tower
    // ledge) stay under the limit.
    //
    // Goes on the character (any ICharacterDriver; the hips are its FollowTarget). It only reports.
    //
    // R1098 (the 12-18 Steam build test, the user: "왕실 시계탑에서는 바닥에 데드 존이 없어"): no character had carried this
    // rule since course 01 v0.4 (R86, 10-08), while the sections built since lean on it in their comments - the clock
    // tower's weight shaft, bell frame and dial let a long fall land on the course below. Every pawn carries it again
    // (SteamPawnRushLink.Spawn, PlaytestSpawner), but it measures only from a floor inside an area a section has put under
    // the rule (Cover): so far the clock tower's alone. On every other course it does nothing, as before.
    public sealed class FallDistanceRespawn : MonoBehaviour
    {
        [Tooltip("Metres under the last floor stood on that count as a fall.")]
        [SerializeField] float maxDrop = 8f;
        [Tooltip("Seconds from the report to the respawn. 0: before the character can land below.")]
        [SerializeField] float respawnDelay;
        [Tooltip("How far under the hips a floor still counts as stood on.")]
        [SerializeField] float footReach = .9f;

        public float MaxDrop => maxDrop;
        public float RespawnDelay => respawnDelay;
        // The last floor's height, NaN until it has stood somewhere.
        public float FloorHeight { get; private set; } = float.NaN;
        // Reported and not on a floor since (R502: a new host looks for the falls it never heard of).
        public bool Falling => reported;

        public static event Action<ICharacterDriver, FallDistanceRespawn> Fell;

        // R1098: the areas under the rule, each a box in its section's frame (a destroyed or switched-off section's counts
        // for nothing).
        struct Area { public Transform Frame; public Bounds Box; }
        static readonly List<Area> areas = new List<Area>();

        // Put the box `local` (in `frame`'s space) under the rule, in place of any box `frame` had.
        public static void Cover(Transform frame, Bounds local)
        {
            Uncover(frame);
            if (frame != null) areas.Add(new Area { Frame = frame, Box = local });
        }

        public static void Uncover(Transform frame)
        {
            foreach (var list in new[] { areas, excepted })
                for (int i = list.Count - 1; i >= 0; i--)
                    if (list[i].Frame == null || list[i].Frame == frame) list.RemoveAt(i);
        }

        // R1122 (12-29, the alchemy lab's open flask): a place inside a covered area where a long fall ends in something of its
        // own (gold to splash into, a kill volume with its own delay). A character in this box is not reported; one that falls
        // on past it is. After Cover, which clears it.
        static readonly List<Area> excepted = new List<Area>();

        public static void Except(Transform frame, Bounds local)
        {
            if (frame != null) excepted.Add(new Area { Frame = frame, Box = local });
        }

        public static bool Excepted(Vector3 point) => Inside(excepted, point);

        // A point inside an area under the rule.
        public static bool Covered(Vector3 point) => Inside(areas, point);

        static bool Inside(List<Area> list, Vector3 point)
        {
            foreach (var a in list)
                if (a.Frame != null && a.Frame.gameObject.activeInHierarchy && a.Box.Contains(a.Frame.InverseTransformPoint(point)))
                    return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetAreas()
        {
            areas.Clear();
            excepted.Clear();
        }

        ICharacterDriver driver;
        Vector3 lastHips;
        bool reported;
        readonly RaycastHit[] hits = new RaycastHit[16];

        void Awake()
        {
            driver = GetComponentInChildren<ICharacterDriver>();
            if (driver == null) driver = GetComponentInParent<ICharacterDriver>();
        }

        void FixedUpdate()
        {
            // R1098: no area under the rule (every course but the clock tower): nothing to measure or remember.
            if (areas.Count == 0)
            {
                if (reported || !float.IsNaN(FloorHeight)) Forget();
                return;
            }
            var hips = driver?.FollowTarget;
            if (hips == null) return;
            Vector3 p = hips.position;
            // A respawn or any teleport moves the hips metres in one step: start over from there.
            if ((p - lastHips).sqrMagnitude > 16f) Forget();
            lastHips = p;
            if (Standing(p, out float floor))
            {
                // R1098: a floor outside every area under the rule is none to fall from.
                FloorHeight = Covered(new Vector3(p.x, floor, p.z)) ? floor : float.NaN;
                reported = false;
            }
            else if (!reported && !float.IsNaN(FloorHeight) && p.y < FloorHeight - maxDrop && !Excepted(p))
            {
                reported = true;
                Fell?.Invoke(driver, this);
            }
        }

        public void Forget()
        {
            FloorHeight = float.NaN;
            reported = false;
        }

        // A walkable surface right under the hips that is not part of this character.
        bool Standing(Vector3 hips, out float floor)
        {
            floor = 0f;
            int n = Physics.RaycastNonAlloc(hips + Vector3.up * .1f, Vector3.down, hits, footReach + .1f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider.transform.IsChildOf(transform) || h.normal.y < .5f || h.distance >= best) continue;
                var body = h.collider.attachedRigidbody;
                if (body != null && !body.isKinematic) continue;
                best = h.distance;
                floor = h.point.y;
                found = true;
            }
            return found;
        }
    }
}
