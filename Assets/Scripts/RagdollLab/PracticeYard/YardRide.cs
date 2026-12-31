using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    // One seat can drive one cart or float in one tube. Only the yard authority
    // advances it. Guests present the vehicle under the existing replicated hips.
    public sealed class YardRide
    {
        public const byte Horse = 1, Tube = 2, Cannon = 3;
        const float AxleHeight = .88f, RiderHeight = .19f, Buoyancy = .47f;
        const float MaxSpeed = 13f, HitDelay = 1.15f;
        static readonly RaycastHit[] hits = new RaycastHit[48];
        readonly Dictionary<RagdollPawn, float> hitUntil = new Dictionary<RagdollPawn, float>();
        readonly YardRiderPose riderPose = new YardRiderPose();
        CourtProps prop;
        RagdollPawn rider;
        byte lastWanted;
        float yaw, speed, vertical, steering, pitch, bank;
        // R1135: a guest's ride is the simulating PC's to give. No sign of it by then: refused there (Step), and this PC says so.
        const float AnswerTime = .8f;
        float waited;
        Vector3 at;
        bool grounded;
        public byte Type { get; private set; }
        public bool Active => Type != 0;
        public bool Afloat => Type == Tube;
        public Transform Model => prop?.Root;
        public float Speed => speed;
        public int Bumps { get; private set; }
        public bool Grounded => grounded && Active && !Afloat;

        public static byte Equipped()
        {
            switch (CourtCloset.WornIn(CourtInventory.Ride))
            {
                case 4: return Horse;
                case 5: return Tube;
                case 8: return Cannon;
                default: return 0;
            }
        }

        public static void Read(YardSeat seat, bool key)
        {
            byte gear = Equipped();
            if (gear == Tube)
            {
                seat.RideRequest = Tube; // A passive rescue, never a land vehicle.
                if (key && seat.Vehicle.Afloat) seat.Home = true;
                return;
            }
            if (gear != seat.RideRequest || seat.Home || seat.Ridden != null || seat.Safe)
                seat.RideRequest = 0;
            if (seat.RideRequest != 0 && !seat.Vehicle.Active
                && (seat.Vehicle.waited += Mathf.Min(Time.unscaledDeltaTime, .1f)) > AnswerTime)   // a frame that hung does not count
            {
                seat.RideRequest = 0;
                PracticeYardHud.Current?.Notice(Loc.T("평평한 땅에서만 탈 수 있습니다"));
            }
            if (!key || seat.Home || seat.Ridden != null || seat.Safe) return;
            if (gear == 0)
            {
                PracticeYardHud.Current?.Notice(Loc.T("상점에서 탈것을 먼저 장착하세요"));
                return;
            }
            seat.RideRequest = seat.Vehicle.Active || seat.RideRequest != 0 ? (byte)0 : gear;
            seat.Vehicle.waited = 0f;
        }

        public void Hint()
        {
            if (Afloat)
                PracticeYardHud.Current?.Notice(GamePad.Showing ? Loc.F("오리 둥둥!   왼쪽 스틱으로 헤엄치기   {0} 출발점으로", GamePad.NameOf(GamePad.Down))
                                                                : Loc.T("오리 둥둥!   이동 키로 헤엄치기   R 출발점으로"), 4);
            else if (Active)
                PracticeYardHud.Current?.Notice(GamePad.Showing
                    ? Loc.F("왼쪽 스틱으로 운전   {0} 내리기   {1} 출발점으로", GamePad.NameOf(GameKey.YardRide), GamePad.NameOf(GamePad.Down))
                    : Loc.F("이동 키로 운전   {0} 내리기   R 출발점으로", "[" + GameSettings.KeyCap(GameKey.YardRide) + "]"), 4);
        }

        void SetModel(byte type, int layer)
        {
            if (Type == type && prop != null && prop.Root != null) return;
            prop?.Dispose();
            Type = type;
            prop = type == 0 ? null : CourtProps.Mount(type == Horse ? 4 : type == Tube ? 5 : 8, layer);
        }

        bool CanRide(PracticeYardCourse yard, YardSeat seat)
        {
            var pawn = seat.Pawn;
            if (seat.Safe || seat.Ridden != null || !seat.Ready || pawn.BeingHeld) return false;
            foreach (var eagle in yard.Eagles) if (eagle.Carried == pawn) return false;
            return true;
        }

        public void Step(PracticeYardCourse yard, YardSeat seat, float seconds)
        {
            if (yard.Remote) return;
            var pawn = seat.Pawn;
            if (pawn == null || pawn.Hips == null || !pawn.isActiveAndEnabled || (Active && rider != pawn))
            {
                Dispose();
                return;
            }
            var wanted = seat.RideRequest;
            bool changed = wanted != lastWanted;
            lastWanted = wanted;
            if (Active && (seat.Home || seat.Safe || seat.Ridden != null || Type != wanted))
            {
                Leave(yard, seat, seat.Home || Afloat || at.y < L.WaterTopY + .3f);
                return;
            }
            if (!Active)
            {
                if (wanted == 0 || seat.Home || (!changed && wanted != Tube)) return;
                var hips = pawn.Hips.position;
                if (wanted == Tube)
                {
                    if (!WaterZone.SurfaceAt(hips, out float water, .46f) || !CanRide(yard, seat)) return;
                    at = new Vector3(hips.x, water + Buoyancy, hips.z);
                }
                else
                {
                    if ((wanted != Horse && wanted != Cannon) || !CanRide(yard, seat)
                        || pawn.State != PawnState.Active || pawn.Floating
                        || !Floor(hips, pawn.standHeight + .24f, out var floor)
                        || floor.point.y > hips.y + .05f)
                    {
                        if (seat.Local)
                        {
                            seat.RideRequest = 0;
                            PracticeYardHud.Current?.Notice(Loc.T("평평한 땅에서만 탈 수 있습니다"));
                        }
                        return;
                    }
                    at = floor.point + Vector3.up * AxleHeight;
                }
                rider = pawn;
                yaw = Mathf.Atan2(pawn.Facing.x, pawn.Facing.z) * Mathf.Rad2Deg;
                speed = vertical = steering = pitch = bank = 0;
                grounded = wanted != Tube;
                SetModel(wanted, pawn.gameObject.layer);
                pawn.SetInput(default);
                GameEmotes.Stop(pawn);
                pawn.SetNetworkPuppet(true);
                pawn.NetworkSnap = true;
                if (seat.Local) Hint();
                if (seat.Local && yard.Spawner != null) yard.Spawner.enabled = false;
            }
            float left = Mathf.Clamp(seconds, 0, .12f);
            while (left > 0)
            {
                float step = Mathf.Min(1f / 60f, left);
                left -= step;
                Drive(yard, seat, step);
                if (!Afloat && at.y < L.WaterTopY + .46f)
                {
                    Leave(yard, seat, true);
                    return;
                }
            }
            Pose();
        }

        void Drive(PracticeYardCourse yard, YardSeat seat, float dt)
        {
            float drive = Mathf.Clamp(seat.Move.y, -1f, 1f);
            float turn = Mathf.Clamp(seat.Move.x, -1f, 1f);
            steering = Mathf.MoveTowards(steering, turn, 6f * dt);
            float max = Afloat ? 5.7f : Type == Cannon ? MaxSpeed : 11.6f;
            if (!seat.Sprint) max *= .78f;
            if (drive < 0) max *= .55f;
            if (Afloat || grounded)
            {
                float push = Afloat ? 6f : Type == Cannon ? 14f : 17f;
                if (Mathf.Abs(drive) < .02f) push *= .72f;
                if (drive * speed < 0f) push *= 1.8f;
                speed = Mathf.MoveTowards(speed, max * drive, push * dt);
                yaw += steering * (Afloat ? 105 : Type == Cannon ? 118 : 140) * (speed < -.2f ? -1f : 1f) * dt;
            }
            Vector3 forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 heading = speed < 0 ? -forward : forward;
            float travel = Mathf.Abs(speed) * dt;
            var from = at;
            if (travel > .0001f)
            {
                float clearance = FreePath(heading, travel);
                if (clearance < travel)
                {
                    travel = clearance;
                    speed *= -.19f;
                }
                at += heading * travel;
            }
            if (Afloat)
            {
                if (!WaterZone.SurfaceAt(at, out float top, 1.4f)) { at = from; speed = 0; }
                else at.y = top + Buoyancy + .052f * Mathf.Sin(Time.time * 3.2f);
                pitch = Mathf.Sin(Time.time * 2.7f) * 2.3f;
                bank = -steering * 5f;
                return;
            }
            prop.Roll(Vector3.Dot(at - from, forward), steering);
            float floorNow = at.y - AxleHeight;
            vertical = Mathf.Max(-24f, vertical - 21f * dt);
            float next = floorNow + vertical * dt;
            float stepUp = grounded ? .31f : .065f;
            grounded = Floor(at - Vector3.up * (AxleHeight - stepUp), stepUp + Mathf.Max(.075f, floorNow - next), out var hit);
            if (grounded)
            {
                next = hit.point.y;
                vertical = 0;
                pitch = Mathf.Lerp(pitch, Mathf.Asin(Mathf.Clamp(Vector3.Dot(hit.normal, forward), -.4f, .4f)) * Mathf.Rad2Deg, 12 * dt);
                bank = Mathf.Lerp(bank, -Mathf.Asin(Mathf.Clamp(Vector3.Dot(hit.normal, Vector3.Cross(Vector3.up, forward)), -.4f, .4f)) * Mathf.Rad2Deg, 12 * dt);
            }
            else
            {
                pitch = Mathf.MoveTowards(pitch, 15f, 60f * dt);
                bank = Mathf.MoveTowards(bank, 0, 60f * dt);
            }
            at.y = next + AxleHeight;
            if (grounded && Mathf.Abs(speed) >= 3.5f) Bump(yard, heading, from);
        }

        static bool Obstacle(RaycastHit hit)
        {
            var c = hit.collider;
            return c != null && c.GetComponentInParent<RagdollPawn>() == null
                && (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic);
        }

        static bool Floor(Vector3 point, float range, out RaycastHit best)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * .05f, Vector3.down, hits, range + .05f, ~0, QueryTriggerInteraction.Ignore);
            best = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; ++i)
            {
                var h = hits[i];
                if (h.normal.y < .72f || h.distance >= nearest || !Obstacle(h)) continue;
                nearest = h.distance;
                best = h;
            }
            return nearest < float.PositiveInfinity;
        }

        static readonly float[] slimmer = { 1f, .5f, .04f };

        float FreePath(Vector3 heading, float travel)
        {
            const float lead = .61f;
            float wide = Afloat ? .57f : .53f;
            // R1135: got on beside a wall, or rolled slowly over a ledge, it stands in the wall already, and a sweep that begins in a
            // thing says 0 whichever way it goes: the cart could only turn on the spot. A slimmer sweep begins outside, and stops as far
            // from the wall as the wide one would: away from it the way is free, towards it still shut.
            foreach (float share in slimmer)
            {
                float radius = wide * share, ahead = lead + wide - radius;
                int count = Physics.CapsuleCastNonAlloc(at, at + Vector3.up * .55f, radius, heading, hits,
                    travel + ahead, ~0, QueryTriggerInteraction.Ignore);
                bool inside = false;
                for (int i = 0; i < count; i++)
                {
                    var hit = hits[i];
                    if (hit.normal.y >= .7f || !Obstacle(hit)) continue;
                    if (hit.distance <= 0f) { inside = true; continue; }
                    travel = Mathf.Min(travel, Mathf.Max(0, hit.distance - ahead));
                }
                if (!inside) return travel;
            }
            return 0f;
        }

        void Bump(PracticeYardCourse yard, Vector3 direction, Vector3 from)
        {
            var start = from + direction * .46f;
            float reach = .8f + Vector3.Dot(at - from, direction);
            foreach (var other in RagdollPawn.All)
            {
                if (other == null || other == rider || !other.isActiveAndEnabled || other.Hips == null
                    || other.NetworkPuppet || other.Floating || other.GrabImmune || yard.Spared(other)) continue;
                if (hitUntil.TryGetValue(other, out float until) && Time.time < until) continue;
                var seat = yard.SeatOf(other);
                if (seat != null && (seat.Mounted || seat.Safe)) continue;
                Vector3 delta = other.Hips.position - start;
                if (delta.y < -1.2f || delta.y > .63f) continue;
                delta.y = 0;
                float along = Vector3.Dot(delta, direction);
                if (along < -.1f || along > reach + .46f) continue;
                if ((delta - Mathf.Min(along, reach) * direction).sqrMagnitude > .82f * .82f) continue;
                if (Physics.Linecast(at, other.Hips.position, out var wall, ~0, QueryTriggerInteraction.Ignore)
                    && wall.collider.GetComponentInParent<RagdollPawn>() == null) continue;
                hitUntil[other] = Time.time + HitDelay;
                float force = Mathf.Clamp(Mathf.Abs(speed), 4.8f, MaxSpeed);
                other.Knockdown("yard cart", .58f);
                other.Launch(direction * (.77f * force + 1f) + Vector3.up * (2.55f + .23f * force));
                speed *= .72f;
                Bumps++;
                break;
            }
        }

        void Pose()
        {
            var body = Quaternion.Euler(pitch, yaw, bank);
            prop.Root.SetPositionAndRotation(at, body);
            bool snap = rider.NetworkSnap;
            riderPose.Sit(rider, body, at + Vector3.up * RiderHeight, Afloat ? 3 : 7, -50, 0, steering * 16f);
            rider.NetworkSnap = snap;
        }

        // Yard poses never use match ping echoes. Pack type, heading and signed speed
        // into their 16 unused bits. No packet growth and no change to match acks.
        public ushort State
        {
            get
            {
                if (!Active) return 0;
                int degrees = Mathf.RoundToInt(Mathf.Repeat(yaw, 360) * (512f / 360f)) & 511;
                int motion = Mathf.Clamp(Mathf.RoundToInt(speed) + 14, 0, 31);
                return (ushort)(Type | (degrees << 2) | (motion << 11));
            }
        }

        public void Present(YardSeat seat, uint state)
        {
            var type = (byte)(state & 3);
            if (seat.Pawn == null || type == 0)
            {
                if (Active)
                {
                    if (seat.Local && !Afloat) seat.RideRequest = 0;
                    ClearModel();
                }
                return;
            }
            bool entering = Type != type || rider != seat.Pawn;
            rider = seat.Pawn;
            var previous = at;
            at = rider.Hips.position - Vector3.up * RiderHeight;
            SetModel(type, rider.gameObject.layer);
            float target = ((state >> 2) & 511) * 360f / 512;
            yaw = entering ? target : Mathf.LerpAngle(yaw, target, 1 - Mathf.Exp(-25f * Time.deltaTime));
            speed = Mathf.Clamp((int)((state >> 11) & 31) - 14, -MaxSpeed, MaxSpeed);
            vertical = pitch = bank = 0;
            grounded = !Afloat;
            // R1135: only shown, never asked for again: a guest who has called it off meanwhile (B twice within the ping) kept getting on
            // and off. A PC that takes the yard over sets the request itself (YardNet.PresentRide).
            if (entering && seat.Local && seat.RideRequest == type) Hint();
            lastWanted = type;
            var body = Quaternion.Euler(0, yaw, 0);
            if (!entering && !Afloat)
                prop.Roll(Mathf.Clamp(Vector3.Dot(at - previous, body * Vector3.forward), -.75f, .75f), seat.Move.x);
            prop.Root.SetPositionAndRotation(at, body);
        }

        void Leave(PracticeYardCourse yard, YardSeat seat, bool home)
        {
            var pawn = seat.Pawn;
            var facing = home ? seat.StartRotation : Quaternion.Euler(0f, yaw, 0f);
            var ground = home ? seat.Start : at - Vector3.up * (AxleHeight - .08f);
            if (seat.Local && !Afloat) seat.RideRequest = 0;
            ClearModel();
            pawn.SetNetworkPuppet(false);
            pawn.SetInput(default);
            if (seat.Local && yard.Spawner != null)
            {
                yard.Spawner.MoveTo(ground, facing);
                yard.Spawner.enabled = true;
            }
            else pawn.GetComponent<RagdollDriver>()?.Teleport(ground, facing);
            pawn.NetworkSnap = true;
        }

        void ClearModel()
        {
            prop?.Dispose();
            prop = null;
            Type = 0;
            rider = null;
            grounded = false;
            speed = 0;
        }

        public void Dispose()
        {
            if (Active && rider != null && rider.Hips != null) rider.SetNetworkPuppet(false);
            ClearModel();
            hitUntil.Clear();
            lastWanted = 0;
        }
    }
}
