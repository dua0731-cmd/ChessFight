using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // ⑥ ⑦ The two prisms (왕실 세공실, R1123 design v0.1, the catch-up stretch). A prism splits its light into three alike
    // branches; each runs along the floor into a gold ring (the mouths: three across the polishing strip's north end,
    // three down the north shelf's west part - R1123 after the user's 12-20 shot, "어디를 타야 할 지 이건 뭐지": the jewels'
    // own ring, no doorways), rises there and goes straight on, beside the other two, to an alike gold catching frame on
    // the next level's lip ahead. One frame of each prism has its latch on - from the section's seed, the same on every
    // PC. Stepping into the right ring puts one on the next level (the shelf; the crown stand); stepping into another puts
    // one in its frame, and TipS later the frame tips outward and pours one into the gap below (the 8 m rule) - back at
    // the checkpoint before that prism. A tipped frame hangs dark for the rest of the round and the right frame's tip lamp
    // is lit once someone has landed through it. A tipped frame's branch goes out with it (R1123 12-25, the user: "먼저 간
    // 사람이 빛 3구간에서 잘못 된 길로 갈 경우 이런 경우는 빛을 끄게 해"; drawn by RoyalJewelWorkshopLight): its ring carries nobody
    // any more and whoever was on it drops. Every PC knows it from the 'tipped' bit, nothing more is sent. The branch carries its rider there along the light (LightRides, R1123
    // after the user's first run, 12-20: no teleport; sprinting and shoving as on the jewels' lights). Who rode what is
    // judged only by the PC that simulates the characters (ObstacleClock.Authority) and sent in 1 byte (six frames'
    // 'tipped', two prisms' 'lit'). This object sits at the workshop's origin (its frame).
    public sealed class PrismFrames : MonoBehaviour, ISectionPart, ISectionNetPart, IWorkshopPicture
    {
        public const int PerPrism = 3, Frames = 6, BarsPerFrame = 4;
        public const float TipDeg = 70f, MouthW = 1.3f, MouthDepth = 1.3f;   // a ring's inside (T.RingD less its gold)

        [SerializeField] Vector3[] mouths = new Vector3[0];      // [k]: the floor point in the middle of branch k's ring
        [SerializeField] float[] mouthYaw = new float[0];        // [prism]: the way its branches go on from their rings
        [SerializeField] Vector3[] floors = new Vector3[0];      // [k]: the middle of frame k's floor (its top)
        [SerializeField] Vector3[] outward = new Vector3[0];     // [k]: the way frame k tips
        [SerializeField] Vector3[] landings = new Vector3[0];    // [k]: where branch k puts a rider when it is the right one
        [SerializeField] float[] landingYaw = new float[0];      // [prism]: the way on from its landings
        [SerializeField] Collider[] frameFloors = new Collider[0];
        [SerializeField] Transform[] frames = new Transform[0];  // [k]: the frame's picture, pivoting on the lip
        [SerializeField] Renderer[] bars = new Renderer[0];      // [k * BarsPerFrame + i]: the frame's gold (dark once tipped)
        [SerializeField] Renderer[] lamps = new Renderer[0];     // [k]: the tip lamp
        [SerializeField] Material gold, dark, lampOn, lampOff;
        [SerializeField] int salt = 1123;

        int[] rightOf;
        readonly bool[] tipped = new bool[Frames];
        readonly bool[] lit = new bool[2];
        readonly List<KeyValuePair<int, double>> pending = new List<KeyValuePair<int, double>>();
        readonly Dictionary<ICharacterDriver, double> held = new Dictionary<ICharacterDriver, double>();
        readonly Dictionary<ICharacterDriver, int> riding = new Dictionary<ICharacterDriver, int>();
        readonly List<ICharacterDriver> leaving = new List<ICharacterDriver>();
        LightRides rides;
        bool shown;

        LightRides Rides => rides != null ? rides : (rides = GetComponent<LightRides>());

        public int Count => mouths.Length;
        public int RightOf(int prism) { Ready(); return rightOf[prism]; }
        public bool Tipped(int k) => tipped[k];
        public bool Lit(int prism) => lit[prism];
        public Vector3 Landing(int k) => landings[k];
        public Vector3 FrameFloor(int k) => floors[k];
        public Vector3 Outward(int k) => outward[k];
        public Collider FloorCollider(int k) => frameFloors[k];
        public int RightRides { get; private set; }
        public int WrongRides { get; private set; }
        public int TipPushes { get; private set; }
        public int LetGo { get; private set; }

        public void Configure(Vector3[] doorways, float[] doorwayYaw, Vector3[] frameFloorTops, Vector3[] tipWays, Vector3[] rightLandings, float[] landingFacing,
                              Collider[] floorColliders, Transform[] framePictures, Renderer[] frameBars, Renderer[] tipLamps,
                              Material goldFrame, Material darkFrame, Material lampLit, Material lampDark)
        {
            mouths = doorways;
            mouthYaw = doorwayYaw;
            floors = frameFloorTops;
            outward = tipWays;
            landings = rightLandings;
            landingYaw = landingFacing;
            frameFloors = floorColliders;
            frames = framePictures;
            bars = frameBars;
            lamps = tipLamps;
            gold = goldFrame;
            dark = darkFrame;
            lampOn = lampLit;
            lampOff = lampDark;
        }

        void Awake() => Ready();

        void OnEnable()
        {
            if (shown || Rides == null) return;
            for (int k = 0; k < mouths.Length && k < Frames; k++)
            {
                var c = Corners(k, false);
                Rides.Show(new[] { c[0], c[1] });
            }
            shown = true;
        }

        // Branch k's way (the frame's, at the hips' height, RideUp over the light's line): from where the light rises in its
        // ring straight along the light to the middle of its frame, then up over the frame's wall and down onto the landing
        // (the right branch; `spread` metres aside) or down into the frame (another).
        public Vector3[] Corners(int k, bool right, float spread = 0f)
        {
            Vector3 door = mouths[k] + Vector3.up * (T.JewelUp + T.RideUp), mid = floors[k] + Vector3.up * (1.2f + T.RideUp);
            if (!right) return new[] { door, mid, floors[k] - outward[k] * .1f + Vector3.up * T.HipsUp };
            var facing = Quaternion.Euler(0f, landingYaw[k / PerPrism], 0f);
            Vector3 over = floors[k] - outward[k] * (B.CatchOut * .5f + .1f) + Vector3.up * (B.CatchWallH + T.HipsUp + .3f);
            return new[] { door, mid, over, landings[k] + facing * new Vector3(spread, 0f, 0f) + Vector3.up * T.HipsUp };
        }

        void Ready()
        {
            if (rightOf != null) return;
            rightOf = new int[2];
            Draw(1);
        }

        // The right frame of each prism from a seed.
        public void Draw(int seed)
        {
            if (rightOf == null) rightOf = new int[2];
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            for (int p = 0; p < 2; p++) rightOf[p] = rng.Next(T.Branches[p]);
        }

        public void OnSection(PawnRushSection section)
        {
            Ready();
            Draw(section.Seed);
            Clear();
        }

        public void Clear()
        {
            for (int k = 0; k < Frames; k++) tipped[k] = false;
            lit[0] = lit[1] = false;
            pending.Clear();
            held.Clear();
            riding.Clear();
            for (int k = 0; k < frameFloors.Length; k++)
                if (frameFloors[k] != null) frameFloors[k].enabled = true;
        }

        // Branch k's ring as an overlap box (centre, half size, turn; this object's frame).
        public void Mouth(int k, out Vector3 centre, out Vector3 half, out Quaternion turn)
        {
            turn = Quaternion.Euler(0f, mouthYaw[k / PerPrism], 0f);
            centre = mouths[k] + Vector3.up * ((T.MouthLow + T.MouthHigh) * .5f);
            half = new Vector3(MouthW * .5f - .05f, (T.MouthHigh - T.MouthLow) * .5f, MouthDepth * .5f);
        }

        void FixedUpdate()
        {
            for (int k = 0; k < frameFloors.Length && k < Frames; k++)
                if (frameFloors[k] != null) frameFloors[k].enabled = !tipped[k];
            if (!ObstacleClock.Authority) { drewOnly = true; return; }
            double now = ObstacleClock.Now;
            if (drewOnly) { drewOnly = false; TakeOver(now); }
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (now < pending[i].Value) continue;
                int k = pending[i].Key;
                pending.RemoveAt(i);
                Tip(k);
            }
            // A branch that is out: whoever is still on it drops, and nobody more is carried.
            foreach (var on in riding) if (tipped[on.Value]) leaving.Add(on.Key);
            foreach (var driver in leaving) if (!Rides.LetGo(driver)) riding.Remove(driver); else LetGo++;
            leaving.Clear();
            for (int k = 0; k < mouths.Length && k < Frames; k++)
            {
                if (tipped[k]) continue;
                Mouth(k, out Vector3 centre, out Vector3 half, out Quaternion turn);
                var inside = WorkshopReach.Drivers(transform.TransformPoint(centre), half, transform.rotation * turn);
                if (inside.Count == 0) continue;
                var list = new List<ICharacterDriver>(inside);
                foreach (var driver in list)
                {
                    if (held.TryGetValue(driver, out double until) && now < until) continue;
                    if (Rides != null && (Rides.IsRiding(driver) || Rides.Used(driver, LightRides.JewelLights + k))) continue;
                    held[driver] = now + T.Hold;
                    Ride(k, driver, now);
                }
            }
        }

        void Ride(int k, ICharacterDriver driver, double now)
        {
            int prism = k / PerPrism;
            bool right = k % PerPrism == RightOf(prism);
            if (Rides != null && Rides.Begin(driver, new LightRides.Way(Corners(k, right, (RightRides % 3 - 1) * .8f)), (d, landed) => Landed(k, d, landed)))
            {
                riding[driver] = k;
                return;
            }
            // Cannot be carried through the air: put there at once (the grey box's first way).
            var facing = Quaternion.Euler(0f, landingYaw[prism], 0f);
            if (right)
            {
                Vector3 at = landings[k] + facing * new Vector3((RightRides % 3 - 1) * .8f, 0f, 0f);
                driver.Teleport(transform.TransformPoint(at), transform.rotation * facing);
                lit[prism] = true;
                RightRides++;
                return;
            }
            // Into the frame: it tips TipS later (at once if it already hangs tipped: no floor there now).
            driver.Teleport(transform.TransformPoint(floors[k] - outward[k] * .1f), transform.rotation * Quaternion.LookRotation(outward[k], Vector3.up));
            WrongRides++;
            double at2 = now + (tipped[k] ? .05 : T.TipS);
            foreach (var p in pending)
                if (p.Key == k && p.Value >= now) return;
            pending.Add(new KeyValuePair<int, double>(k, at2));
        }

        // A branch's ride ended: on the landing (the right one lights its lamp) or in a wrong frame (which tips TipS later);
        // out of the light on the way, nothing.
        void Landed(int k, ICharacterDriver driver, bool landed)
        {
            double now = ObstacleClock.Now;
            held[driver] = now + T.Hold;
            riding.Remove(driver);
            if (!landed) return;
            int prism = k / PerPrism;
            if (k % PerPrism == RightOf(prism))
            {
                lit[prism] = true;
                RightRides++;
                Rides.Arrived(driver, LightRides.JewelLights + k);
                return;
            }
            WrongRides++;
            double at = now + (tipped[k] ? .05 : T.TipS);
            foreach (var p in pending)
                if (p.Key == k && p.Value >= now) return;
            pending.Add(new KeyValuePair<int, double>(k, at));
        }

        // The host left and this PC judges from now on (12-26): which frames were about to tip was known only to the host, so
        // whoever stands in a wrong one that still hangs level would have stood there for good. It tips TipS from now.
        bool drewOnly;
        void TakeOver(double now)
        {
            for (int k = 0; k < floors.Length && k < Frames; k++)
            {
                if (tipped[k] || k % PerPrism == RightOf(k / PerPrism)) continue;
                Vector3 centre = transform.TransformPoint(floors[k] + Vector3.up * 1.1f);
                if (WorkshopReach.Drivers(centre, new Vector3(1.1f, 1f, .6f), transform.rotation * Quaternion.LookRotation(outward[k], Vector3.up)).Count > 0)
                    pending.Add(new KeyValuePair<int, double>(k, now + T.TipS));
            }
        }

        // The frame tips: its floor goes and whoever is in it is pushed out over the gap.
        void Tip(int k)
        {
            tipped[k] = true;
            if (k < frameFloors.Length && frameFloors[k] != null) frameFloors[k].enabled = false;
            var turn = Quaternion.LookRotation(outward[k], Vector3.up);
            Vector3 centre = transform.TransformPoint(floors[k] + Vector3.up * 1.1f);
            foreach (var driver in WorkshopReach.Drivers(centre, new Vector3(1.4f, 1.2f, .8f), transform.rotation * turn))
            {
                var hits = (driver as Component)?.GetComponentInParent<IHitReceiver>();
                if (hits == null) continue;
                hits.ApplyHit(transform.TransformDirection(outward[k] * T.TipPush + Vector3.down), T.TipKnock, 0f, true);
                TipPushes++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            for (int k = 0; k < frames.Length && k < Frames; k++)
            {
                if (frames[k] != null)
                    frames[k].localRotation = tipped[k] ? Quaternion.AngleAxis(TipDeg, Vector3.Cross(Vector3.up, outward[k])) : Quaternion.identity;
                for (int i = k * BarsPerFrame; i < (k + 1) * BarsPerFrame && i < bars.Length; i++)
                    if (bars[i] != null) bars[i].sharedMaterial = tipped[k] ? dark : gold;
                bool shine = lit[k / PerPrism] && k % PerPrism == RightOf(k / PerPrism);
                if (k < lamps.Length && lamps[k] != null) lamps[k].sharedMaterial = shine ? lampOn : lampOff;
            }
        }

        // Edit mode only (the validation's pictures): a round as if under way.
        public void PretendForPicture(bool[] tippedFrames, bool[] litPrisms)
        {
            if (Application.isPlaying) return;
            for (int k = 0; k < Frames; k++) tipped[k] = tippedFrames != null && k < tippedFrames.Length && tippedFrames[k];
            for (int p = 0; p < 2; p++) lit[p] = litPrisms != null && p < litPrisms.Length && litPrisms[p];
            for (int k = 0; k < frameFloors.Length && k < Frames; k++)
                if (frameFloors[k] != null) frameFloors[k].enabled = !tipped[k];
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => 1;

        public void WriteNet(ref NetBlock block)
        {
            int bits = 0;
            for (int k = 0; k < Frames; k++) if (tipped[k]) bits |= 1 << k;
            if (lit[0]) bits |= 1 << 6;
            if (lit[1]) bits |= 1 << 7;
            block.U8(bits);
        }

        // Not the host: the host's frames, for the pictures and the floors (a new round there clears them here).
        public void ReadNet(ref NetBlock block)
        {
            int bits = block.ReadU8();
            for (int k = 0; k < Frames; k++) tipped[k] = (bits & (1 << k)) != 0;
            lit[0] = (bits & (1 << 6)) != 0;
            lit[1] = (bits & (1 << 7)) != 0;
        }
    }
}
