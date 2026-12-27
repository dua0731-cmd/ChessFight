using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalMenagerieDressing
    {
        AnimationClip[] elephantClips;

        // the elephant FBX's own clips (AN_Elephant_Idle, _Graze, _Walk, _Turn, _WalkTurnL, _WalkTurnR, _Grab, _Miss: its takes)
        AnimationClip[] ElephantClips => elephantClips ??= Resources.LoadAll<AnimationClip>(AnimalFolder + "Elephant");
    }

    // An elephant's stance, walk, turns and catch (R1121; 12-22 the user: "코끼리는 4마리로 줄이고 플레이어를 따라가는 추적을
    // 넣은 뒤, 휘두르는게 아니라 코로 잡고 코로 감싸면서 돌릴거야", then "장치 판정 변경하고 남은 점 보완"), baked from its Blender
    // test (ArtSource/PawnRush/RoyalMenagerieModels/animals/elephant/NOTES.md '장치 바꿈 (12-22)'), sampled, never played.
    // HuntingElephant carries it (where it stands, where it faces) and judges every catch; this only draws it:
    //  - AN_Elephant_Idle (12 s) on its clock, each elephant at its own place in it (a fixed hash): how it stands and breathes;
    //    AN_Elephant_Graze (6 s) from when it began grazing, faded in and out; over them what it does of itself in its own
    //    time (ElephantFidget: looks round, feels about with its trunk, fans its ears, rests a hind foot, swishes its tail);
    //  - its legs are not in the clips (12-25): ElephantSteps plans every step on the zoo's floor from the device's pace and
    //    turn, a foot down stays where it is, and the legs reach for the feet (Leg). Over them its body rides (Ride): it sways
    //    onto the legs that bear it, sinks as they lean, its hips and shoulders roll and turn with them, its back bends into
    //    a turn (shoulders first, hips after), its nose dips as it slows; its head, trunk, ears and tail lag behind that
    //    (ElephantLag). (AN_Elephant_Walk, _Turn, _WalkTurnL / _R are no longer played: blended, each stepped in its own time,
    //    the body stiff and level over the legs);
    //  - after someone (Track, Lock) its head and ears come round to them first, its trunk rises and feels after them as it
    //    comes, handed over to the reach's clip as that fades in;
    //  - AN_Elephant_Grab from its reach (the device's Lock: the reach, the lift, held before its eyes, the unwind, the
    //    trumpet) or AN_Elephant_Miss (the reach, then bowed and blank over the trunk wound round the air).
    // The trunk is not in the clips from the reach to the unwind: it is fitted to a path each frame (the test's '길 따라
    // 맞추기', rm_motion_elephant.coil_path / fit_path) - from its root down to the ring and round the one caught (90 deg at
    // the grab), winding tighter as they go up (260 at the top, the coil's middle where the device carries them), then
    // pulled off as u^2 as they are set down spinning; or round the air before its eyes when it caught nobody. The wall
    // elephant (no device) holds the idle on the shared clock.
    // Where an elephant puts its feet (12-25, the user: "타겟 시 여전히 걸어 올 때 약간 부자연스러움 ... 모든 동작을 자연스럽게";
    // before: a walk, two walking turns, a turn on the spot and a stance blended, each stepping in its own time, a lock on the
    // legs taking up what the blends slid, the body level and stiff over them). Its legs step where its body will need them:
    // in the lateral sequence (hind left, fore left, hind right, fore right), a foot down stays where it is on the zoo's
    // floor, a foot in the air is carried to where the body will stand over it half way through its next stance, that place
    // seen anew every frame as the device speeds up, turns or stops (a quintic from where, how fast and how it is changing
    // to rest there: no corner). Its strides and their time come from its pace and its turn. Standing still it may stand
    // uneven; a foot further off than `settled` steps under it.
    sealed class ElephantSteps
    {
        public struct Body
        {
            public Vector3 at;
            public float yaw, speed, speedAcc, speedWant, turn, turnAcc, turnWant, turnLeft, pivot;
        }

        // fore left, fore right, hind left, hind right: when in the cycle each lifts
        static readonly float[] Slot = { .25f, .75f, 0f, .5f };
        // the cycle ambling and at its walk (s), how much of it a foot is down (slow - at its walk), the most a foot goes
        // sideways in one as it turns (m); a step takes no less than SwingLeast
        const float CycleSlow = 2.3f, CycleWalk = 1.8f, DownSlow = .77f, DownWalk = .675f, TurnStep = 1.2f, TurnArm = 1.65f, SwingLeast = .4f;
        // how much of a stance lies ahead of the body as the foot comes down; the last of a step its place is no longer moved
        const float StanceAhead = .47f, Sure = .1f, ToSure = .25f, ToMove = 2.6f, ToTurn = 110f;
        // a foot left this far behind its place under the body (m, walking on / sideways) has to have lifted: the steps come
        // quicker for it (Hurry times at most) as the elephant sets off or turns the other way
        const float BehindMost = .74f, AsideMost = .5f, Hurry = 1.9f;
        // how high a step goes (fore, hind) and how the foot pitches: heel up before it lifts, trailing as it swings (deg)
        const float LiftFore = .2f, LiftHind = .14f, HeelFore = 10f, HeelHind = 13f, TrailFore = 34f, TrailHind = 20f, PitchRate = 17f;

        public readonly Vector3[] stand = new Vector3[4];    // where each foot stands at rest (the elephant's frame)
        public readonly Vector3[] at = new Vector3[4], to = new Vector3[4];     // its sole on the floor (the zoo's frame), where it comes down
        public readonly float[] yaw = new float[4], lift = new float[4], pitch = new float[4], bear = new float[4], along = new float[4];
        public readonly float[] heelNeed = new float[4];     // how far its heel has to come up for its leg to reach it (deg; Leg)
        public readonly bool[] down = { true, true, true, true };
        readonly Vector3[] v = new Vector3[4], a = new Vector3[4];
        readonly float[] yawV = new float[4], yawA = new float[4], yawTo = new float[4], left = new float[4], length = new float[4], far = new float[4], stood = new float[4], pitchV = new float[4];
        readonly bool[] due = new bool[4];
        float phase, hurry = 1f;
        bool running;

        public bool Going { get; private set; }      // walking or turning (or about to)
        public float Pace { get; private set; }      // how fast its feet have to go (m/s)
        public int Steps { get; private set; }

        public void Stand(Body b)
        {
            Quaternion q = Quaternion.Euler(0f, b.yaw, 0f);
            for (int i = 0; i < 4; i++)
            {
                at[i] = to[i] = b.at + q * stand[i];
                yaw[i] = yawTo[i] = b.yaw;
                v[i] = a[i] = Vector3.zero;
                yawV[i] = yawA[i] = lift[i] = pitch[i] = pitchV[i] = along[i] = heelNeed[i] = 0f;
                down[i] = true;
                due[i] = false;
                bear[i] = 1f;
                stood[i] = 1f;
            }
            running = false;
        }

        static float FeetPace(float speed, float turn)
        {
            float w = turn * Mathf.Deg2Rad * TurnArm;
            return Mathf.Sqrt(speed * speed + w * w);
        }

        // The body `t` s from now, its pace and turn coming to what the device wants of them.
        static void Predict(Body b, float t, out Vector3 at, out float yaw)
        {
            float Way(float v, float acc, float want, float rate)
            {
                float off = v - want, pull = acc + rate * off, e = Mathf.Exp(-rate * t);
                return want * t + off * (1f - e) / rate + pull * (1f - (1f + rate * t) * e) / (rate * rate);
            }
            float go = Mathf.Max(0f, Way(b.speed, b.speedAcc, b.speedWant, RoyalMenagerieTimes.PaceRate)), round = Way(b.turn, b.turnAcc, b.turnWant, RoyalMenagerieTimes.TurnRate);
            // (it stops on its heading: no further round than that)
            if (round * b.turnLeft > 0f) round = Mathf.Clamp(round, -Mathf.Abs(b.turnLeft), Mathf.Abs(b.turnLeft));
            yaw = b.yaw + round;
            at = b.at + RoyalMenagerieTimes.Ahead(b.yaw + round * .5f) * go + (RoyalMenagerieTimes.Ahead(yaw) - RoyalMenagerieTimes.Ahead(b.yaw)) * b.pivot;
        }

        // How far foot `i` is from where it would stand at rest under the body (m, its turn counted in).
        float Away(int i, Body b)
        {
            Vector3 d = at[i] - (b.at + Quaternion.Euler(0f, b.yaw, 0f) * stand[i]);
            d.y = 0f;
            return d.magnitude + Mathf.Abs(Mathf.DeltaAngle(yaw[i], b.yaw)) * .008f;
        }

        // The first to step: turning, the forefoot on that side; walking off, whichever is furthest behind (a hind one if
        // none is); settling, the one furthest off.
        int First(Body b, bool go)
        {
            if (go && Mathf.Abs(b.turnWant) * Mathf.Deg2Rad * TurnArm > .6f * b.speedWant) return b.turnWant < 0f ? 0 : 1;
            int best = 2;
            float most = float.MinValue;
            Vector3 f = RoyalMenagerieTimes.Ahead(b.yaw);
            for (int i = 0; i < 4; i++)
            {
                float n = go ? Vector3.Dot(b.at + Quaternion.Euler(0f, b.yaw, 0f) * stand[i] - at[i], f) + (i >= 2 ? .12f : 0f) : Away(i, b);
                if (n > most) { most = n; best = i; }
            }
            return best;
        }

        public void Step(Body b, float dt, float settled)
        {
            float pace = FeetPace(b.speed, b.turn), want = FeetPace(b.speedWant, b.turnWant);
            Pace = pace;
            bool go = Going = pace > .06f || want > .06f;
            float drive = Mathf.Max(pace, .6f * want), walk = Mathf.Clamp01(Mathf.Max(b.speed, .6f * b.speedWant) / RoyalMenagerieTimes.WalkV);
            float byWalk = 1f / Mathf.Lerp(CycleSlow, CycleWalk, walk), byTurn = Mathf.Max(Mathf.Abs(b.turn), .6f * Mathf.Abs(b.turnWant)) * Mathf.Deg2Rad * TurnArm / TurnStep;
            float cycle = 1f / Mathf.Sqrt(Mathf.Sqrt(byWalk * byWalk * byWalk * byWalk + byTurn * byTurn * byTurn * byTurn));
            float standing = Mathf.Lerp(DownSlow, DownWalk, drive / RoyalMenagerieTimes.WalkV);
            bool off = false, air = false;
            for (int i = 0; i < 4; i++)
            {
                if (!down[i]) air = true;
                else if (Away(i, b) > settled) off = true;
            }
            if (!go && !off && !air) running = false;
            else if (!running)
            {
                running = true;
                phase = Mathf.Repeat(Slot[First(b, go)] - 1e-4f, 1f);
                for (int i = 0; i < 4; i++) due[i] = false;
            }
            float quick = 1f;
            if (go && running)
            {
                Vector3 f = RoyalMenagerieTimes.Ahead(b.yaw), s = new Vector3(f.z, 0f, -f.x);
                float w = b.turn * Mathf.Deg2Rad;
                for (int i = 0; i < 4; i++)
                {
                    if (!down[i]) continue;
                    // where its place under the body goes, and how far that is past the foot already
                    Vector3 r = Quaternion.Euler(0f, b.yaw, 0f) * stand[i], gone = b.at + r - at[i];
                    Vector3 way = f * b.speed + new Vector3(r.z + f.z * b.pivot, 0f, -r.x - f.x * b.pivot) * w;
                    float fast = way.magnitude;
                    if (fast < .1f) continue;
                    way /= fast;
                    float most = Mathf.Lerp(AsideMost, BehindMost, Mathf.Abs(Vector3.Dot(way, f))), time = Mathf.Max(.05f, (most - gone.x * way.x - gone.z * way.z) / fast);
                    quick = Mathf.Max(quick, Mathf.Repeat(Slot[i] - phase, 1f) * cycle / time);
                }
            }
            hurry = Mathf.MoveTowards(hurry, Mathf.Min(quick, Hurry), 6f * dt);
            float on = running ? hurry * dt / cycle : 0f;
            int up = 0;
            for (int i = 0; i < 4; i++)
            {
                if (running && Mathf.Repeat(Slot[i] - phase, 1f) < on) due[i] = true;
                if (!down[i]) up++;
            }
            for (int i = 0; i < 4; i++)
            {
                float toLift = Mathf.Repeat(Slot[i] - phase, 1f) * cycle / hurry;
                if (due[i] && down[i] && down[i ^ 1] && up < 2)
                {
                    due[i] = false;
                    float air1 = Mathf.Max(SwingLeast, (1f - standing) * cycle / Mathf.Sqrt(hurry));
                    Place(i, b, air1 + StanceAhead * standing * cycle);
                    float n = new Vector2(to[i].x - at[i].x, to[i].z - at[i].z).magnitude + Mathf.Abs(Mathf.DeltaAngle(yaw[i], yawTo[i])) * .008f;
                    if (go ? n > .08f : Away(i, b) > settled)
                    {
                        down[i] = false;
                        left[i] = length[i] = air1;
                        v[i] = a[i] = Vector3.zero;
                        yawV[i] = yawA[i] = 0f;
                        far[i] = n;
                        up++;
                        Steps++;
                    }
                }
                float heel = i < 2 ? HeelFore : HeelHind, wantPitch = 0f;
                if (down[i])
                {
                    stood[i] += dt;
                    lift[i] = 0f;
                    along[i] = 0f;
                    // about to lift: the weight goes off it, its heel comes up
                    float soon = go && running ? Mathf.Clamp01(toLift / .3f) : 1f;
                    bear[i] = RoyalMenagerieTimes.Ease(stood[i] / .24f) * RoyalMenagerieTimes.Ease(soon);
                    wantPitch = heel * RoyalMenagerieTimes.Ease(1f - soon * 1.2f) * Mathf.Clamp01(drive / .7f);
                }
                else
                {
                    if (left[i] > Sure)
                    {
                        // where it comes down goes with the body, less and less as the step ends (a body that turned the other
                        // way swept a foot 0.4 m aside in its last 0.1 s, at 6 m/s: it steps again instead)
                        Vector3 was = to[i];
                        float wasYaw = yawTo[i], sure = Mathf.Clamp01((left[i] - Sure) / ToSure) * dt;
                        Place(i, b, left[i] + StanceAhead * standing * cycle);
                        to[i] = Vector3.MoveTowards(was, to[i], ToMove * sure);
                        yawTo[i] = Mathf.MoveTowardsAngle(wasYaw, yawTo[i], ToTurn * sure);
                    }
                    if (left[i] <= dt)
                    {
                        at[i] = to[i];
                        yaw[i] = yawTo[i];
                        down[i] = true;
                        stood[i] = lift[i] = left[i] = 0f;
                        bear[i] = 0f;
                        along[i] = 0f;
                    }
                    else
                    {
                        On(ref at[i].x, ref v[i].x, ref a[i].x, to[i].x, left[i], dt);
                        On(ref at[i].z, ref v[i].z, ref a[i].z, to[i].z, left[i], dt);
                        On(ref yaw[i], ref yawV[i], ref yawA[i], yaw[i] + Mathf.DeltaAngle(yaw[i], yawTo[i]), left[i], dt);
                        at[i].y = b.at.y;
                        left[i] -= dt;
                        float u = along[i] = 1f - left[i] / length[i], k = Mathf.Pow(u, .85f), size = Mathf.Lerp(.35f, 1f, far[i] / 1.3f);
                        lift[i] = (i < 2 ? LiftFore : LiftHind) * size * 16f * k * k * (1f - k) * (1f - k);
                        bear[i] = 0f;
                        float trail = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u / .62f)), toe = Mathf.Sin(Mathf.PI * Mathf.Clamp01((u - .62f) / .38f));
                        wantPitch = size * ((i < 2 ? TrailFore : TrailHind) * trail * trail - 7f * toe * toe) + heel * Mathf.Clamp01(1f - u / .25f) * Mathf.Clamp01(drive / .7f);
                    }
                }
                RoyalMenagerieTimes.Settle(ref pitch[i], ref pitchV[i], down[i] ? Mathf.Max(wantPitch, heelNeed[i]) : wantPitch, PitchRate, dt);
            }
            phase = Mathf.Repeat(phase + on, 1f);
        }

        void Place(int i, Body b, float t)
        {
            Predict(b, t, out Vector3 body, out yawTo[i]);
            to[i] = body + Quaternion.Euler(0f, yawTo[i], 0f) * stand[i];
            to[i].y = b.at.y;
        }


        // On `dt` s along the quintic from (x, v, a) to rest at `to` in `t` s.
        static void On(ref float x, ref float v, ref float a, float to, float t, float dt)
        {
            float h = to - x, vt = v * t, at2 = a * t * t, s = Mathf.Min(1f, dt / t);
            float c3 = 10f * h - 6f * vt - 1.5f * at2, c4 = -15f * h + 8f * vt + 1.5f * at2, c5 = 6f * h - 3f * vt - .5f * at2;
            float s2 = s * s, s3 = s2 * s;
            x += vt * s + .5f * at2 * s2 + c3 * s3 + c4 * s3 * s + c5 * s3 * s2;
            v = (vt + at2 * s + 3f * c3 * s2 + 4f * c4 * s3 + 5f * c5 * s3 * s) / t;
            a = (at2 + 6f * c3 * s + 12f * c4 * s2 + 20f * c5 * s3) / (t * t);
        }
    }

    // Something hung on or carried by the body, lagging behind it: where it is off the point that carries it, a spring of
    // `rate` (1/s) and `damping` shaken by how that point's pace changes, its swing no wider than `most` (12-25: the head's
    // lunge as it reached threw the ears from behind to before in two frames, 350 m/s2).
    struct ElephantLag
    {
        public Vector3 off;
        Vector3 pace, was, wasV;
        bool live;

        public void Rest() { live = false; off = pace = Vector3.zero; }

        public void Step(Vector3 at, float dt, float rate, float damping, float most = float.MaxValue)
        {
            if (dt <= 1e-5f) return;
            Vector3 v = (at - was) / dt;
            if (live)
            {
                Vector3 kick = v - wasV;
                if (kick.sqrMagnitude < 36f) pace -= kick;
            }
            else v = Vector3.zero;
            float d = rate * Mathf.Sqrt(1f - damping * damping), e = Mathf.Exp(-damping * rate * dt), c = Mathf.Cos(d * dt), s = Mathf.Sin(d * dt);
            Vector3 x = e * (off * c + (pace + damping * rate * off) * (s / d));
            pace = e * (pace * c - (damping * rate * pace + rate * rate * off) * (s / d));
            off = x;
            float whole = Mathf.Sqrt(off.sqrMagnitude + pace.sqrMagnitude / (rate * rate));
            if (whole > most) { off *= most / whole; pace *= most / whole; }
            was = at;
            wasV = v;
            live = true;
        }
    }

    // What an elephant does with itself where it stands (12-25, the user: "코끼리도 평소에는 지금보다 약간 더 움직여야 하며"): looks
    // round, feels about with its trunk or lifts it to the air, fans its ears, shifts its weight and rests a hind foot on
    // its toes, swishes its tail - each in its own time, by a hash of the elephant and the beat (every PC sees the same).
    static class ElephantFidget
    {
        public struct Now { public float look, nod, sniff, sweep, tuck, fan, shift, tail; }

        // Beat of one habit: every `every` s, `share` of them, somewhere in it, `least` - `most` s long, in and out over
        // `fade`: how far in it is (0 - 1), s since it began and two picks (0 - 1).
        static float Beat(int seed, int habit, double t, float every, float share, float least, float most, float fade, out float since, out float pick, out float pick2)
        {
            double x = t / every + MenagerieHash.Hash01(seed, habit, 71);
            long n = (long)System.Math.Floor(x);
            since = pick = pick2 = 0f;
            if (MenagerieHash.Hash01(seed, habit, n, 1) >= share) return 0f;
            float length = Mathf.Lerp(least, most, (float)MenagerieHash.Hash01(seed, habit, n, 2));
            since = (float)((x - n) * every) - (float)MenagerieHash.Hash01(seed, habit, n, 3) * (every - length);
            if (since <= 0f || since >= length) return 0f;
            pick = (float)MenagerieHash.Hash01(seed, habit, n, 4);
            pick2 = (float)MenagerieHash.Hash01(seed, habit, n, 5);
            return RoyalMenagerieTimes.Smoother(since / fade) * RoyalMenagerieTimes.Smoother((length - since) / fade);
        }

        public static Now At(int seed, double t)
        {
            var n = new Now();
            float w = Beat(seed, 1, t, 8.5f, .8f, 3.6f, 5.4f, 1.1f, out _, out float p, out float q);
            n.look = w * (p < .5f ? -1f : 1f) * Mathf.Lerp(16f, 34f, q);
            n.nod = w * Mathf.Lerp(-7f, 5f, (float)MenagerieHash.Hash01(seed, p > .5f ? 3 : 4, (long)(q * 1000f)));
            w = Beat(seed, 2, t, 9.5f, .85f, 4.4f, 6.4f, 1.2f, out float s, out p, out q);
            if (p < .4f) n.sniff = w;
            else if (p < .75f) n.sweep = w * Mathf.Sin(2f * Mathf.PI * s / Mathf.Lerp(2.3f, 3f, q));
            else n.tuck = w;
            w = Beat(seed, 3, t, 5.2f, .85f, 1.9f, 3.8f, .4f, out s, out p, out _);
            n.fan = w * (.5f - .5f * Mathf.Cos(2f * Mathf.PI * s * Mathf.Lerp(.8f, 1.05f, p)));
            w = Beat(seed, 4, t, 12f, .9f, 6f, 9f, 1.5f, out _, out p, out _);
            n.shift = w * (p < .5f ? -1f : 1f);
            w = Beat(seed, 5, t, 5.7f, .85f, 2f, 3.4f, .5f, out s, out p, out q);
            n.tail = w * Mathf.Sin(2f * Mathf.PI * s / Mathf.Lerp(1.1f, 1.6f, q)) * Mathf.Lerp(.6f, 1f, p);
            return n;
        }
    }

    [DefaultExecutionOrder(1090)]
    public sealed class ElephantMotion : MonoBehaviour
    {
        const string IdleClip = "AN_Elephant_Idle", GrabClip = "AN_Elephant_Grab", MissClip = "AN_Elephant_Miss", GrazeClip = "AN_Elephant_Graze";
        // into the reach's clip over IntoAction (12-22 Play: over 0.25 s the clip alone swung the trunk's tip up to 18.7 m/s from a
        // turn's or a walk's hanging trunk, the coil's path then pulled it back: 20.8 m/s, up to 486 m/s2)
        const float IntoAction = .36f, OutOfAction = .4f;
        // the graze faded in and out (s). After someone: its head up AlertPitch deg and round toward them (at most AlertLook,
        // LookRate 1/s: a head of some hundred kilos), its trunk raised over the first five bones and curled at its end (deg a
        // bone; RaiseRate 1/s, less while they are far to its side), its ears out (EarFlare deg). Its head keeps its side
        // while they are behind it (past LookBehind: the bearing flipping +-180 swung it 50 deg in a frame, Play 12-22)
        const float GrazeIn = .9f, GrazeOut = 1.1f, AlertPitch = 7f, AlertLook = 42f, LookRate = 4.2f, LookBehind = 150f, AlertTrunk = 8.5f, AlertCurl = 7f, AlertRate = 3.4f, RaiseRate = 2.4f, EarFlare = 17f, WallLook = .3f;
        // about to reach (12-25: the head dropped 18 deg and the trunk swung under it and out again in the 0.2 s after the ring
        // turned red, its tip at 15 - 19 m/s): from ReadyOver m further off than ReadyAt it leans over them, its head down
        // ReadyPitch deg, its trunk held out ReadyHigh over the ring, so the reach has only the last of the way to go
        const float ReadyAt = 5f, ReadyOver = 1.9f, ReadyPitch = 9f, ReadyHigh = 1.35f, ReadyRate = 4.5f;
        const float ReadyNone = .0005f;   // let go of as good as altogether: only then does it start over at another (12-25: at .02 of
                                          // it still held, the tip stepped 2.6 cm in a frame)
        const float ReadyLead = 1f;   // ... going over to another's ring at up to 7 m/s (half of its rate 14 times this; 12-25: its
                                      // tip at 27 - 37 m/s when a nearer one ran by on the other side)
        // the body over its legs: how far it sways onto the leg that bears it (m, fore and hind) and rolls (deg), sinks as they
        // lean (m, half a metre off upright), its back's bend a deg/s of turn and the most (deg), its nose a m/s2 (deg)
        const float SwayFore = .05f, SwayHind = .07f, RollFore = 1.8f, RollHind = 2.8f, Sink = .035f, BendPerTurn = .27f, BendMost = 13f, NosePerAcc = 1.5f;
        // a leg reaches ReachFull of its length at most before its heel comes up, eased to a stop short of straight past it
        const float ReachFull = .985f, ToeAhead = .28f, HeelMost = 26f;
        // standing, a foot further off its place than this steps under it (m); now and then a nearer one too (Shuffle)
        const float Settled = .27f, Shuffle = .1f;
        // the empty coil: closed on nothing into a big upright loop (EmptyR, wound EmptyWrap: more than once round) held out
        // before its eyes (EmptyAhead of the trunk's root, EmptyDrop below it), its plane turned from the floor's to upright
        // as it closes; held while it stares (EmptyStare), let go (12-22: a small horizontal curl under its face did not read;
        // 0.34 m round left the trunk 0.06 m short of reaching it; 0.30 m round was a blob, the trunk as thick as the hole:
        // a spiral, EmptyR round at its start to EmptyShrink of that at the tip - the hole shows inside, the trunk's length
        // still reaches it)
        const float EmptyShrink = .4f;
        const float EmptyR = .42f, EmptyWrap = 362f, EmptyClose = .75f, EmptyStare = .65f, EmptyLetGo = .95f, EmptyAhead = .5f, EmptyDrop = .5f;
        // closing, it goes from the reach's shape into the loop's joint by joint over EmptyClose (12-23: the coil itself carried
        // up and turned upright as it closed, its path near the trunk's root folded like a hairpin and a bone ran round it in a
        // frame, 3,950 deg/s after a real pawn got out close to its feet; in a model over 1,440 from 23 of 40 spots in its
        // reach, joint by joint at most 910 from any)
        // the unwound trunk eased from before its eyes back onto the clip's from halfway through the let-go, over this (12-22
        // Play: over SettleT 0.3 s after it, its tip dropped 18 m/s), all of it by the empty coil's end (EmptyT; 0.8 s ran
        // past it - the last 16 % jumped in a frame, the tip 23 m/s, once its bend was held through the let-go)
        const float EmptySettle = T.EmptyT - EmptyClose - EmptyStare - .5f * EmptyLetGo;
        // the coil (rm_motion_elephant.py): its middle radius, the most the trunk stretches, the settling back (s)
        const float CoilR = .27f, MaxStretch = 1.2f, SettleT = .3f;
        const float BendRate = 22f;    // Fit: how fast the bend comes to the one that fits (1/s, eased; a reach's first frame takes it as found)
        // the head goes after a far reach (12-22: following a runner 1.8 m to its side the trunk stood at its longest and still
        // 0.047 m short of the coil): what the trunk would stretch past BowFrom, wound as it is, its neck turns toward the
        // coil, nearing BowMost deg (never at it), from the reach's first BowIn s on (the trunk is short of the ring early in
        // it, before it plays the path), eased after what is needed over BowSmooth (its speed has no corners), at most
        // BowRate deg/s. It stays bowed over whoever it holds far to its side and comes back as the trunk settles. Drawn
        // only, the catch is the device's
        const float BowFrom = 1.04f, BowMost = 18f, BowIn = .16f, BowSmooth = .06f, BowRate = 150f;
        float bow, bowSpeed;
        Vector3 bowAxis = Vector3.right;   // the last it bowed about (the elephant's frame)
        bool bowPlayed;                    // the trunk's path set it this frame
        public float Bowed { get; private set; }     // the most its neck went after a reach (degrees)
        // the coil's middle comes to rest where it closed (12-22 Play online: the device stops its reach there in one physics
        // step, from up to ReachV, and drops the step still to draw - the tip went 5.9 m/s to 0.1 in a frame, a miss): from
        // where it was last drawn reaching and at the pace it had, critically damped at GlideRate (1/s; some 3 mm past it
        // at ReachV; 1300 -> 100 m/s2 in a flow model of it at 120 Hz). Drawn only
        const float GlideRate = 30f;
        Vector3 glideAt, glideV;           // the reach as last drawn and its pace (the zoo's frame)
        float glideA;                      // how far into the reach that was (s)
        double glideFor = double.NaN;      // which reach (when it began)
        // caught, it goes on round their neck as it is drawn (12-22 Play, a real pawn caught as it ran: it ran on inside the
        // device's hold for 0.13 s, its neck up to 0.18 m off the middle of a coil of 0.27 m radius; now 0.04), FollowFor s, then eased
        // onto the device's hold over FollowBack, by when they hang there. Sideways only; the height is the device's. Someone
        // gone from it (or farther than FollowGone: moved elsewhere) is let go of at FollowLost (1/s); a neck that swings out
        // farther than FollowMost is waited for there (12-25: let go of there and taken up again as it swung back in, the coil
        // leapt 13 cm in a frame, its tip 1.6 -> 7.5 -> 1.1 m/s), and no farther in a frame than FollowV m/s
        const float FollowRate = 45f, FollowFor = .5f, FollowBack = .4f, FollowMost = .25f, FollowGone = .6f, FollowLost = 12f, FollowV = 6f;
        Vector3 neckOff;                   // the neck off the device's hold, as followed
        Vector3 offAt, offV;               // what it was off where it goes, and its pace off that, as it was last drawn reaching
        double offFor = double.NaN;
        ILaunchable neckOf;
        Transform neckChest, neckHead;     // the caught one's bodies (a ragdoll's; nobody else's neck is followed)
        Rigidbody neckBody;
        bool bendFresh = true;
        float fitDt;
        const float TipOverTrunk10 = .319f / .167f;   // the tip bone's length over trunk_10's (Elephant_rig: no child to measure)
        const int Arc = 48;

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it

        HuntingElephant elephant;
        int seed;
        Transform model;
        Renderer[] drawn = Array.Empty<Renderer>();
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        Transform[] bones = Array.Empty<Transform>();
        Quaternion[] rest = Array.Empty<Quaternion>();
        readonly Transform[] trunk = new Transform[11];
        readonly Quaternion[] clipTurn = new Quaternion[11], pathTurn = new Quaternion[11];
        readonly Vector3[] clipPlace = new Vector3[11];
        // the trunk bones' own lengths: the clips hold them constant, so Unity drops those curves and nothing writes the places
        // back; the stretch is undone here every frame
        readonly Vector3[] trunkPlace = new Vector3[11];
        Vector3 tipAxis;                       // the tip's length axis in its own frame (trunk_10's, the same bone axes)
        // the feet (hand_l, hand_r, foot_l, foot_r), for the check's slide measure
        readonly Transform[] feet = new Transform[4];
        readonly Vector3[] footWas = new Vector3[4];
        readonly float[] footLow = { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
        readonly bool[] footDown = new bool[4];
        float frameGap;
        float slideSum, slideTime, turnSum, turnTime, walkSum, walkTime, curveSum, curveTime;
        readonly Vector3[] soleAt = new Vector3[4];   // each foot's sole under its ankle, in the foot bone's frame (at rest)
        // the legs (upperarm / thigh, forearm / shin, the foot) as they stand at rest in the elephant's frame: where each joint
        // is, how each bone lies, which way its middle joint is off the straight (its knee), the steps they take
        readonly Transform[] upper = new Transform[4], lower = new Transform[4], shoulder = new Transform[2];
        readonly Vector3[] upperAt = new Vector3[4], lowerAt = new Vector3[4], footAt = new Vector3[4], kneeOut = new Vector3[4];
        readonly Quaternion[] upperTurn = new Quaternion[4], lowerTurn = new Quaternion[4], footTurn = new Quaternion[4];
        readonly ElephantSteps steps = new ElephantSteps();
        Transform hips;
        readonly Transform[] spine = new Transform[3], ears = new Transform[4], tail = new Transform[5];
        readonly Quaternion[] tailRest = new Quaternion[5];
        // the bones Ride, Carriage and Wrap turn from wherever the clips have them, and how they came in: put back before every
        // frame's clips, as Unity writes none that no clip of the graph turns (the shoulders and spine_01 since the walk's
        // clips went, 12-25: each frame's turn went onto the last one's, the body folded up within seconds)
        Transform[] added = Array.Empty<Transform>();
        Quaternion[] addedTurn = Array.Empty<Quaternion>();
        Vector3[] addedPlace = Array.Empty<Vector3>();
        Vector3 hipsRest;
        float stepK = 1f;                                 // where between the last two physics steps the body is drawn
        // the body over the legs, each with its pace: how far it sways and rolls fore and hind, how high it rides, its back's
        // bend, its nose, how much it moves
        float swayF, swayFV, swayH, swayHV, rollF, rollFV, rollH, rollHV, highF, highFV, highH, highHV, bend, bendV, nose, noseV, moveW, moveV, shift, shiftV;
        Quaternion foreTurn = Quaternion.identity;        // what that has turned its shoulders by (the world's)
        ElephantLag headLag, trunkLag, tipLag, earLagL, earLagR, tailLag;
        Vector3[] boneWas;
        float[] boneSpeedWas, boneSpeedWas2;
        Quaternion[] spinWas;
        double boneAt = double.NaN;
        float gapWas;
        Vector3 rootWas;
        float rootYawWas, rootSpeedWas = float.NaN;
        Transform neck, head;
        float grazeW, grazeV, alertW, alertV, raise, raiseV, lookNow, lookV, nodNow, nodV, ready, readyV, held, waitW, waitV;
        Vector3 readyAt, readyAtV;   // where its trunk is held out over (the frame)
        double grazeFrom = double.NaN;
        bool posedLast;

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable idle, grab, miss, graze;

        double actionSeen = double.NaN, lastFrame = double.NaN;
        float carry;

        readonly List<Vector3> path = new List<Vector3>(256), approach = new List<Vector3>(Arc + 1);

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public bool Wall => elephant == null;
        public int Actions { get; private set; }     // reaches it has drawn
        public int Fits { get; private set; }        // frames the trunk was fitted to the coil's path
        public float Coil { get; private set; }      // the most it has wound round someone (degrees)
        public float EmptyCoil { get; private set; } // the most it has wound round the air
        public float EmptyFullMost { get; private set; }   // the longest the empty loop stood wound more than once round (s)
        public Vector3 CoilMiddle { get; private set; }      // the last coil's middle and axis (world; the check's pictures)
        public Vector3 CoilAxis { get; private set; } = Vector3.up;
        double emptyFrom = double.NaN;
        public float Miss { get; private set; }      // the most the trunk fell short of the coil's start (m), stretched
        public string MissWhere { get; private set; } = "";   // where the coil's middle was then (the check's line)
        public float Stretched { get; private set; } // the most it stretched
        public float WalkShareMost { get; private set; }
        public float TurnShareMost { get; private set; }
        public float FootSlide { get; private set; }         // the fastest a planted foot slid (m/s), walking or turning
        public float FootSlideMean => slideTime > 0f ? slideSum / slideTime : 0f;
        public float SlideTime => slideTime;                 // planted-foot seconds measured
        public float TurnSlideMean => turnTime > 0f ? turnSum / turnTime : 0f;   // of those turning on the spot
        public float TurnSlideTime => turnTime;
        public float WalkSlideMean => walkTime > 0f ? walkSum / walkTime : 0f;   // of those walking straight
        public float WalkSlideTime => walkTime;
        public float CurveSlideMean => curveTime > 0f ? curveSum / curveTime : 0f;   // walking round a curve
        public float CurveSlideTime => curveTime;
        public float CurveShareMost { get; private set; }
        public string SlideWorst { get; private set; } = "";   // the check's note of the fastest slide: which foot, what it played
        string weights = "";
        public float BoneJump { get; private set; }          // the fastest a bone moved between two poses (m/s of clock)
        public string BoneJumpWhat { get; private set; } = "";
        public float BoneSpin { get; private set; }          // the fastest a bone turned between two poses (deg/s of clock)
        public string BoneSpinWhat { get; private set; } = "";
        public float BoneKick { get; private set; }          // the most a bone's speed changed between two close frames (m/s2)
        public string BoneKickWhat { get; private set; } = "";
        string weightsWas = "";
        public float RootSpeed { get; private set; }         // the body's fastest (m/s), turn (deg/s), speed change (m/s^2)
        public float RootTurn { get; private set; }
        public float RootAccel { get; private set; }
        public string RootWhat { get; private set; } = "";
        public float GrazeMost { get; private set; }         // the most the graze clip has weighed
        public float AlertMost { get; private set; }         // the most the head has come up after someone
        public float GrazeWeight => grazeW;
        public float AlertWeight => alertW;
        public bool Missed => elephant != null && elephant.Missed;
        public float ActionAge => elephant != null && !double.IsNaN(elephant.ActionAt) ? (float)(elephant.Clock - elephant.ActionAt) : -1f;
        public HuntingElephant Device => elephant;
        public Transform Model => model;
        public Transform TrunkRoot => trunk[0];
        public float Swing { get; private set; }     // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public string Now { get; private set; } = "-";

        public void Configure(HuntingElephant e, Transform m, AnimationClip[] all, int wallSeed = 0)
        {
            elephant = e;
            seed = e != null ? e.Index : 100 + wallSeed;
            model = m;
            clips = RoyalMenagerieDressing.ClipsNamed(all, "AN_Elephant_");
            drawn = m.GetComponentsInChildren<Renderer>(true);
            var byName = new Dictionary<string, Transform>();
            foreach (var t in m.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            for (int i = 0; i < 11; i++) byName.TryGetValue(i < 10 ? "trunk_" + (i + 1).ToString("00") : "trunk_tip", out trunk[i]);
            string[] footNames = { "hand_l", "hand_r", "foot_l", "foot_r" };
            byName.TryGetValue("neck_01", out neck);
            byName.TryGetValue("head", out head);
            string[] upperNames = { "upperarm_l", "upperarm_r", "thigh_l", "thigh_r" }, lowerNames = { "forearm_l", "forearm_r", "shin_l", "shin_r" };
            for (int i = 0; i < 4; i++)
            {
                byName.TryGetValue(upperNames[i], out upper[i]);
                byName.TryGetValue(lowerNames[i], out lower[i]);
                byName.TryGetValue(footNames[i], out feet[i]);
                // the sole's middle on the floor under the ankle as it comes in: the slide is measured there (the ankle rolls)
                if (feet[i] != null) soleAt[i] = feet[i].InverseTransformPoint(new Vector3(feet[i].position.x, m.position.y, feet[i].position.z));
                if (feet[i] == null || lower[i] == null || upper[i] == null) continue;
                Quaternion square = Quaternion.Inverse(m.rotation);
                upperAt[i] = m.InverseTransformPoint(upper[i].position);
                lowerAt[i] = m.InverseTransformPoint(lower[i].position);
                footAt[i] = m.InverseTransformPoint(feet[i].position);
                upperTurn[i] = square * upper[i].rotation;
                lowerTurn[i] = square * lower[i].rotation;
                footTurn[i] = square * feet[i].rotation;
                Vector3 line = (footAt[i] - upperAt[i]).normalized, off = lowerAt[i] - upperAt[i];
                kneeOut[i] = (off - Vector3.Dot(off, line) * line).normalized;
                steps.stand[i] = new Vector3(footAt[i].x, 0f, footAt[i].z);
            }
            byName.TryGetValue("hips", out hips);
            if (hips != null) hipsRest = m.InverseTransformPoint(hips.position);
            byName.TryGetValue("shoulder_l", out shoulder[0]);
            byName.TryGetValue("shoulder_r", out shoulder[1]);
            for (int i = 0; i < 3; i++) byName.TryGetValue("spine_0" + (i + 1), out spine[i]);
            string[] earNames = { "ear_01_l", "ear_02_l", "ear_01_r", "ear_02_r" };
            for (int i = 0; i < 4; i++) byName.TryGetValue(earNames[i], out ears[i]);
            for (int i = 0; i < 5; i++) byName.TryGetValue("tail_0" + (i + 1), out tail[i]);
            if (trunk[10] != null) tipAxis = trunk[10].localPosition.normalized;
            for (int i = 0; i < 11; i++) if (trunk[i] != null) trunkPlace[i] = trunk[i].localPosition;
            var turnedOn = new List<Transform> { hips, neck, head };
            turnedOn.AddRange(spine);
            turnedOn.AddRange(shoulder);
            turnedOn.AddRange(ears);
            turnedOn.AddRange(tail);
            turnedOn.AddRange(trunk);
            turnedOn.RemoveAll(b => b == null);
            added = turnedOn.ToArray();
            addedTurn = Array.ConvertAll(added, b => b.localRotation);
            addedPlace = Array.ConvertAll(added, b => b.localPosition);
            var restOf = MenagerieRest.Local(MenagerieRest.Full(m));
            bones = new Transform[restOf.Count];
            rest = new Quaternion[restOf.Count];
            int at = 0;
            foreach (var kv in restOf) { bones[at] = kv.Key; rest[at] = kv.Value; at++; }
            for (int i = 0; i < 5; i++) tailRest[i] = tail[i] != null && restOf.TryGetValue(tail[i], out var tr) ? tr : Quaternion.identity;
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        bool HasClips => clips.ContainsKey(IdleClip) && clips.ContainsKey(GrabClip) && clips.ContainsKey(MissClip) && clips.ContainsKey(GrazeClip);

        float ActionLength => T.LockT + (Missed ? T.EmptyT : T.HoldT);

        void LateUpdate()
        {
            if (model == null || !HasClips) return;
            double t = elephant != null ? elephant.Clock : ObstacleClock.Now;
            float dt = double.IsNaN(lastFrame) ? 0f : Mathf.Clamp((float)(t - lastFrame), 0f, .1f);
            frameGap = double.IsNaN(lastFrame) ? 0f : (float)(t - lastFrame);
            lastFrame = t;
            float action = 0f, a = -1f;
            if (elephant != null)
            {
                // a new reach: the action clip starts from its weight now (a catch straight after one)
                if (!double.IsNaN(elephant.ActionAt) && elephant.ActionAt != actionSeen)
                {
                    carry = double.IsNaN(actionSeen) ? 0f : ActionWeight((float)(elephant.ActionAt - actionSeen), carry);
                    actionSeen = elephant.ActionAt;
                    Actions++;
                    bendFresh = true;
                }
                if (!double.IsNaN(actionSeen))
                {
                    a = (float)(t - actionSeen);
                    action = ActionWeight(a, carry);
                }
                stepK = Time.fixedDeltaTime > 0f ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime) : 1f;
                // grazing (from its start, faded)
                bool grazeNow = elephant.Grazing;
                if (grazeNow && grazeW <= 0f) grazeFrom = t;
                // (turning about by and by: 12-25, called off half way in its tail's end stopped from 2.5 m/s in a frame)
                grazeV = Mathf.MoveTowards(grazeV, grazeNow ? 1f / GrazeIn : -1f / GrazeOut, 5f * dt);
                grazeW += grazeV * dt;
                if (grazeW <= 0f || grazeW >= 1f) { grazeW = Mathf.Clamp01(grazeW); grazeV = 0f; }
            }
            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen) { posedLast = false; bow = bowSpeed = 0f; return; }
            if (!graph.IsValid() && !Build()) return;

            float idleLength = clips[IdleClip].length;
            // its place in the idle: its clock plus its own offset (a hash), wound in double and then float (PITFALLS 158)
            float idleAt = (float)T.Mod(t + MenagerieHash.Hash01(seed, 7) * idleLength, idleLength);
            idle.SetTime(idleAt);
            float grazeAt = double.IsNaN(grazeFrom) ? 0f : GrazeTime(t - grazeFrom, clips[GrazeClip].length);
            graze.SetTime(grazeAt);
            float at = ClipTime(Mathf.Clamp(a, 0f, ActionLength + OutOfAction), Missed);
            grab.SetTime(Mathf.Min(at, clips[GrabClip].length));
            miss.SetTime(Mathf.Min(at, clips[MissClip].length));
            float m = Missed && a >= 0f ? T.Ease((a - T.LockT) / .2f) : 0f;
            float body = 1f - action, g = T.Ease(grazeW);
            mixer.SetInputWeight(0, body * (1f - g));
            mixer.SetInputWeight(1, body * g);
            mixer.SetInputWeight(2, action * (1f - m));
            mixer.SetInputWeight(3, action * m);
            for (int i = 0; i < added.Length; i++) added[i].SetLocalPositionAndRotation(addedPlace[i], addedTurn[i]);
            graph.Evaluate(0f);
            for (int i = 1; i < 11; i++) if (trunk[i] != null) trunk[i].localPosition = trunkPlace[i];
            var own = ElephantFidget.At(seed, t);
            if (elephant != null) Ride(dt, body, own, t);
            Carriage(dt, body, g, own);
            posedLast = true;
            GrazeMost = Mathf.Max(GrazeMost, body * g);
            AlertMost = Mathf.Max(AlertMost, alertW * body);
            // what its steps do: straight on, round a curve, round on the spot
            float spd = elephant != null ? elephant.Speed : 0f, trn = elephant != null ? Mathf.Abs(elephant.TurnRate) : 0f;
            float moving = elephant != null ? T.Ease(steps.Pace / .35f) * body : 0f;
            bool straight = spd > .25f && trn <= 6f, curving = spd > .25f && trn > 6f, turning = spd <= .25f;
            if (straight) WalkShareMost = Mathf.Max(WalkShareMost, moving);
            if (curving) CurveShareMost = Mathf.Max(CurveShareMost, moving);
            if (turning) TurnShareMost = Mathf.Max(TurnShareMost, moving);
            string F(float v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            if (PoseUnseen)
            {
                weightsWas = weights;
                weights = "body " + F(body) + " graze " + F(g) + " alert " + F(alertW) + " look " + F(lookNow) + ", at " + F(spd) + " m/s " + F(elephant != null ? elephant.TurnRate : 0f) + " deg/s, feet";
                for (int i = 0; i < 4 && elephant != null; i++) weights += steps.down[i] ? " down" : " " + F(steps.along[i]);
            }
            Now = action > .5f ? (m > .5f ? MissClip : GrabClip) + " at " + F(a) + " s"
                : moving > .5f ? (straight ? "walking" : curving ? "walking a curve" : "turning")
                : g > .5f ? GrazeClip + " at " + F(grazeAt) + " s"
                : IdleClip + " at " + F(idleAt) + " s";
            fitDt = dt;
            bowPlayed = false;
            if (elephant != null && a >= 0f && action > 0f) Wrap(a, t);
            if (!bowPlayed) BowBy(0f);   // the reach over: what is left of the bow eased back, not dropped
            Live = true;
            if (PoseUnseen)
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    float d = Quaternion.Angle(rest[i], bones[i].localRotation);
                    if (d > Swing) { Swing = d; SwingBone = bones[i].name; }
                }
                if (elephant != null) MeasureFeet(straight, curving, turning);
                MeasureJumps(t, a, action);
            }
        }

        // Where the grab clip is `a` s after its reach began: as it was baked but for the coil's coming off, which the device
        // takes T.PullT over now (12-25; 0.35 s in the clip), and the trumpet: the trunk up over 0.75 s (0.62 as baked), held
        // up, and let down over 0.85 (0.5 as baked: its end fell at 10 m/s). Beats are s from the stare's end; the clip's pace
        // at each (ClipPace) and a cubic between them, so it never changes pace at once.
        static readonly float[] BeatIn = { -.2f, 0f, .6f, 1.35f, 1.88f, 2.7f, 3.1f }, BeatClip = { -.2f, 0f, .35f, .97f, 1.5f, 2f, 2.37f }, ClipPace = { 1f, .75f, .66f, .9f, .8f, .72f, .9f };
        static float ClipTime(float a, bool missed)
        {
            float from = T.LockT + T.LiftT + T.StareT, u = a - from;
            if (missed || u <= BeatIn[0]) return a;
            int k = 0, last = BeatIn.Length - 1;
            if (u >= BeatIn[last]) return from + BeatClip[last] + ClipPace[last] * (u - BeatIn[last]);
            while (u > BeatIn[k + 1]) k++;
            float d = BeatIn[k + 1] - BeatIn[k], x = (u - BeatIn[k]) / d, x2 = x * x, x3 = x2 * x;
            return from + (2f * x3 - 3f * x2 + 1f) * BeatClip[k] + (x3 - 2f * x2 + x) * d * ClipPace[k] + (3f * x2 - 2f * x3) * BeatClip[k + 1] + (x3 - x2) * d * ClipPace[k + 1];
        }

        // Where the graze clip is `u` s after it began: a little slower than baked, and slower still round its middle, where the
        // trunk's end folds under to its mouth (12-25: 607 deg/s there as baked).
        const float GrazeSlow = 1.15f, GrazeMid = .35f;
        static float GrazeTime(double u, float length)
        {
            float x = (float)(T.Mod(u, length * GrazeSlow) / (length * GrazeSlow));
            return length * (x + GrazeMid / (2f * Mathf.PI) * Mathf.Sin(2f * Mathf.PI * x));
        }

        // The action clip's weight `a` s after its reach began: in over IntoAction (from `from`), out over OutOfAction at its end.
        float ActionWeight(float a, float from)
        {
            if (a < 0f) return 0f;
            float length = ActionLength;
            if (a < length) return Mathf.Lerp(from, 1f, T.Ease(a / IntoAction));
            return 1f - T.Ease((a - length) / OutOfAction);
        }

        // A swing about `to`: a spring's exact step (`damping` under 1: it goes past and comes back).
        static void Swinging(ref float x, ref float v, float to, float rate, float damping, float dt)
        {
            float off = x - to, d = rate * Mathf.Sqrt(1f - damping * damping), e = Mathf.Exp(-damping * rate * dt), c = Mathf.Cos(d * dt), s = Mathf.Sin(d * dt);
            float next = e * (off * c + (v + damping * rate * off) * (s / d));
            v = e * (v * c - (damping * rate * v + rate * rate * off) * (s / d));
            x = to + next;
        }

        static void Turned(Transform bone, float deg, Vector3 axis) { if (bone != null) bone.rotation = Quaternion.AngleAxis(deg, axis) * bone.rotation; }

        // The body carried by its legs (12-25): the steps for where the device has it now, then its hips, its back and its
        // shoulders over the feet, then the legs to the feet.
        void Ride(float dt, float free, ElephantFidget.Now own, double t)
        {
            var frame = elephant.transform.parent;
            var b = new ElephantSteps.Body
            {
                at = elephant.transform.localPosition, yaw = elephant.transform.localRotation.eulerAngles.y,
                speed = elephant.Speed, speedAcc = elephant.SpeedAcc, speedWant = elephant.SpeedWant,
                turn = elephant.TurnRate, turnAcc = elephant.TurnAcc, turnWant = elephant.TurnWant, turnLeft = elephant.TurnLeft, pivot = elephant.PivotBack
            };
            // after someone it cannot get to (its leash, the others) it stands and waits: as alive as at rest (12-25: stock
            // still for 14 s, its trunk held up)
            bool waits = elephant.Doing == HuntingElephant.Does.Track && b.speed < .05f && Mathf.Abs(b.turn) < 4f;
            if (dt > 0f) T.Settle(ref waitW, ref waitV, waits ? 1f : 0f, waits ? 1.6f : 4f, dt);
            bool resting = (elephant.Doing == HuntingElephant.Does.Idle || waits && waitW > .5f) && free >= 1f;
            if (!posedLast || frameGap > .3f)
            {
                steps.Stand(b);
                swayF = swayFV = swayH = swayHV = rollF = rollFV = rollH = rollHV = highF = highFV = highH = highHV = bend = bendV = nose = noseV = moveW = moveV = shift = shiftV = 0f;
                headLag.Rest(); trunkLag.Rest(); tipLag.Rest(); earLagL.Rest(); earLagR.Rest(); tailLag.Rest();
            }
            else if (dt > 0f)
            {
                // now and then at rest it sets a foot straight that is only a little off
                float settled = resting && T.Mod(t + 11.0 * MenagerieHash.Hash01(seed, 77), 11.0) < 1.6 ? Shuffle : Settled;
                int n = Mathf.Max(1, Mathf.CeilToInt(dt * 60f - .5f));
                for (int i = 0; i < n; i++) steps.Step(b, dt / n, settled);
            }
            float walk = T.Ease(steps.Pace / .5f);
            Quaternion square = Quaternion.Inverse(Quaternion.Euler(0f, b.yaw, 0f));
            Vector3 L(int i) => square * (steps.at[i] - b.at);
            Vector3 clipHips = model.InverseTransformPoint(hips.position) - hipsRest;
            // how high each pair of legs lets the body ride, and how far they lean
            float Ride1(int i, float lift)
            {
                // the joint over the foot (a foot about to come down counts as down there, by and by), the shoulder blade
                // carrying a foreleg's along with the foot
                bool down = steps.down[i];
                Vector3 p = down ? L(i) : square * (steps.to[i] - b.at), j = upperAt[i] + clipHips;
                float dz = p.z - steps.stand[i].z, blade = i < 2 ? .16f * Mathf.Clamp(dz / .75f, -1f, 1f) : 0f, roll = down ? Mathf.Max(steps.pitch[i], 20f * T.Ease((-dz - .3f) / .4f)) * Mathf.Deg2Rad : 0f;
                float x = p.x - j.x - lift, z = p.z - j.z - blade + .5f * Mathf.Sin(roll);
                float full = ((lowerAt[i] - upperAt[i]).magnitude + (footAt[i] - lowerAt[i]).magnitude) * ReachFull;
                float room = footAt[i].y + ToeAhead * Mathf.Sin(roll) + Mathf.Sqrt(Mathf.Max(.5f, full * full - x * x - z * z)) - j.y;
                return Mathf.Lerp(.1f, room, down ? 1f : T.Ease((steps.along[i] - .5f) / .5f));
            }
            float Lean(int i) { Vector3 d = L(i) - steps.stand[i]; d.y = 0f; return steps.bear[i] * Mathf.Min(1f, d.sqrMagnitude * 4f); }
            float rideF = Mathf.Min(0f, Mathf.Min(Ride1(0, swayF), Ride1(1, swayF)) - .01f), rideH = Mathf.Min(0f, Mathf.Min(Ride1(2, swayH), Ride1(3, swayH)) - .01f);
            rideF = Mathf.Min(rideF, -Sink * (Lean(0) + Lean(1)) / Mathf.Max(.4f, steps.bear[0] + steps.bear[1]) - .012f * walk);
            rideH = Mathf.Min(rideH, -Sink * (Lean(2) + Lean(3)) / Mathf.Max(.4f, steps.bear[2] + steps.bear[3]) - .012f * walk);
            // onto the leg that bears it, down on the side of the one in the air; at rest, its weight shifted onto one hind leg
            float onF = steps.bear[1] - steps.bear[0], onH = steps.bear[3] - steps.bear[2];
            if (dt > 0f)
            {
                T.Settle(ref shift, ref shiftV, resting && !steps.Going ? own.shift * (1f - T.Ease(grazeW)) : 0f, 4f, dt);
                T.Settle(ref swayF, ref swayFV, SwayFore * onF + .035f * shift, 7f, dt);
                T.Settle(ref swayH, ref swayHV, SwayHind * onH + .1f * shift, 7f, dt);
                T.Settle(ref rollF, ref rollFV, RollFore * onF + .8f * shift, 8f, dt);
                T.Settle(ref rollH, ref rollHV, RollHind * onH + 3.2f * shift, 8f, dt);
                T.Settle(ref highF, ref highFV, rideF, 10f, dt);
                T.Settle(ref highH, ref highHV, rideH, 10f, dt);
                T.Settle(ref bend, ref bendV, Mathf.Clamp(BendPerTurn * b.turn + .05f * b.turnAcc, -BendMost, BendMost), 9f, dt);
                Swinging(ref nose, ref noseV, NosePerAcc * b.speedAcc, 5.5f, .5f, dt);
                T.Settle(ref moveW, ref moveV, walk, 6f, dt);
            }
            Vector3 right = elephant.transform.right, up = elephant.transform.up, fwd = elephant.transform.forward;
            // hips and shoulders turned a little with their legs
            float hindTurn = -2.6f * (L(3).z - L(2).z) - .35f * bend, legTurn = -2.2f * (L(1).z - L(0).z) + .65f * bend;
            float down1 = Mathf.Atan2(highH - highF, 3.15f) * Mathf.Rad2Deg - nose;
            hips.position += right * Mathf.Lerp(swayH, swayF, .33f) + up * (Mathf.Lerp(highH, highF, .33f) - .03f * ready * free) + fwd * (.08f * ready * free);
            hips.rotation = Quaternion.AngleAxis(hindTurn, up) * Quaternion.AngleAxis(down1, right) * Quaternion.AngleAxis(rollH, fwd) * hips.rotation;
            for (int i = 0; i < 3; i++)
                if (spine[i] != null) spine[i].rotation = Quaternion.AngleAxis((legTurn - hindTurn) / 3f, up) * Quaternion.AngleAxis((rollF - rollH) / 3f, fwd) * spine[i].rotation;
            foreTurn = Quaternion.AngleAxis(legTurn, up) * Quaternion.AngleAxis(down1, right) * Quaternion.AngleAxis(rollF, fwd);
            for (int i = 0; i < 2; i++)
                if (shoulder[i] != null)
                {
                    float dz = L(i).z - steps.stand[i].z;
                    Turned(shoulder[i], -9.5f * Mathf.Clamp(dz / .75f, -1.15f, 1.15f), foreTurn * right);
                }
            Quaternion fore = Quaternion.AngleAxis(legTurn, up) * elephant.transform.rotation, hind = Quaternion.AngleAxis(hindTurn, up) * elephant.transform.rotation;
            for (int i = 0; i < 4; i++) Leg(i, frame, (i < 2 ? fore : hind) * Vector3.forward, shift);
        }

        // Its knee never quite straightens (KneeMost of the leg's length, eased to that from KneeSoft), and a leg that has to reach
        // further than that bent gives, up to LegGive of its length (12-25: a leg let out to its last 0.15 % and then lifted
        // threw its knee forward from 1.2 to 7.7 m/s in five frames, 322 m/s2; and where the body had gone on past a planted
        // foot the drawn one hung up to 12 cm off it).
        const float KneeSoft = .95f, KneeMost = .985f, LegGive = .04f;

        // `x`, eased to `most` from `over` below it.
        static float Under(float x, float most, float over) => x <= most - over ? x : most - over * Mathf.Exp(-(x - most + over) / over);

        // Leg `i` to its foot: the foot on its toes as it pitches, the two bones of the leg bent the way they stand bent.
        void Leg(int i, Transform frame, Vector3 ahead, float rest)
        {
            if (upper[i] == null || lower[i] == null || feet[i] == null) return;
            Vector3 A = upper[i].position, sole = steps.at[i] + Vector3.up * steps.lift[i];
            Quaternion q = frame.rotation * Quaternion.Euler(0f, steps.yaw[i], 0f);
            float l1 = (lowerAt[i] - upperAt[i]).magnitude, l2 = (footAt[i] - lowerAt[i]).magnitude, full = l1 + l2;
            // standing with its weight on the other hind leg: this one rests on its toes
            float toes = i == 2 ? Mathf.Max(0f, rest) : i == 3 ? Mathf.Max(0f, -rest) : 0f, pitch = Mathf.Max(steps.pitch[i], 0f) + Mathf.Min(steps.pitch[i], 0f) + 17f * toes;
            Vector3 Ankle(float deg) => frame.TransformPoint(sole) + q * (Vector3.forward * ToeAhead + Quaternion.AngleAxis(deg, Vector3.right) * new Vector3(0f, footAt[i].y, -ToeAhead));
            Vector3 C = Ankle(pitch);
            // at its full length its heel comes up (a foot behind the body: that brings its ankle nearer): how far it has to,
            // the pitch coming to that as to the rest of the step (Step)
            float Over(float deg) => (Ankle(deg) - A).magnitude - ReachFull * full;
            float flat = Over(0f), need = 0f;
            if (steps.down[i] && flat > 0f)
            {
                float most1 = Over(HeelMost), low = 0f, high = HeelMost;
                if (most1 > 0f) need = HeelMost;
                else
                {
                    for (int n = 0; n < 7; n++) { float mid = .5f * (low + high); if (Over(mid) > 0f) low = mid; else high = mid; }
                    need = high;
                }
                need *= Mathf.Clamp01((flat - most1) / .04f);
            }
            steps.heelNeed[i] = need;
            Vector3 line = C - A;
            float d = line.magnitude;
            line /= Mathf.Max(d, 1e-4f);
            d = Under(d, (1f + LegGive) * full, LegGive * full);
            float bent = Mathf.Max(Under(d, KneeMost * full, (KneeMost - KneeSoft) * full), Mathf.Abs(l1 - l2) + .01f), give = Mathf.Max(1f, d / bent);
            float at = Mathf.Clamp((l1 * l1 + bent * bent - l2 * l2) / (2f * l1 * bent), -1f, 1f);
            Vector3 face = (ahead + q * Vector3.forward).normalized, knee = Mathf.Sign(kneeOut[i].z) * face;
            knee = (knee - Vector3.Dot(knee, line) * line).normalized;
            Vector3 B = A + line * (l1 * at * give) + knee * (l1 * Mathf.Sqrt(1f - at * at)), end = A + line * (bent * give);
            upper[i].rotation = Quaternion.LookRotation(B - A, knee) * Quaternion.Inverse(Quaternion.LookRotation(lowerAt[i] - upperAt[i], kneeOut[i])) * upperTurn[i];
            lower[i].rotation = Quaternion.LookRotation(end - B, knee) * Quaternion.Inverse(Quaternion.LookRotation(footAt[i] - lowerAt[i], kneeOut[i])) * lowerTurn[i];
            lower[i].position = B;
            feet[i].position = end;
            feet[i].rotation = q * Quaternion.AngleAxis(pitch, Vector3.right) * footTurn[i];
        }

        // How it carries its head, its trunk, its ears and its tail over that: its head held steady against the body's roll and
        // turn, nodding a little after it; round to whoever it is after (or to whatever it looks at of itself); the trunk
        // hanging and swinging after its head, raised toward them; the ears and the tail after their own roots.
        void Carriage(float dt, float free, float grazing, ElephantFidget.Now own)
        {
            if (neck == null || head == null) return;
            Transform body = elephant != null ? elephant.transform : model, frame = body.parent != null ? body.parent : body;
            Vector3 right = body.right, up = body.up, fwd = body.forward;
            Quaternion square = Quaternion.Inverse(body.rotation);
            Vector3 Off(ElephantLag lag) => square * (frame.rotation * lag.off);
            bool after = elephant != null && elephant.Alert;
            float idle = 1f - .55f * moveW, still = Mathf.Max(1f - T.Ease(alertW), .85f * waitW) * free;
            // (the one by the wall looks round less: its ears are wide, and its saddle begins right behind them, 12-28)
            float wantLook = own.look * (Wall ? WallLook : 1f) * idle * (1f - .7f * grazing), wantNod = own.nod * idle * (1f - grazing), wantRaise = 0f, wantReady = 0f;
            if (after)
            {
                float off = Mathf.DeltaAngle(elephant.Yaw, elephant.Aim);
                wantLook = Mathf.Abs(off) > LookBehind && Mathf.Abs(lookNow) > 1f ? Mathf.Sign(lookNow) * AlertLook : Mathf.Clamp(off, -AlertLook, AlertLook);
                Vector3 to = elephant.RingAt - elephant.At;
                to.y = 0f;
                // nearly within its reach: it leans over them, its head down, its trunk held out over them - then it reaches
                wantReady = elephant.Doing == HuntingElephant.Does.Lock ? 1f : T.Ease((ReadyAt + ReadyOver - to.magnitude) / ReadyOver) * T.Ease((60f - Mathf.Abs(off)) / 30f);
                wantNod = Mathf.Lerp(-AlertPitch, ReadyPitch, wantReady);
                // (waiting, it glances aside now and then)
                wantLook += .35f * waitW * own.look;
                wantRaise = Mathf.Lerp(1f, .3f, T.Ease((Mathf.Abs(off) - 20f) / 70f)) * Mathf.Lerp(1f, .55f, Mathf.Clamp01((to.magnitude - 5f) / 4f));
            }
            if (dt > 0f)
            {
                T.Settle(ref alertW, ref alertV, after ? 1f : 0f, after ? AlertRate : .5f * AlertRate, dt);
                T.Settle(ref raise, ref raiseV, wantRaise, RaiseRate, dt);
                T.Settle(ref ready, ref readyV, wantReady, wantReady > ready ? ReadyRate : RaiseRate, dt);
                T.Settle(ref lookNow, ref lookV, wantLook, after ? LookRate : .7f * LookRate, dt);
                T.Settle(ref nodNow, ref nodV, wantNod, LookRate, dt);
            }
            // steady against the body, nodding after it
            if (elephant != null) neck.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(foreTurn), .8f) * neck.rotation;
            headLag.Step(frame.InverseTransformPoint(neck.position), dt, 7f, .4f);
            Vector3 h = Off(headLag);
            float nod = (Bent(-75f * h.y + 70f * h.z, 6f) + nodNow) * free, look = lookNow * free;
            Turned(neck, look * .4f, up);
            Turned(neck, nod * .4f, right);
            Turned(head, look * .6f, up);
            Turned(head, nod * .6f, right);
            Turned(head, Mathf.Clamp(40f * h.x, -3f, 3f) * free, fwd);
            // the trunk: swinging after its root, its end after its middle
            Quaternion turned = Quaternion.AngleAxis(look, up);
            Vector3 across = turned * right, on = turned * fwd;
            if (trunk[0] != null && trunk[10] != null)
            {
                trunkLag.Step(frame.InverseTransformPoint(trunk[0].position), dt, 2.7f, .24f);
                h = Off(trunkLag);
                // (raised toward them until the reach's path has it: the clip under it hangs it straight down)
                float hold = elephant != null && elephant.Doing == HuntingElephant.Does.Lock ? 1f : free;
                held = hold > held ? hold : Mathf.MoveTowards(held, hold, 5f * dt);
                float loose = held * (1f - .45f * raise) * (1f - .6f * ready);
                float side = Bent(h.x * 34f, 24f) * loose, back = Bent(h.z * 34f, 20f) * loose;
                float lifted = raise * held * (1f - .6f * ready), sniff = own.sniff * still * (1f - grazing), tuck = own.tuck * still * (1f - grazing), sweep = own.sweep * still * (1f - .8f * grazing);
                for (int i = 0; i < 11; i++)
                {
                    float share = .155f - .013f * i;   // (more at its root: all eleven come to 1)
                    Turned(trunk[i], side * share, on);
                    float bendUp = i < 5 ? AlertTrunk * lifted + 6.5f * sniff + 1.5f * tuck : i > 5 ? AlertCurl * lifted + 9f * sniff - 15f * tuck : 0f;
                    Turned(trunk[i], -back * share - bendUp, across);
                    Turned(trunk[i], sweep * (i < 2 ? .6f : 2.4f), on);
                }
                if (after && (wantReady > 0f || ready < ReadyNone))
                {
                    // held out over the ring's middle (another's ring: over to it, not at once)
                    Vector3 to = elephant.RingAt + Vector3.up * ReadyHigh;
                    if (ready < ReadyNone || dt <= 0f) { readyAt = to; readyAtV = Vector3.zero; }
                    else
                    {
                        to = readyAt + Vector3.ClampMagnitude(to - readyAt, ReadyLead);
                        T.Settle(ref readyAt.x, ref readyAtV.x, to.x, 14f, dt);
                        T.Settle(ref readyAt.y, ref readyAtV.y, to.y, 14f, dt);
                        T.Settle(ref readyAt.z, ref readyAtV.z, to.z, 14f, dt);
                    }
                }
                if (ready > 0f)
                {
                    // (never back under its chin, wherever that has got to)
                    Vector3 over = square * (frame.TransformPoint(readyAt) - trunk[0].position), hangs = trunk[10].position - trunk[0].position;
                    over.z = Mathf.Max(over.z, .4f + .6f * Mathf.Abs(over.x));
                    Quaternion turn = Quaternion.FromToRotation(hangs, body.rotation * over);
                    for (int i = 0; i < 5; i++)
                        trunk[i].rotation = Quaternion.Slerp(Quaternion.identity, turn, ready * held * (.34f - .07f * i)) * trunk[i].rotation;
                }
                tipLag.Step(frame.InverseTransformPoint(trunk[5].position), dt, 5.2f, .3f);
                h = Off(tipLag);
                side = Bent(h.x * 55f, 26f) * loose;
                back = Bent(h.z * 55f, 22f) * loose;
                for (int i = 6; i < 11; i++)
                {
                    Turned(trunk[i], side * .2f, on);
                    Turned(trunk[i], -back * .2f, across);
                }
            }
            // the ears: out as it hears someone, fanned of itself, swung by its head
            for (int e = 0; e < 2; e++)
            {
                Transform root = ears[2 * e], end = ears[2 * e + 1];
                if (root == null || end == null) continue;
                Vector3 p = frame.InverseTransformPoint(root.position + head.rotation * Quaternion.Inverse(body.rotation) * right * (e == 0 ? -.8f : .8f));
                if (e == 0) { earLagL.Step(p, dt, 8f, .26f, .12f); h = Off(earLagL); }
                else { earLagR.Step(p, dt, 8f, .26f, .12f); h = Off(earLagR); }
                float open = EarFlare * alertW * free + 15f * own.fan * (1f - .5f * alertW) * free + Bent(150f * h.z + 60f * h.y, 14f);
                float way = e == 0 ? 1f : -1f;
                Turned(root, .6f * open * way, up);
                Turned(end, .5f * open * way, up);
            }
            // the tail
            if (tail[0] != null && tail[4] != null)
            {
                tailLag.Step(frame.InverseTransformPoint(tail[0].position), dt, 3.4f, .2f);
                h = Off(tailLag);
                float side = Bent(h.x * 55f, 26f) + 21f * own.tail, back = Bent(h.z * 45f, 16f);
                // (the reach's clips whip it from side to side at 10 m/s: half that)
                if (free < 1f)
                    for (int i = 0; i < 5; i++)
                        if (tail[i] != null) tail[i].localRotation = Quaternion.Slerp(tailRest[i], tail[i].localRotation, 1f - .5f * (1f - free));
                for (int i = 0; i < 5; i++)
                {
                    if (tail[i] == null) continue;
                    Turned(tail[i], side * (.3f - .05f * i), fwd);
                    Turned(tail[i], -back * (.3f - .05f * i), right);
                }
            }
        }

        // `x`, never past `most`.
        static float Bent(float x, float most) => most * x / (most + Mathf.Abs(x));

        // The check's measure: the fastest any bone moved between two poses, by the clock (a snap of the trunk or a leg).
        void MeasureJumps(double t, float a, float action)
        {
            if (boneWas == null || boneWas.Length != bones.Length)
            {
                boneWas = new Vector3[bones.Length];
                boneSpeedWas = new float[bones.Length];
                boneSpeedWas2 = new float[bones.Length];
                for (int i = 0; i < bones.Length; i++) boneSpeedWas[i] = boneSpeedWas2[i] = float.NaN;
                spinWas = new Quaternion[bones.Length];
                boneAt = double.NaN;
            }
            float gap = double.IsNaN(boneAt) ? 0f : (float)(t - boneAt);
            boneAt = t;
            // two speeds are averages over their own frames: they stand half of each frame apart (12-22: divided by the later
            // frame alone, a short frame after a long one read more than there was - 335 m/s2 as 422)
            float apart = (gap + gapWas) * .5f, before = gapWas;
            gapWas = gap;
            string doing = (elephant != null ? elephant.Doing.ToString() : "wall") + " " + (a >= 0f ? a.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s into its reach (action " + action.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")" : "") + ", " + Now + " [" + weights + "]";
            if (elephant != null)
            {
                // the body: how fast it goes and turns, and how fast its speed changes (close frames only)
                Vector3 rp = elephant.transform.position;
                float ry = elephant.transform.eulerAngles.y;
                if (gap > 1e-3f && gap <= .05f)
                {
                    float v = (rp - rootWas).magnitude / gap, w = Mathf.Abs(Mathf.DeltaAngle(rootYawWas, ry)) / gap;
                    float acc = float.IsNaN(rootSpeedWas) ? 0f : Mathf.Abs(v - rootSpeedWas) / apart;
                    if (v > RootSpeed || w > RootTurn || acc > RootAccel)
                        RootWhat = "body " + v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m/s, " + w.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " deg/s, "
                                   + acc.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m/s2 over " + gap.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " s, " + doing;
                    RootSpeed = Mathf.Max(RootSpeed, v);
                    RootTurn = Mathf.Max(RootTurn, w);
                    RootAccel = Mathf.Max(RootAccel, acc);
                    rootSpeedWas = v;
                }
                else rootSpeedWas = float.NaN;
                rootWas = rp;
                rootYawWas = ry;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                Vector3 p = bones[i].position;
                Quaternion r = bones[i].rotation;
                if (gap > 1e-3f)
                {
                    float w = Quaternion.Angle(spinWas[i], r) / gap;
                    if (w > BoneSpin)
                    {
                        BoneSpin = w;
                        BoneSpinWhat = bones[i].name + " " + w.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " deg/s over " + gap.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " s, " + doing;
                    }
                }
                spinWas[i] = r;
                if (gap > 1e-3f)
                {
                    float v = (p - boneWas[i]).magnitude / gap;
                    if (v > BoneJump)
                    {
                        BoneJump = v;
                        BoneJumpWhat = bones[i].name + " " + v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m/s over "
                                       + gap.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " s, " + doing;
                    }
                    // a jump is a speed that comes from nowhere: how much it changed from the frame before (a fast but smooth
                    // swing - the trunk's strike - gathers its speed over several frames)
                    if (gap <= .05f && !float.IsNaN(boneSpeedWas[i]))
                    {
                        float kick = Mathf.Abs(v - boneSpeedWas[i]) / apart;
                        if (kick > BoneKick)
                        {
                            BoneKick = kick;
                            BoneKickWhat = bones[i].name + " " + boneSpeedWas2[i].ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " -> " + boneSpeedWas[i].ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " -> "
                                           + v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m/s over " + before.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + " and " + gap.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture)
                                           + " s, " + doing + " (the frame before [" + weightsWas + "])";
                        }
                    }
                    boneSpeedWas2[i] = boneSpeedWas[i];
                    boneSpeedWas[i] = gap <= .05f ? v : float.NaN;
                }
                boneWas[i] = p;
            }
        }

        // The check's measure: how fast a planted foot's sole slides over the floor, whatever it does (the mean of it while its
        // feet step; the fastest always), by whether it walks straight, round a curve or turns on the spot. Only between two
        // close frames with the foot down at both (a batch run's long frames would count a whole step).
        void MeasureFeet(bool straight, bool curving, bool turning)
        {
            float dt = frameGap;
            var frame = elephant.transform.parent;
            for (int i = 0; i < 4; i++)
            {
                if (feet[i] == null) continue;
                Vector3 p = frame.InverseTransformPoint(feet[i].TransformPoint(soleAt[i]));
                // down by the ankle's height (the sole's point swings out with the foot's pitch as it lifts)
                float ankle = frame.InverseTransformPoint(feet[i].position).y;
                footLow[i] = Mathf.Min(footLow[i], ankle);
                bool planted = ankle < footLow[i] + .01f;
                bool wasDown = footDown[i];
                footDown[i] = planted;
                if (planted && wasDown && dt > 0f && dt <= .05f)
                {
                    Vector3 d = p - footWas[i];
                    d.y = 0f;
                    float v = d.magnitude / dt;
                    if (v < 20f)
                    {
                        if (v > FootSlide) SlideWorst = feet[i].name + " " + v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m/s over " + dt.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " s: " + weights;
                        FootSlide = Mathf.Max(FootSlide, v);
                        if (steps.Going)
                        {
                            slideSum += v * dt;
                            slideTime += dt;
                            if (turning) { turnSum += v * dt; turnTime += dt; }
                            else if (straight) { walkSum += v * dt; walkTime += dt; }
                            else if (curving) { curveSum += v * dt; curveTime += dt; }
                        }
                    }
                }
                footWas[i] = p;
            }
        }

        // The coil drawn `u` s after the grab: T.Coil (pulled off as u^2) until PullEase of the pull is left, then no faster
        // and slowing evenly to a stop - its last ~30 deg slip off 0.09 s after the caught one is let go (12-22 Play: at
        // full pace to the last frame the trunk's end went 5.9 -> 0.7 m/s in a frame, 477 m/s2; its quickest pace, at the
        // pull's end, turned a bone 1,535 deg/s). The caught one's own spin (T.Spin) keeps the string's.
        const float PullEase = .2f;

        static float CoilDrawn(float u)
        {
            float k = (u - T.LiftT - T.StareT) / T.PullT, k0 = 1f - PullEase;
            if (k <= k0) return T.Coil(u);
            float pace = 2f * k0, stop = PullEase * (2f - PullEase) / k0, h = Mathf.Min(k - k0, stop);
            return T.CoilFull * Mathf.Max(0f, 1f - (k0 * k0 + pace * h - .5f * pace / stop * h * h));
        }

        // The empty coil's wraps `u` s after the miss: closed on the air, held while it stares, let go.
        static float EmptyTheta(float u)
        {
            float close = T.Smoother(u / EmptyClose), go = T.Ease((u - EmptyClose - EmptyStare) / EmptyLetGo);
            return Mathf.Lerp(T.CoilGrab, EmptyWrap, close) * (1f - go);
        }

        // The trunk round the one caught (or the air), `a` s after the reach began (the device's beats).
        void Wrap(float a, double t)
        {
            bool empty = Missed;
            float u = a - T.LockT;
            float done = empty ? T.EmptyT : T.LiftT + T.StareT + T.PullT + SettleT;
            if (u >= done) return;
            for (int i = 0; i < 11; i++) if (trunk[i] == null) return;
            var frame = elephant.transform.parent;
            Vector3 up = frame.up;
            // where the coil closed (the device's): round the caught one's neck, or the air it followed into
            float k, theta, settle = 0f, coilR = CoilR, shrink = 1f;
            Vector3 centre, axis = up;
            Vector3 loop = Vector3.zero, loopAxis = up, closedOn = Vector3.zero;   // a miss: the loop before its eyes, where the reach ended
            float raised = 1f;                                                     // how far from that into the loop
            bool search = true;   // the curve's bend found so the coil gets its share (the reach, the lift)
            float bendFrom = T.LiftT + T.StareT;   // after that, the bend last found eased back to the clip's over BendBack
            // still the reach until the device has caught or missed (its step after LockT): a frame past LockT with nobody
            // decided snapped the tip 0.8 m toward the last catch's hold and back (Play P40, 12-22)
            if (u < 0f || elephant.Doing == HuntingElephant.Does.Lock)
            {
                // the reach: from the clip's trunk onto the path as the lock closes, the end hooking round (90 deg)
                k = T.Smoother(Mathf.Min(a / T.LockT, 1f));
                theta = T.CoilGrab * T.Ease((a - .15f) / (T.LockT - .15f));
                // after the one in the ring (12-22): the device's reach, drawn where the body is (between two physics steps)
                Vector3 reach = elephant.ReachPoint(stepK);
                if (glideFor != actionSeen) glideV = Vector3.zero;
                else if (a > glideA) glideV = Vector3.ClampMagnitude((reach - glideAt) / (a - glideA), T.ReachV);
                glideFor = actionSeen;
                glideAt = reach;
                glideA = a;
                centre = frame.TransformPoint(reach);
            }
            else if (empty)
            {
                // nobody in it: the trunk curls up into a loop on the air (one you can see) before its eyes, held while it
                // stares, then let go slowly
                float close = T.Smoother(u / EmptyClose), go = T.Ease((u - EmptyClose - EmptyStare) / EmptyLetGo);
                k = 1f;
                coilR = Mathf.Lerp(CoilR, EmptyR, close);
                shrink = Mathf.Lerp(1f, EmptyShrink, close);
                theta = EmptyTheta(u);
                // its bend found while it closes and stares, then held and eased back as it lets go (as a catch's)
                search = u < EmptyClose + EmptyStare;
                bendFrom = EmptyClose + EmptyStare;
                Vector3 root = trunk[0].position;
                Vector3 ahead = elephant.transform.forward;
                ahead -= Vector3.Dot(ahead, up) * up;
                ahead.Normalize();
                // held out before its eyes, upright: the loop's axis to its side, not the floor's up
                Vector3 look = root + ahead * EmptyAhead - up * EmptyDrop;
                loop = look;
                loopAxis = Vector3.Cross(up, ahead).normalized;
                closedOn = frame.TransformPoint(elephant.ClosedAt + Glide(a, elephant.ClosedAt, Vector3.zero, GlideRate));
                raised = close;
                centre = Vector3.Lerp(closedOn, look, close);
                axis = Vector3.Slerp(up, loopAxis, close);
                settle = T.Ease((u - EmptyClose - EmptyStare - .5f * EmptyLetGo) / EmptySettle);
                EmptyCoil = Mathf.Max(EmptyCoil, theta);
                // how long it stands wound more than once round, from its own curve (12-22: measured between frames a
                // check's pictures made 0.3 s long, it read 0.33 - 0.87 s run to run for the same 0.92 s)
                if (theta >= 355f)
                {
                    if (double.IsNaN(emptyFrom))
                    {
                        emptyFrom = t;
                        float first = float.NaN, last = 0f;
                        for (float v = 0f; v <= T.EmptyT; v += .001f)
                            if (EmptyTheta(v) >= 355f) { if (float.IsNaN(first)) first = v; last = v; }
                        if (!float.IsNaN(first)) EmptyFullMost = Mathf.Max(EmptyFullMost, last - first);
                    }
                }
                else emptyFrom = double.NaN;
            }
            else
            {
                // the catch: wound tighter as they go up (the device carries them round the coil's middle), held, pulled off
                // as u^2 as they spin down; from where it closed onto the hold in the first quarter second
                k = 1f;
                theta = CoilDrawn(u);
                Vector3 to = Vector3.Lerp(elephant.ClosedAt, elephant.CoilCentre(t), T.Ease(u / .25f)), toV = Vector3.zero;
                float follow = 1f - T.Smoother((u - FollowFor) / FollowBack);
                bool first = offFor != actionSeen;
                if (first) neckOff = Vector3.zero;
                if (follow > 0f)
                {
                    bool there = DrawnNeck(frame, elephant.Caught, out Vector3 neck, out Vector3 neckV);
                    neck -= to;
                    neck.y = neckV.y = 0f;
                    if (there && neck.sqrMagnitude < FollowGone * FollowGone)
                    {
                        neck = Vector3.ClampMagnitude(neck, FollowMost);
                        neckOff = first ? neck : Vector3.MoveTowards(neckOff, neck, FollowV * frameGap);
                        toV = neckV;
                    }
                    else neckOff *= Mathf.Exp(-FollowLost * frameGap);
                    to += follow * neckOff;
                }
                centre = frame.TransformPoint(to + Glide(a, to, toV, FollowRate));
                search = u < T.LiftT + T.StareT;
                settle = T.Ease((u - T.LiftT - T.StareT - T.PullT) / SettleT);
            }
            Bow(centre, u < T.LiftT && !empty ? Mathf.Max(theta, T.CoilGrab) : theta, coilR, shrink, T.Smoother(a / BowIn) * (1f - settle));
            for (int i = 0; i < 11; i++)
            {
                clipTurn[i] = trunk[i].localRotation;
                clipPlace[i] = trunk[i].localPosition;
            }
            CoilMiddle = centre;
            CoilAxis = axis;
            if (raised < 1f)
            {
                // the reach as it ended (its middle coming to rest), then the whole loop, and the joints between the two
                Fit(closedOn, up, T.CoilGrab, null, 1f, CoilR, up);
                float reachBend = foundBend, reachBendV = foundBendV;
                Vector3 reachSide = coilSide;
                float reachSideV = coilSideV;
                for (int i = 0; i < 11; i++)
                {
                    pathTurn[i] = trunk[i].localRotation;
                    pathPlace[i] = trunk[i].localPosition;
                    trunk[i].localRotation = clipTurn[i];
                    trunk[i].localPosition = clipPlace[i];
                }
                bendFresh = true;
                Fit(loop, loopAxis, EmptyWrap, null, 1f, EmptyR, up, EmptyShrink);
                for (int i = 0; i < 11; i++)
                {
                    pathTurn[i] = Quaternion.Slerp(pathTurn[i], trunk[i].localRotation, raised);
                    trunk[i].localRotation = pathTurn[i];
                    if (i > 0) trunk[i].localPosition = Vector3.Lerp(pathPlace[i], trunk[i].localPosition, raised);
                }
                foundBend = reachBend;
                foundBendV = reachBendV;
                coilSide = reachSide;
                coilSideV = reachSideV;
                loopFresh = true;
                Fits++;
                return;
            }
            // the loop alone from here: its own bend and side, not the reach's
            if (empty && loopFresh) bendFresh = true;
            loopFresh = false;
            float got = Fit(centre, axis, theta, search ? (float?)null : Mathf.Lerp(foundBend, 1f, T.Ease((u - bendFrom) / BendBack)), k * (1f - settle), coilR, up, shrink);
            for (int i = 0; i < 11; i++)
            {
                pathTurn[i] = trunk[i].localRotation;
                float toPath = k * (1f - settle);
                trunk[i].localRotation = Quaternion.Slerp(clipTurn[i], pathTurn[i], toPath);
                if (i > 0) trunk[i].localPosition = Vector3.Lerp(clipPlace[i], trunk[i].localPosition, toPath);
            }
            Fits++;
            if (!empty && u >= 0f) Coil = Mathf.Max(Coil, got);
        }

        // How far off where it goes (`to`, moving at `toV` as it is first asked) the coil's middle is drawn `a` s after the
        // reach began (the zoo's frame): from where it was last drawn reaching, at the pace it had.
        Vector3 Glide(float a, Vector3 to, Vector3 toV, float rate)
        {
            if (glideFor != actionSeen || a <= glideA) return Vector3.zero;
            float s = a - glideA;
            if (offFor != actionSeen)
            {
                offFor = actionSeen;
                // it is drawn a physics step behind and the last frame can lie a step before that (and the caught one's neck
                // is within GrabNeck of it); over a longer frame the device has gone the rest itself
                offAt = Vector3.ClampMagnitude(glideAt - (to - toV * s), 2f * T.ReachV * Time.fixedDeltaTime + (rate > GlideRate ? T.GrabNeck : 0f));
                offV = glideV - toV;
            }
            return (offAt + (offV + rate * offAt) * s) * Mathf.Exp(-rate * s);
        }

        // The caught one's neck where it is drawn, and its pace (the zoo's frame): the line CrabGrip.Neck judges, on the bodies
        // as this frame shows them. False for anyone without a ragdoll's chest and head.
        bool DrawnNeck(Transform frame, ILaunchable one, out Vector3 at, out Vector3 pace)
        {
            at = pace = Vector3.zero;
            if (one != neckOf)
            {
                neckOf = one;
                neckChest = neckHead = null;
                neckBody = null;
                var driver = one is Component c && c != null ? c.GetComponentInParent<ICharacterDriver>() : null;
                Transform hips = driver != null && !(driver is UnityEngine.Object d && d == null) ? driver.FollowTarget : null;
                if (hips != null && hips.parent != null)
                {
                    neckChest = hips.parent.Find("Chest");
                    neckHead = hips.parent.Find("Head");
                    if (neckHead != null) neckBody = neckHead.GetComponent<Rigidbody>();
                }
            }
            if (neckChest == null || neckHead == null) return false;
            Vector3 line = neckHead.position - neckChest.position;
            if (line.sqrMagnitude < 1e-4f) return false;
            at = frame.InverseTransformPoint(neckHead.position - line.normalized * CrabGrip.NeckUnderHead);
            if (neckBody != null && !neckBody.isKinematic) pace = Vector3.ClampMagnitude(frame.InverseTransformVector(neckBody.linearVelocity), 2f * T.ReachV);
            return true;
        }

        // Its neck turned toward the coil's middle by what the trunk would stretch past BowFrom to close round it `theta` deg
        // (`w`: how much of that), before the trunk is fitted.
        void Bow(Vector3 centre, float theta, float coilR, float shrink, float w)
        {
            if (neck == null) return;
            float total = 0f;
            for (int i = 0; i < 10; i++) total += (trunk[i + 1].position - trunk[i].position).magnitude;
            total += (trunk[10].position - trunk[9].position).magnitude * TipOverTrunk10;
            Vector3 at = neck.position, lever = trunk[0].position - at, to = centre - at, axis = Vector3.Cross(lever, to);
            float need = Mathf.Sqrt(Mathf.Max(0f, (centre - trunk[0].position).sqrMagnitude - coilR * coilR)) + theta * Mathf.Deg2Rad * MeanRadius(coilR, shrink, theta);
            float across = axis.magnitude / Mathf.Max(to.magnitude, 1e-3f);   // how fast the root nears it as the neck turns (m a radian)
            float want = 0f;
            if (across > .1f)
            {
                want = Mathf.Max(0f, (need * 1.02f / total - BowFrom) * total / across * Mathf.Rad2Deg);
                bowAxis = elephant.transform.InverseTransformDirection(axis.normalized);
            }
            BowBy(BowMost * (1f - Mathf.Exp(-want / BowMost)) * w);
        }

        // The neck's bow eased toward `want` deg and laid on the clips' neck.
        void BowBy(float want)
        {
            bowPlayed = true;
            if (fitDt > 0f) bow = Mathf.SmoothDamp(bow, want, ref bowSpeed, BowSmooth, BowRate, fitDt);
            if (elephant == null || neck == null || bow < .01f) return;
            neck.rotation = Quaternion.AngleAxis(bow, elephant.transform.TransformDirection(bowAxis)) * neck.rotation;
            Bowed = Mathf.Max(Bowed, bow);
        }

        // The coil's mean radius over the `theta` deg wound (a spiral when it shrinks).
        static float MeanRadius(float coilR, float shrink, float theta)
        {
            const float SpiralTurn = EmptyWrap * Mathf.Deg2Rad;
            return coilR * (1f - (1f - shrink) * Mathf.Min(theta * Mathf.Deg2Rad, SpiralTurn) / (2f * SpiralTurn));
        }

        // The path (rm_motion_elephant.coil_path): from the trunk's root a curve down to the coil's start beside the middle,
        // round it CCW `theta` deg, then straight on; the trunk's bones turned onto it (fit_path). `bend` null: the curve's
        // bend found so the coil gets `theta` of the trunk; else that bend. Returns the wraps it got (degrees).
        // `up` is the coil's axis; `hang` the floor's up the approach hangs by (the same but for the empty upright loop).
        // (`shrink`: the coil's radius after EmptyWrap deg over at its start - a spiral, its radius by the angle wound, so
        // the loop let go unwinds from its inner end; 1 a circle. 12-22 Play: by the share of the turn wound now, a loop
        // let go to a sliver still ran in to 0.4 of its radius - 0.25 m in no angle - and lost it as it reached 0: the trunk's
        // middle 3.7 -> 16 m/s, a bone 2,000 - 4,000 deg/s in a frame)
        float foundBend = 1f;   // the bend the last search found, eased to 1 over BendBack s after it (12-22 Play: the switch to
                                // bend 1 as the unwind began snapped a trunk bone 5 cm in a frame once the coil sat lower,
                                // CoilAbove 0.58; held all through the unwind the trunk's end turned 1,535 deg/s)
        const float BendBack = .2f;
        float foundBendV;
        // which side of the coil the trunk comes in on goes round it at most StartRate rad/s: a coil passing under the trunk's
        // root (someone running at the elephant) flipped it to the other side in a frame, its tip 4,100 deg/s (12-23, a real
        // pawn; in a model of it up to 17,000, now 1,180). The coil's middle, what the catch is judged by, is not moved
        const float StartRate = 6f, StartEase = 30f;   // (easing into that and out of it, 1/s: 12-25, turned about at full rate it threw the trunk's middle)
        float coilSideV;   // how fast that side goes round (deg/s)
        bool loopFresh;     // the last frame was between the reach and the empty loop
        readonly Vector3[] pathPlace = new Vector3[11], boneWay = new Vector3[11];
        readonly float[] boneLong = new float[11];
        Vector3 coilSide;   // that side as last drawn (the elephant's frame)
        float Fit(Vector3 centre, Vector3 up, float theta, float? bend, float k, float coilR, Vector3 hang, float shrink = 1f)
        {
            const float SpiralTurn = EmptyWrap * Mathf.Deg2Rad;
            float mean = MeanRadius(coilR, shrink, theta);
            Vector3 root = trunk[0].position;
            float total = 0f;
            for (int i = 0; i < 10; i++) total += (trunk[i + 1].position - trunk[i].position).magnitude;
            float tip = (trunk[10].position - trunk[9].position).magnitude * TipOverTrunk10;
            total += tip;
            Vector3 away = root - centre;
            away -= Vector3.Dot(away, up) * up;
            float far = away.magnitude;
            if (far < 1e-3f) return 0f;
            away /= far;
            Vector3 side = Vector3.Cross(up, away).normalized;
            // the coil's start where the trunk from its root meets it tangent, acos(r / d) round from the root's side (12-22:
            // at 90 deg the trunk ran r^2 / d farther, and following a runner to the side of its face it fell 5 cm short of
            // the coil); round the floor's up only, so the empty loop held upright before its eyes keeps its start at 90
            float meet = Mathf.Lerp(90f, Mathf.Acos(Mathf.Clamp01(coilR / far)) * Mathf.Rad2Deg, Mathf.Clamp01(Vector3.Dot(up, hang)));
            float meetCos = Mathf.Cos(meet * Mathf.Deg2Rad), meetSin = Mathf.Sin(meet * Mathf.Deg2Rad);
            Vector3 meetSide = meetCos * away + meetSin * side;
            if (!bendFresh)
            {
                Vector3 was = elephant.transform.TransformDirection(coilSide);
                was -= Vector3.Dot(was, up) * up;
                if (was.sqrMagnitude > 1e-6f)
                {
                    float turn = Vector3.SignedAngle(was, meetSide, up), off = -turn, most = StartRate * Mathf.Rad2Deg;
                    T.Settle(ref off, ref coilSideV, 0f, StartEase, Mathf.Max(0f, fitDt));
                    coilSideV = Mathf.Clamp(coilSideV, -most, most);
                    most *= Mathf.Max(0f, fitDt);
                    meetSide = Quaternion.AngleAxis(Mathf.Clamp(turn + off, -most, most), up) * was.normalized;
                }
            }
            else coilSideV = 0f;
            coilSide = elephant.transform.InverseTransformDirection(meetSide);
            away = Vector3.Cross(meetSide, up);   // the coil's way on from its start is -away (tangent)
            side = meetSide;
            Vector3 start = centre + side * coilR;
            // stretched (up to MaxStretch, with the reach) when the coil's start is beyond the trunk at its own length
            float th = theta * Mathf.Deg2Rad, need = (start - root).magnitude + th * mean;
            float stretch = Mathf.Lerp(1f, Mathf.Clamp(need / total * 1.02f, 1f, MaxStretch), k);
            if (stretch > 1.0001f)
            {
                for (int i = 1; i < 11; i++) trunk[i].localPosition *= stretch;
                total *= stretch;
                tip *= stretch;
            }
            Stretched = Mathf.Max(Stretched, stretch);
            float coilLength = th * mean;
            float lo = .05f, hi = 4f;
            if (bend == null)
            {
                for (int n = 0; n < 30; n++)
                {
                    float mid = (lo + hi) * .5f;
                    if (Approach(root, start, away, hang, mid) < total - coilLength) lo = mid;
                    else hi = mid;
                }
                // eased toward the bend that fits: near straight the trunk's sag grows as the root of its slack, and a reach at
                // the edge of its length threw the trunk's middle 15 cm in a frame (12-22 Play, following a runner: trunk_05
                // 2.6 -> 10.2 -> 2.1 m/s; at an even 6 a second, till 12-25, it stopped dead: 1 -> 3.6 m/s in a frame of 120);
                // what the eased bend leaves over goes to the coil
                float found = (lo + hi) * .5f;
                if (bendFresh) { foundBend = found; foundBendV = 0f; }
                else if (fitDt > 0f) T.Settle(ref foundBend, ref foundBendV, found, BendRate, fitDt);
                bendFresh = false;
                Approach(root, start, away, hang, foundBend);
            }
            else Approach(root, start, away, hang, bend.Value);
            float approachLength = Length(approach);
            float left = total - approachLength;
            if (left < coilLength) th = Mathf.Max(0f, left / mean);
            if (bend == null && Mathf.Max(0f, approachLength - total) * k > Miss)
            {
                Miss = Mathf.Max(0f, approachLength - total) * k;
                Vector3 rc = root - centre, lc = elephant.transform.InverseTransformPoint(centre);
                float down = Vector3.Dot(rc, hang);
                MissWhere = " (" + elephant.Doing + ": the coil's middle " + (rc - down * hang).magnitude.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                            + " m from its root flat, " + down.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " under it; "
                            + lc.z.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " ahead of its middle, "
                            + lc.x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " to its side)";
            }
            path.Clear();
            path.AddRange(approach);
            int steps = Mathf.Max(2, (int)(th * Mathf.Rad2Deg / 6f));
            for (int i = 1; i <= steps; i++)
            {
                float a = th * i / steps, r = coilR * (1f - (1f - shrink) * Mathf.Min(a / SpiralTurn, 1f));
                path.Add(centre + (Mathf.Cos(a) * side - Mathf.Sin(a) * away) * r + up * (.05f * a / (2f * Mathf.PI)));
            }
            Vector3 last = -Mathf.Sin(th) * side - Mathf.Cos(th) * away;
            path.Add(path[path.Count - 1] + last * Mathf.Max(.05f, total));
            // each bone turned (no twist) the way its own length of the path goes, from end to end (12-25: turned from its head
            // to its end's place on the path, the ends ran ahead of a curled path, a little more each bone, until a bone
            // overshot its place and folded back: 2,507 deg/s in a frame, holding someone up close before it; from its head to
            // the next point a bone's length off, it leapt over the path's bend, 19 m/s). What a straight bone cuts off the
            // bends on the way (`give`) is led in along the way there, so the coil starts where it should
            for (int i = 0; i < 11; i++) boneLong[i] = i < 10 ? (trunk[i + 1].position - trunk[i].position).magnitude : tip;
            // (as far as the last bone before that: the one that turns into the coil cuts its corner and always will)
            Vector3 give = Vector3.zero;
            float upTo = approachLength - total / 11f;
            for (int pass = 0; pass < 4; pass++)
            {
                float s = 0f;
                Vector3 to = root, off = Vector3.zero, cut = Vector3.zero, from = path[0];
                bool met = false;
                for (int i = 0; i < 11; i++)
                {
                    s += boneLong[i];
                    Vector3 on = PointAt(path, s), end = on + give * Mathf.SmoothStep(0f, 1f, s / approachLength), way = end - from;
                    from = end;
                    boneWay[i] = way.sqrMagnitude > 1e-8f || i == 0 ? way.normalized : boneWay[i - 1];
                    to += boneWay[i] * boneLong[i];
                    Vector3 offWas = off;
                    off = on - to;
                    if (met || s < upTo) continue;
                    met = true;
                    cut = Vector3.Lerp(offWas, off, 1f - (s - upTo) / boneLong[i]);
                }
                give += met ? cut : off;
            }
            for (int i = 0; i < 11; i++)
            {
                Transform b = trunk[i];
                Vector3 cur = i < 10 ? trunk[i + 1].position - b.position : b.TransformDirection(tipAxis);
                if (cur.sqrMagnitude < 1e-10f || boneWay[i].sqrMagnitude < .5f) continue;
                b.rotation = Quaternion.FromToRotation(cur, boneWay[i]) * b.rotation;
            }
            return th * Mathf.Rad2Deg;
        }

        // The curve from the root to the coil's start (a cubic, its bend `b`), into `approach`; returns its length.
        float Approach(Vector3 root, Vector3 start, Vector3 away, Vector3 up, float b)
        {
            Vector3 p1 = root - up * (.75f * b) - away * (.15f * b), p2 = start + away * (.55f * b) + up * (.25f * b);
            approach.Clear();
            for (int i = 0; i <= Arc; i++)
            {
                float u = (float)i / Arc, a = 1f - u;
                approach.Add(root * (a * a * a) + p1 * (3f * a * a * u) + p2 * (3f * a * u * u) + start * (u * u * u));
            }
            return Length(approach);
        }

        static float Length(List<Vector3> pts)
        {
            float l = 0f;
            for (int i = 1; i < pts.Count; i++) l += (pts[i] - pts[i - 1]).magnitude;
            return l;
        }

        static Vector3 PointAt(List<Vector3> pts, float s)
        {
            float acc = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                float l = (pts[i] - pts[i - 1]).magnitude;
                if (acc + l >= s && l > 1e-9f) return Vector3.Lerp(pts[i - 1], pts[i], (s - acc) / l);
                acc += l;
            }
            Vector3 d = (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized;
            return pts[pts.Count - 1] + d * (s - acc);
        }

        bool Build()
        {
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            graph = PlayableGraph.Create("RM elephant " + seed);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "elephant", animator);
            mixer = AnimationMixerPlayable.Create(graph, 4);
            idle = AnimationClipPlayable.Create(graph, clips[IdleClip]);
            graze = AnimationClipPlayable.Create(graph, clips[GrazeClip]);
            grab = AnimationClipPlayable.Create(graph, clips[GrabClip]);
            miss = AnimationClipPlayable.Create(graph, clips[MissClip]);
            var all = new[] { idle, graze, grab, miss };
            for (int i = 0; i < all.Length; i++)
            {
                all[i].SetApplyFootIK(false);
                graph.Connect(all[i], 0, mixer, i);
                mixer.SetInputWeight(i, i == 0 ? 1f : 0f);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
            return true;
        }
    }
}
