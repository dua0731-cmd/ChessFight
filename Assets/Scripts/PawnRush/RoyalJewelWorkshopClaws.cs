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
        // ------------------------------------------------------------------ ① the west row: the raw-stone claws
        // R1123 after the user's first run (12-20: "흔들 체가 ㄴ 자로 아래구간 왼쪽구간 동시에 나와 지루함 왼쪽구간 다른 레벨 제안줘",
        // then "1번 추천대로"): the west row's sieves are gone; a causeway (CauseX0..CauseX1) runs north along raw-stone heap
        // 1 beside dust pit 2, a small pile of raw stones on it under each of three claws. Each claw hangs from a gantry over
        // its pile and works on its own round (ClawT, ClawAt apart): it comes over the pile, lowers with its jaws opening and
        // a red mark on the floor (the warning, ClawIn..ClawWarnEnd), drops, shuts (ClawShut: whoever stands within ClawGrabR
        // of the pile is caught with the stones), lifts, swings west over the pit and lets go (ClawLet). Caught: dropped into
        // the pit, walk back up its ramp to the row's start. The pictures follow the clock on every PC (no bytes online);
        // the catch is judged and carried only where the characters are simulated (ObstacleClock.Authority).
        public const float CauseX0 = -25f, CauseX1 = -23f, ClawX = -24f, ClawDropX = -28.5f, ClawRailY = 8.5f;
        public const float ClawHigh = 6f, ClawWarnY = 4.4f, ClawLowY = 2f, ClawHang = 1f, ClawGrabR = 1.1f, ClawJaw = 1.3f;
        public const float ClawT = 9f, ClawIn = 1f, ClawWarnEnd = 2.5f, ClawDownEnd = 2.85f, ClawShut = 3.15f, ClawUpEnd = 4f,
                           ClawOutEnd = 5.2f, ClawLet = 5.5f, ClawOpenEnd = 5.9f;
        public static readonly float[] ClawZ = { 16f, 21.5f, 27f }, ClawAt = { 0f, 3f, 6f };

        public static float ClawU(int k, double t) => (float)Mod(t + ClawAt[k], ClawT);
        public static long ClawRound(int k, double t) => (long)Math.Floor((t + ClawAt[k]) / ClawT);

        // Where claw k's hub is (x, y; its z is ClawZ[k]).
        public static Vector2 ClawHub(int k, double t)
        {
            float u = ClawU(k, t);
            if (u < ClawIn) return new Vector2(Mathf.Lerp(ClawDropX, ClawX, Ease(u / ClawIn)), ClawHigh);
            if (u < ClawWarnEnd) return new Vector2(ClawX, Mathf.Lerp(ClawHigh, ClawWarnY, Ease((u - ClawIn) / (ClawWarnEnd - ClawIn))));
            if (u < ClawDownEnd) return new Vector2(ClawX, Mathf.Lerp(ClawWarnY, ClawLowY, (u - ClawWarnEnd) / (ClawDownEnd - ClawWarnEnd)));
            if (u < ClawShut) return new Vector2(ClawX, ClawLowY);
            if (u < ClawUpEnd) return new Vector2(ClawX, Mathf.Lerp(ClawLowY, ClawHigh, Ease((u - ClawShut) / (ClawUpEnd - ClawShut))));
            if (u < ClawOutEnd) return new Vector2(Mathf.Lerp(ClawX, ClawDropX, Ease((u - ClawUpEnd) / (ClawOutEnd - ClawUpEnd))), ClawHigh);
            return new Vector2(ClawDropX, ClawHigh);
        }

        // How open claw k's jaws are: 0 shut, 1 open.
        public static float ClawOpen(int k, double t)
        {
            float u = ClawU(k, t);
            if (u < ClawIn) return 0f;
            if (u < ClawIn + .5f) return Ease((u - ClawIn) / .5f);
            if (u < ClawDownEnd) return 1f;
            if (u < ClawShut) return 1f - Ease((u - ClawDownEnd) / (ClawShut - ClawDownEnd));
            if (u < ClawLet) return 0f;
            if (u < ClawOpenEnd) return Mathf.Sin(Mathf.PI * (u - ClawLet) / (ClawOpenEnd - ClawLet));
            return 0f;
        }

        // The red mark on the floor under it: from when it starts down until its jaws are shut.
        public static bool ClawWarn(int k, double t) { float u = ClawU(k, t); return u >= ClawIn && u < ClawShut; }

        // A stone (and whoever it caught) in its jaws.
        public static bool ClawHolds(int k, double t) { float u = ClawU(k, t); return u >= ClawShut && u < ClawLet; }
    }

    // ① One raw-stone claw: its trolley along the gantry, its rope, its hub, three jaws, the stone it carries and its red
    //    mark on the floor, posed from the clock; on the authority, whoever stands at its pile when it shuts is carried in
    //    its jaws until it lets go over the pit. This object sits at the workshop's origin (its frame).
    public sealed class RawStoneClaw : MonoBehaviour, IWorkshopPicture
    {
        [SerializeField] int index;
        [SerializeField] Transform trolley, rope, hub, stone, mark;
        [SerializeField] Transform[] jaws = new Transform[0];

        readonly List<(ICharacterDriver driver, IMachineCarry carry)> caught = new List<(ICharacterDriver, IMachineCarry)>();
        long caughtRound = long.MinValue;

        public int Index => index;
        public int Caught { get; private set; }
        public int Dropped { get; private set; }
        public event Action<ICharacterDriver> Took;

        public void Configure(int claw, Transform trolleyPicture, Transform ropePicture, Transform hubPicture, Transform[] jawPictures,
                              Transform stonePicture, Transform markPicture)
        {
            index = claw;
            trolley = trolleyPicture;
            rope = ropePicture;
            hub = hubPicture;
            jaws = jawPictures;
            stone = stonePicture;
            mark = markPicture;
        }

        // Where whoever is caught hangs at t (the frame's): under the hub.
        public Vector3 Hang(double t)
        {
            Vector2 h = T.ClawHub(index, t);
            return new Vector3(h.x, h.y - T.ClawHang, T.ClawZ[index]);
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            float dt = Time.fixedDeltaTime;
            var frame = transform;
            if (T.ClawHolds(index, now) && caughtRound != T.ClawRound(index, now))
            {
                caughtRound = T.ClawRound(index, now);
                Vector3 centre = frame.TransformPoint(new Vector3(T.ClawX, B.YardY + 1.1f, T.ClawZ[index]));
                foreach (var driver in WorkshopReach.Drivers(centre, new Vector3(T.ClawGrabR, 1.1f, T.ClawGrabR), frame.rotation))
                {
                    var c = driver as Component;
                    var carry = c != null ? c.GetComponentInParent<IMachineCarry>() : null;
                    Caught++;
                    Took?.Invoke(driver);
                    if (carry != null) caught.Add((driver, carry));
                    else WorkshopReach.Throw(driver, frame.TransformPoint(new Vector3(T.ClawDropX, -T.PitKill, T.ClawZ[index])), frame.TransformDirection(Vector3.left), .5f);
                }
            }
            if (caught.Count == 0) return;
            if (!T.ClawHolds(index, now))
            {
                foreach (var one in caught)
                    if (!(one.carry is UnityEngine.Object o) || o != null) { one.carry.Drop(Vector3.zero); Dropped++; }
                caught.Clear();
                return;
            }
            Vector3 at = Hang(now), next = Hang(now + dt), vel = (next - at) / Mathf.Max(1e-4f, dt);
            for (int i = 0; i < caught.Count; i++)
            {
                var one = caught[i];
                if (one.carry is UnityEngine.Object o && o == null) continue;
                Vector3 spread = new Vector3(0f, 0f, (i - (caught.Count - 1) * .5f) * .5f);
                one.carry.Carry(frame.TransformPoint(next + spread), frame.TransformDirection(vel), frame.TransformDirection(Vector3.forward), 0f);
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            Vector2 h = T.ClawHub(index, time);
            float z = T.ClawZ[index];
            if (trolley != null) trolley.localPosition = new Vector3(h.x, T.ClawRailY - .25f, z);
            if (rope != null)
            {
                float top = T.ClawRailY - .5f, length = Mathf.Max(.05f, top - h.y);
                rope.localPosition = new Vector3(h.x, h.y + length * .5f, z);
                rope.localScale = new Vector3(.08f, length, .08f);
            }
            if (hub != null) hub.localPosition = new Vector3(h.x, h.y, z);
            float open = T.ClawOpen(index, time);
            for (int j = 0; j < jaws.Length; j++)
                if (jaws[j] != null) jaws[j].localRotation = Quaternion.Euler(0f, j * 120f, 0f) * Quaternion.Euler(-Mathf.Lerp(-6f, 38f, open), 0f, 0f);
            if (stone != null) stone.gameObject.SetActive(T.ClawHolds(index, time));
            if (mark != null) mark.gameObject.SetActive(T.ClawWarn(index, time));
        }
    }
}
