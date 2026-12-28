using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;
using Object = UnityEngine.Object;

static class Data
{
    public static string[] Names; public static int[] Parent; public static Vector3[] RestP; public static Quaternion[] RestR; public static Vector3[] LocP; public static Quaternion[] LocR;
    public static Vector3[] V, VN, Col; public static int[] BI; public static float[] BW; public static int[] Tri; public static AnimationClip[] Clips;
    public static void Load(string path)
    {
        using var r = new BinaryReader(File.OpenRead(path)); string S() { int n = r.ReadInt32(); return Encoding.UTF8.GetString(r.ReadBytes(n)); }
        int nb = r.ReadInt32(); Names = new string[nb]; Parent = new int[nb]; RestP = new Vector3[nb]; RestR = new Quaternion[nb]; LocP = new Vector3[nb]; LocR = new Quaternion[nb];
        for (int i = 0; i < nb; i++) { Names[i] = S(); Parent[i] = r.ReadInt32(); var m = new float[12]; for (int k = 0; k < 12; k++) m[k] = r.ReadSingle(); RestP[i] = new Vector3(m[3], m[7], m[11]); RestR[i] = Quaternion.FromMatrix(new Vector3(m[0], m[4], m[8]), new Vector3(m[1], m[5], m[9]), new Vector3(m[2], m[6], m[10])); }
        for (int i = 0; i < nb; i++) { int p = Parent[i]; if (p < 0) { LocP[i] = RestP[i]; LocR[i] = RestR[i]; } else { var q = Quaternion.Inverse(RestR[p]); LocP[i] = q * (RestP[i] - RestP[p]); LocR[i] = q * RestR[i]; } }
        int nv = r.ReadInt32(); V = new Vector3[nv]; VN = new Vector3[nv]; Col = new Vector3[nv]; BI = new int[nv * 4]; BW = new float[nv * 4];
        for (int i = 0; i < nv; i++) { V[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); for (int k = 0; k < 4; k++) BI[i * 4 + k] = r.ReadInt32(); for (int k = 0; k < 4; k++) BW[i * 4 + k] = r.ReadSingle(); Col[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
        int nt = r.ReadInt32(); Tri = new int[nt * 3]; for (int i = 0; i < nt * 3; i++) Tri[i] = r.ReadInt32();
        for (int i = 0; i < nt; i++) { int a = Tri[i * 3], b = Tri[i * 3 + 1], c = Tri[i * 3 + 2]; var n = Vector3.Cross(V[b] - V[a], V[c] - V[a]); VN[a] += n; VN[b] += n; VN[c] += n; } for (int i = 0; i < nv; i++) VN[i] = VN[i].normalized;
        int nc = r.ReadInt32(); Clips = new AnimationClip[nc];
        for (int c = 0; c < nc; c++) { var k = new AnimationClip { name = S(), frames = r.ReadInt32(), bones = nb }; k.length = (k.frames - 1) / 30f; k.pos = new Vector3[k.frames * nb]; k.rot = new Quaternion[k.frames * nb]; for (int i = 0; i < k.frames * nb; i++) { k.pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); k.rot[i] = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); } Clips[c] = k; }
    }
    public static int B(string n) => Array.IndexOf(Names, n);
}

