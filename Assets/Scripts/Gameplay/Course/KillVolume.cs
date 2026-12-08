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

        // R1025 (the 12-07 2 vs 2 test: "대연회장에서 나이트 점프 스킬이 샹들리에 쪽 낙사지점과 겹쳐짐"): a thin box hung
        // over a floor to catch falls from far above it (the banquet hall's, 2.6 - 3.2 m over the dais's gallery, for falls
        // off the chandeliers) also caught whoever only jumped up into it from that floor - the knight's jump & stomp rises
        // 3 m straight up. With fallsFromAbove a character is reported only if the last floor it stood on
        // (FallDistanceRespawn.FloorHeight) is above the box's bottom, or not known.
        [Tooltip("Report only characters whose last floor is above this box (a box over a floor that catches falls onto it).")]
        [SerializeField] bool fallsFromAbove;

        public void CatchOnlyFallsFromAbove() => fallsFromAbove = true;

        public static event Action<ICharacterDriver, KillVolume> Entered;

        readonly Dictionary<ICharacterDriver, int> inside = new Dictionary<ICharacterDriver, int>();
        readonly List<ICharacterDriver> gone = new List<ICharacterDriver>();

        // Is any part of this character in the volume now (R502: a new host looks for the falls it never heard of).
        public bool Holds(ICharacterDriver driver) => driver != null && inside.ContainsKey(driver);

        public Bounds Bounds => GetComponent<BoxCollider>().bounds;

        void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        // Once per fall, not once per limb.
        void OnTriggerEnter(Collider other)
        {
            var driver = other.GetComponentInParent<ICharacterDriver>();
            if (driver == null) return;
            if (fallsFromAbove && !FromAbove(driver)) return;
            inside.TryGetValue(driver, out int count);
            inside[driver] = count + 1;
            if (count == 0) Entered?.Invoke(driver, this);
        }

        bool FromAbove(ICharacterDriver driver)
        {
            if (!(driver is Component c)) return true;
            var fall = c.GetComponentInChildren<FallDistanceRespawn>();
            if (fall == null) fall = c.GetComponentInParent<FallDistanceRespawn>();
            return fall == null || float.IsNaN(fall.FloorHeight) || fall.FloorHeight > Bounds.min.y;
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
