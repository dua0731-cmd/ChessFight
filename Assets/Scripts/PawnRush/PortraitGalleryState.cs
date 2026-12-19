using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush
{
    // The portrait gallery's parts that people change (R1068): the revolving portrait door, the restorer's seesaw plank
    // and the portrait rooms. Not the clock, so they are StateDrivenMovers (HANDOFF absolute rule 7): only the PC that
    // simulates the characters (offline, or a match's host: ObstacleClock.Authority) judges them, and a match's host sends
    // them in the course state (ISectionNetPart): the door 2 bytes, the plank 2, the rooms 2 - 6 in all.

    // ①→② The revolving portrait door (this object at the door's centre on the floor, unturned; the rotor - a kinematic
    //    body - carries the four wings, back to back portraits, at its angle + 45 + 90 k degrees, clockwise from above).
    //    Whoever holds a wing with the right mouse button (the ragdoll's grab, as on the carriage yard's final gate) pushes
    //    it away from himself, with his piece's weight; the heavier side turns the door, a quarter in 2.0 s by one pusher,
    //    1.3 s by two, 1.0 s by three. Every 10 s a servant pushes it back from the passage side (weight 3). Nobody pushing,
    //    it settles on the nearest quarter.
    public sealed class RevolvingDoor : MonoBehaviour, ISectionPart, ISectionNetPart, IMovingSurface, IGalleryPicture
    {
        [SerializeField] Rigidbody rotor;
        [SerializeField] Renderer bell;
        [SerializeField] Transform servant;
        [SerializeField] Material bellQuiet, bellRinging;
        [SerializeField] float settle = 30f, reach = 3.4f;

        float angle, rate, shown, servantFrom;
        bool pushedBack;
        Quaternion delta = Quaternion.identity;

        public float Angle => angle;
        // R1083 12-19: the angle as this PC draws it (a client eases toward the host's) - PortraitGallerySound hears it turn.
        public float Shown => shown;
        public float Push { get; private set; }
        public int Pushers { get; private set; }

        public void Configure(Rigidbody rotorBody, Renderer bellPicture, Transform servantFigure, Material quiet, Material ringing)
        {
            rotor = rotorBody;
            bell = bellPicture;
            servant = servantFigure;
            bellQuiet = quiet;
            bellRinging = ringing;
        }

        public void OnSection(PawnRushSection section)
        {
            angle = shown = rate = 0f;
            Apply(0f);
        }

        // For the edit-mode pictures and the checks: the door at an angle.
        public void SetAngle(float degrees)
        {
            angle = shown = Mathf.Repeat(degrees, 360f);
            Apply(0f);
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime, before = shown;
            if (ObstacleClock.Authority) Judge(ObstacleClock.Now, dt);
            else
            {
                shown = Mathf.MoveTowardsAngle(shown, angle, 180f * dt);
                FollowServant(ObstacleClock.Now);
            }
            if (ObstacleClock.Authority) shown = angle;
            rate = Mathf.DeltaAngle(before, shown) / Mathf.Max(1e-4f, dt);
            Apply(Mathf.DeltaAngle(before, shown));
        }

        void Judge(double now, float dt)
        {
            float sum = 0f;
            int cw = 0, ccw = 0;
            if (rotor != null)
                foreach (var driver in YardKit.CharactersNear(transform.position + transform.up * 1.5f, reach))
                {
                    if (driver.FollowTarget == null || YardKit.GripOn(driver, rotor) == null) continue;
                    Vector3 local = transform.InverseTransformPoint(driver.FollowTarget.position);
                    if (new Vector2(local.x, local.z).magnitude > T.DoorR + .8f) continue;
                    float at = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    // Its nearest wing: behind it (counterclockwise) if it is less than 45 degrees past one. It pushes that
                    // wing away from itself.
                    float past = Mathf.Repeat(at - (angle + 45f), 90f);
                    float sign = past >= 45f ? 1f : -1f;
                    sum += sign * GalleryKit.Weight(driver);
                    if (sign > 0f) cw++; else ccw++;
                }
            bool servantPushes = T.Servant(now) == 2;
            if (servantPushes)
            {
                if (!pushedBack) { pushedBack = true; servantFrom = angle; }
                sum -= T.ServantWeight;
                ccw++;
            }
            else pushedBack = false;
            Pushers = cw + ccw - (servantPushes ? 1 : 0);
            Push = sum;
            float speed;
            if (cw + ccw == 0)
            {
                float rest = Mathf.Round(angle / 90f) * 90f;
                angle = Mathf.MoveTowardsAngle(angle, rest, settle * dt);
                angle = Mathf.Repeat(angle, 360f);
                return;
            }
            if (Mathf.Abs(sum) < .01f) speed = 0f;
            else
            {
                int n = Mathf.Clamp(sum > 0f ? cw : ccw, 1, T.DoorTurn.Length);
                speed = Mathf.Sign(sum) * 90f / T.DoorTurn[n - 1];
            }
            angle = Mathf.Repeat(angle + speed * dt, 360f);
        }

        // R1083 (12-18 Steam test): a client never judges, so where the door stood when the servant began pushing
        // (servantFrom) was never noted there: its grey servant stood round the door by the door's whole angle, not by the
        // turn since he began. A picture only (the host's door is what turns); with the dressing, PortraitGalleryG12Fx
        // poses him the same way.
        void FollowServant(double now)
        {
            bool pushes = T.Servant(now) == 2;
            if (pushes && !pushedBack) servantFrom = shown;
            pushedBack = pushes;
        }

        void Apply(float step)
        {
            delta = Quaternion.AngleAxis(step, transform.up);
            if (rotor == null) return;
            var turn = transform.rotation * Quaternion.Euler(0f, shown, 0f);
            if (Application.isPlaying && rotor.isKinematic) rotor.MoveRotation(turn);
            else rotor.transform.rotation = turn;
        }

        public Vector3 PointVelocity(Vector3 worldPoint) =>
            Vector3.Cross(transform.up * (rate * Mathf.Deg2Rad), worldPoint - transform.position);

        public Quaternion DeltaRotation => delta;

        // ------------------------------------------------------------------ online

        public int NetBytes => 2;

        public void WriteNet(ref NetBlock block) => block.Unit16(angle, 360f);

        public void ReadNet(ref NetBlock block) => angle = Mathf.Repeat(block.ReadUnit16(360f), 360f);

        // ------------------------------------------------------------------ pictures

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        // The bell rings a second before the servant pushes and while he does; the servant is in the passage's quarter.
        public void PosePicture(double time)
        {
            int s = T.Servant(time);
            if (bell != null)
            {
                var m = s >= 1 ? bellRinging : bellQuiet;
                if (m != null) bell.sharedMaterial = m;
                // R1083 (12-18 Steam test): in double - a float of the online clock (Steam's Unix seconds) steps every
                // 128 s: the bell stood still online.
                bell.transform.localRotation = Quaternion.Euler(0f, 0f, s >= 1 ? 25f * (float)Math.Sin(time * 20.0) : 0f);
            }
            if (servant == null) return;
            servant.gameObject.SetActive(s == 2);
            float yaw = Application.isPlaying ? shown - servantFrom : 0f;
            servant.localPosition = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 1.5f);
            servant.localRotation = Quaternion.Euler(0f, yaw - 90f, 0f);
        }
    }

    // ③ The restorer's seesaw plank (this object at the trestle's top in the bridge's frame: local +z along the way, east
    //    to west; the plank - a kinematic body - turns about local x, + = its west end down). The restorer (weight 3, a
    //    picture with a body) walks it on the clock; the characters on it add their weight times their place. It tips
    //    toward the heavier side at 6 degrees a second, at most 12.
    public sealed class SeesawPlank : MonoBehaviour, ISectionPart, ISectionNetPart, IMovingSurface, IRampartPreview, IGalleryPicture
    {
        [SerializeField] Rigidbody plank;
        [SerializeField] Transform restorer, brush;
        [SerializeField] float wide = T.SeeWide;

        float angle, rate, shown;
        Quaternion delta = Quaternion.identity;

        public float Angle => shown;
        public float Load { get; private set; }

        public void Configure(Rigidbody plankBody, Transform restorerFigure, Transform brushPicture, float width)
        {
            plank = plankBody;
            restorer = restorerFigure;
            brush = brushPicture;
            wide = width;
        }

        public void OnSection(PawnRushSection section)
        {
            angle = shown = T.SeesawAlone(ObstacleClock.Now);
            rate = 0f;
            Apply(ObstacleClock.Now, 0f);
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime, before = shown;
            double now = ObstacleClock.Now;
            if (ObstacleClock.Authority)
            {
                Load = Weighed();
                float target = Mathf.Clamp(T.SeeK * (T.RestorerWeight * T.Restorer(now) + Load), -T.SeeMax, T.SeeMax);
                angle = Mathf.MoveTowards(angle, target, T.SeeRate * dt);
                shown = angle;
            }
            else shown = Mathf.MoveTowards(shown, angle, 2f * T.SeeRate * dt);
            rate = (shown - before) / Mathf.Max(1e-4f, dt);
            Apply(now, shown - before);
        }

        // Each character's weight times where it stands along the plank (+ toward the west end).
        float Weighed()
        {
            if (plank == null) return 0f;
            float sum = 0f;
            var frame = plank.transform;
            foreach (var driver in YardKit.CharactersNear(frame.position + transform.up, T.SeeHalf + 1f))
            {
                if (driver.FollowTarget == null) continue;
                Vector3 local = frame.InverseTransformPoint(driver.FollowTarget.position);
                if (Mathf.Abs(local.x) > wide * .5f + .2f || Mathf.Abs(local.z) > T.SeeHalf || local.y < 0f || local.y > 2.2f) continue;
                sum += GalleryKit.Weight(driver) * local.z;
            }
            return sum;
        }

        void Apply(double time, float step)
        {
            delta = Quaternion.AngleAxis(step, transform.right);
            if (plank != null)
            {
                var turn = transform.rotation * Quaternion.Euler(shown, 0f, 0f);
                if (Application.isPlaying && plank.isKinematic) plank.MoveRotation(turn);
                else plank.transform.rotation = turn;
            }
            Pose(time);
        }

        void Pose(double time)
        {
            if (restorer != null) restorer.localPosition = new Vector3(restorer.localPosition.x, restorer.localPosition.y, T.RestorerStands(time));   // R1083 12-16
            if (brush == null) return;
            float k = (float)T.Mod(time, T.SeeCycle), end = T.RestorerPaint;
            bool painting = k < end || (k >= end + T.SeeL / T.RestorerV && k < 2f * end + T.SeeL / T.RestorerV);
            brush.gameObject.SetActive(painting);
        }

        public Vector3 PointVelocity(Vector3 worldPoint) =>
            Vector3.Cross(transform.right * (rate * Mathf.Deg2Rad), worldPoint - transform.position);

        public Quaternion DeltaRotation => delta;

        public int NetBytes => 2;

        public void WriteNet(ref NetBlock block) => block.Unit16(angle + T.SeeMax, 2f * T.SeeMax);

        public void ReadNet(ref NetBlock block) => angle = block.ReadUnit16(2f * T.SeeMax) - T.SeeMax;

        public void Preview(double time)
        {
            if (Application.isPlaying) return;
            shown = angle = T.SeesawAlone(time);
            Apply(time, 0f);
        }

        // For the checks: the plank at an angle (Edit mode).
        public void SetAngle(float degrees, double time)
        {
            shown = angle = Mathf.Clamp(degrees, -T.SeeMax, T.SeeMax);
            Apply(time, 0f);
        }

        void LateUpdate() => Pose(ObstacleClock.Now);

        public void PosePicture(double time) => Pose(time);
    }

    // ⑦ The portrait rooms (this object at the section's origin). Each of five partitions has two portraits of a size;
    //    one is a servants' hidden door, the other a chute's canvas - the section's seed says which (the same all round, on
    //    every PC). Both are only canvas: a body goes through. Once the hips are past the frame line (0.15 m into the
    //    partition), the PC that simulates them judges it: the hidden door swings open (for good - the light leaks into the
    //    room), the canvas tears and the box behind it lets go of its floor (for good) - 3.5 m down into the servants' way
    //    under that room, whose ladder comes back up through a hatch in the same room's floor.
    public sealed class PortraitRooms : MonoBehaviour, ISectionPart, ISectionNetPart, IGalleryPicture
    {
        [SerializeField] Collider[] boxFloors = new Collider[0];   // [partition * 2 + door]
        [SerializeField] GameObject[] canvases = new GameObject[0], torn = new GameObject[0], backWalls = new GameObject[0], lights = new GameObject[0];
        [SerializeField] Transform[] leaves = new Transform[0];
        [SerializeField] float floorY = 18.5f;
        [SerializeField] int salt = 1068;

        int[] door;
        bool[] opened, tornUp;

        public int Count => T.PartitionZ.Length;
        public int Door(int partition) { Ready(); return door[partition]; }
        public bool Opened(int partition) { Ready(); return opened[partition]; }
        public bool Torn(int partition) { Ready(); return tornUp[partition]; }
        public int Falls { get; private set; }
        public event Action<ICharacterDriver, int, bool> Judged;

        public void Configure(Collider[] floors, GameObject[] canvasPictures, GameObject[] tornPictures, GameObject[] chuteWalls, GameObject[] doorLights,
                              Transform[] doorLeaves, float floor)
        {
            boxFloors = floors;
            canvases = canvasPictures;
            torn = tornPictures;
            backWalls = chuteWalls;
            lights = doorLights;
            leaves = doorLeaves;
            floorY = floor;
        }

        void Awake() => Ready();

        void Ready()
        {
            if (door != null && door.Length == Count) return;
            door = new int[Count];
            opened = new bool[Count];
            tornUp = new bool[Count];
            Draw(1);
        }

        // Which portrait is the door at each partition (0 the west one, 1 the east one).
        public void Draw(int seed)
        {
            if (door == null || door.Length != Count) { door = new int[Count]; opened = new bool[Count]; tornUp = new bool[Count]; }
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            for (int p = 0; p < Count; p++) door[p] = (int)(rng.NextUInt() & 1u);
            Refresh();
        }

        public void OnSection(PawnRushSection section)
        {
            Ready();
            for (int p = 0; p < Count; p++) opened[p] = tornUp[p] = false;
            Draw(section.Seed);
            Falls = 0;
        }

        // For the pictures and the checks (Edit mode): a partition's door opened, its canvas torn.
        public void Pretend(int partition, bool doorOpened, bool canvasTorn)
        {
            Ready();
            opened[partition] = doorOpened;
            tornUp[partition] = canvasTorn;
            Refresh();
        }

        void Refresh()
        {
            for (int p = 0; p < Count; p++)
                for (int d = 0; d < 2; d++)
                {
                    int k = p * 2 + d;
                    bool isDoor = door[p] == d;
                    if (k < backWalls.Length && backWalls[k] != null) backWalls[k].SetActive(!isDoor);
                    if (k < boxFloors.Length && boxFloors[k] != null) boxFloors[k].enabled = isDoor || !tornUp[p];
                }
            PosePicture(0.0);
        }

        void FixedUpdate()
        {
            Ready();
            if (!ObstacleClock.Authority) return;
            for (int p = 0; p < Count; p++)
            {
                if (opened[p] && tornUp[p]) continue;
                for (int d = 0; d < 2; d++)
                {
                    bool isDoor = door[p] == d;
                    if (isDoor ? opened[p] : tornUp[p]) continue;
                    float x = T.DoorX(p, d), z = T.PartitionZ[p];
                    Vector3 centre = new Vector3(x, floorY + T.DoorTall * .5f, z + (T.FrameLine + T.PartT) * .5f);
                    Vector3 half = new Vector3(T.DoorW * .5f, T.DoorTall * .5f, (T.PartT - T.FrameLine) * .5f);
                    var inside = GalleryKit.InBox(transform.TransformPoint(centre), half, transform.rotation);
                    for (int i = 0; i < inside.Count; i++)
                    {
                        Vector3 hips = transform.InverseTransformPoint(inside[i].FollowTarget.position);
                        if (hips.z < z + T.FrameLine || Mathf.Abs(hips.x - x) > T.DoorW * .5f) continue;
                        if (isDoor) opened[p] = true;
                        else { tornUp[p] = true; Falls++; }
                        Judged?.Invoke(inside[i], p, isDoor);
                        Refresh();
                        break;
                    }
                }
            }
        }

        public int NetBytes => 2;

        public void WriteNet(ref NetBlock block)
        {
            Ready();
            int v = 0;
            for (int p = 0; p < Count; p++) v |= (opened[p] ? 1 : 0) << p | (tornUp[p] ? 1 : 0) << (p + 5);
            block.U16(v);
        }

        public void ReadNet(ref NetBlock block)
        {
            Ready();
            int v = block.ReadU16();
            bool changed = false;
            for (int p = 0; p < Count; p++)
            {
                bool o = (v >> p & 1) != 0, t = (v >> (p + 5) & 1) != 0;
                changed |= o != opened[p] || t != tornUp[p];
                opened[p] = o;
                tornUp[p] = t;
            }
            if (changed) Refresh();
        }

        public void PosePicture(double time)
        {
            if (door == null) return;
            for (int p = 0; p < Count; p++)
                for (int d = 0; d < 2; d++)
                {
                    int k = p * 2 + d;
                    bool isDoor = door[p] == d, done = isDoor ? opened[p] : tornUp[p];
                    // Both canvases look alike until one is judged: then the door's leaf (the same portrait) stands swung
                    // open into the next room, the chute's canvas hangs torn.
                    if (k < canvases.Length && canvases[k] != null) canvases[k].SetActive(!done);
                    if (k < torn.Length && torn[k] != null) torn[k].SetActive(!isDoor && tornUp[p]);
                    if (k < lights.Length && lights[k] != null) lights[k].SetActive(isDoor && opened[p]);
                    if (k < leaves.Length && leaves[k] != null) leaves[k].gameObject.SetActive(isDoor && opened[p]);
                }
        }
    }
}
