using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Gameplay
{
    /// <summary>
    /// R1259 (dy, 2026-12-30 and 31; 폰 러쉬 추가판 only, PawnRushPlus.On): those left behind. As the first of all comes into the throne room,
    /// everybody who is not there yet has "엔드게임": a little faster, higher and harder to push until it is in. A pawn that is really far behind
    /// has "the pawn on the 7th rank" (7랭크의 폰) instead: several times as fast, ploughing through whatever is in its way; in the throne room
    /// it becomes "the pawn that refused its promotion" (승격을 거부한 폰): an enormous pawn for some seventeen seconds that shrinks as it goes.
    /// PawnRush decides who, when and how fast (LateHelpRule), the ragdoll side is it (RagdollPawn.Giant.cs) and shows it
    /// (LateHelpTitles.cs). Neither assembly knows the other: both meet here.
    /// </summary>
    public static class LateHelp
    {
        /// <summary>What help a piece has.</summary>
        public const int NoHelp = 0, EndGame = 1, SeventhRank = 2;

        /// <summary>The PC that simulates the match: this help from now on; and how many times its own speed one on the 7th rank runs.</summary>
        public static Action<ICharacterDriver, int> Help;
        public static Action<ICharacterDriver, float> Pace;
        /// <summary>The PC that simulates the match: a giant now, so many times its size, for so many seconds.</summary>
        public static Action<ICharacterDriver, float, float> Giant;
        public static Func<ICharacterDriver, int> HelpOf;
        public static Func<ICharacterDriver, bool> IsGiant;
        /// <summary>The PC that simulates the match: put on this spot of the floor, facing so (the room fetches those too far behind to the
        /// throne room's door). False: it cannot be moved now (something carries it).</summary>
        public static Func<ICharacterDriver, Vector3, Quaternion, bool> Fetch;

        /// <summary>Every PC, for its own screen: metres a team still has to go from a point to the throne room's door (below 0: not known,
        /// off the course); seconds the crown still waits for those behind (0: it can be taken). Null outside a match of 폰 러쉬 추가판.</summary>
        public static Func<int, Vector3, float> ToGo;
        public static Func<float> CrownWaits;
        /// <summary>Every PC: a team's way through the whole round to a few metres inside the throne room, in the world. Null: not known.</summary>
        public static Func<int, IReadOnlyList<Vector3>> Way;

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
            Way = null;
            CrownWaits = null;
        }
    }
}
