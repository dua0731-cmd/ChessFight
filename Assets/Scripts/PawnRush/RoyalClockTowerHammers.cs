using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush
{
    // ④ The noon chime hammers over the bell well at the tower's top (왕실 시계탑, R1078 design v0.2 ④, the catch-up
    // stretch; R1082 grey box). The well is crossed northward in five rows; each row is two hammer levers side by side
    // (west, east), pivoted on the beam behind (their south end), their heads over the chime bells by the beam ahead. They
    // look the same; in each row one is the noon song's first note and the ringer set its catch shallow. Once someone's
    // feet are past its middle (LeverTrip from the pivot; a step onto its root tells nothing), LeverSettle later the
    // catch slips: the hammer swings down onto its bell (LeverSwing) - its collider is gone for the rest of the round, so
    // whoever was on it drops into the net over the bell loft (a KillVolume with a 3.5 s delay: back on the beam he stood
    // on). From then on it lies on its bell for everyone to see; the good lever, once crossed (its north end stood on),
    // shows its brass catch gold. Which is which comes from the section's seed (OnSection): the same for the whole round
    // on every PC. The C# draw (SeededRandom) is not the layout script's Python one.
    // Who stands where is judged only by the PC that simulates the characters (ObstacleClock.Authority); the levers' state
    // goes to the others in NetBytes (3 bytes: a lever's 'struck' and 'crossed' bits, ten levers) for the pictures and the
    // colliders.
    public sealed class ChimeHammers : MonoBehaviour, ISectionPart, ISectionNetPart, ITowerPicture
    {
        [SerializeField] Transform[] pivots = new Transform[0];     // [row * 2 + side]: the lever's axle at its south end (it turns about local x)
        [SerializeField] Collider[] levers = new Collider[0];       // [row * 2 + side]
        [SerializeField] Renderer[] catches = new Renderer[0];      // [row * 2 + side]: the brass catch by the axle
        [SerializeField] Material brass, gold;
        [SerializeField] int salt = 1082;

        readonly Collider[] near = new Collider[48];
        readonly HashSet<ILaunchable> seen = new HashSet<ILaunchable>();
        readonly List<ILaunchable> riders = new List<ILaunchable>();
        int[] loose;
        bool[] struck, crossed;
        float[] onSince, struckAt;

        public int Rows => T.Rows;
        public int Strikes { get; private set; }
        public event Action<Vector3> Dropped;

        public int LooseSide(int row) { Ready(); return loose[row]; }
        public bool Struck(int row, int side) { Ready(); return struck[row * 2 + side]; }
        public bool Crossed(int row, int side) { Ready(); return crossed[row * 2 + side]; }

        public void Configure(Transform[] leverPivots, Collider[] leverColliders, Renderer[] catchPictures, Material brassMaterial, Material goldMaterial)
        {
            pivots = leverPivots;
            levers = leverColliders;
            catches = catchPictures;
            brass = brassMaterial;
            gold = goldMaterial;
        }

        void Awake() => Ready();

        void Ready()
        {
            if (loose != null && loose.Length == Rows) return;
            loose = new int[Rows];
            struck = new bool[Rows * 2];
            crossed = new bool[Rows * 2];
            onSince = new float[Rows * 2];
            struckAt = new float[Rows * 2];
            Draw(1);
            Clear();
        }

        // The loose lever of each row from a seed (0 west, 1 east).
        public void Draw(int seed)
        {
            Ready();
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            for (int row = 0; row < Rows; row++) loose[row] = (int)(rng.NextUInt() & 1u);
        }

        void Clear()
        {
            for (int k = 0; k < Rows * 2; k++)
            {
                struck[k] = crossed[k] = false;
                onSince[k] = -1f;
                struckAt[k] = float.NegativeInfinity;
            }
        }

        public void OnSection(PawnRushSection section)
        {
            Ready();
            Draw(section.Seed);
            Clear();
            Strikes = 0;
        }

        // ------------------------------------------------------------------ who stands on a lever

        // Characters whose feet are on the lever of `side` in `row`, within z0 .. z1 along it (the section's frame; this
        // object sits at the section's origin).
        int On(int row, int side, float z0, float z1, List<ILaunchable> who)
        {
            float x = T.LeverX[side], top = RoyalClockTowerBuilder.TopY;
            Vector3 centre = new Vector3(x, top + .9f, (z0 + z1) * .5f), half = new Vector3(T.LeverW * .5f + .1f, 1.1f, (z1 - z0) * .5f + .2f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore), count = 0;
            seen.Clear();
            for (int i = 0; i < n; i++)
            {
                var one = near[i].GetComponentInParent<ILaunchable>();
                if (one == null || !seen.Add(one)) continue;
                Vector3 local = transform.InverseTransformPoint(one.LaunchFrom);
                if (local.z < z0 || local.z > z1 || Mathf.Abs(local.x - x) > T.LeverW * .5f + .1f) continue;
                if (local.y < top - .3f || local.y > top + .6f) continue;
                count++;
                who?.Add(one);
            }
            return count;
        }

        void FixedUpdate()
        {
            Ready();
            for (int k = 0; k < Rows * 2 && k < levers.Length; k++)
                if (levers[k] != null && levers[k].enabled == struck[k]) levers[k].enabled = !struck[k];
            if (!ObstacleClock.Authority) return;
            float now = Time.time;
            for (int row = 0; row < Rows; row++)
            {
                float z0 = T.RowStart(row), z1 = z0 + T.LeverL;
                int bad = loose[row], good = 1 - bad, kb = row * 2 + bad, kg = row * 2 + good;
                // Crossed: someone on the good lever's north end (the last 1.5 m before the next beam).
                if (!crossed[kg] && On(row, good, z1 - T.LeverEnd, z1, null) > 0) crossed[kg] = true;
                if (struck[kb]) continue;
                riders.Clear();
                if (On(row, bad, z0 + T.LeverTrip, z1, riders) == 0) { onSince[kb] = -1f; continue; }
                if (onSince[kb] < 0f) { onSince[kb] = now; continue; }
                if (now - onSince[kb] < T.LeverSettle) continue;
                struck[kb] = true;
                struckAt[kb] = now;
                onSince[kb] = -1f;
                Strikes++;
                if (kb < levers.Length && levers[kb] != null) levers[kb].enabled = false;
                foreach (var one in riders) Dropped?.Invoke(one.LaunchFrom);
            }
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => 3;

        public void WriteNet(ref NetBlock block)
        {
            Ready();
            int bits = 0;
            for (int k = 0; k < Rows * 2; k++)
            {
                if (struck[k]) bits |= 1 << k;
                if (crossed[k]) bits |= 1 << (10 + k);
            }
            block.U8(bits & 255);
            block.U8((bits >> 8) & 255);
            block.U8((bits >> 16) & 255);
        }

        // Not the host: the host's levers, for the pictures and the colliders (a new round there clears them here). A lever
        // seen struck for the first time swings now.
        public void ReadNet(ref NetBlock block)
        {
            Ready();
            int b0 = block.ReadU8();
            int b1 = block.ReadU8();
            int b2 = block.ReadU8();
            int bits = b0 | (b1 << 8) | (b2 << 16);
            for (int k = 0; k < Rows * 2; k++)
            {
                bool s = (bits & (1 << k)) != 0;
                if (!s) struckAt[k] = float.NegativeInfinity;
                else if (!struck[k]) struckAt[k] = Time.time;
                struck[k] = s;
                crossed[k] = (bits & (1 << (10 + k))) != 0;
            }
        }

        // ------------------------------------------------------------------ pictures

        void LateUpdate() => PosePicture(Time.time);

        // The levers as they stand (`time` on the clock the strikes were counted on): a struck one swings down (0.4 s) and
        // lies on its bell; a crossed good one shows its catch gold.
        public void PosePicture(double time)
        {
            Ready();
            for (int k = 0; k < Rows * 2; k++)
            {
                float angle = 0f;
                if (struck[k])
                {
                    float ago = (float)time - struckAt[k];
                    float f = float.IsInfinity(ago) || ago >= T.LeverSwing ? 1f : Mathf.Clamp01(ago / T.LeverSwing);
                    angle = T.LeverDrop * f * f;
                }
                if (k < pivots.Length && pivots[k] != null) pivots[k].localRotation = Quaternion.Euler(angle, 0f, 0f);
                var m = crossed[k] ? gold : brass;
                if (k < catches.Length && catches[k] != null && m != null) catches[k].sharedMaterial = m;
            }
        }

        // Edit mode only (the validation's pictures): a row as if it had been tried - its loose lever struck `ago` seconds
        // before `time`, its good one crossed.
        public void PretendForPicture(int row, bool strike, bool cross, float ago, double time)
        {
            if (Application.isPlaying) return;
            Ready();
            int bad = row * 2 + loose[row], good = row * 2 + 1 - loose[row];
            struck[bad] = strike;
            struckAt[bad] = strike ? (float)time - ago : float.NegativeInfinity;
            crossed[good] = cross;
        }
    }
}
