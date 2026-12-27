using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The royal vault's great scales (R928, spec v6 §5, V22): four round pans in a 2 x 2 over the chasm between the terrace
    // and the mint landing, hung from one yoke. The yoke has two angles, both -1..1: roll (east down when positive) and pitch
    // (north down when positive); pan (column, row) stands at RoyalVaultRules.ScalePanTop(column, row, roll, pitch), so a pan
    // sinks when its side is the heavier one and the pans of its row and its column rise against it, the diagonal one the
    // most. Each angle eases (RoyalVaultRules.ScaleStep, a damped spring) to a target made of the riders on the two sides
    // (one each) and a slow sway on the obstacle clock (ScaleRollTarget, ScalePitchTarget), so a pawn alone still meets
    // moving pans and a crowd can sink a pan under the others' feet.
    //
    // StateDrivenMover: the pans move by the weight standing on them, which is not a function of the shared clock. The
    // authority (offline, or the host: ObstacleClock.Authority) counts the riders and steps the two angles; online the host
    // sends them in the course state (ISectionNetPart, four bytes: roll and pitch, 16 bits each over -1..1) and the other PCs
    // ease their pans to them. Before the host is heard a PC runs the sway alone (no riders). No hit: the scales only carry.
    //
    // Riders: characters standing (ImportedObstacleActor.Grounded) with their feet over a pan's round deck. A pawn on a wall
    // or a network puppet is kinematic and weighs nothing here, as on the garden's lotus pads (TiltingPad).
    //
    // Configure on an inactive object, before Awake. The pans are VaultScalePan children (each with its own kinematic body
    // and deck); `yoke` (may be null) is a picture that tilts with the pans - it is given the plane through the four pans'
    // hangers, in its parent's frame taken as the section's (x east, z the way on).
    public sealed class VaultScales : MonoBehaviour, ISectionNetPart
    {
        // The pans' order everywhere here: south-west, south-east, north-west, north-east.
        public const int SouthWest = 0, SouthEast = 1, NorthWest = 2, NorthEast = 3, Pans = 4;
        // A rider's feet are at most this far over the deck and this far under it (m), and a PC that is not the host closes
        // this share of its distance to the host's angles each second (1/s).
        const float RiderOver = .6f, RiderUnder = .3f, RiderBox = 1f, RemoteEase = 12f;
        // R1194: an angle that touched its stop is told at the stop for this long (s): the touch is over in 0.04 s, the news goes
        // every 0.033 s and may be lost once, and the clunk is heard from it (StopRoll). A pan is at most 1.5 cm off by it.
        const float StopTold = .08f;

        [SerializeField] VaultScalePan[] pans = new VaultScalePan[Pans];
        [SerializeField] Transform yoke;

        static readonly Collider[] found = new Collider[256];
        readonly HashSet<ImportedObstacleActor> seen = new HashSet<ImportedObstacleActor>();
        readonly int[] riders = new int[Pans];
        int[] held;
        Quaternion yokeRest = Quaternion.identity;
        float roll, rollSpeed, pitch, pitchSpeed, remoteRoll, remotePitch;
        float rollStop, pitchStop, rollStopAt = -9f, pitchStopAt = -9f;
        bool heard;
        double stepKey = double.NaN;

        // The two angles now (-1..1) and their speeds (1/s).
        public float Roll => roll;
        public float Pitch => pitch;
        public float RollSpeed => rollSpeed;
        public float PitchSpeed => pitchSpeed;
        // The angles as the PC that judges has them (R1194: this PC's own ease up to a stop and often turn back before it).
        public float StopRoll => ObstacleClock.Authority || !heard ? roll : remoteRoll;
        public float StopPitch => ObstacleClock.Authority || !heard ? pitch : remotePitch;

        public static int Index(int column, int row) => (row > 0 ? 2 : 0) + (column > 0 ? 1 : 0);
        public VaultScalePan Pan(int column, int row) => pans[Index(column, row)];
        // The riders the scales counted on a pan the last physics step (on the PC that judges; 0 elsewhere).
        public int Riders(int column, int row) => riders[Index(column, row)];

        public void Configure(VaultScalePan southWest, VaultScalePan southEast, VaultScalePan northWest, VaultScalePan northEast,
                              Transform yoke = null)
        {
            pans = new[] { southWest, southEast, northWest, northEast };
            for (int i = 0; i < Pans; i++)
                if (pans[i] != null) pans[i].Configure(this, (i & 1) != 0 ? RoyalVaultRules.ScaleEast : RoyalVaultRules.ScaleWest,
                                                       i >= 2 ? RoyalVaultRules.ScaleNorth : RoyalVaultRules.ScaleSouth);
            this.yoke = yoke;
        }

        // For the checks: these riders (south-west, south-east, north-west, north-east) stand in for the counted ones until
        // Release.
        public void Hold(int southWest, int southEast, int northWest, int northEast) =>
            held = new[] { southWest, southEast, northWest, northEast };

        public void Release() => held = null;

        void Awake()
        {
            if (yoke != null) yokeRest = yoke.localRotation;
        }

        void FixedUpdate()
        {
            Step();
            for (int i = 0; i < Pans; i++)
                if (pans[i] != null) pans[i].Move();
        }

        void LateUpdate()
        {
            if (yoke == null) return;
            // From the pans as they are drawn (their bodies interpolate between physics steps), so the picture never runs
            // ahead of them: the angles back out of the four heights.
            float arm = RoyalVaultRules.ScaleArm * 4f;
            float sw = Drawn(SouthWest), se = Drawn(SouthEast), nw = Drawn(NorthWest), ne = Drawn(NorthEast);
            float r = (sw + nw - se - ne) / arm, p = (sw + se - nw - ne) / arm;
            float spanX = RoyalVaultRules.ScalePanCentreX(RoyalVaultRules.ScaleEast) - RoyalVaultRules.ScalePanCentreX(RoyalVaultRules.ScaleWest);
            float spanZ = RoyalVaultRules.ScalePanCentreZ(RoyalVaultRules.ScaleNorth) - RoyalVaultRules.ScalePanCentreZ(RoyalVaultRules.ScaleSouth);
            // The plane y = -(2 arm r / spanX) x - (2 arm p / spanZ) z passes through the four hangers.
            var normal = new Vector3(2f * RoyalVaultRules.ScaleArm * r / Mathf.Max(.01f, spanX), 1f,
                                     2f * RoyalVaultRules.ScaleArm * p / Mathf.Max(.01f, spanZ));
            yoke.localRotation = Quaternion.FromToRotation(Vector3.up, normal.normalized) * yokeRest;
        }

        float Drawn(int i)
        {
            var pan = pans[i];
            return pan != null ? Vector3.Dot(pan.transform.position - pan.Level, pan.transform.up) : 0f;
        }

        // Works out where this physics step takes the pans, once a step, for whoever asks first: this FixedUpdate, or a
        // rider whose own FixedUpdate ran earlier (the ragdoll's does) and asks its pan how it moves (Obstacle.Step does the
        // same for the clock's obstacles).
        internal void Step()
        {
            double key = Time.fixedTimeAsDouble;
            if (key == stepKey) return;
            stepKey = key;
            float dt = Time.fixedDeltaTime;
            double now = ObstacleClock.Now;
            bool judge = ObstacleClock.Authority;
            if (judge || !heard)
            {
                Count(judge);
                int west = riders[SouthWest] + riders[NorthWest], east = riders[SouthEast] + riders[NorthEast];
                int south = riders[SouthWest] + riders[SouthEast], north = riders[NorthWest] + riders[NorthEast];
                RoyalVaultRules.ScaleStep(ref roll, ref rollSpeed, RoyalVaultRules.ScaleRollTarget(east, west, now), dt);
                RoyalVaultRules.ScaleStep(ref pitch, ref pitchSpeed, RoyalVaultRules.ScalePitchTarget(north, south, now), dt);
                if (Mathf.Abs(roll) >= .999f) { rollStop = Mathf.Sign(roll); rollStopAt = Time.time; }
                if (Mathf.Abs(pitch) >= .999f) { pitchStop = Mathf.Sign(pitch); pitchStopAt = Time.time; }
            }
            else
            {
                // Not the host: towards the host's angles, without a spring of its own (it would ring against the host's).
                for (int i = 0; i < Pans; i++) riders[i] = 0;
                float share = 1f - Mathf.Exp(-RemoteEase * dt);
                float r = Mathf.Lerp(roll, remoteRoll, share), p = Mathf.Lerp(pitch, remotePitch, share);
                rollSpeed = (r - roll) / dt;
                pitchSpeed = (p - pitch) / dt;
                roll = r;
                pitch = p;
            }
            for (int i = 0; i < Pans; i++)
            {
                var pan = pans[i];
                if (pan == null) continue;
                pan.Set(RoyalVaultRules.ScalePanTop(pan.Column, pan.Row, roll, pitch) - RoyalVaultRules.ScalePanTop(pan.Column, pan.Row, 0f, 0f), dt);
            }
        }

        // Who stands on each pan: feet over its round deck, standing. Only the PC that judges counts; the others carry no
        // weight of their own.
        void Count(bool judge)
        {
            for (int i = 0; i < Pans; i++) riders[i] = 0;
            if (held != null)
            {
                for (int i = 0; i < Pans; i++) riders[i] = Mathf.Max(0, held[i]);
                return;
            }
            if (!judge) return;
            float radius = RoyalVaultRules.ScalePanDiameter * .5f;
            for (int i = 0; i < Pans; i++)
            {
                var pan = pans[i];
                if (pan == null) continue;
                Vector3 top = pan.Top, up = pan.transform.up;
                int n = Physics.OverlapBoxNonAlloc(top + up * (RiderBox * .5f), new Vector3(radius, RiderBox * .5f, radius), found,
                                                   pan.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                seen.Clear();
                for (int k = 0; k < n; k++)
                {
                    var actor = ImportedObstacleActor.Find(found[k]);
                    if (actor == null || !actor.CanReceiveObstacle || !seen.Add(actor)) continue;
                    var feet = actor.Position - top;
                    float over = Vector3.Dot(feet, up);
                    if (over > RiderOver || over < -RiderUnder || (feet - up * over).sqrMagnitude > radius * radius) continue;
                    if (actor.Grounded) riders[i]++;
                }
            }
        }

        // ------------------------------------------------------------------ online (ISectionNetPart)

        public int NetBytes => 4;

        public void WriteNet(ref NetBlock block)
        {
            block.Unit16((Time.time - rollStopAt < StopTold ? rollStop : roll) + 1f, 2f);
            block.Unit16((Time.time - pitchStopAt < StopTold ? pitchStop : pitch) + 1f, 2f);
        }

        // Not the host: the host's angles; Step eases to them.
        public void ReadNet(ref NetBlock block)
        {
            remoteRoll = Mathf.Clamp(block.ReadUnit16(2f) - 1f, -1f, 1f);
            remotePitch = Mathf.Clamp(block.ReadUnit16(2f) - 1f, -1f, 1f);
            heard = true;
        }
    }
}
