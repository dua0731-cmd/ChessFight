using UnityEngine;

namespace ChessFight.Gameplay
{
    /// <summary>What the eagle's face can show (EagleBody.Mood, Show).</summary>
    public enum EagleMood : byte { Calm, Keen, Happy, Angry, Surprised, Displeased, Sleepy, Sorry, Dazed, Wink }

    /// <summary>
    /// The eagle's face (R1151, dy 12-23: "표정 기능도 있었으면 좋겠어"): two lids and a brow over each eye, the eyes, the beak and its
    /// corners and the crest, each its own bone on the head. A face is a row of numbers (Faces; FromArt/pose2.py draws the
    /// same ones); the face goes over from one to another in a tenth of a second and blinks by itself.
    /// Drawn on each screen from what that screen sees; nothing of it is sent.
    /// </summary>
    public partial class EagleBody
    {
        // What a face is made of. Lids: down over the eye (62 shut, below 0 wide open); under: the lower lids, up; brow: its
        // outer end down (+, worried) or its inner one (-, angry); lift: the brows up (mm); corner: the beak's corners up
        // (mm); jaw: open; crest: up; the eyes and the head turned to the right and down, the head tilted to the left; slant:
        // the upper lids' edges, the outer end down (+, sad) or the inner one (-, cross) - the carved brows are stern whatever
        // they do, so it is the lids that tell those apart.
        enum F { LidL, LidR, UnderL, UnderR, BrowL, BrowR, LiftL, LiftR, Corner, Jaw, Crest, EyeYaw, EyePitch, HeadYaw, HeadPitch, HeadRoll, Slant, Count }

        static float[] Both(float lid = 0f, float under = 0f, float brow = 0f, float lift = 0f, float corner = 0f, float jaw = 0f, float crest = 0f,
                            float eyeYaw = 0f, float eyePitch = 0f, float headYaw = 0f, float headPitch = 0f, float headRoll = 0f, float slant = 0f) =>
            new[] { lid, lid, under, under, brow, brow, lift, lift, corner, jaw, crest, eyeYaw, eyePitch, headYaw, headPitch, headRoll, slant };

        static readonly float[][] Faces =
        {
            Both(),   // Calm
            Both(lid: 22f, under: 17f, brow: -12f, lift: -12f, crest: 12f, slant: -6f),   // Keen
            Both(lid: 6f, under: 26f, brow: 15f, lift: 24f, corner: 18f, jaw: 15f, crest: 8f, headPitch: -5f, headRoll: -6f, slant: 6f),   // Happy
            Both(lid: 26f, under: 12f, brow: -16f, lift: -24f, corner: -8f, jaw: 27f, crest: 28f, headPitch: -9f, slant: -16f),   // Angry
            Both(lid: -20f, under: -9f, brow: 13f, lift: 46f, jaw: 24f, crest: 34f, headPitch: -4f),   // Surprised
            Both(lid: 34f, under: 16f, brow: -16f, lift: -14f, corner: -20f, eyeYaw: -24f, eyePitch: 4f, headYaw: 16f, headPitch: 5f, headRoll: 7f, slant: -8f),   // Displeased
            Both(lid: 44f, under: 8f, brow: 10f, lift: -8f, eyePitch: 10f, headPitch: 7f, headRoll: 9f, slant: 8f),   // Sleepy
            Both(lid: 26f, under: 4f, brow: 26f, lift: 24f, corner: -18f, crest: -6f, eyePitch: -14f, headPitch: 7f, headRoll: 8f, slant: 30f),   // Sorry
            Both(lid: 20f, under: 12f, brow: 16f, lift: 12f, corner: -6f, jaw: 11f, crest: 16f),   // Dazed (its eyes roll)
            new[] { -4f, 58f, 0f, 16f, 0f, -4f, 18f, -8f, 16f, 8f, 0f, 0f, 0f, 0f, 0f, -8f, 0f },   // Wink (its right eye)
        };

        // Where an eye looks at rest, in the model's axes (outward, ahead, up); how much further the lids of these eyes go than the
        // faces' numbers say (62 shuts), how much less the eyes themselves turn, and how far at most (degrees aside, up and down).
        const float GazeOut = 0.603f, GazeAhead = 0.796f, GazeUp = -0.058f, LidGain = 1.15f, UnderGain = 1.2f, EyeGain = 0.72f, EyeAside = 19f, EyeUp = 13f;
        const float BlinkTime = 0.18f;

        readonly float[] face = new float[(int)F.Count];
        EagleMood flash;
        float flashTill = -1f, blinkAt = -1f, dartAt, dartYaw, dartPitch;

