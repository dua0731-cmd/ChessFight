// The eagle's bones as the game's own pose code turns them, without Unity: h.exe <folder> reads <folder>/skel.txt (skel.py) and writes poses.json (single poses
// for pictures, and plain ones with their numbers for compare.py), film.json (a flight in the yard) and intro.json (the tutorial's opening). A bone is written as
// its turn from rest, its place and how long it is drawn, all in the world.
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Text; using ChessFight.Gameplay; using ChessFight.PawnRush; using ChessFight.RagdollLab; using UnityEngine;
public sealed class Skeleton
{
    public readonly Transform Root; readonly SkinnedMeshRenderer skin; readonly List<Transform> bones = new List<Transform>(); readonly Dictionary<string, Quaternion> rest = new Dictionary<string, Quaternion>();
    static string F(float v) => v.ToString("0.######", CultureInfo.InvariantCulture); static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    public Skeleton(string file)
    {
        // (hung under a turned node, every bone rolled about its own length by chance, as an importer might leave them)
        var rnd = new System.Random(3); Root = new Transform("TU_Eagle", null); var rig = new Transform("TU_Eagle_Rig", Root) { localRotation = Quaternion.AngleAxis(-90f, Vector3.right) }; var by = new Dictionary<string, Transform>();
        skin = new SkinnedMeshRenderer { transform = Root, sharedMesh = new Mesh { shapes = new[] { "Pad_L", "Pad_R" } } }; Root.parts.Add(skin);
        foreach (var line in File.ReadAllLines(file))
        {
            var w = line.Split(' '); var t = new Transform(w[0], w[1] == "-" ? rig : by[w[1]]); by[w[0]] = t; bones.Add(t); var d = new Vector3(N(w[5]), N(w[6]), N(w[7]));
            var side = Vector3.Cross(d, Mathf.Abs(d.y) < .9f ? Vector3.up : Vector3.right).normalized; t.rotation = Quaternion.AngleAxis((float)rnd.NextDouble() * 360f, d) * Quaternion.LookRotation(side, d); t.position = new Vector3(N(w[2]), N(w[3]), N(w[4])); rest[w[0]] = t.rotation;
        }
    }
    public void Write(StringBuilder o, string name, string more = "")
    {
        o.Append(o.Length < 3 ? "" : ",\n").Append('"').Append(name).Append("\":{").Append(more).Append("\"pads\":[" + F(skin.weights[0]) + "," + F(skin.weights[1]) + "],\"bones\":{"); bool f = true;
        foreach (var b in bones)
        {
            var q = b.rotation * Quaternion.Inverse(rest[b.name]); var p = b.position; o.Append(f ? "" : ",").Append('"').Append(b.name).Append("\":["); f = false;
            foreach (float v in new[] { q.x, q.y, q.z, q.w, p.x, p.y, p.z }) o.Append(F(v)).Append(','); o.Append(F(b.localScale.y)).Append(']');
        }
        o.Append("}}");
    }
    public static string Numbers(in EagleBody.Bird b)
    {
        var o = new StringBuilder("\"b\":{"); bool f = true; object box = b;
        foreach (var x in typeof(EagleBody.Bird).GetFields()) if (x.FieldType == typeof(float)) { o.Append(f ? "" : ",").Append('"').Append(x.Name).Append("\":").Append(F((float)x.GetValue(box))); f = false; }
        return o.Append("},").ToString();
    }
}
static class H
{
    static void Main(string[] a)
    {
        string dir = a[0]; Skeleton New() => new Skeleton(Path.Combine(dir, "skel.txt")); void Save(string name, StringBuilder o) => File.WriteAllText(Path.Combine(dir, name), o.Append("}\n").ToString());
        var o1 = new StringBuilder("{"); Plain(New(), o1); YardEagle.Poses(New(), o1); Course(New(), o1); Save("poses.json", o1);
        if (a.Length > 1 && a[1] == "answers") { var o4 = new StringBuilder("{"); YardEagle.Answers(New(), o4); Save("answers.json", o4); }
        else if (a.Length > 1) { var o2 = new StringBuilder("{"); YardEagle.Film(New(), o2); Save("film.json", o2); var s = New(); var o3 = new StringBuilder("{"); TutorialIntro.Play(new EagleBody(s.Root), 24, (k, t, r) => s.Write(o3, "i" + k, "\"t\":" + t.ToString(CultureInfo.InvariantCulture) + ",\"r\":[" + string.Join(",", Array.ConvertAll(r, x => x.ToString("0.####", CultureInfo.InvariantCulture))) + "],")); Save("intro.json", o3); }
    }
    // Poses asked for by plain numbers, held until nothing lags any more: compare.py holds them against pose2.py.
    static void Plain(Skeleton s, StringBuilder o)
    {
        var eagle = new EagleBody(s.Root); Console.WriteLine("whole " + eagle.Whole + ", face " + eagle.HasFace);
        void Still(string name, EagleBody.Bird b) { for (int i = 0; i < 60; i++) { Time.deltaTime = .1f; Time.time += .1f; eagle.Apply(new Vector3(3f, 7f, -2f), 40f, 0f, 0f, b); } eagle.Apply(Vector3.zero, 0f, 0f, 0f, b); s.Write(o, name, Skeleton.Numbers(b)); }
        EagleBody.Bird B() { var b = new EagleBody.Bird(); EagleBody.Glide(ref b, 0f); EagleBody.Legs(ref b, EagleBody.Tucked, EagleBody.Tucked, 0f); b.toes = 24f; return b; }
        Still("=glide", B()); foreach (int p in new[] { 10, 28, 45, 65, 85 }) { var b = B(); EagleBody.Beat(ref b, p * .01f, 1f, 6f, 31f, out _, out _); Still("=beat" + p, b); }
        foreach (int x in new[] { 30, 60, 100 }) { var b = B(); EagleBody.Fold(ref b, x * .01f); Still("=fold" + x, b); }
        foreach (int x in new[] { 40, 78 }) { var b = B(); EagleBody.Tuck(ref b, x * .01f); Still("=tuck" + x, b); }
        { var b = B(); EagleBody.Fold(ref b, 1f); EagleBody.Unfold(ref b, false, 1f, 34f, .86f); EagleBody.Unfold(ref b, true, 1f, 20f, .5f); b.spread = 6f; Still("=unfold", b); }
        { var b = B(); b.sweepR = 11f; b.sweepL = -3f; b.elbowR = -13f; b.handSweepR = 15f; b.raiseR -= 5f; b.raiseL += 5f; b.twistR = 4f; b.handTwist = 7f; b.elbowRaise = 5f; Still("=turn", b); }
        { var b = B(); b.neckYaw = 40f; b.neckPitch = 25f; b.headYaw = -12f; b.headPitch = 18f; b.headRoll = 9f; b.tailPitch = 20f; b.tailYaw = 9f; b.tailRoll = -11f; b.jaw = 12f; b.crest = 9f; b.breath = 3f; b.Legs(20f, -40f, 12f); Still("=neck", b); }
        // Its faces, each until it is all there, and the slow glare on its way (nothing by chance: no darting eyes, no blink of its own).
        UnityEngine.Random.still = true; { var b = B(); EagleBody.Fold(ref b, 1f); b.crest = 0f; foreach (EagleMood m in Enum.GetValues(typeof(EagleMood))) { eagle.Mood = m; Still("=face_" + m.ToString().ToLowerInvariant(), b); }
            eagle.Mood = EagleMood.Calm; Still("=face_calm_again", b); float from = Time.time; eagle.Glare(30f); for (int i = 0; i <= 420; i++) { if (i % 30 == 0) { eagle.Apply(Vector3.zero, 0f, 0f, 0f, b); s.Write(o, "=glare_" + (Time.time - from).ToString("0.0000", CultureInfo.InvariantCulture), Skeleton.Numbers(b)); } Time.deltaTime = 1f / 60f; Time.time += 1f / 60f; eagle.Apply(Vector3.zero, 0f, 0f, 0f, b); }
            eagle.Show(EagleMood.Calm, 0f); Still("=face_calm_after", b); } UnityEngine.Random.still = false;
        Console.WriteLine("tips " + eagle.WingTip(true).x + " " + eagle.WingTip(false).x + ", head " + eagle.Head.y + " " + eagle.Head.z + ", seat " + eagle.Seat(0f).y + " " + eagle.Seat(0f).z);
    }
    // The course eagle: waiting with its legs down, and flying off with a pawn on them.
    static void Course(Skeleton s, StringBuilder o)
    {
        var bird = CourseEagleBird.On(s.Root); Console.WriteLine("course talon " + bird.Talons); var pos = Vector3.zero; var ahead = Vector3.forward;
        void Go(float secs, Vector3 vel, bool carrying) { for (float t = 0f; t < secs; t += 1f / 60f) { Time.deltaTime = 1f / 60f; Time.time += 1f / 60f; pos += vel / 60f; bird.Fly(pos, vel, ahead, carrying, 1f, 1f / 60f); } }
        bird.Prime(Vector3.zero, ahead); Go(3f, Vector3.zero, false); for (int i = 0; i < 4; i++) { Go(.12f, Vector3.zero, false); s.Write(o, "wait" + i); }
        Go(.6f, new Vector3(0f, 1.2f, .4f), true); s.Write(o, "lift"); Go(3f, new Vector3(0f, .6f, 5.5f), true); for (int i = 0; i < 4; i++) { Go(.12f, new Vector3(0f, 0f, 5.5f), true); s.Write(o, "carry" + i); }
    }
}
namespace ChessFight.RagdollLab
{
    public sealed partial class YardEagle
    {
        const float Dt = 1f / 60f; float t0;
        YardEagle(Transform root) { rig = new EagleRig(root); pos = standsAt + Vector3.up * EagleBody.StandHeight; face = Vector3.forward; settleAt = Time.time - 10f; }
        void Tick(float dt) { Time.deltaTime = dt; Time.time += dt; Pose(dt); }
        // The eagle's head held to one side (0: ahead) as when it looks at something there.
        void LookAt(float right, float down) { lookWantYaw = right; lookWantPitch = down; lookNextAt = Time.time + 9f; }

