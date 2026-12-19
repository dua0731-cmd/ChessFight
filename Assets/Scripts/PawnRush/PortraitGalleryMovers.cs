using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush
{
    // The royal portrait gallery's clocked devices (왕실 초상화 회랑, R1066 design v0.1, R1068 grey box): the empty frames
    // carried across the gallery floor, the keepers' eye holes on the servants' stair, the hanging racks of the picture
    // store, the boards moved along the frame beam and the skylight's shading louvers. Every one is a pure function of the
    // shared obstacle clock (PortraitGalleryTimes, the C# twin of ArtSource/PawnRush/PortraitGallery/portrait_gallery_layout.py);
    // nothing here is sent. What people change by pushing and standing - the revolving portrait door, the restorer's seesaw
    // plank, the portrait rooms - is state: PortraitGalleryState.cs. The movers reuse the rooks' rampart walk's base
    // (RampartMover: built at a reference pose, `Local` gives the offset at a time, `Preview` poses it in Edit mode).

    // The design's time functions, in the section frame (x east, y up, z north, metres, seconds).
    public static class PortraitGalleryTimes
    {
        public static double Mod(double a, double n) { double r = a % n; return r < 0.0 ? r + n : r; }
        public static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }
        // 12-19 (the user: "판정을 제대로 타이밍대로 맞추고"): the beam board's lift, 0 .. 1 over BoardLift - out of the slot at
        // once (twice the even speed at first), easing to the top. Then ("예고 된 후 레그돌 기물 발이랑 판자랑 타이밍을 못맞추는 거 같아") the slot's
        // collider rises with it (BeamBoard), so this is also how hard the board throws the feet on it.
        public static float BoardRise(float k) { k = Mathf.Clamp01(k); float o = 1f - k; return 1f - o * o; }

        // The three bridges cross the gallery on the slant, 20 m east-west and 6 m north-south: 20.88 m each.
        public static readonly float BridgeL = Mathf.Sqrt(20f * 20f + 6f * 6f);

        // ① The empty frames: pairs of workers carry a gilt frame on edge from the store door in the west wall to the
        //    hanging places at the east wall (x -10.6 -> 10.6, 1.2 m/s), one every 6 s in each of the three lanes between the
        //    crate rows. The frame fills the lane (3.6 m, the workers at its ends the rest): bottom bar 0.03 - 0.18 m, top bar
        //    1.48 - 1.63 m - a dive goes through the 3.3 x 1.3 m hole, a run or a jump meets the top bar.
        public static readonly float[] LaneZ0 = { 15f, 22.8f, 30.6f }, LaneZ1 = { 19.8f, 27.6f, 35.4f };
        public static readonly float[] FrameAt = { 0f, 2f, 4f };
        public const float FrameW = 3.6f, FrameH = 1.6f, FrameLow = .03f, FrameBar = .15f, FrameSpeed = 1.2f, FrameEvery = 6f;
        public const float FrameX0 = -10.6f, FrameX1 = 10.6f;
        public const int FramesPerLane = 3;
        public const float FrameCycle = FrameEvery * FramesPerLane;
        public static float FrameSpan => (FrameX1 - FrameX0) / FrameSpeed;   // 17.67 s across; 0.33 s in the east wall

        // Frame j of a lane: its x (it waits in the east wall at the end of a trip, then starts again in the west wall).
        public static float FrameX(int lane, int j, double t)
        {
            double age = Mod(t - FrameAt[lane] - j * FrameEvery, FrameCycle);
            return FrameX0 + (float)Math.Min(age, FrameSpan) * FrameSpeed;
        }

        public static long FrameTrip(int lane, int j, double t) => (long)Math.Floor((t - FrameAt[lane] - j * FrameEvery) / FrameCycle);

        // ①→② The revolving portrait door's servant: every 10 s a servant with a portrait under his arm pushes the door the
        //    other way from the passage side (weight 3) for 2 s; the bell on its frame rings 1 s before.
        public const float DoorR = 2.6f, DoorH = 3.2f, ServantEvery = 10f, ServantWarn = 1f, ServantTurn = 2f, ServantWeight = 3f;
        public static readonly float[] DoorTurn = { 2f, 1.3f, 1f };   // s a quarter turn, by pushers (1, 2, 3 or more)

        // 0 away, 1 the bell (the warning), 2 pushing.
        public static int Servant(double t)
        {
            float u = (float)Mod(t, ServantEvery);
            if (u >= ServantEvery - ServantTurn) return 2;
            return u >= ServantEvery - ServantTurn - ServantWarn ? 1 : 0;
        }

        // ② The eye holes: the keepers put an eye to a portrait on the gallery side of the servants' stair. Its eyes glow
        //    (0.8 s, the warning), then two red beams cross the passage (2 s, 2.6 m of the way). Whoever moves faster than
        //    0.5 m/s in a lit beam for a quarter of a second - pushed or not - is caught and carried down. Five eyes: four on
        //    the stair, one at the ladder to the bridge.
        public static readonly float[] EyeZ = { 51.5f, 55.5f, 59.5f, 63.5f, 69.6f };
        public static readonly float[] EyeAt = { 0f, 3f, 1.5f, 4.5f, .75f };
        public const float EyeCycle = 6f, EyeWarn = .8f, EyeLit = 2f, EyeZone = 2.6f, Spotted = .5f, SpottedFor = .25f, CarryDown = 2f;

        // 0 dark, 1 its eyes glowing (the warning), 2 the beams lit.
        public static int Eye(int i, double t)
        {
            float u = (float)Mod(t - EyeAt[i], EyeCycle);
            if (u < EyeWarn) return 1;
            return u < EyeWarn + EyeLit ? 2 : 0;
        }

        // ③ The restorer's seesaw: a 10.4 m plank on one trestle in the middle of the scaffold bridge. The restorer (weight 3,
        //    with his buckets) walks it end to end at 1 m/s and paints 2.5 s at each end; the plank tips toward the heavier
        //    side at 6 degrees a second, at most 12 degrees (its ends 1.08 m off the fixed boards).
        public const float SeeL = 10.4f, SeeWide = 2.2f, SeeMax = 12f, SeeRate = 6f, RestorerWeight = 3f, RestorerV = 1f, RestorerPaint = 2.5f;
        public const float SeeHalf = SeeL * .5f, SeeCycle = 2f * (SeeL / RestorerV + RestorerPaint);
        public const float SeeK = SeeMax / (RestorerWeight * SeeHalf);   // degrees per unit of weight per metre from the trestle

        // R1083 12-16 (the user: "여기 기물이 판자에 통과 되고", then "응, 옮겨줘"): where the restorer stands - her body (its
        // collider) and her picture - is RestorerInset short of each end: at the end, with the plank's end down by up to
        // 1.1 m, the fixed plank's end went through her. Her weight on the plank (Restorer) still goes to the end.
        public const float RestorerInset = .5f;
        public static float RestorerStands(double t) => Mathf.Clamp(Restorer(t), -(SeeHalf - RestorerInset), SeeHalf - RestorerInset);

        // Where the restorer's weight is along the plank: -SeeHalf the east end .. +SeeHalf the west end (the way's direction).
        public static float Restorer(double t)
        {
            float k = (float)Mod(t, SeeCycle), walk = SeeL / RestorerV;
            if (k < RestorerPaint) return -SeeHalf;
            k -= RestorerPaint;
            if (k < walk) return -SeeHalf + k * RestorerV;
            k -= walk;
            if (k < RestorerPaint) return SeeHalf;
            k -= RestorerPaint;
            return SeeHalf - k * RestorerV;
        }

        // The plank's angle the restorer alone gives it (+ = its west end down), followed at SeeRate from `seconds` before.
        public static float SeesawAlone(double t, float seconds = 30f, float dt = .05f)
        {
            float angle = 0f;
            for (double u = t - seconds; u <= t; u += dt)
                angle = Mathf.MoveTowards(angle, Mathf.Clamp(SeeK * RestorerWeight * Restorer(u), -SeeMax, SeeMax), SeeRate * dt);
            return angle;
        }

        // ④ The hanging racks: the store keeper pulls mesh panels out of the rack bay across the store's passage on their
        //    ceiling rails (4.5 m) and pushes them back. Two gates (z 86.5, 90.5): in 4 s, sliding out 2, out (the passage
        //    shut) 4, sliding in 2; 4 s apart. The climbing panel against the 3.5 m step (z 94.9, flush with its face): out 8 s, sliding in 2, in
        //    2, sliding out 2 - out, it is the only way up.
        public static readonly float[] GateZ = { 86.5f, 90.5f }, GateAt = { 0f, 4f };
        public const float GateCycle = 12f, GateShut = 4f, GateMove = 2f, PanelH = 3.6f, PanelSlide = 4.5f;
        public const float ClimbZ = 94.9f, ClimbCycle = 14f, ClimbOut = 8f, ClimbMove = 2f;

        // 0 in the bay .. 1 right across the passage.
        public static float Gate(int i, double t)
        {
            float k = (float)Mod(t - GateAt[i], GateCycle), tin = GateCycle - GateShut - 2f * GateMove;
            if (k < tin) return 0f;
            k -= tin;
            if (k < GateMove) return Ease(k / GateMove);
            k -= GateMove;
            if (k < GateShut) return 1f;
            return 1f - Ease((k - GateShut) / GateMove);
        }

        // The gate sliding out (closing on the passage).
        public static bool GateClosing(int i, double t)
        {
            float k = (float)Mod(t - GateAt[i], GateCycle), tin = GateCycle - GateShut - 2f * GateMove;
            return k >= tin && k < tin + GateMove;
        }

        public static long GateRound(int i, double t) => (long)Math.Floor((t - GateAt[i]) / GateCycle);

        public static float Climb(double t)
        {
            float k = (float)Mod(t, ClimbCycle);
            if (k < ClimbOut) return 1f;
            k -= ClimbOut;
            if (k < ClimbMove) return 1f - Ease(k / ClimbMove);
            k -= ClimbMove;
            float tin = ClimbCycle - ClimbOut - 2f * ClimbMove;
            if (k < tin) return 0f;
            return Ease((k - tin) / ClimbMove);
        }

        public static bool ClimbGoingIn(double t)
        {
            float k = (float)Mod(t, ClimbCycle);
            return k >= ClimbOut && k < ClimbOut + ClimbMove;
        }

        public static long ClimbRound(double t) => (long)Math.Floor(t / ClimbCycle);

        // ⑤ The boards on the frame beam: 14 loose boards (1.5 x 2 m) on the beam's brackets, slot 0 at the west end (the
        //    way runs west to east). Three hanging crews, a third of a cycle apart, each with a gap that creeps west, toward
        //    the runners, a board every 2.5 s: the crew grips the board west of its gap (0.6 s, the warning: red), lifts it
        //    (0.5 s - whoever is on it is thrown off), swings it over (0.8 s - the gap is two boards then) and lays it in the
        //    gap (0.6 s). Its first step lifts the east end's board onto the east landing's stack; the west end's slot gets a
        //    spare from the west landing's stack at the next.
        public const int Slots = 14, Crews = 3;
        public const float BoardWarn = .6f, BoardLift = .5f, BoardSwing = .8f, BoardLay = .6f;
        public const float BoardStep = BoardWarn + BoardLift + BoardSwing + BoardLay, GapCycle = Slots * BoardStep;
        public const float BoardY = -.065f;   // a laid board's middle in the beam's frame (its top 5 mm under the beam's level)

        // The grip's two jolts (12-19, the user: "예고를 다른 걸로 교체"): the gripped board hops JoltHigh twice, a half sine
        // HopLong long from each HopAt into the grip; its collider with it (BeamBoard), and the feet on it.
        public const float JoltHigh = .06f, HopLong = .16f;
        public static readonly float[] HopAt = { .14f, .42f };   // the second lands 0.02 s before the lift

        public static float BoardHop(float r)
        {
            foreach (float at in HopAt)
            {
                float u = (r - at) / HopLong;
                if (u >= 0f && u < 1f) return JoltHigh * Mathf.Sin(u * Mathf.PI);
            }
            return 0f;
        }

        // The lifted board u s after the grip: up (m over its laid place), z along the beam (zFrom to zTo) and its tilt
        // (degrees about the beam's way, its far side up: it turns its face to the crews). One pose for the crew's board
        // (BeamBoards.PosePicture), the workers' hooks (PortraitGalleryPoleWork) and, through the lift, the slot's own
        // collider (BeamBoard): they were three copies, the collider not one of them.
        public static void LiftPose(float u, float zFrom, float zTo, out float up, out float z, out float tilt)
        {
            if (u < BoardLift) { float k = BoardRise(u / BoardLift); up = .7f * k; z = zFrom; tilt = 35f * k; }
            else if (u < BoardLift + BoardSwing) { up = .7f; z = Mathf.Lerp(zFrom, zTo, Ease((u - BoardLift) / BoardSwing)); tilt = 35f; }
            else { float k = Mathf.Clamp01((u - BoardLift - BoardSwing) / BoardLay); up = .7f * (1f - k); z = zTo; tilt = 35f * (1f - k); }
        }

        // Slot j at time t: how far into its lift it is (0 .. BoardLift s, while a crew lifts it), else -1; `hop`, its jolt
        // while a crew grips it.
        public static float Lifting(int slot, double t, out float hop)
        {
            hop = 0f;
            for (int c = 0; c < Crews; c++)
            {
                Crew(c, t, out int s, out float r);
                if (Source(s) != slot) continue;
                if (r < BoardWarn) hop = BoardHop(r);
                else if (r < BoardWarn + BoardLift) return r - BoardWarn;
            }
            return -1f;
        }

        public static void Crew(int c, double t, out int step, out float r)
        {
            double k = Mod(t - c * GapCycle / Crews, GapCycle);
            step = Mathf.Min(Slots - 1, (int)(k / BoardStep));
            r = (float)(k - step * BoardStep);
        }

        // A number for each step of a crew (a lift tips once).
        public static long CrewStep(int c, double t) => (long)Math.Floor((t - c * GapCycle / Crews) / BoardStep);

        // The board a crew lifts at a step, and the slot it lays it in (-1: onto the east landing's stack).
        public static int Source(int step) => Slots - 1 - step;
        public static int Target(int step) => step == 0 ? -1 : Slots - step;

        // Slot j: 0 down, 1 gripped (the warning), 2 gone (a gap, or lifted and on its way).
        public static int Board(int slot, double t)
        {
            int state = 0;
            for (int c = 0; c < Crews; c++)
            {
                Crew(c, t, out int s, out float r);
                if (slot == (s == 0 ? 0 : Target(s))) state = 2;               // the gap (step 0: the west end still waits for its spare)
                if (slot == Source(s)) state = Mathf.Max(state, r < BoardWarn ? 1 : 2);
            }
            return state;
        }

        // ⑥ The shading louvers: the skylight walk's floor is 21 slats (1 m, 4 m across the walk) turning on their long axis.
        //    Standing, they shade the gallery and there is nothing to stand on. A servant at the east end turns the crank: a
        //    band of four slats lies flat and travels west at 2 m/s, a new band every 6 s; each slat takes 0.4 s to turn.
        public const int SlatCount = 21;
        public const float SkyWide = 4f, Band = 4f, WaveV = 2f, BandEvery = 6f, SlatTurn = .4f;
        public static float SlatL => BridgeL / SlatCount;

        // 1 flat (a floor) .. 0 standing; slat 0 at the walk's east end.
        public static float Slat(int i, double t)
        {
            float s = (i + .5f) * SlatL, best = 0f, span = (BridgeL + Band + SlatTurn) / WaveV;
            double k = Math.Floor(t / BandEvery);
            for (int j = 0; j <= (int)(span / BandEvery) + 1; j++)
            {
                float age = (float)(t - (k - j) * BandEvery);
                if (age < 0f || age > span + SlatTurn) continue;
                float u = age * WaveV - s, f;
                if (u < -SlatTurn) f = 0f;
                else if (u < 0f) f = (u + SlatTurn) / SlatTurn;
                else if (u <= Band) f = 1f;
                else if (u <= Band + SlatTurn) f = 1f - (u - Band) / SlatTurn;
                else f = 0f;
                if (f > best) best = f;
            }
            return best;
        }

        // ⑦ The portrait rooms: five partitions, each with two portraits of the same size - a servants' hidden door and a
        //    chute's canvas. Which is which is the section's seed (PortraitRooms).
        public static readonly float[] PartitionZ = { 143f, 146.5f, 150f, 153.5f, 157f };
        public static readonly float[] DoorWest = { -3f, 0f, -3f, 0f, -1.5f }, DoorEast = { 0f, 3f, 0f, 3f, 1.5f };
        public const float DoorW = 2.4f, DoorTall = 3.2f, PartT = 1f, ChuteDrop = 3.5f, FrameLine = .15f;

        public static float DoorX(int partition, int door) => door == 0 ? DoorWest[partition] : DoorEast[partition];
    }

    // What a device's pictures look like at a clock time (the warnings, the people): LateUpdate in Play, the edit-mode
    // pictures of PortraitGalleryValidation.
    public interface IGalleryPicture
    {
        void PosePicture(double time);
    }

    // Small things the gallery's devices share.
    public static class GalleryKit
    {
        // A character's weight on the door and the plank: its piece's (pawn 1, knight 0.8, rook 1.5, queen 2).
        public static float Weight(ICharacterDriver driver)
        {
            var owner = driver as Component;
            if (owner == null) return 1f;
            var piece = owner.GetComponentInParent<IPromotable>();
            if (piece == null) piece = owner.GetComponentInChildren<IPromotable>();
            return piece != null ? ChessPieces.Stats(piece.Piece).Weight : 1f;
        }

        public static IHitReceiver Hits(ICharacterDriver driver)
        {
            var owner = driver as Component;
            if (owner == null) return null;
            var hits = owner.GetComponentInParent<IHitReceiver>();
            return hits ?? owner.GetComponentInChildren<IHitReceiver>();
        }

        static readonly Collider[] near = new Collider[256];
        static readonly List<ICharacterDriver> found = new List<ICharacterDriver>();

        // Every character with a part in a box (one entry each). The list is reused: read it before asking again.
        public static List<ICharacterDriver> InBox(Vector3 centre, Vector3 halfExtents, Quaternion turn)
        {
            found.Clear();
            int n = Physics.OverlapBoxNonAlloc(centre, halfExtents, near, turn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var driver = near[i].GetComponentInParent<ICharacterDriver>();
                if (driver != null && driver.FollowTarget != null && !found.Contains(driver)) found.Add(driver);
            }
            return found;
        }
    }

    // ① An empty frame and the two workers who carry it across a lane (this object at the frame's foot, in the west wall
    //    at the reference pose). Its bars, posts and the workers are solid: a run or a jump meets the top bar, a dive goes
    //    through the hole, a frame coming the other way pushes whoever stands in the lane back (the workers do not stop).
    public sealed class CarriedFrame : RampartMover
    {
        [SerializeField] int lane, index;

        public int Lane => lane;
        public int Index => index;

        public void Configure(int laneIndex, int frameIndex)
        {
            lane = laneIndex;
            index = frameIndex;
        }

        public float X(double time) => T.FrameX(lane, index, time);

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(T.FrameX(lane, index, time) - T.FrameX0, 0f, 0f);
            turn = Quaternion.identity;
        }

        // Back to the store door at the end of a trip: a cut, not a sweep through the lane.
        protected override bool JumpsBetween(double from, double to) => T.FrameTrip(lane, index, from) != T.FrameTrip(lane, index, to);
    }

    // ② The keepers' eye holes on the servants' stair (this object at the section's origin). The beams and the glowing eyes
    //    are pictures on the clock; whoever moves in a lit beam is judged on the PC that simulates them
    //    (ObstacleClock.Authority): carried back to the foot of the stair (the ladder's eye: to the ladder's foot) and set
    //    down for 2 s. Standing still - and hanging still on the ladder - is safe.
    public sealed class EyeHoles : MonoBehaviour, IRampartPreview, IGalleryPicture
    {
        [SerializeField] Renderer[] glows = new Renderer[0];         // [eye * 4 + k]: the portrait's two eyes, the two holes
        [SerializeField] GameObject[] beams = new GameObject[0];     // [eye]: the beams and the lit stretch of the way
        [SerializeField] GameObject[] servants = new GameObject[0];  // [eye]: the servant who sets a caught one down
        [SerializeField] Vector3[] zoneCentre = new Vector3[0], zoneSize = new Vector3[0], backTo = new Vector3[0];   // section frame
        [SerializeField] Material dark, glowing, lit;

        struct Track
        {
            public Vector3 last;
            public float moving;
        }

        readonly Dictionary<ICharacterDriver, Track> watched = new Dictionary<ICharacterDriver, Track>();
        readonly HashSet<ICharacterDriver> seen = new HashSet<ICharacterDriver>();
        readonly List<ICharacterDriver> gone = new List<ICharacterDriver>();
        float[] setDownAt = new float[0];

        public int Count => zoneCentre.Length;
        public int Caught { get; private set; }
        public event Action<ICharacterDriver, int> Spotted;

        public void Configure(Renderer[] eyeGlows, GameObject[] eyeBeams, GameObject[] setters, Vector3[] centres, Vector3[] sizes, Vector3[] returns,
                              Material darkMaterial, Material glowMaterial, Material litMaterial)
        {
            glows = eyeGlows;
            beams = eyeBeams;
            servants = setters;
            zoneCentre = centres;
            zoneSize = sizes;
            backTo = returns;
            dark = darkMaterial;
            glowing = glowMaterial;
            lit = litMaterial;
        }

        public Vector3 ZoneCentre(int eye) => zoneCentre[eye];
        public Vector3 ZoneSize(int eye) => zoneSize[eye];
        public Vector3 BackTo(int eye) => backTo[eye];

        // R1083 12-19: where an eye portrait is, in the world (the middle of its eyes and holes) - PortraitGallerySound
        // plays its cover and its keeper there; the zone's middle when it has none.
        public Vector3 EyePlace(int eye)
        {
            var b = new Bounds();
            bool any = false;
            for (int k = 0; k < 4; k++)
            {
                int g = eye * 4 + k;
                if (g >= glows.Length || glows[g] == null) continue;
                if (any) b.Encapsulate(glows[g].bounds.center);
                else b = new Bounds(glows[g].bounds.center, Vector3.zero);
                any = true;
            }
            return any ? b.center : transform.TransformPoint(zoneCentre[eye]);
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now;
            float dt = Time.fixedDeltaTime;
            seen.Clear();
            for (int i = 0; i < zoneCentre.Length; i++)
            {
                if (T.Eye(i, now) != 2) continue;
                var inside = GalleryKit.InBox(transform.TransformPoint(zoneCentre[i]), zoneSize[i] * .5f, transform.rotation);
                for (int k = 0; k < inside.Count; k++)
                {
                    var driver = inside[k];
                    if (!seen.Add(driver)) continue;
                    if (Watch(driver, dt)) Catch(driver, i);
                }
            }
            gone.Clear();
            foreach (var pair in watched)
                if (!seen.Contains(pair.Key)) gone.Add(pair.Key);
            foreach (var driver in gone) watched.Remove(driver);
        }

        // True once it has moved faster than the limit for long enough in a lit beam.
        bool Watch(ICharacterDriver driver, float dt)
        {
            Vector3 at = driver.FollowTarget.position;
            if (!watched.TryGetValue(driver, out var track))
            {
                watched[driver] = new Track { last = at, moving = 0f };
                return false;
            }
            float speed = (at - track.last).magnitude / Mathf.Max(1e-4f, dt);
            track.last = at;
            track.moving = speed > T.Spotted ? track.moving + dt : 0f;
            watched[driver] = track;
            return track.moving >= T.SpottedFor;
        }

        void Catch(ICharacterDriver driver, int eye)
        {
            watched.Remove(driver);
            driver.Teleport(transform.TransformPoint(backTo[eye]), transform.rotation);
            GalleryKit.Hits(driver)?.ApplyHit(Vector3.zero, T.CarryDown, 0f, true);
            YardKit.ReportHit(driver, this, Vector3.zero, T.CarryDown);
            if (setDownAt.Length != servants.Length) setDownAt = new float[servants.Length];
            if (eye < setDownAt.Length) setDownAt[eye] = Time.time;
            Caught++;
            Spotted?.Invoke(driver, eye);
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time) => PosePicture(time);

        public void PosePicture(double time)
        {
            for (int i = 0; i < zoneCentre.Length; i++)
            {
                int s = T.Eye(i, time);
                var m = s == 2 ? lit : s == 1 ? glowing : dark;
                for (int k = 0; k < 4; k++)
                {
                    int g = i * 4 + k;
                    if (g < glows.Length && glows[g] != null && m != null) glows[g].sharedMaterial = m;
                }
                if (i < beams.Length && beams[i] != null) beams[i].SetActive(s == 2);
                if (i < servants.Length && servants[i] != null)
                    servants[i].SetActive(Application.isPlaying && i < setDownAt.Length && setDownAt[i] > 0f && Time.time - setDownAt[i] < T.CarryDown);
            }
        }
    }

    // ④ A hanging rack: a mesh panel on its ceiling rail, slid out of the rack bay across the store's passage by the store
    //    keeper (this object at the panel's east edge, built in the bay). A gate (0, 1) shuts the passage: whoever is in the
    //    closing gap is pushed back out along the passage, never squeezed. The climbing panel (-1) lies against the step's
    //    face while it is out; going back in it carries its climbers west, and the bay wall scrapes them off.
    public sealed class HangingRack : RampartMover, IMovingSurface
    {
        [SerializeField] int gate = -1;
        [SerializeField] Transform frame;
        [SerializeField] float floorY = 10f, passX0 = -14.5f, passX1 = -10.5f;
        [SerializeField] float push = 3f;

        readonly HashSet<ICharacterDriver> done = new HashSet<ICharacterDriver>();
        long doneRound = long.MinValue;

        public int Gate => gate;
        public int Pushed { get; private set; }
        public int Scraped { get; private set; }

        // R1083 12-19: on the PC that judged it, a character pushed out of the closing gap (false) or scraped off the
        // climbing rack (true) - PortraitGallerySound sends its sound on to every PC.
        public event Action<ICharacterDriver, bool> Struck;

        // 12-19 (user: "벽이랑 통과 돼서 그러는건데 … 떨어지지 말고 벽을 막아서 들어가지 못하게 해"): the bay wall stops
        // whoever holds or stands on a rack. A climber is carried by the surface's speed where it holds it (RideWall reads
        // IMovingSurface.PointVelocity) and a climbing body passes through walls, so a rack sliding back in carried its
        // climbers through the slot into the bay. Within WallStop of the wall line the rack no longer carries anyone west:
        // the mesh slides on into the wall behind their hands and they stay in the passage, still holding it (until its
        // edge passes them). Carrying east (coming out) is as before. Anyone who still got into the bay is put back on the
        // passage floor (Rescue). Both gates and the climbing rack.
        const float WallStop = .45f;

        Vector3 IMovingSurface.PointVelocity(Vector3 worldPoint)
        {
            var v = PointVelocity(worldPoint);
            var section = frame;
            if (section == null) return v;
            var local = section.InverseTransformDirection(v);
            if (local.x >= 0f || section.InverseTransformPoint(worldPoint).x > passX0 + WallStop) return v;
            local.x = 0f;
            return section.TransformDirection(local);
        }

        Quaternion IMovingSurface.DeltaRotation => DeltaRotation;

        public void Configure(int gateIndex, Transform sectionFrame, float floor, float x0, float x1)
        {
            gate = gateIndex;
            frame = sectionFrame;
            floorY = floor;
            passX0 = x0;
            passX1 = x1;
        }

        public float Out(double time) => gate >= 0 ? T.Gate(gate, time) : T.Climb(time);

        // The panel's east edge in the section frame (it slides from x0 - 0.6 out to x1 - 0.1).
        public float EastEdge(double time) => passX0 - .6f + T.PanelSlide * Out(time);

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            offset = new Vector3(T.PanelSlide * Out(time), 0f, 0f);
            turn = Quaternion.identity;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority) return;
            var section = frame;
            if (section == null) return;
            double now = ObstacleClock.Now + phase;
            if (gate >= 0) Squeeze(section, now);
            Rescue(section);
        }

        // The last metres of a closing gap: whoever is in it is pushed back along the passage, to the side they came from.
        void Squeeze(Transform section, double now)
        {
            if (!T.GateClosing(gate, now)) return;
            float edge = EastEdge(now);
            if (passX1 - edge > 2.2f) return;
            long round = T.GateRound(gate, now);
            if (round != doneRound) { done.Clear(); doneRound = round; }
            float z = T.GateZ[gate];
            Vector3 centre = new Vector3((edge + passX1) * .5f, floorY + 1.2f, z), half = new Vector3(Mathf.Max(.2f, (passX1 - edge) * .5f), 1.2f, .7f);
            var inside = GalleryKit.InBox(section.TransformPoint(centre), half, section.rotation);
            for (int i = 0; i < inside.Count; i++)
            {
                var driver = inside[i];
                if (!done.Add(driver)) continue;
                float side = section.InverseTransformPoint(driver.FollowTarget.position).z < z ? -1f : 1f;
                GalleryKit.Hits(driver)?.ApplyHit(section.TransformDirection(new Vector3(0f, .5f, side * push)), 0f, 0f, false);
                Pushed++;
                Struck?.Invoke(driver, false);
            }
        }

        // Whoever is in the wall's bay by this rack (it should not happen: the wall stops them, see WallStop) is put back
        // on the passage floor beside it, on its south side, facing on along the passage.
        void Rescue(Transform section)
        {
            float z = gate >= 0 ? T.GateZ[gate] : T.ClimbZ, x0 = passX0 - T.PanelSlide - .7f, x1 = passX0 - .3f, tall = 5f;
            Vector3 centre = new Vector3((x0 + x1) * .5f, floorY + tall * .5f, z), half = new Vector3((x1 - x0) * .5f, tall * .5f, .9f);
            var inside = GalleryKit.InBox(section.TransformPoint(centre), half, section.rotation);
            for (int i = inside.Count - 1; i >= 0; i--)
            {
                var driver = inside[i];
                if (section.InverseTransformPoint(driver.FollowTarget.position).x >= x1) continue;
                driver.Teleport(section.TransformPoint(new Vector3(passX0 + 1f, floorY, z - 1.4f)), section.rotation);
            }
        }
    }

    // ⑤ The boards on the frame beam (this object is the beam's frame: local z along the way, west to east, from the
    //    beam's middle; local +x the crews' side). Each slot's board is a collider switched by the clock, which jolts and
    //    rises with its picture (BeamBoard); a lifted board throws whoever stands on it off the beam (on the PC that
    //    simulates them) - 14 m down.
    public sealed class BeamBoards : MonoBehaviour, IRampartPreview, IGalleryPicture
    {
        const float ThrowOut = 2.6f, ThrowUp = 2.8f;   // m/s: the throw off a lifted board (Tip)
        static readonly Collider[] near = new Collider[64];

        [SerializeField] Collider[] boards = new Collider[0];
        [SerializeField] Renderer[] pictures = new Renderer[0];
        [SerializeField] Transform[] carried = new Transform[0], crews = new Transform[0];
        [SerializeField] Material wood, gripped;
        [SerializeField] float wide = 2f, knockdown = 1f;

        readonly HashSet<ICharacterDriver> done = new HashSet<ICharacterDriver>();
        long[] lifted = new long[0];

        public int Count => boards.Length;
        public int Tipped { get; private set; }
        // On the PC that judges: each character tipped off a lifted board (PortraitGallerySound sends it on as a course hit).
        public event Action<ICharacterDriver> Struck;

        // The crew's figure (its cradle on the rail), for PortraitGallerySound.
        public Transform CrewFigure(int c) => c >= 0 && c < crews.Length ? crews[c] : null;

        public void Configure(Collider[] boardColliders, Renderer[] boardPictures, Transform[] carriedBoards, Transform[] crewFigures, Material woodMaterial,
                              Material grippedMaterial, float width)
        {
            boards = boardColliders;
            pictures = boardPictures;
            carried = carriedBoards;
            crews = crewFigures;
            wood = woodMaterial;
            gripped = grippedMaterial;
            wide = width;
        }

        public static float SlotZ(int slot) => -T.BridgeL * .5f + (slot + .5f) * (T.BridgeL / T.Slots);

        void FixedUpdate()
        {
            double now = ObstacleClock.Now;
            Apply(now);
            if (!ObstacleClock.Authority) return;
            if (lifted.Length != T.Crews)
            {
                lifted = new long[T.Crews];
                for (int c = 0; c < lifted.Length; c++) lifted[c] = T.CrewStep(c, now);
            }
            for (int c = 0; c < T.Crews; c++)
            {
                T.Crew(c, now, out int s, out float r);
                if (r < T.BoardWarn) continue;
                long id = T.CrewStep(c, now);
                if (id == lifted[c]) continue;
                lifted[c] = id;
                Tip(T.Source(s));
            }
        }

        void Apply(double time)
        {
            for (int j = 0; j < boards.Length; j++)
                if (boards[j] != null) boards[j].enabled = T.Board(j, time) != 2 || T.Lifting(j, time, out _) >= 0f;   // there through the lift (BeamBoard)
        }

        // Whoever is on the lifted board is knocked down and thrown off it ("예고 된 후 레그돌 기물 발이랑 판자랑 타이밍을 못맞추는 거 같아"): off
        // the nearer long edge - from its near half over the crews' heads, from its far half over the far side - so nobody
        // is thrown across the board while it rises and turns its far side up (all went over the far side, the near half's
        // runners through the rising far half). Thrown alike, a launch (ILaunchable): a hit's push is a third for a king,
        // who would have dropped through the crews. The board's collider rising under them (BeamBoard) adds its own throw.
        void Tip(int slot)
        {
            done.Clear();
            float l = T.BridgeL / T.Slots;
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(new Vector3(0f, 1f, SlotZ(slot))), new Vector3(wide * .5f + .1f, 1.1f, l * .5f + .05f),
                                               near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var driver = near[i].GetComponentInParent<ICharacterDriver>();
                if (driver == null || !done.Add(driver)) continue;
                var hits = near[i].GetComponentInParent<IHitReceiver>();
                if (hits == null) continue;
                var at = driver.FollowTarget != null ? driver.FollowTarget.position : near[i].transform.position;
                float side = transform.InverseTransformPoint(at).x >= 0f ? 1f : -1f;
                var off = transform.TransformDirection(new Vector3(ThrowOut * side, ThrowUp, 0f));
                var launch = near[i].GetComponentInParent<ILaunchable>();
                hits.ApplyHit(launch != null ? Vector3.zero : off, knockdown, 0f, true);
                if (launch != null) launch.Launch(off);
                Tipped++;
            }
            if (Struck != null)
                foreach (var driver in done)
                    if (driver != null && driver.FollowTarget != null) Struck(driver);
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time)
        {
            Apply(time);
            PosePicture(time);
        }

        public void PosePicture(double time)
        {
            for (int j = 0; j < pictures.Length; j++)
            {
                if (pictures[j] == null) continue;
                int s = T.Board(j, time);
                pictures[j].enabled = s != 2;
                var m = s == 1 ? gripped : wood;
                if (m != null) pictures[j].sharedMaterial = m;
            }
            for (int c = 0; c < T.Crews; c++)
            {
                T.Crew(c, time, out int s, out float r);
                int from = T.Source(s), to = T.Target(s);
                float zFrom = SlotZ(from), zTo = to >= 0 ? SlotZ(to) : SlotZ(from) + 1.6f;
                if (c < crews.Length && crews[c] != null) crews[c].localPosition = new Vector3(crews[c].localPosition.x, crews[c].localPosition.y, zFrom);
                if (c >= carried.Length || carried[c] == null) continue;
                var board = carried[c];
                bool moving = r >= T.BoardWarn && (to >= 0 || r < T.BoardWarn + T.BoardLift);
                board.gameObject.SetActive(moving);
                if (!moving) continue;
                T.LiftPose(r - T.BoardWarn, zFrom, zTo, out float up, out float z, out float tilt);
                board.localPosition = new Vector3(0f, T.BoardY + up, z);   // 12-19: from the laid board's height (it was 6.5 cm over it)
                board.localRotation = Quaternion.Euler(0f, 0f, -tilt);
            }
        }
    }

    // ⑤ One slot's board as a body (12-19, the user: "예고 된 후 레그돌 기물 발이랑 판자랑 타이밍을 못맞추는 거 같아"):
    //    its collider stayed put while its picture jolted and then rose and turned, so the board went up through the feet
    //    on it. Now it jolts with the grip (T.BoardHop) and rises and turns through the lift (T.LiftPose) as the crew's
    //    board does, a kinematic body (Obstacle): it lifts and throws the feet on it, and whoever stands on it is carried
    //    (IMovingSurface). Laid it is at its slot; BeamBoards switches it off while the slot is empty after the lift (the
    //    swing and the lay are the crew's board, a picture, as before).
    public sealed class BeamBoard : Obstacle
    {
        [SerializeField] int slot;

        // On an inactive object, before Awake poses it.
        public void Configure(int slotIndex) => slot = slotIndex;

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            float u = T.Lifting(slot, time, out float up), tilt = 0f;
            if (u >= 0f) T.LiftPose(u, 0f, 0f, out up, out _, out tilt);
            position = StartPosition + StartRotation * new Vector3(0f, up, 0f);
            rotation = StartRotation * Quaternion.Euler(0f, 0f, -tilt);
        }

        // From the top of the lift back to its slot is a cut (it is switched off by then), not a sweep.
        protected override bool JumpsBetween(double from, double to) => T.Lifting(slot, from, out _) >= 0f && T.Lifting(slot, to, out _) < 0f;
    }

    // ⑥ The skylight walk's louvers (this object is the walk's frame: local z along the way, east to west, from its
    //    middle). A slat's floor is there only while it lies flat; its picture turns on its long axis (local x).
    public sealed class Louvers : MonoBehaviour, IRampartPreview, IGalleryPicture
    {
        [SerializeField] Collider[] slats = new Collider[0];
        [SerializeField] Transform[] pictures = new Transform[0];

        public int Count => slats.Length;

        public void Configure(Collider[] slatFloors, Transform[] slatPictures)
        {
            slats = slatFloors;
            pictures = slatPictures;
        }

        public static float SlatZ(int slat) => -T.BridgeL * .5f + (slat + .5f) * T.SlatL;

        void FixedUpdate() => Apply(ObstacleClock.Now);

        void Apply(double time)
        {
            for (int i = 0; i < slats.Length; i++)
                if (slats[i] != null) slats[i].enabled = T.Slat(i, time) >= .999f;
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void Preview(double time)
        {
            Apply(time);
            PosePicture(time);
        }

        public void PosePicture(double time)
        {
            for (int i = 0; i < pictures.Length; i++)
                if (pictures[i] != null) pictures[i].localRotation = Quaternion.Euler(90f * (1f - T.Slat(i, time)), 0f, 0f);
        }
    }
}