// a stand-in pawn: walks its way, may be carried, staggered; may dodge
sealed class Pawn : MonoBehaviour, ILaunchable, IMachineCarry, IStatusReceiver, ICharacterDriver
{
    public Queue<(Vector3 to, float v)> way = new Queue<(Vector3, float)>(); public bool held; public double dizzy = -1, from = 0; public Quaternion turn = Quaternion.identity; public Vector3 vel; public string kind = ""; public float react = -1; double reactAt = double.NaN, dash = -1; Vector3 dashWay; HuntingElephant seen; public int caught, locks; public double inAt = double.NaN, outAt = double.NaN; public HuntingElephant dodgeFrom; public bool dodged;
    public Vector3 Feet { get => transform.localPosition; set => transform.localPosition = value; }
    public Vector3 LaunchFrom => transform.position; public void Launch(Vector3 v) { }
    public Transform hips; public Transform FollowTarget => hips;
    public bool Carry(Vector3 h, Vector3 v, Vector3 f, float lean) { if (!held) caught++; held = true; transform.position = h - Vector3.up * .5f; transform.rotation = Quaternion.LookRotation(f, Vector3.up); vel = Vector3.zero; return true; }
    public void Drop(Vector3 v) { held = false; var p = Feet; p.y = 0; Feet = p; }
    public Vector3 CarryMove => Vector3.zero; public bool CarrySprint(float d) => false; public bool CarryShove => false; public bool Squash(float a, float b) => false; public bool Stagger(float s) { dizzy = ObstacleClock.Now + s; return true; }
    public void Step(HuntingElephant[] herd)
    {
        double now = ObstacleClock.Now; float dt = Time.fixedDeltaTime; if (held || now < dizzy || now < from) { return; }
        Vector3 f = Feet, want = Vector3.zero;
        if (kind == "" )
        {
            if (dodgeFrom != null && !dodged && dodgeFrom.Doing == HuntingElephant.Does.Lock && dodgeFrom.Clock - dodgeFrom.Since >= .05) { Vector3 o = f - dodgeFrom.At; o.y = 0; Vector3 s = vel.magnitude > 1f ? -vel.normalized : Vector3.Cross(Vector3.up, o.normalized); Vector3 g = f + s * 6f; if (!T.OnBoard(g, -1.2f)) g = f - s * 4.4f; way.Clear(); way.Enqueue((g, 3.6f)); dodged = true; }
            if (way.Count > 0) { var (to, v) = way.Peek(); Vector3 d = to - f; d.y = 0; if (d.magnitude <= v * dt) { Feet = new Vector3(to.x, 0, to.z); way.Dequeue(); vel = Vector3.zero; return; } want = d.normalized * v; }
            vel = Vector3.MoveTowards(vel, want, 22 * dt); if (way.Count == 0) vel = Vector3.zero; Feet = f + vel * dt; return;
        }
        // crossing the board (the Play check's six)
        if (double.IsNaN(inAt) && f.x >= T.BoardX0) inAt = now; if (double.IsNaN(outAt) && f.x >= T.BoardX1) outAt = now;
        HuntingElephant red = null; foreach (var he in herd) if (he.Doing == HuntingElephant.Does.Lock && new Vector2(f.x - he.RingAt.x, f.z - he.RingAt.z).magnitude <= T.GrabR) red = he;
        if (red != null && red != seen) { locks++; if (kind == "good" || kind == "dive" || kind == "late" || kind == "ldive") reactAt = now + react; } seen = red;
        if (now >= reactAt) { reactAt = double.NaN; if (red != null) { Vector3 away = f - red.At; away.y = 0; away.Normalize(); Vector3 ac = new Vector3(away.z, 0, -away.x); if (ac.x > 0) ac = -ac; dashWay = (ac * .8f + away * .6f).normalized; dash = now + (kind.EndsWith("dive") ? .45 : .6); diving = kind.EndsWith("dive"); } }
        if (double.IsNaN(outAt)) want = now < dash ? dashWay : kind == "fence" ? Along(f) : new Vector3(T.BoardX1 + 1f - f.x, 0, T.CZ - f.z).normalized;
        foreach (var he in herd) { Vector3 o = f - he.At; o.y = 0; if (want != Vector3.zero && o.magnitude < 4.5f) want += o.normalized * ((4.5f - o.magnitude) / 4.5f * 1.2f); }
        if (kind == "spam") spamT += dt; float sp = spamT % .95f;
        want = want.normalized * (kind == "spam" ? (sp < .3f ? 6.6f : Mathf.Lerp(6.6f, 2.8f, (sp - .3f) / .5f)) : now < dash && diving ? 6.4f : kind == "run" ? 2.5f : 3.6f); vel = Vector3.MoveTowards(vel, want, (now < dash && diving || kind == "spam" ? 60 : 22) * dt); f += vel * dt; f.y = 0;
        foreach (var he in herd) { Vector3 l = Quaternion.Inverse(Quaternion.Euler(0, he.Yaw, 0)) * (f - he.At); if (Mathf.Abs(l.x) < 1.7f && l.z > -2.8f && l.z < 2f) { float px = 1.7f - Mathf.Abs(l.x), pz = l.z > 0 ? 2f - l.z : l.z + 2.8f; if (px < pz) l.x = Mathf.Sign(l.x) * 1.7f; else l.z = l.z > 0 ? 2f : -2.8f; f = he.At + Quaternion.Euler(0, he.Yaw, 0) * l; f.y = 0; } }
        if (kind == "spam") f.y = -.22f * Mathf.Clamp01(sp / .15f) * Mathf.Clamp01((.95f - sp) / .15f);
        if (kind == "jump") { jumpT += dt; float j = jumpT % 1.0f; f.y = j < .69f ? 4 * .87f * (j / .69f) * (1 - j / .69f) : 0; }
        Feet = f;
    }
    bool diving; float jumpT, spamT; public float side = 1;
    Vector3 Along(Vector3 f) { float z = side > 0 ? T.BoardZ1 - .8f : T.BoardZ0 + .8f; if (f.x < T.BoardX0 + 1.2f && Mathf.Abs(f.z - z) > .5f) return new Vector3(T.BoardX0 + 1.0f - f.x, 0, z - f.z).normalized; if (f.x < T.BoardX1 - 1.6f) return new Vector3(2, 0, z - f.z).normalized; return new Vector3(T.BoardX1 + (Mathf.Abs(f.z - T.CZ) < 2.5f ? 1f : -1f) - f.x, 0, T.CZ - f.z).normalized; }
}

sealed class Frame { public double t; public Vector3[][] P; public Quaternion[][] R; public (Vector3 at, Quaternion r)[] pawns; public (Vector3 at, int red)[] rings; public string note; }

