using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // ⑦ The pressure fork (왕실 연금술실, R1122 grey box v0.3, the catch-up stretch; the user picked "A 압력 갈래로" on 12-20
    // after "갈래 관 ... 뭘 해야 할 지 잘 모르고 무슨 목적인지 모를 것 같아"): four like steam-jump circles on the forked-pipe
    // landing, each on a branch of the forked pipe, then three on the cooling tank's lid. The others are weak: they throw as high
    // but only part of the way, so the pawn comes down past the floor into the store.
    // The landing: only one circle has the pressure (strong) and throws onto the lid's gold ring. Which one comes from the
    // section's seed (OnSection: the same on every PC for the round). What stays all round, seen from the landing and the lid:
    // a weak circle that has thrown someone has burst - its rim and branch scorched, steam leaking (grey smoke) - and a
    // strong one that has thrown someone is gold. Online the host sends those (2 bytes: 7 circles x burst, gold).
    // The lid (v0.4, 12-28; the user: "난이도는 좀 있으면서 어디로 가는지는 명확하게"): no second riddle. The pressure moves to another
    // circle at every throw, and TankTell s before it the one it goes to shows itself (all gold, tall steam): be on it in
    // time, with everybody else. A function of the seed and the clock's count of the throws, so it needs no bytes.
    public sealed class ForkPipes : MonoBehaviour, ISectionPart, ISectionNetPart, IAlchemyPicture
    {
        public static readonly int[] PerPlace = { 4, 3 };

        [SerializeField] SteamJump[] circles = new SteamJump[0];   // the landing's four (west to east), then the lid's three
        [SerializeField] Vector3[] shortTo = new Vector3[0];       // [circle]: where it throws when weak (in the air)
        [SerializeField] Renderer[] rims = new Renderer[0], discs = new Renderer[0], branches = new Renderer[0];
        [SerializeField] GameObject[] leaks = new GameObject[0];
        [SerializeField] Material plain, copper, scorched, gold, throws;
        [SerializeField] int salt = 1122;

        bool ready;
        int strong;          // of the landing's four
        uint lidSeed;
        bool[] isBurst, isGold;

        public int Count => circles.Length;
        public SteamJump this[int k] => circles[k];
        // The landing's strong circle (0 - 3), and the lid's (0 - 2) at the throw that is the clock's `fire`-th.
        public int Strong { get { Ready(); return strong; } }

        public int LidStrong(long fire)
        {
            Ready();
            long block = fire >= 0 ? fire / 3 : (fire - 2) / 3;
            int i = (int)(fire - block * 3);
            // Three throws, three circles in some order; never the same one twice running (the first two change places if the
            // first is the one before's last: the last one never moves).
            Order(block, out int a, out int b, out int c);
            Order(block - 1, out _, out _, out int before);
            if (a == before) (a, b) = (b, a);
            return i == 0 ? a : i == 1 ? b : c;
        }

        void Order(long block, out int a, out int b, out int c)
        {
            var rng = new SeededRandom(SeededSchedule.Hash(lidSeed, unchecked((uint)block)));
            a = rng.Next(3);
            b = (a + 1 + rng.Next(2)) % 3;
            c = 3 - a - b;
        }
        public bool Burst(int k) { Ready(); return isBurst[k]; }
        public bool Gold(int k) { Ready(); return isGold[k]; }
        // The place (0 the landing, 1 the tank's lid) of circle k, and the circle number of a place's i-th.
        public static int PlaceOf(int k) => k < PerPlace[0] ? 0 : 1;
        public static int CircleOf(int place, int i) => place == 0 ? i : PerPlace[0] + i;

        public void Configure(SteamJump[] all, Vector3[] weakTo, Renderer[] rimRenderers, Renderer[] discRenderers, Renderer[] branchPipes, GameObject[] leak,
                              Material plainRim, Material pipe, Material dark, Material shine, Material plainDisc)
        {
            circles = all; shortTo = weakTo; rims = rimRenderers; discs = discRenderers; branches = branchPipes; leaks = leak;
            plain = plainRim; copper = pipe; scorched = dark; gold = shine; throws = plainDisc;
        }

        void Awake()
        {
            Ready();
            foreach (var c in circles)
                if (c != null) c.Fired += OnFired;
        }

        void OnDestroy()
        {
            foreach (var c in circles)
                if (c != null) c.Fired -= OnFired;
        }

        void Ready()
        {
            if (ready) return;
            ready = true;
            isBurst = new bool[circles.Length];
            isGold = new bool[circles.Length];
            Draw(1);
        }

        // The landing's strong circle and the order of the lid's from a seed; every other circle of the landing is weak.
        public void Draw(int seed)
        {
            Ready();
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            strong = rng.Next(PerPlace[0]);
            lidSeed = rng.NextUInt();
            for (int k = 0; k < circles.Length; k++)
            {
                if (circles[k] == null) continue;
                int i = k - PerPlace[0];
                circles[k].Aim(i >= 0 || k != strong, k < shortTo.Length ? shortTo[k] : circles[k].Landing);
                circles[k].WeakAt = i >= 0 ? fire => LidStrong(fire) != i : (System.Func<long, bool>)null;
            }
        }

        public void OnSection(PawnRushSection section)
        {
            Ready();
            Draw(section.Seed);
            for (int k = 0; k < circles.Length; k++) isBurst[k] = isGold[k] = false;
            Show();
        }

        void OnFired(SteamJump circle, int thrown)
        {
            if (thrown <= 0 || !ObstacleClock.Authority) return;
            int k = System.Array.IndexOf(circles, circle);
            if (k < 0 || k >= PerPlace[0]) return;   // (the lid's change at every throw: nothing to remember)
            if (circle.Weak) isBurst[k] = true;
            else isGold[k] = true;
            Show();
        }

        // For the validation's pictures: as if the round had gone on a while.
        public void PretendForPicture(int k, bool wasBurst, bool wasGold)
        {
            Ready();
            isBurst[k] = wasBurst;
            isGold[k] = wasGold;
            Show();
        }

        void Update() => PosePicture(ObstacleClock.Now);

        // Its rim, and all of it gold where it is known to carry over.
        void Dress(int k, Material rim, bool shines)
        {
            if (k < rims.Length && rims[k] != null && rims[k].sharedMaterial != rim) rims[k].sharedMaterial = rim;
            var disc = shines ? gold : throws;
            if (k < discs.Length && discs[k] != null && discs[k].sharedMaterial != disc) discs[k].sharedMaterial = disc;
        }

        // The lid's circle that throws next, gold from TankTell s before until it has thrown.
        public void PosePicture(double time)
        {
            Ready();
            for (int k = PerPlace[0]; k < circles.Length; k++)
            {
                if (circles[k] == null) continue;
                var c = circles[k];
                long next = c.NextFire(time);
                bool shines = c.Telling(time) && !c.WeakOn(next) || RoyalAlchemyLabTimes.SinceFire(c.Period, c.Phase, time) < SteamJump.Burst && !c.WeakOn(next - 1);
                Dress(k, shines ? gold : plain, shines);
            }
        }

        void Show()
        {
            for (int k = 0; k < circles.Length && k < PerPlace[0]; k++)
            {
                if (circles[k] != null) circles[k].Spent = isBurst[k];
                Dress(k, isBurst[k] ? scorched : isGold[k] ? gold : plain, isGold[k]);
                if (k < branches.Length && branches[k] != null) branches[k].sharedMaterial = isBurst[k] ? scorched : copper;
                if (k < leaks.Length && leaks[k] != null && leaks[k].activeSelf != isBurst[k]) leaks[k].SetActive(isBurst[k]);
            }
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => 2;

        public void WriteNet(ref NetBlock block)
        {
            Ready();
            int burst = 0, shine = 0;
            for (int k = 0; k < circles.Length && k < 7; k++)
            {
                if (isBurst[k]) burst |= 1 << k;
                if (isGold[k]) shine |= 1 << k;
            }
            block.U8(burst);
            block.U8(shine);
        }

        // Not the host: the host's traces, for the pictures (a new round there clears them here).
        public void ReadNet(ref NetBlock block)
        {
            Ready();
            int burst = block.ReadU8(), shine = block.ReadU8();
            bool changed = false;
            for (int k = 0; k < circles.Length && k < 7; k++)
            {
                bool s = (burst & (1 << k)) != 0, g = (shine & (1 << k)) != 0;
                if (s != isBurst[k] || g != isGold[k]) changed = true;
                isBurst[k] = s;
                isGold[k] = g;
            }
            if (changed) Show();
        }
    }
}
