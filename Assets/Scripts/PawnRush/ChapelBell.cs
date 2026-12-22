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
    //   v2 (12-22): bridge 2 hangs three bells side by side over its glass, and the round's seed makes one of them the true
    //   bell (RoyalChapelRules.TrueBell): only it rings - its wave, its glass, its ringer thrown through. A cracked one swings
    //   just the same, rings nothing and at the swing's end throws whoever holds its rope back along the bridge, down
    //   FalseDown. Whether a bell has been swung this round goes with its phase (the flag bit): its lamp then stays green
    //   (true) or red (cracked) - every PC knows the seed, so every PC tells the true one alike.
    //   Bridge 1 hangs two bells over its glass, both true (12-22, "다리 1 먼저 손봐"): the glass is broken while either
    //   one's ring has it broken - each bell knows its mates and every true one sets the glass alike.
    //   This object: the bell's pivot (section frame), turned to the bridge's heading (+z on along it). The rope: a
    //   kinematic body under it hanging down, swung about +x.
    public sealed class ChapelBell : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        [SerializeField] int bell;                  // RoyalChapelRules' bell number (its bridge and rope)
        [SerializeField] Rigidbody rope;
        [SerializeField] Collider[] glass = new Collider[0];
        [SerializeField] Renderer[] glassPictures = new Renderer[0];
        [SerializeField] Transform wave;            // the wave's picture, at its front while it runs
        [SerializeField] ChapelBell[] mates = new ChapelBell[0];   // the other bells over the same glass

        int phase, seed = 1;
        float phaseAt;
        bool tried;
        double waveAt = double.NaN;                 // the front where the last step left it (s), or NaN
        readonly List<ICharacterDriver> found = new List<ICharacterDriver>();
        readonly List<ICharacterDriver> holders = new List<ICharacterDriver>();
        readonly HashSet<ICharacterDriver> struck = new HashSet<ICharacterDriver>();

        public int BellIndex => bell;
        public int Bridge => RC.BellBridge[bell];
        public bool IsTrue => RC.TrueBell(seed, bell);
        public bool Tried => tried;
        public Rigidbody Rope => rope;
        public Transform WavePicture => wave;
        public int Phase => phase;
        public float Since => phase == RC.BellIdle ? 0f : Time.time - phaseAt;
        public bool GlassOpen => IsTrue && RC.GlassBroken(phase, Since);
        // The bridge's glass: broken by this bell's ring or a mate's.
        public bool BridgeGlassOpen => BrokenAt(Time.time) || MateBroken(Time.time);
        public RC.Cue Cue => RC.RopeCue(bell, phase, tried, IsTrue);
        public RC.Cue GlassCue => IsTrue ? RC.GlassCue(phase, Since) : RC.Cue.Stop;
        // Swings, ringers thrown on (the true bell) or back (a cracked one) and pawns the wave knocked back since the round
        // began (on this PC).
        public int Rings { get; private set; }
        public int Ringers { get; private set; }
        public int Kicked { get; private set; }
        public int Struck { get; private set; }

        Transform Frame => transform.parent != null ? transform.parent : transform;

        public void Configure(int bellIndex, Rigidbody ropeBody, Collider[] glassSolids, Renderer[] glassLooks, Transform wavePicture, ChapelBell[] glassMates = null)
        {
            bell = bellIndex;
            rope = ropeBody;
            glass = glassSolids;
            glassPictures = glassLooks;
            wave = wavePicture;
            mates = glassMates ?? new ChapelBell[0];
        }

        // Whether this bell's ring has the glass broken at `at` (a cracked bell's never does).
        bool BrokenAt(float at)
        {
            if (phase == RC.BellIdle || !IsTrue) return false;
            return RC.GlassBroken(phase, Mathf.Min(at - phaseAt, (float)RC.BellPhaseSeconds(phase)));
        }

        bool MateBroken(float at)
        {
            foreach (var m in mates)
                if (m != null && m.BrokenAt(at)) return true;
            return false;
        }

        void Awake() => Place(Time.time, true);

        public void OnSection(PawnRushSection section)
        {
            seed = section.Seed;
            tried = false;
            Enter(RC.BellIdle, Time.time);
            Rings = Ringers = Kicked = Struck = 0;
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
            tried = true;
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
            if (IsTrue && phase == RC.BellSwing) Wave(since);
            else if (IsTrue && phase == RC.BellBack) Wave(RC.SwingOutSeconds + since);
            double length = RC.BellPhaseSeconds(phase);
            if (since < length) return;
            if (phase == RC.BellSwing) Throw();
            int next = RC.BellNext(phase);
            Enter(next, next == RC.BellIdle ? now : phaseAt + (float)length);
        }

        // At the swing's end: whoever holds the true bell's rope is thrown on along the bridge, a cracked one's back.
        void Throw()
        {
            if (!IsTrue)
            {
                Vector3 back = -transform.forward * (float)RC.FalseBack + Vector3.up * (float)RC.FalseUp;
                foreach (var who in Holders())
                {
                    ChapelReach.Hit(who, this, back, (float)RC.FalseDown);
                    Kicked++;
                }
                return;
            }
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
            int bridge = Bridge;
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
            // Only a true bell's swing touches the glass and shows the wave (a cracked one's never does); the glass is broken
            // while this ring or a mate's has it broken.
            bool isTrue = IsTrue, open = isTrue && (RC.GlassBroken(phase, since) || MateBroken(at));
            if (isTrue)
            {
                foreach (var c in glass)
                    if (c != null && c.enabled == open) c.enabled = !open;
                foreach (var r in glassPictures)
                    if (r != null && r.enabled == open) r.enabled = !open;
            }
            if (wave != null)
            {
                int bridge = Bridge;
                double front = isTrue ? RC.WaveFront(bridge, phase, since) : double.NaN;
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
            block.U8(RC.Code0(phase, tried ? 1 : 0));
            block.U8(RC.SinceCode(Since));
        }

        const float NetSlack = .15f;

        public void ReadNet(ref NetBlock block)
        {
            int code0 = block.ReadU8(), p = RC.CodePhase(code0), since = block.ReadU8();
            tried = RC.CodeFlag(code0) == 1;
            float at = Time.time - (float)RC.CodeSince(since);
            if (p != phase) Enter(p, p == RC.BellIdle ? Time.time : at);
            else if (p != RC.BellIdle && since < 255 && Mathf.Abs(phaseAt - at) > NetSlack) phaseAt = at;
        }
    }
}