        public static void Poses(Skeleton s, StringBuilder o)
        {
            var e = new YardEagle(s.Root); void Out(string name) => s.Write(o, name);
            void Hold(float secs, Action each = null) { for (float t = 0f; t < secs; t += Dt) { each?.Invoke(); e.Tick(Dt); } }
            void Stand(string name, float right = 0f, float down = 0f, float secs = 1.5f) { e.Now = Mode.Perched; e.pos = Vector3.up * EagleBody.StandHeight; e.yaw = 0f; e.settleAt = Time.time - 10f; e.idleSeed = 3f - Time.time; e.quietFor = 0f; Hold(secs, () => e.LookAt(right, down)); if (name != null) Out(name); }
            Stand("stand"); Stand("look75", 75f, 0f); Stand("lookdown", -30f, 35f); Stand("lookup", 35f, -25f);
            e.Now = Mode.Boarding; for (int i = 0; i <= 33; i++) { e.board = i / 33f; e.Tick(Dt); } Out("board"); e.board = 0f; Stand(null);
            e.idleSeed = 9f * 5f + .1f - Time.time; Hold(.45f); Out("rouse"); Stand(null);
            void Gesture(string name, EagleGesture g, params float[] at) { Stand(null, 20f, 10f); e.rig.Play(g); float t = 0f; int k = 0; foreach (float x in at) { while (t < x) { e.LookAt(20f, 10f); e.Tick(Dt); t += Dt; } Out(name + k++); } Hold(5f); }
            Gesture("greet", EagleGesture.Greet, .5f, .75f, 1f, 1.25f); Gesture("refuse", EagleGesture.Refuse, .5f, .7f); Gesture("dance", EagleGesture.Dance, 1f, 1.25f, 1.5f, 1.75f); Gesture("droop", EagleGesture.Droop, 1.5f); Gesture("flare", EagleGesture.Flare, .6f, .9f, 1.2f);
            Stand(null); e.doze = 1f; e.quietFor = 100f; Hold(2.5f, () => e.quietFor = 100f); Out("doze"); e.doze = 0f; Stand(null);
            // the leap
            e.Now = Mode.TakeOff; e.modeAt = Time.time; e.beatPhase = 0f; e.vy = 4.5f; e.speed = 2.5f; for (int k = 0; k <= 44; k++) { e.Leap(Dt); e.Tick(Dt); if (k % 4 == 0) Out("take" + k); }
            // in the air, each held till it is steady
            void Air(string name, float secs, float phase, Action set) { e.Now = Mode.Flying; e.HeightAboveFloor = 6f; e.pos = Vector3.zero; Hold(secs, () => { e.pos = Vector3.zero; e.Calm(); set(); }); if (phase >= 0f) { e.beatPhase = phase - 2f * 1.6f / 60f * 10f; for (int i = 0; i < 20; i++) { e.Calm(); set(); e.beatPhase += 1.6f / 60f; e.Tick(Dt); } } Out(name); }
            for (int i = 0; i < 6; i++) Air("beat" + i, .6f, i / 6f, () => { e.beatWeight = 1f; e.speed = 9f; e.effort = .6f; });
            Air("glide", 1.5f, -1f, () => e.speed = 7f); Air("climb", 1.5f, .25f, () => { e.beatWeight = 1f; e.speed = 7f; e.climb = 35f; e.effort = 1f; }); Air("bank", 1.5f, -1f, () => { e.speed = 9f; e.turnRate = 90f; }); Air("bankL", 1.5f, .3f, () => { e.beatWeight = 1f; e.speed = 9f; e.turnRate = -80f; });
            Air("dive", 1.5f, -1f, () => { e.speed = 16f; e.climb = -35f; e.fold = .55f; }); e.StartCry(); Air("cry", .25f, -1f, () => { e.speed = 16f; e.climb = -35f; e.fold = .55f; }); Air(null ?? "slide", 1.2f, -1f, () => { e.speed = 9f; e.lateral = 3f; });
            for (int i = 0; i < 4; i++) Air("hover" + i, 1f, i / 4f, () => { e.beatWeight = 1f; e.speed = 0f; e.hover = 1f; });
            for (int i = 0; i < 4; i++) Air("land" + i, 1f, i / 4f, () => { e.Now = Mode.Landing; e.beatWeight = 1f; e.speed = 0f; e.hover = 1f; e.reach = 1f; });
            Air("skim", 1.2f, -1f, () => { e.speed = 9f; e.overWater = true; e.HeightAboveFloor = 1f; e.drag = 1f; }); e.overWater = false; Air("snatch", 1f, -1f, () => { e.speed = 10f; e.TalonsOpen = true; }); e.TalonsOpen = false; Air("clutch", 1f, .3f, () => { e.beatWeight = 1f; e.speed = 7f; e.Carried = new RagdollPawn(); }); e.Carried = null;
            Air(null ?? "level", 1f, -1f, () => e.speed = 9f); e.StartSurge(); Air("surge0", .1f, -1f, () => { e.speed = 9f; e.beatWeight = 1f; }); Air("surge1", .12f, -1f, () => { e.speed = 9f; e.beatWeight = 1f; }); Air("surge2", .1f, -1f, () => { e.speed = 9f; e.beatWeight = 1f; });
            Air(null ?? "level2", 1f, -1f, () => e.speed = 9f); e.StartBump(); Air("bump", .13f, -1f, () => e.speed = 3f);
            // down on its feet, the wings put away
            e.Now = Mode.Perched; e.pos = Vector3.up * EagleBody.StandHeight; e.StartSettle(); for (int k = 0; k <= 60; k++) { e.LookAt(0f, 0f); e.Tick(Dt); if (k % 6 == 3) Out("settle" + k); }
        }
        // What it answers a pawn's five emotes, the pawn in the ring before it: 5.4 s of each, 30 a second (`<emote>_<picture>`).
        public static void Answers(Skeleton s, StringBuilder o)
        {
            var e = new YardEagle(s.Root); var pawn = new RagdollPawn(); pawn.Hips.position = new Vector3(0f, .55f, 1.56f); e.course = new PracticeYardCourse { Pawn = pawn }; e.Now = Mode.Perched; e.pos = Vector3.up * EagleBody.StandHeight; e.yaw = 0f;
            for (int k = 0; k < 5; k++)
            {
                e.idleSeed = 2f - Time.time; for (int i = 0; i < 180; i++) e.Tick(Dt); e.idleSeed = 2f - Time.time; e.AnswerEmote(pawn, k);
                for (int i = 0; i < 162; i++) { e.Tick(Dt); e.Tick(Dt); s.Write(o, k + "_" + i); }
            }
        }
        void Calm() { yaw = 0f; climb = vy = lateral = turnRate = hover = reach = fold = beatWeight = effort = 0f; drag = 0f; flat = Vector3.forward * speed; Now = Mode.Flying; }
        // The leap as YardEagle.TakeOff moves it.
        void Leap(float dt) { if (Time.time - modeAt < PracticeYardLayout.CrouchTime) { beatWeight = beatPhase = 0f; return; } beatWeight = 1f; beatPhase += dt * 2.7f; vy = Mathf.MoveTowards(vy, 2f, 4f * dt); speed = Mathf.MoveTowards(speed, 7f, 5f * dt); flat = Vector3.forward * speed; pos += (flat + Vector3.up * vy) * dt; }

