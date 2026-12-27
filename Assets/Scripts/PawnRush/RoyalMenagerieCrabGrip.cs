using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // The beach crab's grip (R1121, 12-22, the user: "게 판정이 실제 기물에 안집혔는데 판정이 돼 실제로 집게 손으로 꼬집고
    // 던져야지 판정이 너무 좋아 프레임별로 손 집게가 기물을 잡는 지 사실적으로 묘사 해"; then: "게가 집게로 던지는 게 아니라 집게로
    // 플레이어를 잡고 위 아래로 흔드는 애니메이션을 넣어"): where its claws are in its strike, lift, shake and miss clips, read
    // from the table the clip bake wrote beside them (RoyalMenagerieCrabGripTable.cs; animals/crab/rm_crab_grip.py, the shakes
    // rm_crab_shake.py), moved with the walk's body sway (rm_anim_crab_walk.py Gait.body, the same sums) and turned with the
    // body. BeachCrab aims, judges and carries with it on every PC; no model, no mesh is read. The grip point G is fixed in
    // the claw's propodus: the middle of the largest round that fits between its two fingers as they close (gape 40 deg,
    // 0.155 m across the middle, 0.30 m past the finger's hinge).
    public static partial class CrabGrip
    {
        public const float Fps = 30f;
        // The clips' frames (30 fps): the strike winds up (5), lunges (10) and closes at SnapF; the lift brings the caught one
        // up before the shell by LiftF; the shake (Hold) works it up and down, sets it on the sand and lets go at ShakeReleaseF,
        // the claw back on guard at ShakeEndF; the miss snaps shut on air and is back on guard at MissF. The aim follows until
        // LockF.
        public const int SnapF = 13, LiftF = 14, ShakeReleaseF = 75, ShakeEndF = 101, MissF = 33, LockF = 9;
        public const float StrikeT = SnapF / Fps, LiftT = LiftF / Fps, MissT = MissF / Fps, LockT = LockF / Fps;
        // Caught: as the jaws close, one whose neck (Neck) is within GripR of the grip point, square across their body's line,
        // and the grip point within NeckHalf of it along that line; the nearest of them. 12-22 (2nd): GripR 0.10, inside the
        // closed fingers' round (0.155 across the middle): both fingers wrap past the middle, never just catch its edge. The
        // neck is where that round fits the real pawn (RagdollPawn, measured in Play: 0.14 - 0.17 out from its middle 0.54 -
        // 0.62 over its feet standing; under it its body and hands, 0.24 - 0.34 out; over it its head, up to 0.24). 12-22
        // (3rd): read from its body, so one running (leaning on) or jumping is judged where its neck is, not up from its feet.
        // The caught one's middle comes onto the grip point over AlignT (no jump in a step).
        public const float GripR = .1f, NeckHalf = .06f, AlignT = .2f;
        // A ragdoll's neck: on the line from its chest body to its head body, NeckUnderHead under the head's pivot (standing,
        // over its feet: chest 0.327, head 0.609, the neck's middle 0.58); anything else's NeckOver straight up from its feet.
        public const float NeckUnderHead = .03f, NeckOver = .58f;

        static readonly Dictionary<ILaunchable, (Rigidbody chest, Rigidbody head)> necks = new Dictionary<ILaunchable, (Rigidbody, Rigidbody)>();
        static readonly List<ILaunchable> neckGone = new List<ILaunchable>();

        // Where a claw closes on someone: their neck (world) and their body's line there (`up`, along it), as this PC draws
        // them. A ragdoll pawn's chest and head bodies, beside its hips' body (its driver's FollowTarget), are read, never
        // moved; a network puppet's bodies are posed from the host's snapshots, so each PC judges the body it shows.
        public static Vector3 Neck(ILaunchable one, out Vector3 up)
        {
            if (!necks.TryGetValue(one, out var b))
            {
                if (necks.Count >= 64)
                {
                    neckGone.Clear();
                    foreach (var kv in necks)
                        if (kv.Key == null || kv.Key is UnityEngine.Object o && o == null) neckGone.Add(kv.Key);
                    foreach (var k in neckGone) necks.Remove(k);
                }
                b = default;
                var driver = one as ICharacterDriver;
                if (driver == null && one is Component c && c != null) driver = c.GetComponentInParent<ICharacterDriver>();
                Transform hips = driver != null && !(driver is UnityEngine.Object d && d == null) ? driver.FollowTarget : null;
                if (hips != null && hips.name == "Hips" && hips.parent != null)
                {
                    Transform chest = hips.parent.Find("Chest"), head = hips.parent.Find("Head");
                    if (chest != null && head != null) b = (chest.GetComponent<Rigidbody>(), head.GetComponent<Rigidbody>());
                }
                necks[one] = b;
            }
            if (b.chest != null && b.head != null)
            {
                Vector3 c0 = b.chest.isKinematic ? b.chest.transform.position : b.chest.position;
                Vector3 h0 = b.head.isKinematic ? b.head.transform.position : b.head.position;
                Vector3 line = h0 - c0;
                if (line.sqrMagnitude > 1e-4f)
                {
                    up = line.normalized;
                    return h0 - up * NeckUnderHead;
                }
            }
            up = Vector3.up;
            return one.LaunchFrom + Vector3.up * NeckOver;
        }
        // Aiming: it strikes at whoever will be within AimR of where a claw's grip point closes (out from its middle, its body's
        // sway at that moment counted) and at most TurnMost round from it, at the moment that needs the least step; the body
        // turns the rest and steps out or back the rest (BeachCrab.LungeAt, '뻗기'), both in TurnIn, so the grip point closes
        // right over them; the aim turns at most AimRate deg/s and steps at most LungeRate m/s while it follows. Their lead is
        // at most LeadMost (12-25: 1.2 m stopped 0.36 short of a sprinter, 3.6 m/s x 0.43 s). After an act it walks RestT before
        // the next strike; after a miss it strikes again from AgainT, its claw still on the way back (12-25; it stood 1.4 s).
        // (TurnIn .25 -> .3 with TurnMost 25 -> 35: round in .25 s its feet could not keep up.)
        public const float AimR = .15f, TurnMost = 35f, TurnIn = .3f, AimRate = 240f, LungeRate = 1f, LeadMost = 2.2f, RestT = .15f, AgainT = LiftT + AlignT;
        // 12-25 (the user: "게 판정이 너무 쉬워"): what counts as caught is as it was; the crab goes for them. Measured before:
        // 4 in 10 who ran for a gap were caught and nobody who jumped, for no claw reached the middle 0.8 m of a gap, nor
        // anyone in the air. So it sees them from SeeFar before it (on the giraffe's neck) and, for whoever will cross its line
        // within SoonT in its half of the gap beside it, goes up to AheadMost to meet them and along the file as far as it is
        // short of them (what is over SideCover to its side), at most SideMost, its body turned up to FaceMost their way; a
        // spring (NearW, BackW back into its file; 1/s), and never nearer than SideApart to its neighbour's middle.
        // SideMost is the one number for harder or easier. Caught of those who run straight for a gap, one at a time
        // (animals/crab/bench): 0.15 -> 63 %, 0.3 -> 71 %, 0.45 -> 84 %.
        public const float SideMost = .3f, AheadMost = .6f, FaceMost = 15f, SideCover = 1.2f, SideApart = 3.2f, ReachX = 1.15f;
        public const float SeeFar = 6f, SoonT = 1.4f, NearW = 6f, BackW = 3.5f;
        // Someone in the air (up or down faster than FliesV within the last FlewT): their neck is taken to fall at FallG
        // (the pawn's jump: 13.7 up, 15.8 down) until it is NeckStand over the sand, so the claw closes where they come down.
        public const float NeckStand = .565f, FallG = 14.5f, FliesV = 1.5f, FlewT = .25f, NeckHigh = 1.35f;
        // After a miss the body turns and steps back from MissBackFrom.
        public const float MissBackFrom = .4f;
        // The one set down passes through the crab's own shell this long after.
        public const float FreeT = .8f;

        public enum Part { G = 0, J = 1, E = 2 }

        static readonly string[] Sides = { "L", "R" }, Reaches = { "Near", "Far" };

        public static string StrikeClip(int side, int reach) => "AN_Crab_Strike_" + Sides[side] + "_" + Reaches[reach];
        public static string LiftClip(int side, int reach) => "AN_Crab_Lift_" + Sides[side] + "_" + Reaches[reach];
        public static string MissClip(int side, int reach) => "AN_Crab_Miss_" + Sides[side] + "_" + Reaches[reach];
        public static string ShakeClip(int side, int strokes) => "AN_Crab_Shake_" + Sides[side] + "_" + strokes;
        const string Strike = "AN_Crab_Strike_", Lift = "AN_Crab_Lift_", Shake = "AN_Crab_Shake_", Miss = "AN_Crab_Miss_";
        static bool Is(string clip, string kind) => clip != null && clip.StartsWith(kind, StringComparison.Ordinal);
        public static bool IsGrip(string clip) => Is(clip, Strike) || Is(clip, Lift) || Is(clip, Shake) || Is(clip, Miss);
        // A grip clip that starts on the last pose of the one before it: the close into its lift or its miss, the lift into the
        // shake (a miss after a lift or a shake is not one: whoever it held is gone).
        public static bool CarriesOn(string from, string to) =>
            Is(from, Strike) && (Is(to, Lift) || Is(to, Miss)) || Is(from, Lift) && Is(to, Shake);
        public static int TableClipCount => TableClips.Length;

        // The claw shoulders at rest (claw_merus_l / _r heads, BeachCrab's frame): CrabMotion sets the model by them, so
        // the table's frame is the device's.
        public static readonly Vector3 ShoulderL = new Vector3(.41693f, .68421f, .57729f), ShoulderR = new Vector3(.51675f, .66882f, -.49209f);

        static int Find(string clip)
        {
            for (int i = 0; i < TableClips.Length; i++)
                if (TableClips[i] == clip) return i;
            return -1;
        }

        static Vector3 Row(int frame, Part part)
        {
            int o = frame * 12 + (int)part * 3;
            return new Vector3(TableData[o], TableData[o + 1], TableData[o + 2]);
        }

        // A claw point `u` s into a clip (BeachCrab's frame, the body at the walk's mean height), between the table's frames.
        public static Vector3 Table(string clip, double u, Part part) => Between(Find(clip), u, part);

        static Vector3 Between(int c, double u, Part part)
        {
            if (c < 0) return Vector3.zero;
            int first = TableStart[c], n = Frame(c, u, out int i, out float s);
            return n < 2 ? Row(first, part) : Vector3.Lerp(Row(first + i, part), Row(first + i + 1, part), s);
        }

        // The same through the frames on a smooth line (the shakes': whoever hangs from the claw feels every corner in it).
        static Vector3 Through(int c, double u, Part part)
        {
            if (c < 0) return Vector3.zero;
            int first = TableStart[c], n = Frame(c, u, out int i, out float s);
            if (n < 2) return Row(first, part);
            Vector3 a = Row(first + Math.Max(0, i - 1), part), b = Row(first + i, part), d = Row(first + i + 1, part), e = Row(first + Math.Min(n - 1, i + 2), part);
            return new Vector3(Spline(a.x, b.x, d.x, e.x, s), Spline(a.y, b.y, d.y, e.y, s), Spline(a.z, b.z, d.z, e.z, s));
        }

        // The clip's frame before `u` s and how far on toward the next; how many it has.
        static int Frame(int c, double u, out int i, out float s)
        {
            int n = TableStart[c + 1] - TableStart[c];
            double f = Math.Max(0.0, Math.Min(u * Fps, n - 1));
            i = Math.Max(0, Math.Min((int)Math.Floor(f), n - 2));
            s = (float)(f - i);
            return n;
        }

        static float Spline(float a, float b, float c, float d, float s) =>
            b + .5f * s * (c - a + s * (2f * a - 5f * b + 4f * c - d + s * (3f * (b - c) + d - a)));

        // Where a strike closes (the grip point at SnapF): metres out from its middle and degrees round (+ toward its left).
        public static void Reach(int side, int reach, out float distance, out float angle)
        {
            Vector3 g = Table(StrikeClip(side, reach), StrikeT, Part.G);
            distance = new Vector2(g.x, g.z).magnitude;
            angle = Mathf.Atan2(g.z, g.x) * Mathf.Rad2Deg;
        }

        // ---- the walk's body (rm_anim_crab_walk.py: each crab's gait, the body's bob, lag behind the mover, lean and yaw)

        static readonly int[] GaitSteps = { 7, 8, 8, 7 };          // CRABS[k]["M"]: strides a cycle (9 m walked)
        static readonly float[] GaitPhase = { .03f, .53f, .03f, .53f };
        const float Drop = -.09f, Bob = .02f, Tilt = 3f, Wobble = 1.5f, Duty = .57f, BodyHead = .59445f;

        // A point that moves with the body: from the mean body (the table's) to the walk's body at clock t.
        public static Vector3 Swayed(int crab, double t, Vector3 p)
        {
            Body(crab, t, out float lag, out float bob, out float lean, out float yaw);
            // BeachCrab's frame (x its claws' way, y up, z its left) -> the rig's (x its left, y back, z up), about the body's head
            Vector3 b = new Vector3(p.z, -p.x, p.y - (BodyHead + Drop));
            b = RotZ(RotY(b, lean), yaw) + new Vector3(lag, 0f, BodyHead + Drop + bob);
            return new Vector3(-b.y, b.z, b.x);
        }

        // The walk's turn of the body at clock t, `share` of it (its frame, before the body's own turn).
        public static Quaternion Swaying(int crab, double t, float share = 1f)
        {
            Body(crab, t, out _, out _, out float lean, out float yaw);
            return Quaternion.AngleAxis(-yaw * share, Vector3.up) * Quaternion.AngleAxis(lean * share, Vector3.right);
        }

        // A point turned with the body by `yaw` degrees (+ toward its left) about its middle.
        public static Vector3 Turned(Vector3 p, float yaw) => Quaternion.AngleAxis(-yaw, Vector3.up) * p;

        // 12-22 3rd: the striking claw raised (+) or lowered at its shoulder (claw_merus' head) by up to RaiseMost degrees,
        // about the level line square to its reach, so the grip point closes at the neck's height: the walk's lean and bob
        // put it 0.46 .. 0.58 m over the sand, and a real pawn's neck at the game's 120 Hz is 0.54 .. 0.58 m over it. Only
        // the arm turns (the legs stay on the sand). The aim follows the neck's height until LockT, at most RaiseRate deg/s.
        // 12-25: up to 30 degrees (9, 60 deg/s until then; down still 9), a claw held up to a neck 1 m over the sand: a jumper's.
        public const float RaiseMost = 30f, RaiseDown = 9f, RaiseRate = 120f;

        public static Vector3 Shoulder(int side) => side == 0 ? ShoulderL : ShoulderR;

        // The level axis the claw of `side` is raised about for `reach` (its frame, unturned): square to the shoulder's
        // line to the strike's grip point.
        public static Vector3 RaiseAxis(int side, int reach)
        {
            Vector3 d = Table(StrikeClip(side, reach), StrikeT, Part.G) - Shoulder(side);
            d.y = 0f;
            return Vector3.Cross(d.normalized, Vector3.up);
        }

        // A point of the claw of `side` with the arm raised by `deg` (its frame, unturned and unswayed).
        public static Vector3 Raised(Vector3 p, int side, int reach, float deg) =>
            deg == 0f ? p : Shoulder(side) + Quaternion.AngleAxis(deg, RaiseAxis(side, reach)) * (p - Shoulder(side));

        // The raise (degrees, within RaiseMost) that brings the strike's grip point `g` (unswayed) to height `h` (its
        // frame, unswayed: the body's sway is added after).
        public static float RaiseTo(int side, Vector3 g, float h)
        {
            Vector3 s = Shoulder(side), d = g - s;
            float flat = new Vector2(d.x, d.z).magnitude, r = d.magnitude;
            if (r < 1e-3f) return 0f;
            float a = Mathf.Asin(Mathf.Clamp((h - s.y) / r, -1f, 1f)) - Mathf.Atan2(d.y, flat);
            return Mathf.Clamp(a * Mathf.Rad2Deg, -RaiseDown, RaiseMost);
        }

        // ---- a catch (12-22 night): the lift, the shake and the set-down, their whole course fixed as the jaws close

        // ShakeT: s from the lift's end until the jaws let go - the one length to change (the clips are stretched to it). Each
        // catch is its own: how many strokes (3, 4 or 5, a clip each), up to RateMost quicker or slower, the strokes up to
        // WideMost wider or narrower and up to SlantMost over to a side as they go up (shares of their turn at the shoulder),
        // from a hash of the crab and the SlotT s of the shared clock the jaws closed in: the same on every PC, no bytes online,
        // and a close call one PC judged otherwise changes no later catch (counting them would).
        public const float ShakeT = 2.5f, RateMost = .08f, WideMost = .12f, SlantMost = .22f;
        public const double SlotT = 4.0;
        // The set-down: before the crab, where whoever it is came from, the grip point SetH over the sand (a standing pawn's
        // neck is 0.555 .. 0.577 over it) and the crab stood still in the world until StandT after the jaws let go, StepAhead
        // before its file, so it backs away from round their neck. Never nearer than EdgeIn to the beach's inner edge (8.8 m
        // down to the paddock; the file's inner end is out over it): the crab stops up to AlongMost short of its file's place
        // (its neighbour's legs are 1.1 m off, its own turned in by then) and turns up to YawMost out. And Girth clear of the
        // dens' rocks. (12-27, the file 0.5 m further in: AlongMost 1 -> 1.1 m, YawMost 50 -> 65 deg, or the innermost set some down
        // over the edge.)
        public const float SetH = .585f, StandT = .25f, StepAhead = .25f, EdgeIn = .45f, AlongMost = 1.1f, YawMost = 65f, Girth = .35f;
        const float BackT = 2.6f, CutT = 1.5f, StopLag = .22f, RockHalfDeg = 1.5f;
        // How a pawn stands under its neck (m): its sole, its foot's rim; kept SoleOver the sand in the lowest stroke by
        // holding the arm up to LiftMost degrees higher.
        const float NeckUp = .555f, FootR = .264f, SoleOver = .01f, LiftMost = 10f;

        // One catch. All times are the crab's clock; every pose is a function of it, so the device, whoever hangs from the claw
        // and the picture are one motion on every PC.
        public sealed class Hold
        {
            public readonly int Crab, Side, Reach, Strokes;
            public readonly string Clip;
            // the jaws closed; the lift over; let go; on guard again; the body back on its file (sooner when cut short)
            public readonly double CaughtAt, ShakeAt, LetAt, EndAt;
            public double BackAt { get; private set; }
            public readonly float Length, Wide, Slant;
            // The set-down: the body's turn (degrees, + toward its left), its step before the file and its place along it (m, as
            // T.CrabShift), and where that puts whoever it holds: m before the file and from the cage's middle.
            public float Yaw { get; private set; }
            public float Ahead { get; private set; }
            public float Along { get; private set; }
            public float SetX { get; private set; }
            public float SetR { get; private set; }
            public Hold Before => before;

            readonly int lift, shake;          // its clips in the table
            readonly float yaw0, raise0, rise0;
            readonly Vector3 lunge0, shoulder, toward;
            float raise1, raise2, turnT = .8f;  // the arm's raise through the strokes and at the set-down; s the body turns in
            Hold before;                       // the last catch, while its step is still being walked off
            double cutAt = double.PositiveInfinity;

            public Hold(int crab, int side, int reach, double caughtAt, float yaw, Vector3 lunge, float raise, Hold last)
            {
                Crab = crab;
                Side = side;
                Reach = reach;
                CaughtAt = caughtAt;
                yaw0 = yaw;
                lunge0 = lunge;
                raise0 = raise;
                int slot = (int)Math.Floor(caughtAt / SlotT);
                double n = CrabMotion.MixHash(crab, slot, 11);
                Strokes = n < .3 ? 3 : n < .7 ? 4 : 5;
                Length = ShakeT * (1f + RateMost * Either(crab, slot, 12));
                Wide = WideMost * Either(crab, slot, 13);
                Slant = SlantMost * Either(crab, slot, 14);
                Clip = ShakeClip(side, Strokes);
                lift = Find(LiftClip(side, reach));
                shake = Find(Clip);
                ShakeAt = caughtAt + LiftT;
                LetAt = ShakeAt + Length;
                EndAt = ShakeAt + Length * (double)ShakeEndF / ShakeReleaseF;
                BackAt = LetAt + StandT + BackT;
                if (last != null)
                {
                    last.before = null;
                    if (caughtAt < last.BackAt) before = last;
                }
                shoulder = Shoulder(side) + Vector3.up * Drop;
                Vector3 g = Through(shake, 0.0, Part.G);
                rise0 = Rise(g - shoulder);
                toward = new Vector3(-g.x, 0f, -g.z).normalized;
                Plan();
            }

            static float Either(int crab, int slot, int which) => (float)(2.0 * CrabMotion.MixHash(crab, slot, which) - 1.0);
            static float Rise(Vector3 d) => Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            static float In(double t, double from, double to) => T.Ease((float)((t - from) / (to - from)));

            // Where it sets them down, from nothing a PC does not have.
            void Plan()
            {
                // the arm held up by what keeps their feet off the sand in the lowest stroke
                float low = float.MaxValue;
                for (double t = ShakeAt + .2; t < LetAt - .35; t += 1.0 / Fps)
                {
                    float a = LeanAt(t) * Mathf.Deg2Rad;
                    low = Mathf.Min(low, Local(t, Part.G).y - NeckUp * Mathf.Cos(a) - FootR * Mathf.Abs(Mathf.Sin(a)));
                }
                if (low < SoleOver) raise1 = Mathf.Min(LiftMost, Mathf.Atan((SoleOver - low) / .85f) * Mathf.Rad2Deg);
                // the raise that has the grip point SetH over the sand as the jaws let go, the walk's sway then counted
                float lo = -15f, hi = 15f;
                for (int i = 0; i < 20; i++)
                {
                    raise2 = (lo + hi) * .5f;
                    if (Local(LetAt, Part.G).y < SetH) lo = raise2;
                    else hi = raise2;
                }
                // along the file: stopped a moment behind it, out from the beach's inner edge by its own steps, then by a turn
                float file = T.CrabShift(LetAt), least = T.TierR0 + EdgeIn;
                Along = T.CrabShift(LetAt - StopLag);
                if (Out() < least)
                {
                    Along = Mathf.Min(Along + least - Out(), file + AlongMost);
                    if (Out() < least - .001f)
                    {
                        lo = 0f;
                        hi = YawMost;
                        for (int i = 0; i < 16; i++)
                        {
                            Yaw = (lo + hi) * .5f;
                            if (Out() < least) lo = Yaw;
                            else hi = Yaw;
                        }
                        Yaw = hi;
                    }
                }
                turnT = Mathf.Clamp(Mathf.Abs(Yaw - yaw0) / 35f, .8f, Length - .3f);
                // before the file: clear of the rock piles at its ends
                float r = Out(), x = Local(LetAt, Part.G).x;
                Ahead = StepAhead;
                if (r < T.RockIn + Girth) Ahead = Mathf.Max(Ahead, RockHalf(T.RockIn) + Girth - x);
                if (r > T.RockOut - Girth) Ahead = Mathf.Max(Ahead, RockHalf(T.TierR1) + Girth - x);
                SetX = x + Ahead;
                SetR = r;
            }

            static float RockHalf(float r) => r * Mathf.Tan(RockHalfDeg * Mathf.Deg2Rad) + .03f;
            float Out() => T.CrabMiddleR(Crab) + T.CrabShift(LetAt) + StepAt(LetAt).z + Local(LetAt, Part.G).z;

            // Its clip's s for each s of the clock, and s into it (the lift's, then the shake's) at clock t.
            public float Rate => ShakeReleaseF / Fps / Length;
            public double ClipAt(double t) => t < ShakeAt ? t - CaughtAt : (t - ShakeAt) * Rate;

            // The body: its turn (from the strike's to the set-down's, back once it has let go), the strike's reach out taken
            // back, and its own steps off the file (BeachCrab stands there: its box goes with it): ahead, and along it so that
            // it stands still in the world while it sets them down, the walk's own swing at a stop taken out.
            public float YawAt(double t) => Mathf.Lerp(yaw0, Yaw, In(t, ShakeAt, ShakeAt + turnT)) * (1f - In(t, LetAt + .1, EndAt));
            public Vector3 LungeAt(double t) => lunge0 * (1f - In(t, ShakeAt, ShakeAt + 1.0));

            public Vector3 StepAt(double t)
            {
                Vector3 p = before != null ? before.StepAt(t) : Vector3.zero;
                if (t <= ShakeAt || t >= BackAt) return p;
                float x = Ahead * In(t, ShakeAt, ShakeAt + 1.2) * (1f - In(t, LetAt + .08, LetAt + .98));
                float w = In(t, ShakeAt, LetAt - .05) * (1f - In(t, LetAt + StandT, LetAt + StandT + BackT));
                Body(Crab, t, out float lag, out _, out _, out _);
                Vector3 step = new Vector3(x, 0f, w * (Along - T.CrabShift(t))) - Turned(new Vector3(0f, 0f, w * lag), YawAt(t));
                return p + (t > cutAt ? step * (1f - In(t, cutAt, cutAt + CutT)) : step);
            }

            // Whoever it held is gone from the claw at clock t: it leaves off, and walks back to its file in CutT.
            public void Cut(double t)
            {
                if (t >= BackAt || t >= cutAt) return;
                cutAt = t;
                BackAt = t <= ShakeAt ? ShakeAt : Math.Min(BackAt, t + CutT);
            }

            // How much of the walk's sway is left: it stands to set them down.
            float Sway(double t) => 1f - .9f * In(t, LetAt - .7, LetAt - .15) * (1f - In(t, LetAt + StandT, LetAt + StandT + .8));

            // The shell under the arm's push (ShakeData): m up, degrees nose down, degrees over to its claw's side.
            public Vector3 PushAt(double t) =>
                t <= ShakeAt ? Vector3.zero : new Vector3(Data(t, 0), Data(t, 1), Data(t, 2)) * (1f - In(t, LetAt - .3, LetAt - .1));

            // The body's turn in its frame (before YawAt): the walk's sway and the push.
            public Quaternion BodyAt(double t)
            {
                Vector3 push = PushAt(t);
                return Quaternion.AngleAxis(-push.y, Vector3.forward) * Quaternion.AngleAxis(Side == 0 ? push.z : -push.z, Vector3.right)
                       * Swaying(Crab, t, Sway(t));
            }

            // The same against the walk clip's own body: its turn on top of it, and how far it is moved (its frame).
            public Quaternion BodyOnWalk(double t, out Vector3 moved)
            {
                Body(Crab, t, out _, out float bob, out _, out _);
                moved = new Vector3(0f, PushAt(t).x + bob * (Sway(t) - 1f), 0f);
                return BodyAt(t) * Quaternion.Inverse(Swaying(Crab, t));
            }

            // The arm: its raise at the shoulder (the strike's - caught high in the air, down to RaiseDown in the lift -, off in
            // 0.5 s; then the strokes'; then the set-down's; then none),
            // and each stroke's own width and slant.
            public float RaiseAt(double t)
            {
                float held = Mathf.Min(raise0, RaiseDown);
                float r = t < ShakeAt ? Mathf.Lerp(raise0, held, In(t, CaughtAt, ShakeAt)) : Mathf.Lerp(held, raise1, In(t, ShakeAt, ShakeAt + .5));
                return Mathf.Lerp(r, raise2, In(t, LetAt - .5, LetAt - .05)) * (1f - In(t, LetAt + .1, EndAt));
            }

            public Quaternion ArmAt(double t)
            {
                if (t <= ShakeAt) return Quaternion.identity;
                Vector3 g = Through(shake, ClipAt(t), Part.G) - shoulder;
                float rise = (Rise(g) - rise0) * (1f - In(t, LetAt + .1, EndAt));
                Vector3 level = new Vector3(g.x, 0f, g.z).normalized;
                return Quaternion.AngleAxis(Slant * rise, Vector3.up) * Quaternion.AngleAxis(Wide * rise, Vector3.Cross(level, Vector3.up));
            }

            // A claw point at clock t (BeachCrab's frame where it stands then, StepAt counted in).
            public Vector3 Local(double t, Part part)
            {
                Vector3 p = t < ShakeAt ? Between(lift, ClipAt(t), part) : Through(shake, ClipAt(t), part);
                // (Raised, but its middle taken over from the shoulder's place in the bind pose, as the strike has it, to its own)
                Vector3 pivot = shoulder - Vector3.up * (Drop * (1f - In(t, ShakeAt, ShakeAt + .5)));
                p = pivot + Quaternion.AngleAxis(RaiseAt(t), RaiseAxis(Side, Reach)) * (p - pivot);
                if (t > ShakeAt) p = shoulder + ArmAt(t) * (p - shoulder);
                Body(Crab, t, out float lag, out float bob, out _, out _);
                Vector3 head = new Vector3(0f, BodyHead + Drop, 0f);
                p = head + BodyAt(t) * (p - head) + new Vector3(0f, bob * Sway(t) + PushAt(t).x, lag);
                return Turned(p, YawAt(t)) + LungeAt(t);
            }

            // Whoever hangs there (its frame): the way back to the crab, level; how far they lean (degrees, + their feet out from
            // it) and are twisted about their neck, a swing behind the claw's (ShakeData), none left as they are set down.
            public Vector3 Toward(double t) => Turned(toward, YawAt(t));
            public float LeanAt(double t) => t <= ShakeAt ? 0f : Data(t, 3) * (1f - In(t, LetAt - .22, LetAt - .02));
            public float TwistAt(double t) => t <= ShakeAt ? 0f : Data(t, 4) * (1f - In(t, LetAt - .22, LetAt - .02));

            float Data(double t, int which)
            {
                if (shake < 0) return 0f;
                int first = TableStart[shake] - TableStart[FirstShake()], n = Frame(shake, ClipAt(t), out int i, out float s);
                return Spline(ShakeData[(first + Math.Max(0, i - 1)) * 5 + which], ShakeData[(first + i) * 5 + which],
                              ShakeData[(first + i + 1) * 5 + which], ShakeData[(first + Math.Min(n - 1, i + 2)) * 5 + which], s);
            }
        }

        // The table's first shake (ShakeData starts at it).
        static int firstShake = -1;

        static int FirstShake()
        {
            for (int i = 0; firstShake < 0 && i < TableClips.Length; i++)
                if (Is(TableClips[i], Shake)) firstShake = i;
            return firstShake;
        }

        // ---- the walk's feet (12-22 night: they stand still on the sand while the body turns, steps and is pressed over them)

        public const int Legs = 8;

        // A leg's bones: LegBone(leg, "merus" / "carpus" / "propodus" / "dactyl" / "tip").
        public static string LegBone(int leg, string part) => string.Format(LegNames[leg], part);

        // Where a foot stands under the body in the middle of its stand (its frame, m).
        public static Vector3 LegSpot(int leg) => new Vector3(LegSpots[leg * 2], 0f, LegSpots[leg * 2 + 1]);

        // A foot at clock t: how far it has got through the air (0 while it stands) and which stand it is in or steps out of;
        // `toMid`: s from now to the middle of the stand it is in or steps into, the file walking on.
        public static float LegAt(int crab, int leg, double t, out long stand, out float toMid)
        {
            int k = (crab % 4 + 4) % 4;
            double stride = 2.0 * T.CrabSwing / GaitSteps[k];
            double p = Math.Floor(t / T.CrabCycle) * GaitSteps[k] + Walked(t) / stride + LegPhases[k * Legs + leg], n = Math.Floor(p), s = p - n;
            stand = (long)n;
            bool stands = s < Duty;
            toMid = (float)(((stands ? 0.0 : 1.0) + Duty * .5 - s) * stride / T.CrabV);
            return stands ? 0f : (float)((s - Duty) / (1.0 - Duty));
        }

        // Where the walk has a foot on the sand at clock t (m: ahead of its file, and along it from where the cycle begins);
        // false while it is in the air then.
        public static bool StandsAt(int crab, int leg, double t, out Vector3 spot)
        {
            spot = LegSpot(leg);
            if (LegAt(crab, leg, t, out long stand, out _) > 0f) return false;
            int k = (crab % 4 + 4) % 4;
            double way = 2.0 * T.CrabSwing, mid = T.Mod((stand + Duty * .5 - LegPhases[k * Legs + leg]) * way / GaitSteps[k], way);
            spot.z += (float)(mid <= T.CrabSwing ? mid : way - mid);
            return true;
        }

        // Metres walked since the cycle began.
        static double Walked(double t)
        {
            double u = T.Mod(t, T.CrabCycle), go = T.CrabSwing / T.CrabV;
            return Math.Min(u, go) * T.CrabV + Math.Max(0.0, Math.Min(u - go - T.CrabStop, go)) * T.CrabV;
        }

        static void Body(int crab, double t, out float lag, out float bob, out float lean, out float yaw)
        {
            int k = (crab % 4 + 4) % 4;
            double u = T.Mod(t, T.CrabCycle);
            double p = Walked(t) / (2.0 * T.CrabSwing / GaitSteps[k]) + GaitPhase[k];
            bob = Bob * (float)Math.Cos(2.0 * Math.PI * 2.0 * (p - Duty * .5));
            lag = (float)Spring(u, 2.0 * Math.PI * 3.0, .6);
            float v = (T.CrabShift(t + .05) - T.CrabShift(t - .05)) / .1f;
            lean = -Tilt * v / T.CrabV;
            yaw = Wobble * (float)Math.Sin(2.0 * Math.PI * p) * Mathf.Min(1f, Mathf.Abs(v));
        }

        // The body's lag behind the mover: a damped spring answering each of the cycle's four steps in speed.
        const double SpringGo = T.CrabSwing / T.CrabV;
        static readonly double[] SpringAt = { 0.0, SpringGo, SpringGo + T.CrabStop, 2.0 * SpringGo + T.CrabStop };
        static readonly double[] SpringBy = { T.CrabV, -T.CrabV, -T.CrabV, T.CrabV };

        static double Spring(double u, double omega, double zeta)
        {
            double wd = omega * Math.Sqrt(1.0 - zeta * zeta), sum = 0.0;
            for (int i = 0; i < 4; i++)
                for (int back = 0; back < 2; back++)
                {
                    double s = u - SpringAt[i] + back * (double)T.CrabCycle;
                    if (s >= 0.0 && s < 3.0) sum += -SpringBy[i] / wd * Math.Exp(-zeta * omega * s) * Math.Sin(wd * s);
                }
            return sum;
        }

        // right-handed turns (the rig's frame)
        static Vector3 RotY(Vector3 v, float deg)
        {
            float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector3(c * v.x + s * v.z, v.y, -s * v.x + c * v.z);
        }

        static Vector3 RotZ(Vector3 v, float deg)
        {
            float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector3(c * v.x - s * v.y, s * v.x + c * v.y, v.z);
        }
    }
}