static class Run
{
    static readonly Dictionary<string, string> A = new Dictionary<string, string>(); static float N(string k, float d) => A.TryGetValue(k, out var v) ? float.Parse(v, CultureInfo.InvariantCulture) : d; static string G(string k, string d) => A.TryGetValue(k, out var v) ? v : d;
    static string F(double v, string f = "0.00") => v.ToString(f, CultureInfo.InvariantCulture);
    static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        foreach (var a in args) { int i = a.IndexOf('='); A[i < 0 ? a : a.Substring(0, i)] = i < 0 ? "1" : a.Substring(i + 1); }
        Data.Load(G("data", "ele.bin")); if (A.ContainsKey("cross")) { Cross(); return; } One();
    }
    static Transform zoo; static HuntingElephant[] herd; static ElephantMotion[] ems; static List<Pawn> pawns = new List<Pawn>(); static Transform[][] bones;
    static void Build(double clock0, bool motion)
    {
        ObstacleClock.Offset = clock0; Time.timeAsDouble = Time.fixedTimeAsDouble = 0; Time.fixedDeltaTime = 1f / N("hz", 50); zoo = new GameObject("zoo").transform; herd = new HuntingElephant[4]; ems = new ElephantMotion[4]; bones = new Transform[4][]; pawns.Clear(); MenagerieReach.All.Clear();
        var bonesOf = new Dictionary<Transform, Transform[]>(); UnityEngine.Playables.PlayableGraph.BonesOf = an => bonesOf[an.transform];
        for (int e = 0; e < 4; e++)
        {
            var go = new GameObject("elephant " + e); go.transform.SetParent(zoo); go.transform.localPosition = T.ElephantSpot(e); herd[e] = go.AddComponent<HuntingElephant>(); herd[e].Configure(e, null, null, null, null, null); Call(herd[e], "OnEnable"); herd[e].Awaken();
            if (!motion) continue;
            var m = new GameObject("RM_A_Elephant"); m.transform.SetParent(go.transform); m.AddComponent<Renderer>(); var bs = new Transform[Data.Names.Length]; var rest = new Dictionary<Transform, Quaternion>();
            for (int i = 0; i < bs.Length; i++) { bs[i] = new GameObject(Data.Names[i]).transform; bs[i].SetParent(Data.Parent[i] < 0 ? m.transform : bs[Data.Parent[i]]); bs[i].localPosition = Data.LocP[i]; bs[i].localRotation = Data.LocR[i]; if (Data.Parent[i] >= 0) rest[bs[i]] = Data.LocR[i]; }
            bones[e] = bs; bonesOf[m.transform] = bs; MenagerieRest.Rests[m.transform] = rest; ems[e] = m.AddComponent<ElephantMotion>(); ems[e].Configure(herd[e], m.transform, Data.Clips);
        }
        ElephantMotion.PoseUnseen = true;
    }
    static readonly Dictionary<(Type, string), System.Reflection.MethodInfo> calls = new Dictionary<(Type, string), System.Reflection.MethodInfo>();
    static void Call(object o, string n) { if (!calls.TryGetValue((o.GetType(), n), out var m)) calls[(o.GetType(), n)] = m = o.GetType().GetMethod(n, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, Type.EmptyTypes, null); m?.Invoke(o, null); }
    static Pawn Add(Vector3 at) { var go = new GameObject("pawn"); go.transform.SetParent(zoo); go.transform.localPosition = at; var p = go.AddComponent<Pawn>(); var h = new GameObject("hips").transform; h.SetParent(go.transform); h.localPosition = Vector3.up * .5f; p.hips = h; pawns.Add(p); MenagerieReach.All.Add(p); return p; }
    static void Physics1() { foreach (var h in herd) Call(h, "FixedUpdate"); foreach (var p in pawns) p.Step(herd); }

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    // scenario: who comes when
    static void Script(string s, double t, ref int stage)
    {
        Vector3 H(int e) => T.ElephantSpot(e);
        switch (s)
        {
            case "rest": break;
            case "follow":   // walks past the south-west elephant far enough off, stops: followed, caught, home
                if (stage == 0 && t > N("at", 6)) { stage = 1; var p = Add(H(1) + V(-9.6f, 0, 4.4f)); p.way.Enqueue((H(1) + V(-7.4f, 0, -1.4f), 2.5f)); }
                break;
            case "behind":   // someone behind it: turns round, follows
                if (stage == 0 && t > N("at", 6)) { stage = 1; var p = Add(H(1) + V(8.5f, 0, -3.2f)); p.way.Enqueue((H(1) + V(5.6f, 0, -3.6f), 2.5f)); p.way.Enqueue((H(1) + V(6.6f, 0, -1.0f), 1.2f)); }
                break;
            case "across":   // runs across before it, back and forth: follows a moving one
                if (stage == 0 && t > N("at", 6)) { stage = 1; var p = Add(H(1) + V(-9.2f, 0, -4.2f)); for (int i = 0; i < 6; i++) { p.way.Enqueue((H(1) + V(-6.9f, 0, 5.0f), 2.5f)); p.way.Enqueue((H(1) + V(-7.2f, 0, -4.4f), 2.5f)); } }
                break;
            case "empty":   // runs across before it, turns back at a sprint as the ring goes red
                if (stage == 0 && t > N("at", 6)) { stage = 1; var p = Add(H(1) + V(-9.2f, 0, -4.2f)); for (int i = 0; i < 6; i++) { p.way.Enqueue((H(1) + V(-6.9f, 0, 5.0f), 2.5f)); p.way.Enqueue((H(1) + V(-7.2f, 0, -4.4f), 2.5f)); } p.dodgeFrom = herd[1]; }
                if (stage == 1 && pawns[0].dodged && pawns[0].way.Count == 0) { stage = 2; pawns[0].way.Enqueue((V(T.BoardX0 - 3, 0, T.CZ), 3.6f)); }
                break;
            case "six":   // six cross the board (as Cross), posed and measured
                if (stage == 0 && t > N("at", 3))
                {
                    stage = 1; var rnd = new System.Random((int)N("seed", 1)); var ks = new List<int> { 0, 0, 1, 1, 2, 2 }; string[] kinds = { "sprint", "run", "good" };
                    for (int i = 0; i < 6; i++) { int k = rnd.Next(ks.Count), kind = ks[k]; ks.RemoveAt(k); var p = Add(V(T.BoardX0 - .6f, 0, T.CZ + (i - 2.5f) * .95f)); p.kind = kinds[kind]; p.from = ObstacleClock.Now + .5 + 1.5 * rnd.NextDouble(); p.react = .22f + .1f * (float)rnd.NextDouble(); }
                }
                break;
            case "miss":
                if (stage == 0 && t > N("at", 6)) { stage = 1; var p = Add(H(2) + V(6.6f, 0, 5.2f)); p.way.Enqueue((H(2) + V(5.2f, 0, 3.6f), 2.5f)); p.dodgeFrom = herd[2]; }
                if (stage == 1 && pawns[0].dodged && pawns[0].way.Count == 0) { stage = 2; pawns[0].way.Enqueue((V(T.BoardX1 + 3, 0, T.CZ), 3.6f)); }
                break;
        }
    }
    static void One()
    {
        string sc = G("s", "rest"); float hz = N("hz", 50), fps = N("fps", 60), dur = N("dur", sc == "rest" ? 26 : 24); int who = sc == "miss" ? 2 : (int)N("who", 1);
        // the clock's start: another start another rest plan
        Build(N("clock", 1000), true);
        var frames = new List<Frame>(); int stage = 0; double fixedT = 0; float dt = 1f / fps; var csv = new StringBuilder("t,e,doing,rest,x,z,yaw,v,w");
        foreach (var c in new[] { "fl", "fr", "hl", "hr" }) csv.Append($",{c}x,{c}y,{c}z,{c}s"); csv.Append(",hipy,sh_y,headyaw,headp,tipv,now\n");
        int[] fb = { Data.B("hand_l"), Data.B("hand_r"), Data.B("foot_l"), Data.B("foot_r") }; int hip = Data.B("hips"), sp3 = Data.B("spine_03"), hd = Data.B("head"), tip = Data.B("trunk_tip");
        var sole = fb.Select(b => Quaternion.Inverse(Data.RestR[b]) * (V(Data.RestP[b].x, 0, Data.RestP[b].z) - Data.RestP[b])).ToArray();
        var headRest = Quaternion.Inverse(Data.RestR[hd]); Vector3[,] was = new Vector3[4, 4]; var tipWas = new Vector3[4]; var slide = new double[4]; var slideT = new double[4]; double moved = 0; var movedBy = new double[4]; var still = new double[4]; var stillLong = new double[4]; var stillNow = new double[4]; var atWas = new Vector3[4]; var slideMax = 0.0; string slideWhat = ""; var clear = 99.0; var gapMin = 99.0;
        for (double t = 0; t < dur; t += dt)
        {
            while (fixedT + Time.fixedDeltaTime <= t + 1e-9) { fixedT += Time.fixedDeltaTime; Time.timeAsDouble = Time.fixedTimeAsDouble = fixedT; Script(sc, fixedT, ref stage); Physics1(); }
            Time.timeAsDouble = t; Time.deltaTime = dt; float k = Mathf.Clamp01((float)((t - fixedT) / Time.fixedDeltaTime)); foreach (var h in herd) h.Put(k); foreach (var m in ems) Call(m, "LateUpdate");
            for (int e = 0; e < 4; e++)
            {
                var b = bones[e]; var h = herd[e]; Vector3 at = h.transform.position; if (t > 0) { float d = (at - atWas[e]).magnitude; movedBy[e] += d; bool quiet = d / dt < .03f && Mathf.Abs(h.TurnRate) < 2f; if (quiet) { still[e] += dt; stillNow[e] += dt; stillLong[e] = Math.Max(stillLong[e], stillNow[e]); } else stillNow[e] = 0; } atWas[e] = at;
                for (int o = e + 1; o < 4; o++) gapMin = Math.Min(gapMin, (at - herd[o].transform.position).magnitude);
                csv.Append($"{F(t, "0.000")},{e},{h.Doing},{h.Resting},{F(at.x, "0.000")},{F(at.z, "0.000")},{F(h.transform.eulerAngles.y, "0.0")},{F(h.Speed)},{F(h.TurnRate, "0.0")}");
                for (int i = 0; i < 4; i++) { Vector3 s = b[fb[i]].TransformPoint(sole[i]); float v = t > 0 ? new Vector2(s.x - was[e, i].x, s.z - was[e, i].z).magnitude / dt : 0; bool down = s.y < .008f && was[e, i].y < .008f; if (down && t > 0) { slide[e] += v * dt; slideT[e] += dt; if (v > slideMax) { slideMax = v; slideWhat = $"t {F(t)} e{e} foot {i} {h.Doing}"; } } clear = Math.Min(clear, s.y); csv.Append($",{F(s.x, "0.000")},{F(s.y, "0.000")},{F(s.z, "0.000")},{F(down ? v : 0)}"); was[e, i] = s; }
                Vector3 tp = b[tip].position; Vector3 hf = Quaternion.Inverse(h.transform.rotation) * (b[hd].rotation * headRest) * Vector3.forward; csv.Append($",{F(b[hip].position.y, "0.000")},{F(b[sp3].position.y, "0.000")},{F(Math.Atan2(hf.x, hf.z) * 57.3, "0.0")},{F(Math.Asin(hf.y) * 57.3, "0.0")},{F(t > 0 ? (tp - tipWas[e]).magnitude / dt : 0)},{ems[e].Now}\n"); tipWas[e] = tp;
            }
            float ff = N("film", 0); if (ff > 0 && t >= N("t0", 0) && t <= N("t1", 1e9f) && frames.Count < (t - N("t0", 0)) * ff + 1e-6)
            {
                var fr = new Frame { t = t, P = new Vector3[4][], R = new Quaternion[4][] }; for (int e = 0; e < 4; e++) { fr.P[e] = bones[e].Select(b => b.position).ToArray(); fr.R[e] = bones[e].Select(b => b.rotation).ToArray(); }
                fr.pawns = pawns.Select(p => (p.transform.position, p.transform.rotation)).ToArray(); fr.rings = herd.Where(h => h.Doing == HuntingElephant.Does.Track || h.Doing == HuntingElephant.Does.Lock).Select(h => (h.RingAt, h.Doing == HuntingElephant.Does.Lock ? 1 : 0)).ToArray();
                var w = herd[who]; if (A.ContainsKey("trace")) { Vector3 Q(string n) => w.transform.InverseTransformPoint(bones[who][Data.B(n)].position); var a1 = Q("trunk_tip"); var a2 = Q("trunk_01"); var a3 = Q("trunk_06"); Console.WriteLine($"{F(t)} {w.Doing} act {F(ems[who].ActionAge)} tip {F(a1.x)} {F(a1.y)} {F(a1.z)} mid {F(a3.x)} {F(a3.y)} {F(a3.z)} root {F(a2.y)} {F(a2.z)} headp"); }
                fr.note = F(t) + " " + w.Doing + (w.Doing == HuntingElephant.Does.Idle ? " " + w.Resting : "") + " V" + F(w.Speed) + " W" + F(w.TurnRate, "0"); frames.Add(fr);
            }
        }
        string outp = G("out", "o"); File.WriteAllText(outp + ".csv", csv.ToString());
        Console.WriteLine($"{sc} hz{hz} fps{fps}: moved " + string.Join(" ", movedBy.Select(v => F(v))) + " m | still " + string.Join(" ", still.Select(v => F(v, "0.0"))) + " s, longest " + string.Join(" ", stillLong.Select(v => F(v, "0.0"))) + $" | nearest two {F(gapMin)} m | slide mean " + string.Join(" ", slide.Select((v, i) => F(v / Math.Max(1e-6, slideT[i]), "0.000"))) + $" max {F(slideMax)} ({slideWhat}) | lowest sole {F(clear, "0.000")}");
        foreach (var m in ems) if (sc == "rest" || sc == "six" || m.Device.Index == who) Console.WriteLine($"  e{m.Device.Index}: bone {F(m.BoneJump, "0.0")} m/s [{m.BoneJumpWhat}]\n     spin {F(m.BoneSpin, "0")} [{m.BoneSpinWhat}]\n     kick {F(m.BoneKick, "0")} [{m.BoneKickWhat}]\n     foot mean {F(m.FootSlideMean, "0.000")} most {F(m.FootSlide)} | miss {F(m.Miss, "0.000")}{m.MissWhere} stretch {F(m.Stretched)} coil {F(m.Coil, "0")}/{F(m.EmptyCoil, "0")} | catches {m.Device.Catches} misses {m.Device.Misses}");
        if (frames.Count > 0) Film.Write(frames, outp, who, G("view", "side"), (int)N("cols", 5), (int)N("rows", 4), (int)N("w", 380), (int)N("h", 250), N("az", -200), N("dist", 12), N("fov", 42));
    }
    // six cross the board, as the Play check's 'cross', many times with the device's own code
    static void Cross()
    {
        int rounds = (int)N("rounds", 40);  int two = 0, locks = 0, all = 0, miss = 0; var per = new int[4]; double time = 0; int outs = 0; string[] kinds = G("kinds", "sprint,run,good").Split(','); var rg = new int[kinds.Length]; var tm = new double[kinds.Length]; var to = new int[kinds.Length]; int[] got = new int[kinds.Length], n = new int[kinds.Length]; bool solo = A.ContainsKey("solo"), unity = A.ContainsKey("unity"); double window = N("window", 40); int stuck = 0, close = 0; float apart = 99f, leash = 0f;
        for (int r = 0; r < rounds; r++)
        {
            Build(unity ? N("clock", .33f) : 1000 + r * 37.3, false); var rnd = new System.Random(1 + r); var ks = Enumerable.Range(0, 6).Select(i => kinds.Length <= 3 ? i / 2 % kinds.Length : i % kinds.Length).ToList(); double t = 0; var settle = unity ? 0 : 3 + rnd.NextDouble() * 6;
            for (int i = 0; i < (solo ? 1 : 6); i++) { int k = solo ? r % kinds.Length : rnd.Next(ks.Count); int kind = solo ? k : ks[k]; if (!solo) ks.RemoveAt(k); var p = Add(V(T.BoardX0 - .6f, 0, T.CZ + (solo ? 0 : (i - 2.5f) * .95f))); p.kind = kinds[kind]; p.side = (r + i) % 2 == 0 ? 1 : -1; p.from = ObstacleClock.Now + settle + .5 + 1.5 * rnd.NextDouble(); p.react = .22f + .1f * (float)rnd.NextDouble(); if (p.kind == "late" || p.kind == "ldive") p.react += .12f; }
            for (; t < settle + window; t += Time.fixedDeltaTime) { Time.timeAsDouble = Time.fixedTimeAsDouble = t; Physics1(); if (pawns.All(p => !double.IsNaN(p.outAt))) break; }
            foreach (var p in pawns) { int k = Array.IndexOf(kinds, p.kind); n[k]++; all++; rg[k] += p.locks; if (!double.IsNaN(p.outAt)) { tm[k] += p.outAt - p.inAt; to[k]++; } if (p.caught > 0) got[k]++; if (p.caught > 1) two++; locks += p.locks; if (!double.IsNaN(p.outAt)) { time += p.outAt - p.inAt; outs++; } else stuck++; }
            float near = herd.Min(h => h.Nearest); apart = Math.Min(apart, near); if (near < T.ApartR - .05f) close++; leash = Math.Max(leash, herd.Max(h => h.Farthest));
            for (int e = 0; e < 4; e++) { per[e] += herd[e].Catches; miss += herd[e].Misses; Call(herd[e], "OnDisable"); }
        }
        Console.WriteLine($"cross{(solo ? " solo" : "")} x{rounds}: caught {F(100.0 * got.Sum() / all, "0.0")} % of {all} ({string.Join(" ", kinds.Select((q, i) => q + " " + F(100.0 * got[i] / Math.Max(1, n[i]), "0") + "%/" + F((double)rg[i] / Math.Max(1, n[i]), "0.0") + "r/" + F(tm[i] / Math.Max(1, to[i]), "0.0") + "s"))}), twice {F(100.0 * two / all, "0.0")} %, rings {F((double)locks / all)} each, by elephant {string.Join(" ", per)}, missed {miss}, out in {F(time / Math.Max(1, outs), "0.0")} s, stuck {stuck}; two at least {F(apart)} m apart (closer than ApartR in {close} rounds), at most {F(leash)} m from home");
    }
}