        // Flown by a wish as YardEagle.Fly flies it by the keys (its rates, without what is in the way).
        void FlyBy(float dt, float wantSpeed, float wantClimb, float turn, bool flap, bool dive)
        {
            turnRate = Mathf.MoveTowards(turnRate, turn, 240f * dt); yaw += turnRate * dt; wantSpeed = Mathf.Max(0f, wantSpeed - Mathf.Sin(climb * Mathf.Deg2Rad) * 5f); speed = Mathf.MoveTowards(speed, wantSpeed, (wantSpeed > speed ? 6f : 7f) * dt); effort = Mathf.MoveTowards(effort, Mathf.Clamp01((wantSpeed - speed) / 3f), 3f * dt); climb = Mathf.MoveTowards(climb, wantClimb, 55f * dt);
            float slow = Mathf.InverseLerp(3.5f, 1f, speed); vy = Mathf.MoveTowards(vy, Mathf.Lerp(speed * Mathf.Sin(climb * Mathf.Deg2Rad), wantClimb / 45f * 3.5f, slow), 12f * dt); var way = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; flat = Vector3.Lerp(flat, way * (speed * Mathf.Cos(climb * Mathf.Deg2Rad)), 1f - Mathf.Exp(-dt / .35f)); velocity = flat + Vector3.up * vy; pos += velocity * dt;
            hover = Mathf.MoveTowards(hover, slow, 3f * dt); float full = Mathf.Lerp(.72f, 1f, Mathf.Max(effort, slow)); beatWeight = Mathf.MoveTowards(beatWeight, flap && !dive ? full : 0f, 4f * dt); fold = Mathf.MoveTowards(fold, dive ? .55f : 0f, 3f * dt); reach = Mathf.MoveTowards(reach, 0f, 3f * dt); beatPhase += dt * (Mathf.Lerp(1.45f, 2.3f, hover) + .55f * effort * (1f - hover)); HeightAboveFloor = pos.y;
        }

