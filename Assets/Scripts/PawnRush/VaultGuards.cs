using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The royal vault's guards (R958, RoyalVaultRules.Guards): six pawn-shaped guards on ledges up the coin field's side walls,
    // three a side, each watching its own lane's half of two rows. A guard sees a pawn in its band, turns to it, holds a red laser
    // on its chest, locks the laser and shoots down the locked line (RoyalVaultRules.GuardStep).
    //
    // StateDrivenMover: the guards turn to and shoot at the pawns they see, which is no function of the shared clock. The
    // authority (offline, or the host: ObstacleClock.Authority) gathers the pawns over the coin field each physics step, steps
    // the six guards and judges the hits - the shot's capsule, GuardShotRadius round the stretch of its line it flew this step,
    // against the bodies; a body is hit once a shot: AddObstacleHit, GuardPush along the shot across the floor, GuardLift up,
    // GuardKnockdown s down. Online the host sends the guards' states in the course state (ISectionNetPart, GuardNetBytes a
    // guard) and the other PCs draw them; before the host is heard they sweep their bands on the clock (GuardGaze).
    //
    // A pawn's number for the guards stays the same while it is known here. A pawn that jumps more than GuardJump metres in a
    // physics step (back at a checkpoint), or is first met inside a band, is out of the guards' sight GuardGraceSeconds (CP1 is
    // on the rest pair, inside the middle guards' bands). A shot ends at the first solid it meets that is not a pawn (a stack's
    // top, a gem, the pit's wall), or GuardShotReach on.
    //
    // The look (every PC): each guard's `aim` transform - its upper body and gun, placed at the Rules' shoulder
    // (GuardPivotX/Y/Z), +z out along the barrel - turns toward its gun's point at GuardTurnSpeed: the sweep while it watches,
    // the pawn while it tracks, the locked point through the lock and GuardHoldAfterShot after the shot. A red laser from the
    // muzzle to the point while GuardLaser (thin while it follows, thicker and blinking while locked), a flash at the muzzle
    // as it fires and a tracer down the shot's line: "Cue guard n laser / flash / shot", CueRed, so the grey box keeps its
    // colour on cues. The lamp and the "!" are VaultCues the builder hangs on each guard, reading Lamp(g) and Spotting(g).
    // Nothing here has a collider.
    //
    // Configure on an inactive object, before Awake: the section frame (the vault's Content; the Rules' numbers are in it) and
    // the six aim transforms in guard order (0..2 west, 3..5 east, from the forecourt on).
    public sealed class VaultGuards : MonoBehaviour, ISectionNetPart
    {
        public const float GuardTurnSpeed = 300f, GuardHoldAfterShot = .5f, GuardJump = 3f, LaserThin = .045f, LaserThick = .08f,
                           FlashSeconds = .08f, TracerLong = .7f, TracerThick = .07f;

        [SerializeField] Transform frame;
        [SerializeField] Transform[] aims = new Transform[R.GuardCount];

        readonly R.GuardState[] states = new R.GuardState[R.GuardCount];
        readonly float[] shotEnd = new float[R.GuardCount];
        // R1194: how far the shot is drawn and heard to go: from the point as the other PCs are told it (in steps of 6 cm), on every PC.
        // A shot that just touched the rim of a stack here went on over it there, and its sparks were 2.6 m apart. The hits end at shotEnd.
        readonly float[] drawnEnd = new float[R.GuardCount];
        readonly byte[] toldBytes = new byte[R.GuardNetBytes];
        readonly double[] shotKey = new double[R.GuardCount];
        readonly int[] shots = new int[R.GuardCount], hits = new int[R.GuardCount];
        readonly HashSet<ImportedObstacleActor>[] struck = new HashSet<ImportedObstacleActor>[R.GuardCount];
        readonly double[] swept = new double[R.GuardCount];
        // R1194, on a PC that only hears the host: how long the host's gun had been turning already when the news of it came (s).
        readonly float[] behind = new float[R.GuardCount];
        LineRenderer[] lasers;
        Renderer[] flashes, tracers;
        readonly float[] flashAt = new float[R.GuardCount];
        bool heard, held, started;

        // The pawns this PC has met over the coin field (the authority's): their numbers, where they were last step, and how
        // long they are out of sight.
        sealed class Known
        {
            public int Id;
            public Vector3 Last;
            public double Grace;
        }

        readonly Dictionary<ImportedObstacleActor, Known> known = new Dictionary<ImportedObstacleActor, Known>();
        readonly List<ImportedObstacleActor> gone = new List<ImportedObstacleActor>();
        readonly HashSet<ImportedObstacleActor> seen = new HashSet<ImportedObstacleActor>();
        static readonly Collider[] found = new Collider[1024];
        static readonly RaycastHit[] rays = new RaycastHit[64];
        R.GuardPawn[] pawns = new R.GuardPawn[16];
        int nextId = 1;

        // Who was hit by which guard (the authority's; the bots and the checks listen).
        public event System.Action<int, ImportedObstacleActor> Struck;

        public Transform Frame => frame;
        public Transform Aim(int g) => aims[g];
        public R.GuardState State(int g) => states[g];
        public R.Cue Lamp(int g) => R.GuardCue(states[g]);
        public bool Spotting(int g) => R.GuardSpotting(states[g], ObstacleClock.Now);
        public bool LaserOn(int g) => R.GuardLaser(states[g], ObstacleClock.Now);
        // Shots fired and pawns hit since it woke (the authority's counts).
        public int Shots(int g) => shots[g];
        public int Hits(int g) => hits[g];
        // How far its last shot goes from the muzzle before it meets something still (m), as every PC draws it.
        public float ShotEnd(int g) => drawnEnd[g];
        // Whether a pawn is out of the guards' sight now (back at a checkpoint lately).
        public bool InGrace(ImportedObstacleActor actor) => actor != null && known.TryGetValue(actor, out var k) && k.Grace > ObstacleClock.Now;

        public void Configure(Transform sectionFrame, Transform[] aimTransforms)
        {
            frame = sectionFrame;
            aims = new Transform[R.GuardCount];
            for (int g = 0; g < R.GuardCount && aimTransforms != null && g < aimTransforms.Length; g++) aims[g] = aimTransforms[g];
            Look();
        }

        // For the checks: the guards keep these states (no stepping, no hits) until Release.
        public void Hold(int g, R.GuardState state)
        {
            held = true;
            states[g] = state;
        }

        public void Release()
        {
            held = false;
            for (int g = 0; g < R.GuardCount; g++) states[g] = R.GuardState.Idle(ObstacleClock.Now);
        }

        void Awake()
        {
            for (int g = 0; g < R.GuardCount; g++)
            {
                states[g] = R.GuardState.Idle(ObstacleClock.Now);
                struck[g] = new HashSet<ImportedObstacleActor>();
                shotKey[g] = double.NaN;
            }
            if (lasers == null) Look();
            started = true;
        }

        // ------------------------------------------------------------------ the authority's step

        bool followed;   // this PC only drew the guards till now (the host judged)

        void FixedUpdate()
        {
            if (!started || frame == null || held) return;
            double now = ObstacleClock.Now;
            if (!ObstacleClock.Authority)
            {
                followed = true;
                return;
            }
            // R1194: the first step after the host has gone. The clock leaps with it (by seconds, if the host was lost without a
            // word), and a shot let off or in the air meanwhile flew all that way in this one step: whoever stood on its line was
            // knocked down by a shot nobody saw. That stretch strikes nobody; the shot goes on from there.
            bool taken = followed;
            followed = false;
            int count = Gather(now);
            for (int g = 0; g < R.GuardCount; g++)
            {
                var before = states[g].Phase;
                R.GuardStep(g, ref states[g], now, pawns, count);
                if (states[g].Phase == R.GuardPhase.Reload && before == R.GuardPhase.Lock) Fired(g);
                if (taken) swept[g] = now;
                if (states[g].Phase == R.GuardPhase.Reload) Fly(g, now);
            }
        }

        // The pawns over the coin field this step, numbered, less those in their grace.
        int Gather(double now)
        {
            // Every pawn met before: where it is now (wherever it is - a jump is a checkpoint's return) or gone.
            gone.Clear();
            foreach (var pair in known)
            {
                var actor = pair.Key;
                if (actor == null || !actor.isActiveAndEnabled) { gone.Add(actor); continue; }
                var local = frame.InverseTransformPoint(actor.Position);
                if ((local - pair.Value.Last).sqrMagnitude > GuardJump * GuardJump) pair.Value.Grace = now + R.GuardGraceSeconds;
                pair.Value.Last = local;
            }
            foreach (var actor in gone) known.Remove(actor);

            float x0 = (float)-R.HallX1, x1 = (float)R.HallX1, y0 = (float)R.GuardSeeY0 - 1f, y1 = (float)R.GuardLedgeY + 1f;
            float z0 = (float)R.GuardBandZ0(0) - 1f, z1 = (float)R.GuardBandZ1(R.GuardsPerWall - 1) + 1f;
            var centre = frame.TransformPoint(new Vector3((x0 + x1) * .5f, (y0 + y1) * .5f, (z0 + z1) * .5f));
            var half = Vector3.Scale(new Vector3((x1 - x0) * .5f, (y1 - y0) * .5f, (z1 - z0) * .5f), YardKit.Abs(frame.lossyScale));
            int n = Physics.OverlapBoxNonAlloc(centre, half, found, frame.rotation, ~0, QueryTriggerInteraction.Ignore);
            seen.Clear();
            int count = 0;
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(found[i]);
                if (actor == null || !seen.Add(actor) || !actor.CanReceiveObstacle) continue;
                var local = frame.InverseTransformPoint(actor.Position);
                if (!known.TryGetValue(actor, out var k))
                {
                    k = new Known { Id = nextId++, Last = local };
                    // first met inside a band: it came in at a checkpoint there
                    if (R.GuardWatching(local.x, local.y, local.z) >= 0) k.Grace = now + R.GuardGraceSeconds;
                    known[actor] = k;
                }
                if (k.Grace > now) continue;
                if (count == pawns.Length) System.Array.Resize(ref pawns, pawns.Length * 2);
                pawns[count++] = new R.GuardPawn(k.Id, local.x, local.y, local.z);
            }
            return count;
        }

        // A shot leaves: where it ends, and nobody struck yet.
        void Fired(int g)
        {
            shots[g]++;
            struck[g].Clear();
            swept[g] = states[g].Since;
            shotEnd[g] = End(g, states[g]);
            drawnEnd[g] = Drawn(g);
            shotKey[g] = states[g].Since;
            flashAt[g] = Time.time;
        }

        // Where its picture ends: online where every PC has it end, else where the shot does.
        float Drawn(int g) => ObstacleClock.Shared ? End(g, Told(g)) : shotEnd[g];

        // Its state as a PC that hears the host has it.
        R.GuardState Told(int g)
        {
            double now = ObstacleClock.Now;
            var write = new NetBlock(toldBytes, 0, toldBytes.Length);
            R.GuardWrite(ref write, g, states[g], now);
            var read = new NetBlock(toldBytes, 0, toldBytes.Length);
            return R.GuardRead(ref read, g, now);
        }

        // The stretch of the shot's line it flew since the last step: whoever it passes within GuardShotRadius is hit, once.
        void Fly(int g, double now)
        {
            var s = states[g];
            double from = R.GuardShotGone(s, swept[g]), to = System.Math.Min(R.GuardShotGone(s, now), shotEnd[g]);
            swept[g] = now;
            if (to <= from) return;
            R.GuardShotLine(g, s, out double mx, out double my, out double mz, out double dx, out double dy, out double dz);
            var a = frame.TransformPoint(new Vector3((float)(mx + dx * from), (float)(my + dy * from), (float)(mz + dz * from)));
            var b = frame.TransformPoint(new Vector3((float)(mx + dx * to), (float)(my + dy * to), (float)(mz + dz * to)));
            int n = Physics.OverlapCapsuleNonAlloc(a, b, (float)R.GuardShotRadius, found, ~0, QueryTriggerInteraction.Ignore);
            R.GuardPushWay(g, s, out double px, out double pz);
            var push = frame.TransformDirection(new Vector3((float)px, 0f, (float)pz)) * (float)R.GuardPush + Vector3.up * (float)R.GuardLift;
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(found[i]);
                if (actor == null || !actor.CanReceiveObstacle || !struck[g].Add(actor)) continue;
                actor.AddObstacleHit(push, (float)R.GuardKnockdown);
                hits[g]++;
                Struck?.Invoke(g, actor);
            }
        }

        // How far the shot goes before it meets a solid that is not a pawn, GuardShotReach at most (every PC works it out for
        // its own tracer; the authority's ends the hits too).
        float End(int g, R.GuardState s)
        {
            R.GuardShotLine(g, s, out double mx, out double my, out double mz, out double dx, out double dy, out double dz);
            var from = frame.TransformPoint(new Vector3((float)mx, (float)my, (float)mz));
            var way = frame.TransformDirection(new Vector3((float)dx, (float)dy, (float)dz));
            float reach = (float)R.GuardShotReach;
            int n = Physics.RaycastNonAlloc(from, way, rays, reach, ~0, QueryTriggerInteraction.Ignore);
            float best = reach;
            for (int i = 0; i < n; i++)
            {
                var c = rays[i].collider;
                if (c == null || rays[i].distance >= best || ImportedObstacleActor.Find(c) != null) continue;
                best = rays[i].distance;
            }
            return best;
        }

        // ------------------------------------------------------------------ the look, every frame

        void Update()
        {
            if (!started || frame == null || lasers == null) return;
            double now = ObstacleClock.Now;
            for (int g = 0; g < R.GuardCount; g++)
            {
                var s = states[g];
                // a shot this PC has not drawn yet (a PC that only hears the host meets it here)
                if (s.Phase == R.GuardPhase.Reload && !(System.Math.Abs(s.Since - shotKey[g]) < .05))
                {
                    shotKey[g] = s.Since;
                    shotEnd[g] = End(g, s);
                    drawnEnd[g] = Drawn(g);
                    flashAt[g] = Time.time;
                }
                Turn(g, s, now);
                Laser(g, s, now);
                Flash(g);
                Tracer(g, s, now);
            }
        }

        // The point its gun goes for now, in the section frame.
        Vector3 GunPoint(int g, R.GuardState s, double now)
        {
            bool onAim = s.Phase == R.GuardPhase.Track || s.Phase == R.GuardPhase.Lock
                         || (s.Phase == R.GuardPhase.Reload && now - s.Since < GuardHoldAfterShot);
            if (onAim) return new Vector3((float)s.AimX, (float)s.AimY, (float)s.AimZ);
            R.GuardGaze(g, now, out double x, out double y, out double z);
            return new Vector3((float)x, (float)y, (float)z);
        }

        void Turn(int g, R.GuardState s, double now)
        {
            var aim = aims[g];
            if (aim == null) return;
            var to = frame.TransformPoint(GunPoint(g, s, now)) - aim.position;
            if (to.sqrMagnitude < 1e-4f) return;
            var want = Quaternion.LookRotation(to.normalized, Vector3.up);
            // (twice as fast until it is where the host's is: it was behind it all the way, 25 cm at the muzzle)
            float late = Mathf.Min(behind[g], Time.deltaTime);
            behind[g] -= late;
            aim.rotation = Quaternion.RotateTowards(aim.rotation, want, GuardTurnSpeed * (Time.deltaTime + late));
        }

        Vector3 Muzzle(int g) => aims[g].position + aims[g].forward * (float)R.GuardBarrel;

        void Laser(int g, R.GuardState s, double now)
        {
            var line = lasers[g];
            bool locked = s.Phase == R.GuardPhase.Lock;
            bool on = aims[g] != null && R.GuardLaser(s, now) && (!locked || R.Blink(now));
            if (line.enabled != on) line.enabled = on;
            if (!on) return;
            line.SetPosition(0, Muzzle(g));
            line.SetPosition(1, frame.TransformPoint(new Vector3((float)s.AimX, (float)s.AimY, (float)s.AimZ)));
            line.startWidth = line.endWidth = locked ? LaserThick : LaserThin;
        }

        void Flash(int g)
        {
            var flash = flashes[g];
            bool on = aims[g] != null && Time.time - flashAt[g] < FlashSeconds;
            if (flash.enabled != on) flash.enabled = on;
            if (on) flash.transform.position = Muzzle(g);
        }

        void Tracer(int g, R.GuardState s, double now)
        {
            var tracer = tracers[g];
            double gone = R.GuardShotGone(s, now);
            bool on = s.Phase == R.GuardPhase.Reload && now >= s.Since && gone < drawnEnd[g];
            if (tracer.enabled != on) tracer.enabled = on;
            if (!on) return;
            R.GuardShotLine(g, s, out double mx, out double my, out double mz, out double dx, out double dy, out double dz);
            var at = frame.TransformPoint(new Vector3((float)(mx + dx * gone), (float)(my + dy * gone), (float)(mz + dz * gone)));
            var way = frame.TransformDirection(new Vector3((float)dx, (float)dy, (float)dz));
            tracer.transform.SetPositionAndRotation(at - way * (TracerLong * .5f), Quaternion.LookRotation(way, Vector3.up));
        }

        // The laser, the flash and the tracer of each guard: cues (CueRed), no colliders, hidden until they show.
        void Look()
        {
            if (lasers != null) return;
            lasers = new LineRenderer[R.GuardCount];
            flashes = new Renderer[R.GuardCount];
            tracers = new Renderer[R.GuardCount];
            var red = RoyalVaultLook.CueRed;
            for (int g = 0; g < R.GuardCount; g++)
            {
                string name = "Cue guard " + (g + 1);
                var laser = new GameObject(name + " laser").AddComponent<LineRenderer>();
                laser.transform.SetParent(transform, false);
                laser.useWorldSpace = true;
                laser.positionCount = 2;
                laser.numCapVertices = 2;
                laser.sharedMaterial = red;
                laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                laser.receiveShadows = false;
                laser.startWidth = laser.endWidth = LaserThin;
                laser.enabled = false;
                lasers[g] = laser;
                var flash = YardKit.Box(transform, name + " flash", Vector3.zero, Vector3.one * .3f, red, Solid.None).GetComponent<Renderer>();
                flash.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                flash.enabled = false;
                flashes[g] = flash;
                var tracer = YardKit.Box(transform, name + " shot", Vector3.zero, new Vector3(TracerThick, TracerThick, TracerLong), red, Solid.None).GetComponent<Renderer>();
                tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tracer.enabled = false;
                tracers[g] = tracer;
            }
        }

        // ------------------------------------------------------------------ online (ISectionNetPart)

        public int NetBytes => R.GuardCount * R.GuardNetBytes;

        public void WriteNet(ref NetBlock block)
        {
            double now = ObstacleClock.Now;
            for (int g = 0; g < R.GuardCount; g++) R.GuardWrite(ref block, g, states[g], now);
        }

        // Not the host: the host's states (no stepping here; Update draws them).
        public void ReadNet(ref NetBlock block)
        {
            double now = ObstacleClock.Now;
            for (int g = 0; g < R.GuardCount; g++)
            {
                var s = R.GuardRead(ref block, g, now);
                // the same phase as before: keep its start (a packet's half-step rounding would make it jitter)
                if (heard && s.Phase == states[g].Phase && System.Math.Abs(s.Since - states[g].Since) < 4 * R.GuardNetTick) s.Since = states[g].Since;
                else if (heard && s.Phase != states[g].Phase) behind[g] = Mathf.Clamp((float)(now - s.Since), 0f, .25f);
                else if (heard && s.Phase == R.GuardPhase.Reload && System.Math.Abs(s.Since - states[g].Since) < R.GuardReloadSeconds)
                {
                    // R1194 (12-27): the same shot - the next is a reload and more away. A word says how long ago it was let off, so one
                    // that was held up says too late, and the next in time was taken for another shot: seen and heard twice over a
                    // bad line. The earliest is the one to go by, and what was drawn is not let off again.
                    if (s.Since > states[g].Since) s.Since = states[g].Since;
                    else if (System.Math.Abs(shotKey[g] - states[g].Since) < .05) shotKey[g] = s.Since;
                }
                states[g] = s;
            }
            heard = true;
        }
    }
}
