using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using T = ChessFight.PawnRush.FlagDrillYardTimes;

namespace ChessFight.PawnRush
{
    // The flag drill yard's clocked devices (깃발 연무뜰, R1065 design v0.1, R1070 grey box): the recruits' drill blocks on
    // the parade ground, the halyards in the mast forest, the recruits on the nets, the guard rows of the colour march and
    // the canting crossbars. Every one is a pure function of the shared obstacle clock (FlagDrillYardTimes, the C# twin of
    // ArtSource/PawnRush/FlagDrillYard/flag_drill_yard_layout.py); nothing here is sent. The officers' sabre arches on the
    // reviewing stand are state, not clock: FlagDrillYardArches.cs. The movers reuse the rooks' rampart walk's base
    // (RampartMover: built at a reference pose, `Local` gives the offset at a time, `Preview` poses it in Edit mode).

    // The design's time functions, in the section frame (x east, y up, z north, metres, seconds).
    public static class FlagDrillYardTimes
    {
        public static double Mod(double a, double n) { double r = a % n; return r < 0.0 ? r + n : r; }
        public static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        // ① The drill blocks: three lanes of recruits' blocks (3 x 3 recruits, 3.6 m square, 12 m apart) march across the
        //    parade ground at 2.1 m/s. Every 10.2 s the instructor raises the red flag (1 s, the warning) and every block turns
        //    about on the spot (0.6 s) and marches back. A block that walks into a pawn knocks it down. R1071: a parade-ground
        //    march (the user's 12-10) - 1.4 -> 2.1 m/s, the leg cut to keep its 20.16 m (so the blocks and wings are unchanged).
        public static readonly float[] LanesZ = { 12f, 18f, 24f };
        public static readonly int[] LaneDir = { 1, -1, 1 };              // +1 east on the first leg
        public static readonly float[] LaneAt = { 0f, 4f, 8f };           // m along each lane's column at t = 0
        public const float Block = 3.6f, BlockGap = 12f, March = 2.1f, About = 10.2f, AboutWarn = 1f, AboutTurn = .6f;
        public const float Leg = About - AboutTurn, Reach = Leg * March;  // 9.6 s marching, 20.16 m a leg

        public static long AboutLeg(double t) => (long)Math.Floor(t / About);

        // How far a lane's column has moved east at t (its blocks sit at the offset + k * BlockGap).
        public static float BlockOffset(int lane, double t)
        {
            long legs = AboutLeg(t);
            float u = (float)(t - legs * About);
            bool even = (legs & 1L) == 0L;
            int d = LaneDir[lane] * (even ? 1 : -1);
            float start = LaneAt[lane] + (even ? 0f : LaneDir[lane] * Reach);
            return start + d * Mathf.Min(u, Leg) * March;
        }

        // The way a lane's blocks face: +1 east, -1 west; `turn` 0 .. 1 through the about turn (0 marching).
        public static int BlockHeading(int lane, double t, out float turn)
        {
            long legs = AboutLeg(t);
            float u = (float)(t - legs * About);
            int d = LaneDir[lane] * ((legs & 1L) == 0L ? 1 : -1);
            turn = u < Leg ? 0f : (u - Leg) / AboutTurn;
            return d;
        }

        // The instructor: 0 the white flag (forward march), 1 the red flag up (the warning), 2 the about turn.
        public static int Instructor(double t)
        {
            float u = (float)Mod(t, About);
            return u < Leg - AboutWarn ? 0 : u < Leg ? 1 : 2;
        }

        // ② The halyards: in every row of masts the flags go up aisle by aisle (west, middle, east; the next row east to
        //    west). Hauled, the halyard crosses the aisle from 0.4 m at the block (one mast's foot) to 1.0 m at the
        //    hoisters' hands: jumped where it is low (the third by the block), not where it is high, never dived under.
        //    The crew's "heave!" and the two flags starting up are the warning (0.6 s); whoever stands on the rope as it
        //    snaps taut trips.
        public static readonly float[] RowAt = { 0f, 1.5f, 3f, 4.5f, 6f, 7.5f };
        public static readonly float[] Haul = { 2.2f, 4.4f, 2.2f };
        public static readonly float[] AisleX0 = { -12f, -6f, 6f }, AisleX1 = { -6f, 6f, 12f };
        public const float Heave = .6f, RopeLow = .4f, RopeHigh = 1f;
        public const float RopeCycle = 2.2f + 4.4f + 2.2f + 3f * Heave;     // 10.6

