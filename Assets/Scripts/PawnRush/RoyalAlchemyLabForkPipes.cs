using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // ⑦ The pressure fork (왕실 연금술실, R1122 grey box v0.3, the catch-up stretch; the user picked "A 압력 갈래로" on 12-20
    // after "갈래 관 ... 뭘 해야 할 지 잘 모르고 무슨 목적인지 모를 것 같아"): four like steam-jump circles on the forked-pipe
    // landing and three on the cooling tank's lid, each on a branch of the forked pipe. Only one circle of each place has the
    // pressure (strong): it throws onto the gold ring (the tank's lid, then the receiving flask's landing). The others are
    // weak: they throw as high but only part of the way, so the pawn comes down past the floor into the store. Which one is
    // strong comes from the section's seed (OnSection: the same on every PC for the round; the C# draw is not the layout
    // script's Python one). What stays all round, seen from the landing and the lid: a weak circle that has thrown someone
    // has burst - its rim and branch scorched, steam leaking (grey smoke) - and a strong one that has thrown someone has a
    // gold rim. Online the host sends those (2 bytes: 7 circles x burst, gold).
    public sealed class ForkPipes : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        public static readonly int[] PerPlace = { 4, 3 };

        [SerializeField] SteamJump[] circles = new SteamJump[0];   // the landing's four (west to east), then the tank's three
        [SerializeField] Vector3[] shortTo = new Vector3[0];       // [circle]: where it throws when weak (in the air)
        [SerializeField] Renderer[] rims = new Renderer[0], branches = new Renderer[0];
        [SerializeField] GameObject[] leaks = new GameObject[0];
        [SerializeField] Material brass, copper, scorched, gold;
        [SerializeField] int salt = 1122;

        int[] strongOf;
        bool[] isBurst, isGold;

        public int Count => circles.Length;
        public SteamJump this[int k] => circles[k];
        public int StrongOf(int place) { Ready(); return strongOf[place]; }
        public bool Burst(int k) { Ready(); return isBurst[k]; }
        public bool Gold(int k) { Ready(); return isGold[k]; }
        // The place (0 the landing, 1 the tank's lid) of circle k, and the circle number of a place's i-th.
        public static int PlaceOf(int k) => k < PerPlace[0] ? 0 : 1;
        public static int CircleOf(int place, int i) => place == 0 ? i : PerPlace[0] + i;

        public void Configure(SteamJump[] all, Vector3[] weakTo, Renderer[] rimRenderers, Renderer[] branchPipes, GameObject[] leak,
                              Material plain, Material pipe, Material dark, Material shine)
        {
            circles = all; shortTo = weakTo; rims = rimRenderers; branches = branchPipes; leaks = leak;
            brass = plain; copper = pipe; scorched = dark; gold = shine;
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
            if (strongOf != null) return;
            strongOf = new int[PerPlace.Length];
            isBurst = new bool[circles.Length];
            isGold = new bool[circles.Length];
            Draw(1);
        }

        // The strong circle of each place from a seed; every other circle of the place is weak.
        public void Draw(int seed)
        {
            if (strongOf == null) Ready();
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            int k = 0;
            for (int place = 0; place < PerPlace.Length; place++)
            {
                strongOf[place] = rng.Next(PerPlace[place]);
                for (int i = 0; i < PerPlace[place]; i++, k++)
                    if (k < circles.Length && circles[k] != null)
                        circles[k].Aim(i != strongOf[place], k < shortTo.Length ? shortTo[k] : circles[k].Landing);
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
            if (k < 0) return;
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

        void Show()
        {
            for (int k = 0; k < circles.Length; k++)
            {
                if (k < rims.Length && rims[k] != null) rims[k].sharedMaterial = isBurst[k] ? scorched : isGold[k] ? gold : brass;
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
