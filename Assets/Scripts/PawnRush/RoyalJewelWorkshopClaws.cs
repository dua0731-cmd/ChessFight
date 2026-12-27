using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using R = ChessFight.Network.JewelClawRules;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    public static partial class RoyalJewelWorkshopTimes
    {
        // ------------------------------------------------------------------ ① the west row: the claws that pick players
        // R1123 after the user's first run (12-20: "흔들 체가 ㄴ 자로 아래구간 왼쪽구간 동시에 나와 지루함 왼쪽구간 다른 레벨 제안줘",
        // then "1번 추천대로"): the west row's sieves are gone; a causeway (CauseX0..CauseX1) runs north along raw-stone heap
        // 1 beside dust pit 2, under three claws. 12-22 the claws follow and pick players instead of stones ("뽑기는 보석 말고
        // 플레이어 추적 시스템을 넣어서 플레이어를 뽑기로 바꿔줘"): their rules, times and reach are Core/JewelClawRules.cs. So they move
        // both ways: two runways hang under the gantries along the causeway (ClawRunX), a bridge a claw runs on them, its
        // trolley along the bridge (ClawBridgeY, ClawTrolleyY: their middles).
        public const float CauseX0 = (float)R.CauseX0, CauseX1 = (float)R.CauseX1, ClawX = (float)R.HomeX, ClawDropX = (float)R.DropX;
        // 12-27: the whole crane 1 m lower, the hubs (JewelClawRules.HighY) 1.5 m on longer chains. ClawRailMade: where the models were made.
        public const float ClawRailMade = 8.5f, ClawRailY = 7.5f, ClawRunTop = 7.52f, ClawRunH = .3f, ClawBridgeY = 7.08f, ClawBridgeH = .28f, ClawTrolleyY = 6.72f;
        public const float ClawHang = 1.15f, PawnHips = .25f, ClawGrabR = (float)R.GrabR, ClawJaw = 1.3f;
        public static readonly float[] ClawZ = { (float)R.HomeZ(0), (float)R.HomeZ(1), (float)R.HomeZ(2) };
        public static readonly float[] ClawRunX = { -30.9f, -23.75f };
        public const float ClawRunZ0 = 12.6f, ClawRunZ1 = 30.4f;
    }

    // ① One claw that picks players: its bridge and trolley under the gantries, its rope, its hub and three jaws. Where the
    //    characters are simulated (ObstacleClock.Authority) it watches its stretch of the causeway, follows a pawn there,
    //    stops over it, falls, and carries whoever its jaws meet over the pit (JewelClawRules); the others get its state
    //    in the course state (ISectionNetPart, 4 bytes) and draw it. This object sits at the workshop's origin (its frame).
    // StateDrivenMover: it follows players, so it is not a function of the clock alone; the host decides and sends it.
    public sealed class RawStoneClaw : MonoBehaviour, IWorkshopPicture, ISectionPart, ISectionNetPart
    {
        [SerializeField] int index;
        [SerializeField] Transform bridge, trolley, rope, hub;
        [SerializeField] Transform[] jaws = new Transform[0];

        sealed class Follow
        {
            public int id;
            public Vector3 at, v;
            public bool fresh = true;
        }

        const float ScanEvery = .1f, FastestSeen = 5f;

        readonly List<(ICharacterDriver driver, IMachineCarry carry)> caught = new List<(ICharacterDriver, IMachineCarry)>();
        readonly List<ICharacterDriver> near = new List<ICharacterDriver>();
        readonly Dictionary<ICharacterDriver, Follow> follows = new Dictionary<ICharacterDriver, Follow>();
        readonly List<ICharacterDriver> gone = new List<ICharacterDriver>();
        readonly List<JewelClawSeen> seen = new List<JewelClawSeen>();
        JewelClawState state;
        bool live;
        float scanIn;
        int nextId;

        // the picture: what is left of a packet's correction, and the hub's swing under its trolley (radians, about x and z)
        Vector2 slip, swing, swingV, drawnAt, drawnV;
        bool drawn;

        public int Index => index;
        public JewelClawState State { get { Wake(); return state; } }
        public int Caught { get; private set; }
        public int Dropped { get; private set; }
        public int Grabs { get; private set; }
        public Transform Hub => hub;
        public Transform Trolley => trolley;
        public event Action<ICharacterDriver> Took;

        public void Configure(int claw, Transform bridgePicture, Transform trolleyPicture, Transform ropePicture, Transform hubPicture, Transform[] jawPictures)
        {
            index = claw;
            bridge = bridgePicture;
            trolley = trolleyPicture;
            rope = ropePicture;
            hub = hubPicture;
            jaws = jawPictures;
        }

        void Wake()
        {
            // Again once the clock has gone back past its phase's start (the prefab tests' F12, another clock in use): it would
            // stand in that phase until the old time came round.
            if (live && state.Since < ObstacleClock.Now + 3.0) return;
            if (live) LetGo();
            live = true;
            state = R.Start(index, ObstacleClock.Now);
        }

        public void OnSection(PawnRushSection section)
        {
            LetGo();
            follows.Clear();
            near.Clear();
            live = drawn = false;
        }

        void OnDisable() => LetGo();

        static bool Gone(object one) => one == null || one is UnityEngine.Object o && o == null;

        static Vector3 HubAt(in JewelClawState s, double t)
        {
            R.Hub(s, t, out double x, out double y, out double z);
            return new Vector3((float)x, (float)y, (float)z);
        }

        // Where whoever is caught hangs at t (the frame's): their hips under the hub.
        public Vector3 Hang(double t)
        {
            var s = State;
            R.Advance(ref s, index, t);
            return HubAt(s, t) + Vector3.down * T.ClawHang;
        }

        void FixedUpdate()
        {
            Wake();
            double now = ObstacleClock.Now;
            float dt = Time.fixedDeltaTime;
            if (!ObstacleClock.Authority)
            {
                R.Advance(ref state, index, now);
                R.Lower(ref state, dt);
                LetGo();
                return;
            }
            Look(dt);
            R.Step(ref state, index, now, dt, seen);
            if (R.Judges(ref state, now)) Grab();
            Bring(now, dt);
        }

        // Whom it may follow: the drivers near its stretch (looked for ScanEvery), where they are and how they move now.
        void Look(float dt)
        {
            var frame = transform;
            scanIn -= dt;
            if (scanIn <= 0f)
            {
                scanIn = ScanEvery;
                near.Clear();
                float z0 = T.ClawZ[index] - (float)R.SeeBefore - .5f, z1 = T.ClawZ[index] + (float)R.SeeAfter + .5f;
                near.AddRange(WorkshopReach.Drivers(frame.TransformPoint(new Vector3(T.ClawX, 1.2f, (z0 + z1) * .5f)),
                                                    new Vector3((T.CauseX1 - T.CauseX0) * .5f + .4f, 1.6f, (z1 - z0) * .5f), frame.rotation));
                gone.Clear();
                foreach (var one in follows.Keys) if (Gone(one) || !near.Contains(one)) gone.Add(one);
                foreach (var one in gone) follows.Remove(one);
            }
            seen.Clear();
            foreach (var one in near)
            {
                if (Gone(one) || one.FollowTarget == null) continue;
                Vector3 at = frame.InverseTransformPoint(one.FollowTarget.position);
                if (!follows.TryGetValue(one, out var f)) follows[one] = f = new Follow { id = ++nextId };
                if (!f.fresh)
                {
                    Vector3 v = (at - f.at) / Mathf.Max(1e-4f, dt);
                    v.y = 0f;
                    f.v = v.magnitude > FastestSeen * 3f ? Vector3.zero : Vector3.Lerp(f.v, Vector3.ClampMagnitude(v, FastestSeen), 1f - Mathf.Exp(-dt / .09f));
                }
                f.fresh = false;
                f.at = at;
                if (R.Sees(index, at.x, at.y - T.PawnHips, at.z))
                    seen.Add(new JewelClawSeen { Id = f.id, X = at.x, Z = at.z, VX = f.v.x, VZ = f.v.z });
            }
        }

        // The jaws meet: whoever stands within ClawGrabR of the spot is in them.
        void Grab()
        {
            var frame = transform;
            Grabs++;
            Vector3 centre = frame.TransformPoint(new Vector3((float)state.X, 1.1f, (float)state.Z));
            foreach (var driver in WorkshopReach.Drivers(centre, new Vector3(T.ClawGrabR + .3f, 1.1f, T.ClawGrabR + .3f), frame.rotation))
            {
                if (driver.FollowTarget == null) continue;
                Vector3 at = frame.InverseTransformPoint(driver.FollowTarget.position);
                if (!R.Catches(state, at.x, at.z)) continue;
                var c = driver as Component;
                var carry = c != null ? c.GetComponentInParent<IMachineCarry>() : null;
                Caught++;
                Took?.Invoke(driver);
                if (carry != null) { caught.Add((driver, carry)); state.Held = true; }
                else WorkshopReach.Throw(driver, frame.TransformPoint(new Vector3(T.ClawDropX, -T.PitKill, (float)state.Z)), frame.TransformDirection(Vector3.left), .5f);
            }
        }

        void Bring(double now, float dt)
        {
            if (caught.Count == 0) return;
            bool holds = state.Phase == JewelClawPhase.Shut || state.Phase == JewelClawPhase.Lift || state.Phase == JewelClawPhase.Carry;
            if (!holds) { LetGo(); return; }
            var frame = transform;
            Vector3 at = Hang(now), next = Hang(now + dt), vel = (next - at) / Mathf.Max(1e-4f, dt);
            for (int i = 0; i < caught.Count; i++)
            {
                var one = caught[i];
                if (Gone(one.carry)) continue;
                Vector3 spread = new Vector3(0f, 0f, (i - (caught.Count - 1) * .5f) * .5f);
                one.carry.Carry(frame.TransformPoint(next + spread), frame.TransformDirection(vel), frame.TransformDirection(Vector3.forward), 0f);
            }
        }

        void LetGo()
        {
            if (caught.Count == 0) return;
            foreach (var one in caught)
                if (!Gone(one.carry)) { one.carry.Drop(Vector3.zero); Dropped++; }
            caught.Clear();
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => R.NetBytes;

        public void WriteNet(ref NetBlock block)
        {
            Wake();
            R.Write(ref block, index, state);
        }

        public void ReadNet(ref NetBlock block)
        {
            Wake();
            double now = ObstacleClock.Now;
            Vector3 before = HubAt(state, now);
            state = R.Read(ref block, index, now, state);
            Vector3 after = HubAt(state, now);
            slip += new Vector2(before.x - after.x, before.z - after.z);   // drawn on from where it was
        }

        // ------------------------------------------------------------------ the picture

        void LateUpdate()
        {
            Wake();
            double now = ObstacleClock.Now;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            var s = state;
            R.Advance(ref s, index, now);
            Vector3 at = HubAt(s, now);
            if (ObstacleClock.Authority)
            {
                slip = Vector2.zero;
                float ahead = Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime);
                at += new Vector3((float)s.VX, 0f, (float)s.VZ) * ahead;
            }
            else slip *= Mathf.Exp(-dt / .09f);
            var flat = new Vector2(at.x, at.z) + slip;
            Swing(s, flat, dt);
            Pose(new Vector3(flat.x, at.y, flat.y), s, now);
        }

        // The hub hangs on its chain: it lags as the trolley pulls away, and the brake holds it still from Lock on (it falls
        // where its shadow is).
        void Swing(in JewelClawState s, Vector2 flat, float dt)
        {
            if (!drawn) { drawn = true; drawnAt = flat; drawnV = swing = swingV = Vector2.zero; }
            if (dt < 1e-4f) return;
            Vector2 v = Vector2.ClampMagnitude((flat - drawnAt) / dt, 8f), a = Vector2.ClampMagnitude((v - drawnV) / dt, 14f);
            drawnAt = flat;
            drawnV = v;
            bool braked = s.Phase >= JewelClawPhase.Lock && s.Phase <= JewelClawPhase.Lift;
            float stiff = braked ? 260f : 14f, damp = braked ? 26f : 3.2f, pull = braked ? 0f : s.Held ? .12f : .3f;
            swingV += (-a * pull - swing * stiff - swingV * damp) * dt;
            swing = Vector2.ClampMagnitude(swing + swingV * dt, s.Held ? .07f : .2f);
        }

        // Edit mode (the validation's pictures): watching, at this time.
        public void PosePicture(double time)
        {
            if (Application.isPlaying) return;
            var s = R.Start(index, time);
            swing = Vector2.zero;
            Pose(HubAt(s, time), s, time);
        }

        void Pose(Vector3 at, in JewelClawState s, double now)
        {
            if (bridge != null) bridge.localPosition = new Vector3(0f, 0f, at.z);
            var top = new Vector3(at.x, T.ClawTrolleyY, at.z);
            if (trolley != null) trolley.localPosition = top;
            float length = Mathf.Max(.05f, top.y - at.y);
            // hanging along `down` from the trolley
            var down = new Vector3(Mathf.Sin(swing.x), -1f, Mathf.Sin(swing.y)).normalized;
            Vector3 hangs = top + down * length;
            var tilt = Quaternion.FromToRotation(Vector3.down, down);
            if (hub != null)
            {
                hub.localPosition = hangs;
                hub.localRotation = tilt;
            }
            if (rope != null)
            {
                rope.localPosition = (top + hangs) * .5f;
                rope.localRotation = tilt;
                rope.localScale = new Vector3(.08f, length, .08f);
            }
            float open = (float)R.Open(s, now);
            for (int j = 0; j < jaws.Length; j++)
                if (jaws[j] != null) jaws[j].localRotation = Quaternion.Euler(0f, j * 120f, 0f) * Quaternion.Euler(-Mathf.Lerp(-6f, 38f, open), 0f, 0f);
        }
    }
}
