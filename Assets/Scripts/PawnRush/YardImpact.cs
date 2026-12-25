using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // A moving part whose hits come in turns (a roaming carriage's charges): a character is knocked down once a turn.
    public interface IHitTurns
    {
        // The turn now: a roaming carriage's is when its current leg started.
        double HitTurn { get; }
    }

    // A trigger shell round a moving part of the Royal Carriage Yard (a carriage, a waterwheel blade, a barrel) that
    // knocks a character away when the part runs into it. Only a part coming at the character hits: the face of the
    // part nearest the character (or the round of a ball or a drum) must move towards it, and mostly so (within 60
    // degrees), so a carriage driving away does not drag whoever is behind it along and one sliding past only brushes.
    // The push goes along the part's motion, or straight out from its line (alongShare), plus a lift, and grows with the
    // part's speed there up to a cap; a part coming on fast also knocks the character down for a moment, a slow one
    // only staggers it. With replaceSpeed the push sets the character's speed across the floor instead of adding to it,
    // so a hit sends it the same way whatever it was doing (a heavier piece still goes 1 / weight as far; R287: the 6v6
    // review found added pushes sliding 10-20 m and handing out speed along the charge). With a `course`, the part of a
    // push towards the race's way on is cut to forwardShare: a hit is never a free ride ahead.
    //
    // Through the existing IHitReceiver (the ragdoll's TakeHit, which also lets go of whatever it holds), only on the
    // PC that simulates the character (YardKit.Movable). The part's own solid collider still pushes physically; this
    // makes the result a clear knock-back instead of a body ground against a moving box, and a part with a `solid` box
    // lets a character it has just knocked down through that box until it is clear (at most 0.6 s), so the box does not
    // catch it and carry it on at its own speed. Once per character per `cooldown` (after a stagger, per staggerCooldown
    // if set), so a body lying against a part is not hit every physics step, and one knockdown a turn for a part that has
    // turns (IHitTurns; a stagger does not use the turn up).
    [RequireComponent(typeof(Collider))]
    public sealed class YardImpact : MonoBehaviour
    {
        // The shape a hit is judged by: a box (`solid`, else the shell), a ball, or a drum lying along local x (the
        // shell a capsule along x: its ends are not a front).
        public enum Body { Box, Ball, Drum }

        [Tooltip("Push (m/s) of a hit from a part that barely moves")]
        public float knockbackForce = 6f;
        [Tooltip("Extra push per m/s of the part's speed where it touches")]
        public float speedScale = .6f;
        [Tooltip("Upward part of the push (m/s)")]
        public float lift = 2.5f;
        [Tooltip("The push never goes over this (m/s), whatever the speed")]
        public float maxPush = 13f;
        [Tooltip("Parts coming at the character slower than this (m/s) do not hit: a parked cart is a wall")]
        public float minSpeed = .4f;
        [Tooltip("Coming at the character this fast (m/s) or faster, the hit also knocks it down")]
        public float knockdownSpeed = 3f;
        [Tooltip("How long a knockdown keeps the character down (s)")]
        public float knockdownSeconds = .9f;
        [Tooltip("Seconds before the same character can be hit by this part again")]
        public float cooldown = .7f;
        [Tooltip("R725: seconds before a character this part only staggered can be hit by it again, if not negative (negative: "
                 + "cooldown). A stagger lets nothing through `solid`, so a part that leaves the characters it knocks down alone "
                 + "for long (a royal vault hurdle's free half turn) keeps the staggered ones' wait short")]
        public float staggerCooldown = -1f;
        [Tooltip("Share of the push along the part's motion (1); the rest goes straight out from its line, to the side the character is on (0)")]
        [Range(0f, 1f)] public float alongShare = .7f;
        [Tooltip("The push sets the character's speed across the floor instead of adding to it")]
        public bool replaceSpeed;
        [Tooltip("The part's speed at its centre, not where it touches: a rolling piece's spin does not count")]
        public bool fromCentre;
        [Tooltip("Push along this object's +z (flat) instead of the part's motion: cargo always goes down its ramp")]
        public Transform lane;
        public Body body;
        [Tooltip("Box: the part's own box the faces are judged by, when the shell reaches further than the part")]
        public BoxCollider solid;
        [Tooltip("More of the part's own colliders let through with `solid` when it knocks someone down (R662: a timber load's "
                 + "roof over its box)")]
        public Collider[] alsoSolid;
        [Tooltip("The part stands on the floor: its underside never faces anyone (a pawn lying at its nose is in front)")]
        public bool onFloor;
        [Tooltip("The race's way on (this object's +z, flat): a push towards it is cut to forwardShare")]
        public Transform course;
        [Range(0f, 1f)] public float forwardShare = .6f;
        [Tooltip("A character dead in the part's line goes to its right (1) or its left (-1)")]
        public float centreSide = 1f;
        [Tooltip("Judge which face comes at a character by the touching part's nearest point, not the hips: a crate dropping "
                 + "onto someone lying beside it hits whatever of them is under it (R532)")]
        public bool judgePart;
        [Tooltip("Longest a knocked-down character is let through the box while still overlapping it (s): longer for a crate "
                 + "that sits where it fell (R532)")]
        public float ghostSeconds = .6f;
        [Tooltip("R662: a character let through the part and still under it once the part has come to rest (a hoist pallet "
                 + "set down on someone it could not shove clear) is lifted out on top of it at this speed (m/s); 0 never")]
        public float liftOut;
        [Tooltip("R1003: the way liftOut sends whoever is still inside out, along this object's own axis (flat) - a royal "
                 + "vault door's leaf shut on someone pushes them out of its face onto the balcony. Zero: straight up, on "
                 + "top of the part (R662's hoist pallet)")]
        public Vector3 liftOutAlong;
        [Tooltip("R1175: water between these two z of `shoreFrame` (z, z; equal: none): nobody is pushed towards it from "
                 + "either bank, only along the bank or away (a raft coming down askew over its dock)")]
        public Vector2 shore;
        public Transform shoreFrame;
        const float ShoreEdge = .9f, ShoreOff = .8f;
        [Tooltip("R662: the push (m/s) of a hit that knocks down, if not negative - kept under the part's own speed, a low load "
                 + "sweeping into the legs tips the character over itself and passes on, instead of driving it ahead to hit it "
                 + "again; staggers keep the usual push")]
        public float downPush = -1f;
        [Tooltip("R684: a knockdown's push goes against the part's motion (with downPush): the part sweeps the legs, the body "
                 + "tips back over it and it passes on, instead of the body staying where it was hit while the part slides "
                 + "through it (a timber load through a pawn's hips, 승규 11-16 \"폰이 뭔가 통과되는 느낌\")")]
        public bool downBack;
        [Tooltip("R684: seconds a knocked-down character still collides with the part before it is let through (0: at once). "
                 + "The part's own body trips it for real; only one it is still against then is let through")]
        public float ghostDelay;
        [Tooltip("R927: a shove that does not knock down lets the character through `solid` too, as a knockdown does (for at "
                 + "most ghostSeconds while it overlaps): a part closing on a wall - a royal vault door leaf swinging back to "
                 + "park against the hall's wall - pushes whoever stands in that wedge clear and never squeezes them against it")]
        public bool shoveThrough;

        IMovingSurface surface;
        IHitTurns turns;
        Collider shell;
        readonly Dictionary<ICharacterDriver, Hit> lastHit = new Dictionary<ICharacterDriver, Hit>();
        readonly List<Ghost> ghosts = new List<Ghost>();
        readonly List<Due> due = new List<Due>();
        readonly List<Waiting> waiting = new List<Waiting>();

        struct Hit
        {
            public float Time;
            public double Turn;
            public bool Down;   // a knockdown, not a stagger (staggerCooldown)
        }

        // A hit found in a trigger callback, given in the next FixedUpdate: TakeHit lets go of what the hands hold,
        // and a grip's joint may not be destroyed inside a physics callback (HANDOFF absolute rule 14).
        struct Due
        {
            public ICharacterDriver Driver;
            public IHitReceiver Receiver;
            public Vector3 Push;
            public float Down;
        }

        // R684: knocked down, to be let through after ghostDelay if still against the part.
        struct Waiting
        {
            public ICharacterDriver Who;
            public IHitReceiver Receiver;
            public float Since;
        }

        // A character the solid box lets through for now, and since when (and when liftOut last lifted it).
        struct Ghost
        {
            public ICharacterDriver Who;
            public IHitReceiver Receiver;
            public Collider[] Parts;
            public float Since;
            public float LiftedAt;
        }

        public int Hits { get; private set; }

        void Awake()
        {
            shell = GetComponent<Collider>();
            shell.isTrigger = true;
            surface = GetComponentInParent<IMovingSurface>();
            turns = GetComponentInParent<IHitTurns>();
        }

        void OnDisable()
        {
            lastHit.Clear();
            due.Clear();
            waiting.Clear();
            for (int i = ghosts.Count - 1; i >= 0; i--) Collide(ghosts[i], true);
            ghosts.Clear();
        }

        void FixedUpdate()
        {
            // The hits found last step. With replaceSpeed the character's own speed comes off now, at its weight
            // (TakeHit moves a piece 1 / weight as far), so it ends at the push / weight whatever it was doing.
            for (int i = 0; i < due.Count; i++)
            {
                var d = due[i];
                if (d.Driver is Object alive && alive == null) continue;
                var push = d.Push;
                if (replaceSpeed)
                {
                    var hips = d.Driver.FollowTarget != null ? d.Driver.FollowTarget.GetComponent<Rigidbody>() : null;
                    if (hips != null) push -= Flat(hips.linearVelocity) * Weight(d.Driver);
                }
                d.Receiver.ApplyHit(push + Vector3.up * lift, d.Down, 0f, true);
                YardKit.ReportHit(d.Driver, this, push, d.Down);
            }
            due.Clear();
            // R684 ghostDelay: knocked down a moment ago; let through now only if still against the part.
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                var w = waiting[i];
                if (w.Who is Object gone && gone == null) { waiting.RemoveAt(i); continue; }
                if (Time.time - w.Since < ghostDelay) continue;
                waiting.RemoveAt(i);
                if (w.Who is Component owner && Overlaps(owner.GetComponentsInChildren<Collider>())) LetThrough(w.Who, w.Receiver);
            }
            // The box takes a knocked-down character back once they no longer overlap (after 0.35 s), or after
            // ghostSeconds (0.6 s).
            for (int i = ghosts.Count - 1; i >= 0; i--)
            {
                var ghost = ghosts[i];
                float age = Time.time - ghost.Since;
                if (ghost.Who is Object gone && gone == null)
                {
                    Collide(ghost, true);
                    ghosts.RemoveAt(i);
                    continue;
                }
                bool keep;
                if (liftOut > 0f && Settled())
                {
                    // R662 liftOut: the part has come to rest on the floor. Whoever it still holds inside itself (it could
                    // not shove them clear - deep in a well, or a leg under its edge) is lifted out on top of it, the same
                    // speed for every piece, again every half second until clear; whoever is clear of it is taken back at
                    // once, so they step onto it rather than into it. Never squeezed out sideways by the physics. R1003:
                    // or pushed out along liftOutAlong (a door leaf shut on them: out of its face).
                    bool inside = Inside(ghost.Parts);
                    if (inside && age >= .2f && Time.time - ghost.LiftedAt >= .5f)
                    {
                        ghost.Receiver?.ApplyHit(LiftOutWay() * (liftOut * Weight(ghost.Who)), 0f, 0f, true);
                        ghost.LiftedAt = Time.time;
                        ghosts[i] = ghost;
                    }
                    keep = inside ? age < ghostSeconds + 2f : age < .35f;
                }
                // Still coming down (liftOut parts): kept while any of it is under the part's footprint too, not only
                // touching it - a knocked-down pawn topples flat faster than the pallet comes down, and must not have
                // the pallet solid again above it before it is clear (R1003: only a part that lifts them up).
                else keep = age < .35f || (age < ghostSeconds && (Overlaps(ghost.Parts) || (liftOut > 0f && !LiftsAlong && Beneath(ghost.Parts))));
                if (keep) continue;
                Collide(ghost, true);
                ghosts.RemoveAt(i);
            }
        }

        // How far a hit moves this character's piece is 1 / weight (TakeHit): times the weight, every piece the same.
        static float Weight(ICharacterDriver driver)
        {
            var piece = driver is Component owner ? owner.GetComponentInParent<IPromotable>() : null;
            return ChessPieces.Stats(piece != null ? piece.Piece : PieceKind.Pawn).Weight;
        }

        // R1003: liftOut along liftOutAlong (this object's axis, flat), or straight up (R662).
        bool LiftsAlong => liftOutAlong.sqrMagnitude > 1e-6f;

        Vector3 LiftOutWay()
        {
            if (!LiftsAlong) return Vector3.up;
            var way = transform.TransformDirection(liftOutAlong);
            way.y = 0f;
            return way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.up;
        }

        // The part not moving (a hoist pallet sitting on the floor).
        bool Settled() => surface != null && solid != null && surface.PointVelocity(solid.bounds.center).sqrMagnitude < .0025f;

        // Some part of the character under the part's own box: within its footprint and below its top (a pallet still
        // coming down on it).
        bool Beneath(Collider[] parts)
        {
            if (solid == null) return false;
            var room = solid.bounds;
            foreach (var part in parts)
            {
                if (part == null || part.isTrigger || !part.enabled) continue;
                var b = part.bounds;
                if (b.max.x > room.min.x && b.min.x < room.max.x && b.max.z > room.min.z && b.min.z < room.max.z && b.min.y < room.max.y)
                    return true;
            }
            return false;
        }

        // Some part of the character really inside the part's own colliders (more than 2 cm in), not just near them.
        bool Inside(Collider[] parts)
        {
            foreach (var part in parts)
            {
                if (part == null || part.isTrigger || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                if (Into(part, solid)) return true;
                if (alsoSolid != null)
                    foreach (var body in alsoSolid)
                        if (Into(part, body)) return true;
            }
            return false;
        }

        static bool Into(Collider part, Collider body)
        {
            if (body == null || !body.enabled || !part.bounds.Intersects(body.bounds)) return false;
            var a = part.transform;
            var b = body.transform;
            return Physics.ComputePenetration(part, a.position, a.rotation, body, b.position, b.rotation, out _, out float depth) && depth > .02f;
        }

        // R684: let through only after ghostDelay (once per knockdown; one already let through just starts again).
        void Wait(ICharacterDriver driver, IHitReceiver receiver, float now)
        {
            for (int i = 0; i < ghosts.Count; i++)
                if (ghosts[i].Who == driver) { LetThrough(driver, receiver); return; }
            for (int i = 0; i < waiting.Count; i++)
                if (waiting[i].Who == driver) return;
            waiting.Add(new Waiting { Who = driver, Receiver = receiver, Since = now });
        }

        // Knocked down again while still let through: the time starts again.
        void LetThrough(ICharacterDriver driver, IHitReceiver receiver)
        {
            if (solid == null || !(driver is Component owner)) return;
            for (int i = 0; i < ghosts.Count; i++)
                if (ghosts[i].Who == driver)
                {
                    var again = ghosts[i];
                    again.Since = Time.time;
                    ghosts[i] = again;
                    return;
                }
            var ghost = new Ghost { Who = driver, Receiver = receiver, Parts = owner.GetComponentsInChildren<Collider>(), Since = Time.time, LiftedAt = -99f };
            Collide(ghost, false);
            ghosts.Add(ghost);
        }

        // Only between live colliders: a switched-off collider has dropped its ignored pairs already (and Unity
        // complains about asking).
        void Collide(Ghost ghost, bool on)
        {
            if (ghost.Parts == null) return;
            CollideWith(solid, ghost, on);
            if (alsoSolid != null)
                foreach (var body in alsoSolid) CollideWith(body, ghost, on);
        }

        static void CollideWith(Collider body, Ghost ghost, bool on)
        {
            if (body == null || !body.enabled || !body.gameObject.activeInHierarchy) return;
            foreach (var part in ghost.Parts)
                if (part != null && !part.isTrigger && part.enabled && part.gameObject.activeInHierarchy)
                    Physics.IgnoreCollision(body, part, !on);
        }

        bool Overlaps(Collider[] parts)
        {
            if (solid == null) return false;
            var room = solid.bounds;
            if (alsoSolid != null)
                foreach (var body in alsoSolid)
                    if (body != null && body.enabled) room.Encapsulate(body.bounds);
            room.Expand(.1f);
            foreach (var part in parts)
                if (part != null && !part.isTrigger && room.Intersects(part.bounds)) return true;
            return false;
        }

        void OnTriggerStay(Collider other)
        {
            if (surface == null || !YardKit.Movable(other, out var driver, out var hits)) return;
            float now = Time.time;
            double turn = turns != null ? turns.HitTurn : double.NaN;
            if (lastHit.TryGetValue(driver, out var before) && (now - before.Time < Cooldown(before) || before.Turn == turn)) return;
            var target = driver.FollowTarget != null ? driver.FollowTarget.position : other.transform.position;
            var centre = shell.bounds.center;
            var velocity = surface.PointVelocity(fromCentre ? centre : target);
            float speed = velocity.magnitude;
            // Only a part coming at the character, through the face nearest it and mostly towards it: a carousel
            // carriage's side, swept round with it, only grazes.
            var judged = target;
            if (judgePart) judged = other is MeshCollider mesh && !mesh.convex ? other.bounds.ClosestPoint(centre) : other.ClosestPoint(centre);
            float coming = Vector3.Dot(velocity, Facing(judged, centre));
            if (coming < Mathf.Max(minSpeed, .5f * speed)) return;

            // Along the part's motion (or its lane), and straight out from its line to the side the character is on.
            var along = Flat(lane != null ? lane.forward : velocity);
            var off = Flat(target - centre);
            Vector3 direction;
            if (along.sqrMagnitude > 1e-4f)
            {
                along.Normalize();
                var side = off - along * Vector3.Dot(off, along);
                side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.Cross(Vector3.up, along) * Mathf.Sign(centreSide);
                direction = along * alongShare + side * (1f - alongShare);
            }
            else direction = off.sqrMagnitude > 1e-4f ? off : Flat(transform.forward);
            direction = Flat(direction).normalized;

            bool down = coming >= knockdownSpeed;
            float push = down && downPush >= 0f ? downPush : Mathf.Min(maxPush, knockbackForce + speed * speedScale);
            if (down && downBack) direction = -direction;
            var change = direction * push;
            if (course != null)
            {
                var on = Flat(course.forward).normalized;
                float ahead = Vector3.Dot(change, on);
                if (ahead > 0f) change -= on * (ahead * (1f - forwardShare));
            }
            if (shoreFrame != null && shore.y > shore.x)
            {
                var across = Flat(shoreFrame.forward).normalized;
                float z = shoreFrame.InverseTransformPoint(target).z, toWater = z < (shore.x + shore.y) * .5f ? 1f : -1f;
                float into = Vector3.Dot(change, across) * toWater;
                if (into > 0f)
                {
                    var bank = change - across * (into * toWater);
                    if (bank.sqrMagnitude > 1e-4f) change = bank.normalized * change.magnitude;
                }
                // Right at the edge, off it as well: sliding along it knocked down, they rolled over it.
                float edge = Mathf.Abs(z - (toWater > 0f ? shore.x : shore.y));
                if (edge < ShoreEdge && change.sqrMagnitude > 1e-4f)
                    change = (change.normalized - across * (toWater * ShoreOff)).normalized * change.magnitude;
            }
            // R659: knocked down a moment ago by another of the yard's hazards (a crate, then a passing horse; a slam's
            // wave, then a crate) it is only pushed and let through, not knocked down again: no chain of knockdowns.
            bool fresh = down && !YardKit.RecentlyDown(driver);
            due.Add(new Due { Driver = driver, Receiver = hits, Push = change, Down = fresh ? knockdownSeconds : 0f });
            if (fresh) YardKit.MarkDown(driver);
            // Letting the knocked-down body through the box only changes which pairs collide: fine in a callback.
            if (down && ghostDelay > 0f) Wait(driver, hits, now);
            else if (down || shoveThrough) LetThrough(driver, hits);
            // A stagger leaves the turn for the knockdown that may follow (a pawn caught as the charge sets off).
            lastHit[driver] = new Hit { Time = now, Turn = down ? turn : double.NaN, Down = down };
            Hits++;
            if (lastHit.Count > 64) Forget(now);
        }

        // Out of the part towards the character: the face of its box the character is nearest, or the round of a ball
        // or of a drum (whose ends face along its axle, so they never come at anyone).
        Vector3 Facing(Vector3 target, Vector3 centre)
        {
            var t = shell.transform;
            if (body == Body.Ball) return (target - centre).normalized;
            if (body == Body.Drum)
            {
                var axle = t.right;
                var p = target - centre;
                float a = Vector3.Dot(p, axle);
                var radial = p - axle * a;
                float radius = .5f, half = 0f;
                if (shell is CapsuleCollider capsule)
                {
                    float scale = Mathf.Abs(t.lossyScale.x);
                    radius = capsule.radius * scale;
                    half = Mathf.Max(0f, capsule.height * .5f * scale - radius);
                }
                return Mathf.Abs(a) - half > radial.magnitude - radius ? axle * Mathf.Sign(a) : radial.normalized;
            }
            var box = solid != null ? solid : shell as BoxCollider;
            if (box == null) return (target - centre).normalized;
            // In the box's own frame: the face whose plane the point is furthest out past (or least inside of).
            var bt = box.transform;
            var size = YardKit.Abs(bt.lossyScale);
            var q = Vector3.Scale(bt.InverseTransformPoint(target) - box.center, size);
            var h = Vector3.Scale(box.size, size) * .5f;
            float ex = Mathf.Abs(q.x) - h.x, ey = Mathf.Abs(q.y) - h.y, ez = Mathf.Abs(q.z) - h.z;
            if (onFloor && q.y < 0f) ey = float.NegativeInfinity;
            // In front of that face, not off past one of its edges (no face comes at a point beyond a corner: a pawn
            // beside a charging carriage's path, reached by its long lead, is passed and not hit).
            const float beside = .3f;
            if (ex >= ey && ex >= ez) return Mathf.Max(ey, ez) > beside ? Vector3.zero : bt.right * Mathf.Sign(q.x);
            if (ey >= ez) return Mathf.Max(ex, ez) > beside ? Vector3.zero : bt.up * Mathf.Sign(q.y);
            return Mathf.Max(ex, ey) > beside ? Vector3.zero : bt.forward * Mathf.Sign(q.z);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // How long after this hit the same character is left alone: a stagger's own staggerCooldown, if set (R725).
        float Cooldown(Hit hit) => hit.Down || staggerCooldown < 0f ? cooldown : staggerCooldown;

        // Old enough that neither the cooldown nor a turn (a charge is a few seconds) still holds it.
        void Forget(float now)
        {
            var old = new List<ICharacterDriver>();
            foreach (var pair in lastHit)
                if (now - pair.Value.Time > Mathf.Max(Mathf.Max(cooldown, staggerCooldown), 10f) || (pair.Key is Object o && o == null)) old.Add(pair.Key);
            foreach (var key in old) lastHit.Remove(key);
        }
    }
}
