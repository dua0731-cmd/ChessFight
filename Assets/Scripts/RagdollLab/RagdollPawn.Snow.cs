using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>A pawn's part in the snowball fight (R1159). The practice yard gives one to every pawn in it (YardSnow); a pawn
    /// without one, everywhere else, has nothing to do with snow.</summary>
    public sealed class SnowPlay
    {
        /// <summary>What the hands are doing: stepped here by the PC that simulates the pawn (RagdollPawn.UpdateSnow), set from
        /// that PC's word on every other one (YardNet).</summary>
        public SnowHands Hands;
        /// <summary>The right button is held and that press was meant for the snow (YardSnow.Aim.cs), and the point in the world
        /// its player throws at.</summary>
        public bool Key;
        public Vector3 Aim;
        /// <summary>Whether the pawn stands where there is snow to take up, whether a big ball is in reach, and whether there may
        /// be one more of them (null: never).</summary>
        public Func<RagdollPawn, bool> OnSnow, Near, Room;
        /// <summary>A step that brought something about, on the PC that simulates the pawn, during its physics step.</summary>
        public Action<RagdollPawn, SnowStep> Happened;
        /// <summary>The radius of the big ball it rolls before it (0: none), and how much that one hangs back, against a wall or
        /// somebody (0 .. 1): YardSnow.Big.cs, on the PC that simulates the pawn.</summary>
        public float Load, Stuck;
        /// <summary>So much snow on it that it is a snowman itself (YardSnow.Coat.cs): its buttons only shake it off, and are
        /// counted for that.</summary>
        public bool Buried;
        public int Presses;
        /// <summary>A big ball has taken it in and rolls it along (R1159 ③, YardSnow.Bury.cs): its buttons only work it loose.</summary>
        public bool Rolled;
    }

    /// <summary>
    /// A pawn's hands in the snow (R1159; user 12-24: "눈을 뭉쳐가지고 눈싸움도 하고"): one click of the snow key bows it down for a
    /// handful and pats it round in front of the chest, at a walk; the ball is carried beside the head. Held, the left button
    /// aims it as a third-person game's throw is aimed (R1159 ②, user 12-25: "일반적인 3인칭 게임에서 투사체를 던질 때처럼"): the body
    /// turns to where its player looks and walks round that way, the arm goes back, and let go of it throws; the snow key then
    /// calls it off. The snow key held with a ball in the hand works a stone into it (SnowRules has the times). Held on as the ball
    /// is packed, it heaps up a big one on the ground, and both arms roll that: the body comes round behind it before it walks, the
    /// slower the larger it is, and a click pushes it off. The hands do all this only when they are the pawn's own: a hit that
    /// floors it, a grab, a skill, a wall or the water and the ball falls apart.
    /// </summary>
    public partial class RagdollPawn
    {
        public SnowPlay Snow;
        bool snowFaced;
        float snowPush = -1f;   // since it pushed a big ball off (s; under 0: not lately)

        /// <summary>How fast the body turns to where it throws, and to where it aims (degrees a second).</summary>
        const float SnowTurn = 1440f, SnowAimTurn = 900f;
        /// <summary>A point aimed at nearer than this (m, along the floor) says nothing about where to face: the view does.</summary>
        const float SnowAimNear = 0.8f;
        /// <summary>How long the arms stay out after they pushed a big ball off (s).</summary>
        const float SnowPushFor = 0.34f;

        void UpdateSnow(float dt)
        {
            var snow = Snow;
            if (snow == null) return;
            if (snowPush >= 0f && (snowPush += dt) > SnowPushFor) snowPush = -1f;
            if (snow.Buried) { UpdateBuried(snow); return; }
            bool free = State == PawnState.Active && !Climbing && !Floating && !Diving && rope == null && !Squashed
                        && !SkillRunning && !SkillBound && !Grabbing && !BeingHeld && !OuterFlying;
            // Swayed by a ball of somebody else's, a handful half packed is lost.
            bool shaken = Staggered && (snow.Hands.Phase == SnowPhase.Packing || snow.Hands.Phase == SnowPhase.Heaping);
            bool hold = rawShoveHeld || input.shove;
            if (free && snow.Hands.TakesClick) input.shove = false;   // a throw, not the pawn's dive
            // This press of the right button was meant for the snow: no grab, no climb comes of it.
            if (snow.Key) input.grab = false;
            bool key = snow.Key && !Staggered, idle = snow.Hands.Phase == SnowPhase.Empty;
            bool near = key && free && (idle || snow.Hands.Phase == SnowPhase.Rolling) && snow.Near != null && snow.Near(this);
            bool onSnow = key && idle && (Grounded || coyote > 0f) && snow.OnSnow != null && snow.OnSnow(this);
            bool room = key && snow.Hands.Phase == SnowPhase.Packing && snow.Room != null && snow.Room(this);
            var step = snow.Hands.Step(dt, key, hold, onSnow, free && !shaken, near, room);
            var phase = snow.Hands.Phase;
            if (step == SnowStep.Kicked) snowPush = 0f;
            if (snow.Hands.Kneading)
            {
                // Bent over the snow it goes at a walk, and its hands are taken.
                input.move = Vector3.ClampMagnitude(input.move, SnowRules.KneadingWalk);
                input.sprint = input.jump = input.grab = false;
            }
            else if (phase == SnowPhase.Aiming)
            {
                input.move = Vector3.ClampMagnitude(input.move, SnowRules.AimingWalk);
                input.sprint = input.grab = false;
            }
            bool throws = phase == SnowPhase.Throwing || phase == SnowPhase.Aiming, rolls = phase == SnowPhase.Rolling;
            if (throws)
            {
                Vector3 way = Flat(snow.Aim - bodies[0].position);
                if (way.sqrMagnitude < SnowAimNear * SnowAimNear && Flat(input.aim).sqrMagnitude > 0.04f) way = Flat(input.aim);
                FaceHold = way;
                FaceHoldRate = phase == SnowPhase.Throwing ? SnowTurn : SnowAimTurn;
            }
            else if (rolls)
            {
                // Behind a big ball: it comes round with it first and walks then, and no further than the ball goes. (From the
                // move as given: one frame's input may last several physics steps.)
                Vector3 want = Vector3.ClampMagnitude(Flat(givenMove), 1f);
                float along = want.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(want.normalized, facing)) : 0f;
                input.move = want * (SnowRules.RollingWalk(snow.Load) * Mathf.Lerp(0.2f, 1f, along) * (1f - Mathf.Clamp01(snow.Stuck) * along));
                input.sprint = input.jump = input.grab = false;
                FaceHold = want;   // (standing: it keeps facing as it does)
                FaceHoldRate = SnowRules.RollingTurn(snow.Load);
            }
            else if (snowFaced) FaceHoldRate = 0f;
            snowFaced = throws || rolls;
            if (step != SnowStep.None) snow.Happened?.Invoke(this, step);
        }

        // A snowman itself: it stands there, and every press shakes some of the snow off (YardSnow counts them).
        void UpdateBuried(SnowPlay snow)
        {
            if (input.jump) snow.Presses++;
            if (input.shove) snow.Presses++;
            snow.Hands.Drop();
            if (snowFaced) FaceHoldRate = 0f;
            snowFaced = false;
            input.move = Vector3.zero;
            input.jump = input.shove = input.shoveHeld = input.grab = input.sprint = false;
            input.ability = input.ability2 = input.ability3 = input.supportHeld = skillPressed = supTap = false;
        }

        // ---------------------------------------------------------------- in a big ball (R1159 ③, YardSnow.Bury.cs)

        /// <summary>A big ball of snow takes this pawn in, on the PC that simulates it: whatever it was at ends, whoever had it by a
        /// hand lets go, and from now on it is posed from outside (ApplyNetworkPose) and solid to nothing.</summary>
        public void GoIntoSnow()
        {
            if (NetworkPuppet) return;
            DropLassoTies("눈덩이에 파묻힘");
            DropCordTies("눈덩이에 파묻힘");
            ClearActions();
            Diving = false;
            SetNetworkPuppet(true);
            foreach (var rb in bodies) rb.detectCollisions = false;
        }

        /// <summary>It is out of it: its own body again, where it was posed last.</summary>
        public void ComeOutOfSnow()
        {
            foreach (var rb in bodies) rb.detectCollisions = true;
            SetNetworkPuppet(false);
            TakeSnowPresses();
        }

        /// <summary>How many of the two buttons that work it loose went down since the last physics step (its own step, which reads
        /// them, does not run meanwhile); nothing pressed in there is done once it is out.</summary>
        public int TakeSnowPresses()
        {
            int presses = (input.jump ? 1 : 0) + (input.shove ? 1 : 0);
            input.jump = input.shove = input.ability = input.ability2 = input.ability3 = skillPressed = supTap = interactPressed = false;
            return presses;
        }

        /// <summary>Where a ball leaves this pawn's hand when it throws along `way` (level, unit), its hips at `hips`: beside the
        /// head, a little in front. It goes by where the body stands, not by the arm (which is somewhere on its way over): so the
        /// way drawn while its player aims is the way the ball goes.</summary>
        public Vector3 SnowHand(Vector3 hips, Vector3 way)
        {
            float tall = PieceHeightOverPawn(Piece);
            return hips + Vector3.up * (0.46f * tall) + way * (0.24f + 0.08f * tall) + Vector3.Cross(Vector3.up, way) * (0.19f * tall);
        }

        // The arm that carries the ball beside the head, and the one that is drawn back to throw (the chest's frame: right, up,
        // forward).
        static readonly Vector3 CarryArm = new Vector3(.6f, .72f, -.05f), DrawnArm = new Vector3(.52f, .72f, -.62f);
        // From there over the shoulder: seconds since it was let go of and where the arm points. The ball leaves at
        // SnowRules.ReleaseSeconds, between the top and the front.
        static readonly float[] ThrowAt = { 0f, 0.05f, 0.1f, 0.19f };
        static readonly Vector3[] ThrowArm = { DrawnArm, new Vector3(.4f, .95f, .05f), new Vector3(.12f, .3f, 1f), new Vector3(-.35f, -.5f, .7f) };

        void SnowPose(ref Quaternion armL, ref Quaternion armR, ref Quaternion chest, ref Quaternion head)
        {
            if (Snow == null || (Snow.Hands.Phase == SnowPhase.Empty && snowPush < 0f && !Snow.Buried)) return;
            if (State != PawnState.Active || Climbing || Floating || Diving || struggleTimer > 0f) return;
            if (Snow.Buried)
            {
                // Its arms stick out of the snow like a snowman's.
                armL = ArmAlong(true, new Vector3(-1f, .42f, .12f));
                armR = ArmAlong(false, new Vector3(1f, .42f, .12f));
                return;
            }
            float t = Snow.Hands.Since;
            switch (Snow.Hands.Phase)
            {
                case SnowPhase.Empty:
                {
                    // It has just pushed a big ball off: both arms after it, and back.
                    float off = Smooth(Mathf.Clamp01(snowPush / 0.07f)) * (1f - Smooth(Mathf.Clamp01((snowPush - 0.16f) / (SnowPushFor - 0.16f))));
                    armL = Quaternion.Slerp(armL, ArmAlong(true, new Vector3(-.08f, .16f, 1f)), off);
                    armR = Quaternion.Slerp(armR, ArmAlong(false, new Vector3(.08f, .16f, 1f)), off);
                    chest *= Quaternion.Euler(24f * off, 0f, 0f);
                    break;
                }
                case SnowPhase.Heaping:
                {
                    // Down over the ball, and more snow gathered round it, one arm after the other.
                    float down = Smooth(Mathf.Clamp01(t / 0.16f)), sweep = Mathf.Sin(t * 16f);
                    armL = Quaternion.Slerp(armL, ArmAlong(true, new Vector3(-.3f + .32f * sweep, -.5f, .8f)), down);
                    armR = Quaternion.Slerp(armR, ArmAlong(false, new Vector3(.3f + .32f * sweep, -.5f, .8f)), down);
                    chest *= Quaternion.Euler(44f * down, 7f * sweep * down, 0f);
                    head *= Quaternion.Euler(-8f * down, 0f, 0f);
                    break;
                }
                case SnowPhase.Rolling:
                {
                    // Both mittens on it, going over each other as it turns; bent low over a small one, nearly upright behind one as
                    // high as its chest, and up along the side of one that is higher than itself, its whole weight against it (the
                    // arms' way is in the chest's own frame, which leans).
                    float on = Smooth(Mathf.Clamp01(t / 0.14f)), tall = Mathf.InverseLerp(SnowRules.HeapRadius, 0.5f, Snow.Load), over = Mathf.InverseLerp(0.5f, 1.6f, Snow.Load);
                    float go = Mathf.Sin(t * Mathf.Lerp(9f, 6.5f, over)) * Mathf.Clamp01(Flat(bodies[0].linearVelocity).magnitude);
                    float up = Mathf.Lerp(Mathf.Lerp(.36f, .26f, tall), .62f, over), lean = Mathf.Lerp(Mathf.Lerp(34f, 17f, tall), 21f, over);
                    armL = Quaternion.Slerp(armL, ArmAlong(true, new Vector3(-.12f, up + .2f * go, 1f)), on);
                    armR = Quaternion.Slerp(armR, ArmAlong(false, new Vector3(.12f, up - .2f * go, 1f)), on);
                    chest *= Quaternion.Euler(lean * on, 0f, 3f * go);
                    head *= Quaternion.Euler(-lean * 0.6f * on, 0f, 0f);   // its eyes ahead
                    break;
                }
                case SnowPhase.Packing:
                {
                    // Down for a handful, up again, then patting it round.
                    float bow = Smooth(Mathf.Clamp01(t / 0.13f)) * (1f - Smooth(Mathf.Clamp01((t - 0.2f) / 0.14f)));
                    KneadPose(t, ref armL, ref armR, ref chest);
                    Quaternion reachL = ArmAlong(true, new Vector3(-.15f, -.75f, .65f)), reachR = ArmAlong(false, new Vector3(.15f, -.75f, .65f));
                    armL = Quaternion.Slerp(armL, reachL, bow);
                    armR = Quaternion.Slerp(armR, reachR, bow);
                    chest *= Quaternion.Euler(46f * bow, 0f, 0f);
                    head *= Quaternion.Euler(10f * bow + 8f, 0f, 0f);
                    break;
                }
                case SnowPhase.Hiding:
                    // The same ball again, longer than it needs, with a look over each shoulder: that is all there is to see of it.
                    KneadPose(t, ref armL, ref armR, ref chest);
                    head *= Quaternion.Euler(0f, 24f * Mathf.Sin(t * 7f) * Mathf.Clamp01(t / 0.15f), 0f);
                    break;
                case SnowPhase.Ball:
                    if (!input.grab) armR = Quaternion.Slerp(armR, ArmAlong(false, CarryArm), 0.85f * Smooth(Mathf.Clamp01(t / 0.16f)));
                    break;
                case SnowPhase.Aiming:
                {
                    // Drawn back, side on, the left arm out along the throw: held so until it is let go of.
                    float back = Smooth(Mathf.Clamp01(t / SnowRules.AimSeconds)), sway = Mathf.Sin(t * 5f) * 0.03f;
                    armR = Quaternion.Slerp(armR, ArmAlong(false, DrawnArm + Vector3.up * sway), back);
                    armL = Quaternion.Slerp(armL, ArmAlong(true, new Vector3(-.3f, .22f + sway, .92f)), back);
                    chest *= Quaternion.Euler(-9f * back, 24f * back, 0f);
                    head *= Quaternion.Euler(0f, -20f * back, 0f);   // its eyes stay on it
                    break;
                }
                case SnowPhase.Throwing:
                {
                    float over = Smooth(Mathf.Clamp01((t - 0.19f) / (SnowRules.ThrowSeconds - 0.19f)));   // back to the run
                    int k = 1;
                    while (k < ThrowAt.Length - 1 && t > ThrowAt[k]) k++;
                    float part = Mathf.Clamp01((t - ThrowAt[k - 1]) / (ThrowAt[k] - ThrowAt[k - 1]));
                    armR = Quaternion.Slerp(ArmAlong(false, Vector3.Slerp(ThrowArm[k - 1], ThrowArm[k], part)), armR, over);
                    // The left arm out in front to aim, then back past the side as the shoulders come round.
                    float swing = Smooth(Mathf.Clamp01((t - 0.02f) / 0.09f)), drawn = 1f - swing;
                    armL = Quaternion.Slerp(ArmAlong(true, Vector3.Slerp(new Vector3(-.3f, .22f, .92f), new Vector3(-.8f, -.35f, -.4f), swing)), armL, over);
                    Quaternion twist = Quaternion.Euler(-9f * drawn + 20f * swing, 24f * drawn - 28f * swing, 0f);
                    chest *= Quaternion.Slerp(twist, Quaternion.identity, over);
                    head *= Quaternion.Slerp(Quaternion.Euler(-10f * swing, -20f * drawn + 22f * swing, 0f), Quaternion.identity, over);
                    break;
                }
            }
        }

        // Both hands round a ball in front of the chest, patting it by turns.
        static void KneadPose(float t, ref Quaternion armL, ref Quaternion armR, ref Quaternion chest)
        {
            float pat = Mathf.Sin(t * 34f);
            armR = ArmAlong(false, new Vector3(-.25f - .15f * pat, .12f + .14f * pat, 1f));
            armL = ArmAlong(true, new Vector3(.25f - .15f * pat, .12f - .14f * pat, 1f));
            chest *= Quaternion.Euler(8f, 0f, 3f * pat);
        }
    }
}
