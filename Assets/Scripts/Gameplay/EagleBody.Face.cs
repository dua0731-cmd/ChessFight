using UnityEngine;

namespace ChessFight.Gameplay
{
    /// <summary>What the eagle's face can show (EagleBody.Mood, Show).</summary>
    public enum EagleMood : byte { Calm, Keen, Happy, Angry, Surprised, Displeased, Sleepy, Sorry, Dazed, Wink }

    /// <summary>
    /// The eagle's face (R1151, dy 12-23: "표정 기능도 있었으면 좋겠어"): two lids over each eye, the ridge over it on three bones (dy
    /// 12-24: "눈썹 부분을 움직이게 하면서, 그니까 정확히는 안와지"), the eyes, the beak and its corners and the crest, each its own bone
    /// on the head; and each ridge swells into a thick pad over the eye, a shape of the mesh (Pad_L, Pad_R: bones move the skin but
    /// would leave it lit as if it lay flat). A face is a row of numbers (Faces; FromArt/pose2.py draws the same ones); the face goes
    /// over from one to another in a tenth of a second and blinks by itself; Glare is the one that comes slowly.
    /// Drawn on each screen from what that screen sees; nothing of it is sent.
    /// </summary>
    public partial class EagleBody
    {
        // What a face is made of. Lids: down over the eye (62 shut, below 0 wide open); under: the lower lids, up; brow: the
        // ridge over the eye tilted, its outer end down (+) or its inner one (-, angry) - at rest it slopes like an angry brow,
        // about 25 lays it level; lift: all of it up (mm); browIn, browOut: its inner or its outer end alone up (mm); pad: how
        // far it has swollen (0..1); corner: the beak's corners up (mm); jaw: open; crest: up; the eyes and the head turned to
        // the right and down, the head tilted to the left; slant: the upper lids' edges, the outer end down (+, sad) or the
        // inner one (-, cross).
        enum F
        {
            LidL, LidR, UnderL, UnderR, BrowL, BrowR, LiftL, LiftR, BrowInL, BrowInR, BrowOutL, BrowOutR, PadL, PadR, CornerL, CornerR,
            Jaw, Crest, EyeYaw, EyePitch, HeadYaw, HeadPitch, HeadRoll, Slant, Count
        }

        static float[] Both(float lid = 0f, float under = 0f, float brow = 0f, float lift = 0f, float browIn = 0f, float browOut = 0f, float pad = 0f,
                            float corner = 0f, float jaw = 0f, float crest = 0f, float eyeYaw = 0f, float eyePitch = 0f,
                            float headYaw = 0f, float headPitch = 0f, float headRoll = 0f, float slant = 0f) =>
            new[] { lid, lid, under, under, brow, brow, lift, lift, browIn, browIn, browOut, browOut, pad, pad, corner, corner,
                    jaw, crest, eyeYaw, eyePitch, headYaw, headPitch, headRoll, slant };

        // The same with so much more of it on one side only.
        static float[] One(bool leftEye, float[] of, float lid = 0f, float under = 0f, float brow = 0f, float lift = 0f, float browIn = 0f, float browOut = 0f, float corner = 0f)
        {
            int s = leftEye ? 0 : 1;
            of[(int)F.LidL + s] += lid; of[(int)F.UnderL + s] += under;
            of[(int)F.BrowL + s] += brow; of[(int)F.LiftL + s] += lift;
            of[(int)F.BrowInL + s] += browIn; of[(int)F.BrowOutL + s] += browOut;
            of[(int)F.CornerL + s] += corner;
            return of;
        }

        // The displeased face in three strengths (dy 12-24, for one that sees through a good player playing the beginner:
        // "저런 느낌이어야 웃겨", then "눈이 웃기다기보단 무서워. 좀 더 열리고 양쪽 눈썹의 모양이 다르게"): both ridges swollen, the right one
        // low and heavy on its eye, the left one climbing; both eyes open and on you, the beak's corners down, the head tipping
        // over. The last is the face; Glare goes through all three.
        static readonly float[][] Displeasure =
        {
            One(true, One(false, Both(pad: 1f, eyeYaw: -7f, eyePitch: -2f, headYaw: 9f, headPitch: 5f, headRoll: -4f),
                lid: 15f, brow: 22f, lift: -5f, corner: -44f), lid: -4f, brow: 17f, lift: 36f, browIn: -8f, browOut: -12f, corner: -38f),
            One(true, One(false, Both(pad: 1f, eyeYaw: -7f, eyePitch: -2f, headYaw: 9f, headPitch: 5f, headRoll: -8f),
                lid: 17f, brow: 24f, lift: -11f, browOut: -4f, corner: -48f), lid: -10f, brow: 19f, lift: 58f, browIn: -16f, browOut: -22f, corner: -34f),
            One(true, One(false, Both(pad: 1f, eyeYaw: -9f, eyePitch: -2f, headYaw: 11f, headPitch: 5f, headRoll: -13f),
                lid: 19f, brow: 29f, lift: -15f, browOut: -10f, corner: -52f), lid: -16f, brow: 21f, lift: 82f, browIn: -26f, browOut: -38f, corner: -28f),
        };