static class Film
{
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    static readonly Vector3 Sun = new Vector3(-.45f, .8f, -.4f).normalized;
    public static void Write(List<Frame> fs, string outp, int who, string view, int cols, int rows, int W, int H, float az, float dist, float fov)
    {
        int per = cols * rows; var img = new byte[fs.Count][]; Vector3 mid0 = Vector3.zero; foreach (var f in fs) mid0 += f.P[who][0]; mid0 = mid0 / fs.Count;
        var skins = new System.Threading.ThreadLocal<Vector3[]>(() => new Vector3[Data.V.Length]);
        Parallel.For(0, fs.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
        {
            var f = fs[i]; Vector3 eye, look; if (view == "over") { eye = V(-21f, 11f, T.CZ - 21f); look = V(1f, 0f, T.CZ - .5f); } else if (view == "top") { eye = mid0 + V(0, dist, -.01f); look = mid0; } else { Vector3 mid = view == "fix" ? mid0 : f.P[who][0]; eye = mid + Quaternion.Euler(0, az, 0) * V(0, 0, dist) + V(0, view == "low" ? 1.6f : 3.6f, 0); look = mid + V(0, 1.7f, 0); }
            var r = new Raster(W, H, eye, look, fov); r.Ground(); foreach (var (at, red) in f.rings) r.Ring(at, 1.6f, red == 1 ? V(.9f, .15f, .1f) : V(.75f, .65f, .4f));
            var sk = skins.Value; var order = view == "over" ? new[] { 0, 1, 2, 3 } : new[] { who }; foreach (int e in order) { Skin(f, e, sk); r.Mesh(sk, true); r.Mesh(sk, false); }
            foreach (var (at, rot) in f.pawns) r.Pawn(at, rot);
            r.Text(4, 4, f.note); img[i] = r.Rgb();
        });
        for (int s = 0; s * per < fs.Count; s++)
        {
            int cnt = Math.Min(per, fs.Count - s * per), rr = (cnt + cols - 1) / cols; var page = new byte[W * cols * H * rr * 3];
            for (int i = 0; i < cnt; i++) for (int y = 0; y < H; y++) Buffer.BlockCopy(img[s * per + i], y * W * 3, page, ((i / cols * H + y) * W * cols + i % cols * W) * 3, W * 3);
            Png(outp + "_" + s.ToString("00") + ".png", page, W * cols, H * rr);
        }
        Console.WriteLine($"  film {fs.Count} pictures -> {outp}_*.png");
    }
    static void Skin(Frame f, int e, Vector3[] o)
    {
        var P = f.P[e]; var R = f.R[e]; int nb = P.Length; var q = new Quaternion[nb]; for (int b = 0; b < nb; b++) q[b] = R[b] * Quaternion.Inverse(Data.RestR[b]);
        for (int i = 0; i < o.Length; i++) { Vector3 v = Vector3.zero; for (int k = 0; k < 4; k++) { float w = Data.BW[i * 4 + k]; if (w <= 0) continue; int b = Data.BI[i * 4 + k]; v += (P[b] + q[b] * (Data.V[i] - Data.RestP[b])) * w; } o[i] = v; }
    }
    static void Png(string path, byte[] rgb, int w, int h)
    {
        using var f = File.Create(path); f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }); void Chunk(string t, byte[] d) { var tb = Encoding.ASCII.GetBytes(t); var all = tb.Concat(d).ToArray(); f.Write(BE(d.Length)); f.Write(all); uint c = 0xffffffff; foreach (var b in all) { c ^= b; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1; } f.Write(BE((int)~c)); }
        byte[] BE(int v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v }; Chunk("IHDR", BE(w).Concat(BE(h)).Concat(new byte[] { 8, 2, 0, 0, 0 }).ToArray());
        using var ms = new MemoryStream(); using (var z = new ZLibStream(ms, CompressionLevel.Fastest, true)) for (int y = 0; y < h; y++) { z.WriteByte(0); z.Write(rgb, y * w * 3, w * 3); } Chunk("IDAT", ms.ToArray()); Chunk("IEND", new byte[0]);
    }
    sealed class Raster
    {
        readonly int W, H; readonly float[] z; readonly Vector3[] c; readonly Vector3 eye, r, u, f; readonly float s;
        public Raster(int w, int h, Vector3 e, Vector3 look, float fov) { W = w; H = h; z = new float[w * h]; c = new Vector3[w * h]; Array.Fill(z, 1e9f); eye = e; f = (look - e).normalized; r = Vector3.Cross(Mathf.Abs(f.y) > .999f ? Vector3.forward : Vector3.up, f).normalized; u = Vector3.Cross(f, r); s = h * .5f / Mathf.Tan(fov * .5f * Mathf.Deg2Rad); }
        Vector3 Proj(Vector3 p) { Vector3 d = p - eye; float q = Vector3.Dot(d, f); return new Vector3(W * .5f + Vector3.Dot(d, r) / q * s, H * .5f - Vector3.Dot(d, u) / q * s, q); }
        public void Ground()
        {
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    Vector3 d = f * s + r * (x + .5f - W * .5f) - u * (y + .5f - H * .5f); int i = y * W + x; if (d.y >= -1e-4f) { c[i] = V(.62f, .78f, .92f); continue; }
                    float t = -eye.y / d.y; Vector3 p = eye + d * t; z[i] = Vector3.Dot(d, f) * t; bool on = p.x > T.BoardX0 && p.x < T.BoardX1 && p.z > T.BoardZ0 && p.z < T.BoardZ1; if (!on) { c[i] = V(.45f, .68f, .3f); continue; }
                    int a = (int)MathF.Floor((p.x - T.BoardX0) / T.Sq), b = (int)MathF.Floor((p.z - T.BoardZ0) / T.Sq); c[i] = ((a + b) & 1) == 1 ? V(.9f, .88f, .85f) : V(.58f, .36f, .28f); float g = .525f, gx = MathF.Abs(p.x / g - MathF.Round(p.x / g)) * g, gz = MathF.Abs(p.z / g - MathF.Round(p.z / g)) * g; if (Mathf.Min(gx, gz) < .012f * z[i] / 12f + .004f) c[i] = c[i] * .88f;
                }
        }
        void Tri(Vector3 a, Vector3 b, Vector3 cc, Vector3 ca, Vector3 cb, Vector3 cd, bool dark)
        {
            if (a.z < .3f || b.z < .3f || cc.z < .3f) return; float ar = (b.x - a.x) * (cc.y - a.y) - (b.y - a.y) * (cc.x - a.x); if (MathF.Abs(ar) < 1e-6f) return;
            int x0 = Math.Max(0, (int)MathF.Ceiling(Mathf.Min(a.x, Mathf.Min(b.x, cc.x)) - .5f)), x1 = Math.Min(W - 1, (int)MathF.Floor(Mathf.Max(a.x, Mathf.Max(b.x, cc.x)) + .5f)), y0 = Math.Max(0, (int)MathF.Ceiling(Mathf.Min(a.y, Mathf.Min(b.y, cc.y)) - .5f)), y1 = Math.Min(H - 1, (int)MathF.Floor(Mathf.Max(a.y, Mathf.Max(b.y, cc.y)) + .5f));
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float px = x + .5f, py = y + .5f; float w0 = ((b.x - px) * (cc.y - py) - (b.y - py) * (cc.x - px)) / ar, w1 = ((cc.x - px) * (a.y - py) - (cc.y - py) * (a.x - px)) / ar, w2 = 1 - w0 - w1; if (w0 < 0 || w1 < 0 || w2 < 0) continue; float q = w0 * a.z + w1 * b.z + w2 * cc.z; int i = y * W + x; if (dark) { if (q < z[i] + .06f && c[i].x > 0) { if (mark[i] != 1) { mark[i] = 1; c[i] = c[i] * .55f; } } continue; } if (q >= z[i]) continue; z[i] = q; c[i] = ca * w0 + cb * w1 + cd * w2; }
        }
        byte[] mark;
        public void Mesh(Vector3[] v, bool shadow)
        {
            var p = new Vector3[v.Length]; var col = new Vector3[v.Length]; if (shadow) { mark = new byte[W * H]; for (int i = 0; i < v.Length; i++) { Vector3 g = v[i] - Sun * (v[i].y / Sun.y); g.y = .01f; p[i] = Proj(g); } }
            else { var n = new Vector3[v.Length]; for (int t = 0; t < Data.Tri.Length; t += 3) { int a = Data.Tri[t], b = Data.Tri[t + 1], d = Data.Tri[t + 2]; var m = Vector3.Cross(v[b] - v[a], v[d] - v[a]); n[a] += m; n[b] += m; n[d] += m; } for (int i = 0; i < v.Length; i++) { p[i] = Proj(v[i]); float l = Vector3.Dot(n[i].normalized, Sun); col[i] = Data.Col[i] * (.55f + .25f * n[i].normalized.y * .5f + .55f * Mathf.Max(0, l)) * 1.05f; } }
            for (int t = 0; t < Data.Tri.Length; t += 3) { int a = Data.Tri[t], b = Data.Tri[t + 1], d = Data.Tri[t + 2]; Tri(p[a], p[b], p[d], col[a], col[b], col[d], shadow); }
        }
        public void Ring(Vector3 at, float R, Vector3 k) { for (int i = 0; i < 64; i++) { float a = i * MathF.PI / 32, b = (i + 1) * MathF.PI / 32; Vector3 P(float w, float q) => Proj(at + V(MathF.Sin(w) * q, .02f, MathF.Cos(w) * q)); Tri(P(a, R), P(b, R), P(a, R - .12f), k, k, k, false); Tri(P(b, R), P(b, R - .12f), P(a, R - .12f), k, k, k, false); } }
        public void Pawn(Vector3 at, Quaternion q) { void Ball(Vector3 o, float ry, float rx, Vector3 k) { for (int i = 0; i < 8; i++) for (int j = 0; j < 12; j++) { Vector3 S(int a, int b) { float t = a * MathF.PI / 8, g = b * MathF.PI / 6; return V(MathF.Sin(t) * MathF.Cos(g) * rx, MathF.Cos(t) * ry, MathF.Sin(t) * MathF.Sin(g) * rx); } Vector3 A(int a, int b) => Proj(at + q * (o + S(a, b))); Vector3 C(int a, int b) => k * (.6f + .4f * Mathf.Max(0, Vector3.Dot(q * S(a, b).normalized, Sun))) * (b % 12 == 0 ? .6f : 1f); Tri(A(i, j), A(i + 1, j), A(i, j + 1), C(i, j), C(i + 1, j), C(i, j + 1), false); Tri(A(i + 1, j), A(i + 1, j + 1), A(i, j + 1), C(i + 1, j), C(i + 1, j + 1), C(i, j + 1), false); } } Ball(V(0, .28f, 0), .3f, .24f, V(.95f, .95f, 1f)); Ball(V(0, .78f, 0), .2f, .2f, V(.95f, .95f, 1f)); }
        const string G = "0123456789.- ABCDEFGHIJKLMNOPQRSTUVWXYZ/"; static readonly string[] Gl = { "757575557", "262227", "717471", "" };
        static readonly ulong[] Font = { 0x7B6F, 0x2C97, 0x73E7, 0x73CF, 0x5BC9, 0x79CF, 0x79EF, 0x7249, 0x7BEF, 0x7BCF, 0x0002, 0x01C0, 0, 0x7BED, 0x6BAE, 0x7927, 0x6B6E, 0x79A7, 0x79A4, 0x796F, 0x5BED, 0x7497, 0x126F, 0x5BAD, 0x4927, 0x5FED, 0x7B6D, 0x7B6F, 0x7BE4, 0x7B79, 0x7BAD, 0x79CF, 0x7492, 0x5B6F, 0x5B6A, 0x5B7D, 0x5AAD, 0x5A92, 0x72A7, 0x1294 };
        public void Text(int x, int y, string t) { foreach (char ch in t.ToUpperInvariant()) { int g = G.IndexOf(ch); if (g >= 0) for (int i = 0; i < 15; i++) if ((Font[g] >> (14 - i) & 1) != 0) for (int a = 0; a < 2; a++) for (int b = 0; b < 2; b++) { int px = x + i % 3 * 2 + a, py = y + i / 3 * 2 + b; if (px < W && py < H) c[py * W + px] = V(0, 0, 0); } x += 8; } }
        public byte[] Rgb() { var o = new byte[W * H * 3]; for (int i = 0; i < c.Length; i++) { o[i * 3] = (byte)(Mathf.Clamp01(c[i].x) * 255); o[i * 3 + 1] = (byte)(Mathf.Clamp01(c[i].y) * 255); o[i * 3 + 2] = (byte)(Mathf.Clamp01(c[i].z) * 255); } return o; }
    }
}
