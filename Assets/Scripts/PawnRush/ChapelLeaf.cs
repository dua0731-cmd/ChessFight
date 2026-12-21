using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ④ One of the great book's two leaves (R1131; the spec's Bible catapult): it lies on the south page up to the gutter,
    // hinged on the gutter's south lip. Whoever steps on its clasp (its south end) sets it off (RoyalChapelRules.LeafWarn):
    // its lamp blinks, then it flips over the gutter in LeafFlipSeconds with its solid gone - everyone on it is thrown over
    // the gutter onto the north page (LaunchPad.ArcVelocity: the further from the hinge, the further on), and as it slaps
    // down whoever stands on the north page under it is knocked down (SwatDeep). It lies as a bridge LeafHoldSeconds
    // (anyone may run up it), blinks, swings back with its solid gone (whoever is on it over the gutter falls in) and rests.
    // The authority judges and sends its phase and the time since (2 bytes); every PC turns it from those.
    //   This object: the hinge's middle (section frame: x the leaf's middle, y HingeY, z GutterZ0), unturned. The leaf: a
    //   kinematic body under it lying along -z, turned about +x.
    public sealed class ChapelLeaf : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        [SerializeField] int index;
        [SerializeField] Rigidbody leaf;
        [SerializeField] Collider[] solids = new Collider[0];

        int phase;
        float phaseAt;
        readonly List<ICharacterDriver> found = new List<ICharacterDriver>();
        readonly HashSet<ICharacterDriver> flung = new HashSet<ICharacterDriver>();

        public int Index => index;
        public int Phase => phase;
        public float Since => phase == RC.LeafIdle ? 0f : Time.time - phaseAt;
        public RC.Cue Cue => RC.LeafCue(phase, Since);
        public bool Solid => RC.LeafSolid(phase);
        // Flips, pawns thrown over and pawns swatted since the round began (on this PC).
        public int Flips { get; private set; }
        public int Flung { get; private set; }
        public int Swatted { get; private set; }

        float Wide => (float)(RC.LeafX1[index] - RC.LeafX0[index]);

        public void Configure(int leafIndex, Rigidbody body, Collider[] leafSolids)
        {
            index = leafIndex;
            leaf = body;
            solids = leafSolids;
        }

        void Awake() => Place(Time.time, true);

        public void OnSection(PawnRushSection section)
        {
            Enter(RC.LeafIdle, Time.time);
            Flips = Flung = Swatted = 0;
            Place(Time.time, true);
        }

        // The checks' way to set it off without a pawn.
        public void SetOff()
        {
            if (phase == RC.LeafIdle) Enter(RC.LeafWarn, Time.time);
        }

        void Enter(int newPhase, float at)
        {
            phase = newPhase;
            phaseAt = at;
        }

        void FixedUpdate()
        {
            float now = Time.time;
            if (ObstacleClock.Authority) Step(now);
            Place(now + Time.fixedDeltaTime, false);
        }

        void Step(float now)
        {
            if (phase == RC.LeafIdle)
            {
                float top = (float)RC.LeafThick / 2, clasp = (float)RC.ClaspLong;
                var mid = new Vector3(0f, top + .6f, -(float)RC.LeafLong + clasp / 2);
                foreach (var who in ChapelReach.In(transform.TransformPoint(mid), new Vector3((float)RC.ClaspHalf, .6f, clasp / 2), transform.rotation, found))
                    if (!ChapelReach.Down(who))
                    {
                        Enter(RC.LeafWarn, now);
                        break;
                    }
                return;
            }
            double length = RC.LeafPhaseSeconds(phase);
            if (now - phaseAt < length) return;
            int next = RC.LeafNext(phase);
            Enter(next, next == RC.LeafIdle ? now : phaseAt + (float)length);
            if (next == RC.LeafFlip) Fling();
            else if (next == RC.LeafHold) Swat();
        }

        // Everyone on the leaf, over the gutter onto the north page: the further from the hinge, the further on.
        void Fling()
        {
            Flips++;
            flung.Clear();
            var frame = transform.parent != null ? transform.parent : transform;
            float top = (float)RC.LeafThick / 2, len = (float)RC.LeafLong, g = -Physics.gravity.y;
            float x0 = (float)RC.LeafX0[index] + .3f, x1 = (float)RC.LeafX1[index] - .3f;
            foreach (var who in ChapelReach.In(transform.TransformPoint(new Vector3(0f, top + 1.1f, -len / 2)), new Vector3(Wide / 2, 1.1f, len / 2), transform.rotation, found))
            {
                if (ChapelReach.Down(who)) continue;
                var hips = ChapelReach.Hips(who);
                var at = frame.InverseTransformPoint(hips);
                var to = frame.TransformPoint(new Vector3(Mathf.Clamp(at.x, x0, x1), (float)(RC.NorthPageY + RC.PawnHips), (float)RC.FlingZ(at.z)));
                ChapelReach.Launch(who, LaunchPad.ArcVelocity(hips, to, (float)RC.FlingClearance, g));
                flung.Add(who);
                Flung++;
            }
        }

        // As it slaps down: whoever stands on the north page under it is knocked down.
        void Swat()
        {
            float near = (float)(RC.GutterZ1 - RC.GutterZ0) - .3f, deep = (float)RC.SwatDeep + .3f, floor = (float)(RC.NorthPageY - RC.HingeY);
            var mid = new Vector3(0f, floor + .8f, near + deep / 2);
            Vector3 push = transform.forward * (float)RC.SwatPush + Vector3.up * (float)RC.SwatUp;
            foreach (var who in ChapelReach.In(transform.TransformPoint(mid), new Vector3(Wide / 2, .8f, deep / 2), transform.rotation, found))
            {
                if (flung.Contains(who) || ChapelReach.Down(who)) continue;
                ChapelReach.Hit(who, this, push, (float)RC.SwatDown);
                Swatted++;
            }
        }

        // The leaf where the phase puts it at `at`; its solid only while it lies still.
        void Place(float at, bool atOnce)
        {
            float since = phase == RC.LeafIdle ? 0f : at - phaseAt;
            float angle = (float)RC.LeafAngle(phase, Mathf.Min(since, (float)RC.LeafPhaseSeconds(phase)));
            bool solid = RC.LeafSolid(phase);
            foreach (var c in solids)
                if (c != null && c.enabled != solid) c.enabled = solid;
            if (leaf == null) return;
            var turn = transform.rotation * Quaternion.Euler(angle, 0f, 0f);
            if (!atOnce && Application.isPlaying && leaf.isKinematic) leaf.MoveRotation(turn);
            else leaf.transform.rotation = turn;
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
            if (p != phase) Enter(p, p == RC.LeafIdle ? Time.time : at);
            else if (p != RC.LeafIdle && since < 255 && Mathf.Abs(phaseAt - at) > NetSlack) phaseAt = at;
        }
    }
}