        // 0 slack, 1 heave (the warning), 2 taut (`haul` 0 .. 1 through it). Odd rows run east to west.
        public static int Rope(int row, int aisle, double t, out float haul)
        {
            haul = 0f;
            float u = (float)Mod(t - RowAt[row], RopeCycle);
            for (int k = 0; k < 3; k++)
            {
                int a = row % 2 == 0 ? k : 2 - k;
                float span = Heave + Haul[a];
                if (u < span)
                {
                    if (a != aisle) return 0;
                    if (u < Heave) return 1;
                    haul = (u - Heave) / Haul[a];
                    return 2;
                }
                u -= span;
            }
            return 0;
        }

        public static long RopeRound(int row, double t) => (long)Math.Floor((t - RowAt[row]) / RopeCycle);

        // x of the block (the low end) of an aisle's halyard in a row; it alternates row by row.
        public static float RopeLowX(int row, int aisle) => (row + aisle) % 2 == 0 ? AisleX0[aisle] : AisleX1[aisle];
        public static float RopeHighX(int row, int aisle) => (row + aisle) % 2 == 0 ? AisleX1[aisle] : AisleX0[aisle];

        // ③ The recruits' nets: two nets of 4.2 m in three columns. At each whistle (every 3 s) a squad grips the foot of
        //    the next column in turn (0.8 s, the warning) and climbs it at 1.0 m/s; a pawn in that column within 1 m of the
        //    squad's height loses its grip. The two nets are 1.5 s apart.
        public const int NetCols = 3;
        public const float NetH = 4.2f, SquadUp = 1f, Whistle = .8f, SquadEvery = 3f, Bulge = 1f;
        public static readonly float[] NetAt = { 0f, 1.5f };

        // The squad on net `net`'s column `col`: 0 none, 1 gripping the foot (the warning), 2 climbing at `height` over the
        // net's foot; `squad` its number (each drops a climber once).
        public static int Squad(int net, int col, double t, out float height, out long squad)
        {
            height = 0f;
            squad = long.MinValue;
            long now = (long)Math.Floor((t - NetAt[net]) / SquadEvery);
            for (long n = now; n > now - 4; n--)
            {
                if ((int)Mod(n, NetCols) != col) continue;
                float u = (float)(t - (NetAt[net] + n * SquadEvery));
                if (u < 0f) continue;
                if (u < Whistle) { squad = n; return 1; }
                if (u < Whistle + NetH / SquadUp) { height = (u - Whistle) * SquadUp; squad = n; return 2; }
            }
            return 0;
        }

        // ④ The colour march: six rows of guards close the west gallery's walk. Every 8 s a colour party comes out of the
        //    colour room and marches south at 1.8 m/s; at each row the two middle guards step aside (a 2.6 m gap) when the
        //    colours are 2 m off and back 2.5 s after the colours pass. Whoever is in the gap as it closes is pushed back
        //    north. R1070: the step aside and back each take 0.4 s (the design counted the gap open at once).
        public static readonly float[] GuardRowsZ = { 89f, 83f, 77f, 71f, 65f, 59f };
        public const int GuardsARow = 6;
        public const float GuardGap = 2.6f, OpenAhead = 2f, CloseAfter = 2.5f, ColourEvery = 8f, ColourPace = 1.8f, ColourLen = 2f;
        public const float ColourStartZ = 93f, ColourX = -22f, GalleryIn = 94f, GalleryOut = 52f, StoreZ = 48f, GuardStep = .4f;
        public const float OpenSpan = (ColourLen + OpenAhead + CloseAfter * ColourPace) / ColourPace;   // 4.72 s

        // z of colour party j's front (its south end) at t; party j leaves the colour room at j * ColourEvery.
        public static float ColourFront(long j, double t) => ColourStartZ - (float)(t - j * ColourEvery) * ColourPace;
        public static long LatestColour(double t) => (long)Math.Floor(t / ColourEvery);

        static float RowOpensAfter(int row) => (ColourStartZ - GuardRowsZ[row] - OpenAhead) / ColourPace;

