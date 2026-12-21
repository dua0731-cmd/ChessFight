using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ⑤ A belfry bridge's bell, its rope and its glass screen (R1131). The rope hangs from the bell over the bridge at
    // RoyalChapelRules.RopeAlong, its grip (GrabOnly) just over a pawn's head. Whoever holds it swings it forward
    // (BellSwing); as it passes RingAngle the bell rings - a wave runs along the bridge from the rope at WaveSpeed, and
    // whoever stands on the floor where it passes (a jump or a dive lets it by; a ringer hangs in the air) is knocked
    // back - and the wave breaks the glass when it reaches it (GlassAlong). At the swing's end whoever holds the rope is
    // thrown on through where the glass was. The rope swings back and hangs still until the glass is whole again (GlassOpen
    // after it broke). Set off by someone: the authority judges and sends the bell's phase and the time since (2 bytes);
    // every PC swings the rope and shows the glass from those.
    //   This object: the bell's pivot (section frame), turned to the bridge's heading (+z on along it). The rope: a
    //   kinematic body under it hanging down, swung about +x.
    public sealed class ChapelBell : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        [SerializeField] int bridge;
        [SerializeField] Rigidbody rope;
        [SerializeField] Collider[] glass = new Collider[0];
        [SerializeField] Renderer[] glassPictures = new Renderer[0];
        [SerializeField] Transform wave;            // the wave's picture, at its front while it runs

        int phase;
        float phaseAt;
        double waveAt = double.NaN;                 // the front where the last step left it (s), or NaN
        readonly List<ICharacterDriver> found = new List<ICharacterDriver>();
        readonly List<ICharacterDriver> holders = new List<ICharacterDriver>();
        readonly HashSet<ICharacterDriver> struck = new HashSet<ICharacterDriver>();

        public int Bridge => bridge;
        public Rigidbody Rope => rope;
        public Transform WavePicture => wave;
        public int Phase => phase;
        public float Since => phase == RC.BellIdle ? 0f : Time.time - phaseAt;
        public bool GlassOpen => RC.GlassBroken(phase, Since);
        public RC.Cue Cue => RC.BellCue(phase);
        public RC.Cue GlassCue => RC.GlassCue(phase, Since);
        // Rings, ringers thrown on and pawns the wave knocked back since the round began (on this PC).
        public int Rings { get; private set; }
        public int Ringers { get; private set; }
        public int Struck { get; private set; }

        Transform Frame => transform.parent != null ? transform.parent : transform;

        public void Configure(int bridgeIndex, Rigidbody ropeBody, Collider[] glassSolids, Renderer[] glassLooks, Transform wavePicture)
        {
            bridge = bridgeIndex;
            rope = ropeBody;
            glass = glassSolids;
            glassPictures = glassLooks;
            wave = wavePicture;
        }

        void Awake() => Place(Time.time, true);

        public void OnSection(PawnRushSection section)
        {
            Enter(RC.BellIdle, Time.time);
            Rings = Ringers = Struck = 0;
            Place(Time.time, true);
        }

        // The checks' way to ring it without a pawn.
        public void SetOff()
        {
            if (phase == RC.BellIdle) Begin(Time.time);
        }

        void Enter(int newPhase, float at)
        {
            phase = newPhase;
            phaseAt = at;
        }

        void Begin(float now)
        {
            Enter(RC.BellSwing, now);
            Rings++;
            struck.Clear();
            waveAt = double.NaN;
        }

        void FixedUpdate()
        {
            float now = Time.time;
            if (ObstacleClock.Authority) Step(now);
            Place(now + Time.fixedDeltaTime, false);
        }

        // Who holds the rope now.
        List<ICharacterDriver> Holders()
        {
            holders.Clear();
            if (rope == null) return holders;
            RC.RopeFootAt(RC.RopeAngle(phase, Since), out double ds, out double h);
            var foot = transform.TransformPoint(new Vector3(0f, (float)(h - RC.BellPivotOver), (float)ds));
            foreach (var who in ChapelReach.In(foot + Vector3.up * .3f, new Vector3(1.6f, 1.8f, 1.6f), transform.rotation, found))
                if (ChapelReach.Holds(who, rope.transform)) holders.Add(who);
            return holders;
        }

        void Step(float now)
        {
            if (phase == RC.BellIdle)
            {
                if (Holders().Count > 0) Begin(now);
                return;
            }
            float since = now - phaseAt;
            if (phase == RC.BellSwing) Wave(since);
            else if (phase == RC.BellBack) Wave(RC.SwingOutSeconds + since);
            double length = RC.BellPhaseSeconds(phase);
            if (since < length) return;
            if (phase == RC.BellSwing) Throw();
            int next = RC.BellNext(phase);
            Enter(next, next == RC.BellIdle ? now : phaseAt + (float)length);
        }

        // At the swing's end: whoever holds the rope is thrown on along the bridge.
        void Throw()
        {
            Vector3 v = transform.forward * (float)RC.FlingForward + Vector3.up * (float)RC.FlingUp;
            foreach (var who in Holders())
            {
                ChapelReach.Launch(who, v);
                Ringers++;
            }
        }

        // The wave from the last step's front to this one's: whoever stands on the floor it passes is knocked back.
        void Wave(double cycle)
        {
            double front = RC.WaveFront(bridge, RC.BellSwing, cycle);   // `cycle`: seconds since the swing began
            if (double.IsNaN(front))
            {
                if (cycle > RC.RingSince) waveAt = double.NaN;
                return;
            }
            double from = double.IsNaN(waveAt) ? RC.RopeAlong : waveAt;
            waveAt = front;
            if (front <= from) return;
            var frame = Frame;
            RC.BridgePoint(bridge, (from + front) / 2, 0, out double x, out double y, out double z);
            var mid = frame.TransformPoint(new Vector3((float)x, (float)y + 1f, (float)z));
            var turn = frame.rotation * Quaternion.Euler(0f, (float)RC.BridgeYaw(bridge), 0f);
            var half = new Vector3((float)(RC.BridgeHalf + RC.RailThick + RC.LedgeWide) + .2f, 1.4f, (float)(front - from) / 2 + .2f);
            Vector3 back = turn * Vector3.back * (float)RC.WaveBack + Vector3.up * (float)RC.WaveUp;
            Holders();
            foreach (var who in ChapelReach.In(mid, half, turn, found))
            {
                if (struck.Contains(who) || holders.Contains(who) || ChapelReach.Down(who) || ChapelReach.Diving(who)) continue;
                var at = frame.InverseTransformPoint(ChapelReach.Hips(who));
                RC.BridgeFrame(bridge, at.x, at.y, at.z, out double s, out _, out double h);
                if (s < from - .2 || s > front + .2 || h > RC.PawnHips + RC.WaveTall - .25) continue;
                struck.Add(who);
                ChapelReach.Hit(who, this, back, (float)RC.WaveDown);
                Struck++;
            }
        }

        // The rope where the phase puts it at `at`; the glass whole or not; the wave's picture at its front.
        void Place(float at, bool atOnce)
        {
            float since = phase == RC.BellIdle ? 0f : at - phaseAt;
            since = Mathf.Min(since, (float)RC.BellPhaseSeconds(phase));
            float angle = (float)RC.RopeAngle(phase, since);
            bool open = RC.GlassBroken(phase, since);
            foreach (var c in glass)
                if (c != null && c.enabled == open) c.enabled = !open;
            foreach (var r in glassPictures)
                if (r != null && r.enabled == open) r.enabled = !open;
            if (wave != null)
            {
                double front = RC.WaveFront(bridge, phase, since);
                bool shown = !double.IsNaN(front);
                if (wave.gameObject.activeSelf != shown) wave.gameObject.SetActive(shown);
                if (shown)
                {
                    RC.BridgePoint(bridge, front, 0, out double x, out double y, out double z);
                    wave.position = Frame.TransformPoint(new Vector3((float)x, (float)(y + RC.WaveTall / 2), (float)z));
                }
            }
            if (rope == null) return;
            var turn = transform.rotation * Quaternion.Euler(-angle, 0f, 0f);
            if (!atOnce && Application.isPlaying && rope.isKinematic) rope.MoveRotation(turn);
            else rope.transform.rotation = turn;
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => 2;

        public void WriteNet(ref NetBlock block)
        {
            block.U8(RC.Code0(phase, 0));
            block.U8(RC.SinceCode(Since));
        }

        const float NetSlack = .15f;

        public void ReadNet(ref NetBlock block)
        {
            int p = RC.CodePhase(block.ReadU8()), since = block.ReadU8();
            float at = Time.time - (float)RC.CodeSince(since);
            if (p != phase) Enter(p, p == RC.BellIdle ? Time.time : at);
            else if (p != RC.BellIdle && since < 255 && Mathf.Abs(phaseAt - at) > NetSlack) phaseAt = at;
        }
    }
}
