using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1131: one course eagle as drawn and as held (CourseEagleFlights flies it). The practice yard's royal eagle
    // (TU_Eagle.fbx, CourseEagleRig), posed each frame the way the yard's eagle is (YardEagle.Anim - the glide and the beat,
    // the hover's sculling wings and spread tail, the turn's banked wings, the legs hanging to be taken, drawn up round
    // what they hold), and two legs a pawn can take with the grab button: a thin upright body under each foot, moved with
    // the eagle each physics step (kinematic). It has no body of its own besides: the eagle does not bump anyone.
    // StateDrivenMover: since 12-22 an eagle goes where its pawn is (it fetches it) and where the host's carry takes it,
    // not by the shared clock: the host decides and sends each eagle in the course state (PawnRushNetState eagles, CFP7);
    // a leg is only taken on the host, which simulates the pawns.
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
        float beatPhase, lastBeat;
        int beatCount;
        bool cried, carried;
        float criedAt = -100f, toesNow = 14f;

        public Rigidbody Leg(bool left) => left ? legL : legR;
        public bool Whole => rig != null && rig.Whole;

        static readonly Vector3 Hanging = new Vector3(-22f, -12f, -4f), Clutching = new Vector3(-22f, 2f, 16f);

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
            // (12-22) On its own child, moved with the eagle: on the bird's object it stayed where the eagle was made (the
            // model moves, not the object) and its cries came from there.
            var voiceAt = new GameObject("Eagle voice");
            voiceAt.transform.SetParent(transform, false);
            voice = voiceAt.AddComponent<AudioSource>();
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

        /// <summary>The legs to where the feet are (each physics step; atOnce: put there, the first time).</summary>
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
            glideSeed = (seed % 11) * .71f;
            cried = carried = false;
            beatCount = 0;
            primed = false;
        }

        // ------------------------------------------------------------------ flying it (12-22)

        // R1131 (12-22, the user: "연습장에서 플레이어가 조작할 때 활공하기도 하고 방향을 바꾸면 몸을 비틀기도 하잖아. 그런 것처럼
        // 독수리의 애니메이션이 자연스럽게 동작해야 해"): the eagle is flown by where it is and how fast it goes; everything
        // the body shows comes out of that here, each part eased so nothing jumps between frames - as the practice yard's
        // eagle is (YardEagle.Anim):
        //   heading      along its flat speed, turned at most TurnRate a second (to `face` when it is slow)
        //   bank         from how fast the heading turns: the body rolls into the turn, the inner wing drawn in and
        //                low, the outer one out and high, the tail and the head into it
        //   climb / dive the nose up or down with the way; the tail fanned in a climb, the wings tucked a little coming
        //                down fast
        //   beat / glide beating when it works (speeding up, climbing, hovering, a pawn on its legs a little), else
        //                gliding - wings flat and rocking, the hands bent up by the air - with a few beats now and then
        //   hover        reared back, the wings sculling, the tail spread down, the legs hanging to be taken
        //   the face     (R1151) its eyes on its pawn as it comes, pleased while it carries one, a wink as it lets go
        float yawNow, yawVel, bankNow2, climbNow, hoverNow, effortNow, flapNow, tuckNow, lastSpeed, glideSeed;
        bool primed;
        Quaternion body = Quaternion.identity;
        float riseNow;
        const float TurnRate = 150f;   // degrees a second at most

        /// <summary>The body's turn as last drawn (the legs hang from it).</summary>
        public Quaternion Body => body;

        /// <summary>Where a foot is with the eagle's middle at `pos` (its body as last drawn).</summary>
        public Vector3 Talon(Vector3 pos, bool left) => pos + Vector3.up * riseNow + body * TalonLocal(left);

        /// <summary>Where its middle is with a foot at `foot` (the other way round: a PC drawing an eagle by the pawn it carries).</summary>
        public Vector3 MiddleFor(Vector3 foot, bool left) => foot - Vector3.up * riseNow - body * TalonLocal(left);

        /// <summary>Starts facing along `vel` (or `face`), level, with nothing to ease from.</summary>
        public void Prime(Vector3 vel, Vector3 face)
        {
            Vector3 f = new Vector3(vel.x, 0f, vel.z);
            if (f.sqrMagnitude < 1f) f = new Vector3(face.x, 0f, face.z);
            yawNow = f.sqrMagnitude > 1e-4f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : 0f;
            yawVel = bankNow2 = climbNow = effortNow = tuckNow = 0f;
            hoverNow = Mathf.Clamp01(1f - new Vector2(vel.x, vel.z).magnitude / 3.5f);
            flapNow = 1f;
            lastSpeed = vel.magnitude;
            body = Quaternion.Euler(0f, yawNow, 0f);
            primed = true;
        }

        /// <summary>
        /// Drawn for this frame: its middle at `pos` moving at `vel`; `face`: which way to look when it is slow (its pawn,
        /// the way on); carrying: the legs drawn round what they hold; scale: coming into sight and going; narrow (0..1): how
        /// near something is to its sides - the wings drawn in through a gap, gliding (R1131 (7)).
        /// </summary>
        public void Fly(Vector3 pos, Vector3 vel, Vector3 face, bool carrying, float scale, float dt, float narrow = 0f)
        {
            if (!primed) Prime(vel, face);
            voice.transform.position = pos;
            if (rig == null || !rig.Whole || dt <= 0f) { body = Quaternion.Euler(0f, yawNow, 0f); return; }
            float t = Time.time + glideSeed;
            float air = Mathf.Sin(t * 1.3f) + .5f * Mathf.Sin(t * 2.9f + 1f);
            Vector3 flat = new Vector3(vel.x, 0f, vel.z);
            float speed = flat.magnitude;

            // The heading.
            Vector3 look = flat;
            if (speed < 2f)
            {
                Vector3 f = new Vector3(face.x, 0f, face.z);
                look = Vector3.Lerp(f.sqrMagnitude > 1e-4f ? f.normalized : Quaternion.Euler(0f, yawNow, 0f) * Vector3.forward,
                                    speed > 1e-3f ? flat / speed : Vector3.zero, Mathf.Clamp01((speed - .6f) / 1.4f));
            }
            if (look.sqrMagnitude > 1e-4f)
            {
                float want = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                yawNow = Mathf.SmoothDampAngle(yawNow, want, ref yawVel, .32f, TurnRate, dt);
            }
            float fast = Mathf.Clamp01(speed / 6f);
            // The bank: from how fast it turns (and the turn's pull grows with speed).
            float bankWant = Mathf.Clamp(yawVel / 75f, -1.2f, 1.2f) * Mathf.Lerp(.35f, 1f, fast);
            bankNow2 = Mathf.Lerp(bankNow2, bankWant, 1f - Mathf.Exp(-4.5f * dt));
            float bank = bankNow2, hard = Mathf.Abs(bank);
            // Climb, hover, effort.
            float climbWant = Mathf.Atan2(vel.y, Mathf.Max(1.5f, speed)) * Mathf.Rad2Deg;
            climbNow = Mathf.Lerp(climbNow, climbWant, 1f - Mathf.Exp(-3.5f * dt));
            hoverNow = Mathf.Lerp(hoverNow, Mathf.Clamp01(1f - speed / 3.5f), 1f - Mathf.Exp(-3f * dt));
            float accel = (vel.magnitude - lastSpeed) / dt;
            lastSpeed = vel.magnitude;
            effortNow = Mathf.Lerp(effortNow, Mathf.Clamp01(accel / 2.2f), 1f - Mathf.Exp(-2.5f * dt));
            float up = Mathf.Clamp01(climbNow / 28f), down = Mathf.Clamp01(-climbNow / 22f);
            float hover = hoverNow;
            // Beat or glide: a few beats every few seconds while gliding (each eagle at its own time).
            float cycle = Mathf.Repeat(t * .21f, 1f);
            float now = cycle < .22f ? Mathf.Sin(cycle / .22f * Mathf.PI) : 0f;
            float flapWant = Mathf.Clamp01(Mathf.Max(Mathf.Max(hover * 1.2f, up * 1.4f), Mathf.Max(effortNow * 1.3f, Mathf.Max(carrying ? .38f : 0f, .75f * now))));
            if (down > .3f) flapWant *= 1f - down;   // coming down it glides
            flapWant *= 1f - .75f * narrow;            // and through a gap, the wings drawn in
            flapNow = Mathf.MoveTowards(flapNow, flapWant, (1.4f + 3f * narrow) * dt);
            float tuckWant = Mathf.Max(down * fast * .35f, narrow);
            tuckNow = Mathf.MoveTowards(tuckNow, tuckWant, (tuckWant > tuckNow ? .8f + 3.5f * narrow : .8f) * dt);

            // (R1151, dy 12-23: a bird this big beats slowly)
            beatPhase += dt * (Mathf.Lerp(1.3f, 2.2f, hover) + .45f * effortNow + (carrying ? .15f : 0f));
            var b = new CourseEagleRig.Bird();
            CourseEagleRig.Glide(ref b, air);
            b.handRaiseL += 4f * fast; b.handRaiseR += 4f * fast;
            b.load -= .14f * fast;
            float mid = Mathf.Lerp(8f, 18f, hover) + 5f * up;
            float span = Mathf.Lerp(32f + 8f * Mathf.Max(effortNow, up), 44f, hover);
            CourseEagleRig.Beat(ref b, beatPhase, flapNow, mid, span, out float rise, out float kick);
            float scull = Mathf.Sin(beatPhase * Mathf.PI * 2f) * hover * flapNow;
            b.sweep -= 13f * scull;
            b.twist -= 9f * scull;
            CourseEagleRig.Tuck(ref b, tuckNow);
            // The turn: the inner wing drawn in and low, the outer one out and high.
            float open = 1f - tuckNow;
            float inR = Mathf.Max(0f, bank) * open, inL = Mathf.Max(0f, -bank) * open;
            b.sweepR += 11f * inR - 3f * inL; b.sweepL += 11f * inL - 3f * inR;
            b.elbowR -= 13f * inR; b.elbowL -= 13f * inL;
            b.handSweepR += 15f * inR; b.handSweepL += 15f * inL;
            b.raiseR += -5f * inR + 5f * inL; b.raiseL += -5f * inL + 5f * inR;
            b.twistR += 4f * inR; b.twistL += 4f * inL;
            // The legs: hanging to be taken (swinging a little under a hover); drawn up a little round what they hold.
            var legs = carrying ? Clutching : Vector3.Lerp(Clutching, Hanging, Mathf.Max(hover, .6f));
            b.Legs(legs.x, legs.y, legs.z);
            b.toes = Mathf.MoveTowards(toesNow, carrying ? 46f : Mathf.Lerp(14f, -8f, hover), 160f * dt);
            toesNow = b.toes;
            float dangle = hover * (carrying ? .3f : 1f);
            b.shankL += 6f * dangle * Mathf.Sin(beatPhase * Mathf.PI * 2f + .6f);
            b.shankR += 6f * dangle * Mathf.Sin(beatPhase * Mathf.PI * 2f + 1.4f);
            // The body.
            float pitch = -climbNow * .8f - 26f * hover - 3f * hard * open + kick;
            float roll = -bank * 34f + 1.2f * air * (1f - hover) * open;
            // The tail: the rudder and the brake. The neck and the head: level and still on the moving body, into the turn.
            b.tailPitch = 4f * Mathf.Abs(roll) / 45f + 30f * hover + 12f * up - 5f * tuckNow - .8f * kick;
            b.tailRoll = -roll * .45f;
            b.tailYaw = 13f * bank * open;
            b.neckPitch = -pitch * .85f + 30f * rise;
            b.curl = 9f * hover - 4f * tuckNow;
            b.headRoll = -roll * .65f;
            b.neckYaw = Mathf.Clamp(bank * 26f, -32f, 32f);
            b.headYaw = Mathf.Clamp(bank * 8f, -10f, 10f);
            b.headPitch = 6f * down * (1f - hover);
            // The face: set on its way to its pawn, its eyes on it; pleased with one on its legs, a wink as that one lets go.
            if (carried && !carrying) rig.Show(EagleMood.Wink, 1.3f);
            carried = carrying;
            rig.Mood = carrying ? EagleMood.Happy : hover > .5f ? EagleMood.Calm : EagleMood.Keen;
            Vector3 there = new Vector3(face.x, 0f, face.z);
            if (!carrying && there.sqrMagnitude > .01f)
                b.eyeYaw = Mathf.Clamp(Mathf.DeltaAngle(yawNow, Mathf.Atan2(there.x, there.z) * Mathf.Rad2Deg), -40f, 40f) * .5f;
            float called = Mathf.Clamp01((Time.time - criedAt) / .8f), call = Mathf.Sin(Mathf.Sqrt(called) * Mathf.PI);
            b.jaw += 27f * call; b.crest += 15f * call;
            b.neckPitch -= 16f * call;
            model.localScale = Vector3.one * Mathf.Max(.01f, scale);
            riseNow = rise;
            body = Quaternion.Euler(0f, yawNow, 0f) * Quaternion.Euler(pitch, 0f, roll);
            rig.Apply(pos + Vector3.up * rise, yawNow, pitch, roll, b);

            // A beat heard on each stroke down (near enough to hear).
            int beat = Mathf.FloorToInt(beatPhase);
            if (beat != beatCount)
            {
                beatCount = beat;
                if (wing != null && flapNow > .55f && scale > .5f && Time.time - lastBeat > .2f)
                {
                    lastBeat = Time.time;
                    voice.pitch = .92f + .12f * Mathf.Repeat(beat * .37f, 1f);
                    voice.PlayOneShot(wing, .3f + .25f * hover);
                }
            }
        }

        /// <summary>Its cry, once a trip (coming down to the first stop).</summary>
        public void Cry()
        {
            if (cried) return;
            cried = true;
            criedAt = Time.time;
            if (cry != null) voice.PlayOneShot(cry, .8f);
        }

        /// <summary>Shows something on its face for so many seconds (on this screen only).</summary>
        public void Feel(EagleMood mood, float seconds)
        {
            if (rig != null) rig.Show(mood, seconds);
        }

        public Vector3 Head => rig != null && rig.Whole ? rig.Head : transform.position;
    }
}
