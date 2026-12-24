using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The practice yard's eagle, how it moves its body (R874, user 11-27: "비행 애니메이션을 하나하나 자세히 구현해"):
    /// every bone posed from code each frame (EagleRig), one motion laid over another. Each has its own part below:
    ///   on the perch   breathing, weight from foot to foot, the head looking about in quick turns and at a pawn that
    ///                  comes near, a shake of the feathers now and then; after a landing the legs give and the wings
    ///                  are drawn in, then laid on the flanks; left alone for long it dozes off
    ///   getting on     (R882) it sinks on its legs while the pawn hops up onto its back
    ///   the take-off   a crouch with the wings lifted, the leap off straightened legs on the first hard stroke, the legs
    ///                  trailing and then drawn up
    ///   the beat       deeper and quicker the harder it works (speeding up, climbing), lighter cruising; the body bobs
    ///                  and the head stays still on it
    ///   the glide      wings flat, the hands bent up by the air, rocking a little
    ///   the turn       the inner wing drawn in and low, the outer one out and high, the tail and the head into it
    ///   climb / dive   the tail fanned down in a climb; in a dive the wings tucked tighter the faster it goes, shaking at
    ///                  speed; pulling out, the hands bend up and the tail fans
    ///   the hover      reared back, the wings sculling fore and aft, the tail spread down, the legs hanging
    ///   the surge      (the jump key) the wings thrown high and brought down hard, the legs kicked back
    ///   the cry        the head thrown up and shaken
    ///   a bump         into a wall nose first: the wings flare, the body rears, the feet come out
    ///   the landing    reared back on braking beats, wings cupped, the tail fanned, the feet reaching for the perch
    ///   the skim       (R873) legs down to the moat's water, the feet bent back by it
    ///   the talons     (R877) thrown down open to take a pawn, closed round the one it carries
    ///   the wind       (R875) coming down in a dive, a streak of cut air off each wing tip
    ///   the face       (R1151) what it is doing shows on it: pleased when someone gets on, set on a surge, startled and
    ///                  then dazed by a bump, sleepy left alone; standing, it answers the emotes a pawn does near it
    /// The numbers are in this file beside what they move (degrees, seconds); PracticeYardLayout keeps the lengths of the
    /// motions the flying itself waits for (the crouch).
    /// </summary>
    public sealed partial class YardEagle
    {
        // Leg shapes of its own (thigh, shank, foot - EagleRig's are the opening's): hanging under a hover, straight
        // behind it leaving the perch.
        static readonly Vector3 Hanging = new Vector3(-22f, -12f, -4f), Trailing = new Vector3(-40f, -10f, -36f);
        // The talons' (R877): thrown down and forward with the toes open to take a pawn; closed round one, a little drawn up.
        static readonly Vector3 Snatching = new Vector3(-14f, 26f, -34f), Clutching = new Vector3(-22f, 2f, 16f);

        // What the motions are driven by, smoothed here.
        float effort;                 // 0 cruising .. 1 working hard (set by Fly: speeding up)
        float pull, lastVy;           // > 0 pulling out of a dive, < 0 pushing over
        float tuck;                   // how tight the wings are tucked in a dive (0..1)
        float bankNow;                // the bank shown, -1 .. 1 (right)
        Vector3 standsAt;             // the stone under its middle where it stands, or stood last
        float surgeAt = -100f, cryAt = -100f, bumpAt = -100f, settleAt = -100f;
        // The perched head: where it looks (degrees right of the body, degrees down), and when it looks elsewhere.
        float lookYaw, lookPitch, lookWantYaw, lookWantPitch, lookNextAt;

        const float SurgeTime = 0.5f, CryTime = 0.7f, BumpTime = 0.45f, SettleTime = 0.9f, TakeOffLeap = 0.55f;

        // Each also counts up: the other PCs of an online yard start the same motion when the count they are sent
        // changes (YardEagle.Net.cs).
        void StartSurge() { surgeAt = Time.time; surgeCount++; }
        void StartCry() { cryAt = Time.time; cryCount++; }
        void StartBump() { if (Time.time - bumpAt > 0.8f) { bumpAt = Time.time; bumpCount++; } }
        void StartSettle() { settleAt = Time.time; settleCount++; }

        // 0 outside the motion, else how far through it (0..1).
        static float Through(float since, float length)
        {
            float x = (Time.time - since) / length;
            return x < 0f || x >= 1f ? 0f : Mathf.Max(x, 1e-4f);
        }

        void Pose(float dt)
        {
            if (rig == null || !rig.Whole) return;
            var b = new EagleRig.Bird();
            float t = Time.time + idleSeed;
            float air = Mathf.Sin(t * 1.3f) + 0.5f * Mathf.Sin(t * 2.9f + 1f);
            rise = 0f;
            if (Now == Mode.Perched || Now == Mode.Boarding) PosePerched(ref b, t, dt, air);
            else if (Now == Mode.TakeOff) PoseTakeOff(ref b, t, dt, air);
            else PoseFlight(ref b, t, dt, air);
            WindOffTheTips(dt);
            ShadowStep(dt);
            SkimWater(dt);
            SoundStep();
        }

        // ------------------------------------------------------------------ on the perch

        void PosePerched(ref EagleRig.Bird b, float t, float dt, float air)
        {
            skim = Mathf.MoveTowards(skim, 0f, 4f * dt);
            float settle = Mathf.Clamp01((Time.time - settleAt) / SettleTime);   // 1: long landed
            float breath = Mathf.Sin(t * Mathf.Lerp(2.2f, 1.3f, doze));

            // The wings: just landed they are still half open; drawn in, then laid on the flanks (EagleBody.Fold).
            EagleRig.Glide(ref b, air);
            b.raiseL += 26f; b.raiseR += 26f;
            b.elbow -= 20f; b.handSweep += 20f;
            EagleRig.Fold(ref b, settle);
            float arm = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.6f, settle));
            // A shake of the feathers now and then (each eagle at its own time): the wings lifted off the body and
            // shivered, the tail wagged, the body puffed up.
            float every = 9f + 2.3f * Index;
            bool busy = rig.Gesture != EagleGesture.None;
            float rouse = Mathf.Repeat(t, every) < 1.1f && settle >= 1f && !busy && doze < 0.1f ? Mathf.Sin(Mathf.Repeat(t, every) / 1.1f * Mathf.PI) : 0f;
            float shiver = Mathf.Sin(t * 41f);
            b.raiseL += rouse * (24f + 5f * shiver) + 1f * breath;
            b.raiseR += rouse * (24f - 5f * shiver) + 1f * breath;
            b.elbow += rouse * 20f;
            b.handSweep -= rouse * 24f;
            b.tailYaw = rouse * 11f * Mathf.Sin(t * 27f);
            b.tailSpread += rouse * 3f;
            b.breath = 1.1f * breath;

            // The legs: giving under it as it lands and coming up again; then the weight from one foot to the other.
            float give = settle < 1f ? Mathf.Sin(Mathf.Clamp01(settle * 2.4f) * Mathf.PI) * (1f - settle) : 0f;
            // A pawn getting on (R882): it sinks on its legs to take the weight, and stays down for the crouch that follows.
            float board = BoardShare;
            give = Mathf.Max(give, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.7f, board)));
            // (the feet flat on the stone and still, the legs bending with the body: EagleBody.Stand)
            EagleRig.Legs(ref b, EagleRig.Standing, EagleRig.Squatting, 0.75f * give);
            standsAt = pos - Vector3.up * EagleRig.StandHeight;
            b.ground = standsAt;
            b.stand = Mathf.SmoothStep(0f, 1f, (Time.time - settleAt) / 0.15f);
            float shift = Mathf.Sin(t * 0.43f);

            // The head: quick turns to somewhere new every second or two, held still between (a bird's look); a pawn
            // that comes near is watched.
            var pawn = course != null && !course.Local.Mounted ? course.Pawn : null;
            bool watching = false;
            if (pawn != null && pawn.Hips != null)
            {
                Vector3 to = pawn.Hips.position - rig.Head;
                float far = new Vector2(to.x, to.z).magnitude;
                if (far < 9f && far > 0.6f)
                {
                    float toYaw = Mathf.DeltaAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                    if (Mathf.Abs(toYaw) < 115f)
                    {
                        watching = true;
                        lookWantYaw = Mathf.Clamp(toYaw, -95f, 95f);
                        lookWantPitch = Mathf.Clamp(-Mathf.Atan2(to.y, far) * Mathf.Rad2Deg, -25f, 35f);
                    }
                }
            }
            Doze(dt, watching || busy || settle < 1f || board > 0f);
            if (answerTo != null && answerTo.Hips != null && Time.time < answerLookTill)
            {
                Vector3 to = answerTo.Hips.position - rig.Head;
                watching = true;
                lookWantYaw = Mathf.Clamp(Mathf.DeltaAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), -80f, 80f);
                lookWantPitch = Mathf.Clamp(-Mathf.Atan2(to.y, Mathf.Max(0.3f, new Vector2(to.x, to.z).magnitude)) * Mathf.Rad2Deg, -25f, 35f);
            }
            if (doze > 0.5f) { lookWantYaw = lookWantPitch = 0f; }
            else if (!watching && Time.time >= lookNextAt)
            {
                lookNextAt = Time.time + Random.Range(0.9f, 2.6f);
                lookWantYaw = Random.Range(-70f, 70f);
                lookWantPitch = Random.Range(-8f, 14f);
            }
            lookYaw = Mathf.MoveTowards(lookYaw, lookWantYaw, 420f * dt);
            lookPitch = Mathf.MoveTowards(lookPitch, lookWantPitch, 200f * dt);
            // (level on the leaning body. Only 0.6 of a look down (0.35 + 0.25) bends the head on the collar: at the whole look,
            // 35 degrees for a pawn at its feet, the beak dug into it - the user saw the head bent too far, R1105)
            // (and none of it while it shows somebody a face: its head comes up for that, R1151)
            float seen = rig.HeadUp, bent = lookPitch > 0f ? lookPitch * (1f - seen) : lookPitch;
            b.neckPitch = EagleRig.StandNeck + bent * 0.35f - 10f * rouse + 10f * doze;
            b.curl = 22f - 6f * rouse + 8f * give;
            b.neckYaw = lookYaw * 0.8f;
            b.headYaw = lookYaw * 0.2f + 4f * rouse * shiver;
            b.headPitch = bent * 0.25f;
            b.headRoll = ((watching ? 10f * Mathf.Sin(t * 0.7f) * (1f - seen) : 5f * Mathf.Sin(t * 0.9f)) + 6f * rouse * shiver) * (1f - doze);
            // (the eyes there before the head; dozing, the lids go all the way down and half up again)
            b.eyeYaw = Mathf.Clamp((lookWantYaw - lookYaw) * 0.5f, -24f, 24f);
            b.lid = 9f * doze * (1f + Mathf.Sin(t * 0.8f));
            b.tailPitch = 4f + 4f * give - 6f * rouse;

            float pitch = EagleRig.StandPitch + 1.2f * breath + 9f * give - 4f * rouse - 10f * (1f - arm);
            float roll = 2.2f * shift + 2f * rouse * shiver;
            float lift = 0.01f * breath - 0.17f * give + 0.02f * rouse;
            if (Now == Mode.Boarding) rig.StopGesture();
            else if (answer != EagleGesture.None && Time.time >= answerAt) { rig.Play(answer); answer = EagleGesture.None; if (answerCry) Play(cryClip, CryVolume * 0.7f); }
            rig.AddGesture(ref b, ref lift, ref pitch, ref roll);
            riderDrop = 0f;
            rig.Mood = Mood();
            Vector3 over = Quaternion.Euler(0f, yaw, 0f) * Vector3.left * (0.018f * shift);     // (the weight over the lower side's foot)
            rig.Apply(pos + Vector3.up * lift + over, yaw, pitch, roll, b);
        }

        // ------------------------------------------------------------------ the take-off

        void PoseTakeOff(ref EagleRig.Bird b, float t, float dt, float air)
        {
            float since = Time.time - modeAt;
            float crouch = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / L.CrouchTime));
            float leap = Mathf.Clamp01((since - L.CrouchTime) / TakeOffLeap);       // 0 still crouching .. 1 flying
            EagleRig.Glide(ref b, air);
            b.ground = standsAt;
            float pitch, drop;
            if (leap <= 0f)
            {
                // The crouch: down on folded legs, leaning forward, the wings opening and lifted for the first stroke,
                // the neck stretched to where it goes.
                EagleRig.Fold(ref b, 1f - 0.85f * crouch);
                b.raiseL = b.raiseR = Mathf.Lerp(b.raiseL, 46f, crouch);
                b.handRaiseL = b.handRaiseR = Mathf.Lerp(b.handRaiseL, 12f, crouch);
                EagleRig.Legs(ref b, EagleRig.Standing, EagleRig.Squatting, crouch);
                b.stand = 1f;
                pitch = Mathf.Lerp(EagleRig.StandPitch, -14f, crouch);
                drop = 0.2f * crouch;
                b.spread = 5f * crouch;
                b.neckPitch = Mathf.Lerp(EagleRig.StandNeck, 4f, crouch);
                b.curl = Mathf.Lerp(22f, 4f, crouch);
                b.tailPitch = Mathf.Lerp(4f, 26f, crouch);
            }
            else
            {
                // The leap: the legs straighten and are left behind, then drawn up; hard deep strokes, the body rearing
                // as it lifts and levelling out.
                EagleRig.Beat(ref b, beatPhase, 1f, 14f, 50f, out rise, out float kick);
                float push = Mathf.Clamp01(leap / 0.22f), draw = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, leap));
                var legs = Vector3.Lerp(Vector3.Lerp(EagleRig.Squatting, Trailing, push), EagleRig.Tucked, draw);
                b.Legs(legs.x, legs.y, legs.z);
                b.stand = 1f - push;
                b.toes = 14f * Mathf.Max(draw, 0.6f * push);
                pitch = Mathf.Lerp(-26f, -8f, Mathf.SmoothStep(0f, 1f, leap)) + kick * 1.5f;
                drop = 0.2f * (1f - push);
                b.neckPitch = -pitch * 0.7f;
                b.tailPitch = Mathf.Lerp(30f, 8f, leap);
            }
            riderDrop = -0.7f * rise;
            rig.StopGesture();
            rig.Mood = Mood();
            rig.Apply(pos + Vector3.up * (rise - drop), yaw, pitch, 0f, b);
        }

        // ------------------------------------------------------------------ in the air (flying by the keys, going home, landing)

        void PoseFlight(ref EagleRig.Bird b, float t, float dt, float air)
        {
            float flatSpeed = Now == Mode.Flying ? flat.magnitude : speed;
            float fast = Mathf.Clamp01(flatSpeed / L.FlapSpeed);
            float climbVis = Now == Mode.Flying ? climb : Mathf.Atan2(vy, Mathf.Max(1f, speed)) * Mathf.Rad2Deg * 0.6f;
            // Skimming, the nose comes up a little off the water (the chest clear of it, the legs trailing down).
            climbVis = Mathf.Lerp(climbVis, Mathf.Max(climbVis, 8f), skim);
            float up = Mathf.Clamp01(climbVis / L.MaxClimb), down = Mathf.Clamp01(-climbVis / L.MaxClimb);
            float work = Now == Mode.Flying ? Mathf.Max(effort, up) : 0.6f;
            // Pulling out of a dive (the speed downward going away): the air bends the wings up.
            float want = dt > 0f ? Mathf.Clamp((vy - lastVy) / dt / 14f, -1f, 1f) : 0f;
            lastVy = vy;
            pull = Mathf.Lerp(pull, want, 1f - Mathf.Exp(-7f * dt));
            float lift = Mathf.Max(0f, pull) * fast;
            // The dive's tuck: tighter the faster it goes.
            tuck = Mathf.MoveTowards(tuck, fold > 0.01f ? Mathf.Lerp(0.5f, 0.78f, Mathf.InverseLerp(L.FlapSpeed, L.DiveSpeed + L.ClimbCost, flatSpeed)) : 0f, 2.2f * dt);
            float turn = Mathf.Clamp(turnRate / L.TurnRate, -1.2f, 1.2f) + 0.45f * Mathf.Clamp(lateral / L.StrafeSpeed, -1f, 1f);
            bankNow = Mathf.Lerp(bankNow, Mathf.Clamp(turn, -1.2f, 1.2f), 1f - Mathf.Exp(-9f * dt));
            float bank = bankNow, hard = Mathf.Abs(bank);

            // --- the wings ---
            // The glide: flat, a little above level, the hands bent up by the air - more the faster, and hard pulling out.
            EagleRig.Glide(ref b, air);
            b.handRaiseL += 4f * fast + 16f * lift; b.handRaiseR += 4f * fast + 16f * lift;
            b.raiseL += 5f * lift; b.raiseR += 5f * lift;
            b.twist -= 4f * lift;
            b.load -= 0.14f * fast + 0.6f * lift;
            // The beat: deeper and higher the harder it works; hovering (and braking onto the perch) high short strokes.
            float mid = Mathf.Lerp(8f, 18f, hover) + 5f * up + 9f * reach;
            float span = Mathf.Lerp(31f + 9f * work, 44f, hover);
            EagleRig.Beat(ref b, beatPhase, beatWeight, mid, span, out rise, out float kick);
            // Hovering, the wings scull: forward on the stroke down, back and turned over on the way up.
            float scull = Mathf.Sin(beatPhase * Mathf.PI * 2f) * hover * beatWeight;
            b.sweep -= 13f * scull;
            b.twist -= 9f * scull + 9f * reach * beatWeight;   // cupped against the air landing
            // The surge (the jump key): thrown high, brought down hard, held low a moment, back.
            float surge = Through(surgeAt, SurgeTime), surgePitch = 0f, kickBack = 0f;
            if (surge > 0f)
            {
                float lifted = Mathf.Sin(Mathf.Clamp01(surge / 0.2f) * Mathf.PI * 0.5f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.34f, surge)));
                float struck = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.42f, surge)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, surge)));
                float w = Mathf.Max(lifted, struck);
                b.raiseL = b.raiseR = Mathf.Lerp(b.raiseL, 56f * lifted - 40f * struck, w);
                b.twist = Mathf.Lerp(b.twist, 13f * struck - 12f * lifted, w);
                b.elbow = Mathf.Lerp(b.elbow, -26f * lifted, w);
                b.handRaiseL = b.handRaiseR = Mathf.Lerp(b.handRaiseL, 28f * struck - 20f * lifted, w);
                b.handSweep = Mathf.Lerp(b.handSweep, 30f * lifted, w);
                b.load = Mathf.Lerp(b.load, 0.7f * lifted - 1.2f * struck, w);
                b.spread += 6f * struck;
                surgePitch = -11f * struck + 4f * lifted;
                kickBack = struck;
                rise += 0.09f * struck - 0.05f * lifted;
            }
            // The dive: tucked, and at speed shaking in the wind.
            EagleRig.Tuck(ref b, tuck);
            float shake = (tuck > 0f ? tuck / 0.78f : 0f) * Mathf.InverseLerp(L.FlapSpeed, L.DiveSpeed, flatSpeed);
            b.twist += 1.6f * shake * Mathf.Sin(t * 33f);
            b.handRaiseL += 2.5f * shake * Mathf.Sin(t * 29f); b.handRaiseR += 2.5f * shake * Mathf.Sin(t * 31f + 1f);
            b.load += 0.35f * shake * Mathf.Sin(t * 37f);
            // The turn (and a slide sideways): the inner wing drawn in and low, the outer one out and high.
            float open = 1f - tuck;
            float inR = Mathf.Max(0f, bank) * open, inL = Mathf.Max(0f, -bank) * open;
            b.sweepR += 11f * inR - 3f * inL; b.sweepL += 11f * inL - 3f * inR;
            b.elbowR -= 13f * inR; b.elbowL -= 13f * inL;
            b.handSweepR += 15f * inR; b.handSweepL += 15f * inL;
            b.raiseR += -5f * inR + 5f * inL; b.raiseL += -5f * inL + 5f * inR;
            b.twistR += 4f * inR; b.twistL += 4f * inL;
            // A bump (nose first into a wall): the wings flare.
            float bump = Through(bumpAt, BumpTime);
            float flare = bump > 0f ? Mathf.Sin(Mathf.Sqrt(bump) * Mathf.PI) : 0f;
            b.raiseL += 24f * flare; b.raiseR += 24f * flare;
            b.sweep -= 12f * flare;
            b.handRaiseL += 14f * flare; b.handRaiseR += 14f * flare;
            b.elbow = Mathf.Lerp(b.elbow, -6f, flare);
            b.handSweep = Mathf.Lerp(b.handSweep, 6f, flare);
            b.spread += 6f * flare;

            // --- the legs ---
            // The toes: curled against the belly, loose under a hover, open for the perch and to take.
            b.toes = Mathf.Lerp(Mathf.Lerp(14f, 8f, hover), -14f, Mathf.Max(reach, 0.7f * flare));
            // Drawn up in flight; hanging under a hover; reaching for the perch; kicked back in a surge; out at a bump.
            var legs = Vector3.Lerp(EagleRig.Tucked, Hanging, 0.8f * hover * (1f - reach));
            legs = Vector3.Lerp(legs, EagleRig.Reaching, Mathf.Max(reach, 0.7f * flare));
            legs = Vector3.Lerp(legs, Trailing, 0.5f * kickBack);
            b.Legs(legs.x, legs.y, legs.z);
            float dangle = hover * (1f - reach);
            b.shankL += 6f * dangle * Mathf.Sin(beatPhase * Mathf.PI * 2f + 0.6f); b.shankR += 6f * dangle * Mathf.Sin(beatPhase * Mathf.PI * 2f + 1.4f);
            // Low over the moat the legs come down to the water, and the feet in it are bent back by it (R873): each
            // foot folds back with the speed and flutters on its own, the shanks trail.
            // The talons (R877): open to take - the legs thrown down and forward, the toes spread; full - drawn up a
            // little round what they hold.
            grip = Mathf.MoveTowards(grip, TalonsOpen || Carried != null ? 1f : 0f, 9f * dt);
            if (grip > 0f)
            {
                legs = Vector3.Lerp(new Vector3(b.thighL, b.shankL, b.footL), Carried != null ? Clutching : Snatching, grip);
                b.Legs(legs.x, legs.y, legs.z);
                b.toes = Mathf.Lerp(b.toes, Carried != null ? 46f : -18f, grip);
            }
            bool low = (Now == Mode.Flying || Now == Mode.Returning) && overWater && HeightAboveFloor < L.SkimFrom && Carried == null;
            skim = Mathf.MoveTowards(skim, low ? 1f : 0f, (low ? 2.5f : 4f) * dt);
            if (skim > 0f)
            {
                legs = Vector3.Lerp(new Vector3(b.thighL, b.shankL, b.footL), L.SkimLegs, Mathf.SmoothStep(0f, 1f, skim));
                b.Legs(legs.x, legs.y, legs.z);
                b.toes = Mathf.Lerp(b.toes, 16f, skim);
                float water = drag * fast;
                float fl = 0.5f + 0.5f * Mathf.Sin(t * 17f), fr = 0.5f + 0.5f * Mathf.Sin(t * 14.3f + 1.9f);
                b.footL -= water * (L.SkimFootBend + 16f * fl); b.footR -= water * (L.SkimFootBend + 16f * fr);
                b.shankL -= water * (L.SkimShankBend + 7f * fr); b.shankR -= water * (L.SkimShankBend + 7f * fl);
                b.thighL -= water * 6f * fl; b.thighR -= water * 6f * fr;
            }

            // --- the body ---
            float pitch = -climbVis * 0.8f + kick - 28f * hover * (1f - reach) - 26f * reach + surgePitch - 17f * flare - 7f * lift - 3f * hard * open;
            float roll = -Mathf.Clamp(turnRate * 0.5f, -48f, 48f) - lateral * 6f
                         + 1.2f * air * (1f - hover) * open + 1.3f * shake * Mathf.Sin(t * 23f);

            // --- the tail: the rudder and the brake ---
            b.tailPitch = 4f * Mathf.Abs(roll) / 45f + 30f * hover + 12f * up + 16f * lift + 14f * reach + 12f * flare - 5f * tuck
                          - 0.8f * kick;   // against the beat's nod
            b.tailRoll = -roll * 0.45f;
            b.tailYaw = 13f * bank * open;

            // --- the neck and the head: level and still on the moving body, into the turn first ---
            b.neckPitch = -pitch * 0.85f + 6f * reach + 30f * rise;
            b.curl = 9f * hover + 6f * reach - 4f * tuck;
            b.headRoll = -roll * 0.65f;
            b.neckYaw = Mathf.Clamp(bank * 26f, -32f, 32f);
            b.headYaw = Mathf.Clamp(bank * 8f, -10f, 10f);
            b.headPitch = 6f * down * (1f - hover);   // looking where it dives
            // The cry (the dive key): the head thrown up and shaken, the wings shuddering.
            float cry = Through(cryAt, CryTime);
            if (cry > 0f)
            {
                float call = Mathf.Sin(Mathf.Sqrt(cry) * Mathf.PI), tremble = Mathf.Sin(t * 43f) * call;
                b.neckPitch -= 24f * call;
                b.headPitch -= 12f * call;
                b.curl -= 5f * call;
                b.headYaw += 3.5f * tremble;
                b.headRoll += 3f * tremble;
                b.raiseL += 2.5f * tremble * open; b.raiseR -= 2.5f * tremble * open;
                b.jaw += 27f * call;
                b.crest += 15f * call;
            }
            b.neckPitch += 16f * flare;   // the head drawn back from the wall

            riderDrop = -0.7f * rise;
            rig.StopGesture();
            rig.Mood = Mood();
            rig.Apply(pos + Vector3.up * rise, yaw, pitch, roll, b);
        }

        // ------------------------------------------------------------------ what it feels (R1151: its face and its emotes)

        // All of it worked out on each screen from what that screen sees of it; nothing is sent (YardEagle.Net.cs).
        const float DozeAfter = 40f, AnswerWithin = 8f;
        float doze, quietFor;                    // 0 awake .. 1 dozing; s with nobody about
        EagleGesture answer;                     // the emote it is about to do, when, and to whom
        float answerAt, answerLookTill;
        bool answerCry;
        RagdollPawn answerTo;

        // Nobody near for long and nothing going on: it dozes off; someone coming wakes it with a start.
        void Doze(float dt, bool awake)
        {
            quietFor = awake ? 0f : quietFor + dt;
            if (awake && doze > 0.6f) rig.Show(EagleMood.Surprised, 0.7f);
            doze = Mathf.MoveTowards(doze, quietFor > DozeAfter + 6f * Index ? 1f : 0f, (awake ? 4f : 0.4f) * dt);
        }

        EagleMood Mood()
        {
            float bumped = Time.time - bumpAt, cried = Time.time - cryAt, surged = Time.time - surgeAt, landed = Time.time - settleAt;
            if (bumped < 0.45f) return EagleMood.Surprised;
            if (bumped < 2.1f) return EagleMood.Dazed;
            if (cried < CryTime) return EagleMood.Angry;
            switch (Now)
            {
                case Mode.Boarding: return EagleMood.Happy;
                case Mode.TakeOff: return EagleMood.Keen;
                case Mode.Perched: return doze > 0.5f ? EagleMood.Sleepy : landed < 2.6f ? EagleMood.Happy : EagleMood.Calm;
                default: return surged < 0.9f || tuck > 0.3f || grip > 0.3f ? EagleMood.Keen : EagleMood.Calm;
            }
        }

        // A pawn did an emote (GameEmotes, on every screen alike): standing near it, the eagle looks at it and answers in
        // kind - a wave for its basic one, a shake of the head for a taunt, a dance for a dance, a droop for dismay, its
        // wings thrown wide for rage.
        void AnswerEmote(RagdollPawn by, int emote)
        {
            if (Now != Mode.Perched || by == null || by.Hips == null || rig == null || !rig.Whole) return;
            Vector3 to = by.Hips.position - pos;
            if (new Vector2(to.x, to.z).magnitude > AnswerWithin || Mathf.Abs(to.y) > 4f) return;
            answerTo = by;
            answer = (EagleGesture)(1 + Mathf.Clamp(emote, 0, 4));
            answerAt = Time.time + 0.55f + 0.2f * (Index % 3);
            answerLookTill = Time.time + 5f;
            answerCry = answer == EagleGesture.Flare;
            quietFor = 0f;
        }

        // ------------------------------------------------------------------ the wind off the wing tips (R875)

        // User 11-27: "급강하 위에서 아래로 내려가는 구간만 날개 끝에 바람을 가르는 효과". Only while it dives (the wings
        // tucked - the sprint key) and is really coming down: a thin pale streak trailed by each wing tip, stronger the
        // faster it falls; levelled out, climbing or the key let go, the streaks stop being drawn out and fade.
        const float WindFrom = 2f, WindFull = 8f;          // m/s downward: the streaks begin / are at their strongest
        const float WindLasts = 0.38f, WindWidth = 0.17f;   // s a streak stays; m wide at the tip
        TrailRenderer windL, windR;
        Material windLook;
        Texture2D windSoft;
        float wind;                                          // 0 none .. 1 full, as drawn

        void WindOffTheTips(float dt)
        {
            float falling = Now == Mode.Flying && tuck > 0.25f ? Mathf.InverseLerp(WindFrom, WindFull, -velocity.y) : 0f;
            wind = Mathf.MoveTowards(wind, falling, (falling > wind ? 5f : 3f) * dt);
            bool on = falling > 0f;
            if (windL == null)
            {
                if (!on) return;
                // Drawn over the scene, not added to it: the yard's sunset floor is too bright for added light to show.
                windSoft = Strip(32);
                var shader = Shader.Find(LitMaterials.ParticlesUnlitName);
                if (shader != null)
                {
                    windLook = new Material(shader) { mainTexture = windSoft, color = Color.white };
                    if (windLook.HasProperty("_BaseMap")) windLook.SetTexture("_BaseMap", windSoft);
                    LitMaterials.MakeTransparent(windLook);
                }
                windL = Streak("Wind off the left wing tip");
                windR = Streak("Wind off the right wing tip");
            }
            windL.transform.position = rig.WingTip(true);
            windR.transform.position = rig.WingTip(false);
            windL.emitting = windR.emitting = on;
            float a = 0.85f * wind;
            var head = new Color(1f, 1f, 1f, a);
            var tail = new Color(1f, 1f, 1f, 0f);
            windL.startColor = windR.startColor = head;
            windL.endColor = windR.endColor = tail;
            windL.widthMultiplier = windR.widthMultiplier = WindWidth * Mathf.Lerp(0.5f, 1f, wind);
        }

        TrailRenderer Streak(string title)
        {
            var go = new GameObject(name + " " + title);
            go.transform.SetParent(transform.parent, false);
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = WindLasts;
            trail.minVertexDistance = 0.08f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.35f, 0.7f), new Keyframe(1f, 0f));
            trail.numCapVertices = 2;
            trail.textureMode = LineTextureMode.Stretch;
            trail.alignment = LineAlignment.View;
            trail.sharedMaterial = windLook;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            return trail;
        }

        // White, soft toward both edges across it (the streak's width), whole along it (the colours fade its length).
        static Texture2D Strip(int size)
        {
            var tex = new Texture2D(4, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[4 * size];
            for (int y = 0; y < size; y++)
            {
                float across = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                byte a = (byte)(Mathf.Pow(Mathf.Clamp01(1f - across), 1.4f) * 255f);
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        void DropWind()
        {
            if (windL != null) Destroy(windL.gameObject);
            if (windR != null) Destroy(windR.gameObject);
            if (windLook != null) Destroy(windLook);
            if (windSoft != null) Destroy(windSoft);
        }

        /// <summary>For the check: the wind off the wing tips as drawn (0 none .. 1 full).</summary>
        public float Wind => wind;

        // ------------------------------------------------------------------ for the automatic check (PracticeYardValidation)

        /// <summary>The way its nose points on the ground plan (degrees from +Z toward +X).</summary>
        public float Heading => yaw;
        /// <summary>The wings' tuck in a dive (0..1), the bank shown (-1 .. 1, right), how hard it works (0..1).</summary>
        public float Tuck => tuck;
        public float Bank => bankNow;
        public float Effort => effort;
        /// <summary>A surge, a cry, a bump or the settling after a landing is being played.</summary>
        public bool Surging => Through(surgeAt, SurgeTime) > 0f;
        public bool Crying => Through(cryAt, CryTime) > 0f;
        public bool Settling => Now == Mode.Perched && Time.time - settleAt < SettleTime;
        /// <summary>The check's bump (as a wall met nose first).</summary>
        public void BumpForTest() => StartBump();
        public void CryForTest() => StartCry();
        /// <summary>Its face and its gesture now (R1151).</summary>
        public EagleMood Feeling => rig != null ? rig.Shown : EagleMood.Calm;
        public EagleGesture Answering => rig != null ? rig.Gesture : EagleGesture.None;
        /// <summary>The check's and the film's: a face for a while, and where its head is.</summary>
        public void FeelForTest(EagleMood mood, float seconds) => rig?.Show(mood, seconds);
        /// <summary>The same for the displeased face that comes slowly.</summary>
        public void GlareForTest(float seconds) => rig?.Glare(seconds);
        public Vector3 HeadNow => rig != null && rig.Whole ? rig.Head : pos;
        public bool HasFace => rig != null && rig.HasFace;
        public bool HasPads => rig != null && rig.HasPads;
    }
}
