using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush
{
    // The royal wardrobe's big trunk (R1057; the user, 12-11: "상자가 쾅! 닫히고 몇초 동안 상자가 랜덤하게 흔들리다가 다시 열렸을
    // 때, 그 안에 있던 플레이어들이 상자 안 랜덤한 위치로 변경되어 있는 경험"). When its lid slams, and when it opens, is the clock's
    // (RoyalWardrobeRules.TrunkLid, TrunkShutAt); this does the rest of it:
    //   it slams   its two doorways shut (solids that are there only while it is shut); whoever stands in one is moved out of
    //              it first, in or out, the nearer way;
    //   it shakes  everyone inside is shoved about, all the same way, a new way every TrunkShoveEvery (TrunkShoveAngle);
    //   it opens   everyone inside is put somewhere else inside it: each in a place of their own out of the trunk's
    //              TrunkSpots, in the order the round's seed and the slam draw them (TrunkSpotOf), never where they stood.
    // Only on the PC that simulates the characters (offline, or the host); the others see it in the poses it sends. The lid,
    // the door boards and the shaking walls are pictures on WardrobeMovers.
    //
    // It sits on an object in the section's frame (its axes the section's). Configure before Awake.
    public sealed class WardrobeTrunk : MonoBehaviour
    {
        const float DoorClears = .8f, DoorPush = 2.2f, ShoveLift = .8f, StoodWithin = 2f;

        [Tooltip("Its inside: a trigger box, read for its place and size")]
        [SerializeField] BoxCollider room;
        [Tooltip("The solids in its two doorways, there only while it is shut")]
        [SerializeField] BoxCollider[] doors = new BoxCollider[0];
        Func<int> seed;

        bool shut;
        float slammedAt;
        long shove;
        readonly HashSet<ICharacterDriver> moved = new HashSet<ICharacterDriver>();
        readonly List<ICharacterDriver> people = new List<ICharacterDriver>();
        static readonly Collider[] found = new Collider[256];

        // Whether its doorways are shut; how often it has slammed, shoved someone and put someone elsewhere since it woke.
        public bool Shut => shut;
        public int Slams { get; private set; }
        public int Shoves { get; private set; }
        public int Moved { get; private set; }

        public void Configure(BoxCollider inside, BoxCollider[] doorways, Func<int> roundSeed)
        {
            room = inside;
            doors = doorways;
            seed = roundSeed;
        }

        void Awake()
        {
            foreach (var door in doors)
                if (door != null) door.enabled = false;
        }

        int Seed => seed != null ? seed() : 1;

        void FixedUpdate()
        {
            double t = ObstacleClock.Now;
            bool now = RoyalWardrobeRules.TrunkShutAt(t);
            if (now && !shut) Slam(t);
            else if (!now && shut) Open(t);
            shut = now;
            if (!shut) return;
            CloseDoors();
            long n = RoyalWardrobeRules.TrunkShoveNumber(t);
            if (n == shove) return;
            shove = n;
            ShoveAll(n);
        }

        void Slam(double t)
        {
            slammedAt = Time.time;
            shove = RoyalWardrobeRules.TrunkShoveNumber(t);
            moved.Clear();
            Slams++;
        }

        // ------------------------------------------------------------------ the doorways

        // A doorway's solid is there once nobody stands in it - or a moment after the slam, whoever does.
        void CloseDoors()
        {
            foreach (var door in doors)
            {
                if (door == null || door.enabled) continue;
                if (ObstacleClock.Authority && Time.time - slammedAt < DoorClears && Clearing(door)) continue;
                door.enabled = true;
            }
        }

        // Moves whoever stands in a doorway out of it - into the trunk or off it, whichever side of the door's middle the
        // hips are; says whether there was anyone.
        bool Clearing(BoxCollider door)
        {
            var d = door.transform;
            Vector3 centre = d.TransformPoint(door.center), half = Vector3.Scale(door.size, YardKit.Abs(d.lossyScale)) * .5f;
            int n = Physics.OverlapBoxNonAlloc(centre, half, found, d.rotation, ~0, QueryTriggerInteraction.Ignore);
            bool any = false;
            people.Clear();
            for (int i = 0; i < n; i++)
            {
                if (!YardKit.Movable(found[i], out var driver, out var hits) || people.Contains(driver)) continue;
                people.Add(driver);
                any = true;
                var hips = driver.FollowTarget;
                if (hips == null) continue;
                var along = transform.forward;
                var off = along * (Vector3.Dot(hips.position - centre, along) >= 0f ? 1f : -1f);
                var body = hips.GetComponent<Rigidbody>();
                float have = body != null ? Vector3.Dot(body.linearVelocity, off) : 0f;
                if (moved.Add(driver)) hits.ApplyHit(off * Mathf.Max(0f, DoorPush - have), 0f, 0f, true);
                else if (have < DoorPush && driver is IMiniGamePawn pawn) pawn.AddVelocity(off * (DoorPush - have));
            }
            return any;
        }

        // ------------------------------------------------------------------ whoever is inside

        // Everyone in it that this PC moves.
        List<ICharacterDriver> Inside()
        {
            people.Clear();
            if (!ObstacleClock.Authority || room == null) return people;
            var r = room.transform;
            Vector3 centre = r.TransformPoint(room.center), half = room.size * .5f;
            foreach (var driver in YardKit.CharactersNear(centre, half.magnitude + .5f))
            {
                var hips = driver.FollowTarget;
                if (hips == null) continue;
                var at = r.InverseTransformPoint(hips.position) - room.center;
                if (Mathf.Abs(at.x) > half.x || Mathf.Abs(at.y) > half.y || Mathf.Abs(at.z) > half.z) continue;
                var body = hips.GetComponent<Rigidbody>();
                if (body != null && body.isKinematic) continue;   // a puppet: the host moves it
                people.Add(driver);
            }
            return people;
        }

        void ShoveAll(long n)
        {
            float angle = (float)RoyalWardrobeRules.TrunkShoveAngle(n, Seed);
            var push = transform.rotation * (Quaternion.Euler(0f, angle, 0f) * Vector3.forward) * (float)RoyalWardrobeRules.TrunkShove + Vector3.up * ShoveLift;
            foreach (var driver in Inside())
            {
                if (!(driver is IHitReceiver hits)) continue;
                hits.ApplyHit(push, 0f, 0f, false);
                Shoves++;
            }
        }

        void Open(double t)
        {
            foreach (var door in doors)
                if (door != null) door.enabled = false;
            var inside = Inside();
            if (inside.Count == 0) return;
            long turn = RoyalWardrobeRules.TrunkTurn(t);
            var free = new List<int>();
            for (int k = 0; k < RoyalWardrobeRules.TrunkSpots; k++) free.Add(RoyalWardrobeRules.TrunkSpotOf(turn, k, Seed));
            foreach (var driver in inside)
            {
                if (free.Count == 0) break;
                // The first place drawn that is not where they stand.
                int pick = 0;
                var here = transform.InverseTransformPoint(driver.FollowTarget.position);
                for (int i = 0; i < free.Count; i++)
                {
                    var there = Spot(free[i]);
                    if ((new Vector2(there.x - here.x, there.z - here.z)).magnitude < StoodWithin) continue;
                    pick = i;
                    break;
                }
                driver.Teleport(transform.TransformPoint(Spot(free[pick])), transform.rotation);
                free.RemoveAt(pick);
                Moved++;
            }
        }

        // A place's ground point in the section's frame.
        static Vector3 Spot(int spot) =>
            new Vector3((float)RoyalWardrobeRules.TrunkSpotX(spot), (float)RoyalWardrobeRules.ChestY, (float)RoyalWardrobeRules.TrunkSpotZ(spot));
    }
}
