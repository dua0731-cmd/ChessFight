using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // Water: the sea around the Queen of the Hill tower, or any fall that should
    // end a climb. A character that touches it with any part is reported once
    // through Entered; what happens next is the mode's business (stage one: back
    // to a checkpoint after RespawnDelay; stage two: out of the round).
    //
    // It only reports. It does not move anyone: the machine that simulates the
    // characters decides, and ICharacterDriver.Teleport lets go of everything.
    // Characters that can float ask SurfaceAt every step (the ragdoll bobs on the
    // top of the box until it is put back).
    //
    // The box is read as axis-aligned: rotate the water's parent, not the zone.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WaterZone : MonoBehaviour
    {
        [Tooltip("Seconds a character spends in the water before it is put back.")]
        [SerializeField] float respawnDelay = 5f;
        public float RespawnDelay => respawnDelay;

        [Tooltip("Off: characters float in it but nobody is told (J's pads put them back themselves, not the course).")]
        [SerializeField] bool report = true;
        public bool Report { get => report; set => report = value; }

        [Tooltip("The fastest anyone goes down into it (m/s): one from high up is not carried to its bottom. 0: as fast as they fall.")]
        [SerializeField] float softFall;
        public float SoftFall { get => softFall; set => softFall = value; }

        // The top of the box: where the water ends and the air begins.
        public float SurfaceHeight => Box.bounds.max.y;

        static readonly List<WaterZone> active = new List<WaterZone>();
        BoxCollider box;
        BoxCollider Box => box != null ? box : (box = GetComponent<BoxCollider>());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            active.Clear();
            ChessFight.Game.OrbitCamera.FloorAt = CameraFloor;
        }

        // R442: the following camera stays a little over any water it would go under (OrbitCamera.FloorAt): from
        // under the surface the water is not drawn and the sky showed through.
        const float CameraClearance = .3f;
        static float CameraFloor(Vector3 point) => SurfaceAt(point, out float surface) ? surface + CameraClearance : float.NegativeInfinity;

        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);

        // Is this point in water (or up to `above` metres over its surface)? If so,
        // where is the surface. For floating: the point is usually the hips.
        public static bool SurfaceAt(Vector3 point, out float surface, float above = 0f)
        {
            foreach (var zone in active)
            {
                var b = zone.Box.bounds;
                if (point.x < b.min.x || point.x > b.max.x || point.z < b.min.z || point.z > b.max.z) continue;
                if (point.y < b.min.y || point.y > b.max.y + above) continue;
                surface = b.max.y;
                return true;
            }
            surface = 0f;
            return false;
        }

        // Once per dip, not once per limb: a ragdoll is a dozen colliders, so they
        // are counted in and out and only the first one in is reported.
        public static event Action<ICharacterDriver, WaterZone> Entered;

        // R1072 12-17: every dip, reported or not, with the first collider in - for what only shows it (every map's
        // splash, PawnRush's WaterSplashAuto). Never changes what happens to the character.
        public static event Action<ICharacterDriver, WaterZone, Collider> Touched;

        readonly Dictionary<ICharacterDriver, int> inside = new Dictionary<ICharacterDriver, int>();

        // Is any part of this character in the water now (R502: a new host looks for the dips it never heard of).
        public bool Holds(ICharacterDriver driver) => driver != null && inside.ContainsKey(driver);
        readonly List<ICharacterDriver> gone = new List<ICharacterDriver>();

        void Awake() => Box.isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            var driver = other.GetComponentInParent<ICharacterDriver>();
            if (driver == null) return;
            inside.TryGetValue(driver, out int count);
            inside[driver] = count + 1;
            if (count == 0 && softFall > 0f) Soften(driver);
            if (count == 0 && report) Entered?.Invoke(driver, this);
            if (count == 0) Touched?.Invoke(driver, this, other);
        }

        void Soften(ICharacterDriver driver)
        {
            if (!(driver is Component character)) return;
            foreach (var body in character.GetComponentsInChildren<Rigidbody>())
            {
                if (body.isKinematic) continue;   // (moved by another PC)
                var v = body.linearVelocity;
                if (v.y < -softFall) body.linearVelocity = new Vector3(v.x, -softFall, v.z);
            }
        }

        void OnTriggerExit(Collider other)
        {
            var driver = other.GetComponentInParent<ICharacterDriver>();
            if (driver == null || !inside.TryGetValue(driver, out int count)) return;
            if (count <= 1) inside.Remove(driver);
            else inside[driver] = count - 1;
        }

        // A destroyed character never sends its exits; forget it so the table
        // does not grow over a long session.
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
            Gizmos.color = new Color(.2f, .45f, .95f, .3f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
        }
    }
}
