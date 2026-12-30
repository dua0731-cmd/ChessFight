using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // The bottom of a cliff (Pawn Rush course 01 puts one 8 m under every module's
    // entry floor). A character that falls in is reported once; whoever simulates
    // it puts it back on its last checkpoint after RespawnDelay (the offline
    // playtest does, PlaytestSpawner). Like WaterZone it only reports and never
    // moves anyone itself, but nothing floats in it.
    //
    // The box is read as axis-aligned: rotate the volume's parent, not the volume.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class KillVolume : MonoBehaviour
    {
        [Tooltip("Seconds between falling in and coming back at the last checkpoint.")]
        [SerializeField] float respawnDelay = 1.5f;
        public float RespawnDelay => respawnDelay;

        // R1069: a box built from code with its own delay (the royal kitchen's smoke over the hearth: 3 s).
        public void SetRespawnDelay(float seconds) => respawnDelay = Mathf.Max(0f, seconds);

        // R1025 (the 12-07 2 vs 2 test: "대연회장에서 나이트 점프 스킬이 샹들리에 쪽 낙사지점과 겹쳐짐"; the user 12-08: at the
        // waltz's boarding gap, under the chandeliers): a thin box hung over a floor to catch falls from far above it (the
        // banquet hall's, 2.6 - 3.2 m over the dais's gallery, for falls off the chandeliers) also caught whoever only
        // jumped up into it from that floor - the knight's jump & stomp rises about 3 m. With fallsFromAbove a character
        // that comes up into the box (its hips still under the box's bottom as it first touches it - one falling from
        // above touches it feet first, hips well over the bottom) is let through until it is back down on the floor,
        // well over the box or far from it. (R1025's first try read FallDistanceRespawn's last floor, which no pawn had then;
        // since R1098 every pawn has it, but it remembers a floor only inside an area a section put under it.)
        [Tooltip("Let through characters that come up into it from the floor under it (a box over a floor that catches falls onto it).")]
        [SerializeField] bool fallsFromAbove;

        public void CatchOnlyFallsFromAbove() => fallsFromAbove = true;

        public static event Action<ICharacterDriver, KillVolume> Entered;

        readonly Dictionary<ICharacterDriver, int> inside = new Dictionary<ICharacterDriver, int>();
        readonly List<ICharacterDriver> gone = new List<ICharacterDriver>();
        // fallsFromAbove: characters that came up into the box from under it (not falls)
        readonly HashSet<ICharacterDriver> risen = new HashSet<ICharacterDriver>();

        // Is any part of this character in the volume now (R502: a new host looks for the falls it never heard of).
        public bool Holds(ICharacterDriver driver) => driver != null && inside.ContainsKey(driver);

        public Bounds Bounds => GetComponent<BoxCollider>().bounds;

        void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        // Once per fall, not once per limb.
        void OnTriggerEnter(Collider other)
        {
            var driver = other.GetComponentInParent<ICharacterDriver>();
            if (driver == null) return;
            if (fallsFromAbove && FromBelow(driver)) return;
            inside.TryGetValue(driver, out int count);
            inside[driver] = count + 1;
            if (count > 0) return;
            Entered?.Invoke(driver, this);
            ChessFight.Game.OrbitCamera.PutBackSoon(driver.FollowTarget, respawnDelay);   // R1127 ⑦: the camera does not follow it down
        }

        bool FromBelow(ICharacterDriver driver)
        {
            if (risen.Contains(driver)) return true;
            if (inside.ContainsKey(driver)) return false;
            var hips = driver.FollowTarget;
            if (hips == null || hips.position.y >= Bounds.min.y + .1f) return false;
            risen.Add(driver);
            return true;
        }

        // Back down on the floor under the box (hips 1.2 m under its bottom: a standing pawn's are under 1 m), 4 m over
        // its top or 4 m away from it (a respawn, a climb up a rope): its next touch is judged afresh.
        void ForgetRisen()
        {
            if (risen.Count == 0) return;
            gone.Clear();
            var box = Bounds;
            foreach (var driver in risen)
            {
                var hips = driver is UnityEngine.Object o && o == null ? null : driver.FollowTarget;
                if (hips == null) { gone.Add(driver); continue; }
                Vector3 p = hips.position;
                bool away = p.x < box.min.x - 4f || p.x > box.max.x + 4f || p.z < box.min.z - 4f || p.z > box.max.z + 4f;
                if (away || p.y < box.min.y - 1.2f || p.y > box.max.y + 4f) gone.Add(driver);
            }
            foreach (var driver in gone) risen.Remove(driver);
        }

        void OnTriggerExit(Collider other)
        {
            var driver = other.GetComponentInParent<ICharacterDriver>();
            if (driver == null || !inside.TryGetValue(driver, out int count)) return;
            if (count <= 1) inside.Remove(driver);
            else inside[driver] = count - 1;
        }

        void FixedUpdate()
        {
            ForgetRisen();
            if (inside.Count == 0) return;
            gone.Clear();
            foreach (var driver in inside.Keys)
                if (driver is UnityEngine.Object o && o == null) gone.Add(driver);
            foreach (var driver in gone) inside.Remove(driver);
        }

        void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.color = new Color(.95f, .25f, .2f, .18f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
        }
    }
}
