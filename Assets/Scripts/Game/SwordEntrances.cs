using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // How a Sword Fight piece stands with its sword, limb by limb. Metres of the figure at its own size (X screen right, Y up, Z away from
    // the camera) and degrees: Yaw round to screen right, Lean forward, Tall how far it is pressed (1: not); the sword arm Up from straight
    // out and Fore towards where it faces, the other arm Down; a leg's swing (+ back); the Blade away from upright, out over the sword
    // hand's side, and BladeFore towards where the piece faces.
    public struct SwordStance
    {
        public float X, Y, Z, Yaw, Lean, Tall, Up, Fore, Down, LegLeft, LegRight, Blade, BladeFore;

        // At ease, the sword ready.
        public static readonly SwordStance Rest = new SwordStance { Yaw = 18f, Tall = 1f, Up = -20f, Fore = 8f, Down = 38f, Blade = 26f, BladeFore = 12f };
        // The same for the pictures of several beside one another: the blade nearly upright, clear of the next piece and of a panel's edge.
        public static readonly SwordStance Narrow = new SwordStance { Yaw = 18f, Tall = 1f, Up = -26f, Fore = 12f, Down = 38f, Blade = 7f, BladeFore = 12f };

        public static SwordStance Lerp(in SwordStance a, in SwordStance b, float t) => new SwordStance
        {
            X = Mathf.LerpUnclamped(a.X, b.X, t), Y = Mathf.LerpUnclamped(a.Y, b.Y, t), Z = Mathf.LerpUnclamped(a.Z, b.Z, t),
            Yaw = Mathf.LerpUnclamped(a.Yaw, b.Yaw, t), Lean = Mathf.LerpUnclamped(a.Lean, b.Lean, t), Tall = Mathf.LerpUnclamped(a.Tall, b.Tall, t),
            Up = Mathf.LerpUnclamped(a.Up, b.Up, t), Fore = Mathf.LerpUnclamped(a.Fore, b.Fore, t), Down = Mathf.LerpUnclamped(a.Down, b.Down, t),
            LegLeft = Mathf.LerpUnclamped(a.LegLeft, b.LegLeft, t), LegRight = Mathf.LerpUnclamped(a.LegRight, b.LegRight, t),
            Blade = Mathf.LerpUnclamped(a.Blade, b.Blade, t), BladeFore = Mathf.LerpUnclamped(a.BladeFore, b.BladeFore, t)
        };
    }

    // R1185 (the user 2026-12-28: "소드파이트 캐릭터 선택 창은 발로란트처럼 할 거야. 멋있는 캐릭터 3D 애니메이션이 캐릭터를 고를 때마다 재생되도록"):
    // each piece's entrance with its sword, 54 frames at 30 a second, as in the film the user was sent (52_sword_pick.mp4). A key says only
    // what changes; the rest stays as the key before had it. What is heard and flies about at which frame is the screen's
    // (LoadingScreenView.PickShow.cs).
    public static class SwordEntrances
    {
        public const float Frames = 54f, Rate = 30f, Seconds = Frames / Rate;

        enum Ease { Line, In, Out, Both, Back }

        sealed class Track
        {
            public readonly List<float> At = new List<float>();
            public readonly List<SwordStance> Stances = new List<SwordStance>();
            public readonly List<Ease> Eases = new List<Ease>();

            // NaN: as it was
            public Track Key(float frame, Ease ease, float x = float.NaN, float y = float.NaN, float z = float.NaN, float yaw = float.NaN, float lean = float.NaN,
                             float tall = float.NaN, float up = float.NaN, float fore = float.NaN, float down = float.NaN, float left = float.NaN,
                             float right = float.NaN, float blade = float.NaN, float bladeFore = float.NaN)
            {
                var s = Stances.Count > 0 ? Stances[Stances.Count - 1] : SwordStance.Rest;
                Put(ref s.X, x); Put(ref s.Y, y); Put(ref s.Z, z);
                Put(ref s.Yaw, yaw); Put(ref s.Lean, lean); Put(ref s.Tall, tall);
                Put(ref s.Up, up); Put(ref s.Fore, fore); Put(ref s.Down, down);
                Put(ref s.LegLeft, left); Put(ref s.LegRight, right);
                Put(ref s.Blade, blade); Put(ref s.BladeFore, bladeFore);
                At.Add(frame);
                Stances.Add(s);
                Eases.Add(ease);
                return this;
            }

            static void Put(ref float field, float value) { if (!float.IsNaN(value)) field = value; }
        }

        static readonly Dictionary<PieceKind, Track> tracks = new Dictionary<PieceKind, Track>
        {
            // drops out of the air, lands hard, heaves the great sword once round and plants the stance
            [PieceKind.Rook] = new Track()
                .Key(0f, Ease.Line, y: 3.1f, up: 62f, fore: -6f, down: -40f, blade: -6f, bladeFore: -28f, lean: -6f, yaw: 8f, left: 24f, right: -10f, tall: 1.04f)
                .Key(8f, Ease.In, y: 0f, up: 58f, tall: 1.05f, lean: 4f)
                .Key(10f, Ease.Out, tall: .84f, up: -16f, fore: 30f, blade: 118f, bladeFore: 66f, down: 30f, lean: 10f, left: 0f, right: 0f)
                .Key(15f, Ease.Out, tall: 1.04f, lean: 4f)
                .Key(20f, Ease.Both, tall: 1f, yaw: -26f, blade: 126f, bladeFore: 10f, up: -6f, lean: 2f, down: 8f)
                .Key(28f, Ease.Both, yaw: 378f, up: 6f, blade: 96f, bladeFore: 6f, lean: -4f, tall: 1.03f, down: -8f)
                .Key(33f, Ease.Out, yaw: 390f, up: 30f, blade: 10f, bladeFore: -16f, lean: -7f, down: 26f, tall: 1.02f)
                .Key(41f, Ease.Both, yaw: 378f, up: -14f, fore: 14f, blade: 30f, bladeFore: 12f, lean: 0f, down: 36f, tall: .97f)
                .Key(46f, Ease.Out, tall: 1f, up: -12f)
                .Key(54f, Ease.Both),
            // walks on, one quiet cut, then the blade goes up
            [PieceKind.King] = new Track()
                .Key(0f, Ease.Line, x: -1.5f, y: 0f, yaw: 62f, up: -34f, blade: 140f, bladeFore: -10f, down: 44f, left: 22f, right: -22f, lean: 6f)
                .Key(6f, Ease.Both, x: -1f, left: -22f, right: 22f, y: .10f)
                .Key(12f, Ease.Both, x: -.45f, left: 22f, right: -22f, y: 0f)
                .Key(18f, Ease.Out, x: 0f, left: 0f, right: 0f, yaw: 40f, up: -24f, blade: 128f, bladeFore: -30f, lean: 2f)
                .Key(23f, Ease.Both, yaw: 52f, up: 34f, fore: -20f, blade: 64f, bladeFore: -60f, lean: -6f, down: 20f)
                .Key(28f, Ease.In, yaw: 2f, up: -6f, fore: 40f, blade: 100f, bladeFore: 74f, lean: 10f, down: -6f)
                .Key(33f, Ease.Out, yaw: 8f, up: -14f, blade: 112f, bladeFore: 60f, lean: 6f)
                .Key(42f, Ease.Both, yaw: 20f, up: 50f, fore: 0f, blade: 26f, bladeFore: -6f, lean: -5f, down: 34f, tall: 1.03f)
                .Key(46f, Ease.Out, tall: 1f, up: 44f)
                .Key(54f, Ease.Both, yaw: 18f, blade: 24f),
            // turns twice on one foot with the blade held out, stops dead
            [PieceKind.Queen] = new Track()
                .Key(0f, Ease.Line, y: .5f, yaw: -330f, up: 10f, blade: 92f, bladeFore: 0f, down: -10f, left: 26f, right: -8f, tall: 1.03f)
                .Key(16f, Ease.Line, y: .62f, yaw: 60f, up: 14f, blade: 88f)
                .Key(26f, Ease.Out, y: 0f, yaw: 378f, up: 8f, blade: 96f, bladeFore: 14f, down: 2f, left: 0f, right: 0f)
                .Key(29f, Ease.Out, tall: .93f, lean: 5f)
                .Key(34f, Ease.Back, tall: 1.03f, lean: -5f, up: 46f, blade: -14f, bladeFore: -30f, down: 26f)
                .Key(41f, Ease.Both, tall: 1f, lean: 0f, up: 2f, fore: 10f, blade: 58f, bladeFore: 30f, down: -22f)
                .Key(47f, Ease.Both, up: -8f, blade: 30f, bladeFore: 14f, down: 40f)
                .Key(54f, Ease.Both),
            // slides in on the diagonal and crosses two cuts
            [PieceKind.Bishop] = new Track()
                .Key(0f, Ease.Line, x: 2.6f, z: 2.4f, yaw: -52f, lean: 16f, up: 20f, blade: 112f, bladeFore: -40f, down: 16f, left: 30f, right: -26f)
                .Key(9f, Ease.Out, x: 0f, z: 0f, yaw: -40f, lean: 12f)
                .Key(12f, Ease.Both, up: 54f, blade: 30f, bladeFore: -50f, yaw: -30f, lean: -2f, left: 0f, right: 0f)
                .Key(17f, Ease.In, up: -22f, fore: 44f, blade: 130f, bladeFore: 62f, yaw: 34f, lean: 10f)
                .Key(21f, Ease.Out, up: -8f, fore: 52f, blade: 148f, bladeFore: -10f, yaw: 52f, lean: 4f)
                .Key(27f, Ease.In, up: 40f, fore: -10f, blade: 12f, bladeFore: 50f, yaw: -14f, lean: 6f, down: 0f)
                .Key(32f, Ease.Out, up: 56f, blade: -16f, bladeFore: -24f, yaw: -8f, lean: -6f)
                .Key(41f, Ease.Both, up: 6f, fore: 8f, blade: 22f, bladeFore: 10f, yaw: 18f, lean: 0f, down: 40f)
                .Key(54f, Ease.Both, up: 4f),
            // two squares ahead, one to the side: the knight's jump, a somersault back, and the crescent swings under
            [PieceKind.Knight] = new Track()
                .Key(0f, Ease.Line, x: -2.2f, z: 1.6f, y: .2f, yaw: 70f, lean: 10f, up: 26f, blade: 70f, down: 0f, left: 30f, right: -30f)
                .Key(7f, Ease.Out, x: -.7f, y: 1.5f, lean: -14f, up: 44f, blade: 20f, left: -10f, right: 10f)
                .Key(14f, Ease.Line, x: 0f, z: 0f, y: 1.75f, yaw: 40f, lean: -190f, up: 56f, blade: 6f)
                .Key(21f, Ease.In, y: 0f, yaw: 24f, lean: -352f, up: 40f, blade: 30f)
                .Key(23f, Ease.Out, tall: .86f, lean: -350f, up: -10f, fore: 30f, blade: 112f, bladeFore: 60f, left: 0f, right: 0f)
                .Key(29f, Ease.Out, tall: 1.05f, lean: -364f, up: 8f, fore: -20f, blade: 100f, bladeFore: -50f, yaw: 60f, down: 18f)
                .Key(35f, Ease.In, tall: 1f, yaw: -6f, fore: 34f, up: -4f, blade: 104f, bladeFore: 56f, lean: -354f)
                .Key(44f, Ease.Both, yaw: 20f, up: -4f, fore: 8f, blade: 26f, bladeFore: 12f, lean: -360f, down: 36f)
                .Key(54f, Ease.Both)
        };

        // The sword goes up as the piece is chosen for good, and stays up.
        static readonly SwordStance chosen = new SwordStance { Yaw = 14f, Tall = 1f, Up = 52f, Fore = 4f, Down = 30f, Blade = 20f, BladeFore = -4f };
        const float ChosenFor = 9f, ChosenRest = 8f;

        /// <summary>The stance `frame` frames into the piece's entrance; past its end the one it keeps, breathing.</summary>
        public static SwordStance At(PieceKind piece, float frame)
        {
            if (!tracks.TryGetValue(piece, out var track)) return SwordStance.Rest;
            int last = track.At.Count - 1;
            if (frame <= 0f) return track.Stances[0];
            if (frame >= Frames) return Breathing(track.Stances[last], frame - Frames);
            int k = 1;
            while (k < last && frame > track.At[k]) k++;
            float t = Mathf.Clamp01((frame - track.At[k - 1]) / Mathf.Max(.001f, track.At[k] - track.At[k - 1]));
            return SwordStance.Lerp(track.Stances[k - 1], track.Stances[k], Eased(track.Eases[k], t));
        }

        /// <summary>From wherever it stands to the sword held high, `frame` frames after the choice.</summary>
        public static SwordStance Chosen(PieceKind piece, in SwordStance from, float frame)
        {
            var to = chosen;
            // whole turns of the entrance (the queen's, the knight's somersault) stay where they are
            to.Yaw += 360f * Mathf.Round((from.Yaw - to.Yaw) / 360f);
            to.Lean = -5f + 360f * Mathf.Round(from.Lean / 360f);
            float k = Mathf.Clamp01(frame / ChosenFor);
            var s = SwordStance.Lerp(from, to, Eased(Ease.Back, k));
            s.X = Mathf.Lerp(from.X, 0f, k);
            s.Y = Mathf.Lerp(from.Y, 0f, k);
            s.Z = Mathf.Lerp(from.Z, 0f, k);
            float over = frame - ChosenFor;
            if (over <= 0f) return s;
            // the lean goes out of it again
            s.Lean = Mathf.Lerp(to.Lean, to.Lean + 5f, Eased(Ease.Both, Mathf.Clamp01(over / ChosenRest)));
            return Breathing(s, over);
        }

        static SwordStance Breathing(SwordStance s, float frame)
        {
            float breath = Mathf.Sin(frame / Rate / 2.3f * Mathf.PI * 2f);
            s.Tall *= 1f + .007f * breath;
            s.Up += .9f * breath;
            s.Down -= .9f * breath;
            return s;
        }

        static float Eased(Ease ease, float t)
        {
            switch (ease)
            {
                case Ease.In: return t * t * t;
                case Ease.Out: return 1f - (1f - t) * (1f - t) * (1f - t);
                case Ease.Line: return t;
                case Ease.Back:
                {
                    const float over = 1.9f;
                    float u = t - 1f;
                    return 1f + (over + 1f) * u * u * u + over * u * u;
                }
                default: return t * t * (3f - 2f * t);
            }
        }
    }
}