        // How far a row's middle guards have stepped aside, 0 (closed) .. 1 (the gap open); `round` the colours' number.
        public static float GuardOpen(int row, double t, out long round)
        {
            double s = t - RowOpensAfter(row);
            round = (long)Math.Floor(s / ColourEvery);
            float u = (float)Mod(s, ColourEvery);
            if (u < GuardStep) return Ease(u / GuardStep);
            if (u < OpenSpan) return 1f;
            if (u < OpenSpan + GuardStep) return 1f - Ease((u - OpenSpan) / GuardStep);
            return 0f;
        }

        // The row's gap is closing (its guards stepping back): whoever is in it is pushed north, once a round.
        public static bool GuardClosing(int row, double t)
        {
            float u = (float)Mod(t - RowOpensAfter(row), ColourEvery);
            return u >= OpenSpan && u < OpenSpan + GuardStep;
        }

        // ⑤ The canting crossbars: four crossbars of the bridge pivot on their masts. A hoister's call and that side's
        //    line going taut (0.8 s, the warning), then the bar cants 12 degrees to that side (0.4 s), holds 3 s and comes
        //    back (0.5 s); the side changes from haul to haul. As it cants whoever is on the low half is thrown off that
        //    side; while it stays canted only a pawn standing still on the high half holds.
        public static readonly float[] BarX0 = { -14f, -8f, 4f, 10f }, BarX1 = { -10f, -4f, 8f, 14f };
        public static readonly float[] BarAt = { 0f, 2.4f, 3.2f, 5.6f };
        public const float Cant = 12f, Call = .8f, Tilt = .4f, HoldT = 3f, BackT = .5f, CantCycle = 8f;

        // 0 level, 1 the call (the warning), 2 canting, 3 canted, 4 coming back; `side` +1 north low, -1 south low;
        // `angle` about x in degrees (positive lowers the north edge); `cant` the haul's number.
        public static int Bar(int i, double t, out int side, out float angle, out long cant)
        {
            double s = t - BarAt[i];
            cant = (long)Math.Floor(s / CantCycle);
            float u = (float)(s - cant * CantCycle);
            side = Mod(cant + i, 2.0) < .5 ? 1 : -1;
            angle = 0f;
            if (u < Call) return 1;
            u -= Call;
            if (u < Tilt) { angle = side * Cant * Ease(u / Tilt); return 2; }
            u -= Tilt;
            if (u < HoldT) { angle = side * Cant; return 3; }
            u -= HoldT;
            if (u < BackT) { angle = side * Cant * (1f - Ease(u / BackT)); return 4; }
            return 0;
        }

        // ⑥ The officers' sabre arches on the reviewing stand (FlagDrillYardArches.cs): six rows, two arches a row.
        public static readonly float[] ArchRowsZ = { 110f, 113f, 116f, 119f, 122f, 125f };
        public static readonly float[] ArchX = { -3f, 3f };   // R1081: set apart in the wider aisle (FD_C3 v2)
        public const float ArchW = 2f, RowD = 1f, Settle = .25f, Held = 3.5f, LetOut = .8f, Loiter = 2f, Raise = .4f;
    }

    // What the pictures of a device look like at a clock time (the warnings, the flags, the squads): LateUpdate in Play, the
    // edit-mode pictures of FlagDrillYardValidation.
    public interface IDrillYardPicture
    {
        void PosePicture(double time);
    }

    // ① A drill block: nine recruits marching as one (this object, built at the column's offset 0, unturned: the recruits
    //    face local +z). It walks along its lane on the clock, turns about on the spot with the column; the side it walks
    //    to knocks down whoever is in its way (once a leg). Deep in the barracks' wings (past `hideBeyond`) it is not drawn.
    public sealed class DrillBlock : RampartMover, IDrillYardPicture
    {
        [SerializeField] int lane;
        [SerializeField] float builtX, hideBeyond = 41.9f, push = 3.5f, lift = 1f, knockdown = 1.2f;

        readonly Collider[] near = new Collider[32];
        readonly HashSet<ImportedObstacleActor> struck = new HashSet<ImportedObstacleActor>();
        long struckLeg = long.MinValue;
        Renderer[] pictures;

        public int Lane => lane;
        public int Knocks { get; private set; }

        // The block's own clock (the shared one plus its phase): its recruits' step and turn follow it (R1080,
        // FlagDrillYardPeople.DrillStep).
        public double Clock(double now) => now + phase;

        public void Configure(int laneIndex, float x)
        {
            lane = laneIndex;
            builtX = x;
        }

