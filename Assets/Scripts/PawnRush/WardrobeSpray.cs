using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Object = UnityEngine.Object;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush
{
    // A giant maid's scent bottle beside a robe rail of the royal wardrobe (R1062; RoyalWardrobeRules.Perfume.cs): it puffs
    // by the obstacle clock, the same on every PC, and whoever a puff finds on a robe lets go of it and is blown in toward
    // the rail's middle - but nobody behind a robe. The box on this object (a trigger, read for its place and size) is where
    // its scent can be; whom a puff finds is the Rules' answer for where a character's hips are, in the section's frame,
    // so the checks and the bots ask the same question. A hit at the first moment a puff finds someone and again every
    // Again seconds while it does (IHitReceiver.ApplyHit: it lets go of what it holds), every piece alike.
    //
    // Whoever climbs is placed bone by bone (RagdollPawn.ApplyClimbPose: every body of it kinematic), and YardKit.Movable
    // takes a kinematic character for a network puppet - so, as WardrobeDoors does for its ladders, this looks in its box
    // itself, each physics step of a puff, on the PC that judges (ObstacleClock.Authority).
    //
    // The puff's picture (`mist`) is shown while it lasts and the bulb in the maid's hand (`bulb`) is squeezed, by the same
    // clock, on every PC. Configure before Awake.
    public sealed class WardrobeSpray : MonoBehaviour
    {
        const float Again = .8f;

        [SerializeField] int rail, side;
        [SerializeField] Transform frame, mist, bulb;
        Func<int> seed;

        static readonly Collider[] found = new Collider[512];
        readonly HashSet<ICharacterDriver> scented = new HashSet<ICharacterDriver>();
        readonly Dictionary<ICharacterDriver, float> last = new Dictionary<ICharacterDriver, float>();
        BoxCollider box;

        public int Rail => rail;
        public int Side => side;
        // Hits given since it woke (the checks and the bots read it).
        public int Hits { get; private set; }

        // `frame`: the section's frame (the Rules' points are in it). `seed`: the round's (which hangers are empty).
        public void Configure(int rail, int side, Func<int> seed, Transform frame, Transform mist, Transform bulb)
        {
            this.rail = rail;
            this.side = side;
            this.seed = seed;
            this.frame = frame;
            this.mist = mist;
            this.bulb = bulb;
        }

        void OnEnable()
        {
            box = GetComponent<BoxCollider>();
            Show(ObstacleClock.Now);
        }

        void OnDisable()
        {
            scented.Clear();
            last.Clear();
        }

        void Update() => Show(ObstacleClock.Now);

        void FixedUpdate()
        {
            double t = ObstacleClock.Now;
            if (box == null || frame == null || !ObstacleClock.Authority || !R.SprayOn(rail, side, t)) return;
            Vector3 centre = transform.TransformPoint(box.center), half = Vector3.Scale(box.size, YardKit.Abs(transform.lossyScale)) * .5f;
            int n = Physics.OverlapBoxNonAlloc(centre, half, found, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            scented.Clear();
            for (int i = 0; i < n; i++)
            {
                var driver = found[i].GetComponentInParent<ICharacterDriver>();
                if (driver == null || !scented.Add(driver)) continue;
                var hits = found[i].GetComponentInParent<IHitReceiver>();
                if (hits != null) Find(driver, hits, t);
            }
        }

        void Find(ICharacterDriver driver, IHitReceiver hits, double t)
        {
            if (driver is Object gone && gone == null) return;
            var hips = driver.FollowTarget;
            if (hips == null) return;
            Vector3 p = frame.InverseTransformPoint(hips.position);
            if (!R.SprayFinds(rail, side, p.x, p.y, p.z, t, seed != null ? seed() : 0)) return;
            float now = Time.time;
            if (last.TryGetValue(driver, out float before) && now - before < Again) return;
            // In toward the rail's middle.
            Vector3 off = frame.TransformDirection(new Vector3(-p.x, 0f, (float)R.RailZ(rail) - p.z));
            off.y = 0f;
            if (off.sqrMagnitude < 1e-6f) return;
            off.Normalize();
            var body = hips.GetComponent<Rigidbody>();
            float have = body != null ? Vector3.Dot(body.linearVelocity, off) : 0f, speed = (float)R.SprayPush, lying = (float)R.SprayDown;
            bool fresh = !YardKit.RecentlyDown(driver);
            // TakeHit moves a piece 1 / weight as far: times its weight, every piece goes alike.
            hits.ApplyHit((off * Mathf.Max(0f, speed - have) + Vector3.up * (float)R.SprayLift) * Weight(driver), fresh ? lying : 0f, 0f, true);
            if (fresh) YardKit.MarkDown(driver);
            YardKit.ReportHit(driver, this, off * speed, fresh ? lying : 0f);
            last[driver] = now;
            Hits++;
            if (last.Count > 64) Forget(now);
        }

        public static float Weight(ICharacterDriver driver)
        {
            var piece = driver is Component owner ? owner.GetComponentInParent<IPromotable>() : null;
            return ChessPieces.Stats(piece != null ? piece.Piece : PieceKind.Pawn).Weight;
        }

        // Characters long gone (a destroyed pawn's entry would stay for ever).
        void Forget(float now)
        {
            var old = new List<ICharacterDriver>();
            foreach (var pair in last)
                if (now - pair.Value > 10f || (pair.Key is Object o && o == null)) old.Add(pair.Key);
            foreach (var key in old) last.Remove(key);
        }

        // The puff's picture and the bulb, from the clock.
        void Show(double t)
        {
            float share = (float)R.SprayShare(rail, side, t), squeeze = (float)R.BulbSqueeze(rail, side, t);
            if (mist != null)
            {
                bool on = share > 0f;
                if (mist.gameObject.activeSelf != on) mist.gameObject.SetActive(on);
                if (on) mist.localScale = Vector3.one * (.35f + .65f * share);
            }
            if (bulb != null) bulb.localScale = new Vector3(1f + .2f * squeeze, 1f - .45f * squeeze, 1f + .2f * squeeze);
        }
    }
}
