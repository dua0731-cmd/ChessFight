using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    public static partial class RoyalJewelWorkshopTimes
    {
        // ------------------------------------------------------------------ riding a light (R1123 after the first run, 12-20)
        // The user: "순간이동은 하지 말고 어떤 장치 없이 빛은 고정 되어 있고 빛을 타면 그대로 우주선 타듯이 슈욱~가는 느낌으로", then
        // "2번 가 나 적용 시켜" - the ride's add-ons 가 (Shift sprints to overtake) and 나 (shoving inside the light). The lights
        // no longer move: LightsFixed parks the pedestal on its right notch, the mirror and the chain loop's frame where the
        // light ends in the frame (their clocks stay in this file for the next device, R1123's open question 3).
        public static readonly bool LightsFixed = true;
        public const float RideV = 12f, SprintV = 18f, RideAccel = 30f, LandV = 2f, JoinV = 3f, JoinMax = 3f, JoinSide = .6f;
        // RideUp: the hips ride this far over a light's middle line, so the small body (its hips 0.26 m over its feet,
        // RagdollPawn.standHeight) is centred on the light and its feet clear the lofts' edges the light passes over.
        public const float SideV = 2.5f, SideOut = 1.4f, SprintFrom = 1f, Lean = 40f, HipsUp = 1f, RideUp = .25f;
        // The share of its speed along the light that one who leaves it before its end keeps (pushed out past SideOut, or
        // knocked out by a polishing arm): none - it drops where it left, with only its sideways speed, into the vat under
        // the light. Kept, the 12 m/s carried one on over the gap onto the loft the light leads to (R1123, the E6 / E9
        // throws).
        public const float FallKeep = 0f;
        // Riders who meet (MeetAlong along the light, MeetSide across) are bumped apart: BumpV each, BumpPush more for each
        // push into them (steering into them, or sprinting into them from behind); a kick fades at KickFade. A left click
        // shoves whoever is beside or up to ShoveReach ahead ShoveV sideways (once a ShoveCool).
        public const float MeetAlong = .8f, MeetSide = .7f, BumpV = 1.5f, BumpPush = 3f, BumpCool = .4f, KickFade = 10f;
        public const float ShoveReach = 1.8f, ShoveBack = .6f, ShoveSide = 1.4f, ShoveV = 5f, ShoveCool = 1f;
        // The camera that follows a body in a light (every PC): WidenFov degrees wider and WidenBack metres further back
        // within WidenNear of a way, past WidenFrom of its start and short of its last leg.
        public const float WidenFov = 8f, WidenBack = 1f, WidenNear = 1.6f, WidenFrom = 1.5f;
        // ... and turns it along the light (OrbitCamera.Steer, R1123 with the polishing arms: the rider looks where the light
        // goes, also round a mirror): towards the point SteerAhead on along the way, while the followed body is within
        // SteerNear of the way across and SteerHigh up or down (riding: a body walking under or beside a light is not).
        public const float SteerNear = 1.7f, SteerHigh = .6f, SteerAhead = 6f;
        // A line of light leaves out its stretch within NearHide of the camera (LightLine): ridden, the camera is just over
        // and behind the light, where even the thin line filled the screen (the checks' riding shots, 12-20).
        public const float NearHide = 4f;

        // Seconds a ride takes at RideV (eased up from JoinV and down to LandV), for the checks and the doc.
        public static float RideSeconds(float length, float speed = RideV)
        {
            float up = (speed - JoinV) / RideAccel, down = (speed - LandV) / RideAccel;
            float upS = (speed + JoinV) * .5f * up, downS = (speed + LandV) * .5f * down;
            if (upS + downS >= length) return 2f * Mathf.Sqrt(Mathf.Max(0f, length) / RideAccel);
            return up + down + (length - upS - downS) / speed;
        }
    }

    // ② ④ ⑤end ⑥ ⑦ Riding a light (R1123 after the user's first run, 12-20): whoever steps into a light (a jewel's over its
    // plate, a prism's branch in its doorway) is carried along its middle to where it sets them down - the body floats
    // (IMachineCarry: the Sword Fight skills' outer flight, no teleport), eased up to RideV, held there and eased down to
    // LandV at the end. Meanwhile A / D move one sideways in the light, Shift sprints (stamina as on foot), a left click
    // shoves whoever is beside or just ahead; riders who meet are bumped apart and one coming up faster from behind is held
    // to the speed of the one in front. Past SideOut from the middle one falls out (into the vats), and so does one a
    // polishing arm meets (PolishArm, RoyalJewelWorkshopArms.cs). Judged and moved only on the PC that simulates the
    // characters (ObstacleClock.Authority); the camera that follows a body in a light widens and turns along it on every PC
    // (OrbitCamera.Widen and Steer, chained after whoever set them before). This object is the workshop's frame.
    public sealed class LightRides : MonoBehaviour, ISectionPart
    {
        // A way through the workshop's frame: corners from where riding starts to where one is set down.
        public sealed class Way
        {
            public readonly Vector3[] points;
            public readonly float[] at;   // the distance along the way at each corner

            public float Length => at[at.Length - 1];

            public Way(Vector3[] corners)
            {
                points = corners;
                at = new float[corners.Length];
                for (int i = 1; i < corners.Length; i++) at[i] = at[i - 1] + Vector3.Distance(corners[i - 1], corners[i]);
            }

            public Vector3 Point(float s, out Vector3 dir)
            {
                int i = 1;
                while (i < points.Length - 1 && s > at[i]) i++;
                Vector3 a = points[i - 1], b = points[i];
                float leg = at[i] - at[i - 1];
                dir = leg > 1e-4f ? (b - a) / leg : Vector3.forward;
                return a + dir * Mathf.Clamp(s - at[i - 1], 0f, leg);
            }

            // How far along the way the point nearest p is, and how far p is from it.
            public float Nearest(Vector3 p, out float distance)
            {
                float best = float.PositiveInfinity, bestS = 0f;
                for (int i = 1; i < points.Length; i++)
                {
                    Vector3 a = points[i - 1], d = points[i] - a;
                    float leg = d.magnitude;
                    if (leg < 1e-4f) continue;
                    float u = Mathf.Clamp(Vector3.Dot(p - a, d / leg), 0f, leg);
                    float e = (a + d / leg * u - p).sqrMagnitude;
                    if (e < best) { best = e; bestS = at[i - 1] + u; }
                }
                distance = Mathf.Sqrt(best);
                return bestS;
            }

            // The start of the last leg (where one comes down off the light).
            public float LastLeg => at.Length > 1 ? at[at.Length - 2] : 0f;
        }

        sealed class Rider
        {
            public ICharacterDriver driver;
            public IMachineCarry carry;
            public Way way;
            public float s, v, side, steer, kick, shoveCool, bumpCool;
            public bool sprint, shoveWas;
            public Action<ICharacterDriver, bool> done;
        }

        readonly List<Rider> riders = new List<Rider>();
        readonly List<Way> shown = new List<Way>();
        Func<Vector3, Vector2> widen, before;
        Func<Vector3, Vector3> steer, steerBefore;
        PolishArm[] arms;

        public int Riding => riders.Count;
        public int Landed { get; private set; }
        public int FellOut { get; private set; }
        public int Bumps { get; private set; }
        public int Shoves { get; private set; }
        public float SprintSeconds { get; private set; }
        public int ArmKnocks { get; private set; }
        /// <summary>Two riders met, as judged here: where (world), and whether one shoved the other (else they bumped). For the
        /// sounds (R1123 12-26); only on the PC that judges.</summary>
        public event Action<Vector3, bool> Met;

        PolishArm[] Arms
        {
            get
            {
                if (arms == null) arms = GetComponentsInChildren<PolishArm>(true);
                return arms;
            }
        }

        public bool IsRiding(ICharacterDriver driver)
        {
            foreach (var r in riders) if (r.driver == driver) return true;
            return false;
        }

        // A way the camera widens along (a light's own, without where it sets one down).
        public Way Show(Vector3[] corners)
        {
            var way = new Way(corners);
            shown.Add(way);
            return way;
        }

        // Carry `driver` along `way` (the frame's) from the point of it nearest its hips; `done` hears whether it was set
        // down at the end (true) or fell out (false). False when it cannot be carried (no IMachineCarry) or already rides.
        public bool Begin(ICharacterDriver driver, Way way, Action<ICharacterDriver, bool> done)
        {
            if (driver == null || way == null || way.points.Length < 2 || IsRiding(driver)) return false;
            var c = driver as Component;
            var carry = c != null ? c.GetComponentInParent<IMachineCarry>() : null;
            if (carry == null) return false;
            Vector3 hips = driver.FollowTarget != null ? transform.InverseTransformPoint(driver.FollowTarget.position) : way.points[0];
            float s = Mathf.Min(way.Nearest(hips, out _), Mathf.Min(T.JoinMax, way.Length * .5f));
            Vector3 on = way.Point(s, out Vector3 dir);
            riders.Add(new Rider
            {
                driver = driver, carry = carry, way = way, s = s, v = T.JoinV, done = done,
                side = Mathf.Clamp(Vector3.Dot(hips - on, Right(dir)), -T.JoinSide, T.JoinSide),
            });
            return true;
        }

        // The way's right, level (a light never goes straight up).
        static Vector3 Right(Vector3 dir)
        {
            Vector3 r = Vector3.Cross(Vector3.up, dir);
            return r.sqrMagnitude > 1e-6f ? r.normalized : Vector3.right;
        }

        static bool Gone(Rider r) => r.driver == null || (r.driver is UnityEngine.Object o && o == null) || (r.carry is UnityEngine.Object p && p == null);

        // ------------------------------------------------------------------ a light already ridden
        // R1123 (12-27, the user: "플레이어가 그 빛을 타고 도착하고 다시 또 똑같은 빛을 타러 되돌아 갔을 때 타지니까 이미 탄 빛은 안타게
        // 해줘"): a light that has set somebody down at its end does not take them again this round; everybody else, and one it let
        // fall, it does. It counts from the checkpoint beyond it on (B.PastLight): till that is reached a fall comes back on the
        // near side, and the light is the only way over. After it a fall comes back beyond (Checkpoint: the highest reached), so
        // whoever walked back gets on again by the vat under the light. Lights: 0 - 2 the jewels', 3 on the prisms' rings.
        public const int JewelLights = 3;
        readonly Dictionary<ICharacterDriver, int> rode = new Dictionary<ICharacterDriver, int>(), reached = new Dictionary<ICharacterDriver, int>();
        bool watched;

        static int Past(int light) => B.PastLight[light < JewelLights ? light : JewelLights + (light - JewelLights) / PrismFrames.PerPrism];

        /// <summary>Whether this light has carried that one to its end this round, so takes them no more.</summary>
        public bool Used(ICharacterDriver driver, int light) =>
            rode.TryGetValue(driver, out int lights) && (lights & (1 << light)) != 0 && reached.TryGetValue(driver, out int cp) && cp >= Past(light);

        /// <summary>That light set them down at its end.</summary>
        public void Arrived(ICharacterDriver driver, int light)
        {
            rode.TryGetValue(driver, out int lights);
            rode[driver] = lights | (1 << light);
        }

        /// <summary>They start over (the offline playtest's restart, the checks): every light takes them again.</summary>
        public void Forget(ICharacterDriver driver)
        {
            if (driver == null) return;
            rode.Remove(driver);
            reached.Remove(driver);
        }

        public void OnSection(PawnRushSection section)
        {
            rode.Clear();
            reached.Clear();
        }

        // Every PC sees who reaches which checkpoint, so one that takes the judging over has it.
        void OnCheckpoint(ICharacterDriver driver, Checkpoint checkpoint)
        {
            if (driver == null || !checkpoint.transform.IsChildOf(transform)) return;
            var cp = checkpoint.GetComponent<CourseCheckpoint>();
            if (cp == null || (reached.TryGetValue(driver, out int best) && best >= cp.Number)) return;
            reached[driver] = cp.Number;
        }

        // The host left and this PC judges from now on: who rode what only the host knew, but whoever is beyond a light came by it.
        void TakeOver()
        {
            var prisms = GetComponent<PrismFrames>();
            foreach (var one in reached)
                for (int i = 0; i < B.PastLight.Length; i++)
                {
                    if (one.Value < B.PastLight[i] || (i >= JewelLights && prisms == null)) continue;
                    int p = i - JewelLights;
                    Arrived(one.Key, p < 0 ? i : JewelLights + p * PrismFrames.PerPrism + prisms.RightOf(p));
                }
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) { watched = true; return; }
            if (watched) { watched = false; TakeOver(); }
            if (riders.Count == 0) return;
            float dt = Time.fixedDeltaTime;
            double now = ObstacleClock.Now;
            // What each rider asks for.
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                var r = riders[i];
                if (Gone(r)) { riders.RemoveAt(i); continue; }
                r.way.Point(r.s, out Vector3 dir);
                Vector3 move = transform.InverseTransformDirection(r.carry.CarryMove);
                r.steer = Mathf.Clamp(Vector3.Dot(move, Right(dir)), -1f, 1f) * T.SideV;
                r.sprint = r.s > T.SprintFrom && r.carry.CarrySprint(dt);
                if (r.sprint) SprintSeconds += dt;
                bool shove = r.carry.CarryShove;
                if (shove && !r.shoveWas && r.shoveCool <= 0f) { Shove(r); r.shoveCool = T.ShoveCool; }
                r.shoveWas = shove;
                r.shoveCool -= dt;
                r.bumpCool -= dt;
                r.v = Mathf.MoveTowards(r.v, r.sprint ? T.SprintV : T.RideV, T.RideAccel * dt);
                float left = Mathf.Max(0f, r.way.Length - r.s);
                r.v = Mathf.Min(r.v, Mathf.Sqrt(T.LandV * T.LandV + 2f * T.RideAccel * left));
            }
            // Riders who meet.
            for (int i = 0; i < riders.Count; i++)
                for (int j = i + 1; j < riders.Count; j++)
                    Meet(riders[i], riders[j]);
            // On along the light.
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                var r = riders[i];
                float was = r.s;
                r.s = Mathf.Min(r.way.Length, r.s + r.v * dt);
                r.side += (r.steer + r.kick) * dt;
                r.kick = Mathf.MoveTowards(r.kick, 0f, T.KickFade * dt);
                Vector3 p = r.way.Point(r.s, out Vector3 dir), right = Right(dir);
                Vector3 vel = dir * r.v + right * (r.steer + r.kick);
                if (Mathf.Abs(r.side) > T.SideOut) { Finish(i, false, dir * (r.v * T.FallKeep) + right * (r.steer + r.kick)); continue; }
                if (Arm(r, was, now, out float away))
                {
                    ArmKnocks++;
                    CourseHitSound.Hit(r.driver as Component, RoyalJewelWorkshopSound.HitArm, Place(r.s, r.side, r.way), 1f);   // every PC hears it
                    Finish(i, false, ArmKnock(dir * r.v, right * (r.steer + r.kick), right * away));
                    continue;
                }
                if (r.s >= r.way.Length - .01f) { Finish(i, true, dir * T.LandV); continue; }
                Vector3 flat = new Vector3(dir.x, 0f, dir.z);
                if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
                float lean = T.Lean * Mathf.Clamp01(Mathf.Min(r.s / 1.5f, (r.way.LastLeg - r.s) / 2f));
                r.carry.Carry(transform.TransformPoint(p + right * r.side), transform.TransformDirection(vel), transform.TransformDirection(flat.normalized), lean);
            }
        }

        /// <summary>The light under this rider is out: it drops where it is (R1123 12-25, a wrong prism branch).</summary>
        public bool LetGo(ICharacterDriver driver)
        {
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                var r = riders[i];
                if (r.driver != driver || Gone(r)) continue;
                r.way.Point(r.s, out Vector3 dir);
                Finish(i, false, dir * (r.v * T.FallKeep) + Right(dir) * (r.steer + r.kick));
                return true;
            }
            return false;
        }

        void Finish(int i, bool landed, Vector3 velocity)
        {
            var r = riders[i];
            riders.RemoveAt(i);
            r.carry.Drop(transform.TransformDirection(velocity));
            if (landed) Landed++;
            else FellOut++;
            r.done?.Invoke(r.driver, landed);
        }

        // How one a pad meets leaves the light: its speed along it gone (FallKeep), thrown `away` (a level unit vector) and up.
        public static Vector3 ArmKnock(Vector3 along, Vector3 aside, Vector3 away) =>
            along * T.FallKeep + aside + away * T.ArmKnockV + Vector3.up * T.ArmKnockUp;

        // A polishing arm over the rider's light whose pad it met this step; `away`: the side it is knocked to.
        bool Arm(Rider r, float was, double now, out float away)
        {
            away = 0f;
            foreach (var a in Arms)
            {
                if (a == null || a.Way != r.way || !a.Hits(was, r.s, r.side, now)) continue;
                float pad = T.ArmSide(a.Index, now);
                away = Mathf.Abs(r.side - pad) > .05f ? Mathf.Sign(r.side - pad) : 1f;
                return true;
            }
            return false;
        }

        Vector3 Place(float s, float side, Way way)
        {
            Vector3 p = way.Point(s, out Vector3 dir);
            return transform.TransformPoint(p + Right(dir) * side);
        }

        // Two riders on the same light who meet: the one behind cannot pass through the one in front (held to its speed),
        // and both are bumped apart sideways - harder for whoever the other pushes into.
        void Meet(Rider a, Rider b)
        {
            if (a.way != b.way) return;
            float ds = b.s - a.s, dside = b.side - a.side;
            if (Mathf.Abs(ds) > T.MeetAlong || Mathf.Abs(dside) > T.MeetSide) return;
            Rider back = ds >= 0f ? a : b, front = back == a ? b : a;
            if (back.v > front.v) back.v = front.v;
            if (a.bumpCool > 0f || b.bumpCool > 0f) return;
            float sign = Mathf.Abs(dside) > .02f ? Mathf.Sign(dside) : 1f;   // b is on this side of a
            float onB = Mathf.Max(0f, a.steer * sign) / T.SideV + (a == back && a.sprint ? 1f : 0f);
            float onA = Mathf.Max(0f, -b.steer * sign) / T.SideV + (b == back && b.sprint ? 1f : 0f);
            a.kick = -sign * (T.BumpV + T.BumpPush * onA);
            b.kick = sign * (T.BumpV + T.BumpPush * onB);
            a.bumpCool = b.bumpCool = T.BumpCool;
            Bumps++;
            Met?.Invoke(Place(a.way == b.way ? (a.s + b.s) * .5f : a.s, (a.side + b.side) * .5f, a.way), false);
        }

        // A left click: whoever is beside the rider or just ahead is shoved away from it.
        void Shove(Rider r)
        {
            foreach (var o in riders)
            {
                if (o == r || o.way != r.way) continue;
                float ds = o.s - r.s, dside = o.side - r.side;
                if (ds < -T.ShoveBack || ds > T.ShoveReach || Mathf.Abs(dside) > T.ShoveSide) continue;
                float sign = Mathf.Abs(dside) > .05f ? Mathf.Sign(dside) : (Mathf.Abs(r.steer) > .1f ? Mathf.Sign(r.steer) : 1f);
                o.kick = sign * T.ShoveV;
                o.bumpCool = T.BumpCool;
                Shoves++;
                Met?.Invoke(Place(o.s, o.side, o.way), true);
            }
        }

        // ------------------------------------------------------------------ the camera (every PC)

        void OnEnable()
        {
            widen = Widen;
            before = ChessFight.Game.OrbitCamera.Widen;
            ChessFight.Game.OrbitCamera.Widen = widen;
            steer = Steer;
            steerBefore = ChessFight.Game.OrbitCamera.Steer;
            ChessFight.Game.OrbitCamera.Steer = steer;
            Checkpoint.Reached += OnCheckpoint;
            PlaytestSpawner.Restarted += Forget;
        }

        void OnDisable()
        {
            if (ChessFight.Game.OrbitCamera.Widen == widen) ChessFight.Game.OrbitCamera.Widen = before;
            before = null;
            if (ChessFight.Game.OrbitCamera.Steer == steer) ChessFight.Game.OrbitCamera.Steer = steerBefore;
            steerBefore = null;
            Checkpoint.Reached -= OnCheckpoint;
            PlaytestSpawner.Restarted -= Forget;
        }

        // Along the light the followed body is carried on: towards SteerAhead on along it (the workshop's frame -> world).
        Vector3 Steer(Vector3 world)
        {
            if (this != null && shown.Count > 0)
            {
                Vector3 p = transform.InverseTransformPoint(world);
                float best = float.PositiveInfinity;
                Vector3 along = Vector3.zero;
                foreach (var way in shown)
                {
                    float s = way.Nearest(p, out _);
                    if (s < .3f || s > way.Length - .3f) continue;
                    Vector3 q = way.Point(s, out _), d = p - q;
                    float across = new Vector2(d.x, d.z).magnitude;
                    if (Mathf.Abs(d.y) > T.SteerHigh || across > T.SteerNear || across >= best) continue;
                    Vector3 ahead = way.Point(Mathf.Min(way.Length, s + T.SteerAhead), out _) - q;
                    ahead.y = 0f;
                    if (ahead.sqrMagnitude < 1e-4f) continue;
                    best = across;
                    along = ahead;
                }
                if (best < float.PositiveInfinity) return transform.TransformDirection(along);
            }
            return steerBefore != null ? steerBefore(world) : Vector3.zero;
        }

        Vector2 Widen(Vector3 world)
        {
            if (this != null && shown.Count > 0)
            {
                Vector3 p = transform.InverseTransformPoint(world);
                float k = 0f;
                foreach (var way in shown)
                {
                    float s = way.Nearest(p, out float d);
                    if (s < T.WidenFrom || s > way.Length - .5f) continue;
                    k = Mathf.Max(k, Mathf.Clamp01((T.WidenNear + .6f - d) / .6f));
                }
                if (k > 0f) return new Vector2(T.WidenFov, T.WidenBack) * k;
            }
            return before != null ? before(world) : Vector2.zero;
        }
    }

    // A line of light: a box stretched from `a` to `b` (its parent's frame) that leaves out the stretch within T.NearHide of
    // the camera (Camera.main, or Eye for the checks' pictures), drawn as itself up to that stretch and a copy beyond it.
    // Riding a light puts the camera just over and behind it (R1123, 12-20). Posed in LateUpdate on every PC and at once by
    // Set (JewelBeam.PosePicture) and PoseNow (the checks).
    [DisallowMultipleComponent]
    public sealed class LightLine : MonoBehaviour
    {
        public static Vector3? Eye;

        [SerializeField] Vector3 a, b;
        [SerializeField] float thick = T.BeamThick;
        Renderer shown;
        Transform far;
        Renderer farShown;

        // Where the whole light runs (its parent's frame) and what draws its two pieces (RoyalJewelWorkshopLight).
        public Vector3 From => a;
        public Vector3 To => b;
        public Renderer Shown => shown != null ? shown : (shown = GetComponent<Renderer>());
        public Renderer FarShown => farShown;

        public void Set(Vector3 from, Vector3 to, float thickness)
        {
            a = from;
            b = to;
            thick = thickness;
            PoseNow();
        }

        void LateUpdate() => PoseNow();

        public void PoseNow()
        {
            float t0 = 1f, t1 = 1f;
            Vector3? eye = Eye;
            if (!eye.HasValue && Camera.main != null) eye = Camera.main.transform.position;
            if (eye.HasValue) Near(transform.parent != null ? transform.parent.InverseTransformPoint(eye.Value) : eye.Value, out t0, out t1);
            if (shown == null) shown = GetComponent<Renderer>();
            Piece(transform, shown, a, Vector3.Lerp(a, b, t0));
            if (t1 >= 1f - 1e-4f)
            {
                if (farShown != null) farShown.enabled = false;
                return;
            }
            if (far == null) MakeFar();
            Piece(far, farShown, Vector3.Lerp(a, b, t1), b);
        }

        // Where along a..b (0..1) the stretch within NearHide of `eye` begins and ends; both 1 when there is none.
        void Near(Vector3 eye, out float t0, out float t1)
        {
            t0 = t1 = 1f;
            Vector3 d = b - a, f = a - eye;
            float qa = Vector3.Dot(d, d), qb = 2f * Vector3.Dot(f, d), qc = Vector3.Dot(f, f) - T.NearHide * T.NearHide;
            if (qa < 1e-6f) return;
            float disc = qb * qb - 4f * qa * qc;
            if (disc <= 0f) return;
            float root = Mathf.Sqrt(disc), s0 = (-qb - root) / (2f * qa), s1 = (-qb + root) / (2f * qa);
            if (s1 <= 0f || s0 >= 1f) return;
            t0 = Mathf.Max(0f, s0);
            t1 = Mathf.Min(1f, s1);
        }

        void Piece(Transform piece, Renderer r, Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (r != null) r.enabled = length > .05f;
            if (length <= .05f) return;
            piece.localPosition = (from + to) * .5f;
            piece.localRotation = Quaternion.LookRotation(d / length, Mathf.Abs(d.y / length) > .99f ? Vector3.forward : Vector3.up);
            piece.localScale = new Vector3(thick, thick, length);
        }

        void MakeFar()
        {
            var go = new GameObject(name + " (beyond the camera)");
            far = go.transform;
            far.SetParent(transform.parent, false);
            var filter = GetComponent<MeshFilter>();
            if (filter != null) go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            farShown = go.AddComponent<MeshRenderer>();
            if (shown != null)
            {
                farShown.sharedMaterial = shown.sharedMaterial;
                farShown.shadowCastingMode = shown.shadowCastingMode;
                farShown.receiveShadows = shown.receiveShadows;
            }
        }

        void OnDestroy()
        {
            if (far == null) return;
            if (Application.isPlaying) Destroy(far.gameObject);
            else DestroyImmediate(far.gameObject);
        }
    }
}
