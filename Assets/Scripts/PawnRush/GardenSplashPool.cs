using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R442 (승규 11-05, "기물이 바닥에 떨어졌을 때 물에 풍덩 한 것처럼 해"): a garden pool's surface. A piece that comes down
    // through it splashes where it goes in (GardenSplashFx), once per dip. Every PC sees its own: the pieces' colliders
    // move on every PC (a remote piece's too), so nothing is sent. The box is a thin slab round the surface, read
    // axis-aligned; `surface` is the water's height in its own frame.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class GardenSplashPool : MonoBehaviour
    {
        // A remote piece moves kinematically (no velocity to read): a fall of about 2.5 m.
        const float DefaultSpeed = 7f;

        [SerializeField] float surface;

        // How fast a remote piece goes, where a map measures it (the royal ice pond's IcePondSpeeds, R1120 12-26): its splash
        // is then the one the host sees. Without it, or when it does not know the piece, the speed above.
        public System.Func<ICharacterDriver, Vector3> PuppetSpeed;
        public int Splashes { get; private set; }
        public Vector3 LastVelocity { get; private set; }
        // R1120 12-27: each splash as it is made (who, where on the surface, how fast), on every PC: a map's own sounds with it.
        public event System.Action<ICharacterDriver, Vector3, Vector3> Splashed;

        readonly Dictionary<ICharacterDriver, int> inside = new Dictionary<ICharacterDriver, int>();
        readonly Dictionary<ICharacterDriver, float> splashedAt = new Dictionary<ICharacterDriver, float>();
        readonly List<ICharacterDriver> gone = new List<ICharacterDriver>();

        // For the builder: the surface's height over the box's middle.
        public void Configure(float surfaceOverMiddle) => surface = surfaceOverMiddle;

        void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        // R1072 12-17: the pools in the scene, so WaterSplashAuto leaves the water a pool already splashes.
        static readonly List<GardenSplashPool> pools = new List<GardenSplashPool>();
        void OnEnable() => pools.Add(this);
        void OnDisable() => pools.Remove(this);

        // Is `point` (on a water's surface) under a pool's slab?
        public static bool Covers(Vector3 point)
        {
            foreach (var p in pools)
            {
                if (p == null) continue;
                var b = p.GetComponent<BoxCollider>().bounds;
                if (point.x >= b.min.x && point.x <= b.max.x && point.z >= b.min.z && point.z <= b.max.z
                    && point.y >= b.min.y - .5f && point.y <= b.max.y + .5f) return true;
            }
            return false;
        }

        // A ragdoll is a dozen colliders: counted in and out, the first one in splashes.
        void OnTriggerEnter(Collider other)
        {
            var driver = other.GetComponentInParent<ICharacterDriver>();
            if (driver == null) return;
            inside.TryGetValue(driver, out int count);
            inside[driver] = count + 1;
            if (count > 0) return;
            // Bobbing out and back in while it floats is not a new splash.
            if (splashedAt.TryGetValue(driver, out float last) && Time.time - last < 2f) return;
            splashedAt[driver] = Time.time;
            // R444: the whole velocity - a piece going in at a slant throws its splash forward.
            var body = other.attachedRigidbody;
            var velocity = body != null && !body.isKinematic ? body.linearVelocity : PuppetSpeed != null ? PuppetSpeed(driver) : Vector3.zero;
            if (-velocity.y < 1f) velocity = new Vector3(velocity.x, -DefaultSpeed * Random.Range(.85f, 1.15f), velocity.z);
            var local = transform.InverseTransformPoint(other.bounds.center);
            var at = transform.TransformPoint(new Vector3(local.x, surface, local.z));
            Splashes++;
            LastVelocity = velocity;
            GardenSplashFx.Play(at, velocity);
            Splashed?.Invoke(driver, at, velocity);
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
                if (driver is Object o && o == null) gone.Add(driver);
            foreach (var driver in gone)
            {
                inside.Remove(driver);
                splashedAt.Remove(driver);
            }
        }
    }
}