        static readonly float[][] Faces =
        {
            Both(),   // Calm
            Both(lid: 22f, under: 17f, brow: -12f, lift: -12f, crest: 12f, slant: -6f),   // Keen
            Both(lid: 6f, under: 28f, brow: 22f, lift: 30f, browIn: -8f, browOut: -14f, corner: 18f, jaw: 15f, crest: 8f, headPitch: -5f, headRoll: -6f, slant: 6f),   // Happy
            Both(lid: 26f, under: 12f, brow: -8f, lift: -26f, pad: 0.6f, corner: -8f, jaw: 27f, crest: 28f, headPitch: -9f, slant: -16f),   // Angry
            Both(lid: -20f, under: -9f, brow: 18f, lift: 50f, browIn: -8f, browOut: -14f, jaw: 24f, crest: 34f, headPitch: -4f),   // Surprised
            Displeasure[Displeasure.Length - 1],   // Displeased
            Both(lid: 45f, under: 8f, brow: 28f, lift: -10f, browOut: -16f, eyePitch: 10f, headPitch: 7f, headRoll: 9f, slant: 12f),   // Sleepy
            Both(lid: 26f, under: 4f, brow: 36f, lift: 16f, browIn: 6f, browOut: -24f, corner: -18f, crest: -6f, eyePitch: -14f, headPitch: 7f, headRoll: 8f, slant: 30f),   // Sorry
            One(true, Both(lid: 20f, under: 12f, brow: 20f, lift: 6f, browOut: -10f, corner: -6f, jaw: 11f, crest: 16f), brow: -6f, lift: 22f, browIn: -10f, browOut: -10f),   // Dazed (its eyes roll)
            One(true, One(false, Both(brow: 16f, corner: 16f, jaw: 8f, headRoll: -8f), lid: 58f, under: 16f, brow: -4f, lift: -10f), lid: -4f, lift: 26f, browIn: -8f, browOut: -12f),   // Wink (its right eye)
        };

        // How Glare comes (s since it began): when each part goes over to the first strength - the eyes find whoever it is, the
        // head comes round after them, then the lids, the ridges and the beak's corners - when the whole face goes on to the second
        // and to the third, and one long blink, over and over (when, down, shut, up, and how long after one the next begins).
        static readonly Vector2 EyesCome = new Vector2(0f, 0.45f), HeadComes = new Vector2(0.35f, 1.45f), LidsCome = new Vector2(1.2f, 2.2f),
                                RidgesCome = new Vector2(1.3f, 2.4f), CornersCome = new Vector2(1.8f, 2.8f);
        static readonly Vector2[] Climbs = { new Vector2(3.1f, 3.5f), new Vector2(4.1f, 4.55f) };
        const float LongBlinkAt = 5.5f, LongBlinkDown = 0.30f, LongBlinkShut = 0.22f, LongBlinkUp = 0.50f, LongBlinkEvery = 4.6f;

        // Where an eye looks at rest, in the model's axes (outward, ahead, up); how much further the lids of these eyes go than the
        // faces' numbers say (62 shuts), how much less the eyes themselves turn, and how far at most (degrees aside, up and down).
        const float GazeOut = 0.603f, GazeAhead = 0.796f, GazeUp = -0.058f, LidGain = 1.15f, UnderGain = 1.2f, EyeGain = 0.72f, EyeAside = 19f, EyeUp = 13f;
        const float BlinkTime = 0.18f;
        // The ridge's ends: how far aside of its middle they lie and how far along it (mm), and how much of an end's own slope
        // its bone takes.
        const float RidgeIn = 100f, RidgeOut = 95f, RidgeStep = 140f, RidgeTilt = 0.8f;

        readonly float[] face = new float[(int)F.Count], before = new float[(int)F.Count];
        EagleMood flash;
        float flashTill = -1f, blinkAt = -1f, blink, dartAt, dartYaw, dartPitch;
        float glareAt = -1f, slowTill = -1f;                                           // (-1: it does not glare)

        // The ridges' pads among the shapes of the model's mesh, left and right (-1: this model has none), and how far each is out (%).
        SkinnedMeshRenderer padded;
        readonly int[] padShapes = { -1, -1 };
        readonly float[] padsOut = new float[2];

        /// <summary>What it shows when nothing in particular happens.</summary>
        public EagleMood Mood { get; set; }

        /// <summary>What it shows now.</summary>
        public EagleMood Shown => Time.time < flashTill ? flash : Mood;

        /// <summary>The model's ridges swell (its mesh has both pads).</summary>
        public bool HasPads => padShapes[0] >= 0 && padShapes[1] >= 0;

        /// <summary>How long Glare takes to be all there (s).</summary>
        public const float GlareTakes = 4.55f;

        /// <summary>Shows `mood` for so many seconds, then what it showed before (Mood).</summary>
        public void Show(EagleMood mood, float seconds)
        {
            flash = mood;
            flashTill = Time.time + seconds;
            if (glareAt >= 0f) EndGlare();
        }

