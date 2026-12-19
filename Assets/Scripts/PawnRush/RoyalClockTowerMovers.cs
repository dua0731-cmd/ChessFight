using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush
{
    // The royal clock tower's clocked devices (왕실 시계탑, R1078 design v0.2, R1082 grey box): the pendulum, the winding
    // drums, the oiler on his ladders, the great bell's ring, the louvres and the minute hand. Every one is a pure function
    // of the shared obstacle clock (RoyalClockTowerTimes, the C# twin of
    // ArtSource/PawnRush/RoyalClockTower/royal_clock_tower_layout.py); nothing here is sent. The noon chime hammers are
    // state, not clock: RoyalClockTowerHammers.cs.
    //
    // The rule of the place: the whole tower ticks with one pendulum. Every Tick (2.5 s) the clockwork moves one step (in
    // the Step, 0.4 s, after the tick) and stands still; only the people keep their own time.
    // Everything is in the section's frame: x east, y up, z north, the entry at the origin.

    public static class RoyalClockTowerTimes
    {
        public static double Mod(double a, double n) { double r = a % n; return r < 0.0 ? r + n : r; }
        public static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        public const float Tick = 2.5f, Step = .4f;
        public static long TickOf(double t) => (long)Math.Floor(t / Tick);
        public static float InTick(double t) => (float)Mod(t, Tick);

        // ① The pendulum: hung at Pivot under the clockmakers' floor, a 6.4 m rod and a brass lens 3.6 m across, swinging
        //    east and west through the weight wall's slot. It passes the middle on every tick, going east on even ticks.
        //    R1082: hung at 8 m, not the design's 7.6 - there the lens cut 0.2 m into the causeways' inner edges.
        public const float PivotX = 0f, PivotY = 8f, PivotZ = 36f, Rod = 6.4f, BobR = 1.8f, BobT = .5f, Swing = 45f;
        public const float SandDelay = 2f, Respawn = 1.5f;

        public static float PendulumAngle(double t) => Swing * Mathf.Sin((float)(Math.PI * Mod(t, 2.0 * Tick) / Tick));   // + = east
        public static float PendulumGoing(double t) => Mathf.Cos((float)(Math.PI * Mod(t, 2.0 * Tick) / Tick)) >= 0f ? 1f : -1f;
        // One sweep: from one end of the swing to the other.
        public static long PendulumSweep(double t) => (long)Math.Floor((t + Tick * .5) / Tick);
        public static Vector3 Bob(double t)
        {
            float a = PendulumAngle(t) * Mathf.Deg2Rad;
            return new Vector3(PivotX + Rod * Mathf.Sin(a), PivotY - Rod * Mathf.Cos(a), PivotZ);
        }

        // ② The winding drums: three, lying north-south over the weight shaft. A clockmaker winds each (4 s) and rests
        //    (2 s), the three 2 s apart. Winding, the drum's top runs east at RollV; resting, the clock pulls the weight back
        //    a notch on every tick (JoltV west for Jolt).
        public const int Drums = 3;
        public const float DrumX = -6f, DrumY = 8.5f, DrumD = 3f, DrumL = 8f, DrumGap = .8f, Bearing = 1.2f, DrumZ0 = 21f;
        public const float RollV = 1.8f, Wind = 4f, Rest = 2f, JoltV = .9f, Jolt = .3f, CrankWarn = .6f;
        public static readonly float[] WindAt = { 0f, 2f, 4f };

        public static float DrumStart(int i) => DrumZ0 + i * (DrumL + 2f * DrumGap + Bearing);       // 21, 31.8, 42.6
        public static float BearingStart(int i) => DrumStart(i) + DrumL + DrumGap;                   // 29.8, 40.6
        public static float DrumMid(int i) => DrumStart(i) + DrumL * .5f;
        // (12-16, pictures only) The weight hangs in a running block: its rope comes off the drum's coils (west side, at
        // RopeR, RopeEnd in from the drum's end by a cross beam - RopeZ), down round the sheave on the weight (SheaveR,
        // SheaveUp over the weight's middle) and up to the clock barrel (ClockR) on a shaft over that cross beam
        // (ClockBeamZ). Winding, the drum takes the rope in at its coils' speed and the weight comes up half as far;
        // resting, the drum stands and the clock barrel lets the other side out - the weight goes down. Every piece moves
        // with the rope it holds: the coils, both falls' strands, the sheave and the clock barrel.
        public const float RopeR = DrumD * .5f + .065f, RopeEnd = .7f, SheaveR = .3f, SheaveUp = 2.1f, ClockR = .4f, ClockY = 8.68f;
        public const float WeightY = .2f;                                          // the weight's middle, let right down
        public const float WindIn = Wind * RollV * RopeR / (DrumD * .5f);          // the rope a wind takes in: 7.51
        public const float WeightRise = WindIn * .5f;                              // 3.76
        public const float SheaveX = DrumX - RopeR - SheaveR, ClockRopeX = SheaveX - SheaveR, ClockX = ClockRopeX - ClockR;
        public static float RopeZ(int i) => i < Drums - 1 ? DrumStart(i) + DrumL - RopeEnd : DrumStart(i) + RopeEnd;
        public static float ClockBeamZ(int i) => BearingStart(Math.Min(i, Drums - 2)) + Bearing * .5f;
        // Rope taken in by drum i's coils / let out by its clock barrel since the clock's zero (m, both only grow).
        // R1098 (12-18 Steam test): doubles, as DrumTravel is - each picture wraps its own (a turn, the rope's tile)
        // before it becomes a float (WindingDrum.PosePicture).
        public static double RopeIn(int i, double t) => DrumTravel(i, t) * RopeR / (DrumD * .5);
        public static double RopeOut(int i, double t)
        {
            double s = t - WindAt[i], cycle = Wind + Rest;
            double n = Math.Floor(s / cycle);
            return n * WindIn + Math.Max(0.0, s - n * cycle - Wind) / Rest * WindIn;
        }
        // The crank's pinion (PinionTeeth) runs on a crown wheel (CrownTeeth, pitch radius CrownR) on the drum's south
        // end, its axis CrankBack south of the drum's end: winding turns the crank CrownTeeth / PinionTeeth times the drum.
        public const float CrownR = 1.1f, CrankBack = .465f;
        public const int CrownTeeth = 48, PinionTeeth = 12;
        public static float CrankZ(int i) => DrumStart(i) - CrankBack;
        static float DrumPhase(int i, double t) => (float)Mod(t - WindAt[i], Wind + Rest);
        public static bool DrumWinding(int i, double t) => DrumPhase(i, t) < Wind;
        public static bool DrumWarn(int i, double t) => DrumPhase(i, t) >= Wind + Rest - CrankWarn;
        // The sideways speed of drum i's top (m/s, + = east).
        public static float DrumSide(int i, double t) => DrumWinding(i, t) ? RollV : InTick(t) < Jolt ? -JoltV : 0f;
        // How far the drum's top has run east since the clock's zero (the pictures' turn; the rest's jolts left out).
        // R1098 (12-18 Steam test): a double. In a match the clock is Unix time (1.8e9 s) and this is 2e9 m: as a float it
        // moved in 256 m steps, so the staves, the crank, the ropes, the sheave and the clock barrel stood still for minutes
        // and then jumped, while the drum's top (DrumSide, from the wrapped phase) carried pawns east all along.
        public static double DrumTravel(int i, double t)
        {
            double s = t - WindAt[i], cycle = Wind + Rest;
            double n = Math.Floor(s / cycle);
            return n * Wind * RollV + Math.Min(s - n * cycle, Wind) * RollV;
        }
        // The weight in the shaft under drum i: up WeightRise while it is wound, down again in the rest ((RopeIn - RopeOut) / 2).
        public static float WeightLift(int i, double t)
        {
            float u = DrumPhase(i, t);
            return WeightRise * (u < Wind ? u / Wind : 1f - (u - Wind) / Rest);
        }

        // ②→③ The oiler: down ladder 1 with his can, across the platform, up ladder 2, along the store's roof, a wait at
        //    ladder 1's head. Phases 0 .. 4 in that order.
        public const float OilerLoop = 10.1f, OilerDown = 2.2f, OilerAcross = 3.7f, OilerUp = 6.6f, OilerRoof = 8.1f;
        public const float LadderFaceX = -9.85f, LadderHalf = .4f, OilerOnLadderX = -9.45f, OilerOnRoofX = -10.9f;
        public static readonly float[] LadderZ = { 52f, 53.4f };

        public static int Oiler(double t, out Vector3 feet)
        {
            float u = (float)Mod(t, OilerLoop), lo = RoyalClockTowerBuilder.DeckY, hi = RoyalClockTowerBuilder.LoftY;
            if (u < OilerDown) { feet = new Vector3(OilerOnLadderX, Mathf.Lerp(hi, lo, u / OilerDown), LadderZ[0]); return 0; }
            if (u < OilerAcross) { feet = new Vector3(OilerOnLadderX, lo, Mathf.Lerp(LadderZ[0], LadderZ[1], (u - OilerDown) / (OilerAcross - OilerDown))); return 1; }
            if (u < OilerUp) { feet = new Vector3(OilerOnLadderX, Mathf.Lerp(lo, hi, (u - OilerAcross) / (OilerUp - OilerAcross)), LadderZ[1]); return 2; }
            if (u < OilerRoof) { feet = new Vector3(OilerOnRoofX, hi, Mathf.Lerp(LadderZ[1], LadderZ[0], (u - OilerUp) / (OilerRoof - OilerUp))); return 3; }
            feet = new Vector3(OilerOnRoofX, hi, LadderZ[0]);
            return 4;
        }
        public static long OilerLap(double t) => (long)Math.Floor(t / OilerLoop);

        // ③ The great bell: the striking train lifts the hammer a notch on each of two ticks and lets it fall on the third
        //    - the strike, Step after that tick - and the frame rings for RingShake.
        public const int StrikeEvery = 3;
        public const float RingShake = 1.2f, NotchLift = 16f;   // degrees a notch (12-18: 12 -> 16, the hammer drawn back further)
        public static double StrikeTime(long k) => Tick * (StrikeEvery * k + StrikeEvery - 1) + Step;        // 5.4, 12.9, 20.4 ...
        // 1, 2: lifted that many notches (the warning); 0: it falls on this tick.
        public static int HammerNotch(double t)
        {
            int n = (int)Mod(TickOf(t), StrikeEvery);
            return n < StrikeEvery - 1 ? n + 1 : 0;
        }
        public static bool Ringing(double t, out long strike)
        {
            double s = t - StrikeTime(0), period = Tick * StrikeEvery;
            strike = (long)Math.Floor(s / period);
            return s >= 0.0 && s - strike * period < RingShake;
        }
        // The hammer's pose for the picture (nothing judges it): degrees up from how the builder hangs it, and it lands on
        // the bell at the strike exactly.
        // (R1098, 12-18, the user: "지금 망치가 뚝뚝 끊기면서 쳐 자연스럽게 팡") it rose a notch in one Step, dropped two
        // in the strike's Step and stood still the frame it got down - and down was its farthest from the bell (the arm
        // hangs from the east beam below its axle, so turning it up brings the head in to the bell; the bell loft model
        // and the builder's head meet the bell's waist only some HammerStrike degrees up, 12-18 pictures
        // ct_bell_cal_*). So it is a spring hammer now, as tower clocks have: it rests a hair off the bell; the train
        // draws it back a notch at each lifting tick - over HammerRise, a hair past the notch, the pawl settling it back
        // (HammerSettle); released, the spring throws it in over HammerFall (k², fastest as it lands) - the strike; it
        // bounces off twice, smaller each time (HammerBounce), and comes to rest. Its notches are where they were - one
        // drawn at the first tick, two at the second - so 'two notches, then the strike' still holds.
        public const float HammerStrike = 39f, HammerRest = .1f, HammerBounce = .7f, HammerRise = .9f, HammerSettle = .16f,
                           HammerOver = .07f, HammerFall = .22f;

        // Notches drawn back from the bell (0: on it).
        public static float HammerPull(double t)
        {
            const double period = Tick * StrikeEvery;
            float u = (float)Mod(t - StrikeTime(0), period);        // since the last strike
            if (u < HammerBounce)
                return .45f * Mathf.Exp(-5f * u) * Mathf.Abs(Mathf.Sin(u * Mathf.PI / .2f)) * (1f - u / HammerBounce)
                       + HammerRest * Ease(u / HammerBounce);
            float fall = (float)period - HammerFall;
            if (u >= fall)
            {
                float k = (u - fall) / HammerFall;
                return (StrikeEvery - 1) * (1f - k * k);
            }
            float pull = HammerRest;
            for (int notch = 0; notch < StrikeEvery - 1; notch++)
            {
                float from = Tick * (notch + 1) - Step;              // the drawing ticks: 2.1 s and 4.6 s after a strike
                if (u < from) break;
                float k = u - from, was = pull, to = notch + 1;
                pull = k < HammerRise ? Mathf.Lerp(was, to + HammerOver, Ease(k / HammerRise))
                                      : to + HammerOver * (1f - Ease((k - HammerRise) / HammerSettle));
            }
            return pull;
        }

        // Degrees up from the builder's hanging pose.
        public static float HammerAngle(double t) => HammerStrike - NotchLift * HammerPull(t);

        // ③→④ The louvres: the ringer's boy holds them open 5 s and shut 3 s (his own time, not the tick).
        public const float LouvreOpen = 5f, LouvreShut = 3f, LouvreWarn = .8f, LouvreTurn = .3f, LouvreAngle = 60f;
        public static bool LouvresOpen(double t) => Mod(t, LouvreOpen + LouvreShut) < LouvreOpen;
        public static bool LouvresWarn(double t) { double u = Mod(t, LouvreOpen + LouvreShut); return u >= LouvreOpen - LouvreWarn && u < LouvreOpen; }
        public static long LouvreRound(double t) => (long)Math.Floor(t / (LouvreOpen + LouvreShut));
        // The slats' tilt from flat (shut): LouvreAngle while open.
        public static float LouvreTilt(double t)
        {
            float u = (float)Mod(t, LouvreOpen + LouvreShut);
            if (u < LouvreOpen) return LouvreAngle * Ease(u / LouvreTurn);
            return LouvreAngle * (1f - Ease((u - LouvreOpen) / LouvreTurn));
        }

        // ④ The noon chime hammers (state: RoyalClockTowerHammers.cs): five rows of two levers over the bell well.
        public const int Rows = 5;
        public const float LeverL = 4f, RowBeam = 2f, LeverW = .7f, LeverThick = .4f, LeverTrip = 2.2f, LeverSettle = .25f, LeverSwing = .4f,
                           LeverDrop = 25f, LeverEnd = 1.5f, NetDelay = 3.5f;
        public static readonly float[] LeverX = { -1f, 1f };
        public static float RowStart(int row) => RoyalClockTowerBuilder.WalkZ1 + row * (LeverL + RowBeam);   // 23.5, 29.5 ...

        // ⑤ The minute hand: on the escapement, one numeral (30 degrees) on every tick, clockwise as seen from the bridge -
        //    down the dial's west half. It sweeps onto its numeral in the Step after the tick.
        public const int Ledges = 6, HandStart = 0;
        public const float DialY = 14f, DialR = 8f, NumR = 6.8f, HandL = 7.6f, HandSweepAt = .2f, HandWarn = .6f;
        public static int HandAt(double t) => (int)Mod(HandStart + TickOf(t), 12);
        // R1098 (12-18 Steam test): in double and wrapped to a turn before the float. 30 degrees x the tick count of the
        // match's Unix-time clock is 2e10 degrees, a float's step there 2048: the hand's picture stood still for minutes at a
        // wrong angle while HandAt swept the ledges on time.
        public static float HandAngle(double t) => (float)Mod(30.0 * (HandStart + TickOf(t) - 1 + (double)Ease(InTick(t) / Step)), 360.0);
        public static Vector2 Numeral(int k)
        {
            float a = 30f * k * Mathf.Deg2Rad;
            return new Vector2(-NumR * Mathf.Sin(a), DialY + NumR * Mathf.Cos(a));
        }
    }

    // What the pictures of a device look like at a clock time (the warnings): LateUpdate in Play, the edit-mode pictures of
    // RoyalClockTowerValidation.
    public interface ITowerPicture
    {
        void PosePicture(double time);
    }

    // ① The pendulum: this object is its pivot (built hanging straight down), turning about the section's z. Its lens is
    //    solid and cannot be held; whoever it meets is knocked the way it goes, once a sweep. Only on the PC that simulates
    //    the characters (ObstacleClock.Authority), as every hit here.
    public sealed class TowerPendulum : RampartMover, ITowerPicture
    {
        [SerializeField] Transform lens;
        [SerializeField] float push = 4.5f, lift = 1.5f, knockdown = .6f;

        readonly Collider[] near = new Collider[48];
        readonly HashSet<ImportedObstacleActor> struck = new HashSet<ImportedObstacleActor>();
        long struckSweep = long.MinValue;

        public int Hits { get; private set; }

        public void Configure(Transform lensBody) => lens = lensBody;

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = Vector3.zero;
            turn = Quaternion.AngleAxis(T.PendulumAngle(time), Vector3.forward);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority || lens == null) return;
            double now = ObstacleClock.Now + phase;
            long sweep = T.PendulumSweep(now);
            if (sweep != struckSweep) { struck.Clear(); struckSweep = sweep; }
            Vector3 centre = lens.position;
            float reach = T.BobR + .15f;
            int n = Physics.OverlapBoxNonAlloc(centre, new Vector3(reach, reach, T.BobT * .5f + .2f), near, StartRotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = StartRotation * new Vector3(T.PendulumGoing(now) * push, lift, 0f);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || struck.Contains(actor)) continue;
                Vector3 off = Quaternion.Inverse(StartRotation) * (near[i].ClosestPoint(centre) - centre);
                if (new Vector2(off.x, off.y).magnitude > reach) continue;   // the box's corners are not the lens
                struck.Add(actor);
                actor.AddObstacleHit(hit, knockdown);
                Hits++;
                Struck?.Invoke(actor);
            }
        }

        // R1098 12-19: a pawn the lens knocked away, on the PC that gave the knock (RoyalClockTowerSound sends it on as a
        // course hit, so every PC hears it).
        public event Action<ImportedObstacleActor> Struck;

        public void PosePicture(double time) { }
    }

    // ② A winding drum: a wooden drum that does not move (one round collider) but says its top runs sideways
    //    (IMovingSurface, the cargo belt's way), so a pawn on its back is carried east while the clockmaker winds and jolted
    //    west on each tick of his rest. Its bands (a picture) turn with the clock, the crank's handle says what is coming
    //    (violet: winding, green: resting, red: about to wind) and its weight in the shaft goes up and down. This object is
    //    the drum's axis, at its middle; local z along it.
    public sealed class WindingDrum : MonoBehaviour, IMovingSurface, IRampartPreview, ITowerPicture
    {
        [SerializeField] int index;
        [SerializeField] Transform bands, weight;
        [SerializeField] Renderer crank;
        [SerializeField] Material winding, resting, warn;
        [SerializeField] float radius = T.DrumD * .5f, length = T.DrumL;

        Vector3 weightHome;
        bool weightKnown;

        public int Index => index;

        // Only on the drum's round face (within reach of it, between its ends): the ends stand still.
        public Vector3 PointVelocity(Vector3 worldPoint)
        {
            var p = transform.InverseTransformPoint(worldPoint);
            if (Mathf.Abs(p.z) > length * .5f + .05f) return Vector3.zero;
            float r = new Vector2(p.x, p.y).magnitude;
            if (r < radius - .4f || r > radius + .6f) return Vector3.zero;
            float w = -T.DrumSide(index, ObstacleClock.Now) / radius;   // about +z: a top that runs +x turns the other way
            return transform.TransformDirection(new Vector3(-p.y * w, p.x * w, 0f));
        }

        public Quaternion DeltaRotation => Quaternion.identity;

        public void Configure(int i, Transform turningBands, Transform shaftWeight, Renderer crankHandle, Material windingMaterial, Material restingMaterial, Material warnMaterial)
        {
            index = i;
            bands = turningBands;
            weight = shaftWeight;
            crank = crankHandle;
            winding = windingMaterial;
            resting = restingMaterial;
            warn = warnMaterial;
        }

        // (12-16) The crank (its pivot on the shaft at the wheel, local x along the shaft) turns with the drum through its
        // pinion. The running block: the drum's fall (its pivot where it leaves the coils), the clock's fall (its pivot
        // where it leaves the clock barrel) - each local -y down to the sheave's middle, made at the weight's lowest
        // (FallLength(.., 0)) and stretched to the weight; the sheave on the weight (about local z) and the clock barrel
        // (about local z). The falls' rope pictures slide along with the rope (their texture's offset), so the rope is
        // seen going onto the drum and off the clock barrel.
        [SerializeField] Transform crankTurn, drumFall, clockFall, sheave, clockBarrel;
        Renderer[] drumFallViews, clockFallViews;
        int drumFallKids = -1, clockFallKids = -1;
        MaterialPropertyBlock fallBlock;
        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        const float RopeTile = .3f;                    // CT_Rope's tile (m)

        public void Gearing(Transform crankShaft, Transform drumRope, Transform clockRope, Transform weightSheave, Transform barrel)
        {
            crankTurn = crankShaft;
            drumFall = drumRope;
            clockFall = clockRope;
            sheave = weightSheave;
            clockBarrel = barrel;
        }

        // A fall's length from its top down to the sheave's middle with the weight `lift` up.
        public static float FallLength(float top, float lift) => top - (T.WeightY + lift + T.SheaveUp);

        void Slide(Transform fall, ref Renderer[] views, ref int kids, float top, float lift, float along)
        {
            if (fall == null) return;
            float stretch = FallLength(top, lift) / FallLength(top, 0f);
            fall.localScale = new Vector3(1f, stretch, 1f);
            // (the dressing hangs the rope model under the fall after the drum first posed: look again when it has)
            if (views == null || kids != fall.childCount) { views = fall.GetComponentsInChildren<Renderer>(true); kids = fall.childCount; }
            fallBlock ??= new MaterialPropertyBlock();
            float k = 1f / RopeTile;
            // The rope's UV v runs down the fall in metres (the picture's at the weight's lowest): a point of rope `along`
            // further up is where the texture now shows it.
            var st = new Vector4(k, k * stretch, 0f, Mathf.Repeat(along * k, 1f));
            foreach (var r in views)
            {
                if (r == null) continue;
                r.GetPropertyBlock(fallBlock);
                fallBlock.SetVector(BaseMapST, st);
                r.SetPropertyBlock(fallBlock);
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time) => PosePicture(time);

        public void PosePicture(double time)
        {
            // R1098 (12-18 Steam test): the runs since the clock's zero stay doubles and each turn is wrapped (Turn) before it
            // becomes a float - in a match they are 2e9 m (RoyalClockTowerTimes.DrumTravel).
            double travel = T.DrumTravel(index, time), taken = T.RopeIn(index, time), given = T.RopeOut(index, time);
            float turn = Turn(travel / radius);
            if (bands != null) bands.localRotation = Quaternion.AngleAxis(-turn, Vector3.forward);
            // The crown's teeth at the pinion (+x of the axis) run +y as the drum turns -z; the pinion meets them on its
            // north (+z) side, so it turns +x, CrownTeeth / PinionTeeth as far.
            if (crankTurn != null) crankTurn.localRotation = Quaternion.AngleAxis(Turn(travel / radius * T.CrownTeeth / T.PinionTeeth), Vector3.right);
            var m = T.DrumWarn(index, time) ? warn : T.DrumWinding(index, time) ? winding : resting;
            if (crank != null && m != null) crank.sharedMaterial = m;
            float lift = T.WeightLift(index, time);
            // The drum's fall runs up onto the coils (the rope moving up: the texture shows rope from further down), the
            // clock's fall runs down off its barrel. Only where the rope stands in its tile shows: wrapped to RopeTile first.
            Slide(drumFall, ref drumFallViews, ref drumFallKids, T.DrumY, lift, (float)(taken % RopeTile));
            Slide(clockFall, ref clockFallViews, ref clockFallKids, T.ClockY, lift, (float)(-given % RopeTile));
            // The sheave: the drum's fall (its east side) goes up `taken`, the clock's (west) down `given`, the weight up
            // half their difference - it turns (taken + given) / 2 / SheaveR about +z (east side up).
            if (sheave != null) sheave.localRotation = Quaternion.AngleAxis(Turn((taken + given) * .5 / T.SheaveR), Vector3.forward);
            // The clock barrel lets its rope off its east side downwards: about -z.
            if (clockBarrel != null) clockBarrel.localRotation = Quaternion.AngleAxis(Turn(-given / T.ClockR), Vector3.forward);
            if (weight == null) return;
            if (!weightKnown) { weightKnown = true; weightHome = weight.localPosition; }
            weight.localPosition = weightHome + new Vector3(0f, lift, 0f);
        }

        // R1098 (12-18 Steam test): an angle in radians, any size, as degrees within one turn (wrapped in double).
        static float Turn(double radians) => (float)(radians * (180.0 / Math.PI) % 360.0);
    }

    // ②→③ The oiler: a figure (a picture) on his round of the two ladders. Coming down ladder 1 he steps on whoever is on
    //    it under him; going up ladder 2 he shoulders off whoever he overlaps - a 'let go' hit east, once a pass. A pawn
    //    standing on the platform is not touched. This object sits at the section's origin.
    public sealed class TowerOiler : MonoBehaviour, IRampartPreview, ITowerPicture
    {
        [SerializeField] Transform figure;
        [SerializeField] float push = 2.5f, knockdown = 0f;

        readonly Collider[] near = new Collider[32];
        readonly HashSet<ImportedObstacleActor> struck = new HashSet<ImportedObstacleActor>();
        long struckPass = long.MinValue;

        public int Hits { get; private set; }
        // R1098 12-19: a pawn he knocked off a ladder, on the PC that judged it (RoyalClockTowerSound sends it on as a course hit).
        public event Action<ImportedObstacleActor> Struck;

        public void Configure(Transform oilerFigure) => figure = oilerFigure;

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            int s = T.Oiler(now, out Vector3 feet);
            if (s != 0 && s != 2) return;
            long pass = T.OilerLap(now) * 2 + (s == 2 ? 1 : 0);
            if (pass != struckPass) { struck.Clear(); struckPass = pass; }
            // Down: from under his feet to his shoulders. Up: his own height.
            Vector3 centre = new Vector3(T.OilerOnLadderX, feet.y + (s == 0 ? .2f : .9f), feet.z), half = new Vector3(.55f, 1f, T.LadderHalf + .05f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = transform.TransformDirection(new Vector3(push, 0f, 0f));
            float deck = RoyalClockTowerBuilder.DeckY;
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || struck.Contains(actor)) continue;
                if (transform.InverseTransformPoint(actor.Position).y < deck + .35f) continue;   // standing on the platform
                struck.Add(actor);
                actor.AddObstacleHit(hit, knockdown);
                Hits++;
                Struck?.Invoke(actor);
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time) => PosePicture(time);

        public void PosePicture(double time)
        {
            if (figure == null) return;
            int s = T.Oiler(time, out Vector3 feet);
            figure.localPosition = feet;
            // On a ladder he faces it (west); on the roof and the platform, the way he walks.
            figure.localRotation = Quaternion.Euler(0f, s == 0 || s == 2 ? 270f : s == 1 ? 0f : 180f, 0f);
        }
    }

    // ③ The great bell's ring: for RingShake after each strike the whole frame rings. A pawn with its feet on one of the
    //    walked beams is shaken off across it (once a strike; knocked down); a pawn hanging from a beam's side has its
    //    feet a metre lower and is left alone - only a 'let go' hit moves it, and this is not one for it. The beams' tops
    //    (pictures) go red while it rings; the hammer (a picture) is drawn back a notch a tick, red on its second, and
    //    springs in onto the bell at the strike (RoyalClockTowerTimes.HammerAngle, 12-18). This object
    //    sits at the section's origin.
    public sealed class BellRing : MonoBehaviour, IRampartPreview, ITowerPicture
    {
        [SerializeField] Vector4[] beams = new Vector4[0];        // x0, x1, z0, z1 of each walked piece
        [SerializeField] Renderer[] tops = new Renderer[0];
        [SerializeField] Transform hammer;
        [SerializeField] Renderer hammerHead;
        [SerializeField] Material still, ringing, headStill, headWarn;
        [SerializeField] float top = RoyalClockTowerBuilder.BeamY, push = 3f, lift = 1f, knockdown = .8f;

        readonly Collider[] near = new Collider[64];
        readonly HashSet<ImportedObstacleActor> struck = new HashSet<ImportedObstacleActor>();
        long struckStrike = long.MinValue;

        public int Beams => beams.Length;
        public int Shaken { get; private set; }
        // R1098 12-19: a pawn the ringing frame shook off, on the PC that judged it (RoyalClockTowerSound sends it on as a course hit).
        public event Action<ImportedObstacleActor> ShakenOff;

        public void Configure(Vector4[] walked, Renderer[] topPictures, Transform hammerPivot, Renderer hammerHeadPicture,
                              Material stillTop, Material ringingTop, Material stillHead, Material warnHead)
        {
            beams = walked;
            tops = topPictures;
            hammer = hammerPivot;
            hammerHead = hammerHeadPicture;
            still = stillTop;
            ringing = ringingTop;
            headStill = stillHead;
            headWarn = warnHead;
        }

        // Feet standing on a walked beam: over it (0.1 m to spare), from 0.3 m under its top to 0.6 m over it.
        public bool Stands(Vector3 localFeet, out int beam)
        {
            for (beam = 0; beam < beams.Length; beam++)
            {
                Vector4 b = beams[beam];
                if (localFeet.x < b.x - .1f || localFeet.x > b.y + .1f || localFeet.z < b.z - .1f || localFeet.z > b.w + .1f) continue;
                if (localFeet.y >= top - .3f && localFeet.y <= top + .6f) return true;
            }
            beam = -1;
            return false;
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            if (!T.Ringing(now, out long strike)) return;
            if (strike != struckStrike) { struck.Clear(); struckStrike = strike; }
            for (int k = 0; k < beams.Length; k++)
            {
                Vector4 b = beams[k];
                Vector3 centre = new Vector3((b.x + b.y) * .5f, top + .9f, (b.z + b.w) * .5f), half = new Vector3((b.y - b.x) * .5f + .1f, 1.2f, (b.w - b.z) * .5f + .1f);
                int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                bool alongZ = b.w - b.z > b.y - b.x;
                for (int i = 0; i < n; i++)
                {
                    var actor = ImportedObstacleActor.Find(near[i]);
                    if (actor == null || !actor.CanReceiveObstacle || struck.Contains(actor)) continue;
                    Vector3 feet = transform.InverseTransformPoint(actor.Position);
                    if (!Stands(feet, out _)) continue;
                    struck.Add(actor);
                    // Across the beam, to the side the pawn already leans to.
                    float side = alongZ ? (feet.x >= centre.x ? 1f : -1f) : (feet.z >= centre.z ? 1f : -1f);
                    Vector3 hit = alongZ ? new Vector3(side * push, lift, 0f) : new Vector3(0f, lift, side * push);
                    actor.AddObstacleHit(transform.TransformDirection(hit), knockdown);
                    Shaken++;
                    ShakenOff?.Invoke(actor);
                }
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time) => PosePicture(time);

        public void PosePicture(double time)
        {
            var m = T.Ringing(time, out _) ? ringing : still;
            foreach (var r in tops)
                if (r != null && m != null) r.sharedMaterial = m;
            // The hammer's arm points west from its pivot; turning it up (about -z) brings its head in to the bell.
            if (hammer != null) hammer.localRotation = Quaternion.AngleAxis(-T.HammerAngle(time), Vector3.forward);
            var h = T.HammerNotch(time) == T.StrikeEvery - 1 ? headWarn : headStill;
            if (hammerHead != null && h != null) hammerHead.sharedMaterial = h;
        }
    }

    // ③→④ The louvres of the bell loft's south window: one unseen collider the height of the window. Open, it is held and
    //    climbed (the slats are rungs); shut, it carries NoClimbSurface - and whoever is on it as it shuts is let go (once
    //    a round), a face that turns unholdable does not drop a hand already on it. The slats are pictures: tilted and
    //    orange while open, red for the last LouvreWarn before they shut, flat and slate when shut. This object sits at the
    //    section's origin.
    public sealed class LouvreWindow : MonoBehaviour, IRampartPreview, ITowerPicture
    {
        [SerializeField] NoClimbSurface shutMark;
        [SerializeField] Transform[] slats = new Transform[0];
        [SerializeField] Renderer[] skins = new Renderer[0];
        [SerializeField] Material open, warn, shut;
        [SerializeField] Vector3 boxCentre, boxHalf;       // in front of the window, the climbers' place
        [SerializeField] float floor, top, push = 1.2f;

        readonly Collider[] near = new Collider[48];
        readonly HashSet<ImportedObstacleActor> dropped = new HashSet<ImportedObstacleActor>();
        long droppedRound = long.MinValue;

        public int Dropped { get; private set; }
        // R1098 12-19: a pawn the shutting louvres let go, on the PC that judged it (RoyalClockTowerSound sends it on as a course hit).
        public event Action<ImportedObstacleActor> LetGo;
        public bool Shut => shutMark != null && shutMark.enabled;

        public void Configure(NoClimbSurface mark, Transform[] slatPivots, Renderer[] slatSkins, Material openMaterial, Material warnMaterial, Material shutMaterial,
                              Vector3 climbersCentre, Vector3 climbersHalf, float bracketTop, float sillTop)
        {
            shutMark = mark;
            slats = slatPivots;
            skins = slatSkins;
            open = openMaterial;
            warn = warnMaterial;
            shut = shutMaterial;
            boxCentre = climbersCentre;
            boxHalf = climbersHalf;
            floor = bracketTop;
            top = sillTop;
        }

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            bool isOpen = T.LouvresOpen(now);
            if (shutMark != null && shutMark.enabled == isOpen) shutMark.enabled = !isOpen;
            if (isOpen || !ObstacleClock.Authority) return;
            long round = T.LouvreRound(now);
            if (round != droppedRound) { dropped.Clear(); droppedRound = round; }
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(boxCentre), boxHalf, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = transform.TransformDirection(new Vector3(0f, 0f, push));
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || dropped.Contains(actor)) continue;
                float y = transform.InverseTransformPoint(actor.Position).y;
                if (y < floor + .4f || y > top - .2f) continue;   // on the bracket, or already over the sill
                dropped.Add(actor);
                actor.AddObstacleHit(hit, 0f);
                Dropped++;
                LetGo?.Invoke(actor);
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time)
        {
            if (shutMark != null) shutMark.enabled = !T.LouvresOpen(time);
            PosePicture(time);
        }

        public void PosePicture(double time)
        {
            var turn = Quaternion.Euler(T.LouvreTilt(time), 0f, 0f);
            foreach (var s in slats)
                if (s != null) s.localRotation = turn;
            var m = T.LouvresWarn(time) ? warn : T.LouvresOpen(time) ? open : shut;
            foreach (var r in skins)
                if (r != null && m != null) r.sharedMaterial = m;
        }
    }

    // ⑤ The minute hand on the north dial: a picture (no collider) that steps a numeral a tick. The numeral ledge it lies
    //    on is swept: whoever has his feet on it, from the sweep (HandSweepAt after the tick) to the next tick, is knocked
    //    out over the ravine, once a tick. Its spade goes red for the last HandWarn before it steps. This object sits at
    //    the section's origin.
    public sealed class MinuteHand : MonoBehaviour, IRampartPreview, ITowerPicture
    {
        [SerializeField] Transform hand;
        [SerializeField] Renderer spade;
        [SerializeField] Material still, warn;
        [SerializeField] float ledgeZ0, ledgeZ1, ledgeHalf = 1f, outwards = 3.5f, lift = 2f, knockdown = 1f;

        readonly Collider[] near = new Collider[48];
        readonly HashSet<ImportedObstacleActor> swept = new HashSet<ImportedObstacleActor>();
        long sweptTick = long.MinValue;

        public int Swept { get; private set; }
        // A pawn swept off its ledge (on the PC that judged it: R1098 sound, B27).
        public event Action<ImportedObstacleActor> SweptOff;

        public void Configure(Transform handPivot, Renderer spadePicture, Material stillMaterial, Material warnMaterial, float z0, float z1)
        {
            hand = handPivot;
            spade = spadePicture;
            still = stillMaterial;
            warn = warnMaterial;
            ledgeZ0 = z0;
            ledgeZ1 = z1;
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            int k = T.HandAt(now);
            if (k >= T.Ledges || T.InTick(now) < T.HandSweepAt) return;
            long tick = T.TickOf(now);
            if (tick != sweptTick) { swept.Clear(); sweptTick = tick; }
            Vector2 at = T.Numeral(k);
            Vector3 centre = new Vector3(at.x, at.y + .9f, (ledgeZ0 + ledgeZ1) * .5f), half = new Vector3(ledgeHalf + .1f, 1.2f, (ledgeZ1 - ledgeZ0) * .5f + .1f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 hit = transform.TransformDirection(new Vector3(0f, lift, outwards));
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || swept.Contains(actor)) continue;
                Vector3 feet = transform.InverseTransformPoint(actor.Position);
                if (Mathf.Abs(feet.x - at.x) > ledgeHalf + .1f || feet.z < ledgeZ0 - .1f || feet.z > ledgeZ1 + .1f) continue;
                if (feet.y < at.y - .3f || feet.y > at.y + .8f) continue;
                swept.Add(actor);
                actor.AddObstacleHit(hit, knockdown);
                Swept++;
                SweptOff?.Invoke(actor);
            }
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time) => PosePicture(time);

        public void PosePicture(double time)
        {
            // Built pointing up (XII); a turn about +z takes it west: clockwise for whoever looks from the bridge.
            if (hand != null) hand.localRotation = Quaternion.AngleAxis(T.HandAngle(time), Vector3.forward);
            var m = T.InTick(time) > T.Tick - T.HandWarn ? warn : still;
            if (spade != null && m != null) spade.sharedMaterial = m;
        }
    }
}
