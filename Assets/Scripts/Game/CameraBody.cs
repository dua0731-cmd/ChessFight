using System;
using UnityEngine;

namespace ChessFight.Game
{
    // R1258 (폰 러쉬 추가판; dy 12-30: "퀸 무엄하다 맞았을 때 카메라도 몸집에 맞추기"): the follow camera goes with the size its
    // piece is drawn at. One hit by 무엄하다! is drawn half its size: the aim point, the shoulder and the boom shrink with it, so
    // it stays as big in the picture and the world stands twice as big round it; the view also turns up a little, which brings
    // the eye under the others' heads. The other way for one drawn bigger (a giant): higher up and further back.
    //
    // `SizeOf` is set by the ragdoll side, and answers 1 at all times outside 폰 러쉬 추가판. At size 1 every number here is
    // exactly the camera's own.
    public sealed class CameraBody
    {
        /// <summary>How big the followed body is drawn (1: its own size). 0 or less: as it was (a frozen piece). Null: 1.</summary>
        public static Func<Transform, float> SizeOf;

        // How long the camera takes (SmoothDamp time, s): down with the "뿅", and back up more softly.
        const float DownTime = .16f, UpTime = .3f;
        const float Least = .2f, Most = 20f;
        // The view's turn up at half size (degrees), in proportion between.
        const float TurnUp = 8f;

        float log, speed, asked = 1f, turned;

        /// <summary>The size the camera stands for now, and how much it grew this frame (1: not).</summary>
        public float Size { get; private set; } = 1f;
        public float Grew { get; private set; } = 1f;

        /// <summary>One frame. `cut`: at once. Returns the degrees to add to the pitch.</summary>
        public float Frame(Transform body, bool cut, float dt)
        {
            float want = SizeOf != null && body != null ? SizeOf(body) : 1f;
            if (want > 0f) asked = Mathf.Clamp(want, Least, Most);
            float before = Size, to = Mathf.Log(asked);
            // (eased as a share of the size, so that a giant ten times as big takes no longer than a small one)
            if (cut) { log = to; speed = 0f; }
            else log = Mathf.SmoothDamp(log, to, ref speed, to < log ? DownTime : UpTime, Mathf.Infinity, dt);
            if (Mathf.Abs(log - to) < .002f && Mathf.Abs(speed) < .01f) { log = to; speed = 0f; }
            Size = log == 0f ? 1f : Mathf.Exp(log);
            Grew = cut ? 1f : Size / before;
            float turn = -TurnUp * Mathf.Clamp01((1f - Size) * 2f), add = turn - turned;
            turned = turn;
            return add;
        }

        /// <summary>A height over the body's steady point, for a body drawn at this size from its feet.</summary>
        public float Up(float height) => Up(height, Size);

        public static float Up(float height, float size) =>
            size == 1f ? height : (height + CameraSight.FeetBelow) * size - CameraSight.FeetBelow;
    }
}
