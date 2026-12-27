using System;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Calls the yard's snow back once the camera of the frame stands where it will be shown from (OrbitCamera, 150): the way
    /// drawn for an aimed ball ends under the middle of this frame's screen, not of the last one's (R1159 ②, YardSnow.Aim.cs).
    /// </summary>
    [DefaultExecutionOrder(160)]
    sealed class YardSnowSight : MonoBehaviour
    {
        public Action Drawn;

        void LateUpdate() => Drawn?.Invoke();
    }
}
