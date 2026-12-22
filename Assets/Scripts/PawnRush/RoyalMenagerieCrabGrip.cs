using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // The beach crab's grip (R1121, 12-22, the user: "게 판정이 실제 기물에 안집혔는데 판정이 돼 실제로 집게 손으로 꼬집고
    // 던져야지 판정이 너무 좋아 프레임별로 손 집게가 기물을 잡는 지 사실적으로 묘사 해"): where its claws are in its strike,
    // lift, toss and miss clips, read from the table the clip bake wrote beside them (RoyalMenagerieCrabGripTable.cs; animals/
    // crab/rm_crab_grip.py), moved with the walk's body sway (rm_anim_crab_walk.py Gait.body, the same sums) and turned with
    // the body. BeachCrab aims, judges and carries with it on every PC; no model, no mesh is read. The grip point G is fixed
    // in the claw's propodus: the middle of the largest round that fits between its two fingers as they close (gape 40 deg,
    // 0.155 m across the middle, 0.30 m past the finger's hinge).
    public static partial class CrabGrip
    {
        public const float Fps = 30f;
        // The clips' frames (30 fps): the strike winds up (5), lunges (10) and closes at SnapF; the lift brings the caught one
        // up before the shell by LiftF; the toss swings round, the jaws opening from ReleaseF (let go: the throw) and the claw
        // back on guard at TossF; the miss snaps shut on air and is back on guard at MissF. The aim follows until LockF.
        public const int SnapF = 13, LiftF = 14, ReleaseF = 3, SwingF = 9, TossF = 39, MissF = 33, LockF = 9;
        public const float StrikeT = SnapF / Fps, LiftT = LiftF / Fps, ReleaseT = ReleaseF / Fps, SwingT = SwingF / Fps;
        public const float TossT = TossF / Fps, MissT = MissF / Fps, LockT = LockF / Fps;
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
        // at most LeadMost. After an act it walks RestT before the next strike.
        public const float AimR = .15f, TurnMost = 25f, TurnIn = .25f, AimRate = 240f, LungeRate = 1f, LeadMost = 1.2f, RestT = .3f;
        // The toss: Back straight behind, Left / Right ClipSide round; the body turns the rest of the way to the pond (at most
        // TossTurnMost) while it swings, back straight over TurnOut before the clip ends (the miss's from MissBackFrom).
        public const float ThrowSplit = 30f, ClipSide = 45f, TossTurnMost = 35f, TurnOut = .4f, MissBackFrom = .4f;
        // The thrown one passes through the crab's own shell this long (it is let go before the claw, high over the back).
        public const float FreeT = .8f;

        public enum Part { G = 0, J = 1, E = 2 }

        static readonly string[] Sides = { "L", "R" }, Reaches = { "Near", "Far" }, Ways = { "Back", "Left", "Right" };

        public static string StrikeClip(int side, int reach) => "AN_Crab_Strike_" + Sides[side] + "_" + Reaches[reach];
        public static string LiftClip(int side, int reach) => "AN_Crab_Lift_" + Sides[side] + "_" + Reaches[reach];
        public static string MissClip(int side, int reach) => "AN_Crab_Miss_" + Sides[side] + "_" + Reaches[reach];
        public static string TossClip(int side, int way) => "AN_Crab_Toss_" + Sides[side] + "_" + Ways[way];
        public static bool IsGrip(string clip) =>
            clip != null && (clip.StartsWith("AN_Crab_Strike_", StringComparison.Ordinal) || clip.StartsWith("AN_Crab_Lift_", StringComparison.Ordinal)
                             || clip.StartsWith("AN_Crab_Toss_", StringComparison.Ordinal) || clip.StartsWith("AN_Crab_Miss_", StringComparison.Ordinal));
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
        public static Vector3 Table(string clip, double u, Part part)
        {
            int c = Find(clip);
            if (c < 0) return Vector3.zero;
            int first = TableStart[c], n = TableStart[c + 1] - first;
            if (n < 2) return Row(first, part);
            double f = Math.Max(0.0, Math.Min(u * Fps, n - 1));
            int i = Math.Min((int)Math.Floor(f), n - 2);
            return Vector3.Lerp(Row(first + i, part), Row(first + i + 1, part), (float)(f - i));
        }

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

        // A point turned with the body by `yaw` degrees (+ toward its left) about its middle.
        public static Vector3 Turned(Vector3 p, float yaw) => Quaternion.AngleAxis(-yaw, Vector3.up) * p;

        // 12-22 3rd: the striking claw raised (+) or lowered at its shoulder (claw_merus' head) by up to RaiseMost degrees,
        // about the level line square to its reach, so the grip point closes at the neck's height: the walk's lean and bob
        // put it 0.46 .. 0.58 m over the sand, and a real pawn's neck at the game's 120 Hz is 0.54 .. 0.58 m over it. Only
        // the arm turns (the legs stay on the sand). The aim follows the neck's height until LockT, at most RaiseRate deg/s.
        public const float RaiseMost = 9f, RaiseRate = 60f;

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
            return Mathf.Clamp(a * Mathf.Rad2Deg, -RaiseMost, RaiseMost);
        }

        static void Body(int crab, double t, out float lag, out float bob, out float lean, out float yaw)
        {
            int k = (crab % 4 + 4) % 4;
            double u = T.Mod(t, T.CrabCycle), go = T.CrabSwing / T.CrabV;
            double walked = Math.Min(u, go) * T.CrabV + Math.Max(0.0, Math.Min(u - go - T.CrabStop, go)) * T.CrabV;
            double p = walked / (2.0 * T.CrabSwing / GaitSteps[k]) + GaitPhase[k];
            bob = Bob * (float)Math.Cos(2.0 * Math.PI * 2.0 * (p - Duty * .5));
            lag = (float)Spring(u, 2.0 * Math.PI * 3.0, .6);
            float v = (T.CrabShift(t + .05) - T.CrabShift(t - .05)) / .1f;
            lean = -Tilt * v / T.CrabV;
            yaw = Wobble * (float)Math.Sin(2.0 * Math.PI * p) * Mathf.Min(1f, Mathf.Abs(v));
        }

        // The body's lag behind the mover: a damped spring answering each of the cycle's four steps in speed.
        static double Spring(double u, double omega, double zeta)
        {
            double go = T.CrabSwing / T.CrabV, wd = omega * Math.Sqrt(1.0 - zeta * zeta), sum = 0.0;
            double[] at = { 0.0, go, go + T.CrabStop, 2.0 * go + T.CrabStop };
            double[] dv = { T.CrabV, -T.CrabV, -T.CrabV, T.CrabV };
            for (int i = 0; i < 4; i++)
                for (int back = 0; back < 2; back++)
                {
                    double s = u - at[i] + back * (double)T.CrabCycle;
                    if (s >= 0.0 && s < 3.0) sum += -dv[i] / wd * Math.Exp(-zeta * omega * s) * Math.Sin(wd * s);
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
