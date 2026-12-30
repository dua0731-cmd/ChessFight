using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Gameplay
{
    /// <summary>
    /// R1259 (dy, 2026-12-30; 폰 러쉬 추가판 only, PawnRushPlus.On): those left far behind. When the first of all reaches the throne
    /// room they become "the pawn on the 7th rank" (칠랭크의 폰: faster, jumps a little higher, ploughs on, gives way less, tires less)
    /// until they are there; the moment they come in they become "the pawn that refused its promotion" (승격을 거부한 폰): an enormous
    /// pawn for some seventeen seconds that shrinks as it goes. PawnRush decides who and when (LateHelpRule), the ragdoll side is it
    /// (RagdollPawn.Giant.cs) and shows it (LateHelpTitles.cs). Neither assembly knows the other: both meet here.
    /// </summary>
    public static class LateHelp
    {
        /// <summary>The PC that simulates the match: the 7th rank on or off.</summary>
        public static Action<ICharacterDriver, bool> Seventh;
        /// <summary>The PC that simulates the match: a giant now, so many times its size, for so many seconds.</summary>
        public static Action<ICharacterDriver, float, float> Giant;
        public static Func<ICharacterDriver, bool> IsSeventh, IsGiant;
        /// <summary>The PC that simulates the match: put on this spot of the floor, facing so (the room fetches those too far behind to the
        /// throne room's door). False: it cannot be moved now (something carries it).</summary>
        public static Func<ICharacterDriver, Vector3, Quaternion, bool> Fetch;

        // The rule's numbers (LateHelpRule) that the words on the screen need too.
        public const float GiantFrom = 40f;             // m behind as the first of all comes in: from here on it will be a giant, the farther the bigger
        public const float LateFrom = 11f;              // or s after the first one: whoever comes in later than this is one too
        public const float FetchAfter = 10f, FetchFar = 35f;   // PawnRushRules.LateFetch: s after the first one, whoever has more m than this still to go

        /// <summary>Every PC, for its own screen: metres a team still has to go from a point to the throne room's door (below 0: not known,
        /// off the course); seconds since the first of all came in, as this PC saw it (below 0: nobody yet); seconds the crown still waits
        /// for those behind (0: it can be taken). Null outside a match of 폰 러쉬 추가판.</summary>
        public static Func<int, Vector3, float> ToGo;
        public static Func<float> SinceFirst, CrownWaits;

        /// <summary>What a giant breaks (columns, the door's arch): each PC has its own copy of the hall, the host says which break.</summary>
        public interface IBreaks
        {
            bool Broken { get; }
            /// <summary>Its foot in the world (what the host names it by), how thick it is and how high it stands.</summary>
            Vector3 Foot { get; }
            float Thick { get; }
            float Low { get; }
            float High { get; }
            void Break(Vector3 push);
            bool Has(Collider c);
        }

        public static readonly List<IBreaks> Breakables = new List<IBreaks>();

        /// <summary>The hall a giant's camera stays in: its frame and its box in that frame.</summary>
        public static Transform Hall;
        public static Bounds HallBox;

        /// <summary>Every PC (the host's word): the breakable whose foot is nearest to <paramref name="at"/> breaks.</summary>
        public static void BreakAt(Vector3 at, Vector3 push)
        {
            IBreaks best = null;
            float near = 2.5f * 2.5f;
            foreach (var b in Breakables)
            {
                if (b == null || b.Broken) continue;
                float d = (b.Foot - at).sqrMagnitude;
                if (d >= near) continue;
                near = d;
                best = b;
            }
            best?.Break(push);
        }

        public static bool IsBreakable(Collider c)
        {
            foreach (var b in Breakables) if (b != null && b.Has(c)) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Breakables.Clear();
            Hall = null;
            ToGo = null;
            SinceFirst = CrownWaits = null;
        }
    }
}
