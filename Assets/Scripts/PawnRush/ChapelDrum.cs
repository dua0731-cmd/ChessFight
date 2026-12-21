using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ① One of the Royal Chapel's confessional drums (R1131; the spec's revolving confessionals): a round booth standing in
    // the screen, split by a grid wall into two compartments, one open to the loft and one to the porch. Whoever kneels on
    // the cushion at the back of the loft's compartment sets it off (RoyalChapelRules.DrumWarn): its lamp blinks
    // DrumWarnSeconds - the others in there may still jump out, or shove the kneeler off - then the rotor (floor, grid
    // wall, shell) turns half round, riding everyone on its floor (IMovingSurface), and whoever is now in the porch's
    // compartment is hopped out onto the porch (a launch, no knockdown). The drum then rests with its other compartment
    // open to the loft. Set off by someone, not by the clock: the authority judges and sends the drum's phase, facing and
    // the time since (2 bytes, ISectionNetPart); every PC turns the rotor from those.
    //   This object: the drum's middle on the loft's floor, facing the way on (+z). The rotor: a kinematic body under it.
    public sealed class ChapelDrum : MonoBehaviour, ISectionPart, ISectionNetPart, IMovingSurface
    {
        [SerializeField] Rigidbody rotor;
        [SerializeField] CameraSeeThroughToggle seeThrough;

        int facing, phase;
        float phaseAt;                      // Time.time the phase began
        float shown;                        // the rotor's turn now, degrees
        float rate;                         // degrees a second over the coming step
        Quaternion delta = Quaternion.identity;
        readonly List<ICharacterDriver> found = new List<ICharacterDriver>();

        public int Phase => phase;
        public int Facing => facing;
        public float Since => phase == RC.DrumIdle ? 0f : Time.time - phaseAt;
        public float Angle => shown;
        public RC.Cue Cue => RC.DrumCue(phase);
        // Half turns since the round began, and pawns hopped out (on this PC).
        public int Turns { get; private set; }
        public int Ejected { get; private set; }

        public void Configure(Rigidbody rotorBody, CameraSeeThroughToggle toggle)
        {
            rotor = rotorBody;
            seeThrough = toggle;
        }

        public void OnSection(PawnRushSection section)
        {
            facing = 0;
            Enter(RC.DrumIdle, Time.time);
            Turns = Ejected = 0;
            Place(Time.time, true);
        }

        void Awake() => Place(Time.time, true);

        // The checks' way to set it off without a pawn.
        public void SetOff()
        {
            if (phase == RC.DrumIdle) Enter(RC.DrumWarn, Time.time);
        }

        void Enter(int newPhase, float at)
        {
            phase = newPhase;
            phaseAt = at;
        }

        // The cushion (the back of the loft's compartment, against the grid wall) and the porch's compartment, in this
        // drum's frame.
        static readonly Vector3 CushionMid = new Vector3(0f, .65f, -(float)(RC.DrumGridThick / 2 + RC.CushionDeep / 2)),
            CushionHalf = new Vector3((float)RC.CushionHalf, .55f, (float)RC.CushionDeep / 2),
            PorchSideMid = new Vector3(0f, 1.1f, (float)RC.DrumRadius / 2), PorchSideHalf = new Vector3((float)RC.DrumRadius, 1f, (float)RC.DrumRadius / 2);

        void FixedUpdate()
        {
            float now = Time.time;
            if (ObstacleClock.Authority) Step(now);
            Place(now + Time.fixedDeltaTime, false);
        }

        // The authority's step: someone on the cushion sets it off; each timed phase runs to its end.
        void Step(float now)
        {
            if (phase == RC.DrumIdle)
            {
                foreach (var who in ChapelReach.In(transform.TransformPoint(CushionMid), CushionHalf, transform.rotation, found))
                    if (!ChapelReach.Down(who))
                    {
                        Enter(RC.DrumWarn, now);
                        break;
                    }
                return;
            }
            double length = RC.DrumPhaseSeconds(phase);
            if (now - phaseAt < length) return;
            if (phase == RC.DrumTurning)
            {
                facing ^= 1;
                Turns++;
                Eject();
            }
            int next = RC.DrumNext(phase);
            Enter(next, next == RC.DrumIdle ? now : phaseAt + (float)length);
        }

        // Whoever is in the compartment now open to the porch hops out onto it.
        void Eject()
        {
            Vector3 middle = transform.position, push = transform.forward * (float)RC.DrumEjectForward + Vector3.up * (float)RC.DrumEjectUp;
            float r = (float)RC.DrumRadius;
            foreach (var who in ChapelReach.In(transform.TransformPoint(PorchSideMid), PorchSideHalf, transform.rotation, found))
            {
                var flat = ChapelReach.Hips(who) - middle;
                flat.y = 0f;
                if (flat.sqrMagnitude > r * r) continue;
                ChapelReach.Launch(who, push);
                Ejected++;
            }
        }

        // The rotor where the phase puts it at `at`; the step's turn and rate for whoever rides it.
        void Place(float at, bool atOnce)
        {
            float since = phase == RC.DrumIdle ? 0f : at - phaseAt;
            float angle = (float)RC.DrumAngle(facing, phase, Mathf.Min(since, (float)RC.DrumPhaseSeconds(phase)));
            float step = atOnce ? 0f : Mathf.DeltaAngle(shown, angle);
            shown = angle;
            rate = atOnce ? 0f : step / Mathf.Max(1e-4f, Time.fixedDeltaTime);
            delta = Quaternion.AngleAxis(step, transform.up);
            if (seeThrough != null) seeThrough.Set(phase == RC.DrumTurning || phase == RC.DrumWarn);
            if (rotor == null) return;
            var turn = transform.rotation * Quaternion.Euler(0f, angle, 0f);
            if (!atOnce && Application.isPlaying && rotor.isKinematic) rotor.MoveRotation(turn);
            else rotor.transform.rotation = turn;
        }

        public Vector3 PointVelocity(Vector3 worldPoint) => Vector3.Cross(transform.up * (rate * Mathf.Deg2Rad), worldPoint - transform.position);

        public Quaternion DeltaRotation => delta;

        // ------------------------------------------------------------------ online

        public int NetBytes => 2;

        public void WriteNet(ref NetBlock block)
        {
            block.U8(RC.Code0(phase, facing));
            block.U8(RC.SinceCode(Since));
        }

        // Not the host: the host's phase and facing from about when it began there (within NetSlack of this PC's own
        // time it keeps its own, so it does not jitter).
        const float NetSlack = .15f;

        public void ReadNet(ref NetBlock block)
        {
            int code = block.ReadU8(), since = block.ReadU8();
            int p = RC.CodePhase(code), f = RC.CodeFlag(code);
            float at = Time.time - (float)RC.CodeSince(since);
            if (p != phase || f != facing)
            {
                facing = f;
                Enter(p, p == RC.DrumIdle ? Time.time : at);
            }
            else if (p != RC.DrumIdle && since < 255 && Mathf.Abs(phaseAt - at) > NetSlack) phaseAt = at;
        }
    }

    // A set of moving pictures and solids the follow camera looks through while their device moves (CameraSeeThrough,
    // switched on and off together).
    public sealed class CameraSeeThroughToggle : MonoBehaviour
    {
        [SerializeField] ChessFight.Game.CameraSeeThrough[] parts = new ChessFight.Game.CameraSeeThrough[0];
        bool on;

        public void Configure(ChessFight.Game.CameraSeeThrough[] seeThrough)
        {
            parts = seeThrough;
            on = true;
            Set(false);
        }

        public void Set(bool value)
        {
            if (on == value) return;
            on = value;
            foreach (var p in parts)
                if (p != null) p.enabled = value;
        }
    }
}
