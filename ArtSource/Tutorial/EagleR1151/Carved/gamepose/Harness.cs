// Runs the game's own pose code (Assets/Scripts/Gameplay/EagleBody*.cs) without Unity on the third royal eagle's bones and writes what each bone
// does: h.exe <folder> reads <folder>/skel.txt (skel.py), writes out.json (each bone's turn from rest and its place) and meta.txt (the body's lift,
// pitch, roll, way ahead); h.exe <folder> film.json writes the film's frames instead (Film.cs). The poses' numbers are copies of YardEagle's, CourseEagleBird's and TutorialIntro's: change them here with those.
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Text; using UnityEngine; using ChessFight.Gameplay;
static partial class H
{
    static Transform root; static readonly List<Transform> bones = new List<Transform>(); static readonly Dictionary<string, Quaternion> rest = new Dictionary<string, Quaternion>();
    static EagleBody eagle; static StringBuilder o = new StringBuilder(); static bool first = true;
    static string F(float v) => v.ToString("0.######", CultureInfo.InvariantCulture);
    static void Out(string name)
    {
        // each bone's turn from rest and place, in the root's space
        o.Append(first ? "{" : ",\n").Append('"').Append(name).Append("\":{"); first = false; bool f = true;
        Quaternion back = Quaternion.Inverse(root.rotation);
        foreach (var b in bones)
        {
            var q = back * b.rotation * Quaternion.Inverse(rest[b.name]); var p = root.InverseTransformPoint(b.position);
            o.Append(f ? "" : ",").Append('"').Append(b.name).Append("\":["); f = false;
            o.Append(F(q.x)).Append(',').Append(F(q.y)).Append(',').Append(F(q.z)).Append(',').Append(F(q.w)).Append(',').Append(F(p.x)).Append(',').Append(F(p.y)).Append(',').Append(F(p.z)).Append(']');
        }
        o.Append('}');
    }
    static void Step(float dt) { Time.deltaTime = dt; Time.time += dt; }
    static void Main(string[] a)
    {
        string folder = a[0];
        var rnd = new System.Random(3);
        root = new Transform("TU_Eagle", null);
        var rig = new Transform("TU_Eagle_Rig", root) { localRotation = Quaternion.AngleAxis(-31f, new Vector3(.3f, .8f, .1f)) };
        var by = new Dictionary<string, Transform>();
        foreach (var line in File.ReadAllLines(Path.Combine(folder, "skel.txt")))
        {
            var w = line.Split(' '); var t = new Transform(w[0], w[1] == "-" ? rig : by[w[1]]); by[w[0]] = t; bones.Add(t);
            t.rotation = Quaternion.AngleAxis((float)rnd.NextDouble() * 360f, new Vector3((float)rnd.NextDouble() - .5f, (float)rnd.NextDouble() - .5f, (float)rnd.NextDouble() - .5f));
            t.position = new Vector3(float.Parse(w[2], CultureInfo.InvariantCulture), float.Parse(w[3], CultureInfo.InvariantCulture), float.Parse(w[4], CultureInfo.InvariantCulture));
            rest[w[0]] = t.rotation;
        }
        eagle = new EagleBody(root);
        Console.WriteLine("whole " + eagle.Whole + " face " + eagle.HasFace);
        if (a.Length > 1) { Film(Path.Combine(folder, a[1])); return; }
        var at = new Vector3(3f, 7f, -2f);
        // --- against pose.py: no lag (a long frame), eyes still
        void Still(string name, EagleBody.Bird b) { Step(.1f); for (int i = 0; i < 60; i++) { Step(.1f); eagle.Apply(at, 40f, 0f, 0f, b); } Out(name); }
        EagleBody.Bird B(bool legs = true) { var b = new EagleBody.Bird(); EagleBody.Glide(ref b, 0f); if (legs) EagleBody.Legs(ref b, EagleBody.Tucked, EagleBody.Tucked, 0f); b.toes = 35f; return b; }
        Still("glide", B());
        foreach (int p in new[] { 10, 28, 45, 65, 85 }) { var b = B(); EagleBody.Beat(ref b, p * .01f, 1f, 6f, 31f, out _, out _); Still("beat" + p, b); }
        foreach (int x in new[] { 30, 60, 100 }) { var b = B(); EagleBody.Fold(ref b, x * .01f); Still("fold" + x, b); }
        { var b = B(); b.neckYaw = 40f; b.neckPitch = 25f; b.headYaw = -12f; b.headPitch = 8f; b.headRoll = 9f; b.tailPitch = 20f; b.tailYaw = 9f; b.tailRoll = -11f; b.jaw = 12f; b.crest = 9f; b.breath = 3f; Still("neck", b); }
        // --- pictures: standing, its gestures and moods (YardEagle.PosePerched's numbers)
        void Perch(string name, EagleGesture g, float when, EagleMood mood, float look, float down, float rouse = 0f)
        {
            eagle.Mood = mood; eagle.StopGesture();
            for (int i = 0; i < 40; i++) { Step(1f / 30f); PerchPose(look, down, 0f); }
            eagle.Play(g); float t0 = Time.time;
            while (Time.time - t0 < when) { Step(1f / 60f); PerchPose(look, down, rouse); }
            if (g == EagleGesture.None && when == 0f) PerchPose(look, down, rouse);
            Out(name);
        }
        void PerchPose(float look, float down, float rouse)
        {
            var b = new EagleBody.Bird(); EagleBody.Glide(ref b, 0f); EagleBody.Fold(ref b, 1f);
            b.raiseL += rouse * 24f; b.raiseR += rouse * 24f; b.elbow += rouse * 20f; b.handSweep -= rouse * 24f; b.tailSpread += rouse * 3f;
            EagleBody.Legs(ref b, EagleBody.Standing, EagleBody.Squatting, 0f); b.stand = Hold; b.ground = Vector3.up * -EagleBody.StandHeight;
            b.neckPitch = 24f + down * .35f - 10f * rouse; b.neckYaw = look * .8f; b.headYaw = look * .2f; b.headPitch = down * .25f; b.tailPitch = 4f - 6f * rouse;
            float lift = 0f, pitch = -30f, roll = 0f; eagle.AddGesture(ref b, ref lift, ref pitch, ref roll);
            root.localPosition = Vector3.zero; eagle.Apply(Vector3.up * lift, 0f, pitch, roll, b);
            Lift = lift; Pitch = pitch; Roll = roll;
        }
        void Say(string name) => meta.Append(name + " " + F(Lift) + " " + F(Pitch) + " " + F(Roll) + " " + F(Fwd) + "\n");
        void P1(string n, EagleGesture g, float w, EagleMood m = EagleMood.Calm, float look = 0f, float down = 0f, float rouse = 0f) { Perch(n, g, w, m, look, down, rouse); Say(n); }
        P1("stand", EagleGesture.None, 0f); P1("rouse", EagleGesture.None, .3f, EagleMood.Calm, 0f, 0f, 1f);
        P1("greet1", EagleGesture.Greet, .75f, EagleMood.Calm, 20f, 10f); P1("greet2", EagleGesture.Greet, 1.1f, EagleMood.Calm, 20f, 10f);
        P1("refuse", EagleGesture.Refuse, .55f, EagleMood.Calm, 20f, 10f); P1("dance1", EagleGesture.Dance, 1.25f); P1("dance2", EagleGesture.Dance, 1.75f);
        P1("droop", EagleGesture.Droop, 1.5f, EagleMood.Calm, 10f, 20f); P1("flare", EagleGesture.Flare, 1.1f);
        P1("doze", EagleGesture.None, 1.2f, EagleMood.Sleepy, 0f, 28f); P1("dazed", EagleGesture.None, .8f, EagleMood.Dazed); P1("keen", EagleGesture.None, .8f, EagleMood.Keen); P1("look75", EagleGesture.None, .5f, EagleMood.Calm, 75f, 30f);
        // --- pictures: in the air
        foreach (EagleMood m in new[] { EagleMood.Calm, EagleMood.Keen, EagleMood.Happy, EagleMood.Angry, EagleMood.Surprised, EagleMood.Displeased, EagleMood.Sleepy, EagleMood.Sorry, EagleMood.Dazed, EagleMood.Wink })
            P1("m_" + m.ToString().ToLowerInvariant(), EagleGesture.None, .9f, m, -24f, 0f);
        void Air(string name, float pitch, float roll, Action<int> each, EagleMood mood, Func<float, EagleBody.Bird> pose, float secs)
        {
            eagle.StopGesture(); eagle.Mood = mood; float t0 = Time.time;
            while (Time.time - t0 < secs) { Step(1f / 60f); eagle.Apply(Vector3.zero, 0f, pitch, roll, pose(Time.time - t0)); }
            Lift = 0f; Pitch = pitch; Roll = roll; Out(name); Say(name);
        }
        Air("dive", 24f, 0f, null, EagleMood.Keen, t => { var b = B(); EagleBody.Tuck(ref b, .78f); b.neckPitch = -20f; b.headPitch = 6f; return b; }, 1.2f);
        Air("dive50", 14f, 0f, null, EagleMood.Keen, t => { var b = B(); EagleBody.Tuck(ref b, .35f); b.neckPitch = -12f; return b; }, 1.2f);
        Air("divecry", 24f, 0f, null, EagleMood.Angry, t => { var b = B(); EagleBody.Tuck(ref b, .78f); b.neckPitch = -43f; b.headPitch = -6f; return b; }, 1.2f);
        Air("climb", -24f, 0f, null, EagleMood.Calm, t => { var b = B(); EagleBody.Beat(ref b, t * 1.6f, 1f, 12f, 40f, out _, out _); b.neckPitch = 20f; b.tailPitch = 12f; return b; }, 1.33f);
        for (int k = 0; k < 4; k++)
        {
            float end = 1.3f + k * .1f;
            Air("brake" + k, -32f, 0f, null, EagleMood.Calm, t => { var b = B(false); EagleBody.Beat(ref b, t * 2.4f, 1f, 24f, 44f, out _, out _); b.sweep -= 6f; b.twist -= 9f; EagleBody.Legs(ref b, EagleBody.Reaching, EagleBody.Reaching, 0f); b.toes = -14f; b.tailPitch = 44f; b.neckPitch = 27f; return b; }, end);
        }
        Air("bank", 0f, 40f, null, EagleMood.Calm, t => { var b = B(); b.sweepL += 11f; b.sweepR -= 3f; b.elbowL -= 13f; b.handSweepL += 15f; b.raiseL -= 5f; b.raiseR += 5f; b.twistL += 4f; b.headRoll = -26f; b.neckYaw = -26f; b.headYaw = -8f; b.tailRoll = -18f; b.tailYaw = -13f; return b; }, 1.2f);
        Air("snatch", -10f, 0f, null, EagleMood.Keen, t => { var b = B(false); b.Legs(26f, -18f, -34f); b.toes = -18f; b.neckPitch = 8f; return b; }, 1f);
        Air("clutch", -10f, 0f, null, EagleMood.Happy, t => { var b = B(false); b.Legs(20f, -30f, 34f); b.toes = 46f; b.neckPitch = 8f; return b; }, 1f);
        // --- the opening: getting up off its belly, the crouch and the leap (TutorialIntro.Pose's numbers)
        {
            float Smooth(float x0, float x1, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(x0, x1, x));
            float Window(float x, float x0, float x1, float fade) => Smooth(x0 - fade, x0, x) * (1f - Smooth(x1, x1 + fade, x));
            void Lg(ref EagleBody.Bird b, Vector3 p, Vector3 q, float w) => EagleBody.Legs(ref b, p, q, w);
            var trailing = new Vector3(-62f, -8f, -35f); var pushing = new Vector3(-30f, -5f, -40f);
            const float Dazed = 2.5f, Rise = 1.6f, Belly = .5f, Squat = .64f, StandH = .84f, crouch = .34f, Leave = 3.4f;
            eagle.StopGesture(); eagle.Mood = EagleMood.Calm;
            for (int k = 0; k <= 60; k++)
            {
                float s = Dazed - .4f + k / 30f; if (s > Dazed + Rise) break;
                var b = new EagleBody.Bird(); EagleBody.Glide(ref b, 0f); b.ground = Vector3.up * -StandH;
                float up01 = Smooth(Dazed + .1f, Dazed + .8f, s), folded = Smooth(Dazed + .6f, Dazed + 1.2f, s), gather = Smooth(Dazed - .25f, Dazed + .2f, s), push = Window(s, Dazed - .05f, Dazed + .5f, .2f);
                float y = Mathf.Lerp(Belly, StandH, up01) - StandH, pitch = Mathf.Lerp(28f, -36f, up01);
                b.raiseL = -9f - 14f * push; b.raiseR = -8f - 14f * push; b.sweep = 18f; b.elbow = -30f - 20f * push; b.handSweep = 34f + 20f * push; b.twist = 4f; b.handRaiseL = -5f; b.handRaiseR = -4f;
                EagleBody.Fold(ref b, folded); Lg(ref b, trailing, EagleBody.Squatting, gather); Lg(ref b, new Vector3(b.thighL, b.shankL, b.footL), EagleBody.Standing, up01);
                b.stand = Hold * gather; b.toes = 24f * (1f - gather); b.neckPitch = -14f * (1f - up01) + 24f * up01; b.tailPitch = 6f - 2f * up01;
                Step(1f / 30f); root.localPosition = Vector3.zero; Fwd = 0f; Lift = y; Pitch = pitch; Roll = 0f; eagle.Apply(Vector3.up * y, 0f, pitch, 0f, b); Out("up" + k); Say("up" + k);
            }
            Vector3 p1 = new Vector3(1.5f, 4.5f, 5f), p2 = new Vector3(22f, 17f, 26f), p3 = new Vector3(64f, 36f, 74f);
            for (int k = 0; k <= 30; k++)
            {
                float s = k / 30f, open = Smooth(0f, crouch, s), fly = Mathf.Max(0f, s - crouch), u = Mathf.Clamp01(fly / (Leave - crouch)), e = u * u * (1.7f - .7f * u), i = 1f - e;
                Vector3 pos = p1 * (3f * i * i * e) + p2 * (3f * i * e * e) + p3 * (e * e * e);
                float airborne = Smooth(0f, .25f, fly); pos.y -= (StandH - Squat) * open * (1f - airborne);
                var b = new EagleBody.Bird(); EagleBody.Glide(ref b, 0f); b.ground = Vector3.up * -StandH;
                EagleBody.Fold(ref b, 1f - open); b.raiseL = b.raiseR = Mathf.Lerp(b.raiseL, 58f, open); b.handRaiseL = b.handRaiseR = Mathf.Lerp(b.handRaiseL, 14f, open);
                EagleBody.Beat(ref b, fly * 2.7f - .16f * fly * fly, airborne, 10f, Mathf.Lerp(48f, 36f, u), out float rise, out float kick); pos += Vector3.up * rise * airborne;
                float pitch = Mathf.Lerp(-36f, -16f, open) * (1f - airborne) + (kick - 20f * (1f - u)) * airborne;
                Lg(ref b, EagleBody.Standing, EagleBody.Squatting, open); Lg(ref b, new Vector3(b.thighL, b.shankL, b.footL), pushing, Smooth(0f, .16f, fly)); Lg(ref b, new Vector3(b.thighL, b.shankL, b.footL), EagleBody.Tucked, Smooth(.35f, 1.1f, fly));
                b.stand = Hold * (1f - Smooth(Off0, Off1, fly)); b.toes = 14f * Smooth(0f, .5f, fly); b.neckPitch = -pitch * .8f; b.tailPitch = Mathf.Lerp(4f, 30f, open) * (1f - airborne);
                Step(1f / 30f); root.localPosition = Vector3.zero; Fwd = pos.z; Lift = pos.y; Pitch = pitch; Roll = 0f; eagle.Apply(pos, 0f, pitch, 0f, b); Out("off" + k); Say("off" + k);
            }
        }
        // --- the take-off (YardEagle.PoseTakeOff's numbers): crouch .18 s, leap .55 s
        {
            var trailing = new Vector3(-14f, -8f, -34f);
            float phase = 0f, y = 0f, vy = LeapUp, z = 0f;
            for (int i = 0; i < 40; i++) { Step(1f / 30f); PerchPose(0f, 0f, 0f); }
            for (int k = 0; k <= 26; k++)
            {
                float since = k / 60f, crouch = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / .18f)), leap = Mathf.Clamp01((since - .18f) / .55f);
                var b = new EagleBody.Bird(); EagleBody.Glide(ref b, 0f); b.ground = Vector3.up * -EagleBody.StandHeight;
                float pitch, drop, rise = 0f;
                if (leap <= 0f)
                {
                    EagleBody.Fold(ref b, 1f - 0.85f * crouch); b.raiseL = b.raiseR = Mathf.Lerp(b.raiseL, 46f, crouch); b.handRaiseL = b.handRaiseR = Mathf.Lerp(b.handRaiseL, 12f, crouch);
                    EagleBody.Legs(ref b, EagleBody.Standing, EagleBody.Squatting, crouch); b.stand = Hold; pitch = Mathf.Lerp(-30f, -14f, crouch); drop = .2f * crouch; b.spread = 5f * crouch;
                    b.neckPitch = Mathf.Lerp(24f, 4f, crouch); b.tailPitch = Mathf.Lerp(4f, 26f, crouch);
                }
                else
                {
                    phase += 2.7f / 60f; vy = Mathf.MoveTowards(vy, 2f, 4f / 60f); y += vy / 60f; z += LeapSpeed / 60f;
                    EagleBody.Beat(ref b, phase, 1f, 14f, 50f, out rise, out float kick);
                    float push = Mathf.Clamp01(leap / 0.22f), draw = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, leap));
                    var legs = Vector3.Lerp(Vector3.Lerp(EagleBody.Squatting, trailing, push), EagleBody.Tucked, draw); b.Legs(legs.x, legs.y, legs.z);
                    b.stand = Hold * (1f - push); b.toes = 14f * Mathf.Max(draw, .6f * push); pitch = Mathf.Lerp(-26f, -8f, Mathf.SmoothStep(0f, 1f, leap)) + kick * 1.5f; drop = .2f * (1f - push);
                    b.neckPitch = -pitch * .7f; b.tailPitch = Mathf.Lerp(30f, 8f, leap);
                }
                Step(1f / 60f); root.localPosition = Vector3.zero; Fwd = z; Lift = y + rise - drop; Pitch = pitch; Roll = 0f; eagle.Apply(Vector3.up * Lift + Vector3.forward * z, 0f, pitch, 0f, b);
                Out("take" + k); Say("take" + k);
            }
        }
        o.Append("}\n"); File.WriteAllText(Path.Combine(folder, "out.json"), o.ToString()); File.WriteAllText(Path.Combine(folder, "meta.txt"), meta.ToString());
        Console.WriteLine("tips " + F(eagle.WingTip(true).x) + " seat " + F(eagle.Seat(0f).y));
    }
    static float Lift, Pitch, Roll, Fwd; const float Hold = 1f, Off0 = 0f, Off1 = .12f; const float LeapUp = 4.5f, LeapSpeed = 2.5f; static readonly StringBuilder meta = new StringBuilder();
}
