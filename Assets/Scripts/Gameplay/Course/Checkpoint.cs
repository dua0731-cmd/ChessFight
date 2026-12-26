using System;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // A trigger volume that becomes the respawn point once a character passes
    // through. Only a higher order replaces the current one, so running back
    // through an earlier checkpoint does not set progress back.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class Checkpoint : MonoBehaviour
    {
        [SerializeField] int order;
        public int Order => order;

        // For checkpoints built from code (the Pawn Rush course).
        public void Configure(int order) => this.order = order;

        // The floor of the trigger volume, so a respawn lands on the ground rather
        // than in mid-air at the volume's centre.
        public Vector3 RespawnPosition
        {
            get
            {
                var box = GetComponent<BoxCollider>();
                return box == null ? transform.position
                    : transform.TransformPoint(box.center - Vector3.up * (box.size.y * .5f));
            }
        }

        // A ragdoll has several colliders, so this can fire more than once per pass.
        // Listeners must be idempotent.
        public static event Action<ICharacterDriver, Checkpoint> Reached;

        // A character put past a checkpoint without walking through it (the tutorial stands the player at a lesson):
        // told as if it had, so a fall from there comes back here.
        public static void Report(ICharacterDriver driver, Checkpoint checkpoint)
        {
            if (driver != null && checkpoint != null) Reached?.Invoke(driver, checkpoint);
        }

        void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            var driver = other.GetComponentInParent<ICharacterDriver>();
            if (driver != null) Reached?.Invoke(driver, this);
        }

        // Every trigger it has, not only the first: a checkpoint widened with a second box looked as narrow as before (12-25).
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(.45f, .9f, .55f, .35f);
            Gizmos.matrix = transform.localToWorldMatrix;
            foreach (var box in GetComponents<BoxCollider>())
                if (box.isTrigger) Gizmos.DrawCube(box.center, box.size);
        }
    }
}
