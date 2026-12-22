using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // No kicks from whoever starts to climb (R1131 v3, 12-23). A pawn that takes hold of a wall is put into its climbing pose in a
    // single physics step (RagdollPawn.ApplyClimbPose: every body kinematic and moved, up to half a metre), so for that moment
    // its head and feet are clubs nothing stops: in the font, where everyone climbs out between the others, they threw bots at
    // 17 to 70 m/s, one of them 47 m up (PITFALLS 150, 171). That code is every map's and the user's to decide on. Here, on the PC
    // that simulates the characters, he passes through those beside him from the step he starts in until the two are clear of
    // each other, and a hand that has him in that step loses its grip (welded to him, it was torn along at 100 m/s; it may take
    // hold of him again as he climbs). The same when he comes off the wall: climbers go up through each other, and the one who
    // lets go or steps over the top inside another would be squeezed out.
    //   Whoever owns one calls Step each physics step after the pawns' own (RagdollPawn steps at -50) with everyone near what is
    // climbed, and Clear when it stops.
    public sealed class ChapelElbows
    {
        sealed class Someone
        {
            public ICharacterDriver Who;
            public Component Root;
            public Rigidbody Hips;
            public bool Climbs;
        }

        sealed class Pair
        {
            public Someone A, B;
            public float Since, Look;
            public readonly List<(Collider a, Collider b)> Off = new List<(Collider, Collider)>();
        }

        // Beside: hips closer than this are in a starting climber's reach. Least: the climb's violent beginning; after it the two
        // meet again as soon as neither lies more than Deep in the other (looked at every Often), at the latest after Most.
        const float Beside = 1.4f, Least = .15f, Often = .05f, Most = 4f, Deep = .02f;

        readonly Dictionary<ICharacterDriver, Someone> known = new Dictionary<ICharacterDriver, Someone>();
        readonly List<Pair> pairs = new List<Pair>();

        // Climbs begun or ended beside somebody, since the last Clear.
        public int Softened { get; private set; }

        public void Step(List<ICharacterDriver> near)
        {
            float now = Time.fixedTime;
            for (int i = pairs.Count - 1; i >= 0; i--)
            {
                var pair = pairs[i];
                if (now < pair.Look) continue;
                pair.Look = now + Often;
                if (now - pair.Since < Most && Within(pair)) continue;
                Meet(pair);
                pairs.RemoveAt(i);
            }
            foreach (var who in near)
            {
                var one = Of(who);
                if (one == null) continue;
                // A pawn's bodies are kinematic while it climbs (on the PC that simulates it).
                bool climbs = one.Hips.isKinematic;
                if (climbs != one.Climbs) Changes(one, climbs, near, now);
                one.Climbs = climbs;
            }
        }

        public void Clear()
        {
            foreach (var pair in pairs) Meet(pair);
            pairs.Clear();
            known.Clear();
            Softened = 0;
        }

        Someone Of(ICharacterDriver who)
        {
            if (known.TryGetValue(who, out var one)) return one.Hips != null ? one : null;
            var hips = who.FollowTarget != null ? who.FollowTarget.GetComponent<Rigidbody>() : null;
            if (hips == null || !(who is Component root)) return null;
            one = new Someone { Who = who, Root = root, Hips = hips };
            known.Add(who, one);
            return one;
        }

        void Changes(Someone one, bool starts, List<ICharacterDriver> near, float now)
        {
            bool beside = false;
            foreach (var who in near)
            {
                if (ReferenceEquals(who, one.Who)) continue;
                var other = Of(who);
                if (other == null || (other.Hips.position - one.Hips.position).sqrMagnitude > Beside * Beside) continue;
                beside = true;
                if (starts && ChapelReach.Holds(who, one.Root.transform)) ChapelReach.Part<IHitReceiver>(who)?.ApplyHit(Vector3.zero, 0f, 0f, true);
                Part(one, other, now);
            }
            if (beside) Softened++;
        }

        void Part(Someone one, Someone other, float now)
        {
            foreach (var old in pairs)
                if (old.A == one && old.B == other || old.A == other && old.B == one)
                {
                    old.Since = now;
                    old.Look = now + Least;
                    return;
                }
            var pair = new Pair { A = one, B = other, Since = now, Look = now + Least };
            var theirs = other.Root.GetComponentsInChildren<Collider>();
            foreach (var a in one.Root.GetComponentsInChildren<Collider>())
            {
                if (!Solid(a)) continue;
                foreach (var b in theirs)
                {
                    // Not those something else keeps apart already: they are not ours to join again.
                    if (!Solid(b) || Physics.GetIgnoreCollision(a, b)) continue;
                    Physics.IgnoreCollision(a, b, true);
                    pair.Off.Add((a, b));
                }
            }
            pairs.Add(pair);
        }

        // Only between live colliders: one switched off has dropped its ignored pairs already, and Unity complains about asking.
        static void Meet(Pair pair)
        {
            foreach (var (a, b) in pair.Off)
                if (Solid(a) && Solid(b)) Physics.IgnoreCollision(a, b, false);
        }

        static bool Solid(Collider c) => c != null && c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy;

        static bool Within(Pair pair)
        {
            if (pair.A.Hips == null || pair.B.Hips == null || (pair.A.Hips.position - pair.B.Hips.position).sqrMagnitude > Beside * Beside) return false;
            foreach (var (a, b) in pair.Off)
            {
                if (!Solid(a) || !Solid(b) || !a.bounds.Intersects(b.bounds)) continue;
                if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out float deep) && deep > Deep) return true;
            }
            return false;
        }
    }
}
