using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // ⑥ The bucking knights on the gatehouse bridge (나이트 마구간, R1060 design v0.1 ⑥, the catch-up stretch; R1064 grey box).
    // Five rows of two knights on the stalls' straw across the bridge, as in the concept sheet (the user, 12-10): each stands
    // across it, its head over the straw before its chest (a dead end behind a stall divider), its rump at the iron bars in
    // the middle - the only way past a row is over a knight's back: up the small block at its east flank, over its back,
    // down its west flank. In each row one knight is calm and one - built and posed just the same -
    // bucks once someone is on its back (anywhere on it, or hopping over it: a hop onto the step tells nothing): 0.25 s
    // later it lifts its rump (the body itself, kinematic) and throws whoever is on its back east, over the row behind, onto the middle of the standing strip in front of
    // that row (LaunchPad.ArcVelocity: the code picks the spot, so nobody lands on a knight). From then on it is upset for the
    // round - ears red, rearing every 3 s - and throws anyone who gets on; the calm one, once crossed, lowers its head.
    // Which is which comes from the section's seed (OnSection): the same for the whole round on every PC.
    // Who stands where is judged only by the PC that simulates the characters (ObstacleClock.Authority); the rows' state goes
    // to the others in NetBytes (one byte a row: upset, crossed, tenths of a second since the last throw) for the pictures.
    public sealed class BuckingKnights : MonoBehaviour, ISectionPart, ISectionNetPart, IStablesPicture
    {
        [SerializeField] Transform[] figures = new Transform[0];    // [row * 2 + lane]: the knight, pivot at its front feet
        [SerializeField] Transform[] heads = new Transform[0];      // [row * 2 + lane]: its neck and head, bowing
        [SerializeField] Renderer[] ears = new Renderer[0];         // [row * 2 + lane]
        [SerializeField] Material calmEars, upsetEars;
        [SerializeField] float deckY = 11.5f, floorH = .8f, plinthTop = 1.8f, backX0 = -.5f, backX1 = .5f, blockX = 1.2f, strawX1 = 30.35f, firstLandX = 36.6f;
        [SerializeField] int salt = 1056;

        readonly Collider[] near = new Collider[48];
        readonly HashSet<ILaunchable> seen = new HashSet<ILaunchable>();
        int[] calm;
        bool[] upset, proven;
        float[] onSince, threwAt;

        public int Rows => T.RowsX.Length;
        public int Throws { get; private set; }
        public event Action<Vector3> Threw;

        public int CalmLane(int row) { Ready(); return calm[row]; }
        public bool Upset(int row) { Ready(); return upset[row]; }
        public bool Proven(int row) { Ready(); return proven[row]; }

        public void Configure(Transform[] knightFigures, Transform[] knightHeads, Renderer[] knightEars, Material calmMaterial, Material upsetMaterial,
                              float deck, float floor, float top, float westX, float eastX, float blockEastX, float strawEastX, float firstLanding)
        {
            figures = knightFigures;
            heads = knightHeads;
            backX0 = westX;
            backX1 = eastX;
            blockX = blockEastX;
            strawX1 = strawEastX;
            firstLandX = firstLanding;
            floorH = floor;
            ears = knightEars;
            calmEars = calmMaterial;
            upsetEars = upsetMaterial;
            deckY = deck;
            plinthTop = top;
        }

        void Awake() => Ready();

        void Ready()
        {
            if (calm != null && calm.Length == Rows) return;
            calm = new int[Rows];
            upset = new bool[Rows];
            proven = new bool[Rows];
            onSince = new float[Rows];
            threwAt = new float[Rows];
            Draw(1);
            ClearRows();
        }

        // The calm lane of each row from a seed (knight_stables_layout.py bridge_answer draws its own for the plan).
        public void Draw(int seed)
        {
            Ready();
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            for (int row = 0; row < Rows; row++) calm[row] = (int)(rng.NextUInt() & 1u);
        }

        void ClearRows()
        {
            for (int row = 0; row < Rows; row++)
            {
                upset[row] = proven[row] = false;
                onSince[row] = -1f;
                threwAt[row] = float.NegativeInfinity;
            }
        }

        public void OnSection(PawnRushSection section)
        {
            Ready();
            Draw(section.Seed);
            ClearRows();
            Throws = 0;
        }

        // ------------------------------------------------------------------ the saddles

        // A knight's turn in the section frame: its own x from rump to head points out of the bridge (south in lane 0, north
        // in lane 1), then `rump` degrees lifting its rump about its front feet.
        public static Quaternion Turn(int lane, float rump) => Quaternion.Euler(0f, lane == 0 ? 90f : -90f, -rump);

        // A lane's knight's back across the bridge: z0 .. z1, section frame (from its chest to its rump at the bars).
        public static void WalkZ(int lane, out float z0, out float z1)
        {
            float mid = T.LanesZ[lane];
            z0 = mid - KnightStablesBuilder.KnBackHalfZ;
            z1 = mid + KnightStablesBuilder.KnBackHalfZ;
        }

        // The knight's back along the bridge, section frame: its west flank to its east flank.
        public void BackX(int row, out float x0, out float x1)
        {
            x0 = T.RowsX[row] + backX0;
            x1 = T.RowsX[row] + backX1;
        }

        // Where whoever is thrown from this row and lane lands: the straw in front of the row behind (between its block and
        // the row behind that, or the straw's east end), in the lane's middle. The first row has no row behind it: its
        // riders land on the bridge's deck beyond the stalls.
        public Vector3 Landing(int row, int lane)
        {
            if (row == 0) return new Vector3(firstLandX, deckY, T.LanesZ[lane]);
            float from = T.RowsX[row - 1] + blockX, to = row >= 2 ? T.RowsX[row - 2] + backX0 : strawX1;
            return new Vector3((from + to) * .5f, deckY + floorH, T.LanesZ[lane]);
        }

        // Characters on the back of `lane`'s knight in `row` - their feet over it, from standing on it to a hop's height over
        // it, so a run or a hop across is on it for over KickSettle; `throwThem`: each thrown back.
        int Riders(int row, int lane, bool throwThem)
        {
            float top = deckY + floorH + plinthTop, reach = top + 1f;
            BackX(row, out float x0, out float x1);
            WalkZ(lane, out float z0, out float z1);
            Vector3 centre = new Vector3((x0 + x1) * .5f, (top - .15f + reach) * .5f, (z0 + z1) * .5f),
                    half = new Vector3((x1 - x0) * .5f + .1f, (reach - top + .15f) * .5f + .3f, (z1 - z0) * .5f + .1f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore), count = 0;
            seen.Clear();
            float gravity = -Physics.gravity.y;
            for (int i = 0; i < n; i++)
            {
                var who = near[i].GetComponentInParent<ILaunchable>();
                if (who == null || !seen.Add(who)) continue;
                Vector3 from = who.LaunchFrom, local = transform.InverseTransformPoint(from);
                if (local.x < x0 || local.x > x1 || local.z < z0 - .1f || local.z > z1 + .1f) continue;
                if (local.y < top - .15f || local.y > reach) continue;
                count++;
                if (!throwThem) continue;
                who.Launch(LaunchPad.ArcVelocity(from, transform.TransformPoint(Landing(row, lane)), T.KickClear, gravity));
                Throws++;
                Threw?.Invoke(from);
            }
            return count;
        }

        void FixedUpdate()
        {
            Ready();
            PosePicture(Time.time);   // the bodies are floors: physics sees a lifted rump where the picture shows it
            if (!ObstacleClock.Authority) return;
            float now = Time.time;
            for (int row = 0; row < Rows; row++)
            {
                int c = calm[row], b = 1 - c;
                if (!proven[row] && Riders(row, c, false) > 0) proven[row] = true;
                if (Riders(row, b, false) == 0) { onSince[row] = -1f; continue; }
                if (onSince[row] < 0f) { onSince[row] = now; continue; }
                if (now - onSince[row] < T.KickSettle) continue;
                Riders(row, b, true);
                upset[row] = true;
                threwAt[row] = now;
                onSince[row] = -1f;
            }
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => Rows;

        public void WriteNet(ref NetBlock block)
        {
            Ready();
            for (int row = 0; row < Rows; row++)
            {
                float ago = Time.time - threwAt[row];
                int tenths = float.IsInfinity(ago) || ago > 6.2f ? 63 : Mathf.Clamp(Mathf.FloorToInt(ago * 10f), 0, 62);
                block.U8((upset[row] ? 1 : 0) | (proven[row] ? 2 : 0) | (tenths << 2));
            }
        }

        // Not the host: the host's rows, for the pictures (a new round there clears them here).
        public void ReadNet(ref NetBlock block)
        {
            Ready();
            for (int row = 0; row < Rows; row++)
            {
                int v = block.ReadU8(), tenths = v >> 2;
                upset[row] = (v & 1) != 0;
                proven[row] = (v & 2) != 0;
                if (!upset[row]) { threwAt[row] = float.NegativeInfinity; continue; }
                if (tenths >= 63) continue;
                float at = Time.time - tenths / 10f;
                if (float.IsInfinity(threwAt[row]) || Mathf.Abs(threwAt[row] - at) > .3f) threwAt[row] = at;
            }
        }

        // ------------------------------------------------------------------ pictures

        void LateUpdate() => PosePicture(Time.time);

        // The knights as the rows stand (`time` on the clock the throws were counted on): an upset one lifts its rump (its
        // whole body, the floor of its back with it) after a throw and every 3 s, ears red; a crossed calm one lowers its
        // head; the rest stand alike.
        public void PosePicture(double time)
        {
            Ready();
            for (int row = 0; row < Rows; row++)
                for (int lane = 0; lane < 2; lane++)
                {
                    int k = row * 2 + lane;
                    bool bucking = lane != calm[row], angry = bucking && upset[row];
                    float rump = 0f, bow = 0f;
                    if (angry)
                    {
                        float ago = (float)time - threwAt[row];
                        float u = ago < T.KickBuck ? ago : (ago - T.KickBuck) % T.KickRearAgain;
                        if (u >= 0f && u < T.KickBuck) rump = 30f * Mathf.Sin(Mathf.PI * u / T.KickBuck);
                    }
                    else if (!bucking && proven[row]) bow = 12f;
                    // About its front feet: lifting its rump (by the wire) - about 1.5 m at 30 degrees.
                    if (k < figures.Length && figures[k] != null) figures[k].localRotation = Turn(lane, rump);
                    if (k < heads.Length && heads[k] != null) heads[k].localRotation = Quaternion.Euler(0f, 0f, -bow);
                    var m = angry ? upsetEars : calmEars;
                    if (k < ears.Length && ears[k] != null && m != null) ears[k].sharedMaterial = m;
                }
        }

        // Edit mode only (the validation's pictures): a row as if it had been tried - its bucking knight upset and `ago`
        // seconds after a throw, its calm one crossed.
        public void PretendForPicture(int row, bool bucked, bool crossed, float ago, double time)
        {
            if (Application.isPlaying) return;
            Ready();
            upset[row] = bucked;
            proven[row] = crossed;
            threwAt[row] = bucked ? (float)time - ago : float.NegativeInfinity;
        }
    }
}
