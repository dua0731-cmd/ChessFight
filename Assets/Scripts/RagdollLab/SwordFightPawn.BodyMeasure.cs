using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    public partial class SwordFightPawn
    {
        /// <summary>R1171: what the mode measures on a drawn body, in the form <see cref="SwordBodies"/> keeps it; null if the
        /// skin has no hands or no body.</summary>
        public static SwordBodies.Body MeasureBody(PieceKind piece, SkinnedMeshRenderer skin)
        {
            int Bone(string name) => Array.FindIndex(skin.bones, b => b != null && b.name.EndsWith(name));
            int right = Bone("RightHand"), left = Bone("LeftHand"), hips = Bone("Hips");
            if (right < 0 || left < 0 || hips < 0) return null;
            var profile = BodyProfile(skin, hips, out float lowest);
            if (profile == null) return null;
            var reach = new float[profile.Length];
            Buffer.BlockCopy(profile, 0, reach, 0, reach.Length * sizeof(float));
            return new SwordBodies.Body
            {
                piece = piece, rightMitten = HandMiddle(skin, right), leftMitten = HandMiddle(skin, left), lowest = lowest, reach = reach
            };
        }
    }
}
