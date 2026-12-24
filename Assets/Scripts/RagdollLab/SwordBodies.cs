using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1171: each piece's body as Sword Fight goes by it: the middles of its mittens, which the swords are held by, and how far
    /// it reaches out at every height and to every side, which a posed blade is turned clear of. The mode used to measure them on
    /// the drawn mesh. Its rules are locked (R1025), and a body that is only drawn another way must not move a sword, so this
    /// keeps them as the models had them that the mode was finished with, measured once by the mode's own code before
    /// Tools/CharacterSkins changed the models (SwordBodyMeasure, in the editor). A piece that is not in here is measured as it is drawn.
    /// </summary>
    public class SwordBodies : ScriptableObject
    {
        [Serializable]
        public class Body
        {
            public PieceKind piece;
            public Vector3 rightMitten, leftMitten;      // in the hand bones' space
            public float lowest;                         // where the first row of reach begins, in the hips bone's space
            public float[] reach;                        // row by row upward, all the way round in each

            public float[,] Profile(int sectors, out float lo)
            {
                lo = lowest;
                var profile = new float[reach.Length / sectors, sectors];
                for (int i = 0; i < reach.Length; i++) profile[i / sectors, i % sectors] = reach[i];
                return profile;
            }
        }

        /// <summary>The asset's name in Resources.</summary>
        public const string Name = "SwordBodies";

        public Body[] bodies = Array.Empty<Body>();

        static SwordBodies kept;

        /// <summary>What is kept of this piece's body; null: nothing.</summary>
        public static Body Of(PieceKind piece)
        {
            if (kept == null) kept = Resources.Load<SwordBodies>(Name);
            return kept != null ? Array.Find(kept.bodies, body => body.piece == piece) : null;
        }
    }
}
