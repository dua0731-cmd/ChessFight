using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush
{
    // A part of the royal wardrobe's chests that drives off whoever touches it (R1057): a gold ring's band as it turns over in
    // its doorway, the giant crown's rim as it comes down. Neither is a solid there - a hoop that turns over, or a rim that
    // drops to the floor, would crush a ragdoll between itself and the floor. The triggers under this object only tell who
    // touches it; every physics step whoever does is driven off, flat, the way `away` names for where its hips are:
    //   a hit    at the first touch and again every Again seconds while it lasts (IHitReceiver.ApplyHit: it lets go of what
    //            it holds): its speed off the part becomes `push` m/s and it staggers, or lies `down` seconds (YardKit's
    //            grace holds: never a chain of knockdowns);
    //   a hold   in between, its speed off the part is kept at Keep of that: nobody pushes through.
    // Every piece alike - a king is turned back as fast as a pawn, so a ring is as shut to it. While `bites` says no, nothing
    // happens. Solids of the part named in `through` let whoever it drives off through until they are clear of them, so nobody
    // is squeezed by them either.
    //
    // Only on the PC that simulates the character (YardKit.Movable). Configure before Awake; lambdas handed to it must not
    // capture a loop variable.
    public sealed class WardrobeTouch : MonoBehaviour
    {
        const float Again = .5f, Keep = .7f, Lift = .5f, ClearFor = .3f, ThroughAtMost = 3f;

        Func<Vector3, Vector3> away;
        Func<double, float> push, down;
        Func<double, bool> bites;
        Collider[] through = new Collider[0];

        readonly Dictionary<ICharacterDriver, IHitReceiver> touching = new Dictionary<ICharacterDriver, IHitReceiver>();
        readonly Dictionary<ICharacterDriver, float> last = new Dictionary<ICharacterDriver, float>();
        readonly List<Passing> passing = new List<Passing>();

        // A character the solids let through for now: since when, and when it was last driven.
        struct Passing
        {
            public ICharacterDriver Who;
            public Collider[] Parts;
            public float Since, Driven;
        }

        // Hits given since it woke (the checks and the bots read it).
        public int Hits { get; private set; }

        // `away`: from where a character's hips are (world) which way is off the part (world; its length does not count, zero
        // leaves them be). `push` (m/s) and `down` (seconds lying; null: never) at a clock time; `bites` (null: always);
        // `through`: the part's own solids that let whoever it drives off through.
        public void Configure(Func<Vector3, Vector3> away, Func<double, float> push, Func<double, float> down = null, Func<double, bool> bites = null,
                              Collider[] through = null)
        {
            this.away = away;
            this.push = push;
            this.down = down;
            this.bites = bites;
            this.through = through ?? new Collider[0];
        }

        void OnDisable()
        {
            touching.Clear();
            last.Clear();
            foreach (var p in passing) Collide(p.Parts, true);
            passing.Clear();
        }

        // Only who touches it: a hit lets go of what the hands hold, and a grip's joint may not be destroyed inside a physics
        // callback (HANDOFF absolute rule 14).
        void OnTriggerStay(Collider other)
        {
            if (away != null && YardKit.Movable(other, out var driver, out var hits)) touching[driver] = hits;
        }

        void FixedUpdate()
        {
            if (touching.Count > 0)
            {
                double t = ObstacleClock.Now;
                if (bites == null || bites(t))
                {
                    float speed = push(t), lying = down != null ? down(t) : 0f;
                    foreach (var pair in touching) Drive(pair.Key, pair.Value, speed, lying);
                }
                touching.Clear();
            }
            TakeBack();
        }

        void Drive(ICharacterDriver driver, IHitReceiver hits, float speed, float lying)
        {
            if (driver is Object gone && gone == null) return;
            var hips = driver.FollowTarget;
            if (hips == null) return;
            var off = away(hips.position);
            off.y = 0f;
            if (off.sqrMagnitude < 1e-6f) return;
            off.Normalize();
            if (through.Length > 0) LetThrough(driver);
            var body = hips.GetComponent<Rigidbody>();
            float have = body != null ? Vector3.Dot(body.linearVelocity, off) : 0f, now = Time.time;
            if (!last.TryGetValue(driver, out float before) || now - before >= Again)
            {
                bool fresh = lying > 0f && !YardKit.RecentlyDown(driver);
                // TakeHit moves a piece 1 / weight as far: times its weight, every piece goes alike.
                hits.ApplyHit((off * Mathf.Max(0f, speed - have) + Vector3.up * Lift) * Weight(driver), fresh ? lying : 0f, 0f, true);
                if (fresh) YardKit.MarkDown(driver);
                YardKit.ReportHit(driver, this, off * speed, fresh ? lying : 0f);
                last[driver] = now;
                Hits++;
                if (last.Count > 64) Forget(now);
            }
            else if (have < speed * Keep && driver is IMiniGamePawn pawn) pawn.AddVelocity(off * (speed * Keep - have));
        }

        static float Weight(ICharacterDriver driver)
        {
            var piece = driver is Component owner ? owner.GetComponentInParent<IPromotable>() : null;
            return ChessPieces.Stats(piece != null ? piece.Piece : PieceKind.Pawn).Weight;
        }

        // ------------------------------------------------------------------ the part's own solids

        void LetThrough(ICharacterDriver driver)
        {
            for (int i = 0; i < passing.Count; i++)
                if (passing[i].Who == driver)
                {
                    var again = passing[i];
                    again.Driven = Time.time;
                    passing[i] = again;
                    return;
                }
            if (!(driver is Component owner)) return;
            var parts = owner.GetComponentsInChildren<Collider>();
            Collide(parts, false);
            passing.Add(new Passing { Who = driver, Parts = parts, Since = Time.time, Driven = Time.time });
        }

        // The solids take a character back once it has been let be for a moment and is clear of them all.
        void TakeBack()
        {
            for (int i = passing.Count - 1; i >= 0; i--)
            {
                var p = passing[i];
                bool gone = p.Who is Object who && who == null;
                if (!gone && Time.time - p.Since < ThroughAtMost && (Time.time - p.Driven < ClearFor || Overlaps(p.Parts))) continue;
                if (!gone) Collide(p.Parts, true);
                passing.RemoveAt(i);
            }
        }

        bool Overlaps(Collider[] parts)
        {
            foreach (var part in parts)
            {
                if (part == null || part.isTrigger || !part.enabled) continue;
                var room = part.bounds;
                foreach (var body in through)
                    if (body != null && body.enabled && room.Intersects(body.bounds)) return true;
            }
            return false;
        }

        // Only between live colliders: a switched-off collider has dropped its ignored pairs already (and Unity complains
        // about asking).
        void Collide(Collider[] parts, bool on)
        {
            foreach (var body in through)
            {
                if (body == null || !body.enabled || !body.gameObject.activeInHierarchy) continue;
                foreach (var part in parts)
                    if (part != null && !part.isTrigger && part.enabled && part.gameObject.activeInHierarchy) Physics.IgnoreCollision(body, part, !on);
            }
        }

        // Characters long gone (a destroyed pawn's entry would stay for ever).
        void Forget(float now)
        {
            var old = new List<ICharacterDriver>();
            foreach (var pair in last)
                if (now - pair.Value > 10f || (pair.Key is Object o && o == null)) old.Add(pair.Key);
            foreach (var key in old) last.Remove(key);
        }
    }
}