        // Where it is along x in the section frame at a time.
        public float X(double time) => builtX + T.BlockOffset(lane, time);

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(T.BlockOffset(lane, time), 0f, 0f);
            int d = T.BlockHeading(lane, time, out float k);
            float from = d > 0 ? 90f : 270f;
            turn = Quaternion.Euler(0f, from + 180f * T.Ease(k), 0f);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            int d = T.BlockHeading(lane, now, out float k);
            if (k > 0f) return;   // turning on the spot: it walks into nobody
            long leg = T.AboutLeg(now);
            if (leg != struckLeg) { struck.Clear(); struckLeg = leg; }
            // A strip in front of its leading face, the block's height (where the clock puts it this step).
            float x = T.BlockOffset(lane, now) + d * (T.Block * .5f + .25f);
            Vector3 centre = StartPosition + StartRotation * new Vector3(x, .9f, 0f);
            Vector3 half = new Vector3(.3f, .9f, T.Block * .5f);
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, StartRotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = StartRotation * new Vector3(d * push, lift, 0f);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !struck.Add(actor)) continue;
                actor.AddObstacleHit(hit, knockdown);
                Knocks++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            if (pictures == null) pictures = GetComponentsInChildren<Renderer>(true);
            bool shown = Mathf.Abs(X(time)) < hideBeyond;
            foreach (var r in pictures)
                if (r != null && r.enabled != shown) r.enabled = shown;
        }
    }

    // ① The drill instructor's flags on the barracks balcony: the white flag up while the blocks march, the red one up for
    //    the 1 s before the about turn and through it (the warning). This object sits at the section's origin.
    public sealed class DrillInstructor : MonoBehaviour, IRampartPreview, IDrillYardPicture
    {
        [SerializeField] Transform white, red;
        [SerializeField] float low = .6f, high = 2.2f;

        public void Configure(Transform whiteFlag, Transform redFlag)
        {
            white = whiteFlag;
            red = redFlag;
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);
        public void Preview(double time) => PosePicture(time);

        public void PosePicture(double time)
        {
            int s = T.Instructor(time);
            Raise(white, s == 0);
            Raise(red, s != 0);
        }

        void Raise(Transform flag, bool up)
        {
            if (flag == null) return;
            var at = flag.localPosition;
            flag.localPosition = new Vector3(at.x, up ? high : low, at.z);
        }
    }

    // ② The halyards: a rope across each aisle in each row of masts. Taut, it is a slanting fence from the ground up to the
    //    rope (0.4 m at the block, 1.0 m at the hands: jumped at the low end, not dived under); slack, it lies on the
    //    ground (no collider). As it snaps taut whoever stands on its line trips (a knockdown, once a haul). The flags on
    //    the aisle's two masts start up with the heave (red, the warning) and climb through the haul. This object sits at
    //    the section's origin.
    public sealed class Halyards : MonoBehaviour, IRampartPreview, IDrillYardPicture
    {
        [SerializeField] Collider[] fences = new Collider[0];          // [row * 3 + aisle]
        [SerializeField] Vector3[] lines = new Vector3[0];             // each rope's line on the ground (its middle), section frame
        [SerializeField] float[] halfLengths = new float[0];
        [SerializeField] GameObject[] taut = new GameObject[0], slack = new GameObject[0];
        [SerializeField] Renderer[] ropes = new Renderer[0];
        [SerializeField] Transform[] flags = new Transform[0];         // [(row * 3 + aisle) * 2 + end]
        [SerializeField] Renderer[] flagCloths = new Renderer[0];
        [SerializeField] Material rope, heave, cloth, warning;
        [SerializeField] float flagLow = 1.6f, flagHigh = 14.5f, knockdown = 1.2f;
        // R1060 12-13: where a halyard's flags stop ([row * 3 + aisle]; 0 or missing = flagHigh). Row 2's masts carry the
        // crossbar bridge, so its flags stop under the deck instead of climbing through it (the picture only: the
        // rope's judgement, timing and warning are the same).
        [SerializeField] float[] flagTops = new float[0];

        readonly Collider[] near = new Collider[32];
        readonly HashSet<ImportedObstacleActor> tripped = new HashSet<ImportedObstacleActor>();
        long[] trippedRound = new long[0];

        public int Count => fences.Length;
        public int Trips { get; private set; }

        public void Configure(Collider[] fenceColliders, Vector3[] lineMiddles, float[] lineHalfLengths, GameObject[] tautPictures,
                              GameObject[] slackPictures, Renderer[] ropePictures, Transform[] flagPoles, Renderer[] clothPictures,
                              Material ropeMaterial, Material heaveMaterial, Material clothMaterial, Material warningMaterial,
                              float[] flagTopHeights = null)
        {
            flagTops = flagTopHeights ?? new float[0];
            fences = fenceColliders;
            lines = lineMiddles;
            halfLengths = lineHalfLengths;
            taut = tautPictures;
            slack = slackPictures;
            ropes = ropePictures;
            flags = flagPoles;
            flagCloths = clothPictures;
            rope = ropeMaterial;
            heave = heaveMaterial;
            cloth = clothMaterial;
            warning = warningMaterial;
        }

        public int State(int k, double time) => T.Rope(k / 3, k % 3, time, out _);

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            if (trippedRound.Length != fences.Length)
            {
                trippedRound = new long[fences.Length];
                for (int k = 0; k < trippedRound.Length; k++) trippedRound[k] = long.MinValue;
            }
            for (int k = 0; k < fences.Length; k++)
            {
                int s = State(k, now);
                if (fences[k] != null) fences[k].enabled = s == 2;
                if (!ObstacleClock.Authority || s != 2) continue;
                long round = T.RopeRound(k / 3, now);
                if (round == trippedRound[k]) continue;
                trippedRound[k] = round;
                Trip(k);
            }
        }

        // The rope snaps taut: everyone standing on its line, the aisle's width, 0.3 m either side.
        void Trip(int k)
        {
            if (k >= lines.Length || k >= halfLengths.Length) return;
            tripped.Clear();
            Vector3 centre = transform.TransformPoint(lines[k] + Vector3.up * .9f), half = new Vector3(halfLengths[k], .9f, .3f);
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = transform.TransformDirection(new Vector3(0f, 1.5f, 0f));
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !tripped.Add(actor)) continue;
                actor.AddObstacleHit(hit, knockdown);
                Trips++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time)
        {
            for (int k = 0; k < fences.Length; k++)
                if (fences[k] != null) fences[k].enabled = State(k, time) == 2;
            PosePicture(time);
        }

        public void PosePicture(double time)
        {
            for (int k = 0; k < fences.Length; k++)
            {
                int s = T.Rope(k / 3, k % 3, time, out float haul);
                bool up = s != 0;
                if (k < taut.Length && taut[k] != null && taut[k].activeSelf != up) taut[k].SetActive(up);
                if (k < slack.Length && slack[k] != null && slack[k].activeSelf == up) slack[k].SetActive(!up);
                var m = s == 1 ? heave : rope;
                if (k < ropes.Length && ropes[k] != null && m != null) ropes[k].sharedMaterial = m;
                for (int e = 0; e < 2; e++)
                {
                    int f = k * 2 + e;
                    if (f >= flags.Length || flags[f] == null) continue;
                    if (flags[f].gameObject.activeSelf != up) flags[f].gameObject.SetActive(up);
                    if (!up) continue;
                    var at = flags[f].localPosition;
                    float top = k < flagTops.Length && flagTops[k] > 0f ? flagTops[k] : flagHigh;
                    flags[f].localPosition = new Vector3(at.x, Mathf.Lerp(flagLow, top, s == 2 ? haul : 0f), at.z);
                    var c = s == 1 ? warning : cloth;
                    if (f < flagCloths.Length && flagCloths[f] != null && c != null) flagCloths[f].sharedMaterial = c;
                }
            }
        }
    }

    // ③ The recruits' nets: at each whistle a squad grips the foot of a column (its armbands red, the warning) and climbs
    //    it together; a pawn on that column within 1 m of the squad's height loses its grip (RampartShake's drop: the
    //    hands let go, once a squad) and slides to the foot. The squads are pictures. This object sits at the section's
    //    origin; the nets hang on faces looking east (+x).
    public sealed class RecruitNets : MonoBehaviour, IRampartPreview, IDrillYardPicture
    {
        [SerializeField] Transform[] squads = new Transform[0];       // [net * NetCols + col], feet at the column's foot
        [SerializeField] Renderer[] armbands = new Renderer[0];
        [SerializeField] Material calm, whistle;
        [SerializeField] float[] faceX = { -15f, -19f }, footY = { 0f, 4.2f };
        [SerializeField] float netZ0 = 95f, netZ1 = 103f, push = 1.2f;

        readonly Collider[] near = new Collider[64];
        HashSet<ICharacterDriver>[] dropped = new HashSet<ICharacterDriver>[0];   // [net * NetCols + col]: its squad's drops
        readonly HashSet<ICharacterDriver> seen = new HashSet<ICharacterDriver>();
        long[] droppedSquad = new long[0];

        public int Drops { get; private set; }
        public float ColumnW => (netZ1 - netZ0) / T.NetCols;

        public void Configure(Transform[] squadPictures, Renderer[] squadArmbands, Material calmMaterial, Material whistleMaterial,
                              float[] netFaceX, float[] netFootY, float z0, float z1)
        {
            squads = squadPictures;
            armbands = squadArmbands;
            calm = calmMaterial;
            whistle = whistleMaterial;
            faceX = netFaceX;
            footY = netFootY;
            netZ0 = z0;
            netZ1 = z1;
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            int n = 2 * T.NetCols;
            if (droppedSquad.Length != n)
            {
                droppedSquad = new long[n];
                dropped = new HashSet<ICharacterDriver>[n];
                for (int k = 0; k < n; k++) { droppedSquad[k] = long.MinValue; dropped[k] = new HashSet<ICharacterDriver>(); }
            }
            for (int net = 0; net < 2; net++)
                for (int col = 0; col < T.NetCols; col++)
                {
                    int k = net * T.NetCols + col;
                    if (T.Squad(net, col, now, out float h, out long squad) != 2) continue;
                    // Each column keeps its own squad's drops (a new squad on one column must not let another drop twice).
                    if (squad != droppedSquad[k]) { droppedSquad[k] = squad; dropped[k].Clear(); }
                    Drops += Shake(net, col, footY[net] + h, dropped[k]);
                }
        }

        // Everyone on the column whose feet are within Bulge of the squad's: the hands let go, outwards and down.
        int Shake(int net, int col, float squadY, HashSet<ICharacterDriver> dropped)
        {
            float z0 = netZ0 + col * ColumnW, z1 = z0 + ColumnW;
            Vector3 centre = new Vector3(faceX[net] + .6f, footY[net] + T.NetH * .5f + .5f, (z0 + z1) * .5f);
            Vector3 half = new Vector3(.8f, T.NetH * .5f + 1.2f, (z1 - z0) * .5f);
            int count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            int done = 0;
            seen.Clear();
            Vector3 push3 = transform.TransformDirection(new Vector3(push, -.5f, 0f));
            for (int i = 0; i < count; i++)
            {
                var driver = near[i].GetComponentInParent<ICharacterDriver>();
                if (driver == null || !seen.Add(driver) || dropped.Contains(driver)) continue;
                var c = near[i].bounds.center;
                float feet = transform.InverseTransformPoint(new Vector3(c.x, Feet(near[i], driver), c.z)).y;
                if (Mathf.Abs(feet - squadY) > T.Bulge) continue;
                var hits = near[i].GetComponentInParent<IHitReceiver>();
                if (hits == null) continue;
                dropped.Add(driver);
                hits.ApplyHit(push3, 0f, 0f, true);
                done++;
            }
            return done;
        }

        // The ground point under a character: its own (ILaunchable), or its hips less 0.9 m.
        static float Feet(Collider part, ICharacterDriver driver)
        {
            var who = part.GetComponentInParent<ILaunchable>();
            if (who != null) return who.LaunchFrom.y;
            return driver.FollowTarget != null ? driver.FollowTarget.position.y - .9f : part.bounds.min.y;
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);
        public void Preview(double time) => PosePicture(time);

        public void PosePicture(double time)
        {
            for (int net = 0; net < 2; net++)
                for (int col = 0; col < T.NetCols; col++)
                {
                    int k = net * T.NetCols + col;
                    int s = T.Squad(net, col, time, out float h, out _);
                    if (k < squads.Length && squads[k] != null)
                    {
                        bool on = s != 0;
                        if (squads[k].gameObject.activeSelf != on) squads[k].gameObject.SetActive(on);
                        var at = squads[k].localPosition;
                        squads[k].localPosition = new Vector3(at.x, footY[net] + h, at.z);
                    }
                    var m = s == 1 ? whistle : calm;
                    if (k < armbands.Length && armbands[k] != null && m != null) armbands[k].sharedMaterial = m;
                }
        }
    }

    // ④ One of a row's two middle guards: steps aside (back south and out behind its neighbour) as the colours come and
    //    back into the line after them; built in the line. The west one (`side` -1) also pushes whoever stands in the gap
    //    as it closes back north (once a round) - one push for the row.
    public sealed class RowGuard : RampartMover
    {
        [SerializeField] int row, side = -1;
        [SerializeField] float aside = 1.3f, back = .8f, gapHalf = 1.3f, push = 4f, lift = 1f;

        readonly Collider[] near = new Collider[32];
        readonly HashSet<ImportedObstacleActor> pushed = new HashSet<ImportedObstacleActor>();
        long pushedRound = long.MinValue;

        public int Row => row;
        public int Side => side;
        public int Pushes { get; private set; }

        public void Configure(int rowIndex, int sideSign, float gapHalfWidth)
        {
            row = rowIndex;
            side = sideSign;
            gapHalf = gapHalfWidth;
        }

        public float Open(double time) => T.GuardOpen(row, time, out _);

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            float k = Open(time);
            offset = new Vector3(side * aside * k, 0f, -back * k);
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (side > 0 || !ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            if (!T.GuardClosing(row, now)) return;
            T.GuardOpen(row, now, out long round);
            if (round == pushedRound) return;
            pushedRound = round;
            pushed.Clear();
            // The gap: this guard's line place and its partner's (east of it), from the walk's floor (its feet) up 2 m.
            Vector3 centre = StartPosition + StartRotation * new Vector3(gapHalf * .5f, 1f, 0f);
            Vector3 half = new Vector3(gapHalf, 1f, .5f);
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, StartRotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = StartRotation * new Vector3(0f, lift, push);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !pushed.Add(actor)) continue;
                actor.AddObstacleHit(hit, 0f);
                Pushes++;
            }
        }
    }

    // ④ The colour parties: the bearer with the colours and two escorts, out of the colour room every 8 s, south along the
    //    gallery's walk at 1.8 m/s and down into the colour store (pictures, no collider; the guards open for them on the
    //    clock). This object sits at the section's origin; `parties` are reused round the clock.
    public sealed class ColourParties : MonoBehaviour, IRampartPreview, IDrillYardPicture
    {
        [SerializeField] Transform[] parties = new Transform[0];
        [SerializeField] float showFromZ = 96.5f, hideAtZ = 47.5f, walkNorthY = 9f, walkSouthY = 10f, rampTopZ = 94f, rampFootY = 8.4f;

        public void Configure(Transform[] partyPictures, float fromZ, float toZ, float northY, float southY, float rampZ, float footY)
        {
            parties = partyPictures;
            showFromZ = fromZ;
            hideAtZ = toZ;
            walkNorthY = northY;
            walkSouthY = southY;
            rampTopZ = rampZ;
            rampFootY = footY;
        }

        // The walk's floor under z (the tower's ramp, the gallery's slope, its flat south end).
        public float FloorY(float z)
        {
            if (z > rampTopZ) return Mathf.Lerp(walkNorthY, rampFootY, (z - rampTopZ) / Mathf.Max(.01f, showFromZ - rampTopZ));
            if (z < 50f) return walkSouthY;
            return walkNorthY + (T.GalleryIn - z) / (T.GalleryIn - 50f) * (walkSouthY - walkNorthY);
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);
        public void Preview(double time) => PosePicture(time);

        public void PosePicture(double time)
        {
            long latest = T.LatestColour(time + (showFromZ - T.ColourStartZ) / T.ColourPace);
            for (int i = 0; i < parties.Length; i++)
            {
                if (parties[i] == null) continue;
                long j = latest - i;
                float front = T.ColourFront(j, time);
                bool shown = front <= showFromZ && front + T.ColourLen > hideAtZ;
                if (parties[i].gameObject.activeSelf != shown) parties[i].gameObject.SetActive(shown);
                if (!shown) continue;
                float z = front + T.ColourLen * .5f;
                parties[i].localPosition = new Vector3(T.ColourX, FloorY(z), z);
            }
        }
    }

    // ⑤ A canting crossbar: the 4 m of bridge round a mast (this object at its pivot: the deck's top on the mast's line),
    //    tilting about the bridge's long axis on the clock. A violet moving deck: whoever stands on it is carried. As it
    //    cants, whoever is on the low half is thrown off that side (into the safety net); while it stays canted, whoever
    //    moves on it faster than a standstill is pulled down the slope (the design's "walking slides you off": a capped
    //    pull, as TiltingWoodenBridge's slideAssist). Its low edge glows red through the call.
    public sealed class CantingBar : RampartMover, IDrillYardPicture
    {
        [SerializeField] int index;
        [SerializeField] float halfLength = 2f, halfWidth = 2f;
        [SerializeField] GameObject northCall, southCall;              // red edges (children of the bar)
        [SerializeField] GameObject[] northLine = new GameObject[0], southLine = new GameObject[0];   // the hoisters' taut line
        [SerializeField] float throwPush = 5f, throwLift = 1.5f, throwDown = .8f, still = .8f, slide = 12f, slideCap = 4f;

        readonly Collider[] near = new Collider[48];
        readonly HashSet<ImportedObstacleActor> thrown = new HashSet<ImportedObstacleActor>();
        readonly HashSet<ImportedObstacleActor> pulled = new HashSet<ImportedObstacleActor>();
        long thrownCant = long.MinValue;

        public int Index => index;
        public int Throws { get; private set; }
        public int Slides { get; private set; }

        public void Configure(int bar, float halfAlongX, float halfAcrossZ, GameObject callNorth, GameObject callSouth,
                              GameObject[] lineNorth, GameObject[] lineSouth)
        {
            index = bar;
            halfLength = halfAlongX;
            halfWidth = halfAcrossZ;
            northCall = callNorth;
            southCall = callSouth;
            northLine = lineNorth;
            southLine = lineSouth;
        }

        public int State(double time) => T.Bar(index, time, out _, out _, out _);

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            T.Bar(index, time, out _, out float angle, out _);
            offset = Vector3.zero;
            turn = Quaternion.Euler(angle, 0f, 0f);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now + phase;
            int s = T.Bar(index, now, out int side, out float angle, out long cant);
            var pose = StartRotation * Quaternion.Euler(angle, 0f, 0f);
            if (s == 2)
            {
                if (cant != thrownCant) { thrownCant = cant; thrown.Clear(); }
                Throw(side, pose);
            }
            else if (s == 3) Slide(pose);
        }

        // The low half (the bar's frame: z from the pivot to the low edge), up 1.8 m.
        void Throw(int side, Quaternion pose)
        {
            Vector3 centre = StartPosition + pose * new Vector3(0f, .9f, side * halfWidth * .5f);
            Vector3 half = new Vector3(halfLength, .9f, halfWidth * .5f);
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, pose, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = StartRotation * new Vector3(0f, throwLift, side * throwPush);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !thrown.Add(actor)) continue;
                actor.AddObstacleHit(hit, throwDown);
                Throws++;
            }
        }

        // Whoever moves on the canted bar is pulled down its slope (standing still holds).
        void Slide(Quaternion pose)
        {
            Vector3 centre = StartPosition + pose * new Vector3(0f, .9f, 0f);
            Vector3 half = new Vector3(halfLength, .9f, halfWidth);
            int n = Physics.OverlapBoxNonAlloc(centre, half, near, pose, ~0, QueryTriggerInteraction.Ignore);
            var up = pose * Vector3.up;
            var downhill = Vector3.ProjectOnPlane(Vector3.down, up).normalized;
            pulled.Clear();
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !pulled.Add(actor)) continue;
                var v = actor.Velocity;
                v.y = 0f;
                if (v.magnitude <= still) continue;
                actor.Accelerate(downhill * slide, slideCap, Time.fixedDeltaTime);
                Slides++;
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now + phase);

        public void PosePicture(double time)
        {
            int s = T.Bar(index, time, out int side, out _, out _);
            bool called = s >= 1 && s <= 3;
            Show(northCall, s == 1 && side > 0);
            Show(southCall, s == 1 && side < 0);
            foreach (var g in northLine) Show(g, called && side > 0);
            foreach (var g in southLine) Show(g, called && side < 0);
        }

        static void Show(GameObject g, bool on)
        {
            if (g != null && g.activeSelf != on) g.SetActive(on);
        }
    }
}