        /// <summary>What it shows when nothing in particular happens.</summary>
        public EagleMood Mood { get; set; }

        /// <summary>What it shows now.</summary>
        public EagleMood Shown => Time.time < flashTill ? flash : Mood;

        /// <summary>Shows `mood` for so many seconds, then what it showed before (Mood).</summary>
        public void Show(EagleMood mood, float seconds)
        {
            flash = mood;
            flashTill = Time.time + seconds;
        }

        // The face a moment on: over to what is shown, small quick moves of the eyes, the crest in the wind, a blink.
        void FaceStep(float dt, in Bird b)
        {
            if (!HasFace) return;
            float t = Time.time, k = 1f - Mathf.Exp(-dt * 13f);
            EagleMood shown = Shown;
            float[] to = Faces[(int)shown];
            for (int i = 0; i < face.Length; i++) face[i] += (to[i] - face[i]) * k;
            if (shown == EagleMood.Dazed)
            {
                face[(int)F.EyeYaw] = 21f * Mathf.Cos(t * 6.1f);
                face[(int)F.EyePitch] = 15f * Mathf.Sin(t * 6.1f);
                face[(int)F.LidR] = 30f + 8f * Mathf.Sin(t * 2.3f);
            }
            if (t >= dartAt)
            {
                dartAt = t + Random.Range(0.7f, 2.6f);
                dartYaw = Random.Range(-7f, 7f);
                dartPitch = Random.Range(-4f, 4f);
            }
            if (t > blinkAt + BlinkTime) blinkAt = t + Random.Range(1.6f, 5.2f);
        }

        // Every part of the face on a head turned by `head`.
        void PoseFace(Quaternion head, in Bird b)
        {
            if (!HasFace) return;
            float t = Time.time, open = 1f - Mathf.Clamp01(b.fold);
            float blink = Mathf.Max(0f, 1f - Mathf.Abs(t - blinkAt - BlinkTime * 0.5f) / (BlinkTime * 0.5f));
            float eyes = 1f - Mathf.Clamp01((face[(int)F.LidL] + face[(int)F.LidR]) / 80f);
            Set(B.Jaw, head * Nod(face[(int)F.Jaw] + b.jaw));
            // (the crest lifted by the air of each stroke down, and never quite still in it)
            Set(B.Crest, head * Toward(-fwd, up, face[(int)F.Crest] + b.crest + open * (4f + 5f * Mathf.Max(0f, -b.load) + 2.5f * Mathf.Sin(t * 11f))));
            for (int s = 0; s < 2; s++)
            {
                Vector3 o = s == 0 ? left : -left;
                Vector3 gaze = (o * GazeOut + fwd * GazeAhead + up * GazeUp).normalized;
                Vector3 over = (up - gaze * Vector3.Dot(gaze, up)).normalized, aside = (o - gaze * Vector3.Dot(gaze, o)).normalized;
                float lid = Mathf.Lerp(face[(int)F.LidL + s] + b.lid, 62f, blink);
                float under = Mathf.Lerp(face[(int)F.UnderL + s], Mathf.Max(face[(int)F.UnderL + s], 14f), blink);
                Set(B.EyeL + s, head * Yaw(Mathf.Clamp((face[(int)F.EyeYaw] + b.eyeYaw + dartYaw * eyes) * EyeGain, -EyeAside, EyeAside))
                                     * Nod(Mathf.Clamp((face[(int)F.EyePitch] + b.eyePitch + dartPitch * eyes) * EyeGain, -EyeUp, EyeUp)));
                // (level again as it shuts, or the eye would show under it)
                float slant = face[(int)F.Slant] * Mathf.Clamp01((62f - lid) / 20f);
                Set(B.LidL + s, head * Toward(aside, -over, slant) * Toward(over, gaze, lid * LidGain));
                Set(B.UnderL + s, head * Toward(-over, gaze, under * UnderGain));
                Set(B.BrowL + s, head * Toward(up, o, face[(int)F.BrowL + s]));
                Raise(B.BrowL + s, head, face[(int)F.LiftL + s]);
                Raise(B.MouthL + s, head, face[(int)F.Corner]);
            }
        }

        // A part of the face, or the head itself, so many millimetres up from where it lies.
        void Raise(B which, Quaternion head, float mm)
        {
            Joint j = joints[(int)which];
            if (j.Bone == null) return;
            j.Bone.position = j.Bone.parent.TransformPoint(j.At) + now * (head * up) * (mm * 0.001f * root.lossyScale.y);
        }
    }
}
