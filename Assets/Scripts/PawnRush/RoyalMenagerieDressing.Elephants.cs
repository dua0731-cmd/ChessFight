using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalMenagerieDressing
    {
        AnimationClip[] elephantClips;

        // the elephant FBX's own clips (AN_Elephant_Idle, _Graze, _Walk, _Turn, _WalkTurnL, _WalkTurnR, _Grab, _Miss: its takes)
        AnimationClip[] ElephantClips => elephantClips ??= Resources.LoadAll<AnimationClip>(AnimalFolder + "Elephant");
    }

    // An elephant's stance, walk, turns and catch (R1121; 12-22 the user: "코끼리는 4마리로 줄이고 플레이어를 따라가는 추적을
    // 넣은 뒤, 휘두르는게 아니라 코로 잡고 코로 감싸면서 돌릴거야", then "장치 판정 변경하고 남은 점 보완"), baked from its Blender
    // test (ArtSource/PawnRush/RoyalMenagerieModels/animals/elephant/NOTES.md '장치 바꿈 (12-22)'), sampled, never played.
    // HuntingElephant carries it (where it stands, where it faces) and judges every catch; this only draws it:
    //  - AN_Elephant_Idle (12 s) on its clock, each elephant at its own place in it (a fixed hash), while it stands;
    //    AN_Elephant_Graze (6 s) from when it began grazing, faded in and out (12-22, "계속 자연스럽게 움직이다가": at rest
    //    it ambles, turns and grazes by HuntingElephant's rest plan);
    //  - after someone (Track, Lock) its head comes up and round toward them and its trunk forward, eased in over AlertIn
    //    and out over AlertOut (12-22: "타겟을 포작하면 자연스럽게 타겟쪽으로"), handed over to the reach's clip as it fades in;
    //  - AN_Elephant_Walk (a stride, the lateral sequence) by the metres it has walked: phase = walked / Stride (2.2 m), so
    //    a planted foot stays where it is at any pace; AN_Elephant_Turn (60 deg a cycle, feet stepping round) by the
    //    degrees it has turned - turning is done by its steps, both ways (the clip runs back for the other way);
    //    AN_Elephant_WalkTurnL / _R (a stride round the device's walking curve, T.CurvePerM) by the metres walked like the
    //    walk, shared with it by how much of that curve it walks (12-22: the walk and the turn mixed slid a planted foot
    //    0.56 m/s); the turn on the spot only for what turning is beyond the curve (standing);
    //  - AN_Elephant_Grab from its reach (the device's Lock: the reach, the lift, held before its eyes, the unwind, the
    //    trumpet) or AN_Elephant_Miss (the reach, then bowed and blank over the trunk wound round the air).
    // The trunk is not in the clips from the reach to the unwind: it is fitted to a path each frame (the test's '길 따라
    // 맞추기', rm_motion_elephant.coil_path / fit_path) - from its root down to the ring and round the one caught (90 deg at
    // the grab), winding tighter as they go up (260 at the top, the coil's middle where the device carries them), then
    // pulled off as u^2 as they are set down spinning; or round the air before its eyes when it caught nobody. The wall
    // elephant (no device) holds the idle on the shared clock.
    [DefaultExecutionOrder(1090)]
    public sealed class ElephantMotion : MonoBehaviour
    {
        const string IdleClip = "AN_Elephant_Idle", WalkClip = "AN_Elephant_Walk", TurnClip = "AN_Elephant_Turn",
                     GrabClip = "AN_Elephant_Grab", MissClip = "AN_Elephant_Miss",
                     CurveLClip = "AN_Elephant_WalkTurnL", CurveRClip = "AN_Elephant_WalkTurnR", GrazeClip = "AN_Elephant_Graze";
        // the turn clip turns the model left by TurnPerCycle each cycle; Unity's yaw is + to the right
        const float TurnPerCycle = 60f, TurnClipSign = -1f, FootRadius = 1.5f;
        // into the reach's clip over IntoAction (12-22 Play: over 0.25 s the clip alone swung the trunk's tip up to 18.7 m/s from a
        // turn's or a walk's hanging trunk, the coil's path then pulled it back: 20.8 m/s, up to 486 m/s2)
        const float IntoAction = .36f, OutOfAction = .4f, MoveSmooth = .12f, MoveFull = .3f;
        // the walking turn's side (left / right clip) eased over this when the turn changes sides (12-22 Play: swapped in one
        // frame, the trunk tip jumped 0.27 m as it went after someone the other way)
        const float SideSwap = .35f;
        // the walk / walking turn / turn shares and how much it moves change by at most 1 / ShareSwap a second: the walk's,
        // the walking turn's and the turn's cycles are each in their own step, so a fast change of their shares swept a
        // planted foot from one clip's place to the other's (12-22 Play: 4.8 -> 7.2 m/s, then held - 553 m/s2); the feet's
        // lock and steps take up what the slower change leaves behind. They gather that speed over ShareEase, not in a frame
        // (12-22 Play: stopping with a hind foot in the air, the shares set off at full pace at once: 1.4 -> 4.6 m/s), and
        // slow over it to a dead stop at their mark (an exponential tail kept a little of the last clip in: its feet dipped the
        // blend's 2 cm and dragged, 0.2 m/s). Standing (under ShareUnseen of moving) they are at the next move's at once
        const float ShareSwap = .4f, ShareEase = .05f, ShareUnseen = .005f;
        // the feet's lock: a foot the blended clips put down (LockDown) stays where it went down (a two-bone IK on its leg)
        // until they lift it, then goes after the clip's foot again. It is the sole that is held (the point under the ankle, as
        // the check measures): held by the ankle, the foot rolling as the clips roll it dragged its sole, 0.056 m/s on a
        // straight walk where the clip alone does 0.030. What it is off either is one offset with its own speed,
        // critically damped at AirRate after the clip's foot, at GroundRate onto its place on the ground: the drawn foot never
        // changes speed in a frame (12-22 Play: let go over 0.18 s it hauled 0.46 m back - the shin 5.7 -> 9.0 m/s; set down
        // while still hauling it stopped dead, 5.0 -> 0.1. The legs' model, 24 min of walks and turns at 120 Hz: up to
        // 666 m/s2, now 315; the clips alone 303; in Play the soles slide 0.02 m/s on average, by the ankle 0.10)
        const float LockDown = .015f, SoftReach = .95f, AirRate = 16f, GroundRate = 60f;
        // a held foot the clip's own foot has left StepAt behind (the blends between clips out of step - setting off from a
        // turn, stopping into one - slide a planted foot 0.3 - 0.5 m) steps after it over StepT, lifted StepLift, held there
        // again if it is down (12-22 Play: held feet dragged 0.45 m behind the clips', 2.7 - 7.8 m/s)
        const float StepAt = .3f, StepT = .3f, StepLift = .15f;
        // walking (from T.TurnClipFade m/s), up to T.TurnHoldPerM deg/s a m/s of turning beyond the walking turn's curve is the feet's
        // lock's, not the turn clip's (12-22 Play: the on-the-spot turn, stepping on the degrees turned, against the walking
        // turn, stepping on the metres walked, put the feet down out of step - the soles slid 0.4 - 0.7 m/s in that blend;
        // all of it the lock's, a slow pivoting walk dragged its locked feet 0.8 m/s). By the speed: a slow walk's long stance
        // turns a planted foot further (the device turns no faster than that walking: T.TurnCap)
        // the graze faded in and out (s); after someone: the head up (deg), the trunk forward (deg a bone, its first five),
        // the head round toward them (at most AlertLook), in and out (s)
        // AlertTrunk per trunk bone (five): 40 deg forward in all, the clips' walk no longer raising it (W_UP .1, 12-22)
        const float GrazeIn = .8f, GrazeOut = .5f, AlertPitch = 9f, AlertTrunk = 8f, AlertLook = 25f, AlertIn = .6f, AlertOut = 1.2f;
        // the head turns toward them at most LookRate deg/s, and keeps its side while they are behind (past LookBehind: the
        // bearing flipping +-180 swung the head 50 deg in a frame and the trunk's tip 1 m, Play 12-22)
        const float LookRate = 60f, LookBehind = 150f;
        // the empty coil: closed on nothing into a big upright loop (EmptyR, wound EmptyWrap: more than once round) held out
        // before its eyes (EmptyAhead of the trunk's root, EmptyDrop below it), its plane turned from the floor's to upright
        // as it closes; held while it stares (EmptyStare), let go (12-22: a small horizontal curl under its face did not read;
        // 0.34 m round left the trunk 0.06 m short of reaching it; 0.30 m round was a blob, the trunk as thick as the hole:
        // a spiral, EmptyR round at its start to EmptyShrink of that at the tip - the hole shows inside, the trunk's length
        // still reaches it)
        const float EmptyShrink = .4f;
        const float EmptyR = .42f, EmptyWrap = 362f, EmptyClose = .75f, EmptyStare = .65f, EmptyLetGo = .6f, EmptyAhead = .5f, EmptyDrop = .5f;
        // closing, it goes from the reach's shape into the loop's joint by joint over EmptyClose (12-23: the coil itself carried
        // up and turned upright as it closed, its path near the trunk's root folded like a hairpin and a bone ran round it in a
        // frame, 3,950 deg/s after a real pawn got out close to its feet; in a model over 1,440 from 23 of 40 spots in its
        // reach, joint by joint at most 910 from any)
        // the unwound trunk eased from before its eyes back onto the clip's from halfway through the let-go, over this (12-22
        // Play: over SettleT 0.3 s after it, its tip dropped 18 m/s), all of it by the empty coil's end (EmptyT; 0.8 s ran
        // past it - the last 16 % jumped in a frame, the tip 23 m/s, once its bend was held through the let-go)
        const float EmptySettle = T.EmptyT - EmptyClose - EmptyStare - .5f * EmptyLetGo;
        // the coil (rm_motion_elephant.py): its middle radius, the most the trunk stretches, the settling back (s)
        const float CoilR = .27f, MaxStretch = 1.2f, SettleT = .3f;
        const float BendRate = 6f;     // Fit: the most the found bend changes a second (a reach's first frame takes it as found)
        // the head goes after a far reach (12-22: following a runner 1.8 m to its side the trunk stood at its longest and still
        // 0.047 m short of the coil): what the trunk would stretch past BowFrom, wound as it is, its neck turns toward the
        // coil, nearing BowMost deg (never at it), from the reach's first BowIn s on (the trunk is short of the ring early in
        // it, before it plays the path), eased after what is needed over BowSmooth (its speed has no corners), at most
        // BowRate deg/s. It stays bowed over whoever it holds far to its side and comes back as the trunk settles. Drawn
        // only, the catch is the device's
        const float BowFrom = 1.04f, BowMost = 18f, BowIn = .16f, BowSmooth = .06f, BowRate = 150f;
        float bow, bowSpeed;
        Vector3 bowAxis = Vector3.right;   // the last it bowed about (the elephant's frame)
        bool bowPlayed;                    // the trunk's path set it this frame
        public float Bowed { get; private set; }     // the most its neck went after a reach (degrees)
        // the coil's middle comes to rest where it closed (12-22 Play online: the device stops its reach there in one physics
        // step, from up to ReachV, and drops the step still to draw - the tip went 5.9 m/s to 0.1 in a frame, a miss): from
        // where it was last drawn reaching and at the pace it had, critically damped at GlideRate (1/s; some 3 mm past it
        // at ReachV; 1300 -> 100 m/s2 in a flow model of it at 120 Hz). Drawn only
        const float GlideRate = 30f;
        Vector3 glideAt, glideV;           // the reach as last drawn and its pace (the zoo's frame)
        float glideA;                      // how far into the reach that was (s)
        double glideFor = double.NaN;      // which reach (when it began)
        // caught, it goes on round their neck as it is drawn (12-22 Play, a real pawn caught as it ran: it ran on inside the
        // device's hold for 0.13 s, its neck up to 0.18 m off the middle of a coil of 0.27 m radius; now 0.04), FollowFor s, then eased
        // onto the device's hold over FollowBack, by when they hang there. Sideways only; the height is the device's. Someone
        // gone from it (or farther than FollowMost: moved elsewhere) is let go of at FollowLost (1/s)
        const float FollowRate = 45f, FollowFor = .5f, FollowBack = .4f, FollowMost = .25f, FollowLost = 12f;
        Vector3 neckOff;                   // the neck off the device's hold, as followed
        Vector3 offAt, offV;               // what it was off where it goes, and its pace off that, as it was last drawn reaching
        double offFor = double.NaN;
        ILaunchable neckOf;
        Transform neckChest, neckHead;     // the caught one's bodies (a ragdoll's; nobody else's neck is followed)
        Rigidbody neckBody;
        bool bendFresh = true;
        float fitDt;
        const float TipOverTrunk10 = .319f / .167f;   // the tip bone's length over trunk_10's (Elephant_rig: no child to measure)
        const int Arc = 48;

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it

        HuntingElephant elephant;
        int seed;
        Transform model;
        Renderer[] drawn = Array.Empty<Renderer>();
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        Transform[] bones = Array.Empty<Transform>();
        Quaternion[] rest = Array.Empty<Quaternion>();
        readonly Transform[] trunk = new Transform[11];
        readonly Quaternion[] clipTurn = new Quaternion[11], pathTurn = new Quaternion[11];
        readonly Vector3[] clipPlace = new Vector3[11];
        // the trunk bones' own lengths: the clips hold them constant, so Unity drops those curves and nothing writes the places
        // back; the stretch is undone here every frame
        readonly Vector3[] trunkPlace = new Vector3[11];
        Vector3 tipAxis;                       // the tip's length axis in its own frame (trunk_10's, the same bone axes)
        // the feet (hand_l, hand_r, foot_l, foot_r), for the check's slide measure
        readonly Transform[] feet = new Transform[4];
        readonly Vector3[] footWas = new Vector3[4];
        readonly float[] footLow = { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
        readonly bool[] footDown = new bool[4];
        float frameGap;
        float slideSum, slideTime, turnSum, turnTime, walkSum, walkTime, curveSum, curveTime, mixSum, mixTime;
        readonly Vector3[] soleAt = new Vector3[4];   // each foot's sole under its ankle, in the foot bone's frame (at rest)
        // the legs' two-bone chains (upperarm / thigh, forearm / shin, the foot) and each foot's lock (in the zoo's frame)
        readonly Transform[] upper = new Transform[4], lower = new Transform[4];
        readonly Vector3[] lockAt = new Vector3[4];
        readonly float[] clipLow = { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
        readonly bool[] locked = new bool[4];
        readonly float[] clipOver = new float[4];         // the clip's ankle over its lowest this frame
        float stepK = 1f;                                 // where between the last two physics steps the body is drawn
        readonly string[] lockNote = { "", "", "", "" }, lockNoteWas = { "", "", "", "" };   // the check's: each foot's lock this frame and the last
        // each foot last frame (the zoo's frame): where it was drawn and its speed, the clips' own, and what it is off the one
        // it follows (the clips' foot; held: its place on the ground) and how fast that changes
        readonly Vector3[] drawnAt = new Vector3[4], drawnV = new Vector3[4], clipAt = new Vector3[4], footOff = new Vector3[4], footOffV = new Vector3[4];
        readonly float[] stepU = { -1f, -1f, -1f, -1f };   // how far through a step each foot is (-1: none)
        readonly float[] bendSide = new float[4];         // which way each leg's middle joint bends (about the body's right)
        Vector3[] boneWas;
        float[] boneSpeedWas, boneSpeedWas2;
        Quaternion[] spinWas;
        double boneAt = double.NaN;
        float gapWas;
        Vector3 rootWas;
        float rootYawWas, rootSpeedWas = float.NaN;
        Transform neck, head;
        float grazeW, alertW, lookNow;
        double grazeFrom = double.NaN;
        bool posedLast;

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable idle, walk, turn, grab, miss, curveL, curveR, graze;

        double actionSeen = double.NaN, lastFrame = double.NaN;
        float carry, moveSpeed, moveTurn, lastCurve, lastWalk = 1f;
        bool lastLeft;
        float leftW, walkW = 1f, curveW, movingW, walkV, curveV, movingV;

        readonly List<Vector3> path = new List<Vector3>(256), approach = new List<Vector3>(Arc + 1);

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public bool Wall => elephant == null;
        public int Actions { get; private set; }     // reaches it has drawn
        public int Fits { get; private set; }        // frames the trunk was fitted to the coil's path
        public float Coil { get; private set; }      // the most it has wound round someone (degrees)
        public float EmptyCoil { get; private set; } // the most it has wound round the air
        public float EmptyFullMost { get; private set; }   // the longest the empty loop stood wound more than once round (s)
        public Vector3 CoilMiddle { get; private set; }      // the last coil's middle and axis (world; the check's pictures)
        public Vector3 CoilAxis { get; private set; } = Vector3.up;
        double emptyFrom = double.NaN;
        public float Miss { get; private set; }      // the most the trunk fell short of the coil's start (m), stretched
        public string MissWhere { get; private set; } = "";   // where the coil's middle was then (the check's line)
        public float Stretched { get; private set; } // the most it stretched
        public float WalkShareMost { get; private set; }
        public float TurnShareMost { get; private set; }
        public float FootSlide { get; private set; }         // the fastest a planted foot slid (m/s), walking or turning
        public float FootSlideMean => slideTime > 0f ? slideSum / slideTime : 0f;
        public float SlideTime => slideTime;                 // planted-foot seconds measured
        public float TurnSlideMean => turnTime > 0f ? turnSum / turnTime : 0f;   // of those turning on the spot (turn clip alone)
        public float TurnSlideTime => turnTime;
        public float WalkSlideMean => walkTime > 0f ? walkSum / walkTime : 0f;   // of those walking straight (walk clip alone)
        public float WalkSlideTime => walkTime;
        public float CurveSlideMean => curveTime > 0f ? curveSum / curveTime : 0f;   // walking round its curve (that clip alone)
        public float CurveSlideTime => curveTime;
        public float MixSlideMean => mixTime > 0f ? mixSum / mixTime : 0f;   // every other moving moment (the blends between)
        public float MixSlideTime => mixTime;
        public float CurveShareMost { get; private set; }
        public string SlideWorst { get; private set; } = "";   // the check's note of the fastest slide: which foot, what it played
        public string MixWorst { get; private set; } = "";     // the same of the fastest in the blends, with the foot's lock
        float mixWorstV;
        string weights = "";
        public float BoneJump { get; private set; }          // the fastest a bone moved between two poses (m/s of clock)
        public string BoneJumpWhat { get; private set; } = "";
        public float BoneSpin { get; private set; }          // the fastest a bone turned between two poses (deg/s of clock)
        public string BoneSpinWhat { get; private set; } = "";
        public float BoneKick { get; private set; }          // the most a bone's speed changed between two close frames (m/s2)
        public string BoneKickWhat { get; private set; } = "";
        string weightsWas = "";
        public float RootSpeed { get; private set; }         // the body's fastest (m/s), turn (deg/s), speed change (m/s^2)
        public float RootTurn { get; private set; }
        public float RootAccel { get; private set; }
        public string RootWhat { get; private set; } = "";
        public float GrazeMost { get; private set; }         // the most the graze clip has weighed
        public float AlertMost { get; private set; }         // the most the head has come up after someone
        public float GrazeWeight => grazeW;
        public float AlertWeight => alertW;
        public bool Missed => elephant != null && elephant.Missed;
        public float ActionAge => elephant != null && !double.IsNaN(elephant.ActionAt) ? (float)(elephant.Clock - elephant.ActionAt) : -1f;
        public HuntingElephant Device => elephant;
        public Transform Model => model;
        public Transform TrunkRoot => trunk[0];
        public float Swing { get; private set; }     // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public string Now { get; private set; } = "-";

        public void Configure(HuntingElephant e, Transform m, AnimationClip[] all, int wallSeed = 0)
        {
            elephant = e;
            seed = e != null ? e.Index : 100 + wallSeed;
            model = m;
            clips = RoyalMenagerieDressing.ClipsNamed(all, "AN_Elephant_");
            drawn = m.GetComponentsInChildren<Renderer>(true);
            var byName = new Dictionary<string, Transform>();
            foreach (var t in m.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            for (int i = 0; i < 11; i++) byName.TryGetValue(i < 10 ? "trunk_" + (i + 1).ToString("00") : "trunk_tip", out trunk[i]);
            string[] footNames = { "hand_l", "hand_r", "foot_l", "foot_r" };
            byName.TryGetValue("neck_01", out neck);
            byName.TryGetValue("head", out head);
            string[] upperNames = { "upperarm_l", "upperarm_r", "thigh_l", "thigh_r" }, lowerNames = { "forearm_l", "forearm_r", "shin_l", "shin_r" };
            for (int i = 0; i < 4; i++)
            {
                byName.TryGetValue(upperNames[i], out upper[i]);
                byName.TryGetValue(lowerNames[i], out lower[i]);
                byName.TryGetValue(footNames[i], out feet[i]);
                // the sole's middle on the floor under the ankle as it comes in: the slide is measured there (the ankle rolls)
                if (feet[i] != null) soleAt[i] = feet[i].InverseTransformPoint(new Vector3(feet[i].position.x, m.position.y, feet[i].position.z));
            }
            if (trunk[10] != null) tipAxis = trunk[10].localPosition.normalized;
            for (int i = 0; i < 11; i++) if (trunk[i] != null) trunkPlace[i] = trunk[i].localPosition;
            var restOf = MenagerieRest.Local(MenagerieRest.Full(m));
            bones = new Transform[restOf.Count];
            rest = new Quaternion[restOf.Count];
            int at = 0;
            foreach (var kv in restOf) { bones[at] = kv.Key; rest[at] = kv.Value; at++; }
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        bool HasClips => clips.ContainsKey(IdleClip) && clips.ContainsKey(WalkClip) && clips.ContainsKey(TurnClip) && clips.ContainsKey(GrabClip) && clips.ContainsKey(MissClip)
                                && clips.ContainsKey(CurveLClip) && clips.ContainsKey(CurveRClip) && clips.ContainsKey(GrazeClip);

        float ActionLength => T.LockT + (Missed ? T.EmptyT : T.HoldT);

        void LateUpdate()
        {
            if (model == null || !HasClips) return;
            double t = elephant != null ? elephant.Clock : ObstacleClock.Now;
            float dt = double.IsNaN(lastFrame) ? 0f : Mathf.Clamp((float)(t - lastFrame), 0f, .1f);
            frameGap = double.IsNaN(lastFrame) ? 0f : (float)(t - lastFrame);
            lastFrame = t;
            float action = 0f, a = -1f;
            float walkShare = 0f, turnShare = 0f, moving = 0f, walkedM = 0f, turnedDeg = 0f, curveShare = 0f;
            bool curveLeft = false;
            float leftShare = 0f;
            if (elephant != null)
            {
                // a new reach: the action clip starts from its weight now (a catch straight after one)
                if (!double.IsNaN(elephant.ActionAt) && elephant.ActionAt != actionSeen)
                {
                    carry = double.IsNaN(actionSeen) ? 0f : ActionWeight((float)(elephant.ActionAt - actionSeen), carry);
                    actionSeen = elephant.ActionAt;
                    Actions++;
                    bendFresh = true;
                }
                if (!double.IsNaN(actionSeen))
                {
                    a = (float)(t - actionSeen);
                    action = ActionWeight(a, carry);
                }
                // the feet's motion: walked metres and turned degrees where the body is drawn (between two physics steps)
                float k = Time.fixedDeltaTime > 0f ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime) : 1f;
                stepK = k;
                walkedM = elephant.WalkedAt(k);
                turnedDeg = elephant.TurnedAt(k);
                float s = dt > 0f ? 1f - Mathf.Exp(-dt / MoveSmooth) : 1f;
                moveSpeed += (elephant.Speed - moveSpeed) * s;
                moveTurn += (elephant.TurnRate - moveTurn) * s;
                // walking it turns along its curve (the walking turn's clips, by the share of the curve it walks); only the turning
                // beyond the curve (on the spot, standing) is the turn clip's. Smoothed (no pop as it changes); standing still the
                // shares keep their last values. What the blends still slide (the clips' planted feet differ at one phase) the
                // feet's lock takes up (LockFeet)
                float spd = Mathf.Abs(moveSpeed), trn = Mathf.Abs(moveTurn);
                float along = T.CurvePerM * spd, beyond = Mathf.Max(0f, trn - along);
                float absorb = T.TurnHoldPerM * Mathf.Min(spd, T.WalkV) * T.Ease(spd / T.TurnClipFade);
                float byWalk = spd, byTurn = Mathf.Max(0f, beyond - absorb) * Mathf.Deg2Rad * FootRadius;
                if (byWalk + byTurn > 1e-3f)
                {
                    lastCurve = along > 1e-4f ? Mathf.Clamp01((trn - beyond) / along) : 0f;
                    lastWalk = byWalk / (byWalk + byTurn);
                    if (trn > 1e-2f) lastLeft = moveTurn < 0f;   // Unity's yaw is + to the right
                }
                if (movingW < ShareUnseen) { curveW = lastCurve; walkW = lastWalk; curveV = walkV = 0f; }
                curveW = Share(curveW, lastCurve, ref curveV, dt);
                curveShare = curveW;
                curveLeft = lastLeft;
                leftW = Mathf.MoveTowards(leftW, lastLeft ? 1f : 0f, SideSwap > 0f ? dt / SideSwap : 1f);
                leftShare = T.Ease(leftW);
                walkW = Share(walkW, lastWalk, ref walkV, dt);
                walkShare = walkW;
                turnShare = 1f - walkShare;
                movingW = Share(movingW, T.Ease((byWalk + byTurn) / MoveFull), ref movingV, dt);
                moving = movingW;
                // grazing (from its start, faded) and after someone (the head up, faded)
                bool grazeNow = elephant.Grazing, alertNow = elephant.Alert;
                if (grazeNow && grazeW <= 0f) grazeFrom = t;
                grazeW = Mathf.MoveTowards(grazeW, grazeNow ? 1f : 0f, dt / (grazeNow ? GrazeIn : GrazeOut));
                alertW = Mathf.MoveTowards(alertW, alertNow ? 1f : 0f, dt / (alertNow ? AlertIn : AlertOut));
                float off = Mathf.DeltaAngle(elephant.Yaw, elephant.Aim), lookWant = Mathf.Clamp(off, -AlertLook, AlertLook);
                if (Mathf.Abs(off) > LookBehind && Mathf.Abs(lookNow) > 1f) lookWant = Mathf.Sign(lookNow) * AlertLook;
                if (!alertNow) lookWant = 0f;
                lookNow = Mathf.MoveTowards(lookNow, lookWant, LookRate * dt);
            }
            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen) { posedLast = false; bow = bowSpeed = 0f; return; }
            if (!graph.IsValid() && !Build()) return;

            float idleLength = clips[IdleClip].length;
            // its place in the idle: its clock plus its own offset (a hash), wound in double and then float (PITFALLS 158)
            float idleAt = (float)T.Mod(t + MenagerieHash.Hash01(seed, 7) * idleLength, idleLength);
            idle.SetTime(idleAt);
            float walkLength = clips[WalkClip].length, turnLength = clips[TurnClip].length;
            float stride = Mathf.Repeat(walkedM / T.Stride, 1f);
            walk.SetTime(stride * walkLength);
            curveL.SetTime(stride * clips[CurveLClip].length);
            curveR.SetTime(stride * clips[CurveRClip].length);
            turn.SetTime(Mathf.Repeat(TurnClipSign * turnedDeg / TurnPerCycle, 1f) * turnLength);
            graze.SetTime(double.IsNaN(grazeFrom) ? 0f : (float)T.Mod(t - grazeFrom, clips[GrazeClip].length));
            float at = Mathf.Clamp(a, 0f, ActionLength + OutOfAction);
            grab.SetTime(Mathf.Min(at, clips[GrabClip].length));
            miss.SetTime(Mathf.Min(at, clips[MissClip].length));
            float m = Missed && a >= 0f ? T.Ease((a - T.LockT) / .2f) : 0f;
            float body = 1f - action, g = T.Ease(grazeW);
            mixer.SetInputWeight(0, body * (1f - moving) * (1f - g));
            mixer.SetInputWeight(7, body * (1f - moving) * g);
            float walking = body * moving * walkShare;
            mixer.SetInputWeight(1, walking * (1f - curveShare));
            mixer.SetInputWeight(2, body * moving * turnShare);
            mixer.SetInputWeight(3, action * (1f - m));
            mixer.SetInputWeight(4, action * m);
            mixer.SetInputWeight(5, walking * curveShare * leftShare);
            mixer.SetInputWeight(6, walking * curveShare * (1f - leftShare));
            graph.Evaluate(0f);
            for (int i = 1; i < 11; i++) if (trunk[i] != null) trunk[i].localPosition = trunkPlace[i];
            if (elephant != null)
            {
                LockFeet();
                Alert(body);
            }
            posedLast = true;
            GrazeMost = Mathf.Max(GrazeMost, body * (1f - moving) * g);
            AlertMost = Mathf.Max(AlertMost, T.Ease(alertW) * body);
            WalkShareMost = Mathf.Max(WalkShareMost, walking);
            CurveShareMost = Mathf.Max(CurveShareMost, walking * curveShare);
            if (PoseUnseen)
            {
                string W(float v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                weightsWas = weights;
                weights = "idle " + W(body * (1f - moving)) + " walk " + W(walking * (1f - curveShare)) + " curve " + W(walking * curveShare) + " turn " + W(body * moving * turnShare)
                          + " at " + W(moveSpeed) + " m/s " + W(moveTurn) + " deg/s (device " + W(elephant != null ? elephant.Speed : 0f) + ", " + W(elephant != null ? elephant.TurnRate : 0f) + ")"
                          + " left " + W(leftShare) + " graze " + W(g) + " alert " + W(T.Ease(alertW)) + " look " + W(lookNow);
            }
            TurnShareMost = Mathf.Max(TurnShareMost, body * moving * turnShare);
            string F(float v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            Now = action > .5f ? (m > .5f ? MissClip : GrabClip) + " at " + F(a) + " s"
                : moving > .5f ? (walkShare >= .5f ? (curveShare >= .5f ? (curveLeft ? CurveLClip : CurveRClip) : WalkClip) + " at " + F(walkedM) + " m walked" : TurnClip + " at " + F(turnedDeg) + " deg turned")
                : g > .5f ? GrazeClip + " at " + F((float)T.Mod(t - grazeFrom, clips[GrazeClip].length)) + " s"
                : IdleClip + " at " + F(idleAt) + " s";
            fitDt = dt;
            bowPlayed = false;
            if (elephant != null && a >= 0f && action > 0f) Wrap(a, t);
            if (!bowPlayed) BowBy(0f);   // the reach over: what is left of the bow eased back, not dropped
            Live = true;
            if (PoseUnseen)
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    float d = Quaternion.Angle(rest[i], bones[i].localRotation);
                    if (d > Swing) { Swing = d; SwingBone = bones[i].name; }
                }
                // by what it mostly plays (12-22: following someone it always turns a little, so the walk alone never played)
                if (elephant != null) MeasureFeet(action, moving, walking * (1f - curveShare) > .7f, walking * curveShare > .7f, body * moving * turnShare > .7f);
                MeasureJumps(t, a, action);
            }
        }

        // A clip share moved toward `to`: at most 1 / ShareSwap a second, gathering and losing that pace over ShareEase.
        static float Share(float now, float to, ref float speed, float dt)
        {
            float off = to - now;
            if (off == 0f) { speed = 0f; return to; }
            if (dt <= 0f) return now;
            const float Top = 1f / ShareSwap, Gather = Top / ShareEase;
            float want = Mathf.Sign(off) * Mathf.Min(Top, Mathf.Min(Mathf.Sqrt(2f * Gather * Mathf.Abs(off)), Mathf.Abs(off) / dt));
            speed = Mathf.MoveTowards(speed, want, Gather * dt);
            float next = now + speed * dt;
            if (next < 0f || next > 1f) { speed = 0f; return Mathf.Clamp01(next); }   // (still on its way out as its mark turned back)
            if ((to - next) * off > 0f) return next;
            speed = 0f;
            return to;
        }

        // The action clip's weight `a` s after its reach began: in over IntoAction (from `from`), out over OutOfAction at its end.
        float ActionWeight(float a, float from)
        {
            if (a < 0f) return 0f;
            float length = ActionLength;
            if (a < length) return Mathf.Lerp(from, 1f, T.Ease(a / IntoAction));
            return 1f - T.Ease((a - length) / OutOfAction);
        }

        // The feet's lock (12-22, "걸으며 돌 때 발 미끄러짐"): the walk, the walking turn, the turn and the stance blended put a
        // planted foot in slightly different places as their shares change; a foot the blend has down (its ankle at the
        // lowest it goes) is held where it went down by its leg's two bones (the middle joint bent about the body's right the
        // way the clips bend it, the foot's own turn kept), let go as the blend lifts it; between the two its offset carries
        // on from where and how fast it was drawn (AirRate, GroundRate). (12-22 Play: bent in the plane the near-straight leg
        // happened to have, the knee flipped sides - the forearm 23 m/s in a frame; swung whole from the shoulder, the foot
        // sank.)
        void LockFeet()
        {
            var frame = elephant.transform.parent;
            float dt = Mathf.Max(0f, frameGap);   // the clock's own gap: the speeds below are over it
            Vector3 across = elephant.transform.right;
            // the ground under the clips' feet from frames that play one clip (every clip stands its feet at one height): a
            // blend of two bends the legs between and dips a planted foot under it - the lowest of every frame then stood
            // under the ground, and a foot standing on it no longer counted as down (12-22 Play: after a catch the feet
            // stood free in the blends, 0.45 - 1.2 m/s on the ground)
            float most = 0f;
            for (int j = 0; j < mixer.GetInputCount(); j++) most = Mathf.Max(most, mixer.GetInputWeight(j));
            bool oneClip = most > .98f;
            for (int i = 0; i < 4; i++)
            {
                if (feet[i] == null || upper[i] == null || lower[i] == null) continue;
                if (PoseUnseen) lockNoteWas[i] = lockNote[i];   // (the check's notes: only while it runs)
                // the clips' foot: its ankle (how high it is) and its sole (where it stands)
                Vector3 ankle = frame.InverseTransformPoint(feet[i].position), clip = frame.InverseTransformPoint(feet[i].TransformPoint(soleAt[i]));
                Vector3 under = clip - ankle;
                if (oneClip || clipLow[i] == float.MaxValue) clipLow[i] = Mathf.Min(clipLow[i], ankle.y);
                clipOver[i] = ankle.y - clipLow[i];
                // down below LockDown over its lowest, up again only past twice that (no flicker at the edge)
                bool down = clipOver[i] < (locked[i] ? 2f * LockDown : LockDown);
                if (!posedLast)
                {
                    locked[i] = false;
                    stepU[i] = -1f;
                    drawnAt[i] = clipAt[i] = clip;
                    drawnV[i] = footOff[i] = footOffV[i] = Vector3.zero;
                    if (PoseUnseen) lockNote[i] = "first seen";
                    continue;
                }
                // a held foot the clip's foot has left behind steps after it
                if (stepU[i] < 0f && locked[i] && new Vector2(lockAt[i].x - clip.x, lockAt[i].z - clip.z).magnitude > StepAt) stepU[i] = 0f;
                if (stepU[i] >= 0f)
                {
                    stepU[i] += dt / StepT;
                    if (stepU[i] >= 1f) stepU[i] = -1f;
                }
                bool hold = down && stepU[i] < 0f;
                Vector3 clipV = dt > 0f ? (clip - clipAt[i]) / dt : Vector3.zero;
                string note = "";
                if (hold != locked[i] && dt > 0f)
                {
                    // what it follows changes: off the new one by where, and how fast, it was drawn
                    if (hold) lockAt[i] = clip;
                    footOff[i] = drawnAt[i] - (hold ? lockAt[i] : clipAt[i]);
                    footOffV[i] = drawnV[i] - (hold ? Vector3.zero : clipV);
                    locked[i] = hold;
                    note = hold ? ", set down" : stepU[i] >= 0f ? ", steps" : ", lifted";
                }
                float rate = locked[i] ? GroundRate : AirRate, fade = Mathf.Exp(-rate * dt);
                Vector3 pull = footOffV[i] + rate * footOff[i];
                footOff[i] = (footOff[i] + pull * dt) * fade;
                footOffV[i] = (footOffV[i] - rate * dt * pull) * fade;
                Vector3 want = (locked[i] ? lockAt[i] : clip) + footOff[i];
                float lift = stepU[i] >= 0f ? 4f * stepU[i] * (1f - stepU[i]) : 0f;
                want.y += StepLift * lift * lift;   // (up and down from rest)
                if (dt > 0f) drawnV[i] = (want - drawnAt[i]) / dt;
                drawnAt[i] = want;
                clipAt[i] = clip;
                if (PoseUnseen)
                    lockNote[i] = (locked[i] ? "held" : stepU[i] >= 0f ? "stepping" : "free") + " (" + footOff[i].magnitude.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                                  + " m off " + (locked[i] ? "its place, that " + (lockAt[i] - clip).magnitude.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m off " : "") + "the clip's foot)" + note;
                if ((want - clip).sqrMagnitude > 1e-8f) Reach(upper[i], lower[i], feet[i], frame.TransformPoint(want - under), across, ref bendSide[i]);
            }
        }

        // After someone: the head up and round toward them, the trunk forward (about the body's own axes), by the alert's
        // weight times the body's (the reach's clip takes over as it fades in).
        void Alert(float body)
        {
            float w = T.Ease(alertW) * body;
            if (w <= 1e-3f || neck == null || head == null) return;
            Vector3 right = elephant.transform.right, up = elephant.transform.up;
            float look = lookNow * w;
            neck.rotation = Quaternion.AngleAxis(look * .4f, up) * Quaternion.AngleAxis(-AlertPitch * .4f * w, right) * neck.rotation;
            head.rotation = Quaternion.AngleAxis(look * .6f, up) * Quaternion.AngleAxis(-AlertPitch * .6f * w, right) * head.rotation;
            Vector3 across = Quaternion.AngleAxis(look, up) * right;
            for (int i = 0; i < 5; i++) if (trunk[i] != null) trunk[i].rotation = Quaternion.AngleAxis(-AlertTrunk * w, across) * trunk[i].rotation;
        }

        // Two-bone IK: the leg a-b-c's middle joint bent (about the body's right, `across`, the way the clips bend it: `side`,
        // taken once from the first frame it is clearly bent - a leg bends one way; read every frame, a near-straight leg
        // flipped it and the forearm jumped 8 m/s in a frame, Play 12-22) by as much as reaching `target` needs more than
        // reaching where the clip put c (nothing when the target is the clip's foot: no snap as a lock lets go), then swung
        // from a onto it; c's own world turn kept.
        static void Reach(Transform a, Transform b, Transform c, Vector3 target, Vector3 across, ref float side)
        {
            Quaternion endTurn = c.rotation;
            Vector3 A = a.position, B = b.position, C = c.position;
            float l1 = (B - A).magnitude, l2 = (C - B).magnitude;
            if (l1 < 1e-4f || l2 < 1e-4f || (target - A).sqrMagnitude < 1e-8f) return;
            float along = Vector3.Dot(Vector3.Cross(A - B, C - B), across) / (l1 * l2);
            if (side == 0f && Mathf.Abs(along) > .1f) side = Mathf.Sign(along);
            if (side != 0f)
            {
                // soft near full stretch: an elephant's leg stands near straight, where the bend's angle runs away with the
                // reach's length (12-22 Play: the forearm 2 -> 9.7 m/s in one frame, turning on the spot); past SoftReach of
                // the leg's length the reach is eased in, never quite straight (the foot a little short of its mark)
                float full = l1 + l2, soft = SoftReach * full;
                float Opening(float d)
                {
                    if (d > soft) d = soft + (full - soft) * (1f - Mathf.Exp(-(d - soft) / (full - soft)));
                    d = Mathf.Clamp(d, Mathf.Abs(l1 - l2) + 1e-3f, full - 1e-3f);
                    return Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - d * d) / (2f * l1 * l2), -1f, 1f)) * Mathf.Rad2Deg;
                }
                float more = Opening((target - A).magnitude) - Opening((C - A).magnitude);
                b.rotation = Quaternion.AngleAxis(more, across * side) * b.rotation;
            }
            C = c.position;
            a.rotation = Quaternion.FromToRotation(C - A, target - A) * a.rotation;   // (its length as bent above)
            c.rotation = endTurn;
        }

        // The check's note on the leg a bone is in: its foot's lock now and the frame before.
        string LegNote(Transform bone)
        {
            for (int k = 0; k < 4; k++)
                if (bone == upper[k] || bone == lower[k] || bone == feet[k] || (feet[k] != null && bone.IsChildOf(feet[k])))
                    return "; its foot " + feet[k].name + ": " + lockNote[k] + " (the frame before: " + lockNoteWas[k] + ")";
            return "";
        }

        // The check's measure: the fastest any bone moved between two poses, by the clock (a snap of the trunk or a leg).
        void MeasureJumps(double t, float a, float action)
        {
            if (boneWas == null || boneWas.Length != bones.Length)
            {
                boneWas = new Vector3[bones.Length];
                boneSpeedWas = new float[bones.Length];
                boneSpeedWas2 = new float[bones.Length];
                for (int i = 0; i < bones.Length; i++) boneSpeedWas[i] = boneSpeedWas2[i] = float.NaN;
                spinWas = new Quaternion[bones.Length];
                boneAt = double.NaN;
            }
            float gap = double.IsNaN(boneAt) ? 0f : (float)(t - boneAt);
            boneAt = t;
            // two speeds are averages over their own frames: they stand half of each frame apart (12-22: divided by the later
            // frame alone, a short frame after a long one read more than there was - 335 m/s2 as 422)
            float apart = (gap + gapWas) * .5f, before = gapWas;
            gapWas = gap;
            string doing = (elephant != null ? elephant.Doing.ToString() : "wall") + " " + (a >= 0f ? a.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s into its reach (action " + action.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")" : "") + ", " + Now + " [" + weights + "]";
            if (elephant != null)
            {
                // the body: how fast it goes and turns, and how fast its speed changes (close frames only)
                Vector3 rp = elephant.transform.position;
                float ry = elephant.transform.eulerAngles.y;
                if (gap > 1e-3f && gap <= .05f)
                {
                    float v = (rp - rootWas).magnitude / gap, w = Mathf.Abs(Mathf.DeltaAngle(rootYawWas, ry)) / gap;
                    float acc = float.IsNaN(rootSpeedWas) ? 0f : Mathf.Abs(v - rootSpeedWas) / apart;
                    if (v > RootSpeed || w > RootTurn || acc > RootAccel)
                        RootWhat = "body " + v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m/s, " + w.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " deg/s, "
                                   + acc.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m/s2 over " + gap.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " s, " + doing;
                    RootSpeed = Mathf.Max(RootSpeed, v);
                    RootTurn = Mathf.Max(RootTurn, w);
                    RootAccel = Mathf.Max(RootAccel, acc);
                    rootSpeedWas = v;
                }
                else rootSpeedWas = float.NaN;
                rootWas = rp;
                rootYawWas = ry;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                Vector3 p = bones[i].position;
                Quaternion r = bones[i].rotation;
                if (gap > 1e-3f)
                {
                    float w = Quaternion.Angle(spinWas[i], r) / gap;
                    if (w > BoneSpin)
                    {
                        BoneSpin = w;
                        BoneSpinWhat = bones[i].name + " " + w.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " deg/s over " + gap.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " s, " + doing;
                    }
                }
                spinWas[i] = r;
                if (gap > 1e-3f)
                {
                    float v = (p - boneWas[i]).magnitude / gap;
                    if (v > BoneJump)
                    {
                        BoneJump = v;
                        BoneJumpWhat = bones[i].name + " " + v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m/s over "
                                       + gap.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " s, " + doing;
                    }
                    // a jump is a speed that comes from nowhere: how much it changed from the frame before (a fast but smooth
                    // swing - the trunk's strike - gathers its speed over several frames)
                    if (gap <= .05f && !float.IsNaN(boneSpeedWas[i]))
                    {
                        float kick = Mathf.Abs(v - boneSpeedWas[i]) / apart;
                        if (kick > BoneKick)
                        {
                            BoneKick = kick;
                            BoneKickWhat = bones[i].name + " " + boneSpeedWas2[i].ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " -> " + boneSpeedWas[i].ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " -> "
                                           + v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m/s over " + before.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + " and " + gap.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture)
                                           + " s, " + doing + " (the frame before [" + weightsWas + "])" + LegNote(bones[i]);
                        }
                    }
                    boneSpeedWas2[i] = boneSpeedWas[i];
                    boneSpeedWas[i] = gap <= .05f ? v : float.NaN;
                }
                boneWas[i] = p;
            }
        }

        // The check's measure: how fast a planted foot's sole slides over the floor while it walks or turns (no action blended
        // in), by what it plays: the walk alone, the walking turn alone, the turn on the spot alone, or blends of them. Only
        // between two close frames with the foot down at both (a batch run's long frames would count a whole step).
        void MeasureFeet(float action, float moving, bool straight, bool curving, bool turning)
        {
            float dt = frameGap;
            var frame = elephant.transform.parent;
            for (int i = 0; i < 4; i++)
            {
                if (feet[i] == null) continue;
                Vector3 p = frame.InverseTransformPoint(feet[i].TransformPoint(soleAt[i]));
                // down by the ankle's height (the sole's point swings out with the foot's pitch as it lifts)
                float ankle = frame.InverseTransformPoint(feet[i].position).y;
                footLow[i] = Mathf.Min(footLow[i], ankle);
                bool planted = ankle < footLow[i] + .01f;
                bool wasDown = footDown[i];
                footDown[i] = planted;
                if (planted && wasDown && dt > 0f && dt <= .05f && action <= 0f && moving > .5f)
                {
                    Vector3 d = p - footWas[i];
                    d.y = 0f;
                    float v = d.magnitude / dt;
                    if (v < 20f)
                    {
                        string what = feet[i].name + " " + v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m/s over " + dt.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " s: " + weights;
                        if (v > FootSlide) SlideWorst = what;
                        if (!turning && !straight && !curving && v > mixWorstV) { mixWorstV = v; MixWorst = what + "; its lock " + lockNote[i] + " (the frame before: " + lockNoteWas[i] + "); the clip's foot " + clipOver[i].ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " m over its ground, the drawn one " + (ankle - footLow[i]).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture); }
                        FootSlide = Mathf.Max(FootSlide, v);
                        slideSum += v * dt;
                        slideTime += dt;
                        if (turning) { turnSum += v * dt; turnTime += dt; }
                        else if (straight) { walkSum += v * dt; walkTime += dt; }
                        else if (curving) { curveSum += v * dt; curveTime += dt; }
                        else { mixSum += v * dt; mixTime += dt; }
                    }
                }
                footWas[i] = p;
            }
        }

        // The coil drawn `u` s after the grab: T.Coil (pulled off as u^2) until PullEase of the pull is left, then no faster
        // and slowing evenly to a stop - its last ~30 deg slip off 0.09 s after the caught one is let go (12-22 Play: at
        // full pace to the last frame the trunk's end went 5.9 -> 0.7 m/s in a frame, 477 m/s2; its quickest pace, at the
        // pull's end, turned a bone 1,535 deg/s). The caught one's own spin (T.Spin) keeps the string's.
        const float PullEase = .2f;

        static float CoilDrawn(float u)
        {
            float k = (u - T.LiftT - T.StareT) / T.PullT, k0 = 1f - PullEase;
            if (k <= k0) return T.Coil(u);
            float pace = 2f * k0, stop = PullEase * (2f - PullEase) / k0, h = Mathf.Min(k - k0, stop);
            return T.CoilFull * Mathf.Max(0f, 1f - (k0 * k0 + pace * h - .5f * pace / stop * h * h));
        }

        // The empty coil's wraps `u` s after the miss: closed on the air, held while it stares, let go.
        static float EmptyTheta(float u)
        {
            float close = T.Smoother(u / EmptyClose), go = T.Ease((u - EmptyClose - EmptyStare) / EmptyLetGo);
            return Mathf.Lerp(T.CoilGrab, EmptyWrap, close) * (1f - go);
        }

        // The trunk round the one caught (or the air), `a` s after the reach began (the device's beats).
        void Wrap(float a, double t)
        {
            bool empty = Missed;
            float u = a - T.LockT;
            float done = empty ? T.EmptyT : T.LiftT + T.StareT + T.PullT + SettleT;
            if (u >= done) return;
            for (int i = 0; i < 11; i++) if (trunk[i] == null) return;
            var frame = elephant.transform.parent;
            Vector3 up = frame.up;
            // where the coil closed (the device's): round the caught one's neck, or the air it followed into
            float k, theta, settle = 0f, coilR = CoilR, shrink = 1f;
            Vector3 centre, axis = up;
            Vector3 loop = Vector3.zero, loopAxis = up, closedOn = Vector3.zero;   // a miss: the loop before its eyes, where the reach ended
            float raised = 1f;                                                     // how far from that into the loop
            bool search = true;   // the curve's bend found so the coil gets its share (the reach, the lift)
            float bendFrom = T.LiftT + T.StareT;   // after that, the bend last found eased back to the clip's over BendBack
            // still the reach until the device has caught or missed (its step after LockT): a frame past LockT with nobody
            // decided snapped the tip 0.8 m toward the last catch's hold and back (Play P40, 12-22)
            if (u < 0f || elephant.Doing == HuntingElephant.Does.Lock)
            {
                // the reach: from the clip's trunk onto the path as the lock closes, the end hooking round (90 deg)
                k = T.Smoother(Mathf.Min(a / T.LockT, 1f));
                theta = T.CoilGrab * T.Ease((a - .15f) / (T.LockT - .15f));
                // after the one in the ring (12-22): the device's reach, drawn where the body is (between two physics steps)
                Vector3 reach = elephant.ReachPoint(stepK);
                if (glideFor != actionSeen) glideV = Vector3.zero;
                else if (a > glideA) glideV = Vector3.ClampMagnitude((reach - glideAt) / (a - glideA), T.ReachV);
                glideFor = actionSeen;
                glideAt = reach;
                glideA = a;
                centre = frame.TransformPoint(reach);
            }
            else if (empty)
            {
                // nobody in it: the trunk curls up into a loop on the air (one you can see) before its eyes, held while it
                // stares, then let go slowly
                float close = T.Smoother(u / EmptyClose), go = T.Ease((u - EmptyClose - EmptyStare) / EmptyLetGo);
                k = 1f;
                coilR = Mathf.Lerp(CoilR, EmptyR, close);
                shrink = Mathf.Lerp(1f, EmptyShrink, close);
                theta = EmptyTheta(u);
                // its bend found while it closes and stares, then held and eased back as it lets go (as a catch's)
                search = u < EmptyClose + EmptyStare;
                bendFrom = EmptyClose + EmptyStare;
                Vector3 root = trunk[0].position;
                Vector3 ahead = elephant.transform.forward;
                ahead -= Vector3.Dot(ahead, up) * up;
                ahead.Normalize();
                // held out before its eyes, upright: the loop's axis to its side, not the floor's up
                Vector3 look = root + ahead * EmptyAhead - up * EmptyDrop;
                loop = look;
                loopAxis = Vector3.Cross(up, ahead).normalized;
                closedOn = frame.TransformPoint(elephant.ClosedAt + Glide(a, elephant.ClosedAt, Vector3.zero, GlideRate));
                raised = close;
                centre = Vector3.Lerp(closedOn, look, close);
                axis = Vector3.Slerp(up, loopAxis, close);
                settle = T.Ease((u - EmptyClose - EmptyStare - .5f * EmptyLetGo) / EmptySettle);
                EmptyCoil = Mathf.Max(EmptyCoil, theta);
                // how long it stands wound more than once round, from its own curve (12-22: measured between frames a
                // check's pictures made 0.3 s long, it read 0.33 - 0.87 s run to run for the same 0.92 s)
                if (theta >= 355f)
                {
                    if (double.IsNaN(emptyFrom))
                    {
                        emptyFrom = t;
                        float first = float.NaN, last = 0f;
                        for (float v = 0f; v <= T.EmptyT; v += .001f)
                            if (EmptyTheta(v) >= 355f) { if (float.IsNaN(first)) first = v; last = v; }
                        if (!float.IsNaN(first)) EmptyFullMost = Mathf.Max(EmptyFullMost, last - first);
                    }
                }
                else emptyFrom = double.NaN;
            }
            else
            {
                // the catch: wound tighter as they go up (the device carries them round the coil's middle), held, pulled off
                // as u^2 as they spin down; from where it closed onto the hold in the first quarter second
                k = 1f;
                theta = CoilDrawn(u);
                Vector3 to = Vector3.Lerp(elephant.ClosedAt, elephant.CoilCentre(t), T.Ease(u / .25f)), toV = Vector3.zero;
                float follow = 1f - T.Smoother((u - FollowFor) / FollowBack);
                if (offFor != actionSeen) neckOff = Vector3.zero;
                if (follow > 0f)
                {
                    bool there = DrawnNeck(frame, elephant.Caught, out Vector3 neck, out Vector3 neckV);
                    neck -= to;
                    neck.y = neckV.y = 0f;
                    if (there && neck.sqrMagnitude < FollowMost * FollowMost)
                    {
                        neckOff = neck;
                        toV = neckV;
                    }
                    else neckOff *= Mathf.Exp(-FollowLost * frameGap);
                    to += follow * neckOff;
                }
                centre = frame.TransformPoint(to + Glide(a, to, toV, FollowRate));
                search = u < T.LiftT + T.StareT;
                settle = T.Ease((u - T.LiftT - T.StareT - T.PullT) / SettleT);
            }
            Bow(centre, u < T.LiftT && !empty ? Mathf.Max(theta, T.CoilGrab) : theta, coilR, shrink, T.Smoother(a / BowIn) * (1f - settle));
            for (int i = 0; i < 11; i++)
            {
                clipTurn[i] = trunk[i].localRotation;
                clipPlace[i] = trunk[i].localPosition;
            }
            CoilMiddle = centre;
            CoilAxis = axis;
            if (raised < 1f)
            {
                // the reach as it ended (its middle coming to rest), then the whole loop, and the joints between the two
                Fit(closedOn, up, T.CoilGrab, null, 1f, CoilR, up);
                float reachBend = foundBend;
                Vector3 reachSide = coilSide;
                for (int i = 0; i < 11; i++)
                {
                    pathTurn[i] = trunk[i].localRotation;
                    pathPlace[i] = trunk[i].localPosition;
                    trunk[i].localRotation = clipTurn[i];
                    trunk[i].localPosition = clipPlace[i];
                }
                bendFresh = true;
                Fit(loop, loopAxis, EmptyWrap, null, 1f, EmptyR, up, EmptyShrink);
                for (int i = 0; i < 11; i++)
                {
                    pathTurn[i] = Quaternion.Slerp(pathTurn[i], trunk[i].localRotation, raised);
                    trunk[i].localRotation = pathTurn[i];
                    if (i > 0) trunk[i].localPosition = Vector3.Lerp(pathPlace[i], trunk[i].localPosition, raised);
                }
                foundBend = reachBend;
                coilSide = reachSide;
                loopFresh = true;
                Fits++;
                return;
            }
            // the loop alone from here: its own bend and side, not the reach's
            if (empty && loopFresh) bendFresh = true;
            loopFresh = false;
            float got = Fit(centre, axis, theta, search ? (float?)null : Mathf.Lerp(foundBend, 1f, T.Ease((u - bendFrom) / BendBack)), k * (1f - settle), coilR, up, shrink);
            for (int i = 0; i < 11; i++)
            {
                pathTurn[i] = trunk[i].localRotation;
                float toPath = k * (1f - settle);
                trunk[i].localRotation = Quaternion.Slerp(clipTurn[i], pathTurn[i], toPath);
                if (i > 0) trunk[i].localPosition = Vector3.Lerp(clipPlace[i], trunk[i].localPosition, toPath);
            }
            Fits++;
            if (!empty && u >= 0f) Coil = Mathf.Max(Coil, got);
        }

        // How far off where it goes (`to`, moving at `toV` as it is first asked) the coil's middle is drawn `a` s after the
        // reach began (the zoo's frame): from where it was last drawn reaching, at the pace it had.
        Vector3 Glide(float a, Vector3 to, Vector3 toV, float rate)
        {
            if (glideFor != actionSeen || a <= glideA) return Vector3.zero;
            float s = a - glideA;
            if (offFor != actionSeen)
            {
                offFor = actionSeen;
                // it is drawn a physics step behind and the last frame can lie a step before that (and the caught one's neck
                // is within GrabNeck of it); over a longer frame the device has gone the rest itself
                offAt = Vector3.ClampMagnitude(glideAt - (to - toV * s), 2f * T.ReachV * Time.fixedDeltaTime + (rate > GlideRate ? T.GrabNeck : 0f));
                offV = glideV - toV;
            }
            return (offAt + (offV + rate * offAt) * s) * Mathf.Exp(-rate * s);
        }

        // The caught one's neck where it is drawn, and its pace (the zoo's frame): the line CrabGrip.Neck judges, on the bodies
        // as this frame shows them. False for anyone without a ragdoll's chest and head.
        bool DrawnNeck(Transform frame, ILaunchable one, out Vector3 at, out Vector3 pace)
        {
            at = pace = Vector3.zero;
            if (one != neckOf)
            {
                neckOf = one;
                neckChest = neckHead = null;
                neckBody = null;
                var driver = one is Component c && c != null ? c.GetComponentInParent<ICharacterDriver>() : null;
                Transform hips = driver != null && !(driver is UnityEngine.Object d && d == null) ? driver.FollowTarget : null;
                if (hips != null && hips.parent != null)
                {
                    neckChest = hips.parent.Find("Chest");
                    neckHead = hips.parent.Find("Head");
                    if (neckHead != null) neckBody = neckHead.GetComponent<Rigidbody>();
                }
            }
            if (neckChest == null || neckHead == null) return false;
            Vector3 line = neckHead.position - neckChest.position;
            if (line.sqrMagnitude < 1e-4f) return false;
            at = frame.InverseTransformPoint(neckHead.position - line.normalized * CrabGrip.NeckUnderHead);
            if (neckBody != null && !neckBody.isKinematic) pace = Vector3.ClampMagnitude(frame.InverseTransformVector(neckBody.linearVelocity), 2f * T.ReachV);
            return true;
        }

        // Its neck turned toward the coil's middle by what the trunk would stretch past BowFrom to close round it `theta` deg
        // (`w`: how much of that), before the trunk is fitted.
        void Bow(Vector3 centre, float theta, float coilR, float shrink, float w)
        {
            if (neck == null) return;
            float total = 0f;
            for (int i = 0; i < 10; i++) total += (trunk[i + 1].position - trunk[i].position).magnitude;
            total += (trunk[10].position - trunk[9].position).magnitude * TipOverTrunk10;
            Vector3 at = neck.position, lever = trunk[0].position - at, to = centre - at, axis = Vector3.Cross(lever, to);
            float need = Mathf.Sqrt(Mathf.Max(0f, (centre - trunk[0].position).sqrMagnitude - coilR * coilR)) + theta * Mathf.Deg2Rad * MeanRadius(coilR, shrink, theta);
            float across = axis.magnitude / Mathf.Max(to.magnitude, 1e-3f);   // how fast the root nears it as the neck turns (m a radian)
            float want = 0f;
            if (across > .1f)
            {
                want = Mathf.Max(0f, (need * 1.02f / total - BowFrom) * total / across * Mathf.Rad2Deg);
                bowAxis = elephant.transform.InverseTransformDirection(axis.normalized);
            }
            BowBy(BowMost * (1f - Mathf.Exp(-want / BowMost)) * w);
        }

        // The neck's bow eased toward `want` deg and laid on the clips' neck.
        void BowBy(float want)
        {
            bowPlayed = true;
            if (fitDt > 0f) bow = Mathf.SmoothDamp(bow, want, ref bowSpeed, BowSmooth, BowRate, fitDt);
            if (elephant == null || neck == null || bow < .01f) return;
            neck.rotation = Quaternion.AngleAxis(bow, elephant.transform.TransformDirection(bowAxis)) * neck.rotation;
            Bowed = Mathf.Max(Bowed, bow);
        }

        // The coil's mean radius over the `theta` deg wound (a spiral when it shrinks).
        static float MeanRadius(float coilR, float shrink, float theta)
        {
            const float SpiralTurn = EmptyWrap * Mathf.Deg2Rad;
            return coilR * (1f - (1f - shrink) * Mathf.Min(theta * Mathf.Deg2Rad, SpiralTurn) / (2f * SpiralTurn));
        }

        // The path (rm_motion_elephant.coil_path): from the trunk's root a curve down to the coil's start beside the middle,
        // round it CCW `theta` deg, then straight on; the trunk's bones turned onto it (fit_path). `bend` null: the curve's
        // bend found so the coil gets `theta` of the trunk; else that bend. Returns the wraps it got (degrees).
        // `up` is the coil's axis; `hang` the floor's up the approach hangs by (the same but for the empty upright loop).
        // (`shrink`: the coil's radius after EmptyWrap deg over at its start - a spiral, its radius by the angle wound, so
        // the loop let go unwinds from its inner end; 1 a circle. 12-22 Play: by the share of the turn wound now, a loop
        // let go to a sliver still ran in to 0.4 of its radius - 0.25 m in no angle - and lost it as it reached 0: the trunk's
        // middle 3.7 -> 16 m/s, a bone 2,000 - 4,000 deg/s in a frame)
        float foundBend = 1f;   // the bend the last search found, eased to 1 over BendBack s after it (12-22 Play: the switch to
                                // bend 1 as the unwind began snapped a trunk bone 5 cm in a frame once the coil sat lower,
                                // CoilAbove 0.58; held all through the unwind the trunk's end turned 1,535 deg/s)
        const float BendBack = .2f;
        // which side of the coil the trunk comes in on goes round it at most StartRate rad/s: a coil passing under the trunk's
        // root (someone running at the elephant) flipped it to the other side in a frame, its tip 4,100 deg/s (12-23, a real
        // pawn; in a model of it up to 17,000, now 1,180). The coil's middle, what the catch is judged by, is not moved
        const float StartRate = 6f;
        bool loopFresh;     // the last frame was between the reach and the empty loop
        readonly Vector3[] pathPlace = new Vector3[11];
        Vector3 coilSide;   // that side as last drawn (the elephant's frame)
        float Fit(Vector3 centre, Vector3 up, float theta, float? bend, float k, float coilR, Vector3 hang, float shrink = 1f)
        {
            const float SpiralTurn = EmptyWrap * Mathf.Deg2Rad;
            float mean = MeanRadius(coilR, shrink, theta);
            Vector3 root = trunk[0].position;
            float total = 0f;
            for (int i = 0; i < 10; i++) total += (trunk[i + 1].position - trunk[i].position).magnitude;
            float tip = (trunk[10].position - trunk[9].position).magnitude * TipOverTrunk10;
            total += tip;
            Vector3 away = root - centre;
            away -= Vector3.Dot(away, up) * up;
            float far = away.magnitude;
            if (far < 1e-3f) return 0f;
            away /= far;
            Vector3 side = Vector3.Cross(up, away).normalized;
            // the coil's start where the trunk from its root meets it tangent, acos(r / d) round from the root's side (12-22:
            // at 90 deg the trunk ran r^2 / d farther, and following a runner to the side of its face it fell 5 cm short of
            // the coil); round the floor's up only, so the empty loop held upright before its eyes keeps its start at 90
            float meet = Mathf.Lerp(90f, Mathf.Acos(Mathf.Clamp01(coilR / far)) * Mathf.Rad2Deg, Mathf.Clamp01(Vector3.Dot(up, hang)));
            float meetCos = Mathf.Cos(meet * Mathf.Deg2Rad), meetSin = Mathf.Sin(meet * Mathf.Deg2Rad);
            Vector3 meetSide = meetCos * away + meetSin * side;
            if (!bendFresh)
            {
                Vector3 was = elephant.transform.TransformDirection(coilSide);
                was -= Vector3.Dot(was, up) * up;
                if (was.sqrMagnitude > 1e-6f)
                {
                    float turn = Vector3.SignedAngle(was, meetSide, up), most = StartRate * Mathf.Rad2Deg * Mathf.Max(0f, fitDt);
                    meetSide = Quaternion.AngleAxis(Mathf.Clamp(turn, -most, most), up) * was.normalized;
                }
            }
            coilSide = elephant.transform.InverseTransformDirection(meetSide);
            away = Vector3.Cross(meetSide, up);   // the coil's way on from its start is -away (tangent)
            side = meetSide;
            Vector3 start = centre + side * coilR;
            // stretched (up to MaxStretch, with the reach) when the coil's start is beyond the trunk at its own length
            float th = theta * Mathf.Deg2Rad, need = (start - root).magnitude + th * mean;
            float stretch = Mathf.Lerp(1f, Mathf.Clamp(need / total * 1.02f, 1f, MaxStretch), k);
            if (stretch > 1.0001f)
            {
                for (int i = 1; i < 11; i++) trunk[i].localPosition *= stretch;
                total *= stretch;
                tip *= stretch;
            }
            Stretched = Mathf.Max(Stretched, stretch);
            float coilLength = th * mean;
            float lo = .05f, hi = 4f;
            if (bend == null)
            {
                for (int n = 0; n < 30; n++)
                {
                    float mid = (lo + hi) * .5f;
                    if (Approach(root, start, away, hang, mid) < total - coilLength) lo = mid;
                    else hi = mid;
                }
                // eased toward the bend that fits, at most BendRate a second: near straight the trunk's sag grows as the root
                // of its slack, and a reach at the edge of its length threw the trunk's middle 15 cm in a frame (12-22 Play,
                // following a runner: trunk_05 2.6 -> 10.2 -> 2.1 m/s); what the eased bend leaves over goes to the coil
                float found = (lo + hi) * .5f;
                foundBend = bendFresh || fitDt <= 0f ? found : Mathf.MoveTowards(foundBend, found, BendRate * fitDt);
                bendFresh = false;
                Approach(root, start, away, hang, foundBend);
            }
            else Approach(root, start, away, hang, bend.Value);
            float approachLength = Length(approach);
            float left = total - approachLength;
            if (left < coilLength) th = Mathf.Max(0f, left / mean);
            if (bend == null && Mathf.Max(0f, approachLength - total) * k > Miss)
            {
                Miss = Mathf.Max(0f, approachLength - total) * k;
                Vector3 rc = root - centre, lc = elephant.transform.InverseTransformPoint(centre);
                float down = Vector3.Dot(rc, hang);
                MissWhere = " (" + elephant.Doing + ": the coil's middle " + (rc - down * hang).magnitude.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                            + " m from its root flat, " + down.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " under it; "
                            + lc.z.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " ahead of its middle, "
                            + lc.x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " to its side)";
            }
            path.Clear();
            path.AddRange(approach);
            int steps = Mathf.Max(2, (int)(th * Mathf.Rad2Deg / 6f));
            for (int i = 1; i <= steps; i++)
            {
                float a = th * i / steps, r = coilR * (1f - (1f - shrink) * Mathf.Min(a / SpiralTurn, 1f));
                path.Add(centre + (Mathf.Cos(a) * side - Mathf.Sin(a) * away) * r + up * (.05f * a / (2f * Mathf.PI)));
            }
            Vector3 last = -Mathf.Sin(th) * side - Mathf.Cos(th) * away;
            path.Add(path[path.Count - 1] + last * Mathf.Max(.05f, total));
            // each bone turned (no twist) so its end lies on the path at its running length from the root
            float s = 0f;
            for (int i = 0; i < 11; i++)
            {
                Transform b = trunk[i];
                Vector3 head = b.position;
                Vector3 end = i < 10 ? trunk[i + 1].position : head + b.TransformDirection(tipAxis) * tip;
                s += i < 10 ? (end - head).magnitude : tip;
                Vector3 want = PointAt(path, s) - head, cur = end - head;
                if (want.sqrMagnitude < 1e-10f || cur.sqrMagnitude < 1e-10f) continue;
                b.rotation = Quaternion.FromToRotation(cur, want) * b.rotation;
            }
            return th * Mathf.Rad2Deg;
        }

        // The curve from the root to the coil's start (a cubic, its bend `b`), into `approach`; returns its length.
        float Approach(Vector3 root, Vector3 start, Vector3 away, Vector3 up, float b)
        {
            Vector3 p1 = root - up * (.75f * b) - away * (.15f * b), p2 = start + away * (.55f * b) + up * (.25f * b);
            approach.Clear();
            for (int i = 0; i <= Arc; i++)
            {
                float u = (float)i / Arc, a = 1f - u;
                approach.Add(root * (a * a * a) + p1 * (3f * a * a * u) + p2 * (3f * a * u * u) + start * (u * u * u));
            }
            return Length(approach);
        }

        static float Length(List<Vector3> pts)
        {
            float l = 0f;
            for (int i = 1; i < pts.Count; i++) l += (pts[i] - pts[i - 1]).magnitude;
            return l;
        }

        static Vector3 PointAt(List<Vector3> pts, float s)
        {
            float acc = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                float l = (pts[i] - pts[i - 1]).magnitude;
                if (acc + l >= s && l > 1e-9f) return Vector3.Lerp(pts[i - 1], pts[i], (s - acc) / l);
                acc += l;
            }
            Vector3 d = (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized;
            return pts[pts.Count - 1] + d * (s - acc);
        }

        bool Build()
        {
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            graph = PlayableGraph.Create("RM elephant " + seed);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "elephant", animator);
            mixer = AnimationMixerPlayable.Create(graph, 8);
            idle = AnimationClipPlayable.Create(graph, clips[IdleClip]);
            walk = AnimationClipPlayable.Create(graph, clips[WalkClip]);
            turn = AnimationClipPlayable.Create(graph, clips[TurnClip]);
            grab = AnimationClipPlayable.Create(graph, clips[GrabClip]);
            miss = AnimationClipPlayable.Create(graph, clips[MissClip]);
            curveL = AnimationClipPlayable.Create(graph, clips[CurveLClip]);
            curveR = AnimationClipPlayable.Create(graph, clips[CurveRClip]);
            graze = AnimationClipPlayable.Create(graph, clips[GrazeClip]);
            var all = new[] { idle, walk, turn, grab, miss, curveL, curveR, graze };
            for (int i = 0; i < all.Length; i++)
            {
                all[i].SetApplyFootIK(false);
                graph.Connect(all[i], 0, mixer, i);
                mixer.SetInputWeight(i, i == 0 ? 1f : 0f);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
            return true;
        }
    }
}