        public const int Fps = 24;
        static string Num(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        public static void Film(Skeleton s, StringBuilder o)
        {
            var e = new YardEagle(s.Root); float t = 0f, dt = 1f / Fps / 4f; bool greeted = false, cried = false, surged = false; e.idleSeed = 4f - Time.time; e.yaw = 0f; Vector3 home = Vector3.zero; bool there = false; float landed = -1f, now = 0f, low = 99f;
            for (int k = 0; k < Fps * 27; k++)
            {
                for (int i = 0; i < 4; i++)
                {
                    now += dt; Time.deltaTime = dt; Time.time += dt; t = now < 3.8f ? now : Mathf.Max(3.8f, now - .8f);   // (.8 s for the pawn to get on)
                    if (now > 3.8f && now < 4.8f) { e.Now = Mode.Boarding; e.pos = Vector3.up * EagleBody.StandHeight; e.board = Mathf.Clamp01((now - 3.8f) / PracticeYardLayout.BoardTime); e.LookAt(0f, 0f); }
                    else if (t < 4f) { e.Now = Mode.Perched; e.pos = Vector3.up * EagleBody.StandHeight; e.LookAt(t < .7f ? -20f : 32f, 6f); if (!greeted && t > .9f) { greeted = true; e.rig.Play(EagleGesture.Greet); } }
                    else if (t < 4f + PracticeYardLayout.CrouchTime + TakeOffLeap) { if (e.Now != Mode.TakeOff) { e.Now = Mode.TakeOff; e.board = 0f; e.modeAt = Time.time; e.vy = 4.5f; e.speed = 2.5f; } e.Leap(dt); }
                    else if (t < 7.6f) { e.Now = Mode.Flying; e.FlyBy(dt, 9f, 20f, 0f, true, false); }
                    else if (t < 10.4f) e.FlyBy(dt, 8f, 0f, t < 9.6f ? -70f : 0f, t > 9.6f, false);
                    else if (t < 11.5f) { e.FlyBy(dt, 15f, -32f, 0f, false, true); if (!cried && t > 10.8f) { cried = true; e.StartCry(); } }
                    else if (t < 14.6f) { e.FlyBy(dt, 10f, t < 13.3f ? 24f : 0f, 0f, t > 12.9f, false); if (!surged && t > 13.4f) { surged = true; e.StartSurge(); } }
                    else if (t < 17f) e.FlyBy(dt, 8f, 0f, t < 16.4f ? 75f : 0f, t < 15f, false);
                    else if (t < 18.6f) e.FlyBy(dt, 0f, 0f, 0f, true, false);
                    else if (!there)
                    {
                        // down: Landing as YardEagle.Land does it, onto the floor it left
                        if (e.Now != Mode.Landing) { e.Now = Mode.Landing; home = new Vector3(e.pos.x, EagleBody.StandHeight, e.pos.z) + e.flat * .2f; e.flat = Vector3.zero; e.speed = 0f; e.velocity = Vector3.down * 2.4f; e.turnRate = 0f; }
                        e.pos = Vector3.MoveTowards(e.pos, new Vector3(home.x, e.pos.y, home.z), 3f * dt); e.pos.y = Mathf.MoveTowards(e.pos.y, home.y, 2.4f * dt); e.beatWeight = 1f; e.hover = 1f; e.reach = Mathf.MoveTowards(e.reach, 1f, 4f * dt); e.beatPhase += dt * 2.9f;
                        if (e.pos.y <= home.y + 1e-4f) { there = true; landed = t; e.Now = Mode.Perched; e.pos = home; e.beatWeight = 0f; e.StartSettle(); }
                    }
                    else { e.LookAt(t - landed < 1.2f ? 0f : 35f, 5f); if (t - landed > 1.6f && e.rig.Gesture == EagleGesture.None && t < landed + 1.7f) e.rig.Play(EagleGesture.Dance); }
                    e.Pose(dt);
                }
                if (now > 6f && !there) low = Mathf.Min(low, e.pos.y);
                // (the pawn's lean on its back as YardEagle.Fly has it, and the seat's give)
                s.Write(o, "f" + k, "\"t\":" + Num(k / (float)Fps) + ",\"yaw\":" + Num(e.yaw) + ",\"landed\":" + Num(there ? landed + .8f : 0f) + ",\"r\":[" + Num(14f + Mathf.Clamp(e.speed, 0f, PracticeYardLayout.DiveSpeed) * 1.1f - 12f * e.hover) + ",-72,0,0," + Num(e.riderDrop) + "],");
            }
            Console.WriteLine("film: landed at " + (landed + .8f) + " s, lowest on the way " + low);
        }
    }
}
