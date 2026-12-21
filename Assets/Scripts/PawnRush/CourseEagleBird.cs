using ChessFight.Game;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1131: one course eagle as drawn and as held (CourseEagleFlights flies it). The practice yard's royal eagle
    // (TU_Eagle.fbx, CourseEagleRig), posed each frame the way the yard's eagle is (YardEagle.Anim - the glide and the beat,
    // the hover's sculling wings and spread tail, the turn's banked wings, the legs hanging to be taken, drawn up round
    // what they hold), and two legs a pawn can take with the grab button: a thin upright body under each foot, moved with
    // the eagle each physics step (kinematic, on the shared clock's time like the rest of a course device). It has no body
    // of its own besides: the eagle does not bump anyone.
    public sealed class CourseEagleBird : MonoBehaviour
    {
        /// <summary>A leg's grip: from the foot this far down, this thick.</summary>
        public const float LegReach = .95f, LegRadius = .13f;

        // Where each foot is in the eagle's own frame with its legs hanging (read off the model once; the same on every PC).
        static Vector3 talonL = new Vector3(-.18f, -.62f, .05f), talonR = new Vector3(.18f, -.62f, .05f);
        static bool talonsRead;

        public static Vector3 TalonLocal(bool left) => left ? talonL : talonR;

        CourseEagleRig rig;
        Transform model;
        Rigidbody legL, legR;
        AudioSource voice;
        AudioClip wing, cry;
        float beatPhase, bankNow, lastBeat;
        int beatCount;
        bool cried;

        public Rigidbody Leg(bool left) => left ? legL : legR;
        public bool Whole => rig != null && rig.Whole;

        static readonly Vector3 Hanging = new Vector3(38f, -64f, 6f), Clutching = new Vector3(20f, -30f, 34f);

        public static CourseEagleBird Make(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var bird = go.AddComponent<CourseEagleBird>();
            bird.Build();
            return bird;
        }

        void Build()
        {
            var source = CourseEagleLook.Model;
            if (source != null)
            {
                var m = Instantiate(source, transform);
                m.name = "Eagle model";
                foreach (var c in m.GetComponentsInChildren<Collider>(true)) Destroy(c);
                model = m.transform;
                rig = new CourseEagleRig(model);
                if (!rig.Whole) Debug.LogWarning("[PawnRush] 코스 독수리 뼈대를 찾지 못해 움직이지 않습니다.");
                else if (!talonsRead) ReadTalons();
            }
            else Debug.LogWarning("[PawnRush] 코스 독수리 모델이 없습니다 (" + CourseEagleLook.ResourcePath + ").");
            legL = MakeLeg("Eagle leg L");
            legR = MakeLeg("Eagle leg R");
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 4f;
            voice.maxDistance = 38f;
            voice.dopplerLevel = 0f;
            SectionSoundGate.Gate(voice);
            wing = Resources.Load<AudioClip>("TutorialSfx/EagleWing");
            cry = Resources.Load<AudioClip>("TutorialSfx/EagleCry");
        }

        // The feet with the legs hanging, the body level (once, from the first eagle made).
        void ReadTalons()
        {
            var b = new CourseEagleRig.Bird();
            CourseEagleRig.Glide(ref b, 1f);
            b.Legs(Hanging.x, Hanging.y, Hanging.z);
            rig.Apply(Vector3.zero, 0f, 0f, 0f, b);
            Vector3 l = rig.Foot(true), r = rig.Foot(false);
            if (l.sqrMagnitude > .01f && l.sqrMagnitude < 9f && r.sqrMagnitude > .01f && r.sqrMagnitude < 9f)
            {
                talonL = l;
                talonR = r;
            }
            talonsRead = true;
        }

        Rigidbody MakeLeg(string name)
        {
            // Beside the eagle, not under the posed model: moved with MovePosition each physics step.
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var c = go.AddComponent<CapsuleCollider>();
            c.direction = 1;
            c.radius = LegRadius;
            c.height = LegReach;
            c.center = new Vector3(0f, -LegReach * .5f + LegRadius, 0f);
            go.AddComponent<CameraSeeThrough>();
            return body;
        }

        /// <summary>The legs to where the feet are at the shared clock's time (ObstacleClock.Now, each physics step - CourseEagleFlights
        /// works the feet out from it alone).</summary>
        public void MoveLegs(Vector3 footL, Vector3 footR, bool atOnce)
        {
            if (atOnce)
            {
                legL.transform.position = footL; legL.position = footL;
                legR.transform.position = footR; legR.position = footR;
            }
            else
            {
                legL.MovePosition(footL);
                legR.MovePosition(footR);
            }
        }

        public void Show(bool on)
        {
            if (gameObject.activeSelf != on) gameObject.SetActive(on);
        }

        public void NewTrip(int seed)
        {
            beatPhase = (seed % 7) * .13f;
            cried = false;
            beatCount = 0;
        }

        /// <summary>
        /// Posed for this frame. pos: its middle; yaw, pitch (&gt; 0 nose down), roll (&gt; 0 left wing down) as
        /// CourseEagleFlights works them out for the legs; hover 0 flying .. 1 hovering; climb: degrees up; turn: -1 .. 1
        /// (right); carrying: legs drawn round what they hold; scale: coming into sight and going.
        /// </summary>
        public void Pose(Vector3 pos, float yaw, float pitch, float roll, float hover, float climb, float turn, float work, bool carrying, float scale, float dt)
        {
            if (rig == null || !rig.Whole) return;
            float up = Mathf.Clamp01(climb / 35f);
            beatPhase += dt * Mathf.Lerp(2.2f + .6f * work, 3.4f, hover);
            float beatWeight = Mathf.Clamp01(Mathf.Max(hover, .45f + .55f * Mathf.Max(work, up)));
            bankNow = Mathf.Lerp(bankNow, Mathf.Clamp(turn, -1.2f, 1.2f), 1f - Mathf.Exp(-6f * dt));
            float bank = bankNow;

            var b = new CourseEagleRig.Bird();
            CourseEagleRig.Glide(ref b, 1f);
            float mid = Mathf.Lerp(8f, 18f, hover) + 5f * up;
            float span = Mathf.Lerp(34f + 6f * work, 44f, hover);
            CourseEagleRig.Beat(ref b, beatPhase, beatWeight, mid, span, out float rise, out float kick);
            float scull = Mathf.Sin(beatPhase * Mathf.PI * 2f) * hover * beatWeight;
            b.sweep -= 13f * scull;
            b.twist -= 9f * scull;
            // The turn: the inner wing drawn in and low, the outer one out and high.
            float inR = Mathf.Max(0f, bank), inL = Mathf.Max(0f, -bank);
            b.sweepR += 11f * inR - 3f * inL; b.sweepL += 11f * inL - 3f * inR;
            b.elbowR -= 13f * inR; b.elbowL -= 13f * inL;
            b.handSweepR += 15f * inR; b.handSweepL += 15f * inL;
            b.raiseR += -5f * inR + 5f * inL; b.raiseL += -5f * inL + 5f * inR;
            // The legs: hanging to be taken; drawn up a little round the pawn they hold.
            var legs = carrying ? Clutching : Hanging;
            b.Legs(legs.x, legs.y, legs.z);
            float dangle = hover * (carrying ? .3f : 1f);
            b.shankL += 6f * dangle * Mathf.Sin(beatPhase * Mathf.PI * 2f + .6f);
            b.shankR += 6f * dangle * Mathf.Sin(beatPhase * Mathf.PI * 2f + 1.4f);
            // The tail and the head.
            b.tailPitch = 4f * Mathf.Abs(roll) / 45f + 30f * hover + 12f * up - .8f * kick;
            b.tailRoll = -roll * .45f;
            b.tailYaw = 13f * bank;
            b.neckPitch = -(pitch + kick) * .85f + 30f * rise;
            b.curl = 9f * hover;
            b.headRoll = -roll * .65f;
            b.neckYaw = Mathf.Clamp(bank * 26f, -32f, 32f);
            b.headYaw = Mathf.Clamp(bank * 8f, -10f, 10f);
            model.localScale = Vector3.one * Mathf.Max(.01f, scale);
            rig.Apply(pos + Vector3.up * rise, yaw, pitch + kick, roll, b);

            // A beat heard on each stroke down (near enough to hear).
            int beat = Mathf.FloorToInt(beatPhase);
            if (beat != beatCount)
            {
                beatCount = beat;
                if (wing != null && beatWeight > .6f && scale > .5f && Time.time - lastBeat > .2f)
                {
                    lastBeat = Time.time;
                    voice.pitch = .92f + .12f * Mathf.Repeat(beat * .37f, 1f);
                    voice.PlayOneShot(wing, .35f + .25f * hover);
                }
            }
        }

        /// <summary>Its cry, once a trip (coming down to the first stop).</summary>
        public void Cry()
        {
            if (cried) return;
            cried = true;
            if (cry != null) voice.PlayOneShot(cry, .8f);
        }

        public Vector3 Head => rig != null && rig.Whole ? rig.Head : transform.position;
    }
}