        /// <summary>Shows the displeased face for so many seconds the slow way: it stares, and one brow climbs tug by tug.</summary>
        public void Glare(float seconds)
        {
            Show(EagleMood.Displeased, seconds);
            glareAt = Time.time;
            face.CopyTo(before, 0);
        }

        // (its face goes back more slowly than it goes over to another otherwise)
        void EndGlare()
        {
            glareAt = -1f;
            slowTill = Time.time + 1.2f;
        }

        static float Over(Vector2 when, float s) => Mathf.SmoothStep(0f, 1f, (s - when.x) / (when.y - when.x));

        static Vector2 Comes(F part)
        {
            switch (part)
            {
                case F.EyeYaw: case F.EyePitch: return EyesCome;
                case F.HeadYaw: case F.HeadPitch: case F.HeadRoll: return HeadComes;
                case F.LidL: case F.LidR: case F.UnderL: case F.UnderR: case F.Slant: return LidsCome;
                case F.CornerL: case F.CornerR: return CornersCome;
                default: return RidgesCome;
            }
        }

        // The slow face so many seconds after it began.
        void GlareStep(float s)
        {
            for (int i = 0; i < face.Length; i++)
            {
                float x = Mathf.Lerp(before[i], Displeasure[0][i], Over(Comes((F)i), s));
                for (int k = 0; k < Climbs.Length; k++) x += (Displeasure[k + 1][i] - Displeasure[k][i]) * Over(Climbs[k], s);
                face[i] = x;
            }
            float shut = LongBlinkAt + LongBlinkDown, open = shut + LongBlinkShut;
            if (s > LongBlinkAt) s = LongBlinkAt + Mathf.Repeat(s - LongBlinkAt, LongBlinkEvery);
            blink = Over(new Vector2(LongBlinkAt, shut), s) * (1f - Over(new Vector2(open, open + LongBlinkUp), s));
            dartYaw = dartPitch = 0f;
        }

        // The face a moment on: over to what is shown, small quick moves of the eyes, the crest in the wind, a blink.
        void FaceStep(float dt, in Bird b)
        {
            if (!HasFace) return;
            float t = Time.time;
            if (glareAt >= 0f)
            {
                if (t < flashTill) { GlareStep(t - glareAt); return; }
                EndGlare();
            }
            float k = 1f - Mathf.Exp(-dt * (t < slowTill ? 4.5f : 13f));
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
            blink = Mathf.Max(0f, 1f - Mathf.Abs(t - blinkAt - BlinkTime * 0.5f) / (BlinkTime * 0.5f));
        }

        // Every part of the face on a head turned by `head`.
        void PoseFace(Quaternion head, in Bird b)
        {
            if (!HasFace) return;
            float t = Time.time, open = 1f - Mathf.Clamp01(b.fold);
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
                // (its bones go only up and down: moved aside as well, the inner end would come out through the forehead)
                float brow = face[(int)F.BrowL + s], lift = face[(int)F.LiftL + s], slope = Mathf.Sin(brow * Mathf.Deg2Rad);
                float inner = face[(int)F.BrowInL + s], outer = face[(int)F.BrowOutL + s];
                Ridge(B.BrowL + s, head, o, brow, lift);
                Ridge(B.BrowInL + s, head, o, brow + Mathf.Atan2(inner, RidgeStep) * Mathf.Rad2Deg * RidgeTilt, lift + inner + RidgeIn * slope);
                Ridge(B.BrowOutL + s, head, o, brow - Mathf.Atan2(outer, RidgeStep) * Mathf.Rad2Deg * RidgeTilt, lift + outer - RidgeOut * slope);
                Raise(B.MouthL + s, head, face[(int)F.CornerL + s]);
                Swell(s, 100f * Mathf.Clamp01(face[(int)F.PadL + s]));
            }
        }

        void FindPads(SkinnedMeshRenderer skin)
        {
            Mesh mesh = skin.sharedMesh;
            for (int i = 0; mesh != null && i < mesh.blendShapeCount; i++)
            {
                string shape = mesh.GetBlendShapeName(i);
                int side = shape.EndsWith("Pad_L", System.StringComparison.Ordinal) ? 0 : shape.EndsWith("Pad_R", System.StringComparison.Ordinal) ? 1 : -1;
                if (side < 0) continue;
                padded = skin;
                padShapes[side] = i;
            }
        }

        // One ridge so far out (%); all the way back in at last, or the shape would be worked out for nothing from then on.
        void Swell(int side, float to)
        {
            if (to < 0.2f) to = 0f;
            if (padShapes[side] < 0 || Mathf.Abs(to - padsOut[side]) < 0.1f) return;
            padsOut[side] = to;
            padded.SetBlendShapeWeight(padShapes[side], to);
        }

        // One bone of the ridge over an eye: turned about the way the bird looks and moved up.
        void Ridge(B which, Quaternion head, Vector3 outward, float turned, float mm)
        {
            Set(which, head * Toward(up, outward, turned));
            Raise(which, head, mm);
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
